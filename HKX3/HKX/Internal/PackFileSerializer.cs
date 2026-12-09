using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;

namespace HKX3
{
    internal class PackFileSerializer
    {
        private sealed class WriteState
        {
            public List<IHavokObject>? DiscoveredTargets;
            public readonly List<GlobalFixup> GlobalFixups = new();
            public readonly Dictionary<IHavokObject, uint> ObjectOffsets = new(ReferenceEqualityComparer.Instance);
            public Dictionary<PackFileObjectLocation, IHavokObject>? ObjectLocations;
            public PackFileLayoutCapture? LayoutCapture;
            public uint DefinitionOffset;
            public string InlinePath = "";
            public readonly List<LocalFixup> LocalFixups = new();
            public Dictionary<uint, uint>? EmptyArrayFixups;
            public readonly Stack<Queue<Action>> LocalWriteQueues = new([new Queue<Action>()]);
            public readonly Dictionary<IHavokObject, List<uint>> PendingGlobals = new(ReferenceEqualityComparer.Instance);
            public readonly List<VirtualFixup> VirtualFixups = new();
            public IReadOnlyDictionary<(uint Source, uint Destination), (int Length, uint Next)>? OriginalStringStorage;
            public Dictionary<(uint Source, uint Destination), uint>? StringStorage;
            public bool RetainedStringStorage;
        }

        /// \brief Tracks which regenerated slots can retain the source layout's opaque bytes.
        private sealed class LayoutRestoration
        {
            private readonly PackFileLayout _layout;
            private readonly HashSet<int>? _preservableOffsets;
            private readonly HashSet<uint>? _stringFieldOffsets;
            private readonly List<(int Start, int End, PackFileByteKind Kind)>? _emittedFields;

            public LayoutRestoration(PackFileLayout layout, BinaryWriterEx writer, bool mayRelocate)
            {
                _layout = layout;
                if (layout.PreservedBytes is not { } preservedBytes)
                    return;

                var preservableOffsets = new HashSet<int>();
                _preservableOffsets = preservableOffsets;
                if (mayRelocate)
                    _emittedFields = [];
                if (preservedBytes.Any(value => value.Kind == PackFileByteKind.String))
                {
                    var stringFieldOffsets = new HashSet<uint>();
                    _stringFieldOffsets = stringFieldOffsets;
                    writer.WriteStringField = offset => stringFieldOffsets.Add(checked((uint)offset));
                }
                var byOffset = preservedBytes.ToDictionary(value => value.Offset);
                writer.PreservableField = (start, length, kind, terminatedString) =>
                {
                    int first = checked((int)start);
                    int end = checked(first + length);
                    if (length != 0)
                        _emittedFields?.Add((first, end, kind));
                    for (int offset = first; offset < end; offset++)
                    {
                        if (byOffset.TryGetValue(offset, out var value) && value.Kind == kind
                            && !(terminatedString && value.Value == 0))
                            preservableOffsets.Add(offset);
                    }
                };
            }

            /// \brief Restores matched source bytes only at emitted fields of the same kind.
            public void RestoreRelocated(PackFileBinaryLayout original, PackFileBinaryLayout emitted, Span<byte> objectData)
            {
                if (_emittedFields is not { Count: > 0 } fields || _layout.PreservedBytes is not { } bytes)
                    return;

                var relocated = PackFileLayoutRelocation.MapPreservedBytes(original, emitted, bytes);
                foreach (var group in relocated.GroupBy(value => value.Kind))
                {
                    var ranges = fields.Where(field => field.Kind == group.Key).OrderBy(field => field.Start).ToArray();
                    int range = 0;
                    foreach (var value in group.OrderBy(value => value.Offset))
                    {
                        int offset = value.Offset;
                        while (range < ranges.Length && ranges[range].End <= offset)
                            range++;
                        if (range == ranges.Length)
                            break;
                        if (offset >= ranges[range].Start && (uint)offset < objectData.Length
                            && objectData[offset] == value.EncodedValue && value.Value != 0)
                            objectData[offset] = value.Value;
                    }
                }
            }

            /// \brief Restores source values only when the regenerated layout still identifies their original slots.
            public void Restore(HKXHeader header, ReadOnlySpan<byte> classNameData, HKXSection data, Span<byte> objectData)
            {
                if (_layout.DataLayoutHash is not { } hash)
                    return;
                if (PackFileLayout.GetDataLayoutHash(header, classNameData, data, objectData.Length, _stringFieldOffsets) != hash)
                    throw new InvalidDataException(DescribeUnverifiedLocations());

                if (_layout.RootClassReference is { } root)
                {
                    header.ContentsClassNameSectionIndex = root.Section;
                    header.ContentsClassNameSectionOffset = root.Offset;
                }

                foreach (var preserved in _layout.PreservedBytes ?? Array.Empty<PreservedPackFileByte>())
                {
                    int offset = preserved.Offset;
                    if ((uint)offset < objectData.Length)
                    {
                        if (_preservableOffsets?.Contains(offset) == true)
                        {
                            // A different modeled byte is an explicit edit to the field.
                            if (objectData[offset] == preserved.EncodedValue)
                                objectData[offset] = preserved.Value;
                            continue;
                        }
                        if (objectData[offset] == preserved.Value)
                            continue;
                    }

                    throw new InvalidDataException($"Cannot restore the original {preserved.Kind.ToString().ToLowerInvariant()} byte at __data__+0x{offset:X}.");
                }
            }

