using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace HKX3;

/// \brief Reads and writes HKX3's optional binary layout metadata in a Havok XML document.
internal static class PackFileLayoutXml
{
    private static readonly XNamespace s_namespace = "urn:hkx3:layout";
    private static readonly XName s_layoutName = s_namespace + "layout";
    private static readonly XName s_byteName = s_namespace + "byte";
    private static readonly XName s_paddingName = s_namespace + "padding";
    private static readonly XName s_emptyArrayFixupName = s_namespace + "emptyArrayFixup";
    private static readonly XName s_stringStorageName = s_namespace + "stringStorage";
    private static readonly XName s_baselineName = s_namespace + "baseline";
    private static readonly XName s_recordName = s_namespace + "record";
    private static readonly XName s_allocationName = s_namespace + "allocation";
    private static readonly string[] s_sections = ["__classnames__", "__types__", "__data__"];

    internal static XElement? Write(PackFileLayout? layout, HKXHeader header, PackFileBinaryLayout? binaryLayout)
    {
        if (layout is null && header.SectionOffset == -1 && binaryLayout is null)
            return null;

        var element = new XElement(s_layoutName,
            new XAttribute(XNamespace.Xmlns + "hkx3", s_namespace.NamespaceName),
            WriteOrder("localFixups", layout?.LocalFixupOrder),
            WriteOrder("globalFixups", layout?.GlobalFixupOrder),
            WriteOrder("virtualFixups", layout?.VirtualFixupOrder));

        if (header.SectionOffset != -1)
            element.Add(new XAttribute("sectionOffset", header.SectionOffset));
        if (header.GetSectionHeaderExtension() is { } extension)
            element.Add(new XAttribute("sectionHeaderExtension", Convert.ToHexString(extension)));
        if (layout?.DataLayoutHash is { } hash)
            element.Add(new XAttribute("dataLayoutSha256", hash));
        if (layout?.RootClassReference is { } root)
            element.Add(new XAttribute("rootClassSection", root.Section), new XAttribute("rootClassOffset", root.Offset));
        if (layout?.EmptyArrayFixups is { } emptyArrayFixups)
        {
            foreach (var (source, destination) in emptyArrayFixups)
                element.Add(new XElement(s_emptyArrayFixupName, new XAttribute("source", source),
                    new XAttribute("destination", destination)));
        }
        if (layout?.StringStorage is { } stringStorage)
        {
            foreach (var slot in stringStorage)
                element.Add(new XElement(s_stringStorageName, new XAttribute("source", slot.Source),
                    new XAttribute("destination", slot.Destination), new XAttribute("end", slot.End)));
        }
        if (layout?.SectionPadding is { } padding)
        {
            for (int i = 0; i < padding.Length; i++)
            {
                var section = padding[i];
                if (section != default)
                    element.Add(new XElement(s_paddingName, new XAttribute("section", s_sections[i]),
                        WriteLength("data", section.Data), WriteLength("localFixups", section.LocalFixups),
                        WriteLength("globalFixups", section.GlobalFixups), WriteLength("virtualFixups", section.VirtualFixups),
                        WriteLength("exports", section.Exports), WriteLength("imports", section.Imports)));
            }
        }
        if (layout?.PreservedBytes is { } preservedBytes)
        {
            foreach (var preserved in preservedBytes)
            {
                element.Add(new XElement(s_byteName,
                    new XAttribute("offset", preserved.Offset),
                    new XAttribute("kind", preserved.Kind.ToString().ToLowerInvariant()),
                    new XAttribute("value", preserved.Value.ToString("X2", CultureInfo.InvariantCulture))));
            }
        }

        if (binaryLayout is not null)
            element.Add(WriteBaseline(binaryLayout));

        return element;
    }

