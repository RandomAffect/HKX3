using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace HKX3
{
    internal class PackFileDeserializer
    {
        private sealed record ReadSections(HKXSection Class, HKXSection Types, HKXSection Data, HKXClassNames ClassNames)
        {
            public readonly Dictionary<uint, IHavokObject> Objects = new();
            public readonly HashSet<uint> RepresentedLocalFixups = new();
            public readonly HashSet<uint> RepresentedGlobalFixups = new();
        }

        /// \brief Collects the layout details needed to reproduce the original bytes of a full import.
        private sealed class LayoutCapture
        {
            public readonly Dictionary<int, PreservedPackFileByte> PreservedBytes = new();
            public readonly HashSet<uint> StringFieldOffsets = new();
            public readonly Dictionary<uint, uint> EmptyArrayFixups = new();
            private uint[] _allocationOffsets = Array.Empty<uint>();
            private readonly List<(uint Source, uint Destination, int TextEnd, int Alignment)> _strings = [];
            internal int StringCount => _strings.Count;

            public void Attach(BinaryReaderEx reader, HKXSection dataSection)
            {
                _allocationOffsets = dataSection._virtualMap.Keys
                    .Concat(dataSection.LocalFixups.Select(fixup => fixup.Dst)).Distinct().Order().ToArray();
                reader.PreserveByte = PreserveByte;
                reader.ReadStringField = offset => StringFieldOffsets.Add(checked((uint)offset));
            }

            private void PreserveByte(long offset, PackFileByteKind kind, byte value)
            {
                var original = new PreservedPackFileByte(checked((int)offset), kind, value);
                if (PreservedBytes.TryAdd(original.Offset, original))
                    return;

                var previous = PreservedBytes[original.Offset];
                if (previous.Kind == PackFileByteKind.Padding)
                    PreservedBytes[original.Offset] = original;
                else if (kind != PackFileByteKind.Padding && previous != original)
                    throw new InvalidDataException($"Conflicting stored bytes at __data__+0x{offset:X}.");
            }

            /// \brief Captures trailing alignment up to the next separately addressed object or allocation.
            public void PreserveTrailingPadding(BinaryReaderEx br, int alignment)
            {
                if (br.Position % alignment == 0)
                    return;

                var next = Array.BinarySearch(_allocationOffsets, checked((uint)br.Position));
                if (next >= 0)
                    return;

                var end = Math.Min(br.Length, br.Position + alignment - br.Position % alignment);
                if (~next < _allocationOffsets.Length)
                    end = Math.Min(end, _allocationOffsets[~next]);
                br.PreservePadding(end);
            }

            public void RecordString(LocalFixup fixup, int textEnd, int alignment) =>
                _strings.Add((fixup.Src, fixup.Dst, textEnd, alignment));

            /// \brief The serializer aligns the end of a string array's deferred writes to 16 bytes.
            public void MarkStringArrayEnd(int firstString)
            {
                if (_strings.Count > firstString)
                {
                    var (source, destination, textEnd, _) = _strings[^1];
                    _strings[^1] = (source, destination, textEnd, 16);
                }
            }

            /// \brief Captures string slack bounded by the next addressed payload or object and verified by binary replay.
            public PackFileStringStorage[]? CaptureStringStorage(HKXSection data)
            {
                if (_strings.Count == 0)
                    return null;

                var boundaries = EmptyArrayFixups.Count == 0 ? _allocationOffsets : data._virtualMap.Keys
                    .Concat(data.LocalFixups.Where(fixup => !EmptyArrayFixups.ContainsKey(fixup.Src))
                        .Select(fixup => fixup.Dst)).Distinct().Order().ToArray();
                var storage = new List<PackFileStringStorage>();
                foreach (var (source, destination, textEnd, alignment) in _strings)
                {
                    int next = Array.BinarySearch(boundaries, destination) + 1;
                    int end = next < boundaries.Length ? checked((int)boundaries[next]) : data.SectionData.Length & ~15;
                    long alignedEnd = PackFileStringStorage.AlignedEnd(textEnd, alignment);
                    int paddingEnd = checked((int)Math.Min(alignedEnd, end));
                    if (end > alignedEnd && end % alignment == 0)
                    {
                        // A retained span has zero fill before the original trailing alignment bytes.
                        int trailingStart = Math.Max(paddingEnd, end - 15);
                        if (!data.SectionData.AsSpan(paddingEnd, trailingStart - paddingEnd).ContainsAnyExcept((byte)0))
                        {
                            paddingEnd = end;
                            storage.Add(new PackFileStringStorage(source, destination, checked((uint)end)));
                        }
                    }
                    for (int offset = textEnd; offset < paddingEnd; offset++)
                    {
                        byte value = data.SectionData[offset];
                        if (value != 0)
                            PreserveByte(offset, PackFileByteKind.Padding, value);
                    }
                }

                return storage.Count == 0 ? null : storage.OrderBy(slot => slot.Source).ToArray();
            }
        }

        private sealed class FingerprintCapture(Func<PackFileObjectLocation, string> getId)
        {
            public readonly Func<PackFileObjectLocation, string> GetId = getId;
            public readonly Dictionary<PackFileObjectLocation, (IHavokObject Object, string Id, string Fingerprint)> Objects = new();
        }

        private ReadSections? _sections;
        private ReadSections Sections => _sections ??
            throw new InvalidOperationException("Read the HKX packfile sections before reading their contents.");
        private int _readInProgress;
        private FingerprintCapture? _fingerprints;
        private Dictionary<PackFileObjectLocation, IHavokObject>? _objectLocations;
        private uint _definitionOffset;
        private string _inlinePath = "";
        private (IncrementalHash? Hash, uint BodyStart) _objectFingerprint;
        private HashSet<int>? _transformOffsets;
        private LayoutCapture? _layoutCapture;
        private int _objectDepth;

        /// \brief The deepest standalone object first visited during the most recent binary read, with its section-relative offset.
        /// \details Reading a root or a disconnected component starts at level 1. Previously visited objects do not deepen the read.
        public (int Level, string ClassName, uint Offset)? DeepestObject { get; private set; }

        /// \brief The active packfile header, available after its sections have been read.
        public HKXHeader? _header;
        internal HKXHeader Header => _header ??
            throw new InvalidOperationException("Read the HKX packfile header before reading its contents.");

        private (string ClassName, uint Offset)? _validationObject;
        private Action<long, int, ulong>? _proposeRepair;

        private enum FingerprintPart : byte
        {
            ClassName,
            Signature,
            Body,
            Array,
            String,
            NullPointer,
            LocalPointer,
            GlobalPointer,
            InlineArray,
            InlineReference
        }

        /// \brief Frames the serialized byte ranges and pointer destinations observed in reader traversal order.
        private void AppendFingerprintPart(FingerprintPart part, ReadOnlySpan<byte> data = default)
        {
            if (_objectFingerprint.Hash is not { } hash)
                return;

            Span<byte> header = stackalloc byte[5];
            header[0] = (byte)part;
            BinaryPrimitives.WriteInt32LittleEndian(header[1..], data.Length);
            hash.AppendData(header);
            hash.AppendData(data);
        }

        private void AppendFingerprintBytes(FingerprintPart part, uint start, long end)
        {
            if (_objectFingerprint.Hash is not null)
                AppendFingerprintPart(part, Sections.Data.SectionData.AsSpan((int)start, checked((int)(end - start))));
        }

        /// \brief Reads and fingerprints an object using its own payload and references to its immediate children.
        /// \param splitParentBody Whether the child occupies bytes in the parent's contiguous body.
        private void ReadObjectBody(BinaryReaderEx br, IHavokObject obj, PackFileObjectLocation location, bool splitParentBody = false)
        {
            _objectLocations?.Add(location, obj);
            if (_fingerprints is not { } capture)
            {
                obj.Read(this, br);
                return;
            }

            string id = capture.GetId(location);
            if (location.InlinePath.Length != 0)
            {
                if (splitParentBody)
                    AppendFingerprintBytes(FingerprintPart.Body, _objectFingerprint.BodyStart, location.Offset);

                if (!PackFile.TryParseObjectId(id, out var uuid))
                    throw new InvalidDataException($"Invalid HKX object UUID '{id}'.");
                Span<byte> reference = stackalloc byte[16];
                uuid.TryWriteBytes(reference, bigEndian: true, out _);
                AppendFingerprintPart(FingerprintPart.InlineReference, reference);
            }

            var previousFingerprint = _objectFingerprint;
            using var fingerprint = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            _objectFingerprint = (fingerprint, location.Offset);
            try
            {
                AppendFingerprintPart(FingerprintPart.ClassName, Encoding.ASCII.GetBytes(obj.GetType().Name));
                Span<byte> signature = stackalloc byte[sizeof(uint)];
                BinaryPrimitives.WriteUInt32LittleEndian(signature, obj.Signature);
                AppendFingerprintPart(FingerprintPart.Signature, signature);

                obj.Read(this, br);
                AppendFingerprintBytes(FingerprintPart.Body, _objectFingerprint.BodyStart, br.Position);
                Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
                fingerprint.GetHashAndReset(digest);
                capture.Objects.Add(location, (obj, id, Convert.ToHexStringLower(digest)));
            }
            finally
            {
                _objectFingerprint = previousFingerprint;
            }

            // The parent resumes after the child's bytes. Its digest already includes the child's UUID.
            if (splitParentBody)
                _objectFingerprint.BodyStart = checked((uint)br.Position);
        }

        private IHavokObject ConstructVirtualClass(BinaryReaderEx br, uint offset,
            (uint Slot, System.Type ExpectedType)? pointer = null)
        {
            if (Sections.Objects.TryGetValue(offset, out var existing))
            {
                RequireCompatibleType(existing.GetType(), offset, pointer);
                return existing;
            }

            var className = GetVirtualClassName(offset);
            return ReadVirtualClass(br, offset, className, pointer);
        }

        private HKXClassName GetVirtualClassName(uint offset)
        {
            var sections = Sections;
            var dataSection = sections.Data;
            if (!dataSection._virtualMap.TryGetValue(offset, out var fixup)
                || fixup.DstSectionIndex != sections.Class.SectionID
                || !sections.ClassNames.OffsetClassNamesMap.TryGetValue(fixup.Dst, out var className))
                throw new InvalidDataException($"Object at {dataSection.SectionTag}+0x{offset:X} has no valid class-name virtual fixup.");
            return className;
        }

        private System.Type GetHavokClassType(BinaryReaderEx br, uint offset, string className)
        {
            bool validate = br.ValidationIssue is not null;
            string typeName = $"HKX3.{className}";
            var hkClass = validate ? typeof(IHavokObject).Assembly.GetType(typeName) : System.Type.GetType(typeName);
            if (validate && (hkClass is null || hkClass.IsAbstract || !typeof(IHavokObject).IsAssignableFrom(hkClass)
                || hkClass.GetConstructor(System.Type.EmptyTypes) is null))
            {
                var dataSection = Sections.Data;
                throw new NotSupportedException($"Unsupported Havok class '{className}' at {dataSection.SectionTag}+0x{offset:X} (file offset 0x{(long)dataSection.AbsoluteDataStart + offset:X}).");
            }
            return hkClass ?? throw new Exception($@"Havok class type '{className}' not found!");
        }

        private void RequireCompatibleType(System.Type actualType, uint offset, (uint Slot, System.Type ExpectedType)? pointer)
        {
            if (pointer is { } reference && !reference.ExpectedType.IsAssignableFrom(actualType))
                throw PointerError(reference.Slot,
                    $"expects '{reference.ExpectedType.Name}' but refers to '{actualType.Name}' at 0x{offset:X}");
        }

        /// \brief Constructs a standalone object, registering it before reading fields that can link back to it.
        private IHavokObject ReadVirtualClass(BinaryReaderEx br, uint offset, HKXClassName className,
            (uint Slot, System.Type ExpectedType)? pointer)
        {
            var dataSection = Sections.Data;
            var hkClassName = className.ClassName;
            int depth = _objectDepth + 1;
            if (!HKXGraphDepth.CanEnter(depth))
                throw new HKXObjectDepthException(depth,
                    $"'{hkClassName}' at {dataSection.SectionTag}+0x{offset:X} (file offset 0x{(long)dataSection.AbsoluteDataStart + offset:X})");

            bool validate = br.ValidationIssue is not null;
            var hkClass = GetHavokClassType(br, offset, hkClassName);
            RequireCompatibleType(hkClass, offset, pointer);
            if (Activator.CreateInstance(hkClass) is not IHavokObject ret)
                throw new InvalidDataException($"Havok class '{hkClassName}' did not produce a Havok object.");

            ret.Signature = className.Signature;
            // Register the instance before reading fields so cyclic references resolve to it.
            Sections.Objects.Add(offset, ret);
            uint previousDefinitionOffset = _definitionOffset;
            string previousInlinePath = _inlinePath;
            br.StepIn(offset);
            var previousValidationObject = _validationObject;
            if (validate)
                _validationObject = (hkClassName, offset);
            try
            {
                _objectDepth = depth;
                if (depth > (DeepestObject?.Level ?? 0))
                    DeepestObject = (depth, hkClassName, offset);

                _definitionOffset = offset;
                _inlinePath = "";
                ReadObjectBody(br, ret, new PackFileObjectLocation(offset, "", offset));
                _layoutCapture?.PreserveTrailingPadding(br, 16);
                if (validate && br.Position > br.Length)
                    throw new InvalidDataException($"Object '{hkClassName}' at {dataSection.SectionTag}+0x{offset:X} extends past the data section.");
            }
            catch (EndOfStreamException error) when (validate)
            {
                throw new InvalidDataException($"Object '{hkClassName}' at {dataSection.SectionTag}+0x{offset:X} (file offset 0x{(long)dataSection.AbsoluteDataStart + offset:X}) is truncated.", error);
            }
            catch (NotImplementedException error) when (validate)
            {
                throw new NotSupportedException($"Unsupported layout for '{hkClassName}' at {dataSection.SectionTag}+0x{offset:X} (file offset 0x{(long)dataSection.AbsoluteDataStart + offset:X}): {error.Message}", error);
            }
            finally
            {
                _objectDepth = depth - 1;
                if (validate)
                    _validationObject = previousValidationObject;
                _definitionOffset = previousDefinitionOffset;
                _inlinePath = previousInlinePath;
                br.StepOut();
            }

            return ret;
        }

        /// \brief Reads the header and sections for one packfile before replacing the active section state.
        /// \details Retains the section state for subsequent low-level model reads on this reader.
        /// \throws HKXUnsupportedFormatException If the input uses an unsupported binary format, layout, or section content.
        /// \throws InvalidOperationException If another packfile read is in progress on this reader.
        public void DeserializePartially(BinaryReaderEx br)
        {
            BeginRead();
            try
            {
                ReadPackFileSections(br);
            }
            finally
            {
                Volatile.Write(ref _readInProgress, 0);
            }
        }

        private void BeginRead()
        {
            if (Interlocked.CompareExchange(ref _readInProgress, 1, 0) != 0)
                throw new InvalidOperationException("A packfile read is already in progress on this reader.");
        }

        private void ReadPackFileSections(BinaryReaderEx br)
        {
            _objectDepth = 0;
            DeepestObject = null;
            var header = new HKXHeader(br);
            br.Position = 0x40 + Math.Max(0, (int)header.SectionOffset);
            var classSection = new HKXSection(br, header.ContentsVersionString, 0, "__classnames__");
            var typeSection = new HKXSection(br, header.ContentsVersionString, 1, "__types__");
            var dataSection = new HKXSection(br, header.ContentsVersionString, 2, "__data__");
            HKXSection[] sections = { classSection, typeSection, dataSection };
            HKXSection.ValidateSectionBoundaries(sections, br.Position, br.Length);
            foreach (var section in sections)
                section.ReadContents(br);

            var classNames = classSection.ReadClassnames(br);
            Action<long, uint>? repairUInt32 = _proposeRepair is { } proposeRepair
                ? (offset, value) => proposeRepair(offset, sizeof(uint), value)
                : null;
            HKXSection.ValidatePackFileFixups(header, classNames, sections, dataSection, br.ValidationIssue, repairUInt32);
            var sectionState = new ReadSections(classSection, typeSection, dataSection, classNames);
            _header = header;
            _sections = sectionState;
        }

        /// \brief Reads and validates every definition and optionally collects those unreachable from the root.
        private IHavokObject ReadPackFileDefinitions(BinaryReaderEx br, bool retainDisconnectedDefinitions,
            out IHavokObject[]? importedDisconnected)
        {
            ReadPackFileSections(br);

            var br2 = CreateDataReader(br, out uint rootOffset);
            var root = ConstructVirtualClass(br2, rootOffset);
            var sections = Sections;
            var objects = sections.Objects;
            var dataSection = sections.Data;
            var reachableOffsets = retainDisconnectedDefinitions && objects.Count < dataSection.VirtualFixups.Count
                ? new HashSet<uint>(objects.Keys) : null;
            foreach (uint offset in dataSection._virtualMap.Keys)
            {
                if (offset >= dataSection.SectionData.Length)
                    throw new InvalidDataException($"Object at {dataSection.SectionTag}+0x{offset:X} is outside the section.");
                ConstructVirtualClass(br2, offset);
            }
            ValidateRepresentedFixups();
            importedDisconnected = reachableOffsets is null ? null : objects
                .Where(entry => !reachableOffsets.Contains(entry.Key)).Select(entry => entry.Value).ToArray();
            return root;
        }

        private BinaryReaderEx CreateDataReader(BinaryReaderEx source, out uint rootOffset)
        {
            var header = Header;
            var dataSection = Sections.Data;
            int contentsOffset = header.ContentsSectionOffset;
            if (header.ContentsSectionIndex != dataSection.SectionID
                || contentsOffset < 0 || contentsOffset >= dataSection.SectionData.Length)
                throw new InvalidDataException($"Invalid HKX root location in section {header.ContentsSectionIndex} at offset 0x{contentsOffset:X}.");
            rootOffset = (uint)contentsOffset;

            var reader = new BinaryReaderEx(header.Endian == 0, header.PointerSize == 8, dataSection.SectionData);
            _layoutCapture?.Attach(reader, dataSection);
            if (source.ValidationIssue is { } report)
            {
                reader.ValidationIssue = (offset, issue, message) =>
                {
                    string location = $"{dataSection.SectionTag}+0x{offset:X}";
                    if (_validationObject is { } owner)
                        location += $" in {owner.ClassName} at {dataSection.SectionTag}+0x{owner.Offset:X}";
                    report((long)dataSection.AbsoluteDataStart + offset, issue, $"{location}: {message}");
                };
            }
            if (_proposeRepair is { } proposeRepair)
                reader.ProposeRepair = (offset, width, bits) =>
                    proposeRepair((long)dataSection.AbsoluteDataStart + offset, width, bits);
            return reader;
        }

        private void ValidateRepresentedFixups()
        {
            var sections = Sections;
            var dataSection = sections.Data;
            foreach (var fixup in dataSection.LocalFixups)
                if (!sections.RepresentedLocalFixups.Contains(fixup.Src))
                    throw new InvalidDataException($"Unrepresented local HKX fixup for __data__+0x{fixup.Src:X} at file offset 0x{fixup.FileOffset:X}.");
            foreach (var fixup in dataSection.GlobalFixups)
                if (!sections.RepresentedGlobalFixups.Contains(fixup.Src))
                    throw new InvalidDataException($"Unrepresented global HKX fixup for __data__+0x{fixup.Src:X} at file offset 0x{fixup.FileOffset:X}.");
        }

        /// \brief Reads the packfile and verifies that its original binary can be reproduced.
        /// \throws InvalidDataException If an object reference points to an incompatible Havok class.
        /// \throws HKXUnsupportedFormatException If unmodeled content would change on serialization.
        /// \throws HKXObjectDepthException If the graph is too deep to read safely.
        /// \throws InvalidOperationException If another packfile read is in progress on this reader.
        public PackFile Deserialize(BinaryReaderEx br)
        {
            return Deserialize(br, null, null);
        }

        /// \brief Verifies an editable binary snapshot and retains its layout baseline.
        internal PackFile DeserializeWithLayout(BinaryReaderEx br)
        {
            var pack = Deserialize(br, null, null, captureBinaryLayout: true);
            pack.BindCapturedBinaryLayout();
            return pack;
        }

        /// \brief Reads the emitted packfile and restores the UUIDs supplied by its writer.
        /// \param sourceIds Location and UUID map from the writer of this exact snapshot.
        /// \param captureBinaryLayout Whether to retain a layout baseline bound to the supplied UUIDs.
        /// \throws InvalidDataException If a decoded object has no matching source location or the UUIDs conflict.
        internal PackFile DeserializeWithObjectIds(BinaryReaderEx br, IReadOnlyDictionary<PackFileObjectLocation, string> sourceIds,
            bool captureBinaryLayout = false)
        {
            var locations = new Dictionary<PackFileObjectLocation, IHavokObject>();
            var pack = Deserialize(br, locations, null, captureBinaryLayout);
            if (locations.Count != sourceIds.Count)
                throw new InvalidDataException($"The emitted HKX has {locations.Count} object locations, but its UUID map has {sourceIds.Count}.");

            foreach (var (location, obj) in locations)
            {
                if (!sourceIds.TryGetValue(location, out var id))
                    throw new InvalidDataException($"The emitted HKX object at __data__+0x{location.Offset:X} " +
                        $"in definition __data__+0x{location.DefinitionOffset:X}, path '{location.InlinePath}', has no source UUID.");
                pack.SetObjectId(obj, id);
            }

            pack.BindCapturedBinaryLayout();
            return pack;
        }

        /// \brief Reads every object and its version 3 fingerprint using provisional UUIDs for inline references.
        /// \details The caller validates the full set of fingerprints before installing any UUID in the packfile.
        internal PackFile DeserializeWithFingerprints(BinaryReaderEx br, Func<PackFileObjectLocation, string> getId,
            out IReadOnlyDictionary<PackFileObjectLocation, (IHavokObject Object, string Id, string Fingerprint)> objects,
            bool captureBinaryLayout = false)
        {
            var fingerprints = new FingerprintCapture(getId);
            var pack = Deserialize(br, null, fingerprints, captureBinaryLayout);
            objects = fingerprints.Objects;
            return pack;
        }

        private PackFile Deserialize(BinaryReaderEx br, Dictionary<PackFileObjectLocation, IHavokObject>? objectLocations,
            FingerprintCapture? fingerprints, bool captureBinaryLayout = false,
            Action<long, string>? reportSkeletonMappings = null)
        {
            BeginRead();
            var previousSections = _sections;
            try
            {
                _fingerprints = fingerprints;
                _objectLocations = objectLocations;
                var capture = new LayoutCapture();
                _layoutCapture = capture;
                var root = ReadPackFileDefinitions(br, retainDisconnectedDefinitions: true, out var importedDisconnected);

                var sections = Sections;
                var stringStorage = capture.CaptureStringStorage(sections.Data);
                var layout = PackFileLayout.Capture(Header, sections.Class, sections.Types, sections.Data,
                    capture.PreservedBytes, capture.StringFieldOffsets, capture.EmptyArrayFixups, stringStorage);
                var pack = new PackFile(Header, root, sections.Objects, importedDisconnected, layout);
                VerifyOriginalBytes(br.Stream, pack, captureBinaryLayout);
                if (reportSkeletonMappings is not null)
                {
                    foreach (var (offset, definition) in sections.Objects)
                    {
                        if (definition is hkaSkeletonMapper mapper)
                            SkeletonMappingDiagnostics.ReportMultipleSources(mapper.m_mapping, message =>
                                reportSkeletonMappings((long)sections.Data.AbsoluteDataStart + offset, message));
                    }
                }
                return pack;
            }
            finally
            {
                // Preserve explicitly staged sections if the full read failed before replacing them.
                if (!ReferenceEquals(_sections, previousSections))
                    _sections = null;
                _fingerprints = null;
                _objectLocations = null;
                _layoutCapture = null;
                Volatile.Write(ref _readInProgress, 0);
            }
        }

        /// \brief Compares the untouched pack with the same writer used for binary conversion.
        /// \details An edit baseline captures the emitted layout only after the replay matches the source bytes.
        private static void VerifyOriginalBytes(Stream source, PackFile pack, bool captureBinaryLayout)
        {
            if (source.Length > Array.MaxLength)
                throw new HKXUnsupportedFormatException("The HKX packfile exceeds the maximum length supported for binary verification.");

            using var written = new MemoryStream();
            PackFileLayoutCapture? capturedLayout = null;
            if (captureBinaryLayout)
                capturedLayout = new PackFileSerializer().SerializeAndCaptureLayout(pack, new BinaryWriterEx(written));
            else
                Util.WriteHKX(pack, written);
            var generated = written.GetBuffer().AsSpan(0, checked((int)written.Length));
            long originalPosition = source.Position;
            try
            {
                source.Position = 0;
                Span<byte> buffer = stackalloc byte[4096];
                int commonLength = (int)Math.Min(source.Length, generated.Length);
                for (int offset = 0; offset < commonLength;)
                {
                    int count = Math.Min(buffer.Length, commonLength - offset);
                    var original = buffer[..count];
                    source.ReadExactly(original);
                    int equalLength = original.CommonPrefixLength(generated.Slice(offset, count));
                    if (equalLength < count)
                        throw UnreproducibleByte(offset + equalLength);
                    offset += count;
                }

                if (source.Length != generated.Length)
                    throw UnreproducibleByte(commonLength);

                pack.CapturedBinaryLayout = capturedLayout;
            }
            finally
            {
                source.Position = originalPosition;
            }

            static HKXUnsupportedFormatException UnreproducibleByte(int offset) =>
                new($"HKX cannot be reproduced without changes at file offset 0x{offset:X}.");
        }

        /// \brief Checks all definitions and reports each value issue once at its physical file offset.
        /// \param checkSkeletonMappings Also reports competing simple mapper sources as structural findings.
        internal static PackFile ValidatePackFile(Stream input, Action<HKXIssueKind, string> report,
            bool checkSkeletonMappings = false, bool captureBinaryLayout = false)
        {
            var reported = new HashSet<(long Offset, HKXIssueKind Kind)>();
            var reader = new BinaryReaderEx(input)
            {
                ValidationIssue = (offset, kind, message) =>
                {
                    if (reported.Add((offset, kind)))
                        report(kind, $"File offset 0x{offset:X}: {message}");
                }
            };
            var pack = new PackFileDeserializer().Deserialize(reader, null, null, captureBinaryLayout,
                checkSkeletonMappings
                    ? (offset, message) => report(HKXIssueKind.Structure, $"File offset 0x{offset:X}: {message}")
                    : null);
            if (captureBinaryLayout)
                pack.BindCapturedBinaryLayout();
            return pack;
        }

        /// \brief Normalizes stored TYPE_TRANSFORM W components and global fixup order in the original layout.
        internal static byte[] ReadSanitizedPackFile(Stream input)
        {
            using var binary = new MemoryStream();
            input.CopyTo(binary);
            binary.Position = 0;

            var offsets = new HashSet<int>();
            var deserializer = new PackFileDeserializer { _transformOffsets = offsets };
            deserializer.ReadPackFileDefinitions(new BinaryReaderEx(binary), retainDisconnectedDefinitions: false, out _);
            deserializer.NormalizeTransformsAndFixups(binary);
            return binary.ToArray();
        }

        /// \brief Returns a validated and repaired copy of the input snapshot.
        internal static byte[] ReadRepairedPackFile(Stream input, bool autoCorrect)
        {
            using var binary = new MemoryStream();
            input.CopyTo(binary);
            RepairStagedPackFile(binary, autoCorrect);
            return binary.ToArray();
        }

        /// \brief Repairs a private staging stream in place and validates the resulting bytes.
        internal static void RepairStagedPackFile(Stream binary, bool autoCorrect, bool removeMismappings = false)
        {
            binary.Position = 0;

            var repairs = new List<(long Offset, int Width, ulong Bits)>();
            var deserializer = new PackFileDeserializer
            {
                _transformOffsets = new HashSet<int>(),
                _proposeRepair = (offset, width, bits) => repairs.Add((offset, width, bits))
            };
            var reader = new BinaryReaderEx(binary)
            {
                ValidationIssue = (offset, kind, message) =>
                {
                    if (!autoCorrect && kind is (HKXIssueKind.NaN or HKXIssueKind.Infinity or HKXIssueKind.String))
                        throw new InvalidDataException($"Lossy correction requires --auto-correct. File offset 0x{offset:X}: {message}");
                }
            };
            deserializer.ReadPackFileDefinitions(reader, retainDisconnectedDefinitions: false, out _);

            ApplyRepairs(binary, repairs, deserializer.Header.Endian == 0);
            deserializer.NormalizeTransformsAndFixups(binary);

            var pack = ValidateRepairedPackFile(binary, captureBinaryLayout: removeMismappings);
            if (removeMismappings && SkeletonMappingDiagnostics.RemoveCrossedRows(pack.SortedObjects.OfType<hkaSkeletonMapper>()))
            {
                using var rebuilt = new MemoryStream();
                Util.WriteHKX(pack, rebuilt);
                ValidateRepairedPackFile(rebuilt);
                rebuilt.CopyTo(binary);
                binary.SetLength(rebuilt.Length);
            }
            binary.Position = 0;
        }

        /// \brief Validates a staged repair and rewinds it for publication or further editing.
        private static PackFile ValidateRepairedPackFile(Stream binary, bool captureBinaryLayout = false)
        {
            binary.Position = 0;
            int remaining = 0;
            string? firstIssue = null;
            var pack = ValidatePackFile(binary, (_, message) =>
            {
                firstIssue ??= message;
                remaining++;
            }, captureBinaryLayout: captureBinaryLayout);
            if (remaining != 0)
                throw new InvalidDataException($"Sanitized HKX would still have {remaining} issue(s). {firstIssue}");

            binary.Position = 0;
            return pack;
        }

        /// \brief Applies width-preserving repairs, rejecting incompatible changes to an overlapping byte.
        private static void ApplyRepairs(Stream binary, List<(long Offset, int Width, ulong Bits)> repairs, bool bigEndian)
        {
            long length = binary.Length;
            var replacements = new Dictionary<long, byte>();
            foreach (var (offset, width, bits) in repairs)
            {
                if (offset < 0 || width > length - offset)
                    throw new InvalidDataException($"A repair at file offset 0x{offset:X} would extend beyond the packfile.");
                for (int i = 0; i < width; i++)
                {
                    long index = offset + i;
                    int shift = (bigEndian ? width - i - 1 : i) * 8;
                    byte value = (byte)(bits >> shift);
                    if (!replacements.TryAdd(index, value) && replacements[index] != value)
                        throw new InvalidDataException($"Repairs disagree at file offset 0x{index:X}.");
                }
            }
            long nextOffset = -1;
            foreach (var (index, value) in replacements)
            {
                if (index != nextOffset)
                    binary.Position = index;
                binary.WriteByte(value);
                nextOffset = index + 1;
            }
        }

        private const int TransformWidth = 4;
        private const int TransformFourthColumn = TransformWidth - 1;

        private static int TransformFourthComponentOffset(int row) =>
            (row * TransformWidth + TransformFourthColumn) * sizeof(float);

        /// \brief Normalizes known W lanes and sorts existing global fixup records in place.
        private void NormalizeTransformsAndFixups(Stream binary)
        {
            var data = Sections.Data;
            bool bigEndian = Header.Endian == 0;
            Span<byte> transform = stackalloc byte[TransformWidth * TransformWidth * sizeof(float)];
            var defaults = HavokTransformW.Defaults;
            Span<byte> canonicalW = stackalloc byte[defaults.Length * sizeof(float)];
            for (int row = 0; row < defaults.Length; row++)
            {
                var component = canonicalW.Slice(row * sizeof(float), sizeof(float));
                if (bigEndian)
                    BinaryPrimitives.WriteSingleBigEndian(component, defaults[row]);
                else
                    BinaryPrimitives.WriteSingleLittleEndian(component, defaults[row]);
            }

            foreach (int offset in _transformOffsets!)
            {
                long position = (long)data.AbsoluteDataStart + offset;
                binary.Position = position;
                binary.ReadExactly(transform);

                bool changed = false;
                for (int row = 0; row < defaults.Length; row++)
                {
                    var component = transform.Slice(TransformFourthComponentOffset(row), sizeof(float));
                    var expected = canonicalW.Slice(row * sizeof(float), sizeof(float));
                    if (component.SequenceEqual(expected))
                        continue;

                    expected.CopyTo(component);
                    changed = true;
                }
                if (!changed)
                    continue;

                binary.Position = position;
                binary.Write(transform);
            }

            var writer = new BinaryWriterEx(binary) { BigEndian = bigEndian };
            data.SortStoredGlobalFixups(writer);
        }
        
        #region Read methods

        private void PadToPointerSizeIfPaddingOption(BinaryReaderEx br)
        {
            var header = Header;
            if (header.PaddingOption == 1) br.Pad(header.PointerSize);
        }

        /// \brief Reads the zero word and checks the relocation tables for its section-relative offset.
        private (uint Offset, LocalFixup? Local, GlobalFixup? Global) ReadPointerSlot(BinaryReaderEx br)
        {
            var dataSection = Sections.Data;
            PadToPointerSizeIfPaddingOption(br);
            var offset = checked((uint)br.Position);
            br.AssertUSize(0);

            dataSection._localMap.TryGetValue(offset, out var local);
            dataSection._globalMap.TryGetValue(offset, out var global);
            if (local is not null && global is not null)
                throw PointerError(offset, "has both local and global fixups");

            if (_objectFingerprint.Hash is not null)
            {
                if (global is not null)
                {
                    Span<byte> destination = stackalloc byte[2 * sizeof(uint)];
                    BinaryPrimitives.WriteUInt32LittleEndian(destination, global.DstSectionIndex);
                    BinaryPrimitives.WriteUInt32LittleEndian(destination[sizeof(uint)..], global.Dst);
                    AppendFingerprintPart(FingerprintPart.GlobalPointer, destination);
                }
                else
                {
                    AppendFingerprintPart(local is not null ? FingerprintPart.LocalPointer : FingerprintPart.NullPointer);
                }
            }
            return (offset, local, global);
        }

        private InvalidDataException PointerError(uint offset, string detail)
        {
            var dataSection = Sections.Data;
            return new InvalidDataException($"Pointer slot {dataSection.SectionTag}+0x{offset:X} " +
                $"(file offset 0x{(long)dataSection.AbsoluteDataStart + offset:X}) {detail}.");
        }

        public void ReadEmptyPointer(BinaryReaderEx br)
        {
            var (offset, local, global) = ReadPointerSlot(br);
            if (local is not null)
                throw PointerError(offset, "must be empty but has a local fixup");
            if (global is not null)
                throw PointerError(offset, "must be empty but has a global fixup");
        }

        public void ReadEmptyArray(BinaryReaderEx br)
        {
            ReadEmptyPointer(br);
            br.AssertUInt32(0);
            br.AssertUInt32(0x8000_0000);
        }

        /// \brief Validates mixed ignored pointer and array slots in serialization order.
        internal void ReadIgnoredSlots(BinaryReaderEx br, ReadOnlySpan<(string Name, bool IsArray)> slots)
        {
            foreach (var (_, isArray) in slots)
            {
                if (isArray)
                    ReadEmptyArray(br);
                else
                    ReadEmptyPointer(br);
            }
        }

        private LocalFixup? ReadLocalPointer(BinaryReaderEx br, out uint offset)
        {
            var (source, local, global) = ReadPointerSlot(br);
            offset = source;
            if (global is not null)
                throw PointerError(offset, "expects a local fixup but has a global fixup");
            if (local is not null && local.Dst >= Sections.Data.SectionData.Length)
                throw PointerError(offset, $"has a local fixup outside the section at 0x{local.Dst:X}");
            return local;
        }

        private List<T> ReadArrayBase<T>(Func<BinaryReaderEx, T> readElement, BinaryReaderEx br, bool inlineObjects = false) =>
            ReadArrayPayload(br, (reader, count) =>
            {
                var result = new List<T>();
                for (uint i = 0; i < count; i++)
                    result.Add(readElement(reader));
                return result;
            }, static () => new List<T>(), inlineObjects: inlineObjects);

        /// \brief Resolves the array storage and records its alignment and fixup after reading the payload.
        /// \param rawByteCountLimit For one-byte elements, bounds the count by both available data and the backing array's limit.
        /// \param inlineObjects Hashes an inline object array as its element count and ordered UUID references.
        private TResult ReadArrayPayload<TResult>(BinaryReaderEx br, Func<BinaryReaderEx, uint, TResult> readPayload,
            Func<TResult> createEmpty, int? rawByteCountLimit = null, bool inlineObjects = false)
        {
            var fixup = ReadLocalPointer(br, out var offset);
            var size = br.ReadUInt32();
            br.AssertUInt32(size | 0x8000_0000); // Capacity and flags
            if (inlineObjects && fixup is not null && _objectFingerprint.Hash is not null)
            {
                Span<byte> count = stackalloc byte[sizeof(uint)];
                BinaryPrimitives.WriteUInt32LittleEndian(count, size);
                AppendFingerprintPart(FingerprintPart.InlineArray, count);
            }
            if (size == 0)
            {
                if (fixup is not null)
                {
                    _layoutCapture?.EmptyArrayFixups.TryAdd(fixup.Src, fixup.Dst);
                    Sections.RepresentedLocalFixups.Add(fixup.Src);
                    if (!inlineObjects)
                        AppendFingerprintPart(FingerprintPart.Array);
                }
                return createEmpty();
            }
            if (fixup is null)
                throw PointerError(offset, "has a nonempty array with no local storage fixup");
            if ((br.ValidationIssue is not null || rawByteCountLimit is not null) && size > br.Length - fixup.Dst)
                throw PointerError(offset, $"has an array count of {size} exceeding the bytes available at 0x{fixup.Dst:X}");
            if (rawByteCountLimit is int limit && size > limit)
                throw PointerError(offset, $"has an array count of {size} exceeding the maximum array length");

            br.StepIn(fixup.Dst);
            try
            {
                var result = readPayload(br, size);
                _layoutCapture?.PreserveTrailingPadding(br, 16);
                if (br.ValidationIssue is not null && br.Position > br.Length)
                    throw PointerError(offset, "has array data extending past the data section");
                if (!inlineObjects)
                    AppendFingerprintBytes(FingerprintPart.Array, fixup.Dst, br.Position);
                Sections.RepresentedLocalFixups.Add(fixup.Src);
                return result;
            }
            finally
            {
                br.StepOut();
            }
        }

        /// \brief Fills the list's storage directly for signed and unsigned one-byte elements.
        private static List<T> ReadRawBytes<T>(BinaryReaderEx br, uint count) where T : struct
        {
            int length = checked((int)count);
            var result = new List<T>(length);
            CollectionsMarshal.SetCount(result, length);
            br.Stream.ReadExactly(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(result)));
            return result;
        }

        /// \brief Reads an inline scalar, recording its codec's starting position when capturing locations.
        internal void ReadInlineObject(BinaryReaderEx br, IHavokObject value, string fieldName, int? index = null,
            bool occupiesParentBody = true)
        {
            if (_objectLocations is null && _fingerprints is null)
            {
                value.Read(this, br);
                return;
            }

            string parent = _inlinePath;
            string path = PackFileObjectLocation.AppendInlinePath(parent, fieldName, index);
            _inlinePath = path;
            try
            {
                var location = new PackFileObjectLocation(_definitionOffset, path, checked((uint)br.Position));
                ReadObjectBody(br, value, location, splitParentBody: occupiesParentBody);
            }
            finally
            {
                _inlinePath = parent;
            }
        }

        internal List<T> ReadClassArray<T>(BinaryReaderEx br, string fieldName) where T : IHavokObject, new()
        {
            int index = 0;
            return ReadArrayBase(_br =>
            {
                var cls = new T();
                ReadInlineObject(_br, cls, fieldName, index++, occupiesParentBody: false);
                return cls;
            }, br, inlineObjects: true);
        }

        /// \brief Returns a null object reference when the pointer has no fixup.
        /// \throws InvalidDataException If the fixup is invalid or targets an incompatible Havok class.
        public T? ReadClassPointer<T>(BinaryReaderEx br) where T : IHavokObject
        {
            var (offset, local, global) = ReadPointerSlot(br);
            if (local is not null)
                throw PointerError(offset, "expects a global fixup but has a local fixup");
            if (global is null)
                return default;
            var dataSection = Sections.Data;
            if (global.DstSectionIndex != dataSection.SectionID)
                throw PointerError(offset, $"references unsupported section {global.DstSectionIndex} at 0x{global.Dst:X}");
            if (global.Dst >= dataSection.SectionData.Length || !dataSection._virtualMap.ContainsKey(global.Dst))
                throw PointerError(offset, $"does not reference an object definition at 0x{global.Dst:X}");

            var target = (T)ConstructVirtualClass(br, global.Dst, (offset, typeof(T)));
            Sections.RepresentedGlobalFixups.Add(global.Src);
            return target;
        }

        /// \brief Reads object references in order, including null entries.
        public List<T?> ReadClassPointerArray<T>(BinaryReaderEx br) where T : IHavokObject
        {
            return ReadArrayBase(ReadClassPointer<T>, br);
        }

        /// \brief Returns null when the string pointer has no fixup and preserves a stored empty string.
        public string? ReadStringPointer(BinaryReaderEx br) => ReadStringPointer(br, 16);

        private string? ReadStringPointer(BinaryReaderEx br, int padding)
        {
            var fixup = ReadLocalPointer(br, out _);
            if (fixup is null)
                return null;

            br.StepIn(fixup.Dst);
            try
            {
                var value = br.ReadASCII();
                _layoutCapture?.RecordString(fixup, checked((int)br.Position), padding);
                AppendFingerprintBytes(FingerprintPart.String, fixup.Dst, br.Position);
                Sections.RepresentedLocalFixups.Add(fixup.Src);
                return value;
            }
            finally
            {
                br.StepOut();
            }
        }

        public List<string?> ReadStringPointerArray(BinaryReaderEx br)
        {
            int firstString = _layoutCapture?.StringCount ?? 0;
            var strings = ReadArrayBase(reader => ReadStringPointer(reader, 2), br);
            _layoutCapture?.MarkStringArrayEnd(firstString);
            return strings;
        }

        /// \brief A C-string pointer uses the same NUL-terminated storage as a string pointer.
        public string? ReadCString(BinaryReaderEx br) => ReadStringPointer(br);

        public List<string?> ReadCStringArray(BinaryReaderEx br) => ReadStringPointerArray(br);

        public byte ReadByte(BinaryReaderEx br)
        {
            return br.ReadByte();
        }

        public List<byte> ReadByteArray(BinaryReaderEx br)
        {
            return ReadArrayPayload(br, ReadRawBytes<byte>, static () => new List<byte>(), rawByteCountLimit: Array.MaxLength);
        }

        /// \brief Reads into private byte storage and transfers ownership to the immutable result.
        internal ImmutableArray<byte> ReadImmutableByteArray(BinaryReaderEx br) =>
            ReadArrayPayload(br, static (reader, count) =>
            {
                var storage = new byte[count];
                reader.Stream.ReadExactly(storage);
                return ImmutableCollectionsMarshal.AsImmutableArray(storage);
            }, static () => ImmutableArray<byte>.Empty, rawByteCountLimit: Array.MaxLength);

        public sbyte ReadSByte(BinaryReaderEx br)
        {
            return br.ReadSByte();
        }

        public List<sbyte> ReadSByteArray(BinaryReaderEx br)
        {
            return ReadArrayPayload(br, ReadRawBytes<sbyte>, static () => new List<sbyte>(), rawByteCountLimit: Array.MaxLength);
        }

        public ushort ReadUInt16(BinaryReaderEx br)
        {
            return br.ReadUInt16();
        }

        public List<ushort> ReadUInt16Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt16, br);
        }


        public short ReadInt16(BinaryReaderEx br)
        {
            return br.ReadInt16();
        }

        public List<short> ReadInt16Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt16, br);
        }

        public uint ReadUInt32(BinaryReaderEx br)
        {
            return br.ReadUInt32();
        }

        public List<uint> ReadUInt32Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt32, br);
        }

        /// \brief Reads into private integer storage and transfers ownership to the immutable result.
        internal ImmutableArray<uint> ReadImmutableUInt32Array(BinaryReaderEx br) =>
            ReadArrayPayload(br, static (reader, count) =>
            {
                if (count > (reader.Length - reader.Position) / sizeof(uint))
                    throw new EndOfStreamException();

                var storage = new uint[count];
                for (int i = 0; i < storage.Length; i++)
                    storage[i] = reader.ReadUInt32();
                return ImmutableCollectionsMarshal.AsImmutableArray(storage);
            }, static () => ImmutableArray<uint>.Empty);

        public int ReadInt32(BinaryReaderEx br)
        {
            return br.ReadInt32();
        }

        public List<int> ReadInt32Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt32, br);
        }

        public ulong ReadUInt64(BinaryReaderEx br)
        {
            return br.ReadUInt64();
        }

        public List<ulong> ReadUInt64Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt64, br);
        }

        public long ReadInt64(BinaryReaderEx br)
        {
            return br.ReadInt64();
        }

        public List<long> ReadInt64Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt64, br);
        }

        public Half ReadHalf(BinaryReaderEx br)
        {
            return br.ReadHalf();
        }

        public List<Half> ReadHalfArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadHalf, br);
        }

        public float ReadSingle(BinaryReaderEx br)
        {
            return br.ReadSingle();
        }

        public List<float> ReadSingleArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadSingle, br);
        }

        public bool ReadBoolean(BinaryReaderEx br)
        {
            return br.ReadBoolean();
        }

        public List<bool> ReadBooleanArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadBoolean, br);
        }

        public Vector4 ReadVector4(BinaryReaderEx br)
        {
            return br.ReadVector4();
        }

        public List<Vector4> ReadVector4Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadVector4, br);
        }

        public Matrix4x4 ReadMatrix3(BinaryReaderEx br) => ReadMatrix3(br, null);

        /// \brief Reads three stored vector rows with an optional field-specific reader for the first and last W lanes.
        private static Matrix4x4 ReadMatrix3(BinaryReaderEx br, Func<int, float>? readOuterW)
        {
            return new Matrix4x4(
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), readOuterW?.Invoke(0) ?? br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), readOuterW?.Invoke(2) ?? br.ReadSingle(),
                0, 0, 0, 0);
        }

        public List<Matrix4x4> ReadMatrix3Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadMatrix3, br);
        }

        public Matrix4x4 ReadMatrix4(BinaryReaderEx br) => ReadMatrix4(br, normalizeTransformW: false);

        /// \brief Reads a matrix, leaving nonfinite W values to transform canonicalization when repair will replace them.
        private static Matrix4x4 ReadMatrix4(BinaryReaderEx br, bool normalizeTransformW)
        {
            float ReadFourthComponent() => normalizeTransformW ? BitConverter.UInt32BitsToSingle(br.ReadUInt32()) : br.ReadSingle();

            return new Matrix4x4(
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), ReadFourthComponent(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), ReadFourthComponent(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), ReadFourthComponent(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), ReadFourthComponent());
        }

        public List<Matrix4x4> ReadMatrix4Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadMatrix4, br);
        }

        public Matrix4x4 ReadTransform(BinaryReaderEx br)
        {
            long offset = br.Position;
            var transform = ReadMatrix4(br, normalizeTransformW: _proposeRepair is not null);
            _transformOffsets?.Add(checked((int)offset));
            if (br.ValidationIssue is { } report)
                ValidateTransform(report, offset, transform);
            return transform;
        }

        /// \brief Checks stored W defaults and approximate orthonormality of the rotation.
        private static void ValidateTransform(Action<long, HKXIssueKind, string> report, long offset, Matrix4x4 transform)
        {
            var defaults = HavokTransformW.Defaults;
            for (int row = 0; row < defaults.Length; row++)
            {
                uint bits = BitConverter.SingleToUInt32Bits(transform[row, TransformFourthColumn]);
                float expected = defaults[row];
                if (bits != BitConverter.SingleToUInt32Bits(expected))
                    report(offset + TransformFourthComponentOffset(row), HKXIssueKind.Transform,
                        $"Non-default hkTransform fourth component M{row + 1}{TransformFourthColumn + 1} (bits 0x{bits:X8}, expected {expected}).");
            }

            // The primitive reader already reports non-finite rotation values individually.
            var first = new Vector3(transform.M11, transform.M12, transform.M13);
            var second = new Vector3(transform.M21, transform.M22, transform.M23);
            var third = new Vector3(transform.M31, transform.M32, transform.M33);
            if (!IsFinite(first) || !IsFinite(second) || !IsFinite(third))
                return;

            const float tolerance = 1e-3f;
            if (MathF.Abs(first.LengthSquared() - 1f) > tolerance
                || MathF.Abs(second.LengthSquared() - 1f) > tolerance
                || MathF.Abs(third.LengthSquared() - 1f) > tolerance
                || MathF.Abs(Vector3.Dot(first, second)) > tolerance
                || MathF.Abs(Vector3.Dot(second, third)) > tolerance
                || MathF.Abs(Vector3.Dot(third, first)) > tolerance)
                report(offset, HKXIssueKind.Transform, "Non-orthonormal hkTransform rotation (absolute tolerance 0.001).");
        }

        private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

        public List<Matrix4x4> ReadTransformArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadTransform, br);
        }

        public Matrix4x4 ReadQSTransform(BinaryReaderEx br)
        {
            return ReadMatrix3(br);
        }

        /// \brief Reads a skeleton mapper's extracted motion and reports or repairs divergence from its stock W lanes.
        internal Matrix4x4 ReadExtractedMotionMapping(BinaryReaderEx br)
        {
            if (br.ValidationIssue is not { } report)
                return ReadQSTransform(br);

            return ReadMatrix3(br, ReadStockLane);

            float ReadStockLane(int row)
            {
                var (lane, expected) = row == 0 ? ("translation W", 0f) : ("scale W", 1f);
                long offset = br.Position;
                var repair = br.ProposeRepair;
                // During repair the stock value replaces any nonfinite bits in these lanes.
                float stored = repair is null ? br.ReadSingle() : BitConverter.UInt32BitsToSingle(br.ReadUInt32());
                uint bits = BitConverter.SingleToUInt32Bits(stored);
                uint stockBits = BitConverter.SingleToUInt32Bits(expected);
                if (bits != stockBits)
                {
                    report(offset, HKXIssueKind.Transform, FormattableString.Invariant(
                        $"Non-stock extractedMotionMapping {lane} (stored {stored:R}, bits 0x{bits:X8}, expected {expected})."));
                    repair?.Invoke(offset, sizeof(float), stockBits);
                }
                return stored;
            }
        }

        public List<Matrix4x4> ReadQSTransformArray(BinaryReaderEx br)
        {
            return ReadMatrix3Array(br);
        }

        public Quaternion ReadQuaternion(BinaryReaderEx br)
        {
            return new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        public List<Quaternion> ReadQuaternionArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadQuaternion, br);
        }


        #region C Style Array
        private T[] ReadCStyleArrayBase<T>(BinaryReaderEx br, short length,
            Func<PackFileDeserializer, BinaryReaderEx, T> read)
        {
            var result = new T[length];
            ReadCStyleArrayBase(br, result, read);
            return result;
        }

        /// \brief Fills the model's fixed slots in binary order using its element codec.
        private void ReadCStyleArrayBase<T>(BinaryReaderEx br, T[] destination,
            Func<PackFileDeserializer, BinaryReaderEx, T> read)
        {
            for (int index = 0; index < destination.Length; index++)
                destination[index] = read(this, br);
        }

        public bool[] ReadBooleanCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadBoolean(reader));

        internal void ReadBooleanCStyleArray(BinaryReaderEx br, bool[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadBoolean(reader));

        public byte[] ReadByteCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadByte(reader));

        internal void ReadByteCStyleArray(BinaryReaderEx br, byte[] destination)
            => br.ReadBytes(destination);

        public sbyte[] ReadSByteCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadSByte(reader));

        public short[] ReadInt16CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadInt16(reader));

        internal void ReadInt16CStyleArray(BinaryReaderEx br, short[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadInt16(reader));

        public ushort[] ReadUInt16CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadUInt16(reader));

        internal void ReadUInt16CStyleArray(BinaryReaderEx br, ushort[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadUInt16(reader));

        public int[] ReadInt32CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadInt32(reader));

        internal void ReadInt32CStyleArray(BinaryReaderEx br, int[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadInt32(reader));

        public uint[] ReadUInt32CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadUInt32(reader));

        internal void ReadUInt32CStyleArray(BinaryReaderEx br, uint[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadUInt32(reader));

        public long[] ReadInt64CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadInt64(reader));

        public ulong[] ReadUInt64CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadUInt64(reader));

        public Half[] ReadHalfCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadHalf(reader));

        internal void ReadHalfCStyleArray(BinaryReaderEx br, Half[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadHalf(reader));

        public float[] ReadSingleCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadSingle(reader));

        public Vector4[] ReadVector4CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadVector4(reader));

        internal void ReadVector4CStyleArray(BinaryReaderEx br, Vector4[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadVector4(reader));

        public Quaternion[] ReadQuaternionCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadQuaternion(reader));

        public Matrix4x4[] ReadMatrix3CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadMatrix3(reader));

        public Matrix4x4[] ReadRotationCStyleArray(BinaryReaderEx br, short length)
            => ReadMatrix3CStyleArray(br, length);

        public Matrix4x4[] ReadQSTransformCStyleArray(BinaryReaderEx br, short length)
            => ReadMatrix3CStyleArray(br, length);

        public Matrix4x4[] ReadMatrix4CStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadMatrix4(reader));

        public Matrix4x4[] ReadTransformCStyleArray(BinaryReaderEx br, short length)
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadTransform(reader));

        internal void ReadTransformCStyleArray(BinaryReaderEx br, Matrix4x4[] destination)
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadTransform(reader));

        /// \brief Reads a fixed-length array of object references, including null entries.
        public T?[] ReadClassPointerCStyleArray<T>(BinaryReaderEx br, short length) where T : IHavokObject, new()
            => ReadCStyleArrayBase(br, length, static (des, reader) => des.ReadClassPointer<T>(reader));

        internal void ReadClassPointerCStyleArray<T>(BinaryReaderEx br, T?[] destination) where T : IHavokObject, new()
            => ReadCStyleArrayBase(br, destination, static (des, reader) => des.ReadClassPointer<T>(reader));

        public void ReadEmptyPointerCStyleArray(BinaryReaderEx br, short length)
        {
            for (int i = 0; i < length; i++)
            {
                ReadEmptyPointer(br);
            }
        }

        public T[] ReadStructCStyleArray<T>(BinaryReaderEx br, short length) where T : IHavokObject, new()
        {
            var result = new T[length];
            ReadStructCStyleArray(br, result, typeof(T).Name);
            return result;
        }

        internal void ReadStructCStyleArray<T>(BinaryReaderEx br, T[] destination, string fieldName) where T : IHavokObject, new()
        {
            for (int index = 0; index < destination.Length; index++)
            {
                var value = new T();
                ReadInlineObject(br, value, fieldName, index);
                destination[index] = value;
            }
        }

        #endregion

        #endregion
    }
}