            private string DescribeUnverifiedLocations()
            {
                var locations = new List<string>();
                if (_layout.PreservedBytes is { Length: > 0 } bytes)
                {
                    var examples = bytes.DistinctBy(value => value.Kind).Select(value =>
                        $"{value.Kind.ToString().ToLowerInvariant()} byte 0x{value.Value:X2} at __data__+0x{value.Offset:X}");
                    locations.Add($"preserved bytes ({string.Join(", ", examples)})");
                }
                if (_layout.EmptyArrayFixups is { Length: > 0 } emptyArrays)
                    locations.Add("preserved empty-array slots (including the " +
                        DescribeEmptyArrayFixup(emptyArrays[0].Source, emptyArrays[0].Destination) + ")");
                if (_layout.RootClassReference is { } root)
                    locations.Add($"the original header root class reference to section {root.Section}+0x{root.Offset:X}");

                return $"The HKX layout changed. Cannot verify the original slots for {string.Join(", ", locations)}.";
            }
        }

        private static string DescribeEmptyArrayFixup(uint source, uint destination) =>
            $"empty-array fixup at __data__+0x{source:X} pointing to __data__+0x{destination:X}";

        private WriteState? _state;
        private (hkaSplineCompressedAnimation Animation, ImmutableArray<byte> Payload)? _splineRepack;
        private WriteState State => _state ?? throw new InvalidOperationException("No packfile write is in progress.");
        public HKXHeader? _header;

        /// \brief Gets the initialized header used by model writers.
        /// \throws InvalidOperationException If there is no header for model data.
        internal HKXHeader Header => _header ?? throw new InvalidOperationException("A packfile header is required before writing model data.");

        /// \brief Writes standalone definitions reachable from the root object.
        /// \details Each definition and its deferred payloads discover targets in pointer write order.
        /// Newly discovered targets are written before previously scheduled definitions.
        /// \throws InvalidDataException If definitions of the same class have conflicting signatures.
        /// \throws InvalidOperationException If another packfile write is in progress on this serializer.
        public void Serialize(IHavokObject rootObject, BinaryWriterEx bw, HKXHeader header)
        {
            Serialize(rootObject, bw, header, null);
        }

        /// \brief Writes standalone definitions in the packfile's current order.
        /// \throws InvalidDataException If definitions of the same class have conflicting signatures.
        /// \throws InvalidOperationException If another packfile write is in progress on this serializer.
        public void Serialize(PackFile packFile, BinaryWriterEx bw)
        {
            Serialize(packFile.Root, bw, packFile.Header, packFile);
        }

        /// \brief Captures the actual record and payload positions during a normal binary write.
        internal PackFileLayoutCapture SerializeAndCaptureLayout(PackFile packFile, BinaryWriterEx bw)
        {
            var capture = new PackFileLayoutCapture();
            Serialize(packFile.Root, bw, packFile.Header, packFile, layoutCapture: capture);
            return capture;
        }

        /// \brief Measures the candidate with the binary codecs before applying original-position preservation records.
        internal PackFileBinaryLayout DescribeLayout(PackFile packFile)
        {
            var capture = new PackFileLayoutCapture();
            Serialize(packFile.Root, new BinaryWriterEx(Stream.Null), packFile.Header, packFile,
                layoutCapture: capture, describeOnly: true);
            return capture.Bind(packFile);
        }

        /// \brief Writes the packfile and returns the source UUID of every object at its emitted location.
        /// \details The map applies to this binary snapshot and includes every distinct inline placement.
        internal IReadOnlyDictionary<PackFileObjectLocation, string> SerializeWithObjectIds(PackFile packFile, BinaryWriterEx bw)
        {
            var objects = new Dictionary<PackFileObjectLocation, IHavokObject>();
            var offsets = Serialize(packFile.Root, bw, packFile.Header, packFile, objects);
            var ids = new Dictionary<PackFileObjectLocation, string>(objects.Count);
            foreach (var (location, obj) in objects)
                if (location.InlinePath.Length == 0)
                    ids.Add(location, packFile.GetSerializedObjectId(obj));

            var inlineObjects = objects.Where(entry => entry.Key.InlinePath.Length != 0)
                .OrderBy(entry => entry.Key.DefinitionOffset).ThenBy(entry => entry.Key.InlinePath, StringComparer.Ordinal)
                .Select(entry => (entry.Key, entry.Value));
            foreach (var (location, id) in packFile.GetInlineObjectIds(inlineObjects, offsets.ContainsKey))
                ids.Add(location, id);

            return ids;
        }

        /// \brief Checks that the staged spline payload can be serialized with the existing packfile layout.
        /// \details The repack retains the lengths of all other arrays. Their new offset values cannot affect the physical layout.
        internal static void ValidateSplineRepack(PackFile pack, hkaSplineCompressedAnimation animation,
            ImmutableArray<byte> payload)
        {
            var writer = new PackFileSerializer { _splineRepack = (animation, payload) };
            using var stream = new MemoryStream();
            writer.Serialize(pack, new BinaryWriterEx(false, true, stream));
        }

