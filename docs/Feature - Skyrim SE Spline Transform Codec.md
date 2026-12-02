# Feature - Skyrim SE Spline Transform Codec

## Scope

Add a lossless structured HKX3 XML representation of `hkaSplineCompressedAnimation` and an exact XML representation of sparse `SampledTransformClip` data. The first unpacks the stored splines into fields suitable for exact binary replay. The second uses only sample times identified by the source channels in each block. Both target 64-bit little-endian Skyrim Special Edition (SE) animations. Existing HKX3 reads and writes the stored spline payload and metadata. The structured representation, sparse sample model, and codec operations below are implementation requirements. [HKX3 spline model](../HKX3/HKX/hkaSplineCompressedAnimation.cs) · [Implementation reference](pynifly-skyrim-se-implementation-reference.md#spline-transform-codec)

## Implementation tasks in priority order

1. **Unpack and replay spline records.** Read and write per-block transform records and their original encoding fields according to the [structured XML contract](#structured-spline-xml). Bound reads by the stored mask size, block offsets, and float starts. Support identity and constant channels, degree-one and degree-three splines, 8- and 16-bit scalar controls, and 32-, 40-, 48-bit, and uncompressed rotations. Report unsupported active quantizers, malformed knots, invalid offsets, or truncated data with block and track context. [PyNifly decoder](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L447-L644)
2. **Evaluate and persist sparse samples.** Decode values at the source times described in the [sampled API](#sampled-api). Preserve the explicit times, channel presence, and value bits through the [sampled XML reader and writer](#sampled-transform-xml). [Sample type](../HKX3/TransformSample.cs) · [Current sampled clip](../HKX3/SampledTransformClip.cs)
3. **Apply edits explicitly.** Pack edited spline controls directly and fit changed sample channels at their explicit times. Preserve float data on the original block windows and rebuild verified seek tables when repacking. Stage all changes before updating the existing animation. [Editing and repacking](#editing-and-repacking)
4. **Verify both exact paths and edited output.** Check bit preservation for samples and structured splines, and compare untouched native packfiles byte for byte across both XML export formats. Measure the actual transform errors after editing and verify float data and regenerated offsets independently. [Acceptance checks](#acceptance-checks)

## Round-trip guarantees

| Route | Required equality |
| --- | --- |
| HKX → structured spline XML → HKX | Exact spline header fields, masks, control codes, float bytes, offsets, and padding. For an untouched supported packfile, the entire HKX and its ID sidecar must match under the existing lossless conversion rules. |
| Structured spline XML → HKX → structured spline XML | The same spline records and stored fields in canonical XML order. Use the ID sidecar across the binary step to preserve object IDs. |
| `SampledTransformClip` → sampled XML → `SampledTransformClip` | Exact block and clip metadata, sparse block-local sample times, nullable channel presence, and all component bits. The XML writer emits canonical block, track, and local frame order. |
| Edited samples or curve controls → HKX | Preserve the unaffected data required by the edit contract. Check the changed motion with stated translation, rotation, and scale error bounds. |

## Structured spline XML

For supported spline payloads, the structured export replaces the byte text inside `<hkparam name="data">` with one `splineBlocks` child in `urn:hkx3:spline`. Version 1 uses `version="1"` and a required `byteCount` for the original data array length. Retain the object's UUID, class, signature, base animation parameters, and all other stored spline parameters. Write the original values of the layout and timing fields, and preserve the exact order and contents of the offset arrays, including empty arrays. Route this through the packfile XML reader and writer used by both converters. Keep accepting legacy byte-text XML and provide packed export for objects outside the structured codec's support. A requested structured export fails if any spline it encounters cannot be represented exactly. Legacy readers reject the child because the byte-array reader requires text content. [Object XML I/O](../HKX3/HKX/hkaSplineCompressedAnimation.cs#L128-L161) · [Legacy byte-array reader](../HKX3/XMLDeserializer.cs#L812-L823)

Each block has a required zero-based `index` and each `transformTrack` has a required zero-based `index`. Require a complete sequence of blocks and transform tracks in stored order, including tracks with every channel omitted. Each track's `mask` carries its four original bytes, including inactive quantizer bits. The mask determines each channel or axis's stored state. Translation and scale list their present axes in XYZ order as `axis` elements with `name="x"`, `"y"`, or `"z"`. A constant axis carries one binary32 `value`. Varying axes share their channel's `degree` and full `knots` sequence and carry their own binary32 `min` and `max` and unsigned integer `codes`. The length of each code list determines the control count, which must agree across the varying axes. Interleave the axis codes per control point when packing. Omitted axes have no element. Preserve every repeated knot and both block records at a shared frame.

A present `rotation` channel has a `codes` list with one fixed-width hex token per stored quaternion in original byte order. A constant rotation has one code. A spline rotation also has `degree` and all `knots`. The mask sets the token width at 4, 5, 6, or 16 bytes for the supported encodings. An omitted transform channel has no channel element. Use the [binary32 text rules](#binary32-text) for scalar constants and bounds. The stored codes and masks are authoritative. Dequantized floats are a view computed from these fields for evaluation or editing.

Write each block's original `floatMasks` when it has float tracks. When a recorded float start is present, require a `floatTail` with the exact bytes from that start to the end of the block, including trailing padding. Use an empty element for a zero-length tail. If the float block offset array is empty, require zero float tracks and capture any trailing bytes as padding. Capture the other skipped bytes, including mask alignment, record alignment, and any unmodeled gaps in the block, as `padding` elements with block-relative `offset` attributes. Write the block's tracks first, then its float masks, its padding in increasing offset order, and its float tail. Write byte sequences as two-digit hex tokens. Use the original block starts and `byteCount` to recover the exact extent of each block. The structured format requires the first block to start at byte zero when blocks are present.

This fragment illustrates a one-track two-frame block with a 16-bit translation X spline and no float tracks. Its mask region is four bytes, its float start is 24, and its eight-byte `floatTail` is the stored trailing padding.

```xml
<hkparam name="data">
  <splineBlocks xmlns="urn:hkx3:spline" version="1" byteCount="32">
    <block index="0">
      <transformTrack index="0" mask="05 10 00 00">
        <translation degree="1" knots="0 0 1 1">
          <axis name="x" min="0" max="1">
            <codes>0 65535</codes>
          </axis>
        </translation>
      </transformTrack>
      <padding offset="11">00</padding>
      <floatTail>00 00 00 00 00 00 00 00</floatTail>
    </block>
  </splineBlocks>
</hkparam>
```

On import, parse and validate the complete record set into temporary storage and replay the stored records directly from their authoritative codes. Every byte must be covered exactly once by a record or preserved bytes. Check the declared offsets, counts, lengths, masks, quantizer widths, and knot order and domain before committing. Reject mixed raw byte text and structured children, unrecognized versions, and conflicting, overlapping, missing, or truncated records. Replay preserves the stored seek entries verbatim. Apply the existing packfile layout and source-byte checks for whole-file fidelity. Commit to the existing `hkaSplineCompressedAnimation` instance after validation, preserving UUIDs, bindings, annotations, and extracted motion. Object ID normalization changes IDs and references while preserving the structured payload. [Layout metadata](../HKX3/PackFileLayoutXml.cs) · [Binary layout check](../HKX3/PackFileSerializer.cs#L261-L268) · [ID normalization](../HKX3/Utils/Util.cs#L191-L201)

## Sampled transform XML

Read and write a standalone `sampledTransformClip` root in `urn:hkx3:spline` with `version="1"` and required `trackCount`, `frameCount`, `blockCount`, `maxFramesPerBlock`, `frameDuration`, and `duration` attributes. Store the frame interval and duration independently, in seconds. Nest `sample` elements under their `block` and `track` elements. Block and track `index` values and each sample's block-local `frame` are zero-based. Each sample has at least one of `translation`, `rotation`, and `scale`, with XYZ, XYZW, and XYZ tuples respectively. A missing channel means there is no explicit sample for that channel at that time. Write a supplied identity tuple explicitly. Omit blocks, tracks, and times with no samples. Source counts retain their extent.

```xml
<sampledTransformClip xmlns="urn:hkx3:spline" version="1" trackCount="2"
                      frameCount="5" blockCount="1" maxFramesPerBlock="256"
                      frameDuration="0.25" duration="1.01">
  <block index="0">
    <track index="0">
      <sample frame="0" translation="(0 0 0)" rotation="(0 0 0 1)" />
      <sample frame="2" rotation="(0 0 0.1 0.9949874)" />
      <sample frame="4" rotation="(0 0 0.2 0.9797959)" />
    </track>
  </block>
</sampledTransformClip>
```

Import directly into a `SampledTransformClip` using only the supplied samples. Reject duplicate or out-of-range indices, unknown fields and versions, inconsistent block metadata, and tuples with incorrect arity. Preserve quaternion components and sign exactly as supplied, including nonunit values. XML I/O preserves the stored values without filling gaps. Applying samples to a spline animation requires an explicit `EncodeInto` call.

### Binary32 text

Use invariant, round-trip decimal text for finite values, preserving the sign of zero. Use `Infinity` and `-Infinity` where a component can be infinite, and `NaN:XXXXXXXX` with eight hex digits of the source bits for a NaN. Reuse the HKX3 float codec and verify the round trip by comparing component bits. Sample components support all binary32 values that the model can hold. Timing follows the clip constructor's finite-value rules. [XML float writer](../HKX3/XMLSerializer.cs#L233-L255) · [XML float reader](../HKX3/XMLDeserializer.cs#L623-L642)

## Editing and repacking

- **Curve edits.** Edit a quantized control code directly for a fixed-layout change, or expose an explicit control-point operation on the owning spline channel. The operation works in floating point, preserves the degree and knots for a control-value edit, and quantizes only affected channels. If an edit requires a new scalar range, recompute that axis's bounds and requantize all its controls together. Replay untouched records directly. Any change in record sizes requires repacking and rebuilding block-relative offsets and alignment before writing structured XML again. The structured XML importer requires a complete, consistent payload layout.
- **Sample edits.** `EncodeInto` compares the supplied clip to the target's decoded samples using explicit times, component bits, and channel presence. Applying an identical clip is a no-op. For a changed channel, use its supplied times and values, normalize and sign-align quaternions, and fit a clamped degree-one spline through those times for a varying channel. A varying channel must include both block endpoints. A single value at the block start represents a constant and an absent channel represents omission. Quantize translation and scale to 16 bits and rotation to 40 bits. Replay untouched channel records directly. Requantization can change the evaluated sample values, and refitting can change the motion between sample times.
- **Float data.** Preserve each block's original float masks and encoded payload during transform edits. Keep the original frame grid and block windows when float tracks are present. For an edited repack, use the float masks and record sizes to locate each record start and separate the payload from trailing block padding. Compute the new float block offsets from the emitted bytes and regenerate alignment padding when the transform payload moves.
- **Seek tables and layout.** Preserve empty seek arrays. For edited repacks, validate any populated source table against the observed native convention before changing the animation. The table has one entry per block and track in block-major order, and each entry is the corresponding track's payload start relative to that block. Recalculate those entries as records are emitted. Allow duplicate offsets and an end offset for tracks that consume no bytes. Reject edited repacks with an unsupported source table or packfile layout metadata that cannot be safely restored. Keep the stored tables during exact replay even when an entry uses a different convention. [Corpus findings](pynifly-skyrim-se-implementation-reference.md#native-skyrim-se-corpus-findings) · [Legacy storage fixture](../HKX3Tests/SplineAnimationStorageTests.cs#L17-L35)

## Acceptance checks

- **Exact spline replay.** Assert the spline fields and full bytes for native HKX → structured XML → HKX, with an unchanged ID sidecar, and compare canonical structured XML across XML → HKX → XML. Cover mixed degree and repeated knots, distinct controls that dequantize to the same binary32 value, inactive mask bits, constant and omitted channels, nonzero preserved padding, and populated and empty seek tables. Keep the legacy packed corpus round trips. Use multi-block clips with mismatched seam endpoints to check that both source records survive.
- **Exact sample XML.** Assert preservation of explicit times, value bits, and channel presence on sparse and empty grids, including both block sides at a shared time. Use a native curve with skipped frames and different knot sets per channel to verify that decode emits only the corresponding source times, with one value for constants. Cover explicit identity, quaternion sign, signed zero, NaN payloads, and a stored duration that differs from the final frame timestamp. Exercise malformed XML and invalid counts or indices.
- **Edited HKX.** Compare whole and fractional frame evaluations with expected curves, measure translation and scale error and sign-independent angular error, and check unaffected curve records and exact preserved float data. Verify seek and block offsets using an independent cursor walk, including the 256-to-257-frame transition and a block capacity below 256. Check that an unchanged sampled clip applied to its original target leaves the HKX bytes intact. Compare supported output with pinned PyNifly using actual 64-bit SE packfiles. [Reference fixture tests](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/tests/anim_tests.py#L1006) · [HKX3 test commands](../README.md#run-the-tests)

## Sampled API

`TransformSample` holds nullable floating-point XYZ translation, XYZW rotation, and XYZ scale. Change `SampledTransformClip` to store sparse entries keyed by block, track, and block-local frame. Retain `TrackCount`, `FrameCount`, `FrameDuration`, and `Duration` and add the source block count and block capacity. `FrameCount` describes clip extent. A lookup at a time with no sample yields absence. [Sample type](../HKX3/TransformSample.cs) · [Current clip type](../HKX3/SampledTransformClip.cs)

```csharp
namespace HKX3;

public static class SplineTransformCodec
{
    public static SampledTransformClip Decode(
        hkaSplineCompressedAnimation animation);

    public static void EncodeInto(
        hkaSplineCompressedAnimation animation,
        SampledTransformClip samples);
}
```

- **Timing.** Keep the original timing and block grid separately from sample entries. Counts and times must be nonnegative, and times must be finite. Multiple frames require a positive interval and a finite final timestamp. A block-local frame's global index is `blockIndex * (MaxFramesPerBlock - 1) + frame`, and its time in seconds is that index times `FrameDuration`. Both blocks may have samples at the same global frame.
- **Decode.** For each varying channel, evaluate only its distinct stored knot times within the valid spline domain. Keep one value per constant channel at the source block's first frame. Omitted channels contribute no value. Merge entries at the same block, track, and local frame, leaving each channel absent at times it did not contribute. A varying translation or scale channel supplies identity values for axes omitted by its mask. Normalize evaluated quaternions. Knot times come from the stored curve. The evaluated values at those times are a sample view of that curve.
- **Encode.** `EncodeInto` requires the target's original timing, counts, and block windows. Use each channel's explicit samples for fitting. Encoding validates and stages the payload before updating the same animation instance, preserving bindings, annotations, and extracted motion. Failure leaves the animation untouched. [HKX3 binding model](../HKX3/HKX/hkaAnimationBinding.cs)

Binary and packfile XML deserialization populate the spline object's stored fields. Callers can read its counts, timing, format, and immutable payload and offset arrays. The format discriminator, duration, and both track-count setters are internal on the shared `hkaAnimation` base class. Both the structured importer and the encoder publish the complete layout and payload together through an internal update on the existing object. [Spline storage](../HKX3/HKX/hkaSplineCompressedAnimation.cs) · [Animation header](../HKX3/HKX/hkaAnimation.cs)

## PyNifly reference limitations

Use the pinned release (`ac3c145`) and main (`e1caf11`) as interoperability references. Establish expected behavior with hand-packed fixtures and native SE payloads. If the readers disagree, check the stored bytes and independently calculated samples before deciding which behavior HKX3 should implement.

- **Rotation format dispatch.** Audited main falls back to the 40-bit reader for unimplemented rotation IDs. HKX3 labels IDs `3` and `4` as `THREECOMP24` and `STRAIGHT16`. Reject unsupported active IDs because consuming five bytes for one of these formats can shift later reads. [PyNifly dispatch](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L323-L335) · [HKX3 quantization enum](../HKX3/HKX/Enums/RotationQuantization.cs)
- **Mask size on XML input.** PyNifly’s XML path omits `maskAndQuantizationSize` when calling the decoder. Its default allows four bytes per transform track, so mixed clips can start decoding inside the float masks. Pass the stored mask size through both HKX3 input paths. [XML decoder call](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L1266-L1273) · [Mask-size default](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L447-L461)
- **Rotation precision inference.** The main revision’s precision helper checks mask byte `+1`, which holds translation flags. Rotation flags live at `+2`, so the helper can miss active rotation-only tracks. Verify per-track formats from the actual mask bytes, including a rotation-only fixture. [Mask layout](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L405-L411) · [Precision helper](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_fo4.py#L942-L951)
- **SE precision test coverage.** The upstream Skyrim branch of `TEST_SPLINE_ROTATION_BITS` uses the writer’s default `ptr_size=4`, which writes Skyrim LE. Set `ptr_size=8` when generating SE reference output and verify the pointer-width byte. [Precision test](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/tests/anim_tests.py#L1392-L1397) · [Writer signature](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/io_scene_nifly/hkx/anim_skyrim.py#L1173-L1184)

## Design evidence

The existing `check-hkx` build reported zero findings on the single-block `1hm_staggerbacksmallest.hkx` and multi-block `sneakmtidle.hkx`. An in-memory PyNifly probe preserved every float sample after relocating the float payloads in `idlebook_onepage.hkx` and `sneakmtidle.hkx`. The read-only corpus audit found both linear and cubic splines, different knots even for the same named bone, and shared frame endpoints with different stored poses. These observations support retaining the original records for replay and using explicit fitting for sample edits. [Native Skyrim SE corpus findings](pynifly-skyrim-se-implementation-reference.md#native-skyrim-se-corpus-findings)
