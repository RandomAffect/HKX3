# HKX3

HKX3 reads, writes, checks, and repairs Skyrim Special Edition Havok packfiles, including behaviors, skeletons, and animations. It converts binary HKX to editable HKX3 XML and rebuilds HKX from that XML. The repository includes a .NET 10 library and six command-line tools.

## Build and use the command-line tools

### Quick start

Use .NET SDK 10.0.113 or a newer .NET 10.0 SDK supported by [`global.json`](global.json). Run the commands from the repository root.

```sh
dotnet build HKX3.sln
dotnet run --project HKX3.Tools/hkx-to-xml -- "skeleton.hkx"
```

Copy the resulting `skeleton.xml` to `skeleton-edited.xml` and edit that copy. Build a separate HKX from the edited XML.

```sh
dotnet run --project HKX3.Tools/xml-to-hkx -- "skeleton-edited.xml"
```

Each converter changes the input extension and writes beside the input. If an output path refers to an input file on the native filesystem, the converter rejects it with exit status 2. A successful conversion replaces any existing destination and prints its absolute path. The XML importer expects HKX3 XML with an `<hkx3packfile>` root and uses the Skyrim SE binary layout.

Each tool takes one input path, with any option before the path. Pass `-h` or `--help` for usage. For a filename that begins with a dash, pass a second `--` to end the tool's own options, for example `dotnet run --project HKX3.Tools/hkx-to-xml -- -- "-skeleton.hkx"`.

`hkx-to-xml` exports spline animations as lossless structured records. An export fails if any spline cannot be represented exactly. `xml-to-hkx` requires structured spline records and rejects legacy packed spline XML. Re-export the original HKX to update a packed XML file. Both converters support `--sidecar`. [Structured spline XML](docs/Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml)

### Inspect a skeleton

```sh
dotnet run --project HKX3.Tools/hkx-dump -- "skeleton.hkx"
```

