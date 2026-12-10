# HKX3 Blender extension import and export design

This extension targets Blender 5.2 LTS on the current Fedora 44 x86-64 system. Windows 10 and 11 support comes later. Install the versioned ZIP through **Blender Preferences → Add-ons → Install from Disk**. Enable HKX3 to add **File → Import → HKX (.hkx, .xml)**. Disabling the extension removes the entry. Extension source and its manifest live in `HKX3.Blend/`, and versioned ZIPs build to `dist/` by default. [Build and smoke test](../README.md#build-and-smoke-test-the-blender-extension) · [Installing extensions](https://docs.blender.org/manual/en/5.0/editors/preferences/addons.html) · [Extension packaging](https://docs.blender.org/manual/en/5.2/advanced/command_line/extension_arguments.html)

The ZIP bundles the extension's Python scripts, both HKX3 assemblies, the bridge's .NET runtime and dependency configuration files, and the GPLv3 and inherited MIT notices. On enable, Python uses `ctypes` and the installed Fedora .NET 10 host to load both assemblies in the Blender process. The managed bundle uses a directory named for its contents so reinstalling updated assemblies gives .NET a new component path. The build stages the archive beside its destination and publishes it after Blender completes the package. The import operator passes the same detached animation skeleton snapshot to the Python projection for both encodings. [Extension build](../HKX3.Blend/build.sh) · [HKX3 library project](../HKX3/HKX3.csproj) · [.NET native hosting](https://learn.microsoft.com/en-us/dotnet/core/tutorials/netcore-hosting)

## Shared workflow and public API

Keep the menu operators, collection creation, identity validation, and format selection shared. Each supported public model supplies its typed reader and writer and a two-way mapping between its records and Blender editor entities. A future model enters through the same workflow and must meet the same collection, persisted snapshot hash, and UUID requirements in both formats. Use `SkeletonModel.ReadSkeletonForImport` to open either encoding by content, `ReadSkeleton` for read-only verification, and `WriteSkeleton` for export. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

| Dependency | Current HKX3 behavior | Blender integration requirement |
| --- | --- | --- |
| Import | `ReadSkeletonForImport` restores a valid adjacent binary sidecar or creates a version 3 sidecar at the complete binary input pathname plus `.ids.json`. For HKX3 XML it uses the document's UUIDs after validating every object ID. | Use the UUIDs returned by the reader. Report source and sidecar errors at import. Regenerate legacy XML from a known-good binary with `hkx-to-xml`. [Sidecar validation](hkx3-requirements.md#sidecar-validation-and-replacement) · [XML UUID validation](hkx3-xml-encoding-design.md#packfile-xml-uuid-validation) |
| Read-only UUID access | `RootObjectId`, record `ObjectId` properties, and `GetObjectIdentities()` expose the accepted model's UUIDs, including UUIDs assigned when an edit creates a record. | Read the root UUID and each mapped record's UUID through the public API. Create new records through HKX3 and use the UUIDs the model assigns at creation. |
| Persisted snapshot SHA-256 | `PersistedSnapshotSha256` exposes a lowercase hexadecimal digest of the exact bytes accepted by `ReadSkeleton` or published by `WriteSkeleton`. | Record the accepted file's digest on import. Replace the collection's working pathname and digest together when it adopts a resumable export. |
| Export | `WriteSkeleton` publishes binary HKX alone by default and supports a matching sidecar through `writeSidecar: true`. XML output stores the model UUIDs in the document. | Binary HKX alone is a delivery export. Binary HKX with a matching sidecar and HKX3 XML are resumable exports. |

[Skeleton file output](hkx3-requirements.md#skeletonmodel-file-output)

## Design revision task list

- [x] **Implement the in-process binary bridge first.** The Python bridge returns detached data for the animation armature and the source pathname, digest, and root UUID. The CLR retains `SkeletonModel` while traversing its weak handles. Each result contains the authored armature name, ordered float slot names and reference values, and ordered bone identities, parent links, names, translation locks, and local transforms. [Blender bridge](../HKX3.Blend/Bridge/Bridge.cs)
- [x] **Project the animation skeleton.** Build a Blender armature with UUIDs, parent links, mirror-compatible display names, and the full parent-local reference transforms. Initialize and lock the pose scales. [Python projection](../HKX3.Blend/skeleton_projection.py) · [Skeleton UUID mapping](#skeleton-uuid-mapping)
- [x] **Connect the animation skeleton projection to Blender's import operator.** Import a binary animation skeleton through the file browser and persist the projected rig and collection linkage in the `.blend`. [File browsers](#file-browsers) · [Acceptance checks](#acceptance-checks)
- [x] **Package and smoke-test the binary extension.** Build and validate the Linux x86-64 ZIP, install it in an isolated Blender profile, and verify import, sidecars, and `.blend` reopen. [Build and smoke test](../README.md#build-and-smoke-test-the-blender-extension)
- [x] **Enforce the XML UUID policy and import XML animation skeletons.** Validate object IDs in the shared reader before materialization, then use the same Blender projection for binary and XML. Keep `Util.NormalizeXMLObjectIds` as a separate compatibility API. The extension's upgrade instructions use binary re-export. [XML verification](hkx3-xml-encoding-design.md#verification)
- [ ] **Implement export after a `.blend` reopen.** Use the collection's working pathname, SHA-256, and UUIDs to verify the linked model and apply the current Blender values. [Blender save and reopen](#blender-save-and-reopen) · [Delivery and resumable exports](#delivery-and-resumable-exports)
- [ ] **Decide the animation API's UUID contract before adding clip import.** Confirm whether `AnimationModel` is intended to name the proposed `Animation` editor and which public handles will expose serialized UUIDs. Validate the binding and timing required by Blender playback before exposing an animation import type. [Animation clip API and Blender mapping](#animation-clip-api-and-blender-mapping)

## File browsers

**File → Import → HKX (.hkx, .xml)** opens Blender's native file browser in Object Mode. The **Import Type** group in the right panel is collapsible and starts expanded, with **Skeleton** as the single radio choice. The browser filters for `.hkx` and `.xml` case-insensitively, including `.hkx.xml`. The reader detects the encoding by content. [Import operator](../HKX3.Blend/import_skeleton.py) · [Blender file selector](https://docs.blender.org/api/5.2/bpy.types.WindowManager.html#bpy.types.WindowManager.fileselect_add) · [Blender layout API](https://docs.blender.org/api/5.2/bpy.types.UILayout.html)

| Operation | First configuration group | Choices | File browser behavior |
| --- | --- | --- | --- |
| Planned export | **Export Format** | **Binary HKX** (default) or **HKX XML** | Add an **HKX** entry under **File → Export**. Show the formats as enum-backed radio choices in the right-side panel, with the group collapsible and expanded initially. The chosen format determines the output encoding and suffix, `.hkx` for binary and `.hkx.xml` for XML. A matching sidecar makes a binary export resumable. XML exports are resumable. |

## Collections and object correspondence

One Blender collection represents one HKX content structure. Import creates a separate collection with the content type as its base name, `skeleton` for the first type. Blender may append a numeric suffix if the name is in use. The collection instance defines the scope for UUID uniqueness, so imports with the same persisted UUIDs can carry them in separate collections. [Blender data-block naming](https://docs.blender.org/api/5.2/bpy.types.ID.html#bpy.types.ID.rename)

Assign one canonical representation per UUID in a collection. Store Blender entity UUIDs as persistent custom properties. Store data-only records in a UUID-keyed `Text` data-block referenced by the collection. Preserve ordered and nullable slots, shared links, native units, and exact encodings for fields such as packed bytes and 64-bit values. On import, record the working HKX or HKX3 XML pathname, the accepted file's `PersistedSnapshotSha256`, and its `RootObjectId` on the collection. [Blender custom properties](https://docs.blender.org/api/5.2/info_quickstart.html#custom-properties) · [Blender Text data-block](https://docs.blender.org/api/5.2/bpy.types.Text.html)

The operator resolves Blender-relative paths and stores the absolute pathname returned by HKX3. Blender Undo removes the imported collection and armature. HKX3 can publish a valid sidecar before scene projection, so Undo or a projection failure leaves that sidecar available for retry. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

### Blender save and reopen

A `.blend` save writes Blender data only. It persists the collection's working pathname, SHA-256, root UUID, the UUIDs of all editable HKX objects exposed by the public API, and the current values of their Blender representations, including editable HKX-specific values. The linked file supplies the original HKX graph and fields outside the Blender mapping. After reopening, export compares the current Blender values with the verified linked graph and applies supported changes by UUID. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

Report a missing working file, a missing binary sidecar, a digest mismatch, or a root or editable UUID mismatch as an export error. Compare the collection's digest with the digest of the exact bytes accepted by the reader. Verify UUIDs independently of the digest because a different valid sidecar can associate other UUIDs with identical binary bytes. For binary imports, the existing or newly created matching sidecar supplies the UUIDs after a `.blend` reopen. HKX3 XML carries the UUIDs in the working file. [UUID assignment](hkx3-requirements.md#uuid-assignment-and-preservation)

### Delivery and resumable exports

Export operates on one HKX collection. This draft uses the active collection in the current view layer as the export target. Verify the working snapshot and resolve editor entities against the typed HKX3 model by UUID within that collection before applying edits or writing output. Report missing, malformed, duplicate, or unresolved UUIDs as errors. The root UUID is fixed for the collection. Report any difference from the stored root UUID as an export error. [Blender active collection](https://docs.blender.org/api/5.2/bpy.types.ViewLayer.html#bpy.types.ViewLayer.active_layer_collection)

- **Binary-only delivery.** Keep the collection's working pathname, SHA-256, and root UUID. Reject a delivery destination that would replace the linked working file or its sidecar. The writer leaves any sidecar at the delivery destination untouched. A later read rejects an existing sidecar whose hash differs from the delivered HKX.
- **Resumable export.** Export HKX3 XML or binary HKX with a matching `.hkx.ids.json`. Reopen the published output and compare its digest with the writer's `PersistedSnapshotSha256`. Verify its root UUID and editable UUID correspondence. Adopt the output pathname and digest together after verification. The stored root UUID remains the identity of the collection. A subsequent `.blend` save persists the updated linkage.

`WriteSkeleton` advances the in-memory checkpoint of the model passed to it. That checkpoint is what `Restore()` uses, including after a binary-only write. Collection linkage follows the export rules above. If Blender later exposes Revert, define which revision it restores before tying it to any model used for export. [Skeleton checkpoint semantics](hkx3-armature-ragdoll-design.md#hkx-data-flow-and-checkpoints) · [File output and publication](hkx3-requirements.md#file-output-and-publication)

## Skeleton UUID mapping

The linked working file preserves the accepted HKX graph. Blender objects project its editable values. The HKX and Blender coordinate origins coincide and their primary axes align. Divide HKX3 lengths in metres by the scene's metres-per-unit scale. Compose parent-local translations and rotations into armature-space rest frames. The display bone extends along the frame's positive Y axis with a nominal length of 0.1 metre. Authored head positions and rotations determine the hierarchy and are independent of display length. [API frames and units](hkx3-armature-ragdoll-design.md#frames-and-units) · [Blender scene units](https://docs.blender.org/api/5.2/bpy.types.UnitSettings.html#bpy.types.UnitSettings.scale_length)

Preserve the authored bone names and translation locks alongside the reference transforms. Convert recognized left/right markers to `.L` and `.R` display suffixes for Blender mirroring. Keep the exact authored and imported display names on the UUID-bearing bone so reverse conversion can recover the source name for an unchanged bone, including unnamed bones and duplicate or shortened names. For an edited name, reverse the recognized suffix before comparing with the authored name. [Python name mapping](../HKX3.Blend/bone_names.py) · [Blender bone naming](https://docs.blender.org/manual/en/5.2/animation/armatures/bones/editing/naming.html)

| Public UUID owner | Blender representation | Data and relationships to preserve |
| --- | --- | --- |
| `SkeletonModel.RootObjectId` | Collection root metadata | A container root uses the collection as its representative. A direct skeleton root uses the armature as its representative and repeats the UUID only as collection metadata. |
| `Armature.ObjectId` and `Ragdoll.SkeletonObjectId` | Separate armature objects | Authored skeleton identity and order. Retain animation float slot names and reference values, including unnamed slots. |
| `Bone.ObjectId` and `RagdollBone.ObjectId` | Persistent `Bone` created through `EditBone`, with an associated `PoseBone` on the armature object | Bone UUID, parent UUID and source order, authored name, translation lock, full reference transform, and optional ragdoll body UUID. |
| `Ragdoll.ObjectId` | Ragdoll child collection | Distinct instance UUID, skeleton UUID, and ordered body, bone, and constraint relationships. |
| `SkeletonMap.ObjectId` | Data record for each direction | Ordered pairs, chains, offsets, unmapped endpoints, and map settings. Resolve endpoints by skeleton and bone UUID. |
| `RigidBody.ObjectId`, `Collider.ObjectId`, `NamedCollider.ObjectId`, and `RagdollCollider.ObjectId` | One body object per UUID | Authored placement, body state, shape link, and membership. Collider views share the rigid body's UUID. |
| `Shape.ObjectId` | Shared definition record with optional geometry display | Concrete type, exposed geometry, native data, and ordered child UUIDs and frames. Identify occurrences by owner and slot or child path. Support an identity-only entry if the type has no typed geometry. |
| `ConstraintInstance.ObjectId` | Joint marker object | Separate ragdoll and companion instances, ordered bodies, frames where exposed, priority, definition, modifier order, and chain action. |
| `Constraint.ObjectId` | Shared definition record | Authored data and links to child definitions, curves, and motor definitions. Preserve ordered slots, enables, and targets. |
| `ConstraintMotor.ObjectId` | Shared motor definition record | Native parameters and references from each owning definition and slot. |
| `ConstraintCurveData.ObjectId`, including `LinearConstraintCurveData` | Curve record with optional polyline display | For linear curves retain authored points, W lanes, smoothing, loop state, direction, and distances. Keep type and identity for unprojected types. |
| `ConstraintModifierData.Info.ObjectId` | Modifier record | Type, layout, and any exposed native fields. Keep links in their instance's order. |
| `ConstraintChainActionData.ObjectId` and `PhysicsActionInfo.Identity` | One Havok physics action record per UUID | Keep authored name, user data, and all memberships. |
| `PhysicsCompanionState.PhysicsData` and `.System` | Two linked data records | Distinct identities, system settings and membership, and ordered nullable action, phantom, and contact slots. |
| `PhysicsWorldSettings.Identity` and `.CollisionFilter` | World settings and optional filter records | Preserve authored settings in native units and the filter's identity. |
| `PhysicsPhantomInfo.Identity` | Phantom record with optional bounds or placement display | Store native fields and link its shared shape UUID. |
| `PhysicsContactAgent.Identity` and `NativePhysicsContactPoint.Identity` | Contact agent and point records | Preserve body UUID references or native entity IDs, order, packed values, and complete vector lanes. |
| Remaining `HkxObjectIdentity` entries from `GetObjectIdentities()` | UUID and native-class records | The inventory includes private and disconnected objects. The retained HKX snapshot supplies their underlying data. |

`PhysicsData`, `JointConstraint`, mapper rows, shape occurrences, and motor slots are views or relationships. Use the owning UUID, referenced UUIDs, and slot index or path where applicable. Blender's native rigid bodies and constraints can serve as previews for supported subsets. Havok's authored graph remains the source for definitions, shapes, solver fields, and contacts. [Handle identity](hkx3-armature-ragdoll-design.md#public-handles-and-creation) · [Constraint snapshots](../HKX3/HKX/ConstraintData.cs) · [Companion snapshots](../HKX3/HKX/PhysicsCompanionState.cs)

### Bone reference transform

On import, create each animation bone as an `EditBone`. Its `hkx_reference_transform` custom property contains ten values in order, with translation XYZ in metres, quaternion XYZW, and dimensionless scale XYZ. Blender transfers the property to the persistent `Bone` when leaving Edit Mode. The UUID, source index, source name, imported display name, and authored translation lock accompany it. The armature object retains its own UUID and the source name, ordered float slots, and reference values, including unnamed slots. [HKX pose decoding](../HKX3/HKX/Internal/ArmaturePackFile.cs) · [Blender EditBone](https://docs.blender.org/api/5.2/bpy.types.EditBone.html)

Import creates the corresponding `PoseBone` on the armature object through Blender's armature creation workflow. Use its native `PoseBone.bone` link to the UUID-bearing `Bone`. Initialize the pose from the stored reference transform. The rest bone supplies the converted translation and orientation. Initialize the pose translation and rotation offsets to their neutral values, set `PoseBone.scale` from the authored local scale in the corresponding Blender axes, and initialize all three `PoseBone.lock_scale` values to true. The initialized scale affects displayed descendants in Pose Mode and any other display mode where stock Blender evaluates the pose. [Blender pose bone API](https://docs.blender.org/api/5.2/bpy.types.PoseBone.html)

Make the full stored reference transform editable. The choice of editing panel or control remains open. Use the stored property for reference-transform edits submitted to HKX3.

### Editable values without a native equivalent

Preserve other editable HKX values using an equivalent native or helper transform where available. Otherwise use an editable annotation or custom property associated with its UUID. Export applies changes through the typed API and reports unsupported changes before publication. [Blender property API](https://docs.blender.org/api/5.2/bpy.props.html)

Render authored collider geometry using its body-local dimensions and the rigid body's saved model-space transform. Keep the bone association by UUID and leave collider and joint previews outside the scaled attachment hierarchy. [Rigid-body transform](../HKX3/HKX/RigidBody.cs) · [Physics frames and units](hkx3-armature-ragdoll-design.md#frames-and-units)

## Animation clip API and Blender mapping

The current checkout has no public `AnimationModel`. `SparseTransformClip`, `TransformSample`, and `SparseTransformClipXml` expose sample or grid data without serialized object UUIDs or a typed container and binding. General packfile I/O is opaque. The proposed `Animation` editor has no published UUID contract, so there are zero current animation-clip UUID objects to map. [Current and proposed animation APIs](Feature%20-%20Animation%20Clips.md#current-workflows)

| Proposed source role once the API exposes it | Blender representation |
| --- | --- |
| Animation container and root | Collection or UUID-keyed container record, with one representative when both roles use the same serialized UUID. |
| Serialized animation clip | `Action` with a custom property for the clip UUID. |
| Serialized animation binding | `ActionSlot` for the target rig, with the binding UUID and exact bone and float track mappings stored in Action metadata. |
| Tracks, components, and block samples | F-Curves in the slot's channelbag for playback. Use source indices in the retained animation data, with exact timing, sparse flags, both sides of shared block boundaries, knots, and encoded values. |

A Blender 5.2.2 probe preserved an Action UUID and binding-to-slot metadata across a `.blend` save and reopen. Slots, channelbags, and F-Curves rejected custom properties. Baked keyframes provide playback. Exact replay requires the source graph and encoded animation records. [Blender Action](https://docs.blender.org/api/5.2/bpy.types.Action.html) · [ActionSlot](https://docs.blender.org/api/5.2/bpy.types.ActionSlot.html) · [FCurve](https://docs.blender.org/api/5.2/bpy.types.FCurve.html)

## Acceptance checks

Run `HKX3.Blend/tests/smoke-test.sh` to build and test a fresh archive or pass a ZIP pathname to test that package. Run the animation projection regression from the repository root with `blender --background --factory-startup --python-exit-code 1 --python HKX3.Blend/tests/test_skeleton_projection.py`. [Package smoke test](../HKX3.Blend/tests/test_installed_extension.py) · [Projection regression](../HKX3.Blend/tests/test_skeleton_projection.py)

- Verify the packaged assemblies load in Blender on Fedora 44 and the registered operator can read both encodings and reopen their collection linkage after saving the `.blend`.
- Install the versioned ZIP from Blender Preferences and confirm the **File → Import → HKX (.hkx, .xml)** entry appears on enable and disappears on disable. Open the file browser and confirm **Import Type** starts expanded with **Skeleton** selected. Import a mixed-case `.HkX` pathname and verify one Undo and Redo affect the Blender collection while preserving the adjacent sidecar.
- Confirm the import filter includes both the converter's `.xml` output and `.hkx.xml`. Confirm the export browser starts with the documented defaults when export is implemented.
- Try packfile XML with missing, malformed, and duplicate standalone and inline UUIDs. Verify that import fails before creating a collection and gives the binary re-export command. Verify successful import of the regenerated XML.
- Import equivalent binary and XML skeletons with known persisted UUIDs. Verify the root and entity UUIDs, independently verify each collection's stored hash against its own input file, and confirm repeated imports can reuse UUIDs across collections.
- Import a direct-root skeleton and verify that collection metadata and the armature use the same root UUID while editable correspondence resolves once. Import a binary skeleton without a sidecar. Verify that a matching version 3 sidecar is created beside the source, the source bytes are unchanged, and reopening uses the same UUIDs. With a valid existing sidecar, verify import uses its UUIDs. With a stale or malformed sidecar, verify import reports an error and preserves both files.
- Import a bone with nonzero translation, nonidentity rotation, and nonuniform scale. Verify that Blender places it using the scene's unit scale and the aligned coordinate axes. Check that its persistent `Bone` retains the complete API transform as a custom property, that `PoseBone.bone` resolves to that bone, and that the pose starts with the converted local scale and all three scale axes locked. Check that the property and initialized scale survive a `.blend` save and reopen.
- Import a left/right bone pair. Verify Blender's name-based mirroring recognizes the pair, that reverse conversion recovers the unchanged source names, and that a deliberate rename is detected after reverse conversion.
- Use fixtures with nonuniform rest scale, duplicate authored bone names, shared physics definitions, and distinct joint instances across the ragdoll and companion. Save and reopen the `.blend`. Verify collection linkage, canonical UUIDs, parent-local authored transforms, source ordering, references, and exact replay of the untouched HKX. Save a supported Blender edit to the `.blend`, verify that the linked file is unchanged, and confirm after reopening that an explicit export includes the saved edit.
- Export as XML and as binary HKX with the matching sidecar. Verify that the collection adopts the new pathname and an independently computed SHA-256, that the binary digest matches the sidecar's `hkxSha256`, and that the root and editable UUIDs match on readback. Reject a missing or changed working file, a stale sidecar, duplicate or unresolved editable UUIDs, and a root UUID mismatch. Verify that rejection leaves the collection linkage unchanged.
- Export binary-only to destinations with and without an existing sidecar. Verify that the delivery contains the current Blender values and retains the working pathname, SHA-256, root UUID, and linked files. Verify that an existing destination sidecar stays byte-for-byte intact, that a destination without one gains none, and that aliasing the working file or its sidecar fails.
