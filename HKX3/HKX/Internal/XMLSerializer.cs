using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace HKX3
{
    internal class XMLSerializer
    {
        internal const string PackfileElement = "hkx3packfile";

        private sealed class WriteOperation
        {
            internal readonly Dictionary<IHavokObject, string> StandaloneIds = new(ReferenceEqualityComparer.Instance);
            internal readonly List<(XElement Element, IHavokObject Object, int DefinitionOrder, string Path)> InlineObjects = new();
            internal int DefinitionOrder;
            internal string InlinePath = "";
        }

        private WriteOperation? _operation;

        private static string FormatSignature(uint signature)
        {
            return "0x" + signature.ToString("x8");
        }

        /// \brief Writes packfile XML with structured records for spline animations.
        /// \throws HKXUnsupportedFormatException If a spline cannot be written in structured form.
        /// \throws InvalidOperationException If this serializer is already writing XML.
        public void Serialize(PackFile packFile, Stream stream)
        {
            var operation = new WriteOperation();
            if (Interlocked.CompareExchange(ref _operation, operation, null) is not null)
                throw new InvalidOperationException("An XML write is already in progress on this serializer.");
            try
            {
                var definitions = packFile.SortedObjects;
                if (definitions.Any(value => value is hkaSplineCompressedAnimation))
                    packFile.Header.RequireSkyrimSELayout();

                foreach (var value in definitions)
                    operation.StandaloneIds.Add(value, packFile.GetSerializedObjectId(value));

                string rootId = WriteReference(packFile.Root);
                var dataSection = new XElement("hksection", new XAttribute("name", "__data__"));
                foreach (var value in definitions)
                {
                    var node = new XElement("hkobject",
                        new XAttribute("name", operation.StandaloneIds[value]),
                        new XAttribute("class", value.GetType().Name),
                        new XAttribute("signature", FormatSignature(value.Signature)));
                    value.WriteXML(this, node);
                    dataSection.Add(node);
                    operation.DefinitionOrder++;
                }

                var inlineObjects = operation.InlineObjects.OrderBy(entry => entry.DefinitionOrder)
                    .ThenBy(entry => entry.Path, StringComparer.Ordinal).Select(entry => (entry.Element, entry.Object));
                foreach (var (element, id) in packFile.GetInlineObjectIds(inlineObjects, operation.StandaloneIds.ContainsKey))
                    element.SetAttributeValue("name", id);

                var document = new XDocument(
                    new XDeclaration("1.0", "ascii", null),
                    new XElement(PackfileElement,
                        new XAttribute("classversion", packFile.Header.FileVersion),
                        new XAttribute("contentsversion", packFile.Header.ContentsVersionString),
                        new XAttribute("usertag", packFile.Header.UserTag),
                        new XAttribute("flags", packFile.Header.Flags),
                        new XAttribute("maxpredicate", packFile.Header.MaxPredicate),
                        new XAttribute("toplevelobject", rootId),
                        dataSection,
                        PackFileLayoutXml.Write(packFile.Layout, packFile.Header, packFile.BinaryLayout)));
                using var writer = XmlWriter.Create(stream, new XmlWriterSettings
                {
                    Encoding = Encoding.ASCII,
                    Indent = true,
                    NewLineHandling = NewLineHandling.Entitize
                });
                document.Save(writer);
            }
            finally
            {
                Volatile.Write(ref _operation, null);
            }
        }

        /// \brief Resolves an XML pointer using the IDs assigned before writing the definitions.
        private string WriteReference(IHavokObject? value)
        {
            if (value is null)
                return "null";

            var objectIds = _operation?.StandaloneIds;
            if (objectIds is null || !objectIds.TryGetValue(value, out var id))
                throw new InvalidDataException($"XML pointer to '{value.GetType().Name}' requires a standalone HKX definition.");

            return id;
        }

        /// \brief Writes a pointer, resolving non-null targets in the active XML write.
        public void WriteClassPointer<T>(XElement xe, string paramName, T? value) where T : IHavokObject
        {
            WriteString(xe, paramName, WriteReference(value));
        }

        public void WriteClassPointerArray<T>(XElement xe, string paramName, IList<T?> values) where T : IHavokObject
            => WriteClassPointerArray(xe, paramName, values, null);

        /// \brief Writes the model's fixed pointer slots with the matching XML type marker.
        internal void WriteClassPointerArray<T>(XElement xe, string paramName, FixedArray<T?> values) where T : IHavokObject
            => WriteClassPointerArray(xe, paramName, values.Storage, values.Count);

        internal void WriteClassPointerArray<T>(XElement xe, string paramName, IList<T?> values, int? fixedLength) where T : IHavokObject
        {
            var hkparam = WriteArrayParam(xe, paramName, values, fixedLength);
            hkparam.Add(new XText(string.Join(" ", values.Select(value => WriteReference(value)))));
        }

        /// \brief Writes one inline object.
        /// \throws InvalidDataException If the inline object is null.
        public void WriteClass<T>(XElement xe, string paramName, T value) where T : IHavokObject
        {
            if (value is null)
                throw new InvalidDataException($"Inline object field '{paramName}' is null.");

            var hkobject = new XElement("hkobject");
            WriteObject(xe, paramName, hkobject);
            WriteInlineObject(hkobject, value, paramName);
        }

        /// \brief Writes an array of inline objects.
        /// \throws InvalidDataException If an array element is null.
        public void WriteClassArray<T>(XElement xe, string paramName, IList<T> values) where T : IHavokObject?
            => WriteClassArray(xe, paramName, values, null);

        /// \brief Writes the model's fixed inline object slots with the matching XML type marker.
        /// \throws InvalidDataException If an array element is null.
        internal void WriteClassArray<T>(XElement xe, string paramName, FixedArray<T> values) where T : IHavokObject?
            => WriteClassArray(xe, paramName, values.Storage, values.Count);

        private void WriteClassArray<T>(XElement xe, string paramName, IList<T> values, int? fixedLength) where T : IHavokObject?
        {
            var hkparam = WriteArrayParam(xe, paramName, values, fixedLength);
            var index = 0;
            foreach (var item in values)
            {
                if (item is null)
                    throw new InvalidDataException($"Inline object array '{paramName}' contains a null element at index {index}.");

                var hkobject = new XElement("hkobject");
                hkparam.Add(hkobject);
                WriteInlineObject(hkobject, item, paramName, index);
                index++;
            }
        }

        /// \brief Records the inline placement for UUID assignment after the XML tree is built.
        private void WriteInlineObject(XElement element, IHavokObject value, string fieldName, int? index = null)
        {
            if (_operation is not { } operation)
            {
                value.WriteXML(this, element);
                return;
            }

            string parent = operation.InlinePath;
            operation.InlinePath = PackFileObjectLocation.AppendInlinePath(parent, fieldName, index);
            operation.InlineObjects.Add((element, value, operation.DefinitionOrder, operation.InlinePath));
            try
            {
                value.WriteXML(this, element);
            }
            finally
            {
                operation.InlinePath = parent;
            }
        }

        internal const string SerializeIgnoredFlag = "SERIALIZE_IGNORED";

        public void WriteEmptyPointer(XElement xe, string name) => WriteSerializeIgnored(xe, name);

        public void WriteEmptyArray(XElement xe, string name) => WriteSerializeIgnored(xe, name);

        /// \brief Emits XML markers for mixed ignored pointer and array slots in serialization order.
        internal void WriteIgnoredSlots(XElement xe, ReadOnlySpan<(string Name, bool IsArray)> slots)
        {
            foreach (var (name, _) in slots)
                WriteSerializeIgnored(xe, name);
        }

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

        private XElement WriteParam(XElement xe, string paramName, params object?[] value)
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

        internal const string FixedArrayTypePrefix = "hkFixedArray";

        internal static string FixedArrayTypeName(int length) => FixedArrayTypePrefix + length.ToString(CultureInfo.InvariantCulture);

        /// \brief Checks the binary layout length of a fixed array and identifies its type in XML.
        private XElement WriteArrayParam<T>(XElement xe, string paramName, IList<T> values, int? fixedLength)
        {
            if (fixedLength is int length)
            {
                FixedArray.ValidateLength(values?.Count, length, paramName);
                return WriteParam(xe, paramName, new XAttribute("type", FixedArrayTypeName(length)));
            }

            ArgumentNullException.ThrowIfNull(values);
            return WriteParam(xe, paramName);
        }

        public XElement WriteObject(XElement xe, string paramName, XElement value)
        {
            return WriteParam(xe, paramName, value);
        }

        /// \brief Writes the exact spline payload as structured XML with the owning object's ID in error messages.
        internal void WriteSplineData(XElement xe, string name, hkaSplineCompressedAnimation animation)
        {
            try
            {
                WriteParam(xe, name, SplineRecordXml.Write(SplineTransformCodec.Unpack(animation)));
            }
            catch (HKXUnsupportedFormatException error)
            {
                throw new HKXUnsupportedFormatException(DescribeError(error), error);
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException(DescribeError(error), error);
            }

            string DescribeError(Exception error) => (string?)xe.Attribute("name") is { } id
                ? $"Spline animation '{id}': {error.Message}"
                : $"Inline spline animation: {error.Message}";
        }

        public XElement WriteBoolean(XElement xe, string paramName, bool value)
        {
            return WriteParam(xe, paramName, value ? "true" : "false");
        }

        public XElement WriteBooleanArray(XElement xe, string paramName, IList<bool> value)
            => WriteBooleanArray(xe, paramName, value, null);

        /// \brief Writes the model's fixed Boolean slots with the matching XML type marker.
        internal XElement WriteBooleanArray(XElement xe, string paramName, FixedArray<bool> value)
            => WriteBooleanArray(xe, paramName, value.Storage, value.Count);

        private XElement WriteBooleanArray(XElement xe, string paramName, IList<bool> value, int? fixedLength)
        {
            var parameter = WriteArrayParam(xe, paramName, value, fixedLength);
            parameter.Add(new XText(string.Join(" ", value.Select(x => x ? "true" : "false"))));
            return parameter;
        }

        private static string FormatInteger<T>(T value) where T : IBinaryInteger<T>
        {
            return value.ToString(null, CultureInfo.InvariantCulture);
        }

        public XElement WriteNumber<T>(XElement xe, string paramName, T value) where T : IBinaryInteger<T>
        {
            return WriteParam(xe, paramName, FormatInteger(value));
        }

        public XElement WriteNumberArray<T>(XElement xe, string paramName, IList<T> value) where T : IBinaryInteger<T>
            => WriteNumberArray(xe, paramName, value, null);

        /// \brief Writes the model's fixed slots with the matching XML type marker.
        internal XElement WriteNumberArray<T>(XElement xe, string paramName, FixedArray<T> value) where T : IBinaryInteger<T>
            => WriteNumberArray(xe, paramName, value.Storage, value.Count);

        private XElement WriteNumberArray<T>(XElement xe, string paramName, IList<T> value, int? fixedLength) where T : IBinaryInteger<T>
        {
            var parameter = WriteArrayParam(xe, paramName, value, fixedLength);
            parameter.Add(string.Join(" ", value.Select(FormatInteger)));
            return parameter;
        }

        /// \brief Uses a tagged raw bit pattern for HKX NaNs because decimal text loses their sign and payload.
        internal static string FormatFloat<T>(T value) where T : IFloatingPoint<T>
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

        internal static string FormatTuple(float x, float y, float z)
        {
            return $"({FormatFloat(x)} {FormatFloat(y)} {FormatFloat(z)})";
        }

        internal static string FormatTuple(float x, float y, float z, float w)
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

        /// \brief Joins tuple text before it reaches LINQ to XML, omitting content for empty arrays.
        private static string? JoinTupleText(IEnumerable<string> tuples)
        {
            string text = string.Concat(tuples);
            return text.Length == 0 ? null : text;
        }

        public XElement WriteFloat<T>(XElement xe, string paramName, T value) where T : IFloatingPoint<T>
        {
            return WriteParam(xe, paramName, FormatFloat(value));
        }

        public XElement WriteFloatArray<T>(XElement xe, string paramName, IList<T> value) where T : IFloatingPoint<T>
            => WriteFloatArray(xe, paramName, value, null);

        /// \brief Writes the model's fixed floating-point slots with the matching XML type marker.
        internal XElement WriteFloatArray<T>(XElement xe, string paramName, FixedArray<T> value) where T : IFloatingPoint<T>
            => WriteFloatArray(xe, paramName, value.Storage, value.Count);

        private XElement WriteFloatArray<T>(XElement xe, string paramName, IList<T> value, int? fixedLength) where T : IFloatingPoint<T>
        {
            var parameter = WriteArrayParam(xe, paramName, value, fixedLength);
            parameter.Add(string.Join(" ", value.Select(FormatFloat)));
            return parameter;
        }

        public XElement WriteVector4(XElement xe, string paramName, Vector4 value)
        {
            return WriteParam(xe, paramName, FormatTuple(value.X, value.Y, value.Z, value.W));
        }

        public XElement WriteVector4Array(XElement xe, string paramName, IList<Vector4> value)
            => WriteVector4Array(xe, paramName, value, null);

        /// \brief Writes the model's fixed vector slots with the matching XML type marker.
        internal XElement WriteVector4Array(XElement xe, string paramName, FixedArray<Vector4> value)
            => WriteVector4Array(xe, paramName, value.Storage, value.Count);

        private XElement WriteVector4Array(XElement xe, string paramName, IList<Vector4> value, int? fixedLength)
        {
            var parameter = WriteArrayParam(xe, paramName, value, fixedLength);
            parameter.Add(JoinTupleText(value.Select(x => FormatTuple(x.X, x.Y, x.Z, x.W))));
            return parameter;
        }

        public XElement WriteQuaternion(XElement xe, string paramName, Quaternion value)
        {
            return WriteParam(xe, paramName, FormatTuple(value.X, value.Y, value.Z, value.W));
        }

        public XElement WriteQuaternionArray(XElement xe, string paramName, IList<Quaternion> value)
        {
            return WriteParam(xe, paramName, JoinTupleText(value.Select(x => FormatTuple(x.X, x.Y, x.Z, x.W))));
        }

        public XElement WriteMatrix3(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatMatrix3(value)), value, XMLMatrixWLayout.Matrix3);
        }

        public XElement WriteMatrix3Array(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, JoinTupleText(value.Select(FormatMatrix3))),
                value, XMLMatrixWLayout.Matrix3);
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
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatQSTransform(value)), value, XMLMatrixWLayout.QSTransform);
        }

        public XElement WriteQSTransformArray(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, JoinTupleText(value.Select(FormatQSTransform))),
                value, XMLMatrixWLayout.QSTransform);
        }

        /// \brief Keeps binary W components that have no position in Havok's XML tuples.
        private static XElement WriteMatrixWComponents(XElement parameter, Matrix4x4 matrix, ReadOnlySpan<int> rows)
        {
            if (HasDefaultWComponents(matrix, rows))
                return parameter;

            var components = new StringBuilder();
            AppendMatrixWComponents(components, matrix, rows);
            parameter.Add(new XAttribute(XMLMatrixWLayout.AttributeName, components.ToString()));
            return parameter;
        }

        /// \brief Writes W components for every matrix if one matrix needs the optional attribute.
        private static XElement WriteMatrixWComponents(XElement parameter, IList<Matrix4x4> matrices,
            ReadOnlySpan<int> rows)
        {
            for (int i = 0; i < matrices.Count; i++)
            {
                if (HasDefaultWComponents(matrices[i], rows))
                    continue;

                var components = new StringBuilder();
                foreach (var matrix in matrices)
                    AppendMatrixWComponents(components, matrix, rows);
                parameter.Add(new XAttribute(XMLMatrixWLayout.AttributeName, components.ToString()));
                break;
            }
            return parameter;
        }

        /// \brief Checks exact default bit patterns so negative zero stays explicit in XML.
        private static bool HasDefaultWComponents(Matrix4x4 matrix, ReadOnlySpan<int> rows)
        {
            var defaults = HavokTransformW.Defaults;
            foreach (int row in rows)
                if (BitConverter.SingleToInt32Bits(matrix[row, XMLMatrixWLayout.WColumn]) != BitConverter.SingleToInt32Bits(defaults[row]))
                    return false;
            return true;
        }

        private static void AppendMatrixWComponents(StringBuilder components, Matrix4x4 matrix, ReadOnlySpan<int> rows)
        {
            foreach (int row in rows)
            {
                if (components.Length != 0)
                    components.Append(' ');
                components.Append(FormatFloat(matrix[row, XMLMatrixWLayout.WColumn]));
            }
        }

        public XElement WriteMatrix4(XElement xe, string paramName, Matrix4x4 value)
        {
            // TODO: verify
            return WriteParam(xe, paramName, FormatMatrix4(value));
        }

        public XElement WriteMatrix4Array(XElement xe, string paramName, IList<Matrix4x4> value)
        {
            // TODO: verify
            return WriteParam(xe, paramName, JoinTupleText(value.Select(FormatMatrix4)));
        }

        public XElement WriteTransform(XElement xe, string paramName, Matrix4x4 value)
        {
            return WriteMatrixWComponents(WriteParam(xe, paramName, FormatTransform(value)), value, XMLMatrixWLayout.Transform);
        }

        public XElement WriteTransformArray(XElement xe, string paramName, IList<Matrix4x4> value)
            => WriteTransformArray(xe, paramName, value, null);

        /// \brief Writes the model's fixed transform slots with the matching XML type marker.
        internal XElement WriteTransformArray(XElement xe, string paramName, FixedArray<Matrix4x4> value)
            => WriteTransformArray(xe, paramName, value.Storage, value.Count);

        private XElement WriteTransformArray(XElement xe, string paramName, IList<Matrix4x4> value, int? fixedLength)
        {
            var parameter = WriteArrayParam(xe, paramName, value, fixedLength);
            parameter.Add(JoinTupleText(value.Select(FormatTransform)));
            return WriteMatrixWComponents(parameter, value, XMLMatrixWLayout.Transform);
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
            return WriteHexBytes(xe, paramName, bytes, bytes.Length);
        }

        internal XElement WriteHexBytes(XElement xe, string paramName, byte[] bytes, int fixedLength)
        {
            var parameter = WriteArrayParam(xe, paramName, bytes, fixedLength);
            if (bytes.Length == 0)
                return parameter;

            // Named definitions are attached to the packfile section after writing their fields.
            string fieldIndent = new(' ', 2 * (3 + xe.Ancestors().Count()));
            var rows = bytes.Chunk(32).Select(row => fieldIndent + "  " + string.Join(" ",
                row.Select(value => value.ToString("X2", CultureInfo.InvariantCulture))));
            parameter.Add(new XText("\n" + string.Join("\n", rows) + "\n" + fieldIndent));
            return parameter;
        }

        /// \brief Writes string array entries in order with an explicit attribute for null elements.
        public XElement WriteStringArray(XElement xe, string paramName, IList<string?> values)
        {
            var hkparam = WriteParam(xe, paramName);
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
