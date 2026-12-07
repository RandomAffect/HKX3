// SPDX-License-Identifier: GPL-3.0-or-later
// Timing and block traversal follow havok-formats 0.10.0, revision fa2697877d204b7680907bedcb7854db03389b65.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    private readonly record struct DenseSplineSample(Vector4 Translation, Vector4 Rotation, Vector4 Scale);

    /// \brief Compresses a dense interleaved animation into a detached Skyrim SE spline animation.
    /// \details Applies uniform transform tolerances and the default compression selectors.
    public static hkaSplineCompressedAnimation Compress(hkaInterleavedUncompressedAnimation source,
        int maxFramesPerBlock = 256, float translationTolerance = 0.001f, float rotationTolerance = 0.001f,
        float scaleTolerance = 0.001f)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateFitTolerance(translationTolerance, nameof(translationTolerance));
        ValidateFitTolerance(rotationTolerance, nameof(rotationTolerance));
        ValidateFitTolerance(scaleTolerance, nameof(scaleTolerance));
        return Compress(source, new SplineCompressionOptions
        {
            MaxFramesPerBlock = maxFramesPerBlock,
            DefaultTransformTrack = new SplineTrackCompressionOptions
            {
                TranslationTolerance = translationTolerance,
                RotationTolerance = rotationTolerance,
                ScaleTolerance = scaleTolerance
            }
        });
    }

    /// \brief Compresses dense transforms and up to one float track into a detached Skyrim SE spline animation.
    /// \details Samples are uniformly spaced and frame-major. Rotations are normalized and sign-aligned across their
    /// source tracks. The caller owns rebinding. Extracted motion remains a shared reference and annotations are copied.
    /// \throws ArgumentException The source grid, settings or participating components are invalid.
    /// \throws NotSupportedException A selector, degree, guard or float track count is unsupported for Skyrim output.
    public static hkaSplineCompressedAnimation Compress(hkaInterleavedUncompressedAnimation source,
        SplineCompressionOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        var extractedMotion = source.m_extractedMotion;
        var annotations = CopyCompressionAnnotations(source);
        var (layout, bytes) = CompressDense(source, options, skyrim: true);
        var animation = new hkaSplineCompressedAnimation
        {
            m_extractedMotion = extractedMotion,
            m_annotationTracks = annotations
        };
        animation.ApplySplinePayload(layout, bytes);
        return animation;
    }

    /// \brief Compresses a raw spline payload using the supplied quaternion components and upstream options.
    /// \details Layout describes the little-endian spline bytes. This entry point supports upstream degree two,
    /// THREECOMP40 with bias 2047, and an optional Elden Ring guard on eligible final blocks.
    public static (SplineRecordLayout Layout, ImmutableArray<byte> Payload) CompressPayload(
        hkaInterleavedUncompressedAnimation source, SplineCompressionOptions options) =>
        CompressDense(source, options, skyrim: false);

    private static (SplineRecordLayout Layout, ImmutableArray<byte> Payload) CompressDense(
        hkaInterleavedUncompressedAnimation source, SplineCompressionOptions options, bool skyrim)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        int maxFramesPerBlock = options.MaxFramesPerBlock;
        if (maxFramesPerBlock is < 2 or > 256)
            throw new ArgumentOutOfRangeException(nameof(maxFramesPerBlock), "Block capacity must be from 2 to 256 frames.");
        var flavor = options.Flavor;
        if (flavor is not (SplineCompressionFlavor.CompressAnim or SplineCompressionFlavor.Games))
            throw new ArgumentOutOfRangeException(nameof(options), "The spline arithmetic flavor is unsupported.");
        if (skyrim && options.EldenRingGuard)
            throw new NotSupportedException("The Elden Ring guard is supported on raw spline payloads only.");

        int trackCount = source.m_numberOfTransformTracks;
        int floatCount = source.m_numberOfFloatTracks;
        var transforms = source.m_transforms;
        var floats = source.m_floats;
        if (trackCount < 0 || floatCount < 0 || transforms is null || floats is null)
            throw new ArgumentException("The source must provide nonnegative track counts and both sample arrays.", nameof(source));
        if (floatCount > 1)
            throw new NotSupportedException("Dense spline compression supports at most one float track.");
        int sampleCount = transforms.Count;
        int floatSampleCount = floats.Count;
        int frameCount = trackCount == 0 ? floatSampleCount : sampleCount / trackCount;
        if (frameCount < 2 || checked(frameCount * trackCount) != sampleCount ||
            frameCount * floatCount != floatSampleCount)
            throw new ArgumentException("The source must contain at least two complete interleaved frames.", nameof(source));
        int intervals = frameCount - 1;
        if (intervals > 1 << 24)
            throw new ArgumentException("The number of frame intervals exceeds the exact binary32 integer range.", nameof(source));
        var settings = GetTransformSettings(options, trackCount, skyrim);
        var floatSettings = options.FloatTrack;
        if (floatCount != 0)
        {
            ArgumentNullException.ThrowIfNull(floatSettings);
            ValidateFitTolerance(floatSettings.Tolerance, nameof(floatSettings.Tolerance));
            ValidateFitDegree(floatSettings.Degree, skyrim);
        }

        float duration = source.m_duration;
        if (!(duration > 0f && float.IsFinite(duration)))
            throw new ArgumentException("The source duration must be positive and finite.", nameof(source));
        int stride = maxFramesPerBlock - 1;
        double wideInterval = (double)duration / intervals;
        float frameDuration = duration / intervals;
        float BlockSeconds(int blockIntervals) => flavor == SplineCompressionFlavor.Games
            ? frameDuration * blockIntervals : (float)(wideInterval * blockIntervals);
        float blockDuration = BlockSeconds(stride);
        float inverseBlockDuration = 1f / blockDuration;
        float knotFrequency = (1f / duration) * intervals;
        if (!(frameDuration > 0f && blockDuration > 0f && float.IsFinite(blockDuration) &&
              inverseBlockDuration > 0f && float.IsFinite(inverseBlockDuration) &&
              knotFrequency > 0f && float.IsFinite(knotFrequency)))
            throw new ArgumentException("The source timing cannot be represented on the spline frame grid.", nameof(source));

        int blockCount = SparseTransformClip.GetExpectedBlockCount(frameCount, maxFramesPerBlock);
        var template = new SplineRecordLayout(AnimationType.HK_SPLINE_COMPRESSED_ANIMATION, 0, trackCount, floatCount,
            frameCount, blockCount, maxFramesPerBlock, BitConverter.SingleToUInt32Bits(duration),
            BitConverter.SingleToUInt32Bits(frameDuration), BitConverter.SingleToUInt32Bits(blockDuration),
            BitConverter.SingleToUInt32Bits(inverseBlockDuration), checked((trackCount * 4 + floatCount + 3) & ~3),
            0, [], [], [], []);

        var samples = SnapshotCompressionSamples(transforms, sampleCount, trackCount, skyrim);
        var floatSamples = new float[floatSampleCount];
        for (int frame = 0; frame < floatSamples.Length; frame++)
        {
            float value = floats[frame];
            if (!float.IsFinite(value))
                throw new ArgumentException($"Frame {frame}, float track 0 contains a nonfinite value.", nameof(source));
            floatSamples[frame] = value;
        }
        var blocks = new SplineBlockRecord[blockCount];
        for (int block = 0; block < blockCount; block++)
        {
            int firstFrame = checked(block * stride);
            int frames = GetBlockFrameCount(template, block);
            float blockSpan = BlockSeconds(frames - 1);
            float[] times = GetCompressionTimes(frames, blockSpan, flavor);
            var translation = new Vector4[frames];
            var rotation = new Vector4[frames];
            var scale = new Vector4[frames];
            var tracks = ImmutableArray.CreateBuilder<SplineTransformTrackRecord>(trackCount);
            for (int track = 0; track < trackCount; track++)
            {
                for (int frame = 0; frame < frames; frame++)
                {
                    var sample = samples[checked((firstFrame + frame) * trackCount + track)];
                    translation[frame] = sample.Translation;
                    rotation[frame] = sample.Rotation;
                    scale[frame] = sample.Scale;
                }

                string context = $"Spline block {block}, track {track}";
                var fitted = FitAdaptiveTrack(translation, rotation, scale, times, knotFrequency, frames,
                    settings[track], flavor, context, validateRotationControls: skyrim);
                if (skyrim)
                {
                    var measurement = MeasureAdaptiveRotation(fitted.Rotation, rotation, context, fitted.Encoding.RotationQuantization);
                    if (!(measurement.MinimumRawNorm > 0d && double.IsFinite(measurement.MinimumRawNorm)))
                        throw Invalid(context, "packed rotation controls blend to a zero or nonfinite quaternion.");
                    if (!double.IsFinite(measurement.MaximumAngularErrorRadians))
                        throw Invalid(context, "packed rotation evaluates to a nonfinite orientation.");
                }
                tracks.Add(fitted);
            }
            ImmutableArray<byte> floatMasks = [];
            ImmutableArray<byte>? floatTail = null;
            if (floatCount != 0)
            {
                var (mask, bytes) = FitAdaptiveFloat(new ArraySegment<float>(floatSamples, firstFrame, frames), times,
                    knotFrequency, frames, floatSettings!, flavor, $"Spline block {block}, float track 0");
                floatMasks = [mask];
                floatTail = ImmutableArray.Create(bytes);
            }
            blocks[block] = new SplineBlockRecord(tracks.MoveToImmutable(), floatMasks, [], floatTail);
        }

        return PackAdaptiveBlocks(template, blocks, allowDegreeTwo: !skyrim, eldenRingGuard: options.EldenRingGuard);
    }

    private static SplineTrackCompressionOptions[] GetTransformSettings(SplineCompressionOptions options, int count, bool skyrim)
    {
        var configured = options.TransformTracks;
        if (configured is not null && configured.Count != count)
            throw new ArgumentException("Per-track spline options must match the source transform track count.", nameof(options));
        var result = new SplineTrackCompressionOptions[count];
        for (int index = 0; index < count; index++)
        {
            var track = configured is null ? options.DefaultTransformTrack : configured[index];
            if (track is null)
                throw new ArgumentException($"Spline options are missing for transform track {index}.", nameof(options));
            ValidateFitTolerance(track.TranslationTolerance, nameof(track.TranslationTolerance));
            ValidateFitTolerance(track.RotationTolerance, nameof(track.RotationTolerance));
            ValidateFitTolerance(track.ScaleTolerance, nameof(track.ScaleTolerance));
            ValidateFitDegree(track.TranslationDegree, skyrim);
            ValidateFitDegree(track.RotationDegree, skyrim);
            ValidateFitDegree(track.ScaleDegree, skyrim);
            if (track.TranslationQuantization is not (ScalarQuantization.BITS8 or ScalarQuantization.BITS16) ||
                track.ScaleQuantization is not (ScalarQuantization.BITS8 or ScalarQuantization.BITS16))
                throw new NotSupportedException($"Transform track {index} has an unsupported scalar quantizer.");
            if (track.RotationQuantization is not (RotationQuantization.THREECOMP40 or RotationQuantization.THREECOMP48 or
                RotationQuantization.UNCOMPRESSED))
                throw new NotSupportedException($"Transform track {index} has an unsupported rotation quantizer.");
            result[index] = track;
        }
        return result;
    }

    private static void ValidateFitTolerance(float value, string parameter)
    {
        if (!(value >= 0f && float.IsFinite(value)))
            throw new ArgumentOutOfRangeException(parameter, "Spline fit tolerance must be finite and nonnegative.");
    }

    private static void ValidateFitDegree(int degree, bool skyrim)
    {
        if (degree is < 1 or > 3)
            throw new ArgumentOutOfRangeException(nameof(degree), "Spline fit degree must be from 1 to 3.");
        if (skyrim && degree == 2)
            throw new NotSupportedException("Degree-two spline compression is supported on raw payloads only.");
    }

    /// \brief Generates fit parameters with the selected rounding and explicit endpoints.
    private static float[] GetCompressionTimes(int frames, float span, SplineCompressionFlavor flavor)
    {
        var times = new float[frames];
        int last = frames - 1;
        for (int frame = 1; frame < last; frame++)
            times[frame] = flavor == SplineCompressionFlavor.Games ? (float)frame / last * span
                : (float)((double)frame / last * span);
        times[last] = span;
        return times;
    }

    private static DenseSplineSample[] SnapshotCompressionSamples(IList<Matrix4x4> transforms, int count, int tracks, bool skyrim)
    {
        var samples = new DenseSplineSample[count];
        for (int index = 0; index < samples.Length; index++)
        {
            var stored = transforms[index];
            // QsTransform arrays store translation, rotation and scale in the first three rows.
            Vector4 translation = new(stored.M11, stored.M12, stored.M13, 0f);
            Vector4 rotation = new(stored.M21, stored.M22, stored.M23, stored.M24);
            Vector4 scale = new(stored.M31, stored.M32, stored.M33, 0f);
            if (!IsFiniteAdaptivePoint(translation) || !IsFiniteAdaptivePoint(rotation) || !IsFiniteAdaptivePoint(scale))
                throw new ArgumentException($"Frame {index / tracks}, track {index % tracks} contains a nonfinite transform.", "source");
            if (skyrim)
            {
                double length = Math.Sqrt(CompressionDot(rotation, rotation));
                if (length == 0d)
                    throw new ArgumentException($"Frame {index / tracks}, track {index % tracks} contains a zero rotation.", "source");
                rotation = new Vector4((float)(rotation.X / length), (float)(rotation.Y / length),
                    (float)(rotation.Z / length), (float)(rotation.W / length));
                if (index >= tracks && CompressionDot(samples[index - tracks].Rotation, rotation) < 0d)
                    rotation = -rotation;
            }
            samples[index] = new DenseSplineSample(translation, rotation, scale);
        }
        return samples;
    }

    private static double CompressionDot(Vector4 a, Vector4 b) =>
        (double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z + (double)a.W * b.W;

    private static List<hkaAnnotationTrack> CopyCompressionAnnotations(hkaAnimation source)
    {
        var tracks = source.m_annotationTracks;
        if (tracks is null)
            throw new ArgumentException("The source annotation array is missing.", nameof(source));
        var copy = new List<hkaAnnotationTrack>(tracks.Count);
        foreach (var track in tracks)
        {
            if (track?.m_annotations is not { } entries)
                throw new ArgumentException("A source annotation track or its annotation array is missing.", nameof(source));
            var annotations = new List<hkaAnnotationTrackAnnotation>(entries.Count);
            foreach (var entry in entries)
            {
                if (entry is null)
                    throw new ArgumentException("A source annotation entry is missing.", nameof(source));
                annotations.Add(new hkaAnnotationTrackAnnotation
                {
                    Signature = entry.Signature, m_time = entry.m_time, m_text = entry.m_text
                });
            }
            copy.Add(new hkaAnnotationTrack
            {
                Signature = track.Signature, m_trackName = track.m_trackName, m_annotations = annotations
            });
        }
        return copy;
    }
}