    internal static (PackFileLayout? Layout, HKXHeader Header, PackFileBinaryLayout? BinaryLayout) Read(
        XElement packfile, HKXHeader header)
    {
        var layouts = packfile.Elements(s_layoutName).Take(2).ToArray();
        if (layouts.Length == 0)
            return (null, header, null);
        if (layouts.Length > 1)
            throw InvalidMetadata(layouts[1], "Duplicate HKX3 layout element");

        var element = layouts[0];
        ValidateAttributes(element, "localFixups", "globalFixups", "virtualFixups", "dataLayoutSha256",
            "rootClassSection", "rootClassOffset", "sectionOffset", "sectionHeaderExtension");
        if (HasText(element))
            throw InvalidMetadata(element, "Unexpected text in HKX3 layout");
        foreach (var child in element.Elements())
            if (child.Name != s_byteName && child.Name != s_paddingName && child.Name != s_emptyArrayFixupName
                && child.Name != s_stringStorageName && child.Name != s_baselineName)
                throw InvalidMetadata(child, "Unexpected element in HKX3 layout");

        var root = ReadRootClassReference(element);
        var bytes = ReadPreservedBytes(element);
        var emptyArrayFixups = ReadEmptyArrayFixups(element);
        string? hash = (string?)element.Attribute("dataLayoutSha256");
        if (hash is not null && (hash.Length != 64 || !hash.All(Uri.IsHexDigit)))
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute requires 64 hexadecimal digits");
        bool needsHash = root is not null || bytes is not null || emptyArrayFixups is not null;
        if (hash is null && needsHash)
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute is required with preserved bytes, empty-array fixups, or a root class reference");
        if (hash is not null && !needsHash)
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute requires preserved bytes, empty-array fixups, or a root class reference");

        var layout = new PackFileLayout
        {
            LocalFixupOrder = ReadOrder(element.Attribute("localFixups")),
            GlobalFixupOrder = ReadOrder(element.Attribute("globalFixups")),
            VirtualFixupOrder = ReadOrder(element.Attribute("virtualFixups")),
            DataLayoutHash = hash?.ToUpperInvariant(),
            RootClassReference = root,
            PreservedBytes = bytes,
            EmptyArrayFixups = emptyArrayFixups,
            SectionPadding = ReadSectionPadding(element),
            StringStorage = ReadStringStorage(element),
        };
        return (layout, ReadSectionHeader(element, header), ReadBaseline(element));
    }

    /// \brief Reads optional retained string spans while preserving compatibility with earlier layout metadata.
    private static PackFileStringStorage[]? ReadStringStorage(XElement layout)
    {
        var spans = new List<PackFileStringStorage>();
        var sources = new HashSet<uint>();
        foreach (var entry in layout.Elements(s_stringStorageName))
        {
            if (entry.HasElements || HasText(entry))
                throw InvalidMetadata(entry, "Expected an empty HKX3 string storage element");
            ValidateAttributes(entry, "source", "destination", "end");
            uint source = ReadBaselineNumber(entry, "source");
            uint destination = ReadBaselineNumber(entry, "destination");
            uint end = ReadBaselineNumber(entry, "end");
            if (!sources.Add(source) || source >= destination || destination >= end || end > Array.MaxLength)
                throw InvalidMetadata(entry, "Invalid or duplicate HKX3 string storage span");
            spans.Add(new PackFileStringStorage(source, destination, end));
        }
        return spans.Count == 0 ? null : spans.ToArray();
    }

    /// \brief Writes the source binary layout independently of the edited XML records.
    private static XElement WriteBaseline(PackFileBinaryLayout layout) => new(s_baselineName,
        layout.Records.Select(record => new XElement(s_recordName,
            new XAttribute("id", record.ObjectId), new XAttribute("class", record.ClassName),
            new XAttribute("definitionOffset", record.Location.DefinitionOffset),
            new XAttribute("inlinePath", record.Location.InlinePath), new XAttribute("offset", record.Location.Offset),
            new XAttribute("length", record.Length))),
        layout.Allocations.Select(allocation => new XElement(s_allocationName,
            new XAttribute("id", allocation.ObjectId), new XAttribute("slot", allocation.Slot),
            new XAttribute("source", allocation.Source),
            allocation.Offset is uint offset ? new XAttribute("offset", offset) : null,
            new XAttribute("length", allocation.Length),
            allocation.Count is uint count ? new XAttribute("count", count) : null)));

