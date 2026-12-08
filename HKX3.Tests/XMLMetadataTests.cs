using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class XMLMetadataTests
{
    private const string RootId = "urn:uuid:efd7343c-e05c-48a5-b4aa-7c6663f07356";

    internal const string FirstDuplicate = "urn:uuid:767b249f-fd0a-421b-987b-5029b2704c8a";
    internal const string SecondDuplicate = "urn:uuid:37c419bf-79e3-4328-bd38-be278d536def";
    internal static readonly string CollidingDefinitions = $$"""
        <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{{RootId}}">
          <hksection name="__data__">
            <hkobject name="{{RootId}}" class="hkSimpleLocalFrame">
              <hkparam name="parentFrame">urn:uuid:00000000-0000-0000-0000-000000000001</hkparam>
            </hkobject>
            <hkobject name="{{FirstDuplicate}}" class="hkSimpleLocalFrame"><hkparam name="name">first label</hkparam></hkobject>
            <hkobject name="{{SecondDuplicate}}" class="hkbProjectStringData"/>
            <hkobject name="{{SecondDuplicate}}" class="hkaSkeleton"><hkparam name="name">skeleton label</hkparam></hkobject>
          </hksection>
          <hksection name="other">
            <hkobject name="urn:uuid:767B249F-FD0A-421B-987B-5029B2704C8A" class="hkSimpleLocalFrame"><hkparam name="name">other section label</hkparam></hkobject>
          </hksection>
        </hkx3packfile>
        """;

    [TestMethod]
    public void XMLReadersReportMissingSection()
    {
        const string source = """
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" />
            """;
        const string diagnostic = "HKX XML is missing an <hksection> element.";
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(source));
        using var output = new MemoryStream();
        var header = HKXHeader.SkyrimSE();

        Assert.AreEqual(diagnostic,
            Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().Deserialize(input, header)).Message);
        input.Position = 0;
        Assert.AreEqual(diagnostic, Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input, header)).Message);
        input.Position = 0;
        Assert.AreEqual(diagnostic,
            Assert.ThrowsExactly<FormatException>(() => Util.NormalizeXMLObjectIds(input, output)).Message);
    }

    [TestMethod]
    [DataRow("<hkobject name=\"" + RootId + "\" />", "class", "hkobject", 3)]
    [DataRow("<hkobject name=\"" + RootId + "\" class=\"hkbProjectStringData\">\n<hkparam />\n</hkobject>", "name", "hkparam", 4)]
    public void ReadXMLReportsMissingRequiredMetadata(string definition, string attribute, string element, int line)
    {
        var source = $"""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{RootId}">
              <hksection name="__data__">
                {definition}
              </hksection>
            </hkx3packfile>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));

        StringAssert.Contains(error.Message, $"'{attribute}' on <{element}>");
        StringAssert.Contains(error.Message, $"line {line}");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" name=\"#0050\"")]
    [DataRow(" name=\"urn:uuid:invalid\"")]
    public void ReadXMLReportsMissingOrInvalidUuidOnADisconnectedDefinition(string attribute)
    {
        var source = $"""
            <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{RootId}">
              <hksection name="__data__">
                <hkobject name="{RootId}" class="hkRootLevelContainer" />
                <hkobject{attribute} class="hkbProjectStringData" />
              </hksection>
            </hkx3packfile>
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));

        StringAssert.Contains(error.Message, "line 4", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(error.Message, nameof(hkbProjectStringData));
        StringAssert.Contains(error.Message, "name");
        StringAssert.Contains(error.Message, "urn:uuid:");
    }

    [TestMethod]
    public void ReadXMLReportsEveryUuidCollisionBeforeResolvingReferences()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(CollidingDefinitions));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));

        AssertCollisionDetails(error.Message);
    }

    internal static void AssertCollisionDetails(string diagnostic)
    {
        foreach (var text in new[] { FirstDuplicate, SecondDuplicate, "line 6", "line 7", "line 8", "line 11",
            nameof(hkSimpleLocalFrame), nameof(hkbProjectStringData), nameof(hkaSkeleton),
            "first label", "skeleton label", "other section label" })
            StringAssert.Contains(diagnostic, text, StringComparison.OrdinalIgnoreCase);
    }
}
