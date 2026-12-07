// SPDX-License-Identifier: GPL-3.0-or-later
// Block layout follows havok-formats 0.10.0, revision fa2697877d204b7680907bedcb7854db03389b65.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    private const byte AdaptiveStaticFloatMask = 0x03;
    private const byte AdaptiveSplineFloatMask = 0x12;

    /// \brief Packs and validates a fresh animation's transform and float records.
    private static (SplineRecordLayout Layout, ImmutableArray<byte> Payload) PackAdaptiveBlocks(
        SplineRecordLayout template, IReadOnlyList<SplineBlockRecord> blocks, bool allowDegreeTwo, bool eldenRingGuard)
    {
        if (template.FloatTrackCount is < 0 or > 1)
            throw new HKXUnsupportedFormatException("Adaptive spline packing supports at most one float track.");
        if (blocks.Count != template.BlockCount)
            throw new InvalidDataException("Spline block record count does not match the layout.");

        var blockOffsets = ImmutableArray.CreateBuilder<uint>(blocks.Count);
        var floatBlockOffsets = ImmutableArray.CreateBuilder<uint>(blocks.Count);
        using var output = new MemoryStream();
        for (int index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            string context = $"Spline block {index}";
            ValidateBlock(template, block, context);
            if (template.FloatTrackCount == 0 ? block.FloatTail is not null :
                block.FloatTail is not { IsDefaultOrEmpty: false } ||
                block.FloatMasks[0] is not (AdaptiveStaticFloatMask or AdaptiveSplineFloatMask))
                throw Invalid(context, "adaptive float record disagrees with its track count or mask.");

            int start = checked((int)output.Length);
            var writer = new BlockWriter(output, start, int.MaxValue - start, default, context);
            blockOffsets.Add((uint)start);
            int lastRotationEnd = WriteTransformPrefix(writer, template, index, block, [], [], allowDegreeTwo);
            // The float offset is the transform end even when only alignment bytes follow.
            floatBlockOffsets.Add((uint)writer.Position);
            if (block.FloatTail is { } tail)
                writer.Write(tail.AsSpan());
            writer.Align(16);

            // The guard covers an eight-byte read at the last THREECOMP40 rotation, including an absent one.
            if (eldenRingGuard && index == blocks.Count - 1 && template.FloatTrackCount == 0 &&
                !block.TransformTracks.IsEmpty &&
                block.TransformTracks[^1].Encoding.RotationQuantization == RotationQuantization.THREECOMP40 &&
                writer.Position - lastRotationEnd < 3)
                writer.PadTo(checked(writer.Position + 16));
        }

        var payload = ImmutableArray.Create(output.GetBuffer(), 0, checked((int)output.Length));
        var layout = template with
        {
            ByteCount = payload.Length,
            BlockOffsets = blockOffsets.MoveToImmutable(),
            FloatBlockOffsets = floatBlockOffsets.MoveToImmutable(),
            TransformOffsets = [],
            FloatOffsets = []
        };
        ValidateLayout(layout);
        for (int index = 0; index < layout.BlockCount; index++)
        {
            var block = ReadBlock(layout, index, payload.AsSpan(), [], allowDegreeTwo);
            if (layout.FloatTrackCount != 0 &&
                GetFloatPayloadLength(layout, index, block, [], allowDegreeTwo) != blocks[index].FloatTail!.Value.Length)
                throw Invalid($"Spline block {index}", "adaptive float record has an unexpected length.");
        }
        return (layout, payload);
    }
}
