# Source analysis of Havok spline compression

This walkthrough follows the spline compressor in the published `havok-formats` 0.10.0 crate. The release archive identifies source revision `fa2697877d204b7680907bedcb7854db03389b65` and has SHA-256 `17348be1d489c2cd2290f94c40a00722d91d8fa3374467f0571e5587779f066f`. Source line ranges are inclusive and use the physical lines of that release. Each range groups statements that share one operation. The two compressor files are covered in full, including their inline tests. The supporting block writer and the decoder checks relevant to the generated output are covered below. [Published archive](https://static.crates.io/crates/havok-formats/havok-formats-0.10.0.crate) · [Mathematics report](havok-spline-compression-mathematics.md) · [C# development plan](havok-spline-compression-csharp-plan.md)

The public spline module re-exports the encoder. The call path is `encode` → `encode_blocks` → channel classification → `approximate` → channel-specific quantization → `SplineBlocks::write` → inner `hkaSplineCompressedAnimation` data and timing. `encode_blocks` returns the typed, already quantized records and the source frame count. `approximate` is an internal routine that returns the unquantized controls. The writer emits the inner byte stream, while a container writer supplies the version-specific HKX object and fixups. [Public exports](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline.rs#L64-L75) · [HKX3 packfile writer](../HKX3/HKX/Internal/PackFileSerializer.cs)

## Encoder orchestration and control packing

The following inclusive ranges cover every physical line of the production `src/spline_encode.rs` in the published 0.10.0 crate. Adjacent statements, comments, and blank lines are grouped when they implement one operation. [Pinned encoder source](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs)

### Contracts and arithmetic (lines 1–196)

| Lines | Operation |
|---|---|
| 1–13 | Defines the pipeline from uniformly sampled interleaved data to overlapping block records. Lane classifications determine which parts contain a spline, the four-dimensional fitter supplies shared controls, and the encoder quantizes those controls for storage. |
| 14–24 | States the scope of the upstream observations. Rewriting already stored records is a block-layout result. New fits use this crate’s deterministic scalar arithmetic and may differ from the historical compressors’ control values. The historical Win32 path also fitted in wider arithmetic. |
| 25–38 | Requests Clippy checks for arithmetic side effects, unchecked indexing, and truncating casts. Imports sampled and compressed animation models, typed stored records and quantizers, the private fitter, and the structured error constructor. |
| 39–50 | Holds four independent tolerances in `TrackParams`. Translation uses the animation’s length unit, rotation uses four-dimensional quaternion distance, and scale and float values use their native units. |
| 51–65 | Stores a degree for each part and independent quantizers for translation, rotation, and scale. The advertised degree interval is 1–3. Float-track spline values have a fixed 16-bit control representation. |
| 66–85 | Defaults each tolerance to `0.001`, each degree to 3, translation and scale to 16-bit controls, and rotation to `THREECOMP40`. |
| 86–102 | `TrackParams::compress_anim` overrides the rotation quantizer and rotation tolerance on the other defaults. |
| 103–118 | `EncodeParams` stores the block frame limit, one settings record per transform and float track, the optional Elden Ring guard request, and the arithmetic flavor. Blocks have 2–256 frames and the encoder accepts at most one float track. |
| 119–135 | `uniform` replicates one track settings record across each track list, selects 256 frames per block and `Games`, and copies the requested guard flag. |
| 136–155 | `EncodeParams::compress_anim` selects `CompressAnim`, uses the 256-frame uniform defaults with the two rotation overrides, and disables the Elden Ring guard. |
| 156–172 | Defines the arithmetic distinctions. `Games` uses binary32 intermediates for these expressions, chooses the last tied dominant quaternion component, and permits the zero-to-NaN normalization path. `CompressAnim` uses wider intermediates at selected steps, chooses the first tied component, and leaves a zero quaternion zero. Both call the same binary32 fitter. |
| 173–187 | `wide` converts a binary32 value to its exact binary64 value. `narrow` rounds a binary64 result to binary32. These operations model the code’s chosen wider expressions, with binary64 as its approximation of historical x87 arithmetic. |
| 188–196 | Declares neutral four-lane points for translation/float, rotation, and scale, and the pre-rounded binary32 multipliers near $2047\sqrt{2}$ and $16383\sqrt{2}$ for quaternion component codes. Translation/scale embed a zero fourth lane. |

### Validation, timing, and classification (lines 197–349)

| Lines | Operation |
|---|---|
| 197–210 | `frames_of` divides sample counts by the declared channel count. A count of zero tracks contributes no frame count. Nonzero track counts reject an incomplete interleaved frame. |
| 211–228 | Compares the resulting transform and float frame counts when both exist. Uses the available count otherwise, rejects no tracks and fewer than two frames, then returns the common count. |
| 229–238 | `usize_to_f32` converts counts through `u32` and rejects values beyond $2^{24}$ to keep every admitted integer exact in binary32. |
| 239–249 | `linspace` allocates $m+1$ samples for $m$ intervals and inserts the endpoints exactly. For zero intervals the first branch would return only the start. The validated block partition normally supplies at least one interval. |
| 250–258 | Interior samples use $a+(i/m)(b-a)$. `Games` evaluates in binary32, while `CompressAnim` widens the expression and rounds the finished result. |
| 259–267 | `block_seconds` computes duration divided by the total clip intervals, times the block interval count, with the matching flavor’s precision. |
| 268–281 | `normalized` takes the squared norm with the fitter’s binary32 dot product in `Games`. In `CompressAnim` it squares and adds in binary64, narrows the squared norm, and returns zero if the narrowed value is zero. |
| 282–285 | Multiplies by the binary32 reciprocal square root. A zero vector on the `Games` path therefore yields NaN components. |
| 286–293 | `Part` transports the classified flag byte, mean point, and an optional fitted curve from analysis to quantization. |
| 294–308 | `part` receives times, samples, degree, tolerance, neutral point, and a rotation marker. Requires a first sample and seeds the lane sums and extrema with it. |
| 309–317 | Accumulates lane sums in sample order and updates minima and maxima using strict comparisons. Equal values select the later operand, which matters for signed zero. |
| 318–327 | Builds the reciprocal-count mean. For rotation, tests the mean’s binary32 squared norm and normalizes it in the selected flavor if positive, or stores zero as the intermediate mean. |
| 328–337 | A lane is static-like when both extremes lie within tolerance of the mean. A static-like lane farther than tolerance from the neutral value sets its low-nibble flag. A nonstatic lane sets its high-nibble flag. Static-like lanes near neutral set neither. The two comparisons can compound, so an omitted scalar component can lie up to approximately twice the configured tolerance from neutral. |
| 338–349 | Any high-nibble flag triggers one fit over all lanes of the part with the requested degree. If the fit has more controls than frames, repeats at degree 1. Returns the mean and flags even when a curve exists, since a vector may contain both static and spline lanes. |

### Knots, scalar codes, and quaternion codes (lines 350–496)

| Lines | Operation |
|---|---|
| 350–355 | `knot_bytes` allocates a byte vector, converts the degree, and maps each time in seconds to a frame index by truncating $k f_s + 0.5$. This rounding occurs after fitting and uses binary32 in both flavors. |
| 356–371 | Rejects nonfinite or out-of-range converted knots through the half-open range check, then appends the byte. Keeps order and repeated knots and returns degree plus byte vector. Structural validation when writing is a separate step. |
| 372–380 | `quantize` computes $d=(v-l)/(h-l)\,Q$ for inclusive code maximum $Q$. `Games` performs the operations in binary32 and then widens the result for branching. `CompressAnim` uses binary64 throughout the ratio and multiplication before truncation. |
| 381–395 | Maps a NaN or out-of-range low result to zero, maps an out-of-range high result to $Q$, and truncates the other nonnegative results to an unsigned code. A control in a finite zero-width range produces the zero code. |
| 396–411 | `three_component` applies quaternion-specific truncation toward zero. Nonfinite or out-of-signed-32-bit-range products select the signed 32-bit minimum. The code wraps the zero-bias addition at 32 bits, then saturates to signed 16 bits for subsequent bit assembly. |
| 412–423 | `largest` computes the absolute components. `Games` finds the maximum and the final component meeting it. When every component is NaN, the fallback index is zero. |
| 424–435 | `CompressAnim` scans starting at component zero and changes the winner on a strict increase, retaining the first tied component. |
| 436–447 | `pack` returns four binary32 components for `Uncompressed`. The two three-component variants identify the omitted largest-magnitude component and its sign, and choose the scale, levels, and zero code of 2047 or 16383. |
| 448–458 | Visits the three retained lanes in original component order. `Games` multiplies by the pre-rounded binary32 scale, then widens the product. `CompressAnim` first computes the binary32 scale from the binary32 square root of two and levels, then multiplies the component and the rounded scale in binary64. Both send that product through `three_component`. |
| 459–469 | The 48-bit encoding stores three words. The low 15 bits carry each ordinary retained code, and the top bits of the three words carry the omitted index’s low bit, its high bit, and the omitted sign, respectively. This implementation ORs the flags into the signed integer’s bit pattern, preserving sign bits from the sentinel case. |
| 470–484 | The 40-bit encoding interleaves three ordinary 12-bit lane codes across five bytes, with omitted index in bits 36–37 and omitted sign in bit 38. Arithmetic shifts and low-byte extraction reproduce the sentinel code pattern as well. This bit assembly must preserve propagation from a negative sentinel independently of the ordinary mask layout. |
| 485–496 | `bounds` computes extrema of the **control** values per lane, again selecting the later operand on ties. The zero fallback seeds an empty input defensively. Cubic controls and source samples can have different extrema. |

### Stored records and block loop (lines 497–774)

| Lines | Operation |
|---|---|
| 497–509 | `vector` initializes XYZ as absent, quantizes one shared knot vector when the part has a curve, and computes shared-curve control bounds lane by lane. |
| 510–526 | A spline-flagged lane requires the curve, keeps its minimum and maximum control, and quantizes every control using that lane’s bounds and the selected 8- or 16-bit code range. |
| 527–538 | A static-flagged lane keeps its mean as binary32. The record carries the original flags, selected quantizer, optional shared knots, and three lane records. |
| 539–554 | `rotation` uses one curve for the whole quaternion. It converts the curve knots and normalizes and packs each four-dimensional control separately. This post-fit normalization can change the sampled curve. |
| 555–566 | A non-spline with any static flag stores one packed, normalized mean quaternion. With no active flags it stores an absent rotation. The flag byte and selector remain part of the typed record. |
| 567–576 | `float` stores the lane-zero mean as a binary32 static when there is no curve, including a neutral input. Otherwise uses the lane-zero bounds of the controls. |
| 577–588 | Returns the byte knots, binary32 bounds, and lane-zero controls quantized with $Q=65535$. Float spline controls use this one representation. |
| 589–599 | `check_params` validates all four degree settings separately and identifies the offending track and channel in an error. |
| 600–612 | Rejects negative or nonfinite tolerances. Tolerances of zero are allowed. |
| 613–621 | `finite` checks the first three translation and scale components and all four quaternion components. The unused translation/scale fourth lanes are skipped. Finite nonunit quaternions and sign-discontinuous sample sequences pass this check. |
| 622–630 | `encode_blocks` requires interleaved track storage and calls `frames_of` for a consistent source grid. |
| 631–647 | Checks that there is exactly one parameter record per declared track and enforces the single-float-track limit. Invalid settings produce an error before allocating compressed blocks. |
| 648–665 | Validates 2–256 frames per block, all track settings, positive finite duration, and finite sampled lanes. Finite inputs can still create nonfinite intermediates at extreme magnitudes. |
| 666–679 | Converts integer counts, chooses flavor, and computes the binary32 frequency as the reciprocal duration times $F-1$ in that order for $F$ clip frames. Computes $\lceil (F-1)/(B-1)\rceil$ blocks for block capacity $B$ with saturating count arithmetic and starts at frame zero. |
| 680–686 | Calculates the current frame count, includes a shorter tail when needed, creates local sample times from zero to the block duration, and defines the absolute source-frame range. |
| 687–696 | For each transform track, looks up input at `frame * trackCount + track` with checked arithmetic and allocates separate position, rotation, and scale sample lists. |
| 697–704 | Copies translation and scale XYZ into four-lane points with zero fourth lanes. Copies quaternion lanes without normalizing the input samples or aligning neighboring signs. |
| 705–731 | Classifies and fits the three parts with independent degree and tolerance settings. Their neutral values are zero translation, identity rotation, and unit scale. Rotation alone enables mean normalization in classification. |
| 732–737 | Turns the three parts into typed stored vector and rotation records with the requested quantizers and preserves transform track order. |
| 738–748 | Reads the scalar sample at `frame * floatTrackCount + track` through checked indexing and embeds it in lane zero of a four-lane point. |
| 749–763 | Classifies and fits float data using the float degree and tolerance and zero neutral value. Converts a neutral classification into static so each declared float track has a payload record. |
| 764–774 | Appends the block and advances by its interval count, sharing the previous final sample. Requests the final guard only when the caller enabled it and `guard_applies` confirms the pattern, then returns typed blocks and the original count. |

### Packed animation result (lines 775–816)

| Lines | Operation |
|---|---|
| 775–783 | `encode` wraps `encode_blocks` and calls the typed block writer. Like the underlying operation, this accepts uniformly sampled interleaved input. Its result is an animation object and block payload for a container writer. |
| 784–790 | Checks frame and block counts for the header, computes binary32 frame duration, and calculates the full nominal block duration with the selected flavor using the configured interval limit, including for a short final block. |
| 791–798 | Emits the spline class and animation-kind enum while copying duration, declared track counts, extracted motion, and annotation tracks. Target container enum values must be mapped by the container writer. |
| 799–816 | Copies header counts, mask size, reciprocal block duration, frame duration, generated block and float-block offsets, and payload bytes. The optional per-track offset arrays are empty and endian is zero for little endian. |

### Encoder tests

The inline test module covers the rest of the file. Its comparison helper measures decoded translation and sign-invariant four-dimensional quaternion distance at original sample frames. These discrete-frame checks leave continuous-time bounds and Skyrim SE runtime behavior open. [Pinned inline encoder tests](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_encode.rs#L817)

| Lines | Coverage |
|---|---|
| 817–904 | Test-only lint allowances, neutral transform, frame-major source generator, default encoder configuration, and independent readback helper for worst position and rotation error. |
| 905–963 | Absent and constant vector parts, whole-quaternion static data, and static scale. Checks actual flags and that no vector knots are needed. |
| 964–995 | Zero float track encoded as static, then a moving float track with byte knot endpoints, 16-bit quantized endpoint codes, mask padding, and decoded values within the fixture’s threshold. |
| 996–1019 | A linear position channel in an end-clamped cubic span with four controls, near-ideal integer codes, and a decoded maximum-position check. |
| 1020–1057 | Recovers the four controls of a gentle cubic Bézier source. The comment distinguishes the same algorithm’s possible degree-one fallback on stronger motion. |
| 1058–1099 | Scalar control range and actual mask selector for 8- and 16-bit storage. Checks degenerate bounds, midpoint truncation, full-scale saturation, and below-range saturation. |
| 1100–1134 | Two block grids for a 300-frame source, checking overlap from measured final local knot locations and decoded position error. |
| 1135–1157 | Exact binary32 header timing bits, mask size, empty per-track offsets, and the emitted animation type. |
| 1158–1188 | Guard appears only for the permitted final rotation selector and padding, with an absent rotation included in the fixture. |
| 1189–1259 | Extracts 40-bit words for comparison, checks identity, tied maximum, sign and truncation, NaN/sentinel states, representative 40-/48-bit readback errors, and exact uncompressed control readback. |
| 1260–1282 | Smooth multi-track animation tests decoded sample-frame position and sign-invariant quaternion errors after writing, including quantization effects. |
| 1283–1323 | Checks diagnostic categories for noninterleaved data, one frame, nonfinite samples, wrong track-parameter count, invalid degree, negative tolerance, multiple float tracks, invalid block size, and zero duration. |
| 1324–1348 | Tests the Win32-tool rotation overrides and verifies all the remaining track defaults. |

The external `tests/compress_anim.rs` suite generates six synthetic cases covering all three rotation selectors, static/default data, block overlap, and a noisy degree-one fallback (lines 24–150). It reads captured headers and payloads (151–210), then compares record selections and knot vectors (211–235) and bounds and scalar control integers within explicit tolerances (236–269). The main test checks header bits and block offsets on all six cases, byte identity on the static and noisy cases, and bounded fixture-level differences in the remaining controls (270–333). A second test checks that the `Games` flavor chooses the same flags and knots on those cases (334–355). An ignored helper writes synthetic input descriptions when explicitly configured (356–398). [Pinned Win32 oracle fixtures](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs)

The optional corpus suite in `tests/spline_encode.rs` checks exact stored-block replay (109–130), compares re-encoded timing fields and asserts mean decoded position and hemisphere-aligned quaternion errors below the sample threshold (131–207), and verifies whole tagfile replay and selective animation replacement (223–252). If no corpus is configured, the corpus loops have no fixtures to run. These tagfile tests cover upstream Sekiro and Elden Ring inputs. [Pinned corpus tests](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/spline_encode.rs)

## Curve fitting in `spline_fit.rs`

Line numbers are physical, one-based lines in the published 0.10.0 crate. The fitter returns a degree, nondecreasing clamped knots in the input parameter units, and four-component floating-point controls. Packing the knots and controls happens in the encoder. The class of algorithm is Piegl and Tiller's global approximation with a sample error bound, as identified in the module. [Pinned `spline_fit.rs`](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs)

### Data model and evaluation

Two basis evaluators share the same knot conventions. [Source lines 1–208](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs#L1-L208)

| Lines | Behavior |
|---|---|
| 1–16 | Describe the degree-one seed, knot reduction, optional least-squares fitting, exact degree-elevation fallback, and final reduction. The fitter works in `f32` on frame-time parameters and measures Euclidean error over all four lanes. |
| 17–30 | Set lints for arithmetic, indexing, and narrowing, import error types, define a point as four `f32` lanes, and cap the degree at three. |
| 31–59 | `bug` turns invariant failures into a spline-fit error at offset zero. `at` and `slot` check read and write indices. `add`, `sub`, `iadd`, and `isub` check unsigned and signed index arithmetic. |
| 60–86 | `scaled`, `minus`, `plus`, and `divided` act componentwise. `dot` reduces products from X to W in expression order. `distance` takes the square root of the dot product of the difference with itself. |
| 87–105 | `Curve` holds degree, knot vector, and the ordered controls. `last` and `last_knot` return checked last indices. The structural relation is knots = controls + degree + 1. |
| 106–115 | `span` gives the upper domain endpoint to the last span. It starts a binary search between the degree index and the index after the last control. |
| 116–130 | Interior lookup uses half-open spans. Search failure becomes a fitter invariant error when the midpoint ceases to move. |
| 131–137 | `basis` allocates fixed local work arrays and seeds the degree-zero basis with one. |
| 138–152 | At each increasing order, compute left and right knot distances, divide by their combined interval, and distribute each previous basis term into its two contributions. Carry the rightmost contribution into the added slot. The active-span recurrence assumes a valid, nonempty span. |
| 153–166 | `Curve::at` selects the span, evaluates its basis, and accumulates its degree + 1 active controls from `span - degree` forward. |
| 167–176 | `one_basis` returns one for the clamped endpoint basis at its endpoint and zero outside the selected basis's half-open support. It supplies one column of the fit and the single basis needed to bound a removal. |
| 177–191 | Seed degree-zero membership for the basis's knot intervals. At each degree, initialize the pending contribution from the first basis term and skip its division when its weight is zero. |
| 192–208 | Combine the saved term with the next lower-order term in place. A zero term contributes directly without dividing through a repeated-knot interval. Return the first slot after the final degree. |

### Knot removal and error budgets

A removal commits only after the caller accepts the candidate’s local bound. [Source lines 209–435](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs#L209-L435)

| Lines | Behavior |
|---|---|
| 209–233 | `last_of_run` identifies the last copy of a knot. `multiplicity` counts equal values throughout the vector. `distinct` counts adjacent run changes plus one, assuming the fitter's nonempty, ordered knots. |
| 234–248 | `Removal` saves a bounded scratch array and the current control and scratch indices of the left and right reconstructions. The terminal indices say whether those passes crossed or met. |
| 249–260 | Pick the affected control range from the knot's last index `r`, multiplicity `s`, and degree `p`. Copy the two unchanged controls just outside that range into scratch to seed the inverse calculation. |
| 261–282 | Walk toward the center, undoing knot insertion from both directions. The forward equation divides by the insertion weight after subtracting the known left contribution. The backward equation uses its complement after subtracting the known right contribution. Return both proposed reconstructions for the caller to evaluate. |
| 283–290 | `removal_bound` computes the scratch reconstruction, then turns its disagreement into a scalar local bound. It is used to rank candidate knots. |
| 291–298 | When the passes cross, use the Euclidean distance between the two reconstructions nearest the center, which would coincide for an exactly removable knot. |
| 299–309 | When they meet, compute the central insertion weight and compare the existing middle control with the reinsertion blend of the reconstructed neighbors. |
| 310–324 | `remove_knot` recomputes scratch for the chosen candidate and rejects a NaN discrepancy. Acceptance against the error budget belongs to the caller. |
| 325–343 | Copy reconstructed controls into the affected slots, shift knots left after `r`, and compact controls starting at `floor((2r - s - p) / 2)`. Truncate both arrays by one. |
| 344–362 | `first_at_least` finds the first source time greater than or equal to a bound. `bounds_between` resets a range of candidates to infinity and evaluates the last copy of each knot run. |
| 363–376 | `remove_within` allocates one candidate bound per knot and one tentative error per sample. It initializes only the interior knot range, outside the clamped endpoint runs. |
| 377–389 | Linear scan selects the first strictly smallest bound, preserving knot-index order for ties. Stop when the remaining minimum is infinity. |
| 390–398 | Compute the index of the affected degree-`p` basis and its coefficient correction. Even `p + s` yields `alpha = 0` and index `r - (p + s) / 2`. The odd case evaluates an insertion ratio using its neighboring knots. |
| 399–406 | Binary-search the affected basis's half-open support in the source times. Within that range, add `bound * (1 - alpha) * basis` to each saved sample error and track the worst tentative value. This adds a displacement bound by the triangle inequality. |
| 407–415 | Accept when the worst affected error is at most the requested tolerance. Copy the tentative errors, remove the knot, and stop when the curve consists of the two endpoint runs. |
| 416–428 | Remove the stale candidate slot. After the knot and control shift, advance both limits of the locally affected candidate range to knot-run ends and recompute its bounds. |
| 429–435 | Mark a rejected candidate infinite until an accepted change refreshes that neighborhood. Return the decrease in the number of controls. This greedy reduction chooses candidates using the current curve and budgets. |

### Degree elevation

The fallback preserves the existing curve while raising its degree. [Source lines 436–656](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs#L436-L656)

| Lines | Behavior |
|---|---|
| 436–454 | `elevate_knots` builds a knot vector with one extra occurrence of each distinct value, including both endpoints. The reported count excludes the two endpoint additions. This prepares a higher-degree basis for a new fit. |
| 455–467 | `lower_knots` drops the last occurrence in each equal run. The orchestration uses it to check that the trial knot elevation is reversible. |
| 468–481 | `binomial` evaluates small binomial coefficients through checked integer multiplication and division, then converts the result through `u16` to `f32`. |
| 482–495 | `elevate_curve` begins the exact-shape fallback. Increase degree by one, refuse a result above three, and size the new controls and knots based on the number of distinct old knots. |
| 496–512 | Initialize endpoint Bézier elevation coefficients to one, compute the first half of the coefficient matrix from binomial ratios, and obtain the second half by symmetry. |
| 513–532 | Allocate working arrays for the current Bézier controls, their elevated values, controls carried to the next segment, and insertion weights. Seed the first elevated control and the first clamped knot run. |
| 533–552 | Find the next run of equal knots, count its multiplicity, and set the range of elevated segment controls to retain between adjacent segments. Signed counters allow the algorithm's initial negative sentinel. |
| 553–575 | If the right knot needs insertions to isolate a Bézier span, derive the insertion weights and repeatedly blend adjacent controls. Save boundary controls for the next segment. |
| 576–583 | Multiply the segment's Bézier controls by the precomputed elevation coefficients, accumulating each new control in lane order. |
| 584–604 | When the preceding join needs additional recombination, walk inward on both sides of the join and reconstruct controls by blending. Left blends modify the previously emitted controls. Right blends choose either a knot-specific ratio or the common boundary factor. |
| 605–620 | Apply those right blends, advance the two control indices, and expand the join range between passes. This recombination drops extra copies the Bézier decomposition introduced at the join. |
| 621–631 | Once past the first span, emit the preceding knot with its elevated multiplicity. Append the retained interval of elevated Bézier controls. |
| 632–647 | Carry reconstructed controls into the next span and fill the remainder from the old control polygon. At the final span, write the right endpoint as a clamped run. |
| 648–656 | Check the expected ending knot index, then replace the entire curve with the new controls, knots, and degree. Shape preservation is exact in real arithmetic, subject to the implementation's `f32` rounding. |

### Constrained least squares and top-level fit

The fitter alternates candidate removal with attempts to improve the control positions. [Source lines 657–902](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs#L657-L902)

| Lines | Behavior |
|---|---|
| 657–663 | `Normal` stores nonzero basis entries as ordered `(row, column, value)` triples and records the row count. |
| 664–681 | `multiply_add` first accumulates `A x` by sample row and then adds `Aᵀ(A x)` by control column. This computes the normal-matrix product implicitly. `inner` computes an ordered scalar product. |
| 682–698 | `conjugate_gradient` computes the initial residual `b - AᵀA x`, uses it as the first search direction, and tests its squared length against `tolerance²` with strict inequality at the top of each iteration. The cap is 50 steps. |
| 699–718 | Form the normal-matrix product with the current direction, divide the current squared residual by its directional curvature, and update the controls. Update the residual incrementally except on step 50, when it is formed again from the current iterate. |
| 719–728 | Update the direction with the quotient of successive squared residuals. The function reports failure after step 50. The iteration cap prevents another convergence test after that recomputation. |
| 729–750 | `well_posed` marks spans containing a source time at least `margin` inside both bounds. It rejects a nonempty span with no mark. This is the implementation's span-coverage check. Rank and conditioning also depend on the actual basis matrix. |
| 751–761 | `least_squares` sets the numerical margin and solver tolerance to `1e-5`. It declines a trial whose control count exceeds the source sample count. |
| 762–775 | Assemble the sparse collocation matrix in sample-major, control-minor order. Use only interior samples and interior controls because the endpoint values are fixed. |
| 776–785 | Take the first and last samples as endpoint controls and subtract both endpoint basis contributions from every interior sample. |
| 786–797 | Accumulate the four lanes of `Aᵀ` times those adjusted samples, in increasing sample order within a control column. Decline baselines that fail span coverage. |
| 798–817 | Seed interior controls from the first consecutive interior samples. Solve four independent normal systems with the same basis matrix. If any lane fails, abandon the whole trial. |
| 818–836 | Reassemble fixed endpoints and solved controls, then measure the four-lane distance of each source sample to its fitted value. Decline a trial when a sample exceeds `1.1 * tolerance`. The comparison only sees sampled times. NaN distances pass this particular `>` test. |
| 837–844 | `update_errors` replaces the carried bounds by direct distances at source times after a fit or elevation. |
| 845–856 | `approximate` accepts degrees one through three and checks for at least two samples and equal point/time counts. Its caller supplies valid ordered sample times. |
| 857–868 | Seed the degree-one polyline with every sample as a control and every sample time as a knot, duplicating the end times for clamping. Start all source-frame errors at zero. |
| 869–877 | Run greedy knot removal at each degree. If more degrees remain, clone the reduced curve, increase all knot multiplicities, raise the degree, and resize the candidate control vector. |
| 878–891 | Try least squares on the elevated knot vector. On an unacceptable trial, check reversibility of the knot changes, restore the saved curve, and elevate its degree with the shape-preserving algorithm. Refresh actual source-frame errors after either branch. |
| 892–902 | Return immediately when the target-degree removal dropped no knots. Otherwise try one final least-squares fit, refresh errors, and perform one last greedy removal. A fitted residual can remain as high as `1.1 * tolerance`, since later per-removal checks use the original tolerance only within the relevant basis support. |

### Fitter tests

The unit fixtures exercise the mathematical representation before packing. [Source lines 903–1059](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_fit.rs#L903-L1059)

| Lines | Coverage |
|---|---|
| 903–953 | Test-only scaffolding, a deterministic linear congruential generator, inclusive evenly spaced times, and a cubic fixture with a repeated interior knot. |
| 954–969 | Sample both endpoints and the interior. Check partition of unity and agreement between the active-span basis and the single-basis evaluator to `1e-6`. |
| 970–998 | Elevate representative degree-one and degree-two curves. Assert the new degree and knot count, then check 51 sample evaluations agree within `1e-5`. |
| 999–1025 | Remove the middle knot from a straight line and verify its original curve to `1e-6`. Confirm that a bent line yields a nonzero removal bound of one. |
| 1026–1059 | Fit seeded noisy curves at each supported degree. Assert the degree and expected knot count and measure the worst source-time residual against `1.1 * tolerance`. The test stops before knot rounding and control quantization. |

## Supporting block writer in `spline_data.rs`

The typed records distinguish absent, static, and spline lanes, two scalar widths, three quaternion encodings, and constant or 16-bit spline float tracks. The same records can be populated by the encoder or by reading an existing stream. A lossless replay result from these records is evidence about layout and preservation. A sample-to-stream differential test also exercises classification, spline fitting, and quantization. [Record definitions](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs#L19-L332)

| Lines | Operation |
|---|---|
| 778–795 | Require at least one block. Take the transform and float counts from that block, reject more than one float, and calculate the four-byte-aligned mask area. |
| 796–810 | Create a new writer and offset arrays. Each block must agree with the first about both track counts. |
| 811–817 | Record the absolute block start, write the block with a contextual error on failure, and record the float start relative to that block. Save the last block's guard eligibility. |
| 818–834 | If the guard flag is set, require the final block to qualify and append 16 zero bytes. Return the data, both block offset arrays, and the mask area length. The guard predicate uses 40-bit rotation with fewer than three bytes from the final rotation end to the aligned block end, and the block writer restricts it to blocks without floats. [Guard predicate](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs#L584-L596) |
| 835–848 | Determine guard eligibility by emitting the last block into scratch storage at offset zero. Every real block starts at a multiple of 16, so the relative alignment is the same. An empty block list is ineligible. |
| 849–860 | Compute the mask length by rounding up four bytes per transform plus one per float. Check conversions from native sizes to the stored 32-bit offset and size fields. |
| 861–881 | The writer owns a byte vector, fills gaps with zeros, pads to a requested boundary, and writes little-endian binary32 and unsigned 16-bit values. |
| 882–899 | Validate the knot count against the number of controls and degree. Require degree 1–3, more controls than the degree, and nondecreasing knot bytes. The writer's knot validation is structural. |
| 900–916 | Store control count minus one as a nonnegative signed 16-bit value, followed by the degree and knot bytes. The temporary block result carries the absolute float start and guard eligibility. |
| 917–931 | Combine the position selector in bits 0–1, rotation in bits 2–5, and scale in bits 6–7. Append the three part masks per transform and one mask per float, then pad to the declared mask length. |
| 932–943 | Write tracks in order as position, rotation, and scale, with four-byte alignment after each part. The rotation writer also aligns the first quaternion to its selector width's required boundary. Retain the end of the final rotation for the guard check. |
| 944–953 | Capture the float-data start, write float records in track order, and pad the whole block to 16 bytes. Return the boundary and optional guard eligibility. |
| 954–983 | Validate that each vector lane's record matches its mask. A vector with only constants emits the present binary32 values in XYZ order and requires no knot vector. |
| 984–1016 | With a dynamic vector, get the control count from the first spline lane, require consistent counts on its other spline lanes, and write one knot vector. Align to four, then write each present lane's extrema or constant in XYZ order. |
| 1017–1037 | Iterate controls first and lanes second, emitting data only for spline lanes. Check the selected width's maximum before emission. This is an interleaved control stream. |
| 1038–1052 | Check that the packed quaternion matches the rotation selector. Emit five bytes, three little-endian words, or four little-endian singles. |
| 1053–1078 | A spline rotation writes knots then the aligned control array. A constant rotation writes one aligned control. An absent rotation consumes no payload. The high mask nibble wins if both modes are present. |
| 1079–1105 | Validate float constants and extrema as finite. Write the constant directly or the spline's knots, four-byte alignment, two binary32 bounds, and 16-bit controls. Pad the float record to four bytes. |

[Writer source, lines 778–1105](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs#L778-L1105)

## Cross-check against the Skyrim SE reader

The reference writer allows degrees 1–3 and uses a nonnegative signed count field. HKX3 interprets that field as unsigned, accepts degrees 1 and 3, and checks that the active knot domain is nonempty and ends within the block. Fit curves on the shared-frame layout and check the serialized degree, knot domain, and exact per-part code counts before integrating the encoder. The internal HKX3 `Decode` method produces a sparse view at distinct knot times. Its scalar and quaternion evaluators can check an arbitrary block-local source frame or subframe after unpacking. [HKX3 knot validation](../HKX3/HKX/Internal/SplineTransformCodec.cs#L476) · [Shared frame grid](../HKX3/HKX/SparseTransformClip.cs#L75) · [HKX3 sampling](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L11)

For rotation, the Rust decoder evaluates the packed controls over the byte-knot domain and normalizes the resulting component sum. HKX3 sign-aligns decoded controls before evaluation, then normalizes. Test raw packed control signs and the unnormalized blend with an independent check as well. Both decoders use 2047 for the 40-bit midpoint and 16383 for the 48-bit midpoint. An independent capture with known zero lanes distinguishes the 40-bit midpoint from the 2049 convention used by some other tools. [Rust packed controls](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_data.rs#L194-L228) · [Rust sampling](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/src/spline_sample.rs#L272-L328) · [HKX3 quaternion decoding](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L215)

Use the pinned Rust output as the differential target for a C# translation. The Win32 capture fixtures provide a separate historical comparison and are partly byte-exact. Skyrim SE runtime behavior remains a separate validation target for sampling and playback. [Win32 oracle](https://github.com/Kalmarv/havok-formats/blob/fa2697877d204b7680907bedcb7854db03389b65/tests/compress_anim.rs#L275-L355) · [C# acceptance plan](havok-spline-compression-csharp-plan.md#stage-4-verify-the-skyrim-deliverable)
