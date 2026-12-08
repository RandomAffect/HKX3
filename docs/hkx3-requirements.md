# HKX3 product requirements

## Packfile object identity

- The binary HKX and HKX3 XML readers must retain exactly one in-memory instance per serialized object in a supported packfile. Each inline occurrence has its own instance, even when its contents are identical to another occurrence. Multiple pointers to the same standalone definition resolve to the same instance.
- The binary HKX reader and writer must agree on a unique locator for each serialized object in the same snapshot. Use the object's record offset and its enclosing standalone definition's offset, both relative to `__data__`, together with its inline path of member names and array indices. Standalone definitions have an empty path. The locator distinguishes objects that share a byte offset and lets an exact reread of the emitted snapshot associate decoded objects with their original UUIDs.

## XML object IDs and sidecars

External tools use an HKX3 XML object's UUID to link that object to a representative in their own data structures. The UUID lets the external tool apply edits made to its representative back to the corresponding XML object. A version 2 sidecar preserves standalone UUIDs through the HKX → XML → HKX workflow. Inline UUIDs are regenerated when exporting the rebuilt HKX. A direct change to the HKX bytes by another tool invalidates that tracing history.

These requirements superseded the stale-sidecar proposal from the original review of `51f3543`. The [HKX3 code quality review](hkx3-code-quality-review.md#changes-since-the-original-review) records the outcome for item 3.

### UUID assignment and preservation

- Write a `urn:uuid:` identifier in the `name` attribute of every XML `<hkobject>`, including the root, disconnected definitions, and inline objects. Each UUID is unique within its packfile. Only standalone definitions can be pointer targets or the `toplevelobject`.
- Require valid UUIDs on standalone definitions. Accept anonymous inline objects from older XML and assign them fresh UUIDs. Preserve supplied valid UUIDs and report missing required or invalid UUIDs with their XML location. `Util.NormalizeXMLObjectIds` preserves valid UUIDs, adds IDs to anonymous inline objects, and migrates legacy standalone names and their references.
- When exporting HKX without a sidecar, assign fresh random UUIDs to its objects. When handling an explicit new-sidecar request, assign each standalone definition a fresh random UUID.
- When writing HKX and a version 2 sidecar from XML, preserve each imported standalone UUID using the serializer's mapping from object instances to their actual offsets in the emitted HKX. A standalone definition keeps its XML UUID through this write even if its output offset changes.

### Duplicate UUIDs in XML

- For a well-formed XML file, collect UUID occurrences from standalone definitions and inline objects across the complete document. Compare the UUID values and report every collision group in one import failure. Several pointer fields may refer to the same standalone definition by UUID.
- For every occurrence in each collision group, report the UUID, the source line, its class or containing field or array slot, and any available object label that helps the user identify it. Include the input path in the diagnostic when the caller supplies a path.
- Finish collecting collisions before failing the import. Complete this validation before resolving UUID references or opening any output for writing, so duplicate definitions cannot influence reference resolution. The library must raise an exception that contains all collision details. A CLI must return its documented processing-error status, currently `1` for `xml-to-hkx`, and print the details on standard error. The user resolves the collisions in the source XML and retries the import.

### Binary snapshot and object digest

At the top level of each sidecar, record the SHA-256 of the entire HKX file and a single fingerprint-rule version that applies to every object digest. For each tracked definition, record its UUID, byte offset relative to the start of `__data__`, and per-object SHA-256. The offset and digest form a single match key, conceptually `<offset>:<sha256>`. Use the same binary snapshot to compute the whole-file hash, collect offsets, and compute all object digests.

#### Object digest inputs

- The contiguous serialized record, including its inline fields, identified by its class name and signature.
- The serialized contents of arrays, strings, and other owned out-of-line data, including data owned by inline fields. Follow local fixups to find these bytes. A relocation of an owned allocation by itself leaves this component unchanged when the payload is identical.
- The destination of each outgoing reference to a standalone definition, including references stored in an owned array. Use the destination section and section-relative offset from the global fixup. Encode null references distinctly. The referenced definition's contents contribute to its own digest independently.

The HKX binary layout defines each object type's fields, field and element order, and encoding. For each object type, the binary reader must read every field the writer writes, and the writer must write every field the reader reads. For fingerprinting, the reader determines component boundaries, byte ranges, and fixup destinations from the actual serialized snapshot.

Use the same reader-based fingerprint calculation to create and validate sidecars. When producing an HKX and sidecar together, re-read the exact emitted HKX bytes from a file or an in-memory buffer to calculate the file and object digests. The writer's object-to-offset map associates preserved XML UUIDs with the definitions found by the reader.

Hash the components in the deterministic field and element order defined by the HKX binary layout, with unambiguous boundaries. The digest must preserve array order and distinguish null payloads from present empty payloads. Reordering fixup table entries leaves the digest unchanged if the same fields resolve to the same destinations.

For example, a frame's fixed record contains its transform, child count, and pointer slots. The name string and child-array contents live elsewhere in `__data__` and are located through local fixups. The parent pointer slot contains zero in the record. Its destination comes from a global fixup. Changing the string bytes or changing the parent fixup's destination changes the frame digest even if the fixed record bytes stay identical. [Array writer](../HKX3/HKX/Internal/PackFileSerializer.cs#L306) · [Object pointer writer](../HKX3/HKX/Internal/PackFileSerializer.cs#L355) · [String writer](../HKX3/HKX/Internal/PackFileSerializer.cs#L392)

### Sidecar validation and replacement

An ordinary read may restore UUIDs from a supplied sidecar only after all checks pass for the same HKX snapshot.

- The sidecar's fingerprint-rule version must match the latest version used by the importing HKX3 build. A missing or different version requires regeneration.
- The stored whole-file SHA-256 must match the current HKX file's SHA-256.
- The sidecar entries and current tracked definitions must match one-to-one. An entry matches a definition only when both its `__data__`-relative offset and its per-object SHA-256 match. A missing, extra, or mismatched entry fails this check.

Any failed check makes the sidecar stale. The library must raise an exception before restoring UUIDs or opening any output for writing. The diagnostic must identify the stale sidecar, describe the failed check, include the sidecar and HKX paths when available, and tell the user to request a new sidecar. A version diagnostic must report the required version and the stored version if present. The CLI must print the diagnostic to standard error and return its documented processing-error status, currently `1`.

An explicit new-sidecar request is the only recovery for a stale sidecar. Generate a complete set of fresh UUIDs and write them with the current HKX hash, offsets, and object digests to the final sidecar path. The resulting sidecar starts a new tracing history.

## XML validation

- Validate every XML field against its declared HKX type, including each component or array element. Reject values that do not conform to that type.
- Count components and elements from the XML payload. For values with a defined size, including vectors and fixed-length arrays, require exactly the specified count. Derive variable-length array sizes from their payloads.
- Reject duplicate fields within the same object and any unrecognized XML elements, attributes, field names, or content.
- Reject extra or misplaced `<hkobject>` elements. A scalar inline field can contain only one `<hkobject>`.
- Identify the offending field or XML construct in the validation error. For a count mismatch, include both the expected and actual counts.

## Direct file output

- For every CLI and library operation that opens an output path, write directly to the final destination. Create a missing file and truncate an existing file. Apply this to HKX, XML, and ID sidecar outputs.
- Keep source files intact. Write `sanitize-hkx` repairs to a separate destination.
- Before truncating or writing any destination, verify that it refers to a different file from each source and each other destination. Compare operating-system file identities from the handles used to read sources and write destinations. This must detect hard links and symbolic links in the filename or any parent directory. Apply the check in both the CLI and public library APIs. Throw an exception if the check cannot establish that the files are distinct.
- Open existing destinations without truncation for the identity check, then truncate and write through the same verified handles. Create new destinations exclusively so a file that appears after the check cannot be truncated.
- `Util.WriteHKXIdSidecar` must reject a sidecar destination that reaches the source HKX through a symlinked parent directory on Linux and leave the source HKX byte-for-byte intact.
- Do not use temporary output files, moves or replacements that publish them over a destination, and the associated backups and rollback logic.
- Report success only after all requested outputs have been written and closed. Handle write failures according to the [error-handling requirements](#error-handling). A failed or interrupted write may leave a truncated or partial output, or a mismatched HKX and sidecar.

## Error handling

- Throw an exception for every error, including invalid command-line arguments. Its message must identify what failed and provide the context needed to diagnose the error, such as the operation, affected file path, or invalid argument.
- Every command-line tool must catch exceptions at the command boundary, write a diagnostic to standard error that includes the exception's message, and terminate with the documented nonzero exit status appropriate to the failure.
