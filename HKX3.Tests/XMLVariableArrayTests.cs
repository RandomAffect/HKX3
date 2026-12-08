using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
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
    public void ReadScalarArrayTrimsUnicodeWhitespaceButSplitsOnlyOnXmlWhitespace()
    {
        var node = new XElement("hkobject",
            new XElement("hkparam", new XAttribute("name", "values"), "\u2003-1\u2003\t\u2003 2"),
            new XElement("hkparam", new XAttribute("name", "invalid"), "1\u20032"));
        var reader = new XMLDeserializer();

        CollectionAssert.AreEqual(new[] { -1, 2 }, reader.ReadInt32Array(node, "values").ToArray());
        var error = Assert.ThrowsExactly<FormatException>(() => reader.ReadInt32Array(node, "invalid"));
        StringAssert.Contains(error.Message, "Invalid element value '1\u20032'.");
    }

    [TestMethod]
    public void OmittedVariableArraysAreReadOnlyAndPresentEmptyArraysAreMutable()
    {
        var node = XElement.Parse("<hkobject><hkparam name=\"empty\"/></hkobject>");
        var reader = new XMLDeserializer();

        Assert.IsTrue(reader.ReadInt32Array(node, "omitted").IsReadOnly);
        Assert.IsTrue(reader.ReadClassPointerArray<hkSimpleLocalFrame>(node, "omitted").IsReadOnly);
        Assert.IsTrue(reader.ReadClassArray<hkaBone>(node, "omitted").IsReadOnly);
        Assert.IsTrue(reader.ReadStringArray(node, "omitted").IsReadOnly);

        Assert.IsFalse(reader.ReadInt32Array(node, "empty").IsReadOnly);
        Assert.IsFalse(reader.ReadClassPointerArray<hkSimpleLocalFrame>(node, "empty").IsReadOnly);
        Assert.IsFalse(reader.ReadClassArray<hkaBone>(node, "empty").IsReadOnly);
        Assert.IsFalse(reader.ReadStringArray(node, "empty").IsReadOnly);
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
    [DataRow(0, "", "", "")]
    [DataRow(16,
        "true false true false true false true false true false true false true false true false",
        "-8 -7 -6 -5 -4 -3 -2 -1 0 1 2 3 4 5 6 7",
        "0.5 1.5 2.5 3.5 4.5 5.5 6.5 7.5 8.5 9.5 10.5 11.5 12.5 13.5 14.5 15.5")]
    [DataRow(17,
        "true false true false true false true false true false true false true false true false true",
        "-8 -7 -6 -5 -4 -3 -2 -1 0 1 2 3 4 5 6 7 8",
        "0.5 1.5 2.5 3.5 4.5 5.5 6.5 7.5 8.5 9.5 10.5 11.5 12.5 13.5 14.5 15.5 16.5")]
    public void WriteScalarArraysUseSingleSpaces(int count, string booleanText, string integerText, string floatText)
    {
        var values = Enumerable.Range(0, count).ToArray();
        var node = new XElement("hkobject");
        var writer = new XMLSerializer();

        var booleans = writer.WriteBooleanArray(node, "booleans", values.Select(value => value % 2 == 0).ToArray());
        var integers = writer.WriteNumberArray(node, "integers", values.Select(value => value - 8).ToArray());
        var floats = writer.WriteFloatArray(node, "floats", values.Select(value => value + 0.5f).ToArray());

        Assert.AreEqual($"<hkparam name=\"booleans\">{booleanText}</hkparam>", booleans.ToString(SaveOptions.DisableFormatting));
        Assert.AreEqual($"<hkparam name=\"integers\">{integerText}</hkparam>", integers.ToString(SaveOptions.DisableFormatting));
        Assert.AreEqual($"<hkparam name=\"floats\">{floatText}</hkparam>", floats.ToString(SaveOptions.DisableFormatting));
    }

    [TestMethod]
    public void WriteVectorArrayAvoidsQuadraticAllocations()
    {
        const int tupleCount = 1024;
        var values = Enumerable.Repeat(new Vector4(1, 2, 3, 4), tupleCount).ToArray();
        var writer = new XMLSerializer();
        writer.WriteVector4Array(new XElement("hkobject"), "vectors", new[] { values[0] });
        var node = new XElement("hkobject");

        long before = GC.GetAllocatedBytesForCurrentThread();
        var parameter = writer.WriteVector4Array(node, "vectors", values);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(string.Concat(Enumerable.Repeat("(1 2 3 4)", tupleCount)), parameter.Value);
        Assert.IsLessThan(1024 * 1024L, allocated, $"Writing {tupleCount} vectors allocated {allocated:N0} bytes.");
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
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56">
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
