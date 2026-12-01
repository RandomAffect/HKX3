using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class XMLVariableArrayTests
{
    [TestMethod]
    public void ReadXMLInfersScalarInlineObjectTupleAndStringArrayCounts()
    {
        var document = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml"));
        document.Descendants("hkparam").Attributes("numelements").Remove();
        using var xml = new MemoryStream();
        document.Save(xml);
        xml.Position = 0;

        var skeleton = (hkaSkeleton)Util.ReadXML(xml, HKXHeader.SkyrimSE()).Root;

        CollectionAssert.AreEqual(new short[] { -1, 0 }, skeleton.m_parentIndices.ToArray());
        CollectionAssert.AreEqual(new[] { "Base", "Joint" }, skeleton.m_bones.Select(bone => bone.m_name).ToArray());
        Assert.AreEqual(2, skeleton.m_referencePose.Count);
        Assert.AreEqual(1.25f, skeleton.m_referencePose[1].M11);
        CollectionAssert.AreEqual(new string?[] { "Weight", null }, skeleton.m_floatSlots.ToArray());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("numelements=\"0\"")]
    [DataRow("numelements=\"invalid\"")]
    public void ReadXMLInfersPointerArrayCountAndWritesBothSlotsToHKX(string attribute)
    {
        var source = ReadFrames(attribute);
        using var binary = new MemoryStream();
        Util.WriteHKX(source, binary);
        binary.Position = 0;

        var frame = (hkSimpleLocalFrame)Util.ReadHKX(binary).Root;

        Assert.AreEqual(2, frame.m_children.Count);
        Assert.AreEqual("Child", ((hkSimpleLocalFrame)frame.m_children[0]!).m_name);
        Assert.IsNull(frame.m_children[1]);
    }

    [TestMethod]
    public void ReadXMLRejectsFixedArrayTypeForVariableField()
    {
        var error = Assert.ThrowsExactly<FormatException>(() => ReadFrames("type=\"hkFixedArray2\""));

        StringAssert.Contains(error.Message, "children");
        StringAssert.Contains(error.Message, "hkFixedArray2");
    }

    [TestMethod]
    [DataRow("(1 2 3) (4 5 6 7 8)")]
    [DataRow("(1 2 3 4) (5 6 7)")]
    [DataRow("1 2 3 4 5 6 7")]
    public void ReadXMLRejectsMalformedVectorArrayTuples(string payload)
    {
        var node = XElement.Parse($"<hkobject><hkparam name=\"vectors\" numelements=\"2\">{payload}</hkparam></hkobject>");

        var error = Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().ReadVector4Array(node, "vectors"));

        StringAssert.Contains(error.Message, "vectors");
        StringAssert.Contains(error.Message, "4 components");
    }

    [TestMethod]
    [DataRow("bad<hkcstring>good</hkcstring>")]
    [DataRow("<wrong/><hkcstring>good</hkcstring>")]
    public void ReadXMLRejectsUnexpectedStringArrayContent(string payload)
    {
        var node = XElement.Parse($"<hkobject><hkparam name=\"strings\" numelements=\"1\">{payload}</hkparam></hkobject>");

        var error = Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().ReadStringArray(node, "strings"));

        StringAssert.Contains(error.Message, "strings");
    }

    private static PackFile ReadFrames(string attribute)
    {
        using var xml = new MemoryStream(Encoding.UTF8.GetBytes($"""
            <hkx3packfile toplevelobject="urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56">
              <hksection name="__data__">
                <hkobject name="urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56" class="hkSimpleLocalFrame">
                  <hkparam name="children" {attribute}>urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7 null</hkparam>
                </hkobject>
                <hkobject name="urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7" class="hkSimpleLocalFrame">
                  <hkparam name="name">Child</hkparam>
                </hkobject>
              </hksection>
            </hkx3packfile>
            """));
        return Util.ReadXML(xml, HKXHeader.SkyrimSE());
    }
}
