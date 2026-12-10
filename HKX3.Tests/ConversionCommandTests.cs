using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

namespace HKX3.Tests;

[TestClass]
public class ConversionCommandTests
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ProcessCleanupTimeout = TimeSpan.FromSeconds(5);

    private const string SampleXML = """
        <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="17" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd">
          <hksection name="__data__">
            <hkobject name="urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd" class="hkRootLevelContainer"/>
          </hksection>
        </hkx3packfile>
        """;

    [TestMethod]
    public Task ConvertersRoundTripIdsAndUserTag() => WithScratchDirectory(async directory =>
    {
        const string rootId = "urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd";
        const string disconnectedId = "urn:uuid:9fa64c14-f04e-4995-b568-efbfd81451c0";
        string xml = Path.Combine(directory, "-skeleton.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        var sourceXml = XDocument.Parse(SampleXML);
        sourceXml.Root!.Element("hksection")!.Add(new XElement("hkobject",
            new XAttribute("name", disconnectedId), new XAttribute("class", nameof(hkRootLevelContainer))));
        sourceXml.Save(xml);

        var toHKX = await Run("xml-to-hkx", directory, "--sidecar", "--", "-skeleton.xml");
        Assert.AreEqual(0, toHKX.Code, toHKX.Error);
        Assert.AreEqual(hkx, toHKX.Output.TrimEnd());
        byte[] originalHkx = File.ReadAllBytes(hkx);
        byte[] originalSidecar = File.ReadAllBytes(hkx + ".ids.json");
        Assert.AreEqual(17, Util.ReadHKX(originalHkx).Header.UserTag);

        var toXML = await Run("hkx-to-xml", directory, "-s", "--", "-skeleton.hkx");
        Assert.AreEqual(0, toXML.Code, toXML.Error);
        Assert.AreEqual(xml, toXML.Output.TrimEnd());
        var packfile = XDocument.Load(xml).Root!;
        Assert.AreEqual(XName.Get("hkx3packfile"), packfile.Name);
        Assert.AreEqual(rootId, (string?)packfile.Attribute("toplevelobject"));
        CollectionAssert.AreEqual(new[] { rootId, disconnectedId }, packfile.Descendants("hkobject")
            .Select(definition => (string?)definition.Attribute("name")).ToArray());
        Assert.AreEqual(17, (int?)packfile.Attribute("usertag"));

        const string rebuiltFileName = "-rebuilt.xml";
        string rebuiltXml = Path.Combine(directory, rebuiltFileName);
        string rebuiltHkx = Path.ChangeExtension(rebuiltXml, ".hkx");
        File.Copy(xml, rebuiltXml);
        toHKX = await Run("xml-to-hkx", directory, "--sidecar", "--", rebuiltFileName);
        Assert.AreEqual(0, toHKX.Code, toHKX.Error);
        CollectionAssert.AreEqual(originalHkx, File.ReadAllBytes(rebuiltHkx));
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(rebuiltHkx + ".ids.json"));
    });

    [TestMethod]
    public Task ConvertersCarryOriginalLayoutForGrowthEdits() => WithScratchDirectory(async directory =>
    {
        string hkx = Path.Combine(directory, "frames.hkx");
        string xml = Path.ChangeExtension(hkx, ".xml");
        var root = new hkRootLevelContainer
        {
            m_namedVariants =
            [
                new() { m_name = "Edited", m_className = nameof(hkSimpleLocalFrame),
                    m_variant = new hkSimpleLocalFrame { m_name = "Short", m_transform = Matrix4x4.Identity } },
                new() { m_name = "Untouched", m_className = nameof(hkSimpleLocalFrame),
                    m_variant = new hkSimpleLocalFrame { m_name = "keep-raw", m_transform = Matrix4x4.Identity } }
            ]
        };
        byte[] source = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
        int offset = source.AsSpan().IndexOf("keep-raw"u8);
        Assert.IsTrue(offset >= 0);
        source[offset] = 0xE9;
        File.WriteAllBytes(hkx, source);

        var exported = await Run("hkx-to-xml", directory, hkx);
        Assert.AreEqual(0, exported.Code, exported.Error);
        var document = XDocument.Load(xml);
        string longerName = new('L', 40);
        document.Descendants("hkparam").Single(field => field.Value == "Short").Value = longerName;
        document.Save(xml);

        var imported = await Run("xml-to-hkx", directory, "--sidecar", xml);
        Assert.AreEqual(0, imported.Code, imported.Error);
        byte[] saved = File.ReadAllBytes(hkx);
        int moved = saved.AsSpan().IndexOf("eep-raw"u8);
        Assert.IsTrue(moved > offset + 1);
        Assert.AreEqual((byte)0xE9, saved[moved - 1]);
        var reopened = (hkRootLevelContainer)Util.ReadHKX(hkx).Root;
        Assert.AreEqual(longerName, ((hkSimpleLocalFrame)reopened.m_namedVariants[0].m_variant!).m_name);
    });

    [TestMethod]
    public Task ConvertersUseStructuredSplineXmlAndPreserveIds() => WithScratchDirectory(async directory =>
    {
        string hkx = Path.Combine(directory, "spline.hkx");
        string sidecar = hkx + ".ids.json";
        string xml = Path.ChangeExtension(hkx, ".xml");
        byte[] original = PackFileFixture.WriteHKX(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(hkx, original);
        Util.WriteHKXIdSidecar(hkx, sidecar);
        byte[] originalSidecar = File.ReadAllBytes(sidecar);

        var exported = await Run("hkx-to-xml", directory, "--sidecar", hkx);
        Assert.AreEqual(0, exported.Code, exported.Error);
        Assert.AreEqual(xml, exported.Output.TrimEnd());
        var document = XDocument.Load(xml);
        var splineBlocks = document.Descendants(XName.Get("splineBlocks", "urn:hkx3:spline")).Single();
        Assert.AreEqual("1", (string?)splineBlocks.Attribute("version"));

        var imported = await Run("xml-to-hkx", directory, "--sidecar", xml);
        Assert.AreEqual(0, imported.Code, imported.Error);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(sidecar));

        splineBlocks.Parent!.Value = "0 0 0 0";
        document.Save(xml);
        var rejected = await Run("xml-to-hkx", directory, "--sidecar", xml);
        Assert.AreEqual(1, rejected.Code, rejected.Error);
        Assert.AreEqual(string.Empty, rejected.Output);
        StringAssert.Contains(rejected.Error, "splineBlocks");
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar, xml }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task SplineExportFailureKeepsExistingXml() => WithScratchDirectory(async directory =>
    {
        string hkx = Path.Combine(directory, "spline.hkx");
        string xml = Path.ChangeExtension(hkx, ".xml");
        byte[] source = PackFileFixture.WriteHKX(PackFileFixture.CreateMixedSpline(unsupportedRotation: true), HKXHeader.SkyrimSE());
        File.WriteAllBytes(hkx, source);
        File.WriteAllText(xml, "existing XML");

        var rejected = await Run("hkx-to-xml", directory, hkx);

        Assert.AreEqual(1, rejected.Code, rejected.Error);
        Assert.AreEqual(string.Empty, rejected.Output);
        StringAssert.Contains(rejected.Error, "rotation");
        Assert.AreEqual("existing XML", File.ReadAllText(xml));
        CollectionAssert.AreEquivalent(new[] { hkx, xml }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("-S")]
    [DataRow("--structured-splines")]
    public Task HkxConverterRejectsRetiredSplineOption(string option) => WithScratchDirectory(async directory =>
    {
        var rejected = await Run("hkx-to-xml", directory, option, "spline.hkx");
        Assert.AreEqual(2, rejected.Code, rejected.Error);
        Assert.AreEqual(string.Empty, rejected.Output);
        StringAssert.Contains(rejected.Error, "Usage:");
        Assert.IsFalse(rejected.Error.Contains(option, StringComparison.Ordinal));
        Assert.AreEqual(0, Directory.GetFileSystemEntries(directory).Length);
    });

    [TestMethod]
    [DataRow("hkx-to-xml", "skeleton.hkx")]
    [DataRow("xml-to-hkx", "skeleton.xml")]
    public Task ConvertersRejectAnExplicitSidecarPath(string command, string input) => WithScratchDirectory(async directory =>
    {
        var rejected = await Run(command, directory, "--sidecar", input, "custom.ids.json");

        Assert.AreEqual(2, rejected.Code, rejected.Error);
        Assert.AreEqual(string.Empty, rejected.Output);
        StringAssert.Contains(rejected.Error, "Usage:");
        Assert.AreEqual(0, Directory.GetFileSystemEntries(directory).Length);
    });

    [TestMethod]
    public Task XmlConverterPublishesBothOutputsWithoutUsingTheFormerLockPath() => WithScratchDirectory(async directory =>
    {
        string xml = Path.Combine(directory, "skeleton.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        string sidecar = hkx + ".ids.json";
        string formerLock = sidecar + ".lock";
        File.WriteAllText(xml, SampleXML);
        File.WriteAllText(formerLock, "existing file");

        var result = await Run("xml-to-hkx", directory, "--sidecar", xml);

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual(17, Util.ReadHKX(hkx).Header.UserTag);
        StringAssert.Contains(File.ReadAllText(sidecar), "urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd");
        Assert.AreEqual("existing file", File.ReadAllText(formerLock));
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task SidecarCommandCreatesIdsThatTheConvertersRoundTrip(bool replaceInvalidSidecar) => WithScratchDirectory(async directory =>
    {
        const string fileName = "-shared frames.HKX";
        string hkx = Path.Combine(directory, fileName);
        string sidecar = hkx + ".ids.json";
        string xml = Path.ChangeExtension(hkx, ".xml");
        var root = new hkSimpleLocalFrame { m_name = "parent", m_transform = Matrix4x4.Identity };
        var child = new hkSimpleLocalFrame { m_name = "child", m_transform = Matrix4x4.Identity, m_parentFrame = root };
        root.m_children = new[] { child, child };
        var container = new hkRootLevelContainer
        {
            m_namedVariants = [new hkRootLevelContainerNamedVariant { m_variant = root, m_className = nameof(hkSimpleLocalFrame) }],
        };
        byte[] binary = PackFileFixture.WriteHKX(container, HKXHeader.SkyrimSE());
        File.WriteAllBytes(hkx, binary);
        File.WriteAllText(xml, "existing XML");
        if (replaceInvalidSidecar)
            File.WriteAllText(sidecar, "{broken JSON");

        var created = await Run("hkx-id-sidecar", directory, "--", fileName);

        Assert.AreEqual(0, created.Code, created.Error);
        Assert.AreEqual(sidecar + Environment.NewLine, created.Output);
        Assert.AreEqual(string.Empty, created.Error);
        Assert.AreEqual("existing XML", File.ReadAllText(xml));
        CollectionAssert.AreEqual(binary, File.ReadAllBytes(hkx));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar, xml }, Directory.GetFileSystemEntries(directory));

        byte[] originalSidecar = File.ReadAllBytes(sidecar);
        using var document = JsonDocument.Parse(originalSidecar);
        Assert.AreEqual(Convert.ToHexStringLower(SHA256.HashData(binary)),
            document.RootElement.GetProperty("hkxSha256").GetString());
        string[] ids = document.RootElement.GetProperty("objects").EnumerateArray()
            .Select(entry => entry.GetProperty("id").GetString()!).ToArray();
        Assert.AreEqual(4, ids.Length);
        Assert.AreEqual(ids.Length, ids.Distinct().Count());
        Assert.IsTrue(ids.All(id => Uri.TryCreate(id, UriKind.Absolute, out _)));

        var exported = await Run("hkx-to-xml", directory, "--sidecar", hkx);
        Assert.AreEqual(0, exported.Code, exported.Error);
        XElement packfile = XDocument.Load(xml).Root!;
        XElement[] objects = packfile.Element("hksection")!.Descendants("hkobject").ToArray();
        CollectionAssert.AreEquivalent(ids, objects.Select(obj => obj.Attribute("name")!.Value).ToArray());
        var topLevel = objects.Single(obj => (string?)obj.Attribute("class") == nameof(hkRootLevelContainer));
        Assert.AreEqual(topLevel.Attribute("name")!.Value, packfile.Attribute("toplevelobject")!.Value);
        var frames = objects.Where(obj => (string?)obj.Attribute("class") == nameof(hkSimpleLocalFrame))
            .ToDictionary(obj => obj.Elements("hkparam").Single(param => (string?)param.Attribute("name") == "name").Value);
        string childId = frames["child"].Attribute("name")!.Value;
        XElement rootObject = frames["parent"];
        Assert.AreEqual($"{childId} {childId}", rootObject.Elements("hkparam")
            .Single(param => (string?)param.Attribute("name") == "children").Value);

        string rebuiltXml = Path.Combine(directory, "rebuilt frames.xml");
        string rebuiltHkx = Path.ChangeExtension(rebuiltXml, ".hkx");
        File.Copy(xml, rebuiltXml);
        var rebuilt = await Run("xml-to-hkx", directory, "--sidecar", rebuiltXml);
        Assert.AreEqual(0, rebuilt.Code, rebuilt.Error);
        CollectionAssert.AreEqual(binary, File.ReadAllBytes(rebuiltHkx));
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(rebuiltHkx + ".ids.json"));
    });

    [TestMethod]
    public Task SidecarCommandReplacesIdsFromAPreviousXmlConversion() => WithScratchDirectory(async directory =>
    {
        string xml = Path.Combine(directory, "skeleton.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        string sidecar = hkx + ".ids.json";
        File.WriteAllText(xml, SampleXML);
        var converted = await Run("xml-to-hkx", directory, "--sidecar", xml);
        Assert.AreEqual(0, converted.Code, converted.Error);
        StringAssert.Contains(File.ReadAllText(sidecar), "urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd");

        var generated = await Run("hkx-id-sidecar", directory, hkx);

        Assert.AreEqual(0, generated.Code, generated.Error);
        using var document = JsonDocument.Parse(File.ReadAllBytes(sidecar));
        string? generatedId = document.RootElement.GetProperty("objects").EnumerateArray().Single().GetProperty("id").GetString();
        Assert.AreNotEqual("urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd", generatedId);
    });

    [TestMethod]
    public Task HkxConverterRequiresTheCompanionWhenRequested() => WithScratchDirectory(async directory =>
    {
        string xml = Path.Combine(directory, "skeleton.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        File.WriteAllText(xml, SampleXML);

        var encoded = await Run("xml-to-hkx", directory, xml);
        Assert.AreEqual(0, encoded.Code, encoded.Error);
        var rejected = await Run("hkx-to-xml", directory, "--sidecar", hkx);

        Assert.AreEqual(1, rejected.Code, rejected.Error);
        Assert.AreEqual(string.Empty, rejected.Output);
        StringAssert.Contains(rejected.Error, hkx + ".ids.json");
        Assert.AreEqual(SampleXML, File.ReadAllText(xml));
        CollectionAssert.AreEquivalent(new[] { hkx, xml }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task HkxConverterRejectsStaleSidecarAndOnlyExplicitReplacementRestartsTracing() => WithScratchDirectory(async directory =>
    {
        string xml = Path.Combine(directory, "skeleton.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        string sidecar = hkx + ".ids.json";
        File.WriteAllText(xml, SampleXML);
        var encoded = await Run("xml-to-hkx", directory, "--sidecar", xml);
        Assert.AreEqual(0, encoded.Code, encoded.Error);
        byte[] originalSidecar = File.ReadAllBytes(sidecar);
        var header = HKXHeader.SkyrimSE();
        header.UserTag = 18;
        File.WriteAllBytes(hkx, PackFileFixture.WriteHKX(new hkRootLevelContainer(), header));

        var stale = await Run("hkx-to-xml", directory, "--sidecar", hkx);

        Assert.AreEqual(1, stale.Code, stale.Error);
        Assert.AreEqual(string.Empty, stale.Output);
        StringAssert.Contains(stale.Error, hkx);
        StringAssert.Contains(stale.Error, sidecar);
        StringAssert.Contains(stale.Error, "stale", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(stale.Error, "SHA-256");
        StringAssert.Contains(stale.Error, "request a new sidecar", StringComparison.OrdinalIgnoreCase);
        Assert.AreEqual(SampleXML, File.ReadAllText(xml));
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar, xml }, Directory.GetFileSystemEntries(directory));

        var withoutSidecar = await Run("hkx-to-xml", directory, hkx);
        Assert.AreEqual(0, withoutSidecar.Code, withoutSidecar.Error);
        CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(sidecar));

        var replaced = await Run("hkx-id-sidecar", directory, hkx);
        Assert.AreEqual(0, replaced.Code, replaced.Error);
        var decoded = await Run("hkx-to-xml", directory, "--sidecar", hkx);
        Assert.AreEqual(0, decoded.Code, decoded.Error);
        var packfile = XDocument.Load(xml).Root!;
        Assert.AreEqual(18, (int?)packfile.Attribute("usertag"));
        Assert.AreNotEqual("urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd", (string?)packfile.Attribute("toplevelobject"));
    });

    [TestMethod]
    public Task XmlConverterReportsEveryCollisionAndKeepsExistingOutputs() => WithScratchDirectory(async directory =>
    {
        string xml = Path.Combine(directory, "collisions.xml");
        string hkx = Path.ChangeExtension(xml, ".hkx");
        string sidecar = hkx + ".ids.json";
        File.WriteAllText(xml, XMLMetadataTests.CollidingDefinitions);
        File.WriteAllText(hkx, "previous HKX");
        File.WriteAllText(sidecar, "previous sidecar");

        var failed = await Run("xml-to-hkx", directory, "--sidecar", xml);

        Assert.AreEqual(1, failed.Code, failed.Error);
        Assert.AreEqual(string.Empty, failed.Output);
        StringAssert.Contains(failed.Error, xml);
        XMLMetadataTests.AssertCollisionDetails(failed.Error);
        Assert.AreEqual("previous HKX", File.ReadAllText(hkx));
        Assert.AreEqual("previous sidecar", File.ReadAllText(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar, xml }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task XmlConverterRejectsMissingInlineUuidAndKeepsExistingOutputs() => WithScratchDirectory(async directory =>
    {
        string input = Path.Combine(directory, "anonymous.xml");
        string output = Path.ChangeExtension(input, ".hkx");
        string sidecar = output + ".ids.json";
        var source = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml"));
        source.Descendants("hkobject").Skip(1).First().Attribute("name")!.Remove();
        source.Save(input);
        File.WriteAllText(output, "previous HKX");
        File.WriteAllText(sidecar, "previous sidecar");

        var failed = await Run("xml-to-hkx", directory, "--sidecar", input);

        Assert.AreEqual(1, failed.Code, failed.Error);
        Assert.AreEqual(string.Empty, failed.Output);
        StringAssert.Contains(failed.Error, input);
        StringAssert.Contains(failed.Error, "Missing required object UUID");
        StringAssert.Contains(failed.Error, "inline field 'bones' at index 0");
        StringAssert.Contains(failed.Error, "hkx-to-xml");
        Assert.AreEqual("previous HKX", File.ReadAllText(output));
        Assert.AreEqual("previous sidecar", File.ReadAllText(sidecar));
        CollectionAssert.AreEquivalent(new[] { input, output, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task SidecarCommandPreservesExistingSidecarWhenInputIsMalformed() =>
        WithScratchDirectory(async directory =>
        {
            const string fileName = "skeleton.hkx";
            string hkx = Path.Combine(directory, fileName);
            string sidecar = hkx + ".ids.json";
            byte[] input = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE())[..16];
            File.WriteAllBytes(hkx, input);
            File.WriteAllText(sidecar, "existing sidecar");

            var result = await Run("hkx-id-sidecar", directory, fileName);

            Assert.AreEqual(1, result.Code, result.Error);
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.Contains(result.Error, fileName);
            StringAssert.Contains(result.Error, "Truncated HKX header");
            CollectionAssert.AreEqual(input, File.ReadAllBytes(hkx));
            Assert.AreEqual("existing sidecar", File.ReadAllText(sidecar));
            CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
        });

    [TestMethod]
    public Task SidecarCommandReportsHelpAndUsage() => WithScratchDirectory(async directory =>
    {
        const string fileName = "skeleton.hkx";
        foreach (string option in new[] { "-h", "--help" })
        {
            var help = await Run("hkx-id-sidecar", directory, option);
            Assert.AreEqual(0, help.Code, help.Error);
            StringAssert.Contains(help.Output, "Usage: hkx-id-sidecar [--] FILE");
            StringAssert.Contains(help.Output, ".ids.json");
            Assert.AreEqual(string.Empty, help.Error);
        }

        foreach (string[] args in new[] { Array.Empty<string>(), new[] { "--unknown" }, new[] { "--" }, new[] { fileName, fileName } })
        {
            var usage = await Run("hkx-id-sidecar", directory, args);
            Assert.AreEqual(2, usage.Code, usage.Error);
            Assert.AreEqual(string.Empty, usage.Output);
            StringAssert.Contains(usage.Error, "Usage:");
        }

        Assert.AreEqual(0, Directory.GetFileSystemEntries(directory).Length);
    });

    [TestMethod]
    public Task SidecarCommandLeavesBlockedDestinationAlone() => WithScratchDirectory(async directory =>
    {
        const string fileName = "skeleton.hkx";
        string hkx = Path.Combine(directory, fileName);
        string sidecar = hkx + ".ids.json";
        byte[] binary = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(hkx, binary);
        Directory.CreateDirectory(sidecar);
        File.WriteAllText(Path.Combine(sidecar, "sentinel"), "existing data");

        var result = await Run("hkx-id-sidecar", directory, fileName);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, fileName);
        Assert.AreEqual("existing data", File.ReadAllText(Path.Combine(sidecar, "sentinel")));
        CollectionAssert.AreEqual(binary, File.ReadAllBytes(hkx));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task SidecarCommandRejectsAnInputLinkToItsDestination() => WithScratchDirectory(async directory =>
    {
        string hkx = Path.Combine(directory, "skeleton.hkx");
        string sidecar = hkx + ".ids.json";
        byte[] binary = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(sidecar, binary);
        try
        {
            File.CreateSymbolicLink(hkx, sidecar);
        }
        catch (IOException error) when (OperatingSystem.IsWindows() && (error.HResult & 0xFFFF) == 1314)
        {
            Assert.Inconclusive("Creating symbolic links requires privileges on this Windows setup.");
        }

        var result = await Run("hkx-id-sidecar", directory, hkx);

        Assert.AreEqual(2, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, "output path refers to an input file");
        Assert.AreEqual(sidecar, new FileInfo(hkx).LinkTarget);
        CollectionAssert.AreEqual(binary, File.ReadAllBytes(sidecar));
        CollectionAssert.AreEquivalent(new[] { hkx, sidecar }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task ConverterRejectsAnInputLinkToItsDestination() => WithScratchDirectory(async directory =>
    {
        string input = Path.Combine(directory, "skeleton.hkx");
        string output = Path.ChangeExtension(input, ".xml");
        string alias = Path.Combine(directory, "alias");
        string target = Path.Combine(alias, Path.GetFileName(output));
        byte[] expected = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(output, expected);

        try
        {
            Directory.CreateSymbolicLink(alias, directory);
            File.CreateSymbolicLink(input, target);
        }
        catch (IOException error) when (OperatingSystem.IsWindows() && (error.HResult & 0xFFFF) == 1314)
        {
            Assert.Inconclusive("Creating symbolic links requires privileges on this Windows setup.");
        }

        var result = await Run("hkx-to-xml", directory, input);

        Assert.AreEqual(2, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.AreEqual(target, new FileInfo(input).LinkTarget);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(output));
    });

    [TestMethod]
    public Task ConverterRespectsNativeCaseSensitivityWhenOutputDiffersOnlyByCase() => WithScratchDirectory(async directory =>
    {
        string input = Path.Combine(directory, "skeleton.XML");
        string output = Path.Combine(directory, "skeleton.xml");
        byte[] binary = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(input, binary);
        bool outputAliasesInput = File.Exists(output);
        if (!outputAliasesInput)
            File.WriteAllBytes(output, binary);

        var result = await Run("hkx-to-xml", directory, input);

        CollectionAssert.AreEqual(binary, File.ReadAllBytes(input));
        if (outputAliasesInput)
        {
            Assert.AreEqual(2, result.Code, result.Error);
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.Contains(result.Error, "output path refers to an input file");
            Assert.AreEqual(1, Directory.GetFileSystemEntries(directory).Length);
        }
        else
        {
            Assert.AreEqual(0, result.Code, result.Error);
            Assert.AreEqual(output + Environment.NewLine, result.Output);
            Assert.AreEqual(XName.Get("hkx3packfile"), XDocument.Load(output).Root!.Name);
        }
    });

    [TestMethod]
    [DataRow("xml-to-hkx", false)]
    [DataRow("xml-to-hkx", true)]
    [DataRow("hkx-to-xml", false)]
    public Task ConvertersReportPublicationFailures(string command, bool sidecarIsDirectory) => WithScratchDirectory(async directory =>
    {
        bool xmlInput = command == "xml-to-hkx";
        string input = Path.Combine(directory, xmlInput ? "skeleton.xml" : "skeleton.hkx");
        string output = Path.ChangeExtension(input, xmlInput ? ".hkx" : ".xml");
        string sidecar = output + ".ids.json";
        string blocked = sidecarIsDirectory ? sidecar : output;
        string? existing = sidecarIsDirectory ? output : xmlInput ? sidecar : null;
        if (xmlInput)
            File.WriteAllText(input, SampleXML);
        else
            File.WriteAllBytes(input, PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE()));
        byte[] source = File.ReadAllBytes(input);
        Directory.CreateDirectory(blocked);
        if (existing is not null)
            File.WriteAllText(existing, "existing output");

        string[] args = xmlInput ? ["--sidecar", input] : [input];
        var result = await Run(command, directory, args);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        string errorPrefix = $"{command}: {input}: ";
        StringAssert.StartsWith(result.Error, errorPrefix);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Error[errorPrefix.Length..]));
        CollectionAssert.AreEqual(source, File.ReadAllBytes(input));
        Assert.IsTrue(Directory.Exists(blocked));
        if (existing is not null)
            Assert.AreEqual("existing output", File.ReadAllText(existing));
        CollectionAssert.AreEquivalent(existing is null ? new[] { input, blocked } : new[] { input, blocked, existing },
            Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    public Task CheckerReportsCountsAndDetailedLocationsOnStdout() => WithScratchDirectory(async directory =>
    {
        var transform = Matrix4x4.Identity;
        transform.M14 = 2;
        transform.M41 = float.NaN;
        transform.M42 = float.NegativeInfinity;
        transform.M43 = float.PositiveInfinity;
        var frame = new hkSimpleLocalFrame { m_transform = transform, m_name = "sample-name" };
        byte[] bytes = PackFileFixture.WriteHKX(frame, HKXHeader.SkyrimSE());
        int nameOffset = bytes.AsSpan().IndexOf("sample-name"u8);
        Assert.IsTrue(nameOffset >= 0);
        bytes[nameOffset] = 0xE9;
        bytes[nameOffset + 1] = 0x01;
        string path = Path.Combine(directory, "sample.hkx");
        File.WriteAllBytes(path, bytes);

        var summary = await Run("check-hkx", directory, path);
        Assert.AreEqual(1, summary.Code, summary.Error);
        Assert.AreEqual(string.Empty, summary.Error);
        StringAssert.Contains(summary.Output, "6 problem(s)");
        StringAssert.Contains(summary.Output, "NaNs: 1");
        StringAssert.Contains(summary.Output, "Infinities: 2");
        StringAssert.Contains(summary.Output, "Transform problems: 1");
        StringAssert.Contains(summary.Output, "String problems: 2");
        Assert.IsFalse(summary.Output.Contains("File offset"));

        var diagnostic = await Run("check-hkx", directory, "--diagnostic", path);
        Assert.AreEqual(1, diagnostic.Code, diagnostic.Error);
        Assert.AreEqual(string.Empty, diagnostic.Error);
        StringAssert.Contains(diagnostic.Output, summary.Output);
        StringAssert.Contains(diagnostic.Output, $"File offset 0x{nameOffset:X}");
        StringAssert.Contains(diagnostic.Output, nameof(hkSimpleLocalFrame));
        StringAssert.Contains(diagnostic.Output, "M14");
        StringAssert.Contains(diagnostic.Output, "-Infinity");
        StringAssert.Contains(diagnostic.Output, "XML 1.0");
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

        var defaultSanitize = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(1, defaultSanitize.Code);
        StringAssert.Contains(defaultSanitize.Error, "--auto-correct");
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

        var autoCorrect = await Run("sanitize-hkx", directory, "--auto-correct", path);
        Assert.AreEqual(0, autoCorrect.Code, autoCorrect.Error);
        byte[] repairedBytes = File.ReadAllBytes(path);
        CollectionAssert.AreEqual("??"u8.ToArray(), repairedBytes[nameOffset..(nameOffset + 2)]);
        var repaired = (hkSimpleLocalFrame)Util.ReadHKX(repairedBytes).Root;
        Assert.AreEqual("??mple-name", repaired.m_name);
        Assert.AreEqual(0f, repaired.m_transform.M14);
        Assert.AreEqual(0u, BitConverter.SingleToUInt32Bits(repaired.m_transform.M41));
        Assert.AreEqual(float.MinValue, repaired.m_transform.M42);
        Assert.AreEqual(float.MaxValue, repaired.m_transform.M43);

        var recheck = await Run("check-hkx", directory, path);
        Assert.AreEqual(0, recheck.Code, recheck.Error);
        StringAssert.Contains(recheck.Output, "0 problem(s)");
    });

    [TestMethod]
    public Task CheckerUsesTheHavokHalfEncoding() => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "-material.hkx");
        var material = new hkpMaterial { m_rollingFrictionMultiplier = BitConverter.UInt16BitsToHalf(0x7F80) };
        File.WriteAllBytes(path, PackFileFixture.WriteHKX(material, HKXHeader.SkyrimSE()));
        var nativeInfinity = await Run("check-hkx", directory, "-d", "--", "-material.hkx");
        Assert.AreEqual(1, nativeInfinity.Code, nativeInfinity.Error);
        StringAssert.Contains(nativeInfinity.Output, "hkHalf value +Infinity (bits 0x7F80)");

        var corrected = await Run("sanitize-hkx", directory, "-a", "--", "-material.hkx");
        Assert.AreEqual(0, corrected.Code, corrected.Error);
        var repaired = (hkpMaterial)Util.ReadHKX(path).Root;
        Assert.AreEqual((ushort)0x7F7F, BitConverter.HalfToUInt16Bits(repaired.m_rollingFrictionMultiplier));

        material.m_rollingFrictionMultiplier = BitConverter.UInt16BitsToHalf(0x7C00);
        File.WriteAllBytes(path, PackFileFixture.WriteHKX(material, HKXHeader.SkyrimSE()));
        var nativeFinite = await Run("check-hkx", directory, "--", "-material.hkx");
        Assert.AreEqual(0, nativeFinite.Code, nativeFinite.Error);
        StringAssert.Contains(nativeFinite.Output, "0 problem(s)");
    });

    [TestMethod]
    public Task CheckerReportsStructuralFindingsThatSanitizerCanRepair() => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "structure.hkx");
        byte[] expected = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        byte[] bytes = (byte[])expected.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x20), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x24), 0);
        File.WriteAllBytes(path, bytes);
        var mismatch = await Run("check-hkx", directory, "-d", path);
        Assert.AreEqual(1, mismatch.Code, mismatch.Error);
        Assert.AreEqual(string.Empty, mismatch.Error);
        StringAssert.Contains(mismatch.Output, "Structural problems: 1");

        var recovered = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(0, recovered.Code, recovered.Error);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));
    });

    [TestMethod]
    [DataRow(0x10, "Truncated HKX header")]
    [DataRow(0x40, "Remaining size of stream was smaller")]
    public Task BinaryCommandsReportTruncatedInput(int length, string diagnostic) => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "truncated.hkx");
        byte[] bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE())[..length];
        File.WriteAllBytes(path, bytes);

        foreach (string command in new[] { "hkx-to-xml", "check-hkx", "sanitize-hkx", "hkx-id-sidecar" })
        {
            var result = await Run(command, directory, path);
            Assert.AreEqual(1, result.Code, result.Error);
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.StartsWith(result.Error, $"{command}: {path}: ");
            StringAssert.Contains(result.Error, diagnostic);
        }
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
    });

    [TestMethod]
    public Task SanitizerCanonicalizesWAndBooleanBytesWithoutOptIn() => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "recoverable.hkx");
        var header = HKXHeader.SkyrimSE();
        byte[] expected = PackFileFixture.WriteHKX(new hkaBone { m_lockTranslation = true }, header);
        byte[] bytes = (byte[])expected.Clone();
        const int dataHeader = 0x40 + 2 * 0x30;
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataHeader + 0x14));
        int booleanOffset = dataStart + sizeof(ulong);
        bytes[booleanOffset] = 0xFE;
        File.WriteAllBytes(path, bytes);

        var check = await Run("check-hkx", directory, "-d", path);
        Assert.AreEqual(1, check.Code, check.Error);
        StringAssert.Contains(check.Output, $"File offset 0x{booleanOffset:X}");
        StringAssert.Contains(check.Output, "Noncanonical hkBool");
        var sanitize = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(0, sanitize.Code, sanitize.Error);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));

        var frame = new hkSimpleLocalFrame { m_transform = Matrix4x4.Identity };
        expected = PackFileFixture.WriteHKX(frame, header);
        var transform = frame.m_transform;
        transform.M44 = 0;
        frame.m_transform = transform;
        File.WriteAllBytes(path, PackFileFixture.WriteHKX(frame, header));
        sanitize = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(0, sanitize.Code, sanitize.Error);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));
    });

    [TestMethod]
    [DataRow(0x80000000u, 0x00000000u)]
    [DataRow(0x7F800000u, 0x7FC00001u)]
    public Task CheckerAndSanitizerUseStockExtractedMotionW(uint translationBits, uint scaleBits) =>
        WithScratchDirectory(async directory =>
        {
            var fixture = RagdollTests.CreateRig();
            fixture.Forward.m_mapping.m_extractedMotionMapping =
                fixture.Forward.m_mapping.m_extractedMotionMapping with { M21 = 0.6f, M24 = 0.8f, M34 = 1f };
            fixture.Reverse.m_mapping.m_extractedMotionMapping =
                fixture.Reverse.m_mapping.m_extractedMotionMapping with { M34 = 1f };
            byte[] expected = PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE());
            using var canonical = new MemoryStream(expected);
            var mapperOffsets = BinaryWriterOracle.ReadDefinitionsByOffset(canonical)
                .Where(definition => definition.ClassName == nameof(hkaSkeletonMapper))
                .Select(definition => checked((int)definition.Offset)).ToArray();
            Assert.HasCount(2, mapperOffsets);

            const int dataHeader = 0x40 + 2 * 0x30;
            int dataStart = BinaryPrimitives.ReadInt32LittleEndian(expected.AsSpan(dataHeader + 0x14));
            const int extractedMotionOffset = 0x10 + 0x40; // Inline mapper data and extracted-motion field.
            int translationW = dataStart + mapperOffsets[0] + extractedMotionOffset + 0x0C;
            int scaleW = dataStart + mapperOffsets[1] + extractedMotionOffset + 0x2C;
            byte[] bytes = (byte[])expected.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(translationW), translationBits);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(scaleW), scaleBits);
            string path = Path.Combine(directory, "mapper.hkx");
            File.WriteAllBytes(path, bytes);

            using var roundTrip = new MemoryStream();
            Util.WriteHKX(Util.ReadHKX(bytes), roundTrip);
            CollectionAssert.AreEqual(bytes, roundTrip.ToArray());

            var check = await Run("check-hkx", directory, "--diagnostic", path);
            Assert.AreEqual(1, check.Code, check.Error);
            StringAssert.Contains(check.Output, "Transform problems: 2");
            AssertFinding("translation W", translationW, translationBits, 0);
            AssertFinding("scale W", scaleW, scaleBits, 1);
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

            var sanitize = await Run("sanitize-hkx", directory, path);
            Assert.AreEqual(0, sanitize.Code, sanitize.Error);
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));

            var recheck = await Run("check-hkx", directory, path);
            Assert.AreEqual(0, recheck.Code, recheck.Error);
            var repeat = await Run("sanitize-hkx", directory, path);
            Assert.AreEqual(0, repeat.Code, repeat.Error);
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));

            void AssertFinding(string lane, int offset, uint bits, int stock)
            {
                string finding = check.Output.Split('\n').Single(line =>
                    line.Contains($"extractedMotionMapping {lane}", StringComparison.Ordinal));
                StringAssert.Contains(finding, nameof(hkaSkeletonMapper));
                StringAssert.Contains(finding, $"File offset 0x{offset:X}");
                StringAssert.Contains(finding, $"0x{bits:X8}");
                StringAssert.Contains(finding, $"expected {stock}");
            }
        });

    [TestMethod]
    public Task CheckerReportsCrossedMappingsAndSanitizerRemovesThemOnRequest() => WithScratchDirectory(async directory =>
    {
        var fixture = CreateMappedLegs("Leg_R[01]", "Ragdoll_Leg_R[01]");
        var forward = fixture.Forward.m_mapping;
        var expectedPairs = new[] { forward.m_simpleMappings[0], forward.m_simpleMappings[2] };
        var expectedReverse = fixture.Reverse.m_mapping.m_simpleMappings.ToArray();
        string path = Path.Combine(directory, "mapper.hkx");
        byte[] bytes = PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE());
        File.WriteAllBytes(path, bytes);

        var check = await Run("check-hkx", directory, "--diagnostic", path);
        Assert.AreEqual(1, check.Code, check.Error);
        Assert.AreEqual(string.Empty, check.Error);
        StringAssert.Contains(check.Output, "1 problem(s)");
        StringAssert.Contains(check.Output, "Structural problems: 1");
        string finding = check.Output.Split('\n').Single(line =>
            line.Contains("Ragdoll_Leg_L[01]", StringComparison.Ordinal));
        StringAssert.Contains(finding, "Leg_L[01]");
        StringAssert.Contains(finding, "Leg_R[01]");
        StringAssert.Contains(finding, "Animation");
        StringAssert.Contains(finding, "Ragdoll");
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

        using var roundTrip = new MemoryStream();
        Util.WriteHKX(Util.ReadHKX(bytes), roundTrip);
        CollectionAssert.AreEqual(bytes, roundTrip.ToArray());

        var defaultRepair = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(0, defaultRepair.Code, defaultRepair.Error);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
        var autoCorrect = await Run("sanitize-hkx", directory, "--auto-correct", path);
        Assert.AreEqual(0, autoCorrect.Code, autoCorrect.Error);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

        var sanitize = await Run("sanitize-hkx", directory, "--remove-mismappings", path);
        Assert.AreEqual(0, sanitize.Code, sanitize.Error);
        var saved = (hkRootLevelContainer)Util.ReadHKX(path).Root;
        var savedReverse = ((hkaSkeletonMapper)saved.m_namedVariants[2].m_variant!).m_mapping;
        var savedForward = ((hkaSkeletonMapper)saved.m_namedVariants[3].m_variant!).m_mapping;
        CollectionAssert.AreEqual(expectedPairs, savedForward.m_simpleMappings.ToArray());
        CollectionAssert.AreEqual(expectedReverse, savedReverse.m_simpleMappings.ToArray());
        CollectionAssert.AreEqual(forward.m_chainMappings.ToArray(), savedForward.m_chainMappings.ToArray());
        CollectionAssert.AreEqual(forward.m_unmappedBones.ToArray(), savedForward.m_unmappedBones.ToArray());

        var recheck = await Run("check-hkx", directory, path);
        Assert.AreEqual(0, recheck.Code, recheck.Error);
        byte[] repaired = File.ReadAllBytes(path);
        var repeat = await Run("sanitize-hkx", directory, "--remove-mismappings", path);
        Assert.AreEqual(0, repeat.Code, repeat.Error);
        CollectionAssert.AreEqual(repaired, File.ReadAllBytes(path));
    });

    [TestMethod]
    [DataRow("same-side", 1)]
    [DataRow("missing-reciprocal", 1)]
    [DataRow("crossed-reciprocal", 2)]
    [DataRow("same-source", 0)]
    [DataRow("two-destinations", 2)]
    public Task SanitizerPreservesDuplicateMappingsWithoutAnUnambiguousRepair(string scenario, int findingCount) => WithScratchDirectory(async directory =>
    {
        bool sameSide = scenario is "same-side" or "two-destinations";
        var fixture = CreateMappedLegs(sameSide ? "Leg_L[02]" : "Leg_R[01]",
            sameSide ? "Ragdoll_Leg_L[02]" : "Ragdoll_Leg_R[01]");
        var forward = fixture.Forward.m_mapping;
        var reverse = fixture.Reverse.m_mapping;
        if (scenario == "missing-reciprocal")
            reverse.m_simpleMappings.RemoveAt(1);
        if (scenario == "crossed-reciprocal")
            reverse.m_simpleMappings.Add(new hkaSkeletonMapperDataSimpleMapping
            {
                m_boneA = 1, m_boneB = 4, m_aFromBTransform = reverse.m_simpleMappings[0].m_aFromBTransform
            });
        if (scenario == "same-source")
            forward.m_simpleMappings[1].m_boneA = 1;
        if (scenario == "two-destinations")
            forward.m_simpleMappings.Add(new hkaSkeletonMapperDataSimpleMapping
            {
                m_boneA = 1, m_boneB = 4, m_aFromBTransform = forward.m_simpleMappings[0].m_aFromBTransform
            });
        string path = Path.Combine(directory, "mapper.hkx");
        byte[] bytes = PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE());
        File.WriteAllBytes(path, bytes);

        var check = await Run("check-hkx", directory, "--diagnostic", path);
        Assert.AreEqual(findingCount == 0 ? 0 : 1, check.Code, check.Error);
        StringAssert.Contains(check.Output, $"Structural problems: {findingCount}");
        if (findingCount != 0)
            StringAssert.Contains(check.Output, "Ragdoll_Leg_L[01]");
        if (scenario == "two-destinations")
            StringAssert.Contains(check.Output, "Ragdoll_Leg_L[02]");
        var sanitize = await Run("sanitize-hkx", directory, "--remove-mismappings", path);
        Assert.AreEqual(0, sanitize.Code, sanitize.Error);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
    });

    private static RagdollTests.RigFixture CreateMappedLegs(string otherAnimationBone, string otherRagdollBone)
    {
        var fixture = RagdollTests.CreateRig();
        var forward = fixture.Forward.m_mapping;
        forward.m_skeletonA!.m_bones[1].m_name = "Leg_L[01]";
        forward.m_skeletonA.m_bones[4].m_name = otherAnimationBone;
        forward.m_skeletonB!.m_bones[1].m_name = "Ragdoll_Leg_L[01]";
        forward.m_skeletonB.m_bones[4].m_name = otherRagdollBone;

        foreach (var data in new[] { forward, fixture.Reverse.m_mapping })
        {
            var left = data.m_simpleMappings[0];
            data.m_simpleMappings = new List<hkaSkeletonMapperDataSimpleMapping>
            {
                left, new() { m_boneA = 4, m_boneB = 4, m_aFromBTransform = left.m_aFromBTransform }
            };
            data.m_extractedMotionMapping = data.m_extractedMotionMapping with { M34 = 1f };
            data.m_unmappedBones = [0];
        }
        forward.m_simpleMappings.Insert(1, new hkaSkeletonMapperDataSimpleMapping
        {
            m_boneA = 4, m_boneB = 1, m_aFromBTransform = forward.m_simpleMappings[0].m_aFromBTransform
        });
        return fixture;
    }

    [TestMethod]
    public Task SanitizerPreservesInputWhenStagedRepairFailsValidation() => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "invalid-transform.hkx");
        var transform = Matrix4x4.Identity;
        transform.M11 = 2f;
        transform.M44 = 0f;
        var frame = new hkSimpleLocalFrame { m_transform = transform };
        byte[] bytes = PackFileFixture.WriteHKX(frame, HKXHeader.SkyrimSE());
        File.WriteAllBytes(path, bytes);

        var sanitize = await Run("sanitize-hkx", directory, path);
        Assert.AreEqual(1, sanitize.Code, sanitize.Error);
        Assert.AreEqual(string.Empty, sanitize.Output);
        StringAssert.Contains(sanitize.Error, "Sanitized HKX would still have 1 issue(s)");
        StringAssert.Contains(sanitize.Error, "Non-orthonormal hkTransform rotation");
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(directory));
    });

    [TestMethod]
    [DataRow("local", 0x18, 2 * sizeof(uint))]
    [DataRow("global", 0x1C, 3 * sizeof(uint))]
    [DataRow("virtual", 0x20, 3 * sizeof(uint))]
    public Task CheckerIdentifiesDuplicateFixupRecordsOnStderr(string kind, int tableField, int recordSize) => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "duplicate-fixup.hkx");
        var root = new hkSimpleLocalFrame
        {
            m_transform = Matrix4x4.Identity,
            m_name = "root",
            m_children =
            [
                new hkSimpleLocalFrame { m_transform = Matrix4x4.Identity },
                new hkSimpleLocalFrame { m_transform = Matrix4x4.Identity }
            ]
        };
        byte[] bytes = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
        const int dataHeader = 0x40 + 2 * 0x30;
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataHeader + 0x14));
        int firstRecord = dataStart + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataHeader + tableField));
        int secondRecord = firstRecord + recordSize;
        uint source = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(firstRecord));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(secondRecord), source);
        File.WriteAllBytes(path, bytes);

        var check = await Run("check-hkx", directory, "-d", path);
        Assert.AreEqual(1, check.Code, check.Error);
        Assert.AreEqual(string.Empty, check.Output);
        StringAssert.Contains(check.Error, path);
        StringAssert.Contains(check.Error, $"Duplicate {kind} fixup for __data__+0x{source:X}");
        StringAssert.Contains(check.Error, $"table file offset 0x{secondRecord:X}");
    });

    [TestMethod]
    public Task CheckerRunsRagdollConsistencyOnlyWhenRequested() => WithScratchDirectory(async directory =>
    {
        const string fileName = "-paired.hkx";
        string path = Path.Combine(directory, fileName);
        var fixture = RagdollTests.CreateCenterOfMassCheckRig();
        byte[] source = PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE());
        File.WriteAllBytes(path, source);

        var ordinary = await Run("check-hkx", directory, "--", fileName);
        Assert.AreEqual(0, ordinary.Code, ordinary.Error);
        StringAssert.Contains(ordinary.Output, "0 problem(s)");
        Assert.IsFalse(ordinary.Output.Contains("Stored model center of mass", StringComparison.OrdinalIgnoreCase));

        var detailed = await Run("check-hkx", directory, "--diagnostic", "--ragdoll-consistency", "--", fileName);
        Assert.AreEqual(1, detailed.Code, detailed.Error);
        Assert.AreEqual(string.Empty, detailed.Error);
        StringAssert.Contains(detailed.Output, "Stored model center of mass");
        StringAssert.Contains(detailed.Output, "[Inconsistency/joint-pivot]");
        StringAssert.Contains(detailed.Output, "[Inconsistency/mapper-reciprocity]");
        CollectionAssert.AreEqual(source, File.ReadAllBytes(path));
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task CheckerRagdollConsistencySucceedsWithOrWithoutAMassModelDifference(bool offsetCenter) =>
        WithScratchDirectory(async directory =>
        {
            string path = Path.Combine(directory, "one-body.hkx");
            var fixture = RagdollTests.CreateSingleBodyCheckRig(offsetCenter);
            File.WriteAllBytes(path, PackFileFixture.WriteHKX(fixture.Root, HKXHeader.SkyrimSE()));

            var check = await Run("check-hkx", directory, "-r", "-d", path);
            Assert.AreEqual(0, check.Code, check.Output + check.Error);
            Assert.AreEqual(offsetCenter, check.Output.Contains("[AlignmentDifference/model-com]", StringComparison.Ordinal));
            StringAssert.Contains(check.Output, "Ragdoll inconsistencies: 0");
        });

    [TestMethod]
    public Task CheckerAcceptsRagdollConsistencyForAnArmatureOnlyAsset() => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, "armature.hkx");
        var skeleton = RagdollTests.CreateCenterOfMassCheckRig().Forward.m_mapping.m_skeletonA!;
        byte[] source = PackFileFixture.WriteHKX(skeleton, HKXHeader.SkyrimSE());
        File.WriteAllBytes(path, source);

        var check = await Run("check-hkx", directory, "--ragdoll-consistency", path);
        Assert.AreEqual(0, check.Code, check.Error);
        Assert.IsFalse(check.Output.Contains("Stored model center of mass", StringComparison.OrdinalIgnoreCase));
        var report = SkeletonModel.ReadSkeleton(path).CheckRagdollConsistency();
        Assert.IsFalse(report.HasRagdoll);
        Assert.HasCount(0, report.Findings);
        Assert.IsNull(report.StoredCenterOfMass);
        Assert.IsNull(report.ColliderCenterOfMass);
        CollectionAssert.AreEqual(source, File.ReadAllBytes(path));
    });

    [TestMethod]
    public Task CheckerReportsHelpAndUsage() => WithScratchDirectory(async directory =>
    {
        var help = await Run("check-hkx", directory, "-h");
        Assert.AreEqual(0, help.Code, help.Error);
        StringAssert.Contains(help.Output, "--diagnostic");
        StringAssert.Contains(help.Output, "--ragdoll-consistency");

        var usage = await Run("check-hkx", directory, "--unknown");
        Assert.AreEqual(2, usage.Code);
        Assert.AreEqual(string.Empty, usage.Output);
        StringAssert.Contains(usage.Error, "Usage:");
    });

    [TestMethod]
    public Task DumpCommandPrintsSkeletonFromBinary() => WithScratchDirectory(async directory =>
    {
        const string fileName = "-test rig.hkx";
        string hkx = Path.Combine(directory, fileName);
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "skeleton.xml");
        using (var stream = File.Create(hkx))
            Util.WriteHKX(Util.ReadXML(fixture), stream);
        byte[] original = File.ReadAllBytes(hkx);

        var result = await Run("hkx-dump", directory, "--", fileName);

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Error);
        StringAssert.Contains(result.Output, "Armature \"Test rig\"");
        StringAssert.Contains(result.Output, "[1] \"Joint\"");
        StringAssert.Contains(result.Output, "Parent [0] \"Base\"");
        StringAssert.Contains(result.Output, "Lock translation yes");
        StringAssert.Contains(result.Output, "Reference local transform");
        StringAssert.Contains(result.Output, "translation (m)");
        StringAssert.Contains(result.Output, "Float slots (2)");
        StringAssert.Contains(result.Output, "[0] \"Weight\"");
        StringAssert.Contains(result.Output, "Reference floats (2)");
        StringAssert.Contains(result.Output, "[1] -0.5");
        StringAssert.Contains(result.Output, "Ragdoll (none)");
        string[] lines = result.Output.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        string[] ids = new[] { "Root", "Armature \"Test rig\"", "    [0] \"Base\"", "    [1] \"Joint\"" }
            .Select(prefix => lines.Single(line => line.StartsWith(prefix, StringComparison.Ordinal)).Split(" UUID ")[^1])
            .ToArray();
        Assert.IsTrue(ids.All(id => PackFile.TryParseObjectId(id, out _)));
        Assert.AreEqual(ids[0], ids[1]);
        Assert.AreEqual(3, ids.Distinct().Count());
        CollectionAssert.Contains(lines, "    [0] \"Weight\"");
        CollectionAssert.Contains(lines, "    [1] -0.5");
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(new[] { hkx }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow(".hkx")]
    [DataRow(".xml")]
    public Task DumpCommandReportsSourceUuidsAndPreservesReferencesToSharedPhysics(string extension) => WithScratchDirectory(async directory =>
    {
        var fixture = RagdollTests.CreateRig();
        var firstBody = fixture.Rig.m_rigidBodies[0]!;
        var sphere = new hkpSphereShape { m_radius = 69.99125f };
        firstBody.m_collidable.m_shape = sphere;
        fixture.Rig.m_rigidBodies[1]!.m_collidable.m_shape = sphere;
        var wrapper = new hkpConvexTranslateShape
        {
            m_childShape = new hkpSingleShapeContainer { m_childShape = sphere },
            m_translation = new(2f * 69.99125f, 0f, 0f, 0f)
        };
        fixture.Rig.m_rigidBodies[2]!.m_collidable.m_shape = wrapper;
        fixture.Rig.m_rigidBodies = [.. fixture.Rig.m_rigidBodies, firstBody];
        fixture.Rig.m_constraints = [.. fixture.Rig.m_constraints, fixture.Rig.m_constraints[0]];
        var forkInstance = fixture.Rig.m_constraints[0]!;
        var spareInstance = fixture.Rig.m_constraints[1]!;
        var forkDefinition = (hkpRagdollConstraintData)forkInstance.m_data!;
        var motor = new hkpPositionConstraintMotor { m_type = (sbyte)MotorType.TYPE_POSITION };
        forkDefinition.m_atoms.m_ragdollMotors.m_motors[0] = motor;
        var spring = new hkpSpringDamperConstraintMotor
        {
            m_type = (sbyte)MotorType.TYPE_SPRING_DAMPER, m_springConstant = 12f, m_springDamping = 3f
        };
        ((hkpRagdollConstraintData)spareInstance.m_data!).m_atoms.m_ragdollMotors.m_motors[0] = spring;
        var animation = fixture.Forward.m_mapping.m_skeletonA!;
        var ragdollSkeleton = fixture.Rig.m_skeleton!;
        var physics = fixture.Root.m_namedVariants.Select(variant => variant.m_variant).OfType<hkpPhysicsData>().Single();
        var records = new List<(IHavokObject Object, string LinePrefix)>
        {
            (fixture.Root, "Root UUID "),
            (animation, "Armature \"Animation\""),
            (fixture.Rig, "Ragdoll \"Ragdoll\""),
            (ragdollSkeleton, "  Skeleton UUID "),
            (fixture.Forward, "Animation to ragdoll map"),
            (fixture.Reverse, "Ragdoll to animation map"),
            (fixture.Forward.m_mapping, "  Mapping data UUID "),
            (fixture.Reverse.m_mapping, "  Mapping data UUID "),
            (fixture.Forward.m_mapping.m_simpleMappings.Single(), "    [1] \"Joint\" -> [1] \"Joint\""),
            (fixture.Reverse.m_mapping.m_simpleMappings.Single(), "    [1] \"Joint\" -> [1] \"Joint\""),
            (fixture.Forward.m_mapping.m_chainMappings.Single(), "    [2] \"Chain Start\" to [3] \"Chain End\" -> [2] \"Fork\" to [3] \"Fork End\""),
            (fixture.Reverse.m_mapping.m_chainMappings.Single(), "    [2] \"Fork\" to [3] \"Fork End\" -> [2] \"Chain Start\" to [3] \"Chain End\""),
            (physics, "  Companion physics data UUID "),
            (physics.m_systems.Single()!, "  Companion physics system yes"),
            (sphere, "    [0] hkpSphereShape"),
            (wrapper, "    [1] hkpConvexTranslateShape"),
            (forkInstance, "      Ragdoll instance \"Fork constraint\""),
            (spareInstance, "      Ragdoll instance \"Spare constraint\""),
            (forkDefinition, "        Definition [0] hkpRagdollConstraintData"),
            (spareInstance.m_data!, "        Definition [1] hkpRagdollConstraintData"),
            (motor, "          Motor slot [0]  motor [0] hkpPositionConstraintMotor"),
            (spring, "          Motor slot [0]  motor [1] hkpSpringDamperConstraintMotor"),
        };
        foreach (hkaSkeleton skeleton in new[] { animation, ragdollSkeleton })
            for (int index = 0; index < skeleton.m_bones.Count; index++)
                records.Add((skeleton.m_bones[index], $"    [{index}] \"{skeleton.m_bones[index].m_name}\""));
        for (int index = 0; index < 3; index++)
        {
            var body = fixture.Rig.m_rigidBodies[index]!;
            records.Add((body, $"    [{index}] \"{body.m_name}\""));
        }
        var pack = PackFileFixture.Create(fixture.Root, HKXHeader.SkyrimSE());
        for (int index = 0; index < records.Count; index++)
            pack.SetObjectId(records[index].Object, $"urn:uuid:64ef2e91-6287-48ed-8a20-{index + 1:x12}");

        string input = Path.Combine(directory, "ragdoll" + extension);
        if (extension == ".xml")
            Util.WriteXML(pack, input);
        else
        {
            using var binary = File.Create(input);
            using var sidecar = File.Create(input + ".ids.json");
            Util.WriteHKX(pack, binary, sidecar);
        }

        var result = await Run("hkx-dump", directory, input);

        Assert.AreEqual(0, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Error);
        StringAssert.Contains(result.Output, "Animation to ragdoll map");
        StringAssert.Contains(result.Output, "[2] \"Chain Start\" to [3] \"Chain End\" -> [2] \"Fork\" to [3] \"Fork End\"");
        StringAssert.Contains(result.Output, "Ragdoll rigid body slots (4)");
        StringAssert.Contains(result.Output, "[3] -> [0]");
        StringAssert.Contains(result.Output, "Ragdoll colliders (3)");
        StringAssert.Contains(result.Output, "Geometry  radius (m) 1");
        StringAssert.Contains(result.Output, "Geometry  child [0]  shape-from-child translation (m) (2, 0, 0)");
        StringAssert.Contains(result.Output, "spring constant (native) 12  damping (native) 3");
        StringAssert.Contains(result.Output, "Joints (2)");
        StringAssert.Contains(result.Output, "Ragdoll constraint slots (3)");
        StringAssert.Contains(result.Output, "[2] -> [0]");
        string[] lines = result.Output.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        foreach (var (obj, prefix) in records)
        {
            string id = pack.GetObjectId(obj);
            Assert.IsTrue(lines.Any(line => line.StartsWith(prefix, StringComparison.Ordinal)
                && line.EndsWith($"UUID {id}", StringComparison.Ordinal)), $"Expected {prefix} to report {id}.");
        }
    });

    [TestMethod]
    public Task DumpCommandReportsHelpAndUsage() => WithScratchDirectory(async directory =>
    {
        const string usage = "Usage: hkx-dump [--] FILE";
        foreach (string option in new[] { "-h", "--help" })
        {
            var help = await Run("hkx-dump", directory, option);
            Assert.AreEqual(0, help.Code, help.Error);
            StringAssert.Contains(help.Output, usage);
            Assert.AreEqual(string.Empty, help.Error);
        }

        foreach (string[] args in new[] { Array.Empty<string>(), new[] { "--unknown" }, new[] { "--" }, new[] { "a.hkx", "b.hkx" } })
        {
            var rejected = await Run("hkx-dump", directory, args);
            Assert.AreEqual(2, rejected.Code, rejected.Error);
            Assert.AreEqual(string.Empty, rejected.Output);
            StringAssert.Contains(rejected.Error, usage);
        }

        Assert.AreEqual(0, Directory.GetFileSystemEntries(directory).Length);
    });

    [TestMethod]
    public Task DumpCommandRejectsBinaryWithoutSkeleton() => WithScratchDirectory(async directory =>
    {
        const string fileName = "empty.hkx";
        string hkx = Path.Combine(directory, fileName);
        byte[] original = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
        File.WriteAllBytes(hkx, original);

        var result = await Run("hkx-dump", directory, fileName);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, fileName);
        StringAssert.Contains(result.Error, "no animation skeleton");
        CollectionAssert.AreEqual(original, File.ReadAllBytes(hkx));
        CollectionAssert.AreEqual(new[] { hkx }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("hkx-to-xml", "missing.hkx", 1)]
    [DataRow("xml-to-hkx", "missing.xml", 1)]
    [DataRow("check-hkx", "missing.hkx", 3)]
    [DataRow("sanitize-hkx", "missing.hkx", 1)]
    [DataRow("hkx-id-sidecar", "missing.hkx", 1)]
    public Task CommandsReportMissingInput(string command, string fileName, int exitCode) => WithScratchDirectory(async directory =>
    {
        string path = Path.Combine(directory, fileName);
        var fileError = Assert.ThrowsExactly<FileNotFoundException>(() =>
        {
            using var input = File.OpenRead(path);
        });

        var result = await Run(command, directory, fileName);

        Assert.AreEqual(exitCode, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, $"{command}: {fileName}: {fileError.Message}");
        Assert.AreEqual(0, Directory.GetFileSystemEntries(directory).Length);
    });

    [TestMethod]
    [DataRow("hkx-to-xml", false)]
    [DataRow("check-hkx", false)]
    [DataRow("check-hkx", true)]
    [DataRow("sanitize-hkx", false)]
    [DataRow("hkx-id-sidecar", false)]
    public Task BinaryCommandsRejectTagfilesWithoutWritingOutput(string command, bool diagnostic) =>
        WithScratchDirectory(async directory =>
        {
            const string fileName = "tagfile.hkx";
            string path = Path.Combine(directory, fileName);
            byte[] input = [0, 0, 0, 8, (byte)'T', (byte)'A', (byte)'G', (byte)'0'];
            File.WriteAllBytes(path, input);

            string[] args = diagnostic ? ["--diagnostic", fileName] : [fileName];
            var result = await Run(command, directory, args);

            Assert.AreEqual(1, result.Code, $"{result.Output}\n{result.Error}");
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.Contains(result.Error, "TAG0");
            StringAssert.Contains(result.Error, "unsupported", StringComparison.OrdinalIgnoreCase);
            CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
        });

    [TestMethod]
    [DataRow("hkx-to-xml", false, false)]
    [DataRow("hkx-to-xml", false, true)]
    [DataRow("check-hkx", false, false)]
    [DataRow("check-hkx", false, true)]
    [DataRow("check-hkx", true, false)]
    [DataRow("check-hkx", true, true)]
    [DataRow("sanitize-hkx", false, false)]
    [DataRow("sanitize-hkx", false, true)]
    [DataRow("hkx-id-sidecar", false, false)]
    [DataRow("hkx-id-sidecar", false, true)]
    public Task BinaryCommandsRejectUnmodeledContentWithoutWritingOutput(string command, bool diagnostic,
        bool typeSection) => WithScratchDirectory(async directory =>
    {
        const string fileName = "unmodeled.hkx";
        string path = Path.Combine(directory, fileName);
        var (input, offset) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection, 0x42);
        File.WriteAllBytes(path, input);

        string[] args = diagnostic ? ["--diagnostic", fileName] : [fileName];
        var result = await Run(command, directory, args);

        Assert.AreEqual(1, result.Code, $"{result.Output}\n{result.Error}");
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, typeSection ? "__types__" : "export", StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(result.Error, $"0x{offset:X}");
        StringAssert.Contains(result.Error, "unsupported", StringComparison.OrdinalIgnoreCase);
        CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("hkx-to-xml")]
    [DataRow("check-hkx")]
    public Task BinaryCommandsRejectTrailingBytesWithoutPublishingOutput(string command) =>
        WithScratchDirectory(async directory =>
        {
            const string fileName = "trailing-bytes.hkx";
            string path = Path.Combine(directory, fileName);
            byte[] complete = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
            byte[] input = [.. complete, 0x42];
            File.WriteAllBytes(path, input);

            var result = await Run(command, directory, fileName);

            Assert.AreEqual(1, result.Code, $"{result.Output}\n{result.Error}");
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.Contains(result.Error, "bytes after the last HKX section");
            StringAssert.Contains(result.Error, $"file offset 0x{complete.Length:X}");
            CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
        });

    [TestMethod]
    [DataRow("hkx3packfile", 11, "hk_2014.1.0-r1", DisplayName = "Rejects a non-Skyrim layout in HKX3 XML")]
    [DataRow("hkpackfile", 8, "hk_2010.2.0-r1", DisplayName = "Rejects generic Havok XML with Skyrim SE version attributes")]
    public Task XmlConverterRejectsUnsupportedDocumentsWithoutWritingOutput(string rootName, int classVersion,
        string contentsVersion) => WithScratchDirectory(async directory =>
    {
        const string fileName = "source.xml";
        string path = Path.Combine(directory, fileName);
        var document = XDocument.Parse(SampleXML);
        XElement packfile = document.Root!;
        packfile.Name = rootName;
        packfile.SetAttributeValue("classversion", classVersion);
        packfile.SetAttributeValue("contentsversion", contentsVersion);
        document.Save(path);
        byte[] input = File.ReadAllBytes(path);

        var result = await Run("xml-to-hkx", directory, "--sidecar", fileName);

        Assert.AreEqual(1, result.Code, $"{result.Output}\n{result.Error}");
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, "unsupported", StringComparison.OrdinalIgnoreCase);
        CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow(true, "classversion", DisplayName = "Rejects XML without header metadata")]
    [DataRow(false, "maxpredicate", DisplayName = "Rejects XML with incomplete header metadata")]
    public Task XmlConverterReportsMissingHeaderMetadataWithoutWritingOutput(bool omitAllMetadata, string missingAttribute) =>
        WithScratchDirectory(async directory =>
        {
            const string fileName = "source.xml";
            string path = Path.Combine(directory, fileName);
            var document = XDocument.Parse(SampleXML);
            XElement packfile = document.Root!;
            if (omitAllMetadata)
                packfile.Attributes().Where(attribute => attribute.Name != "toplevelobject").Remove();
            else
                packfile.Attribute(missingAttribute)!.Remove();
            document.Save(path);
            byte[] input = File.ReadAllBytes(path);

            var result = await Run("xml-to-hkx", directory, "--sidecar", fileName);

            Assert.AreEqual(1, result.Code, result.Error);
            Assert.AreEqual(string.Empty, result.Output);
            StringAssert.StartsWith(result.Error, $"xml-to-hkx: {fileName}: ");
            StringAssert.Contains(result.Error, $"Missing required XML attribute '{missingAttribute}'");
            CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
        });

    [TestMethod]
    public Task XmlConverterReportsMalformedXmlWithoutWritingOutput() => WithScratchDirectory(async directory =>
    {
        const string fileName = "malformed.xml";
        const string malformed = """
            <hkx3packfile>
              <hksection name="__data__">
            </hkx3packfile>
            """;
        string path = Path.Combine(directory, fileName);
        File.WriteAllText(path, malformed);

        var result = await Run("xml-to-hkx", directory, "--sidecar", fileName);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.StartsWith(result.Error, $"xml-to-hkx: {fileName}: ");
        StringAssert.Contains(result.Error, "hksection");
        StringAssert.Contains(result.Error, "hkx3packfile");
        Assert.AreEqual(malformed, File.ReadAllText(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("hkx-to-xml")]
    [DataRow("xml-to-hkx")]
    [DataRow("check-hkx")]
    [DataRow("sanitize-hkx")]
    [DataRow("hkx-id-sidecar")]
    public Task CommandsRejectIncompatiblePointerTargets(string command) => WithScratchDirectory(async directory =>
    {
        bool xmlInput = command == "xml-to-hkx";
        string path = Path.Combine(directory, xmlInput ? "mismatch.xml" : "mismatch.hkx");
        if (xmlInput)
        {
            using var stream = File.Create(path);
            PackFileFixture.WriteXMLWithIncompatibleEventPayload(stream);
        }
        else
        {
            File.WriteAllBytes(path, PackFileFixture.WriteHKXWithIncompatibleEventPayload());
        }
        byte[] input = File.ReadAllBytes(path);

        var result = await Run(command, directory, path);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, path);
        StringAssert.Contains(result.Error, "'hkbEventPayload'");
        StringAssert.Contains(result.Error, "'hkbEvent'");
        StringAssert.Contains(result.Error, xmlInput ? "payload" : "file offset 0x");
        CollectionAssert.AreEqual(input, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
    });

    [TestMethod]
    [DataRow("hkx-to-xml")]
    [DataRow("xml-to-hkx")]
    [DataRow("check-hkx")]
    [DataRow("sanitize-hkx")]
    [DataRow("hkx-id-sidecar")]
    public Task CommandsReportTheObjectThatExceededSafeDepth(string command) => WithScratchDirectory(async directory =>
    {
        bool xmlInput = command == "xml-to-hkx";
        string path = Path.Combine(directory, xmlInput ? "deep.xml" : "deep.hkx");
        using (var input = File.Create(path))
        {
            if (xmlInput)
                PackFileFixture.WriteParentChainXML(input, 10_001);
            else
                PackFileFixture.WriteParentChainHKX(input, 10_001);
        }

        var result = await Run(command, directory, path);

        Assert.AreEqual(1, result.Code, result.Error);
        Assert.AreEqual(string.Empty, result.Output);
        StringAssert.Contains(result.Error, "depth");
        StringAssert.Contains(result.Error, nameof(hkSimpleLocalFrame));
        StringAssert.Contains(result.Error, xmlInput ? "urn:uuid:" : "__data__+");
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFileSystemEntries(directory));
    });

    private static async Task WithScratchDirectory(Func<string, Task> test)
    {
        string directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            await test(directory);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static async Task<(int Code, string Output, string Error)> Run(string command, string directory, params string[] args)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, command + ".dll"));
        foreach (string arg in args)
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {command}.");
        using var stdout = process.StandardOutput;
        using var stderr = process.StandardError;
        var output = stdout.ReadToEndAsync();
        var error = stderr.ReadToEndAsync();
        var completion = Task.WhenAll(process.WaitForExitAsync(), output, error);
        try
        {
            await completion.WaitAsync(CommandTimeout);
        }
        catch (TimeoutException timeout)
        {
            throw await StopTimedOutProcess(process, completion, output, error, timeout);
        }
        return (process.ExitCode, await output, await error);
    }

    /// \brief Terminates a timed-out command and reports any output collected during bounded cleanup.
    private static async Task<TimeoutException> StopTimedOutProcess(Process process, Task completion,
        Task<string> output, Task<string> error, TimeoutException timeout)
    {
        var failures = new List<Exception> { timeout };
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            // The command may exit between the status check and the kill request.
        }
        catch (Exception killFailure)
        {
            failures.Add(killFailure);
        }

        try
        {
            await completion.WaitAsync(ProcessCleanupTimeout);
        }
        catch (Exception cleanupFailure)
        {
            failures.Add(cleanupFailure);
        }

        string command = string.Join(' ', process.StartInfo.ArgumentList);
        string stdout = output.IsCompletedSuccessfully ? output.Result : "(capture incomplete)";
        string stderr = error.IsCompletedSuccessfully ? error.Result : "(capture incomplete)";
        return new TimeoutException($"CLI invocation '{command}' exceeded {CommandTimeout.TotalSeconds} seconds.\n"
            + $"Standard output\n{stdout}\nStandard error\n{stderr}",
            failures.Count == 1 ? timeout : new AggregateException(failures));
    }
}
