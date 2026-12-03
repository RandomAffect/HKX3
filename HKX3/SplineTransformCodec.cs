using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.IO;

namespace HKX3;

/// \brief Reads and writes Skyrim SE spline transform animations.
public static partial class SplineTransformCodec
{
    /// \brief Unpacks an animation into immutable records without changing its stored layout or data.
    /// \throws HKXUnsupportedFormatException If the format or an active encoding is unsupported.
    /// \throws InvalidDataException If the layout or transform records are inconsistent or truncated.
    public static SplineRecordSet Unpack(hkaSplineCompressedAnimation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);
        var layout = GetLayout(animation, animation.m_data.Length);
        ValidateLayout(layout);
        var blocks = ImmutableArray.CreateBuilder<SplineBlockRecord>(layout.BlockCount);
        for (var index = 0; index < layout.BlockCount; index++)
            blocks.Add(ReadBlock(layout, index, animation.m_data.AsSpan(), []));
        return new SplineRecordSet(layout, blocks.MoveToImmutable());
    }

    /// \brief Applies fixed-layout record edits to an existing spline animation.
    /// \details All channel byte ranges, offsets, and preserved bytes must match the original layout. The animation is updated only after complete validation.
    /// \throws HKXUnsupportedFormatException If the format or an active encoding is unsupported.
    /// \throws InvalidDataException If the record set is invalid or incompatible with the target.
    public static void ReplayInto(hkaSplineCompressedAnimation animation, SplineRecordSet records)
    {
        ArgumentNullException.ThrowIfNull(animation);
        ArgumentNullException.ThrowIfNull(records);
        var target = GetLayout(animation, animation.m_data.Length);
        ValidateLayout(target);
        ValidateLayout(records.Layout);
        if (!SameLayout(target, records.Layout))
            throw new InvalidDataException("Spline record layout does not match the target animation.");

        byte[] payload = PackRecords(records, animation.m_data);
        animation.ApplySplinePayload(target, payload);
    }

    internal static SplineRecordLayout GetLayout(hkaSplineCompressedAnimation animation, int byteCount) => new(
        (AnimationType)animation.m_type, animation.m_endian,
        animation.m_numberOfTransformTracks, animation.m_numberOfFloatTracks,
        animation.m_numFrames, animation.m_numBlocks, animation.m_maxFramesPerBlock,
        BitConverter.SingleToUInt32Bits(animation.m_duration), BitConverter.SingleToUInt32Bits(animation.m_frameDuration),
        BitConverter.SingleToUInt32Bits(animation.m_blockDuration), BitConverter.SingleToUInt32Bits(animation.m_blockInverseDuration),
        animation.m_maskAndQuantizationSize, byteCount,
        animation.m_blockOffsets, animation.m_floatBlockOffsets, animation.m_transformOffsets, animation.m_floatOffsets);

    internal static int GetBlockFrameCount(SplineRecordLayout layout, int blockIndex) =>
        SampledTransformClip.GetBlockFrameCount(layout.FrameCount, layout.MaxFramesPerBlock, blockIndex);

    internal static byte[] PackRecords(SplineRecordSet records) => PackRecords(records, null);

    private static byte[] PackRecords(SplineRecordSet records, ImmutableArray<byte>? original)
    {
        var layout = records.Layout;
        ValidateLayout(layout);
        if (records.Blocks.IsDefault || records.Blocks.Length != layout.BlockCount)
            throw new InvalidDataException("Spline block record count does not match the layout.");

        using var output = new MemoryStream();
        for (var index = 0; index < layout.BlockCount; index++)
        {
            var block = records.Blocks[index];
            var window = GetBlockWindow(layout, index);
            var context = $"Spline block {index}";
            ValidateBlock(layout, block, context);
            Span<TrackRanges> ranges = [];
            if (original is { } originalBytes)
            {
                ranges = new TrackRanges[layout.TransformTrackCount];
                var source = ReadBlock(layout, index, originalBytes.AsSpan(), ranges);
                if (!SamePreservedBytes(source, block))
                    throw Invalid(context, "preserved float data or padding differs from the target.");
            }

            var writer = new BlockWriter(output, window.Start, window.Length, block.Padding, context);
            WriteTransformPrefix(writer, layout, index, block, [], ranges);
            writer.PadTo(window.FloatStart ?? window.Length);
            if (window.FloatStart is not null)
            {
                if (block.FloatTail is not { } tail || tail.IsDefault || tail.Length != window.Length - window.FloatStart)
                    throw Invalid(context, "float tail does not match the stored float start and block length.");
                writer.Write(tail.AsSpan());
            }
            else if (block.FloatTail is not null)
            {
                throw Invalid(context, "float tail has no corresponding float block offset.");
            }
            writer.Complete();
        }
        return output.ToArray();
    }

    private static bool SameLayout(SplineRecordLayout a, SplineRecordLayout b) =>
        a.BlockOffsets.AsSpan().SequenceEqual(b.BlockOffsets.AsSpan()) &&
        a.FloatBlockOffsets.AsSpan().SequenceEqual(b.FloatBlockOffsets.AsSpan()) &&
        a.TransformOffsets.AsSpan().SequenceEqual(b.TransformOffsets.AsSpan()) &&
        a.FloatOffsets.AsSpan().SequenceEqual(b.FloatOffsets.AsSpan()) &&
        a == b with
        {
            BlockOffsets = a.BlockOffsets,
            FloatBlockOffsets = a.FloatBlockOffsets,
            TransformOffsets = a.TransformOffsets,
            FloatOffsets = a.FloatOffsets
        };

    private static bool SamePreservedBytes(SplineBlockRecord a, SplineBlockRecord b)
    {
        if (!a.FloatMasks.AsSpan().SequenceEqual(b.FloatMasks.AsSpan()) ||
            a.FloatTail.HasValue != b.FloatTail.HasValue ||
            !a.FloatTail.GetValueOrDefault().AsSpan().SequenceEqual(b.FloatTail.GetValueOrDefault().AsSpan()))
            return false;

        int index = 0;
        int consumed = 0;
        foreach (var supplied in b.Padding)
        {
            if (supplied.Bytes.IsDefaultOrEmpty)
                return false;
            int position = supplied.Offset;
            var remaining = supplied.Bytes.AsSpan();
            while (!remaining.IsEmpty)
            {
                if (index == a.Padding.Length || position != a.Padding[index].Offset + consumed)
                    return false;
                var expected = a.Padding[index].Bytes.AsSpan()[consumed..];
                int count = Math.Min(remaining.Length, expected.Length);
                if (!expected[..count].SequenceEqual(remaining[..count]))
                    return false;
                consumed += count;
                if (count == expected.Length)
                {
                    index++;
                    consumed = 0;
                }
                position += count;
                remaining = remaining[count..];
            }
        }
        return index == a.Padding.Length;
    }

    private static void ValidateLayout(SplineRecordLayout layout)
    {
        if (layout is null)
            throw new InvalidDataException("Spline record layout is missing.");
        if (layout.Format != AnimationType.HK_SPLINE_COMPRESSED_ANIMATION || layout.Endian != 0)
            throw new HKXUnsupportedFormatException($"Unsupported spline format {layout.Format} or endian marker {layout.Endian}.");
        if (layout.TransformTrackCount < 0 || layout.FloatTrackCount < 0 || layout.FrameCount < 0 ||
            layout.BlockCount < 0 || layout.MaxFramesPerBlock < 0 || layout.ByteCount < 0)
            throw new InvalidDataException("Spline layout contains a negative count.");

        if (layout.FrameCount > 0 && layout.MaxFramesPerBlock < Math.Min(layout.FrameCount, 2) ||
            layout.BlockCount != SampledTransformClip.GetExpectedBlockCount(layout.FrameCount, layout.MaxFramesPerBlock))
            throw new InvalidDataException("Spline frame and block counts do not describe a shared-frame grid.");

        long maskBytes = (long)layout.TransformTrackCount * 4 + layout.FloatTrackCount;
        if (layout.MaskAndQuantizationSize < maskBytes || layout.MaskAndQuantizationSize % 4 != 0)
            throw new InvalidDataException("Spline mask size cannot contain the stored track masks and alignment.");
        if (layout.BlockOffsets.IsDefault || layout.FloatBlockOffsets.IsDefault ||
            layout.TransformOffsets.IsDefault || layout.FloatOffsets.IsDefault)
            throw new InvalidDataException("Spline layout offset arrays must be initialized.");
        if (layout.BlockOffsets.Length != layout.BlockCount ||
            (layout.FloatBlockOffsets.IsEmpty ? layout.FloatTrackCount != 0 : layout.FloatBlockOffsets.Length != layout.BlockCount))
            throw new InvalidDataException("Spline block offset counts do not match the layout.");
        if (layout.BlockCount == 0 ? layout.ByteCount != 0 : layout.BlockOffsets[0] != 0)
            throw new InvalidDataException("Spline blocks must cover the payload from byte zero.");

        for (var index = 0; index < layout.BlockCount; index++)
        {
            uint start = layout.BlockOffsets[index];
            uint end = index + 1 < layout.BlockCount ? layout.BlockOffsets[index + 1] : (uint)layout.ByteCount;
            if (start > end || end > layout.ByteCount || start % 4 != 0 || end - start < layout.MaskAndQuantizationSize)
                throw Invalid($"Spline block {index}", "block window cannot contain the stored mask size.");
            if (!layout.FloatBlockOffsets.IsEmpty &&
                (layout.FloatBlockOffsets[index] < layout.MaskAndQuantizationSize || layout.FloatBlockOffsets[index] > end - start))
                throw Invalid($"Spline block {index}", "float start is outside the block's transform and float window.");
        }
    }

    private readonly record struct BlockWindow(int Start, int Length, int? FloatStart);

    private static BlockWindow GetBlockWindow(SplineRecordLayout layout, int index)
    {
        var start = (int)layout.BlockOffsets[index];
        int end = index + 1 < layout.BlockCount ? (int)layout.BlockOffsets[index + 1] : layout.ByteCount;
        return new BlockWindow(start, end - start, layout.FloatBlockOffsets.IsEmpty ? null : (int)layout.FloatBlockOffsets[index]);
    }

    private readonly record struct ChannelRange(int Start, int End);

    private readonly record struct TrackRanges(ChannelRange Translation, ChannelRange Rotation, ChannelRange Scale);

    private static SplineBlockRecord ReadBlock(
        SplineRecordLayout layout, int index, ReadOnlySpan<byte> payload, Span<TrackRanges> ranges,
        bool allowDegreeTwo = false)
    {
        var window = GetBlockWindow(layout, index);
        var bytes = payload.Slice(window.Start, window.Length);
        int transformEnd = window.FloatStart ?? window.Length;
        var context = $"Spline block {index}";
        var padding = ImmutableArray.CreateBuilder<SplinePadding>();
        var reader = new BlockReader(bytes[..transformEnd], window.Start, context, padding);
        var masks = reader.Read(layout.TransformTrackCount * 4);
        var floatMasks = ImmutableArray.Create(reader.Read(layout.FloatTrackCount));
        reader.PadTo(layout.MaskAndQuantizationSize);
        int frames = GetBlockFrameCount(layout, index);
        var tracks = ImmutableArray.CreateBuilder<SplineTransformTrackRecord>(layout.TransformTrackCount);
        for (var track = 0; track < layout.TransformTrackCount; track++)
        {
            var trackContext = $"{context}, track {track}";
            var encoding = ReadEncoding(masks.Slice(4 * track, 4));
            reader.Context = $"{trackContext}, translation";
            int start = reader.Position;
            var translation = ReadScalar(ref reader, encoding.TranslationFlags, encoding.TranslationQuantization,
                frames, allowDegreeTwo);
            var translationRange = new ChannelRange(start, reader.Position);
            reader.Align(4);

            reader.Context = $"{trackContext}, rotation";
            start = reader.Position;
            var rotation = ReadRotation(ref reader, encoding, frames, allowDegreeTwo);
            var rotationRange = new ChannelRange(start, reader.Position);
            reader.Align(4);

            reader.Context = $"{trackContext}, scale";
            start = reader.Position;
            var scale = ReadScalar(ref reader, encoding.ScaleFlags, encoding.ScaleQuantization, frames, allowDegreeTwo);
            if (!ranges.IsEmpty)
                ranges[track] = new TrackRanges(translationRange, rotationRange, new ChannelRange(start, reader.Position));
            reader.Align(4);
            tracks.Add(new SplineTransformTrackRecord(encoding, translation, rotation, scale));
        }

        reader.Context = context;
        reader.PadTo(transformEnd);
        return new SplineBlockRecord(tracks.MoveToImmutable(), floatMasks, padding.ToImmutable(),
            window.FloatStart is null ? null : ImmutableArray.Create(bytes[transformEnd..]));
    }

    private static SplineTrackEncoding ReadEncoding(ReadOnlySpan<byte> bytes) => new(
        (ScalarQuantization)(bytes[0] & 3), (RotationQuantization)((bytes[0] >> 2) & 15),
        (ScalarQuantization)(bytes[0] >> 6), (SplineScalarFlags)bytes[1],
        (SplineRotationFlags)bytes[2], (SplineScalarFlags)bytes[3]);

    private static void ValidateBlock(SplineRecordLayout layout, SplineBlockRecord block, string context)
    {
        if (block is null || block.TransformTracks.IsDefault || block.TransformTracks.Length != layout.TransformTrackCount ||
            block.FloatMasks.IsDefault || block.FloatMasks.Length != layout.FloatTrackCount || block.Padding.IsDefault)
            throw Invalid(context, "track records, float masks, or padding do not match the layout.");
    }

    /// \return The block-relative end of the final rotation record, before alignment.
    private static int WriteTransformPrefix(
        BlockWriter writer, SplineRecordLayout layout, int index, SplineBlockRecord block,
        Span<uint> trackOffsets, ReadOnlySpan<TrackRanges> ranges, bool allowDegreeTwo = false)
    {
        var context = $"Spline block {index}";
        for (var track = 0; track < block.TransformTracks.Length; track++)
        {
            var record = block.TransformTracks[track];
            var trackContext = $"{context}, track {track}";
            if (record is null)
                throw Invalid(trackContext, "transform track record is missing.");
            var encoding = record.Encoding;
            if ((byte)encoding.TranslationQuantization > 3 || (byte)encoding.RotationQuantization > 15 ||
                (byte)encoding.ScaleQuantization > 3)
                throw Invalid(trackContext, "quantization selector exceeds its mask field.");
            writer.WriteByte((byte)((int)encoding.TranslationQuantization | ((int)encoding.RotationQuantization << 2) |
                ((int)encoding.ScaleQuantization << 6)));
            writer.WriteByte((byte)encoding.TranslationFlags);
            writer.WriteByte((byte)encoding.RotationFlags);
            writer.WriteByte((byte)encoding.ScaleFlags);
        }
        writer.Write(block.FloatMasks.AsSpan());
        writer.PadTo(layout.MaskAndQuantizationSize);
        int frames = GetBlockFrameCount(layout, index);
        int rotationEnd = 0;
        for (var track = 0; track < block.TransformTracks.Length; track++)
        {
            var record = block.TransformTracks[track];
            var encoding = record.Encoding;
            var trackContext = $"{context}, track {track}";
            if (!trackOffsets.IsEmpty)
                trackOffsets[track] = (uint)writer.Position;

            writer.Context = $"{trackContext}, translation";
            int start = writer.Position;
            WriteScalar(writer, record.Translation, encoding.TranslationFlags, encoding.TranslationQuantization,
                frames, allowDegreeTwo);
            if (!ranges.IsEmpty)
                VerifyRange(writer, start, ranges[track].Translation);
            writer.Align(4);

            writer.Context = $"{trackContext}, rotation";
            start = writer.Position;
            WriteRotation(writer, record.Rotation, encoding, frames, allowDegreeTwo);
            rotationEnd = writer.Position;
            if (!ranges.IsEmpty)
                VerifyRange(writer, start, ranges[track].Rotation);
            writer.Align(4);

            writer.Context = $"{trackContext}, scale";
            start = writer.Position;
            WriteScalar(writer, record.Scale, encoding.ScaleFlags, encoding.ScaleQuantization, frames, allowDegreeTwo);
            if (!ranges.IsEmpty)
                VerifyRange(writer, start, ranges[track].Scale);
            writer.Align(4);
        }
        writer.Context = context;
        return rotationEnd;
    }

    private static void VerifyRange(BlockWriter writer, int start, ChannelRange expected)
    {
        if (new ChannelRange(start, writer.Position) != expected)
            throw Invalid(writer.Context, "channel bytes occupy a different range from the target.");
    }

    private static void ValidateScalarFlags(SplineScalarFlags flags, string context)
    {
        if (((int)flags & ((int)flags >> 4) & 7) != 0)
            throw new HKXUnsupportedFormatException($"{context}: an axis has both constant and spline flags.");
    }

    private static int GetScalarCodeSize(ScalarQuantization quantization, string context) => quantization switch
    {
        ScalarQuantization.BITS8 => 1,
        ScalarQuantization.BITS16 => 2,
        _ => throw new HKXUnsupportedFormatException($"{context}: unsupported active scalar quantization {(byte)quantization}.")
    };

    private static bool HasSpline(SplineScalarFlags flags, int axis) => ((int)flags & (16 << axis)) != 0;

    private static bool HasConstant(SplineScalarFlags flags, int axis) => ((int)flags & (1 << axis)) != 0;

    private static SplineScalarChannelRecord? ReadScalar(
        ref BlockReader reader, SplineScalarFlags flags, ScalarQuantization quantization, int frames, bool allowDegreeTwo)
    {
        ValidateScalarFlags(flags, reader.Context);
        if (((int)flags & 0x77) == 0)
            return null;
        int codeSize = 0;
        int count = 0;
        SplineKnotVector? knots = null;
        if (((int)flags & 0x70) != 0)
        {
            codeSize = GetScalarCodeSize(quantization, reader.Context);
            knots = ReadKnots(ref reader, frames, out count, allowDegreeTwo);
            reader.Align(4);
        }

        var axes = new SplineScalarAxisRecord?[3];
        var codes = new ImmutableArray<ushort>.Builder?[3];
        int varyingCount = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            if (HasSpline(flags, axis))
            {
                axes[axis] = new SplineQuantizedAxis(reader.ReadUInt32(), reader.ReadUInt32(), []);
                varyingCount++;
            }
            else if (HasConstant(flags, axis))
            {
                axes[axis] = new SplineConstantAxis(reader.ReadUInt32());
            }
        }
        reader.Require(count * codeSize * varyingCount);
        for (var axis = 0; axis < 3; axis++)
            if (axes[axis] is SplineQuantizedAxis)
                codes[axis] = ImmutableArray.CreateBuilder<ushort>(count);
        for (var point = 0; point < count; point++)
            for (var axis = 0; axis < 3; axis++)
                if (codes[axis] is { } axisCodes)
                    axisCodes.Add(codeSize == 1 ? reader.ReadByte() : reader.ReadUInt16());
        for (var axis = 0; axis < 3; axis++)
            if (axes[axis] is SplineQuantizedAxis bounds && codes[axis] is { } axisCodes)
                axes[axis] = bounds with { Codes = axisCodes.MoveToImmutable() };
        return new SplineScalarChannelRecord(axes[0], axes[1], axes[2], knots);
    }

    private static void WriteScalar(
        BlockWriter writer, SplineScalarChannelRecord? channel, SplineScalarFlags flags,
        ScalarQuantization quantization, int frames, bool allowDegreeTwo)
    {
        ValidateScalarFlags(flags, writer.Context);
        if ((channel is not null) != (((int)flags & 0x77) != 0))
            throw Invalid(writer.Context, "scalar channel presence disagrees with its flags.");
        if (channel is null)
            return;

        int codeSize = 0;
        int count = 0;
        if ((channel.KnotVector is not null) != (((int)flags & 0x70) != 0))
            throw Invalid(writer.Context, "scalar knot vector presence disagrees with its flags.");
        if (channel.KnotVector is { } knots)
        {
            codeSize = GetScalarCodeSize(quantization, writer.Context);
            count = WriteKnots(writer, knots, frames, allowDegreeTwo);
            writer.Align(4);
        }

        SplineScalarAxisRecord?[] axes = [channel.X, channel.Y, channel.Z];
        var codes = new ImmutableArray<ushort>[3];
        for (var axis = 0; axis < 3; axis++)
        {
            if (HasSpline(flags, axis) && axes[axis] is SplineQuantizedAxis varying)
            {
                if (varying.Codes.IsDefault || varying.Codes.Length != count)
                    throw Invalid(writer.Context, $"axis {axis} code count disagrees with the knot vector.");
                codes[axis] = varying.Codes;
                writer.WriteUInt32(varying.MinBits);
                writer.WriteUInt32(varying.MaxBits);
            }
            else if (HasConstant(flags, axis) && axes[axis] is SplineConstantAxis constant)
            {
                writer.WriteUInt32(constant.ValueBits);
            }
            else if (axes[axis] is not null || HasSpline(flags, axis) || HasConstant(flags, axis))
            {
                throw Invalid(writer.Context, $"axis {axis} record disagrees with its flags.");
            }
        }
        for (var point = 0; point < count; point++)
        {
            foreach (var axisCodes in codes)
            {
                if (axisCodes.IsDefault)
                    continue;
                ushort code = axisCodes[point];
                if (codeSize == 2)
                    writer.WriteUInt16(code);
                else if (code <= byte.MaxValue)
                    writer.WriteByte((byte)code);
                else
                    throw Invalid(writer.Context, $"control code {code} does not fit an 8-bit selector.");
            }
        }
    }

    internal static int GetRotationCodeSize(RotationQuantization quantization, string context) => quantization switch
    {
        RotationQuantization.POLAR32 => 4,
        RotationQuantization.THREECOMP40 => 5,
        RotationQuantization.THREECOMP48 => 6,
        RotationQuantization.UNCOMPRESSED => 16,
        _ => throw new HKXUnsupportedFormatException($"{context}: unsupported active rotation quantization {(byte)quantization}.")
    };

    private static int GetRotationAlignment(int codeSize) => codeSize == 5 ? 1 : codeSize == 6 ? 2 : 4;

    private static SplineRotationRecord? ReadRotation(ref BlockReader reader, SplineTrackEncoding encoding, int frames,
        bool allowDegreeTwo)
    {
        if (encoding.RotationFlags == 0)
            return null;
        int codeSize = GetRotationCodeSize(encoding.RotationQuantization, reader.Context);
        int count = 1;
        var knots = ((byte)encoding.RotationFlags & 0xf0) != 0 ? ReadKnots(ref reader, frames, out count, allowDegreeTwo) : null;
        reader.Align(GetRotationAlignment(codeSize));
        return new SplineRotationRecord(knots, ImmutableArray.Create(reader.Read(count * codeSize)));
    }

    private static void WriteRotation(BlockWriter writer, SplineRotationRecord? channel, SplineTrackEncoding encoding,
        int frames, bool allowDegreeTwo)
    {
        if ((channel is not null) != (encoding.RotationFlags != 0))
            throw Invalid(writer.Context, "rotation channel presence disagrees with its flags.");
        if (channel is null)
            return;
        if ((channel.KnotVector is not null) != (((byte)encoding.RotationFlags & 0xf0) != 0))
            throw Invalid(writer.Context, "rotation knot vector presence disagrees with its flags.");
        int codeSize = GetRotationCodeSize(encoding.RotationQuantization, writer.Context);
        int count = channel.KnotVector is { } knots ? WriteKnots(writer, knots, frames, allowDegreeTwo) : 1;
        if (channel.Codes.IsDefault || channel.Codes.Length != count * codeSize)
            throw Invalid(writer.Context, "rotation code size or count disagrees with its selector and knot vector.");
        writer.Align(GetRotationAlignment(codeSize));
        writer.Write(channel.Codes.AsSpan());
    }

    private static SplineKnotVector ReadKnots(ref BlockReader reader, int frames, out int count, bool allowDegreeTwo = false)
    {
        count = reader.ReadUInt16() + 1;
        byte degree = reader.ReadByte();
        ValidateDegree(degree, reader.Context, allowDegreeTwo);
        var bytes = reader.Read(count + degree + 1);
        ValidateKnots(bytes, degree, count, frames, reader.Context);
        return new SplineKnotVector(degree, ImmutableArray.Create(bytes));
    }

    private static int WriteKnots(BlockWriter writer, SplineKnotVector knots, int frames, bool allowDegreeTwo = false)
    {
        byte degree = knots.Degree;
        ValidateDegree(degree, writer.Context, allowDegreeTwo);
        int count = knots.Knots.AsSpan().Length - degree - 1;
        ValidateKnots(knots.Knots.AsSpan(), degree, count, frames, writer.Context);
        writer.WriteUInt16((ushort)(count - 1));
        writer.WriteByte(degree);
        writer.Write(knots.Knots.AsSpan());
        return count;
    }

    private static void ValidateDegree(byte degree, string context, bool allowDegreeTwo = false)
    {
        if (degree is not (1 or 3) && !(allowDegreeTwo && degree == 2))
            throw new HKXUnsupportedFormatException($"{context}: unsupported spline degree {degree}.");
    }

    private static void ValidateKnots(ReadOnlySpan<byte> knots, int degree, int count, int frames, string context)
    {
        if (count < degree + 1 || count > ushort.MaxValue + 1)
            throw Invalid(context, "control count disagrees with the spline degree or exceeds the stored field.");
        if (knots[degree] >= knots[count] || knots[count] >= frames)
            throw Invalid(context, "spline knot domain is empty or outside the block frames.");
        for (var index = 1; index < knots.Length; index++)
            if (knots[index] < knots[index - 1])
                throw Invalid(context, "spline knots are out of order.");
    }

    internal static byte[] PackTransformPrefix(
        SplineRecordLayout layout, int blockIndex, SplineBlockRecord block, Span<uint> trackOffsets)
    {
        var context = $"Spline block {blockIndex}";
        ValidateBlock(layout, block, context);
        using var output = new MemoryStream();
        var writer = new BlockWriter(output, 0, int.MaxValue, default, context);
        WriteTransformPrefix(writer, layout, blockIndex, block, trackOffsets, []);
        return output.ToArray();
    }

    internal static uint[] GetTransformTrackOffsets(SplineRecordLayout layout, int blockIndex, SplineBlockRecord block)
    {
        var offsets = new uint[layout.TransformTrackCount];
        var window = GetBlockWindow(layout, blockIndex);
        var writer = new BlockWriter(Stream.Null, window.Start, window.Length, block.Padding, $"Spline block {blockIndex}");
        WriteTransformPrefix(writer, layout, blockIndex, block, offsets, []);
        return offsets;
    }

    internal static byte[] GetFloatPayload(
        SplineRecordLayout layout, int blockIndex, SplineBlockRecord block, Span<uint> trackOffsets)
    {
        if (layout.FloatTrackCount == 0)
            return [];
        int length = GetFloatPayloadLength(layout, blockIndex, block, trackOffsets);
        return block.FloatTail.GetValueOrDefault().AsSpan()[..length].ToArray();
    }

    private static int GetFloatPayloadLength(
        SplineRecordLayout layout, int blockIndex, SplineBlockRecord block, Span<uint> trackOffsets,
        bool allowDegreeTwo = false)
    {
        var window = GetBlockWindow(layout, blockIndex);
        int start = window.FloatStart!.Value;
        var context = $"Spline block {blockIndex}";
        if (start % 4 != 0)
            throw new HKXUnsupportedFormatException($"{context}: cannot relocate an unaligned float payload.");
        var bytes = block.FloatTail.GetValueOrDefault().AsSpan();
        var reader = new BlockReader(bytes, window.Start + start, context, null);
        int frames = GetBlockFrameCount(layout, blockIndex);
        for (var track = 0; track < block.FloatMasks.Length; track++)
        {
            reader.Context = $"{context}, float track {track}";
            if (!trackOffsets.IsEmpty)
                trackOffsets[track] = (uint)(start + reader.Position);
            byte mask = block.FloatMasks[track];
            int kind = mask & ~6;
            switch (kind)
            {
                case 0:
                    break;
                case 1:
                    reader.Read(sizeof(uint));
                    break;
                case 16:
                    int codeSize = GetScalarCodeSize((ScalarQuantization)((mask >> 1) & 3), reader.Context);
                    ReadKnots(ref reader, frames, out int count, allowDegreeTwo);
                    reader.Align(4);
                    reader.Read(2 * sizeof(uint) + codeSize * count);
                    reader.Align(4);
                    break;
                default:
                    throw new HKXUnsupportedFormatException($"{reader.Context}: cannot relocate float mask 0x{mask:X2}.");
            }
        }
        return reader.Position;
    }

    private static InvalidDataException Invalid(string context, string message) => new($"{context}: {message}");

    private static int PaddingLength(int start, int position, int alignment) =>
        (int)(-((long)start + position) & (alignment - 1));

    private ref struct BlockReader
    {
        private readonly ReadOnlySpan<byte> _bytes;
        private readonly int _start;
        private readonly ImmutableArray<SplinePadding>.Builder? _padding;

        public BlockReader(ReadOnlySpan<byte> bytes, int start, string context, ImmutableArray<SplinePadding>.Builder? padding)
        {
            _bytes = bytes;
            _start = start;
            _padding = padding;
            Context = context;
        }

        public int Position { get; private set; }
        public string Context { get; set; }

        public void Require(int count)
        {
            if (count < 0 || count > _bytes.Length - Position)
                throw Invalid(Context, $"truncated record at byte {Position} within the current window.");
        }

        public ReadOnlySpan<byte> Read(int count)
        {
            Require(count);
            var result = _bytes.Slice(Position, count);
            Position += count;
            return result;
        }

        public byte ReadByte() => Read(1)[0];
        public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Read(sizeof(ushort)));
        public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Read(sizeof(uint)));

        public void PadTo(int offset)
        {
            if (offset == Position)
                return;
            int position = Position;
            var skipped = Read(offset - position);
            _padding?.Add(new SplinePadding(position, ImmutableArray.Create(skipped)));
        }

        public void Align(int alignment) => PadTo(Position + PaddingLength(_start, Position, alignment));
    }

    private sealed class BlockWriter(
        Stream output, int start, int limit, ImmutableArray<SplinePadding> padding, string context)
    {
        private int _nextPadding;
        private int _paddingBytesWritten;
        public int Position { get; private set; }
        public string Context { get; set; } = context;

        private void Advance(int count)
        {
            if (count < 0 || count > limit - Position)
                throw Invalid(Context, $"record exceeds the block window at byte {Position}.");
            Position += count;
        }

        public void Write(ReadOnlySpan<byte> bytes)
        {
            Advance(bytes.Length);
            output.Write(bytes);
        }

        public void WriteByte(byte value)
        {
            Advance(1);
            output.WriteByte(value);
        }

        public void WriteUInt16(ushort value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(ushort)];
            BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
            Write(bytes);
        }

        public void WriteUInt32(uint value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            Write(bytes);
        }

        public void PadTo(int offset)
        {
            if (offset < Position)
                throw Invalid(Context, $"record overlaps a stored boundary at byte {offset}.");
            if (padding.IsDefault)
            {
                while (Position < offset)
                    WriteByte(0);
                return;
            }

            while (Position < offset)
            {
                if (_nextPadding == padding.Length)
                    throw Invalid(Context, $"padding is missing at byte {Position}.");
                var value = padding[_nextPadding];
                if ((long)value.Offset + _paddingBytesWritten != Position || value.Bytes.IsDefaultOrEmpty)
                    throw Invalid(Context, $"padding has an invalid offset or length at byte {Position}.");
                var remaining = value.Bytes.AsSpan()[_paddingBytesWritten..];
                int count = Math.Min(remaining.Length, offset - Position);
                Write(remaining[..count]);
                _paddingBytesWritten += count;
                if (count == remaining.Length)
                {
                    _nextPadding++;
                    _paddingBytesWritten = 0;
                }
            }
        }

        public void Align(int alignment) => PadTo(Position + PaddingLength(start, Position, alignment));

        public void Complete()
        {
            if (Position != limit || _nextPadding != padding.Length)
                throw Invalid(Context, "records and preserved bytes do not cover the block exactly.");
        }
    }
}
