# Development plan for a C# spline compressor in HKX3

This plan covers the spline encoder and numerical fitter from `havok-formats` 0.10.0, published from commit `fa2697877d204b7680907bedcb7854db03389b65`. The first deliverable is a managed adaptive compressor that emits Skyrim SE spline animations through HKX3. A second milestone can match the Rust encoder's remaining options and payload behavior. See the [source analysis](havok-spline-compression-source-analysis.md) and the [mathematics report](havok-spline-compression-mathematics.md).

## Target and scope

Start with the `CompressAnim` arithmetic, degree-three fits with degree-one fallback, 16-bit translation and scale controls, and `THREECOMP48` rotations. Preserve source track order. Use the Skyrim SE animation type `5` and the existing little-endian HKX3 packfile writer. For a transform edit on an existing spline clip, keep its timing grid and encoded float data. For fresh compression, add float-track fitting in the parity milestone and report unsupported float input explicitly until that path is available. [Pinned encoder](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs) · [Skyrim animation types](../HKX3/HKX/Internal/Models/Enums/AnimationType.cs)

Retain applicable upstream notices in translated source and attribute the GPL-3.0-or-later Rust implementation. Record the version and commit in the implementation and fixture provenance. Use .NET 10 numeric and binary primitives. The pinned Rust tool can generate differential fixtures during development while the C# compressor runs entirely in managed code. [Upstream license declaration](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/Cargo.toml) · [HKX3 license](../LICENSE.HKX3.txt)

## Integration with HKX3

