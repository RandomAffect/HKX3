using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3
{
    public class HKXHeader
    {
        private const int ContentsVersionSize = 16;
        private const string SkyrimSEContentsVersion = "hk_2010.2.0-r1";

        public byte BaseClass;
        public int ContentsClassNameSectionIndex;
        public int ContentsClassNameSectionOffset;
        public int ContentsSectionIndex;
        public int ContentsSectionOffset;
        public string ContentsVersionString;
        public byte Endian;
        public int FileVersion;
        public int Flags;
        public uint Magic0;
        public uint Magic1;
        public short MaxPredicate;
        public byte PaddingOption;
        public byte PointerSize;
        public int SectionCount;
        public short SectionOffset;
        public short Unk40;
        public short Unk42;
        public uint Unk44;
        public uint Unk48;
        public uint Unk4C;
        public int UserTag;

        private HKXHeader(string contentsVersionString)
        {
            ContentsVersionString = contentsVersionString;
        }

        internal HKXHeader Copy() => (HKXHeader)MemberwiseClone();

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

        internal HKXHeader(BinaryReaderEx br)
        {
            Magic0 = br.ReadUInt32();
            Magic1 = br.ReadUInt32();
            UserTag = br.ReadInt32();
            FileVersion = br.ReadInt32();
            PointerSize = br.ReadByte();
            Endian = br.ReadByte();
            PaddingOption = br.ReadByte();
            BaseClass = br.ReadByte();
            SectionCount = br.ReadInt32();
            ContentsSectionIndex = br.ReadInt32();
            ContentsSectionOffset = br.ReadInt32();
            ContentsClassNameSectionIndex = br.ReadInt32();
            ContentsClassNameSectionOffset = br.ReadInt32();
            ContentsVersionString = br.ReadFixStr(ContentsVersionSize);
            RequireSkyrimSELayout();
            Flags = br.ReadInt32();
            MaxPredicate = br.ReadInt16();
            SectionOffset = br.ReadInt16();
            if (SectionOffset < -1)
                throw new InvalidDataException($"Invalid HKX section header offset {SectionOffset} at file offset 0x3E.");

            if (SectionOffset != 16) return;

            Unk40 = br.ReadInt16();
            Unk42 = br.ReadInt16();
            Unk44 = br.ReadUInt32();
            Unk48 = br.ReadUInt32();
            Unk4C = br.ReadUInt32();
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

            if (SectionOffset != 16) return;

            bw.WriteInt16(Unk40);
            bw.WriteInt16(Unk42);
            bw.WriteUInt32(Unk44);
            bw.WriteUInt32(Unk48);
            bw.WriteUInt32(Unk4C);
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
                SectionOffset = 0,
                Unk40 = 20,
                Unk42 = 0,
                Unk44 = 0,
                Unk48 = 0,
                Unk4C = 0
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
                SectionOffset = 0,
                Unk40 = 20,
                Unk42 = 0,
                Unk44 = 0,
                Unk48 = 0,
                Unk4C = 0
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
                SectionOffset = -1,
                Unk40 = 0,
                Unk42 = 0,
                Unk44 = 0,
                Unk48 = 0,
                Unk4C = 0
            };
        }
    }

    public interface Fixup
    {
    }

    public class LocalFixup : Fixup
    {
        public LocalFixup()
        {
        }

        internal LocalFixup(BinaryReaderEx br)
        {
            Src = br.ReadUInt32();
            Dst = br.ReadUInt32();
        }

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

    public class GlobalFixup : Fixup
    {
        public GlobalFixup()
        {
        }

        internal GlobalFixup(BinaryReaderEx br)
        {
            FileOffset = br.Position;
            Src = br.ReadUInt32();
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

    public class VirtualFixup : Fixup
    {
        internal VirtualFixup()
        {
        }

        internal VirtualFixup(BinaryReaderEx br)
        {
            Src = br.ReadUInt32();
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

    public class HKXClassName
    {
        public string ClassName;
        public uint Signature;

        internal HKXClassName(string className, uint signature)
        {
            ClassName = className;
            Signature = signature;
        }

        internal HKXClassName(BinaryReaderEx br)
        {
            Signature = br.ReadUInt32();
            br.AssertByte(0x09); // Seems random but ok
            ClassName = br.ReadASCII();
        }

        public void Write(BinaryWriterEx bw)
        {
            bw.WriteUInt32(Signature);
            bw.WriteByte(0x09);
            bw.WriteASCII(ClassName, true);
        }
    }

    // Class names data found in the __classnames__ section of the hkx
    internal class HKXClassNames
    {
        public Dictionary<uint, HKXClassName> OffsetClassNamesMap = new();

        public void Read(BinaryReaderEx br, bool validate = false)
        {
            OffsetClassNamesMap.Clear();
            while (true)
            {
                if (br.Position >= br.Length || br.Position + 5 >= br.Length)
                {
                    break;
                }

                br.ReadUInt32(); // signature
                var separator = br.ReadByte();
                if (separator != 0x09)
                {
                    if (validate) br.Position -= 5;
                    break;
                }
                br.Position -= 5;

                var stringStart = (uint)br.Position + 5;
                var className = new HKXClassName(br);
                if (validate && className.ClassName.Length == 0)
                    throw new InvalidDataException($"Empty HKX class name at __classnames__+0x{stringStart:X}.");
                OffsetClassNamesMap.Add(stringStart, className);
                if (br.Position == br.Length) break;
            }
        }
    }

    public class HKXSection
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
            SectionTag = br.ReadFixStr(19);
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

        /// \brief Checks the section ranges against the full header table and each other before reading their contents.
        internal static void ValidateSectionBoundaries(HKXSection[] sections, long sectionHeadersEnd)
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
        }

        /// \brief Reads modeled contents and rejects non-padding bytes in regions the writer cannot represent.
        internal void ReadContents(BinaryReaderEx br, bool validate)
        {
            br.StepIn(AbsoluteDataStart);
            try
            {
                long dataEnd = (long)AbsoluteDataStart + LocalFixupsOffset;
                long exportsStart = (long)AbsoluteDataStart + ExportsOffset;
                if (SectionTag == "__types__")
                    RequirePaddingOnly(br, dataEnd, "type data");
                else
                    SectionData = br.ReadBytes((int)LocalFixupsOffset);

                if (SectionTag == "__data__")
                    ReadDataFixups(br, validate);
                else
                    RequirePaddingOnly(br, exportsStart, "fixup tables outside __data__");

                br.Position = exportsStart;
                RequirePaddingOnly(br, (long)AbsoluteDataStart + ImportsOffset, "exports");
                RequirePaddingOnly(br, AbsoluteDataEnd, "external pointer imports");
            }
            finally
            {
                br.StepOut();
            }
        }

        private void RequirePaddingOnly(BinaryReaderEx br, long end, string content)
        {
            Span<byte> buffer = stackalloc byte[256];
            while (br.Position < end)
            {
                long start = br.Position;
                var chunk = buffer[..(int)Math.Min(buffer.Length, end - start)];
                br.Stream.ReadExactly(chunk);
                int index = chunk.IndexOfAnyExcept((byte)0xFF);
                if (index >= 0)
                    throw new HKXUnsupportedFormatException($"Unsupported {content} in HKX section '{SectionTag}' at file offset 0x{start + index:X}.");
            }
        }

        private void ReadDataFixups(BinaryReaderEx br, bool validate)
        {
            // Local fixups
            for (var i = 0; i < (GlobalFixupsOffset - LocalFixupsOffset) / 8; i++)
                if (br.ReadUInt32() != 0xFFFFFFFF)
                {
                    br.Position -= 4;
                    var f = new LocalFixup(br);
                    if (!_localMap.TryAdd(f.Src, f))
                        throw new InvalidDataException($"Duplicate local fixup for {DescribeLocation(f.Src)} at table file offset 0x{br.Position - 8:X}.");
                    LocalFixups.Add(f);
                }
                else if (validate) break;

            if (validate)
                ValidatePadding(br, (long)AbsoluteDataStart + GlobalFixupsOffset, $"local fixup table in '{SectionTag}'");

            // Global fixups
            br.Position = (long)AbsoluteDataStart + GlobalFixupsOffset;
            for (var i = 0; i < (VirtualFixupsOffset - GlobalFixupsOffset) / 12; i++)
                if (br.ReadUInt32() != 0xFFFFFFFF)
                {
                    br.Position -= 4;
                    var f = new GlobalFixup(br);
                    if (!_globalMap.TryAdd(f.Src, f))
                        throw new InvalidDataException($"Duplicate global fixup for {DescribeLocation(f.Src)} at table file offset 0x{br.Position - 12:X}.");
                    GlobalFixups.Add(f);
                }
                else if (validate) break;

            if (validate)
                ValidatePadding(br, (long)AbsoluteDataStart + VirtualFixupsOffset, $"global fixup table in '{SectionTag}'");

            // Virtual fixups
            br.Position = (long)AbsoluteDataStart + VirtualFixupsOffset;
            for (var i = 0; i < (ExportsOffset - VirtualFixupsOffset) / 12; i++)
                if (br.ReadUInt32() != 0xFFFFFFFF)
                {
                    br.Position -= 4;
                    var f = new VirtualFixup(br);
                    if (!_virtualMap.TryAdd(f.Src, f))
                        throw new InvalidDataException($"Duplicate virtual fixup for {DescribeLocation(f.Src)} at table file offset 0x{br.Position - 12:X}.");
                    VirtualFixups.Add(f);
                }
                else if (validate) break;

            if (validate)
                ValidatePadding(br, (long)AbsoluteDataStart + ExportsOffset, $"virtual fixup table in '{SectionTag}'");
        }

        /// \brief Checks padding after the final complete record in a packfile table.
        private static void ValidatePadding(BinaryReaderEx br, long end, string table, long fileOffsetBase = 0)
        {
            while (br.Position < end)
                if (br.ReadByte() != 0xFF)
                    throw new InvalidDataException($"Unexpected bytes after the last record in the HKX {table} at file offset 0x{fileOffsetBase + br.Position - 1:X}.");
        }

        /// \brief Validates fixup records and reports recoverable layout issues.
        internal static void ValidatePackFileFixups(HKXHeader header, HKXClassNames classNames,
            HKXSection[] sections, HKXSection dataSection,
            Action<long, HKXIssueKind, string> report, Action<long, uint>? repairUInt32 = null)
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
                        report(fixup.FileOffset, HKXIssueKind.Structure,
                            $"Unsorted global fixup in '{section.SectionTag}': source 0x{fixup.Src:X} follows 0x{previousGlobalFixup.Src:X}.");
                    previousGlobalFixup = fixup;
                }

                foreach (var fixup in section.VirtualFixups)
                {
                    if (fixup.Src >= section.SectionData.Length || fixup.DstSectionIndex != 0 ||
                        !classNames.OffsetClassNamesMap.TryGetValue(fixup.Dst, out var className))
                        throw new InvalidDataException($"Virtual HKX fixup at {section.DescribeLocation(fixup.Src)} has an invalid source or class name reference.");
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
                report(wrongSection ? 0x20 : 0x24, HKXIssueKind.Structure,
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

        /// \brief Writes the logical section bytes and fixups without copying the writer's buffer.
        internal void WriteData(BinaryWriterEx bw, ArraySegment<byte> sectionData)
        {
            var absoluteOffset = (uint)bw.Position;
            bw.FillUInt32("absoffset" + SectionID, absoluteOffset);
            bw.Stream.Write(sectionData.Array!, sectionData.Offset, sectionData.Count);
            while (bw.Position % 16 != 0) bw.WriteByte(0xFF); // 16 byte align

            // Local fixups
            bw.FillUInt32("locoffset" + SectionID, (uint)bw.Position - absoluteOffset);
            foreach (var loc in LocalFixups) loc.Write(bw);
            while (bw.Position % 16 != 0) bw.WriteByte(0xFF); // 16 byte align

            // Global fixups
            bw.FillUInt32("globoffset" + SectionID, (uint)bw.Position - absoluteOffset);
            foreach (var glob in GlobalFixups) glob.Write(bw);
            while (bw.Position % 16 != 0) bw.WriteByte(0xFF); // 16 byte align

            // Virtual fixups
            bw.FillUInt32("virtoffset" + SectionID, (uint)bw.Position - absoluteOffset);
            foreach (var virt in VirtualFixups) virt.Write(bw);
            while (bw.Position % 16 != 0) bw.WriteByte(0xFF); // 16 byte align

            bw.FillUInt32("expoffset" + SectionID, (uint)bw.Position - absoluteOffset);
            bw.FillUInt32("impoffset" + SectionID, (uint)bw.Position - absoluteOffset);
            bw.FillUInt32("endoffset" + SectionID, (uint)bw.Position - absoluteOffset);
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
        internal HKXClassNames ReadClassnames(BinaryReaderEx _br, bool validate = false)
        {
            var br = new BinaryReaderEx(_br.BigEndian, _br.USizeLong, SectionData)
            {
                ValidationIssue = _br.ValidationIssue is { } report
                    ? (offset, kind, message) => report((long)AbsoluteDataStart + offset, kind, message)
                    : null
            };
            var classnames = new HKXClassNames();
            classnames.Read(br, validate);
            if (validate)
                ValidatePadding(br, br.Length, "class name table", AbsoluteDataStart);
            return classnames;
        }
    }
}