        internal ImmutableArray<byte> GetSplineData(hkaSplineCompressedAnimation animation) =>
            _splineRepack is { } repack && ReferenceEquals(repack.Animation, animation) ? repack.Payload : animation.m_data;

        private IReadOnlyDictionary<IHavokObject, uint> Serialize(
            IHavokObject rootObject, BinaryWriterEx bw, HKXHeader header,
            PackFile? packFile, Dictionary<PackFileObjectLocation, IHavokObject>? objectLocations = null,
            PackFileLayoutCapture? layoutCapture = null, bool describeOnly = false)
        {
            var baseline = describeOnly || _splineRepack is not null ? null : packFile?.BinaryLayout;
            var layout = describeOnly ? null : packFile?.Layout;
            var state = CreateState(retainStringStorage: true);
            if (Interlocked.CompareExchange(ref _state, state, null) is not null)
                throw new InvalidOperationException("A packfile write is already in progress on this serializer.");
            try
            {
                var order = packFile?.SortedObjects;
                if (!WritePackFile(rootObject, bw, header, order, layout, state, describeOnly, packFile, baseline))
                {
                    // Additions and topology changes use ordinary allocation and preserve their existing layout rules.
                    objectLocations?.Clear();
                    layoutCapture?.Clear();
                    state = CreateState(retainStringStorage: false);
                    Volatile.Write(ref _state, state);
                    WritePackFile(rootObject, bw, header, order, layout, state, describeOnly, packFile, baseline);
                }
                return state.ObjectOffsets;
            }
            finally
            {
                Volatile.Write(ref _state, null);
            }

            WriteState CreateState(bool retainStringStorage) => new()
            {
                ObjectLocations = objectLocations,
                LayoutCapture = layoutCapture ?? (baseline is null ? null : new PackFileLayoutCapture()),
                OriginalStringStorage = retainStringStorage ? baseline?.GetStringStorage() : null,
                StringStorage = retainStringStorage ? layout?.StringStorage?
                    .ToDictionary(slot => (slot.Source, slot.Destination), slot => slot.End) : null,
            };
        }

