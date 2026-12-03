using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief Stores editable sparse transform samples in the source block windows.
public sealed class SampledTransformClip
{
    private readonly Dictionary<(int BlockIndex, int TrackIndex, int LocalFrameIndex), TransformSample> _samples = new();

    /// \brief Creates a single-window clip with every transform channel initially omitted.
    /// \param trackCount Number of transform tracks.
    /// \param frameCount Number of frames on the shared grid.
    /// \param frameDuration Uniform interval between frames, in seconds.
    /// \param duration Stored total clip duration, in seconds.
    /// \throws ArgumentOutOfRangeException Counts must be nonnegative and timing must be finite and nonnegative. Clips with multiple frames require a positive interval and a finite final timestamp.
    public SampledTransformClip(int trackCount, int frameCount, float frameDuration, float duration)
        : this(trackCount, frameCount, frameCount > 0 ? 1 : 0, frameCount, frameDuration, duration)
    {
    }

    /// \brief Creates a sparse clip whose adjacent block windows share one frame.
    /// \param trackCount Number of transform tracks.
    /// \param frameCount Number of distinct global frames.
    /// \param blockCount Number of block windows that cover the global frames.
    /// \param maxFramesPerBlock Capacity of each block, including the shared frame.
    /// \param frameDuration Uniform interval between frames, in seconds.
    /// \param duration Stored total clip duration, in seconds.
    /// \throws ArgumentOutOfRangeException If counts or timing cannot describe a valid grid.
    public SampledTransformClip(int trackCount, int frameCount, int blockCount, int maxFramesPerBlock,
        float frameDuration, float duration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trackCount);
        ArgumentOutOfRangeException.ThrowIfNegative(frameCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFramesPerBlock, Math.Min(frameCount, 2));
        if (blockCount != GetExpectedBlockCount(frameCount, maxFramesPerBlock))
            throw new ArgumentOutOfRangeException(nameof(blockCount), blockCount, "Block windows must cover the clip with one shared frame at each boundary.");

        if (!float.IsFinite(frameDuration) || frameDuration < 0f)
            throw new ArgumentOutOfRangeException(nameof(frameDuration), frameDuration, "Frame duration must be finite and nonnegative.");
        if (frameCount > 1 && (frameDuration == 0f || !float.IsFinite((frameCount - 1) * frameDuration)))
            throw new ArgumentOutOfRangeException(nameof(frameDuration), frameDuration, "Multiple frames require a positive interval and a finite final timestamp.");
        if (!float.IsFinite(duration) || duration < 0f)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Clip duration must be finite and nonnegative.");

        TrackCount = trackCount;
        FrameCount = frameCount;
        BlockCount = blockCount;
        MaxFramesPerBlock = maxFramesPerBlock;
        FrameDuration = frameDuration;
        Duration = duration;
    }

    /// \brief Gets the number of transform tracks.
    public int TrackCount { get; }

    /// \brief Gets the number of global frames, counting shared block boundaries once.
    public int FrameCount { get; }

    /// \brief Gets the number of source block windows.
    public int BlockCount { get; }

    /// \brief Gets the frame capacity of a block, including its shared boundary frame.
    public int MaxFramesPerBlock { get; }

    /// \brief Gets the uniform frame interval in seconds.
    public float FrameDuration { get; }

    /// \brief Gets the stored total clip duration in seconds.
    public float Duration { get; }

    /// \brief Enumerates samples that have at least one explicit channel.
    internal IEnumerable<KeyValuePair<(int BlockIndex, int TrackIndex, int LocalFrameIndex), TransformSample>> Entries => _samples;

    /// \brief Calculates the required windows for a nonnegative frame count and a suitable capacity.
    internal static int GetExpectedBlockCount(int frameCount, int maxFramesPerBlock) =>
        frameCount < 2 ? frameCount : 1 + (frameCount - 2) / (maxFramesPerBlock - 1);

    /// \brief Returns a block's frame count in a validated grid.
    internal static int GetBlockFrameCount(int frameCount, int maxFramesPerBlock, int blockIndex) =>
        Math.Min(maxFramesPerBlock, frameCount - blockIndex * (maxFramesPerBlock - 1));

    /// \brief Returns the number of frames available in the given block.
    /// \throws ArgumentOutOfRangeException If the block index is outside the grid.
    public int GetBlockFrameCount(int blockIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(blockIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(blockIndex, BlockCount);
        return GetBlockFrameCount(FrameCount, MaxFramesPerBlock, blockIndex);
    }

    /// \brief Returns the given zero-based frame's timestamp in seconds from the start of the clip.
    /// \throws ArgumentOutOfRangeException If the frame index is outside the grid.
    public float GetFrameTimestamp(int frameIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frameIndex, FrameCount);
        return frameIndex * FrameDuration;
    }

    /// \brief Returns the timestamp of a block-local frame in seconds from the start of the clip.
    /// \throws ArgumentOutOfRangeException If either index is outside the grid.
    public float GetFrameTimestamp(int blockIndex, int localFrameIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(localFrameIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(localFrameIndex, GetBlockFrameCount(blockIndex));
        return (blockIndex * (MaxFramesPerBlock - 1) + localFrameIndex) * FrameDuration;
    }

    /// \brief Gets or replaces a sample by its zero-based block, track, and block-local frame indices.
    /// \details Assigning an all-omitted sample removes the entry. A missing entry returns an all-omitted sample.
    /// \throws IndexOutOfRangeException If any index is outside the grid.
    public TransformSample this[int blockIndex, int trackIndex, int localFrameIndex]
    {
        get => _samples.GetValueOrDefault(SampleKey(blockIndex, trackIndex, localFrameIndex));
        set
        {
            var key = SampleKey(blockIndex, trackIndex, localFrameIndex);
            if (value == default)
                _samples.Remove(key);
            else
                _samples[key] = value;
        }
    }

    /// \brief Gets or replaces a sample by its zero-based track and global frame indices.
    /// \details A shared frame addresses the earlier block. Use the block-local indexer to access both sides.
    /// \throws IndexOutOfRangeException If either index is outside the grid.
    public TransformSample this[int trackIndex, int frameIndex]
    {
        get
        {
            var key = GlobalSampleKey(trackIndex, frameIndex);
            return this[key.BlockIndex, trackIndex, key.LocalFrameIndex];
        }
        set
        {
            var key = GlobalSampleKey(trackIndex, frameIndex);
            this[key.BlockIndex, trackIndex, key.LocalFrameIndex] = value;
        }
    }

    private (int BlockIndex, int TrackIndex, int LocalFrameIndex) SampleKey(int blockIndex, int trackIndex, int localFrameIndex)
    {
        if ((uint)blockIndex >= (uint)BlockCount || (uint)trackIndex >= (uint)TrackCount ||
            (uint)localFrameIndex >= (uint)GetBlockFrameCount(FrameCount, MaxFramesPerBlock, blockIndex))
            throw new IndexOutOfRangeException("The block, track, or local frame is outside the sampled transform grid.");
        return (blockIndex, trackIndex, localFrameIndex);
    }

    private (int BlockIndex, int LocalFrameIndex) GlobalSampleKey(int trackIndex, int frameIndex)
    {
        if ((uint)trackIndex >= (uint)TrackCount || (uint)frameIndex >= (uint)FrameCount)
            throw new IndexOutOfRangeException("The track or frame is outside the sampled transform grid.");
        int blockIndex = frameIndex == 0 || BlockCount == 1 ? 0 : (frameIndex - 1) / (MaxFramesPerBlock - 1);
        return (blockIndex, frameIndex - blockIndex * (MaxFramesPerBlock - 1));
    }
}
