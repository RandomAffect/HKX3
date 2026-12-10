# HKX3 product requirements

## Packfile object identity

- The binary HKX and HKX3 XML readers must retain exactly one in-memory instance per serialized object in a supported packfile. Each inline occurrence has its own instance, even when its contents are identical to another occurrence. Multiple pointers to the same standalone definition resolve to the same instance.
- The binary HKX reader and writer must agree on a unique locator for each serialized object in the same snapshot. Use the object's record offset and its enclosing standalone definition's offset, both relative to `__data__`, together with its inline path of member names and array indices. Standalone definitions have an empty path. The locator distinguishes objects that share a byte offset and lets an exact reread of the emitted snapshot associate decoded objects with their original UUIDs.

## XML object IDs and sidecars

External tools use an HKX3 XML object's UUID to link that object to a representative in their own data structures. The UUID lets the external tool apply edits made to its representative back to the corresponding XML object. A version 3 sidecar preserves both standalone and inline UUIDs through the HKX → XML → HKX workflow. A direct change to the HKX bytes by another tool makes the sidecar stale.

These requirements superseded the stale-sidecar proposal from the original review of `51f3543`. The [HKX3 code quality review](hkx3-code-quality-review.md#changes-since-the-original-review) records the outcome for item 3.

### UUID assignment and preservation

- The in-memory HKX object model is the sole authority for its object UUIDs. Assign one valid UUID to each HKX object, including the root, disconnected definitions, and inline objects. UUIDs are unique within the model. Shared references resolve to the UUID of their common target. Distinct objects have distinct UUIDs within a model even when their contents match. Separate models may carry the same persisted UUIDs.
- The owning HKX object model must automatically reserve and assign a UUID to each newly authored HKX object at creation, before exposing it to callers. This applies to `AppendBone` and to all HKX records created through public API operations, including derived inline records and deliberate clones. Preserve the UUID of every surviving object through edits, staged copies, commits, and writes.
- For binary input, `ReadSkeleton` must validate and import the adjacent sidecar whenever present. When it is absent, assign fresh model-unique UUIDs during the read. For packfile XML input, require and preserve a valid `urn:uuid:` in the `name` attribute of every `<hkobject>`, including inline and disconnected records. Reject absent or malformed IDs before materializing objects or resolving references. [Current implementation status](hkx3-xml-encoding-design.md#packfile-xml-uuid-validation)
- Make the HKX model's UUIDs available through public APIs as read-only values. Public handles and snapshots derive their UUIDs from the backing HKX objects. A read-only lookup or a serializer uses assigned IDs.
- Write the model UUID as a `urn:uuid:` identifier in the `name` attribute of every XML `<hkobject>`. Only standalone definitions can be pointer targets or the `toplevelobject`. A binary writer associates the same model UUIDs with the actual locations of their serialized objects, including relocated records. [SkeletonModel file output](#skeletonmodel-file-output)

### Duplicate UUIDs in XML

- For a well-formed XML file, collect UUID occurrences from standalone definitions and inline objects across the complete document. Compare the UUID values and report every collision group in one import failure. Several pointer fields may refer to the same standalone definition by UUID.
- For every occurrence in each collision group, report the UUID, the source line, its class or containing field or array slot, and any available object label that helps the user identify it. Include the input path in the diagnostic when the caller supplies a path.
- Finish collecting collisions before failing the import. Complete this validation before resolving UUID references or opening any output for writing, so duplicate definitions cannot influence reference resolution. The library must raise an exception that contains all collision details. A CLI must return its documented processing-error status, currently `1` for `xml-to-hkx`, and print the details on standard error. The user resolves the collisions in the source XML and retries the import.

### Binary snapshot and object digest

At the top level of each sidecar, record the fingerprint-rule `version`, the SHA-256 of the entire HKX file in `hkxSha256`, and the `objects` array. Each standalone or inline object has one entry with its UUID in `id`, its SHA-256 in `fingerprint`, and its locator in `offset`, `definitionOffset`, and `inlinePath`. Use the same binary snapshot to compute the whole-file hash, collect every locator, and compute every object digest.

#### Object digest inputs

- The object's own serialized record, identified by its class name and signature.
- The serialized contents of arrays, strings, and other out-of-line data owned by the object. Follow local fixups to find these bytes. Relocating an allocation with identical contents leaves this component unchanged.
- A framed reference containing the canonical UUID bytes of each direct inline child, in field and array element order. Exclude each child's record bytes and owned payload from its parent's digest. Each child contributes those bytes to its own digest, so an edit confined to the child leaves the parent digest unchanged when the child UUID and other parent inputs stay the same.
- The destination of each outgoing reference to a standalone definition, including references stored in an owned array. Use the destination section and section-relative offset from the global fixup. Encode null references distinctly. The referenced definition's contents contribute to its own digest independently.

The HKX binary layout defines each object type's fields, field and element order, and encoding. For each object type, the binary reader must read every field the writer writes, and the writer must write every field the reader reads. For fingerprinting, the reader determines component boundaries, byte ranges, and fixup destinations from the actual serialized snapshot.

Use the same reader-based fingerprint calculation to create and validate sidecars. When producing an HKX and sidecar together, re-read the exact emitted HKX bytes from a file or an in-memory buffer to calculate the file and object digests. The writer's object locator map associates the in-memory model's UUIDs with the objects found by the reader.

Hash the components in the deterministic field and element order defined by the HKX binary layout, with unambiguous boundaries. The digest must preserve array order and distinguish null payloads from present empty payloads. Reordering fixup table entries leaves the digest unchanged if the same fields resolve to the same destinations.

For example, a frame's fixed record contains its transform, child count, and pointer slots. The name string and child-array contents live elsewhere in `__data__` and are located through local fixups. The parent pointer slot contains zero in the record. Its destination comes from a global fixup. Changing the string bytes or changing the parent fixup's destination changes the frame digest even if the fixed record bytes stay identical. [Binary reader](../HKX3/HKX/Internal/PackFileDeserializer.cs) · [Binary writer](../HKX3/HKX/Internal/PackFileSerializer.cs)

### Sidecar validation and replacement

An ordinary binary read must validate a supplied sidecar before restoring any UUIDs. `ReadSkeleton` always uses the adjacent sidecar when present. The checks apply to the exact input snapshot.

- The sidecar's fingerprint-rule version must be 3. A missing or different version requires a new sidecar.
- The stored whole-file SHA-256 must match the current HKX file's SHA-256.
- Each entry must supply a valid UUID and locator. UUID values and locators must each be unique within the sidecar.
- The sidecar entries and decoded objects must match one-to-one by locator and per-object SHA-256. Compute the object fingerprints using the candidate UUIDs from the sidecar. Install those UUIDs after validating the entire set.

Any failed check makes the input sidecar stale. A read or conversion that uses that sidecar must fail before restoring UUIDs or opening conversion output. The diagnostic must identify the stale sidecar, describe the failed check, include the sidecar and HKX paths when available, and tell the user to request a new sidecar. A version diagnostic must report the required version and the stored version if present. The CLI must print the diagnostic to standard error and return its documented processing-error status, currently `1`.

`SkeletonModel.ReadSkeletonForImport` opens a Skyrim SE skeleton from binary HKX or HKX3 XML by content. XML supplies the UUIDs in the document. For binary input, `ReadSkeletonForImport` and `ReadBinarySkeletonWithSidecar` share the same sidecar rules. If the adjacent sidecar is absent, validate the complete skeleton and create a version 3 sidecar for the exact accepted HKX bytes at `pathname + ".ids.json"`. Publish without replacing an existing file. If another import publishes first, validate the published sidecar against the same HKX bytes and return the published UUIDs. A failed read preserves the input and any existing sidecar. [Skeleton API](../HKX3/HKX/SkeletonModel.cs)

An explicit new-sidecar request for an existing binary snapshot generates a complete set of fresh UUIDs and starts a new tracing history. A sidecar published by `SkeletonModel.WriteSkeleton` carries forward the UUIDs already assigned by the model. [File output and publication](#file-output-and-publication)

## XML validation

These requirements describe the strict import target. Legacy packfile XML is unsupported. Regenerate it with `hkx-to-xml` from a known-good binary HKX. Follow the [duplicate UUID rules](#duplicate-uuids-in-xml) for object ID collisions. [XML encoding and current implementation](hkx3-xml-encoding-design.md#xml-input-and-output)

- Validate every XML field against its declared HKX type, including each component or array element. Reject values that do not conform to that type.
- Count components and elements from the XML payload. For values with a defined size, including vectors and fixed-length arrays, require exactly the specified count. Derive variable-length array sizes from their payloads.
- Reject duplicate fields within the same object and any unrecognized XML elements, attributes, field names, or content.
- Reject extra or misplaced `<hkobject>` elements. A scalar inline field can contain only one `<hkobject>`.
- Identify the offending field or XML construct in the validation error. For a count mismatch, include both the expected and actual counts.

## File output and publication

| Entry point | Files and sidecars | Publication and failure behavior |
| --- | --- | --- |
| `hkx-to-xml` | Writes XML beside the input. With `--sidecar`, requires and validates the adjacent input sidecar. Without the option, exports with fresh UUIDs. | Stages the XML and replaces its destination after successful conversion. Preserves the source HKX and sidecar. |
| `xml-to-hkx` | Writes HKX beside the input. With `--sidecar`, writes a new matching sidecar from the XML UUIDs. Binary-only output leaves any old destination sidecar in place, which becomes stale if the binary bytes change. | Completes staging before replacing the destination. Uses the paired publication rules below when writing both files. Preserves the source XML. |
| `hkx-id-sidecar`, `Util.WriteHKXIdSidecar`, `Util.UpdateHKXIdSidecar` | The tool writes an adjacent sidecar. The library can use a separate path. Explicit generation gives each object a fresh UUID. The update API retains a valid existing mapping, generates IDs if the sidecar is missing, and rejects a stale sidecar. | Stage and replace only the sidecar. Reject a destination that aliases the source HKX, including through a linked parent directory. |
| `sanitize-hkx` | Repairs the specified HKX in place. Any adjacent sidecar remains as it was and becomes stale if the HKX bytes change. | Repair and validate a private copy before replacing the input. The user can pass a copy to preserve the original file. |
| `Util.WriteXML(pack, path)` | Writes XML from the in-memory packfile to the specified path. | Stage XML beside its destination and replace it after successful serialization. |
| Library operations on caller-owned streams | `Util.WriteHKX` writes HKX and, with a second stream, its matching sidecar. `Util.WriteXML` writes XML to the supplied destination. `Util.WriteStagedHKX` and `Util.RepairStagedHKX` use caller-supplied private stages. | The caller owns opening, closing, and publishing each stream. The paired `Util.WriteHKX` overload prepares both outputs in memory before copying them to the caller's streams. A write or copy failure can leave partial or mismatched output. A repair failure can leave partial changes in its supplied stage. |
| `SkeletonModel.WriteSkeleton` | Writes XML or binary HKX by extension. Binary output leaves any existing sidecar in place by default. With `writeSidecar: true`, publishes a matching adjacent `.ids.json` carrying the model's UUIDs. | Completes staging before publication and advances the checkpoint after publishing the requested output. Uses paired publication and recovery when writing both files. |

Apply native file identity checks when an operation takes separate input and output paths. Account for hard links, symbolic links and linked parent directories on supported platforms. Reject paired save destinations that alias each other. For stream APIs that take separate input and output streams or a binary and sidecar stream, use stream identity and the open native handles for file streams. The caller must open those streams without truncating any file it still needs for input or validation. [Native identity checks](../HKX3/HKX/Internal/NativeFileIdentity.cs)

For a path-based save, finish and close all stages before publication. Paired saves publish the sidecar first, then replace the HKX. A recoverable failure replacing the HKX restores the old sidecar or removes the new sidecar if there was none. If recovery fails, the error identifies the retained backup when available. An interruption between replacements can leave a mismatched pair, which the ordinary reader detects as stale. Cleanup can also fail after both files have been published. Report errors with the paths and operation needed to recover. [Converter publication](../HKX3.Tools/CommandLine/ConversionCommand.cs) · [Library output and staging](../HKX3/HKX/Util.cs)

### Binary layout preservation

Apply these rules when writing an imported binary packfile or rebuilding it from HKX3 XML that carries its source layout.

- **Untouched round trips** reproduce the source HKX byte for byte.
- **Value-only edits with no growth** use the original storage allocations and keep unrelated records, payloads, and fixup source slots at their original offsets. Preserve untouched stored bytes and reference targets. For example, changing a stored integer from `1` to `5` uses the same number of bytes, so other records stay in place.
- **Additions and growth** permit relocation as needed. Appending bones, adding array elements, or increasing a string's encoded length must produce a valid binary even if existing offsets change. Identify additions and growth from the serialized records and field lengths, since alignment can absorb growth without changing the total file size. Preserve the surviving object UUIDs, values, and reference targets. Rebuild fixups and any requested sidecar locators from the emitted layout.

### SkeletonModel file output

`WriteSkeleton(pathname, model, writeSidecar: true)` requires an `.hkx` destination and publishes the sidecar at `pathname + ".ids.json"`. The sidecar takes its UUIDs from the candidate HKX object model and its hashes from the staged binary. Publication replaces any old destination sidecar, even when the new HKX bytes match the previous file. A binary-only save proceeds regardless of the contents of any adjacent sidecar and leaves that file untouched. A changed HKX can make its sidecar stale. On reopen, `ReadSkeleton` restores UUIDs from a valid sidecar, rejects a stale or invalid sidecar, or assigns fresh UUIDs when the sidecar is absent. XML saves preserve the model UUIDs in the document and reject `writeSidecar: true`.

A model may be saved back to the path it was read from after the input streams have closed. For binary-only and paired saves, validate the exact staged HKX by reading it back with the candidate's UUIDs assigned to the emitted records. Capture the layout baseline and preservation metadata from that snapshot. Adopt them once the binary is published, or once both files are published when a sidecar was requested. This includes cleanup failures after the complete pair is in place. `Commit()` and XML saves can advance the in-memory checkpoint while retaining the last binary baseline. The first successful binary save establishes a baseline for a model opened from XML without one. A staging or recoverable publication failure preserves the previous output, checkpoint, and layout baseline and retains pending edit UUIDs for retry. [Skeleton checkpoint design](hkx3-armature-ragdoll-design.md#hkx-data-flow-and-checkpoints)

`SkeletonModel.PersistedSnapshotSha256` returns the SHA-256 of the exact persisted HKX or XML byte sequence as 64 lowercase hexadecimal digits. `ReadSkeleton` takes it from the same input bytes used to build the accepted model. `WriteSkeleton` takes it from the staged output and adopts it with the checkpoint once all requested files are published, including when cleanup reports an error after paired publication. For paired HKX output the value equals the sidecar's `hkxSha256`. `Commit()`, `Restore()`, and failures before publication leave the previous hash in place.

## Error handling

- Throw an exception for every error, including invalid command-line arguments. Its message must identify what failed and provide the context needed to diagnose the error, such as the operation, affected file path, or invalid argument.
- Every command-line tool must catch exceptions at the command boundary, write a diagnostic to standard error that includes the exception's message, and terminate with the documented nonzero exit status appropriate to the failure.
