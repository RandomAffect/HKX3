using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3
{
    internal class HKXHeader
    {
        private const int SignatureSize = 8;
        private const int EndianOffset = 0x11;
        private const int ContentsVersionSize = 16;
        internal const int SectionHeaderExtensionSize = 16;
        private const string SkyrimSEContentsVersion = "hk_2010.2.0-r1";
        private static ReadOnlySpan<byte> PackfileSignature => [0x57, 0xE0, 0xE0, 0x57, 0x10, 0xC0, 0xC0, 0x10];
        private static ReadOnlySpan<byte> LegacyTagfileSignature => [0x1E, 0x0D, 0xB0, 0xCA, 0xCE, 0xFA, 0x11, 0xD0];

        public byte BaseClass { get; private init; }
        public int ContentsClassNameSectionIndex { get; internal set; }
        public int ContentsClassNameSectionOffset { get; internal set; }
        public int ContentsSectionIndex { get; internal set; }
        public int ContentsSectionOffset { get; internal set; }
        public string ContentsVersionString { get; internal set; }
        public byte Endian { get; private init; }
        public int FileVersion { get; internal set; }
        public int Flags { get; internal set; }
        public uint Magic0 { get; private init; }
        public uint Magic1 { get; private init; }
        public short MaxPredicate { get; internal set; }
        public byte PaddingOption { get; private init; }
        public byte PointerSize { get; private init; }
        public int SectionCount { get; private init; }
        public short SectionOffset { get; private set; }
        public int UserTag;

        /// \brief Opaque extension bytes, owned by the header and immutable after assignment.
        private byte[]? _sectionHeaderExtension;

        private HKXHeader(string contentsVersionString)
        {
            ContentsVersionString = contentsVersionString;
        }

        internal HKXHeader Copy() => (HKXHeader)MemberwiseClone();

        /// \brief Returns a copy of the original Skyrim SE header extension, if present.
        internal byte[]? GetSectionHeaderExtension() => _sectionHeaderExtension?.ToArray();

        /// \brief Returns the extension byte count, or null for an unsupported section table offset.
        internal static int? GetSectionHeaderExtensionLength(short offset) => offset switch
        {
            -1 or 0 => 0,
            SectionHeaderExtensionSize => SectionHeaderExtensionSize,
            _ => null,
        };

        /// \brief Copies the header with a supported section table offset and its matching extension.
        internal HKXHeader WithSectionHeaderOffset(short offset, byte[]? extension)
        {
            if (GetSectionHeaderExtensionLength(offset) is not int extensionLength)
                throw new InvalidDataException($"Unsupported HKX section header offset {offset}.");
            if (extensionLength == 0 ? extension is not null : extension?.Length != extensionLength)
                throw new InvalidDataException($"The HKX section header extension must contain {extensionLength} bytes for section offset {offset}.");

            var header = Copy();
            header.SectionOffset = offset;
            header._sectionHeaderExtension = extension?.ToArray();
            return header;
        }

        private void ValidateFileVersion()
        {
            if (FileVersion is not (8 or 11))
                throw new InvalidDataException($"Unsupported HKX classversion {FileVersion}. Expected 8 or 11.");
        }

        /// \brief Checks whether the versions can be written to a supported binary packfile header.
        private void ValidateVersionMetadata()
        {
            ValidateFileVersion();
            ValidateContentsVersion();
        }

        private void ValidateContentsVersion()
        {
            if (ContentsVersionString is null || ContentsVersionString.Length > ContentsVersionSize
                || ContentsVersionString.Any(character => character is '\0' or > '\x7F'))
                throw new InvalidDataException($"HKX contentsversion must fit in {ContentsVersionSize} ASCII bytes and contain no NUL characters.");
        }

        /// \brief Rejects packfile layouts outside the Skyrim SE reader's supported format.
        internal void RequireSkyrimSELayout()
        {
            ValidateContentsVersion();
            if (FileVersion != 8 || ContentsVersionString != SkyrimSEContentsVersion || PointerSize != 8
                || Endian != 1 || PaddingOption != 0 || BaseClass != 1 || SectionCount != 3)
                throw new HKXUnsupportedFormatException(
                    $"Unsupported HKX packfile layout. Expected Skyrim SE with classversion 8, contentsversion '{SkyrimSEContentsVersion}', "
                    + "8-byte little-endian pointers, padding option 0, base class 1, and 3 sections. "
                    + $"Found classversion {FileVersion}, contentsversion '{ContentsVersionString}', pointer size {PointerSize}, "
                    + $"endian marker {Endian}, padding option {PaddingOption}, base class {BaseClass}, and {SectionCount} sections.");
        }

        /// \brief Reads a packfile header and sets the reader's byte order from its prefix.
        internal HKXHeader(BinaryReaderEx br)
        {
            long start = br.Position;
            Span<byte> prefix = stackalloc byte[EndianOffset + 1];
            ReadPrefix(br, start, prefix);

            // Low-level reads use the file-absolute endian probe even when the header starts later.
            if (start <= EndianOffset)
                br.BigEndian = prefix[EndianOffset - (int)start] == 0;
            else
            {
                br.StepIn(EndianOffset);
                br.BigEndian = br.ReadByte() == 0;
                br.StepOut();
            }

            // Both signature words have the same byte sequence in either order.
            Magic0 = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
            Magic1 = BinaryPrimitives.ReadUInt32LittleEndian(prefix[sizeof(uint)..]);
            UserTag = br.BigEndian ? BinaryPrimitives.ReadInt32BigEndian(prefix[0x08..])
                : BinaryPrimitives.ReadInt32LittleEndian(prefix[0x08..]);
            FileVersion = br.BigEndian ? BinaryPrimitives.ReadInt32BigEndian(prefix[0x0C..])
                : BinaryPrimitives.ReadInt32LittleEndian(prefix[0x0C..]);
            PointerSize = prefix[0x10];
            Endian = prefix[EndianOffset];
            PaddingOption = br.ReadByte();
            BaseClass = br.ReadByte();
            SectionCount = br.ReadInt32();
            ContentsSectionIndex = br.ReadInt32();
            ContentsSectionOffset = br.ReadInt32();
            ContentsClassNameSectionIndex = br.ReadInt32();
            ContentsClassNameSectionOffset = br.ReadInt32();
            ContentsVersionString = br.ReadFixStr(ContentsVersionSize, 0xFF, "contents version");
            RequireSkyrimSELayout();
            Flags = br.ReadInt32();
            MaxPredicate = br.ReadInt16();
            SectionOffset = br.ReadInt16();
            if (SectionOffset < -1)
                throw new InvalidDataException($"Invalid HKX section header offset {SectionOffset} at file offset 0x3E.");
            if (GetSectionHeaderExtensionLength(SectionOffset) is not int extensionLength)
                throw new HKXUnsupportedFormatException($"Unsupported HKX section header offset {SectionOffset} at file offset 0x3E.");

            if (extensionLength == 0) return;

            var extension = new byte[extensionLength];
            br.Stream.ReadExactly(extension);
            _sectionHeaderExtension = extension;
        }

        /// \brief Checks for a Havok binary signature and restores the seekable stream's position.
        /// \details Recognizes unsupported tagfiles so the binary reader can diagnose them.
        internal static bool HasHavokBinarySignature(Stream stream)
        {
            long start = stream.Position;
            try
            {
                Span<byte> signature = stackalloc byte[SignatureSize];
                int count = stream.ReadAtLeast(signature, SignatureSize, throwOnEndOfStream: false);
                ReadOnlySpan<byte> available = signature[..count];
                return available.SequenceEqual(PackfileSignature) || available.SequenceEqual(LegacyTagfileSignature)
                    || IsTag0Signature(available);
            }
            finally
            {
                stream.Position = start;
            }
        }

        private static bool IsTag0Signature(ReadOnlySpan<byte> signature) =>
            signature.StartsWith("TAG0"u8) || signature.Length == SignatureSize && signature[4..].SequenceEqual("TAG0"u8);

        /// \brief Classifies the signature before consuming the rest of the prefix.
        /// \details Signature rejection and a short base header leave the cursor at its entry position.
        private static void ReadPrefix(BinaryReaderEx br, long start, Span<byte> prefix)
        {
            var signature = prefix[..SignatureSize];
            int count = br.Stream.ReadAtLeast(signature, signature.Length, throwOnEndOfStream: false);

            try
            {
                if (IsTag0Signature(signature[..count]))
                    throw new HKXUnsupportedFormatException("Unsupported Havok TAG0 tagfile. Expected a Skyrim SE HKX packfile.");
                if (count == SignatureSize && signature.SequenceEqual(LegacyTagfileSignature))
                    throw new HKXUnsupportedFormatException("Unsupported legacy Havok binary tagfile. Expected a Skyrim SE HKX packfile.");
                if (count == SignatureSize && !signature.SequenceEqual(PackfileSignature))
                    throw new HKXUnsupportedFormatException("Unsupported binary format. Expected a Skyrim SE HKX packfile.");

                long length = br.Length;
                if (count < SignatureSize || length - start < 0x40)
                    throw new InvalidDataException($"Truncated HKX header at file offset 0x{length:X}. Expected at least 0x40 bytes.");
            }
            catch
            {
                br.Position = start;
                throw;
            }

            br.Stream.ReadExactly(prefix[SignatureSize..]);
        }

        internal void Write(BinaryWriterEx bw)
        {
            ValidateVersionMetadata();
            bw.WriteUInt32(Magic0);
            bw.WriteUInt32(Magic1);
            bw.WriteInt32(UserTag);
            bw.WriteInt32(FileVersion);
            bw.WriteByte(PointerSize);
            bw.WriteByte(Endian);
            bw.WriteByte(PaddingOption);
            bw.WriteByte(BaseClass);
            bw.WriteInt32(SectionCount);

            bw.WriteInt32(ContentsSectionIndex);
            bw.WriteInt32(ContentsSectionOffset);
            bw.WriteInt32(ContentsClassNameSectionIndex);
            bw.WriteInt32(ContentsClassNameSectionOffset);
            bw.WriteFixStr(ContentsVersionString, ContentsVersionSize, 0xFF);
            bw.WriteInt32(Flags);
            bw.WriteInt16(MaxPredicate);
            bw.WriteInt16(SectionOffset);

            if (_sectionHeaderExtension is { } extension)
                bw.WriteBytes(extension);
        }

        public static HKXHeader BotwWiiu()
        {
            return new HKXHeader("hk_2014.2.0-r1")
            {
                Magic0 = 0x57E0E057,
                Magic1 = 0x10C0C010,
                UserTag = 0,
                FileVersion = 0x0B,
                PointerSize = 4,
                Endian = 0,
                PaddingOption = 0,
                BaseClass = 1,
                SectionCount = 3,
                ContentsSectionIndex = 2,
                ContentsSectionOffset = 0,
                ContentsClassNameSectionIndex = 0,
                ContentsClassNameSectionOffset = 0x4B,
                Flags = 0,
                MaxPredicate = 21,
                SectionOffset = 0
            };
        }

        public static HKXHeader BotwNx()
        {
            return new HKXHeader("hk_2014.2.0-r1")
            {
                Magic0 = 0x57E0E057,
                Magic1 = 0x10C0C010,
                UserTag = 0,
                FileVersion = 0x0B,
                PointerSize = 8,
                Endian = 1,
                PaddingOption = 1,
                BaseClass = 1,
                SectionCount = 3,
                ContentsSectionIndex = 2,
                ContentsSectionOffset = 0,
                ContentsClassNameSectionIndex = 0,
                ContentsClassNameSectionOffset = 0x4B,
                Flags = 0,
                MaxPredicate = 21,
                SectionOffset = 0
            };
        }

        public static HKXHeader SkyrimSE()
        {
            return new HKXHeader(SkyrimSEContentsVersion)
            {
                Magic0 = 0x57E0E057,
                Magic1 = 0x10C0C010,
                UserTag = 0,
                FileVersion = 0x08,
                PointerSize = 8,
                Endian = 1,
                PaddingOption = 0,
                BaseClass = 1,
                SectionCount = 3,
                ContentsSectionIndex = 2,
                ContentsSectionOffset = 0,
                ContentsClassNameSectionIndex = 0,
                ContentsClassNameSectionOffset = 0x4B,
                Flags = 0,
                MaxPredicate = -1,
                SectionOffset = -1
            };
        }
    }

    internal interface Fixup
    {
    }

    internal class LocalFixup : Fixup
    {
        public LocalFixup()
        {
        }

        internal LocalFixup(BinaryReaderEx br, uint source, long recordOffset)
        {
            FileOffset = recordOffset;
            Src = source;
            Dst = br.ReadUInt32();
        }

        internal long FileOffset { get; }
        public uint Src { get; set; }
        public uint Dst { get; set; }

        internal void Write(BinaryWriterEx bw)
        {
            bw.WriteUInt32(Src);
            bw.WriteUInt32(Dst);
        }

        private bool Equals(LocalFixup other)
        {
            return Src == other.Src && Dst == other.Dst;
        }

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            return obj.GetType() == GetType() && Equals((LocalFixup)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Src, Dst);
        }
    }

    internal class GlobalFixup : Fixup
    {
        public GlobalFixup()
        {
        }

        internal GlobalFixup(BinaryReaderEx br, uint source, long recordOffset)
        {
            FileOffset = recordOffset;
            Src = source;
            DstSectionIndex = br.ReadUInt32();
            Dst = br.ReadUInt32();
        }

        internal long FileOffset { get; }
        public uint Src { get; set; }
        public uint DstSectionIndex { get; set; }
        public uint Dst { get; set; }

        internal void Write(BinaryWriterEx bw)
        {
            bw.WriteUInt32(Src);
            bw.WriteUInt32(DstSectionIndex);
            bw.WriteUInt32(Dst);
        }

        private bool Equals(GlobalFixup other)
        {
            return Src == other.Src && DstSectionIndex == other.DstSectionIndex && Dst == other.Dst;
        }

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            return obj.GetType() == GetType() && Equals((GlobalFixup)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Src, DstSectionIndex, Dst);
        }
    }

    internal class VirtualFixup : Fixup
    {
        internal VirtualFixup()
        {
        }

        internal VirtualFixup(BinaryReaderEx br, uint source)
        {
            Src = source;
            DstSectionIndex = br.ReadUInt32();
            Dst = br.ReadUInt32();
        }

        public uint Src { get; set; }
        public uint DstSectionIndex { get; set; }
        public uint Dst { get; set; }

        internal void Write(BinaryWriterEx bw)
        {
            bw.WriteUInt32(Src);
            bw.WriteUInt32(DstSectionIndex);
            bw.WriteUInt32(Dst);
        }

        private bool Equals(VirtualFixup other)
        {
            return Src == other.Src && DstSectionIndex == other.DstSectionIndex && Dst == other.Dst;
        }

        public override bool Equals(object? obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            return obj.GetType() == GetType() && Equals((VirtualFixup)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Src, DstSectionIndex, Dst);
        }
    }

    internal class HKXClassName
    {
        public string ClassName;
        public uint Signature;

        internal HKXClassName(string className, uint signature)
        {
            ClassName = className;
            Signature = signature;
        }

        public void Write(BinaryWriterEx bw) => WriteRecord(bw, captureNameOffset: false);

        /// \brief Writes the class-name record and returns the position of its name within the section.
        internal uint WriteWithNameOffset(BinaryWriterEx bw) => WriteRecord(bw, captureNameOffset: true);

        private uint WriteRecord(BinaryWriterEx bw, bool captureNameOffset)
        {
            bw.WriteUInt32(Signature);
            bw.WriteByte(0x09);
            uint nameOffset = captureNameOffset ? (uint)bw.Position : 0;
            bw.WriteASCII(ClassName, true);
            return nameOffset;
        }
    }

    // Class names data found in the __classnames__ section of the hkx
    internal class HKXClassNames
    {
        public Dictionary<uint, HKXClassName> OffsetClassNamesMap = new();

        /// \brief Reads class-name records, leaving the cursor at the start of any trailing padding.
        public void Read(BinaryReaderEx br)
        {
            OffsetClassNamesMap.Clear();
            // A record needs a signature, a separator, and at least the name's terminator.
            while (br.Length - br.Position > sizeof(uint) + sizeof(byte))
            {
                long recordStart = br.Position;
                uint signature = br.ReadUInt32();
                if (br.ReadByte() != 0x09)
                {
                    br.Position = recordStart;
                    break;
                }

                var stringStart = (uint)br.Position;
                string className = br.ReadASCII();
                if (className.Length == 0)
                    throw new InvalidDataException($"Empty HKX class name at __classnames__+0x{stringStart:X}.");
                OffsetClassNamesMap.Add(stringStart, new HKXClassName(className, signature));
            }
        }
    }

    internal class HKXSection
    {
        public readonly Dictionary<uint, GlobalFixup> _globalMap = new();

        public readonly Dictionary<uint, LocalFixup> _localMap = new();
        public readonly Dictionary<uint, VirtualFixup> _virtualMap = new();
        public List<GlobalFixup> GlobalFixups = new();

        public List<LocalFixup> LocalFixups = new();

        public byte[] SectionData = Array.Empty<byte>();
        internal uint AbsoluteDataStart { get; }
        private long AbsoluteDataEnd { get; }
        private uint LocalFixupsOffset { get; }
        private uint GlobalFixupsOffset { get; }
        private uint VirtualFixupsOffset { get; }
        private uint ExportsOffset { get; }
        private uint ImportsOffset { get; }
        internal PackFileSectionPadding Padding { get; private set; }
        public int SectionID;

        public string SectionTag;
        public List<VirtualFixup> VirtualFixups = new();

        public string ContentsVersionString;

        internal HKXSection(int sectionId, string sectionTag, string contentsVersionString)
        {
            SectionID = sectionId;
            SectionTag = sectionTag;
            ContentsVersionString = contentsVersionString;
        }

        internal HKXSection(BinaryReaderEx br, string contentsVersionString, int sectionId, string expectedTag)
        {
            SectionID = sectionId;
            ContentsVersionString = contentsVersionString;
            long headerOffset = br.Position;
            SectionTag = br.ReadFixStr(19, 0, $"section tag '{expectedTag}'");
            if (SectionTag != expectedTag)
                throw new InvalidDataException($"Expected HKX section '{expectedTag}', found '{SectionTag}' at file offset 0x{headerOffset:X}.");
            br.AssertByte(0xFF);
            AbsoluteDataStart = br.ReadUInt32();
            LocalFixupsOffset = br.ReadUInt32();
            GlobalFixupsOffset = br.ReadUInt32();
            VirtualFixupsOffset = br.ReadUInt32();
            ExportsOffset = br.ReadUInt32();
            ImportsOffset = br.ReadUInt32();
            var EndOffset = br.ReadUInt32();

            AbsoluteDataEnd = (long)AbsoluteDataStart + EndOffset;
            if (LocalFixupsOffset > int.MaxValue || LocalFixupsOffset > GlobalFixupsOffset ||
                GlobalFixupsOffset > VirtualFixupsOffset || VirtualFixupsOffset > ExportsOffset ||
                ExportsOffset > ImportsOffset || ImportsOffset > EndOffset || AbsoluteDataEnd > br.Length)
                throw new InvalidDataException($"Invalid region bounds in HKX section '{SectionTag}' at file offset 0x{headerOffset:X}.");
        }

        /// \brief Requires the section ranges to cover the file in header order, immediately after the header table.
        internal static void ValidateSectionBoundaries(HKXSection[] sections, long sectionHeadersEnd, long fileLength)
        {
            for (int i = 0; i < sections.Length; i++)
            {
                var section = sections[i];
                if (section.AbsoluteDataStart < sectionHeadersEnd)
                    throw new InvalidDataException($"HKX section '{section.SectionTag}' starts inside the section headers at file offset 0x{section.AbsoluteDataStart:X}.");
                for (int j = 0; j < i; j++)
                {
                    var other = sections[j];
                    if (Math.Max(section.AbsoluteDataStart, other.AbsoluteDataStart) < Math.Min(section.AbsoluteDataEnd, other.AbsoluteDataEnd))
                        throw new InvalidDataException($"HKX sections '{section.SectionTag}' and '{other.SectionTag}' overlap at file offset 0x{Math.Max(section.AbsoluteDataStart, other.AbsoluteDataStart):X}.");
                }
            }

            long expectedStart = sectionHeadersEnd;
            foreach (var section in sections)
            {
                if (section.AbsoluteDataStart > expectedStart)
                    throw new HKXUnsupportedFormatException($"Unsupported gap before HKX section '{section.SectionTag}' at file offset 0x{expectedStart:X}.");
                if (section.AbsoluteDataStart < expectedStart)
                    throw new HKXUnsupportedFormatException($"Unsupported order for HKX section '{section.SectionTag}' at file offset 0x{section.AbsoluteDataStart:X}.");
                expectedStart = section.AbsoluteDataEnd;
            }
            if (expectedStart < fileLength)
                throw new HKXUnsupportedFormatException($"Unsupported bytes after the last HKX section at file offset 0x{expectedStart:X}.");
        }

        /// \brief Reads modeled contents and rejects non-padding bytes in regions the writer cannot represent.
        internal void ReadContents(BinaryReaderEx br)
        {
            br.StepIn(AbsoluteDataStart);
            try
            {
                long dataEnd = (long)AbsoluteDataStart + LocalFixupsOffset;
                if (SectionTag == "__types__")
                    Padding = Padding with { Data = RequirePaddingOnly(br, dataEnd, "type data") };
                else
                    SectionData = br.ReadBytes((int)LocalFixupsOffset);

                if (SectionTag == "__data__")
                {
                    // A preceding padding region can shift the data section off absolute alignment.
                    int alignmentLength = SectionData.Length % 16;
                    if (SectionData.AsSpan(SectionData.Length - alignmentLength).IndexOfAnyExcept((byte)0xFF) == -1)
                        Padding = Padding with
                        {
                            Data = GetNoncanonicalPaddingLength(dataEnd - alignmentLength, alignmentLength)
                        };
                    ReadDataFixups(br);
                }
                else
                    Padding = Padding with
                    {
                        LocalFixups = RequirePaddingOnly(br, (long)AbsoluteDataStart + GlobalFixupsOffset, "fixup tables outside __data__"),
                        GlobalFixups = RequirePaddingOnly(br, (long)AbsoluteDataStart + VirtualFixupsOffset, "fixup tables outside __data__"),
                        VirtualFixups = RequirePaddingOnly(br, (long)AbsoluteDataStart + ExportsOffset, "fixup tables outside __data__"),
                    };

                Padding = Padding with
                {
                    Exports = RequirePaddingOnly(br, (long)AbsoluteDataStart + ImportsOffset, "exports", align: false),
                    Imports = RequirePaddingOnly(br, AbsoluteDataEnd, "external pointer imports", align: false),
                };
            }
            finally
            {
                br.StepOut();
            }
        }

        private int? RequirePaddingOnly(BinaryReaderEx br, long end, string content, bool align = true)
        {
            int? length = GetNoncanonicalPaddingLength(br.Position, end - br.Position, align);
            if (FindNonPaddingByte(br, end) is { } offset)
                throw new HKXUnsupportedFormatException($"Unsupported {content} in HKX section '{SectionTag}' at file offset 0x{offset:X}.");
            return length;
        }

        private static long? FindNonPaddingByte(BinaryReaderEx br, long end)
        {
            Span<byte> buffer = stackalloc byte[256];
            while (br.Position < end)
            {
                long start = br.Position;
                var chunk = buffer[..(int)Math.Min(buffer.Length, end - start)];
                br.Stream.ReadExactly(chunk);
                int index = chunk.IndexOfAnyExcept((byte)0xFF);
                if (index >= 0)
                    return start + index;
            }
            return null;
        }

        private static int? GetNoncanonicalPaddingLength(long start, long length, bool align = true)
        {
            long canonicalLength = align ? (16 - start % 16) % 16 : 0;
            if (length == canonicalLength)
                return null;
            if (length > int.MaxValue)
                throw new HKXUnsupportedFormatException($"Unsupported HKX padding length {length} at file offset 0x{start:X}.");
            return (int)length;
        }

        private void ReadDataFixups(BinaryReaderEx br)
        {
            int? localPadding = ReadFixupTable(br, GlobalFixupsOffset, 2 * sizeof(uint), "local",
                _localMap, LocalFixups, static (reader, source, offset) => new LocalFixup(reader, source, offset));
            int? globalPadding = ReadFixupTable(br, VirtualFixupsOffset, 3 * sizeof(uint), "global",
                _globalMap, GlobalFixups, static (reader, source, offset) => new GlobalFixup(reader, source, offset));
            int? virtualPadding = ReadFixupTable(br, ExportsOffset, 3 * sizeof(uint), "virtual",
                _virtualMap, VirtualFixups, static (reader, source, _) => new VirtualFixup(reader, source));
            Padding = Padding with { LocalFixups = localPadding, GlobalFixups = globalPadding, VirtualFixups = virtualPadding };
        }

        /// \brief Indexes fixups in file order and consumes the remaining padding up to the table boundary.
        /// \param readRecord Reads the rest of a fixup using the decoded source and the record's original file offset.
        private int? ReadFixupTable<T>(BinaryReaderEx br, uint endOffset, int recordSize, string kind,
            Dictionary<uint, T> bySource, List<T> records, Func<BinaryReaderEx, uint, long, T> readRecord) where T : Fixup
        {
            long end = (long)AbsoluteDataStart + endOffset;
            while (end - br.Position >= recordSize)
            {
                long recordOffset = br.Position;
                uint source = br.ReadUInt32();
                if (source == uint.MaxValue)
                {
                    br.Position = recordOffset;
                    break;
                }

                var fixup = readRecord(br, source, recordOffset);
                if (!bySource.TryAdd(source, fixup))
                    throw new InvalidDataException($"Duplicate {kind} fixup for {DescribeLocation(source)} at table file offset 0x{recordOffset:X}.");
                records.Add(fixup);
            }

            return ReadTablePadding(br, end, $"{kind} fixup table in '{SectionTag}'");
        }

        /// \brief Checks and measures padding after the final complete record in a packfile table.
        private static int? ReadTablePadding(BinaryReaderEx br, long end, string table, long fileOffsetBase = 0)
        {
            int? length = GetNoncanonicalPaddingLength(fileOffsetBase + br.Position, end - br.Position);
            if (FindNonPaddingByte(br, end) is { } offset)
                throw new InvalidDataException($"Unexpected bytes after the last record in the HKX {table} at file offset 0x{fileOffsetBase + offset:X}.");
            return length;
        }

        /// \brief Validates fixup records and reports recoverable layout issues.
        internal static void ValidatePackFileFixups(HKXHeader header, HKXClassNames classNames,
            HKXSection[] sections, HKXSection dataSection,
            Action<long, HKXIssueKind, string>? report, Action<long, uint>? repairUInt32 = null)
        {
            var signatures = new Dictionary<string, uint>(StringComparer.Ordinal);
            foreach (var section in sections)
            {
                foreach (var fixup in section.LocalFixups)
                {
                    section.ValidatePointerSource(fixup.Src, header.PointerSize, "local");
                    if (fixup.Dst >= section.SectionData.Length)
                        throw new InvalidDataException($"Local HKX fixup at {section.DescribeLocation(fixup.Src)} targets offset 0x{fixup.Dst:X} outside its section.");
                    if (section._globalMap.ContainsKey(fixup.Src))
                        throw new InvalidDataException($"Pointer slot {section.DescribeLocation(fixup.Src)} has both local and global fixups.");
                }

                GlobalFixup? previousGlobalFixup = null;
                foreach (var fixup in section.GlobalFixups)
                {
                    section.ValidatePointerSource(fixup.Src, header.PointerSize, "global");
                    if (fixup.DstSectionIndex >= sections.Length || fixup.Dst >= sections[fixup.DstSectionIndex].SectionData.Length)
                        throw new InvalidDataException($"Global HKX fixup at {section.DescribeLocation(fixup.Src)} targets invalid section {fixup.DstSectionIndex} or offset 0x{fixup.Dst:X}.");
                    if (previousGlobalFixup is not null && fixup.Src < previousGlobalFixup.Src)
                        report?.Invoke(fixup.FileOffset, HKXIssueKind.Structure,
                            $"Unsorted global fixup in '{section.SectionTag}': source 0x{fixup.Src:X} follows 0x{previousGlobalFixup.Src:X}.");
                    previousGlobalFixup = fixup;
                }

                foreach (var fixup in section.VirtualFixups)
                {
                    if (fixup.Src >= section.SectionData.Length || fixup.DstSectionIndex != 0 ||
                        !classNames.OffsetClassNamesMap.TryGetValue(fixup.Dst, out var className))
                        throw new InvalidDataException($"Invalid class-name virtual fixup at {section.DescribeLocation(fixup.Src)}.");
                    if (signatures.TryGetValue(className.ClassName, out var signature))
                    {
                        if (signature != className.Signature)
                            throw new InvalidDataException($"Havok class '{className.ClassName}' has conflicting signatures " +
                                $"0x{signature:X8} and 0x{className.Signature:X8} at {section.DescribeLocation(fixup.Src)}.");
                    }
                    else
                    {
                        signatures.Add(className.ClassName, className.Signature);
                    }
                }
            }

            // The root object's validated fixup is authoritative for its redundant header class reference.
            if (header.ContentsSectionIndex != dataSection.SectionID || header.ContentsSectionOffset < 0 ||
                !dataSection._virtualMap.TryGetValue((uint)header.ContentsSectionOffset, out var root))
                return;

            bool wrongSection = header.ContentsClassNameSectionIndex != root.DstSectionIndex;
            bool wrongOffset = header.ContentsClassNameSectionOffset != root.Dst;
            if (wrongSection || wrongOffset)
                report?.Invoke(wrongSection ? 0x20 : 0x24, HKXIssueKind.Structure,
                    $"The HKX header's root class name reference differs from the root object's virtual fixup to section {root.DstSectionIndex}+0x{root.Dst:X}.");
            if (wrongSection)
                repairUInt32?.Invoke(0x20, root.DstSectionIndex);
            if (wrongOffset)
                repairUInt32?.Invoke(0x24, root.Dst);
        }

        private string DescribeLocation(uint offset) => $"{SectionTag}+0x{offset:X} (file offset 0x{(long)AbsoluteDataStart + offset:X})";

        private void ValidatePointerSource(uint offset, byte pointerSize, string kind)
        {
            if ((long)offset + pointerSize > SectionData.Length)
                throw new InvalidDataException($"The source of the {kind} HKX fixup at {DescribeLocation(offset)} falls outside the section data.");
            if (SectionData.AsSpan((int)offset, pointerSize).IndexOfAnyExcept((byte)0) >= 0)
                throw new InvalidDataException($"The {kind} HKX fixup at {DescribeLocation(offset)} has a nonzero pointer slot.");
        }

        public void WriteHeader(BinaryWriterEx bw)
        {
            bw.WriteFixStr(SectionTag, 19);
            bw.WriteByte(0xFF);
            bw.ReserveUInt32("absoffset" + SectionID);
            bw.ReserveUInt32("locoffset" + SectionID);
            bw.ReserveUInt32("globoffset" + SectionID);
            bw.ReserveUInt32("virtoffset" + SectionID);
            bw.ReserveUInt32("expoffset" + SectionID);
            bw.ReserveUInt32("impoffset" + SectionID);
            bw.ReserveUInt32("endoffset" + SectionID);

            // Does Skyrim SE omit this padding?
            if (ContentsVersionString == "hk_2010.2.0-r1") return;
            bw.WriteUInt32(0xFFFFFFFF);
            bw.WriteUInt32(0xFFFFFFFF);
            bw.WriteUInt32(0xFFFFFFFF);
            bw.WriteUInt32(0xFFFFFFFF);
        }

        public void WriteData(BinaryWriterEx bw) => WriteData(bw, new ArraySegment<byte>(SectionData));

        /// \brief Writes the logical section bytes and fixups, retaining source padding lengths when supplied.
        internal void WriteData(BinaryWriterEx bw, ArraySegment<byte> sectionData, PackFileSectionPadding padding = default)
        {
            int dataPadding = GetPaddingLength(bw.Position + sectionData.Count, padding.Data);
            long dataLength = (long)sectionData.Count + dataPadding;
            RequireWritableLength(bw.Position + dataLength);
            foreach (var fixup in LocalFixups)
                if (fixup.Dst >= dataLength)
                    throw new InvalidDataException($"Local HKX fixup for {SectionTag}+0x{fixup.Src:X} targets 0x{fixup.Dst:X} outside the emitted section data.");

            var absoluteOffset = checked((uint)bw.Position);
            bw.FillUInt32("absoffset" + SectionID, absoluteOffset);
            bw.Stream.Write(sectionData.Array!, sectionData.Offset, sectionData.Count);
            WritePadding(bw, dataPadding);

            WriteFixupTable(bw, absoluteOffset, "locoffset", LocalFixups, padding.LocalFixups,
                static (writer, fixup) => fixup.Write(writer));
            WriteFixupTable(bw, absoluteOffset, "globoffset", GlobalFixups, padding.GlobalFixups,
                static (writer, fixup) => fixup.Write(writer));
            WriteFixupTable(bw, absoluteOffset, "virtoffset", VirtualFixups, padding.VirtualFixups,
                static (writer, fixup) => fixup.Write(writer));

            bw.FillUInt32("expoffset" + SectionID, checked((uint)(bw.Position - absoluteOffset)));
            WritePadding(bw, padding.Exports, align: false);

            bw.FillUInt32("impoffset" + SectionID, checked((uint)(bw.Position - absoluteOffset)));
            WritePadding(bw, padding.Imports, align: false);

            bw.FillUInt32("endoffset" + SectionID, checked((uint)(bw.Position - absoluteOffset)));
        }

        /// \brief Fills the section-relative table offset, writes fixups in list order, and emits trailing padding.
        private void WriteFixupTable<T>(BinaryWriterEx bw, uint absoluteOffset, string offsetName, List<T> fixups,
            int? padding, Action<BinaryWriterEx, T> writeRecord) where T : Fixup
        {
            bw.FillUInt32(offsetName + SectionID, checked((uint)(bw.Position - absoluteOffset)));
            foreach (var fixup in fixups)
                writeRecord(bw, fixup);
            WritePadding(bw, padding);
        }

        private static void WritePadding(BinaryWriterEx bw, int? length, bool align = true)
        {
            int remaining = GetPaddingLength(bw.Position, length, align);
            ArgumentOutOfRangeException.ThrowIfNegative(remaining);
            RequireWritableLength(bw.Position + remaining);
            if (remaining == 0)
                return;

            Span<byte> buffer = stackalloc byte[256];
            buffer.Fill(0xFF);
            while (remaining > 0)
            {
                int count = Math.Min(remaining, buffer.Length);
                bw.Stream.Write(buffer[..count]);
                remaining -= count;
            }
        }

        private static int GetPaddingLength(long position, int? length, bool align = true) =>
            length ?? (align ? (int)((16 - position % 16) % 16) : 0);

        private static void RequireWritableLength(long length)
        {
            if (length > Array.MaxLength)
                throw new HKXUnsupportedFormatException("The HKX packfile exceeds the maximum length supported for binary verification.");
        }

        /// \brief Rewrites parsed global fixups in source-offset order using their existing table slots.
        internal void SortStoredGlobalFixups(BinaryWriterEx writer)
        {
            var ordered = GlobalFixups.OrderBy(fixup => fixup.Src).ToArray();
            for (int i = 0; i < ordered.Length; i++)
            {
                var original = GlobalFixups[i];
                if (ReferenceEquals(original, ordered[i]))
                    continue;

                writer.Position = original.FileOffset;
                ordered[i].Write(writer);
            }
        }

        // Only use for a classnames structure after preliminary deserialization
        internal HKXClassNames ReadClassnames(BinaryReaderEx _br)
        {
            var br = new BinaryReaderEx(_br.BigEndian, _br.USizeLong, SectionData)
            {
                ValidationIssue = _br.ValidationIssue is { } report
                    ? (offset, kind, message) => report((long)AbsoluteDataStart + offset, kind, message)
                    : null
            };
            var classnames = new HKXClassNames();
            classnames.Read(br);
            Padding = Padding with { Data = ReadTablePadding(br, br.Length, "class name table", AbsoluteDataStart) };
            return classnames;
        }
    }
}
