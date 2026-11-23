# HKX2Library

A standalone customized version of Katalash's HKX2 library for Havok packfile deserialization and serialization used in DSMapStudio.

This fork modified classes for Skyrim SE hkx file.

### Differences

- **Serialize** and **Deserialize** .hkx file. (include **behaviors**, **skeleton** and **aniamtions**)
- Convert between Skyrim SE **HKX** and Havok packfile **XML**.
- ~Supports Breath of the Wild packfiles used on Wii U and Switch (might support other games that use the same classes).~ (Skyrim SE only)
- ~Supports conversion of packfiles between those two platforms.~ (SE only)

### Known issues

- ~Ragdoll files (.hkrg) differ from vanilla files because of different fixup ordering. This issue shouldn't affect functionality.~
- can't deserialize some old FNIS generated hkx files due to malformed(?) `__classname__` or virtualFixup section or wrong assigned member (`hkbBlendingTransitionEffec` assign to `hkbStateMachineTransitionInfoArray`)

### Command-line usage

Use the .NET 8 SDK from the solution directory. Build `HKX2Library.sln` to produce `hkx-to-xml`, `xml-to-hkx`, `check-hkx`, and `sanitize-hkx` in the respective project output directories. Run each project with one input path.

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

By default, NaNs, infinities, and unrepresentable string bytes stop sanitization and leave the file untouched. Pass `-a` or `--auto-correct` to replace NaNs with zero, infinities with the largest finite value of the same sign and storage type, and unrepresentable payload string bytes with `?`. The canonical W components take precedence for transform W lanes. If a problem such as an unsupported layout, an unidentified class, or an invalid rotation remains after these repairs, the command reports the problem and preserves the original file.

For the converters and `sanitize-hkx`, exit status `0` indicates success or help (`-h` or `--help`), `1` indicates a processing or file error, and `2` indicates invalid arguments. Errors go to standard error.

`check-hkx` checks Skyrim SE binary packfiles. It reports counts on standard output for NaNs, infinities, transform problems, unrepresentable string bytes, and structural problems. `-d` or `--diagnostic` adds the findings with byte offsets and object information where available. A fatal layout error marks the check incomplete. The checker covers headers, sections, fixups, and fields decoded by HKX2 and treats compressed or opaque buffers as bytes.

