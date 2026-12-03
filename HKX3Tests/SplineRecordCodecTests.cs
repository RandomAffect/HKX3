using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineRecordCodecTests
{
    [TestMethod]
    public void UnpackAndReplayPreserveMixedControlsAndAllOtherBytes()
    {
        var animation = CreateAnimation();
        var records = SplineTransformCodec.Unpack(animation);
        var block = records.Blocks.Single();
        var track = block.TransformTracks.Single();
        Assert.AreEqual((byte)0x5a, (byte)track.Encoding.TranslationFlags);
        Assert.AreEqual((byte)0x96, (byte)track.Encoding.RotationFlags);
        Assert.AreEqual((ScalarQuantization)3, track.Encoding.ScaleQuantization);
        Assert.AreEqual(SplineScalarFlags.BIT_SEVEN, track.Encoding.ScaleFlags);
        Assert.IsNull(track.Scale);
        var translation = track.Translation!;
        var x = (SplineQuantizedAxis)translation.X!;
        var y = (SplineConstantAxis)translation.Y!;
        var z = (SplineQuantizedAxis)translation.Z!;
        CollectionAssert.AreEqual(new ushort[] { 0, 127 }, x.Codes.ToArray());
        CollectionAssert.AreEqual(new ushort[] { 255, 128 }, z.Codes.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0, 0, 2, 2 }, translation.KnotVector!.Knots.ToArray());
        Assert.AreEqual(0x80000000u, y.ValueBits);
        CollectionAssert.AreEqual(new[] { 5, 15, 47 }, block.Padding.Select(padding => padding.Offset).ToArray());
        CollectionAssert.AreEqual(new byte[] { 3 }, block.FloatMasks.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0, 0, 128, 63, 0xa0, 0xa1, 0xa2 }, block.FloatTail!.Value.ToArray());
        CollectionAssert.AreEqual(new uint[] { 777 }, records.Layout.FloatOffsets.ToArray());

        var expected = animation.m_data.ToArray();
        SplineTransformCodec.ReplayInto(animation, records);
        CollectionAssert.AreEqual(expected, animation.m_data.ToArray());

        var edited = track with { Translation = translation with { X = x with { Codes = x.Codes.SetItem(1, 126) } } };
        SplineTransformCodec.ReplayInto(animation, WithTrack(records, edited));
        expected[38] = 126;
        CollectionAssert.AreEqual(expected, animation.m_data.ToArray());
        CollectionAssert.AreEqual(new ushort[] { 0, 127 }, x.Codes.ToArray());
    }

    [TestMethod]
    public void StructuredXmlPreservesCodesThatDecodeToTheSameBinary32Value()
    {
        var animation = CreateAnimation();
        var records = SplineTransformCodec.Unpack(animation);
        var track = records.Blocks[0].TransformTracks[0];
        var translation = track.Translation!;
        var x = new SplineQuantizedAxis(BitConverter.SingleToUInt32Bits(1),
            BitConverter.SingleToUInt32Bits(MathF.BitIncrement(1)), [0, 1]);
        SplineTransformCodec.ReplayInto(animation, WithTrack(records, track with { Translation = translation with { X = x } }));

        var samples = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(BitConverter.SingleToUInt32Bits(samples[0, 0, 0].Translation!.Value.X),
            BitConverter.SingleToUInt32Bits(samples[0, 0, 2].Translation!.Value.X));
        using var xml = new MemoryStream();
        var header = HKXHeader.SkyrimSE();
        Util.WriteXML(PackFileFixture.Create(animation, header), xml);
        xml.Position = 0;
        var replayed = (hkaSplineCompressedAnimation)Util.ReadXML(xml, header).Root;
        CollectionAssert.AreEqual(animation.m_data.ToArray(), replayed.m_data.ToArray());
    }

    [TestMethod]
    public void InvalidRecordEditsLeaveTheAnimationUntouched()
    {
        var animation = CreateAnimation();
        var expected = animation.m_data.ToArray();
        var records = SplineTransformCodec.Unpack(animation);
        var track = records.Blocks[0].TransformTracks[0];
        var translation = track.Translation!;
        var x = (SplineQuantizedAxis)translation.X!;
        var invalidCode = track with { Translation = translation with { X = x with { Codes = [0, 256] } } };
        var error = Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.ReplayInto(animation, WithTrack(records, invalidCode)));
        StringAssert.Contains(error.Message, "block 0, track 0, translation");

        var block = records.Blocks[0];
        var editedPadding = block.Padding.SetItem(0, block.Padding[0] with { Bytes = [0, 0, 0] });
        Assert.ThrowsExactly<InvalidDataException>(() =>
            SplineTransformCodec.ReplayInto(animation, records with { Blocks = [block with { Padding = editedPadding }] }));
        Assert.ThrowsExactly<InvalidDataException>(() =>
            SplineTransformCodec.PackRecords(records with { Blocks = [block with { Padding = block.Padding.RemoveAt(1) }] }));
        CollectionAssert.AreEqual(expected, animation.m_data.ToArray());
    }

    [TestMethod]
    public void ReplayAllowsAdjacentPaddingToBeCombined()
    {
        byte[] data = [0, 0, 0, 0, 14, 15, 16, 17, 28, 29];
        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(Layout(data.Length) with { FloatTrackCount = 0, FloatBlockOffsets = [] }, data);
        var records = SplineTransformCodec.Unpack(animation);
        var padding = new SplinePadding(4, [14, 15, 16, 17, 28, 29]);
        var combined = records with { Blocks = [records.Blocks[0] with { Padding = [padding] }] };

        CollectionAssert.AreEqual(data, SplineTransformCodec.PackRecords(combined));
        SplineTransformCodec.ReplayInto(animation, combined);
        CollectionAssert.AreEqual(data, animation.m_data.ToArray());
    }

    [TestMethod]
    [DataRow(0, 4)]
    [DataRow(1, 5)]
    [DataRow(2, 6)]
    [DataRow(5, 16)]
    public void ActiveQuaternionSelectorsKeepTheirStoredWidth(int selector, int stride)
    {
        byte[] data = new byte[(4 + stride + 3) & ~3];
        data[0] = (byte)(selector << 2);
        data[2] = 8;
        for (var index = 4; index < data.Length; index++)
            data[index] = (byte)index;
        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(Layout(data.Length) with { FloatTrackCount = 0, MaskAndQuantizationSize = 4, FloatBlockOffsets = [] }, data);

        var records = SplineTransformCodec.Unpack(animation);
        var block = records.Blocks[0];
        Assert.IsNull(block.FloatTail);
        var rotation = block.TransformTracks[0].Rotation!;
        CollectionAssert.AreEqual(data[4..(4 + stride)], rotation.Codes.ToArray());
        CollectionAssert.AreEqual(data, SplineTransformCodec.PackRecords(records));
    }

    [TestMethod]
    public void UnsupportedSelectorsAndMalformedKnotsFailWithChannelContext()
    {
        var animation = CreateAnimation();
        var layout = SplineTransformCodec.GetLayout(animation, animation.m_data.Length);
        var fixture = animation.m_data.ToArray();
        var data = fixture.ToArray();
        data[0] = (byte)((data[0] & 0xc3) | (3 << 2));
        animation.ApplySplinePayload(layout, data);
        var unsupported = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => SplineTransformCodec.Unpack(animation));
        StringAssert.Contains(unsupported.Message, "block 0, track 0, rotation");

        data = fixture.ToArray();
        data[10] = 2;
        animation.ApplySplinePayload(layout, data);
        var unsupportedDegree = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => SplineTransformCodec.Unpack(animation));
        StringAssert.Contains(unsupportedDegree.Message, "block 0, track 0, translation: unsupported spline degree 2");

        data = fixture.ToArray();
        data[14] = 1;
        animation.ApplySplinePayload(layout, data);
        var malformed = Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.Unpack(animation));
        StringAssert.Contains(malformed.Message, "block 0, track 0, translation");
    }

    private static SplineRecordSet WithTrack(SplineRecordSet records, SplineTransformTrackRecord track) =>
        records with { Blocks = [records.Blocks[0] with { TransformTracks = [track] }] };

    private static SplineRecordLayout Layout(int byteCount) => new(
        AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0, 1, 1, 3, 1, 3,
        0x3F000000, 0x3E800000, 0x3F000000, 0x40000000, 8, byteCount,
        [0], [60], [8], [777]);

    private static hkaSplineCompressedAnimation CreateAnimation()
    {
        byte[] data =
        [
            0xc8, 0x5a, 0x96, 0x80, 3, 0xa5, 0x5a, 0xff,
            1, 0, 1, 0, 0, 2, 2, 0x31,
            0, 0, 0, 0, 0, 0, 0x80, 0x3f,
            0, 0, 0, 0x80,
            0, 0, 0x80, 0xbf, 0, 0, 0x80, 0x3f,
            0, 255, 127, 128,
            1, 0, 1, 0, 0, 2, 2, 0x32,
            1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12,
            0, 0, 0x80, 0x3f, 0xa0, 0xa1, 0xa2
        ];
        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(Layout(data.Length), data);
        return animation;
    }
}
