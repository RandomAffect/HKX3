using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Numerics;
using TrackSample = (int Frame, HKX3.TransformSample Value);

namespace HKX3;

internal static partial class SplineTransformCodec
{
    /// \brief Applies changed channels on the original block grid, staging the repack before updating the animation.
    public static void EncodeInto(hkaSplineCompressedAnimation animation, SparseTransformClip samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var records = Unpack(animation);
        var layout = records.Layout;
        if (samples.TrackCount != layout.TransformTrackCount || samples.FrameCount != layout.FrameCount
            || samples.BlockCount != layout.BlockCount || samples.MaxFramesPerBlock != layout.MaxFramesPerBlock
            || BitConverter.SingleToUInt32Bits(samples.Duration) != layout.DurationBits
            || BitConverter.SingleToUInt32Bits(samples.FrameDuration) != layout.FrameDurationBits)
            throw new InvalidDataException("The sampled clip must match the target animation's timing and block grid.");

        var source = Decode(records);
        var originalSamples = GetTrackSamples(source);
        var editedSamples = GetTrackSamples(samples);
        var blocks = records.Blocks.ToBuilder();
        bool changed = false;
        for (int block = 0; block < blocks.Count; block++)
        {
            var original = records.Blocks[block];
            var tracks = original.TransformTracks.ToBuilder();
            bool blockChanged = false;
            for (int track = 0; track < tracks.Count; track++)
            {
                var edited = FitTrack(tracks[track], originalSamples[(block, track)], editedSamples[(block, track)],
                    samples.GetBlockFrameCount(block) - 1, block, track);
                blockChanged |= !ReferenceEquals(edited, tracks[track]);
                tracks[track] = edited;
            }
            if (blockChanged)
                blocks[block] = original with { TransformTracks = tracks.MoveToImmutable() };
            changed |= blockChanged;
        }

        if (changed)
            Repack(animation, records, blocks);
    }

    private static ILookup<(int Block, int Track), TrackSample> GetTrackSamples(SparseTransformClip clip) =>
        clip.Entries.OrderBy(entry => entry.Key.LocalFrameIndex).ToLookup(
            entry => (entry.Key.BlockIndex, entry.Key.TrackIndex), entry => (entry.Key.LocalFrameIndex, entry.Value));

    private static SplineTransformTrackRecord FitTrack(SplineTransformTrackRecord record, IEnumerable<TrackSample> source,
        IEnumerable<TrackSample> samples, int lastFrame, int block, int track)
    {
        var translation = GetChannelEdit(source, samples, static sample => sample.Translation, SameVector);
        var rotation = GetChannelEdit(source, samples, static sample => sample.Rotation, SameQuaternion);
        var scale = GetChannelEdit(source, samples, static sample => sample.Scale, SameVector);
        if (translation is null && rotation is null && scale is null)
            return record;

        string context = $"Block {block}, track {track}";
        var encoding = record.Encoding;
        var translationRecord = record.Translation;
        var rotationRecord = record.Rotation;
        var scaleRecord = record.Scale;
        if (translation is not null)
        {
            translationRecord = FitScalar(translation, lastFrame, 0f, $"{context}, translation", out var flags);
            encoding = encoding with
            {
                TranslationFlags = flags | (encoding.TranslationFlags & (SplineScalarFlags.BIT_THREE | SplineScalarFlags.BIT_SEVEN)),
                TranslationQuantization = translationRecord?.KnotVector is not null
                    ? ScalarQuantization.BITS16 : encoding.TranslationQuantization
            };
        }
        if (rotation is not null)
        {
            rotationRecord = FitRotation(rotation, lastFrame, $"{context}, rotation", out var flags);
            encoding = encoding with
            {
                RotationFlags = flags,
                RotationQuantization = rotationRecord is not null ? RotationQuantization.THREECOMP40 : encoding.RotationQuantization
            };
        }
        if (scale is not null)
        {
            scaleRecord = FitScalar(scale, lastFrame, 1f, $"{context}, scale", out var flags);
            encoding = encoding with
            {
                ScaleFlags = flags | (encoding.ScaleFlags & (SplineScalarFlags.BIT_THREE | SplineScalarFlags.BIT_SEVEN)),
                ScaleQuantization = scaleRecord?.KnotVector is not null ? ScalarQuantization.BITS16 : encoding.ScaleQuantization
            };
        }
        return new SplineTransformTrackRecord(encoding, translationRecord, rotationRecord, scaleRecord);
    }