    /// \brief Reads optional classification metadata without requiring its objects to survive in the edited XML.
    private static PackFileBinaryLayout? ReadBaseline(XElement layout)
    {
        var baselines = layout.Elements(s_baselineName).Take(2).ToArray();
        if (baselines.Length == 0)
            return null;
        if (baselines.Length > 1)
            throw InvalidMetadata(baselines[1], "Duplicate HKX3 binary layout baseline");

        var baseline = baselines[0];
        ValidateAttributes(baseline);
        if (HasText(baseline))
            throw InvalidMetadata(baseline, "Unexpected text in HKX3 binary layout baseline");
        foreach (var entry in baseline.Elements())
        {
            if (entry.Name != s_recordName && entry.Name != s_allocationName)
                throw InvalidMetadata(entry, "Unexpected element in HKX3 binary layout baseline");
            if (entry.HasElements || HasText(entry))
                throw InvalidMetadata(entry, "Expected an empty HKX3 baseline entry");
        }

        var records = new List<PackFileBinaryLayout.Record>();
        var recordIds = new HashSet<Guid>();
        var locations = new HashSet<PackFileObjectLocation>();
        foreach (var entry in baseline.Elements(s_recordName))
        {
            ValidateAttributes(entry, "id", "class", "definitionOffset", "inlinePath", "offset", "length");
            var (id, uuid) = ReadBaselineId(entry);
            string? className = (string?)entry.Attribute("class");
            if (string.IsNullOrWhiteSpace(className))
                throw InvalidMetadata(entry, "An HKX3 baseline record requires a class");
            uint definitionOffset = ReadBaselineNumber(entry, "definitionOffset");
            var inlinePath = (string?)entry.Attribute("inlinePath")
                ?? throw InvalidMetadata(entry, "An HKX3 baseline record requires inlinePath");
            uint offset = ReadBaselineNumber(entry, "offset");
            int length = ReadBaselineLength(entry);
            if (offset < definitionOffset || (inlinePath.Length == 0 && offset != definitionOffset))
                throw InvalidMetadata(entry, "Inconsistent HKX3 baseline record and definition offsets");
            var location = new PackFileObjectLocation(definitionOffset, inlinePath, offset);
            if (!recordIds.Add(uuid))
                throw InvalidMetadata(entry, $"Duplicate HKX3 baseline record UUID '{id}'");
            if (!locations.Add(location))
                throw InvalidMetadata(entry, "Duplicate HKX3 baseline record location");
            records.Add(new PackFileBinaryLayout.Record(id, className, location, length));
        }
        if (records.Count == 0)
            throw InvalidMetadata(baseline, "An HKX3 binary layout baseline requires at least one record");
        foreach (var record in records)
        {
            uint definition = record.Location.DefinitionOffset;
            if (!locations.Contains(new PackFileObjectLocation(definition, "", definition)))
                throw InvalidMetadata(baseline, $"An HKX3 baseline record at offset {record.Location.Offset} has no enclosing definition");
        }

        var allocations = new List<PackFileBinaryLayout.Allocation>();
        var slots = new HashSet<(Guid, string)>();
        foreach (var entry in baseline.Elements(s_allocationName))
        {
            ValidateAttributes(entry, "id", "slot", "source", "offset", "length", "count");
            var (id, uuid) = ReadBaselineId(entry);
            if (!recordIds.Contains(uuid))
                throw InvalidMetadata(entry, $"No HKX3 baseline record matches allocation owner '{id}'");
            string? slot = (string?)entry.Attribute("slot");
            if (string.IsNullOrWhiteSpace(slot))
                throw InvalidMetadata(entry, "An HKX3 baseline allocation requires a slot");
            if (!slots.Add((uuid, slot)))
                throw InvalidMetadata(entry, $"Duplicate HKX3 baseline allocation slot '{slot}' for '{id}'");
            uint source = ReadBaselineNumber(entry, "source");
            uint? offset = entry.Attribute("offset") is null ? null : ReadBaselineNumber(entry, "offset");
            int length = ReadBaselineLength(entry);
            uint? count = entry.Attribute("count") is null ? null : ReadBaselineNumber(entry, "count");
            if (offset is null && (length != 0 || count is > 0))
                throw InvalidMetadata(entry, "An unallocated HKX3 baseline slot requires zero length and count");
            allocations.Add(new PackFileBinaryLayout.Allocation(id, slot, source, offset, length, count));
        }
        return new PackFileBinaryLayout(records.AsReadOnly(), allocations.AsReadOnly());
    }

    private static (string Id, Guid Uuid) ReadBaselineId(XElement entry)
    {
        string? id = (string?)entry.Attribute("id");
        if (id is null || !PackFile.TryParseObjectId(id, out Guid uuid))
            throw InvalidMetadata(entry, "An HKX3 baseline entry requires a valid object UUID");
        return (id, uuid);
    }

