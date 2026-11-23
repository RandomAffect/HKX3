using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace HKX2
{
    public class XmlSerializer
    {
        private readonly Dictionary<IHavokObject, (int Index, string Id)> _objects = new(ReferenceEqualityComparer.Instance);
        private readonly List<XElement?> _definitions = new();

        private static string FormatSignature(uint signature)
        {
            return "0x" + signature.ToString("x8");
        }

        public void Serialize(PackFile packFile, Stream stream)
        {
            _objects.Clear();
            _definitions.Clear();
            foreach (var value in packFile.SortedObjects)
                if (_objects.TryAdd(value, (_definitions.Count, packFile.GetObjectId(value))))
                    _definitions.Add(null);

            string rootId = WriteReference(packFile.Root);
            var dataSection = new XElement("hksection", new XAttribute("name", "__data__"));
            foreach (var definition in _definitions)
                if (definition is not null)
                    dataSection.Add(definition);

            var document = new XDocument(
                new XDeclaration("1.0", "ascii", null),
                new XElement("hkpackfile",
                    new XAttribute("classversion", packFile.Header.FileVersion),
                    new XAttribute("contentsversion", packFile.Header.ContentsVersionString),
                    new XAttribute("toplevelobject", rootId),
                    dataSection));
            using var writer = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Encoding = Encoding.ASCII,
                Indent = true,
                NewLineHandling = NewLineHandling.Entitize
            });
            document.Save(writer);
        }

        /// \brief Writes a named definition on first use and returns the reserved ID.
        private string WriteReference(IHavokObject? value)
        {
            if (value is null)
                return "null";

            if (!_objects.TryGetValue(value, out var definition))
                throw new InvalidDataException($"XML pointer to '{value.GetType().Name}' requires a standalone HKX definition.");

            var (index, id) = definition;
            if (_definitions[index] is null)
            {
                var node = new XElement("hkobject",
                    new XAttribute("name", id),
                    new XAttribute("class", value.GetType().Name),
                    new XAttribute("signature", FormatSignature(value.Signature)));
                _definitions[index] = node;
                value.WriteXml(this, node);
            }

            return id;
        }

        public void WriteClassPointer<T>(XElement xe, string paramName, T? value) where T : IHavokObject
        {
            WriteString(xe, paramName, WriteReference(value));
        }

        public void WriteClassPointerArray<T>(XElement xe, string paramName, IList<T?> values) where T : IHavokObject
        {
            var hkparam = WriteParam(xe, paramName);
            hkparam.Add(new XAttribute("numelements", values.Count));
            hkparam.Add(new XText(string.Join(" ", values.Select(value => WriteReference(value)))));
        }

        public void WriteClass<T>(XElement xe, string paramName, T value) where T : IHavokObject
        {
            var hkobject = new XElement("hkobject");
            WriteObject(xe, paramName, hkobject);
            value.WriteXml(this, hkobject);
        }

        public void WriteClassArray<T>(XElement xe, string paramName, IList<T> values) where T : IHavokObject
        {
            var hkparam = WriteParam(xe, paramName);
            hkparam.Add(new XAttribute("numelements", values.Count));
            foreach (var item in values)
            {
                var hkobject = new XElement("hkobject");
                hkparam.Add(hkobject);
                item.WriteXml(this, hkobject);
            }
        }


        internal const string SerializeIgnoredFlag = "SERIALIZE_IGNORED";

        public void WriteEmptyPointer(XElement xe, string name) => WriteSerializeIgnored(xe, name);

        public void WriteEmptyArray(XElement xe, string name) => WriteSerializeIgnored(xe, name);

        public void WriteSerializeIgnored(XElement xe, string prop)
        {
            if (prop.StartsWith("m_"))
            {
                prop = prop[2..];
            }
            WriteComment(xe, prop + " " + SerializeIgnoredFlag);
        }

        private static void WriteComment(XElement xe, string value)
        {
            xe.Add(new XComment(value));
        }

        private XElement WriteParam(XElement xe, string paramName, params object[] value)
        {
            if (paramName.StartsWith("m_"))
            {
                paramName = paramName[2..];
            }
            var hkparam = new XElement("hkparam", new XAttribute("name", paramName), value);
            xe.Add(hkparam);
            return hkparam;
        }

        private XElement WriteParam(XElement xe, string paramName)
        {
            return WriteParam(xe, paramName, "");
        }

        public XElement WriteObject(XElement xe, string paramName, XElement value)
        {
            return WriteParam(xe, paramName, value);
        }

        public XElement WriteBoolean(XElement xe, string paramName, bool value)
        {
            return WriteParam(xe, paramName, value ? "true" : "false");
        }

        public XElement WriteBooleanArray(XElement xe, string paramName, IList<bool> value)
        {
            var formated = value.Select(x => x ? "true" : "false")
                                .Chunk(16)
                                .Select(x => string.Join(" ", x));

            return WriteParam(xe, paramName, new XText(string.Join(" ", formated)), new XAttribute("numelements", value.Count));
        }

        public XElement WriteNumber<T>(XElement xe, string paramName, T value) where T : IBinaryInteger<T>
        {
            return WriteParam(xe, paramName, value);
        }

        public XElement WriteNumberArray<T>(XElement xe, string paramName, IList<T> value) where T : IBinaryInteger<T>
        {
            var formated = value.Chunk(16)
                                .Select(x => string.Join(" ", x));

            return WriteParam(xe, paramName, string.Join(" ", formated), new XAttribute("numelements", value.Count));
        }

        /// \brief Uses a tagged raw bit pattern for HKX NaNs because decimal text loses their sign and payload.
        private static string FormatFloat<T>(T value) where T : IFloatingPoint<T>
        {
            if (T.IsNaN(value))
            {
                if (value is float single)
                    return $"NaN:{BitConverter.SingleToUInt32Bits(single):X8}";
                if (value is Half half)
                    return $"NaN:{BitConverter.HalfToUInt16Bits(half):X4}";
            }

            return value.ToString("G", CultureInfo.InvariantCulture);
        }

        private static string FormatTuple(float x, float y, float z)
        {
            return $"({FormatFloat(x)} {FormatFloat(y)} {FormatFloat(z)})";
        }

        private static string FormatTuple(float x, float y, float z, float w)
        {
            return $"({FormatFloat(x)} {FormatFloat(y)} {FormatFloat(z)} {FormatFloat(w)})";
        }

        private static string FormatMatrix3(Matrix4x4 value)
        {
            return FormatTuple(value.M11, value.M12, value.M13)
                + FormatTuple(value.M21, value.M22, value.M23)
                + FormatTuple(value.M31, value.M32, value.M33);
        }

        private static string FormatQSTransform(Matrix4x4 value)
        {
            return FormatTuple(value.M11, value.M12, value.M13)
                + FormatTuple(value.M21, value.M22, value.M23, value.M24)
                + FormatTuple(value.M31, value.M32, value.M33);
        }

        private static string FormatMatrix4(Matrix4x4 value)
        {
            return FormatTuple(value.M11, value.M12, value.M13, value.M14)
                + FormatTuple(value.M21, value.M22, value.M23, value.M24)
                + FormatTuple(value.M31, value.M32, value.M33, value.M34)
                + FormatTuple(value.M41, value.M42, value.M43, value.M44);
        }

        private static string FormatTransform(Matrix4x4 value)
        {
            return FormatMatrix3(value) + FormatTuple(value.M41, value.M42, value.M43);
        }

        public XElement WriteFloat<T>(XElement xe, string paramName, T value) where T : IFloatingPoint<T>
        {
            return WriteParam(xe, paramName, FormatFloat(value));
        }

        public XElement WriteFloatArray<T>(XElement xe, string paramName, IList<T> value) where T : IFloatingPoint<T>
        {
            var formated = value.Select(FormatFloat)
                                .Chunk(16)
                                .Select(x => string.Join(" ", x));

            return WriteParam(xe, paramName, string.Join(" ", formated), new XAttribute("numelements", value.Count));
        }

        public XElement WriteVector4(XElement xe, string paramName, Vector4 value)
        {
            return WriteParam(xe, paramName, FormatTuple(value.X, value.Y, value.Z, value.W));
        }

        public XElement WriteVector4Array(XElement xe, string paramName, IList<Vector4> value)
        {
            var formated = value.Select(x => FormatTuple(x.X, x.Y, x.Z, x.W))
                                .Select(x => string.Join(" ", x));
            return WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count));
        }

        public XElement WriteQuaternion(XElement xe, string paramName, Quaternion value)
        {
            return WriteParam(xe, paramName, FormatTuple(value.X, value.Y, value.Z, value.W));
        }

        public XElement WriteQuaternionArray(XElement xe, string paramName, IList<Quaternion> value)
        {
            var formated = value.Select(x => FormatTuple(x.X, x.Y, x.Z, x.W))
                                .Select(x => string.Join(" ", x));
            return WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count));
        }

        public XElement WriteMatrix3(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatMatrix3(value)), new[] { value }, false);
        }

        public XElement WriteMatrix3Array(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            var formated = value.Select(FormatMatrix3)
                                .Select(x => string.Join(" ", x));
            return WriteMatrixWComponents(WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count)), value, false);
        }

        public XElement WriteRotation(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrix3(xe, paramName, value);
        }

        public XElement WriteRotationArray(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            return WriteMatrix3Array(xe, paramName, value);
        }

        public XElement WriteQSTransform(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatQSTransform(value)), new[] { value }, true);
        }

        public XElement WriteQSTransformArray(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            var formated = value.Select(FormatQSTransform)
                                .Select(x => string.Join(" ", x));
            return WriteMatrixWComponents(WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count)), value, true);
        }

        internal const string MatrixWComponentsAttribute = "wcomponents";

        /// \brief Keeps binary W components that have no position in Havok's XML tuples.
        /// \details TYPE_TRANSFORM includes translation W, whose default is 1.
        private static XElement WriteMatrixWComponents(XElement parameter, IEnumerable<Matrix4x4> matrices,
            bool hasRotationW, bool includeTranslationW = false)
        {
            var components = matrices.SelectMany(matrix => includeTranslationW
                ? new[] { matrix.M14, matrix.M24, matrix.M34, matrix.M44 }
                : hasRotationW
                    ? new[] { matrix.M14, matrix.M34 }
                    : new[] { matrix.M14, matrix.M24, matrix.M34 }).ToArray();
            if (components.Where((component, index) => BitConverter.SingleToInt32Bits(component) !=
                (includeTranslationW && index % 4 == 3 ? 0x3F80_0000 : 0)).Any())
                parameter.Add(new XAttribute(MatrixWComponentsAttribute, string.Join(" ", components.Select(FormatFloat))));
            return parameter;
        }

        public XElement WriteMatrix4(XElement xe, string paramName, Matrix4x4 value)
        {
            // TODO: verify
            return WriteParam(xe, paramName, FormatMatrix4(value));
        }

        public XElement WriteMatrix4Array(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            // TODO: verify
            var formated = value.Select(FormatMatrix4)
                                .Select(x => string.Join(" ", x));
            return WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count));
        }

        public XElement WriteTransform(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatTransform(value)), new[] { value },
                hasRotationW: false, includeTranslationW: true);
        }

        public XElement WriteTransformArray(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            var formated = value.Select(FormatTransform)
                                .Select(x => string.Join(" ", x));
            return WriteMatrixWComponents(WriteParam(xe, paramName, formated, new XAttribute("numelements", value.Count)), value,
                hasRotationW: false, includeTranslationW: true);
        }

        internal const string NullStringAttribute = "null";
        internal const string LegacyNullString = "\u2400";

        /// \brief Writes a string parameter with an explicit attribute for null values.
        public XElement WriteString(XElement xe, string paramName, string? value)
        {
            return WriteStringValue(WriteParam(xe, paramName), value);
        }

        private static XElement WriteStringValue(XElement element, string? value)
        {
            if (value is null || value == LegacyNullString)
                element.SetAttributeValue(NullStringAttribute, value is null);
            element.ReplaceNodes(value);
            return element;
        }

        /// \brief Writes binary-only bytes as aligned, two-digit hexadecimal values.
        public XElement WriteHexBytes(XElement xe, string paramName, byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            var parameter = WriteParam(xe, paramName);
            parameter.Add(new XAttribute("numelements", bytes.Length));
            if (bytes.Length == 0)
                return parameter;

            // Named definitions are attached to hkpackfile/hksection after writing their fields.
            string fieldIndent = new(' ', 2 * (3 + xe.Ancestors().Count()));
            var rows = bytes.Chunk(32).Select(row => fieldIndent + "  " + string.Join(" ",
                row.Select(value => value.ToString("X2", CultureInfo.InvariantCulture))));
            parameter.Add(new XText("\n" + string.Join("\n", rows) + "\n" + fieldIndent));
            return parameter;
        }

        /// \brief Writes string array entries with an explicit attribute for null elements.
        public XElement WriteStringArray(XElement xe, string paramName, IList<string> values)
        {
            var hkparam = WriteParam(xe, paramName);
            hkparam.Add(new XAttribute("numelements", values.Count));
            foreach (var item in values)
            {
                hkparam.Add(WriteStringValue(new XElement("hkcstring"), item));
            }
            return hkparam;
        }

        public XElement WriteFlag<TEnum, TValue>(XElement xe, string paramName, TValue value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {
            return WriteParam(xe, paramName, value.ToFlagString<TEnum, TValue>());
        }

        public XElement WriteEnum<TEnum, TValue>(XElement xe, string paramName, TValue value) where TEnum : Enum where TValue : IBinaryInteger<TValue>
        {

            return WriteParam(xe, paramName, value.ToEnumName<TEnum, TValue>());
        }

    }

}
