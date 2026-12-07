using System;
using System.Collections.Immutable;

namespace HKX3;

/// \brief Detached snapshot of an animation's spline layout and block records.
internal sealed record SplineRecordSet(
    SplineRecordLayout Layout,
    ImmutableArray<SplineBlockRecord> Blocks);

/// \brief Stored layout and timing fields required to replay a spline payload.
/// \details Block offsets address the payload. Float block offsets address their own blocks. Fields ending in Bits retain the original binary32 encoding.
internal sealed record SplineRecordLayout(
    AnimationType Format, int Endian,
    int TransformTrackCount, int FloatTrackCount,
    int FrameCount, int BlockCount, int MaxFramesPerBlock,
    uint DurationBits, uint FrameDurationBits,
    uint BlockDurationBits, uint BlockInverseDurationBits,
    int MaskAndQuantizationSize, int ByteCount,
    ImmutableArray<uint> BlockOffsets,
    ImmutableArray<uint> FloatBlockOffsets,
    ImmutableArray<uint> TransformOffsets,
    ImmutableArray<uint> FloatOffsets);

/// \brief Transform records and preserved bytes for one block, in stored track order.
/// \details FloatTail is null when there is no float block offset and empty when the offset points to the block end.
internal sealed record SplineBlockRecord(
    ImmutableArray<SplineTransformTrackRecord> TransformTracks,
    ImmutableArray<byte> FloatMasks,
    ImmutableArray<SplinePadding> Padding,
    ImmutableArray<byte>? FloatTail);

/// \brief Preserved bytes beginning at a block-relative byte offset.
internal readonly record struct SplinePadding(int Offset, ImmutableArray<byte> Bytes);

/// \brief Mask and channels for one transform track. Null channels represent omission.
internal sealed record SplineTransformTrackRecord(
    SplineTrackEncoding Encoding,
    SplineScalarChannelRecord? Translation,
    SplineRotationRecord? Rotation,
    SplineScalarChannelRecord? Scale);

/// \brief Authoritative selectors and flags packed into the four-byte transform mask.
internal readonly record struct SplineTrackEncoding(
    ScalarQuantization TranslationQuantization,
    RotationQuantization RotationQuantization,
    ScalarQuantization ScaleQuantization,
    SplineScalarFlags TranslationFlags,
    SplineRotationFlags RotationFlags,
    SplineScalarFlags ScaleFlags);

/// \brief Scalar component flags, including the two uninterpreted bits.
[Flags]
internal enum SplineScalarFlags : byte
{
    NONE = 0,
    CONSTANT_X = 1 << 0,
    CONSTANT_Y = 1 << 1,
    CONSTANT_Z = 1 << 2,
    BIT_THREE = 1 << 3,
    SPLINE_X = 1 << 4,
    SPLINE_Y = 1 << 5,
    SPLINE_Z = 1 << 6,
    BIT_SEVEN = 1 << 7,
}

/// \brief Quaternion mask flags. Any spline flag selects a quaternion spline.
[Flags]
internal enum SplineRotationFlags : byte
{
    NONE = 0,
    CONSTANT_X = 1 << 0,
    CONSTANT_Y = 1 << 1,
    CONSTANT_Z = 1 << 2,
    CONSTANT_W = 1 << 3,
    SPLINE_X = 1 << 4,
    SPLINE_Y = 1 << 5,
    SPLINE_Z = 1 << 6,
    SPLINE_W = 1 << 7,
}

/// \brief Spline degree and complete sequence of block-local knots, including repetitions.
internal sealed record SplineKnotVector(byte Degree, ImmutableArray<byte> Knots);

/// \brief Present scalar axes and the knot vector shared by any quantized axes.
internal sealed record SplineScalarChannelRecord(
    SplineScalarAxisRecord? X, SplineScalarAxisRecord? Y, SplineScalarAxisRecord? Z,
    SplineKnotVector? KnotVector);

/// \brief Stored representation of one present scalar axis.
internal abstract record SplineScalarAxisRecord;

/// \brief Constant scalar value represented by its original binary32 bits.
internal sealed record SplineConstantAxis(uint ValueBits) : SplineScalarAxisRecord;

/// \brief A varying scalar axis with stored bounds and unsigned integer control codes.
internal sealed record SplineQuantizedAxis(
    uint MinBits, uint MaxBits, ImmutableArray<ushort> Codes) : SplineScalarAxisRecord;

/// \brief Quaternion codes concatenated in stored byte order, with knots for a varying rotation.
internal sealed record SplineRotationRecord(
    SplineKnotVector? KnotVector, ImmutableArray<byte> Codes);
