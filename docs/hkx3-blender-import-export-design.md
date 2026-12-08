# HKX3 Blender extension import and export design

This initial design targets Blender 5.2 LTS. Extension source and its Blender manifest will live in `HKX3.Blend/`. Versioned Blender extension ZIPs for **Install from Disk** will live in `dist/`. Both paths are relative to the HKX3 repository root. Skeleton is the first supported content type. [Blender 5.2 LTS](https://www.blender.org/releases/5-2/) · [Blender extension packaging](https://docs.blender.org/manual/en/5.2/advanced/command_line/extension_arguments.html)

## File browsers

Add an **HKX** entry under each of Blender's **File → Import** and **File → Export** menus. Each entry opens a Blender file browser with its configuration in the right-side panel. The first group has a collapsible header and starts expanded. Draw the group's choices as radio buttons backed by a single enum value. [Blender panel API](https://docs.blender.org/api/5.2/bpy.types.Panel.html) · [Blender layout API](https://docs.blender.org/api/5.2/bpy.types.UILayout.html)

| Operation | First configuration group | Choices | File browser behavior |
| --- | --- | --- | --- |
| Import | **Import Type** | **skeleton**, selected by default and currently the only choice | Show files ending in `.hkx` or `.hkx.xml`, matched case-insensitively. The choice specifies the expected model type. HKX3 detects the input encoding from its contents and validates that it is a skeleton. |
| Export | **Export Format** | **Binary HKX** (default) or **HKX XML** | The chosen format determines the output encoding and filename suffix, `.hkx` for binary and `.hkx.xml` for XML. |

## Collections and object correspondence

One Blender collection represents one HKX content structure. Import creates a separate collection with the content type as its base name, `skeleton` for the first type. Blender may append a numeric suffix if the name is in use. The collection instance defines the scope for UUID uniqueness, so two imports of the same source can carry the same UUIDs in separate collections. [Blender data-block naming](https://docs.blender.org/api/5.2/bpy.types.ID.html#bpy.types.ID.rename)

Store each imported or export-bound Blender editor entity's corresponding HKX UUID in a persistent custom property. Each UUID identifies one representative within its collection. The collection itself represents the serialized root of the skeleton HKX, which can be a container, and carries that root's UUID. It also carries a custom property with the SHA-256 of the exact bytes of the imported file, whether binary or XML. The extension obtains both values from the HKX3 public API for the same source snapshot. [Blender custom properties](https://docs.blender.org/api/5.2/info_quickstart.html#custom-properties) · [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

Export operates on one HKX collection. This draft uses the active collection in the current view layer as the export target. Resolve editor entities against the typed HKX3 model by UUID within that collection before applying edits or writing output. Report missing, malformed, duplicate, or unresolved UUIDs as errors. The same UUIDs must appear as object IDs in XML or in the matching `.hkx.ids.json` sidecar written alongside binary output. [Blender active collection](https://docs.blender.org/api/5.2/bpy.types.ViewLayer.html#bpy.types.ViewLayer.active_layer_collection) · [HKX3 object IDs and sidecars](hkx3-requirements.md#xml-object-ids-and-sidecars)

## Shared workflow and public API

Keep the menu operators, collection creation, identity validation, and format selection shared. Each supported public model supplies its typed reader and writer and a two-way mapping between its records and Blender editor entities. A future model enters through the same workflow and must meet the same collection, source-hash, and UUID requirements in both formats. Use `SkeletonModel.ReadSkeleton` and `SkeletonModel.WriteSkeleton` as the typed entry points for the skeleton mapping. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

The public model API needs to expose the source SHA-256, the serialized root UUID, and the persisted UUIDs for the mapped records. The current skeleton reader validates a supplied binary sidecar and preserves the IDs from that sidecar or from XML, but those identities and the source SHA-256 are unavailable through the typed model. The current skeleton writer also needs a way to publish binary HKX with its matching sidecar. [Skeleton API](../HKX3/HKX/SkeletonModel.cs) · [Packfile identity](../HKX3/HKX/PackFile.cs)

## Decisions before implementation

- HKX3 XML preserves UUIDs for inline records, including skeleton bones. Version 2 binary sidecars preserve standalone UUIDs only. Approve how the typed API will expose inline UUIDs and how binary output will preserve them before implementing the Blender mapping. The direct-root skeleton case also needs a mapping that avoids assigning the root UUID to both the collection and an armature. [HKX3 object IDs and sidecars](hkx3-requirements.md#xml-object-ids-and-sidecars) · [Skeleton bone storage](../HKX3/HKX/Internal/Models/hkaSkeleton.cs)
- Decide how binary import handles a missing sidecar. HKX3 currently assigns fresh IDs in memory in that case. The extension needs persisted IDs to guarantee repeatable correspondence. Existing stale sidecars fail validation. [HKX3 object IDs and sidecars](hkx3-requirements.md#xml-object-ids-and-sidecars)

## Acceptance checks

- In Blender 5.2 LTS, open each browser from its File menu entry and confirm the first group starts expanded, the choices are exclusive, the defaults match the design, and the import filter shows only the two supported file suffixes.
- Import equivalent binary and XML skeletons with known persisted UUIDs. Verify the root and entity UUIDs, independently verify each collection's source hash against its own input file, and confirm repeated imports can reuse UUIDs across collections.
- Export from the target collection in both formats and re-import the outputs. Verify that the serialized IDs and Blender correspondence survive both round trips, and that duplicate IDs within a collection or a stale input sidecar produce errors.
