# HKX3

A standalone customized version of Katalash's HKX2 library for Havok packfile deserialization and serialization used in DSMapStudio.

This fork modified classes for Skyrim SE hkx file.

### Differences

- **Serialize** and **Deserialize** .hkx file. (include **behaviors**, **skeleton** and **animations**)
- Convert between Skyrim SE **HKX** and Havok packfile **XML**.
- ~Supports Breath of the Wild packfiles used on Wii U and Switch (might support other games that use the same classes).~ (Skyrim SE only)
- ~Supports conversion of packfiles between those two platforms.~ (SE only)

See the [PyNifly HKX feature comparison](docs/pynifly-hkx-feature-comparison.md) for the file formats and processing features relevant to extending HKX3.

The [PyNifly Skyrim SE implementation reference](docs/pynifly-skyrim-se-implementation-reference.md) maps the SE file-processing features to their source functions.

The [NiflySharp evaluation](docs/niflysharp-pynifly-evaluation.md) assesses NIF library coverage. The [Skyrim SE NIF implementation reference](docs/pynifly-skyrim-se-nif-implementation-reference.md) maps PyNifly’s file-processing functions, including embedded animation.

### Known issues

- ~Ragdoll files (.hkrg) differ from vanilla files because of different fixup ordering. This issue shouldn't affect functionality.~
- can't deserialize some old FNIS generated hkx files due to malformed(?) `__classnames__` or virtualFixup section or wrong assigned member (`hkbBlendingTransitionEffect` assign to `hkbStateMachineTransitionInfoArray`)

### Command-line usage

Use .NET SDK 10.0.113 or a newer .NET 10 SDK from the solution directory. Build `HKX3.sln` to produce `hkx-to-xml`, `xml-to-hkx`, `check-hkx`, and `sanitize-hkx` in the respective project output directories. Run each project with one input path.

```sh
dotnet run --project hkx-to-xml -- "path/to/skeleton.hkx"
dotnet run --project xml-to-hkx -- "path/to/skeleton.xml"
dotnet run --project check-hkx -- "path/to/skeleton.hkx"
dotnet run --project check-hkx -- --diagnostic "path/to/skeleton.hkx"
dotnet run --project sanitize-hkx -- "path/to/skeleton.hkx"
dotnet run --project sanitize-hkx -- --auto-correct "path/to/skeleton.hkx"
```

Each converter writes the output beside the input with the same base name and the new extension. A successful conversion replaces any existing destination and prints the output path. XML imports use the Skyrim SE binary layout. Pass `--` before a filename beginning with `-`.

Pass `-s` or `--sidecar` before the input path to retain object IDs across conversions. With this option, `xml-to-hkx` writes the HKX and its adjacent `.hkx.ids.json` file. `hkx-to-xml` requires and reads that sidecar beside its HKX input. Keep both files together if you move them.

The two outputs are replaced separately. Wait for `xml-to-hkx --sidecar` to finish before reading the pair. If an interrupted conversion leaves a `.hkx.ids.json.lock` file, check that the writer has stopped, remove the lock, and rerun the conversion to refresh both outputs.

`sanitize-hkx` sets stored `hkTransform` W components to `(0, 0, 0, 1)`, sorts global pointer fixups by source offset, normalizes nonzero `hkBool` values to `1`, and can recover the header's root class reference from an intact root virtual fixup. It checks the repaired bytes before atomically replacing the input and printing the path. Changes to stored values can affect ID matching against an existing sidecar.

Sanitization supplies the canonical values for all four `hkTransform` W components, including W components containing NaN or infinity. Elsewhere, NaNs, infinities, and unrepresentable string bytes require `-a` or `--auto-correct`. This option replaces NaNs with zero, infinities with the largest finite value of the same sign and storage type, and unrepresentable payload string bytes with `?`. If an unsupported layout, an unidentified class, an invalid rotation, or another problem remains, the command reports it and preserves the original file.

For the converters and `sanitize-hkx`, exit status `0` indicates success or help (`-h` or `--help`), `1` indicates a processing or file error, and `2` indicates invalid arguments. Errors go to standard error.

`check-hkx` checks Skyrim SE binary packfiles. It reports counts on standard output for NaNs, infinities, transform problems, unrepresentable string bytes, and structural problems including unsorted global fixups. `-d` or `--diagnostic` adds the findings with byte offsets and object information where available. A fatal layout error marks the check incomplete. The checker covers headers, sections, fixups, and fields decoded by HKX3 and treats compressed or opaque buffers as bytes.

