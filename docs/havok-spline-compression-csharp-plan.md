# Development plan for a C# spline compressor in HKX3

This delivery record documents the managed Skyrim SE spline compressor and the raw payload parity milestone. The five stages below record the implementation decisions, fixtures, and acceptance results against `havok-formats` 0.10.0 at commit `fa2697877d204b7680907bedcb7854db03389b65`. In-game Skyrim SE playback remains unverified. [Fresh compression workflow](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#fresh-compression) · [Pinned source analysis](havok-spline-compression-source-analysis.md) · [Mathematics report](havok-spline-compression-mathematics.md)

## Target and scope

The initial delivery used `CompressAnim` arithmetic, degree-three fits with degree-one fallback, 16-bit translation and scale controls, and `THREECOMP48` rotations. It preserved source track order and used Skyrim SE animation type `5` with the existing little-endian packfile writer. The subsequent parity milestone added more selectors and fresh compression of up to one float track. Transform edits of existing clips keep the source timing grid and encoded float data. [Pinned encoder](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs) · [Skyrim animation types](../HKX3/HKX/Internal/Models/Enums/AnimationType.cs) · [Parity results](#parity-capture-and-skyrim-compatibility)

The C# implementation uses .NET 10 numeric and binary primitives and runs entirely in managed code. The implementation and fixture provenance retain the source attribution, version, and commit. Keep the applicable upstream notices in changes to translated code. The pinned Rust tool generates the differential fixtures. [Upstream license declaration](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/Cargo.toml) · [HKX3 license](../LICENSE.HKX3.txt)

## Integration with HKX3

| Operation | Delivered integration |
| --- | --- |
| Dense interleaved source | The internal compressor converts `hkaInterleavedUncompressedAnimation` into a detached `hkaSplineCompressedAnimation`. It extracts translation XYZ, rotation XYZW, and scale XYZ directly from the first three stored QsTransform rows. It retains the extracted-motion reference and annotation order. The caller owns rebinding the result to an existing animation graph. [Interleaved source](../HKX3/HKX/Internal/Models/hkaInterleavedUncompressedAnimation.cs) · [Compression implementation](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs) |
| Sparse sampled edits | `EncodeInto` handles explicitly sampled keys, including bitwise no-op detection, omitted channels, and separate values on each side of a shared source frame. A future dense replacement of an existing target would need samples explicitly supplied on the target grid with its block-local seam semantics. [Sample edit path](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L13) |
| Fixed-layout edits | `Unpack`, `ReplayInto`, and structured XML support exact record round trips. `ReplayInto` edits within the original channel byte ranges. Adaptive compression uses variable-size packing. [Unpack and replay](../HKX3/HKX/Internal/SplineTransformCodec.cs#L11) · [Structured spline XML](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml) |
| New and edited payloads | The compressor maps fitted data to `SplineKnotVector`, `SplineScalarChannelRecord`, and `SplineRotationRecord`. `PackTransformPrefix` handles mask emission, channel ordering, and alignment. Editing validates populated seek tables and preserves float records and compatible padding. Fresh compression derives layout and offsets from the emitted bytes and leaves auxiliary seek arrays empty. [Stored record types](../HKX3/HKX/Internal/SplineRecords.cs) · [Block writer](../HKX3/HKX/Internal/SplineTransformCodec.cs#L515) · [Variable-size repack](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L272) |
| Publication | The codecs stage records, layout, and bytes for validation before `ApplySplinePayload`. Updates preserve the existing object and untouched block bytes, subject to packfile layout checks. When the caller builds a graph for a detached result, it uses the regular packfile serializer. [Payload publication](../HKX3/HKX/Internal/Models/hkaSplineCompressedAnimation.cs#L93) · [Packfile layout check](../HKX3/HKX/Internal/PackFileSerializer.cs#L132) |

## Stage 1. Pin an independent reference

The published Rust release supplied the deterministic reference. The capture records the source hash, toolchain, arithmetic flavor, options, binary32 input bits, fitted degree and knots, bounds, codes, header timing bits, offsets, and payload. It includes independent fixtures with recognizable numerical properties, successful fits, and fallback.

The upstream `compress_anim` tests check captured Win32 Havok 2010.2 results. They expect common structure with the official captures and byte-for-byte agreement on the `statics` and `noisy` cases. The C# parity tests compare directly with pinned Rust output to isolate differences introduced by the port. [Captured-reference tests](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs)

### Captured reference

The workspace fixture `data/havok-spline-reference/reference.json` contains three synthetic `CompressAnim` cases. `linear-tail` exercises mixed static and varying lanes, a shared frame, cubic compression, and the degree-one fallback in a two-frame tail. `gentle-cubic` samples a known Bézier curve and exercises varying `THREECOMP48` rotation and mixed scale. `statics` exercises track order, default and static lanes, ignored padding lanes, and a negative first-component tie in quaternion packing.

Each binary32 value in a `*_bits` field uses eight hexadecimal digits in numeric bit order. Transform samples are frame-major and each stored row is XYZW. `fits` holds separate calls into the unchanged upstream fitter on the fixture's exact block-local time grid. Fit attempts are in order, with the selected curve last. The harness compares selected degrees, byte knots, control counts, and scalar bounds with the encoder records. `output` captures those packed records, full timing and offsets, and the inner little-endian payload as hexadecimal bytes. The harness also reads the payload back with the upstream decoder and checks the analytic cubic controls and the linear tail's layout and fallback.

Run from the workspace directory that contains the repository as `HKX3/`. The commands use `data/havok-spline-reference/` under that directory for generated fixtures. The regenerator requires Python 3.12 or later and the recorded Rust and Cargo versions. It verifies the archive before extraction, runs the published Win32-capture suite in release mode, and uses the archive lockfile for the Rust dependencies. Choose a cache directory under the workspace. The example checks an existing capture byte for byte using a populated cache. Omit `--offline` to allow downloads from crates.io. If the capture is absent, omit `--check` to generate it. Use `--output` to select a separate fixture path under the workspace. [Reference generator](../tools/havok-spline-reference/regenerate.py)

```sh
python3 HKX3/tools/havok-spline-reference/regenerate.py \
  --cache-dir .havok-spline-reference-cache --offline --check
```

The generator uses `havok-formats` 0.10.0 for encoding and fitting and `serde_json` 1.0.154 for snapshots. The capture records the exact released manifest license expressions, versions, and checksums of the generator and upstream test dependencies. GPL-3.0-or-later, MIT or Apache-2.0 options, Zlib, and Unicode-3.0 cover the locked dependency set under GPLv3-compatible terms. [Published archive](https://static.crates.io/crates/havok-formats/havok-formats-0.10.0.crate) · [GNU license compatibility](https://www.gnu.org/licenses/license-list.html#GPLCompatibleLicenses)

## Stage 2. Translate the numerical fitter

The fitter keeps floating-point knots and four-component controls before conversion to byte knots and quantized controls. Its knot selection preserves source ordering, comparisons, and binary32 arithmetic. It accumulates components sequentially where parity depends on rounding. Verification uses the existing HKX3 double-precision basis evaluator for the packed result. [Pinned numerical fitter](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs) · [HKX3 packed evaluator](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L164)

1. The de Boor basis evaluation, single basis function for least squares, and clamped degree-one interpolant handle endpoints, repeated knots, and component order.
2. Inverse knot insertion retains the upstream work vectors, candidate error estimates, cumulative per-sample budget, tie order, candidate invalidation, and error bookkeeping.
3. The endpoint-constrained least-squares refit retains sparse basis entries, source accumulation order in the normal-equation operator, conjugate-gradient stopping behavior, residual recomputation, and ill-posedness checks. Exact degree elevation provides a fallback when a least-squares trial fails.
4. The fit selects the final degree and control count, including the degree-one fallback for a short cubic block. Fit refusal, malformed input, and packing failures remain distinct outcomes.

The [internal fitter](../HKX3/HKX/Internal/SplineFitter.cs) takes four-component samples on a finite, strictly increasing time grid. `Approximate` keeps the requested degree, while `Fit` selects degree one when the requested curve needs more controls than samples. A refused least-squares trial uses exact degree elevation or retains the current curve during the final refit. Malformed inputs raise argument exceptions, and a nonfinite basis value, curve evaluation, or squared distance raises an arithmetic exception. The result contains binary32 knots and controls in the input time domain.

The [fitter tests](../HKX3.Tests/SplineFitterTests.cs) cover analytic curves, repeated knots, knot removal budgets and ties, exact elevation, refit acceptance and refusal, and short-block fallback. To also compare both requested and selected curves with the Stage 1 capture, run this command from the workspace root.

```sh
HKX3_SPLINE_REFERENCE="$PWD/data/havok-spline-reference/reference.json" \
  dotnet test HKX3/HKX3.sln --filter 'TestCategory=SplineReference'
```

## Stage 3: Translate compression and map Skyrim output

Compression validates and snapshots dense interleaved input before the first block. It requires coherent frame and track counts, at least two frames, positive finite duration, finite participating components, and a block capacity from 2 through 256. It uses checked size and index arithmetic. Block windows share one frame. The final partial block fits on its own interval within the full block grid. Fresh compression derives duration and frame-interval bits through the chosen arithmetic path. An edit preserves the stored bits. [Frame grid](../HKX3/HKX/SparseTransformClip.cs#L75) · [Upstream encoder](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs)

The encoder uses mean-based channel classification and fits varying components of vector channels together. The quantizer uses bounds over the fitted controls. The parity path retains source truncation, signed zero where it affects output, clamping, and quaternion omission and sign bits. Knot rounding occurs once at the file conversion boundary before validation of packed integer knot order, degree, active domain, and control counts. [Local knot validation](../HKX3/HKX/Internal/SplineTransformCodec.cs#L476)

Skyrim-facing compression validates finite, nonzero source rotations, normalizes them as needed, and aligns signs across each full source track before slicing it into blocks. The Rust parity entry point consumes the four supplied components directly. Verification checks fitted controls after quaternion packing and decoded orientations after blending. It also measures the minimum unnormalized blend norm because local decode normalizes and sign-aligns controls. [Compression implementation](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs) · [Local rotation evaluation](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L125)

The transform-edit paths preserve unchanged channel bytes, encoded float records, and the declared mask area. Fresh compression derives mask size from track counts and computes record starts, float offsets, and padding as it writes blocks. Repacking validates populated seek tables before replacement and publishes only after block validation and packfile layout preflight. [Float relocation](../HKX3/HKX/Internal/SplineTransformCodec.cs#L535) · [Repack preflight](../HKX3/HKX/Internal/SplineTransformCodec.Encoding.cs#L272)

The internal `Compress` method returns a detached animation. The `SplineReference` tests check packed header bits and payloads against all three Stage 1 captures. The compression tests also cover Skyrim quaternion handling, block overlap, and serialization through a reopened binding. [Fresh compression workflow](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#fresh-compression) · [Compression tests](../HKX3.Tests/SplineAdaptiveCompressionTests.cs)

## Stage 4: Verify the Skyrim deliverable

The milestone used the checks below. The recorded motion measurements and packfile evidence follow the table.

| Check | Acceptance criteria |
| --- | --- |
| Numerical behavior | Test analytic linear and cubic curves, a repeated interior knot, exact degree elevation, successful and rejected refits, and an accumulated removal threshold. Use exact expectations for simple curves and compare selected controls and decisions with the Rust snapshots. |
| Packed representation | Parse emitted bytes through `Unpack` and compare headers, masks, degrees, byte knots, control counts and codes, offsets, and block alignment. Cover a minimal block, a 256-frame block, 257 frames with a two-frame tail, an exact multi-block boundary, and nondefault block capacity. Add static/default/varying masks, per-axis extrema, truncation and ties, mixed axes, and quaternion signs and near-180-degree paths. |
| Decoded motion | Check translation distance, scale error, and sign-independent angular error at the input frames, selected subframes, and both sides of shared endpoints. Use an analytic or independently specified reference for subframes because the subframe reference requires an interpolation rule or a continuous source. Report maxima per quantity in clip units, scale units, and degrees. The fitting tolerance acts before knot rounding, normalization, and packing. Use decoded-error limits independently of the fitter tolerance and document the chosen limits in each fixture. |
| Actual file | Serialize and reopen a synthetic Skyrim SE packfile through normal entry points, then check the packed and decoded animation. Use a synthetic binding and annotations to verify track order and metadata preservation. Where available, corroborate with the independent PyNifly decoder and retain its revision. [Binary round-trip fixtures](../HKX3.Tests/BinaryValueRoundTripTests.cs) · [Existing spline edit fixtures](../HKX3.Tests/SplineTransformSamplingTests.cs) |
| Failure and compatibility | Exercise array/count mismatch, zero or nonfinite rotation, invalid duration or degree, unsupported selectors, and malformed original seek data. Check that a failed operation leaves an edited animation untouched. Rerun the existing byte-exact spline/XML and no-op edit tests. Use only authorized Skyrim fixtures for corpus-level checks and report playback or corpus coverage separately. [Existing test commands](../README.md#run-the-tests) |

The smooth fixture had to use fewer controls than per-frame linear interpolation under the same error and packing criteria. A future caller-requested decoded-error guarantee would judge the final packed result. Any retries for that guarantee belong outside the parity path to preserve Rust-compatible output.

### Acceptance fixture and results

The [analytic motion test](../HKX3.Tests/SplineCompressionMotionTests.cs) compresses 33 frames in two 17-frame blocks, writes a Skyrim SE packfile with a binding and timed annotation, and reopens it. The source uses polynomial translation and scale and a rotation about Y that crosses 180 degrees. It evaluates both sides of the shared frame and each source and half frame against the continuous formulas in the test. Translation and scale errors use Euclidean distance. Rotation error uses the shortest sign-independent angular distance. Both packed representations must stay within 0.0015 clip units, 0.0015 scale units, and 0.15 degrees, with a raw blend norm above 0.99 at every probe. These fixture limits are independent of the fitter tolerances.

| Representation | Controls | Payload bytes | Max translation error (clip units) | Max scale error (scale units) | Max angular error (degrees) | Min raw blend norm |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Adaptive | 24 | 320 | 1.77114e-6 | 1.79211e-6 | 0.00466628 | 0.999348443 |
| Per-frame linear with the same selectors | 102 | 864 | 5.42061e-5 | 5.46464e-5 | 0.00466628 | 0.999992299 |

The synthetic fixture at `data/havok-spline-reference/stage-4-motion.hkx` is exported by the motion test below. Its recorded SHA-256 is `ed6872772a3e7f6d6b0bcc8a058d427ca65a2e739b99e75662c16784205d70e7`. The independent verifier uses the GPLv3 Skyrim decoder at revision `ac3c1453a5efa44f580033205ecaf5be9a005eed` and Python 3.11 or later, with no third-party Python packages. The recorded run used Python 3.14.10. PyNifly verified the header, binding, annotation, and 33 integer frames, including one value at the shared frame. Its maximum errors were 1.74594e-6 clip units, 1.80939e-6 scale units, and 0.00466559 degrees. [PyNifly verifier](../tools/verify-spline-pynifly.py) · [Pinned PyNifly license](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/LICENSE)

Run these commands from the workspace root to execute the self-contained checks, regenerate the packfile, and cross-check it with a checkout of the pinned PyNifly revision. The verifier defaults to `PyNifly/` under the workspace. Pass `--pynifly` to select another checkout within the workspace. The `SplineVerification` category selects the focused packed layout, motion, and failure tests. The `SplineReference` category selects the captured Rust comparisons.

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

- Both arithmetic flavors are explicit options. The parity tests compare deterministic Rust bytes for the binary32 operations in `Games`, the wider intermediate expressions narrowed at corresponding points in `CompressAnim`, quaternion omission ties, and flavor-specific zero-control behavior.
- The port added per-track tolerances and degrees, 8-bit and 16-bit translation and scale selectors, `THREECOMP40`, and uncompressed four-single quaternion controls. Raw payload compression supports upstream degree two. The Skyrim spline codec accepts degrees one and three. Skyrim degree-two output would require a supported decoder path with fixtures. [Local degree gate](../HKX3/HKX/Internal/SplineTransformCodec.Compression.cs#L220)
- An independent Win32 fixture verifies the `THREECOMP40` zero code. Adaptive compression, sparse editing, and decoding use the pinned midpoint of 2047. [Pinned quantizer](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs) · [Local 40-bit decode](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L215)
- Fresh compression handles zero or one float track, including float-only input, with the upstream binary32 constant record and 16-bit spline record, shared-grid timing, flags, and alignment. The edit and replay paths preserve existing multi-float tails. Creating several new float tracks would be an extension to upstream parity. [Pinned float records](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs) · [Local float traversal](../HKX3/HKX/Internal/SplineTransformCodec.cs#L535)
- Golden cases cover eligible and ineligible final blocks for the optional zero-filled 16-byte Elden Ring guard. The raw parity payload supports that option. Skyrim SE output rejects it. The parity checks cover the compressed payload and its metadata. [Pinned block writer](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs)

### Parity capture and Skyrim compatibility

The 11-case parity capture at `data/havok-spline-reference/parity-reference.json` exercises both arithmetic flavors, degrees one through three, per-track settings, all upstream selectors, flavor-specific zero and tied quaternion controls, one float track with and without transforms, and enabled, disabled, eligible, and ineligible guard cases. The test compares timing bits, offsets, and every payload byte from `CompressPayload`. The Skyrim-facing `Compress` overload also accepts both flavors, per-track settings, and one float track, including float-only clips. Its supported quaternion selectors are `THREECOMP40`, `THREECOMP48`, and uncompressed, and its supported degrees are one and three. [Options](../HKX3/HKX/Internal/SplineCompressionOptions.cs) · [Compression tests](../HKX3.Tests/SplineAdaptiveCompressionTests.cs)

The independent Win32 Havok 2010.2 `statics` capture stores `ff f7 7f fe 0f` for the known 90-degree X rotation on track 1. Its two zero lanes have code 2047. HKX3 reproduces those bytes and decodes both lanes to zero. With PyNifly's 2049 midpoint the same lanes decode to `−0.000690872` each and the orientation differs by about 0.158 degrees. HKX3 applies its single 2047 midpoint when decoding any `THREECOMP40` record, including bytes produced by older encoders. Exact record replay retains the stored bytes. [Win32 comparison source](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs#L65-L105) · [Pinned PyNifly decoder](https://github.com/BadDogSkyrim/PyNifly/blob/ac3c1453a5efa44f580033205ecaf5be9a005eed/io_scene_nifly/hkx/anim_fo4.py#L263)

From the workspace root, verify the parity capture offline and run both sets of Rust comparisons. Use the same cache as for the [Stage 1 capture](#captured-reference). If the cache is empty or the parity capture is absent, use the same generator options described there with `--parity`.

```sh
python3 HKX3/tools/havok-spline-reference/regenerate.py \
  --cache-dir .havok-spline-reference-cache --offline --parity --check
HKX3_SPLINE_REFERENCE="$PWD/data/havok-spline-reference/reference.json" \
HKX3_SPLINE_PARITY_REFERENCE="$PWD/data/havok-spline-reference/parity-reference.json" \
  dotnet test HKX3/HKX3.sln --filter 'TestCategory=SplineReference'
```

## Effort and exit criteria

The original plan estimated 12–24 active agent-hours for the first integrated Skyrim deliverable, including 4–8 hours for the fitter, 3–6 for packing and HKX3 integration, and 5–10 for comparisons and regression checks. The estimate assumed reuse of the writer and test fixtures. Its upper end allowed for additional regression coverage at full-frame boundaries, exact spline edits, and numerical thresholds.

The parity milestone estimate was 24–48 active agent-hours total. Both estimates included implementation and fixture comparisons and assumed access to the synthetic inputs. They excluded time waiting for authorized game assets or an in-game session.

The first milestone's evidence covers internal compression, ordinary packfile serialization and reopening, decoded-error limits for the synthetic fixture, and exact-replay regressions. The parity milestone adds the pinned Rust comparisons for the two arithmetic flavors, selectors, degrees, and float cases. Whole-corpus compression parity and 64-bit Skyrim runtime playback need their own acceptance evidence.
