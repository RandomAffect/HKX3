using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineCompressionMotionTests
{
    private const int FrameCount = 33;
    private const int BlockCapacity = 17;
    private const int BlockStride = BlockCapacity - 1;
    private const double TranslationLimit = 0.0015; // Clip length units, Euclidean distance.
    private const double ScaleLimit = 0.0015; // Scale units, Euclidean distance.
    private const double RotationLimit = 0.15; // Degrees, independent of quaternion sign.

    private readonly record struct Motion(Vector3 Translation, Vector3 Scale, Quaternion Rotation);
    private readonly record struct Errors(double Translation, double Scale, double RotationDegrees, double MinimumRawNorm);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [TestCategory("SplineVerification")]
    public void ReopenedSmoothMotionMeetsDecodedLimitsWithFewerControlsThanPackedLinear()
    {
        var frames = Enumerable.Range(0, FrameCount).Select(frame => ReferenceMotion(frame)).ToArray();
        var source = new hkaInterleavedUncompressedAnimation
        {
            m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
            m_duration = 1f,
            m_numberOfTransformTracks = 1,
            m_transforms = frames.Select(Interleave).ToArray(),
            m_annotationTracks =
            [
                new() { m_trackName = "analytic-motion", m_annotations = [new() { m_time = 0.5f, m_text = "seam" }] }
            ]
        };
        var compressed = SplineTransformCodec.Compress(source, maxFramesPerBlock: BlockCapacity);
        var container = new hkaAnimationContainer
        {
            m_animations = [compressed],
            m_bindings =
            [
                new() { m_animation = compressed, m_originalSkeletonName = "motion-acceptance", m_transformTrackToBoneIndices = [0] }
            ]
        };
        var root = new hkRootLevelContainer
        {
            m_namedVariants = [new() { m_name = "Motion Acceptance", m_className = nameof(hkaAnimationContainer), m_variant = container }]
        };
        byte[] file = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
        var reopened = (hkRootLevelContainer)Util.ReadHKX(file).Root;
        var restored = (hkaAnimationContainer)reopened.m_namedVariants[0].m_variant!;
        var animation = (hkaSplineCompressedAnimation)restored.m_animations.Single()!;
        Assert.AreSame(animation, restored.m_bindings.Single()!.m_animation);
        Assert.AreEqual("analytic-motion", animation.m_annotationTracks.Single().m_trackName);
        Assert.AreEqual("seam", animation.m_annotationTracks.Single().m_annotations.Single().m_text);
        CollectionAssert.AreEqual(compressed.m_data.ToArray(), animation.m_data.ToArray());

        var adaptive = SplineTransformCodec.Unpack(animation);
        Assert.AreEqual(2, adaptive.Layout.BlockCount);
        Assert.AreEqual(FrameCount, adaptive.Layout.FrameCount);
        Assert.AreEqual(BlockCapacity, adaptive.Layout.MaxFramesPerBlock);
        var linear = SplineTransformCodec.Unpack(PackPerFrameLinear(adaptive.Layout, frames));
        int adaptiveControls = CountControls(adaptive);
        int linearControls = CountControls(linear);
        Assert.AreEqual(2 * BlockCapacity * 3, linearControls);
        Assert.IsLessThan(linearControls, adaptiveControls);
        Assert.IsLessThan(linear.Layout.ByteCount, adaptive.Layout.ByteCount);

        MeasureAndCheck("Adaptive", adaptive, adaptiveControls);
        MeasureAndCheck("Per-frame linear", linear, linearControls);

        string? exportPath = Environment.GetEnvironmentVariable("HKX3_SPLINE_VERIFICATION_HKX");
        if (!string.IsNullOrEmpty(exportPath))
            ExportVerifiedPackfile(exportPath, file);
    }

    private void MeasureAndCheck(string name, SplineRecordSet records, int controls)
    {
        Errors errors = Measure(records);
        TestContext.WriteLine(FormattableString.Invariant(
            $"{name}: {controls} controls, {records.Layout.ByteCount} payload bytes; max translation {errors.Translation:G9} clip units, max scale {errors.Scale:G9} scale units, max rotation {errors.RotationDegrees:G9} degrees, min raw norm {errors.MinimumRawNorm:G9}."));
        Assert.IsLessThanOrEqualTo(TranslationLimit, errors.Translation, name);
        Assert.IsLessThanOrEqualTo(ScaleLimit, errors.Scale, name);
        Assert.IsLessThanOrEqualTo(RotationLimit, errors.RotationDegrees, name);
        Assert.IsGreaterThan(0.99, errors.MinimumRawNorm, name);
    }

    private static Errors Measure(SplineRecordSet records)
    {
        double translation = 0;
        double scale = 0;
        double rotation = 0;
        double minimumRawNorm = double.PositiveInfinity;
        for (int block = 0; block < records.Blocks.Length; block++)
        {
            var track = records.Blocks[block].TransformTracks.Single();
            int firstFrame = block * BlockStride;
            int frameCount = SplineTransformCodec.GetBlockFrameCount(records.Layout, block);
            for (int halfFrame = 0; halfFrame <= 2 * (frameCount - 1); halfFrame++)
            {
                double localFrame = halfFrame / 2d;
                var expected = ReferenceMotion(firstFrame + localFrame);
                var actualTranslation = SplineTransformCodec.EvaluateScalar(track.Translation!, track.Encoding.TranslationQuantization, 0, localFrame);
                var actualScale = SplineTransformCodec.EvaluateScalar(track.Scale!, track.Encoding.ScaleQuantization, 1, localFrame);
                var actualRotation = SplineTransformCodec.EvaluateRotation(track.Rotation!, track.Encoding.RotationQuantization, localFrame);
                translation = Math.Max(translation, Vector3.Distance(actualTranslation, expected.Translation));
                scale = Math.Max(scale, Vector3.Distance(actualScale, expected.Scale));
                rotation = Math.Max(rotation, AngularErrorDegrees(actualRotation, expected.Rotation));
            }

            var rotations = new Vector4[frameCount];
            for (int frame = 0; frame < frameCount; frame++)
            {
                var value = ReferenceMotion(firstFrame + frame).Rotation;
                rotations[frame] = new Vector4(value.X, value.Y, value.Z, value.W);
            }
            var raw = SplineTransformCodec.MeasureAdaptiveRotation(track.Rotation, rotations, $"Block {block}");
            minimumRawNorm = Math.Min(minimumRawNorm, raw.MinimumRawNorm);
        }
        return new Errors(translation, scale, rotation, minimumRawNorm);
    }

    private static double AngularErrorDegrees(Quaternion first, Quaternion second)
    {
        static double Dot(Quaternion a, Quaternion b) =>
            (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z + (double)a.W * b.W;
        double cosine = Math.Abs(Dot(first, second)) / Math.Sqrt(Dot(first, first) * Dot(second, second));
        return Math.Acos(Math.Clamp(cosine, 0d, 1d)) * (360d / Math.PI);
    }

    private static Motion ReferenceMotion(double frame)
    {
        double t = frame / (FrameCount - 1);
        double squared = t * t;
        double cubed = squared * t;
        double halfAngle = (2.9 + 0.5 * t) / 2;
        return new Motion(
            new Vector3((float)(0.1 + 0.0625 * t + 0.125 * squared), (float)(-0.125 + 0.0625 * cubed), (float)(0.25 - 0.125 * t)),
            new Vector3((float)(1 + 0.125 * t + 0.03125 * squared), (float)(0.875 + 0.125 * squared), (float)(1.125 + 0.0625 * cubed)),
            new Quaternion(0, (float)Math.Sin(halfAngle), 0, (float)Math.Cos(halfAngle)));
    }

    private static Matrix4x4 Interleave(Motion value) => new(
        value.Translation.X, value.Translation.Y, value.Translation.Z, 0,
        value.Rotation.X, value.Rotation.Y, value.Rotation.Z, value.Rotation.W,
        value.Scale.X, value.Scale.Y, value.Scale.Z, 0,
        0, 0, 0, 0);

    private static int CountControls(SplineRecordSet records) => records.Blocks.Sum(block =>
    {
        var track = block.TransformTracks.Single();
        return Count(track.Translation!.KnotVector!) + Count(track.Rotation!.KnotVector!) + Count(track.Scale!.KnotVector!);

        static int Count(SplineKnotVector knots) => knots.Knots.Length - knots.Degree - 1;
    });

    private static hkaSplineCompressedAnimation PackPerFrameLinear(SplineRecordLayout layout, Motion[] source)
    {
        const SplineScalarFlags axes = SplineScalarFlags.SPLINE_X | SplineScalarFlags.SPLINE_Y | SplineScalarFlags.SPLINE_Z;
        var encoding = new SplineTrackEncoding(ScalarQuantization.BITS16, RotationQuantization.THREECOMP48,
            ScalarQuantization.BITS16, axes, SplineRotationFlags.SPLINE_Y | SplineRotationFlags.SPLINE_W, axes);
        var starts = ImmutableArray.CreateBuilder<uint>(layout.BlockCount);
        var floatStarts = ImmutableArray.CreateBuilder<uint>(layout.BlockCount);
        var bytes = new List<byte>();
        for (int block = 0; block < layout.BlockCount; block++)
        {
            int first = block * BlockStride;
            var controls = source.AsSpan(first, BlockCapacity).ToArray();
            var knots = new SplineKnotVector(1, [0, .. Enumerable.Range(0, controls.Length).Select(i => (byte)i), (byte)(controls.Length - 1)]);
            var track = new SplineTransformTrackRecord(encoding,
                QuantizeAxes(controls.Select(c => c.Translation).ToArray(), knots),
                new SplineRotationRecord(knots, QuantizeYAxisRotations(controls)),
                QuantizeAxes(controls.Select(c => c.Scale).ToArray(), knots));
            var prefix = SplineTransformCodec.PackTransformPrefix(layout, block, new SplineBlockRecord([track], [], [], null), []);
            starts.Add((uint)bytes.Count);
            floatStarts.Add((uint)prefix.Length);
            bytes.AddRange(prefix);
            bytes.AddRange(new byte[(-bytes.Count) & 15]);
        }

        var animation = new hkaSplineCompressedAnimation();
        animation.ApplySplinePayload(layout with
        {
            ByteCount = bytes.Count, BlockOffsets = starts.MoveToImmutable(), FloatBlockOffsets = floatStarts.MoveToImmutable()
        }, bytes.ToArray());
        return animation;
    }

    private static SplineScalarChannelRecord QuantizeAxes(Vector3[] points, SplineKnotVector knots)
    {
        SplineQuantizedAxis Axis(int index)
        {
            float low = points.Min(point => point[index]);
            float high = points.Max(point => point[index]);
            return new SplineQuantizedAxis(BitConverter.SingleToUInt32Bits(low), BitConverter.SingleToUInt32Bits(high),
                [.. points.Select(point => (ushort)(((double)point[index] - low) / ((double)high - low) * ushort.MaxValue))]);
        }
        return new SplineScalarChannelRecord(Axis(0), Axis(1), Axis(2), knots);
    }

    private static ImmutableArray<byte> QuantizeYAxisRotations(Motion[] controls)
    {
        var codes = new byte[controls.Length * 6];
        for (int control = 0; control < controls.Length; control++)
        {
            // Y is positive and dominant throughout this fixture. Only W needs a nonzero retained code.
            var packed = codes.AsSpan(control * 6, 6);
            BinaryPrimitives.WriteUInt16LittleEndian(packed, 0xbfff);
            BinaryPrimitives.WriteUInt16LittleEndian(packed[2..], 0x3fff);
            int w = (int)(controls[control].Rotation.W * (16383 * Math.Sqrt(2)));
            BinaryPrimitives.WriteUInt16LittleEndian(packed[4..], (ushort)(16383 + w));
        }
        return [.. codes];
    }

    private static void ExportVerifiedPackfile(string path, byte[] file)
    {
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        var stream = new FileStream(temporary, FileMode.CreateNew);
        try
        {
            using (stream)
                stream.Write(file);
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
