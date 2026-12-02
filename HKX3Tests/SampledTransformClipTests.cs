using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SampledTransformClipTests
{
    [TestMethod]
    public void ResolvingAnOmittedSampleSuppliesIdentityWithoutMakingChannelsExplicit()
    {
        var clip = new SampledTransformClip(1, 1, 0f, 0f);
        TransformSample omitted = clip[0, 0];
        var explicitIdentity = new TransformSample(Vector3.Zero, Quaternion.Identity, Vector3.One);

        Assert.IsNull(omitted.Translation);
        Assert.IsNull(omitted.Rotation);
        Assert.IsNull(omitted.Scale);
        var pose = omitted.Resolve();
        Assert.AreEqual(Vector3.Zero, pose.Translation);
        Assert.AreEqual(Quaternion.Identity, pose.Rotation);
        Assert.AreEqual(Vector3.One, pose.Scale);

        clip[0, 0] = explicitIdentity;
        Assert.AreEqual(explicitIdentity, clip[0, 0]);
        Assert.AreNotEqual(omitted, clip[0, 0]);
        Assert.AreEqual(pose, clip[0, 0].Resolve());
        Assert.AreEqual(0f, clip.GetFrameTimestamp(0));
    }

    [TestMethod]
    public void ReplacingOneSamplePreservesOtherTracksAndFrames()
    {
        var clip = new SampledTransformClip(2, 3, 0.25f, 0.51f);
        var firstTrackSample = new TransformSample(Translation: new Vector3(1f, 2f, 3f));
        var secondTrackSample = new TransformSample(Rotation: new Quaternion(0f, 0f, 1f, 0f));
        var lastFrameSample = new TransformSample(Scale: new Vector3(1f, 2f, 3f));
        clip[0, 1] = firstTrackSample;
        clip[1, 1] = secondTrackSample;
        clip[0, 2] = lastFrameSample;

        clip[0, 1] = clip[0, 1] with { Scale = Vector3.One };

        Assert.AreEqual(firstTrackSample with { Scale = Vector3.One }, clip[0, 1]);
        Assert.AreEqual(secondTrackSample, clip[1, 1]);
        Assert.AreEqual(lastFrameSample, clip[0, 2]);
        Assert.AreEqual(default(TransformSample), clip[1, 0]);
        var pose = clip[1, 1].Resolve();
        Assert.AreEqual(Vector3.Zero, pose.Translation);
        Assert.AreEqual(new Quaternion(0f, 0f, 1f, 0f), pose.Rotation);
        Assert.AreEqual(Vector3.One, pose.Scale);
    }

    [TestMethod]
    public void FrameTimestampsUseTheFrameIntervalAndPreserveTheStoredDuration()
    {
        var clip = new SampledTransformClip(2, 3, 0.25f, 0.51f);

        Assert.AreEqual(2, clip.TrackCount);
        Assert.AreEqual(3, clip.FrameCount);
        Assert.AreEqual(0.25f, clip.FrameDuration);
        Assert.AreEqual(0.51f, clip.Duration);
        Assert.AreEqual(0f, clip.GetFrameTimestamp(0));
        Assert.AreEqual(0.25f, clip.GetFrameTimestamp(1));
        Assert.AreEqual(0.5f, clip.GetFrameTimestamp(2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clip.GetFrameTimestamp(-1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clip.GetFrameTimestamp(3));
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(2, 0)]
    [DataRow(1, -1)]
    [DataRow(0, 3)]
    public void IndexerRejectsAnIndexOutsideItsDimension(int trackIndex, int frameIndex)
    {
        var clip = new SampledTransformClip(2, 3, 0.25f, 0.5f);

        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = clip[trackIndex, frameIndex]);
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => clip[trackIndex, frameIndex] = default);
    }

    [TestMethod]
    public void ZeroTracksAndZeroFramesAreSupportedIndependently()
    {
        var noTracks = new SampledTransformClip(0, 2, 0.25f, 0.25f);
        var noFrames = new SampledTransformClip(2, 0, 0f, 0f);

        Assert.AreEqual(0, noTracks.TrackCount);
        Assert.AreEqual(0.25f, noTracks.GetFrameTimestamp(1));
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = noTracks[0, 0]);
        Assert.AreEqual(0, noFrames.FrameCount);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => noFrames.GetFrameTimestamp(0));
        Assert.ThrowsExactly<IndexOutOfRangeException>(() => _ = noFrames[0, 0]);
    }

    [TestMethod]
    [DataRow(-1, 1, 0f, 0f)]
    [DataRow(1, -1, 0f, 0f)]
    [DataRow(1, 1, -0.25f, 0f)]
    [DataRow(1, 1, float.NaN, 0f)]
    [DataRow(1, 1, float.PositiveInfinity, 0f)]
    [DataRow(1, 1, 0f, -0.25f)]
    [DataRow(1, 1, 0f, float.NaN)]
    [DataRow(1, 1, 0f, float.PositiveInfinity)]
    [DataRow(1, 2, 0f, 0f)]
    [DataRow(1, 3, float.MaxValue, 0f)]
    public void ConstructorRejectsInvalidCountsAndTiming(int tracks, int frames, float frameDuration, float duration)
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            new SampledTransformClip(tracks, frames, frameDuration, duration));
    }
}
