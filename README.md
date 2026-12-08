# HKX3

HKX3 reads, writes, checks, and repairs Skyrim Special Edition Havok packfiles, including behaviors, skeletons, and animations. It converts binary HKX to editable HKX3 XML and rebuilds HKX from that XML. The repository includes a .NET 10 library and six command-line tools.

## Changes since HKX2Library

This comparison covers the last HKX2Library commit (`5156f4f`) through the HKX3 working branch tip (`cfb3911`). HKX3 is incompatible with HKX2Library as a replacement library or conversion toolchain. Migration requires updating the project reference, namespace, read and write calls, and any tooling that consumes generated XML.

### Working round trips

HKX2Library had no working end-to-end round-trip workflow. Its tests compared decoded root objects, and its cross-format tests stopped after reading the intermediate format. HKX3 completes each route below, compares the decoded object graphs, and checks the full output file.

| Route | What the test compares |
| --- | --- |
| HKX → HKX | Rewritten binary against the untouched input HKX. |
| HKX → XML → HKX | Rebuilt binary and sidecar against the untouched input HKX and its generated sidecar. |
| XML → XML | Re-exported XML against the initial HKX3 XML export of the fixture. |
| XML → HKX → XML | Recovered XML against the initial HKX3 XML export, with an ID sidecar carrying object names through the binary step. |

The run recorded at `cfb3911` passed 184 tests. Both binary-output routes reproduced all 7,858 supported fixtures byte-for-byte, including 302 with unsorted global fixups. A separate test verified rejection of six legacy binary tagfiles. Ordinary conversion preserves supported source data and layout without a repair step. See [the corpus tests](HKX3.Tests/Utils/CompareTests.cs) for the comparison procedure.

### XML reader and writer

HKX2Library's XML reader could handle only a small part of the packfile content that HKX3 supports. Its XML writer was also incomplete. For example, the binary path handled `hkbProjectStringData.rootPath`, while the XML writer emitted only an ignored-field comment for it. HKX3 reads and writes complete packfiles for the supported Skyrim SE layouts.

HKX3 uses `<hkx3packfile>` as the root of its XML format. It reports Havok XML documents with an `<hkpackfile>` root as unsupported.

- The reader indexes named objects in `__data__` and uses `toplevelobject` to select the root. It registers each object before reading its fields, which lets it resolve forward references, shared targets, and cycles. It keeps standalone definitions in document order, including definitions disconnected from the root. Inline objects stay embedded in their owners.
- The `<hkx3packfile>` root requires `classversion`, `contentsversion`, `usertag`, `flags`, and `maxpredicate`. The reader applies these values to the binary header and raises `FormatException` if an attribute is missing. Class signatures are retained, and a binary write rejects conflicting signatures for the same class.
- The writer gives every `<hkobject>` a UUID URN in its `name` attribute. Pointer targets and `toplevelobject` refer only to standalone definitions. The reader assigns IDs to anonymous inline objects from older XML and rejects extra or misplaced object elements. It selects the root container when `toplevelobject` is absent and treats a missing `rootPath` as null. Use `Util.NormalizeXMLObjectIds` to migrate legacy numeric names such as `#0050` before import.
- Scalar and array strings preserve the difference between null and empty. An empty element marked `null="true"` represents null, while an unmarked empty element represents an empty string. The reader accepts the legacy `␀` marker for a null scalar string. Binary strings require ASCII without embedded NUL characters.
- Integer scalars and array elements use invariant decimal text. The reader also accepts the Unicode minus sign that older exports could emit. The `float` and `Half` codecs use invariant round-trip formatting. `NaN:<hex>` preserves the exact bits, using eight hexadecimal digits for `float` and four for `Half`. The codecs preserve unknown numeric enum and flag values, store opaque buffers as hexadecimal bytes, and use `wcomponents` for the additional stored lanes of transforms, matrices, and QSTransforms. Fields marked `SERIALIZE_IGNORED` can be omitted. When supplying one of those fields in XML, keep its matching comment.
- The reader counts variable-length array elements from the payload. `numelements` is ignored on input and omitted from output. Fixed-length arrays require a type such as `type="hkFixedArray2"` that matches the binary field layout. The writer emits every slot, including default values. Fixed-length model properties expose get-only `FixedArray<T>` wrappers with `Count` and an indexer for updating existing slots. Use the `hkpConstraintInstance` indexer directly for its two entity slots.

