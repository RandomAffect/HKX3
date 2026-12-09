using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class PackFileFixupFidelityTests
{
    private const int DataHeader = 0x40 + 2 * 0x30;
    private const int DataStart = DataHeader + 0x14;
    private const int LocalFixups = DataHeader + 0x18;
    private const int GlobalFixups = DataHeader + 0x1C;
    private const int VirtualFixups = DataHeader + 0x20;
    private const int Exports = DataHeader + 0x24;
    private const int DataEnd = DataHeader + 0x2C;

    [TestMethod]
    [DataRow(false, "local")]
    [DataRow(true, "global")]
    public void ReadAndCheckRejectFixupInObjectAlignment(bool global, string kind)
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkbEvent(), HKXHeader.SkyrimSE());
        const int unusedSlot = 24;
        Assert.AreEqual(unusedSlot + sizeof(ulong), ReadWord(bytes, LocalFixups));
        Assert.AreEqual(0L, BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(ReadWord(bytes, DataStart) + unusedSlot)));

        byte[] record = new byte[16];
        record.AsSpan().Fill(0xFF);
        WriteWord(record, 0, unusedSlot);
        WriteWord(record, sizeof(uint), global ? 2 : 0);
        if (global)
            WriteWord(record, 2 * sizeof(uint), 0);
        bytes = InsertBefore(bytes, global ? VirtualFixups : GlobalFixups, record);

        AssertRejected<InvalidDataException>(bytes, $"Unrepresented {kind} HKX fixup", "__data__+0x18", "file offset");
    }

    [TestMethod]
    public void PresentEmptyArrayFixupSurvivesBothRoundTrips()
    {
        byte[] bytes = WritePresentEmptyArray();
        using var input = new MemoryStream(bytes);
        Assert.IsTrue(Util.CheckHKX(input, (_, message) => Assert.Fail(message)));

        var pack = Util.ReadHKX(bytes);
        Assert.AreEqual(0, ((hkRootLevelContainer)pack.Root).m_namedVariants.Count);
        CollectionAssert.AreEqual(bytes, WriteHKX(pack), "HKX to HKX changed the empty array fixup.");

        using var xml = new MemoryStream();
        Util.WriteXML(pack, xml);
        xml.Position = 0;
        var fromXml = Util.ReadXML(xml, HKXHeader.SkyrimSE());
        CollectionAssert.AreEqual(bytes, WriteHKX(fromXml), "HKX through XML changed the empty array fixup.");
    }

    [TestMethod]
    public void PopulatingPresentEmptyArrayReplacesItsOldFixup()
    {
        const int oldTarget = sizeof(ulong);
        var pack = ReadWithLayout(WritePresentEmptyArray());
        ((hkRootLevelContainer)pack.Root).m_namedVariants = [new hkRootLevelContainerNamedVariant { m_name = "Added" }];

        byte[] edited = WriteHKX(pack);
        int destination = ReadLocalFixups(edited)[0];
        Assert.AreNotEqual(oldTarget, destination);
        var reopened = Util.ReadHKX(edited);
        var variants = ((hkRootLevelContainer)reopened.Root).m_namedVariants;
        Assert.AreEqual("Added", variants.Single().m_name);
        CollectionAssert.AreEqual(edited, WriteHKX(reopened));
    }

    [TestMethod]
    public void GrowthRebuildsMovedPresentEmptyFixupWithoutPopulatingNullArrays()
    {
        const int parentIndices = 0x18;
        const int bones = 0x28;
        var skeleton = new hkaSkeleton { m_name = "Rig" };
        var root = new hkRootLevelContainer
        {
            m_namedVariants = [new() { m_name = "Source", m_className = nameof(hkaSkeleton), m_variant = skeleton }]
        };
        byte[] bytes = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
        int originalSkeleton = FindSkeleton(bytes);
        byte[] emptyRecord = new byte[16];
        emptyRecord.AsSpan(2 * sizeof(uint)).Fill(0xFF);
        WriteWord(emptyRecord, 0, originalSkeleton + parentIndices);
        WriteWord(emptyRecord, sizeof(uint), originalSkeleton + sizeof(ulong));
        bytes = InsertBefore(bytes, GlobalFixups, emptyRecord);
        var pack = ReadWithLayout(bytes);
        CollectionAssert.AreEqual(bytes, WriteHKX(pack));
        ((hkRootLevelContainer)pack.Root).m_namedVariants[0].m_name += new string('X', 64);

        byte[] grown = WriteHKX(pack);
        int movedSkeleton = FindSkeleton(grown);
        Assert.IsTrue(movedSkeleton > originalSkeleton);
        var fixups = ReadLocalFixups(grown);
        Assert.IsTrue(fixups.TryGetValue(movedSkeleton + parentIndices, out int target));
        Assert.IsTrue(target >= 0 && target < ReadWord(grown, LocalFixups));
        Assert.IsFalse(fixups.ContainsKey(movedSkeleton + bones));
        var reopened = Util.ReadHKX(grown);
        var reopenedSkeleton = (hkaSkeleton)((hkRootLevelContainer)reopened.Root).m_namedVariants[0].m_variant!;
        Assert.IsEmpty(reopenedSkeleton.m_parentIndices);
        Assert.IsEmpty(reopenedSkeleton.m_bones);
        CollectionAssert.AreEqual(grown, WriteHKX(reopened));

        static int FindSkeleton(byte[] bytes)
        {
            using var binary = new MemoryStream(bytes);
            return checked((int)BinaryWriterOracle.ReadDefinitionsByOffset(binary)
                .Single(definition => definition.ClassName == nameof(hkaSkeleton)).Offset);
        }
    }

    [TestMethod]
    public void ChangedLayoutReportsTheOriginalPreservationSlots()
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkaSkeleton { m_name = "Rig" }, HKXHeader.SkyrimSE());
        int dataStart = ReadWord(bytes, DataStart);
        int localStart = dataStart + ReadWord(bytes, LocalFixups);
        int stringOffset = ReadWord(bytes, localStart + sizeof(uint));
        Assert.AreEqual((byte)'R', bytes[dataStart + stringOffset]);
        bytes[dataStart + stringOffset] = 0xE9;

        // Keep the parentIndices array empty, with an authored pointer slot in the second local fixup record.
        const int parentIndices = 0x18;
        const int emptyTarget = 0x8;
        int secondLocal = localStart + 2 * sizeof(uint);
        Assert.AreEqual(-1, ReadWord(bytes, secondLocal));
        WriteWord(bytes, secondLocal, parentIndices);
        WriteWord(bytes, secondLocal + sizeof(uint), emptyTarget);

        // The root virtual fixup stays authoritative when the header references a different class.
        const int rootClassOffset = 0x24;
        const int preservedClassOffset = 0x5;
        Assert.AreNotEqual(preservedClassOffset, ReadWord(bytes, rootClassOffset));
        WriteWord(bytes, rootClassOffset, preservedClassOffset);

        var pack = Util.ReadHKX(bytes);
        CollectionAssert.AreEqual(bytes, WriteHKX(pack));
        ((hkaSkeleton)pack.Root).m_name += new string('X', 32);

        var error = Assert.ThrowsExactly<InvalidDataException>(() => WriteHKX(pack));
        StringAssert.Contains(error.Message, "Cannot verify the original slots");
        StringAssert.Contains(error.Message, $"string byte 0xE9 at __data__+0x{stringOffset:X}");
        StringAssert.Contains(error.Message,
            $"empty-array fixup at __data__+0x{parentIndices:X} pointing to __data__+0x{emptyTarget:X}");
        StringAssert.Contains(error.Message, $"header root class reference to section 0+0x{preservedClassOffset:X}");
    }

    [TestMethod]
    public void RemovingDataPaddingRejectsAnEmptyArrayFixupPointingIntoIt()
    {
        byte[] padding = new byte[15];
        padding.AsSpan().Fill(0xFF);
        byte[] bytes = InsertBefore(WritePresentEmptyArray(), LocalFixups, padding);
        int localStart = ReadWord(bytes, LocalFixups);
        int fixupDestination = ReadWord(bytes, DataStart) + localStart + sizeof(uint);
        WriteWord(bytes, fixupDestination, localStart - 1);

        using var input = new MemoryStream(bytes);
        Assert.IsTrue(Util.CheckHKX(input, (_, message) => Assert.Fail(message)));
        var pack = Util.ReadHKX(bytes);
        CollectionAssert.AreEqual(bytes, WriteHKX(pack));

        using var xml = new MemoryStream();
        Util.WriteXML(pack, xml);
        xml.Position = 0;
        CollectionAssert.AreEqual(bytes, WriteHKX(Util.ReadXML(xml, HKXHeader.SkyrimSE())));

        xml.Position = 0;
        var document = XDocument.Load(xml);
        XNamespace layout = "urn:hkx3:layout";
        var dataPadding = document.Descendants(layout + "padding")
            .Single(element => (string?)element.Attribute("section") == "__data__");
        Assert.AreEqual(15, (int?)dataPadding.Attribute("data"));
        dataPadding.SetAttributeValue("data", 0);
        using var editedXml = new MemoryStream();
        document.Save(editedXml);
        editedXml.Position = 0;
        var edited = Util.ReadXML(editedXml, HKXHeader.SkyrimSE());

        var error = Assert.ThrowsExactly<InvalidDataException>(() => WriteHKX(edited));
        StringAssert.Contains(error.Message, "outside the emitted section data");
    }

    [TestMethod]
    [DataRow(GlobalFixups, "local", 8, false)]
    [DataRow(GlobalFixups, "local", 8, true)]
    [DataRow(VirtualFixups, "global", 12, false)]
    [DataRow(VirtualFixups, "global", 12, true)]
    [DataRow(Exports, "virtual", 12, false)]
    [DataRow(Exports, "virtual", 12, true)]
    public void ReadAndCheckRejectNonPaddingAfterFixupRecords(int boundary, string table, int recordSize, bool sentinel)
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        int paddingStart = ReadWord(bytes, DataStart) + ReadWord(bytes, boundary);
        byte[] padding = new byte[sentinel ? recordSize : 1];
        padding.AsSpan().Fill(0xFF);
        padding[^1] = 0x42;
        bytes = InsertBefore(bytes, boundary, padding);

        AssertRejected<InvalidDataException>(bytes, $"{table} fixup table", $"file offset 0x{paddingStart + padding.Length - 1:X}");
    }

    [TestMethod]
    public void ReadAndCheckRejectSharedLocalStorageTheWriterCannotReproduce()
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer
        {
            m_namedVariants = [new hkRootLevelContainerNamedVariant { m_name = "shared", m_className = "shared" }],
        }, HKXHeader.SkyrimSE());
        int localStart = ReadWord(bytes, DataStart) + ReadWord(bytes, LocalFixups);
        const int localRecordSize = 2 * sizeof(uint);
        int firstString = localStart + localRecordSize;
        int secondString = firstString + localRecordSize;
        Assert.AreNotEqual(ReadWord(bytes, firstString + sizeof(uint)), ReadWord(bytes, secondString + sizeof(uint)));
        WriteWord(bytes, secondString + sizeof(uint), ReadWord(bytes, firstString + sizeof(uint)));

        AssertRejected<HKXUnsupportedFormatException>(bytes, "HKX cannot be reproduced without changes at file offset");
    }

    private static byte[] WritePresentEmptyArray()
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        byte[] record = new byte[16];
        record.AsSpan(sizeof(ulong)).Fill(0xFF);
        // namedVariants starts at offset zero. The target owns no payload when the array is empty.
        WriteWord(record, sizeof(uint), sizeof(ulong));
        return InsertBefore(bytes, GlobalFixups, record);
    }

    private static byte[] WriteHKX(PackFile pack)
    {
        using var stream = new MemoryStream();
        Util.WriteHKX(pack, stream);
        return stream.ToArray();
    }

    private static PackFile ReadWithLayout(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return Util.ReadHKXWithLayout(stream);
    }

    private static Dictionary<int, int> ReadLocalFixups(byte[] bytes)
    {
        var fixups = new Dictionary<int, int>();
        int dataStart = ReadWord(bytes, DataStart);
        int tableEnd = dataStart + ReadWord(bytes, GlobalFixups);
        for (int entry = dataStart + ReadWord(bytes, LocalFixups); entry + 2 * sizeof(uint) <= tableEnd; entry += 2 * sizeof(uint))
        {
            int source = ReadWord(bytes, entry);
            if (source == -1)
                break;
            fixups.Add(source, ReadWord(bytes, entry + sizeof(uint)));
        }
        return fixups;
    }

    private static void AssertRejected<TException>(byte[] bytes, params string[] diagnosticParts)
        where TException : Exception
    {
        var readError = Assert.ThrowsExactly<TException>(() => Util.ReadHKX(bytes));
        foreach (string part in diagnosticParts)
            StringAssert.Contains(readError.Message, part);

        using var stream = new MemoryStream(bytes);
        var checkError = Assert.ThrowsExactly<TException>(() => Util.CheckHKX(stream, (_, message) => Assert.Fail(message)));
        Assert.AreEqual(readError.Message, checkError.Message);
    }

    private static byte[] InsertBefore(byte[] bytes, int boundary, byte[] content)
    {
        int offset = ReadWord(bytes, DataStart) + ReadWord(bytes, boundary);
        byte[] extended = new byte[bytes.Length + content.Length];
        bytes.AsSpan(0, offset).CopyTo(extended);
        content.CopyTo(extended, offset);
        bytes.AsSpan(offset).CopyTo(extended.AsSpan(offset + content.Length));
        for (int field = boundary; field <= DataEnd; field += sizeof(uint))
            WriteWord(extended, field, ReadWord(bytes, field) + content.Length);
        return extended;
    }

    private static int ReadWord(byte[] bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));

    private static void WriteWord(byte[] bytes, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);
}
