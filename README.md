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

Use the .NET 8 SDK from the solution directory. Build `HKX2Library.sln` to produce `hkx-to-xml`, `xml-to-hkx`, and `SanitizeHKX` in the respective project output directories. Run each project with one input path.

```sh
dotnet run --project HkxToXml -- "path/to/skeleton.hkx"
dotnet run --project XmlToHkx -- "path/to/skeleton.xml"
dotnet run --project SanitizeHKX -- "path/to/skeleton.hkx"
```

Each converter writes the output beside the input with the same base name and the new extension. A successful conversion replaces any existing destination and prints the output path. XML imports use the Skyrim SE binary layout. Pass `--` before a filename beginning with `-`.

`SanitizeHKX` validates and atomically replaces the input file. It sets the four stored `hkTransform` W components to `(0, 0, 0, 1)` and sorts each section's global pointer fixups by source offset to match the HKX writer. The fixup records keep their original pointer locations and targets. The command prints the path it replaced. Changes to stored transform values can affect ID matching against a sidecar from the original file.

Exit status `0` indicates success or help (`-h` or `--help`), `1` indicates a processing or file error, and `2` indicates invalid arguments. Diagnostics go to standard error.

### Library usage

`git submodule add https://github.com/ret2end/HKX2Library <your-repo-dir>/some/path/HKX2Library`

Then reference it in your solution and project.

```C#
using HKX2;
using System.IO;

PackFile pack = Util.UpdateHkxIdSidecar("skeleton.hkx");
using var xml = File.Create("skeleton.xml");
Util.WriteXml(pack, xml);
```

`Util.UpdateHkxIdSidecar` creates or updates `skeleton.hkx.ids.json` and returns the `PackFile` with the reconciled IDs. Pass an explicit second path for a different sidecar location. `Util.ReadHKX(path)` opens the conventional sidecar when present. Use `Util.ReadHKX(hkxStream, sidecarStream)` for a sidecar at a custom location.

To migrate existing XML, call `Util.NormalizeXmlObjectIds(input, output)` with separate streams. It updates named definitions and their linked references while preserving document order and unrelated fields. `Util.ReadXmlPackFile` accepts integer IDs with or without `#` and assigns their replacement URIs after linking references.

`Util.WriteHKX(pack, hkxOutput)` writes standalone definitions in `PackFile.SortedObjects` order. The binary header points to the emitted root, which can follow another definition. To preserve IDs while writing a new HKX revision, use a `PackFile` from `Util.ReadXmlPackFile` or a sidecar-aware load and call `Util.WriteHKX(pack, hkxOutput, sidecarOutput)` with separate output streams. The sidecar records the emitted offsets and retains the identities of distinct objects with identical data.

The sidecar records every standalone binary definition, including disconnected ones. It gives priority to a matching section offset and SHA-256 fingerprint, then restores IDs by fingerprint where exactly one unmatched definition remains in each revision. Each fingerprint covers the object's class, signature, stored bytes, inline arrays and strings. Class pointers contribute their presence and kind. An identical replacement at the old offset keeps the old ID under this policy. If the remaining matches are ambiguous, the updater reports the conflict and leaves the previous sidecar intact.

### Technical details

- `./HKX2/Autogen/` contains Havok classes generated from Skyrim class data dumped by an SKSE plugin. Future exports should use a revised exporter that emits [hkxBinaryMember.cs](HKX2/Autogen/hkxBinaryMember.cs) and the binary member annotations.
- `./HKX2/Manual/` contains separately maintained Havok classes.
- `hkxBinaryMember` records whether an object-valued field or array element is a pointer, an inline value, or ignored by the binary writer. `PackFile.SortedObjects` reads these roles to determine which objects have standalone binary definitions.
- HKX2 XML emits named standalone definitions in `PackFile.SortedObjects` order. Definitions, pointer fields, and `toplevelobject` use the same persistent URIs. Inline objects remain embedded in their owning definitions.
- For fields HKX2 treats as serialization-ignored, it emits a `SERIALIZE_IGNORED` comment and requires the matching comment if an XML value is supplied.
- HKX2 XML uses `null="true"` on an empty `<hkparam>` or `<hkcstring>` to represent a null string pointer. Empty text without the attribute represents an empty string. Legacy scalar fields use `␀` for null, and `null="false"` preserves `␀` as literal text. Unmarked `␀` in a legacy array entry remains text. HKX2 preserves `hkbProjectStringData.rootPath` and reads a legacy omission as null.
- HKX2 XML uses invariant round-trip formatting for `float` and `Half`. NaN values use `NaN:<hex>` with eight hexadecimal digits for `float` or four for `Half`, preserving the exact bits.
- Opaque binary buffers use two-digit hexadecimal bytes in XML, with up to 32 bytes per line. Matrix3 and QSTransform parameters use an optional `wcomponents` attribute for binary lanes outside their standard XML tuples.
- Havok's `hkTransform` represents a rigid rotation and translation. Its stored fourth components may contain arbitrary values, and Havok's rigid-transform math assumes `M14 = M24 = M34 = 0` and `M44 = 1`. Set those defaults on the matrix before using the stored transform directly as an affine 4×4 matrix. HKX and XML reads and writes preserve the model's stored values. Transform XML uses an optional `wcomponents` attribute for the four values outside its XYZ tuples, with the Havok defaults when the attribute is absent. [Havok SDK documentation](https://github.com/nitaigao/engine-showcase/blob/master/etc/vendor/havok/Source/Common/Base/Math/Matrix/hkTransform.h#L13-L18)
- `Util.ReadXmlPackFile` restores XML version fields on a copy of the supplied binary header and retains the document order of reachable named definitions. XML IDs resolve references.
- ~Differences in class structure between games and platforms is dependent on Havok version used and platform's header information (pointer size, endian, padding option).~ no

### Round-trip tests

Use a sanitized HKX as the baseline when checking a byte-for-byte round trip. Sanitize a copy before converting it, then compare the regenerated HKX with that sanitized copy. Sanitization accounts for the transform defaults and global fixup ordering described above. Any remaining differences still fail the byte comparison.

`CompareTests` requires `diff` and `cmp` on `PATH`. It sanitizes each fixture into a temporary HKX before conversion. It uses `cmp` to compare regenerated HKX files with those sanitized inputs and `diff` to compare the initial and final XML files. The tests also check decoded hierarchies and report all failed fixtures for each path before failing.

### TODO

- Unit test
- export animation?

### Credits

- [katalash](https://github.com/katalash) - The original HKX2 library included in [DSMapStudio](https://github.com/katalash/DSMapStudio)
- [JKAnderson](https://github.com/JKAnderson) - BinaryReaderEx and BinaryWriterEx included in [SoulsFormats](https://github.com/JKAnderson/SoulsFormats)
- [krenyy](https://gitlab.com/HKX2/HKX2Library) - HKX2 library by krenyy
- [Dexesttp](https://github.com/Dexesttp/hkxpack/tree/main/doc/hkx%20findings) with hkx research documentary
- SkyrimSE RE and SkyrimGuild community with valuable skse plugin, hkx, animation, behavior information