        /// \brief Writes the buffer, or returns false before emitting it if the candidate must use ordinary allocation.
        private bool WritePackFile(IHavokObject rootObject, BinaryWriterEx bw, HKXHeader header,
            IEnumerable<IHavokObject>? objectOrder, PackFileLayout? layout, WriteState state, bool describeOnly,
            PackFile? packFile, PackFileBinaryLayout? baseline)
        {
            _header = header.Copy();
            bw.BigEndian = _header.Endian == 0;
            if (baseline is null && layout?.EmptyArrayFixups is { } emptyArrayFixups)
                state.EmptyArrayFixups = emptyArrayFixups.ToDictionary(fixup => fixup.Source, fixup => fixup.Destination);

            var classesByName = new Dictionary<string, (uint Offset, uint Signature)>();

            // Memory stream for writing all the class definitions
            using var classms = new MemoryStream();
            var classbw = new BinaryWriterEx(
                _header.Endian == 0, _header.PointerSize == 8, classms);

            // Data memory stream for havok objects
            // debugging
            //var datams = new FileStream(".\\dump.hex", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.WriteThrough);
            using var datams = new MemoryStream();
            var databw = new BinaryWriterEx(
                _header.Endian == 0, _header.PointerSize == 8, datams);
            var restoration = layout is null ? null : new LayoutRestoration(layout, databw, baseline is not null);

            // Populate class names with some stuff havok always has
            var hkClass = new HKXClassName("hkClass", 0x75585EF6);
            var hkClassMember = new HKXClassName("hkClassMember", 0x5C7EA4C2);
            var hkClassEnum = new HKXClassName("hkClassEnum", 0x8A3609CF);
            var hkClassEnumItem = new HKXClassName("hkClassEnumItem", 0xCE6F8A6C);

            hkClass.Write(classbw);
            hkClassMember.Write(classbw);
            hkClassEnum.Write(classbw);
            hkClassEnumItem.Write(classbw);

            if (objectOrder is not null)
            {
                foreach (var definition in objectOrder)
                    WriteDefinition(definition);
            }
            else
            {
                var pending = new Stack<IHavokObject>();
                pending.Push(rootObject);
                var discoveredTargets = new List<IHavokObject>();
                state.DiscoveredTargets = discoveredTargets;

                while (pending.TryPop(out var definition))
                {
                    WriteDefinition(definition);
                    for (int i = discoveredTargets.Count - 1; i >= 0; i--)
                        pending.Push(discoveredTargets[i]);
                    discoveredTargets.Clear();
                }

                state.DiscoveredTargets = null;
            }

            if (state.PendingGlobals.Count != 0)
            {
                var target = state.PendingGlobals.Keys.First();
                throw new InvalidDataException($"The packfile order is missing a standalone definition for '{target.GetType().Name}'.");
            }
            if (describeOnly)
                return true;

            PackFileBinaryLayout? emitted = null;
            bool grew = false;
            if (baseline is not null)
            {
                emitted = state.LayoutCapture!.Bind(packFile!);
                var change = baseline.Classify(emitted);
                if (state.RetainedStringStorage && change != PackFileLayoutChange.FitsExistingStorage)
                    return false;
                if (change == PackFileLayoutChange.FitsExistingStorage)
                    baseline.VerifyStableLocations(emitted);
                grew = change == PackFileLayoutChange.AddsOrGrowsData;
                if (grew)
                    PackFileEmptyArrayFixups.Rebuild(layout, baseline, emitted, state.LocalFixups);
                else
                    RestoreOriginalEmptyArrayFixups(layout, emitted, state.LocalFixups);
            }

            if (state.EmptyArrayFixups is { Count: > 0 } unmatchedEmptyArrays)
            {
                var (source, destination) = unmatchedEmptyArrays.First();
                throw new InvalidDataException($"Cannot restore the HKX {DescribeEmptyArrayFixup(source, destination)}.");
            }

            // A final model may skip to an aligned end without a later write extending the buffer.
            if (datams.Position > datams.Length)
                datams.SetLength(datams.Position);

            var classNameData = new ArraySegment<byte>(classms.GetBuffer(), 0, checked((int)classms.Length));
            var objectData = new ArraySegment<byte>(datams.GetBuffer(), 0, checked((int)datams.Length));
            var outputHeader = Header;
            var classNames = new HKXSection(0, "__classnames__", outputHeader.ContentsVersionString);
            var types = new HKXSection(1, "__types__", outputHeader.ContentsVersionString);
            var retainedLayout = grew ? null : layout;
            var data = new HKXSection(2, "__data__", outputHeader.ContentsVersionString)
            {
                LocalFixups = RestoreFixupOrder(state.LocalFixups, retainedLayout?.LocalFixupOrder, fixup => fixup.Src,
                    fixup => fixup.Dst, requireSourceOrder: _splineRepack is not null),
                GlobalFixups = RestoreFixupOrder(state.GlobalFixups, retainedLayout?.GlobalFixupOrder, fixup => fixup.Src,
                    fixup => fixup.Src, requireSourceOrder: _splineRepack is not null),
                VirtualFixups = RestoreFixupOrder(state.VirtualFixups, retainedLayout?.VirtualFixupOrder, fixup => fixup.Src,
                    requireSourceOrder: _splineRepack is not null),
            };

            outputHeader.ContentsSectionIndex = data.SectionID;
            outputHeader.ContentsSectionOffset = checked((int)state.ObjectOffsets[rootObject]);
            outputHeader.ContentsClassNameSectionIndex = classNames.SectionID;
            outputHeader.ContentsClassNameSectionOffset = checked((int)classesByName[rootObject.GetType().Name].Offset);
            if (grew)
                restoration?.RestoreRelocated(baseline!, emitted!, objectData.AsSpan());
            else
                restoration?.Restore(outputHeader, classNameData.AsSpan(), data, objectData.AsSpan());

            outputHeader.Write(bw);
            classNames.WriteHeader(bw);
            types.WriteHeader(bw);
            data.WriteHeader(bw);

            var padding = retainedLayout?.SectionPadding;
            classNames.WriteData(bw, classNameData, padding?[classNames.SectionID] ?? default);
            types.WriteData(bw, new ArraySegment<byte>(types.SectionData), padding?[types.SectionID] ?? default);
            data.WriteData(bw, objectData, padding?[data.SectionID] ?? default);
            return true;

            void WriteDefinition(IHavokObject obj)
            {
                var objectOffset = (uint)databw.Position;
                if (!state.ObjectOffsets.TryAdd(obj, objectOffset)) return;

                var className = obj.GetType().Name;
                uint signature = obj.Signature;
                if (!classesByName.TryGetValue(className, out var classRecord))
                {
                    var classEntry = new HKXClassName(className, signature);
                    classRecord = (classEntry.WriteWithNameOffset(classbw), signature);
                    classesByName.Add(className, classRecord);
                }
                else if (classRecord.Signature != signature)
                {
                    throw new InvalidDataException($"Havok class '{className}' has conflicting signatures " +
                        $"0x{classRecord.Signature:X8} and 0x{signature:X8}.");
                }
                state.VirtualFixups.Add(new VirtualFixup { Src = objectOffset, DstSectionIndex = 0, Dst = classRecord.Offset });

                if (state.PendingGlobals.Remove(obj, out var pointerOffsets))
                    foreach (uint sourceOffset in pointerOffsets)
                        state.GlobalFixups.Add(new GlobalFixup { Src = sourceOffset, DstSectionIndex = 2, Dst = objectOffset });

                state.DefinitionOffset = objectOffset;
                WriteRecord(databw, obj, new PackFileObjectLocation(objectOffset, "", objectOffset), state);
                databw.Pad(16);

                // Write local data (such as array contents and strings)
                var queues = state.LocalWriteQueues;
                while (true)
                {
                    if (queues.Peek().TryDequeue(out var write))
                    {
                        write();
                        continue;
                    }

                    if (queues.Count == 1)
                        break;

                    queues.Pop();
                    databw.Pad(16);
                }

                databw.Pad(16);
            }
        }

