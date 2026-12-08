using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SparseTransformClipXmlTests
{
    private const string ValidAttributes = "xmlns='urn:hkx3:spline' version='1' trackCount='2' frameCount='6' " +
        "blockCount='2' maxFramesPerBlock='5' frameDuration='0.25' duration='1.49'";

    [TestMethod]
    public void RoundTripPreservesSparseValuesAndBothSidesOfASharedFrame()
    {
        var clip = new SparseTransformClip(3, 6, 2, 5, 0.25f, 1.49f);
        // The optimized Vector3 constructor can quiet a signaling NaN when folding literal arguments.
        ReadOnlySpan<uint> translationBits = [0x80000000, 0xFFA003A1, 0x7F800000];
        var translation = MemoryMarshal.Read<Vector3>(MemoryMarshal.AsBytes(translationBits));
        var rotation = new Quaternion(float.NegativeInfinity, 0.125f, -0.5f, -2f);
        clip[1, 1, 0] = new TransformSample(Rotation: rotation);
        clip[0, 1, 4] = new TransformSample(Translation: translation, Rotation: Quaternion.Identity);
        clip[0, 1, 1] = new TransformSample(Scale: Vector3.One);
        clip[0, 0, 3] = new TransformSample(Translation: Vector3.Zero);
        clip[1, 2, 1] = new TransformSample(Translation: Vector3.One);
        clip[1, 2, 1] = default;

        using var xml = new MemoryStream();
        SparseTransformClipXml.Write(clip, xml);
        xml.Position = 0;
        var root = XDocument.Load(xml).Root!;
        XNamespace ns = "urn:hkx3:spline";
        Assert.AreEqual(ns + "sampledTransformClip", root.Name);
        var keys = from block in root.Elements(ns + "block")
                   from track in block.Elements(ns + "track")
                   from sample in track.Elements(ns + "sample")
                   select $"{(int)block.Attribute("index")!}/{(int)track.Attribute("index")!}/{(int)sample.Attribute("frame")!}";
        CollectionAssert.AreEqual(new[] { "0/0/3", "0/1/1", "0/1/4", "1/1/0" }, keys.ToArray());
        var encodedTranslation = root.Descendants(ns + "sample").Single(node => (int)node.Attribute("frame")! == 4);
        Assert.AreEqual("(-0 NaN:FFA003A1 Infinity)", (string?)encodedTranslation.Attribute("translation"));

        xml.Position = 0;
        var copy = SparseTransformClipXml.Read(xml);
        Assert.IsTrue(xml.CanRead);
        Assert.AreEqual(3, copy.TrackCount);
        Assert.AreEqual(6, copy.FrameCount);
        Assert.AreEqual(2, copy.BlockCount);
        Assert.AreEqual(5, copy.MaxFramesPerBlock);
        Assert.AreEqual(0.25f, copy.FrameDuration);
        Assert.AreEqual(1.49f, copy.Duration);
        Assert.AreEqual(1.25f, copy.GetFrameTimestamp(5));
        Assert.AreEqual(1f, copy.GetFrameTimestamp(0, 4));
        Assert.AreEqual(1f, copy.GetFrameTimestamp(1, 0));
        Assert.AreEqual(2, copy.GetBlockFrameCount(1));
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = copy[1, 1, 2]);
        Assert.AreEqual(Vector3.Zero, copy[0, 0, 3].Translation);
        Assert.AreEqual(new TransformSample(Scale: Vector3.One), copy[0, 1, 1]);
        var sharedTranslation = copy[0, 1, 4].Translation!.Value;
        Assert.AreEqual(0x80000000u, BitConverter.SingleToUInt32Bits(sharedTranslation.X));
        Assert.AreEqual(0xFFA003A1u, BitConverter.SingleToUInt32Bits(sharedTranslation.Y));
        Assert.AreEqual(0x7F800000u, BitConverter.SingleToUInt32Bits(sharedTranslation.Z));
        Assert.AreEqual(Quaternion.Identity, copy[0, 1, 4].Rotation);
        Assert.IsNull(copy[0, 1, 4].Scale);
        Assert.AreEqual(new TransformSample(Rotation: rotation), copy[1, 1, 0]);
        Assert.AreEqual(default(TransformSample), copy[0, 1, 2]);
        Assert.AreEqual(default(TransformSample), copy[1, 2, 1]);
    }

    [TestMethod]
    public void EmptyGridRetainsMetadataWithoutWritingEntries()
    {
        var clip = new SparseTransformClip(int.MaxValue, 0, 0, 256,
            BitConverter.UInt32BitsToSingle(0x80000000), 0f);
        using var xml = new MemoryStream();
        SparseTransformClipXml.Write(clip, xml);
        xml.Position = 0;
        Assert.IsFalse(XDocument.Load(xml).Root!.HasElements);

        xml.Position = 0;
        var copy = SparseTransformClipXml.Read(xml);
        Assert.AreEqual(int.MaxValue, copy.TrackCount);
        Assert.AreEqual(0, copy.FrameCount);
        Assert.AreEqual(0, copy.BlockCount);
        Assert.AreEqual(256, copy.MaxFramesPerBlock);
        Assert.AreEqual(0x80000000u, BitConverter.SingleToUInt32Bits(copy.FrameDuration));
    }

    [TestMethod]
    [DataRow("<block index='0'/><block index='0'/>")]
    [DataRow("<block index='2'/>")]
    [DataRow("<block index='0'><track index='0'/><track index='0'/></block>")]
    [DataRow("<block index='0'><track index='2'/></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='0' scale='(1 1 1)'/><sample frame='0' translation='(0 0 0)'/></track></block>")]
    [DataRow("<block index='1'><track index='0'><sample frame='2' scale='(1 1 1)'/></track></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='1'/></track></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='1' rotation='(0 0 1)'/></track></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='1' rotation='(0 0 NaN:3F800000 1)'/></track></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='1' scale='(1 1 1)' extra='true'/></track></block>")]
    [DataRow("<block index='0'><track index='0'><sample frame='1' scale='(1 1 1)'><other/></sample></track></block>")]
    [DataRow("<unexpected />")]
    [DataRow("unexpected")]
    public void ReadRejectsInvalidEntries(string contents)
    {
        using var xml = OpenXml(ValidAttributes, contents);
        Assert.ThrowsExactly<FormatException>(() => SparseTransformClipXml.Read(xml));
    }

    [TestMethod]
    [DataRow("version='1'", "version='2'")]
    [DataRow("blockCount='2'", "blockCount='1'")]
    [DataRow("maxFramesPerBlock='5'", "maxFramesPerBlock='1'")]
    [DataRow("frameDuration='0.25'", "frameDuration='0'")]
    [DataRow("duration='1.49'", "duration='Infinity'")]
    [DataRow("duration='1.49'", "other='1.49'")]
    [DataRow("trackCount='2'", "trackCount='-1'")]
    public void ReadRejectsInvalidMetadata(string field, string replacement)
    {
        using var xml = OpenXml(ValidAttributes.Replace(field, replacement, StringComparison.Ordinal), "");
        Assert.ThrowsExactly<FormatException>(() => SparseTransformClipXml.Read(xml));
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
    public void ReadReportsInvalidBinary32Tokens(string token, bool parserFailure)
    {
        using var xml = OpenXml(ValidAttributes,
            $"<block index='0'><track index='0'><sample frame='0' translation='({token} 0 0)'/></track></block>");

        var error = Assert.ThrowsExactly<FormatException>(() => SparseTransformClipXml.Read(xml));

        string sampledDiagnostic = $"Invalid sampled transform binary32 token '{token}'.";
        if (parserFailure)
        {
            Assert.AreNotEqual(sampledDiagnostic, error.Message);
            StringAssert.Contains(error.Message, token);
        }
        else
        {
            Assert.AreEqual(sampledDiagnostic, error.Message);
        }
        Assert.IsNull(error.InnerException);
    }

    private static MemoryStream OpenXml(string attributes, string contents) =>
        new(Encoding.UTF8.GetBytes($"<sampledTransformClip {attributes}>{contents}</sampledTransformClip>"));
}
