using System.Buffers.Binary;
using System.Text;
using System.Xml.Linq;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class PackFileEnvelopeTests
{
    private const int SectionHeaderSize = 0x30;
    private const int ClassSectionHeader = 0x40;
    private const int TypeSectionHeader = ClassSectionHeader + SectionHeaderSize;
    private const int DataSectionHeader = TypeSectionHeader + SectionHeaderSize;
    private const int SectionStartField = 0x14;
    private const int LocalFixupsField = 0x18;
    private const int GlobalFixupsField = 0x1C;
    private const int VirtualFixupsField = 0x20;
    private const int ExportsField = 0x24;
    private const int SectionEndField = 0x2C;
    private const int SectionTableOffsetField = 0x3E;

    [TestMethod]
    [DataRow((byte)0x42)]
    [DataRow((byte)0xFF)]
    public void ReadingAndCheckingRejectBytesAfterTheLastSection(byte value)
    {
        byte[] original = WriteEmptyPackfile();
        byte[] bytes = [.. original, value];

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes,
            "bytes after the last HKX section", original.Length);
    }

    [TestMethod]
    public void ReadingAndCheckingRejectTheGapBeforeTheDataSection()
    {
        const int gapLength = 16;
        byte[] original = WriteEmptyPackfile();
        int dataStart = ReadWord(original, DataSectionHeader + SectionStartField);
        byte[] gap = new byte[gapLength];
        gap[0] = 0x42;
        byte[] bytes = [.. original.AsSpan(0, dataStart), .. gap, .. original.AsSpan(dataStart)];
        WriteWord(bytes, DataSectionHeader + SectionStartField, dataStart + gapLength);

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes, "gap before HKX section '__data__'", dataStart);
    }

    [TestMethod]
    [DataRow(0x37, "HKX contents version")]
    [DataRow(DataSectionHeader + 9, "HKX section tag '__data__'")]
    public void ReadingAndCheckingRejectUnmodeledBytesInFixedWidthStrings(int offset, string field)
    {
        byte[] bytes = WriteEmptyPackfile();
        bytes[offset] = 0x42;

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes, field, offset);
    }

    [TestMethod]
    public void ReadingAndCheckingRejectUnsupportedSectionTableOffsets()
    {
        const short extensionLength = 32;
        byte[] bytes = WriteEmptyPackfileWithHeaderExtension(extensionLength);

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes,
            "Unsupported HKX section header offset 32", SectionTableOffsetField);
    }

    [TestMethod]
    [DataRow((short)0)]
    [DataRow((short)16)]
    public void SupportedSectionTableOffsetsSurviveBothRoundTrips(short extensionLength)
    {
        byte[] bytes = WriteEmptyPackfileWithHeaderExtension(extensionLength);

        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(15)]
    public void ReadingAndCheckingRejectTruncatedSectionHeaderExtension(int availableExtensionBytes)
    {
        byte[] complete = WriteEmptyPackfileWithHeaderExtension(16);
        byte[] bytes = complete[..(ClassSectionHeader + availableExtensionBytes)];

        Assert.ThrowsExactly<EndOfStreamException>(() => Util.ReadHKX(bytes));
        using var stream = new MemoryStream(bytes);
        Assert.ThrowsExactly<EndOfStreamException>(() => Util.CheckHKX(stream, (_, message) => Assert.Fail(message)));
    }

    [TestMethod]
    [DataRow("sectionOffset='32'", "The sectionOffset attribute requires -1, 0, or 16", 2)]
    [DataRow("sectionHeaderExtension='00'", "The sectionOffset attribute requires -1, 0, or 16", 2)]
    [DataRow("sectionOffset='16'", "A sectionOffset of 16 requires 32 hexadecimal digits in sectionHeaderExtension", 2)]
    [DataRow("sectionOffset='16' sectionHeaderExtension='00'",
        "A sectionOffset of 16 requires 32 hexadecimal digits in sectionHeaderExtension", 2)]
    [DataRow("sectionOffset='16' sectionHeaderExtension='0102030405060708090A0B0C0D0E0F0Z'",
        "A sectionOffset of 16 requires 32 hexadecimal digits in sectionHeaderExtension", 2)]
    [DataRow("sectionOffset='0' sectionHeaderExtension='00'",
        "The sectionHeaderExtension attribute requires a sectionOffset of 16", 3)]
    public void XMLRejectsInvalidSectionHeaderMetadata(string layoutAttributes, string diagnostic, int line)
    {
        const string rootId = "urn:uuid:efd7343c-e05c-48a5-b4aa-7c6663f07356";
        string source = $"""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{rootId}">
              <hkx3:layout xmlns:hkx3="urn:hkx3:layout"
                {layoutAttributes}/>
              <hksection name="__data__">
                <hkobject name="{rootId}" class="hkRootLevelContainer" />
              </hksection>
            </hkx3packfile>
            """;
        using var xml = new MemoryStream(Encoding.UTF8.GetBytes(source));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(xml, HKXHeader.SkyrimSE()));

        Assert.AreEqual($"{diagnostic} at line {line}.", error.Message);
    }

    [TestMethod]
    public void ReadingAndCheckingRejectNonPaddingAtTheEndOfTheClassNameTable()
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkbStringEventPayload { m_data = "payload" }, HKXHeader.SkyrimSE());
        int classStart = ReadWord(bytes, ClassSectionHeader + SectionStartField);
        int classLength = ReadWord(bytes, ClassSectionHeader + LocalFixupsField);
        int offset = classStart + classLength - 1;
        Assert.AreEqual((byte)0xFF, bytes[offset]);
        bytes[offset] = 0x42;

        AssertReadAndCheckReject<InvalidDataException>(bytes, "class name table", offset);
    }

    [TestMethod]
    public void ReadingAndCheckingRejectClassNameOrderThatTheWriterCannotReproduce()
    {
        const int classRecordPrefixLength = 5;
        byte[] original = WriteEmptyPackfile();
        int classStart = ReadWord(original, ClassSectionHeader + SectionStartField);
        int firstEnd = Array.IndexOf(original, (byte)0, classStart + classRecordPrefixLength) + 1;
        int secondEnd = Array.IndexOf(original, (byte)0, firstEnd + classRecordPrefixLength) + 1;
        // Swap two built-in class records. The used class record and its fixup keep their original offsets.
        byte[] bytes = [.. original.AsSpan(0, classStart), .. original.AsSpan(firstEnd, secondEnd - firstEnd),
            .. original.AsSpan(classStart, firstEnd - classStart), .. original.AsSpan(secondEnd)];

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes, "cannot be reproduced", classStart);
    }

    [TestMethod]
    public void ReadingAndCheckingRejectPayloadWithAnUnaddressedAllocation()
    {
        byte[] allocation = new byte[16];
        allocation[0] = 0x42;
        byte[] bytes = ExtendRegion(DataSectionHeader, LocalFixupsField, allocation);

        AssertReadAndCheckReject<HKXUnsupportedFormatException>(bytes,
            "cannot be reproduced", DataSectionHeader + LocalFixupsField);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AcceptedTypeAndExportPaddingSurvivesBothRoundTrips(bool typeSection)
    {
        var (bytes, _) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection, 0xFF);

        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    public void AcceptedPaddingInTypeFixupTableSurvivesBothRoundTrips()
    {
        var (bytes, _) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection: true, 0xFF);
        WriteWord(bytes, TypeSectionHeader + LocalFixupsField, 0);

        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    public void AcceptedTypePaddingCanShiftTheDataSectionOffAbsoluteAlignment()
    {
        byte[] bytes = ExtendRegion(TypeSectionHeader, LocalFixupsField, CreatePadding(13));
        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    public void XMLPaddingCannotExceedTheBinaryVerificationLimit()
    {
        byte[] bytes = ExtendRegion(TypeSectionHeader, LocalFixupsField, CreatePadding(16));
        using var xml = new MemoryStream();
        Util.WriteXML(Util.ReadHKX(bytes), xml);
        xml.Position = 0;
        var document = XDocument.Load(xml);
        XNamespace layout = "urn:hkx3:layout";
        document.Descendants(layout + "padding").Single().SetAttributeValue("data", int.MaxValue);
        using var edited = new MemoryStream();
        document.Save(edited);
        edited.Position = 0;
        var pack = Util.ReadXML(edited, HKXHeader.SkyrimSE());
        using var binary = new MemoryStream();

        var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.WriteHKX(pack, binary));
        StringAssert.Contains(error.Message, "maximum length supported for binary verification");
    }

    [TestMethod]
    public void AcceptedClassNamePaddingSurvivesBothRoundTrips()
    {
        byte[] bytes = ExtendRegion(ClassSectionHeader, LocalFixupsField, CreatePadding(16));
        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    [DataRow(GlobalFixupsField)]
    [DataRow(VirtualFixupsField)]
    [DataRow(ExportsField)]
    public void AcceptedDataFixupPaddingSurvivesBothRoundTrips(int paddingEndField)
    {
        byte[] bytes = ExtendRegion(DataSectionHeader, paddingEndField, CreatePadding(16));
        AssertBothRoundTrips(bytes);
    }

    [TestMethod]
    public void AcceptedImportPaddingSurvivesBothRoundTrips()
    {
        byte[] bytes = ExtendRegion(DataSectionHeader, SectionEndField, CreatePadding(13));
        AssertBothRoundTrips(bytes);
    }

    private static void AssertReadAndCheckReject<T>(byte[] bytes, string diagnostic, int offset) where T : Exception
    {
        var readError = Assert.ThrowsExactly<T>(() => Util.ReadHKX(bytes));
        using var stream = new MemoryStream(bytes);
        var checkError = Assert.ThrowsExactly<T>(() => Util.CheckHKX(stream,
            (_, message) => Assert.Fail(message)));

        StringAssert.Contains(readError.Message, diagnostic);
        StringAssert.Contains(readError.Message, $"file offset 0x{offset:X}");
        Assert.AreEqual(readError.Message, checkError.Message);
    }

    private static void AssertBothRoundTrips(byte[] bytes)
    {
        using var input = new MemoryStream(bytes);
        Assert.IsTrue(Util.CheckHKX(input, (_, message) => Assert.Fail(message)));

        var pack = Util.ReadHKX(bytes);
        using var binary = new MemoryStream();
        Util.WriteHKX(pack, binary);
        CollectionAssert.AreEqual(bytes, binary.ToArray());

        using var xml = new MemoryStream();
        Util.WriteXML(pack, xml);
        xml.Position = 0;
        using var rebuilt = new MemoryStream();
        Util.WriteHKX(Util.ReadXML(xml, HKXHeader.SkyrimSE()), rebuilt);
        CollectionAssert.AreEqual(bytes, rebuilt.ToArray());
    }

    private static byte[] WriteEmptyPackfile() =>
        PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());

    private static byte[] WriteEmptyPackfileWithHeaderExtension(short extensionLength)
    {
        byte[] original = WriteEmptyPackfile();
        var extension = new byte[extensionLength];
        for (int index = 0; index < extension.Length; index++)
            extension[index] = checked((byte)(index + 1));
        byte[] bytes = [.. original.AsSpan(0, ClassSectionHeader), .. extension, .. original.AsSpan(ClassSectionHeader)];
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(SectionTableOffsetField), extensionLength);
        for (int section = ClassSectionHeader; section <= DataSectionHeader; section += SectionHeaderSize)
        {
            int sectionStart = section + SectionStartField + extensionLength;
            WriteWord(bytes, sectionStart, ReadWord(bytes, sectionStart) + extensionLength);
        }
        return bytes;
    }

    private static byte[] ExtendRegion(int sectionHeader, int regionEndField, byte[] extension)
    {
        byte[] original = WriteEmptyPackfile();
        int sectionStart = ReadWord(original, sectionHeader + SectionStartField);
        int insertion = sectionStart + ReadWord(original, sectionHeader + regionEndField);
        byte[] bytes = [.. original.AsSpan(0, insertion), .. extension, .. original.AsSpan(insertion)];
        for (int field = regionEndField; field <= SectionEndField; field += sizeof(uint))
        {
            int offset = sectionHeader + field;
            WriteWord(bytes, offset, ReadWord(original, offset) + extension.Length);
        }
        for (int section = sectionHeader + SectionHeaderSize; section <= DataSectionHeader; section += SectionHeaderSize)
        {
            int offset = section + SectionStartField;
            WriteWord(bytes, offset, ReadWord(original, offset) + extension.Length);
        }
        return bytes;
    }

    private static byte[] CreatePadding(int length)
    {
        byte[] bytes = new byte[length];
        bytes.AsSpan().Fill(0xFF);
        return bytes;
    }

    private static int ReadWord(byte[] bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));

    private static void WriteWord(byte[] bytes, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);
}
