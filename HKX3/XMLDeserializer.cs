using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace HKX3
{
    public class XMLDeserializer
    {
        /// \brief The XML document is available after a document has been loaded.
        public XDocument? _xdoc;

        private sealed class ReadOperation(bool trackReferences)
        {
            public readonly Dictionary<string, IHavokObject> Objects = new();
            public readonly Dictionary<string, XElement> Definitions = new();
            public readonly Dictionary<Guid, string> UuidDefinitionNames = new();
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
                var section = IndexDefinitions(operation, packfile, (stream as FileStream)?.Name);
                return DeserializeObjects(operation, packfile, section).Root;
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
                var (layout, restoredHeader) = PackFileLayoutXml.Read(packfile, xmlHeader);
                var dataSection = IndexDefinitions(operation, packfile, inputPath ?? (stream as FileStream)?.Name);
                var (root, section) = DeserializeObjects(operation, packfile, dataSection);
                return CreatePackFile(operation, restoredHeader, root, section, layout);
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

        /// \brief Links every standalone definition before changing its ID and references in the source document.
        internal XDocument NormalizeObjectIds(Stream stream) =>
            WithReadOperation(operation =>
            {
                var packfile = LoadPackfile(stream);
                var header = ReadHeader(packfile, HKXHeader.SkyrimSE());
                var dataSection = IndexDefinitions(operation, packfile, (stream as FileStream)?.Name, allowLegacyNames: true);
                var (root, section) = DeserializeObjects(operation, packfile, dataSection);
                var packFile = CreatePackFile(operation, header, root, section);
                var replacements = new Dictionary<string, string>();
                foreach (var (name, instance) in operation.Objects)
                {
                    string id = packFile.GetObjectId(instance);
                    if (name == id) continue;

                    replacements.Add(name, id);
                    RequireAttribute(operation.Definitions[name], "name").Value = id;
                }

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
            // Install imported UUIDs before allocating UUIDs for linked legacy definitions.
            foreach (string name in operation.UuidDefinitionNames.Values)
                packFile.SetObjectId(operation.Objects[name], name);
            foreach (var instance in definitions.Values)
                packFile.GetObjectId(instance);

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

        private (IHavokObject Root, XElement Section) DeserializeObjects(ReadOperation operation, XElement packfile,
            XElement? dataSection)
        {
            if (dataSection is null)
                throw new FormatException("HKX XML is missing an <hksection> element.");

            var rootName = (string?)packfile.Attribute("toplevelobject")
                ?? operation.Definitions.FirstOrDefault(item => (string?)item.Value.Attribute("class") == "hkRootLevelContainer").Key;
            if (rootName is null)
                throw new FormatException("XML has no toplevelobject or hkRootLevelContainer definition.");

            return (ReadDefinition<IHavokObject>(rootName, dataSection, "toplevelobject"), dataSection);
        }

        /// \brief Collects collisions across all standalone definitions before linking any object references.
        private static XElement? IndexDefinitions(ReadOperation operation, XElement packfile, string? inputPath,
            bool allowLegacyNames = false)
        {
            var dataSection = packfile.Elements("hksection").FirstOrDefault(section => (string?)section.Attribute("name") == "__data__")
                ?? packfile.Element("hksection");
            if (dataSection is null)
                return null;

            var firstOccurrences = new Dictionary<Guid, XElement>();
            var collisions = new Dictionary<Guid, List<XElement>>();
            var errors = new List<string>();
            foreach (var element in packfile.Elements("hksection").Elements("hkobject"))
            {
                string? name = (string?)element.Attribute("name");
                bool tracked = element.Parent == dataSection;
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

                if (tracked && name is not null)
                    operation.Definitions.TryAdd(name, element);
            }

            foreach (var (uuid, occurrences) in collisions)
            {
                errors.Add($"Duplicate UUID 'urn:uuid:{uuid:D}' appears in these definitions.");
                foreach (var element in occurrences)
                    errors.Add($"  '{(string?)element.Attribute("name")}' at {DescribeDefinition(element)}.");
            }

            if (errors.Count != 0)
            {
                string source = inputPath is null ? "HKX XML" : $"HKX XML '{inputPath}'";
                throw new FormatException($"{source} has invalid object IDs.{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
            }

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
            var ele = GetPropertyElement(element, name)?.Element("hkobject");

            var ret = new T();
            if (ele != null)
            {
                ret.ReadXML(this, ele);
            }

            return ret;
        }

        public IList<T> ReadClassArray<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<T>();

            var entries = ReadArrayElements(parameter, name, "hkobject");
            var result = new List<T>(entries.Length);
            foreach (var entry in entries)
            {
                var cls = new T();
                cls.ReadXML(this, entry);
                result.Add(cls);
            }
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
            {
                var cls = new T();
                cls.ReadXML(this, item);
                destination[index++] = cls;
            }
            return destination;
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

            var refNames = ReadArrayTokens(parameter, name);
            _operation?.ReferenceParameters?.TryAdd(parameter, false);
            var result = new List<T?>(refNames.Length);
            foreach (var refName in refNames)
                result.Add(refName == "null" ? default : ReadDefinition<T>(refName, parameter, name));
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
            foreach (var range in text.SplitAny(SplitSpaceList))
            {
                var token = text[range].Trim();
                if (!token.IsEmpty)
                    destination[index++] = token.SequenceEqual("null") ? default : ReadDefinition<T>(token.ToString(), parameter, name);
            }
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
            foreach (var range in text.SplitAny(ReadOnlySpan<char>.Empty))
            {
                var token = text[range];
                if (token.IsEmpty)
                    continue;
                if (token.Length != 2 || !byte.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte value))
                    throw ArrayFormatError(parameter, name, $"Invalid hexadecimal byte '{token}' at index {index}.");
                destination[index++] = value;
            }

            return destination;
        }

        public bool ReadBoolean(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return false;
            return bool.Parse(ele.Value);
        }

        /// \brief Parses invariant decimal integers, accepting the Unicode minus sign emitted by older exports.
        private static T ParseInteger<T>(string text) where T : IBinaryInteger<T>
            => ParseInteger<T>(text.AsSpan());

        private static T ParseInteger<T>(ReadOnlySpan<char> text) where T : IBinaryInteger<T>
        {
            if (text.Contains('\u2212'))
                return T.Parse(text.ToString().Replace('\u2212', '-'), NumberStyles.Integer, CultureInfo.InvariantCulture);

            return T.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        public byte ReadByte(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<byte>(ele.Value);
        }

        public sbyte ReadSByte(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<sbyte>(ele.Value);
        }

        public short ReadInt16(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<short>(ele.Value);
        }

        public ushort ReadUInt16(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<ushort>(ele.Value);
        }

        public uint ReadUInt32(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<uint>(ele.Value);
        }

        public int ReadInt32(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<int>(ele.Value);
        }

        public ulong ReadUInt64(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<ulong>(ele.Value);
        }

        public long ReadInt64(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null) return 0;
            return ParseInteger<long>(ele.Value);
        }

        public Half ReadHalf(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new Half();
            return ParseHalf(ele.Value);
        }

        public float ReadSingle(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new float();
            return ParseSingle(ele.Value);
        }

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
        private static IEnumerable<string> Normalize(string str)
        {
            return str.Split(SplitCharList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        public Vector4 ReadVector4(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new Vector4();

            var vec = Normalize(ele.Value).Select(ParseSingle).ToArray();
            return new Vector4(vec[0], vec[1], vec[2], vec[3]);
        }

        public Matrix4x4 ReadMatrix3(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new Matrix4x4();

            var mat3 = Normalize(ele.Value).Select(ParseSingle).ToArray();
            var matrix = new Matrix4x4(mat3[0], mat3[1], mat3[2], 0,
                                       mat3[3], mat3[4], mat3[5], 0,
                                       mat3[6], mat3[7], mat3[8], 0,
                                       0, 0, 0, 0);
            return ReadMatrixWComponents(ele, new[] { matrix }, false)[0];
        }

        public Matrix4x4 ReadMatrix4(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new Matrix4x4();

            var mat4 = Normalize(ele.Value).Select(ParseSingle).ToArray();
            return new Matrix4x4(mat4[0], mat4[1], mat4[2], mat4[3],
                                 mat4[4], mat4[5], mat4[6], mat4[7],
                                 mat4[8], mat4[9], mat4[10], mat4[11],
                                 mat4[12], mat4[13], mat4[14], mat4[15]);
        }

        public Matrix4x4 ReadTransform(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return new Matrix4x4();

            var trans = Normalize(ele.Value).Select(ParseSingle).ToArray();
            var matrix = new Matrix4x4(trans[0], trans[1], trans[2], 0,
                                       trans[3], trans[4], trans[5], 0,
                                       trans[6], trans[7], trans[8], 0,
                                       trans[9], trans[10], trans[11], 1);
            return ReadMatrixWComponents(ele, new[] { matrix }, hasRotationW: false, includeTranslationW: true)[0];
        }

        public Matrix4x4 ReadRotation(XElement element, string name)
        {
            return ReadMatrix3(element, name);
        }

        public Matrix4x4 ReadQSTransform(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele == null)
                return new Matrix4x4();

            var qs = Normalize(ele.Value).Select(ParseSingle).ToArray();
            var matrix = new Matrix4x4(qs[0], qs[1], qs[2], 0,
                                       qs[3], qs[4], qs[5], qs[6],
                                       qs[7], qs[8], qs[9], 0,
                                       0, 0, 0, 0);
            return ReadMatrixWComponents(ele, new[] { matrix }, true)[0];
        }

        /// \brief Restores explicit W components, retaining tuple defaults for legacy XML.
        private static T ReadMatrixWComponents<T>(XElement parameter, T matrices, bool hasRotationW,
            bool includeTranslationW = false) where T : IList<Matrix4x4>
        {
            if (parameter.Attribute(XMLSerializer.MatrixWComponentsAttribute) is not { } attribute)
                return matrices;

            int componentsPerMatrix = includeTranslationW ? 4 : hasRotationW ? 2 : 3;
            var text = attribute.Value.AsSpan();
            if (CountArrayTokens(text, SplitCharList) != matrices.Count * (long)componentsPerMatrix)
                throw new FormatException($"Invalid W component count for '{(string?)parameter.Attribute("name")}'.");

            Span<float> components = stackalloc float[4];
            int component = 0;
            int index = 0;
            foreach (var range in text.SplitAny(SplitCharList))
            {
                var token = text[range].Trim();
                if (token.IsEmpty)
                    continue;
                components[component++] = ParseSingle(token);
                if (component != componentsPerMatrix)
                    continue;

                var matrix = matrices[index];
                int next = 0;
                matrix.M14 = components[next++];
                if (componentsPerMatrix != 2)
                    matrix.M24 = components[next++];
                matrix.M34 = components[next++];
                if (includeTranslationW)
                    matrix.M44 = components[next++];
                matrices[index++] = matrix;
                component = 0;
            }

            return matrices;
        }

        public Quaternion ReadQuaternion(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele == null) return new Quaternion();
            var quant = Normalize(ele.Value).Select(ParseSingle).ToArray();
            return new Quaternion(quant[0], quant[1], quant[2], quant[3]);
        }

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

        private static string[] ReadArrayTokens(XElement parameter, string name) =>
            ReadArrayText(parameter, name).Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        /// \brief Counts nonempty, trimmed tokens using the same separators as array parsing.
        private static int CountArrayTokens(ReadOnlySpan<char> text, ReadOnlySpan<char> separators)
        {
            int count = 0;
            foreach (var range in text.SplitAny(separators))
                if (!text[range].Trim().IsEmpty)
                    count++;
            return count;
        }

        private static XElement[] ReadArrayElements(XElement parameter, string name, XName childName) =>
            GetArrayElements(parameter, name, childName).ToArray();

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

            var tokens = ReadArrayTokens(parameter, name);
            return tokens.Select(token => ParseArrayToken(parameter, name, token, parse)).ToList();
        }

        /// \brief Reads string array entries, including explicit null elements.
        public IList<string?> ReadStringArray(XElement element, string name)
        {
            var parameter = GetVariableArrayParameter(element, name);
            if (parameter is null)
                return Array.Empty<string?>();

            var entries = ReadArrayElements(parameter, name, "hkcstring");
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

        public IList<sbyte> ReadSByteArray(XElement element, string name) => ReadScalarArray<sbyte>(element, name, ParseInteger<sbyte>);

        public IList<ushort> ReadUInt16Array(XElement element, string name) => ReadScalarArray<ushort>(element, name, ParseInteger<ushort>);

        public IList<short> ReadInt16Array(XElement element, string name) => ReadScalarArray<short>(element, name, ParseInteger<short>);

        public IList<uint> ReadUInt32Array(XElement element, string name) => ReadScalarArray<uint>(element, name, ParseInteger<uint>);

        public IList<int> ReadInt32Array(XElement element, string name) => ReadScalarArray<int>(element, name, ParseInteger<int>);

        public IList<ulong> ReadUInt64Array(XElement element, string name) => ReadScalarArray<ulong>(element, name, ParseInteger<ulong>);

        public IList<long> ReadInt64Array(XElement element, string name) => ReadScalarArray<long>(element, name, ParseInteger<long>);

        public IList<Half> ReadHalfArray(XElement element, string name) => ReadScalarArray<Half>(element, name, ParseHalf);

        public IList<float> ReadSingleArray(XElement element, string name) => ReadScalarArray<float>(element, name, ParseSingle);

        /// \brief Groups components into complete elements while retaining explicitly written tuple boundaries.
        private static List<float[]> ReadArrayTuples(XElement parameter, string name, params int[] tupleWidths)
        {
            string text = ReadArrayText(parameter, name);
            int elementWidth = tupleWidths.Sum();
            if (!text.Contains('(') && !text.Contains(')'))
            {
                // Older input can spell tuple arrays as a flat list of components.
                var tokens = Normalize(text).ToArray();
                if (tokens.Length % elementWidth != 0)
                    throw ArrayFormatError(parameter, name, $"Expected complete elements of {elementWidth} components, found {tokens.Length} components.");

                return tokens.Chunk(elementWidth)
                    .Select(tuple => tuple.Select(token => ParseArrayToken(parameter, name, token, ParseSingle)).ToArray())
                    .ToList();
            }

            var items = new List<float[]>();
            var remaining = text.AsSpan().TrimStart(" \r\n\t,");
            while (!remaining.IsEmpty)
            {
                var item = new float[elementWidth];
                remaining = ReadTupleElement(parameter, name, remaining, tupleWidths, items.Count + 1, item);
                items.Add(item);
            }

            return items;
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
                    foreach (var range in tuple.SplitAny(SplitCharList))
                    {
                        var token = tuple[range].Trim();
                        if (!token.IsEmpty)
                            components[component++] = ParseArrayToken<float>(parameter, name, token, ParseSingle);
                    }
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

            var vec4Arr = ReadArrayTuples(ele, name, 4);
            return vec4Arr.Select(vec => new Vector4(vec[0], vec[1], vec[2], vec[3]))
                          .ToList();
        }

        public IList<Matrix4x4> ReadMatrix3Array(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            var mat3Arr = ReadArrayTuples(ele, name, 3, 3, 3);
            var matrices = mat3Arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], 0,
                                                       vec[3], vec[4], vec[5], 0,
                                                       vec[6], vec[7], vec[8], 0,
                                                       0, 0, 0, 0)).ToList();
            return ReadMatrixWComponents(ele, matrices, false);
        }

        public IList<Matrix4x4> ReadMatrix4Array(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            var mat4Arr = ReadArrayTuples(ele, name, 4, 4, 4, 4);
            return mat4Arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], vec[3],
                                                       vec[4], vec[5], vec[6], vec[7],
                                                       vec[8], vec[9], vec[10], vec[11],
                                                       vec[12], vec[13], vec[14], vec[15])).ToList();
        }

        public IList<Matrix4x4> ReadTransformArray(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            var transArr = ReadArrayTuples(ele, name, 3, 3, 3, 3);
            var matrices = transArr.Select(trans => new Matrix4x4(trans[0], trans[1], trans[2], 0,
                                                          trans[3], trans[4], trans[5], 0,
                                                          trans[6], trans[7], trans[8], 0,
                                                          trans[9], trans[10], trans[11], 1)).ToList();
            return ReadMatrixWComponents(ele, matrices, hasRotationW: false, includeTranslationW: true);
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

            var qsArr = ReadArrayTuples(ele, name, 3, 4, 3);
            var matrices = qsArr.Select(qs => new Matrix4x4(qs[0], qs[1], qs[2], 0,
                                                    qs[3], qs[4], qs[5], qs[6],
                                                    qs[7], qs[8], qs[9], 0,
                                                    0, 0, 0, 0)).ToList();
            return ReadMatrixWComponents(ele, matrices, true);
        }

        public IList<Quaternion> ReadQuaternionArray(XElement element, string name)
        {
            var ele = GetVariableArrayParameter(element, name);
            if (ele == null)
                return Array.Empty<Quaternion>();

            var quantArr = ReadArrayTuples(ele, name, 4);
            return quantArr.Select(quant => new Quaternion(quant[0], quant[1], quant[2], quant[3])).ToList();
        }

        public TValue ReadFlag<TEnum, TValue>(XElement element, string name) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return TValue.Zero;
            return ele.Value.Split("|", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToFlagValue<TEnum, TValue>();
        }

        public TValue ReadEnum<TEnum, TValue>(XElement element, string name) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return TValue.Zero;
            return ele.Value.ToEnumValue<TEnum, TValue>();
        }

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
            foreach (var range in text.SplitAny(SplitSpaceList))
            {
                var token = text[range].Trim();
                if (!token.IsEmpty)
                    destination[index++] = ParseArrayToken(parameter, name, token, parse);
            }
            return destination;
        }

        /// \brief Validates tuple boundaries and decodes each element using scratch space for one tuple group.
        private static T[] ReadFixedArrayTuples<T>(XElement parameter, string name, int length, ReadOnlySpan<int> tupleWidths,
            Func<ReadOnlySpan<float>, T> create, T[]? destination = null)
        {
            int elementWidth = 0;
            foreach (int tupleWidth in tupleWidths)
                elementWidth += tupleWidth;
            Span<float> components = stackalloc float[elementWidth];

            var text = ReadArrayText(parameter, name).AsSpan();
            if (!text.ContainsAny('(', ')'))
            {
                int componentCount = CountArrayTokens(text, SplitCharList);
                if (componentCount % elementWidth != 0)
                    throw ArrayFormatError(parameter, name, $"Expected complete elements of {elementWidth} components, found {componentCount} components.");
                ValidateFixedArrayCount(parameter, name, componentCount / elementWidth, length);

                destination ??= new T[length];
                int component = 0;
                int index = 0;
                foreach (var range in text.SplitAny(SplitCharList))
                {
                    var token = text[range].Trim();
                    if (token.IsEmpty)
                        continue;
                    components[component++] = ParseArrayToken<float>(parameter, name, token, ParseSingle);
                    if (component == elementWidth)
                    {
                        destination[index++] = create(components);
                        component = 0;
                    }
                }
                return destination;
            }

            var remaining = text.TrimStart(" \r\n\t,");
            int count = 0;
            while (!remaining.IsEmpty)
                remaining = ReadTupleElement(parameter, name, remaining, tupleWidths, ++count);
            ValidateFixedArrayCount(parameter, name, count, length);

            destination ??= new T[length];
            remaining = text.TrimStart(" \r\n\t,");
            for (int index = 0; index < length; index++)
            {
                remaining = ReadTupleElement(parameter, name, remaining, tupleWidths, index + 1, components);
                destination[index] = create(components);
            }
            return destination;
        }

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
            return ReadFixedArrayTuples(parameter, name, length, [4],
                static values => new Vector4(values[0], values[1], values[2], values[3]), destination);
        }

        public Matrix4x4[] ReadMatrix3CStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 3, 3],
                static values => new Matrix4x4(values[0], values[1], values[2], 0,
                                               values[3], values[4], values[5], 0,
                                               values[6], values[7], values[8], 0,
                                               0, 0, 0, 0));
            return ReadMatrixWComponents(parameter, matrices, false);
        }

        public Matrix4x4[] ReadMatrix4CStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            return ReadFixedArrayTuples(parameter, name, length, [4, 4, 4, 4],
                static values => new Matrix4x4(values[0], values[1], values[2], values[3],
                                               values[4], values[5], values[6], values[7],
                                               values[8], values[9], values[10], values[11],
                                               values[12], values[13], values[14], values[15]));
        }

        public Matrix4x4[] ReadTransformCStyleArray(XElement element, string name, short length)
            => ReadFixedTransformArray(element, name, length, null);

        internal void ReadTransformCStyleArray(XElement element, string name, Matrix4x4[] destination)
            => ReadFixedTransformArray(element, name, destination.Length, destination);

        private static Matrix4x4[] ReadFixedTransformArray(XElement element, string name, int length, Matrix4x4[]? destination)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 3, 3, 3],
                static values => new Matrix4x4(values[0], values[1], values[2], 0,
                                               values[3], values[4], values[5], 0,
                                               values[6], values[7], values[8], 0,
                                               values[9], values[10], values[11], 1), destination);
            return ReadMatrixWComponents(parameter, matrices, hasRotationW: false, includeTranslationW: true);
        }

        public Matrix4x4[] ReadRotationCStyleArray(XElement element, string name, short length)
            => ReadMatrix3CStyleArray(element, name, length);

        public Matrix4x4[] ReadQSTransformCStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            var matrices = ReadFixedArrayTuples(parameter, name, length, [3, 4, 3],
                static values => new Matrix4x4(values[0], values[1], values[2], 0,
                                               values[3], values[4], values[5], values[6],
                                               values[7], values[8], values[9], 0,
                                               0, 0, 0, 0));
            return ReadMatrixWComponents(parameter, matrices, true);
        }

        public Quaternion[] ReadQuaternionCStyleArray(XElement element, string name, short length)
        {
            var parameter = GetRequiredFixedArrayParameter(element, name, length);
            return ReadFixedArrayTuples(parameter, name, length, [4],
                static values => new Quaternion(values[0], values[1], values[2], values[3]));
        }

        #endregion
    }
}
