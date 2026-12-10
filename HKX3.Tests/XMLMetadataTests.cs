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
    public void ReadXMLReportsEveryUuidCollisionBeforeReadingLayoutOrResolvingReferences()
    {
        const string dataSection = "<hksection name=\"__data__\">";
        string source = CollidingDefinitions.Replace(dataSection,
            "<hkx3:layout xmlns:hkx3=\"urn:hkx3:layout\" unexpected=\"1\" />" + dataSection);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(source));

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));

        AssertCollisionDetails(error.Message);
    }

    [TestMethod]
    [DataRow("hkbClipTrigger", "event", "")]
    [DataRow("hkaSkeleton", "bones", "")]
    [DataRow("hkbGeneratorSyncInfo", "syncPoints", " type=\"hkFixedArray8\"")]
    public void ReadersReportMissingInlineUuidInDisconnectedObjectBeforeMaterializingRoot(string className, string field, string attributes)
    {
        using var input = InlinePack($"""
            <hkobject name="{RootId}" class="UnknownRootClass" />
            <hkobject name="{FirstDuplicate}" class="{className}">
              <hkparam name="{field}"{attributes}>
                <hkobject />
              </hkparam>
            </hkobject>
            """);

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input));
        StringAssert.Contains(error.Message, "Missing required object UUID in the 'name' attribute at line 6");
        StringAssert.Contains(error.Message, $"inline field '{field}' at index 0");
        StringAssert.Contains(error.Message, $"class '{className}'");
        StringAssert.Contains(error.Message, "hkx-to-xml");
        Assert.IsFalse(error.Message.Contains("Unknown Havok class", StringComparison.Ordinal));

        input.Position = 0;
        Assert.AreEqual(error.Message,
            Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().Deserialize(input, HKXHeader.SkyrimSE())).Message);
    }

    [TestMethod]
    public void ReadXMLReportsStandaloneAndInlineCollisionGroupsBeforeResolvingPointers()
    {
        using var input = InlinePack($"""
            <hkobject name="{RootId}" class="hkbEvaluateHandleModifier">
              <hkparam name="handle">urn:uuid:00000000-0000-0000-0000-000000000001</hkparam>
              <hkparam name="oldHandle"><hkobject name="{RootId.ToUpperInvariant()}" /></hkparam>
            </hkobject>
            <hkobject name="{FirstDuplicate}" class="hkaSkeleton">
              <hkparam name="bones">
                <hkobject name="{SecondDuplicate}" />
                <hkobject name="{SecondDuplicate.ToUpperInvariant()}" />
              </hkparam>
            </hkobject>
            """);
        using var output = new MemoryStream();

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input));

        input.Position = 0;
        var normalizerError = Assert.ThrowsExactly<FormatException>(() => Util.NormalizeXMLObjectIds(input, output));
        foreach (var diagnostic in new[] { error.Message, normalizerError.Message })
        {
            foreach (var text in new[] { RootId, SecondDuplicate, "oldHandle", "bones", "line 3", "line 5", "line 9", "line 10" })
                StringAssert.Contains(diagnostic, text, StringComparison.OrdinalIgnoreCase);
            Assert.IsFalse(diagnostic.Contains("Reference symbol", StringComparison.Ordinal));
        }
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("#0050")]
    [DataRow("urn:uuid:invalid")]
    public void ReadAndNormalizeRejectExplicitMalformedInlineUuid(string id)
    {
        using var input = InlinePack($"""
            <hkobject name="{RootId}" class="hkbClipTrigger">
              <hkparam name="event"><hkobject name="{id}" /></hkparam>
            </hkobject>
            """);
        using var output = new MemoryStream();

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input));
        input.Position = 0;
        var normalizerError = Assert.ThrowsExactly<FormatException>(() => Util.NormalizeXMLObjectIds(input, output));
        foreach (var diagnostic in new[] { error.Message, normalizerError.Message })
            foreach (var text in new[] { $"Invalid inline object UUID '{id}'", "line 4", "event", "urn:uuid:" })
                StringAssert.Contains(diagnostic, text, StringComparison.OrdinalIgnoreCase);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public void ReadXMLRejectsPointerToInlineUuid()
    {
        using var input = InlinePack($"""
            <hkobject name="{RootId}" class="hkbEvaluateHandleModifier">
              <hkparam name="handle">{FirstDuplicate}</hkparam>
              <hkparam name="oldHandle"><hkobject name="{FirstDuplicate}" /></hkparam>
            </hkobject>
            """);

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input));
        StringAssert.Contains(error.Message, FirstDuplicate);
        StringAssert.Contains(error.Message, "handle", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(error.Message, "line 4", StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    public void ReadXMLRejectsExtraObjectInScalarInlineField()
    {
        using var input = InlinePack($"""
            <hkobject name="{RootId}" class="hkbClipTrigger">
              <hkparam name="event">
                <hkobject name="{FirstDuplicate}" />
                <hkobject name="{SecondDuplicate}" />
              </hkparam>
            </hkobject>
            """);

        var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(input));
        StringAssert.Contains(error.Message, "event", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(error.Message, "line", StringComparison.OrdinalIgnoreCase);
    }

    private static MemoryStream InlinePack(string definitions) => new(Encoding.ASCII.GetBytes($"""
        <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="{RootId}">
          <hksection name="__data__">
        {definitions}
          </hksection>
        </hkx3packfile>
        """));

    internal static void AssertCollisionDetails(string diagnostic)
    {
        foreach (var text in new[] { FirstDuplicate, SecondDuplicate, "line 6", "line 7", "line 8", "line 11",
            nameof(hkSimpleLocalFrame), nameof(hkbProjectStringData), nameof(hkaSkeleton),
            "first label", "skeleton label", "other section label" })
            StringAssert.Contains(diagnostic, text, StringComparison.OrdinalIgnoreCase);
    }
}