See the [XML reader](HKX3/HKX/Internal/XMLDeserializer.cs), [XML writer](HKX3/HKX/Internal/XMLSerializer.cs), and [XML metadata tests](HKX3.Tests/XMLMetadataTests.cs).

### Packfile model and binary fidelity

- Reads return a [`PackFile`](HKX3/HKX/PackFile.cs) that owns the root and standalone definitions already disconnected on import. HKX and XML writers use `PackFile.SortedObjects`. UUID and source-order associations are weak, so detached objects can be collected. A surviving definition keeps its UUID and relative source order when reattached. Newly reachable standalone definitions follow in depth-first order. The root can appear anywhere in that order.
- [Binary member roles](HKX3/HKX/Internal/Models/hkxBinaryMember.cs) identify pointer, inline, and ignored fields. The serializers preserve null pointer slots in arrays and reject null inline array entries with field and index details. [Model equality and hashing](HKX3/HKX/Internal/HavokValueEquality.cs) account for concrete type, signature, stored values, collection order, and pointer sharing and cycles. Inline objects compare by value. Floating-point equality follows .NET value semantics, while the codecs preserve the serialized bits.
- Optional `hkx3:layout` XML metadata records noncanonical local, global, and virtual fixup order in `__data__`. A binary write reuses that order when the source slots match and computes the destinations from the current object graph. Changed source slots use deterministic ordering.
- The same layout metadata can retain noncanonical boolean bytes, malformed payload string bytes, nonzero padding, a redundant root-class reference, and local fixups for arrays that are present but empty. The XML values expose the decoded forms, such as `true` and replacement `?` characters. If an edit makes the preserved locations ambiguous, the writer reports a layout error. To rebuild with canonical values after such an edit, remove the preserved `hkx3:byte` and `hkx3:emptyArrayFixup` elements, both root-class attributes if present, and `dataLayoutSha256`.
- Layout metadata also preserves supported section-header variants and the lengths of declared `0xFF` padding. Removing the entire layout element discards all preserved binary layout details.

The reader supports Skyrim SE packfiles with class version 8, contents version `hk_2010.2.0-r1`, and 64-bit little-endian layout. Legacy binary tagfiles, Havok `TAG0` tagfiles, other packfile layouts, and XML declaring a different packfile version raise `HKXUnsupportedFormatException`. Checking and conversion share section and fixup validation, including checks for gaps, trailing bytes, and unused fixups. Both verify that serializing the untouched binary model reproduces the input byte-for-byte. A mismatch prevents conversion and reports the first differing file offset when comparison can complete. Verification stages the replay in memory and limits the binary size to the managed byte-array limit. Compressed animation data and other modeled opaque payloads are carried as bytes. See the [binary reader](HKX3/HKX/Internal/PackFileDeserializer.cs) and [binary writer](HKX3/HKX/Internal/PackFileSerializer.cs).

### Projects and tools

`HKX3.sln` replaces the .NET 7 HKX2Library solution. It builds the `HKX3` library, the six command-line projects in `HKX3.Tools/`, and the MSTest suite. The library has no external runtime package dependencies. Public API sources live in `HKX3/HKX/`. The `Internal/` subdirectory contains file codecs and other implementation code, with raw Havok classes under `Internal/Models/`. [Public API sources](HKX3/HKX/) · [Havok model classes](HKX3/HKX/Internal/Models/)

## Build and use the command-line tools

Use .NET SDK 10.0.113 or a newer .NET 10.0 SDK supported by [`global.json`](global.json). Run the commands from the repository root.

