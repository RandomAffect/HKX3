using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;

namespace HKX3.Tests;

[TestClass]
public class PackFileFixupOrderTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ImportedFixupTableOrderSurvivesBothRoundTrips(bool bigEndian)
    {
        var header = HKXHeader.SkyrimSE();
        header.Endian = bigEndian ? (byte)0 : (byte)1;
        byte[] source = WriteUnsortedFixture(header);

        var packFile = Util.ReadHKX(source);
        CollectionAssert.AreEqual(source, WriteHKX(packFile), "HKX to HKX changed the source fixup order.");

        using var xml = new MemoryStream();
        Util.WriteXML(packFile, xml);
        xml.Position = 0;
        var fromXML = Util.ReadXML(xml, header);
        CollectionAssert.AreEqual(source, WriteHKX(fromXML), "HKX through XML changed the source fixup order.");
    }

    [TestMethod]
    public void ImportedFixupOrderDoesNotRestoreOldTargetsAfterEdits()
    {
        var header = HKXHeader.SkyrimSE();
        var packFile = Util.ReadHKX(WriteUnsortedFixture(header));
        var variants = ((hkRootLevelContainer)packFile.Root).m_namedVariants;

        const string resizedName = "A longer name that changes the offsets of the payload definitions";
        variants[0]!.m_name = resizedName;
        (variants[0]!.m_variant, variants[1]!.m_variant) = (variants[1]!.m_variant, variants[0]!.m_variant);

        var restored = ((hkRootLevelContainer)Util.ReadHKX(WriteHKX(packFile)).Root).m_namedVariants;
        Assert.AreEqual(resizedName, restored[0]!.m_name);
        Assert.AreEqual("second value", ((hkbStringEventPayload)restored[0]!.m_variant!).m_data);
        Assert.AreEqual("first value", ((hkbStringEventPayload)restored[1]!.m_variant!).m_data);
    }

    private static byte[] WriteUnsortedFixture(HKXHeader header)
    {
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new[] { Variant("first"), Variant("second") }
        };
        byte[] bytes = PackFileFixture.WriteHKX(root, header);

        const int dataSectionHeader = 0x40 + 2 * 0x30;
        int dataStart = ReadWord(dataSectionHeader + 0x14);
        int localStart = dataStart + ReadWord(dataSectionHeader + 0x18);
        int globalStart = dataStart + ReadWord(dataSectionHeader + 0x1C);
        int virtualStart = dataStart + ReadWord(dataSectionHeader + 0x20);
        int exportsStart = dataStart + ReadWord(dataSectionHeader + 0x24);

        // Swap two complete records per table without moving objects, changing offsets, or touching padding.
        SwapFirstTwoRecords(localStart, globalStart, 2 * sizeof(uint));
        SwapFirstTwoRecords(globalStart, virtualStart, 3 * sizeof(uint));
        SwapFirstTwoRecords(virtualStart, exportsStart, 3 * sizeof(uint));
        return bytes;

        int ReadWord(int offset) => header.Endian == 0
            ? BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(offset))
            : BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));

        void SwapFirstTwoRecords(int start, int end, int recordSize)
        {
            Assert.IsTrue(end - start >= 2 * recordSize);
            Assert.AreNotEqual(-1, ReadWord(start + recordSize));
            var first = bytes.AsSpan(start, recordSize);
            var second = bytes.AsSpan(start + recordSize, recordSize);
            byte[] saved = first.ToArray();
            second.CopyTo(first);
            saved.CopyTo(second);
        }

        static hkRootLevelContainerNamedVariant Variant(string name) => new()
        {
            m_name = name,
            m_className = nameof(hkbStringEventPayload),
            m_variant = new hkbStringEventPayload { m_data = $"{name} value" }
        };
    }

    private static byte[] WriteHKX(PackFile packFile)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(packFile, stream);
        return stream.ToArray();
    }
}