    private static List<(int Frame, T Value)>? GetChannelEdit<T>(IEnumerable<TrackSample> source,
        IEnumerable<TrackSample> samples, Func<TransformSample, T?> select, Func<T, T, bool> equal) where T : struct
    {
        using var before = Present(source).GetEnumerator();
        using var after = Present(samples).GetEnumerator();
        while (before.MoveNext())
        {
            if (!after.MoveNext() || before.Current.Frame != after.Current.Frame || !equal(before.Current.Value, after.Current.Value))
                return Present(samples).ToList();
        }
        return after.MoveNext() ? Present(samples).ToList() : null;

        IEnumerable<(int Frame, T Value)> Present(IEnumerable<TrackSample> entries)
        {
            foreach (var (frame, sample) in entries)
                if (select(sample) is T value)
                    yield return (frame, value);
        }
    }

    private static bool SameFloat(float left, float right) =>
        BitConverter.SingleToUInt32Bits(left) == BitConverter.SingleToUInt32Bits(right);

    private static bool SameVector(Vector3 left, Vector3 right) =>
        SameFloat(left.X, right.X) && SameFloat(left.Y, right.Y) && SameFloat(left.Z, right.Z);

    private static bool SameQuaternion(Quaternion left, Quaternion right) => SameFloat(left.X, right.X)
        && SameFloat(left.Y, right.Y) && SameFloat(left.Z, right.Z) && SameFloat(left.W, right.W);

    private static SplineKnotVector? FitKnots<T>(List<(int Frame, T Value)> samples, int lastFrame, string context)
    {
        if (samples.Count == 1)
        {
            if (samples[0].Frame != 0)
                throw new InvalidDataException($"{context}: A constant channel must have its sample at frame 0.");
            return null;
        }

        if (samples[0].Frame != 0 || samples[^1].Frame != lastFrame || lastFrame > byte.MaxValue)
            throw new InvalidDataException($"{context}: A varying channel must include both block endpoints as byte-valued frames.");
        var knots = ImmutableArray.CreateBuilder<byte>(samples.Count + 2);
        knots.Add(0);
        foreach (var (frame, _) in samples)
            knots.Add((byte)frame);
        knots.Add((byte)lastFrame);
        return new SplineKnotVector(1, knots.MoveToImmutable());
    }

    private static SplineScalarChannelRecord? FitScalar(List<(int Frame, Vector3 Value)> samples, int lastFrame,
        float identity, string context, out SplineScalarFlags flags)
    {
        flags = SplineScalarFlags.NONE;
        if (samples.Count == 0)
            return null;

        var knots = FitKnots(samples, lastFrame, context);
        var first = samples[0].Value;
        Span<bool> varying = stackalloc bool[3];
        varying.Clear();
        foreach (var (_, value) in samples)
            for (int axis = 0; axis < 3; axis++)
                varying[axis] |= !SameFloat(first[axis], value[axis]);

        if (knots is not null && !varying[0] && !varying[1] && !varying[2])
        {
            // A repeated value at explicit times still requires a spline to retain those times.
            int axis = float.IsFinite(first.X) ? 0 : float.IsFinite(first.Y) ? 1 : 2;
            varying[axis] = true;
        }

        var axes = new SplineScalarAxisRecord?[3];
        for (int axis = 0; axis < axes.Length; axis++)
        {
            float initial = first[axis];
            if (varying[axis])
            {
                axes[axis] = FitAxis(samples, axis, $"{context}, {"XYZ"[axis]}");
                flags |= (SplineScalarFlags)(1 << (axis + 4));
            }
            else if (!SameFloat(initial, identity))
            {
                axes[axis] = new SplineConstantAxis(BitConverter.SingleToUInt32Bits(initial));
                flags |= (SplineScalarFlags)(1 << axis);
            }
        }

        if (flags == SplineScalarFlags.NONE)
        {
            axes[0] = new SplineConstantAxis(BitConverter.SingleToUInt32Bits(identity));
            flags = SplineScalarFlags.CONSTANT_X;
        }
        return new SplineScalarChannelRecord(axes[0], axes[1], axes[2], knots);
    }

