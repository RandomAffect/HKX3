using System.Buffers.Binary;
using System.Numerics;

namespace HKX3.Tests.Support;

internal static class PackFileFixture
{
    internal static PackFile Create(IHavokObject root, HKXHeader header) => new(header, root, new());

    internal static byte[] WriteHKX(IHavokObject root, HKXHeader header)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(Create(root, header), stream);
        return stream.ToArray();
    }

    /// \brief Adds a region to the empty type data or export table of a Skyrim SE fixture.
    internal static (byte[] Bytes, int Offset) WriteHKXWithUnmodeledRegion(bool typeSection, byte firstByte)
    {
        const int typeHeader = 0x40 + 0x30;
        const int dataHeader = typeHeader + 0x30;
        const int absoluteStart = 0x14;
        const int localFixups = 0x18;
        const int exports = 0x24;
        const int imports = 0x28;
        const int end = 0x2C;
        const int regionLength = 16;

        byte[] bytes = WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        int dataStart = ReadWord(dataHeader + absoluteStart);
        int exportsOffset = ReadWord(dataHeader + exports);
        int offset = typeSection ? ReadWord(typeHeader + absoluteStart) : dataStart + exportsOffset;
        int suffixLength = bytes.Length - offset;
        Array.Resize(ref bytes, bytes.Length + regionLength);
        Array.Copy(bytes, offset, bytes, offset + regionLength, suffixLength);
        bytes.AsSpan(offset, regionLength).Fill(0xFF);
        bytes[offset] = firstByte;

        if (typeSection)
        {
            for (int field = localFixups; field <= end; field += sizeof(uint))
                WriteWord(typeHeader + field, regionLength);
            WriteWord(dataHeader + absoluteStart, dataStart + regionLength);
        }
        else
        {
            WriteWord(dataHeader + imports, exportsOffset + regionLength);
            WriteWord(dataHeader + end, exportsOffset + regionLength);
        }

        return (bytes, offset);

        int ReadWord(int wordOffset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(wordOffset));
        void WriteWord(int wordOffset, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(wordOffset), value);
    }

    internal static hkSimpleLocalFrame CreateParentChain(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        hkSimpleLocalFrame? frame = null;
        for (int level = 0; level < length; level++)
            frame = new hkSimpleLocalFrame { m_parentFrame = frame, m_name = null, m_transform = Matrix4x4.Identity };
        return frame!;
    }

    internal static void WriteParentChainHKX(Stream output, int length)
    {
        // The legacy root-only writer discovers standalone definitions with queues.
        new PackFileSerializer().Serialize(CreateParentChain(length), new BinaryWriterEx(output), HKXHeader.SkyrimSE());
    }

    internal static string ParentChainId(int level) => $"urn:uuid:00000000-0000-0000-0000-{level:x12}";

    internal static void WriteParentChainXML(Stream output, int length)
    {
        using var writer = new StreamWriter(output, leaveOpen: true);
        writer.WriteLine($"""<hkx3packfile toplevelobject="{ParentChainId(1)}">""");
        writer.WriteLine("""<hksection name="__data__">""");
        for (int level = 1; level <= length; level++)
        {
            writer.Write($"""<hkobject name="{ParentChainId(level)}" class="hkSimpleLocalFrame">""");
            if (level < length)
                writer.Write($"""<hkparam name="parentFrame">{ParentChainId(level + 1)}</hkparam>""");
            writer.WriteLine("</hkobject>");
        }
        writer.WriteLine("</hksection></hkx3packfile>");
    }
}
