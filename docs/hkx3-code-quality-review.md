# HKX3 code quality review

This review covers the HKX3 library, all five command-line tools, and the test suite at commit `51f3543`.

## Recommended changes in priority order

1. **Validate array sizes before writing HKX.** Removing the required two-slot `entities` field from valid XML produced a shorter HKX that failed validation. A separate probe showed that `numelements="0"` silently discarded a supplied pointer. Use shared validation for declared counts, tuple widths, and fixed-layout fields, with field-specific errors before writing. [XML array reader](../HKX3/XMLDeserializer.cs#L352) · [Constraint model](../HKX3/HKX/hkpConstraintInstance.cs#L52)

2. **Preserve or reject unmodeled binary sections.** `CheckHKX` reported zero findings in separate probes containing non-padding bytes in the export region and `__types__`. A binary rewrite silently discarded those bytes in both cases. Share mandatory section-boundary and unsupported-content checks across checking and conversion. [Section reader](../HKX3/PackFileCommon.cs#L442) · [Section writer](../HKX3/PackFileSerializer.cs#L200)

3. **Reject ambiguous stale sidecar matches.** Reordering two definitions that differed only in their pointer targets silently exchanged their persistent IDs. On a changed snapshot, detect ambiguity before accepting an offset match. Include reference relationships in a versioned fingerprint if reconciliation needs to distinguish these objects. [Sidecar matching](../HKX3/HKXIdSidecar.cs#L65) · [Pointer fingerprint](../HKX3/PackFileDeserializer.cs#L432)

4. **Protect converter inputs using native filesystem identity.** The alias check assumes non-Windows filesystems are case-sensitive. On a case-insensitive volume, converting a binary named `skeleton.XML` could overwrite it through the output path `skeleton.xml`. This was established by source inspection. Add a regression on a case-insensitive volume. [CLI alias check](../CommandLine/ConversionCommand.cs#L264)

5. **Make graph traversal stack-safe.** A valid synthetic chain of 100,001 objects terminated the process in `PackFile.SortedObjects`. Ordinary binary and XML pointer resolution also recurse. Use iterative traversal or bounded reads with a diagnostic, and add a deep-graph regression through the public conversion entry points. [Pack traversal](../HKX3/PackFile.cs#L76) · [Binary reader](../HKX3/PackFileDeserializer.cs#L68) · [XML reader](../HKX3/XMLDeserializer.cs#L194)

6. **Release detached graphs and completed codec state.** A detached self-cyclic object was collected in the control probe. After XML export, the pack’s ID map kept it alive. All four reusable codecs also retained their last graph. Use weak ID and order associations for editable objects, retain intentionally disconnected imports, and scope codec maps and buffers to each operation. Add weak-reference regressions that keep the pack or codec alive. [Pack ownership](../HKX3/PackFile.cs#L18) · [XML writer state](../HKX3/XMLSerializer.cs#L17) · [Binary reader state](../HKX3/PackFileDeserializer.cs#L18)

7. **Make integer XML culture-invariant.** An integer array exported under `sv-SE` emitted a Unicode minus sign that the invariant-culture reader rejected. Use invariant formatting and parsing for scalars and arrays, and test a cross-locale round trip. [Integer formatter](../HKX3/XMLSerializer.cs#L174) · [Integer reader](../HKX3/XMLDeserializer.cs#L737)

8. **Make HKX and sidecar publication recoverable.** Interruption between renames can leave a missing or mismatched sidecar even with one writer. Backup cleanup can also report failure after both outputs have been published. Preserve enough state to recover the pair and distinguish publication failures from cleanup failures. [Pair publication](../CommandLine/ConversionCommand.cs#L280)

9. **Remove avoidable allocations and copies.** The `ReadByte` microprobe allocated 32 MiB to read 1 MiB. Start with direct byte reads and checked bulk reads. Then remove full-section `ToArray` copies and reuse CLI staging for sidecar output and repair. Sidecar output currently rebuilds a second graph, and repair copies the full result before staging it again. Preserve exact-byte hashing and post-repair validation. [Byte reader](../HKX3/BinaryReaderEx.cs#L217) · [Section copies](../HKX3/PackFileSerializer.cs#L200) · [Sidecar write](../HKX3/Utils/Util.cs#L146) · [Repair](../HKX3/PackFileDeserializer.cs#L337)

10. **Improve test isolation and remove redundant test machinery (complete).** Make the corpus an explicit category with a configured root. Read corpus binaries without implicit adjacent sidecars, add representative independent XML fixtures, and bound CLI subprocesses with process-tree cleanup. Remove the unused `CompareNETObjects` dependency and replace reflection on `_globalLookup` with assertions on emitted binary definitions and their order. [Corpus runner](../HKX3Tests/Utils/CompareTests.cs#L169) · [CLI test helper](../HKX3Tests/ConversionCommandTests.cs#L536) · [Test dependencies](../HKX3Tests/HKX3Tests.csproj#L12) · [Binary oracle](../HKX3Tests/Support/BinaryWriterOracle.cs#L7)

11. **Contain or retire permissive type proxies.** The opt-in path can create multiple wrappers for one binary object and uses an unsynchronized, process-lifetime type cache. If compatibility requires retaining it, test reference identity and concurrent use before changing the cache design. [Binary pointer handling](../HKX3/PackFileDeserializer.cs#L538) · [Proxy builder](../HKX3/Utils/hkDummyBuilder.cs#L9)

## Verification

The .NET 10 solution built with zero warnings or errors. All five CLI help checks passed. All 193 test cases passed across runs, including all four round-trip routes and legacy-tagfile rejection against the 7,864-file workspace corpus. The sandbox blocked VSTest’s local socket, so the tests ran through the bundled MSTest runner. The corpus runs were split after the first combined run reached its five-minute limit. The Git working tree was clean at the end of the review.
