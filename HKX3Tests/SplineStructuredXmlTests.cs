using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineStructuredXmlTests
{
    private static readonly XNamespace Spline = "urn:hkx3:spline";

    // Two masks, a float mask, two splines, a constant scalar, and a float tail.
    private const string PackedXml = """
        <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:00000000-0000-0000-0000-000000000001">
          <hksection name="__data__">
            <hkobject name="urn:uuid:00000000-0000-0000-0000-000000000001" class="hkaSplineCompressedAnimation" signature="0x792ee0bb">
              <hkparam name="type">HK_SPLINE_COMPRESSED_ANIMATION</hkparam>
              <hkparam name="duration">0.25</hkparam>
              <hkparam name="numberOfTransformTracks">2</hkparam>
              <hkparam name="numberOfFloatTracks">1</hkparam>
              <hkparam name="numFrames">2</hkparam>
              <hkparam name="numBlocks">1</hkparam>
              <hkparam name="maxFramesPerBlock">3</hkparam>
              <hkparam name="maskAndQuantizationSize">12</hkparam>
              <hkparam name="blockDuration">0.5</hkparam>
              <hkparam name="blockInverseDuration">2</hkparam>
              <hkparam name="frameDuration">0.25</hkparam>
              <hkparam name="blockOffsets">0</hkparam>
              <hkparam name="floatBlockOffsets">56</hkparam>
              <hkparam name="transformOffsets">12 56</hkparam>
              <hkparam name="floatOffsets">56</hkparam>
              <hkparam name="data">
                5 152 150 4 235 0 0 0 0 165 182 199
                1 0 1 0 0 1 1 222 0 0 0 128 0 0 128 63 0 0 255 255
                1 0 1 0 0 1 1 1 2 3 4 5 6 7 8 9 10 241 242 243
                69 35 161 127
                0 0 128 63 244 245 246 247
              </hkparam>
              <hkparam name="endian">0</hkparam>
            </hkobject>
          </hksection>
        </hkx3packfile>
        """;

    [TestMethod]
    public void StructuredXmlPreservesBinaryAndSidecarAndExportsCanonicalRecords()
    {
        var pack = ReadXml(XDocument.Parse(PackedXml));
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
        var pack = ReadXml(XDocument.Parse(PackedXml));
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
    [DataRow(false)]
    [DataRow(true)]
    public void SerializerUsesPackedDataAfterStructuredWriteEnds(bool unsupportedRotation)
    {
        var input = XDocument.Parse(PackedXml);
        var data = input.Descendants("hkparam").Single(param => (string?)param.Attribute("name") == "data");
        if (unsupportedRotation)
            data.Value = data.Value.Replace("5 152 150 4", "13 152 150 4", StringComparison.Ordinal);
        string expected = string.Join(" ", data.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var pack = ReadXml(input);
        var serializer = new XMLSerializer();
        using var structured = new MemoryStream();
        if (unsupportedRotation)
        {
            Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => serializer.Serialize(pack, structured, SplineXmlFormat.Structured));
        }
        else
        {
            serializer.Serialize(pack, structured, SplineXmlFormat.Structured);
            structured.Position = 0;
            Assert.HasCount(1, XDocument.Load(structured).Descendants(Spline + "splineBlocks"));
        }

        var inline = new XElement("hkobject");
        serializer.WriteClass(inline, "animation", (hkaSplineCompressedAnimation)pack.Root);
        var inlineData = inline.Descendants("hkparam").Single(param => (string?)param.Attribute("name") == "data");
        Assert.IsFalse(inlineData.HasElements);
        Assert.AreEqual(expected, inlineData.Value);

        using var packed = new MemoryStream();
        serializer.Serialize(pack, packed);
        packed.Position = 0;
        var packedData = XDocument.Load(packed).Descendants("hkparam")
            .Single(param => (string?)param.Attribute("name") == "data");
        Assert.IsFalse(packedData.HasElements);
        Assert.AreEqual(expected, packedData.Value);
    }

    [TestMethod]
    public void SerializerRejectsReentrancyDuringStructuredWrite()
    {
        var pack = ReadXml(XDocument.Parse(PackedXml));
        var serializer = new XMLSerializer();
        using var nested = new MemoryStream();
        int attempts = 0;
        using var structured = new FlushCallbackStream(() =>
        {
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => serializer.Serialize(pack, nested));
            Assert.AreEqual("An XML write is already in progress on this serializer.", error.Message);
            attempts++;
        });

        serializer.Serialize(pack, structured, SplineXmlFormat.Structured);

        Assert.IsGreaterThan(0, attempts);
        Assert.AreEqual(0, nested.Length);
        structured.Position = 0;
        Assert.HasCount(1, XDocument.Load(structured).Descendants(Spline + "splineBlocks"));
    }

    [TestMethod]
    public void ObjectIdNormalizationPreservesTheStructuredPayload()
    {
        var document = StructuredXml(ReadXml(XDocument.Parse(PackedXml)));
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
        var structured = StructuredXml(ReadXml(XDocument.Parse(PackedXml)));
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
        var structured = StructuredXml(ReadXml(XDocument.Parse(PackedXml)));
        var axis = structured.Descendants(Spline + "translation").Single().Element(Spline + "axis")!;
        axis.SetAttributeValue("min", token);

        var error = Assert.ThrowsExactly<FormatException>(() => ReadXml(structured));

        StringAssert.StartsWith(error.Message, "Block 0, track 0, translation axis at line ");
        StringAssert.EndsWith(error.Message, $". Invalid binary32 value '{token}'.");
        Assert.AreEqual(parserFailure ? typeof(FormatException) : null, error.InnerException?.GetType());
    }

    private static PackFile ReadXml(XDocument document)
    {
        using var xml = new MemoryStream(Encoding.UTF8.GetBytes(document.ToString()));
        return Util.ReadXML(xml, HKXHeader.SkyrimSE());
    }

    private static XDocument StructuredXml(PackFile packFile)
    {
        using var xml = new MemoryStream();
        Util.WriteXML(packFile, xml, SplineXmlFormat.Structured);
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