```sh
dotnet build HKX3.sln
dotnet run --project HKX3.Tools/hkx-to-xml -- "skeleton.hkx"
dotnet run --project HKX3.Tools/xml-to-hkx -- "skeleton-edited.xml"
```

The first conversion writes `skeleton.xml`. Copy or edit it as `skeleton-edited.xml` to build `skeleton-edited.hkx` separately from the original. Each converter changes the input extension and writes beside the input. If an output path refers to an input file on the native filesystem, the converter rejects it with exit status 2. A successful conversion replaces any existing destination and prints its absolute path. The XML importer expects HKX3 XML with an `<hkx3packfile>` root and uses the Skyrim SE binary layout.

Each tool takes one input path, with any option before the path. Pass `-h` or `--help` for usage. For a filename that begins with a dash, pass a second `--` to end the tool's own options, for example `dotnet run --project HKX3.Tools/hkx-to-xml -- -- "-skeleton.hkx"`.

`hkx-to-xml` exports spline animations as lossless structured records. An export fails if any spline cannot be represented exactly. `xml-to-hkx` requires structured spline records and rejects legacy packed spline XML. Re-export the original HKX to update a packed XML file. Both converters support `--sidecar`. [Structured spline XML](docs/Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml)

### Inspect a skeleton

```sh
dotnet run --project HKX3.Tools/hkx-dump -- "skeleton.hkx"
```

`hkx-dump` opens a Skyrim SE skeleton read-only and writes a human-readable report to standard output. The skeleton API detects binary HKX and HKX3 XML by content and loads an adjacent `.ids.json` file for binary input when present. [Skeleton API](HKX3/HKX/SkeletonModel.cs)

The report shows armature bones and reference poses, float slots and reference values, and any available skeleton maps, ragdoll bones, rigid bodies, collision shapes, and joints. It uses zero-based indices, metres for distances, XYZW quaternions for rotations, and degrees for angular limits. It marks shape, constraint, and motor details that the public API cannot inspect. An inspection error can leave a partial report on standard output.

### Preserve XML object IDs through HKX

Create an object-ID sidecar for an existing Skyrim SE HKX, then use it during XML export.

```sh
dotnet run --project HKX3.Tools/hkx-id-sidecar -- "skeleton.hkx"
dotnet run --project HKX3.Tools/hkx-to-xml -- --sidecar "skeleton.hkx"
```

`hkx-id-sidecar` opens the HKX read-only and appends `.ids.json` to the full input path, so `skeleton.hkx` produces `skeleton.hkx.ids.json` beside it. On success, it replaces any existing sidecar with newly generated UUIDs for every standalone and inline object and prints the sidecar's absolute path.

When rebuilding edited XML, use the converter to write the matching HKX and sidecar together.

```sh
dotnet run --project HKX3.Tools/xml-to-hkx -- --sidecar "skeleton-edited.xml"
dotnet run --project HKX3.Tools/hkx-to-xml -- --sidecar "skeleton-edited.hkx"
```

Use a copy of the XML for this sequence because the second command replaces `skeleton-edited.xml`. With `-s` or `--sidecar`, the first command writes a version 3 sidecar beside the binary and preserves every standalone and inline XML UUID. The second checks the sidecar version, the whole-file SHA-256, and every object locator and fingerprint before restoring IDs. Without `--sidecar`, `hkx-to-xml` assigns fresh UUIDs to all objects. Keep the sidecar beside its HKX, use one writer at a time for each pair, and wait for it to finish before using the pair.

A stale sidecar stops conversion. Run `hkx-id-sidecar` to replace it and start a new tracing history. To retain the standalone UUIDs from a matching version 2 sidecar, export XML with `hkx-to-xml --sidecar` using a version 2-capable build, fill in missing inline UUIDs with `Util.NormalizeXMLObjectIds`, and rebuild the HKX and sidecar with this build using `xml-to-hkx --sidecar`.

