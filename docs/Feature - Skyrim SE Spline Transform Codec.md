# Feature - Skyrim SE Spline Transform Codec

## Scope

Use lossless structured XML as the sole HKX3 packfile XML representation of `hkaSplineCompressedAnimation`. It unpacks the stored splines into fields for exact binary replay. Standalone `SparseTransformClip` XML preserves sparse samples at the source times identified by each channel. Both target 64-bit little-endian Skyrim Special Edition (SE) animations. Binary HKX stores the original compressed payload and metadata. [HKX3 spline model](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs)

## Implementation tasks in priority order

1. **Unpack and replay spline records.** Read and write per-block transform records and their original encoding fields according to the [structured XML contract](#structured-spline-xml). Bound reads by the stored mask size, block offsets, and float starts. Support identity and constant channels, degree-one and degree-three splines, 8- and 16-bit scalar controls, and 32-, 40-, 48-bit, and uncompressed rotations. Report unsupported active quantizers, malformed knots, invalid offsets, or truncated data with block and track context.
2. **Evaluate and persist sparse samples.** Decode values at the source times described in the [sampled API](#sampled-api). Preserve the explicit times, channel presence, and value bits through the [sampled XML reader and writer](#sampled-transform-xml). [Sample type](../HKX3/HKX/TransformSample.cs) · [Sparse transform clip](../HKX3/HKX/SparseTransformClip.cs)
3. **Apply edits explicitly.** Pack edited spline controls directly and fit changed sample channels at their explicit times. Preserve float data on the original block windows and rebuild verified seek tables when repacking. Stage all changes before updating the existing animation. [Editing and repacking](#editing-and-repacking)
4. **Verify both exact paths and edited output.** Check sample XML for bit preservation and compare untouched native packfiles byte for byte after a structured XML round trip. Measure transform errors after editing and verify float data and regenerated offsets independently. [Acceptance checks](#acceptance-checks)

## Round-trip guarantees

| Route | Required equality |
| --- | --- |
| HKX → structured spline XML → HKX | Exact spline header fields, masks, control codes, float bytes, offsets, and padding. For an untouched supported packfile, the entire HKX and its ID sidecar must match under the existing lossless conversion rules. |
| Structured spline XML → HKX → structured spline XML | The same spline records and stored fields in canonical XML order. The version 2 ID sidecar preserves standalone UUIDs across the binary step. The exporter generates fresh inline UUIDs. |
| `SparseTransformClip` → sampled XML → `SparseTransformClip` | Exact block and clip metadata, sparse block-local sample times, nullable channel presence, and all component bits. The XML writer emits canonical block, track, and local frame order. |
| Edited samples or curve controls → HKX | Preserve the unaffected data required by the edit contract. Check the changed motion with stated translation, rotation, and scale error bounds. |

## Dense compression

The internal `SplineTransformCodec.Compress(interleaved)` method takes a dense interleaved animation and returns a detached `hkaSplineCompressedAnimation`. Rebind it in the destination animation graph before writing the packfile. The result preserves transform track order, copies annotation tracks and their timed entries in order, and retains the extracted-motion reference. Each interleaved transform supplies translation XYZ, rotation XYZW, and scale XYZ from its first three stored rows. Translation and scale fourth lanes are padding. [Interleaved animation](../HKX3/HKX/Internal/Models/hkaInterleavedUncompressedAnimation.cs)

Supply at least two complete interleaved frames, a positive finite duration, finite participating components, and nonzero quaternions. A source can supply transforms, one float track, or both on the same frame grid. `maxFramesPerBlock` defaults to 256 and accepts 2 through 256, including the frame shared by adjacent blocks. The uniform overload defaults to `CompressAnim` arithmetic, 16-bit translation and scale, and `THREECOMP48` rotation. Varying channels request degree three and fall back to degree one when a cubic requires more controls than the block has samples. The float track uses a binary32 constant or a 16-bit spline per block.

Use `Compress(interleaved, options)` to select the `Games` or `CompressAnim` arithmetic, uniform or per-track settings, and float tolerance and degree. Skyrim output accepts degrees one and three, 8- or 16-bit translation and scale controls, and `THREECOMP40`, `THREECOMP48`, or uncompressed quaternion controls. `THREECOMP40` uses the havok-formats midpoint of 2047 throughout HKX3. `CompressPayload(interleaved, options)` returns the raw payload and layout using the supplied quaternion signs and components. It also accepts degree two and can add the Elden Ring guard to an eligible final block. [Compression options](../HKX3/HKX/Internal/SplineCompressionOptions.cs)

The optional translation, rotation, and scale tolerances default to `0.001` in source length units, four-component quaternion distance, and scale units, respectively. These tolerances govern the fit before knot rounding and quantization. The compressor normalizes source rotations and aligns signs across each source track before splitting it into blocks. It checks packed rotation controls against their fitted orientations and signs, checks decoded orientations at source frames, and measures the raw blend norm at source and half frames. [Compression API](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs) · [Development plan](havok-spline-compression-csharp-plan.md#stage-3-translate-compression-and-map-skyrim-output)

## Structured spline XML

Require one `<hkparam name="data">` containing exactly one `splineBlocks` child in `urn:hkx3:spline`. Version 1 uses `version="1"` and a required `byteCount` for the original data array length. An empty payload still requires `<splineBlocks xmlns="urn:hkx3:spline" version="1" byteCount="0" />`. Reject packed byte text, empty `data` parameters, and missing or duplicate records. Retain the object's UUID, class, signature, base animation parameters, and all other stored spline parameters. Preserve the original layout and timing values and the exact contents and order of all offset arrays, including empty arrays. [Object XML I/O](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L165)

Use structured spline XML in the library writer and `hkx-to-xml` without a format option. `xml-to-hkx` requires the same representation. Export fails if any spline payload cannot be represented exactly. Report the affected object and encoding or layout problem and leave any existing converter output intact. Re-export an original HKX to replace its older packed XML. Generic byte-array XML remains available for other fields, and supported binary HKX layouts retain opaque spline bytes on binary round trips.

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

### Track encoding mask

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

### Knot vector

`knotVector` is the full nondecreasing sequence of stored unsigned byte values, written as decimal integers separated by whitespace. Each value is a block-local frame coordinate. For degree \(p\) and \(N\) controls \(P_0,\ldots,P_{N-1}\), the binary record stores \(N-1\) and the vector \(U=(u_0,\ldots,u_{N+p})\) has exactly \(N+p+1\) entries. Require \(N\ge p+1\) and \(0\le u_p<u_N\le F-1\), where \(F\) is the number of frames in the block. The evaluation domain is \([u_p,u_N]\). For a frame coordinate \(t\) in that domain below \(u_N\), select the nonempty span \([u_j,u_{j+1})\) containing \(t\). Use the span immediately to the right at an interior knot and evaluate \(t=u_N\) by the left-hand limit from the last nonempty span.

The Cox–de Boor basis starts with the indicator of each half-open span.

$$
B_{i,0}(t)=
\begin{cases}
1 & u_i\le t<u_{i+1},\\
0 & \text{otherwise}.
\end{cases}
$$

For \(d=1,\ldots,p\), compute the next degree using the recurrence below. A term with a zero denominator contributes zero.

$$
B_{i,d}(t)=
\frac{t-u_i}{u_{i+d}-u_i}B_{i,d-1}(t)
+
\frac{u_{i+d+1}-t}{u_{i+d+1}-u_{i+1}}B_{i+1,d-1}(t).
$$

The spline value is the weighted sum of decoded controls.

$$
C(t)=\sum_{i=0}^{N-1} B_{i,p}(t)P_i.
$$

The weight of \(P_i\) is zero outside \([u_i,u_{i+p+1})\), subject to the final endpoint rule. At most \(p+1\) controls contribute within a nonempty span. The sum is a polynomial of degree at most \(p\) on each span. Varying translation and scale axes share the basis for their channel and supply independent controls. For rotation, negate each decoded quaternion control whose dot product with the previous sign-aligned control is negative. Evaluate the sum componentwise, then normalize the result.

Repeating each endpoint \(p+1\) times clamps the spline to its first and last controls. An interior knot's multiplicity \(r\) affects continuity there. For \(1\le r\le p\), the spline is at least \(C^{p-r}\) across the knot. A multiplicity of \(p+1\) can allow a jump. Preserve all repetitions in structured spline XML. [Sparse samples](#sampled-api) use only distinct in-domain knot times for each channel.

In the XML example, \(p=1\), \(N=2\), \(U=(0,0,1,1)\), and the decoded controls are 0 and 1. The basis weights on \([0,1]\) are \(1-t\) and \(t\), so \(C(t)=t\). A cubic with \(U=(0,0,0,0,1,1,1,1)\) and controls \((0,0,1,1)\) has the same endpoint samples and evaluates to \(3t^2-2t^3\) between them. At \(t=1/4\) the linear curve is \(1/4\) and the cubic is \(5/32\).

## Sampled transform XML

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

### Binary32 text

Use invariant, round-trip decimal text for finite values, preserving the sign of zero. Use `Infinity` and `-Infinity` where a component can be infinite, and `NaN:XXXXXXXX` with eight hex digits of the source bits for a NaN. The sampled and structured readers reject alternate nonfinite spellings and decimal values that overflow to infinity. Verify the round trip by comparing component bits. Sample components support all binary32 values that the model can hold. Timing follows the clip constructor's finite-value rules. [XML float writer](../HKX3/HKX/Internal/XMLSerializer.cs) · [XML float reader](../HKX3/HKX/Internal/XMLDeserializer.cs)

## Editing and repacking

- **Curve edits.** Use `ReplayInto` to apply edited stored codes and bounds that fit the original channel byte ranges. If a control value needs a new scalar range, supply the new bounds and requantize all controls on that axis together. Replay untouched records directly. To import exact edited records that change size, supply a complete structured XML layout with updated byte count, affected block and seek offsets, and padding. `EncodeInto` rebuilds the layout for edits supplied as samples. [Replay API](#spline-record-api) · [Examples](#direct-curve-edit-examples)
- **Sample edits.** `EncodeInto` compares the supplied clip to the target's decoded samples using explicit times, component bits, and channel presence. Applying an identical clip is a no-op. For a changed channel, use its supplied times and values, normalize and sign-align quaternions, and fit a clamped degree-one spline through those times for a varying channel. A varying channel must include both block endpoints. A single value at the block start represents a constant and an absent channel represents omission. Quantize translation and scale to 16 bits and rotation to 40 bits. Replay untouched channel records directly. Requantization can change the evaluated sample values, and refitting can change the motion between sample times.
- **Float data.** Preserve each block's original float masks and encoded payload during transform edits. Keep the original frame grid and block windows when float tracks are present. For an edited repack, use the float masks and record sizes to locate each record start and separate the payload from trailing block padding. Compute the new float block offsets from the emitted bytes and regenerate alignment padding when the transform payload moves.
- **Seek tables and layout.** Preserve empty seek arrays. For edited repacks, validate any populated source table against the observed native convention before changing the animation. The table has one entry per block and track in block-major order, and each entry is the corresponding track's payload start relative to that block. Recalculate those entries as records are emitted. Allow duplicate offsets and an end offset for tracks that consume no bytes. Reject edited repacks with an unsupported source table or packfile layout metadata that cannot be safely restored. Keep the stored tables during exact replay even when an entry uses a different convention. [Native corpus tests](../HKX3.Tests/Utils/CompareTests.cs) · [Storage fixture](../HKX3.Tests/SplineAnimationStorageTests.cs#L17-L35)

### Direct curve edit examples

- **Replace a code.** In a three-frame block, a degree-one translation X spline with knots `0 0 2 2`, bounds `[0, 1]`, and 16-bit codes `0 65535` reaches `1` at frame 2. Replace `65535` with `32768` and call `ReplayInto` to move that endpoint to about `0.5`. The replacement occupies the same two-byte slot, so replay keeps the knots, record positions, and offsets.
- **Insert a control.** Change the knots to `0 0 1 2 2` and the codes to `0 49151 65535` to add a control near `0.75` at frame 1. The extra knot and code increase the channel's byte range before alignment. `ReplayInto` rejects the edit even if spare padding could keep the overall block length the same. For exact stored controls, supply the rebuilt layout in structured XML. For a sample edit, keep translation samples at frames 0 and 2, add `(0.75 0 0)` at frame 1, and call `EncodeInto`. It fits and packs a new degree-one curve from those samples, so this route can change a source curve's degree, knots, and values between samples.

## Acceptance checks

- **Exact spline replay.** Across the full native corpus, assert the spline fields and full bytes for HKX → structured XML → HKX, with an unchanged ID sidecar, and compare canonical structured XML across XML → HKX → XML. For the version 2 sidecar round trip, omit the regenerated inline `<hkobject>` `name` attributes from the XML comparison. Exercise symbolic mask mapping for mixed rotation flags, unnamed inactive selectors, and uninterpreted bits. Reject conflicting scalar flags and invalid tokens. Check knot counts, repeated knot handling, endpoints, and the fractional-frame examples. Cover distinct controls that dequantize to the same binary32 value, constant and omitted channels, nonzero preserved padding, and populated and empty seek tables. Use multi-block clips with mismatched seam endpoints to check that both source records survive. Exercise structured export with the default library writer and converters, rejection of packed or mixed XML, and binary round trips for opaque spline payloads without a structured representation.
- **Exact sample XML.** Assert preservation of explicit times, value bits, and channel presence on sparse and empty grids, including both block sides at a shared time. Use the full native corpus to verify that decode emits only source times, with one value for constants. Require coverage of skipped frames and different knot sets per channel. Cover explicit identity, quaternion sign, signed zero, NaN payloads, and a stored duration that differs from the final frame timestamp. Exercise malformed XML and invalid counts or indices.
- **Edited HKX.** Serialize and reopen the edited packfile. Check whole and fractional frames against independently calculated motion, with explicit translation, scale, and sign-independent angular error bounds. Compare unaffected curve records and encoded float data byte for byte. Independently walk the emitted records and verify block starts, float starts, and both seek arrays. Cover 256 and 257 frames at capacity 256 and a multi-block case at a lower capacity. Apply an unchanged sampled clip to its original target and compare the complete serialized HKX with the original bytes. Check edited native 64-bit SE packfiles against the original bytes and the HKX binary format. [Edited-output plan](#edited-output-coverage) · [HKX3 test commands](../README.md#run-the-tests)

## Spline record API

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
- **Integration.** Structured XML import uses the same replay validation against its staged header and record set before committing the layout and bytes. Packfile I/O validates the Skyrim SE header and preserved whole-file layout. Sampled decode evaluates the records directly, with the full knot vectors and the specified domain and endpoint rules. [Structured spline XML](#structured-spline-xml) · [Sampled API](#sampled-api)

## Sampled API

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

## Binary format verification

Use hand-packed records and the full native corpus to validate the binary layout. For Skyrim SE, check the packfile's eight-byte pointer width and little-endian marker. Use the stored `maskAndQuantizationSize` to locate the start of transform records after four bytes per transform mask and one byte per float mask. Storage widths come from the selector bits and flags of each track, including rotation flags at byte 2 of the transform mask. [Track encoding mask](#track-encoding-mask)

For each splined channel, read the stored control count minus one as an unsigned little-endian 16-bit integer, the degree as one byte, and the full knot vector as unsigned bytes. For scalar channels, align to four bytes after the knot vector. Read constants or pairs of bounds in XYZ axis order, then read the control codes in control-point order with the present varying axes interleaved. For rotation, read one code for a constant or one per control point for a spline. Align rotation codes to four bytes for 32-bit and uncompressed formats, two bytes for 48-bit, and one byte for 40-bit. Align the position to four bytes after each translation, rotation, and scale record, measured from the start of the spline payload. [Knot vector](#knot-vector)

To walk float records for an edited repack, clear bits 1 and 2 of the float mask to obtain the record kind. Kind `0` takes no bytes, kind `1` stores one binary32 value, and kind `16` stores a scalar spline. Its selector uses bits 1 and 2 of the original mask. Use the scalar knot header, four-byte alignment, binary32 bounds, and one control code per point, then align to four bytes. Compare the original masks and encoded records byte for byte. Check regenerated 16-byte block alignment separately where the float payload moves. Keep the original trailing bytes on exact replay. [Editing and repacking](#editing-and-repacking)

## Design evidence

The native corpus contains both linear and cubic splines, different knot sets even for the same named bone, and shared frame endpoints with different stored poses. These observations support retaining both copies of the source records for replay and using explicit fitting for sample edits. [Native corpus tests](../HKX3.Tests/Utils/CompareTests.cs)

## Development plan

### Structured-only XML

1. **Switch the library entry points.** Route spline `data` through `SplineRecordXml` in the normal writer and remove the `ReadByteArray` fallback from `ReadSplineData`. Use shared record validation for all imports, including zero-block clips and object ID normalization. Scope the Skyrim SE layout check to spline XML. Remove `SplineXmlFormat` and the mode-specific writer overloads. Ordinary XML byte arrays and binary I/O continue through their existing entry points. [XML reader](../HKX3/HKX/Internal/XMLDeserializer.cs) · [XML writer](../HKX3/HKX/Internal/XMLSerializer.cs) · [Library helpers](../HKX3/HKX/Util.cs)
2. **Switch the converters.** Remove `-S` and `--structured-splines` from parsing and help. Use the normal writer for all exports and retain `--sidecar` in both converters. Test default structured export and reimport with a byte-identical HKX and ID sidecar. Test that the retired options return exit status `2`. Exercise unsupported spline export and legacy packed import as exit status `1` failures with diagnostics on stderr and pre-existing destinations preserved, including the output sidecar on import. Update the README when the converter behavior changes. [Command handling](../HKX3.Tools/CommandLine/ConversionCommand.cs) · [CLI tests](../HKX3.Tests/ConversionCommandTests.cs)
3. **Migrate fixtures and corpus checks.** Build supported spline fixtures from hand-packed binary records or structured XML. Keep plain byte text, empty `data`, mixed text and children, and missing or duplicate nodes as rejection cases. Add a valid zero-block fixture. Store unsupported selectors in binary fixtures and assert binary byte identity separately from XML export failure. Preserve the existing storage fixture's deliberately non-native seek entry for exact replay. Run the native XML routes through the default writer, classify expected unsupported spline fixtures by an independently recorded reason, and report their paths. Keep the binary-only corpus route across the full supported packfile corpus. [Structured XML tests](../HKX3.Tests/SplineStructuredXmlTests.cs) · [Storage tests](../HKX3.Tests/SplineAnimationStorageTests.cs) · [Corpus tests](../HKX3.Tests/Utils/CompareTests.cs)

### Edited-output coverage

1. **Check emitted bytes and offsets.** Extend the self-contained edit fixtures to serialize and reopen successful repacks. Use a test-only cursor over the emitted spline payload, starting at byte zero. Derive the expected starts from raw mask and record bytes, control widths, and fixture alignment. Compare those starts with the stored block and float offsets and both seek arrays, including empty arrays and duplicate or end offsets for zero-byte tracks. Compare unaffected transform records, including an active channel in an edited block, and preserved float masks and encoded float records byte for byte. Check regenerated trailing alignment separately. Cover a successful size increase, 256 and 257 frames at capacity 256, a smaller multi-block capacity, both sides of a shared frame, and rollback when preserved packfile layout prevents the edit. [Current edit fixtures](../HKX3.Tests/SplineTransformSamplingTests.cs)
2. **Check a whole-file no-op.** Open the original HKX, decode its samples, round-trip them through standalone sampled XML, and call `EncodeInto` on the original animation. Compare the entire serialized HKX with the original input bytes. Apply this check to the multi-block clips discovered by the full corpus test and to a controlled fixture with nonzero preserved padding and seek entries. When checking the sidecar, assign the source IDs once and use those same IDs for the comparison. [Sampled XML API](../HKX3/HKX/SparseTransformClipXml.cs) · [Sidecar checks](../HKX3.Tests/SplineStructuredXmlTests.cs)
3. **Check native edits against the HKX format.** Discover eligible clips during full corpus traversal. Use a size-preserving edit on native cases and keep size-increase and rollback checks in controlled fixtures. Verify the output header, offsets, unaffected transform records, binding and float data against the binary format and original bytes. Derive the expected edited motion independently and check both block records at a shared frame when present. [Binary format verification](#binary-format-verification) · [Native corpus tests](../HKX3.Tests/Utils/CompareTests.cs)
4. **Bound errors on reopened output.** Use independent piecewise linear scalar and normalized quaternion interpolation at supplied times and between knots. Assert per-axis translation and scale error within half the 16-bit quantizer step plus an explicit floating-point allowance for each fixture. Measure quaternion error as `2 * acos(clamp(abs(dot(qExpected, qActual)), 0, 1))` for unit quaternions and retain the existing `0.001` radian bound for the controlled fixture. Document bounds and worst observed errors for native cases. Run the spline and CLI tests, then the repository's standard suite and opt-in full corpus checks. [Existing tolerance checks](../HKX3.Tests/SplineTransformSamplingTests.cs#L76) · [Test commands](../README.md#run-the-tests)
