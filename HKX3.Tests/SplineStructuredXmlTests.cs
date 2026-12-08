using System.Text;
using System.Xml.Linq;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineStructuredXmlTests
{
    private static readonly XNamespace Spline = "urn:hkx3:spline";

    [TestMethod]
    public void StructuredXmlPreservesBinaryAndSidecarAndExportsCanonicalRecords()
    {
        var pack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        using var binary = new MemoryStream();
        using var sidecar = new MemoryStream();
        Util.WriteStagedHKX(pack, binary, sidecar);
        binary.Position = 0;
        sidecar.Position = 0;
        var structured = StructuredXml(Util.ReadHKX(binary, sidecar));

        XElement root = structured.Descendants(Spline + "splineBlocks").Single();
        Assert.AreEqual("64", (string?)root.Attribute("byteCount"));
        var tracks = root.Descendants(Spline + "transformTrack").ToArray();
        Assert.AreEqual("BIT_THREE | SPLINE_X | BIT_SEVEN", (string?)tracks[0].Attribute("translationFlags"));
        Assert.AreEqual("CONSTANT_Y | CONSTANT_Z | SPLINE_X | SPLINE_W", (string?)tracks[0].Attribute("rotationFlags"));
        Assert.AreEqual("BIT_ZERO | BIT_ONE", (string?)tracks[1].Attribute("translationQuantization"));
        Assert.AreEqual("BIT_ONE | BIT_THREE", (string?)tracks[1].Attribute("rotationQuantization"));
        Assert.IsFalse(tracks[1].HasElements);
        var translation = tracks[0].Element(Spline + "translation")!;
        Assert.AreEqual("0 0 1 1", (string?)translation.Attribute("knotVector"));
        Assert.AreEqual("-0", (string?)translation.Element(Spline + "axis")!.Attribute("min"));
        Assert.AreEqual("0 65535", translation.Descendants(Spline + "codes").Single().Value);
        Assert.AreEqual("0102030405 060708090A", tracks[0].Element(Spline + "rotation")!.Element(Spline + "codes")!.Value);
        Assert.AreEqual("NaN:7FA12345", (string?)tracks[0].Element(Spline + "scale")!.Element(Spline + "axis")!.Attribute("value"));
        CollectionAssert.AreEqual(new[] { "A5 B6 C7", "DE", "F1 F2 F3" },
            root.Descendants(Spline + "padding").Select(entry => entry.Value).ToArray());
        Assert.AreEqual("00", root.Descendants(Spline + "floatMasks").Single().Value);
        Assert.AreEqual("00 00 80 3F F4 F5 F6 F7", root.Descendants(Spline + "floatTail").Single().Value);

        using var replay = new MemoryStream();
        using var replaySidecar = new MemoryStream();
        Util.WriteStagedHKX(ReadXml(structured), replay, replaySidecar);
        CollectionAssert.AreEqual(binary.ToArray(), replay.ToArray());
        CollectionAssert.AreEqual(sidecar.ToArray(), replaySidecar.ToArray());
        replay.Position = 0;
        replaySidecar.Position = 0;
        Assert.IsTrue(XNode.DeepEquals(structured, StructuredXml(Util.ReadHKX(replay, replaySidecar))));
    }

    [TestMethod]
    public void StructuredXmlRejectsMixedContentInvalidSymbolsAndMissingPadding()
    {
        var pack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        var mixed = StructuredXml(pack);
        mixed.Descendants(Spline + "splineBlocks").Single().AddBeforeSelf(new XText("0"));
        Assert.ThrowsExactly<FormatException>(() => ReadXml(mixed));

        var invalidSelector = StructuredXml(pack);
        invalidSelector.Descendants(Spline + "transformTrack").First().SetAttributeValue("translationQuantization", "BIT_ZERO");
        Assert.ThrowsExactly<FormatException>(() => ReadXml(invalidSelector));

        var invalidFlags = StructuredXml(pack);
        invalidFlags.Descendants(Spline + "transformTrack").First().SetAttributeValue("rotationFlags", "CONSTANT_Y | CONSTANT_Y");
        Assert.ThrowsExactly<FormatException>(() => ReadXml(invalidFlags));

        var missingPadding = StructuredXml(pack);
        missingPadding.Descendants(Spline + "padding").First().Remove();
        Assert.ThrowsExactly<InvalidDataException>(() => ReadXml(missingPadding));

        var missingHeader = StructuredXml(pack);
        missingHeader.Descendants("hkparam").Single(param => (string?)param.Attribute("name") == "endian").Remove();
        Assert.ThrowsExactly<FormatException>(() => ReadXml(missingHeader));
    }

    [TestMethod]
    [DataRow("0 0 0 0")]
    [DataRow("")]
    public void XmlReadersRejectPackedOrEmptySplineData(string input)
    {
        var pack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        var xml = StructuredXml(pack);
        xml.Descendants(Spline + "splineBlocks").Single().Parent!.Value = input;
        var error = Assert.ThrowsExactly<FormatException>(() => ReadXml(xml));
        StringAssert.Contains(error.Message, "splineBlocks");

        using var source = new MemoryStream(Encoding.UTF8.GetBytes(xml.ToString()));
        using var output = new MemoryStream();
        Assert.ThrowsExactly<FormatException>(() => Util.NormalizeXMLObjectIds(source, output));
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public void StructuredXmlRequiresOneDataParameterAndOneSplineBlocksElement()
    {
        var pack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        var xml = StructuredXml(pack);
        var blocks = xml.Descendants(Spline + "splineBlocks").Single();
        var data = blocks.Parent!;
        var duplicateBlocks = new XElement(blocks);
        data.Add(duplicateBlocks);
        Assert.ThrowsExactly<FormatException>(() => ReadXml(xml));
        duplicateBlocks.Remove();

        var duplicateData = new XElement(data);
        data.AddAfterSelf(duplicateData);
        Assert.ThrowsExactly<FormatException>(() => ReadXml(xml));
        duplicateData.Remove();

        data.Remove();
        Assert.ThrowsExactly<FormatException>(() => ReadXml(xml));
    }

    [TestMethod]
    public void ZeroBlockAnimationUsesAnExplicitStructuredPayload()
    {
        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(new SplineRecordLayout(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0,
            0, 0, 0, 0, 256, 0, 0, 0, 0, 0, 0, [], [], [], []), Array.Empty<byte>());
        var pack = PackFileFixture.Create(animation, HKXHeader.SkyrimSE());
        var xml = StructuredXml(pack);
        var blocks = xml.Descendants(Spline + "splineBlocks").Single();
        Assert.AreEqual("1", (string?)blocks.Attribute("version"));
        Assert.AreEqual("0", (string?)blocks.Attribute("byteCount"));
        Assert.IsFalse(blocks.HasElements);
        var reread = (hkaSplineCompressedAnimation)ReadXml(xml).Root;
        Assert.AreEqual(0, reread.m_numBlocks);
        Assert.IsTrue(reread.m_data.IsEmpty);
    }

    [TestMethod]
    public void UnsupportedRotationFailsXmlExportAndRoundTripsThroughBinary()
    {
        byte[] binary = PackFileFixture.WriteHKX(PackFileFixture.CreateMixedSpline(unsupportedRotation: true), HKXHeader.SkyrimSE());
        var pack = Util.ReadHKX(binary);
        using var xml = new MemoryStream();
        var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.WriteXML(pack, xml));
        StringAssert.Contains(error.Message, pack.GetObjectId(pack.Root));
        StringAssert.Contains(error.Message, "rotation");
        Assert.IsInstanceOfType<HKXUnsupportedFormatException>(error.InnerException);
        Assert.AreEqual(0L, xml.Length);

        using var replay = new MemoryStream();
        Util.WriteHKX(pack, replay);
        CollectionAssert.AreEqual(binary, replay.ToArray());
    }

    [TestMethod]
    public void ObjectIdNormalizationPreservesTheStructuredPayload()
    {
        var document = StructuredXml(PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE()));
        document.Root!.SetAttributeValue("toplevelobject", "#0001");
        document.Descendants("hkobject").Single().SetAttributeValue("name", "#0001");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(document.ToString()));
        using var output = new MemoryStream();
        Util.NormalizeXMLObjectIds(input, output);
        output.Position = 0;
        var normalized = XDocument.Load(output);

        StringAssert.StartsWith((string?)normalized.Root!.Attribute("toplevelobject"), "urn:uuid:");
        Assert.IsTrue(XNode.DeepEquals(document.Descendants(Spline + "splineBlocks").Single(),
            normalized.Descendants(Spline + "splineBlocks").Single()));
    }

    [TestMethod]
    public void StructuredXmlPreservesBothInfinityBitPatterns()
    {
        var structured = StructuredXml(PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE()));
        var axis = structured.Descendants(Spline + "translation").Single().Element(Spline + "axis")!;
        axis.SetAttributeValue("min", "-Infinity");
        axis.SetAttributeValue("max", "Infinity");

        var animation = (hkaSplineCompressedAnimation)ReadXml(structured).Root;

        CollectionAssert.AreEqual(new byte[] { 0, 0, 0x80, 0xFF, 0, 0, 0x80, 0x7F },
            animation.m_data.AsSpan(20, 8).ToArray());
    }

    [TestMethod]
    [DataRow("NaN", false)]
    [DataRow("-1.#IND00", false)]
    [DataRow("+Infinity", false)]
    [DataRow("-infinity", false)]
    [DataRow("1e100", false)]
    [DataRow("-1e100", false)]
    [DataRow("NaN:3F800000", true)]
    [DataRow("1x", true)]
    public void StructuredXmlReportsInvalidBinary32Values(string token, bool parserFailure)
    {
        var structured = StructuredXml(PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE()));
        var axis = structured.Descendants(Spline + "translation").Single().Element(Spline + "axis")!;
        axis.SetAttributeValue("min", token);

        var error = Assert.ThrowsExactly<FormatException>(() => ReadXml(structured));

        StringAssert.StartsWith(error.Message, "Block 0, track 0, translation axis at line ");
        StringAssert.EndsWith(error.Message, $". Invalid binary32 value '{token}'.");
        Assert.AreEqual(parserFailure ? typeof(FormatException) : null, error.InnerException?.GetType());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SerializerWritesStructuredDataAfterSuccessOrFailure(bool unsupportedRotation)
    {
        var firstPack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(unsupportedRotation), HKXHeader.SkyrimSE());
        var serializer = new XMLSerializer();
        using var firstOutput = new MemoryStream();
        if (unsupportedRotation)
        {
            Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => serializer.Serialize(firstPack, firstOutput));
            Assert.AreEqual(0L, firstOutput.Length);
        }
        else
        {
            serializer.Serialize(firstPack, firstOutput);
            firstOutput.Position = 0;
            Assert.HasCount(1, XDocument.Load(firstOutput).Descendants(Spline + "splineBlocks"));
        }

        var nextAnimation = PackFileFixture.CreateMixedSpline();
        var inline = new XElement("hkobject");
        serializer.WriteClass(inline, "animation", nextAnimation);
        var inlineBlocks = inline.Descendants(Spline + "splineBlocks").Single();

        var nextPack = PackFileFixture.Create(nextAnimation, HKXHeader.SkyrimSE());
        const string nextId = "urn:uuid:00000000-0000-0000-0000-000000000002";
        nextPack.SetObjectId(nextAnimation, nextId);
        using var nextOutput = new MemoryStream();
        serializer.Serialize(nextPack, nextOutput);
        nextOutput.Position = 0;
        var nextDocument = XDocument.Load(nextOutput);
        Assert.AreEqual(nextId, (string?)nextDocument.Root!.Attribute("toplevelobject"));
        Assert.IsTrue(XNode.DeepEquals(XElement.Parse(inlineBlocks.ToString()),
            nextDocument.Descendants(Spline + "splineBlocks").Single()));
    }

    [TestMethod]
    public void SerializerRejectsReentrancyDuringStructuredWrite()
    {
        var pack = PackFileFixture.Create(PackFileFixture.CreateMixedSpline(), HKXHeader.SkyrimSE());
        var serializer = new XMLSerializer();
        using var nested = new MemoryStream();
        int attempts = 0;
        using var structured = new FlushCallbackStream(() =>
        {
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => serializer.Serialize(pack, nested));
            Assert.AreEqual("An XML write is already in progress on this serializer.", error.Message);
            attempts++;
        });

        serializer.Serialize(pack, structured);

        Assert.IsGreaterThan(0, attempts);
        Assert.AreEqual(0L, nested.Length);
        structured.Position = 0;
        Assert.HasCount(1, XDocument.Load(structured).Descendants(Spline + "splineBlocks"));
    }

    private static PackFile ReadXml(XDocument document)
    {
        using var xml = new MemoryStream(Encoding.UTF8.GetBytes(document.ToString()));
        return Util.ReadXML(xml, HKXHeader.SkyrimSE());
    }

    private static XDocument StructuredXml(PackFile packFile)
    {
        using var xml = new MemoryStream();
        Util.WriteXML(packFile, xml);
        xml.Position = 0;
        return XDocument.Load(xml);
    }

    private sealed class FlushCallbackStream(Action onFlush) : MemoryStream
    {
        public override void Flush()
        {
            onFlush();
            base.Flush();
        }
    }
}
