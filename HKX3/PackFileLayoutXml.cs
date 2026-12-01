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

    internal static XElement? Write(PackFileLayout? layout)
    {
        if (layout is null)
            return null;

        var element = new XElement(s_layoutName,
            new XAttribute(XNamespace.Xmlns + "hkx3", s_namespace.NamespaceName),
            WriteOrder("localFixups", layout.LocalFixupOrder),
            WriteOrder("globalFixups", layout.GlobalFixupOrder),
            WriteOrder("virtualFixups", layout.VirtualFixupOrder));

        if (layout.DataLayoutHash is { } hash)
            element.Add(new XAttribute("dataLayoutSha256", hash));
        if (layout.RootClassReference is { } root)
            element.Add(new XAttribute("rootClassSection", root.Section), new XAttribute("rootClassOffset", root.Offset));
        if (layout.PreservedBytes is { } preservedBytes)
        {
            foreach (var preserved in preservedBytes)
            {
                element.Add(new XElement(s_byteName,
                    new XAttribute("offset", preserved.Offset),
                    new XAttribute("kind", preserved.Kind.ToString().ToLowerInvariant()),
                    new XAttribute("value", preserved.Value.ToString("X2", CultureInfo.InvariantCulture))));
            }
        }

        return element;
    }

    internal static PackFileLayout? Read(XElement packfile)
    {
        var layouts = packfile.Elements(s_layoutName).Take(2).ToArray();
        if (layouts.Length == 0)
            return null;
        if (layouts.Length > 1)
            throw InvalidMetadata(layouts[1], "Duplicate HKX3 layout element");

        var element = layouts[0];
        ValidateAttributes(element, "localFixups", "globalFixups", "virtualFixups", "dataLayoutSha256",
            "rootClassSection", "rootClassOffset");
        if (HasText(element))
            throw InvalidMetadata(element, "Unexpected text in HKX3 layout");

        var root = ReadRootClassReference(element);
        var bytes = ReadPreservedBytes(element);
        string? hash = (string?)element.Attribute("dataLayoutSha256");
        if (hash is not null && (hash.Length != 64 || !hash.All(Uri.IsHexDigit)))
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute requires 64 hexadecimal digits");
        bool needsHash = root is not null || bytes is not null;
        if (hash is null && needsHash)
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute is required with preserved bytes or a root class reference");
        if (hash is not null && !needsHash)
            throw InvalidMetadata(element, "The dataLayoutSha256 attribute requires preserved bytes or a root class reference");

        return new PackFileLayout
        {
            LocalFixupOrder = ReadOrder(element.Attribute("localFixups")),
            GlobalFixupOrder = ReadOrder(element.Attribute("globalFixups")),
            VirtualFixupOrder = ReadOrder(element.Attribute("virtualFixups")),
            DataLayoutHash = hash?.ToUpperInvariant(),
            RootClassReference = root,
            PreservedBytes = bytes,
        };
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

    private static PreservedPackFileByte[]? ReadPreservedBytes(XElement element)
    {
        var bytes = new List<PreservedPackFileByte>();
        var offsets = new HashSet<int>();
        foreach (var child in element.Elements())
        {
            if (child.Name != s_byteName || child.HasElements || HasText(child))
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
            if ((kind == PackFileByteKind.Boolean && value <= 1)
                || (kind == PackFileByteKind.String && value <= 0x7F && (value >= 0x20 || value is 9 or 10 or 13))
                || (kind == PackFileByteKind.Padding && value == 0))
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
