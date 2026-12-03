using System.Buffers.Binary;
using System.Numerics;
using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineTransformSamplingTests
{
    private const int FixtureTransformTracks = 4;
    private const int FixtureFloatTracks = 2;
    private const int FixtureMaskBytes = 20;
    private const string ThreeComp40IdentityCode = "FFF77FFF37";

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
        Assert.AreEqual(Quaternion.Identity, Evaluate(RotationQuantization.THREECOMP40, ThreeComp40IdentityCode));
        Assert.AreEqual(-Quaternion.Identity, Evaluate(RotationQuantization.THREECOMP48, "FFBFFFBFFFBF"));
        Assert.AreEqual(Quaternion.Identity, Evaluate(RotationQuantization.UNCOMPRESSED, "00000000000000000000000000000040"));
        var antipodal = new SplineRotationRecord(new SplineKnotVector(1, [0, 0, 1, 1]),
            [.. Convert.FromHexString("00000000000000000000000000000040000000000000000000000000000040C0")]);
        Assert.AreEqual(Quaternion.Identity, SplineTransformCodec.EvaluateRotation(antipodal, RotationQuantization.UNCOMPRESSED, 0.5));
    }

    [TestMethod]
    [DataRow(4, true, true)]
    [DataRow(4, true, false)]
    [DataRow(256, false, true)]
    [DataRow(256, true, true)]
    public void FitsSparseEditsAndRelocatesFloatDataAndSeekEntries(int capacity, bool twoBlocks, bool hasSeekTables)
    {
        var original = PackFileFixture.WriteHKX(CreateAnimation(capacity, twoBlocks, hasSeekTables), HKXHeader.SkyrimSE());
        var pack = Util.ReadHKX(original);
        var animation = (hkaSplineCompressedAnimation)pack.Root;
        int end = capacity - 1;
        var before = animation.m_data;
        var originalBlocks = WalkFixtureBlocks(animation);
        var samples = SplineTransformCodec.Decode(animation);
        Assert.AreEqual(capacity + (twoBlocks ? 1 : 0), samples.FrameCount);
        Assert.AreEqual(twoBlocks ? 2 : 1, samples.BlockCount);
        Assert.AreEqual(new Vector3(1, 0, 0), samples[0, 0, end].Translation);
        if (twoBlocks)
        {
            Assert.AreEqual(end * samples.FrameDuration, samples.GetFrameTimestamp(1, 0));
            Assert.AreEqual(new Vector3(7, 0, 0), samples[1, 0, 0].Translation);
        }
        Assert.AreEqual(default, samples[0, 0, 2]);
        Assert.IsNull(samples[0, 0, 1].Rotation);

        var middleRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f);
        var lastRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.8f);
        samples[0, 0, 0] = samples[0, 0, 0] with { Scale = new Vector3(1, 2, 1) };
        samples[0, 0, 1] = new TransformSample(new Vector3(5, 0, 0), -middleRotation * 2f, new Vector3(1.5f, 2, 1));
        samples[0, 0, end] = samples[0, 0, end] with { Rotation = lastRotation, Scale = new Vector3(2, 2, 1) };
        SplineTransformCodec.EncodeInto(animation, samples);

        var reopened = (hkaSplineCompressedAnimation)Util.ReadHKX(WritePack(pack)).Root;
        var blocks = WalkFixtureBlocks(reopened);
        Assert.AreEqual(originalBlocks.Length, blocks.Length);
        Assert.IsGreaterThan(before.Length, reopened.m_data.Length);
        Assert.IsGreaterThan(originalBlocks[0].FloatStart, blocks[0].FloatStart);
        CollectionAssert.AreEqual(blocks.Select(block => (uint)block.Start).ToArray(), reopened.m_blockOffsets.ToArray());
        CollectionAssert.AreEqual(blocks.Select(block => (uint)(block.FloatStart - block.Start)).ToArray(),
            reopened.m_floatBlockOffsets.ToArray());
        if (hasSeekTables)
        {
            CollectionAssert.AreEqual(blocks.SelectMany(block => block.TransformOffsets).ToArray(),
                reopened.m_transformOffsets.ToArray());
            CollectionAssert.AreEqual(blocks.SelectMany(block => block.FloatOffsets).ToArray(),
                reopened.m_floatOffsets.ToArray());
        }
        else
        {
            Assert.IsTrue(reopened.m_transformOffsets.IsEmpty);
            Assert.IsTrue(reopened.m_floatOffsets.IsEmpty);
        }
        Assert.AreEqual(blocks[0].TransformOffsets[2], blocks[0].TransformOffsets[3]);
        Assert.AreEqual((uint)blocks[0].FloatStart, blocks[0].TransformOffsets[3]);
        CollectionAssert.AreEqual(originalBlocks[0].UneditedTrack, blocks[0].UneditedTrack);
        Assert.IsTrue(blocks[0].TrailingPadding.Length > 0);
        CollectionAssert.AreEqual(new byte[blocks[0].TrailingPadding.Length], blocks[0].TrailingPadding);
        for (int block = 0; block < blocks.Length; block++)
        {
            CollectionAssert.AreEqual(originalBlocks[block].FloatMasks, blocks[block].FloatMasks);
            CollectionAssert.AreEqual(originalBlocks[block].FloatPayload, blocks[block].FloatPayload);
        }
        if (twoBlocks)
            CollectionAssert.AreEqual(before.AsSpan()[originalBlocks[1].Start..].ToArray(),
                reopened.m_data.AsSpan()[blocks[1].Start..].ToArray());

        var records = SplineTransformCodec.Unpack(reopened);
        var track = records.Blocks[0].TransformTracks[0];
        CollectionAssert.AreEqual(Convert.FromHexString(ThreeComp40IdentityCode),
            track.Rotation!.Codes.AsSpan(0, 5).ToArray());
        const float binary32Allowance = 0.000001f;
        const float translationBound = 5f / (2 * ushort.MaxValue) + binary32Allowance;
        const float scaleBound = 1f / (2 * ushort.MaxValue) + binary32Allowance;
        foreach (double frame in new double[] { 0, 0.5, 1, 2, (1 + end) / 2.0, end })
        {
            bool firstSegment = frame <= 1;
            float fraction = firstSegment ? (float)frame : (float)((frame - 1) / (end - 1));
            float expectedTranslation = firstSegment ? 5 * fraction : 5 - 4 * fraction;
            float expectedScale = firstSegment ? 1 + 0.5f * fraction : 1.5f + 0.5f * fraction;
            Quaternion expectedRotation = firstSegment
                ? Quaternion.Lerp(Quaternion.Identity, middleRotation, fraction)
                : Quaternion.Lerp(middleRotation, lastRotation, fraction);
            AssertVectorNear(new Vector3(expectedTranslation, 0, 0),
                SplineTransformCodec.EvaluateScalar(track.Translation!, ScalarQuantization.BITS16, 0, frame),
                translationBound, frame);
            AssertVectorNear(new Vector3(expectedScale, 2, 1),
                SplineTransformCodec.EvaluateScalar(track.Scale!, ScalarQuantization.BITS16, 1, frame), scaleBound, frame);
            AssertRotationNear(expectedRotation,
                SplineTransformCodec.EvaluateRotation(track.Rotation!, RotationQuantization.THREECOMP40, frame));
        }

        var decoded = SplineTransformCodec.Decode(reopened);
        Assert.AreEqual(1f, decoded[0, 0, end].Translation!.Value.X, 0.00004f);
        Assert.AreEqual(5f, decoded[0, 0, 1].Translation!.Value.X);
        AssertRotationNear(middleRotation, decoded[0, 0, 1].Rotation!.Value);
        AssertRotationNear(lastRotation, decoded[0, 0, end].Rotation!.Value);
        if (twoBlocks)
            Assert.AreEqual(new Vector3(7, 0, 0), decoded[1, 0, 0].Translation);
        Assert.AreEqual(default, decoded[0, 0, 2]);
    }

    [TestMethod]
    public void ApplyingSampledXmlWithoutEditsPreservesEntirePackfileAndIdSidecar()
    {
        var (binary, _) = WritePackWithPreservedPadding();
        var original = Util.ReadHKX(binary);
        original.SetObjectId(original.Root, "urn:uuid:00000000-0000-0000-0000-000000000001");
        using var source = new MemoryStream();
        using var sourceSidecar = new MemoryStream();
        Util.WriteStagedHKX(original, source, sourceSidecar);
        CollectionAssert.AreEqual(binary, source.ToArray());

        source.Position = 0;
        sourceSidecar.Position = 0;
        var pack = Util.ReadHKX(source, sourceSidecar);
        var animation = (hkaSplineCompressedAnimation)pack.Root;
        using var sampledXml = new MemoryStream();
        SampledTransformClipXml.Write(SplineTransformCodec.Decode(animation), sampledXml);
        sampledXml.Position = 0;
        SplineTransformCodec.EncodeInto(animation, SampledTransformClipXml.Read(sampledXml));

        using var output = new MemoryStream();
        using var outputSidecar = new MemoryStream();
        Util.WriteStagedHKX(pack, output, outputSidecar);
        CollectionAssert.AreEqual(binary, output.ToArray());
        CollectionAssert.AreEqual(sourceSidecar.ToArray(), outputSidecar.ToArray());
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
    [TestCategory("SplineVerification")]
    [DataRow(true)]
    [DataRow(false)]
    public void WrongSeekStartsWithValidCountsLeaveTheWholePackfileUntouched(bool transformSeek)
    {
        var fixture = PackFileFixture.CreateMixedSpline();
        var correct = SplineTransformCodec.Unpack(fixture).Layout;
        var malformed = transformSeek
            ? correct with { TransformOffsets = correct.TransformOffsets.SetItem(0, correct.TransformOffsets[0] + 4) }
            : correct with { FloatOffsets = correct.FloatOffsets.SetItem(0, correct.FloatOffsets[0] + 4) };
        fixture.ApplySplinePayload(malformed, fixture.m_data);
        byte[] input = PackFileFixture.WriteHKX(fixture, HKXHeader.SkyrimSE());
        var pack = Util.ReadHKX(input);
        var animation = (hkaSplineCompressedAnimation)pack.Root;
        var samples = SplineTransformCodec.Decode(animation);
        var original = samples[0, 0, 0];
        var edited = original.Translation!.Value + Vector3.UnitX;
        samples[0, 0, 0] = original with { Translation = edited };

        var error = Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.EncodeInto(animation, samples));
        StringAssert.Contains(error.Message, transformSeek ? "transform seek table" : "float seek table");
        Assert.AreSame(animation, pack.Root);
        CollectionAssert.AreEqual(input, WritePack(pack));

        animation.ApplySplinePayload(correct, animation.m_data);
        SplineTransformCodec.EncodeInto(animation, samples);
        Assert.AreEqual(edited, SplineTransformCodec.Decode(animation)[0, 0, 0].Translation);
    }

    [TestMethod]
    [TestCategory("SplineVerification")]
    [DataRow(float.NaN, true)]
    [DataRow(float.PositiveInfinity, true)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    [DataRow(-1f, false)]
    public void FreshCompressionRejectsInvalidRotationOrDurationAndCanRetry(float invalid, bool rotation)
    {
        var identity = new Matrix4x4(0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 0);
        var end = identity;
        if (rotation)
            end.M24 = invalid;
        var source = new hkaInterleavedUncompressedAnimation
        {
            m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
            m_duration = rotation ? 1f : invalid,
            m_numberOfTransformTracks = 1,
            m_transforms = [identity, identity, identity, end],
        };
        byte[] input = PackFileFixture.WriteHKX(source, HKXHeader.SkyrimSE());

        var error = Assert.ThrowsExactly<ArgumentException>(() => SplineTransformCodec.Compress(source, maxFramesPerBlock: 2));
        StringAssert.Contains(error.Message, rotation ? "Frame 3, track 0" : "duration");
        CollectionAssert.AreEqual(input, PackFileFixture.WriteHKX(source, HKXHeader.SkyrimSE()));

        source.m_duration = 1;
        source.m_transforms[3] = identity;
        Assert.AreEqual(3, SplineTransformCodec.Compress(source, maxFramesPerBlock: 2).m_numBlocks);
    }

    [TestMethod]
    public void RepackChecksPreservedPackfileLayoutBeforeUpdatingTheAnimation()
    {
        var (binary, padding) = WritePackWithPreservedPadding();
        var pack = Util.ReadHKX(binary);
        var animation = (hkaSplineCompressedAnimation)pack.Root;
        var originalData = animation.m_data;
        var samples = SplineTransformCodec.Decode(animation);

        samples[1, 0, 0] = new TransformSample(new Vector3(8, 0, 0));
        SplineTransformCodec.EncodeInto(animation, samples);
        var fixedSize = animation.m_data;
        int floatStart = (int)(animation.m_blockOffsets[1] + animation.m_floatBlockOffsets[1]);
        CollectionAssert.AreEqual(originalData.AsSpan()[floatStart..].ToArray(), fixedSize.AsSpan()[floatStart..].ToArray());
        var afterFixedSizeEdit = WritePack(pack);
        Assert.AreEqual((byte)0xB3, afterFixedSizeEdit[padding]);

        samples = SplineTransformCodec.Decode(animation);
        samples[1, 0, 0] = samples[1, 0, 0] with { Rotation = Quaternion.Identity };
        samples[1, 0, 1] = new TransformSample(Rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f));
        Assert.ThrowsExactly<InvalidDataException>(() => SplineTransformCodec.EncodeInto(animation, samples));
        Assert.AreEqual(fixedSize, animation.m_data);
        CollectionAssert.AreEqual(afterFixedSizeEdit, WritePack(pack));
    }

    private static byte[] WritePack(PackFile pack)
    {
        using var output = new MemoryStream();
        Util.WriteHKX(pack, output);
        return output.ToArray();
    }

    private static (byte[] Bytes, int PaddingOffset) WritePackWithPreservedPadding()
    {
        var binary = PackFileFixture.WriteHKX(CreateAnimation(4), HKXHeader.SkyrimSE());
        int dataStart = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(0x40 + 2 * 0x30 + 0x14));
        int padding = dataStart + 84;
        binary[padding] = 0xB3;
        return (binary, padding);
    }

    private static void AssertVectorNear(Vector3 expected, Vector3 actual, float tolerance, double frame)
    {
        Assert.AreEqual(expected.X, actual.X, tolerance, $"X at frame {frame}");
        Assert.AreEqual(expected.Y, actual.Y, tolerance, $"Y at frame {frame}");
        Assert.AreEqual(expected.Z, actual.Z, tolerance, $"Z at frame {frame}");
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

    private sealed record FixtureBlock(int Start, int FloatStart, uint[] TransformOffsets, uint[] FloatOffsets,
        byte[] UneditedTrack, byte[] FloatMasks, byte[] FloatPayload, byte[] TrailingPadding);

    /// \brief Walks the encodings used by this fixture without consulting any stored seek or block offsets.
    private static FixtureBlock[] WalkFixtureBlocks(hkaSplineCompressedAnimation animation)
    {
        ReadOnlySpan<byte> data = animation.m_data.AsSpan();
        int position = 0;
        var blocks = new FixtureBlock[animation.m_numBlocks];
        for (int block = 0; block < blocks.Length; block++)
        {
            int start = position;
            var floatMasks = data.Slice(start + 4 * FixtureTransformTracks, FixtureFloatTracks).ToArray();
            position += FixtureMaskBytes;
            var transformStarts = new uint[FixtureTransformTracks];
            byte[] uneditedTrack = [];
            for (int track = 0; track < transformStarts.Length; track++)
            {
                int mask = start + 4 * track;
                byte quantization = data[mask];
                int trackStart = position;
                transformStarts[track] = (uint)(trackStart - start);
                position = SkipFixtureScalar(data, position, data[mask + 1], 1 + (quantization & 1));
                byte rotationFlags = data[mask + 2];
                if (rotationFlags != 0)
                {
                    Assert.AreEqual(1, quantization >> 2 & 0xF, "The fixture uses only 40-bit rotations.");
                    int controls = (rotationFlags & 0xF0) == 0 ? 1 : SkipFixtureKnots(data, ref position);
                    position = AlignTo(position + 5 * controls, sizeof(float));
                }
                position = SkipFixtureScalar(data, position, data[mask + 3], 1 + (quantization >> 6 & 1));
                if (track == 1)
                    uneditedTrack = [.. data.Slice(mask, 4), .. data[trackStart..position]];
            }

            int floatStart = position;
            Assert.AreEqual((byte)3, floatMasks[0], "The first float track is constant.");
            position += sizeof(float);
            uint[] floatStarts = [(uint)(floatStart - start), (uint)(position - start)];
            Assert.AreEqual((byte)16, floatMasks[1], "The second float track uses an 8-bit spline.");
            int floatControls = SkipFixtureKnots(data, ref position);
            int floatEnd = AlignTo(AlignTo(position, sizeof(float)) + 2 * sizeof(float) + floatControls, sizeof(float));
            position = AlignTo(floatEnd, 16);
            blocks[block] = new FixtureBlock(start, floatStart, transformStarts, floatStarts, uneditedTrack,
                floatMasks, data[floatStart..floatEnd].ToArray(), data[floatEnd..position].ToArray());
        }
        Assert.AreEqual(data.Length, position, "The cursor must account for the complete payload.");
        return blocks;
    }

    private static int SkipFixtureScalar(ReadOnlySpan<byte> data, int position, byte flags, int codeBytes)
    {
        int splines = BitOperations.PopCount((uint)(flags & 0x70));
        int constants = BitOperations.PopCount((uint)(flags & 0x07));
        int controls = splines == 0 ? 0 : SkipFixtureKnots(data, ref position);
        int boundsAndValues = (2 * splines + constants) * sizeof(float);
        return AlignTo(AlignTo(position, sizeof(float)) + boundsAndValues + splines * controls * codeBytes, sizeof(float));
    }

    private static int SkipFixtureKnots(ReadOnlySpan<byte> data, ref int position)
    {
        int controls = 1 + BinaryPrimitives.ReadUInt16LittleEndian(data[position..]);
        byte degree = data[position + sizeof(ushort)];
        position += sizeof(ushort) + sizeof(byte) + controls + degree + 1;
        return controls;
    }

    private static int AlignTo(int position, int alignment) => (position + alignment - 1) / alignment * alignment;

    private static hkaSplineCompressedAnimation CreateAnimation(int capacity, bool twoBlocks = true, bool hasSeekTables = true)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        int blockCount = twoBlocks ? 2 : 1;
        int frameCount = capacity + blockCount - 1;
        byte end = (byte)(capacity - 1);
        var blockOffsets = new List<uint>();
        var floatBlockOffsets = new List<uint>();
        var transformOffsets = new List<uint>();
        var floatOffsets = new List<uint>();
        for (int block = 0; block < blockCount; block++)
        {
            uint start = (uint)data.Position;
            blockOffsets.Add(start);
            uint RelativePosition() => (uint)data.Position - start;

            writer.Write(block == 0 ? new byte[] { 4, 16, 8, 0 } : new byte[] { 0, 1, 0, 0 });
            // The second track is an untouched, active translation record. Two omitted tracks share the end offset.
            writer.Write(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 16, 170, 187 });
            transformOffsets.Add(RelativePosition());
            if (block == 0)
            {
                writer.Write(new byte[] { 2, 0, 1, 0, 0, 1, end, end });
                writer.Write(0f);
                writer.Write(1f);
                writer.Write(new byte[] { 0, 128, 255, 204 });
                writer.Write(Convert.FromHexString(ThreeComp40IdentityCode + "112233"));
            }
            else
            {
                writer.Write(7f);
            }
            transformOffsets.Add(RelativePosition());
            writer.Write(19f);
            transformOffsets.Add(RelativePosition());
            transformOffsets.Add(RelativePosition());

            floatBlockOffsets.Add(RelativePosition());
            floatOffsets.Add(RelativePosition());
            writer.Write(0.625f);
            floatOffsets.Add(RelativePosition());
            byte last = block == 0 ? end : (byte)1;
            writer.Write(new byte[] { 1, 0, 1, 0, 0, last, last, 199 });
            writer.Write(0f);
            writer.Write(100f);
            writer.Write(new byte[] { 0, 255, 211, 212 });
            int padding = AlignTo((int)data.Position, 16) - (int)data.Position;
            for (byte value = 1; value <= padding; value++)
                writer.Write(value);
        }

        var animation = new hkaSplineCompressedAnimation();
        var layout = new SplineRecordLayout(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0,
            FixtureTransformTracks, FixtureFloatTracks, frameCount, blockCount, capacity,
            BitConverter.SingleToUInt32Bits((frameCount - 1) * 0.125f + 0.01f),
            BitConverter.SingleToUInt32Bits(0.125f), BitConverter.SingleToUInt32Bits(end * 0.125f),
            BitConverter.SingleToUInt32Bits(1f / (end * 0.125f)), FixtureMaskBytes, (int)data.Length,
            [.. blockOffsets], [.. floatBlockOffsets], hasSeekTables ? [.. transformOffsets] : [],
            hasSeekTables ? [.. floatOffsets] : []);
        animation.ApplySplinePayload(layout, data.ToArray());
        return animation;
    }
}
