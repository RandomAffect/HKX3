# HKX3 Blender extension import and export design

This proposed extension targets Blender 5.2 LTS. The first milestone imports Skyrim SE skeletons into Blender and preserves their authored data. Extension source and its manifest will live in `HKX3.Blend/`. Versioned ZIPs for **Install from Disk** will live in `dist/`. Both paths are relative to the HKX3 repository root. [Blender 5.2 LTS](https://www.blender.org/releases/5-2/) · [Blender extension packaging](https://docs.blender.org/manual/en/5.2/advanced/command_line/extension_arguments.html)

## Shared workflow and public API

Keep the menu operators, collection creation, identity validation, and format selection shared. Each supported public model supplies its typed reader and writer and a two-way mapping between its records and Blender editor entities. A future model enters through the same workflow and must meet the same collection, persisted snapshot hash, and UUID requirements in both formats. Use `SkeletonModel.ReadSkeleton` and `SkeletonModel.WriteSkeleton` as the typed entry points for the skeleton mapping. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

| Dependency | Current HKX3 behavior | Blender integration requirement |
| --- | --- | --- |
| Import | `ReadSkeleton` accepts binary HKX and HKX3 XML. For binary input it validates an adjacent sidecar when present, otherwise assigning fresh UUIDs in memory. A stale sidecar fails the read. The shared XML reader still accepts anonymous inline records. | Import binary HKX or current HKX3 XML with UUIDs on every object. Enforce strict UUID validation at the shared reader before enabling XML import. Regenerate legacy XML from a known-good binary with `hkx-to-xml`. [XML policy and implementation status](hkx3-xml-encoding-design.md#packfile-xml-uuid-validation) |
| Read-only UUID access | `RootObjectId`, record `ObjectId` properties, and `GetObjectIdentities()` expose the accepted model's UUIDs, including UUIDs assigned when an edit creates a record. | Read the root UUID and each mapped record's UUID through the public API. Create new records through HKX3 and use the UUIDs the model assigns at creation. |
| Persisted snapshot SHA-256 | `PersistedSnapshotSha256` exposes a lowercase hexadecimal digest of the exact bytes accepted by `ReadSkeleton` or published by `WriteSkeleton`. | Read the hash and UUIDs from the accepted model. When the collection adopts a saved snapshot, refresh its hash from that model. |
| Export | `WriteSkeleton` publishes binary HKX alone by default and supports a matching sidecar through `writeSidecar: true`. XML output stores the model UUIDs in the document. | Request a matching sidecar when the binary export needs persistent correspondence. |

[Skeleton file output](hkx3-requirements.md#skeletonmodel-file-output)

## Design revision task list

- [ ] **Define the Blender-to-.NET bridge and session lifetime.** Keep one strong `SkeletonModel` reference for each live collection while any weak descendant handles are in use. Commit calls `Commit()` and advances the in-memory checkpoint. Revert calls `Restore()` and refreshes the Blender projection from the restored model. Both retain the persisted snapshot hash. Test handle lifetime, discarded records, and release when the session closes. Implement the import path first and carry this contract into the later Commit and Revert operators. [Checkpoint semantics](hkx3-armature-ragdoll-design.md#hkx-data-flow-and-checkpoints)
- [ ] **Enforce the XML UUID policy.** Make the shared packfile reader reject a missing UUID on any `<hkobject>` before object materialization. Cover scalar and array inline objects, disconnected definitions, and the skeleton and CLI entry points. Update anonymous fixtures and prove that fresh `hkx-to-xml` output imports successfully. Decide whether to deprecate or remove the existing public `Util.NormalizeXMLObjectIds` entry point. The extension's upgrade instructions use binary re-export. [XML verification](hkx3-xml-encoding-design.md#verification)
- [ ] **Choose how a `.blend` finds its retained HKX snapshot.** Specify embedding or a durable locator, relocation behavior, and how to handle a missing or changed snapshot. Verify the hash, root UUID, and mapped UUIDs before reattaching. For a binary import without a sidecar, persist the assigned identities in HKX3 XML or binary HKX with a matching sidecar before relying on reopen. A byte-identical reread of the sidecar-free file creates new IDs. [UUID assignment](hkx3-requirements.md#uuid-assignment-and-preservation)
- [ ] **Implement and verify the skeleton import mapping.** Build the armatures and bone hierarchy, attach exact typed metadata where native Blender data falls short, and verify one canonical Blender representation per UUID. Keep native physics and motion as source data and inspection records for this milestone. [Skeleton UUID mapping](#skeleton-uuid-mapping) · [Acceptance checks](#acceptance-checks)
- [ ] **Decide the animation API's UUID contract before adding clip import.** Confirm whether `AnimationModel` is intended to name the proposed `Animation` editor and which public handles will expose serialized UUIDs. Validate the binding and timing required by Blender playback before exposing an animation import type. [Animation clip API and Blender mapping](#animation-clip-api-and-blender-mapping)

## File browsers

Add an **HKX** entry under each of Blender's **File → Import** and **File → Export** menus. Each entry opens a Blender file browser with its configuration in the right-side panel. The first group has a collapsible header and starts expanded. Draw the group's choices as radio buttons backed by a single enum value. [Blender panel API](https://docs.blender.org/api/5.2/bpy.types.Panel.html) · [Blender layout API](https://docs.blender.org/api/5.2/bpy.types.UILayout.html)

| Operation | First configuration group | Choices | File browser behavior |
| --- | --- | --- | --- |
| Import | **Import Type** | **skeleton**, selected by default and the only initial choice | Show `.hkx` and `.xml` case-insensitively. This includes both the converter's `.xml` output and `.hkx.xml`. HKX3 detects the input encoding by content and validates the skeleton and XML UUID requirements. |
| Export | **Export Format** | **Binary HKX** (default) or **HKX XML** | The chosen format determines the output encoding and filename suffix, `.hkx` for binary and `.hkx.xml` for XML. For binary exports, let the user request a matching sidecar. |

## Collections and object correspondence

One Blender collection represents one HKX content structure. Import creates a separate collection with the content type as its base name, `skeleton` for the first type. Blender may append a numeric suffix if the name is in use. The collection instance defines the scope for UUID uniqueness, so imports with the same persisted UUIDs can carry them in separate collections. [Blender data-block naming](https://docs.blender.org/api/5.2/bpy.types.ID.html#bpy.types.ID.rename)

Assign one canonical representation per UUID in a collection. Store Blender entity UUIDs as persistent custom properties. Store data-only records in a UUID-keyed `Text` data-block referenced by the collection. Preserve ordered and nullable slots, shared links, native units, and exact encodings for fields such as packed bytes and 64-bit values. Store the root UUID, `PersistedSnapshotSha256`, and a way to recover the accepted snapshot in collection metadata. Refresh the hash when the collection adopts a published snapshot. [Blender custom properties](https://docs.blender.org/api/5.2/info_quickstart.html#custom-properties) · [Blender Text data-block](https://docs.blender.org/api/5.2/bpy.types.Text.html)

Export operates on one HKX collection. This draft uses the active collection in the current view layer as the export target. Resolve editor entities against the typed HKX3 model by UUID within that collection before applying edits or writing output. Report missing, malformed, duplicate, or unresolved UUIDs as errors. [Blender active collection](https://docs.blender.org/api/5.2/bpy.types.ViewLayer.html#bpy.types.ViewLayer.active_layer_collection)

XML stores the model UUIDs as object IDs. For binary output that must preserve those UUIDs when reopened, request a new matching `.hkx.ids.json` from the writer. Keep binary-only delivery exports separate from the collection's resumable snapshot. A binary-only export leaves any existing sidecar untouched. If the HKX bytes change, that sidecar becomes stale and a later read rejects it. [File output and publication](hkx3-requirements.md#file-output-and-publication)

## Skeleton UUID mapping

Lossless import preserves the accepted HKX graph and its UUIDs in the live model and a recoverable snapshot. Native Blender objects are a projection. The typed API already converts translations to metres and normalizes quaternions, and Blender bone rest matrices discard nonuniform scale. Preserve the API's authored parent-local translation, XYZW quaternion, scale, name, and translation lock alongside the display rig. Apply explicit basis and quaternion-order conversion and keep Blender display names and bone lengths independent of the source. [API frames and units](hkx3-armature-ragdoll-design.md#frames-and-units) · [HKX pose decoding](../HKX3/HKX/Internal/ArmaturePackFile.cs) · [Blender EditBone](https://docs.blender.org/api/5.2/bpy.types.EditBone.html)

| Public UUID owner | Blender representation | Data and relationships to preserve |
| --- | --- | --- |
| `SkeletonModel.RootObjectId` | Collection root metadata | A container root uses the collection as its representative. A direct skeleton root uses the armature as its representative and repeats the UUID only as collection metadata. |
| `Armature.ObjectId` and `Ragdoll.SkeletonObjectId` | Separate armature objects | Authored skeleton identity and order. Retain animation float slot names and reference values, including unnamed slots. |
| `Bone.ObjectId` and `RagdollBone.ObjectId` | `Bone` within the corresponding armature, created through `EditBone` | Bone UUID, parent UUID and source order, authored name, translation lock, full reference transform, and optional ragdoll body UUID. |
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

- In Blender 5.2 LTS, open each browser from its File menu entry and confirm the first group starts expanded, the choices are exclusive, the defaults match the design, and the import filter includes the plain `.xml` emitted by the converter and `.hkx.xml`.
- Try packfile XML with missing, malformed, and duplicate standalone and inline UUIDs. Verify that import fails before creating a collection and gives the binary re-export command. Verify successful import of the regenerated XML.
- Import equivalent binary and XML skeletons with known persisted UUIDs. Verify the root and entity UUIDs, independently verify each collection's stored hash against its own input file, and confirm repeated imports can reuse UUIDs across collections.
- Import a direct-root skeleton and verify that collection metadata and the armature use the same root UUID while editable correspondence resolves once. Import a binary skeleton without a sidecar, save a snapshot, and verify that reopening the snapshot restores the assigned UUIDs.
- Use fixtures with nonuniform rest scale, duplicate authored bone names, shared physics definitions, and distinct joint instances across the ragdoll and companion. Save and reopen the `.blend`. Verify canonical UUIDs, parent-local authored transforms, source ordering, references, and exact replay of the untouched HKX from the retained snapshot.
- When Commit and Revert operators are available, verify that Revert returns to the last committed in-memory state, invalidates discarded descendants, and refreshes the Blender projection without changing the stored snapshot hash.
- Export from the target collection as XML and as binary HKX with a sidecar requested. When the collection adopts a published snapshot, compare its refreshed hash with an independent SHA-256 of the file and, for binary HKX, the sidecar's `hkxSha256`. Re-import both outputs and verify that the serialized IDs and Blender correspondence survive both round trips. Verify that duplicate IDs within a collection or a stale input sidecar produce errors.
- Export as binary-only to destinations with and without an existing sidecar. Verify that the HKX is published, the existing sidecar stays byte-for-byte intact, and no sidecar is created at the destination that lacked one.
