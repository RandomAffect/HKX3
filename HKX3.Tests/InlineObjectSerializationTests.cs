using System.Text;
using System.Xml.Linq;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class InlineObjectSerializationTests
{
    [TestMethod]
    public void NullInlineArrayElementReportsFieldAndIndexInBothFormats()
    {
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new hkRootLevelContainerNamedVariant[] { new(), null! }
        };
        var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        using var binary = new MemoryStream();
        using var xml = new MemoryStream();

        var binaryError = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(packFile, binary));
        var xmlError = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteXML(packFile, xml));

        foreach (var error in new[] { binaryError, xmlError })
        {
            StringAssert.Contains(error.Message, nameof(hkRootLevelContainer.m_namedVariants));
            StringAssert.Contains(error.Message, "index 1");
        }
        Assert.AreEqual(0L, binary.Length);
        Assert.AreEqual(0L, xml.Length);
    }

    [TestMethod]
    public void NullInlineObjectReportsFieldBeforeWritingXML()
    {
        var root = new hkbVariableInfo { m_role = null! };
        var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        using var xml = new MemoryStream();

        var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteXML(packFile, xml));

        StringAssert.Contains(error.Message, nameof(hkbVariableInfo.m_role));
        Assert.AreEqual(0L, xml.Length);
    }

    [TestMethod]
    public void InlineArrayPreservesNullPointersAndEmptyStringsThroughBothFormats()
    {
        var root = new hkRootLevelContainer
        {
            m_namedVariants = new[] { new hkRootLevelContainerNamedVariant { m_name = null } }
        };
        var header = HKXHeader.SkyrimSE();
        byte[] binary = PackFileFixture.WriteHKX(root, header);
        using var xml = new MemoryStream();
        Util.WriteXML(Util.ReadHKX(binary), xml);

        xml.Position = 0;
        var restored = Util.ReadXML(xml, header);
        var variant = ((hkRootLevelContainer)restored.Root).m_namedVariants.Single()!;
        Assert.IsNull(variant.m_name);
        Assert.AreEqual(string.Empty, variant.m_className);
        Assert.IsNull(variant.m_variant);
        using var roundTrip = new MemoryStream();
        Util.WriteHKX(restored, roundTrip);
        CollectionAssert.AreEqual(binary, roundTrip.ToArray());
    }

    [TestMethod]
    public void ReadAndNormalizePreserveInlineIdsInScalarsAndBothArrayKinds()
    {
        const string boneId = "urn:uuid:7DA7303B-5CA7-4485-BC79-838217E2FA79";
        const string eventId = "urn:uuid:682004C4-407D-4B5B-878B-C4BC612A9F96";
        const string syncPointId = "urn:uuid:2734D637-FA9C-4EDB-908B-9FB2C1822610";
        const string source = $$"""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1">
              <hksection name="__data__">
                <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000001" class="hkRootLevelContainer" />
                <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000002" class="hkaSkeleton">
                  <hkparam name="bones" numelements="2">
                    <hkobject name="{{boneId}}"><hkparam name="name">same</hkparam></hkobject>
                    <hkobject><hkparam name="name">same</hkparam></hkobject>
                  </hkparam>
                </hkobject>
                <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000003" class="hkbClipTrigger">
                  <hkparam name="event"><hkobject name="{{eventId}}"><hkparam name="id">17</hkparam></hkobject></hkparam>
                </hkobject>
                <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000004" class="hkbGeneratorSyncInfo">
                  <hkparam name="syncPoints" type="hkFixedArray8">
                    <hkobject name="{{syncPointId}}"><hkparam name="id">-3</hkparam></hkobject>
                    <hkobject /><hkobject /><hkobject /><hkobject /><hkobject /><hkobject /><hkobject />
                  </hkparam>
                </hkobject>
              </hksection>
            </hkx3packfile>
            """;
        using var input = new MemoryStream(Encoding.ASCII.GetBytes(source));
        var pack = Util.ReadXML(input);
        var objects = InlineObjects(WriteXML(pack));
        Assert.AreEqual(11, objects.Length);
        Assert.AreEqual(boneId, ObjectId(objects[0]));
        Assert.AreEqual(eventId, ObjectId(objects[2]));
        Assert.AreEqual(syncPointId, ObjectId(objects[3]));
        AssertUniqueObjectIds(objects);

        var bones = pack.SortedObjects.OfType<hkaSkeleton>().Single().m_bones;
        Assert.AreEqual(bones[0], bones[1]);
        Assert.AreNotSame(bones[0], bones[1]);

        input.Position = 0;
        using var normalized = new MemoryStream();
        Util.NormalizeXMLObjectIds(input, normalized);
        normalized.Position = 0;
        var normalizedDocument = XDocument.Load(normalized, LoadOptions.PreserveWhitespace);
        var normalizedObjects = InlineObjects(normalizedDocument);
        Assert.AreEqual(objects.Length, normalizedObjects.Length);
        AssertUniqueObjectIds(normalizedObjects);

        normalized.Position = 0;
        CollectionAssert.AreEqual(normalizedObjects.Select(ObjectId).ToArray(),
            InlineObjects(WriteXML(Util.ReadXML(normalized))).Select(ObjectId).ToArray());

        var original = XDocument.Parse(source, LoadOptions.PreserveWhitespace);
        var originalObjects = InlineObjects(original);
        for (int index = 0; index < originalObjects.Length; index++)
            if (originalObjects[index].Attribute("name") is null)
                normalizedObjects[index].Attribute("name")!.Remove();
        Assert.IsTrue(XNode.DeepEquals(original.Root, normalizedDocument.Root));
    }

    [TestMethod]
    public void RepeatedManagedObjectsGetStableUniqueIdsForEachSerializedRecord()
    {
        var eventProperty = new hkbEventProperty { m_id = 7 };
        var inlineTrigger = new hkbClipTrigger { m_event = eventProperty };
        var root = new hkbClipTriggerArray { m_triggers = [inlineTrigger, inlineTrigger] };
        var pack = new PackFile(HKXHeader.SkyrimSE(), root, new(), [eventProperty]);

        var first = WriteXML(pack).Descendants("hkobject").ToArray();
        Assert.AreEqual(6, first.Length);
        AssertUniqueObjectIds(first);
        CollectionAssert.AreEqual(first.Select(ObjectId).ToArray(),
            WriteXML(pack).Descendants("hkobject").Select(ObjectId).ToArray());

        var clone = pack.CloneForEdit();
        var triggers = ((hkbClipTriggerArray)clone.Root).m_triggers;
        Assert.AreNotSame(triggers[0], triggers[1]);
        Assert.AreNotSame(triggers[0].m_event, triggers[1].m_event);
        Assert.AreNotSame(triggers[0].m_event, clone.SortedObjects.OfType<hkbEventProperty>().Single());
        CollectionAssert.AreEqual(first.Select(ObjectId).ToArray(),
            WriteXML(clone).Descendants("hkobject").Select(ObjectId).ToArray());
    }

    [TestMethod]
    public void XmlEditClonePreservesMovedBoneIdsAndAssignsAnIdToAnAddedBone()
    {
        var root = new hkaSkeleton { m_bones = [new() { m_name = "first" }, new() { m_name = "second" }] };
        var pack = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
        var originalIds = InlineObjects(WriteXML(pack)).Select(ObjectId).ToArray();

        var clone = pack.CloneForEdit();
        var editedRoot = (hkaSkeleton)clone.Root;
        var bones = editedRoot.m_bones;
        bones[0].m_name = "second";
        editedRoot.m_bones = [bones[1], bones[0], new() { m_name = "second" }];

        var edited = InlineObjects(WriteXML(clone));
        Assert.AreEqual(3, edited.Length);
        AssertUniqueObjectIds(edited);
        Assert.AreEqual(originalIds[1], ObjectId(edited[0]));
        Assert.AreEqual(originalIds[0], ObjectId(edited[1]));
    }

    private static XDocument WriteXML(PackFile pack)
    {
        using var output = new MemoryStream();
        Util.WriteXML(pack, output);
        output.Position = 0;
        return XDocument.Load(output);
    }

    private static XElement[] InlineObjects(XDocument document) => document.Descendants("hkobject")
        .Where(element => element.Parent?.Name == "hkparam").ToArray();

    private static string ObjectId(XElement element) => element.Attribute("name")!.Value;

    private static void AssertUniqueObjectIds(IEnumerable<XElement> elements)
    {
        var seen = new HashSet<Guid>();
        foreach (var element in elements)
        {
            string id = ObjectId(element);
            Assert.IsTrue(PackFile.TryParseObjectId(id, out var uuid), $"Malformed XML object UUID '{id}'.");
            Assert.IsTrue(seen.Add(uuid), $"Reused XML object UUID '{id}'.");
        }
    }
}