The float checks interpret `hkHalf` as the high 16 bits of a single-precision float. The transform checks report non-default stored W components and test the rotation for orthonormality with an absolute tolerance of `0.001`. [Havok SDK numeric types](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Types/hkBaseTypes.h#L384-L419) · [Havok SDK transform documentation](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Math/Matrix/hkTransform.h#L12-L17)

`check-hkx` exits `0` for a clean check or help, `1` for findings, `2` for invalid arguments, and `3` for file access errors. Argument and file access errors go to standard error. The input is opened read-only.

### Library usage

`git submodule add https://github.com/ret2end/HKX2Library <your-repo-dir>/some/path/HKX2Library`

Then reference it in your solution and project.

`Util.ReadHKX` and `Util.ReadXML` return a `PackFile`. Pass it to `Util.WriteHKX` or `Util.WriteXML`, or access its root object through `PackFile.Root`.

```C#
using HKX2;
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

- `./HKX2/Autogen/` contains Havok classes generated from Skyrim class data dumped by an SKSE plugin. The exporter source is absent from this repository. Future exports need an exporter that emits [hkxBinaryMember.cs](HKX2/Autogen/hkxBinaryMember.cs) and the binary member annotations and follows the checked-in naming and visibility conventions.
- With Python 3.9 or later, run `python3 tools/regenerate-model-equality.py` from this directory to regenerate equality and hashing after changing or refreshing the exported writers. Run it with `--check` to verify that the checked-in exports match. [Regeneration script](tools/regenerate-model-equality.py)
- The checked-in exports spell the acronyms `XML` and `HKX` in mixed-case identifiers and declare ignored array placeholders private. Fields preserved by the binary codecs retain their existing visibility.
- `./HKX2/Manual/` contains separately maintained Havok classes. [hkbProjectStringData](HKX2/Manual/hkbProjectStringData.cs) owns its nullable `rootPath` XML field. The build uses this maintained definition when an export also contains the class.
- `hkxBinaryMember` records whether an object-valued field or array element is a pointer, an inline value, or ignored by the binary writer. `PackFile.SortedObjects` reads these roles to determine which objects have standalone binary definitions.
- Model equality and `GetHashCode` use the stored values, concrete types, signatures, and collection order. Pointer targets preserve sharing and cycles. Inline occurrences compare by value. Null and empty strings compare differently. Floating-point comparison uses .NET value semantics, which treat signed zeros alike and NaNs with different payload bits alike. Havok `hkHalf` values are decoded as the upper 16 bits of a single-precision float before comparison. Keep model graphs unchanged while using them as keys, and use the resulting hash codes only within the current process.
- HKX2 XML emits named standalone definitions in `PackFile.SortedObjects` order. Definitions, pointer fields, and `toplevelobject` use the same persistent URIs. Inline objects remain embedded in their owning definitions.
- For fields HKX2 treats as serialization-ignored, it emits a `SERIALIZE_IGNORED` comment and requires the matching comment if an XML value is supplied.
- HKX2 XML uses `null="true"` on an empty `<hkparam>` or `<hkcstring>` to represent a null string pointer. Empty text without the attribute represents an empty string and retains a local fixup when written to HKX. Legacy scalar fields use `␀` for null, and `null="false"` preserves `␀` as literal XML text. Unmarked `␀` in a legacy array entry remains text. Binary NUL-terminated strings accept ASCII text without embedded NUL characters. HKX2 preserves `hkbProjectStringData.rootPath` and reads a legacy omission as null.
- HKX2 XML uses invariant round-trip formatting for `float` and `Half`. NaN values use `NaN:<hex>` with eight hexadecimal digits for `float` or four for `Half`, preserving the exact bits.
- Opaque binary buffers use two-digit hexadecimal bytes in XML, with up to 32 bytes per line. Matrix3 and QSTransform parameters use an optional `wcomponents` attribute for binary lanes outside their standard XML tuples.
- Havok's `hkTransform` represents a rigid rotation and translation. Its stored fourth components may contain arbitrary values, and Havok's rigid-transform math assumes `M14 = M24 = M34 = 0` and `M44 = 1`. Set those defaults on the matrix before using the stored transform directly as an affine 4×4 matrix. HKX and XML reads and writes preserve the model's stored values. Transform XML uses an optional `wcomponents` attribute for the four values outside its XYZ tuples, with the Havok defaults when the attribute is absent. [Havok SDK documentation](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Math/Matrix/hkTransform.h#L13-L18)
- `Util.ReadXML` restores `classversion`, `contentsversion`, `usertag`, `flags`, and `maxpredicate` on a copy of the supplied binary header and uses the supplied values for any missing attributes. The supplied header selects the binary layout. Reachable named definitions retain document order, and XML IDs resolve references.
- ~Differences in class structure between games and platforms is dependent on Havok version used and platform's header information (pointer size, endian, padding option).~ no

### Round-trip tests

Use a sanitized HKX as the baseline when checking a byte-for-byte round trip. Sanitize a copy before converting it, then compare the regenerated HKX with that sanitized copy. Sanitization accounts for the transform defaults and global fixup ordering described above. Any remaining differences still fail the byte comparison.

`CompareTests` sanitizes each fixture into a temporary HKX before conversion. It compares regenerated HKX files with those sanitized inputs and initial XML files with final XML files byte for byte in the test process. The tests also check decoded hierarchies and report all failed fixtures for each path before failing.

### TODO

- Unit test
- export animation?

### Credits

- [katalash](https://github.com/katalash) - The original HKX2 library included in [DSMapStudio](https://github.com/katalash/DSMapStudio)
- [JKAnderson](https://github.com/JKAnderson) - BinaryReaderEx and BinaryWriterEx included in [SoulsFormats](https://github.com/JKAnderson/SoulsFormats)
- [krenyy](https://gitlab.com/HKX2/HKX2Library) - HKX2 library by krenyy
- [Dexesttp](https://github.com/Dexesttp/hkxpack/tree/main/doc/hkx%20findings) with hkx research documentary
- SkyrimSE RE and SkyrimGuild community with valuable skse plugin, hkx, animation, behavior information
