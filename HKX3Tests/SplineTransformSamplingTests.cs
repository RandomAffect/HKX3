using System.Buffers.Binary;
using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineTransformSamplingTests
{
    [TestMethod]
    public void EvaluatesFractionalFramesAndBothLimitsOfRepeatedKnots()
    {
        Vector3 Evaluate(byte degree, byte[] knots, ushort[] codes, double frame) => SplineTransformCodec.EvaluateScalar(
            new SplineScalarChannelRecord(new SplineQuantizedAxis(0, 0x3F800000, [.. codes]), null, null,
                new SplineKnotVector(degree, [.. knots])), ScalarQuantization.BITS16, 0f, frame);

        Assert.AreEqual(0.25f, Evaluate(1, [0, 0, 1, 1], [0, 65535], 0.25).X);
        Assert.AreEqual(5f / 32, Evaluate(3, [0, 0, 0, 0, 1, 1, 1, 1], [0, 0, 65535, 65535], 0.25).X);
        byte[] repeated = [0, 0, 1, 1, 2, 2, 3];
        ushort[] controls = [0, 0, 65535, 65535, 0];
        Assert.AreEqual(0f, Evaluate(1, repeated, controls, 0.999).X);
        Assert.AreEqual(1f, Evaluate(1, repeated, controls, 1).X);
        Assert.AreEqual(1f, Evaluate(1, repeated, controls, 2).X);
    }

    [TestMethod]
    public void EvaluatesAllSupportedRotationSelectorsAndAlignsAntipodalControls()
    {
        Quaternion Evaluate(RotationQuantization selector, string code) => SplineTransformCodec.EvaluateRotation(
            new SplineRotationRecord(null, [.. Convert.FromHexString(code)]), selector, 0);

        Assert.AreEqual(new Quaternion(0, 0, -1, 0), Evaluate(RotationQuantization.POLAR32, "0000FC4F"));
        Assert.AreEqual(Quaternion.Identity, Evaluate(RotationQuantization.THREECOMP40, "0118800138"));
        Assert.AreEqual(-Quaternion.Identity, Evaluate(RotationQuantization.THREECOMP48, "FFBFFFBFFFBF"));
        Assert.AreEqual(Quaternion.Identity, Evaluate(RotationQuantization.UNCOMPRESSED, "00000000000000000000000000000040"));
        var antipodal = new SplineRotationRecord(new SplineKnotVector(1, [0, 0, 1, 1]),
            [.. Convert.FromHexString("00000000000000000000000000000040000000000000000000000000000040C0")]);
        Assert.AreEqual(Quaternion.Identity, SplineTransformCodec.EvaluateRotation(antipodal, RotationQuantization.UNCOMPRESSED, 0.5));
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(256)]
    public void FitsSparseEditsAndRelocatesFloatDataAndSeekEntries(int capacity)
    {
        var animation = CreateAnimation(capacity);
        int end = capacity - 1;
        var before = animation.m_data;
        var samples = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(capacity + 1, samples.FrameCount);
        Assert.AreEqual(end * samples.FrameDuration, samples.GetFrameTimestamp(1, 0));
        Assert.AreEqual(new Vector3(1, 0, 0), samples[0, 0, end].Translation);
        Assert.AreEqual(new Vector3(7, 0, 0), samples[1, 0, 0].Translation);
        Assert.AreEqual(default, samples[0, 0, 2]);
        Assert.IsNull(samples[0, 0, 1].Rotation);

        SplineTransformCodec.EncodeInto(animation, samples);
        Assert.AreEqual(before, animation.m_data);

        var middleRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f);
        var lastRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.8f);
        samples[0, 0, 0] = samples[0, 0, 0] with { Scale = new Vector3(1, 2, 1) };
        samples[0, 0, 1] = new TransformSample(new Vector3(5, 0, 0), -middleRotation * 2f, new Vector3(1.5f, 2, 1));
        samples[0, 0, end] = samples[0, 0, end] with { Rotation = lastRotation, Scale = new Vector3(2, 2, 1) };
        SplineTransformCodec.EncodeInto(animation, samples);

        CollectionAssert.AreEqual(new uint[] { 0, 112 }, animation.m_blockOffsets.ToArray());
        CollectionAssert.AreEqual(new uint[] { 88, 16 }, animation.m_floatBlockOffsets.ToArray());
        CollectionAssert.AreEqual(new uint[] { 12, 88, 12, 16 }, animation.m_transformOffsets.ToArray());
        CollectionAssert.AreEqual(new uint[] { 88, 92, 16, 20 }, animation.m_floatOffsets.ToArray());
        CollectionAssert.AreEqual(before.AsSpan(40, 24).ToArray(), animation.m_data.AsSpan(88, 24).ToArray());
        CollectionAssert.AreEqual(before.AsSpan()[64..].ToArray(), animation.m_data.AsSpan()[112..].ToArray());
        CollectionAssert.AreEqual(before.AsSpan(8, 2).ToArray(), animation.m_data.AsSpan(8, 2).ToArray());

        var records = SplineTransformCodec.Unpack(animation);
        var track = records.Blocks[0].TransformTracks[0];
        Assert.AreEqual(2.5f, SplineTransformCodec.EvaluateScalar(track.Translation!, ScalarQuantization.BITS16, 0, 0.5).X, 0.00004f);
        var scale = SplineTransformCodec.EvaluateScalar(track.Scale!, ScalarQuantization.BITS16, 1, 0.5);
        Assert.AreEqual(1.25f, scale.X, 0.00001f);
        Assert.AreEqual(2f, scale.Y);
        Assert.AreEqual(1f, scale.Z);
        AssertRotationNear(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.15f),
            SplineTransformCodec.EvaluateRotation(track.Rotation!, RotationQuantization.THREECOMP40, 0.5));

        var decoded = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(1f, decoded[0, 0, end].Translation!.Value.X, 0.00004f);
        Assert.AreEqual(5f, decoded[0, 0, 1].Translation!.Value.X);
        AssertRotationNear(middleRotation, decoded[0, 0, 1].Rotation!.Value);
        AssertRotationNear(lastRotation, decoded[0, 0, end].Rotation!.Value);
        Assert.AreEqual(new Vector3(7, 0, 0), decoded[1, 0, 0].Translation);
        Assert.AreEqual(default, decoded[0, 0, 2]);
    }

    [TestMethod]
    public void InvalidEditsAndUnsupportedSeekTablesLeaveTheTargetUntouched()
    {
        var animation = CreateAnimation(4);
        var before = animation.m_data;
        var samples = SplineTransformCodec.Decode(animation);
        samples[0, 0, 3] = default;
        Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.EncodeInto(animation, samples));
        Assert.AreEqual(before, animation.m_data);

        var layout = SplineTransformCodec.Unpack(animation).Layout;
        var malformed = layout.TransformOffsets.Add(0);
        animation.ApplySplinePayload(layout with { TransformOffsets = malformed }, before);
        samples = SplineTransformCodec.Decode(animation);
        samples[1, 0, 0] = samples[1, 0, 0] with { Scale = Vector3.One };
        Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.EncodeInto(animation, samples));
        Assert.AreEqual(before, animation.m_data);
        Assert.AreEqual(malformed, animation.m_transformOffsets);
    }

    [TestMethod]
    public void RepackChecksPreservedPackfileLayoutBeforeUpdatingTheAnimation()
    {
        var binary = PackFileFixture.WriteHKX(CreateAnimation(4), HKXHeader.SkyrimSE());
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(0x40 + 2 * 0x30 + 0x14));
        int padding = dataStart + 84;
        binary[padding] = 0xB3;
        var pack = Util.ReadHKX(binary);
        var animation = (hkaSplineCompressedAnimation)pack.Root;
        var originalData = animation.m_data;
        var samples = SplineTransformCodec.Decode(animation);

        samples[1, 0, 0] = new TransformSample(new Vector3(8, 0, 0));
        SplineTransformCodec.EncodeInto(animation, samples);
        var fixedSize = animation.m_data;
        CollectionAssert.AreEqual(originalData.AsSpan()[80..].ToArray(), fixedSize.AsSpan()[80..].ToArray());

        samples = SplineTransformCodec.Decode(animation);
        samples[1, 0, 0] = samples[1, 0, 0] with { Rotation = Quaternion.Identity };
        samples[1, 0, 1] = new TransformSample(Rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f));
        Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.EncodeInto(animation, samples));
        Assert.AreEqual(fixedSize, animation.m_data);

        using var output = new MemoryStream();
        Util.WriteHKX(pack, output);
        Assert.AreEqual((byte)0xB3, output.ToArray()[padding]);
    }

    private static void AssertRotationNear(Quaternion expected, Quaternion actual)
    {
        static double SquaredLength(Quaternion q) =>
            (double)q.X * q.X + (double)q.Y * q.Y + (double)q.Z * q.Z + (double)q.W * q.W;
        double dot = (double)expected.X * actual.X + (double)expected.Y * actual.Y
            + (double)expected.Z * actual.Z + (double)expected.W * actual.W;
        double angle = 2 * Math.Acos(Math.Min(1, Math.Abs(dot) / Math.Sqrt(SquaredLength(expected) * SquaredLength(actual))));
        Assert.IsLessThan(0.001, angle);
    }

    private static hkaSplineCompressedAnimation CreateAnimation(int capacity)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        byte end = (byte)(capacity - 1);
        writer.Write(new byte[] { 4, 16, 8, 0, 0, 0, 0, 0, 3, 16, 170, 187 });
        writer.Write(new byte[] { 2, 0, 1, 0, 0, 1, end, end });
        writer.Write(0f);
        writer.Write(1f);
        writer.Write(new byte[] { 0, 128, 255, 204 });
        writer.Write(Convert.FromHexString("0118800138112233"));
        WriteFloats(end);
        writer.Write(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 3, 16, 170, 187 });
        writer.Write(7f);
        WriteFloats(1);
        writer.Write(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        Assert.AreEqual(112L, data.Length);

        var animation = new hkaSplineCompressedAnimation();
        var layout = new SplineRecordLayout(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0,
            2, 2, capacity + 1, 2, capacity, BitConverter.SingleToUInt32Bits(capacity * 0.125f + 0.01f),
            BitConverter.SingleToUInt32Bits(0.125f), BitConverter.SingleToUInt32Bits(end * 0.125f),
            BitConverter.SingleToUInt32Bits(1f / (end * 0.125f)), 12, (int)data.Length,
            [0, 64], [40, 16], [12, 40, 12, 16], [40, 44, 16, 20]);
        animation.ApplySplinePayload(layout, data.ToArray());
        return animation;

        void WriteFloats(byte last)
        {
            writer.Write(0.625f);
            writer.Write(new byte[] { 1, 0, 1, 0, 0, last, last, 199 });
            writer.Write(0f);
            writer.Write(100f);
            writer.Write(new byte[] { 0, 255, 211, 212 });
        }
    }
}