    private static uint ReadBaselineNumber(XElement entry, string name)
    {
        if (!uint.TryParse((string?)entry.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out uint value)
            || value == uint.MaxValue)
            throw InvalidMetadata(entry, $"An HKX3 baseline entry requires a decimal {name} below 4294967295");
        return value;
    }

    private static int ReadBaselineLength(XElement entry)
    {
        if (!int.TryParse((string?)entry.Attribute("length"), NumberStyles.None, CultureInfo.InvariantCulture, out int length))
            throw InvalidMetadata(entry, "An HKX3 baseline entry requires a nonnegative decimal length");
        return length;
    }

    private static HKXHeader ReadSectionHeader(XElement element, HKXHeader header)
    {
        var offsetAttribute = element.Attribute("sectionOffset");
        var extensionAttribute = element.Attribute("sectionHeaderExtension");
        if (offsetAttribute is null && extensionAttribute is null)
            return header;
        if (offsetAttribute is null || !short.TryParse(offsetAttribute.Value, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out short offset) || HKXHeader.GetSectionHeaderExtensionLength(offset) is not int extensionLength)
            throw InvalidMetadata(element, $"The sectionOffset attribute requires -1, 0, or {HKXHeader.SectionHeaderExtensionSize}");
        if (extensionLength > 0)
        {
            int hexLength = 2 * extensionLength;
            if (extensionAttribute?.Value is not string extension || extension.Length != hexLength || !extension.All(Uri.IsHexDigit))
                throw InvalidMetadata(element, $"A sectionOffset of {offset} requires {hexLength} hexadecimal digits in sectionHeaderExtension");
            return header.WithSectionHeaderOffset(offset, Convert.FromHexString(extension));
        }
        if (extensionAttribute is not null)
            throw InvalidMetadata(extensionAttribute, $"The sectionHeaderExtension attribute requires a sectionOffset of {HKXHeader.SectionHeaderExtensionSize}");
        return header.WithSectionHeaderOffset(offset, null);
    }

    private static XAttribute? WriteLength(string name, int? length) =>
        length is { } value ? new XAttribute(name, value) : null;

    private static PackFileSectionPadding[]? ReadSectionPadding(XElement element)
    {
        PackFileSectionPadding[]? padding = null;
        foreach (var child in element.Elements(s_paddingName))
        {
            if (child.HasElements || HasText(child))
                throw InvalidMetadata(child, "Expected an empty HKX3 layout padding element");
            ValidateAttributes(child, "section", "data", "localFixups", "globalFixups", "virtualFixups", "exports", "imports");
            int section = Array.IndexOf(s_sections, (string?)child.Attribute("section"));
            if (section < 0)
                throw InvalidMetadata(child, "Unknown section in HKX3 layout padding");

            padding ??= new PackFileSectionPadding[s_sections.Length];
            if (padding[section] != default)
                throw InvalidMetadata(child, $"Duplicate HKX3 layout padding for {s_sections[section]}");
            var lengths = new PackFileSectionPadding(ReadLength("data"), ReadLength("localFixups"),
                ReadLength("globalFixups"), ReadLength("virtualFixups"), ReadLength("exports"), ReadLength("imports"));
            if (lengths == default)
                throw InvalidMetadata(child, $"Invalid HKX3 layout padding for {s_sections[section]}");
            if (s_sections[section] == "__data__" && lengths.Data is > 15)
                throw InvalidMetadata(child, "HKX3 __data__ body padding requires a length from 0 to 15");
            padding[section] = lengths;

            int? ReadLength(string name)
            {
                var attribute = child.Attribute(name);
                if (attribute is null)
                    return null;
                if (!int.TryParse(attribute.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int length))
                    throw InvalidMetadata(attribute, "A padding length requires a nonnegative decimal integer");
                return length;
            }
        }
        return padding;
    }

    private static XAttribute? WriteOrder(string name, uint[]? order) => order is null ? null :
        new XAttribute(name, string.Join(" ", order.Select(offset => offset.ToString(CultureInfo.InvariantCulture))));

