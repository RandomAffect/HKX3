# HKX3 XML encoding design

Use this reference to choose an XML entry point, import older files, and identify the checks that belong to the planned strict format. The product requirements define [object identity](hkx3-requirements.md#xml-object-ids-and-sidecars) and the [validation target](hkx3-requirements.md#xml-validation).

## XML input and output

| Format or operation | Accepted today | Output and migration |
| --- | --- | --- |
| Ordinary packfile XML | `Util.ReadXML` and `xml-to-hkx` accept `<hkx3packfile>` with Skyrim SE header metadata and the packfile fields below. The XML loader honors supported XML encodings and legacy scalar spellings. | `Util.WriteXML` and `hkx-to-xml` write packfile XML using US-ASCII encoding. The XML writer can emit non-ASCII values as numeric character references. [Reader](../HKX3/HKX/Internal/XMLDeserializer.cs) · [Writer](../HKX3/HKX/Internal/XMLSerializer.cs) |
| Structured spline XML | Within a packfile, spline `data` requires one `splineBlocks` child in `urn:hkx3:spline` with `version="1"` and `byteCount`, including a zero-byte payload. The codec validates record shape, order, and exact re-encoding. | The normal packfile writer emits structured records and requires exact replay. Re-export the original HKX to migrate legacy packed spline XML. [Structured spline syntax](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#structured-spline-xml) |
| Standalone sampled transform XML | `SparseTransformClipXml.Read` accepts the version 1 `sampledTransformClip` root in `urn:hkx3:spline`. It validates grid and timing metadata, unique in-range indices, and exact channel tuple widths. | `SparseTransformClipXml.Write` emits explicit samples in block, track, and frame order. Missing samples stay absent. Both methods leave the supplied stream open. [Sampled transform syntax](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#sampled-transform-xml) |
| Object ID normalization | `Util.NormalizeXMLObjectIds` reads a supported packfile XML document and additionally accepts unique legacy standalone names such as `#0050`. It rejects missing standalone names, explicit invalid inline IDs, and UUID collisions. | Preserves valid UUIDs, fills in anonymous inline IDs, and rewrites legacy standalone names, actual pointers, and `toplevelobject` to UUID URNs. The output uses UTF-8 and preserves field text and structured spline payloads. [Normalizer](../HKX3/HKX/Util.cs#L217) · [Migration example](#migrate-legacy-object-ids) |

Structured spline records and standalone samples share strict binary32 token rules. Use invariant decimal text, `Infinity`, `-Infinity`, or `NaN:` with eight hexadecimal digits encoding the NaN bits. Both reject decimal overflow to infinity and alternate nonfinite tokens. Ordinary packfile float fields also accept legacy forms such as `-1.#IND00`. [Binary32 text](Feature%20-%20Skyrim%20SE%20Spline%20Transform%20Codec.md#binary32-text) · [Numeric readers](../HKX3/HKX/Internal/XMLDeserializer.cs#L645)

### Ordinary packfile compatibility

- `<hkx3packfile>` requires `classversion`, `contentsversion`, `usertag`, `flags`, and `maxpredicate`. A missing attribute raises `FormatException`. The supported layout uses class version `8` and contents version `hk_2010.2.0-r1`. Havok's `<hkpackfile>` root is unsupported. Class signatures survive import. The binary writer rejects conflicting signatures for the same class. [Header checks](../HKX3/HKX/Internal/XMLDeserializer.cs#L83) · [Binary writer](../HKX3/HKX/Internal/PackFileSerializer.cs)
- The reader indexes standalone objects in `__data__`, with a fallback to the first `hksection`. `toplevelobject` selects a standalone definition. When omitted, the reader looks for an `hkRootLevelContainer` definition. Shared and cyclic pointers resolve to the same object. Unreferenced definitions retain their document order, and inline objects stay embedded in their owners. [Definition indexing and root selection](../HKX3/HKX/Internal/XMLDeserializer.cs#L213)
- The writer emits a `urn:uuid:` `name` on every `<hkobject>`. The reader requires one on each standalone definition and assigns UUIDs to anonymous inline objects from old exports. It reports UUID collisions, unresolved or incompatible pointers, and extra or misplaced `<hkobject>` elements. Only standalone definitions are pointer and root targets. [Object ID requirements](hkx3-requirements.md#xml-object-ids-and-sidecars) · [Metadata tests](../HKX3.Tests/XMLMetadataTests.cs)
- Scalar and array strings distinguish null and empty. Use an empty element with `null="true"` for null and an unmarked empty element for an empty string. A missing scalar field such as `rootPath` reads as null. A bare `U+2400` is a legacy null marker for scalar strings. The same character remains literal in string array entries and when marked `null="false"`. Binary strings require compatible ASCII bytes and forbid embedded NUL. [String compatibility tests](../HKX3.Tests/PackFileStreamTests.cs#L1180) · [Havok string byte rule](../HKX3/HKX/Internal/PackFileLayout.cs#L20)
- Integers use invariant decimal text and also accept `U+2212` as a minus sign in scalar and array fields. Ordinary `float` and `Half` support bit-preserving `NaN:` tokens with eight and four hex digits respectively. Unknown numeric enum and flag values retain their numeric form. Opaque buffers use hexadecimal bytes. Transforms, matrices, and QSTransforms use `wcomponents` for additional stored lanes where defined. Omit `SERIALIZE_IGNORED` fields or retain their matching marker if supplied. [Scalar codec](../HKX3/HKX/Internal/XMLDeserializer.cs#L598) · [Ignored field tests](../HKX3.Tests/PackFilePointerTests.cs#L322)
- The reader derives variable array lengths from the payload and ignores legacy `numelements`. The writer omits that attribute. A supplied fixed-length array uses the schema's `type="hkFixedArrayN"` and must contain exactly `N` slots. The writer emits every slot, including defaults. If an old XML field supplies only `numelements`, use the fixed type and width from the model or regenerate the XML from the binary. In the internal model, fixed arrays expose get-only `FixedArray<T>` wrappers with `Count` and an indexer. `hkpConstraintInstance` exposes its two entity slots through its own indexer. [Array tests](../HKX3.Tests/XMLVariableArrayTests.cs) · [Fixed storage tests](../HKX3.Tests/FixedArrayTests.cs)
- Ordinary field lookup takes the first matching `hkparam`, so a duplicate can leave a later edit unapplied. Unknown ordinary parameters can go unread. Scalar vectors and matrices flatten legacy grouping and can ignore an extra parseable component or fail with an index error for a short tuple. Array tuple readers already check their component grouping and widths separately. [Field lookup](../HKX3/HKX/Internal/XMLDeserializer.cs#L401) · [Scalar tuple reader](../HKX3/HKX/Internal/XMLDeserializer.cs#L698) · [Array tuple reader](../HKX3/HKX/Internal/XMLDeserializer.cs#L986)

## Encoding contract

### Planned strict validation

Use locale-independent US-ASCII for packfile XML, including structured spline records, standalone sampled XML, and XML processed by ID normalization. Output declares `encoding="us-ascii"` and omits a byte order mark. Require ASCII input bytes and XML 1.0 content limited to tab, line feed, carriage return, and `U+0020` through `U+007F`. Keep XML syntax rules and the existing invariant number codecs. Match the literal `m_` member prefix ordinally in field lookup, field writing, and ignored-field markers.

Validate the bytes and then the parsed document before materializing objects or resolving IDs. Inspect names, namespace URIs, attribute values, text, CDATA, comments, and processing instructions. An ASCII source string like `&#xE9;` decodes to `U+00E9` and fails the repertoire check. Apply the same checks where XML helpers accept an element directly. Report encoding and repertoire violations with `FormatException` and the source path and XML location where available.

Enforce the [product validation requirements](hkx3-requirements.md#xml-validation), including rejection of duplicate and unknown fields and exact declared component and element counts. Validate the complete output document before emitting bytes so a numeric reference cannot carry an out-of-repertoire value. Share the ASCII writer across the XML paths and preserve their whitespace, stream ownership, and staged publication contracts. [File output rules](hkx3-requirements.md#file-output-and-publication)

## Model string API

The proposed string API validates editable, serialized string values on mutation. Use the existing Havok string byte repertoire for scalar setters and list entries. Report invalid text with `ArgumentException` before replacing the previous value. Include the offending character's Unicode value and position and the member or index where available. Preserve null, empty strings, and valid whitespace as distinct values. [Havok string byte rule](../HKX3/HKX/Internal/PackFileLayout.cs#L20)

Introduce a public sealed `HavokStringList` derived from `Collection<string?>`, with empty and `IEnumerable<string?>` constructors. Give each new wrapper independent storage. Validate `InsertItem` and `SetItem` before changing the collection, including through collection interfaces, and preserve null entries and order. Model properties store non-null wrappers directly, so two callers holding the same wrapper observe the same validated edits. Construct another wrapper from the existing one for independent contents.

Update serialized string list properties and their callers to use the validated wrapper in place of plain lists and arrays. Route the binary and XML readers through validated construction and continue to write through the existing `IList<string?>` interfaces. Preserve member names, metadata, binary layout, and equality by element contents. [Current model property](../HKX3/HKX/Internal/Models/hkbProjectStringData.cs) · [Binary reader](../HKX3/HKX/Internal/PackFileDeserializer.cs) · [Value equality](../HKX3/HKX/Internal/HavokValueEquality.cs)

## Compatibility and verification

### Migrate legacy object IDs

Normalize old standalone names and references into a new XML file before import. Both streams belong to the caller. Close the output before reading the result. The example uses `FileMode.CreateNew` to protect an existing destination. [File output rules](hkx3-requirements.md#file-output-and-publication)

```csharp
using HKX3;
using System.IO;

using (var source = File.OpenRead("legacy.xml"))
using (var destination = File.Open("normalized.xml", FileMode.CreateNew, FileAccess.Write))
    Util.NormalizeXMLObjectIds(source, destination);

PackFile packfile = Util.ReadXML("normalized.xml");
```

### Prepare legacy values for strict import

Convert `U+2212` to `-` in integer fields and `U+2400` used as a scalar null marker to an empty element with `null="true"`. A literal `U+2400` string value requires an explicit content edit for the planned repertoire, including when expressed as a numeric reference. ID normalization preserves these field values. Keep captured layout metadata for unrepresentable binary string bytes when replaying an untouched HKX. That metadata carries the original bytes while the model exposes ASCII replacement characters. [Binary string preservation](../HKX3.Tests/BinaryValueRoundTripTests.cs#L83)

### Verification

- **Current regressions.** Verify legacy integer and string parsing, UUID normalization and inline IDs, fixed and variable array counts, and the separate spline payload rules with the existing self-contained tests. Compare syntax and preserved values against fixtures. [Packfile stream tests](../HKX3.Tests/PackFileStreamTests.cs) · [Inline ID tests](../HKX3.Tests/InlineObjectSerializationTests.cs) · [Structured spline tests](../HKX3.Tests/SplineStructuredXmlTests.cs) · [Sampled XML tests](../HKX3.Tests/SparseTransformClipXmlTests.cs)
- **Strict input and output acceptance.** In the migration, exercise literal Unicode, numeric references, invalid control characters, BOMs, valid escapes, duplicate or unknown fields, and short and long scalar tuples. Cover packfile XML, structured spline payloads, sampled XML, ID normalization, and XML element helpers. Verify diagnostics and rejection before output changes.
- **Model and fidelity acceptance.** Verify string construction and mutation through concrete and interface references, independent defaults, shared wrapper behavior, invalid edits, nulls, and empty strings. Update legacy fixtures and compare exact XML, HKX, and sidecars across cultures, including negative values, decimal points, infinities, tagged NaNs, and preserved binary string bytes. Run the self-contained suite and the affected corpus round trips when a fixture directory is authorized. [Test configuration](../README.md#run-the-tests)