The float checks interpret `hkHalf` as the high 16 bits of a single-precision float. The transform checks report non-default stored W components and test the rotation for orthonormality with an absolute tolerance of `0.001`. [Havok SDK numeric types](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Types/hkBaseTypes.h#L384-L419) · [Havok SDK transform documentation](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Math/Matrix/hkTransform.h#L12-L17)

`check-hkx` exits `0` for a clean check or help, `1` for findings, `2` for invalid arguments, and `3` for file access errors. Argument and file access errors go to standard error. The input is opened read-only.

### Library usage

`git submodule add https://github.com/ret2end/HKX2Library <your-repo-dir>/some/path/HKX3`

Then reference it in your solution and project.

`Util.ReadHKX` and `Util.ReadXML` return a `PackFile`. Pass it to `Util.WriteHKX` or `Util.WriteXML`, or access its root object through `PackFile.Root`.

```C#
using HKX3;
using System.IO;

PackFile pack = Util.UpdateHKXIdSidecar("skeleton.hkx");
using var xml = File.Create("skeleton.xml");
Util.WriteXML(pack, xml);
```

`Util.UpdateHKXIdSidecar` creates or updates `skeleton.hkx.ids.json` and returns the `PackFile` with the reconciled IDs. Pass an explicit second path for a different sidecar location. `Util.ReadHKX(path)` opens the conventional sidecar when present. Use `Util.ReadHKX(hkxStream, sidecarStream)` for a sidecar at a custom location.

To migrate existing XML, call `Util.NormalizeXMLObjectIds(input, output)` with separate streams. It updates named definitions and their linked references while preserving document order and unrelated fields. `Util.ReadXML` accepts integer IDs with or without `#` and assigns their replacement URIs after linking references.

`Util.WriteHKX(pack, hkxOutput)` writes standalone definitions in `PackFile.SortedObjects` order. The binary header points to the emitted root, which can follow another definition. Standalone definitions of a class must agree on its signature. The writer rejects conflicting signatures before writing the packfile. To preserve IDs while writing a new HKX revision, use a `PackFile` from `Util.ReadXML` or a sidecar-aware load and call `Util.WriteHKX(pack, hkxOutput, sidecarOutput)` with separate output streams. The sidecar records the emitted offsets and retains the identities of distinct objects with identical data.

The sidecar records every standalone binary definition, including disconnected ones. It gives priority to a matching section offset and SHA-256 fingerprint, then restores IDs by fingerprint where exactly one unmatched definition remains in each revision. Each fingerprint covers the object's class, signature, stored bytes, inline arrays and strings. Class pointers contribute their presence and kind. An identical replacement at the old offset keeps the old ID under this policy. If the remaining matches are ambiguous, the updater reports the conflict and leaves the previous sidecar intact.

### Technical details

- `./HKX3/HKX/` contains the Havok model classes for Skyrim SE.
- [`hkxBinaryMember`](HKX3/HKX/hkxBinaryMember.cs) records whether an object-valued field or array element is a pointer, an inline value, or ignored by the binary writer. `PackFile.SortedObjects` reads these roles to determine which objects have standalone binary definitions. Object pointers can be null, including in arrays. Inline arrays require an object in each slot, and the writers report the field and index for null entries.
- Model equality and `GetHashCode` use the stored values, concrete types, signatures, and collection order. Pointer targets preserve sharing and cycles. Inline occurrences compare by value. Null and empty strings compare differently. Floating-point comparison uses .NET value semantics, which treat signed zeros alike and NaNs with different payload bits alike. Havok `hkHalf` values are decoded as the upper 16 bits of a single-precision float before comparison. Keep model graphs unchanged while using them as keys, and use the resulting hash codes only within the current process.
- HKX3 XML emits named standalone definitions in `PackFile.SortedObjects` order, including definitions that were already disconnected in the input. Definitions, pointer fields, and `toplevelobject` use the same persistent URIs. Inline objects remain embedded in their owning definitions.
- When an imported `__data__` fixup table uses a different order from a new packfile, the optional `hkx3:layout` XML element records the table's ordered source offsets. The writer reproduces that order when the source slots still match and resolves all destinations from the current object model. Fixup tables in class-name and type sections are unsupported in round trips.
- For supported payload fields, layout metadata also retains noncanonical `hkBool` bytes, malformed string bytes, nonzero padding, and a redundant root class reference that disagrees with the root virtual fixup. Noncanonical booleans appear as `true` in the model and malformed string bytes appear as `?`. Binary output restores the original bytes when the layout and field values permit it. For an intentional XML edit that changes those byte locations, remove the opaque byte entries, any preserved root-class attributes, and `dataLayoutSha256` before conversion. Otherwise, the writer reports the changed layout as an error.
- For fields HKX3 treats as serialization-ignored, it emits a `SERIALIZE_IGNORED` comment and requires the matching comment if an XML value is supplied.
- HKX3 XML uses `null="true"` on an empty `<hkparam>` or `<hkcstring>` to represent a null string pointer. Empty text without the attribute represents an empty string and retains a local fixup when written to HKX. Legacy scalar fields use `␀` for null, and `null="false"` preserves `␀` as literal XML text. Unmarked `␀` in a legacy array entry remains text. Binary NUL-terminated strings accept ASCII text without embedded NUL characters. HKX3 preserves [`hkbProjectStringData.rootPath`](HKX3/HKX/hkbProjectStringData.cs) and reads a legacy omission as null.
- HKX3 XML uses invariant round-trip formatting for `float` and `Half`. NaN values use `NaN:<hex>` with eight hexadecimal digits for `float` or four for `Half`, preserving the exact bits.
- Opaque binary buffers use two-digit hexadecimal bytes in XML, with up to 32 bytes per line. Matrix3 and QSTransform parameters use an optional `wcomponents` attribute for binary lanes outside their standard XML tuples.
- Havok's `hkTransform` represents a rigid rotation and translation. Its stored fourth components may contain arbitrary values, and Havok's rigid-transform math assumes `M14 = M24 = M34 = 0` and `M44 = 1`. Set those defaults on the matrix before using the stored transform directly as an affine 4×4 matrix. HKX and XML reads and writes preserve the model's stored values. Transform XML uses an optional `wcomponents` attribute for the four values outside its XYZ tuples, with the Havok defaults when the attribute is absent. [Havok SDK documentation](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Math/Matrix/hkTransform.h#L13-L18)
- `Util.ReadXML` restores `classversion`, `contentsversion`, `usertag`, `flags`, and `maxpredicate` on a copy of the supplied binary header and uses the supplied values for any missing attributes. The supplied header selects the binary layout. Named definitions retain document order, and XML IDs resolve references.
- ~Differences in class structure between games and platforms is dependent on Havok version used and platform's header information (pointer size, endian, padding option).~ no

### Round-trip tests

`CompareTests` reads untouched fixtures. It checks decoded hierarchies and compares regenerated HKX with the original input and regenerated XML with the initial export. A separate test verifies that the packfile reader rejects fixtures with the legacy binary tagfile signature. Tests for explicit repair exercise sanitization on their own inputs.

#### Test runner dependencies

Run `dotnet test HKX3.sln` with the .NET 10 SDK and its default VSTest runner. The test-runner dependency versions below were verified with SDK 10.0.113 targeting `net10.0`. NuGet package manifests declare MIT for each listed version. The standard MIT terms are GPLv3-compatible. [VSTest runner selection](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test#choose-a-test-runner) · [MIT license compatibility](https://www.gnu.org/licenses/license-list.html#Expat)

- `Microsoft.NET.Test.Sdk`, `Microsoft.TestPlatform.TestHost`, `Microsoft.TestPlatform.ObjectModel`, and `Microsoft.CodeCoverage` 18.12.0 supply test build targets, the execution host, test platform contracts, and coverage integration. [VSTest source](https://github.com/microsoft/vstest/tree/v18.12.0) · [CodeCoverage package](https://www.nuget.org/packages/Microsoft.CodeCoverage/18.12.0)
- `MSTest.TestAdapter`, `MSTest.TestFramework`, and `MSTest.Analyzers` 4.5.3 supply test discovery, attributes, assertions, and compile-time checks. [TestFX source and license](https://github.com/microsoft/testfx/tree/v4.5.3)
- `Microsoft.Testing.Platform`, `Microsoft.Testing.Platform.MSBuild`, `Microsoft.Testing.Extensions.Telemetry`, and `Microsoft.Testing.Extensions.TrxReport.Abstractions` 2.5.3 supply the adapter's platform support, build integration, telemetry, and report contracts. The extensions resolve `Microsoft.ApplicationInsights` 2.23.0 for telemetry. [Platform package](https://www.nuget.org/packages/Microsoft.Testing.Platform/2.5.3) · [Telemetry dependencies](https://www.nuget.org/packages/Microsoft.Testing.Extensions.Telemetry/2.5.3#dependencies-body-tab) · [Application Insights package](https://www.nuget.org/packages/Microsoft.ApplicationInsights/2.23.0)

### TODO

- Unit test
- export animation?

### Credits

- [katalash](https://github.com/katalash) - The original HKX2 library included in [DSMapStudio](https://github.com/katalash/DSMapStudio)
- [JKAnderson](https://github.com/JKAnderson) - BinaryReaderEx and BinaryWriterEx included in [SoulsFormats](https://github.com/JKAnderson/SoulsFormats)
- [krenyy](https://gitlab.com/HKX2/HKX2Library) - HKX2 library by krenyy
- [Dexesttp](https://github.com/Dexesttp/hkxpack/tree/main/doc/hkx%20findings) with hkx research documentary
- SkyrimSE RE and SkyrimGuild community with valuable skse plugin, hkx, animation, behavior information