Every standalone XML definition, including the root and disconnected definitions, requires a valid `urn:uuid:` in its `name` attribute. The same syntax applies when an inline object supplies a name. IDs must be unique across standalone and inline objects in a packfile. If objects reuse IDs, `xml-to-hkx` reports all collisions so you can correct the XML before retrying. [XML object ID requirements](docs/hkx3-requirements.md#xml-object-ids-and-sidecars)

### Check and repair a packfile

```sh
dotnet run --project HKX3.Tools/check-hkx -- --diagnostic "skeleton.hkx"
dotnet run --project HKX3.Tools/sanitize-hkx -- "skeleton-copy.hkx"
dotnet run --project HKX3.Tools/sanitize-hkx -- --auto-correct "skeleton-copy.hkx"
```

`check-hkx` opens the input read-only. It counts NaNs, infinities, transform problems, unrepresentable string bytes, and structural findings such as unsorted global fixups. It decodes `hkHalf` from the upper 16 bits of a single-precision value and checks whether transform rotations are orthonormal within an absolute tolerance of `0.001`. Use `-d` or `--diagnostic` for individual findings with byte offsets and object information when available. A reader error stops the scan and is reported on standard error.

`sanitize-hkx` repairs the supplied file in place, so point it at a copy when you want to retain the original. It normalizes the stored `hkTransform` W components to `(0, 0, 0, 1)`, sorts global fixups by source offset, normalizes nonzero boolean bytes to `1`, and repairs a redundant root-class reference when the root virtual fixup is intact. Use `-a` or `--auto-correct` to also replace other NaNs with zero, infinities with the largest finite value of the same sign and storage type, and unrepresentable payload string bytes with `?`. The tool validates the repaired bytes before replacing the input. It preserves the original on an unrepairable finding, such as an invalid rotation or an unsupported layout. Any change to the HKX bytes makes an existing sidecar stale.

Recursive object traversal is limited to 10,000 levels, with the root at level 1. HKX3 can stop sooner if the current thread has insufficient stack space. The library raises `HKXObjectDepthException` with the attempted depth and object location. The command-line tools report that error on standard error and return `1`.

| Exit status | Converters, `hkx-dump`, `hkx-id-sidecar`, and `sanitize-hkx` | `check-hkx` |
| --- | --- | --- |
| `0` | Success or help | Clean scan or help |
| `1` | Processing or file error | Findings or processing error |
| `2` | Invalid arguments | Invalid arguments |
| `3` | | File access error |

Results go to standard output and command errors go to standard error, including when `check-hkx` runs without `--diagnostic`. Missing XML header metadata causes `xml-to-hkx` to return `1` and identify the missing attribute. A pointer to an incompatible Havok class stops processing with status `1` and a message naming the expected and actual classes.

## Use HKX3 from C#

Add a reference to `HKX3/HKX3.csproj` from a .NET 10 C# project. The example exports an HKX file and rebuilds it at a separate path with its XML object IDs. To import your own edits, pass the edited XML path to `Util.ReadXML`. [Library project](HKX3/HKX3.csproj)

```csharp
using HKX3;
using System.IO;

PackFile source = Util.ReadHKX("skeleton.hkx");
Util.WriteXML(source, "skeleton.xml");

PackFile imported = Util.ReadXML("skeleton.xml");
using var binary = File.Create("skeleton-rebuilt.hkx");
using var ids = File.Create("skeleton-rebuilt.hkx.ids.json");
Util.WriteHKX(imported, binary, ids);
```

- `PackFile` is an opaque document returned by `Util.ReadHKX` and `Util.ReadXML`. This breaks C# callers that used `PackFile.Root`, `PackFile.SortedObjects`, `PackFile.Header`, raw Havok types, or low-level codecs. To inspect or edit stored data, export with `Util.WriteXML` and import the edited XML with `Util.ReadXML(path)` or `Util.ReadXML(stream)`. Both overloads select the Skyrim SE binary layout internally and replace the header-taking overloads for public callers.
- Use `Util.WriteHKX(pack, output)` for binary-only output. The path overload of `Util.WriteXML` publishes the file after serialization succeeds.
- `Util.ReadHKX(path)` automatically loads an adjacent `.hkx.ids.json` when present. For another sidecar location, pass separate streams to `Util.ReadHKX(hkxStream, sidecarStream)`. `Util.UpdateHKXIdSidecar(hkxPath)` creates a missing sidecar or retains the IDs of a valid sidecar for the same snapshot. To explicitly start a new tracing history, call `Util.WriteHKXIdSidecar(hkxPath, sidecarPath)`.
- To normalize XML object names, call `Util.NormalizeXMLObjectIds(input, output)` with separate streams. It preserves valid UUIDs, adds IDs to anonymous inline objects, and rewrites legacy standalone names, their linked references, and the top-level identifier.
- Use `Util.CheckHKX(input, report)` with a readable, seekable stream to receive diagnostic findings through a callback. It returns `true` on completion and propagates reader exceptions. `Util.ReadRepairedHKX(input, autoCorrect)` returns validated repaired bytes and leaves the input unchanged. `Util.ReadSanitizedHKX(input)` is the narrower operation for transform W components and global fixup ordering.
- An incompatible pointer target raises `InvalidDataException` when reading binary HKX and `FormatException` when reading HKX3 XML. Both readers accept targets of derived classes assignable to the declared pointer type.

See [the library API](HKX3/HKX/Util.cs) for overloads.

## Run the tests

Run the self-contained tests without Skyrim fixtures using the default VSTest runner.

```sh
dotnet test HKX3.sln --filter 'TestCategory!=Corpus'
```

Set `HKX3_TEST_CORPUS` to a local fixture directory containing Skyrim SE packfiles. The `Corpus` category runs the four corpus round trips, verifies sparse sample presence and multi-block no-op edits, checks native edits against independently calculated binary changes, measures graph depth during binary reads, and measures decoded frame error after adaptive recompression. With the variable unset, the corpus tests are skipped.

```sh
HKX3_TEST_CORPUS=/absolute/path/to/data dotnet test HKX3.sln --filter 'TestCategory=Corpus'
```

The corpus tests scan the configured directory and its subdirectories for `.hkx` case-insensitively, skipping symlinks and other reparse points beneath the root. They read fixture HKX streams directly and keep round-trip outputs in memory. The HKX → XML → HKX test compares the sidecar generated from the original HKX bytes with the rebuilt sidecar. The XML → HKX → XML test uses the intermediate version 3 sidecar to preserve every UUID. Both XML round-trip tests compare the entire XML byte for byte, including inline UUIDs. Known legacy binary tagfiles are excluded from the corpus tests. A self-contained header test verifies their rejection and checks the diagnostic. Byte mismatch diagnostics report the first differing offset or a length mismatch. `ReportLargestBinaryReadDepth` prints the deepest chain of first visits during ordinary binary reads, including the fixture path, object class, and `__data__` offset.

With VSTest, add `--logger 'console;verbosity=detailed'` to display the depth report from a passing corpus run.

Run `SplineRecompression` by itself to measure the adaptive compressor and optionally write a JSON report with per-file peaks and their animation, track, frame, and block indices. Use a destination in an existing directory. Errors are absolute relative ratios, with 1 meaning 100 percent. Translation and scale divide Euclidean distance by the magnitude of the original XYZ vector. Rotation divides the shortest sign-independent angular difference by the original orientation's shortest angle from identity. Floats divide the absolute difference by the absolute original value. At a zero reference an exact match gives 0 and any difference gives `"Infinity"` in the JSON. Each native float track is recompressed separately because the encoder supports one float track per clip.

```sh
HKX3_TEST_CORPUS=/absolute/path/to/corpus \
HKX3_SPLINE_RECOMPRESSION_REPORT=/absolute/path/to/report.json \
  dotnet test HKX3.sln --filter 'TestCategory=SplineRecompression'
```

At a shared frame the earlier source block supplies the dense input. Both recompressed sides are compared with that input. The report also gives separate peaks against the original later side, which can already differ before recompression. Omitted transform channels use neutral values, omitted floats use zero, and samples outside a stored knot domain hold the nearest endpoint. The test records invalid source samples as exclusions and reports other failures after writing available measurements. [Corpus recompression test](HKX3.Tests/Utils/SplineRecompressionCorpusTests.cs)

### Test runner dependencies

The test runner versions below were verified with SDK 10.0.113 and target `net10.0`. Their NuGet manifests declare MIT, which is compatible with GPLv3. [VSTest runner selection](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test#choose-a-test-runner) · [MIT license compatibility](https://www.gnu.org/licenses/license-list.html#Expat)

| Version | Packages and purpose |
| --- | --- |
| 18.12.0 | `Microsoft.NET.Test.Sdk`, `Microsoft.TestPlatform.TestHost`, `Microsoft.TestPlatform.ObjectModel`, and `Microsoft.CodeCoverage` provide build targets, the test host, contracts, and coverage integration. [VSTest source](https://github.com/microsoft/vstest/tree/v18.12.0) · [CodeCoverage package](https://www.nuget.org/packages/Microsoft.CodeCoverage/18.12.0) |
| 4.5.3 | `MSTest.TestAdapter`, `MSTest.TestFramework`, and `MSTest.Analyzers` provide discovery, assertions, and compile-time checks. [TestFX source and license](https://github.com/microsoft/testfx/tree/v4.5.3) |
| 2.5.3 | `Microsoft.Testing.Platform`, `Microsoft.Testing.Platform.MSBuild`, `Microsoft.Testing.Extensions.Telemetry`, and `Microsoft.Testing.Extensions.TrxReport.Abstractions` supply platform support, telemetry, and report contracts. The extensions resolve `Microsoft.ApplicationInsights` 2.23.0. [Platform package](https://www.nuget.org/packages/Microsoft.Testing.Platform/2.5.3) · [Telemetry dependencies](https://www.nuget.org/packages/Microsoft.Testing.Extensions.Telemetry/2.5.3#dependencies-body-tab) · [Application Insights package](https://www.nuget.org/packages/Microsoft.ApplicationInsights/2.23.0) |

## Project documentation

- [HKX3 development guidelines](docs/hkx3-development-guidelines.md)
- [Development guidelines for avoiding rework](docs/development-guidelines.md)
- [HKX3 code quality review](docs/hkx3-code-quality-review.md)
- [HKX3 refactor review](docs/hkx3-refactor-review.md)
- [HKX3 product requirements](docs/hkx3-requirements.md)
- [HKX3 XML encoding design](docs/hkx3-xml-encoding-design.md)
- [Armature and ragdoll design](docs/hkx3-armature-ragdoll-design.md)
- [Blender extension import and export design](docs/hkx3-blender-import-export-design.md)
- [Feature - Animation Clips](docs/Feature%20-%20Animation%20Clips.md)
- [Feature - Skyrim SE Spline Transform Codec](docs/Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md)
- [Havok spline compression source analysis](docs/havok-spline-compression-source-analysis.md)
- [Havok spline compression mathematics](docs/havok-spline-compression-mathematics.md)
- [C# spline compressor development plan](docs/havok-spline-compression-csharp-plan.md)

## License

HKX3 is licensed under [GPLv3](LICENSE.HKX3.txt). The [original MIT terms](LICENSE.HKX2Library.txt) continue to apply to code inherited from HKX2Library.

## Credits

- katalash for the original HKX2 library used in DSMapStudio. [katalash](https://github.com/katalash) · [DSMapStudio](https://github.com/katalash/DSMapStudio)
- JKAnderson for BinaryReaderEx and BinaryWriterEx from SoulsFormats. [JKAnderson](https://github.com/JKAnderson) · [SoulsFormats](https://github.com/JKAnderson/SoulsFormats)
- krenyy for HKX2Library. [HKX2Library](https://gitlab.com/HKX2/HKX2Library)
- Dexesttp for the HKX research notes. [hkxpack research notes](https://github.com/Dexesttp/hkxpack/tree/main/doc/hkx%20findings)
- The SkyrimSE RE and SkyrimGuild communities for research on SKSE plugins, HKX, animation, and behavior.
