using System.Buffers.Binary;
using System.Numerics;
using System.Xml.Linq;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class PackFileBinaryLayoutTests
{
    private const int DataStartField = 0x40 + 2 * 0x30 + 0x14;
    private static string SkeletonFixture => Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ScalarEditKeepsOriginalOffsetsAndUntouchedBytes(bool preserveRawString)
    {
        byte[] bytes = CreateEventBinary();
        using var original = new MemoryStream(bytes);
        var definitions = BinaryWriterOracle.ReadDefinitionsByOffset(original);
        if (preserveRawString)
        {
            const uint payloadTextSlot = 16;
            uint payload = definitions.Single(definition => definition.ClassName == nameof(hkbStringEventPayload)).Offset;
            int textOffset = ReadLocalAllocationFileOffset(bytes, payload + payloadTextSlot);
            Assert.AreEqual((byte)'A', bytes[textOffset]);
            bytes[textOffset] = 0xE9;
        }

        var pack = ReadTrackedBinary(bytes);
        var baseline = pack.BinaryLayout;
        Assert.IsNotNull(baseline);
        CollectionAssert.AreEquivalent(definitions.Select(definition => definition.Offset).ToArray(),
            baseline.Records.Select(record => record.Location.Offset).ToArray());
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, pack.ClassifyBinaryLayout());

        ((hkbEvent)pack.Root).m_id = 5;
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, pack.ClassifyBinaryLayout());

        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DataStartField));
        var eventOffset = definitions.Single(definition => definition.ClassName == nameof(hkbEvent)).Offset;
        var idBytes = bytes.AsSpan(checked(dataStart + (int)eventOffset));
        Assert.AreEqual(1, BinaryPrimitives.ReadInt32LittleEndian(idBytes));
        BinaryPrimitives.WriteInt32LittleEndian(idBytes, 5);
        CollectionAssert.AreEqual(bytes, WriteBinary(pack));
    }

    [TestMethod]
    public void StringGrowthIsDetectedWhenAlignmentKeepsTheFileLengthUnchanged()
    {
        byte[] bytes = CreateEventBinary();
        var pack = ReadTrackedBinary(bytes);
        var payload = (hkbStringEventPayload)((hkbEvent)pack.Root).m_payload!;
        var originalString = pack.BinaryLayout!.Allocations.Single(slot => slot.ObjectId == pack.GetObjectId(payload));

        payload.m_data = "AB";
        Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, pack.ClassifyBinaryLayout());
        byte[] edited = WriteBinary(pack);
        Assert.AreEqual(bytes.Length, edited.Length);

        var reopened = ReadTrackedBinary(edited);
        var reopenedPayload = (hkbStringEventPayload)((hkbEvent)reopened.Root).m_payload!;
        var grownString = reopened.BinaryLayout!.Allocations.Single(slot => slot.ObjectId == reopened.GetObjectId(reopenedPayload));
        Assert.AreEqual("AB", reopenedPayload.m_data);
        Assert.AreEqual(originalString.Offset, grownString.Offset);
        Assert.AreEqual(originalString.Length + 1, grownString.Length);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GrowingStringRelocatesUntouchedRawBoneName(bool throughXml)
    {
        var fixture = Util.ReadXML(SkeletonFixture);
        byte[] bytes = WriteBinary(fixture);
        int originalNameOffset = ReadSecondBoneNameOffset(bytes);
        Assert.AreEqual((byte)'J', bytes[originalNameOffset]);
        bytes[originalNameOffset] = 0xE9;

        var pack = ReadTrackedBinary(bytes);
        if (throughXml)
        {
            using var xml = new MemoryStream();
            Util.WriteXML(pack, xml);
            xml.Position = 0;
            pack = Util.ReadXML(xml);
        }

        var skeleton = (hkaSkeleton)pack.Root;
        Assert.AreEqual("?oint", skeleton.m_bones[1].m_name);
        string grownName = new('S', 48);
        skeleton.m_name = grownName;
        Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, pack.ClassifyBinaryLayout());

        byte[] edited = WriteBinary(pack);
        int movedNameOffset = ReadSecondBoneNameOffset(edited);
        Assert.AreNotEqual(originalNameOffset, movedNameOffset);
        Assert.AreEqual((byte)0xE9, edited[movedNameOffset]);
        var reopened = (hkaSkeleton)Util.ReadHKX(edited).Root;
        Assert.AreEqual(grownName, reopened.m_name);
        Assert.AreEqual("?oint", reopened.m_bones[1].m_name);
        CollectionAssert.AreEqual(skeleton.m_parentIndices.ToArray(), reopened.m_parentIndices.ToArray());

        static int ReadSecondBoneNameOffset(byte[] snapshot)
        {
            const uint bonesArraySlot = 40;
            const uint secondBoneOffset = 16;
            int dataStart = BinaryPrimitives.ReadInt32LittleEndian(snapshot.AsSpan(DataStartField));
            uint secondBone = checked((uint)(ReadLocalAllocationFileOffset(snapshot, bonesArraySlot) - dataStart)) + secondBoneOffset;
            return ReadLocalAllocationFileOffset(snapshot, secondBone);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ShorteningAcrossAlignmentPreservesOriginalOffsetsAndPadding(bool presentEmptyArray)
    {
        var fixture = Util.ReadXML(SkeletonFixture);
        var skeleton = (hkaSkeleton)fixture.Root;
        string originalName = new('L', 48);
        skeleton.m_name = originalName;
        skeleton.m_floatSlots = ["Existing", null];
        byte[] original = WriteBinary(fixture);
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(DataStartField));
        int nameOffset = ReadLocalAllocationFileOffset(original, 16);
        int originalTextEnd = nameOffset + originalName.Length + 1;
        int floatSlotsOffset = ReadLocalAllocationFileOffset(original, 88);
        int floatNameOffset = ReadLocalAllocationFileOffset(original, (uint)(floatSlotsOffset - dataStart));
        int floatNameEnd = floatNameOffset + "Existing".Length + 1;
        Assert.AreEqual((byte)0, original[originalTextEnd]);
        Assert.AreEqual((byte)0, original[floatNameEnd]);
        original[originalTextEnd] = 0xA5;
        original[floatNameEnd] = 0xC6;
        if (presentEmptyArray)
        {
            int globalFixups = dataStart + BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(DataStartField + 8));
            int spareFixup = globalFixups - 8;
            Assert.AreEqual(-1, BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(spareFixup)));
            // The empty localFrames array owns a pointer slot. Its target consumes no storage in the string allocation.
            BinaryPrimitives.WriteInt32LittleEndian(original.AsSpan(spareFixup), 104);
            BinaryPrimitives.WriteInt32LittleEndian(original.AsSpan(spareFixup + 4), nameOffset - dataStart + 16);
        }
        var pack = ReadTrackedBinary(original);
        var editedSkeleton = (hkaSkeleton)pack.Root;
        editedSkeleton.m_name = "Short";
        editedSkeleton.m_floatSlots[0] = "Name";
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, pack.ClassifyBinaryLayout());

        byte[] edited = WriteBinary(pack);
        original.AsSpan(nameOffset, originalTextEnd - nameOffset).Clear();
        original.AsSpan(floatNameOffset, floatNameEnd - floatNameOffset).Clear();
        "Short\0"u8.CopyTo(original.AsSpan(nameOffset));
        "Name\0"u8.CopyTo(original.AsSpan(floatNameOffset));
        CollectionAssert.AreEqual(original, edited);

        var reopened = ReadTrackedBinary(edited);
        Assert.AreEqual("Short", ((hkaSkeleton)reopened.Root).m_name);
        CollectionAssert.AreEqual(new string?[] { "Name", null }, ((hkaSkeleton)reopened.Root).m_floatSlots.ToArray());
        CollectionAssert.AreEqual(edited, WriteBinary(reopened));

        using var xml = new MemoryStream();
        Util.WriteXML(reopened, xml);
        xml.Position = 0;
        CollectionAssert.AreEqual(edited, WriteBinary(Util.ReadXML(xml)));

        int floatOffset = ReadLocalAllocationFileOffset(edited, 72);
        BinaryPrimitives.WriteSingleLittleEndian(edited.AsSpan(floatOffset), 1.5f);
        ((hkaSkeleton)reopened.Root).m_referenceFloats[0] = 1.5f;
        CollectionAssert.AreEqual(edited, WriteBinary(reopened));
    }

    [TestMethod]
    public void PrimitiveArrayGrowthIsDetectedWithoutAddingRecords()
    {
        var fixture = Util.ReadXML(SkeletonFixture);
        var authored = (hkaSkeleton)fixture.Root;
        authored.m_referenceFloats = [1f];
        var bytes = WriteBinary(fixture);
        var pack = ReadTrackedBinary(bytes);
        var skeleton = (hkaSkeleton)pack.Root;
        Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, pack.ClassifyBinaryLayout());

        skeleton.m_referenceFloats = [1f, 2f];

        Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, pack.ClassifyBinaryLayout());
        var edited = WriteBinary(pack);
        Assert.AreEqual(bytes.Length, edited.Length);
        var reopened = ReadTrackedBinary(edited);
        Assert.HasCount(pack.BinaryLayout!.Records.Count, reopened.BinaryLayout!.Records);
        CollectionAssert.AreEqual(new[] { 1f, 2f }, ((hkaSkeleton)reopened.Root).m_referenceFloats.ToArray());
    }

    [TestMethod]
    public void ReorderedInlineRecordsWithEqualSizesRestructureData()
    {
        var fixture = Util.ReadXML(SkeletonFixture);
        var skeleton = (hkaSkeleton)fixture.Root;
        skeleton.m_bones[0].m_name = "Base";
        skeleton.m_bones[1].m_name = "Hand";
        var pack = ReadTrackedBinary(WriteBinary(fixture));
        var bones = ((hkaSkeleton)pack.Root).m_bones;

        (bones[0], bones[1]) = (bones[1], bones[0]);

        Assert.AreEqual(PackFileLayoutChange.RestructuresData, pack.ClassifyBinaryLayout());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BoneAppendRemainsGrowthAfterCommitAndXmlSave(bool sourceHasSidecar)
    {
        string directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            string source = Path.Combine(directory, "source.hkx");
            string xml = Path.Combine(directory, "edited.xml");
            var fixture = Util.ReadXML(SkeletonFixture);
            if (sourceHasSidecar)
            {
                using var binary = File.Create(source);
                using var sidecar = File.Create(source + ".ids.json");
                Util.WriteHKX(fixture, binary, sidecar);
            }
            else
            {
                File.WriteAllBytes(source, WriteBinary(fixture));
            }

            var model = SkeletonModel.ReadSkeleton(source, out var original, out _);
            var baseline = original.BinaryLayout;
            Assert.IsNotNull(baseline);
            CollectionAssert.AreEquivalent(model.GetObjectIdentities().Select(identity => identity.ObjectId).ToArray(),
                baseline.Records.Select(record => record.ObjectId).ToArray());
            Assert.AreEqual(PackFileLayoutChange.FitsExistingStorage, model.ClassifyBinaryLayout());

            var armature = model.Armature;
            var child = armature.AppendBone(new BoneDefinition("Helper", armature.Bones[1],
                new BoneTransform(Vector3.Zero, Quaternion.Identity, Vector3.One), false)).Bone;
            string childId = child.ObjectId;
            Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, model.ClassifyBinaryLayout());
            model.Commit();
            Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, model.ClassifyBinaryLayout());

            SkeletonModel.WriteSkeleton(xml, model);
            Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, model.ClassifyBinaryLayout());
            var reopened = SkeletonModel.ReadSkeleton(xml, out var reopenedPack, out _);
            Assert.AreEqual(PackFileLayoutChange.AddsOrGrowsData, reopened.ClassifyBinaryLayout());
            Assert.AreEqual(childId, reopened.Armature.Bones[2].ObjectId);
            Assert.IsNotNull(reopenedPack.BinaryLayout);
            CollectionAssert.AreEquivalent(baseline.Records.ToArray(), reopenedPack.BinaryLayout.Records.ToArray());
            CollectionAssert.AreEquivalent(baseline.Allocations.ToArray(), reopenedPack.BinaryLayout.Allocations.ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void AuthoredXmlWithoutSourceRecordsHasUnknownBinaryLayout()
    {
        var model = SkeletonModel.ReadSkeleton(SkeletonFixture, out var pack, out _);

        Assert.IsNull(pack.BinaryLayout);
        Assert.AreEqual(PackFileLayoutChange.Unknown, pack.ClassifyBinaryLayout());
        Assert.AreEqual(PackFileLayoutChange.Unknown, model.ClassifyBinaryLayout());
    }

    [TestMethod]
    public void XmlRejectsDuplicateBinaryBaselineIdentity()
    {
        using var xml = new MemoryStream();
        Util.WriteXML(ReadTrackedBinary(CreateEventBinary()), xml);
        xml.Position = 0;
        var document = XDocument.Load(xml);
        XNamespace layout = "urn:hkx3:layout";
        var records = document.Descendants(layout + "baseline").Single().Elements(layout + "record").ToArray();
        Assert.HasCount(2, records);
        string duplicateId = (string)records[0].Attribute("id")!;
        records[1].SetAttributeValue("id", duplicateId);
        using var edited = new MemoryStream();
        document.Save(edited);
        edited.Position = 0;

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(edited));

        StringAssert.Contains(error.Message, "Duplicate HKX3 baseline record UUID");
        StringAssert.Contains(error.Message, duplicateId);
    }

    private static byte[] CreateEventBinary() => PackFileFixture.WriteHKX(new hkbEvent
    {
        m_id = 1,
        m_payload = new hkbStringEventPayload { m_data = "A" }
    }, HKXHeader.SkyrimSE());

    private static PackFile ReadTrackedBinary(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return Util.ReadHKXWithLayout(stream);
    }

    private static byte[] WriteBinary(PackFile pack)
    {
        using var output = new MemoryStream();
        Util.WriteHKX(pack, output);
        return output.ToArray();
    }

    private static int ReadLocalAllocationFileOffset(byte[] bytes, uint source)
    {
        int dataStart = ReadInt32(DataStartField);
        int localStart = dataStart + ReadInt32(DataStartField + 4);
        int localEnd = dataStart + ReadInt32(DataStartField + 8);
        for (int entry = localStart; entry < localEnd; entry += 8)
            if (ReadInt32(entry) == source)
                return dataStart + ReadInt32(entry + 4);
        throw new AssertFailedException($"No local fixup from __data__+0x{source:X}.");

        int ReadInt32(int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
    }
}
