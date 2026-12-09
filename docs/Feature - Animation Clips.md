# Feature - Animation Clips

## Scope

The current APIs read and write packfiles and store sparse transform samples. The proposed editor below organizes sampled and compressed animations into frame windows and tracks for inspection and editing.

## Current workflows

| Operation | Entry point |
| --- | --- |
| Replay a stored spline animation | Use the public `Util.ReadHKX`, `Util.WriteXML`, `Util.ReadXML`, and `Util.WriteHKX` packfile APIs or the converters. Access the encoded records through structured packfile XML. [Exact replay](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#exact-replay) |
| Inspect and edit explicit transform samples | Use the public `SparseTransformClip` and `TransformSample` types. Save and reopen a standalone clip with `SparseTransformClipXml.Write` and `SparseTransformClipXml.Read`. Decoding from and applying edits to a spline animation use the internal codec. [Sparse sample editing](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#sparse-sample-editing) |
| Compress a dense interleaved animation | Library code and tests use the internal `SplineTransformCodec.Compress`. It returns a detached spline animation for the caller to bind into the packfile graph. [Fresh compression](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#fresh-compression) |

Sample access uses zero-based track and frame indices. The `SparseTransformClip` global indexer returns the earlier block's value at a shared frame. Use the block-local indexer to read or edit each side independently. Optional channels distinguish an omitted value from an explicit identity value. `TransformSample.Resolve()` supplies identity values for omitted channels. [Sparse clip](../HKX3/HKX/SparseTransformClip.cs) · [Sample type](../HKX3/HKX/TransformSample.cs)

These public animation sample types expose grid positions and values without serialized object UUIDs. A typed container, binding, and UUID contract are prerequisites for Blender clip import. [Blender animation mapping](hkx3-blender-import-export-design.md#animation-clip-api-and-blender-mapping)

## Proposed animation editor

The editor design adds container binding, dense track views, decoded controls, and staged edits. The file adapter supplies the stored representation and its encoding rules.

### Object model

| Term | Definition |
| --- | --- |
| `Animation` | The editor for one animation from its first frame to its last. It wraps the HKX animation container and exposes the frame grid, timing, track order, and ordered blocks. |
| `AnimationBlock` | A contiguous frame window within an `Animation`, with a length of up to 256 frames. It contains one logical slot for every track in the animation. |
| `AnimationBlockTrack` | One track within one block, identified by its block and track indices. Also called a `BlockTrack`, it is the single source of truth for that track's stored data. It is the unit of sampling and fitting. |
| `AnimationTrack` | One track from the start of an animation to the end. It presents the corresponding block tracks in order using the same track index within its kind. |

A transform track supplies translation, rotation, and scale. A float track supplies one scalar value. Track indices identify streams within the animation. An animation binding supplies any mapping to skeleton bones or float slots. [HKX animation binding](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs)

### HKX editor wrapper

The HKX adapter opens an `Animation` from an existing internal `hkaAnimationContainer`. The editor holds the container privately and exposes editing through its blocks and tracks. Opening requires one entry each in `m_animations` and `m_bindings`. Both entries must be present, and the binding's `m_animation` must point to that animation. Report other layouts as unsupported for editing. Revisit this rule when an animation container with a different relationship is encountered. [HKX animation container](../HKX3/HKX/Internal/Models/hkaAnimationContainer.cs#L15) · [Binding reference](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs#L19)

When writing edits back to HKX, update the wrapped animation object in place when the format allows it. If the encoder produces a replacement animation, update the container's animation entry and the binding's `m_animation` reference together.

#### Corpus evidence

The corpus audit read 7,858 supported HKX packfiles across the Skyrim SE and XP32MSSE fixture roots. Each of the 6,256 files that contained an animation had one animation object and one binding referencing that object. The audit found zero unbound animations and zero animations with multiple bindings. Six legacy tagfiles were excluded.

### Frame windows

The length of a block is its frame count, including both endpoints (`lastFrameIndex - firstFrameIndex + 1`). Every track in the block uses the same local frame indices. The final block can be shorter. A one-frame animation has one block of length one.

Adjacent blocks share one endpoint. For example, a 300-frame animation can have a 256-frame block covering frames 0–255 and a 45-frame block covering frames 255–299. Frame 255 occurs once on the global frame grid and has a sample position in each block. A global frame lookup uses the earlier block at that frame. A block-local lookup can address either side so that values already stored on the two sides remain distinguishable. [Current sparse transform indexing](../HKX3/HKX/SparseTransformClip.cs#L110)

### Transform track views

| Track view | Contents |
| --- | --- |
| `BlockTrackControls` | Editable, decoded floating-point controls for one block track, with each spline channel's degree and complete block-local knot vector. |
| `BlockTrackSamples` | An editable, fixed-length copy of one block track's evaluated floating-point samples, with one sample per integer local frame. |
| `AnimationTrackSamples` | A read-only view of one `TrackSample` per global frame for an `AnimationTrack`. |

`BlockTrackSamples` and `AnimationTrackSamples` use the same `TrackSample` type. It pairs a frame index with a `TransformSample` containing translation, rotation, and scale values. The frame index is local to the block in `BlockTrackSamples` and global to the animation in `AnimationTrackSamples`. [TransformSample](../HKX3/HKX/TransformSample.cs)

Each view exposes separate access methods for the translation, rotation, and scale channels. In `BlockTrackControls`, selecting a channel gives access to its decoded controls. In `BlockTrackSamples`, it gives access to that channel's editable values by local frame. In `AnimationTrackSamples`, it gives read-only access to that channel's values by global frame. The channel access method names and signatures are open.

**Decode controls.** From an encoded block track, dequantize translation and scale controls and decode rotation controls as quaternions. Keep controls in stored order and retain repeated knots. Translation, rotation, and scale can have different knot vectors and control counts. Keep omitted components marked as default and represent each constant with one decoded value. A spline control influences a range of frames through the spline basis. The control view exposes the inputs to curve evaluation. The current sparse decoder stores evaluated values at source knots and puts constant channels at the first local frame. [Stored controls](../HKX3/HKX/Internal/SplineRecords.cs#L82) · [Current sparse decoder](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L11)

**Sample one block.** Evaluate each channel at every integer local frame, using the adapter's evaluation rules. Resolve omitted components to their defaults, repeat constants, and hold the nearest endpoint outside a partial knot domain for HKX spline input. A block of length 256 produces 256 transform samples per track. [Current dense block sampler](../HKX3/HKX/Internal/SplineTransformCodec.Sampling.cs#L64)

**Assemble an animation track.** Take the same track index from every block and place the block samples on the global frame grid. Set each sample's index to `blockFirstFrameIndex + localFrameIndex` and carry over its transform value. Emit one sample at each shared frame using the earlier block's value. The later block's value remains addressable in its block view. For an encoded source, the block curves supply these samples. For an interleaved sampled source, the dense views can read the source samples directly.

### Storage and editing

The `BlockTrack` owns the authoritative record for its track in the block. For an imported HKX spline track, that record contains the original flags, quantization selectors, knots, and encoded values. For an uncompressed track, it contains the source samples. The adapter writes an untouched track from its stored record. [HKX track record](../HKX3/HKX/Internal/SplineRecords.cs#L36) · [Exact record replay](../HKX3/HKX/Internal/SplineTransformCodec.cs#L25)

`BlockTrackControls` and `BlockTrackSamples` are floating-point working copies derived from the stored record. Reading them and editing a copy leaves the stored data intact until the caller applies the edit. An apply operation with no changes keeps the original record. A successful edit replaces the affected channels in the `BlockTrack` after validation. `AnimationTrackSamples` reads from committed block tracks.

An `AnimationBlockTrack` can use default, constant, or spline-compressed storage. Default storage omits the value and supplies the applicable default when sampled. The track slot still exists. Constant storage applies one value throughout the block. Spline-compressed storage evaluates a curve from knots and control values. A transform block track can mix storage modes by channel or axis where its format supports that. For example, its X translation can be omitted, Y constant, and Z spline-compressed. [Stored spline records](../HKX3/HKX/Internal/SplineRecords.cs)

Sampled input can supply values directly, as in an interleaved uncompressed animation. The block and track identities are the same regardless of how the source supplies the values. A caller can address one block track for sampling or editing without assembling the whole animation track. [Interleaved animation](../HKX3/HKX/Internal/Models/hkaInterleavedUncompressedAnimation.cs)

When a codec needs to fit edited samples, it fits within the affected block track. Use explicit block-local edits to change either side of a shared frame. To change both sides, edit the corresponding position in both block tracks.

### Track lookup and editing API

The following C# signatures specify the proposed API.

#### Navigation

| Owner | Signature | Behavior |
| --- | --- | --- |
| `Animation` | `internal Animation(hkaAnimationContainer container)` | Open the container for editing within the HKX adapter after validating its animation and binding. |
| `Animation` | `AnimationBlock GetBlock(int blockIndex)` | Return the block at a zero-based index. |
| `AnimationBlock` | `AnimationBlockTrack GetTrack(string boneName)` | Return the bone's track in this block, including a track whose values default here. |
| `AnimationBlock` | `void ResizeFrames(int frameCount)` | Change the block's frame count and resize all of its tracks together. |
| `AnimationBlockTrack` | `BlockTrackControls GetControls()` | Return an editable copy of the track's curve data. |
| `AnimationBlockTrack` | `BlockTrackSamples GetSamples()` | Return a fixed-length editable copy with one sample at every local frame. |
| `AnimationBlockTrack` | `void ApplyControls(BlockTrackControls controls)` | Commit control edits to the block track. |
| `AnimationBlockTrack` | `void ApplySamples(BlockTrackSamples samples)` | Commit sample edits to the block track. |
| `Animation` | `AnimationTrack GetTrack(string boneName)` | Return the bone's track across the whole animation. |
| `AnimationTrack` | `AnimationTrackSamples GetSamples()` | Return read-only samples across the track. |

Both bone-name lookups resolve the exact name in the animation's bound skeleton and use the binding to find its transform track index. The block lookup uses that same index within its block. Report invalid block indices, unavailable skeletons, unknown bone names, bones without a mapped track, and ambiguous matches. [HKX animation binding](../HKX3/HKX/Internal/Models/hkaAnimationBinding.cs) · [HKX skeleton](../HKX3/HKX/Internal/Models/hkaSkeleton.cs)

`GetSamples()` can read a sampled block track directly. For a block track supplied only as samples, `GetControls()` requires a fitted curve and reports when controls are unavailable.

#### Resize a block

`AnimationBlock.ResizeFrames(frameCount)` takes the new block length in frames. Accept 2 through 256 frames per block in a multi-block animation and 1 through 256 in a single-block animation. Resizing to the current length has no effect.

Keep each track's samples at local indices that still exist. Shrinking discards the trailing samples from every track. Growing fills each new position with that track's previous final value. The block keeps its first global frame, and later blocks shift by the change in frame count. Adjacent blocks still share one frame. Recompute the animation's frame count and duration using its frame spacing.

Stage the resize and validate all affected tracks before publishing it. Obtain fresh control and sample copies for the resized block before applying further edits. The HKX spline adapter requires one capacity for full blocks and allows a shorter final block. Report an incompatible frame grid when exporting a layout that the adapter cannot encode. [HKX block grid](../HKX3/HKX/SparseTransformClip.cs#L75)

#### Edit block controls

Select the translation, rotation, or scale channel through `BlockTrackControls` before accessing its controls. A `TrackControlPoint` holds the control value at one index within that channel. For translation or scale, it groups the varying axes that share the channel's knots. For rotation, it holds one quaternion. Control indices refer to positions in the control sequence. The knot vector determines how controls influence frames.

| Signature on the selected control channel | Operation |
| --- | --- |
| `IEnumerable<TrackControlPoint> GetControlPoints()` | Iterate over the channel's control points in order. Default and constant channels have an empty spline control sequence. |
| `void InsertControlPoint(int index, TrackControlPoint point, IReadOnlyList<int> knots)` | Insert before the specified control index. An index equal to the control count inserts at the end. |
| `void AddControlPoint(TrackControlPoint point, IReadOnlyList<int> knots)` | Add a control at the end of the sequence. |
| `void DeleteControlPoint(int index, IReadOnlyList<int> knots)` | Remove the control at the specified index. |
| `void AppendControlPoint(TrackControlPoint point, IReadOnlyList<int> knots)` | Append a control at the end of the sequence, equivalent to `AddControlPoint`. |
| `void MoveControlPoint(int fromIndex, int toIndex)` | Reorder a control so it occupies `toIndex` after the move. The knot vector stays in place. |
| `void SetControlPoint(int index, TrackControlPoint point)` | Change the value of a control at its current index. |

Insertion, addition, appending, and deletion change the control count. Supply the complete resulting knot vector with each of these edits. For a spline of degree `p` with `n` controls, the knot vector has `n + p + 1` entries. Validate the resulting curve as a unit and reject invalid edits before applying them. [Spline knot rules](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#knot-vector)

#### Edit block samples

In `BlockTrackSamples`, every local frame has exactly one sample. Sample edits change the values assigned to those frames. Call `AnimationBlock.ResizeFrames(int frameCount)` to change the number of frames.

| Signature on `BlockTrackSamples` | Operation |
| --- | --- |
| `IEnumerator<TrackSample> GetEnumerator()` | Iterate over one sample per local frame in increasing frame order. |
| `TrackSample this[int localFrameIndex] { get; }` | Read the sample at that local frame. |
| `void SetSample(int localFrameIndex, TransformSample value)` | Replace the value at that frame. A caller can preserve the other channels when changing only one. |
| `void MoveSample(int fromFrameIndex, int toFrameIndex)` | Move the sample value to the destination frame and shift intervening values one frame toward the source. Every frame still has one sample. |

Reject out-of-range local frame indices. Use `AnimationBlockTrack.ApplyControls(controls)` or `AnimationBlockTrack.ApplySamples(samples)` to commit a working copy to its owning track. Reject copies taken before a resize of that block. Require one sample for every current local frame when applying samples. Validate and encode the result before publishing it. The adapter uses the samples at their local frames when fitting sample edits. A fresh `GetSamples()` evaluates the resulting track across the full block.

#### Read animation track samples

| Signature on `AnimationTrackSamples` | Operation |
| --- | --- |
| `IEnumerator<TrackSample> GetEnumerator()` | Iterate over one sample per global frame in increasing frame order. |
| `TrackSample this[int globalFrameIndex] { get; }` | Read the sample at the specified zero-based global frame. Report an error for an out-of-range frame. |

`AnimationTrackSamples` reads committed block data. For a shared frame it returns the earlier block's sample. To inspect or edit either side, use that block's `AnimationBlockTrack`.

### Acceptance checks

- Open a container with one animation and its binding. Reject missing or additional entries and a binding that points to a different animation. Verify that a replacement animation updates both references.
- Trace one track index through several blocks and verify that the `AnimationTrack` spans the full animation in frame order, including blocks where its stored value is omitted.
- Check that block length equals the inclusive frame count for a one-frame animation, a full block, and a shorter final block.
- Use distinct values on the two sides of a shared frame. Verify that global frame lookup returns the earlier value and that editing one side leaves the other side intact.
- Verify that default values, stored constants, and spline samples can be read through the same block-track model. Check that an edit to one channel affects the intended block track and preserves unrelated data under the adapter's format rules.
- Read translation, rotation, and scale through each of the three views. Change and discard a block working copy, and verify that the original track record still replays exactly. Apply a channel edit and verify that the affected channel changes in the stored record.
- Use a spline with repeated knots and an interior frame whose evaluated value differs from every individual control value. Verify that the control view preserves the knot sequence and control order, and that the dense views return one evaluated transform per frame on their respective grids.
- Resolve the same bone through both lookup paths, including an omitted block track. Check unavailable skeletons and missing or ambiguous bone names.
- Exercise insertion, deletion, appending, and moving in a control working copy. Check knot-count validation and verify that a rejected edit leaves the committed track intact.
- Replace and move sample values within a block track. Verify that its sample count, frame indices, and the frame counts of other tracks stay fixed.
- Grow and shrink a block with multiple tracks. Check retained values, new tail values, later block offsets, shared endpoints, and the animation's frame count. Verify that an invalid size or an edit from a pre-resize copy leaves the committed data intact. Verify that HKX export rejects an incompatible block grid.