| Existing operation | Development decision |
| --- | --- |
| Dense interleaved source | Accept an internal `hkaInterleavedUncompressedAnimation` and return a detached `hkaSplineCompressedAnimation`. Read QsTransform translation from the first stored row's XYZ, rotation from the second row's XYZW, and scale from the third row's XYZ. These rows are the serialized components, so extract them directly and disregard the translation and scale padding lanes. Retain the extracted-motion reference and annotation order. The caller owns rebinding a detached result to an existing animation graph. [Interleaved source](../HKX3/HKX/Internal/Models/hkaInterleavedUncompressedAnimation.cs) · [QsTransform mapping](../HKX3/HKX/Internal/XMLSerializer.cs#L310) · [Animation metadata](../HKX3/HKX/Internal/Models/hkaAnimation.cs#L16) |
| Sparse sampled edits | Keep the existing `EncodeInto` behavior for explicitly sampled keys, including bitwise no-op detection, omitted channels and separate values on each side of a shared source frame. If adaptive replacement is exposed for an existing target, require explicitly supplied dense replacement data on the target grid and use its block-local seam semantics. [Sample grid](../HKX3/HKX/SparseTransformClip.cs#L110) · [Sample edit path](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L13) |
| Fixed-layout edits | Keep `Unpack`, `ReplayInto`, and the structured XML path for exact record round trips. Reserve `ReplayInto` for edits within the original channel byte ranges. Use the variable-size block pack path for adaptive output. [Unpack and replay](../HKX3/HKX/Internal/SplineTransformCodec.cs#L11) · [Structured spline XML](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml) |
| New and edited payloads | Map fitted data into `SplineKnotVector`, `SplineScalarChannelRecord`, and `SplineRotationRecord`. Reuse `PackTransformPrefix` for mask emission, channel ordering, and alignment. For edited clips, reuse the variable-size repack behavior that validates populated seek tables and preserves float records and compatible padding. For fresh clips, derive layout and offsets from the emitted bytes, with empty auxiliary seek arrays as in the pinned encoder. [Stored record types](../HKX3/HKX/Internal/SplineRecords.cs) · [Block writer](../HKX3/HKX/Internal/SplineTransformCodec.cs#L515) · [Variable-size repack](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L272) |
| Publication | Stage all records, layout, and bytes, then check them before `ApplySplinePayload`. For an existing target, preserve object identity and untouched block bytes and retain the packfile layout check. For a detached result, use the regular packfile serialization path when the caller builds its graph. [Payload publication](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L93) · [Packfile layout check](../HKX3/HKX/Internal/PackFileSerializer.cs#L132) |

## Stage 1. Pin an independent reference

Run the published Rust release and capture deterministic inputs and outputs before porting. Record the source hash, toolchain, arithmetic flavor, options, binary32 input bits, fitted degree and knots, bounds, codes, header timing bits, offsets, and payload. Select independent fixtures with recognizable numerical properties, successful fits, and fallback.

Use the upstream `compress_anim` tests as an independent check against captured Win32 Havok 2010.2 results. Their comparison expects common structure with the official captures and byte-for-byte agreement on the `statics` and `noisy` cases. For C# parity, compare directly with pinned Rust output, which separates porting errors from differences already present between Rust and Havok's x87 implementation. [Captured-reference tests](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs)

### Captured reference

The [workspace reference](../../data/havok-spline-reference/reference.json) contains three synthetic `CompressAnim` cases. `linear-tail` exercises mixed static and varying lanes, a shared frame, cubic compression, and the degree-one fallback in a two-frame tail. `gentle-cubic` samples a known Bézier curve and exercises varying `THREECOMP48` rotation and mixed scale. `statics` exercises track order, default and static lanes, ignored padding lanes, and a negative first-component tie in quaternion packing.

Each binary32 value in a `*_bits` field uses eight hexadecimal digits in numeric bit order. Transform samples are frame-major and each stored row is XYZW. `fits` holds separate calls into the unchanged upstream fitter on the fixture's exact block-local time grid. Fit attempts are in order, with the selected curve last. The harness compares selected degrees, byte knots, control counts, and scalar bounds with the encoder records. `output` captures those packed records, full timing and offsets, and the inner little-endian payload as hexadecimal bytes. The harness also reads the payload back with the upstream decoder and checks the analytic cubic controls and the linear tail's layout and fallback.

Run the [regenerator](../tools/havok-spline-reference/regenerate.py) from the workspace root with Python 3.12 or later and the recorded Rust and Cargo versions. It verifies the archive before extraction, runs the published Win32-capture suite in release mode, and uses the archive lockfile for the Rust dependencies. The command below reuses the workspace's temporary download cache and compares the generated reference byte for byte. Omit `--check` to write the capture or omit `--offline` to populate an empty cache from crates.io.

```sh
python3 HKX3/tools/havok-spline-reference/regenerate.py \
  --cache-dir .havok-reference-work.cQZq1ryC --offline --check
```

The generator uses `havok-formats` 0.10.0 for encoding and fitting and `serde_json` 1.0.154 for snapshots. The capture records the exact released manifest license expressions, versions, and checksums of the generator and upstream test dependencies. GPL-3.0-or-later, MIT or Apache-2.0 options, Zlib, and Unicode-3.0 cover the locked dependency set under GPLv3-compatible terms. [Published archive](https://static.crates.io/crates/havok-formats/havok-formats-0.10.0.crate) · [GNU license compatibility](https://www.gnu.org/licenses/license-list.html#GPLCompatibleLicenses)

## Stage 2. Translate the numerical fitter

Keep a fitting curve's floating-point knots and four-component controls separate from byte knots and quantized controls. Port source ordering, comparisons, and binary32 arithmetic in the routines that decide which knots survive. Use sequential component accumulation where parity depends on rounding. The existing HKX3 double-precision basis evaluator fits the packed-decoding role and should remain the verification path. [Pinned numerical fitter](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs) · [HKX3 packed evaluator](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L164)

1. Implement de Boor basis evaluation, the single basis function used for least squares, and the clamped degree-one interpolant. Exercise endpoint evaluation, repeated knots, and component order first.
2. Port the inverse knot-insertion work vectors, candidate error estimates, and cumulative per-sample budget. Preserve the source tie order, candidate invalidation, and error bookkeeping so different candidates see the same decisions.
3. Port the endpoint-constrained least-squares refit. Keep the sparse basis entries and source accumulation order in the normal-equation operator, conjugate-gradient stopping behavior, residual recomputation, and ill-posedness checks. Port exact degree elevation as the alternative when the least-squares pass cannot produce an acceptable curve.
4. Trace the final degree and control-count selection. Exercise a short block that falls back from the requested cubic to degree one and distinguish “fit refused” from malformed input and packing failure.

The [internal fitter](../HKX3/HKX/Internal/SplineFitter.cs) takes four-component samples on a finite, strictly increasing time grid. `Approximate` keeps the requested degree, while `Fit` selects degree one when the requested curve needs more controls than samples. A refused least-squares trial uses exact degree elevation or retains the current curve during the final refit. Malformed inputs raise argument exceptions, and a nonfinite basis value, curve evaluation, or squared distance raises an arithmetic exception. The result contains binary32 knots and controls in the input time domain.

The [fitter tests](../HKX3.Tests/SplineFitterTests.cs) cover analytic curves, repeated knots, knot removal budgets and ties, exact elevation, refit acceptance and refusal, and short-block fallback. To also compare both requested and selected curves with the Stage 1 capture, run this command from the workspace root.

```sh
HKX3_SPLINE_REFERENCE="$PWD/data/havok-spline-reference/reference.json" \
  dotnet test HKX3/HKX3.sln --filter 'TestCategory=SplineReference'
```

## Stage 3. Translate compression and map Skyrim output {#stage-3-translate-compression-and-map-skyrim-output}

Validate and snapshot dense interleaved input before processing the first block. Require coherent frame and track counts, at least two frames, positive finite duration, finite participating components, and a supported block capacity from 2 through 256. Use checked size and index arithmetic. Compute block windows with a single shared frame and distinguish full block duration from the final partial block's fit interval. Preserve both stored duration and frame-interval bits on an edit. For newly compressed animation, derive them through the selected arithmetic path. [Frame grid](../HKX3/HKX/SparseTransformClip.cs#L75) · [Upstream encoder](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs)

Port mean-based channel classification and jointly fit the varying parts of vector channels. Store bounds over the fitted controls and make the quantizer consume those bounds. Preserve source truncation, signed zero where it affects output, clamping, and quaternion omission and sign bits in the parity path. Apply knot rounding once at the file conversion boundary, then validate the packed integer knot order, degree, active domain, and control counts. [Local knot validation](../HKX3/HKX/Internal/SplineTransformCodec.cs#L476)

For Skyrim-facing compression, validate that source rotations are finite and nonzero, normalize as needed, and choose equivalent signs consistently across the full source track before slicing it into blocks. Keep this application policy separate from the Rust parity core, which consumes the four supplied components directly. Check fitted controls after quaternion packing and decoded orientations after blending. Track the minimum unnormalized blended quaternion norm separately, since local decode normalizes and sign-aligns controls. [Local rotation evaluation](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L125)

Keep the existing transform-edit paths byte-preserving for unchanged channels and encoded float records. Retain the declared mask area in an edited layout. Derive mask size for a new layout and compute record starts, float offsets, and padding from the emitted bytes. Validate any populated existing seek tables before replacing them. Publish only after successful block validation and packfile layout preflight. [Float relocation](../HKX3/HKX/Internal/SplineTransformCodec.cs#L535) · [Repack preflight](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L272)

The [dense compression API](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#dense-compression) returns a detached animation. `EncodeInto` and `ReplayInto` provide the existing-clip edit paths. The [compression tests](../HKX3.Tests/SplineAdaptiveCompressionTests.cs) check packed header bits and payloads against all three Stage 1 captures using the `SplineReference` category above. They also check Skyrim quaternion handling, block overlap, and serialization through a reopened binding.

## Stage 4. Verify the Skyrim deliverable {#stage-4-verify-the-skyrim-deliverable}

| Check | Acceptance evidence |
| --- | --- |
| Numerical behavior | Test analytic linear and cubic curves, a repeated interior knot, exact degree elevation, successful and rejected refits, and an accumulated removal threshold. Use exact expectations for simple curves and compare selected controls and decisions with the Rust snapshots. |
| Packed representation | Parse emitted bytes through `Unpack` and compare headers, masks, degrees, byte knots, control counts and codes, offsets, and block alignment. Cover a minimal block, a 256-frame block, 257 frames with a two-frame tail, an exact multi-block boundary, and nondefault block capacity. Add static/default/varying masks, per-axis extrema, truncation and ties, mixed axes, and quaternion signs and near-180-degree paths. |
| Decoded motion | Check translation distance, scale error, and sign-independent angular error at the input frames, selected subframes, and both sides of shared endpoints. Use an analytic or independently specified reference for subframes because the subframe reference requires an interpolation rule or a continuous source. Report maxima per quantity in clip units, scale units, and degrees. The fitting tolerance acts before knot rounding, normalization, and packing. Use decoded-error limits independently of the fitter tolerance and document the chosen limits in each fixture. |
| Actual file | Serialize and reopen a synthetic Skyrim SE packfile through normal entry points, then check the packed and decoded animation. Use a synthetic binding and annotations to verify track order and metadata preservation. Where available, corroborate with the independent PyNifly decoder and retain its revision. [Binary round-trip fixtures](../HKX3.Tests/BinaryValueRoundTripTests.cs) · [Existing spline edit fixtures](../HKX3.Tests/SplineTransformSamplingTests.cs) |
| Failure and compatibility | Exercise array/count mismatch, zero or nonfinite rotation, invalid duration or degree, unsupported selectors, and malformed original seek data. Check that a failed operation leaves an edited animation untouched. Rerun the existing byte-exact spline/XML and no-op edit tests. Use only authorized Skyrim fixtures for corpus-level checks and report playback or corpus coverage separately. [Existing test commands](../README.md#run-the-tests) |

Require a smooth fixture to use fewer controls than per-frame linear interpolation under the same error and packing criteria. Treat any future caller-requested decoded-error guarantee as a separate policy that judges the final packed result. Keep policy-driven retries outside the parity path to preserve Rust-compatible output.

### Acceptance fixture and results

The [analytic motion test](../HKX3.Tests/SplineCompressionMotionTests.cs) compresses 33 frames in two 17-frame blocks, writes a Skyrim SE packfile with a binding and timed annotation, and reopens it. The source uses polynomial translation and scale and a rotation about Y that crosses 180 degrees. It evaluates both sides of the shared frame and each source and half frame against the continuous formulas in the test. Translation and scale errors use Euclidean distance. Rotation error uses the shortest sign-independent angular distance. Both packed representations must stay within 0.0015 clip units, 0.0015 scale units, and 0.15 degrees, with a raw blend norm above 0.99 at every probe. These fixture limits are independent of the fitter tolerances.

| Representation | Controls | Payload bytes | Max translation error (clip units) | Max scale error (scale units) | Max angular error (degrees) | Min raw blend norm |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Adaptive | 24 | 320 | 1.77114e-6 | 1.79211e-6 | 0.00466628 | 0.999348443 |
| Per-frame linear with the same selectors | 102 | 864 | 5.42061e-5 | 5.46464e-5 | 0.00466628 | 0.999992299 |

The [exported synthetic fixture](../../data/havok-spline-reference/stage-4-motion.hkx) has SHA-256 `ed6872772a3e7f6d6b0bcc8a058d427ca65a2e739b99e75662c16784205d70e7`. The independent [PyNifly verifier](../tools/verify-spline-pynifly.py) uses the GPLv3 Skyrim decoder at revision `ac3c1453a5efa44f580033205ecaf5be9a005eed` and Python 3.11 or later, with no third-party Python packages. The recorded run used Python 3.14.10. PyNifly verified the header, binding, annotation, and 33 integer frames, including one value at the shared frame. Its maximum errors were 1.74594e-6 clip units, 1.80939e-6 scale units, and 0.00466559 degrees. [PyNifly license](../../PyNifly/LICENSE)

Run these commands from the workspace root to execute the self-contained checks, regenerate the packfile, and cross-check it with the local PyNifly checkout. The `SplineVerification` category selects the focused packed layout, motion, and failure tests. The `SplineReference` category selects the captured Rust comparisons.

```sh
HKX3_SPLINE_REFERENCE="$PWD/data/havok-spline-reference/reference.json" \
HKX3_SPLINE_PARITY_REFERENCE="$PWD/data/havok-spline-reference/parity-reference.json" \
HKX3_SPLINE_VERIFICATION_HKX="$PWD/data/havok-spline-reference/stage-4-motion.hkx" \
  dotnet test HKX3/HKX3.sln --filter 'TestCategory!=Corpus' --logger 'console;verbosity=detailed'
python3 HKX3/tools/verify-spline-pynifly.py data/havok-spline-reference/stage-4-motion.hkx
```

The separate `Corpus` run passed all seven checks on 7,699 supported packfiles under the workspace's `data/meshes`. It verified sparse timing in 6,126 spline clips, whole-file no-op edits in 295 multi-block packfiles, and byte-exact constant edits in five multi-block packfiles with bound float tracks. This corpus evidence covers compatibility with existing packfiles. The adaptive compression and independent decoder measurements above use the synthetic fixture. In-game playback remains unverified.

```sh
HKX3_TEST_CORPUS="$PWD/data/meshes" dotnet test HKX3/HKX3.sln --filter 'TestCategory=Corpus'
```

## Stage 5. Match the remaining upstream encoder features

- Add both arithmetic flavors as explicit options. Port the precise binary32 operations in `Games`, the wider intermediate expressions narrowed at the corresponding points in `CompressAnim`, the different tie rules for omitted quaternion components, and the flavor-specific zero-control behavior. Compare deterministic Rust bytes before comparing with proprietary tool captures.
- Add upstream degree two, per-track tolerances and degree options, 8-bit and 16-bit translation and scale selectors, `THREECOMP40`, and uncompressed four-single quaternion controls. HKX3's Skyrim spline codec currently accepts degree one or three. Keep degree-two parity testable in the core and require a supported decoder path with fixtures before emitting it through the Skyrim API. [Local degree gate](../HKX3/HKX/Internal/SplineTransformCodec.cs#L498)
- Verify the `THREECOMP40` zero code with an independent, discriminating fixture. Use the pinned havok-formats midpoint of 2047 throughout adaptive compression, sparse editing, and decoding. [Pinned quantizer](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs) · [Local 40-bit decode](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L215)
- Add fitting for zero or one newly supplied float track per animation. Match upstream's binary32 constant record and its 16-bit spline record, including float-only input, shared-grid consistency, flags, and alignment. Existing multi-float tails remain supported on the preservation path. Creating several new float tracks is a separate extension to upstream parity. [Pinned float records](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs) · [Local float traversal](../HKX3/HKX/Internal/SplineTransformCodec.cs#L535)
- Match the optional Elden Ring guard rule in the parity payload path. Add an eligible and an ineligible golden case for the optional 16 zero bytes after the last block. Keep that option disabled for Skyrim SE output. Full encoder parity stops at the compressed spline payload and its metadata. [Pinned block writer](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs)

### Parity capture and Skyrim compatibility

The [11-case parity capture](../../data/havok-spline-reference/parity-reference.json) exercises both arithmetic flavors, degrees one through three, per-track settings, all upstream selectors, flavor-specific zero and tied quaternion controls, one float track with and without transforms, and enabled, disabled, eligible, and ineligible guard cases. The test compares timing bits, offsets, and every payload byte from `CompressPayload`. The Skyrim-facing `Compress` overload also accepts both flavors, per-track settings, and one float track, including float-only clips. Its supported quaternion selectors are `THREECOMP40`, `THREECOMP48`, and uncompressed, and its supported degrees are one and three. [Options](../HKX3/HKX/Internal/SplineCompressionOptions.cs) · [Compression tests](../HKX3.Tests/SplineAdaptiveCompressionTests.cs)

The independent Win32 Havok 2010.2 `statics` capture stores `ff f7 7f fe 0f` for the known 90-degree X rotation on track 1. Its two zero lanes have code 2047. HKX3 reproduces those bytes and decodes both lanes to zero. With PyNifly's 2049 midpoint the same lanes decode to `−0.000690872` each and the orientation differs by about 0.158 degrees. HKX3 applies its single 2047 midpoint when decoding any `THREECOMP40` record, including bytes produced by older encoders. Exact record replay retains the stored bytes. [Win32 comparison source](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs#L65-L105) · [PyNifly decoder](../../PyNifly/io_scene_nifly/hkx/anim_fo4.py)

From the workspace root, verify the parity capture offline and run both sets of Rust comparisons.

```sh
python3 HKX3/tools/havok-spline-reference/regenerate.py \
  --cache-dir .havok-reference-work.cQZq1ryC --offline --parity --check
HKX3_SPLINE_REFERENCE="$PWD/data/havok-spline-reference/reference.json" \
HKX3_SPLINE_PARITY_REFERENCE="$PWD/data/havok-spline-reference/parity-reference.json" \
  dotnet test HKX3/HKX3.sln --filter 'TestCategory=SplineReference'
```

## Effort and exit criteria

Estimate 12–24 active agent-hours for the first integrated Skyrim deliverable, including 4–8 hours for the fitter, 3–6 for packing and HKX3 integration, and 5–10 for comparisons and regression checks. The estimate assumes reuse of the current writer and test fixtures. The upper end is more likely if full-frame input boundaries, exact spline edits, and numeric threshold changes need additional regression coverage.

Estimate 24–48 active agent-hours total for the feature-parity milestone. Both ranges include implementation and reproducible fixture comparisons. They assume that the relevant synthetic inputs are available and exclude time waiting for authorized game assets or an in-game session. Whole-corpus byte parity and proof of 64-bit Skyrim runtime behavior require separate acceptance evidence.

The first deliverable is ready when normal HKX3 library entry points compress and reopen the supported fixtures within their stated decoded-error limits, packed structure matches the contract, and existing exact-replay tests pass. The parity milestone adds documented Rust output comparisons for each arithmetic flavor, selector, supported degree, and float case, with any wider Skyrim support claims backed by target-specific fixtures.
