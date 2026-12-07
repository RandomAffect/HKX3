using System;
using System.Buffers.Binary;
using System.Collections.Immutable;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    /// \brief Samples each unpacked float track at every integer frame in the block.
    /// \details Results are track-major and include this block's side of each shared frame. An omitted float
    /// is zero, and frames outside a spline's active knot domain use the nearest endpoint.
    internal static float[][] SampleFloatBlock(SplineRecordLayout layout, int blockIndex, SplineBlockRecord block)
    {
        if (layout.FloatTrackCount == 0)
            return [];

        var reader = OpenFloatBlock(layout, blockIndex, block, out _);
        int frames = GetBlockFrameCount(layout, blockIndex);
        var tracks = new float[layout.FloatTrackCount][];
        Span<double> weights = stackalloc double[4];
        for (int track = 0; track < tracks.Length; track++)
        {
            reader.Context = $"Spline block {blockIndex}, float track {track}";
            var bytes = ReadFloatTrackPayload(ref reader, block.FloatMasks[track], frames, false, out var knots, out int codeSize);
            var values = new float[frames];
            tracks[track] = values;
            if (bytes.IsEmpty)
                continue;
            uint minimumBits = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            if (knots is null)
            {
                Array.Fill(values, BitConverter.UInt32BitsToSingle(minimumBits));
                continue;
            }

            uint maximumBits = BinaryPrimitives.ReadUInt32LittleEndian(bytes[sizeof(uint)..]);
            int controlCount = knots.Knots.Length - knots.Degree - 1;
            var codes = ImmutableArray.CreateBuilder<ushort>(controlCount);
            var controls = bytes[(2 * sizeof(uint))..];
            for (int control = 0; control < controlCount; control++)
                codes.Add(codeSize == 1 ? controls[control] : BinaryPrimitives.ReadUInt16LittleEndian(controls[(2 * control)..]));
            var axis = new SplineQuantizedAxis(minimumBits, maximumBits, codes.MoveToImmutable());
            int maxCode = codeSize == 1 ? byte.MaxValue : ushort.MaxValue;
            for (int frame = 0; frame < frames; frame++)
            {
                int firstControl = GetBasis(knots, ClampSplineFrame(knots, frame), weights);
                values[frame] = EvaluateAxis(axis, 0f, maxCode, firstControl, weights[..(knots.Degree + 1)]);
            }
        }
        return tracks;
    }

    private static BlockReader OpenFloatBlock(SplineRecordLayout layout, int blockIndex, SplineBlockRecord block, out int start)
    {
        var window = GetBlockWindow(layout, blockIndex);
        var context = $"Spline block {blockIndex}";
        start = window.FloatStart!.Value;
        if (start % 4 != 0)
            throw new HKXUnsupportedFormatException($"{context}: cannot relocate an unaligned float payload.");
        return new BlockReader(block.FloatTail.GetValueOrDefault().AsSpan(), window.Start + start, context, null);
    }

    /// \brief Validates the framing of one float record and returns its scalar value or its bounds and codes.
    private static ReadOnlySpan<byte> ReadFloatTrackPayload(ref BlockReader reader, byte mask, int frames, bool allowDegreeTwo,
        out SplineKnotVector? knots, out int codeSize)
    {
        knots = null;
        codeSize = 0;
        switch (mask & ~6)
        {
            case 0:
                return [];
            case 1:
                return reader.Read(sizeof(uint));
            case 16:
                codeSize = GetScalarCodeSize((ScalarQuantization)((mask >> 1) & 3), reader.Context);
                knots = ReadKnots(ref reader, frames, out int count, allowDegreeTwo);
                reader.Align(4);
                var bytes = reader.Read(2 * sizeof(uint) + codeSize * count);
                reader.Align(4);
                return bytes;
            default:
                throw new HKXUnsupportedFormatException($"{reader.Context}: cannot relocate float mask 0x{mask:X2}.");
        }
    }
}