        private static void RestoreOriginalEmptyArrayFixups(PackFileLayout? layout, PackFileBinaryLayout emitted,
            List<LocalFixup> fixups)
        {
            if (layout?.EmptyArrayFixups is not { } emptyArrayFixups)
                return;
            var emptySources = emitted.Allocations.Where(slot => slot.Count == 0).Select(slot => slot.Source).ToHashSet();
            foreach (var (source, destination) in emptyArrayFixups)
            {
                if (!emptySources.Contains(source))
                    throw new InvalidDataException($"Cannot restore the HKX {DescribeEmptyArrayFixup(source, destination)}.");
                fixups.Add(new LocalFixup { Src = source, Dst = destination });
            }
        }

        private void WriteRecord(BinaryWriterEx bw, IHavokObject value, PackFileObjectLocation location, WriteState state)
        {
            state.ObjectLocations?.Add(location, value);
            if (state.LayoutCapture is not { } capture)
            {
                value.Write(this, bw);
                return;
            }

            var record = capture.AddRecord(value, location);
            var previous = capture.CurrentScope;
            capture.CurrentScope = new PackFileLayoutCapture.Scope(record, "");
            try
            {
                value.Write(this, bw);
                record.Length = checked((int)(bw.Position - location.Offset));
            }
            finally
            {
                capture.CurrentScope = previous;
            }
        }

        /// \brief Uses the imported order when it is a permutation of the emitted source slots.
        private static List<T> RestoreFixupOrder<T>(List<T> fixups, uint[]? order, Func<T, uint> source,
            Func<T, uint>? defaultOrder = null, bool requireSourceOrder = false)
        {
            if (order?.Length == fixups.Count)
            {
                var bySource = fixups.ToDictionary(source);
                if (order.All(bySource.ContainsKey))
                    return order.Select(offset => bySource[offset]).ToList();
            }

            if (requireSourceOrder && order is not null)
                throw new InvalidDataException($"The spline repack changed the slots needed to restore the original {typeof(T).Name} order.");

            return defaultOrder is null ? fixups : fixups.OrderBy(defaultOrder).ToList();
        }

        #region Write methods

        /// \brief Writes a zero pointer slot and optionally captures its aligned source offset.
        private uint WritePointerSlot(BinaryWriterEx bw, bool captureOffset = true)
        {
            var header = Header;
            if (header.PaddingOption == 1) bw.Pad(header.PointerSize);
            var sourceOffset = captureOffset ? (uint)bw.Position : 0;
            bw.WriteUSize(0);
            return sourceOffset;
        }

        public void WriteVoidPointer(BinaryWriterEx bw)
        {
            WritePointerSlot(bw, captureOffset: false);
        }

        public void WriteVoidArray(BinaryWriterEx bw)
        {
            WriteVoidPointer(bw);
            bw.WriteUInt32(0);
            bw.WriteUInt32(0 | ((uint)0x80 << 24));
        }

        /// \brief Emits mixed ignored pointer and array slots in serialization order.
        internal void WriteIgnoredSlots(BinaryWriterEx bw, ReadOnlySpan<(string Name, bool IsArray)> slots)
        {
            foreach (var (_, isArray) in slots)
            {
                if (isArray)
                    WriteVoidArray(bw);
                else
                    WriteVoidPointer(bw);
            }
        }

        private void WriteArrayBase<T>(BinaryWriterEx bw, IList<T> l, Action<T> perElement, bool pad = false)
        {
            var size = (uint)l.Count;
            var src = WritePointerSlot(bw);
            var capture = _state?.LayoutCapture;
            var slot = capture?.GetSlot(src);

            bw.WriteUInt32(size);
            bw.WriteUInt32(size | ((uint)0x80 << 24));

            if (size == 0)
            {
                uint? originalTarget = null;
                if (_state is { EmptyArrayFixups: { } emptyArrays } activeState && emptyArrays.Remove(src, out uint destination))
                {
                    activeState.LocalFixups.Add(new LocalFixup { Src = src, Dst = destination });
                    originalTarget = destination;
                }
                if (slot is { } empty)
                    capture!.AddAllocation(empty, originalTarget, 0, size);
                return;
            }

            var state = State;
            var lfu = new LocalFixup { Src = src };
            state.LocalFixups.Add(lfu);
            var queue = state.LocalWriteQueues.Peek();
            queue.Enqueue(() =>
            {
                bw.Pad(16);
                lfu.Dst = (uint)bw.Position;
                // Drain any payloads queued by the elements before resuming this queue.
                state.LocalWriteQueues.Push(new Queue<Action>());
                if (slot is not { } arraySlot)
                {
                    foreach (var item in l) perElement.Invoke(item);
                    return;
                }

                var previous = capture!.CurrentScope;
                capture.CurrentScope = arraySlot.PayloadScope();
                try
                {
                    foreach (var item in l) perElement.Invoke(item);
                    capture.AddAllocation(arraySlot, lfu.Dst, checked((int)(bw.Position - lfu.Dst)), size);
                }
                finally
                {
                    capture.CurrentScope = previous;
                }
            });
            if (pad) queue.Enqueue(() => { bw.Pad(16); });
        }