    private static SplineQuantizedAxis FitAxis(List<(int Frame, Vector3 Value)> samples, int axis, string context)
    {
        float min = samples[0].Value[axis];
        float max = min;
        foreach (var (_, vector) in samples)
        {
            float value = vector[axis];
            if (!float.IsFinite(value))
                throw new InvalidDataException($"{context}: A varying scalar axis requires finite samples.");
            min = MathF.Min(min, value);
            max = MathF.Max(max, value);
        }

        double range = (double)max - min;
        var codes = ImmutableArray.CreateBuilder<ushort>(samples.Count);
        foreach (var (_, vector) in samples)
        {
            float value = vector[axis];
            double code = SameFloat(value, min) ? 0 : range == 0 ? ushort.MaxValue
                : Math.Round(((double)value - min) / range * ushort.MaxValue);
            codes.Add((ushort)code);
        }
        return new SplineQuantizedAxis(BitConverter.SingleToUInt32Bits(min), BitConverter.SingleToUInt32Bits(max),
            codes.MoveToImmutable());
    }

    private static SplineRotationRecord? FitRotation(List<(int Frame, Quaternion Value)> samples, int lastFrame,
        string context, out SplineRotationFlags flags)
    {
        flags = SplineRotationFlags.NONE;
        if (samples.Count == 0)
            return null;

        var knots = FitKnots(samples, lastFrame, context);
        flags = knots is null ? SplineRotationFlags.CONSTANT_X | SplineRotationFlags.CONSTANT_Y
            | SplineRotationFlags.CONSTANT_Z | SplineRotationFlags.CONSTANT_W : SplineRotationFlags.SPLINE_X
            | SplineRotationFlags.SPLINE_Y | SplineRotationFlags.SPLINE_Z | SplineRotationFlags.SPLINE_W;
        var codes = ImmutableArray.CreateBuilder<byte>(samples.Count * 5);
        Quaternion previous = default;
        Span<float> components = stackalloc float[4];
        foreach (var (frame, value) in samples)
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) || !float.IsFinite(value.W)
                || value == default)
                throw new InvalidDataException($"{context}, frame {frame}: A rotation sample must be finite and nonzero.");

            var control = NormalizeQuaternion(value.X, value.Y, value.Z, value.W);
            if (Quaternion.Dot(previous, control) < 0f)
                control = -control;
            previous = control;

            components[0] = control.X;
            components[1] = control.Y;
            components[2] = control.Z;
            components[3] = control.W;
            int omitted = 0;
            for (int i = 1; i < components.Length; i++)
                if (MathF.Abs(components[i]) > MathF.Abs(components[omitted]))
                    omitted = i;

            ulong code = (ulong)(uint)omitted << 36;
            if (components[omitted] < 0)
                code |= 1ul << 38;
            int shift = 0;
            for (int i = 0; i < components.Length; i++)
            {
                if (i == omitted)
                    continue;
                double quantized = Math.Round(components[i] / ThreeComp40Step + ThreeComp40Midpoint);
                code |= (ulong)Math.Clamp(quantized, 0, 0xFFF) << shift;
                shift += 12;
            }
            for (int i = 0; i < 5; i++)
                codes.Add((byte)(code >> (8 * i)));
        }
        return new SplineRotationRecord(knots, codes.MoveToImmutable());
    }

    private static void Repack(hkaSplineCompressedAnimation animation, SplineRecordSet source,
        ImmutableArray<SplineBlockRecord>.Builder edited)
    {
        var layout = source.Layout;
        ValidateSeekCount(layout.TransformOffsets, layout.BlockCount, layout.TransformTrackCount, "transform");
        ValidateSeekCount(layout.FloatOffsets, layout.BlockCount, layout.FloatTrackCount, "float");
        var blocks = ImmutableArray.CreateBuilder<uint>(layout.BlockCount);
        var floats = ImmutableArray.CreateBuilder<uint>(layout.FloatBlockOffsets.Length);
        var transformsSeek = ImmutableArray.CreateBuilder<uint>(layout.TransformOffsets.Length);
        var floatsSeek = ImmutableArray.CreateBuilder<uint>(layout.FloatOffsets.Length);
        uint[] floatStarts = layout.FloatOffsets.IsEmpty ? [] : new uint[layout.FloatTrackCount];
        using var payload = new MemoryStream();
        for (int block = 0; block < edited.Count; block++)
        {
            var original = source.Blocks[block];
            bool blockChanged = !ReferenceEquals(edited[block], original);
            uint[] transformStarts = layout.TransformOffsets.IsEmpty ? [] : GetTransformTrackOffsets(layout, block, original);
            var floatData = blockChanged || !layout.FloatOffsets.IsEmpty ? GetFloatPayload(layout, block, original, floatStarts) : [];
            CheckSeekEntries(layout.TransformOffsets, transformStarts, block, "transform");
            CheckSeekEntries(layout.FloatOffsets, floatStarts, block, "float");
            blocks.Add((uint)payload.Length);

            uint oldFloatStart = layout.FloatBlockOffsets.IsEmpty ? 0 : layout.FloatBlockOffsets[block];
            uint floatStart = oldFloatStart;
            if (!blockChanged)
            {
                int start = (int)layout.BlockOffsets[block];
                int end = block + 1 < edited.Count ? (int)layout.BlockOffsets[block + 1] : layout.ByteCount;
                payload.Write(animation.m_data.AsSpan(start, end - start));
            }
            else
            {
                var prefix = PackTransformPrefix(layout, block, edited[block], transformStarts);
                floatStart = (uint)prefix.Length;
                payload.Write(prefix);
                if (floatStart == oldFloatStart && original.FloatTail is { } tail
                    && (blocks[block] & 15) == (layout.BlockOffsets[block] & 15))
                {
                    payload.Write(tail.AsSpan());
                }
                else
                {
                    payload.Write(floatData);
                    int pad = (int)(-payload.Length & 15);
                    for (int i = 0; i < pad; i++)
                        payload.WriteByte(0);
                }
            }

            if (!layout.FloatBlockOffsets.IsEmpty)
                floats.Add(floatStart);
            transformsSeek.AddRange(transformStarts);
            foreach (uint start in floatStarts)
                floatsSeek.Add(start - oldFloatStart + floatStart);
        }

        var bytes = ImmutableArray.Create(payload.GetBuffer(), 0, checked((int)payload.Length));
        var updated = layout with
        {
            ByteCount = bytes.Length,
            BlockOffsets = blocks.MoveToImmutable(),
            FloatBlockOffsets = floats.MoveToImmutable(),
            TransformOffsets = transformsSeek.MoveToImmutable(),
            FloatOffsets = floatsSeek.MoveToImmutable()
        };
        animation.ValidateRepackLayout(bytes);
        animation.ApplySplinePayload(updated, bytes);
    }

    private static void ValidateSeekCount(ImmutableArray<uint> stored, int blocks, int tracks, string kind)
    {
        if (!stored.IsEmpty && stored.Length != (long)blocks * tracks)
            throw new InvalidDataException($"The {kind} seek table must contain one entry per block and track.");
    }

    private static void CheckSeekEntries(ImmutableArray<uint> stored, ReadOnlySpan<uint> starts, int block, string kind)
    {
        if (!stored.IsEmpty && !stored.AsSpan(block * starts.Length, starts.Length).SequenceEqual(starts))
            throw new InvalidDataException($"Block {block}: The {kind} seek table does not contain block-relative track starts.");
    }
}
