using System.Collections.Generic;

namespace HKX3;

/// \brief Selects the upstream arithmetic and quaternion tie rules used during compression.
internal enum SplineCompressionFlavor
{
    /// \brief Uses the Havok 2010.2 CompressAnim arithmetic reconstruction with selected wider intermediates.
    CompressAnim,
    /// \brief Uses the game encoder's binary32 arithmetic.
    Games
}

/// \brief Compression parameters for a dense transform track.
/// \details Tolerances apply before packing. The rotation tolerance uses four-component quaternion distance.
internal sealed record SplineTrackCompressionOptions
{
    public float TranslationTolerance { get; init; } = 0.001f;
    public float RotationTolerance { get; init; } = 0.001f;
    public float ScaleTolerance { get; init; } = 0.001f;
    public int TranslationDegree { get; init; } = 3;
    public int RotationDegree { get; init; } = 3;
    public int ScaleDegree { get; init; } = 3;
    public ScalarQuantization TranslationQuantization { get; init; } = ScalarQuantization.BITS16;
    public RotationQuantization RotationQuantization { get; init; } = RotationQuantization.THREECOMP48;
    public ScalarQuantization ScaleQuantization { get; init; } = ScalarQuantization.BITS16;
}

/// \brief Compression parameters for the optional float track, stored as binary32 or a 16-bit spline.
internal sealed record SplineFloatCompressionOptions
{
    public float Tolerance { get; init; } = 0.001f;
    public int Degree { get; init; } = 3;
}

/// \brief Options for adaptive compression of a dense interleaved clip.
internal sealed record SplineCompressionOptions
{
    public SplineCompressionFlavor Flavor { get; init; } = SplineCompressionFlavor.CompressAnim;

    /// \brief The capacity from 2 through 256, including the frame shared by adjacent blocks.
    public int MaxFramesPerBlock { get; init; } = 256;

    /// \brief Parameters applied uniformly when TransformTracks is null.
    public SplineTrackCompressionOptions DefaultTransformTrack { get; init; } = new();

    /// \brief Optional per-track settings with one entry for every transform track, in source order.
    public IReadOnlyList<SplineTrackCompressionOptions>? TransformTracks { get; init; }

    public SplineFloatCompressionOptions FloatTrack { get; init; } = new();

    /// \brief Requests the optional final guard for an eligible raw parity payload.
    public bool EldenRingGuard { get; init; }
}
