# Feature - Skyrim SE Spline Transform Codec

## Scope

Add an opt-in decoder and encoder for editable transform samples on HKX3’s existing `hkaSplineCompressedAnimation` model. HKX3 already carries the compressed bytes, timing, mask size, and offset arrays through binary HKX and HKX3 XML. The design targets 64-bit little-endian Skyrim Special Edition (SE) packfiles and uses 40-bit rotation output as the baseline shared with the PyNifly release. [HKX3 spline model](../HKX3/HKX/hkaSplineCompressedAnimation.cs) · [Implementation reference](pynifly-skyrim-se-implementation-reference.md#spline-transform-codec) · [Release encoder call](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_skyrim.py#L775-L777)

## Implementation tasks in priority order

1. **Define the sampled API.** Provide the editable samples and fixed timing grid from the [sampled API](#sampled-api). Both codec operations use this model when processing animation objects from binary HKX or HKX3 XML. [Sample type](../HKX3/TransformSample.cs) · [Sampled clip](../HKX3/SampledTransformClip.cs)
2. **Decode and validate blocks.** Use the stored mask size and block offsets, including the float-mask bytes in the mask region. Bound transform reads to each block and to the block-relative float start where available. Decode identity, constant, and spline channels, with 8- and 16-bit scalars and 32-, 40-, 48-bit, and uncompressed rotations. Evaluate at integer frames, normalize sampled quaternions, and emit each shared boundary frame once. Report malformed offsets, knots, truncated data, and unsupported active quantizers with block and track context. [PyNifly decoder](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L447-L644)
3. **Encode transform samples.** Normalize and sign-align quaternions before classifying channels as identity, constant, or varying. For varying channels, use clamped degree-one splines with one control point at each integer frame, so the samples provide the control points directly. Quantize translation and scale to 16 bits and rotation to 40 bits. Derive overlapping block windows, timing, padding, and offsets from the samples. Stage the complete payload and metadata before applying them to the existing object. [Reference block encoder](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L1913-L2168)
4. **Preserve float data during transform edits.** All seven bundled SE spline clips examined contain float tracks. For edits on the same frame grid and with compatible block windows, copy each block’s existing float masks and payload, then recalculate the block-relative float offsets and padding. When float tracks are present, reject changes to their sampling layout before modifying the animation. Reject rewriting nonempty seek tables until their offsets can be rebuilt safely. [SE payload layout](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_skyrim.py#L1065-L1084)
5. **Verify interoperability and fidelity.** Add hand-specified MSTest fixtures for quantizers, nonuniform scale, quaternion sign flips, malformed input, and the 256-to-257-frame transition. Compare native clips and HKX3 output with pinned PyNifly using actual 64-bit SE packfiles. Inspect the masks and offsets independently and assert translation and scale error, sign-independent angular error, exact float preservation, rejection before mutation, and byte-for-byte conversion of untouched files. [Reference fixture tests](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/tests/anim_tests.py#L1006) · [HKX3 test commands](../README.md#run-the-tests)

## Sampled API

`SampledTransformClip` is the common editing type for animation codecs. Each sample can independently omit XYZ translation, XYZW rotation, and XYZ scale.

```csharp
using System.Numerics;

namespace HKX3;

public readonly record struct TransformSample(
    Vector3? Translation = null,
    Quaternion? Rotation = null,
    Vector3? Scale = null)
{
    public (Vector3 Translation, Quaternion Rotation, Vector3 Scale) Resolve();
}

public sealed class SampledTransformClip
{
    public SampledTransformClip(
        int trackCount,
        int frameCount,
        float frameDuration,
        float duration);

    public int TrackCount { get; }
    public int FrameCount { get; }
    public float FrameDuration { get; }
    public float Duration { get; }

    public float GetFrameTimestamp(int frameIndex);

    public TransformSample this[int trackIndex, int frameIndex] { get; set; }
}

public static class SplineTransformCodec
{
    public static SampledTransformClip Decode(
        hkaSplineCompressedAnimation animation);

    public static void EncodeInto(
        hkaSplineCompressedAnimation animation,
        SampledTransformClip samples);
}
```

- **Samples.** The indexer gets or replaces one sample using zero-based track and frame indices. A new clip starts with all channels omitted. `null` marks an omitted channel, and a supplied identity value remains explicit in memory. A channel omitted throughout a track is `null` in every sample. `Resolve()` supplies `(0, 0, 0)` for omitted translation, `(0, 0, 0, 1)` for omitted XYZW rotation, and `(1, 1, 1)` for omitted scale.
- **Timing.** Counts and timing are fixed at construction. Counts and times must be nonnegative, and times must be finite. Clips with more than one frame require a positive frame interval and a finite final timestamp. `frameDuration` (`FrameDuration`) is the uniform interval between consecutive frames, in seconds. `duration` (`Duration`) is the stored total clip duration, in seconds. `GetFrameTimestamp(frameIndex)` returns `frameIndex * FrameDuration` seconds from the start of the clip. It throws `ArgumentOutOfRangeException` when `frameIndex` is negative or greater than or equal to `FrameCount`.
- **Decode.** `Decode` returns an editable copy in the original track order. An entirely omitted channel is `null` at each affected frame. When a translation or scale channel supplies only some axes, the decoder fills in its omitted axes with their identity values. Edits take effect on the animation object when the caller encodes them.
- **Encode.** `EncodeInto` requires the target's original track count and frame grid. A spline block can omit a channel when every sample in the block omits it. When a block mixes omitted and supplied values, missing samples contribute identity values. Encoding validates and stages the payload before updating the same animation instance, preserving bindings, annotations, and extracted motion. Failure leaves the animation untouched. [HKX3 binding model](../HKX3/HKX/hkaAnimationBinding.cs)

Binary and XML deserialization populate the spline object’s stored fields. Callers can read its counts, timing, format, and immutable payload and offset arrays. The format discriminator, duration, and both track-count setters are internal on the shared `hkaAnimation` base class. The spline encoder will publish the complete layout and payload together through an internal update on the existing object. [Spline storage](../HKX3/HKX/hkaSplineCompressedAnimation.cs) · [Animation header](../HKX3/HKX/hkaAnimation.cs)

```csharp
var samples = SplineTransformCodec.Decode(animation);

// Omit scale on one sample.
samples[track, frame] = samples[track, frame] with { Scale = null };

var pose = samples[track, frame].Resolve();
float timestampSeconds = samples.GetFrameTimestamp(frame);
SplineTransformCodec.EncodeInto(animation, samples);
```

## PyNifly reference limitations

Use the pinned release (`ac3c145`) and main (`e1caf11`) as interoperability references. Establish expected behavior with hand-packed fixtures and native SE payloads. If the readers disagree, check the stored bytes and independently calculated samples before deciding which behavior HKX3 should implement.

- **Rotation format dispatch.** Audited main falls back to the 40-bit reader for unimplemented rotation IDs. HKX3 labels IDs `3` and `4` as `THREECOMP24` and `STRAIGHT16`. Reject unsupported active IDs because consuming five bytes for one of these formats can shift later reads. [PyNifly dispatch](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L323-L335) · [HKX3 quantization enum](../HKX3/HKX/Enums/RotationQuantization.cs)
- **Mask size on XML input.** PyNifly’s XML path omits `maskAndQuantizationSize` when calling the decoder. Its default allows four bytes per transform track, so mixed clips can start decoding inside the float masks. Pass the stored mask size through both HKX3 input paths. [XML decoder call](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L1266-L1273) · [Mask-size default](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L447-L461)
- **Rotation precision inference.** The main revision’s precision helper checks mask byte `+1`, which holds translation flags. Rotation flags live at `+2`, so the helper can miss active rotation-only tracks. Verify per-track formats from the actual mask bytes, including a rotation-only fixture. [Mask layout](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L405-L411) · [Precision helper](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L942-L951)
- **SE precision test coverage.** The upstream Skyrim branch of `TEST_SPLINE_ROTATION_BITS` uses the writer’s default `ptr_size=4`, which writes Skyrim LE. Set `ptr_size=8` when generating SE reference output and verify the pointer-width byte. [Precision test](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/tests/anim_tests.py#L1392-L1397) · [Writer signature](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_skyrim.py#L1173-L1184)

## Design evidence

The existing `check-hkx` build reported zero findings on the single-block `1hm_staggerbacksmallest.hkx` and multi-block `sneakmtidle.hkx`. An in-memory PyNifly probe preserved every float sample after relocating the float payloads in `idlebook_onepage.hkx` and `sneakmtidle.hkx`. The probes establish a baseline for the implementation checks above.
