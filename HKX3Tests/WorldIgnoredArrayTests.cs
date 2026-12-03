using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class WorldIgnoredArrayTests
{
    private const int DataSectionStartField = 0x40 + 2 * 0x30 + 0x14;
    private const int FirstIgnoredArray = 424;
    private const int LastIgnoredArray = 632;

    [TestMethod]
    public void WorldIgnoredArraysPreserveBinarySlotsAndXmlOrder()
    {
        var world = new hkpWorld { m_phantoms = [null] };
        world.m_broadPhaseExtents[0] = new Vector4(1, 2, 3, 4);
        byte[] bytes = PackFileFixture.WriteHKX(world, HKXHeader.SkyrimSE());

        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DataSectionStartField));
        byte[] emptyArray = Convert.FromHexString("00000000000000000000000000000080");
        for (int offset = FirstIgnoredArray; offset <= LastIgnoredArray; offset += emptyArray.Length)
            CollectionAssert.AreEqual(emptyArray, bytes.AsSpan(dataStart + offset, emptyArray.Length).ToArray());

        var pack = Util.ReadHKX(bytes);
        pack.SetObjectId(pack.Root, "urn:uuid:00000000-0000-0000-0000-000000000001");
        using var xml = new MemoryStream();
        Util.WriteXML(pack, xml);
        xml.Position = 0;
        var fromXml = Util.ReadXML(xml, HKXHeader.SkyrimSE());
        using var roundTrip = new MemoryStream();
        Util.WriteHKX(fromXml, roundTrip);
        CollectionAssert.AreEqual(bytes, roundTrip.ToArray());

        xml.Position = 0;
        var document = XDocument.Load(xml);
        var phantoms = document.Descendants("hkparam").Single(element => (string?)element.Attribute("name") == "phantoms");
        string[] expected =
        [
            "actionListeners",
            "entityListeners",
            "phantomListeners",
            "constraintListeners",
            "worldDeletionListeners",
            "islandActivationListeners",
            "worldPostSimulationListeners",
            "worldPostIntegrateListeners",
            "worldPostCollideListeners",
            "islandPostIntegrateListeners",
            "islandPostCollideListeners",
            "contactListeners",
            "contactImpulseLimitBreachedListeners",
            "worldExtensions",
        ];
        var comments = phantoms.NodesAfterSelf().Take(expected.Length).OfType<XComment>().ToArray();
        CollectionAssert.AreEqual(expected.Select(name => name + " SERIALIZE_IGNORED").ToArray(),
            comments.Select(comment => comment.Value).ToArray());

        comments[^1].ReplaceWith(new XElement("hkparam", new XAttribute("name", "worldExtensions")));
        using var invalidXml = new MemoryStream();
        document.Save(invalidXml);
        invalidXml.Position = 0;
        var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadXML(invalidXml, HKXHeader.SkyrimSE()));
        StringAssert.Contains(error.Message, "Ignored XML field 'worldExtensions' requires a SERIALIZE_IGNORED marker.");
    }

    [TestMethod]
    public void ReadingWorldRejectsNonzeroSizeInLastIgnoredArray()
    {
        byte[] bytes = PackFileFixture.WriteHKX(new hkpWorld(), HKXHeader.SkyrimSE());
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DataSectionStartField));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(dataStart + LastIgnoredArray + sizeof(ulong)), 1);

        var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        StringAssert.Contains(error.Message, "Read UInt32: 0x1 | Expected: 0x0 | Ending position: 0x284");
    }

    [TestMethod]
    public void WorldIgnoredPointersPreserveBinarySlotsAndXmlOrder()
    {
        const int firstPointerOffset = 160;
        const int lastPointerOffset = 232;
        const int pendingOperationsCountOffset = 240;
        var header = HKXHeader.SkyrimSE();
        byte[] bytes = PackFileFixture.WriteHKX(new hkpWorld { m_autoUpdateTree = true }, header);
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DataSectionStartField));
        for (int offset = firstPointerOffset; offset <= lastPointerOffset; offset += sizeof(ulong))
            Assert.AreEqual(0UL, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(dataStart + offset)));

        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(dataStart + pendingOperationsCountOffset), 37);
        var pack = Util.ReadHKX(bytes);
        pack.SetObjectId(pack.Root, "urn:uuid:00000000-0000-0000-0000-000000000001");
        using var xml = new MemoryStream();
        Util.WriteXML(pack, xml);
        xml.Position = 0;
        var fromXml = Util.ReadXML(xml, header);
        using var roundTrip = new MemoryStream();
        Util.WriteHKX(fromXml, roundTrip);
        CollectionAssert.AreEqual(bytes, roundTrip.ToArray());

        xml.Position = 0;
        var document = XDocument.Load(xml);
        var autoUpdateTree = document.Descendants("hkparam").Single(element => (string?)element.Attribute("name") == "autoUpdateTree");
        string[] expected =
        [
            "broadPhaseDispatcher", "phantomBroadPhaseListener", "entityEntityBroadPhaseListener",
            "broadPhaseBorderListener", "multithreadedSimulationJobData", "collisionInput",
            "collisionFilter", "collisionDispatcher", "convexListFilter", "pendingOperations",
        ];
        var comments = autoUpdateTree.NodesAfterSelf().Take(expected.Length).OfType<XComment>().ToArray();
        CollectionAssert.AreEqual(expected.Select(name => name + " SERIALIZE_IGNORED").ToArray(),
            comments.Select(comment => comment.Value).ToArray());
        var pendingOperationsCount = (XElement)comments[^1].NextNode!;
        Assert.AreEqual("pendingOperationsCount", (string?)pendingOperationsCount.Attribute("name"));
        Assert.AreEqual("37", pendingOperationsCount.Value);

        comments[^1].ReplaceWith(new XElement("hkparam", new XAttribute("name", "pendingOperations"), "null"));
        using var invalidXml = new MemoryStream();
        document.Save(invalidXml);
        invalidXml.Position = 0;
        var xmlError = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadXML(invalidXml, header));
        StringAssert.Contains(xmlError.Message, "Ignored XML field 'pendingOperations' requires a SERIALIZE_IGNORED marker.");

        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(dataStart + lastPointerOffset), 1);
        var binaryError = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        StringAssert.Contains(binaryError.Message, "Read USize64: 0x1 | Expected: 0x0 | Ending position: 0xF0");
    }
}