        /// \brief Writes an inline scalar, recording its codec's starting position when capturing locations.
        internal void WriteInlineObject(BinaryWriterEx bw, IHavokObject value, string fieldName) =>
            WriteInlineObject(bw, value, fieldName, null, _state?.InlinePath ?? "");

        private void WriteInlineObject(BinaryWriterEx bw, IHavokObject value, string fieldName, int? index, string parent)
        {
            var state = _state;
            if (state is null || (state.ObjectLocations is null && state.LayoutCapture is null))
            {
                value.Write(this, bw);
                return;
            }

            string previous = state.InlinePath;
            string path = PackFileObjectLocation.AppendInlinePath(parent, fieldName, index);
            state.InlinePath = path;
            try
            {
                WriteRecord(bw, value, new PackFileObjectLocation(state.DefinitionOffset, path, checked((uint)bw.Position)), state);
            }
            finally
            {
                state.InlinePath = previous;
            }
        }

        /// \brief Writes an array of inline objects.
        /// \throws InvalidDataException If an array element is null.
        public void WriteClassArray<T>(BinaryWriterEx bw, IList<T> d) where T : IHavokObject?
        {
            WriteClassArray(bw, d, typeof(T).Name);
        }

        /// \brief Writes an inline array with its model member name available for diagnostics.
        internal void WriteClassArray<T>(BinaryWriterEx bw, IList<T> values, string fieldName) where T : IHavokObject?
        {
            // The payload can be written after the owning inline record's codec has returned.
            string parent = _state?.InlinePath ?? "";
            var index = 0;
            WriteArrayBase(bw, values, item =>
            {
                if (item is null)
                    throw new InvalidDataException($"Inline object array '{fieldName}' contains a null element at index {index}.");

                WriteInlineObject(bw, item, fieldName, index, parent);
                index++;
            }, true);
        }

        public void WriteClassPointer<T>(BinaryWriterEx bw, T? d) where T : IHavokObject
        {
            var pos = WritePointerSlot(bw);

            if (d == null) return;

            var state = State;
            if (state.ObjectOffsets.TryGetValue(d, out uint targetOffset))
            {
                state.GlobalFixups.Add(new GlobalFixup { Src = pos, DstSectionIndex = 2, Dst = targetOffset });
                return;
            }

            if (!state.PendingGlobals.TryGetValue(d, out var pointerOffsets))
            {
                pointerOffsets = new List<uint>();
                state.PendingGlobals.Add(d, pointerOffsets);
                state.DiscoveredTargets?.Add(d);
            }

            pointerOffsets.Add(pos);
        }

        /// \brief Writes object references in order, including null entries.
        public void WriteClassPointerArray<T>(BinaryWriterEx bw, IList<T?> d) where T : IHavokObject
        {
            WriteArrayBase(bw, d, e => WriteClassPointer<T>(bw, e));
        }

        /// \brief Writes a local fixup for each present string, including empty strings.
        public void WriteStringPointer(BinaryWriterEx bw, string? d, int padding = 16)
        {
            var src = WritePointerSlot(bw);
            var capture = _state?.LayoutCapture;
            var slot = capture?.GetSlot(src);

            if (d == null)
            {
                if (slot is { } missing)
                    capture!.AddAllocation(missing, null, 0, null);
                return;
            }

            var state = State;
            var lfu = new LocalFixup { Src = src };
            state.LocalFixups.Add(lfu);
            state.LocalWriteQueues.Peek().Enqueue(() =>
            {
                lfu.Dst = (uint)bw.Position;
                bw.WriteASCII(d, true);
                if (slot is { } text)
                    capture!.AddAllocation(text, lfu.Dst, checked((int)(bw.Position - lfu.Dst)), null);

                long naturalEnd = PackFileStringStorage.AlignedEnd(bw.Position, padding);
                long storageEnd = naturalEnd;
                var key = (src, lfu.Dst);
                if (state.StringStorage is { } storage && storage.TryGetValue(key, out uint retainedEnd) && retainedEnd > naturalEnd)
                {
                    if (retainedEnd % padding != 0)
                        throw new InvalidDataException($"Retained HKX string storage from __data__+0x{lfu.Dst:X} has an unaligned end.");
                    storageEnd = retainedEnd;
                }
                if (state.OriginalStringStorage is { } original && original.TryGetValue(key, out var span))
                {
                    long originalEnd = PackFileStringStorage.AlignedEnd(lfu.Dst + (long)span.Length, padding);
                    storageEnd = Math.Max(storageEnd, originalEnd);
                    if (storageEnd > naturalEnd && storageEnd > span.Next)
                        throw new InvalidDataException($"Retained HKX string storage from __data__+0x{lfu.Dst:X} overlaps the next allocation.");
                }
                if (storageEnd > Array.MaxLength)
                    throw new HKXUnsupportedFormatException("Retained HKX string storage exceeds the maximum supported section length.");
                state.RetainedStringStorage |= storageEnd > naturalEnd;

                int paddingLength = checked((int)(storageEnd - bw.Position));
                if (paddingLength != 0)
                {
                    bw.PreservableField?.Invoke(bw.Position, paddingLength, PackFileByteKind.String, true);
                    bw.Position = storageEnd;
                }
            });
        }