`hkx-dump` opens a Skyrim SE skeleton read-only and writes a human-readable report to standard output. The report includes the serialized root UUID and the UUIDs of the objects it describes. The skeleton API detects binary HKX and HKX3 XML by content. For binary input it uses a matching adjacent version 3 `.ids.json` sidecar when present and assigns fresh UUIDs when absent. Supply current HKX3 XML with UUIDs on every object. [Skeleton API](HKX3/HKX/SkeletonModel.cs) · [XML import policy and implementation status](docs/hkx3-xml-encoding-design.md#packfile-xml-uuid-validation)

The report shows armature bones and reference poses, float slots and reference values, and any available skeleton maps, ragdoll bones, rigid bodies, collision shapes, and joints. It uses zero-based indices, metres for distances, XYZW quaternions for rotations, and degrees for angular limits. It marks shape, constraint, and motor details that the public API cannot inspect. An inspection error can leave a partial report on standard output.

### Preserve XML object IDs through HKX

Use the matching sidecar during XML export to retain the existing UUIDs. To start a new tracing history for a Skyrim SE HKX, create a sidecar first.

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

A stale input sidecar stops conversion when `hkx-to-xml` reads it with `--sidecar`. Run `hkx-id-sidecar` to replace it and start a new tracing history. Current tools require version 3 sidecars. [File output and publication](docs/hkx3-requirements.md#file-output-and-publication)

The supported format requires a unique `urn:uuid:` in the `name` attribute of every `<hkobject>`, including standalone, inline, root, and disconnected records. Replace legacy XML by running `hkx-to-xml` on a known-good binary HKX, using `--sidecar` if it has a matching version 3 sidecar whose IDs you want to retain. The current reader still accepts anonymous inline objects and assigns fresh IDs. Strict rejection of that input is pending. [XML object ID requirements](docs/hkx3-requirements.md#xml-object-ids-and-sidecars) · [Current reader behavior](docs/hkx3-xml-encoding-design.md#packfile-xml-uuid-validation)

### Check and repair a packfile

```sh
dotnet run --project HKX3.Tools/check-hkx -- --diagnostic "skeleton.hkx"
```

Copy `skeleton.hkx` to `skeleton-copy.hkx` before running a repair. Choose additional repairs with the options below.

```sh
dotnet run --project HKX3.Tools/sanitize-hkx -- "skeleton-copy.hkx"
dotnet run --project HKX3.Tools/sanitize-hkx -- --auto-correct "skeleton-copy.hkx"
dotnet run --project HKX3.Tools/sanitize-hkx -- --remove-mismappings "skeleton-copy.hkx"
```

`check-hkx` opens the input read-only. It counts NaNs, infinities, transform problems, unrepresentable string bytes, and structural findings such as unsorted global fixups. It decodes `hkHalf` from the upper 16 bits of a single-precision value and checks whether transform rotations are orthonormal within an absolute tolerance of `0.001`. For a skeleton mapper's `extractedMotionMapping`, it reports each translation or scale W component that differs from the stock value. Use `-d` or `--diagnostic` for individual findings with byte offsets and object information when available. A reader error stops the scan and is reported on standard error.

`sanitize-hkx` repairs the supplied file in place, so point it at a copy when you want to retain the original. It normalizes the stored `hkTransform` W components to `(0, 0, 0, 1)` and the mapper's `extractedMotionMapping` translation and scale W components to `(+0, 1)`. It sorts global fixups by source offset, normalizes nonzero boolean bytes to `1`, and repairs a redundant root-class reference when the root virtual fixup is intact. Use `-a` or `--auto-correct` to also replace other NaNs with zero, infinities with the largest finite value of the same sign and storage type, and unrepresentable payload string bytes with `?`. The tool validates the repaired bytes before replacing the input. It preserves the original on an unrepairable finding, such as an invalid rotation or an unsupported layout. Any change to the HKX bytes makes an existing sidecar stale. [Mapper investigation](docs/hkx3-skeleton-mapper-investigation.md#decisions)

`check-hkx` also reports each simple-mapping destination driven by multiple distinct source bones. Use `sanitize-hkx -m` or `--remove-mismappings` to remove unreciprocated crossed `_L`/`_R` rows when both endpoints have unique reciprocal same-side partners. Default repairs leave those mapping rows intact. Unresolved conflicts remain visible in Check. [Mapper repair rules](docs/hkx3-skeleton-mapper-investigation.md#decisions)

Recursive object traversal is limited to 10,000 levels, with the root at level 1. HKX3 can stop sooner if the current thread has insufficient stack space. The library raises `HKXObjectDepthException` with the attempted depth and object location. The command-line tools report that error on standard error and return `1`.

| Exit status | Converters, `hkx-dump`, `hkx-id-sidecar`, and `sanitize-hkx` | `check-hkx` |
| --- | --- | --- |
| `0` | Success or help | Clean scan or help |
| `1` | Processing or file error | Findings or processing error |
| `2` | Invalid arguments | Invalid arguments |
| `3` | | File access error |

Results go to standard output and command errors go to standard error, including when `check-hkx` runs without `--diagnostic`. Missing XML header metadata causes `xml-to-hkx` to return `1` and identify the missing attribute. A pointer to an incompatible Havok class stops processing with status `1` and a message naming the expected and actual classes.

#### Ragdoll consistency

```sh
dotnet run --project HKX3.Tools/check-hkx -- --ragdoll-consistency --diagnostic "skeleton.hkx"
```

Use `-r` or `--ragdoll-consistency` to compare the animation and ragdoll reference poses, examine joint placement, and check the stored mass properties against supported collider geometry. The report prints the stored and collider-derived whole-ragdoll centers of mass when available. Each aggregate counts unique live dynamic ragdoll bodies once. `--diagnostic` prints individual measurements and findings. An internal inconsistency returns status `1`. Alignment differences, discrepancies against the uniform-density collider model, and unsupported comparisons are advisory. [Ragdoll consistency check](docs/hkx3-armature-ragdoll-design.md#ragdoll-consistency-check)

The planned `sanitize-hkx --normalize-ragdoll` option will align supported mapped origins, including the COM root. It will scale body mass and collider dimensions by the new-to-old segment length ratio, center each collider on its revised segment, and recalculate uniform-density inertia. The true body axes will use the smallest rotation that reproduces the calculated tensor within tolerance using diagonal inertia. Acceptance tests will measure joint closure, physical ankle pivots, and foot support. [Ragdoll normalization](docs/hkx3-armature-ragdoll-design.md#ragdoll-normalization) · [Acceptance checks](docs/hkx3-armature-ragdoll-design.md#planned-acceptance-checks)

### Projects and tools

`HKX3.sln` builds the `HKX3` library, the six command-line projects in `HKX3.Tools/`, the Blender bridge, and the MSTest suite. The library has no external runtime package dependencies. Public API sources live in `HKX3/HKX/`. The `Internal/` subdirectory contains file codecs and other implementation code, with raw Havok classes under `Internal/Models/`. [Public API sources](HKX3/HKX/) · [Havok model classes](HKX3/HKX/Internal/Models/)

## Build and smoke-test the Blender extension

The same ZIP targets stock Blender 5.2 LTS on Fedora 44, Windows 10, and Windows 11 x86-64. Build on Fedora 44 with `blender` on `PATH`, the .NET 10 SDK selected by `global.json`, CMake, native C and C++ tools, GNU binutils, and Fedora's `mingw64-gcc-c++` and `mingw64-winpthreads-static` packages. Initialize `Third-Part/JoltPhysics` at the commit pinned by HKX3. Run the installed extension with Fedora's `dotnet-runtime-10.0` package or the Windows .NET 10 x64 Runtime. The SDK can also supply the runtime. Use `DOTNET_ROOT_X64` for a non-default .NET installation. [Fedora .NET](https://learn.microsoft.com/en-us/dotnet/core/install/linux-fedora?tabs=dotnet10) · [Windows .NET](https://learn.microsoft.com/en-us/dotnet/core/install/windows) · [Fedora MinGW-w64 GCC](https://packages.fedoraproject.org/pkgs/mingw-gcc/mingw64-gcc-c%2B%2B/)

```sh
git submodule update --init -- Third-Part/JoltPhysics
HKX3.Blend/build.sh
```

Each successful build to the repository's `dist/` directory increments the patch in `HKX3.Blend/blender_manifest.toml`, publishes a ZIP with the new version, and prints its path. Earlier ZIPs remain available. Failed builds leave the version unchanged. Pass a different output directory to build a local ZIP at the current manifest version. [Extension packaging design](docs/hkx3-blender-import-export-design.md)

Install the ZIP through **Preferences → Add-ons → Install from Disk** and use **File → Import → HKX (.hkx, .xml)** to import the animation skeleton and any ragdoll from binary HKX or HKX3 XML. The importer checks the saved placements of bound ragdoll bodies against their bones before creating Blender objects. XML requires UUIDs on every object. Regenerate older XML with `hkx-to-xml` from a known-good binary. Use `--sidecar` when the binary has a matching sidecar and you want to preserve its UUIDs. [Blender ragdoll import](docs/hkx3-blender-import-export-design.md#ragdoll-import) · [XML object IDs](docs/hkx3-xml-encoding-design.md#packfile-xml-uuid-validation)

By default, the importer stores `hkx_source_path` relative to the `.blend` directory. Before the first save, it uses Blender's default Save As directory. To store an absolute pathname, check **Use Absolute Path** in the **Import Options** panel beneath **Import Type**. [Source path behavior](docs/hkx3-blender-import-export-design.md#collections-and-object-correspondence)

Select an imported animation armature and open **HKX3 → Ragdoll** in the viewport sidebar. The ragdoll follows the animation in **Pose**. Choose **Simulate** to release it into Jolt at the current frame and drive the animation armature during playback. Step from the preceding frame first to carry motion into release. [Pose and simulation](docs/hkx3-blender-import-export-design.md#pose-and-simulation)

Expand **Bone Transforms** to inspect a ragdoll bone's authored and evaluated frames. New imports display posed bone links and translucent collider meshes in separate child collections. [Ragdoll viewport display](docs/hkx3-blender-import-export-design.md#ragdoll-display-and-physics-properties)

Select a bound bone span or leaf marker to inspect its body's mass properties. **Simulate** uses the authored HKX center of mass and inertia tensor. [Jolt design](docs/hkx3-blender-import-export-design.md#jolt-simulation-design) · [Body data on bone spans](docs/hkx3-blender-import-export-design.md#body-data-on-bone-spans)

Use **HKX3 → Ragdoll Physics** in Object Mode to inspect and stage mass, joint, and motor edits. Save the `.blend` to keep staged edits. Use **File → Export → HKX** to write them to a binary or XML skeleton. XML and binary exports with **Write UUID Sidecar** become the collection's verified working source. [Physics inspector](docs/hkx3-blender-import-export-design.md#ragdoll-display-and-physics-properties) · [Export modes](docs/hkx3-blender-import-export-design.md#delivery-and-resumable-exports)

Check **Create Ground Plane** in **Import Options** to add a movable floor for the imported ragdoll's simulation. After moving or resizing the floor, start a fresh simulation to use the updated collider. [Ground plane](docs/hkx3-blender-import-export-design.md#ground-plane)

The first binary import creates a `.hkx.ids.json` beside the source if it is missing. For a read-only asset directory, import a working copy in a writable directory. Copy an existing matching sidecar with the HKX to retain its UUIDs. [Sidecar rules](docs/hkx3-requirements.md#sidecar-validation-and-replacement)

Run the Fedora and Windows smoke tests with the same ZIP. Replace `MAJOR.MINOR.PATCH` in the commands with the version printed by the build. The Fedora runner also builds a temporary ZIP at the current manifest version when invoked without a ZIP pathname. On Windows, run the PowerShell command from an x64 Visual Studio developer shell with the .NET 10 SDK and stock Blender installed. Both runners validate and install the archive in an isolated offline Blender profile. They check import, sidecar reuse, `.blend` persistence, export, the packaged Jolt adapter, and the **Simulate** and **Pose** controls. [Fedora smoke runner](HKX3.Blend/tests/smoke-test.sh) · [Windows smoke runner](HKX3.Blend/tests/smoke-test.ps1) · [Jolt units verification](docs/hkx3-armature-ragdoll-design.md#blender-simulation-units-verification)

```sh
HKX3.Blend/tests/smoke-test.sh dist/hkx3-MAJOR.MINOR.PATCH.zip
```

```powershell
& .\HKX3.Blend\tests\smoke-test.ps1 -Archive .\dist\hkx3-MAJOR.MINOR.PATCH.zip
```

Set `HKX3_BLENDER` to select a Blender executable for the build or smoke tests. Set `HKX3_MINGW_TOOLCHAIN` if Fedora's MinGW-w64 CMake toolchain file is outside its default location. [Jolt implementation and test plan](docs/hkx3-blender-import-export-design.md#jolt-implementation-and-test-plan)

## Use HKX3 from C#

Add a reference to `HKX3/HKX3.csproj` from a .NET 10 C# project. The example exports an HKX file and rebuilds it at a separate path with its XML object IDs. Use new paths for both rebuilt outputs. To import your own edits, pass the edited XML path to `Util.ReadXML`. [Library project](HKX3/HKX3.csproj)

```csharp
using HKX3;
using System.IO;

PackFile source = Util.ReadHKX("skeleton.hkx");
Util.WriteXML(source, "skeleton.xml");

PackFile imported = Util.ReadXML("skeleton.xml");
using var binary = File.Open("skeleton-rebuilt.hkx", FileMode.CreateNew, FileAccess.Write);
using var ids = File.Open("skeleton-rebuilt.hkx.ids.json", FileMode.CreateNew, FileAccess.Write);
Util.WriteHKX(imported, binary, ids);
```

- `PackFile` is an opaque document returned by `Util.ReadHKX` and `Util.ReadXML`. To inspect or edit stored data, export with `Util.WriteXML` and import the edited XML with `Util.ReadXML(path)` or `Util.ReadXML(stream)`. Both overloads select the Skyrim SE binary layout internally.
- Use `Util.WriteHKX(pack, output)` for binary-only output. The caller controls opening, closing, and publication for stream-based output. The path overload of `Util.WriteXML` stages and publishes the file after serialization succeeds. [Library and CLI output rules](docs/hkx3-requirements.md#file-output-and-publication)
- `Util.ReadHKX(path)` automatically loads an adjacent `.hkx.ids.json` when present. For another sidecar location, pass separate streams to `Util.ReadHKX(hkxStream, sidecarStream)`. `Util.UpdateHKXIdSidecar(hkxPath)` creates a missing sidecar or retains the IDs of a valid sidecar for the same snapshot. To explicitly start a new tracing history, call `Util.WriteHKXIdSidecar(hkxPath, sidecarPath)`.
- Use `Util.CheckHKX(input, report)` with a readable, seekable stream to receive diagnostic findings through a callback. It returns `true` on completion and propagates reader exceptions. `Util.ReadRepairedHKX(input, autoCorrect)` returns validated repaired bytes and leaves the input unchanged. `Util.ReadSanitizedHKX(input)` is the narrower operation for transform W components and global fixup ordering.
- An incompatible pointer target raises `InvalidDataException` when reading binary HKX and `FormatException` when reading HKX3 XML. Both readers accept targets of derived classes assignable to the declared pointer type.

For typed skeleton inspection and editing, open the asset with `SkeletonModel.ReadSkeleton`. Save with `SkeletonModel.WriteSkeleton(path, model)`. The `.xml` extension stores the model's UUIDs in XML, and `.hkx` publishes just the binary and leaves any adjacent sidecar in place. To preserve the model's UUIDs when reopening the binary, pass `writeSidecar: true` to publish a matching `<path>.ids.json`. [Skeleton API example](docs/hkx3-armature-ragdoll-design.md#current-skeletonmodel-api) · [Skeleton file output](docs/hkx3-requirements.md#skeletonmodel-file-output)

Use `model.CheckRagdollConsistency()` to obtain a detached report for the current skeleton revision, including staged edits. For a binary stream, use `Util.CheckHKX(input, report, out var ragdoll)` to reuse the same decoded snapshot for both checks. The planned normalization operation will use the same report to validate its staged result. [Ragdoll consistency check](docs/hkx3-armature-ragdoll-design.md#ragdoll-consistency-check) · [Ragdoll normalization](docs/hkx3-armature-ragdoll-design.md#ragdoll-normalization)

### XML reader and writer

HKX3 packfile XML uses the `<hkx3packfile>` root and stores UUIDs for both standalone and inline objects. The encoding reference describes current reader behavior and the validation requirements for packfile XML, structured spline records, and standalone sampled XML. [XML input and output](docs/hkx3-xml-encoding-design.md#xml-input-and-output)

### Packfile model and binary fidelity

- Reads return a [`PackFile`](HKX3/HKX/PackFile.cs) that owns the root and standalone definitions already disconnected on import. HKX and XML writers use `PackFile.SortedObjects`. UUID and source-order associations are weak, so detached objects can be collected. A surviving definition keeps its UUID and relative source order when reattached. Newly reachable standalone definitions follow in depth-first order. The root can appear anywhere in that order.
- [Binary member roles](HKX3/HKX/Internal/Models/hkxBinaryMember.cs) identify pointer, inline, and ignored fields. The serializers preserve null pointer slots in arrays and reject null inline array entries with field and index details. [Model equality and hashing](HKX3/HKX/Internal/HavokValueEquality.cs) account for concrete type, signature, stored values, collection order, and pointer sharing and cycles. Inline objects compare by value. Floating-point equality follows .NET value semantics, while the codecs preserve the serialized bits.
- Optional `hkx3:layout` XML metadata records noncanonical local, global, and virtual fixup order in `__data__`. A binary write reuses that order when the source slots match and computes the destinations from the current object graph. Changed source slots use deterministic ordering.
- The same layout metadata can retain noncanonical boolean bytes, malformed payload string bytes, nonzero padding, a redundant root-class reference, and local fixups for arrays that are present but empty. The XML values expose the decoded forms, such as `true` and replacement `?` characters.
- Layout metadata also preserves supported section-header variants and the lengths of declared `0xFF` padding. Removing the entire layout element discards all preserved binary layout details.

`hkx-to-xml` exports a layout baseline, and `ReadSkeleton` also captures one when opening binary HKX. The writer checks that value-only edits keep existing offsets stable. When an edit adds or grows data, it rebuilds the offsets and fixups and carries forward source bytes that can be matched to surviving fields. After `WriteSkeleton` successfully publishes binary HKX, the next edit uses the published layout. Older XML with offset-only preservation metadata still requires those offsets to match. Re-export the original HKX to capture its baseline before making growth edits. [Binary layout requirements](docs/hkx3-requirements.md#binary-layout-preservation) · [Writer behavior](docs/hkx3-armature-ragdoll-design.md#hkx-data-flow-and-checkpoints)

The reader supports Skyrim SE packfiles with class version 8, contents version `hk_2010.2.0-r1`, and 64-bit little-endian layout. Legacy binary tagfiles, Havok `TAG0` tagfiles, other packfile layouts, and XML declaring a different packfile version raise `HKXUnsupportedFormatException`. Checking and conversion share section and fixup validation, including checks for gaps, trailing bytes, and unused fixups. Both verify that serializing the untouched binary model reproduces the input byte-for-byte. A mismatch prevents conversion and reports the first differing file offset when comparison can complete. Verification stages the replay in memory and limits the binary size to the managed byte-array limit. Compressed animation data and other modeled opaque payloads are carried as bytes. See the [binary reader](HKX3/HKX/Internal/PackFileDeserializer.cs) and [binary writer](HKX3/HKX/Internal/PackFileSerializer.cs).

## Run the tests

Run the self-contained tests without Skyrim fixtures using the default VSTest runner.

```sh
dotnet test HKX3.sln --filter 'TestCategory!=Corpus'
```

The opt-in `SplineReference` comparisons use the pinned synthetic captures recorded with the compressor. [Reference inputs and commands](docs/havok-spline-compression-csharp-plan.md#parity-capture-and-skyrim-compatibility)

### Corpus tests

Set `HKX3_TEST_CORPUS` to a local fixture directory containing Skyrim SE packfiles. The `Corpus` category runs the four corpus round trips, verifies sparse sample presence and multi-block no-op edits, checks native animation edits and `SkeletonModel` scalar edits against independently calculated binary changes, measures graph depth during binary reads, and measures decoded frame error after adaptive recompression. With the variable unset, the corpus tests are skipped.

```sh
HKX3_TEST_CORPUS=/absolute/path/to/data dotnet test HKX3.sln --filter 'TestCategory=Corpus'
```

The corpus tests scan the configured directory and its subdirectories for `.hkx` case-insensitively, skipping symlinks and other reparse points beneath the root. They read fixture HKX streams directly and keep round-trip outputs in memory. The HKX → XML → HKX test compares the sidecar generated from the original HKX bytes with the rebuilt sidecar. The XML → HKX → XML test uses the intermediate version 3 sidecar to preserve every UUID. Both XML round-trip tests compare the entire XML byte for byte, including inline UUIDs. Known legacy binary tagfiles are excluded from the corpus tests. A self-contained header test verifies their rejection and checks the diagnostic. Byte mismatch diagnostics report the first differing offset or a length mismatch. `ReportLargestBinaryReadDepth` prints the deepest chain of first visits during ordinary binary reads, including the fixture path, object class, and `__data__` offset.

`NativeSkeletonScalarEditsChangeOnlyTheAuthoredBytes` looks for filenames containing `skeleton` and edits joint friction and position motor tau through `SkeletonModel` when a ragdoll joint uses a position motor. For each binary save mode, it locates the fields in the original file, patches a copy with the expected little-endian floats, and compares the entire saved HKX with that copy. Use `--filter 'FullyQualifiedName~NativeSkeletonScalarEditsChangeOnlyTheAuthoredBytes'` to run these cases by themselves.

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

### Packfiles, XML, and UUIDs

- [HKX3 product requirements and publication rules](docs/hkx3-requirements.md)
- [XML encoding, UUID validation, and binary re-export](docs/hkx3-xml-encoding-design.md)

### Skeletons, physics, and Blender

- [Current SkeletonModel API and armature and ragdoll design](docs/hkx3-armature-ragdoll-design.md)
- [Skyrim SE skeleton mapper investigation and decisions](docs/hkx3-skeleton-mapper-investigation.md)
- [Skyrim SE in-game verification checklist](docs/hkx3-skyrim-se-in-game-verification.md)
- [SkeletonModel physics coverage and Havok units](docs/hkx3-skeleton-model-coverage.md)
- [Blender extension import and export design](docs/hkx3-blender-import-export-design.md)
- [HKX bone scale in Blender investigation](docs/hkx3-blender-bone-scale-investigation.md)

### Animation and spline compression

- [Animation clip workflows and proposed editor](docs/Feature%20-%20Animation%20Clips.md)
- [Skyrim SE spline codec workflows](docs/Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md)
- [C# spline compressor delivery record](docs/havok-spline-compression-csharp-plan.md)
- [Havok spline compression mathematics](docs/havok-spline-compression-mathematics.md)
- [Pinned Havok spline compression source analysis](docs/havok-spline-compression-source-analysis.md)

### PyNifly and NIF research

- [PyNifly and HKX3 file processing comparison](docs/pynifly-hkx-feature-comparison.md)
- [PyNifly Skyrim SE HKX implementation reference](docs/pynifly-skyrim-se-implementation-reference.md)
- [PyNifly Skyrim SE NIF implementation reference](docs/pynifly-skyrim-se-nif-implementation-reference.md)
- [NiflySharp dependency evaluation and qualification work](docs/niflysharp-pynifly-evaluation.md)

### Development and review records

- [Agent task guide](AGENTS.md)
- [General development guidelines](docs/development-guidelines.md)
- [HKX3 development guidelines](docs/hkx3-development-guidelines.md)
- [HKX3 code quality review](docs/hkx3-code-quality-review.md)
- [HKX3 refactor review](docs/hkx3-refactor-review.md)

## Changes since HKX2Library

This historical comparison covers the last HKX2Library commit (`5156f4f`) through the HKX3 snapshot `cfb3911` dated December 1, 2026. The .NET 10 `HKX3.sln` replaced the .NET 7 HKX2Library solution. Migration requires updating the project reference, namespace, read and write calls, and any tooling that consumes generated XML. Current public callers use the opaque `PackFile` and layout-selecting `Util` overloads. Migrate code that used `PackFile.Root`, `PackFile.SortedObjects`, `PackFile.Header`, raw Havok classes, or header-taking overloads to the documented public workflows. [Public C# API](#use-hkx3-from-c)

### Working round trips

HKX2Library compared decoded root objects and stopped its cross-format tests after reading the intermediate format. The current HKX3 suite completes each route below and checks both the decoded object graphs and the full output files.

| Route | What the test compares |
| --- | --- |
| HKX → HKX | Rewritten binary against the untouched input HKX. |
| HKX → XML → HKX | Rebuilt binary and sidecar against the untouched input HKX and its generated sidecar. |
| XML → XML | Re-exported XML against the initial HKX3 XML export of the fixture. |
| XML → HKX → XML | Recovered XML against the initial HKX3 XML export, with an ID sidecar carrying object names through the binary step. |

The run recorded at `cfb3911` passed 184 tests. It scanned the workspace Skyrim SE HKX fixtures under `data` recursively for `.hkx` files, with case-insensitive matching and reparse points skipped. The round trips excluded the six files with the legacy binary tagfile signature, which a separate rejection test covered. Both binary-output routes reproduced all 7,858 supported fixtures byte for byte, including 302 with unsorted global fixups. Ordinary conversion preserves supported source data and layout without a repair step. [Current corpus test procedure](#corpus-tests)

### XML migration

HKX2Library's XML reader could handle only a small part of the packfile content that HKX3 supports. Its XML writer was also incomplete. For example, the binary path handled `hkbProjectStringData.rootPath`, while the XML writer emitted only an ignored-field comment for it. HKX3 reads and writes complete packfiles for the supported Skyrim SE layouts.

## License

HKX3 is licensed under [GPLv3](LICENSE.HKX3.txt). The [original MIT terms](LICENSE.HKX2Library.txt) continue to apply to code inherited from HKX2Library.

## Credits

- katalash for the original HKX2 library used in DSMapStudio. [katalash](https://github.com/katalash) · [DSMapStudio](https://github.com/katalash/DSMapStudio)
- JKAnderson for BinaryReaderEx and BinaryWriterEx from SoulsFormats. [JKAnderson](https://github.com/JKAnderson) · [SoulsFormats](https://github.com/JKAnderson/SoulsFormats)
- krenyy for HKX2Library. [HKX2Library](https://gitlab.com/HKX2/HKX2Library)
- Dexesttp for the HKX research notes. [hkxpack research notes](https://github.com/Dexesttp/hkxpack/tree/main/doc/hkx%20findings)
- The SkyrimSE RE and SkyrimGuild communities for research on SKSE plugins, HKX, animation, and behavior.
