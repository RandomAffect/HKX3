using System.Buffers.Binary;
using System.Numerics;

namespace HKX3.Tests.Support;

internal static class PackFileFixture
{
    private const string RootEventId = "urn:uuid:00000000-0000-0000-0000-000000000001";
    private const string OtherEventId = "urn:uuid:00000000-0000-0000-0000-000000000002";
    private const string StringPayloadId = "urn:uuid:00000000-0000-0000-0000-000000000003";

    internal static PackFile Create(IHavokObject root, HKXHeader header) => new(header, root, new());

    internal static byte[] WriteHKX(IHavokObject root, HKXHeader header)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(Create(root, header), stream);
        return stream.ToArray();
    }

    /// \brief Creates a block with mixed masks, linear splines, a constant scalar and preserved float bytes.
    internal static hkaSplineCompressedAnimation CreateMixedSpline(bool unsupportedRotation = false)
    {
        byte[] data =
        [
            unsupportedRotation ? (byte)13 : (byte)5, 152, 150, 4, 235, 0, 0, 0, 0, 165, 182, 199,
            1, 0, 1, 0, 0, 1, 1, 222, 0, 0, 0, 128, 0, 0, 128, 63, 0, 0, 255, 255,
            1, 0, 1, 0, 0, 1, 1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 241, 242, 243,
            69, 35, 161, 127,
            0, 0, 128, 63, 244, 245, 246, 247
        ];
        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(new SplineRecordLayout(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0,
            2, 1, 2, 1, 3,
            BitConverter.SingleToUInt32Bits(0.25f), BitConverter.SingleToUInt32Bits(0.25f),
            BitConverter.SingleToUInt32Bits(0.5f), BitConverter.SingleToUInt32Bits(2f),
            12, data.Length, [0], [56], [12, 56], [56]), data);
        return animation;
    }

    /// \brief Creates a Skyrim SE binary fixture with explicit header metadata.
    internal static byte[] WriteHKXWithHeaderMetadata(int userTag, int flags, short maxPredicate)
    {
        var header = HKXHeader.SkyrimSE();
        header.UserTag = userTag;
        byte[] bytes = WriteHKX(new hkRootLevelContainer(), header);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x38), flags);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(0x3C), maxPredicate);
        return bytes;
    }

    internal static byte[] WriteHKXWithIncompatibleEventPayload(bool targetAlreadyRead = true)
    {
        const int dataHeader = 0x40 + 2 * 0x30;
        const int absoluteStart = 0x14;
        const int globalFixups = 0x1C;
        using var xml = new MemoryStream();
        WriteEventXML(xml, StringPayloadId);
        xml.Position = 0;
        var pack = Util.ReadXML(xml, HKXHeader.SkyrimSE());
        using var hkx = new MemoryStream();
        Util.WriteHKX(pack, hkx);
        byte[] bytes = hkx.ToArray();
        var events = BinaryWriterOracle.ReadDefinitionsByOffset(hkx)
            .Where(definition => definition.ClassName == nameof(hkbEvent)).ToArray();
        uint target = events[targetAlreadyRead ? 0 : 1].Offset;
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataHeader + absoluteStart));
        int globalFixup = dataStart + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataHeader + globalFixups));
        // Redirect the fixture's sole global fixup from the payload to a valid event definition.
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(globalFixup + 2 * sizeof(uint)), target);
        return bytes;
    }

    internal static void WriteXMLWithIncompatibleEventPayload(Stream stream, bool targetAlreadyRead = true) =>
        WriteEventXML(stream, targetAlreadyRead ? RootEventId : OtherEventId);

    private static void WriteEventXML(Stream stream, string target)
    {
        using var writer = new StreamWriter(stream, leaveOpen: true);
        writer.Write($"""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{RootEventId}">
              <hksection name="__data__">
                <hkobject name="{RootEventId}" class="hkbEvent">
                  <hkparam name="payload">{target}</hkparam>
                </hkobject>
                <hkobject name="{OtherEventId}" class="hkbEvent" />
                <hkobject name="{StringPayloadId}" class="hkbStringEventPayload">
                  <hkparam name="data">payload</hkparam>
                </hkobject>
              </hksection>
            </hkx3packfile>
            """);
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
        writer.WriteLine($"""<hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{ParentChainId(1)}">""");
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