        /// \brief Writes a C-string pointer using the same storage as a string pointer.
        public void WriteCString(BinaryWriterEx bw, string? d, int padding = 16) => WriteStringPointer(bw, d, padding);

        /// \brief Writes string pointers in order, distinguishing null and empty entries.
        public void WriteStringPointerArray(BinaryWriterEx bw, IList<string?> d)
        {
            WriteArrayBase(bw, d, e => { WriteStringPointer(bw, e, 2); });
        }

        public void WriteByte(BinaryWriterEx bw, byte d)
        {
            bw.WriteByte(d);
        }

        public void WriteByteArray(BinaryWriterEx bw, IList<byte> d)
        {
            WriteArrayBase(bw, d, e => WriteByte(bw, e));
        }

        public void WriteSByte(BinaryWriterEx bw, sbyte d)
        {
            bw.WriteSByte(d);
        }

        public void WriteSByteArray(BinaryWriterEx bw, IList<sbyte> d)
        {
            WriteArrayBase(bw, d, e => WriteSByte(bw, e));
        }

        public void WriteUInt16(BinaryWriterEx bw, ushort d)
        {
            bw.WriteUInt16(d);
        }

        public void WriteUInt16Array(BinaryWriterEx bw, IList<ushort> d)
        {
            WriteArrayBase(bw, d, e => WriteUInt16(bw, e));
        }

        public void WriteInt16(BinaryWriterEx bw, short d)
        {
            bw.WriteInt16(d);
        }

        public void WriteInt16Array(BinaryWriterEx bw, IList<short> d)
        {
            WriteArrayBase(bw, d, e => WriteInt16(bw, e));
        }

        public void WriteUInt32(BinaryWriterEx bw, uint d)
        {
            bw.WriteUInt32(d);
        }

        public void WriteUInt32Array(BinaryWriterEx bw, IList<uint> d)
        {
            WriteArrayBase(bw, d, e => WriteUInt32(bw, e));
        }

        public void WriteInt32(BinaryWriterEx bw, int d)
        {
            bw.WriteInt32(d);
        }

        public void WriteInt32Array(BinaryWriterEx bw, IList<int> d)
        {
            WriteArrayBase(bw, d, e => WriteInt32(bw, e));
        }

        public void WriteUInt64(BinaryWriterEx bw, ulong d)
        {
            bw.WriteUInt64(d);
        }

        public void WriteUInt64Array(BinaryWriterEx bw, IList<ulong> d)
        {
            WriteArrayBase(bw, d, e => WriteUInt64(bw, e));
        }

        public void WriteInt64(BinaryWriterEx bw, long d)
        {
            bw.WriteInt64(d);
        }

        public void WriteInt64Array(BinaryWriterEx bw, IList<long> d)
        {
            WriteArrayBase(bw, d, e => WriteInt64(bw, e));
        }

        public void WriteHalf(BinaryWriterEx bw, Half d)
        {
            bw.WriteHalf(d);
        }

        public void WriteHalfArray(BinaryWriterEx bw, IList<Half> d)
        {
            WriteArrayBase(bw, d, e => WriteHalf(bw, e));
        }

        public void WriteSingle(BinaryWriterEx bw, float d)
        {
            bw.WriteSingle(d);
        }

        public void WriteSingleArray(BinaryWriterEx bw, IList<float> d)
        {
            WriteArrayBase(bw, d, e => WriteSingle(bw, e));
        }

        public void WriteBoolean(BinaryWriterEx bw, bool d)
        {
            bw.WriteBoolean(d);
        }

        public void WriteBooleanArray(BinaryWriterEx bw, IList<bool> d)
        {
            WriteArrayBase(bw, d, e => WriteBoolean(bw, e));
        }

        public void WriteVector4(BinaryWriterEx bw, Vector4 d)
        {
            bw.WriteVector4(d);
        }

        public void WriteVector4Array(BinaryWriterEx bw, IList<Vector4> d)
        {
            WriteArrayBase(bw, d, e => WriteVector4(bw, e));
        }

        public void WriteMatrix3(BinaryWriterEx bw, Matrix4x4 d)
        {
            bw.WriteSingle(d.M11);
            bw.WriteSingle(d.M12);
            bw.WriteSingle(d.M13);
            bw.WriteSingle(d.M14);
            bw.WriteSingle(d.M21);
            bw.WriteSingle(d.M22);
            bw.WriteSingle(d.M23);
            bw.WriteSingle(d.M24);
            bw.WriteSingle(d.M31);
            bw.WriteSingle(d.M32);
            bw.WriteSingle(d.M33);
            bw.WriteSingle(d.M34);
        }

        public void WriteMatrix3Array(BinaryWriterEx bw, IList<Matrix4x4> d)
        {
            WriteArrayBase(bw, d, e => WriteMatrix3(bw, e));
        }

        public void WriteMatrix4(BinaryWriterEx bw, Matrix4x4 d)
        {
            WriteMatrix3(bw, d);
            bw.WriteSingle(d.M41);
            bw.WriteSingle(d.M42);
            bw.WriteSingle(d.M43);
            bw.WriteSingle(d.M44);
        }