    private static uint[]? ReadOrder(XAttribute? attribute)
    {
        if (attribute is null)
            return null;

        string[] tokens = attribute.Value.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var order = new uint[tokens.Length];
        var seen = new HashSet<uint>();
        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (!uint.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out uint offset) || offset == uint.MaxValue)
                throw InvalidMetadata(attribute, $"Invalid source offset '{token}' in {attribute.Name}");
            if (!seen.Add(offset))
                throw InvalidMetadata(attribute, $"Duplicate source offset '{token}' in {attribute.Name}");
            order[i] = offset;
        }

        return order;
    }

    private static (int Section, int Offset)? ReadRootClassReference(XElement element)
    {
        var section = element.Attribute("rootClassSection");
        var offset = element.Attribute("rootClassOffset");
        if (section is null && offset is null)
            return null;
        if (section is null || offset is null)
            throw InvalidMetadata(element, "A preserved root class reference requires both rootClassSection and rootClassOffset");
        if (!int.TryParse(section.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int sectionValue))
            throw InvalidMetadata(section, "Invalid rootClassSection value");
        if (!int.TryParse(offset.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int offsetValue))
            throw InvalidMetadata(offset, "Invalid rootClassOffset value");
        return (sectionValue, offsetValue);
    }

    private static (uint Source, uint Destination)[]? ReadEmptyArrayFixups(XElement element)
    {
        var fixups = new List<(uint Source, uint Destination)>();
        var sources = new HashSet<uint>();
        foreach (var child in element.Elements(s_emptyArrayFixupName))
        {
            if (child.HasElements || HasText(child))
                throw InvalidMetadata(child, "Expected an empty HKX3 layout emptyArrayFixup element");
            ValidateAttributes(child, "source", "destination");

            uint source = ReadOffset(child, "source");
            uint destination = ReadOffset(child, "destination");
            if (!sources.Add(source))
                throw InvalidMetadata(child, $"Duplicate empty-array fixup at source offset {source}");
            fixups.Add((source, destination));
        }
        return fixups.Count == 0 ? null : fixups.ToArray();

        static uint ReadOffset(XElement fixup, string name)
        {
            if (!uint.TryParse((string?)fixup.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out uint offset)
                || offset == uint.MaxValue)
                throw InvalidMetadata(fixup, $"An empty-array fixup requires a decimal {name} offset below 4294967295");
            return offset;
        }
    }

    private static PreservedPackFileByte[]? ReadPreservedBytes(XElement element)
    {
        var bytes = new List<PreservedPackFileByte>();
        var offsets = new HashSet<int>();
        foreach (var child in element.Elements(s_byteName))
        {
            if (child.HasElements || HasText(child))
                throw InvalidMetadata(child, "Expected an empty HKX3 layout byte element");
            ValidateAttributes(child, "offset", "kind", "value");

            if (!int.TryParse((string?)child.Attribute("offset"), NumberStyles.None, CultureInfo.InvariantCulture, out int offset))
                throw InvalidMetadata(child, "A preserved byte requires a nonnegative decimal offset");
            if (!offsets.Add(offset))
                throw InvalidMetadata(child, $"Duplicate preserved byte at offset {offset}");

            var kind = ((string?)child.Attribute("kind")) switch
            {
                "padding" => PackFileByteKind.Padding,
                "boolean" => PackFileByteKind.Boolean,
                "string" => PackFileByteKind.String,
                _ => throw InvalidMetadata(child, "A preserved byte requires a kind of padding, boolean, or string"),
            };
            string? text = (string?)child.Attribute("value");
            if (text is not { Length: 2 } || !byte.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte value))
                throw InvalidMetadata(child, "A preserved byte requires a value of two hexadecimal digits");
            if (PreservedPackFileByte.IsRepresentable(kind, value))
                throw InvalidMetadata(child, $"The value '{text}' is already representable as {kind.ToString().ToLowerInvariant()}");
            bytes.Add(new PreservedPackFileByte(offset, kind, value));
        }

        return bytes.Count == 0 ? null : bytes.ToArray();
    }

    private static bool HasText(XElement element) => element.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value));

    private static void ValidateAttributes(XElement element, params string[] names)
    {
        foreach (var attribute in element.Attributes())
        {
            if (!attribute.IsNamespaceDeclaration && (attribute.Name.Namespace != XNamespace.None || !names.Contains(attribute.Name.LocalName)))
                throw InvalidMetadata(attribute, $"Unexpected attribute '{attribute.Name}' on HKX3 {element.Name.LocalName}");
        }
    }

    private static FormatException InvalidMetadata(XObject source, string message)
    {
        var lineInfo = (IXmlLineInfo)source;
        string location = lineInfo.HasLineInfo() ? $" at line {lineInfo.LineNumber}" : "";
        return new FormatException($"{message}{location}.");
    }
}
