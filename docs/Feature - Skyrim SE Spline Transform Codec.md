# Feature - Skyrim SE Spline Transform Codec

## Scope

Choose the operation by what the output must preserve.

| Operation | Use it for | Entry points |
| --- | --- | --- |
| [Exact replay](#exact-replay) | Preserve the stored spline records and supported packfile layout through XML or binary conversion. | Public packfile I/O and the converters. Internal record operations also support fixed-layout edits. |
| [Sparse sample editing](#sparse-sample-editing) | Preserve explicit sampled values and times in standalone XML, or refit changed channels on an existing clip's grid. | Public sample data and XML APIs. The HKX decode and edit operations are internal. |
| [Fresh compression](#fresh-compression) | Fit a new Skyrim SE animation from complete, uniformly spaced frames. | The internal dense compressor and regular packfile serialization after rebinding. |

The packfile paths use 64-bit little-endian Skyrim Special Edition (SE) spline animations. The binary packfile stores the compressed payload and layout metadata. [HKX3 spline model](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs)

## Exact replay

Use `hkx-to-xml` and `xml-to-hkx`, or `Util.ReadHKX`, `Util.WriteXML`, `Util.ReadXML`, and `Util.WriteHKX`, to round-trip supported packfiles. Use `--sidecar` with the converters to carry standalone and inline UUIDs across the binary step. For `hkx-to-xml --sidecar`, supply a valid adjacent input sidecar. For `xml-to-hkx --sidecar`, the converter publishes the binary with a matching sidecar from the XML UUIDs. Use disposable copies or separate basenames when testing because the converters replace existing outputs. [UUID round-trip example](../README.md#preserve-xml-object-ids-through-hkx) · [Public packfile APIs](../HKX3/HKX/Util.cs)

Structured XML supports identity and constant channels, degree-one and degree-three splines, 8- and 16-bit varying scalar controls, and `POLAR32`, `THREECOMP40`, `THREECOMP48`, and `UNCOMPRESSED` rotations. Original float bytes, seek tables, and padding are retained. Binary-to-binary replay also carries opaque spline payloads that the structured export cannot represent. Structured export reports the unsupported encoding or invalid layout with block, track, and channel context where available. Converter failures preserve existing output during staging. [Record codec](../HKX3/HKX/Internal/SplineTransformCodec.cs) · [File output rules](hkx3-requirements.md#file-output-and-publication)

### Round-trip guarantees

| Route with matching UUID information | Equality |
| --- | --- |
| HKX → structured spline XML → HKX | For untouched supported input, reproduce the complete binary and matching sidecar. Compare masks, control codes, float bytes, offsets, padding, and header fields. |
| Structured spline XML → HKX → structured spline XML | Reproduce canonical XML byte for byte, including spline records, stored fields, and UUIDs. A version 3 sidecar carries the IDs through the binary step. |

### Structured spline XML

Require one `<hkparam name="data">` containing exactly one `splineBlocks` child in `urn:hkx3:spline`. Version 1 uses `version="1"` and a required `byteCount` for the original data array length. An empty payload still requires `<splineBlocks xmlns="urn:hkx3:spline" version="1" byteCount="0" />`. Reject packed byte text, empty `data` parameters, and missing or duplicate records. Retain the object's UUID, class, signature, base animation parameters, and all other stored spline parameters. Preserve the original layout and timing values and the exact contents and order of all offset arrays, including empty arrays. [Object XML I/O](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L165)

This representation is used by the library and converters, including ID normalization. Import rejects packed or mixed spline XML. Re-export the original HKX to replace older packed XML. Generic byte-array XML remains available for other fields.

Each block has a required zero-based `index` and each `transformTrack` has a required zero-based `index`. Require a complete sequence of blocks and transform tracks in stored order, including tracks with every channel omitted. Each track's [symbolic encoding attributes](#track-encoding-mask) reconstruct the original four mask bytes. Translation and scale list their present axes in XYZ order as `axis` elements with `name="x"`, `"y"`, or `"z"`. A constant axis carries one binary32 `value`. Varying axes share their channel's `degree` and [`knotVector`](#knot-vector) and carry their own binary32 `min` and `max` and unsigned integer `codes`. The length of each code list determines the control count, which must agree across the varying axes. Interleave the axis codes per control point when packing. Omitted axes have no element. Preserve every repeated knot and both block records at a shared frame.

A present `rotation` channel has a `codes` list with one fixed-width hex token per stored quaternion in original byte order. A constant rotation has one code. A spline rotation also has `degree` and a `knotVector`. The rotation quantization selector sets the token width at 4, 5, 6, or 16 bytes for the supported encodings. An omitted transform channel has no channel element. Use the [binary32 text rules](#binary32-text) for scalar constants and bounds. The stored codes and symbolic mask fields are authoritative. Dequantized floats are a view computed from these fields for evaluation or editing.

Write each block's original `floatMasks` when it has float tracks. When a recorded float start is present, require a `floatTail` with the exact bytes from that start to the end of the block, including trailing padding. Use an empty element for a zero-length tail. If the float block offset array is empty, require zero float tracks and capture any trailing bytes as padding. Capture the other skipped bytes, including mask alignment, record alignment, and any unmodeled gaps in the block, as `padding` elements with block-relative `offset` attributes. Write the block's tracks first, then its float masks, its padding in increasing offset order, and its float tail. Write byte sequences as two-digit hex tokens. Use the original block starts and `byteCount` to recover the exact extent of each block. The structured format requires the first block to start at byte zero when blocks are present.

This fragment illustrates a one-track two-frame block with a 16-bit translation X spline and no float tracks. Its mask region is four bytes, its float start is 24, and its eight-byte `floatTail` is the stored trailing padding.

```xml
<hkparam name="data">
  <splineBlocks xmlns="urn:hkx3:spline" version="1" byteCount="32">
    <block index="0">
      <transformTrack index="0" translationQuantization="BITS16"
                      rotationQuantization="THREECOMP40" scaleQuantization="BITS8"
                      translationFlags="SPLINE_X" rotationFlags="NONE" scaleFlags="NONE">
        <translation degree="1" knotVector="0 0 1 1">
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

On import, parse and validate the complete record set into temporary storage and replay the stored records directly from their authoritative codes. Every byte must be covered exactly once by a record or preserved bytes. Check the declared offsets, counts, lengths, masks, quantizer widths, and knot order and domain before committing. Reject mixed raw byte text and structured children, unrecognized versions, and conflicting, overlapping, missing, or truncated records. Replay preserves the stored seek entries verbatim. Apply the existing packfile layout and source-byte checks for whole-file fidelity. Commit to the existing `hkaSplineCompressedAnimation` instance after validation, preserving UUIDs, bindings, annotations, and extracted motion. Object ID normalization changes IDs and references while preserving the structured payload. [Layout metadata](../HKX3/HKX/Internal/PackFileLayoutXml.cs) · [Binary layout check](../HKX3/HKX/Internal/PackFileSerializer.cs#L261-L268) · [ID normalization](../HKX3/HKX/Util.cs#L211)

#### Track encoding mask

Require all six symbolic attributes on every `transformTrack`, including selectors for inactive channels. Bit numbers start at zero at the least significant end of each byte. Place each selector's value in its field in byte 0, then emit the three flag bytes in order. [HKX3 scalar quantization enum](../HKX3/HKX/Internal/Models/Enums/ScalarQuantization.cs) · [HKX3 rotation quantization enum](../HKX3/HKX/Internal/Models/Enums/RotationQuantization.cs)

| Byte | Bits | XML attribute | Named selector values |
| ---: | --- | --- | --- |
| 0 | 0–1 | `translationQuantization` | `BITS8` = 0, `BITS16` = 1 |
| 0 | 2–5 | `rotationQuantization` | `POLAR32` = 0, `THREECOMP40` = 1, `THREECOMP48` = 2, `THREECOMP24` = 3, `STRAIGHT16` = 4, `UNCOMPRESSED` = 5 |
| 0 | 6–7 | `scaleQuantization` | `BITS8` = 0, `BITS16` = 1 |
| 1 | 0–7 | `translationFlags` | See the flag assignments below. |
| 2 | 0–7 | `rotationFlags` | See the flag assignments below. |
| 3 | 0–7 | `scaleFlags` | See the flag assignments below. |

For an unnamed selector value, write a list of its set bits using `BIT_ZERO`, `BIT_ONE`, `BIT_TWO`, and `BIT_THREE`, numbered relative to the selector field before it is shifted into byte 0. Use only tokens within the field's width. For example, `BIT_ONE | BIT_THREE` specifies rotation selector value 10. Use the enum name for a named selector value. Preserve any inactive selector, including unnamed values. Translation and scale selectors are active when an axis is splined. A rotation selector is active when the channel stores a quaternion or a spline. Reject unsupported active selectors.

| Bit | `translationFlags` and `scaleFlags` | `rotationFlags` |
| ---: | --- | --- |
| 0 | `CONSTANT_X` | `CONSTANT_X` |
| 1 | `CONSTANT_Y` | `CONSTANT_Y` |
| 2 | `CONSTANT_Z` | `CONSTANT_Z` |
| 3 | `BIT_THREE` | `CONSTANT_W` |
| 4 | `SPLINE_X` | `SPLINE_X` |
| 5 | `SPLINE_Y` | `SPLINE_Y` |
| 6 | `SPLINE_Z` | `SPLINE_Z` |
| 7 | `BIT_SEVEN` | `SPLINE_W` |

Represent a flag byte as `NONE` or a `|`-separated list of set-bit names. For lists, write names in increasing bit order with spaces around `|` and accept optional whitespace around the separator on input. Names are case-sensitive. Reject empty, duplicate, or unknown tokens, `NONE` combined with any other token, numeric values, and selector lists that resolve to a named value. The set-bit list is authoritative for the byte. Clear all bits absent from the list. Require the channel records to agree with the flags.

Translation and scale assign a storage state to each XYZ axis. A constant flag selects one binary32 value, a spline flag selects quantized controls, and a clear pair selects the identity value. Preserve `BIT_THREE` and `BIT_SEVEN` in replay as uninterpreted bits in those two bytes. Structured version 1 rejects simultaneous constant and spline flags for the same translation or scale axis because each axis has exactly one storage state.

For rotation, any spline flag selects one quaternion spline. With all spline flags clear, any constant flag selects one stored quaternion. With both groups clear, the rotation is identity. Preserve each bit even though payload sizing uses the aggregate state. For example, `CONSTANT_Y | CONSTANT_Z | SPLINE_X | SPLINE_W` packs to `0x96` and selects one quaternion spline. The XML fragment above packs to `05 10 00 00`.

#### Knot vector

`knotVector` is the full nondecreasing sequence of stored unsigned byte values, written as decimal integers separated by whitespace. Each value is a block-local frame coordinate. For degree `p` and `N` controls, the binary record stores `N - 1` and the vector has `N + p + 1` entries. Require `N >= p + 1` and `0 <= u_p < u_N <= F - 1`, where `F` is the block's frame count. Evaluate on `[u_p, u_N]`. At an interior knot, use the nonempty span immediately to its right. At `u_N`, use the left-hand limit of the last nonempty span.

The spline value is the Cox–de Boor weighted sum of decoded controls. Varying translation and scale axes share the basis for their channel and supply independent controls. For rotation, negate each decoded quaternion control whose dot product with the previous sign-aligned control is negative. Evaluate the sum componentwise, then normalize it. [Basis derivation and knot multiplicity](havok-spline-compression-mathematics.md)

Preserve repeated knots in structured XML, including clamped endpoints and repeats that reduce continuity within the block. A multiplicity of `p + 1` at an interior knot can allow a jump. Sparse samples use only distinct in-domain knot times. In the XML example, the knots `0 0 1 1` and controls `0 1` produce a straight line. A cubic with knots `0 0 0 0 1 1 1 1` and controls `0 0 1 1` has the same endpoint samples. At frame coordinate `1/4`, the line evaluates to `1/4` and the cubic to `5/32`. [Sparse sample API](#sampled-api)

### Spline record API

The internal `SplineTransformCodec.Unpack` returns a detached, immutable snapshot of the stored spline layout and records. The codec uses the same records for its sampled operations. Library code can prepare fixed-layout edits with C# `with` expressions and immutable array replacements. `ReplayInto` applies those edits explicitly to a compatible existing animation.

```csharp
using System;
using System.Collections.Immutable;

namespace HKX3;

internal static class SplineTransformCodec
{
    public static SplineRecordSet Unpack(hkaSplineCompressedAnimation animation);
    public static void ReplayInto(hkaSplineCompressedAnimation animation, SplineRecordSet records);
}

internal sealed record SplineRecordSet(
    SplineRecordLayout Layout,
    ImmutableArray<SplineBlockRecord> Blocks);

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

internal sealed record SplineBlockRecord(
    ImmutableArray<SplineTransformTrackRecord> TransformTracks,
    ImmutableArray<byte> FloatMasks,
    ImmutableArray<SplinePadding> Padding,
    ImmutableArray<byte>? FloatTail);

internal readonly record struct SplinePadding(int Offset, ImmutableArray<byte> Bytes);

internal sealed record SplineTransformTrackRecord(
    SplineTrackEncoding Encoding,
    SplineScalarChannelRecord? Translation,
    SplineRotationRecord? Rotation,
    SplineScalarChannelRecord? Scale);

internal readonly record struct SplineTrackEncoding(
    ScalarQuantization TranslationQuantization,
    RotationQuantization RotationQuantization,
    ScalarQuantization ScaleQuantization,
    SplineScalarFlags TranslationFlags,
    SplineRotationFlags RotationFlags,
    SplineScalarFlags ScaleFlags);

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

internal sealed record SplineKnotVector(byte Degree, ImmutableArray<byte> Knots);

internal sealed record SplineScalarChannelRecord(
    SplineScalarAxisRecord? X, SplineScalarAxisRecord? Y, SplineScalarAxisRecord? Z,
    SplineKnotVector? KnotVector);

internal abstract record SplineScalarAxisRecord;
internal sealed record SplineConstantAxis(uint ValueBits) : SplineScalarAxisRecord;
internal sealed record SplineQuantizedAxis(
    uint MinBits, uint MaxBits, ImmutableArray<ushort> Codes) : SplineScalarAxisRecord;

internal sealed record SplineRotationRecord(
    SplineKnotVector? KnotVector, ImmutableArray<byte> Codes);
```

- **Storage.** Block and track array positions are their zero-based indices. Retain every track, even when all its channels are null, and retain both blocks at each shared frame. `BlockOffsets` address the full payload. `FloatBlockOffsets` and `SplinePadding.Offset` are relative to each block. Each block has one float mask byte per float track and `FloatTail` is null exactly when the float block offset array is empty. A present empty tail records a float start at the block end. [Structured spline XML](#structured-spline-xml)
- **Channels.** The six encoding fields are authoritative, including unnamed inactive selectors and uninterpreted scalar flag bits. Every selector must fit its mask field, even when inactive. A null channel or scalar axis means omission. A present scalar channel has at least one axis and carries a shared knot vector exactly when any axis is quantized. A present rotation without a knot vector stores one quaternion code. Rotation codes are concatenated in stored order using the selector's 4-, 5-, 6-, or 16-byte stride. Fields ending in `Bits` hold the original binary32 bits and can be read with `BitConverter.UInt32BitsToSingle`. Compare bits and array elements explicitly when checking exact equality. [Track encoding mask](#track-encoding-mask) · [Knot vector](#knot-vector)
- **Unpack.** Validate the format, endian marker, and block windows against the stored byte count. Bound masks by the stored mask size and transform records by the block and float starts. Validate active selectors, code widths and counts, and the knot vector for each varying channel. Carry the auxiliary seek tables through verbatim. Report unsupported encodings with `HKXUnsupportedFormatException` and inconsistent or truncated data with `InvalidDataException`. Include block, track, and channel context wherever applicable. [Spline storage](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs) · [Unsupported format exception](../HKX3/HKX/HKXUnsupportedFormatException.cs)
- **Replay.** A fixed-layout edit can replace a scalar code within its selector's range or replace a rotation code with the same byte width. `ReplayInto` compares the target's layout field by field, including timing bits and offset entries. It walks the current target payload to verify each channel's byte range and requires the supplied float masks, tails, and padding to match the target byte for byte. It stages the full payload, checks that every byte is covered exactly once, then updates the existing animation. Failure leaves the animation untouched. [Editing and repacking](#editing-and-repacking)
- **Integration.** Structured XML import validates its staged header and record set before committing the layout and bytes to the animation being deserialized. Packfile I/O validates the Skyrim SE header and preserved whole-file layout. Sampled decode evaluates the records directly, with the full knot vectors and the specified domain and endpoint rules. [Structured spline XML](#structured-spline-xml) · [Sampled API](#sampled-api)

#### Direct curve edit examples

If a control value needs a new scalar range, supply the new bounds and requantize every control on that axis together. For exact stored edits that change size, supply a complete structured XML layout with the new byte count, affected block and seek offsets, and padding. `EncodeInto` rebuilds the layout for edits supplied as samples. [Sample editing](#sparse-sample-editing)

- **Replace a code.** In a three-frame block, a degree-one translation X spline with knots `0 0 2 2`, bounds `[0, 1]`, and 16-bit codes `0 65535` reaches `1` at frame 2. Replace `65535` with `32768` and call `ReplayInto` to move that endpoint to about `0.5`. The replacement occupies the same two-byte slot, so replay keeps the knots, record positions, and offsets.
- **Insert a control.** Change the knots to `0 0 1 2 2` and the codes to `0 49151 65535` to add a control near `0.75` at frame 1. The extra knot and code increase the channel's byte range before alignment. `ReplayInto` rejects the edit even if spare padding could keep the overall block length the same. For exact stored controls, supply the rebuilt layout in structured XML. For a sample edit, keep translation samples at frames 0 and 2, add `(0.75 0 0)` at frame 1, and call `EncodeInto`. It fits and packs a new degree-one curve from those samples, so this route can change a source curve's degree, knots, and values between samples.

### Verify exact replay

- The structured XML and record tests compare binary and canonical XML output, UUIDs, symbolic masks, quantized controls that decode to identical binary32 values, repeated knots, and original float and padding bytes. They exercise packed and mixed XML rejection, explicit zero-block XML, unknown active selectors, record validation, and opaque binary round trips. The storage fixture includes a preserved non-native seek entry. [Structured XML tests](../HKX3.Tests/SplineStructuredXmlTests.cs) · [Record codec tests](../HKX3.Tests/SplineRecordCodecTests.cs) · [Spline storage tests](../HKX3.Tests/SplineAnimationStorageTests.cs)
- The converter tests exercise default structured export and import, retired `-S` and `--structured-splines` options as exit status `2`, and processing errors as exit status `1` with existing destinations preserved. Use the opt-in corpus tests for full-file comparisons across supported native inputs, including multi-block clips with independently stored seam poses. [CLI tests](../HKX3.Tests/ConversionCommandTests.cs) · [Corpus tests](../HKX3.Tests/Utils/CompareTests.cs) · [Test commands](../README.md#run-the-tests)

## Sparse sample editing

Use `SparseTransformClip` and `SparseTransformClipXml` to inspect, change, and persist explicit sample values. Internally, `SplineTransformCodec.Decode` extracts samples from the original spline animation and `EncodeInto` applies edited samples to that same animation with the original frame grid and timing. Keep both block-local values where adjacent blocks share a frame.

The sampled XML round trip preserves timing, explicit sample locations, channel presence, and all component bits. Reapplying identical samples is a no-op. Changed channels are refit and quantized, so verify the evaluated output at supplied times and within spans. A varying channel requires explicit endpoints, and rotation edits require finite, nonzero quaternions. [Sample edit implementation](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs)

### Sampled API

`TransformSample` holds nullable floating-point XYZ translation, XYZW rotation, and XYZ scale. Construct an empty sparse grid with `new SparseTransformClip(trackCount, frameCount, blockCount, maxFramesPerBlock, frameDuration, duration)`. Use `clip[blockIndex, trackIndex, localFrameIndex]` to get or set an entry. An absent entry reads as an all-omitted sample, and assigning that value removes an entry. `GetBlockFrameCount(blockIndex)` reports the available local frames and `GetFrameTimestamp(blockIndex, localFrameIndex)` reports their clip-relative timestamps. The four-argument constructor uses one block for a nonempty grid. The two-index accessor addresses global frames and selects the earlier block at shared boundaries. [Sample type](../HKX3/HKX/TransformSample.cs) · [Clip type](../HKX3/HKX/SparseTransformClip.cs)

```csharp
namespace HKX3;

internal static class SplineTransformCodec
{
    public static SparseTransformClip Decode(
        hkaSplineCompressedAnimation animation);

    public static void EncodeInto(
        hkaSplineCompressedAnimation animation,
        SparseTransformClip samples);
}
```

- **Timing.** Keep the original timing and block grid separately from sample entries. Counts and times must be nonnegative, and times must be finite. Multiple frames require a positive interval and a finite final timestamp. A block-local frame's global index is `blockIndex * (MaxFramesPerBlock - 1) + frame`, and its time in seconds is that index times `FrameDuration`. Both blocks may have samples at the same global frame.
- **Decode.** For each varying channel, evaluate only its distinct stored knot times within the valid spline domain. Keep one value per constant channel at the source block's first frame. Omitted channels contribute no value. Merge entries at the same block, track, and local frame, leaving each channel absent at times it did not contribute. A varying translation or scale channel supplies identity values for axes omitted by its mask. Normalize evaluated quaternions. Knot times come from the stored curve. The evaluated values at those times are a sample view of that curve.
- **Encode.** `EncodeInto` requires the target's original timing, counts, and block windows. Use each channel's explicit samples for fitting. Encoding validates and stages the payload before updating the same animation instance, preserving bindings, annotations, and extracted motion. Failure leaves the animation untouched. [HKX3 binding model](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs)

The internal spline object stores counts, timing, format, and immutable payload and offset arrays from binary or packfile XML deserialization. Both the structured importer and the encoder publish the complete layout and payload together through an internal update on the existing object. [Spline storage](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs) · [Animation header](../HKX3/HKX/Internal/Models/hkaAnimation.cs)

### Sampled transform XML

Use `SparseTransformClipXml.Write(clip, stream)` to export samples and `SparseTransformClipXml.Read(stream)` to import them. Both methods leave the supplied stream open. [Sampled XML API](../HKX3/HKX/SparseTransformClipXml.cs)

The standalone XML format uses the `sampledTransformClip` root in `urn:hkx3:spline` with `version="1"` and required `trackCount`, `frameCount`, `blockCount`, `maxFramesPerBlock`, `frameDuration`, and `duration` attributes. Store the frame interval and duration independently, in seconds. Nest `sample` elements under their `block` and `track` elements. Block and track `index` values and each sample's block-local `frame` are zero-based. Each sample has at least one of `translation`, `rotation`, and `scale`, with XYZ, XYZW, and XYZ tuples respectively. A missing channel means there is no explicit sample for that channel at that time. Write a supplied identity tuple explicitly. Omit blocks, tracks, and times with no samples. Source counts retain their extent.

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

Import directly into a `SparseTransformClip` using only the supplied samples. Reject duplicate or out-of-range indices, unknown fields and versions, inconsistent block metadata, and tuples with incorrect arity. Preserve quaternion components and sign exactly as supplied, including nonunit values. XML I/O preserves the stored values without filling gaps. Applying samples to a spline animation requires an explicit `EncodeInto` call.

#### Binary32 text

Use invariant, round-trip decimal text for finite values, preserving the sign of zero. Use `Infinity` and `-Infinity` where a component can be infinite, and `NaN:XXXXXXXX` with eight hex digits of the source bits for a NaN. The sampled and structured readers reject alternate nonfinite spellings and decimal values that overflow to infinity. Verify the round trip by comparing component bits. Sample components support all binary32 values that the model can hold. Timing follows the clip constructor's finite-value rules. [XML float writer](../HKX3/HKX/Internal/XMLSerializer.cs) · [XML float reader](../HKX3/HKX/Internal/XMLDeserializer.cs)

### Editing and repacking

- **Sample edits.** `EncodeInto` compares the supplied clip to the target's decoded samples using explicit times, component bits, and channel presence. Applying an identical clip is a no-op. For a changed channel, use its supplied times and values, normalize and sign-align quaternions, and fit a clamped degree-one spline through those times for a varying channel. A varying channel must include both block endpoints. A single value at the block start represents a constant and an absent channel represents omission. Quantize changed varying translation and scale axes to 16 bits, and changed rotations with stored controls to `THREECOMP40`. Store constant scalar values as binary32. Replay untouched channel records directly. Requantization can change the evaluated sample values, and refitting can change the motion between sample times.
- **Float data.** Preserve each block's original float masks and encoded payload during transform edits. Retain the target frame grid and block windows. For an edited repack, use the float masks and record sizes to locate each record start and separate the payload from trailing block padding. Compute the new float block offsets from the emitted bytes and regenerate alignment padding when the transform payload moves.
- **Seek tables and layout.** Preserve empty seek arrays. For edited repacks, validate any populated source table against the observed native convention before changing the animation. The table has one entry per block and track in block-major order, and each entry is the corresponding track's payload start relative to that block. Recalculate those entries as records are emitted. Allow duplicate offsets and an end offset for tracks that consume no bytes. Reject edited repacks with an unsupported source table or packfile layout metadata that cannot be safely restored. Keep the stored tables during exact replay even when an entry uses a different convention. [Native corpus tests](../HKX3.Tests/Utils/CompareTests.cs) · [Storage fixture](../HKX3.Tests/SplineAnimationStorageTests.cs#L17-L35)

### Binary format verification

Use hand-packed records and the full native corpus to validate the binary layout. For Skyrim SE, check the packfile's eight-byte pointer width and little-endian marker. Use the stored `maskAndQuantizationSize` to locate the start of transform records after four bytes per transform mask and one byte per float mask. Storage widths come from the selector bits and flags of each track, including rotation flags at byte 2 of the transform mask. [Track encoding mask](#track-encoding-mask)

For each splined channel, read the stored control count minus one as an unsigned little-endian 16-bit integer, the degree as one byte, and the full knot vector as unsigned bytes. For scalar channels, align to four bytes after the knot vector. Read constants or pairs of bounds in XYZ axis order, then read the control codes in control-point order with the present varying axes interleaved. For rotation, read one code for a constant or one per control point for a spline. Align rotation codes to four bytes for 32-bit and uncompressed formats, two bytes for 48-bit, and one byte for 40-bit. Align the position to four bytes after each translation, rotation, and scale record, measured from the start of the spline payload. [Knot vector](#knot-vector)

To walk float records for an edited repack, clear bits 1 and 2 of the float mask to obtain the record kind. Kind `0` takes no bytes, kind `1` stores one binary32 value, and kind `16` stores a scalar spline. Its selector uses bits 1 and 2 of the original mask. Use the scalar knot header, four-byte alignment, binary32 bounds, and one control code per point, then align to four bytes. Compare the original masks and encoded records byte for byte. Check regenerated 16-byte block alignment separately where the float payload moves. Keep the original trailing bytes on exact replay. [Editing and repacking](#editing-and-repacking)

### Edited-output coverage

- The sampled XML tests cover sparse and empty grids, source timing metadata, channel omission, explicit identity values, signed zero, quaternion sign, NaN payloads, and invalid counts, indices, and tokens. The native corpus tests check skipped frames and distinct knot sets and seam values. They round-trip multi-block samples through XML and compare the resulting no-op packfile byte for byte. A self-contained no-op fixture also verifies the sidecar and nonstandard preserved padding and seek entries. [Sample XML tests](../HKX3.Tests/SparseTransformClipXmlTests.cs) · [No-op fixture](../HKX3.Tests/SplineTransformSamplingTests.cs#L149) · [Native sample tests](../HKX3.Tests/Utils/CompareTests.cs#L133)
- The repack fixtures reopen edited HKX for 256 and 257 frames at capacity 256 and for a smaller capacity. An independent payload walk checks emitted block and float starts, both seek arrays, duplicate and end offsets, untouched records, encoded float data, and regenerated alignment. Separate tests verify that invalid inputs and unsupported seek or layout restoration leave the original animation intact. [Edited spline fixtures](../HKX3.Tests/SplineTransformSamplingTests.cs#L52)
- Compare whole and fractional frames against independent piecewise-linear scalar interpolation and normalized quaternion interpolation. The controlled fixture uses half the 16-bit scalar quantizer step plus a binary32 allowance and a `0.001` radian sign-independent angular bound measured as `2 * acos(clamp(abs(dot(qExpected, qActual)), 0, 1))` for unit quaternions. The opt-in native edit test changes a single stored constant and compares the complete file with an independently patched binary while checking binding, float data, and both sides of the block seam. [Controlled error checks](../HKX3.Tests/SplineTransformSamplingTests.cs#L121) · [Native edit test](../HKX3.Tests/Utils/CompareTests.cs#L179)

## Fresh compression

Use the internal `SplineTransformCodec.Compress(interleaved)` method for dense frame-major input. It returns a detached `hkaSplineCompressedAnimation`. Bind the result into the destination animation graph before writing the packfile. Measure decoded errors on the serialized output to verify the motion delivered by the chosen settings. [Compression implementation](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs)

### Dense compression

The result preserves transform track order, copies annotation tracks and their timed entries in order, and retains the extracted-motion reference. Each interleaved transform supplies translation XYZ, rotation XYZW, and scale XYZ from its first three stored rows. Translation and scale fourth lanes are padding. [Interleaved animation](../HKX3/HKX/Internal/Models/hkaInterleavedUncompressedAnimation.cs)

Supply at least two complete interleaved frames, a positive finite duration, finite participating components, and nonzero quaternions. A source can supply transforms, one float track, or both on the same frame grid. `maxFramesPerBlock` defaults to 256 and accepts 2 through 256, including the frame shared by adjacent blocks. The uniform overload defaults to `CompressAnim` arithmetic, 16-bit translation and scale, and `THREECOMP48` rotation. Varying channels request degree three and fall back to degree one when a cubic requires more controls than the block has samples. An optional float track uses a binary32 constant or a 16-bit spline in each block. Fresh output derives block and float-block offsets and leaves the auxiliary seek arrays empty. [Block packing](../HKX3/HKX/Internal/SplineTransformCodec.AdaptivePacking.cs)

Use `Compress(interleaved, options)` to select the `Games` or `CompressAnim` arithmetic, uniform or per-track settings, and float tolerance and degree. Skyrim output accepts degrees one and three, 8- or 16-bit translation and scale controls, and `THREECOMP40`, `THREECOMP48`, or uncompressed quaternion controls. `THREECOMP40` uses the havok-formats midpoint of 2047 throughout HKX3. `CompressPayload(interleaved, options)` returns the raw payload and layout using the supplied quaternion signs and components. It also accepts degree two and can add the Elden Ring guard to an eligible final block. [Compression options](../HKX3/HKX/Internal/SplineCompressionOptions.cs)

The optional translation, rotation, and scale tolerances default to `0.001` in source length units, four-component quaternion distance, and scale units, respectively. These tolerances govern the fit before knot rounding and quantization. The compressor normalizes source rotations and aligns signs across each source track before splitting it into blocks. It checks packed rotation controls against their fitted orientations and signs, verifies finite decoded angular error at source frames, and checks the raw blend norm at source and half frames. [Compression API](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs) · [Packed rotation checks](../HKX3/HKX/Internal/SplineTransformCodec.AdaptiveRotation.cs)

### Verify fresh compression

- The self-contained fixtures assert packed masks, bounds, selectors, and offsets, exercise block boundaries and quaternion behavior, and serialize and reopen a detached animation in a binding. A motion fixture compares the decoded translation, angular, and scale error of reopened output against explicit limits and counts the controls against a packed linear baseline. [Packing and binding tests](../HKX3.Tests/SplineAdaptiveCompressionTests.cs) · [Decoded motion test](../HKX3.Tests/SplineCompressionMotionTests.cs)
- Use `SplineReference` with the pinned Rust captures for exact header and payload parity on their recorded inputs. Use the opt-in `SplineRecompression` category to measure decoded errors across a native corpus. The delivery record lists the capture hashes, arithmetic modes, scope of the parity results, and measured fixture results. [Pinned captures and results](havok-spline-compression-csharp-plan.md#captured-reference) · [Corpus recompression commands](../README.md#run-the-tests)

## Design evidence

The native corpus contains both linear and cubic splines, different knot sets even for the same named bone, and shared frame endpoints with different stored poses. These observations support retaining both copies of the source records for replay and using explicit fitting for sample edits. [Native corpus tests](../HKX3.Tests/Utils/CompareTests.cs)

Use the [mathematics report](havok-spline-compression-mathematics.md) for fitting, quantization, and decoded error derivations. The [pinned source analysis](havok-spline-compression-source-analysis.md) traces the upstream `havok-formats` 0.10.0 encoder and numerical fitter against the Skyrim reader. The [compressor delivery record](havok-spline-compression-csharp-plan.md) holds reference provenance and results.
