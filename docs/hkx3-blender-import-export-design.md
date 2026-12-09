# HKX3 Blender extension import and export design

This proposed extension targets Blender 5.2 LTS. Skeletons are the first planned content type. Extension source and its manifest will live in `HKX3.Blend/`. Versioned ZIPs for **Install from Disk** will live in `dist/`. Both paths are relative to the HKX3 repository root. [Blender 5.2 LTS](https://www.blender.org/releases/5-2/) · [Blender extension packaging](https://docs.blender.org/manual/en/5.2/advanced/command_line/extension_arguments.html)

## Shared workflow and public API

Keep the menu operators, collection creation, identity validation, and format selection shared. Each supported public model supplies its typed reader and writer and a two-way mapping between its records and Blender editor entities. A future model enters through the same workflow and must meet the same collection, source-hash, and UUID requirements in both formats. Use `SkeletonModel.ReadSkeleton` and `SkeletonModel.WriteSkeleton` as the typed entry points for the skeleton mapping. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

| Dependency | Current HKX3 behavior | Blender integration requirement |
| --- | --- | --- |
| Import | `ReadSkeleton` accepts binary HKX and HKX XML. For binary input it validates an adjacent sidecar when present, otherwise assigning fresh UUIDs in memory. A stale sidecar fails the read. | Use the accepted model as the source of the imported values and UUIDs. |
| Read-only UUID access | `RootObjectId`, record `ObjectId` properties, and `GetObjectIdentities()` expose the accepted model's UUIDs, including UUIDs assigned when an edit creates a record. | Read the root UUID and each mapped record's UUID through the public API. Create new records through HKX3 and use the UUIDs the model assigns at creation. |
| Exact source SHA-256 | Public access to the hash of the bytes `ReadSkeleton` actually read is an open design decision for both encodings. | Obtain the source hash and UUIDs for the same accepted import snapshot. |
| Export | `WriteSkeleton` stages one output. For binary HKX, it validates any existing destination sidecar against the staged bytes. | Use the planned binary writer once implemented. Request a matching sidecar from the model UUIDs when the binary export needs persistent correspondence. XML output stores the model UUIDs in the document. |

[Current and approved output rules](hkx3-requirements.md#file-output-and-publication) · [Skeleton UUID implementation plan](hkx3-armature-ragdoll-design.md#uuid-implementation-plan)

## Decisions before implementation

- **Open API decision.** Decide how the public model exposes the SHA-256 of the exact source snapshot used on import. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)
- **Direct-root mapping.** The collection holds the root UUID as metadata. If the skeleton is the root, the armature is the single editable representative for that UUID. When a container is the HKX root, the armature maps to the skeleton's own UUID. [Collection correspondence](#collections-and-object-correspondence)
- **Reopen policy.** An import without a sidecar can use its assigned UUIDs while the model stays open. To resume editing after reopening, persist those UUIDs by saving a model snapshot as XML or as binary HKX with its matching sidecar. Reopen that snapshot for UUID matching. An independent read of the sidecar-free source assigns fresh UUIDs even if the source hash is unchanged. [HKX3 object IDs and sidecars](hkx3-requirements.md#xml-object-ids-and-sidecars)

## File browsers

Add an **HKX** entry under each of Blender's **File → Import** and **File → Export** menus. Each entry opens a Blender file browser with its configuration in the right-side panel. The first group has a collapsible header and starts expanded. Draw the group's choices as radio buttons backed by a single enum value. [Blender panel API](https://docs.blender.org/api/5.2/bpy.types.Panel.html) · [Blender layout API](https://docs.blender.org/api/5.2/bpy.types.UILayout.html)

| Operation | First configuration group | Choices | File browser behavior |
| --- | --- | --- | --- |
| Import | **Import Type** | **skeleton**, selected by default and the only initial choice | Show files ending in `.hkx` or `.hkx.xml`, matched case-insensitively. The choice specifies the expected model type. HKX3 detects the input encoding from its contents and validates that it is a skeleton. |
| Export | **Export Format** | **Binary HKX** (default) or **HKX XML** | The chosen format determines the output encoding and filename suffix, `.hkx` for binary and `.hkx.xml` for XML. For binary exports, let the user request a matching sidecar. |

## Collections and object correspondence

One Blender collection represents one HKX content structure. Import creates a separate collection with the content type as its base name, `skeleton` for the first type. Blender may append a numeric suffix if the name is in use. The collection instance defines the scope for UUID uniqueness, so imports with the same persisted UUIDs can carry them in separate collections. [Blender data-block naming](https://docs.blender.org/api/5.2/bpy.types.ID.html#bpy.types.ID.rename)

Store each imported or export-bound Blender editor entity's corresponding HKX UUID in a persistent custom property. Each UUID identifies one editable representative within its collection. Store the serialized root UUID and the SHA-256 of the exact imported binary or XML bytes as collection metadata. Use the values from the same accepted model import. [Blender custom properties](https://docs.blender.org/api/5.2/info_quickstart.html#custom-properties)

Export operates on one HKX collection. This draft uses the active collection in the current view layer as the export target. Resolve editor entities against the typed HKX3 model by UUID within that collection before applying edits or writing output. Report missing, malformed, duplicate, or unresolved UUIDs as errors. [Blender active collection](https://docs.blender.org/api/5.2/bpy.types.ViewLayer.html#bpy.types.ViewLayer.active_layer_collection)

XML stores the model UUIDs as object IDs. For binary output that must preserve those UUIDs when reopened, request a new matching `.hkx.ids.json` from the writer. A binary-only export publishes just the HKX and leaves any existing sidecar untouched. If the HKX bytes change, that sidecar becomes stale and a later read rejects it. [File output and publication](hkx3-requirements.md#file-output-and-publication)

## Acceptance checks

- In Blender 5.2 LTS, open each browser from its File menu entry and confirm the first group starts expanded, the choices are exclusive, the defaults match the design, and the import filter shows only the two supported file suffixes.
- Import equivalent binary and XML skeletons with known persisted UUIDs. Verify the root and entity UUIDs, independently verify each collection's source hash against its own input file, and confirm repeated imports can reuse UUIDs across collections.
- Import a direct-root skeleton and verify that collection metadata and the armature use the same root UUID while editable correspondence resolves once. Import a binary skeleton without a sidecar, save a snapshot, and verify that reopening the snapshot restores the assigned UUIDs.
- Export from the target collection as XML and as binary HKX with a sidecar requested. Re-import both outputs and verify that the serialized IDs and Blender correspondence survive both round trips. Verify that duplicate IDs within a collection or a stale input sidecar produce errors.
- Export as binary-only to destinations with and without an existing sidecar. Verify that the HKX is published, the existing sidecar stays byte-for-byte intact, and no sidecar is created at the destination that lacked one.
