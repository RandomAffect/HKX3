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

On import, parse and validate the complete record set into temporary storage and replay the stored records directly from their authoritative codes. Every byte must be covered exactly once by a record or preserved bytes. Check the declared offsets, counts, lengths, masks, quantizer widths, and knot order and domain before committing. Reject mixed raw byte text and structured children, unrecognized versions, and conflicting, overlapping, missing, or truncated records. Replay preserves the stored seek entries verbatim. Apply the existing packfile layout and source-byte checks for whole-file fidelity. Commit to the existing `hkaSplineCompressedAnimation` instance after validation, preserving UUIDs, bindings, annotations, and extracted motion. Object ID normalization changes IDs and references while preserving the structured payload. [Layout metadata](../HKX3/PackFileLayoutXml.cs) · [Binary layout check](../HKX3/PackFileSerializer.cs#L261-L268) · [ID normalization](../HKX3/Utils/Util.cs#L191-L201)

### Track encoding mask

Require all six symbolic attributes on every `transformTrack`, including selectors for inactive channels. Bit numbers start at zero at the least significant end of each byte. Place each selector's value in its field in byte 0, then emit the three flag bytes in order. [HKX3 scalar quantization enum](../HKX3/HKX/Enums/ScalarQuantization.cs) · [HKX3 rotation quantization enum](../HKX3/HKX/Enums/RotationQuantization.cs) · [Reference mask layout](https://github.com/PredatorCZ/HavokLib/blob/master/source/hka_spline_decompressor.hpp#L59-L113)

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

Translation and scale assign a storage state to each XYZ axis. A constant flag selects one binary32 value, a spline flag selects quantized controls, and a clear pair selects the identity value. Preserve `BIT_THREE` and `BIT_SEVEN` in replay as uninterpreted bits in those two bytes. Structured version 1 rejects simultaneous constant and spline flags for the same translation or scale axis because the references disagree on precedence. The packed representation remains available for those records. [PyNifly scalar flag dispatch](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L398-L419) · [HavokLib flag dispatch](https://github.com/PredatorCZ/HavokLib/blob/master/source/hka_spline_decompressor.hpp#L84-L113)

For rotation, any spline flag selects one quaternion spline. With all spline flags clear, any constant flag selects one stored quaternion. With both groups clear, the rotation is identity. Preserve each bit even though payload sizing uses the aggregate state. For example, `CONSTANT_Y | CONSTANT_Z | SPLINE_X | SPLINE_W` packs to `0x96` and selects one quaternion spline. The XML fragment above packs to `05 10 00 00`. [Reference quaternion dispatch](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L532-L569)

### Knot vector

`knotVector` is the full nondecreasing sequence of stored unsigned byte values, written as decimal integers separated by whitespace. Each value is a block-local frame coordinate. For degree $p$ and $N$ controls $P_0,\ldots,P_{N-1}$, the binary record stores $N-1$ and the vector $U=(u_0,\ldots,u_{N+p})$ has exactly $N+p+1$ entries. Require $N\ge p+1$ and $0\le u_p<u_N\le F-1$, where $F$ is the number of frames in the block. The evaluation domain is $[u_p,u_N]$. For a frame coordinate $t$ in that domain below $u_N$, select the nonempty span $[u_j,u_{j+1})$ containing $t$. Use the span immediately to the right at an interior knot and evaluate $t=u_N$ by the left-hand limit from the last nonempty span. [Reference knot reader](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L475-L484)

The Cox–de Boor basis starts with the indicator of each half-open span.

$$
B_{i,0}(t)=
\begin{cases}
1 & u_i\le t<u_{i+1},\\
0 & \text{otherwise}.
\end{cases}
$$

For $d=1,\ldots,p$, compute the next degree using the recurrence below. A term with a zero denominator contributes zero.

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

The weight of $P_i$ is zero outside $[u_i,u_{i+p+1})$, subject to the final endpoint rule. At most $p+1$ controls contribute within a nonempty span. The sum is a polynomial of degree at most $p$ on each span. Varying translation and scale axes share the basis for their channel and supply independent controls. For rotation, negate each decoded quaternion control whose dot product with the previous sign-aligned control is negative. Evaluate the sum componentwise, then normalize the result. [Reference basis evaluator](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L1538-L1570) · [Quaternion evaluation](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L548-L561)

Repeating each endpoint $p+1$ times clamps the spline to its first and last controls. An interior knot's multiplicity $r$ affects continuity there. For $1\le r\le p$, the spline is at least $C^{p-r}$ across the knot. A multiplicity of $p+1$ can allow a jump. Preserve all repetitions in structured spline XML. [Sparse samples](#sampled-api) use only distinct in-domain knot times for each channel.

In the XML example, $p=1$, $N=2$, $U=(0,0,1,1)$, and the decoded controls are 0 and 1. The basis weights on $[0,1]$ are $1-t$ and $t$, so $C(t)=t$. A cubic with $U=(0,0,0,0,1,1,1,1)$ and controls $(0,0,1,1)$ has the same endpoint samples and evaluates to $3t^2-2t^3$ between them. At $t=1/4$ the linear curve is $1/4$ and the cubic is $5/32$.

## Sampled transform XML

Use `SampledTransformClipXml.Write(clip, stream)` to export samples and `SampledTransformClipXml.Read(stream)` to import them. Both methods leave the supplied stream open. [Sampled XML API](../HKX3/SampledTransformClipXml.cs)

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

Use invariant, round-trip decimal text for finite values, preserving the sign of zero. Use `Infinity` and `-Infinity` where a component can be infinite, and `NaN:XXXXXXXX` with eight hex digits of the source bits for a NaN. Reuse the HKX3 float codec and verify the round trip by comparing component bits. Sample components support all binary32 values that the model can hold. Timing follows the clip constructor's finite-value rules. [XML float writer](../HKX3/XMLSerializer.cs) · [XML float reader](../HKX3/XMLDeserializer.cs)

## Editing and repacking

- **Curve edits.** Edit a quantized control code directly for a fixed-layout change, or expose an explicit control-point operation on the owning spline channel. The operation works in floating point, preserves the degree and knots for a control-value edit, and quantizes only affected channels. If an edit requires a new scalar range, recompute that axis's bounds and requantize all its controls together. Replay untouched records directly. Any change in record sizes requires repacking and rebuilding block-relative offsets and alignment before writing structured XML again. The structured XML importer requires a complete, consistent payload layout.
- **Sample edits.** `EncodeInto` compares the supplied clip to the target's decoded samples using explicit times, component bits, and channel presence. Applying an identical clip is a no-op. For a changed channel, use its supplied times and values, normalize and sign-align quaternions, and fit a clamped degree-one spline through those times for a varying channel. A varying channel must include both block endpoints. A single value at the block start represents a constant and an absent channel represents omission. Quantize translation and scale to 16 bits and rotation to 40 bits. Replay untouched channel records directly. Requantization can change the evaluated sample values, and refitting can change the motion between sample times.
- **Float data.** Preserve each block's original float masks and encoded payload during transform edits. Keep the original frame grid and block windows when float tracks are present. For an edited repack, use the float masks and record sizes to locate each record start and separate the payload from trailing block padding. Compute the new float block offsets from the emitted bytes and regenerate alignment padding when the transform payload moves.
- **Seek tables and layout.** Preserve empty seek arrays. For edited repacks, validate any populated source table against the observed native convention before changing the animation. The table has one entry per block and track in block-major order, and each entry is the corresponding track's payload start relative to that block. Recalculate those entries as records are emitted. Allow duplicate offsets and an end offset for tracks that consume no bytes. Reject edited repacks with an unsupported source table or packfile layout metadata that cannot be safely restored. Keep the stored tables during exact replay even when an entry uses a different convention. [Corpus findings](pynifly-skyrim-se-implementation-reference.md#native-skyrim-se-corpus-findings) · [Legacy storage fixture](../HKX3Tests/SplineAnimationStorageTests.cs#L17-L35)

## Acceptance checks

- **Exact spline replay.** Assert the spline fields and full bytes for native HKX → structured XML → HKX, with an unchanged ID sidecar, and compare canonical structured XML across XML → HKX → XML. Exercise symbolic mask mapping for mixed rotation flags, unnamed inactive selectors, and uninterpreted bits. Reject conflicting scalar flags and invalid tokens. Check knot counts, repeated knot handling, endpoints, and the fractional-frame examples. Cover distinct controls that dequantize to the same binary32 value, constant and omitted channels, nonzero preserved padding, and populated and empty seek tables. Keep the legacy packed corpus round trips. Use multi-block clips with mismatched seam endpoints to check that both source records survive.
- **Exact sample XML.** Assert preservation of explicit times, value bits, and channel presence on sparse and empty grids, including both block sides at a shared time. Use a native curve with skipped frames and different knot sets per channel to verify that decode emits only the corresponding source times, with one value for constants. Cover explicit identity, quaternion sign, signed zero, NaN payloads, and a stored duration that differs from the final frame timestamp. Exercise malformed XML and invalid counts or indices.
- **Edited HKX.** Compare whole and fractional frame evaluations with expected curves, measure translation and scale error and sign-independent angular error, and check unaffected curve records and exact preserved float data. Verify seek and block offsets using an independent cursor walk, including the 256-to-257-frame transition and a block capacity below 256. Check that an unchanged sampled clip applied to its original target leaves the HKX bytes intact. Compare supported output with pinned PyNifly using actual 64-bit SE packfiles. [Reference fixture tests](https://github.com/BadDogSkyrim/PyNifly/blob/e1caf11d2e0d40b7f70cf627a3d8fe41202b021b/tests/anim_tests.py#L1006) · [HKX3 test commands](../README.md#run-the-tests)

## Spline record API

`Unpack` returns a detached, immutable snapshot of the stored spline layout and records. The same `SplineTransformCodec` type exposes the sampled operations below. Callers can inspect the original encoding and prepare fixed-layout edits with C# `with` expressions and immutable array replacements. `ReplayInto` applies those edits explicitly to a compatible existing animation.

```csharp
using System;
using System.Collections.Immutable;

namespace HKX3;

public static class SplineTransformCodec
{
    public static SplineRecordSet Unpack(hkaSplineCompressedAnimation animation);
    public static void ReplayInto(hkaSplineCompressedAnimation animation, SplineRecordSet records);
}

public sealed record SplineRecordSet(
    SplineRecordLayout Layout,
    ImmutableArray<SplineBlockRecord> Blocks);

public sealed record SplineRecordLayout(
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

public sealed record SplineBlockRecord(
    ImmutableArray<SplineTransformTrackRecord> TransformTracks,
    ImmutableArray<byte> FloatMasks,
    ImmutableArray<SplinePadding> Padding,
    ImmutableArray<byte>? FloatTail);

public readonly record struct SplinePadding(int Offset, ImmutableArray<byte> Bytes);

public sealed record SplineTransformTrackRecord(
    SplineTrackEncoding Encoding,
    SplineScalarChannelRecord? Translation,
    SplineRotationRecord? Rotation,
    SplineScalarChannelRecord? Scale);

public readonly record struct SplineTrackEncoding(
    ScalarQuantization TranslationQuantization,
    RotationQuantization RotationQuantization,
    ScalarQuantization ScaleQuantization,
    SplineScalarFlags TranslationFlags,
    SplineRotationFlags RotationFlags,
    SplineScalarFlags ScaleFlags);

[Flags]
public enum SplineScalarFlags : byte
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
public enum SplineRotationFlags : byte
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

public sealed record SplineKnotVector(byte Degree, ImmutableArray<byte> Knots);

public sealed record SplineScalarChannelRecord(
    SplineScalarAxisRecord? X, SplineScalarAxisRecord? Y, SplineScalarAxisRecord? Z,
    SplineKnotVector? KnotVector);

public abstract record SplineScalarAxisRecord;
public sealed record SplineConstantAxis(uint ValueBits) : SplineScalarAxisRecord;
public sealed record SplineQuantizedAxis(
    uint MinBits, uint MaxBits, ImmutableArray<ushort> Codes) : SplineScalarAxisRecord;

public sealed record SplineRotationRecord(
    SplineKnotVector? KnotVector, ImmutableArray<byte> Codes);
```

- **Storage.** Block and track array positions are their zero-based indices. Retain every track, even when all its channels are null, and retain both blocks at each shared frame. `BlockOffsets` address the full payload. `FloatBlockOffsets` and `SplinePadding.Offset` are relative to each block. Each block has one float mask byte per float track and `FloatTail` is null exactly when the float block offset array is empty. A present empty tail records a float start at the block end. [Structured spline XML](#structured-spline-xml)
- **Channels.** The six encoding fields are authoritative, including unnamed inactive selectors and uninterpreted scalar flag bits. Every selector must fit its mask field, even when inactive. A null channel or scalar axis means omission. A present scalar channel has at least one axis and carries a shared knot vector exactly when any axis is quantized. A present rotation without a knot vector stores one quaternion code. Rotation codes are concatenated in stored order using the selector's 4-, 5-, 6-, or 16-byte stride. Fields ending in `Bits` hold the original binary32 bits and can be read with `BitConverter.UInt32BitsToSingle`. Compare bits and array elements explicitly when checking exact equality. [Track encoding mask](#track-encoding-mask) · [Knot vector](#knot-vector)
- **Unpack.** Validate the format, endian marker, and block windows against the stored byte count. Bound masks by the stored mask size and transform records by the block and float starts. Validate active selectors, code widths and counts, and the knot vector for each varying channel. Carry the auxiliary seek tables through verbatim. Report unsupported encodings with `HKXUnsupportedFormatException` and inconsistent or truncated data with `InvalidDataException`. Include block, track, and channel context wherever applicable. [Spline storage](../HKX3/HKX/hkaSplineCompressedAnimation.cs) · [Unsupported format exception](../HKX3/HKXUnsupportedFormatException.cs)
- **Replay.** A fixed-layout edit can replace a scalar code within its selector's range or replace a rotation code with the same byte width. `ReplayInto` compares the target's layout field by field, including timing bits and offset entries. It walks the current target payload to verify each channel's byte range and requires the supplied float masks, tails, and padding to match the target byte for byte. It stages the full payload, checks that every byte is covered exactly once, then updates the existing animation. Failure leaves the animation untouched. Changes to record sizes require the explicit repack path. [Editing and repacking](#editing-and-repacking)
- **Integration.** Structured XML import uses the same replay validation against its staged header and record set before committing the layout and bytes. Packfile I/O validates the Skyrim SE header and preserved whole-file layout. Sampled decode evaluates the records directly, with the full knot vectors and the specified domain and endpoint rules. [Structured spline XML](#structured-spline-xml) · [Sampled API](#sampled-api)

## Sampled API

`TransformSample` holds nullable floating-point XYZ translation, XYZW rotation, and XYZ scale. Construct an empty sparse grid with `new SampledTransformClip(trackCount, frameCount, blockCount, maxFramesPerBlock, frameDuration, duration)`. Use `clip[blockIndex, trackIndex, localFrameIndex]` to get or set an entry. An absent entry reads as an all-omitted sample, and assigning that value removes an entry. `GetBlockFrameCount(blockIndex)` reports the available local frames and `GetFrameTimestamp(blockIndex, localFrameIndex)` reports their clip-relative timestamps. The four-argument constructor uses one block for a nonempty grid. The two-index accessor addresses global frames and selects the earlier block at shared boundaries. [Sample type](../HKX3/TransformSample.cs) · [Clip type](../HKX3/SampledTransformClip.cs)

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
