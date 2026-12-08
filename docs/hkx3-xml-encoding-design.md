# HKX3 XML encoding design

## Encoding contract

Use locale-independent US-ASCII for HKX3 packfile XML, including structured spline records, standalone sampled transform XML, and XML processed by object ID normalization. Output declares `encoding="us-ascii"` and uses no byte order mark. On input, require ASCII bytes and XML 1.0 content within the ASCII repertoire. The accepted character values are tab, line feed, carriage return, and `U+0020` through `U+007F`. XML syntax rules still apply. [Packfile XML writer](../HKX3/HKX/Internal/XMLSerializer.cs#L28) · [Sampled clip XML](../HKX3/HKX/SparseTransformClipXml.cs) · [Object ID normalization](../HKX3/HKX/Util.cs#L198)

Keep the existing invariant numeric codecs for US-style number text such as `12.5`, ASCII `Infinity` and `-Infinity`, and bit-preserving `NaN:<hex>` tokens. Use ordinal matching for the literal `m_` member prefix in field lookup, field writing, and ignored-field markers. These tokens and identifiers have the same meaning under every operating-system locale. [Number formatting](../HKX3/HKX/Internal/XMLSerializer.cs#L280) · [Field lookup](../HKX3/HKX/Internal/XMLDeserializer.cs#L368) · [Field and marker writing](../HKX3/HKX/Internal/XMLSerializer.cs#L163)

## Model string API

Validate editable, serialized string members when the API changes them. Use the existing representable Havok string byte rule as the source for the shared character repertoire. Scalar setters validate the new value before replacing the backing value. Report invalid text with `ArgumentException`, including the member or collection index when available and the offending character's Unicode value and position in the string. Preserve `null`, empty strings, and valid whitespace as distinct values. Callers can explicitly correct a rejected value and retry. [Havok string byte rule](../HKX3/HKX/Internal/PackFileLayout.cs#L20) · [Model string members](../HKX3/HKX/Internal/Models/hkbProjectStringData.cs#L18)

Introduce a public sealed `HavokStringList` derived from `Collection<string?>`. Give each instance its own backing storage. Provide an empty constructor and a constructor that imports `IEnumerable<string?>` through checked insertion. Override `InsertItem` and `SetItem` to validate before mutation, including calls to `Add`, `Insert`, and index assignment through the collection interfaces. Reject invalid values before they change the count, order, or contents. Allow null elements and preserve their positions. [Current string list properties](../HKX3/HKX/Internal/Models/hkbProjectStringData.cs#L21)

Declare each model string list property as `HavokStringList`. The getter exposes the stored wrapper, and the setter accepts and stores a non-null wrapper directly. Two callers holding the same wrapper observe the same validated edits. A caller who needs independent contents constructs a new wrapper from the existing one. Initialize empty properties with their own wrappers so edits to one model cannot affect an unrelated default instance.

Changing the property type is a public API break. Recompile consumers and construct a `HavokStringList` where callers currently assign an array or a plain list. Route the binary and XML readers through validated construction and use the existing writer interfaces that accept `IList<string?>`. Preserve model member names, Havok field layout, value-member metadata, and equality by element contents. [Binary string list reader](../HKX3/HKX/Internal/PackFileDeserializer.cs#L847) · [XML string list reader](../HKX3/HKX/Internal/XMLDeserializer.cs#L889) · [Value equality](../HKX3/HKX/Internal/HavokValueEquality.cs#L112)

```csharp
var project = new hkbProjectStringData
{
    m_eventNames = new HavokStringList { "footstep", null, "" }
};
project.m_eventNames.Add("land");
```

## XML input and output

Share stream handling across the XML entry points. Reject non-ASCII input bytes, including a BOM, with strict ASCII decoding. Then validate the parsed document before materializing objects or resolving IDs. Cover names, namespace URIs, attribute values, text, CDATA, comments, and processing instructions. The ASCII source text `&#xE9;` resolves to `U+00E9` and must be rejected. Apply content checks to names, values, and nodes passed directly to public `XElement` helpers as well. Report encoding and repertoire violations with `FormatException` and include the source path and XML location where available. [Packfile load path](../HKX3/HKX/Internal/XMLDeserializer.cs#L191) · [Sampled clip read path](../HKX3/HKX/SparseTransformClipXml.cs#L51)

Validate the complete output document before writing any bytes. An ASCII `XmlWriter` can emit a non-ASCII character as a numeric reference, so validation must inspect character values before serialization. Use the shared ASCII writer for all three XML paths. Preserve each path's whitespace and stream ownership contracts, and use the existing staged publication for path output. [Packfile serialization](../HKX3/HKX/Internal/XMLSerializer.cs#L28) · [Library XML operations](../HKX3/HKX/Util.cs#L184)

## Compatibility and verification

Migrate the legacy Unicode minus `U+2212` to `-` in integer fields. Convert `U+2400` used as a legacy scalar null marker to an empty element marked `null="true"`. A literal `U+2400` in a string requires an explicit content edit. Strict input rejects both code points in literal text and numeric references. Preserve original unrepresentable binary string bytes through the existing layout capture and restoration path, which presents an ASCII replacement to the model and records the source byte as hexadecimal metadata. Verify that ID sidecars still match untouched HKX round trips. [Legacy XML forms](../README.md#xml-reader-and-writer) · [Binary string preservation](../HKX3.Tests/BinaryValueRoundTripTests.cs#L83) · [Sidecar contract](hkx3-requirements.md#xml-object-ids-and-sidecars)

1. Implement the shared character predicate, validated scalar setters, and `HavokStringList`. Verify constructor input and mutations through concrete and interface references, shared wrapper behavior, independent defaults, failed edits, and null and empty entries.
2. Apply the ASCII document handling and ordinal name checks. Test literal non-ASCII, numeric references, invalid ASCII control characters, BOMs, valid ASCII escapes, and rejection before output changes. Exercise packfile XML, ID normalization, sampled clip XML, and public element helpers.
3. Update caller examples and legacy fixtures. Compare exact XML and HKX output across cultures using negative values, decimal points, infinities, tagged NaNs, and preserved binary string bytes. Run the self-contained MSTest suite in-process and the affected corpus round trips when an authorized fixture directory is available. [Test configuration](../README.md#run-the-tests)