        public void WriteMatrix4Array(BinaryWriterEx bw, IList<Matrix4x4> d)
        {
            WriteArrayBase(bw, d, e => WriteMatrix4(bw, e));
        }

        public void WriteTransform(BinaryWriterEx bw, Matrix4x4 d) => WriteMatrix4(bw, d);

        public void WriteTransformArray(BinaryWriterEx bw, IList<Matrix4x4> d)
        {
            WriteMatrix4Array(bw, d);
        }

        public void WriteQSTransform(BinaryWriterEx bw, Matrix4x4 d)
        {
            WriteMatrix3(bw, d);
        }

        public void WriteQSTransformArray(BinaryWriterEx bw, IList<Matrix4x4> d)
        {
            WriteMatrix3Array(bw, d);
        }

        public void WriteQuaternion(BinaryWriterEx bw, Quaternion d)
        {
            bw.WriteSingle(d.X);
            bw.WriteSingle(d.Y);
            bw.WriteSingle(d.Z);
            bw.WriteSingle(d.W);
        }

        public void WriteQuaternionArray(BinaryWriterEx bw, IList<Quaternion> d)
        {
            WriteArrayBase(bw, d, e => WriteQuaternion(bw, e));
        }

        #region C Style Array

        private void WriteCStyleArrayBase<T>(BinaryWriterEx bw, IList<T> content, Action<T> perElement)
        {
            foreach (var item in content)
            {
                perElement.Invoke(item);
            }
        }

        public void WriteBooleanCStyleArray(BinaryWriterEx bw, bool[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteBoolean(bw, e));
        }

        public void WriteByteCStyleArray(BinaryWriterEx bw, byte[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteByte(bw, e));
        }

        public void WriteSByteCStyleArray(BinaryWriterEx bw, sbyte[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteSByte(bw, e));
        }

        public void WriteInt16CStyleArray(BinaryWriterEx bw, short[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteInt16(bw, e));
        }

        public void WriteUInt16CStyleArray(BinaryWriterEx bw, ushort[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteUInt16(bw, e));
        }

        public void WriteInt32CStyleArray(BinaryWriterEx bw, int[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteInt32(bw, e));
        }

        public void WriteUInt32CStyleArray(BinaryWriterEx bw, uint[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteUInt32(bw, e));
        }

        public void WriteInt64CStyleArray(BinaryWriterEx bw, long[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteInt64(bw, e));
        }

        public void WriteUInt64CStyleArray(BinaryWriterEx bw, ulong[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteUInt64(bw, e));
        }

        public void WriteHalfCStyleArray(BinaryWriterEx bw, Half[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteHalf(bw, e));
        }

        public void WriteSingleCStyleArray(BinaryWriterEx bw, float[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteSingle(bw, e));
        }

        public void WriteVector4CStyleArray(BinaryWriterEx bw, Vector4[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteVector4(bw, e));
        }

        public void WriteQuaternionCStyleArray(BinaryWriterEx bw, Quaternion[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteQuaternion(bw, e));
        }

        public void WriteMatrix3CStyleArray(BinaryWriterEx bw, Matrix4x4[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteMatrix3(bw, e));
        }

        public void WriteRotationCStyleArray(BinaryWriterEx bw, Matrix4x4[] d)
        {
            WriteMatrix3CStyleArray(bw, d);
        }

        public void WriteQSTransformCStyleArray(BinaryWriterEx bw, Matrix4x4[] d)
        {
            WriteMatrix3CStyleArray(bw, d);
        }

        public void WriteMatrix4CStyleArray(BinaryWriterEx bw, Matrix4x4[] d)
        {
            WriteCStyleArrayBase(bw, d, e => WriteMatrix4(bw, e));
        }

        public void WriteTransformCStyleArray(BinaryWriterEx bw, Matrix4x4[] d)
        {
            WriteMatrix4CStyleArray(bw, d);
        }

        public void WriteClassPointerCStyleArray<T>(BinaryWriterEx bw, T?[] d) where T : IHavokObject, new()
        {
            WriteCStyleArrayBase(bw, d, e => WriteClassPointer(bw, e));
        }

        public void WriteEmptyPointerCStyleArray(BinaryWriterEx bw, short length)
        {
            for (int i = 0; i < length; i++)
            {
                WriteVoidPointer(bw);
            }
        }

        public void WriteStructCStyleArray<T>(BinaryWriterEx bw, T[] d) where T : IHavokObject
        {
            WriteStructCStyleArray(bw, d, typeof(T).Name);
        }

        /// \brief Writes the inline slots of a fixed array with its field name available for diagnostics.
        /// \throws InvalidDataException If a slot has no inline object.
        internal void WriteStructCStyleArray<T>(BinaryWriterEx bw, T[] values, string fieldName) where T : IHavokObject
        {
            for (int index = 0; index < values.Length; index++)
            {
                var item = values[index];
                if (item is null)
                    throw new InvalidDataException($"Inline object array '{fieldName}' contains a null element at index {index}.");

                WriteInlineObject(bw, item, fieldName, index, _state?.InlinePath ?? "");
            }
        }

        #endregion

        #endregion
    }
}
