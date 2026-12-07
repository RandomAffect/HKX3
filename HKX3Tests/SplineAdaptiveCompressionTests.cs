using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineAdaptiveCompressionTests
{
    [TestMethod]
    [TestCategory("SplineReference")]
    [DataRow("HKX3_SPLINE_REFERENCE")]
    [DataRow("HKX3_SPLINE_PARITY_REFERENCE")]
    public void MatchesPinnedRustCompressionHeadersAndPayloads(string pathVariable)
    {
        string? path = Environment.GetEnvironmentVariable(pathVariable);
        if (string.IsNullOrEmpty(path))
            Assert.Inconclusive($"Set {pathVariable} to the corresponding pinned Rust capture.");

        using var stream = File.OpenRead(path);
        using var snapshot = JsonDocument.Parse(stream);
        var reference = snapshot.RootElement.GetProperty("reference");
        Assert.AreEqual(1, reference.GetProperty("schema_version").GetInt32());
        var cases = reference.GetProperty("cases");
        Assert.IsGreaterThan(0, cases.GetArrayLength());

        foreach (var fixture in cases.EnumerateArray())
        {
            string? name = fixture.GetProperty("name").GetString();
            var input = fixture.GetProperty("input");
            var inputHeader = input.GetProperty("header");
            int tracks = inputHeader.GetProperty("transform_track_count").GetInt32();
            var frames = input.GetProperty("frames");
            var source = Interleaved(tracks, ReadFloat(inputHeader.GetProperty("duration_bits")),
                frames.EnumerateArray()
                    .SelectMany(frame => frame.GetProperty("transforms").EnumerateArray())
                    .Select(ReadTransform).ToArray());
            source.m_numberOfFloatTracks = inputHeader.GetProperty("float_track_count").GetInt32();
            source.m_floats = frames.EnumerateArray().SelectMany(frame => frame.GetProperty("float_bits").EnumerateArray())
                .Select(ReadFloat).ToArray();

            var options = input.GetProperty("options");
            var floatTrack = options.GetProperty("float_tracks");
            var (actual, payload) = SplineTransformCodec.CompressPayload(source, new SplineCompressionOptions
            {
                Flavor = Enum.Parse<SplineCompressionFlavor>(options.GetProperty("flavor").GetString()!),
                MaxFramesPerBlock = options.GetProperty("max_frames_per_block").GetInt32(),
                EldenRingGuard = options.GetProperty("guard").GetBoolean(),
                TransformTracks = options.GetProperty("transform_tracks").EnumerateArray().Select(ReadTrackOptions).ToArray(),
                FloatTrack = floatTrack.GetArrayLength() == 0 ? new() : new()
                {
                    Degree = floatTrack[0].GetProperty("float_degree").GetInt32(),
                    Tolerance = ReadFloat(floatTrack[0].GetProperty("float_tolerance_bits"))
                }
            });

            var output = fixture.GetProperty("output");
            var header = output.GetProperty("header");
            Assert.AreEqual(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, actual.Format, name);
            Assert.AreEqual(header.GetProperty("num_frames").GetInt32(), actual.FrameCount, name);
            Assert.AreEqual(header.GetProperty("num_blocks").GetInt32(), actual.BlockCount, name);
            Assert.AreEqual(header.GetProperty("max_frames_per_block").GetInt32(), actual.MaxFramesPerBlock, name);
            Assert.AreEqual(header.GetProperty("transform_track_count").GetInt32(), actual.TransformTrackCount, name);
            Assert.AreEqual(header.GetProperty("float_track_count").GetInt32(), actual.FloatTrackCount, name);
            Assert.AreEqual(header.GetProperty("mask_and_quantization_size").GetInt32(), actual.MaskAndQuantizationSize, name);
            Assert.AreEqual(header.GetProperty("endian").GetInt32(), actual.Endian, name);
            Assert.AreEqual(ReadBits(header.GetProperty("duration_bits")), actual.DurationBits, name);
            Assert.AreEqual(ReadBits(header.GetProperty("frame_duration_bits")), actual.FrameDurationBits, name);
            Assert.AreEqual(ReadBits(header.GetProperty("block_duration_bits")), actual.BlockDurationBits, name);
            Assert.AreEqual(ReadBits(header.GetProperty("block_inverse_duration_bits")), actual.BlockInverseDurationBits, name);
            CollectionAssert.AreEqual(ReadOffsets(header, "block_offsets"), actual.BlockOffsets.ToArray(), name);
            CollectionAssert.AreEqual(ReadOffsets(header, "float_block_offsets"), actual.FloatBlockOffsets.ToArray(), name);
            CollectionAssert.AreEqual(ReadOffsets(header, "transform_offsets"), actual.TransformOffsets.ToArray(), name);
            CollectionAssert.AreEqual(ReadOffsets(header, "float_offsets"), actual.FloatOffsets.ToArray(), name);
            CollectionAssert.AreEqual(Convert.FromHexString(output.GetProperty("payload_hex").GetString()!), payload.ToArray(), name);
        }
    }

    [TestMethod]
    [TestCategory("SplineVerification")]
    public void PacksAMinimalMixedTrackWithExactMasksBoundsAndBytes()
    {
        // All four magnitudes tie. CompressAnim omits the first component, including its negative sign.
        var rotation = new Quaternion(-0.5f, 0.5f, 0.5f, 0.5f);
        var source = Interleaved(1, 0.25f,
        [
            Transform(new(-2, 4, 0), rotation, new(1, 1, 3)),
            Transform(new(6, 4, 0), rotation, new(5, 1, -1))
        ]);
        var animation = SplineTransformCodec.Compress(source, maxFramesPerBlock: 2);
        var records = SplineTransformCodec.Unpack(animation);
        var layout = records.Layout;

        Assert.AreEqual(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, layout.Format);
        Assert.AreEqual(0, layout.Endian);
        Assert.AreEqual(1, layout.TransformTrackCount);
        Assert.AreEqual(0, layout.FloatTrackCount);
        Assert.AreEqual(2, layout.FrameCount);
        Assert.AreEqual(2, layout.MaxFramesPerBlock);
        Assert.AreEqual(1, layout.BlockCount);
        Assert.AreEqual(0x3E800000u, layout.DurationBits);
        Assert.AreEqual(0x3E800000u, layout.FrameDurationBits);
        Assert.AreEqual(0x3E800000u, layout.BlockDurationBits);
        Assert.AreEqual(0x40800000u, layout.BlockInverseDurationBits);
        Assert.AreEqual(4, layout.MaskAndQuantizationSize);
        Assert.AreEqual(80, layout.ByteCount);
        CollectionAssert.AreEqual(new[] { 0u }, layout.BlockOffsets.ToArray());
        CollectionAssert.AreEqual(new[] { 68u }, layout.FloatBlockOffsets.ToArray());
        Assert.IsEmpty(layout.TransformOffsets);
        Assert.IsEmpty(layout.FloatOffsets);

        var block = records.Blocks[0];
        var track = block.TransformTracks[0];
        Assert.AreEqual(new SplineTrackEncoding(ScalarQuantization.BITS16, RotationQuantization.THREECOMP48,
            ScalarQuantization.BITS16, SplineScalarFlags.SPLINE_X | SplineScalarFlags.CONSTANT_Y,
            SplineRotationFlags.CONSTANT_X | SplineRotationFlags.CONSTANT_Y |
            SplineRotationFlags.CONSTANT_Z | SplineRotationFlags.CONSTANT_W,
            SplineScalarFlags.SPLINE_X | SplineScalarFlags.SPLINE_Z), track.Encoding);
        var translation = track.Translation!;
        var scale = track.Scale!;
        AssertLinearKnots(translation.KnotVector!, 2);
        AssertLinearKnots(scale.KnotVector!, 2);
        AssertQuantizedAxis(translation.X, 0xC0000000u, 0x40C00000u, 0, ushort.MaxValue);
        Assert.AreEqual(new SplineConstantAxis(0x40800000u), translation.Y);
        Assert.IsNull(translation.Z);
        AssertQuantizedAxis(scale.X, 0x3F800000u, 0x40A00000u, 0, ushort.MaxValue);
        Assert.IsNull(scale.Y);
        AssertQuantizedAxis(scale.Z, 0xBF800000u, 0x40400000u, ushort.MaxValue, 0);
        Assert.IsNull(track.Rotation!.KnotVector);
        CollectionAssert.AreEqual(Convert.FromHexString("3f6d3f6d3fed"), track.Rotation.Codes.ToArray());
        Assert.IsEmpty(block.FloatMasks);
        CollectionAssert.AreEqual(new byte[12], block.FloatTail!.Value.ToArray());

        var expected = Convert.FromHexString(
            "49120f50" +                             // Track mask
            "0100010000010100" +                     // Translation count, degree, knots, padding
            "000000c00000c040000080400000ffff" +     // Translation X bounds, Y, X codes
            "3f6d3f6d3fed0000" +                     // Rotation words and padding
            "0100010000010100" +                     // Scale count, degree, knots, padding
            "0000803f0000a040000080bf00004040" +     // Scale X and Z bounds
            "0000ffffffff0000" +                     // Interleaved scale codes
            "000000000000000000000000");            // Final block padding
        CollectionAssert.AreEqual(expected, animation.m_data.ToArray());
    }

    [TestMethod]
    [TestCategory("SplineVerification")]
    public void TruncatesTheHalfRangeCodeOnASharedVectorKnot()
    {
        var source = Interleaved(1, 1f,
        [
            Transform(new(2, -5, 0), Quaternion.Identity, Vector3.One),
            Transform(Vector3.Zero, Quaternion.Identity, Vector3.One),
            Transform(new(2, 5, 0), Quaternion.Identity, Vector3.One)
        ]);
        var animation = SplineTransformCodec.Compress(source);
        var translation = SplineTransformCodec.Unpack(animation).Blocks[0].TransformTracks[0].Translation!;

        // X requires the middle knot, so the linear Y lane stores 65535 / 2 truncated to 32767 at that control.
        AssertLinearKnots(translation.KnotVector!, 3);
        AssertQuantizedAxis(translation.X, 0x00000000u, 0x40000000u, ushort.MaxValue, 0, ushort.MaxValue);
        AssertQuantizedAxis(translation.Y, 0xC0A00000u, 0x40A00000u, 0, 32767, ushort.MaxValue);
        Assert.IsNull(translation.Z);
    }

    [TestMethod]
    [TestCategory("SplineVerification")]
    [DataRow(256, 256, 1, 788, 800, 788, 800)]
    [DataRow(257, 256, 2, 788, 800, 24, 832)]
    [DataRow(511, 256, 2, 788, 800, 788, 1600)]
    [DataRow(9, 5, 2, 36, 48, 36, 96)]
    public void PacksFullAndPartialBlockBoundaries(int frames, int capacity, int blockCount,
        int firstTransformEnd, int firstBlockLength, int lastTransformEnd, int byteCount)
    {
        // Each interior X sample reverses direction. Degree one must keep all sample knots at the default tolerance.
        var source = Interleaved(1, (frames - 1) / 256f, Enumerable.Range(0, frames)
            .Select(frame => Transform(new(frame % 2, 0, 0), Quaternion.Identity, Vector3.One)).ToArray());
        var animation = SplineTransformCodec.Compress(source, maxFramesPerBlock: capacity);
        var records = SplineTransformCodec.Unpack(animation);
        var layout = records.Layout;
        Assert.AreEqual(frames, layout.FrameCount);
        Assert.AreEqual(capacity, layout.MaxFramesPerBlock);
        Assert.AreEqual(0x3B800000u, layout.FrameDurationBits);
        Assert.AreEqual(BitConverter.SingleToUInt32Bits((capacity - 1) / 256f), layout.BlockDurationBits);
        Assert.AreEqual(blockCount, layout.BlockCount);
        Assert.AreEqual(byteCount, layout.ByteCount);
        CollectionAssert.AreEqual(blockCount == 1 ? new[] { 0u } : new[] { 0u, (uint)firstBlockLength },
            layout.BlockOffsets.ToArray());
        CollectionAssert.AreEqual(blockCount == 1 ? new[] { (uint)firstTransformEnd }
            : new[] { (uint)firstTransformEnd, (uint)lastTransformEnd }, layout.FloatBlockOffsets.ToArray());

        for (int blockIndex = 0; blockIndex < blockCount; blockIndex++)
        {
            int offset = (int)layout.BlockOffsets[blockIndex];
            Assert.AreEqual(0, offset % 16);
            CollectionAssert.AreEqual(new byte[] { 0x49, 0x10, 0, 0 }, animation.m_data.AsSpan(offset, 4).ToArray());
            var block = records.Blocks[blockIndex];
            var track = block.TransformTracks[0];
            int startFrame = blockIndex * (capacity - 1);
            int blockFrames = Math.Min(capacity, frames - startFrame);
            AssertLinearKnots(track.Translation!.KnotVector!, blockFrames);
            var codes = Enumerable.Range(startFrame, blockFrames)
                .Select(frame => frame % 2 == 0 ? (ushort)0 : ushort.MaxValue).ToArray();
            AssertQuantizedAxis(track.Translation.X, 0x00000000u, 0x3F800000u, codes);
            Assert.IsNull(track.Rotation);
            Assert.IsNull(track.Scale);
            int end = blockIndex == 0 && blockCount > 1 ? firstBlockLength : byteCount;
            int padding = end - offset - (int)layout.FloatBlockOffsets[blockIndex];
            CollectionAssert.AreEqual(new byte[padding], block.FloatTail!.Value.ToArray());
        }
    }

    private static void AssertLinearKnots(SplineKnotVector knots, int frames)
    {
        Assert.AreEqual((byte)1, knots.Degree);
        byte[] expected = [0, .. Enumerable.Range(0, frames).Select(frame => (byte)frame), (byte)(frames - 1)];
        CollectionAssert.AreEqual(expected, knots.Knots.ToArray());
    }

    private static void AssertQuantizedAxis(SplineScalarAxisRecord? axis, uint minimumBits, uint maximumBits,
        params ushort[] codes)
    {
        Assert.IsInstanceOfType<SplineQuantizedAxis>(axis);
        var quantized = (SplineQuantizedAxis)axis!;
        Assert.AreEqual(minimumBits, quantized.MinBits);
        Assert.AreEqual(maximumBits, quantized.MaxBits);
        CollectionAssert.AreEqual(codes, quantized.Codes.ToArray());
    }

    [TestMethod]
    public void WritesAndReopensADetachedAnimationInABinding()
    {
        // Translation and scale use only XYZ. Their stored fourth lanes are padding.
        var first = Transform(new(10, 20, 30), Quaternion.Identity, Vector3.One, float.NaN);
        var second = Transform(new(-5, 7, 11), Quaternion.Identity, new(1, 2, 3), float.PositiveInfinity);
        var source = Interleaved(2, 0.25f, [first, second, first, second]);
        var motion = new hkaDefaultAnimatedReferenceFrame
        {
            m_up = Vector4.UnitY,
            m_forward = Vector4.UnitZ,
            m_duration = source.m_duration,
            m_referenceFrameSamples = [Vector4.Zero, Vector4.UnitZ],
        };
        source.m_extractedMotion = motion;
        source.m_annotationTracks =
        [
            new() { m_trackName = "first", m_annotations = [new() { m_time = 0.125f, m_text = "step" }] },
            new() { m_trackName = "second" },
        ];
        var binding = new hkaAnimationBinding { m_animation = source, m_transformTrackToBoneIndices = [3, 1] };

        var compressed = SplineTransformCodec.Compress(source);
        Assert.AreSame(source, binding.m_animation);
        Assert.AreSame(motion, compressed.m_extractedMotion);
        Assert.AreNotSame(source.m_annotationTracks[0], compressed.m_annotationTracks[0]);
        source.m_annotationTracks[0].m_annotations[0].m_text = "changed after compression";

        binding.m_animation = compressed;
        var container = new hkaAnimationContainer { m_animations = [compressed], m_bindings = [binding] };
        byte[] packed = PackFileFixture.WriteHKX(container, HKXHeader.SkyrimSE());
        var reopened = (hkaAnimationContainer)Util.ReadHKX(packed).Root;
        var animation = (hkaSplineCompressedAnimation)reopened.m_animations[0]!;
        Assert.AreSame(animation, reopened.m_bindings[0]!.m_animation);
        CollectionAssert.AreEqual(new short[] { 3, 1 }, reopened.m_bindings[0]!.m_transformTrackToBoneIndices.ToArray());
        CollectionAssert.AreEqual(new[] { "first", "second" }, animation.m_annotationTracks.Select(track => track.m_trackName).ToArray());
        Assert.AreEqual("step", animation.m_annotationTracks[0].m_annotations[0].m_text);
        Assert.AreEqual(0.125f, animation.m_annotationTracks[0].m_annotations[0].m_time);
        Assert.AreEqual(motion, animation.m_extractedMotion);
        CollectionAssert.AreEqual(compressed.m_data.ToArray(), animation.m_data.ToArray());

        var decoded = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(new Vector3(10, 20, 30), decoded[0, 0].Translation);
        Assert.AreEqual(new Vector3(-5, 7, 11), decoded[1, 0].Translation);
        Assert.AreEqual(new Vector3(1, 2, 3), decoded[1, 0].Scale);
    }

    [TestMethod]
    public void SharesFrame255WithTheTwoFrameTail()
    {
        var source = Interleaved(1, 1f, Enumerable.Range(0, 257)
            .Select(frame => Transform(new(frame / 256f, 0, 0), Quaternion.Identity, Vector3.One)).ToArray());

        var animation = SplineTransformCodec.Compress(source);
        Assert.AreEqual(257, animation.m_numFrames);
        Assert.AreEqual(2, animation.m_numBlocks);
        Assert.AreEqual(256, animation.m_maxFramesPerBlock);
        Assert.AreEqual(1f / 256, animation.m_frameDuration);
        Assert.AreEqual(255f / 256, animation.m_blockDuration);
        Assert.AreEqual(0u, animation.m_blockOffsets[0]);
        Assert.AreEqual(0u, animation.m_blockOffsets[1] % 16);
        Assert.AreEqual(0, animation.m_data.Length % 16);

        var records = SplineTransformCodec.Unpack(animation);
        var full = records.Blocks[0].TransformTracks[0].Translation!;
        var tail = records.Blocks[1].TransformTracks[0].Translation!;
        Assert.AreEqual((byte)3, full.KnotVector!.Degree);
        Assert.AreEqual((byte)1, tail.KnotVector!.Degree);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 1, 1 }, tail.KnotVector.Knots.ToArray());
        var decoded = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(new Vector3(255f / 256, 0, 0), decoded[0, 0, 255].Translation);
        Assert.AreEqual(decoded[0, 0, 255].Translation, decoded[1, 0, 0].Translation);
        Assert.AreEqual(Vector3.UnitX, decoded[1, 0, 1].Translation);
    }

    [TestMethod]
    public void NormalizesEquivalentRotationsAcrossTheSharedFrame()
    {
        var orientation = new Quaternion(0.5f, 0.5f, 0.5f, 0.5f);
        var source = Interleaved(1, 1.5f, Enumerable.Range(0, 7).Select(frame =>
        {
            Quaternion scaled = orientation * (frame % 2 == 0 ? 2f : -3f);
            return Transform(Vector3.Zero, scaled, Vector3.One);
        }).ToArray());

        var animation = SplineTransformCodec.Compress(source, maxFramesPerBlock: 4);
        Assert.AreEqual(2, animation.m_numBlocks);
        Assert.AreEqual(-1.5f, source.m_transforms[3].M24);

        var records = SplineTransformCodec.Unpack(animation);
        var left = records.Blocks[0].TransformTracks[0].Rotation;
        var right = records.Blocks[1].TransformTracks[0].Rotation;
        Assert.IsNotNull(left);
        Assert.IsNotNull(right);
        Assert.IsNull(left.KnotVector);
        Assert.IsNull(right.KnotVector);
        CollectionAssert.AreEqual(left.Codes.ToArray(), right.Codes.ToArray());
        var decoded = SplineTransformCodec.Decode(animation);
        Assert.IsGreaterThan(0.99999f, Quaternion.Dot(orientation, decoded[1, 0, 0].Rotation!.Value));
    }

    [TestMethod]
    public void KeepsAVaryingRotationStableOnBothSidesOfTheSharedFrame()
    {
        const int sharedFrame = 5;
        var orientations = Enumerable.Range(0, 9)
            .Select(frame => Quaternion.CreateFromAxisAngle(Vector3.UnitY, 2.9f + 0.055f * frame)).ToArray();
        var source = Interleaved(1, 1f, orientations.Select((rotation, frame) =>
            Transform(Vector3.Zero, rotation * (frame % 2 == 0 ? 3f : -0.5f), Vector3.One)).ToArray());
        var animation = SplineTransformCodec.Compress(source, maxFramesPerBlock: sharedFrame + 1);
        var blocks = SplineTransformCodec.Unpack(animation).Blocks;
        Assert.HasCount(2, blocks);

        var left = blocks[0].TransformTracks[0].Rotation!;
        var right = blocks[1].TransformTracks[0].Rotation!;
        Assert.IsNotNull(left.KnotVector);
        Assert.IsNotNull(right.KnotVector);
        CheckRotation(left, orientations[..(sharedFrame + 1)]);
        CheckRotation(right, orientations[sharedFrame..]);
        var before = SplineTransformCodec.EvaluateRotation(left, RotationQuantization.THREECOMP48, sharedFrame);
        var after = SplineTransformCodec.EvaluateRotation(right, RotationQuantization.THREECOMP48, 0);
        Assert.IsGreaterThan(0.99999f, Quaternion.Dot(before, after));

        static void CheckRotation(SplineRotationRecord record, Quaternion[] samples)
        {
            var points = samples.Select(q => new Vector4(q.X, q.Y, q.Z, q.W)).ToArray();
            var (minimumRawNorm, maximumAngularError) = SplineTransformCodec.MeasureAdaptiveRotation(record, points, "Varying rotation");
            Assert.IsGreaterThan(0.99d, minimumRawNorm);
            Assert.IsLessThan(0.003d, maximumAngularError);
        }
    }

    [TestMethod]
    public void MeasuresRawQuaternionCancellationIndependentlyOfDecodedOrientation()
    {
        // Exact THREECOMP48 controls +identity and -identity cancel halfway through a linear span.
        var record = new SplineRotationRecord(new SplineKnotVector(1, [0, 0, 1, 1]),
            [.. Convert.FromHexString("FFBFFFBFFF3FFFBFFFBFFFBF")]);
        var (minimumRawNorm, maximumAngularError) = SplineTransformCodec.MeasureAdaptiveRotation(
            record, [Vector4.UnitW, -Vector4.UnitW], "Two antipodal controls");

        Assert.AreEqual(0d, minimumRawNorm);
        Assert.AreEqual(0d, maximumAngularError, 1e-6d);
    }

    [TestMethod]
    public void RejectsIncoherentInputsAndUnsupportedFloatTracks()
    {
        var identity = Transform(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var source = Interleaved(2, 1f, [identity, identity, identity]);
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));

        source.m_numberOfTransformTracks = 1;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SplineTransformCodec.Compress(source, maxFramesPerBlock: 257));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SplineTransformCodec.Compress(source, scaleTolerance: float.NaN));
        source.m_duration = 0f;
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));
        source.m_duration = 1f;

        source.m_numberOfFloatTracks = 2;
        source.m_floats = [0f, 0f, 0f, 0f, 0f, 0f];
        Assert.ThrowsExactly<NotSupportedException>(() => SplineTransformCodec.Compress(source));
        source.m_numberOfFloatTracks = 1;
        source.m_floats = [0f, 0f];
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));
        source.m_floats = [0f, 0f, float.NaN];
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));

        source.m_numberOfFloatTracks = 0;
        source.m_floats = [];
        source.m_transforms[2] = Transform(Vector3.Zero, default, Vector3.One);
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));
        source.m_transforms[2] = Transform(new(float.NaN, 0, 0), Quaternion.Identity, Vector3.One);
        Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source));
        source.m_transforms[2] = identity;
        Assert.AreEqual(3, SplineTransformCodec.Compress(source).m_numFrames);
    }

    [TestMethod]
    public void WritesAndReopensFloatOnlySplineAndConstantBlocks()
    {
        var source = Interleaved(0, 1f, []);
        source.m_numberOfFloatTracks = 1;
        source.m_floats = [0f, 1f, 2f, 2f, 2f];
        var animation = SplineTransformCodec.Compress(source, new SplineCompressionOptions
        {
            MaxFramesPerBlock = 3,
            FloatTrack = new() { Degree = 1, Tolerance = 0f }
        });
        byte[] file = PackFileFixture.WriteHKX(animation, HKXHeader.SkyrimSE());
        var reopened = (hkaSplineCompressedAnimation)Util.ReadHKX(file).Root;
        var records = SplineTransformCodec.Unpack(reopened);

        Assert.AreEqual(0, records.Layout.TransformTrackCount);
        Assert.AreEqual(1, records.Layout.FloatTrackCount);
        CollectionAssert.AreEqual(new uint[] { 0, 32 }, records.Layout.BlockOffsets.ToArray());
        CollectionAssert.AreEqual(new uint[] { 4, 4 }, records.Layout.FloatBlockOffsets.ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x12 }, records.Blocks[0].FloatMasks.ToArray());
        var spline = records.Blocks[0].FloatTail!.Value.AsSpan();
        CollectionAssert.AreEqual(new byte[] { 1, 0, 1, 0, 0, 2, 2, 0 }, spline[..8].ToArray());
        Assert.AreEqual(0f, BinaryPrimitives.ReadSingleLittleEndian(spline[8..]));
        Assert.AreEqual(2f, BinaryPrimitives.ReadSingleLittleEndian(spline[12..]));
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0xff, 0xff }, spline[16..20].ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x03 }, records.Blocks[1].FloatMasks.ToArray());
        Assert.AreEqual(2f, BinaryPrimitives.ReadSingleLittleEndian(records.Blocks[1].FloatTail!.Value.AsSpan()));
        CollectionAssert.AreEqual(animation.m_data.ToArray(), SplineTransformCodec.PackRecords(records));

        using var xml = new MemoryStream();
        Util.WriteXML(Util.ReadHKX(file), xml);
        xml.Position = 0;
        using var roundTrip = new MemoryStream();
        Util.WriteHKX(Util.ReadXML(xml, HKXHeader.SkyrimSE()), roundTrip);
        CollectionAssert.AreEqual(file, roundTrip.ToArray());
    }

    [TestMethod]
    public void SkyrimCompressionUsesPerTrackSelectorsWithFloatData()
    {
        var orientation = new Quaternion(0.6f, 0f, 0f, 0.8f);
        var first = Transform(Vector3.Zero, orientation, Vector3.One);
        var last = Transform(Vector3.UnitX, orientation, Vector3.One);
        var second = Transform(Vector3.Zero, Quaternion.Identity, new Vector3(1f, 1.25f, 1f));
        var source = Interleaved(2, 0.25f, [first, second, last, second]);
        source.m_numberOfFloatTracks = 1;
        source.m_floats = [2f, 2f];
        var animation = SplineTransformCodec.Compress(source, new SplineCompressionOptions
        {
            Flavor = SplineCompressionFlavor.Games,
            TransformTracks =
            [
                new() { TranslationDegree = 1, TranslationQuantization = ScalarQuantization.BITS8, RotationQuantization = RotationQuantization.UNCOMPRESSED },
                new() { ScaleQuantization = ScalarQuantization.BITS16 }
            ]
        });
        var block = SplineTransformCodec.Unpack(animation).Blocks[0];
        var a = block.TransformTracks[0];
        var b = block.TransformTracks[1];
        Assert.AreEqual(RotationQuantization.UNCOMPRESSED, a.Encoding.RotationQuantization);
        Assert.AreEqual(16, a.Rotation!.Codes.Length);
        CollectionAssert.AreEqual(new ushort[] { 0, 255 }, ((SplineQuantizedAxis)a.Translation!.X!).Codes.ToArray());
        Assert.AreEqual(ScalarQuantization.BITS16, b.Encoding.ScaleQuantization);
        Assert.IsInstanceOfType<SplineConstantAxis>(b.Scale!.Y);
        Assert.AreEqual(2f, BinaryPrimitives.ReadSingleLittleEndian(block.FloatTail!.Value.AsSpan()));
        Assert.IsGreaterThan(0.99999f, Quaternion.Dot(orientation, SplineTransformCodec.Decode(animation)[0, 0].Rotation!.Value));
    }

    [TestMethod]
    public void FortyBitMidpointMatchesTheDiscriminatingWin32CaptureInBothPaths()
    {
        // Win32 statics.txt, track 1 at byte 28. The known X-axis 90-degree turn has zero Y and Z.
        byte[] win32 = Convert.FromHexString("FFF77FFE0F");
        float half = MathF.Sqrt(0.5f);
        var pose = Transform(Vector3.Zero, new Quaternion(half, 0f, 0f, half), Vector3.One);
        var source = Interleaved(1, 0.25f, [pose, pose]);
        var options = new SplineCompressionOptions
        {
            DefaultTransformTrack = new() { RotationQuantization = RotationQuantization.THREECOMP40 }
        };
        var (_, payload) = SplineTransformCodec.CompressPayload(source, options);
        CollectionAssert.AreEqual(win32, payload.AsSpan(4, 5).ToArray());
        Assert.AreEqual(2047, (win32[0] | win32[1] << 8) & 0xfff);
        Assert.AreEqual(2047, win32[1] >> 4 | win32[2] << 4);

        var animation = SplineTransformCodec.Compress(source, options);
        var reopened = (hkaSplineCompressedAnimation)Util.ReadHKX(PackFileFixture.WriteHKX(animation, HKXHeader.SkyrimSE())).Root;
        var record = SplineTransformCodec.Unpack(reopened).Blocks[0].TransformTracks[0];
        Assert.AreEqual(RotationQuantization.THREECOMP40, record.Encoding.RotationQuantization);
        CollectionAssert.AreEqual(win32, record.Rotation!.Codes.ToArray());
        var decoded = SplineTransformCodec.Decode(reopened)[0, 0].Rotation!.Value;
        Assert.AreEqual(0f, decoded.Y);
        Assert.AreEqual(0f, decoded.Z);
        Assert.AreEqual(half, decoded.X, 2e-6f);
        Assert.AreEqual(half, decoded.W, 2e-6f);
        Assert.ThrowsExactly<NotSupportedException>(() => SplineTransformCodec.Compress(source,
            new SplineCompressionOptions { DefaultTransformTrack = new() { TranslationDegree = 2 } }));
        Assert.ThrowsExactly<NotSupportedException>(() => SplineTransformCodec.Compress(source,
            new SplineCompressionOptions { EldenRingGuard = true }));
    }

    [TestMethod]
    [DataRow(nameof(SplineCompressionFlavor.CompressAnim))]
    [DataRow(nameof(SplineCompressionFlavor.Games))]
    public void SkyrimFortyBitValidationAcceptsTheExpectedThreeLaneTruncationError(string flavor)
    {
        var orientation = Quaternion.Normalize(new Quaternion(0.49984f, 0.49984f, 0.49984f, 0.5004797f));
        var pose = Transform(Vector3.Zero, orientation, Vector3.One);
        var animation = SplineTransformCodec.Compress(Interleaved(1, 0.25f, [pose, pose]), new SplineCompressionOptions
        {
            Flavor = Enum.Parse<SplineCompressionFlavor>(flavor),
            DefaultTransformTrack = new() { RotationQuantization = RotationQuantization.THREECOMP40 }
        });
        var decoded = SplineTransformCodec.Decode(animation)[0, 0].Rotation!.Value;
        var error = Vector4.Distance(new(orientation.X, orientation.Y, orientation.Z, orientation.W),
            new(decoded.X, decoded.Y, decoded.Z, decoded.W));
        Assert.IsGreaterThan(0.001f, error);
        Assert.IsLessThan(0.00125f, error);
    }

    private static SplineTrackCompressionOptions ReadTrackOptions(JsonElement options) => new()
    {
        TranslationDegree = options.GetProperty("translation_degree").GetInt32(),
        RotationDegree = options.GetProperty("rotation_degree").GetInt32(),
        ScaleDegree = options.GetProperty("scale_degree").GetInt32(),
        TranslationTolerance = ReadFloat(options.GetProperty("translation_tolerance_bits")),
        RotationTolerance = ReadFloat(options.GetProperty("rotation_tolerance_bits")),
        ScaleTolerance = ReadFloat(options.GetProperty("scale_tolerance_bits")),
        TranslationQuantization = (ScalarQuantization)options.GetProperty("translation_quantization_code").GetInt32(),
        RotationQuantization = (RotationQuantization)options.GetProperty("rotation_quantization_code").GetInt32(),
        ScaleQuantization = (ScalarQuantization)options.GetProperty("scale_quantization_code").GetInt32()
    };

    private static hkaInterleavedUncompressedAnimation Interleaved(int tracks, float duration, Matrix4x4[] transforms) => new()
    {
        m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
        m_duration = duration,
        m_numberOfTransformTracks = tracks,
        m_transforms = transforms,
    };

    private static Matrix4x4 Transform(Vector3 translation, Quaternion rotation, Vector3 scale, float padding = 0f) => new(
        translation.X, translation.Y, translation.Z, padding,
        rotation.X, rotation.Y, rotation.Z, rotation.W,
        scale.X, scale.Y, scale.Z, padding,
        0, 0, 0, 0);

    private static Matrix4x4 ReadTransform(JsonElement transform)
    {
        var t = transform.GetProperty("translation_bits");
        var r = transform.GetProperty("rotation_bits");
        var s = transform.GetProperty("scale_bits");
        return new Matrix4x4(
            ReadFloat(t[0]), ReadFloat(t[1]), ReadFloat(t[2]), ReadFloat(t[3]),
            ReadFloat(r[0]), ReadFloat(r[1]), ReadFloat(r[2]), ReadFloat(r[3]),
            ReadFloat(s[0]), ReadFloat(s[1]), ReadFloat(s[2]), ReadFloat(s[3]),
            0, 0, 0, 0);
    }

    private static uint[] ReadOffsets(JsonElement header, string name) =>
        header.GetProperty(name).EnumerateArray().Select(value => value.GetUInt32()).ToArray();

    private static uint ReadBits(JsonElement value) =>
        uint.Parse(value.GetString()!, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    private static float ReadFloat(JsonElement value) => BitConverter.UInt32BitsToSingle(ReadBits(value));
}
