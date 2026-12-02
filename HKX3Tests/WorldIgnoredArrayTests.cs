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
}
