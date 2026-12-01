using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace HKX3
{
    public class XMLDeserializer
    {
        /// \brief The XML document is available after a document has been loaded.
        public XDocument? _xdoc;
        // store deserialized
        private readonly Dictionary<string, IHavokObject> _objectsNameMap = new();
        private readonly Dictionary<string, XElement> _nameXEleMap = new();
        private readonly Dictionary<Guid, string> _uuidDefinitionNames = new();
        private Dictionary<XElement, bool>? _referenceParameters;

        private int _objectDepth;

        /// \throws FormatException If an object reference points to an incompatible Havok class.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        public IHavokObject Deserialize(Stream stream, HKXHeader header)
        {
            var packfile = LoadPackfile(stream);
            var section = IndexDefinitions(packfile, (stream as FileStream)?.Name);
            ReadHeader(packfile, header);
            return DeserializeObjects(packfile, section).Root;
        }

        /// \brief Retains named definitions in XML document order and applies XML metadata to a copy of the supplied header.
        /// \throws FormatException If an object reference points to an incompatible Havok class.
        /// \throws HKXUnsupportedFormatException If the XML declares a packfile layout outside Skyrim SE.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        public PackFile DeserializePackFile(Stream stream, HKXHeader header) =>
            DeserializePackFile(stream, header, inputPath: null);

        /// \brief Imports the packfile and includes the supplied input path in object UUID diagnostics.
        /// \throws FormatException If object UUIDs are invalid or an object reference points to an incompatible Havok class.
        /// \throws HKXObjectDepthException If an object reference chain cannot be read safely.
        public PackFile DeserializePackFile(Stream stream, HKXHeader header, string? inputPath)
        {
            var packfile = LoadPackfile(stream);
            var dataSection = IndexDefinitions(packfile, inputPath ?? (stream as FileStream)?.Name);
            var xmlHeader = ReadHeader(packfile, header);
            var (root, section) = DeserializeObjects(packfile, dataSection);
            return CreatePackFile(xmlHeader, root, section, PackFileLayoutXml.Read(packfile));
        }

        private static HKXHeader ReadHeader(XElement packfile, HKXHeader header)
        {
            var xmlHeader = header.Copy();
            xmlHeader.FileVersion = (int?)packfile.Attribute("classversion") ?? header.FileVersion;
            xmlHeader.ContentsVersionString = (string?)packfile.Attribute("contentsversion") ?? header.ContentsVersionString;
            xmlHeader.RequireSkyrimSELayout();
            xmlHeader.UserTag = (int?)packfile.Attribute("usertag") ?? header.UserTag;
            xmlHeader.Flags = (int?)packfile.Attribute("flags") ?? header.Flags;
            if (packfile.Attribute("maxpredicate") is { } maxPredicate)
                xmlHeader.MaxPredicate = XmlConvert.ToInt16(maxPredicate.Value);
            return xmlHeader;
        }

        /// \brief Links every standalone definition before changing its ID and references in the source document.
        internal XDocument NormalizeObjectIds(Stream stream)
        {
            _referenceParameters = new Dictionary<XElement, bool>();
            try
            {
                var packfile = LoadPackfile(stream);
                var dataSection = IndexDefinitions(packfile, (stream as FileStream)?.Name, allowLegacyNames: true);
                var header = ReadHeader(packfile, HKXHeader.SkyrimSE());
                var (root, section) = DeserializeObjects(packfile, dataSection);
                var packFile = CreatePackFile(header, root, section);
                var replacements = new Dictionary<string, string>();
                foreach (var (name, instance) in _objectsNameMap)
                {
                    string id = packFile.GetObjectId(instance);
                    if (name == id) continue;

                    replacements.Add(name, id);
                    RequireAttribute(_nameXEleMap[name], "name").Value = id;
                }

                if (packfile.Attribute("toplevelobject") is { } topLevel
                    && replacements.TryGetValue(topLevel.Value, out string? rootId))
                    topLevel.Value = rootId;

                if (replacements.Count != 0)
                    foreach (var (parameter, singleReference) in _referenceParameters)
                        RewriteReferenceParameter(parameter, singleReference, replacements);

                return packfile.Document!;
            }
            finally
            {
                _referenceParameters = null;
            }
        }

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

        private PackFile CreatePackFile(HKXHeader header, IHavokObject root, XElement section, PackFileLayout? layout = null)
        {
            // Seed the order from the definitions in the document. Pointer traversal can load them in a different order.
            var definitions = new Dictionary<uint, IHavokObject>();
            var reachable = _objectsNameMap.Keys.ToHashSet(StringComparer.Ordinal);
            var disconnected = new List<IHavokObject>();
            foreach (var element in section.Elements("hkobject"))
            {
                string name = RequireAttribute(element, "name").Value;
                var definition = ReadDefinition<IHavokObject>(name, element, "name");
                definitions.Add((uint)definitions.Count, definition);
                if (!reachable.Contains(name))
                    disconnected.Add(definition);
            }

            var packFile = new PackFile(header, root, definitions, fingerprints: null, importedDisconnected: disconnected, layout: layout);
            // Install imported UUIDs before allocating UUIDs for linked legacy definitions.
            foreach (string name in _uuidDefinitionNames.Values)
                packFile.SetObjectId(_objectsNameMap[name], name);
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

        private (IHavokObject Root, XElement Section) DeserializeObjects(XElement packfile, XElement? dataSection)
        {
            if (dataSection is null)
                throw new FormatException("HKX XML is missing an <hksection> element.");

            var rootName = (string?)packfile.Attribute("toplevelobject")
                ?? _nameXEleMap.FirstOrDefault(item => (string?)item.Value.Attribute("class") == "hkRootLevelContainer").Key;
            if (rootName is null)
                throw new FormatException("XML has no toplevelobject or hkRootLevelContainer definition.");

            return (ReadDefinition<IHavokObject>(rootName, dataSection, "toplevelobject"), dataSection);
        }

        /// \brief Collects collisions across all standalone definitions before linking any object references.
        private XElement? IndexDefinitions(XElement packfile, string? inputPath, bool allowLegacyNames = false)
        {
            _objectsNameMap.Clear();
            _nameXEleMap.Clear();
            _uuidDefinitionNames.Clear();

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
                        _uuidDefinitionNames.Add(uuid, name!);
                    }
                }
                else if (tracked)
                {
                    if (name is null)
                        errors.Add($"Missing required object UUID in the 'name' attribute at {DescribeDefinition(element)}. Expected 'urn:uuid:<uuid>'.");
                    else if (!allowLegacyNames)
                        errors.Add($"Invalid object UUID '{name}' in the 'name' attribute at {DescribeDefinition(element)}. Expected 'urn:uuid:<uuid>'.");
                    else if (_nameXEleMap.ContainsKey(name))
                        errors.Add($"Duplicate legacy object name '{name}' at {DescribeDefinition(element)}.");
                }

                if (tracked && name is not null)
                    _nameXEleMap.TryAdd(name, element);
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
            if (PackFile.TryParseObjectId(refName, out var uuid) && _uuidDefinitionNames.TryGetValue(uuid, out var definitionName))
                refName = definitionName;

            if (_objectsNameMap.TryGetValue(refName, out var value))
            {
                if (value is T compatible)
                    return compatible;
                throw IncompatibleReference<T>(refName, element, name, value.GetType().Name);
            }

            if (!_nameXEleMap.TryGetValue(refName, out var definition))
                throw new FormatException($"Reference symbol '{refName}' not found. Line {((IXmlLineInfo)element).LineNumber}, property {name}.");

            int depth = _objectDepth + 1;
            if (!HKXGraphDepth.CanEnter(depth))
                throw new HKXObjectDepthException(depth, $"XML object '{refName}' at {DescribeDefinition(definition)}");

            _objectDepth = depth;
            try
            {
                var instance = ConstructVirtualClass<T>(definition, refName, element, name);
                _objectsNameMap.Add(refName, instance);
                instance.ReadXML(this, definition);
                return instance;
            }
            finally
            {
                _objectDepth--;
            }
        }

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
            var eles = GetPropertyElement(element, name);
            if (eles is null)
                return Array.Empty<T>();

            var result = new List<T>();

            if (!int.TryParse(eles.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out int _))
            {
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");
            }

            foreach (var e in eles.Elements("hkobject"))
            {
                var cls = new T();
                cls.ReadXML(this, e);
                result.Add(cls);
            }
            return result;
        }

        public T[] ReadClassCStyleArray<T>(XElement element, string name, short length) where T : IHavokObject, new()
        {
            var eles = GetPropertyElement(element, name);
            if (eles is null)
                return Array.Empty<T>();

            var arr = new T[length];

            if (length != eles.Elements("hkobject").Count())
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Length}.");

            foreach (var (value, i) in eles.Elements("hkobject").Select((v, i) => (v, i)))
            {
                var cls = new T();
                cls.ReadXML(this, value);
                arr[i] = cls;
            }
            return arr;
        }

        /// \throws FormatException If the reference is unresolved or refers to an incompatible Havok class.
        public T? ReadClassPointer<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return default;

            _referenceParameters?.TryAdd(ele, true);
            var refName = ele.Value.Trim();
            if (refName == "null")
                return default;

            return ReadDefinition<T>(refName, ele, name);
        }

        /// \brief Reads object references in order, including null entries.
        public IList<T?> ReadClassPointerArray<T>(XElement element, string name) where T : IHavokObject, new()
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<T?>();

            var result = new List<T?>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out int count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return result;

            _referenceParameters?.TryAdd(ele, false);
            var refNames = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            foreach (var refName in refNames)
                result.Add(refName == "null" ? default : ReadDefinition<T>(refName, ele, name));
            return result;
        }

        public T?[] ReadClassPointerCStyleArray<T>(XElement element, string name, short length) where T : IHavokObject, new()
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<T>();

            var arr = new T?[length];

            _referenceParameters?.TryAdd(ele, false);
            var refNames = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (refNames.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Length}.");

            foreach (var (refName, i) in refNames.Select((v, i) => (v, i)))
                arr[i] = refName == "null" ? default : ReadDefinition<T>(refName, ele, name);
            return arr;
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
        {
            if (expectedLength < 0)
                throw new ArgumentOutOfRangeException(nameof(expectedLength));

            var parameter = GetPropertyElement(element, name);
            if (parameter is null)
                return new byte[expectedLength];

            var tokens = parameter.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parameter.HasElements || tokens.Length != expectedLength ||
                (parameter.Attribute("numelements") is { } count &&
                 (!int.TryParse(count.Value, NumberStyles.None, CultureInfo.InvariantCulture, out int length) || length != expectedLength)))
                throw new FormatException($"Expected {expectedLength} hexadecimal bytes for '{name}'.");

            var bytes = new byte[expectedLength];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i].Length != 2 || !byte.TryParse(tokens[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bytes[i]))
                    throw new FormatException($"Invalid hexadecimal byte '{tokens[i]}' in '{name}'.");
            }

            return bytes;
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
        {
            return T.Parse(text.Replace('\u2212', '-'), NumberStyles.Integer, CultureInfo.InvariantCulture);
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
        {
            var token = value.AsSpan().Trim();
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
        {
            var token = value.AsSpan().Trim();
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

            var components = Normalize(attribute.Value).Select(ParseSingle).ToArray();
            int componentsPerMatrix = includeTranslationW ? 4 : hasRotationW ? 2 : 3;
            if (components.Length != matrices.Count * componentsPerMatrix)
                throw new FormatException($"Invalid W component count for '{(string?)parameter.Attribute("name")}'.");

            int next = 0;
            for (int i = 0; i < matrices.Count; i++)
            {
                var matrix = matrices[i];
                matrix.M14 = components[next++];
                if (componentsPerMatrix != 2)
                    matrix.M24 = components[next++];
                matrix.M34 = components[next++];
                if (includeTranslationW)
                    matrix.M44 = components[next++];
                matrices[i] = matrix;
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

        private XElement? ReadBaseArray(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return null;

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return null;

            return ele;
        }

        /// \brief Reads string array entries, including explicit null elements.
        public IList<string?> ReadStringArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<string?>();

            // Legacy array entries always treated the marker character as text.
            return ele.Elements("hkcstring")
                      .Select(item => ReadStringValue(item, allowLegacyMarker: false))
                      .ToList();
        }
        private static readonly char[] SplitSpaceList = { ' ', '\n', '\r', '\t' };
        public IList<bool> ReadBooleanArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<bool>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(bool.Parse)
                            .ToList();
        }



        public IList<byte> ReadByteArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<byte>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<byte>)
                            .ToList();
        }

        public IList<sbyte> ReadSByteArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<sbyte>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<sbyte>)
                            .ToList();
        }

        public IList<ushort> ReadUInt16Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<ushort>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<ushort>)
                            .ToList();
        }

        public IList<short> ReadInt16Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<short>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<short>)
                            .ToList();
        }

        public IList<uint> ReadUInt32Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<uint>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<uint>)
                            .ToList();
        }

        public IList<int> ReadInt32Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<int>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<int>)
                            .ToList();
        }

        public IList<ulong> ReadUInt64Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<ulong>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<ulong>)
                            .ToList();
        }

        public IList<long> ReadInt64Array(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<long>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseInteger<long>)
                            .ToList();
        }
        public IList<Half> ReadHalfArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<Half>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseHalf)
                            .ToList();
        }

        public IList<float> ReadSingleArray(XElement element, string name)
        {
            var ele = ReadBaseArray(element, name);
            if (ele is null)
                return Array.Empty<float>();

            return ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(ParseSingle)
                            .ToList();
        }

        public IList<Vector4> ReadVector4Array(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<Vector4>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Vector4>();

            var vec4Arr = Normalize(ele.Value).Select(ParseSingle).Chunk(4);
            if (vec4Arr.Count() != count)
                throw new Exception($"Vector4 element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            return vec4Arr.Select(vec => new Vector4(vec[0], vec[1], vec[2], vec[3]))
                          .ToList();
        }

        public IList<Matrix4x4> ReadMatrix3Array(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Matrix4x4>();

            var mat3Arr = Normalize(ele.Value).Select(ParseSingle).Chunk(9);
            if (mat3Arr.Count() != count)
                throw new Exception($"Matrix3 element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            var matrices = mat3Arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], 0,
                                                       vec[3], vec[4], vec[5], 0,
                                                       vec[6], vec[7], vec[8], 0,
                                                       0, 0, 0, 0)).ToList();
            return ReadMatrixWComponents(ele, matrices, false);
        }

        public IList<Matrix4x4> ReadMatrix4Array(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Matrix4x4>();

            var mat4Arr = Normalize(ele.Value).Select(ParseSingle).Chunk(16);
            if (mat4Arr.Count() != count)
                throw new Exception($"Matrix4 element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            return mat4Arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], vec[3],
                                                       vec[4], vec[5], vec[6], vec[7],
                                                       vec[8], vec[9], vec[10], vec[11],
                                                       vec[12], vec[13], vec[14], vec[15])).ToList();
        }

        public IList<Matrix4x4> ReadTransformArray(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele is null)
                return Array.Empty<Matrix4x4>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Matrix4x4>();

            var transArr = Normalize(ele.Value).Select(ParseSingle).Chunk(12);
            if (transArr.Count() != count)
                throw new Exception($"Transform element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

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
            var ele = GetPropertyElement(element, name);
            if (ele == null)
                return Array.Empty<Matrix4x4>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Matrix4x4>();

            var qsArr = Normalize(ele.Value).Select(ParseSingle).Chunk(10);
            if (qsArr.Count() != count)
                throw new Exception($"QSTransform element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            var matrices = qsArr.Select(qs => new Matrix4x4(qs[0], qs[1], qs[2], 0,
                                                    qs[3], qs[4], qs[5], qs[6],
                                                    qs[7], qs[8], qs[9], 0,
                                                    0, 0, 0, 0)).ToList();
            return ReadMatrixWComponents(ele, matrices, true);
        }

        public IList<Quaternion> ReadQuaternionArray(XElement element, string name)
        {
            var ele = GetPropertyElement(element, name);
            if (ele == null)
                return Array.Empty<Quaternion>();

            if (!int.TryParse(ele.Attribute("numelements")?.Value, CultureInfo.InvariantCulture, out var count))
                throw new Exception($"numelements is not a valid number at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

            if (count == 0)
                return Array.Empty<Quaternion>();

            var quantArr = Normalize(ele.Value).Select(ParseSingle).Chunk(4);
            if (quantArr.Count() != count)
                throw new Exception($"Quaternion element mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'.");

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

        private XElement? ReadBaseCStyleArray(XElement element, string name, short length)
        {
            var ele = GetPropertyElement(element, name);
            return ele;
        }

        public bool[] ReadBooleanCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new bool[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(e => e == "true").ToArray();
        }

        public byte[] ReadByteCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new byte[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");


            return eles.Select(ParseInteger<byte>).ToArray();
        }

        public sbyte[] ReadSByteCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new sbyte[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseInteger<sbyte>).ToArray();
        }

        public ushort[] ReadUInt16CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new ushort[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseInteger<ushort>).ToArray();
        }

        public short[] ReadInt16CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new short[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseInteger<short>).ToArray();
        }

        public uint[] ReadUInt32CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new uint[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");


            return eles.Select(ParseInteger<uint>).ToArray();
        }

        public int[] ReadInt32CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new int[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseInteger<int>).ToArray();
        }

        public ulong[] ReadUInt64CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new ulong[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");


            return eles.Select(ParseInteger<ulong>).ToArray();
        }

        public long[] ReadInt64CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new long[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseInteger<long>).ToArray();
        }

        public Half[] ReadHalfCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Half[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseHalf).ToArray();
        }

        public float[] ReadSingleCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new float[length];

            var eles = ele.Value.Split(SplitSpaceList, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (eles.Length != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {eles.Length}.");

            return eles.Select(ParseSingle).ToArray();
        }

        public Vector4[] ReadVector4CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Vector4[length];

            var vec4arr = Normalize(ele.Value).Select(ParseSingle).Chunk(4);
            if (vec4arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length} elements.");

            return vec4arr.Select(vec => new Vector4(vec[0], vec[1], vec[2], vec[3]))
                          .ToArray();
        }

        public Matrix4x4[] ReadMatrix3CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Matrix4x4[length];

            var arr = Normalize(ele.Value).Select(ParseSingle).Chunk(9);
            if (arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Count()}.");

            var matrices = arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], 0,
                                                       vec[3], vec[4], vec[5], 0,
                                                       vec[6], vec[7], vec[8], 0,
                                                       0, 0, 0, 0)).ToArray();
            return ReadMatrixWComponents(ele, matrices, false);
        }

        public Matrix4x4[] ReadMatrix4CStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Matrix4x4[length];

            var arr = Normalize(ele.Value).Select(ParseSingle).Chunk(16);
            if (arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Count()}.");

            return arr.Select(vec => new Matrix4x4(vec[0], vec[1], vec[2], vec[3],
                                                   vec[4], vec[5], vec[6], vec[7],
                                                   vec[8], vec[9], vec[10], vec[11],
                                                   vec[12], vec[13], vec[14], vec[15])).ToArray();
        }

        public Matrix4x4[] ReadTransformCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Matrix4x4[length];

            var arr = Normalize(ele.Value).Select(ParseSingle).Chunk(12);
            if (arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Count()}.");

            var matrices = arr.Select(trans => new Matrix4x4(trans[0], trans[1], trans[2], 0,
                                                          trans[3], trans[4], trans[5], 0,
                                                          trans[6], trans[7], trans[8], 0,
                                                          trans[9], trans[10], trans[11], 1)).ToArray();
            return ReadMatrixWComponents(ele, matrices, hasRotationW: false, includeTranslationW: true);
        }

        public Matrix4x4[] ReadRotationCStyleArray(XElement element, string name, short length)
        {
            return ReadMatrix3CStyleArray(element, name, length);
        }

        public Matrix4x4[] ReadQSTransformCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Matrix4x4[length];

            var arr = Normalize(ele.Value).Select(ParseSingle).Chunk(10);
            if (arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Count()}.");

            var matrices = arr.Select(qs => new Matrix4x4(qs[0], qs[1], qs[2], 0,
                                                    qs[3], qs[4], qs[5], qs[6],
                                                    qs[7], qs[8], qs[9], 0,
                                                    0, 0, 0, 0)).ToArray();
            return ReadMatrixWComponents(ele, matrices, true);
        }

        public Quaternion[] ReadQuaternionCStyleArray(XElement element, string name, short length)
        {
            var ele = ReadBaseCStyleArray(element, name, length);
            if (ele is null)
                return new Quaternion[length];

            var arr = Normalize(ele.Value).Select(ParseSingle).Chunk(4);
            if (arr.Count() != length)
                throw new Exception($"Element count mismatch at line {((IXmlLineInfo)element)?.LineNumber ?? -1} for property '{name}'. Expected {length}, got {arr.Count()}.");

            return arr.Select(quant => new Quaternion(quant[0], quant[1], quant[2], quant[3])).ToArray();
        }


        #endregion
    }
}
