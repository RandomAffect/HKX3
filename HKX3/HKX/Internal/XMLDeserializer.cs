using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace HKX3
{
    internal class XMLDeserializer
    {
        /// \brief The XML document is available after a document has been loaded.
        public XDocument? _xdoc;

        private sealed class ReadOperation(bool trackReferences)
        {
            public readonly Dictionary<string, IHavokObject> Objects = new();
            public readonly Dictionary<string, XElement> Definitions = new();
            public readonly Dictionary<Guid, string> UuidDefinitionNames = new();
            public readonly Dictionary<XElement, IHavokObject> InlineObjects = new();
            public readonly Dictionary<XElement, bool>? ReferenceParameters = trackReferences ? new() : null;
            public int ObjectDepth;
        }

        private ReadOperation? _operation;

        /// \throws FormatException If required header metadata is missing or an object reference points to an incompatible Havok class.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        /// \throws InvalidOperationException If this deserializer is already reading XML.
        public IHavokObject Deserialize(Stream stream, HKXHeader header) =>
            WithReadOperation(operation =>
            {
                var packfile = LoadPackfile(stream);
                ReadHeader(packfile, header);
                var dataSection = IndexDefinitions(operation, packfile, (stream as FileStream)?.Name);
                return ReadRootDefinition(operation, packfile, dataSection);
            });

        /// \brief Retains named definitions in XML document order and applies required XML metadata to a copy of the supplied header.
        /// \throws FormatException If required header metadata is missing or an object reference points to an incompatible Havok class.
        /// \throws HKXUnsupportedFormatException If the XML declares a packfile layout outside Skyrim SE.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        /// \throws InvalidOperationException If this deserializer is already reading XML.
        public PackFile DeserializePackFile(Stream stream, HKXHeader header) =>
            DeserializePackFile(stream, header, inputPath: null);

        /// \brief Imports the packfile and includes the supplied input path in object UUID diagnostics.
        /// \throws FormatException If required header metadata is missing, object UUIDs are invalid, or an object reference points to an incompatible Havok class.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        /// \throws InvalidOperationException If this deserializer is already reading XML.
        public PackFile DeserializePackFile(Stream stream, HKXHeader header, string? inputPath) =>
            WithReadOperation(operation =>
            {
                var packfile = LoadPackfile(stream);
                var xmlHeader = ReadHeader(packfile, header);
                var dataSection = IndexDefinitions(operation, packfile, inputPath ?? (stream as FileStream)?.Name);
                var (layout, restoredHeader, binaryLayout) = PackFileLayoutXml.Read(packfile, xmlHeader);
                var root = ReadRootDefinition(operation, packfile, dataSection);
                var result = CreatePackFile(operation, restoredHeader, root, dataSection, layout);
                result.BinaryLayout = binaryLayout;
                return result;
            });

        /// \brief Keeps graph lookups available to model readers for the duration of a document read.
        private T WithReadOperation<T>(Func<ReadOperation, T> read, bool trackReferences = false)
        {
            var operation = new ReadOperation(trackReferences);
            if (Interlocked.CompareExchange(ref _operation, operation, null) is not null)
                throw new InvalidOperationException("An XML read is already in progress on this deserializer.");
            try
            {
                return read(operation);
            }
            finally
            {
                Volatile.Write(ref _operation, null);
            }
        }

        private static HKXHeader ReadHeader(XElement packfile, HKXHeader header)
        {
            var xmlHeader = header.Copy();
            xmlHeader.FileVersion = (int)RequireAttribute(packfile, "classversion");
            xmlHeader.ContentsVersionString = RequireAttribute(packfile, "contentsversion").Value;
            xmlHeader.UserTag = (int)RequireAttribute(packfile, "usertag");
            xmlHeader.Flags = (int)RequireAttribute(packfile, "flags");
            xmlHeader.MaxPredicate = XmlConvert.ToInt16(RequireAttribute(packfile, "maxpredicate").Value);
            xmlHeader.RequireSkyrimSELayout();
            return xmlHeader;
        }

        /// \brief Fills legacy object IDs and rewrites standalone references in the source document.
        internal XDocument NormalizeObjectIds(Stream stream) =>
            WithReadOperation(operation =>
            {
                var packfile = LoadPackfile(stream);
                var header = ReadHeader(packfile, HKXHeader.SkyrimSE());
                var dataSection = IndexDefinitions(operation, packfile, (stream as FileStream)?.Name, allowLegacyNames: true);
                var root = ReadRootDefinition(operation, packfile, dataSection);
                var packFile = CreatePackFile(operation, header, root, dataSection);
                var replacements = new Dictionary<string, string>();
                foreach (var (name, instance) in operation.Objects)
                {
                    string id = packFile.GetObjectId(instance);
                    if (name == id) continue;

                    replacements.Add(name, id);
                    RequireAttribute(operation.Definitions[name], "name").Value = id;
                }

                foreach (var (element, instance) in operation.InlineObjects)
                    if (element.Attribute("name") is null)
                        element.SetAttributeValue("name", packFile.GetObjectId(instance));

                if (packfile.Attribute("toplevelobject") is { } topLevel
                    && replacements.TryGetValue(topLevel.Value, out string? rootId))
                    topLevel.Value = rootId;

                if (replacements.Count != 0)
                    foreach (var (parameter, singleReference) in operation.ReferenceParameters!)
                        RewriteReferenceParameter(parameter, singleReference, replacements);

                return packfile.Document!;
            }, trackReferences: true);

        private static void RewriteReferenceParameter(XElement parameter, bool singleReference, Dictionary<string, string> replacements)
        {
            string RewriteToken(string value)
            {
                string token = value.Trim();
                if (token == "null" || !replacements.TryGetValue(token, out var id))
                    return value;

                int start = value.IndexOf(token, StringComparison.Ordinal);
                return value[..start] + id + value[(start + token.Length)..];
            }

            string RewriteTokens(string value) => singleReference ? RewriteToken(value) :
                Regex.Replace(value, @"[^ \t\r\n]+", token => RewriteToken(token.Value));

            string original = parameter.Value;
            string rewritten = RewriteTokens(original);
            if (original == rewritten) return;

            var textNodes = parameter.DescendantNodes().OfType<XText>().ToArray();
            if (textNodes.Length == 1)
            {
                textNodes[0].Value = rewritten;
                return;
            }

            var rewrittenNodes = textNodes.Select(node => RewriteTokens(node.Value)).ToArray();
            if (string.Concat(rewrittenNodes) != rewritten)
            {
                // A comment or CDATA boundary can occur in the middle of a reference token.
                textNodes[0].Value = rewritten;
                foreach (var node in textNodes.Skip(1))
                    node.Remove();
                return;
            }

            for (int i = 0; i < textNodes.Length; i++)
                textNodes[i].Value = rewrittenNodes[i];
        }

        private PackFile CreatePackFile(ReadOperation operation, HKXHeader header, IHavokObject root, XElement section,
            PackFileLayout? layout = null)
        {
            // Seed the order from the definitions in the document. Pointer traversal can load them in a different order.
            var definitions = new Dictionary<uint, IHavokObject>();
            var reachable = operation.Objects.Keys.ToHashSet(StringComparer.Ordinal);
            var disconnected = new List<IHavokObject>();
            foreach (var element in section.Elements("hkobject"))
            {
                string name = RequireAttribute(element, "name").Value;
                var definition = ReadDefinition<IHavokObject>(name, element, "name");
                definitions.Add((uint)definitions.Count, definition);
                if (!reachable.Contains(name))
                    disconnected.Add(definition);
            }

            var packFile = new PackFile(header, root, definitions, importedDisconnected: disconnected, layout: layout);
            // Install all imported UUIDs before explicit normalization assigns IDs to legacy records.
            foreach (string name in operation.UuidDefinitionNames.Values)
                packFile.SetObjectId(operation.Objects[name], name);
            foreach (var (element, instance) in operation.InlineObjects)
                if (element.Attribute("name") is { } name)
                    packFile.SetObjectId(instance, name.Value);

            return packFile;
        }

        private XElement LoadPackfile(Stream stream)
        {
            _xdoc = XDocument.Load(stream, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace);
            var root = _xdoc.Root;
            if (root is null || root.Name != XMLSerializer.PackfileElement)
                throw new HKXUnsupportedFormatException(
                    $"Unsupported XML root <{root?.Name}>. Expected an HKX3 <{XMLSerializer.PackfileElement}> document.");
            return root;
        }

        private IHavokObject ReadRootDefinition(ReadOperation operation, XElement packfile, XElement dataSection)
        {
            var rootName = (string?)packfile.Attribute("toplevelobject")
                ?? operation.Definitions.FirstOrDefault(item => (string?)item.Value.Attribute("class") == "hkRootLevelContainer").Key;
            if (rootName is null)
                throw new FormatException("XML has no toplevelobject or hkRootLevelContainer definition.");

            return ReadDefinition<IHavokObject>(rootName, dataSection, "toplevelobject");
        }

        /// \brief Indexes standalone definitions after checking UUIDs on both standalone and inline objects.
        /// \throws FormatException If no section exists or object IDs are invalid.
        private static XElement IndexDefinitions(ReadOperation operation, XElement packfile, string? inputPath,
            bool allowLegacyNames = false)
        {
            var dataSection = packfile.Elements("hksection").FirstOrDefault(section => (string?)section.Attribute("name") == "__data__")
                ?? packfile.Element("hksection")
                ?? throw new FormatException("HKX XML is missing an <hksection> element.");

            var firstOccurrences = new Dictionary<Guid, XElement>();
            var collisions = new Dictionary<Guid, List<XElement>>();
            var errors = new List<string>();
            XElement? unsupportedObject = null;
            foreach (var element in packfile.Descendants("hkobject"))
            {
                string? name = (string?)element.Attribute("name");
                bool tracked = element.Parent == dataSection;
                if (unsupportedObject is null && !tracked
                    && !element.Ancestors("hkobject").Any(owner => owner.Parent == dataSection))
                    unsupportedObject = element;

                if (PackFile.TryParseObjectId(name, out var uuid))
                {
                    if (!firstOccurrences.TryAdd(uuid, element))
                    {
                        if (!collisions.TryGetValue(uuid, out var group))
                        {
                            group = new List<XElement> { firstOccurrences[uuid] };
                            collisions.Add(uuid, group);
                        }
                        group.Add(element);
                    }
                    else if (tracked)
                    {
                        operation.UuidDefinitionNames.Add(uuid, name!);
                    }
                }
                else if (tracked)
                {
                    if (name is null)
                        errors.Add($"Missing required object UUID in the 'name' attribute at {DescribeDefinition(element)}. Expected 'urn:uuid:<uuid>'.");
                    else if (!allowLegacyNames)
                        errors.Add($"Invalid object UUID '{name}' in the 'name' attribute at {DescribeDefinition(element)}. Expected 'urn:uuid:<uuid>'.");
                    else if (operation.Definitions.ContainsKey(name))
                        errors.Add($"Duplicate legacy object name '{name}' at {DescribeDefinition(element)}.");
                }
                else if (name is null && !allowLegacyNames)
                    errors.Add($"Missing required object UUID in the 'name' attribute at {DescribeObject(element)}. Expected 'urn:uuid:<uuid>'.");
                else if (name is not null && element.Parent?.Name != "hksection")
                    errors.Add($"Invalid inline object UUID '{name}' in the 'name' attribute at {DescribeObject(element)}. Expected 'urn:uuid:<uuid>'.");
                else if (!allowLegacyNames)
                    errors.Add($"Invalid object UUID '{name}' in the 'name' attribute at {DescribeObject(element)}. Expected 'urn:uuid:<uuid>'.");

                if (tracked && name is not null)
                    operation.Definitions.TryAdd(name, element);
            }

            foreach (var (uuid, occurrences) in collisions)
            {
                errors.Add($"Duplicate UUID 'urn:uuid:{uuid:D}' appears in these definitions.");
                foreach (var element in occurrences)
                    errors.Add($"  '{(string?)element.Attribute("name")}' at {DescribeObject(element)}.");
            }

            string source = inputPath is null ? "HKX XML" : $"HKX XML '{inputPath}'";
            if (errors.Count != 0)
            {
                if (!allowLegacyNames)
                    errors.Add("Correct the object IDs or regenerate the XML with hkx-to-xml from a known-good binary HKX.");
                throw new FormatException($"{source} has invalid object IDs.{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
            }
            if (unsupportedObject is not null)
                throw new FormatException($"{source} contains an object outside its data section at {DescribeObject(unsupportedObject)}.");

            return dataSection;
        }

        private static string DescribeDefinition(XElement element)
        {
            string className = (string?)element.Attribute("class") ?? "unknown";
            string? label = (string?)element.Attribute("label");
            if (string.IsNullOrWhiteSpace(label))
                label = element.Elements("hkparam")
                    .FirstOrDefault(parameter => (string?)parameter.Attribute("name") is "name" or "label"
                        && !parameter.HasElements && !string.IsNullOrWhiteSpace(parameter.Value))?.Value;

            string description = $"line {((IXmlLineInfo)element).LineNumber}, class '{className}'";
            return string.IsNullOrWhiteSpace(label) ? description : $"{description}, label '{label.Trim()}'";
        }

        private static string DescribeObject(XElement element)
        {
            var owner = element.Ancestors("hkobject").LastOrDefault();
            if (owner is null || element.Parent?.Name != "hkparam")
                return DescribeDefinition(element);

            string? field = (string?)element.Parent.Attribute("name");
            int index = element.ElementsBeforeSelf("hkobject").Count();
            return $"line {((IXmlLineInfo)element).LineNumber}, inline field '{field}' at index {index} of the definition at {DescribeDefinition(owner)}";
        }

        /// \brief Registers a named object before reading its fields so back-references resolve to it.
        private T ReadDefinition<T>(string refName, XElement element, string name) where T : IHavokObject
        {
            var operation = _operation;
            if (operation is null)
                throw MissingReference(refName, element, name);

            if (PackFile.TryParseObjectId(refName, out var uuid) && operation.UuidDefinitionNames.TryGetValue(uuid, out var definitionName))
                refName = definitionName;

            if (operation.Objects.TryGetValue(refName, out var value))
            {
                if (value is T compatible)
                    return compatible;
                throw IncompatibleReference<T>(refName, element, name, value.GetType().Name);
            }

            if (!operation.Definitions.TryGetValue(refName, out var definition))
                throw MissingReference(refName, element, name);

            int depth = operation.ObjectDepth + 1;
            if (!HKXGraphDepth.CanEnter(depth))
                throw new HKXObjectDepthException(depth, $"XML object '{refName}' at {DescribeDefinition(definition)}");

            operation.ObjectDepth = depth;
            try
            {
                var instance = ConstructVirtualClass<T>(definition, refName, element, name);
                operation.Objects.Add(refName, instance);
                instance.ReadXML(this, definition);
                foreach (var child in definition.Descendants("hkobject"))
                    if (!operation.InlineObjects.ContainsKey(child))
                        throw new FormatException($"Unexpected <hkobject> at {DescribeObject(child)}.");

                return instance;
            }
            finally
            {
                operation.ObjectDepth--;
            }
        }

        private static FormatException MissingReference(string refName, XElement element, string name) =>
            new($"Reference symbol '{refName}' not found. Line {((IXmlLineInfo)element).LineNumber}, property {name}.");

        private static FormatException IncompatibleReference<T>(string refName, XElement element, string name, string actualType)
            where T : IHavokObject =>
            new($"Havok reference '{refName}' for property '{name}' at line {((IXmlLineInfo)element).LineNumber} " +
                $"expects '{typeof(T).Name}' but refers to '{actualType}'.");

        private static T ConstructVirtualClass<T>(XElement xElement, string refName, XElement reference, string name)
            where T : IHavokObject
        {
            var hkClassName = RequireAttribute(xElement, "class").Value;
            var hkClass = System.Type.GetType($@"HKX3.{hkClassName}");
            if (hkClass is null)
                throw new FormatException($"Unknown Havok class '{hkClassName}' at {DescribeDefinition(xElement)}.");
            if (!typeof(T).IsAssignableFrom(hkClass))
                throw IncompatibleReference<T>(refName, reference, name, hkClassName);

            if (Activator.CreateInstance(hkClass) is not T ret)
                throw new FormatException($"Havok class '{hkClassName}' did not produce a Havok object.");

            if (xElement.Attribute("signature") is { } signature)
            {
                var text = signature.Value.AsSpan().Trim();
                bool hexadecimal = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                if (!uint.TryParse(hexadecimal ? text[2..] : text, hexadecimal ? NumberStyles.AllowHexSpecifier : NumberStyles.None,
                        CultureInfo.InvariantCulture, out uint value))
                    throw new FormatException($"Invalid signature '{signature.Value}' for Havok class '{hkClassName}'.");
                ret.Signature = value;
            }

            return ret;
        }
        /// \brief Validates an attribute on the element that requires it.
        private static XAttribute RequireAttribute(XElement element, string name)
        {
            if (element.Attribute(name) is { } attribute)
                return attribute;

            var lineInfo = (IXmlLineInfo)element;
            string location = lineInfo.HasLineInfo() ? $" at line {lineInfo.LineNumber}" : "";
            throw new FormatException($"Missing required XML attribute '{name}' on <{element.Name}>{location}.");
        }

        private static XElement? GetPropertyElement(XContainer element, string name)
        {
            if (name.StartsWith("m_"))
            {
                name = name[2..];
            }
            return element.Elements("hkparam").FirstOrDefault(e => RequireAttribute(e, "name").Value == name);
        }

        public void ReadEmptyPointer(XElement element, string name) => ReadSerializeIgnored(element, name);

        public void ReadEmptyArray(XElement element, string name) => ReadSerializeIgnored(element, name);

        public void ReadEmptyBoolean(XElement element, string name) => ReadSerializeIgnored(element, name);

        /// \brief Validates the XML marker of each present ignored pointer or array field.
        internal void ReadIgnoredSlots(XElement element, ReadOnlySpan<(string Name, bool IsArray)> slots)
        {
            foreach (var (name, _) in slots)
                ReadSerializeIgnored(element, name);
        }

        /// \brief An ignored field may be omitted or explicitly marked in its containing object.
        private static void ReadSerializeIgnored(XElement element, string name)
        {
            var parameter = GetPropertyElement(element, name);
            if (parameter is null)
                return;

            string fieldName = RequireAttribute(parameter, "name").Value;
            foreach (var comment in element.Nodes().OfType<XComment>())
            {
                var marker = comment.Value.AsSpan().Trim();
                if (marker.Length > fieldName.Length && marker.StartsWith(fieldName, StringComparison.Ordinal)
                    && char.IsWhiteSpace(marker[fieldName.Length])
                    && marker[fieldName.Length..].Trim().SequenceEqual(XMLSerializer.SerializeIgnoredFlag))
                    return;
            }

            throw new InvalidDataException($"Ignored XML field '{fieldName}' requires a {XMLSerializer.SerializeIgnoredFlag} marker. Line {((IXmlLineInfo)parameter).LineNumber}.");
        }

        public T ReadClass<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var child = GetPropertyElement(element, name)?.Element("hkobject");
            if (child?.ElementsAfterSelf("hkobject").FirstOrDefault() is { } extra)
                throw new FormatException($"Expected a single <hkobject> in scalar field '{name}'. Found an extra object at {DescribeObject(extra)}.");

            return child is null ? new T() : ReadInlineObject<T>(child);
        }

        public IList<T> ReadClassArray<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<T>();

            var entries = GetArrayElements(parameter, name, "hkobject");
            var result = new List<T>();
            foreach (var entry in entries)
                result.Add(ReadInlineObject<T>(entry));
            return result;
        }

        public T[] ReadClassCStyleArray<T>(XElement element, string name, short length) where T : IHavokObject, new()
            => ReadFixedClassArray<T>(element, name, length, null);

        internal void ReadClassCStyleArray<T>(XElement element, string name, T[] destination) where T : IHavokObject, new()
            => ReadFixedClassArray(element, name, destination.Length, destination);

        /// \brief Validates and decodes each inline object into its own fixed slot.
        private T[] ReadFixedClassArray<T>(XElement element, string name, int length, T[]? destination)
            where T : IHavokObject, new()
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var items = GetArrayElements(parameter, name, "hkobject");
            ValidateFixedArrayCount(parameter, name, items.Count(), length);
            destination ??= new T[length];
            int index = 0;
            foreach (var item in items)
                destination[index++] = ReadInlineObject<T>(item);
            return destination;
        }

        /// \brief Reads a distinct inline object and records its XML node for ID assignment.
        private T ReadInlineObject<T>(XElement element) where T : IHavokObject, new()
        {
            var instance = new T();
            instance.ReadXML(this, element);
            _operation?.InlineObjects.Add(element, instance);
            return instance;
        }

        /// \brief Resolves a non-null pointer while reading a document.
        /// \throws FormatException If the reference is unresolved or refers to an incompatible Havok class.
        public T? ReadClassPointer<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return default;

            _operation?.ReferenceParameters?.TryAdd(ele, true);
            var refName = ele.Value.Trim();
            if (refName == "null")
                return default;

            return ReadDefinition<T>(refName, ele, name);
        }

        /// \brief Reads object references in order, including null entries.
        public IList<T?> ReadClassPointerArray<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<T?>();

            var text = ReadArrayText(parameter, name).AsSpan();
            _operation?.ReferenceParameters?.TryAdd(parameter, false);
            var result = new List<T?>();
            var tokens = text.SplitAny(SplitSpaceList);
            while (TryReadArrayToken(text, ref tokens, out var token))
                result.Add(token.SequenceEqual("null") ? default : ReadDefinition<T>(token.ToString(), parameter, name));
            return result;
        }

        public T?[] ReadClassPointerCStyleArray<T>(XElement element, string name, short length) where T : IHavokObject, new()
            => ReadFixedPointerArray<T>(element, name, length, null);

        internal void ReadClassPointerCStyleArray<T>(XElement element, string name, T?[] destination) where T : IHavokObject, new()
            => ReadFixedPointerArray(element, name, destination.Length, destination);

        /// \brief Checks the slot count before resolving each non-null reference.
        private T?[] ReadFixedPointerArray<T>(XElement element, string name, int length, T?[]? destination)
            where T : IHavokObject, new()
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var text = ReadArrayText(parameter, name).AsSpan();
            ValidateFixedArrayCount(parameter, name, CountArrayTokens(text, SplitSpaceList), length);
            _operation?.ReferenceParameters?.TryAdd(parameter, false);

            destination ??= new T?[length];
            int index = 0;
            var tokens = text.SplitAny(SplitSpaceList);
            while (TryReadArrayToken(text, ref tokens, out var token))
                destination[index++] = token.SequenceEqual("null") ? default : ReadDefinition<T>(token.ToString(), parameter, name);
            return destination;
        }

        /// \brief Reads an optional string while distinguishing null from empty text.
        public string? ReadString(XElement element, string name)
        {
            var parameter = GetPropertyElement(element, name);
            return parameter is null ? null : ReadStringValue(parameter, allowLegacyMarker: true);
        }

        private static string? ReadStringValue(XElement element, bool allowLegacyMarker)
        {
            string text = element.Value;
            return (string?)element.Attribute(XMLSerializer.NullStringAttribute) switch
            {
                "true" when text.Length == 0 && !element.HasElements => null,
                "false" => text,
                null when allowLegacyMarker && text == XMLSerializer.LegacyNullString => null,
                null => text,
                _ => throw new FormatException($"Invalid null string marker or content at line {((IXmlLineInfo)element).LineNumber}.")
            };
        }

        /// \brief Reads a fixed-length opaque buffer, allowing arbitrary whitespace between hexadecimal bytes.
        public byte[] ReadHexBytes(XElement element, string name, int expectedLength)
            => ReadFixedHexBytes(element, name, expectedLength, null);

        internal void ReadHexBytes(XElement element, string name, byte[] destination)
            => ReadFixedHexBytes(element, name, destination.Length, destination);

        private static byte[] ReadFixedHexBytes(XElement element, string name, int length, byte[]? destination)
        {
            var parameter = GetFixedArrayParameter(element, name, length, allowOmitted: true);
            if (parameter is null)
                return ClearFixedArray(length, destination);

            var text = ReadArrayText(parameter, name).AsSpan();
            ValidateFixedArrayCount(parameter, name, CountArrayTokens(text, default), length);

            destination ??= new byte[length];
            int index = 0;
            var tokens = text.SplitAny(ReadOnlySpan<char>.Empty);
            while (TryReadArrayToken(text, ref tokens, out var token))
            {
                if (token.Length != 2 || !byte.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte value))
                    throw ArrayFormatError(parameter, name, $"Invalid hexadecimal byte '{token}' at index {index}.");
                destination[index++] = value;
            }

            return destination;
        }

        /// \brief Returns the typed default for an omitted scalar and parses every present value, including empty text.
        private static T ReadOptionalScalar<T>(XElement element, string name, T omittedValue, Func<string, T> parse)
        {
            var parameter = GetPropertyElement(element, name);
            return parameter is null ? omittedValue : parse(parameter.Value);
        }

        public bool ReadBoolean(XElement element, string name) =>
            ReadOptionalScalar(element, name, false, bool.Parse);

        /// \brief Parses invariant decimal integers, accepting the Unicode minus sign emitted by older exports.
        private static T ParseInteger<T>(ReadOnlySpan<char> text) where T : IBinaryInteger<T>
        {
            if (text.Contains('\u2212'))
                return T.Parse(text.ToString().Replace('\u2212', '-'), NumberStyles.Integer, CultureInfo.InvariantCulture);

            return T.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        /// \brief Reads an invariant decimal integer, defaulting an omitted parameter to zero.
        private static T ReadInteger<T>(XElement element, string name) where T : IBinaryInteger<T> =>
            ReadOptionalScalar(element, name, T.Zero, static value => ParseInteger<T>(value.AsSpan()));

        public byte ReadByte(XElement element, string name) => ReadInteger<byte>(element, name);

        public sbyte ReadSByte(XElement element, string name) => ReadInteger<sbyte>(element, name);

        public short ReadInt16(XElement element, string name) => ReadInteger<short>(element, name);

        public ushort ReadUInt16(XElement element, string name) => ReadInteger<ushort>(element, name);

        public uint ReadUInt32(XElement element, string name) => ReadInteger<uint>(element, name);

        public int ReadInt32(XElement element, string name) => ReadInteger<int>(element, name);

        public ulong ReadUInt64(XElement element, string name) => ReadInteger<ulong>(element, name);

        public long ReadInt64(XElement element, string name) => ReadInteger<long>(element, name);

        public Half ReadHalf(XElement element, string name) =>
            ReadOptionalScalar(element, name, default(Half), ParseHalf);

        public float ReadSingle(XElement element, string name) =>
            ReadOptionalScalar(element, name, 0f, ParseSingle);

        private const string NaNPrefix = "NaN:";

        private static float ParseSingle(string value)
            => ParseSingle(value.AsSpan());

        private static float ParseSingle(ReadOnlySpan<char> value)
        {
            var token = value.Trim();
            if (token.SequenceEqual("-1.#IND00"))
                return BitConverter.UInt32BitsToSingle(0xFFC0_0000);
            if (!token.StartsWith(NaNPrefix, StringComparison.Ordinal))
                return float.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);

            var payload = token[NaNPrefix.Length..];
            if (payload.Length == 8 &&
                uint.TryParse(payload, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits) &&
                (bits & 0x7F80_0000) == 0x7F80_0000 && (bits & 0x007F_FFFF) != 0)
                return BitConverter.UInt32BitsToSingle(bits);

            throw new FormatException($"Invalid Single NaN token '{value}'. Expected eight hex digits encoding a NaN after '{NaNPrefix}'.");
        }

        /// \brief Parses a binary32 token using the sampled clip and structured spline spelling rules.
        /// \returns The parsed value, or null when a nonfinite value uses a noncanonical spelling.
        /// \throws FormatException If the token cannot be parsed.
        internal static float? ParseStrictSingle(string value)
        {
            var token = value.AsSpan().Trim();
            float parsed = ParseSingle(token);
            if (float.IsFinite(parsed) || token.StartsWith(NaNPrefix, StringComparison.Ordinal) ||
                token.SequenceEqual("Infinity") || token.SequenceEqual("-Infinity"))
                return parsed;
            return null;
        }

        private static Half ParseHalf(string value)
            => ParseHalf(value.AsSpan());

        private static Half ParseHalf(ReadOnlySpan<char> value)
        {
            var token = value.Trim();
            if (!token.StartsWith(NaNPrefix, StringComparison.Ordinal))
                return Half.Parse(token, NumberStyles.Float, CultureInfo.InvariantCulture);

            var payload = token[NaNPrefix.Length..];
            if (payload.Length == 4 &&
                ushort.TryParse(payload, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits) &&
                (bits & 0x7C00) == 0x7C00 && (bits & 0x03FF) != 0)
                return BitConverter.UInt16BitsToHalf(bits);

            throw new FormatException($"Invalid Half NaN token '{value}'. Expected four hex digits encoding a NaN after '{NaNPrefix}'.");
        }

        private static readonly char[] SplitCharList = { '(', ')', ',', ' ', '\n', '\r', '\t' };

        /// \brief Reads a scalar tuple, flattening legacy grouping without validating component counts.
        private static T ReadScalarTuple<T>(XElement? parameter, Func<ReadOnlySpan<float>, T> create) where T : struct
        {
            if (parameter is null)
                return default;

            var tokens = parameter.Value.Split(SplitCharList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return create(tokens.Select(ParseSingle).ToArray());
        }

        public Vector4 ReadVector4(XElement element, string name) =>
            ReadScalarTuple(GetPropertyElement(element, name), CreateVector4);

        public Matrix4x4 ReadMatrix3(XElement element, string name) =>
            ReadScalarMatrix(element, name, CreateMatrix3, XMLMatrixWLayout.Matrix3);

        public Matrix4x4 ReadMatrix4(XElement element, string name) =>
            ReadScalarMatrix(element, name, CreateMatrix4);

        public Matrix4x4 ReadTransform(XElement element, string name) =>
            ReadScalarMatrix(element, name, CreateTransform, XMLMatrixWLayout.Transform);

        public Matrix4x4 ReadRotation(XElement element, string name) => ReadMatrix3(element, name);

        public Matrix4x4 ReadQSTransform(XElement element, string name) =>
            ReadScalarMatrix(element, name, CreateQSTransform, XMLMatrixWLayout.QSTransform);

        /// \brief Reads a scalar matrix and restores explicit W components when present.
        private static Matrix4x4 ReadScalarMatrix(XElement element, string name,
            Func<ReadOnlySpan<float>, Matrix4x4> create, ReadOnlySpan<int> wRows = default)
        {
            var parameter = GetPropertyElement(element, name);
            var matrix = ReadScalarTuple(parameter, create);
            if (parameter is null || wRows.IsEmpty)
                return matrix;

            var text = ReadMatrixWText(parameter, wRows.Length);
            if (text.IsEmpty)
                return matrix;

            var tokens = text.SplitAny(SplitCharList);
            return ApplyMatrixWComponents(matrix, wRows, text, ref tokens);
        }

        /// \brief Maps three XYZ rows, filling the unused components with zero.
        private static Matrix4x4 CreateMatrix3(ReadOnlySpan<float> components) =>
            new(components[0], components[1], components[2], 0,
                components[3], components[4], components[5], 0,
                components[6], components[7], components[8], 0,
                0, 0, 0, 0);

        private static Matrix4x4 CreateMatrix4(ReadOnlySpan<float> components) =>
            new(components[0], components[1], components[2], components[3],
                components[4], components[5], components[6], components[7],
                components[8], components[9], components[10], components[11],
                components[12], components[13], components[14], components[15]);

        /// \brief Maps four XYZ rows with the default affine W components.
        private static Matrix4x4 CreateTransform(ReadOnlySpan<float> components)
        {
            var w = HavokTransformW.Defaults;
            return new(components[0], components[1], components[2], w[0],
                components[3], components[4], components[5], w[1],
                components[6], components[7], components[8], w[2],
                components[9], components[10], components[11], w[3]);
        }

        /// \brief Maps translation, rotation, and scale, including the quaternion W in the rotation row.
        private static Matrix4x4 CreateQSTransform(ReadOnlySpan<float> components) =>
            new(components[0], components[1], components[2], 0,
                components[3], components[4], components[5], components[6],
                components[7], components[8], components[9], 0,
                0, 0, 0, 0);

        /// \brief Restores explicit W components, retaining tuple defaults for legacy XML.
        private static T ReadMatrixWComponents<T>(XElement parameter, T matrices, ReadOnlySpan<int> rows)
            where T : IList<Matrix4x4>
        {
            var text = ReadMatrixWText(parameter, matrices.Count * (long)rows.Length);
            if (text.IsEmpty)
                return matrices;

            var tokens = text.SplitAny(SplitCharList);
            for (int i = 0; i < matrices.Count; i++)
                matrices[i] = ApplyMatrixWComponents(matrices[i], rows, text, ref tokens);
            return matrices;
        }

        /// \brief Validates the total W component count before any W values are applied.
        private static ReadOnlySpan<char> ReadMatrixWText(XElement parameter, long expectedCount)
        {
            if (parameter.Attribute(XMLMatrixWLayout.AttributeName) is not { } attribute)
                return default;

            var text = attribute.Value.AsSpan();
            if (CountArrayTokens(text, SplitCharList) != expectedCount)
                throw new FormatException($"Invalid W component count for '{(string?)parameter.Attribute("name")}'.");
            return text;
        }

        /// \brief Consumes one matrix's W components from an input with a validated token count.
        private static Matrix4x4 ApplyMatrixWComponents(Matrix4x4 matrix, ReadOnlySpan<int> rows,
            ReadOnlySpan<char> text, ref MemoryExtensions.SpanSplitEnumerator<char> tokens)
        {
            int component = 0;
            while (component < rows.Length && TryReadArrayToken(text, ref tokens, out var token))
                matrix[rows[component++], XMLMatrixWLayout.WColumn] = ParseSingle(token);
            return matrix;
        }

        public Quaternion ReadQuaternion(XElement element, string name) =>
            ReadScalarTuple(GetPropertyElement(element, name), CreateQuaternion);

        /// \brief Reports malformed array content with the field name and source location.
        private static FormatException ArrayFormatError(XElement parameter, string name, string detail, Exception? inner = null)
        {
            var lineInfo = (IXmlLineInfo)parameter;
            string location = lineInfo.HasLineInfo() ? $" at line {lineInfo.LineNumber}" : "";
            return new FormatException($"Invalid XML array '{name}'{location}. {detail}", inner);
        }

        private static XElement? GetVariableArrayParameter(XElement element, string name)
        {
            var parameter = GetPropertyElement(element, name);
            if (parameter?.Attribute("type") is { } type && type.Value.StartsWith(XMLSerializer.FixedArrayTypePrefix, StringComparison.Ordinal))
                throw ArrayFormatError(parameter, name, $"Expected a variable-length array, found type '{type.Value}'.");

            return parameter;
        }

        private static string ReadArrayText(XElement parameter, string name)
        {
            if (parameter.HasElements)
                throw ArrayFormatError(parameter, name, "Expected text content.");

            return parameter.Value;
        }

        private static readonly char[] SplitSpaceList = { ' ', '\n', '\r', '\t' };

        /// \brief Reads the next nonempty, trimmed token from a split of the supplied text.
        private static bool TryReadArrayToken(ReadOnlySpan<char> text,
            scoped ref MemoryExtensions.SpanSplitEnumerator<char> tokens, out ReadOnlySpan<char> token)
        {
            while (tokens.MoveNext())
            {
                token = text[tokens.Current].Trim();
                if (!token.IsEmpty)
                    return true;
            }

            token = default;
            return false;
        }

        /// \brief Counts nonempty, trimmed tokens using the same separators as array parsing.
        private static int CountArrayTokens(ReadOnlySpan<char> text, ReadOnlySpan<char> separators)
        {
            int count = 0;
            var tokens = text.SplitAny(separators);
            while (TryReadArrayToken(text, ref tokens, out _))
                count++;
            return count;
        }

        private static IEnumerable<XElement> GetArrayElements(XElement parameter, string name, XName childName)
        {
            if (parameter.Nodes().Any(node => node is XElement child && child.Name != childName ||
                                              node is XText text && !string.IsNullOrWhiteSpace(text.Value)))
                throw ArrayFormatError(parameter, name, $"Expected only <{childName}> elements and whitespace.");

            return parameter.Elements(childName);
        }

        private static T ParseArrayToken<T>(XElement parameter, string name, ReadOnlySpan<char> token, Func<ReadOnlySpan<char>, T> parse)
        {
            try
            {
                return parse(token);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException)
            {
                throw ArrayFormatError(parameter, name, $"Invalid element value '{token}'.", ex);
            }
        }

        private static IList<T> ReadScalarArray<T>(XElement element, string name, Func<ReadOnlySpan<char>, T> parse)
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<T>();

            var text = ReadArrayText(parameter, name).AsSpan();
            var result = new List<T>();
            var tokens = text.SplitAny(SplitSpaceList);
            while (TryReadArrayToken(text, ref tokens, out var token))
                result.Add(ParseArrayToken(parameter, name, token, parse));
            return result;
        }

        /// \brief Counts actual tokens before filling private storage for an immutable scalar array.
        private static ImmutableArray<T> ReadImmutableScalarArray<T>(XElement? parameter, string name,
            Func<ReadOnlySpan<char>, T> parse)
        {
            if (parameter is null)
                return ImmutableArray<T>.Empty;

            var text = ReadArrayText(parameter, name).AsSpan();
            int count = CountArrayTokens(text, SplitSpaceList);
            if (count == 0)
                return ImmutableArray<T>.Empty;

            var storage = new T[count];
            int index = 0;
            var tokens = text.SplitAny(SplitSpaceList);
            while (TryReadArrayToken(text, ref tokens, out var token))
                storage[index++] = ParseArrayToken(parameter, name, token, parse);
            return ImmutableCollectionsMarshal.AsImmutableArray(storage);
        }

        /// \brief Reads string array entries, including explicit null elements.
        public IList<string?> ReadStringArray(XElement element, string name)
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<string?>();

            var entries = GetArrayElements(parameter, name, "hkcstring");
            // Legacy array entries always treated the marker character as text.
            return entries.Select(entry =>
            {
                if (entry.HasElements)
                    throw ArrayFormatError(parameter, name, "Expected text inside <hkcstring>.");

                return ReadStringValue(entry, allowLegacyMarker: false);
            }).ToList();
        }

        public IList<bool> ReadBooleanArray(XElement element, string name) => ReadScalarArray<bool>(element, name, bool.Parse);

        public IList<byte> ReadByteArray(XElement element, string name) => ReadScalarArray<byte>(element, name, ParseInteger<byte>);

        /// \brief Requires and replays a complete structured spline payload.
        internal ImmutableArray<byte> ReadSplineData(XElement element, SplineRecordLayout layout)
        {
            var dataParameters = element.Elements("hkparam")
                .Where(candidate => (string?)candidate.Attribute("name") == "data").ToArray();
            if (dataParameters is not [var parameter])
                throw ArrayFormatError(element, "data", "Expected exactly one spline 'data' parameter.");
            if (!parameter.HasElements)
                throw ArrayFormatError(parameter, "data", "Expected a version 1 splineBlocks element.");

            foreach (string field in new[] { "type", "duration", "numberOfTransformTracks", "numberOfFloatTracks", "numFrames",
                "numBlocks", "maxFramesPerBlock", "maskAndQuantizationSize", "blockDuration", "blockInverseDuration",
                "frameDuration", "blockOffsets", "floatBlockOffsets", "transformOffsets", "floatOffsets", "endian" })
            {
                var fields = element.Elements("hkparam").Where(candidate => (string?)candidate.Attribute("name") == field);
                using var matches = fields.GetEnumerator();
                if (!matches.MoveNext() || matches.Current.HasElements || matches.MoveNext())
                    throw new FormatException($"Structured spline XML requires exactly one text parameter '{field}'.");
            }

            return SplineTransformCodec.PackRecords(SplineRecordXml.Read(parameter, layout)).ToImmutableArray();
        }

        public IList<sbyte> ReadSByteArray(XElement element, string name) => ReadScalarArray<sbyte>(element, name, ParseInteger<sbyte>);

        public IList<ushort> ReadUInt16Array(XElement element, string name) => ReadScalarArray<ushort>(element, name, ParseInteger<ushort>);

        public IList<short> ReadInt16Array(XElement element, string name) => ReadScalarArray<short>(element, name, ParseInteger<short>);

        public IList<uint> ReadUInt32Array(XElement element, string name) => ReadScalarArray<uint>(element, name, ParseInteger<uint>);

        internal ImmutableArray<uint> ReadImmutableUInt32Array(XElement element, string name) =>
            ReadImmutableScalarArray<uint>(GetVariableArrayParameter(element, name), name, ParseInteger<uint>);

        public IList<int> ReadInt32Array(XElement element, string name) => ReadScalarArray<int>(element, name, ParseInteger<int>);

        public IList<ulong> ReadUInt64Array(XElement element, string name) => ReadScalarArray<ulong>(element, name, ParseInteger<ulong>);

        public IList<long> ReadInt64Array(XElement element, string name) => ReadScalarArray<long>(element, name, ParseInteger<long>);

        public IList<Half> ReadHalfArray(XElement element, string name) => ReadScalarArray<Half>(element, name, ParseHalf);

        public IList<float> ReadSingleArray(XElement element, string name) => ReadScalarArray<float>(element, name, ParseSingle);

        /// \brief Reads typed elements from parenthesized tuples or a legacy flat list of components.
        /// \details Fixed arrays validate shape and count before writing any slots in the destination.
        private static IList<T> ReadArrayTuples<T>(XElement parameter, string name, ReadOnlySpan<int> tupleWidths,
            Func<ReadOnlySpan<float>, T> create, int? fixedLength = null, T[]? destination = null)
        {
            int elementWidth = 0;
            foreach (int tupleWidth in tupleWidths)
                elementWidth += tupleWidth;

            var text = ReadArrayText(parameter, name).AsSpan();
            bool parenthesized = text.ContainsAny('(', ')');
            int count = 0;
            if (!parenthesized)
            {
                int componentCount = CountArrayTokens(text, SplitCharList);
                if (componentCount % elementWidth != 0)
                    throw ArrayFormatError(parameter, name, $"Expected complete elements of {elementWidth} components, found {componentCount} components.");
                count = componentCount / elementWidth;
            }
            else if (fixedLength.HasValue)
            {
                var remaining = text.TrimStart(" \r\n\t,");
                while (!remaining.IsEmpty)
                    remaining = ReadTupleElement(parameter, name, remaining, tupleWidths, ++count);
            }

            IList<T> items;
            if (fixedLength is int length)
            {
                ValidateFixedArrayCount(parameter, name, count, length);
                items = destination ?? new T[length];
            }
            else
            {
                items = new List<T>(count);
            }

            Span<float> components = stackalloc float[elementWidth];
            int index = 0;
            if (parenthesized)
            {
                var remaining = text.TrimStart(" \r\n\t,");
                while (!remaining.IsEmpty)
                {
                    remaining = ReadTupleElement(parameter, name, remaining, tupleWidths, index + 1, components);
                    AppendElement(create(components));
                }
            }
            else
            {
                int component = 0;
                var tokens = text.SplitAny(SplitCharList);
                while (TryReadArrayToken(text, ref tokens, out var token))
                {
                    components[component++] = ParseArrayToken<float>(parameter, name, token, ParseSingle);
                    if (component == elementWidth)
                    {
                        AppendElement(create(components));
                        component = 0;
                    }
                }
            }
            return items;

            void AppendElement(T item)
            {
                if (fixedLength.HasValue)
                    items[index] = item;
                else
                    items.Add(item);
                index++;
            }
        }

        /// \brief Reads the parenthesized tuples of one element, or validates their shape when components is empty.
        private static ReadOnlySpan<char> ReadTupleElement(XElement parameter, string name, ReadOnlySpan<char> remaining,
            scoped ReadOnlySpan<int> tupleWidths, int elementNumber, scoped Span<float> components = default)
        {
            int component = 0;
            foreach (int tupleWidth in tupleWidths)
            {
                int end = remaining.IndexOf(')');
                if (end < 1 || remaining[0] != '(' || remaining[1..end].Contains('('))
                    throw ArrayFormatError(parameter, name, $"Expected a parenthesized tuple of {tupleWidth} components in element {elementNumber}.");

                var tuple = remaining[1..end];
                int count = CountArrayTokens(tuple, SplitCharList);
                if (count != tupleWidth)
                    throw ArrayFormatError(parameter, name, $"Expected a tuple of {tupleWidth} components in element {elementNumber}, found {count}.");

                if (!components.IsEmpty)
                {
                    var tokens = tuple.SplitAny(SplitCharList);
                    while (TryReadArrayToken(tuple, ref tokens, out var token))
                        components[component++] = ParseArrayToken<float>(parameter, name, token, ParseSingle);
                }

                remaining = remaining[(end + 1)..].TrimStart(" \r\n\t,");
            }
            return remaining;
        }

        public IList<Vector4> ReadVector4Array(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Vector4>();

            return ReadArrayTuples(ele, name, [4], CreateVector4);
        }

        public IList<Matrix4x4> ReadMatrix3Array(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            var matrices = ReadArrayTuples(ele, name, [3, 3, 3], CreateMatrix3);
            return ReadMatrixWComponents(ele, matrices, XMLMatrixWLayout.Matrix3);
        }

        public IList<Matrix4x4> ReadMatrix4Array(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            return ReadArrayTuples(ele, name, [4, 4, 4, 4], CreateMatrix4);
        }

        public IList<Matrix4x4> ReadTransformArray(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            var matrices = ReadArrayTuples(ele, name, [3, 3, 3, 3], CreateTransform);
            return ReadMatrixWComponents(ele, matrices, XMLMatrixWLayout.Transform);
        }

        public IList<Matrix4x4> ReadRotationArray(XElement element, string name)
        {
            return ReadMatrix3Array(element, name);
        }

        public IList<Matrix4x4> ReadQSTransformArray(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele == null)
                return Array.Empty<Matrix4x4>();

            var matrices = ReadArrayTuples(ele, name, [3, 4, 3], CreateQSTransform);
            return ReadMatrixWComponents(ele, matrices, XMLMatrixWLayout.QSTransform);
        }

        public IList<Quaternion> ReadQuaternionArray(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele == null)
                return Array.Empty<Quaternion>();

            return ReadArrayTuples(ele, name, [4], CreateQuaternion);
        }

        private static Vector4 CreateVector4(ReadOnlySpan<float> components) =>
            new(components[0], components[1], components[2], components[3]);

        private static Quaternion CreateQuaternion(ReadOnlySpan<float> components) =>
            new(components[0], components[1], components[2], components[3]);

        public TValue ReadFlag<TEnum, TValue>(XElement element, string name) where TEnum : Enum where TValue : IBinaryInteger<TValue> =>
            ReadOptionalScalar(element, name, TValue.Zero, FlagUtils.ToFlagValue<TEnum, TValue>);

        public TValue ReadEnum<TEnum, TValue>(XElement element, string name) where TEnum : Enum where TValue : IBinaryInteger<TValue> =>
            ReadOptionalScalar(element, name, TValue.Zero, FlagUtils.ToEnumValue<TEnum, TValue>);

        #region C Style Array

        /// \brief Returns a required fixed-length field after checking its type.
        private static XElement GetRequiredFixedArrayParameter(XElement element, string name, int length)
            => GetFixedArrayParameter(element, name, length, allowOmitted: false)!;

        /// \brief Checks a fixed-length field's type before reading its values.
        private static XElement? GetFixedArrayParameter(XElement element, string name, int length, bool allowOmitted)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            var parameter = GetPropertyElement(element, name);
            string expectedType = XMLSerializer.FixedArrayTypeName(length);
            if (parameter is null)
            {
                if (allowOmitted)
                    return null;
                throw ArrayFormatError(element, name, $"Missing required field of type {expectedType}.");
            }

            string? actualType = (string?)parameter.Attribute("type");
            if (!string.Equals(actualType, expectedType, StringComparison.Ordinal))
                throw ArrayFormatError(parameter, name, $"Expected type '{expectedType}', found '{actualType ?? "<missing>"}'.");
            return parameter;
        }

        /// \brief Checks the parsed slot count against the binary layout.
        private static void ValidateFixedArrayCount(XElement parameter, string name, int actualCount, int length)
        {
            if (actualCount != length)
                throw ArrayFormatError(parameter, name, $"Expected {length} elements, found {actualCount}.");
        }

        private static T[] ClearFixedArray<T>(int length, T[]? destination)
        {
            if (destination is null)
                return new T[length];
            Array.Clear(destination);
            return destination;
        }

        /// \brief Validates the fixed scalar count before decoding each token into its destination slot.
        private static T[] ReadFixedScalarArray<T>(XElement element, string name, int length,
            Func<ReadOnlySpan<char>, T> parse, T[]? destination = null, bool allowOmitted = false)
        {
            var parameter = GetFixedArrayParameter(element, name, length, allowOmitted);
            if (parameter is null)
                return ClearFixedArray(length, destination);

            var text = ReadArrayText(parameter, name).AsSpan();
            ValidateFixedArrayCount(parameter, name, CountArrayTokens(text, SplitSpaceList), length);

            destination ??= new T[length];
            int index = 0;
            var tokens = text.SplitAny(SplitSpaceList);
            while (TryReadArrayToken(text, ref tokens, out var token))
                destination[index++] = ParseArrayToken(parameter, name, token, parse);
            return destination;
        }

        /// \brief Reads into the supplied fixed array or allocates one of the required length.
        private static T[] ReadFixedArrayTuples<T>(XElement parameter, string name, int length, ReadOnlySpan<int> tupleWidths,
            Func<ReadOnlySpan<float>, T> create, T[]? destination = null) =>
            (T[])ReadArrayTuples(parameter, name, tupleWidths, create, length, destination);

        public bool[] ReadBooleanCStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<bool>(element, name, length, bool.Parse);

        internal void ReadBooleanCStyleArray(XElement element, string name, bool[] destination, bool allowOmitted = false)
            => ReadFixedScalarArray(element, name, destination.Length, bool.Parse, destination, allowOmitted);

        public byte[] ReadByteCStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<byte>(element, name, length, ParseInteger<byte>);

        internal void ReadByteCStyleArray(XElement element, string name, byte[] destination)
            => ReadFixedScalarArray(element, name, destination.Length, ParseInteger<byte>, destination);

        public sbyte[] ReadSByteCStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<sbyte>(element, name, length, ParseInteger<sbyte>);

        public ushort[] ReadUInt16CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<ushort>(element, name, length, ParseInteger<ushort>);

        internal void ReadUInt16CStyleArray(XElement element, string name, ushort[] destination)
            => ReadFixedScalarArray(element, name, destination.Length, ParseInteger<ushort>, destination);

        public short[] ReadInt16CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<short>(element, name, length, ParseInteger<short>);

        internal void ReadInt16CStyleArray(XElement element, string name, short[] destination)
            => ReadFixedScalarArray(element, name, destination.Length, ParseInteger<short>, destination);

        public uint[] ReadUInt32CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<uint>(element, name, length, ParseInteger<uint>);

        internal void ReadUInt32CStyleArray(XElement element, string name, uint[] destination, bool allowOmitted = false)
            => ReadFixedScalarArray(element, name, destination.Length, ParseInteger<uint>, destination, allowOmitted);

        public int[] ReadInt32CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<int>(element, name, length, ParseInteger<int>);

        internal void ReadInt32CStyleArray(XElement element, string name, int[] destination)
            => ReadFixedScalarArray(element, name, destination.Length, ParseInteger<int>, destination);

        public ulong[] ReadUInt64CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<ulong>(element, name, length, ParseInteger<ulong>);

        public long[] ReadInt64CStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<long>(element, name, length, ParseInteger<long>);

        public Half[] ReadHalfCStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<Half>(element, name, length, ParseHalf);

        internal void ReadHalfCStyleArray(XElement element, string name, Half[] destination)
            => ReadFixedScalarArray(element, name, destination.Length, ParseHalf, destination);

        public float[] ReadSingleCStyleArray(XElement element, string name, short length)
            => ReadFixedScalarArray<float>(element, name, length, ParseSingle);

        public Vector4[] ReadVector4CStyleArray(XElement element, string name, short length)
            => ReadFixedVectorArray(element, name, length, null);

        internal void ReadVector4CStyleArray(XElement element, string name, Vector4[] destination)
            => ReadFixedVectorArray(element, name, destination.Length, destination);

        private static Vector4[] ReadFixedVectorArray(XElement element, string name, int length, Vector4[]? destination)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            return ReadFixedArrayTuples(parameter, name, length, [4], CreateVector4, destination);
        }

        public Matrix4x4[] ReadMatrix3CStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 3, 3], CreateMatrix3);
            return ReadMatrixWComponents(parameter, matrices, XMLMatrixWLayout.Matrix3);
        }

        public Matrix4x4[] ReadMatrix4CStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            return ReadFixedArrayTuples(parameter, name, length, [4, 4, 4, 4], CreateMatrix4);
        }

        public Matrix4x4[] ReadTransformCStyleArray(XElement element, string name, short length)
            => ReadFixedTransformArray(element, name, length, null);

        internal void ReadTransformCStyleArray(XElement element, string name, Matrix4x4[] destination)
            => ReadFixedTransformArray(element, name, destination.Length, destination);

        private static Matrix4x4[] ReadFixedTransformArray(XElement element, string name, int length, Matrix4x4[]? destination)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 3, 3, 3], CreateTransform, destination);
            return ReadMatrixWComponents(parameter, matrices, XMLMatrixWLayout.Transform);
        }

        public Matrix4x4[] ReadRotationCStyleArray(XElement element, string name, short length)
            => ReadMatrix3CStyleArray(element, name, length);

        public Matrix4x4[] ReadQSTransformCStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 4, 3], CreateQSTransform);
            return ReadMatrixWComponents(parameter, matrices, XMLMatrixWLayout.QSTransform);
        }

        public Quaternion[] ReadQuaternionCStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            return ReadFixedArrayTuples(parameter, name, length, [4], CreateQuaternion);
        }

        #endregion
    }
}
