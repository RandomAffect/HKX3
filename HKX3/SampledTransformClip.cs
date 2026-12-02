using System;

namespace HKX3;

/// \brief Stores editable transform samples on a fixed track and frame grid.
public sealed class SampledTransformClip
{
    private readonly TransformSample[,] _samples;

    /// \brief Creates a clip with every transform channel initially omitted.
    /// \param trackCount Number of transform tracks.
    /// \param frameCount Number of frames on the shared grid.
    /// \param frameDuration Uniform interval between frames, in seconds.
    /// \param duration Stored total clip duration, in seconds.
    /// \throws ArgumentOutOfRangeException Counts must be nonnegative and timing must be finite and nonnegative. Clips with multiple frames require a positive interval and a finite final timestamp.
    public SampledTransformClip(int trackCount, int frameCount, float frameDuration, float duration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trackCount);
        ArgumentOutOfRangeException.ThrowIfNegative(frameCount);

        if (!float.IsFinite(frameDuration) || frameDuration < 0f)
            throw new ArgumentOutOfRangeException(nameof(frameDuration), frameDuration, "Frame duration must be finite and nonnegative.");
        if (frameCount > 1 && (frameDuration == 0f || !float.IsFinite((frameCount - 1) * frameDuration)))
            throw new ArgumentOutOfRangeException(nameof(frameDuration), frameDuration, "Multiple frames require a positive interval and a finite final timestamp.");
        if (!float.IsFinite(duration) || duration < 0f)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Clip duration must be finite and nonnegative.");

        _samples = new TransformSample[trackCount, frameCount];
        FrameDuration = frameDuration;
        Duration = duration;
    }

    /// \brief Gets the number of transform tracks.
    public int TrackCount => _samples.GetLength(0);

    /// \brief Gets the number of frames in each track.
    public int FrameCount => _samples.GetLength(1);

    /// \brief Gets the uniform frame interval in seconds.
    public float FrameDuration { get; }

    /// \brief Gets the stored total clip duration in seconds.
    public float Duration { get; }

    /// \brief Returns the given zero-based frame's timestamp in seconds from the start of the clip.
    /// \throws ArgumentOutOfRangeException If the frame index is outside the grid.
    public float GetFrameTimestamp(int frameIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frameIndex, FrameCount);
        return frameIndex * FrameDuration;
    }

    /// \brief Gets or replaces a sample by its zero-based track and frame indices.
    /// \throws IndexOutOfRangeException If either index is outside the grid.
    public TransformSample this[int trackIndex, int frameIndex]
    {
        get => _samples[trackIndex, frameIndex];
        set => _samples[trackIndex, frameIndex] = value;
    }
}
