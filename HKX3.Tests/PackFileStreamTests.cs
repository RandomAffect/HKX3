using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class PackFileStreamTests
    {
        private static readonly PropertyInfo OldHandleProperty = typeof(hkbEvaluateHandleModifier)
            .GetProperty("m_oldHandle", BindingFlags.Instance | BindingFlags.NonPublic)!;

        [TestMethod]
        public void ReadHKXAndWriteXMLPreserveValuesAndSharedReferences()
        {
            var header = HKXHeader.SkyrimSE();
            var expected = CreateRoot();
            using var hkx = new MemoryStream();
            Util.WriteHKX(PackFileFixture.Create(expected, header), hkx);
            var binaryOrder = ReadHKXObjectOrder(hkx);
            hkx.Position = 0;

            var packFile = Util.ReadHKX(hkx);

            Assert.IsTrue(expected.Equals(packFile.Root), "The HKX read lost fixture values.");
            Assert.AreEqual(header.FileVersion, packFile.Header.FileVersion);
            Assert.AreEqual(header.ContentsVersionString, packFile.Header.ContentsVersionString);
            CollectionAssert.AreEqual(binaryOrder, packFile.SortedObjects.Select(obj => obj.GetType().Name).ToArray());

            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;
            var document = XDocument.Load(xml);
            Assert.AreEqual(XName.Get("hkx3packfile"), document.Root?.Name);
            Assert.AreEqual((int?)header.FileVersion, (int?)document.Root!.Attribute("classversion"));
            Assert.AreEqual(header.ContentsVersionString, (string?)document.Root.Attribute("contentsversion"));

            xml.Position = 0;
            var actual = (hkRootLevelContainer)Util.ReadXML(xml, header).Root;
            Assert.IsTrue(packFile.Root.Equals(actual), "The XML output lost HKX values.");
            var binding = (hkaAnimationBinding)actual.m_namedVariants[0]!.m_variant!;
            Assert.AreSame(actual.m_namedVariants[2]!.m_variant, binding.m_animation);
        }

        [TestMethod]
        public void HKXThroughXMLPreservesNestedHierarchyAndDefinitionOrder()
        {
            var sharedFrame = new hkSimpleLocalFrame
            {
                m_name = "shared leaf",
                m_transform = Matrix4x4.CreateTranslation(1.5f, -2f, 3f)
            };
            var parentFrame = new hkSimpleLocalFrame
            {
                m_name = "parent frame",
                m_transform = Matrix4x4.Identity,
                m_children = new[] { sharedFrame }
            };
            var modifier = new hkbEvaluateHandleModifier
            {
                m_handle = new hkbHandle { m_animationBoneIndex = 11, m_frame = parentFrame },
                m_handlePositionOut = new Vector4(1.25f, -2.5f, 3.75f, 1f),
                m_isValidOut = true
            };
            OldHandleProperty.SetValue(modifier, new hkbHandle { m_animationBoneIndex = 17, m_frame = sharedFrame });
            var original = new hkRootLevelContainer
            {
                m_namedVariants = new[]
                {
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "modifier",
                        m_className = nameof(hkbEvaluateHandleModifier),
                        m_variant = modifier
                    },
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "parent frame",
                        m_className = nameof(hkSimpleLocalFrame),
                        m_variant = parentFrame
                    }
                }
            };
            var header = HKXHeader.SkyrimSE();
            var fromBinary = Util.ReadHKX(PackFileFixture.WriteHKX(original, header));
            Assert.AreEqual(original, (hkRootLevelContainer)fromBinary.Root);
            AssertHierarchyReferences((hkRootLevelContainer)fromBinary.Root);

            using var xml = new MemoryStream();
            Util.WriteXML(fromBinary, xml);
            xml.Position = 0;
            var fromXML = Util.ReadXML(xml, header);

            Assert.AreEqual(fromBinary.Root, fromXML.Root);
            AssertHierarchyReferences((hkRootLevelContainer)fromXML.Root);
            Assert.AreEqual(5, fromBinary.SortedObjects.Count);
            CollectionAssert.AreEqual(fromBinary.SortedObjects.ToArray(), fromXML.SortedObjects.ToArray());

            static void AssertHierarchyReferences(hkRootLevelContainer root)
            {
                var actualModifier = (hkbEvaluateHandleModifier)root.m_namedVariants[0]!.m_variant!;
                var parentFrame = (hkSimpleLocalFrame)root.m_namedVariants[1]!.m_variant!;
                var oldHandle = (hkbHandle)OldHandleProperty.GetValue(actualModifier)!;
                Assert.AreSame(parentFrame, actualModifier.m_handle!.m_frame);
                Assert.AreSame(parentFrame.m_children.Single(), oldHandle.m_frame);
                Assert.AreEqual((short)17, oldHandle.m_animationBoneIndex);
            }
        }

        [TestMethod]
        public void HKXThroughXMLPreservesIntegersAcrossCultures()
        {
            var source = new hkbBehaviorEventsInfo();
            source.ReadXML(new XMLDeserializer(), XElement.Parse("""
                <hkobject>
                  <hkparam name="characterId">18446744073709551615</hkparam>
                  <hkparam name="externalEventIds">-32768 -1 0 32767</hkparam>
                  <hkparam name="padding">-2147483648</hkparam>
                </hkobject>
                """));
            var header = HKXHeader.SkyrimSE();
            byte[] expected = PackFileFixture.WriteHKX(source, header);
            using var xml = new MemoryStream();
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                var writeCulture = (CultureInfo)CultureInfo.GetCultureInfo("sv-SE").Clone();
                writeCulture.NumberFormat.NegativeSign = "\u2212";
                CultureInfo.CurrentCulture = writeCulture;
                Util.WriteXML(Util.ReadHKX(expected), xml);
                xml.Position = 0;
                var node = XDocument.Load(xml).Descendants("hkobject").Single();
                var array = node.Elements("hkparam").Single(field => (string?)field.Attribute("name") == "externalEventIds");
                Assert.AreEqual("-32768 -1 0 32767", array.Value);
                Assert.AreEqual("-2147483648", node.Elements("hkparam")
                    .Single(field => (string?)field.Attribute("name") == "padding").Value);

                // Some runtimes accept an ASCII minus sign as a fallback for the Unicode minus sign.
                var readCulture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
                readCulture.NumberFormat.NegativeSign = "~";
                CultureInfo.CurrentCulture = readCulture;
                var reader = new XMLDeserializer();
                var fixedParameter = new XElement(array);
                fixedParameter.SetAttributeValue("type", "hkFixedArray4");
                var fixedLength = reader.ReadInt16CStyleArray(new XElement("hkobject", fixedParameter), "externalEventIds", 4);
                CollectionAssert.AreEqual(source.m_externalEventIds.ToArray(), fixedLength);

                xml.Position = 0;
                using var actual = new MemoryStream();
                Util.WriteHKX(Util.ReadXML(xml, header), actual);
                CollectionAssert.AreEqual(expected, actual.ToArray());

                array.Value = array.Value.Replace('-', '\u2212');
                CollectionAssert.AreEqual(source.m_externalEventIds.ToArray(),
                    reader.ReadInt16Array(node, "externalEventIds").ToArray());
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [TestMethod]
        public void XMLIntegerScalarsDistinguishOmittedFieldsAndEnforceTheirWidths()
        {
            var reader = new XMLDeserializer();
            Check(reader.ReadByte, "255", byte.MaxValue, "256");
            Check(reader.ReadSByte, "\u2212128", sbyte.MinValue, "-129");
            Check(reader.ReadInt16, "-32768", short.MinValue, "-32769");
            Check(reader.ReadUInt16, "65535", ushort.MaxValue, "65536");
            Check(reader.ReadInt32, "-2147483648", int.MinValue, "-2147483649");
            Check(reader.ReadUInt32, "4294967295", uint.MaxValue, "4294967296");
            Check(reader.ReadInt64, "-9223372036854775808", long.MinValue, "-9223372036854775809");
            Check(reader.ReadUInt64, "18446744073709551615", ulong.MaxValue, "18446744073709551616");

            static void Check<T>(Func<XElement, string, T> read, string valid, T expected, string overflow)
                where T : IBinaryInteger<T>
            {
                const string name = "m_value";
                var node = new XElement("hkobject");
                Assert.AreEqual(T.Zero, read(node, name));

                var parameter = new XElement("hkparam", new XAttribute("name", "value"));
                node.Add(parameter);
                Assert.ThrowsExactly<FormatException>(() => read(node, name));
                parameter.Value = valid;
                Assert.AreEqual(expected, read(node, name));
                parameter.Value = overflow;
                Assert.ThrowsExactly<OverflowException>(() => read(node, name));
            }
        }

        [TestMethod]
        public void HKXThroughXMLPreservesFloatingPointBitsAcrossCultures()
        {
            static hkaInterleavedUncompressedAnimation GetAnimation(IHavokObject root) =>
                (hkaInterleavedUncompressedAnimation)((hkRootLevelContainer)root).m_namedVariants[2]!.m_variant!;

            var header = HKXHeader.SkyrimSE();
            var root = CreateRoot();
            var animation = GetAnimation(root);
            const int negativeQuietNaNBits = unchecked((int)0xFFC54321);
            const int signalingNaNBits = 0x7F812345;
            var expectedBits = new[]
            {
                BitConverter.SingleToInt32Bits(MathF.BitIncrement(1f)),
                BitConverter.SingleToInt32Bits(float.Epsilon),
                BitConverter.SingleToInt32Bits(-float.Epsilon),
                BitConverter.SingleToInt32Bits(0.0f),
                BitConverter.SingleToInt32Bits(-0.0f),
                BitConverter.SingleToInt32Bits(float.MaxValue),
                BitConverter.SingleToInt32Bits(float.PositiveInfinity),
                BitConverter.SingleToInt32Bits(float.NegativeInfinity),
                negativeQuietNaNBits,
                signalingNaNBits
            };
            var values = expectedBits.Select(BitConverter.Int32BitsToSingle).ToArray();
            // Reuse the runtime-created value so constant folding cannot quiet the signaling NaN.
            animation.m_duration = values[^1];
            animation.m_floats = values;
            animation.m_numberOfFloatTracks = values.Length;
            var transform = animation.m_transforms[0];
            transform.M11 = values[0];
            transform.M12 = values[1];
            transform.M13 = BitConverter.Int32BitsToSingle(negativeQuietNaNBits);
            transform.M14 = values[4];
            transform.M34 = values[9];
            animation.m_transforms[0] = transform;

            var packFile = Util.ReadHKX(PackFileFixture.WriteHKX(root, header));
            using var xml = new MemoryStream();
            var originalCulture = CultureInfo.CurrentCulture;
            PackFile fromXML;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                Util.WriteXML(packFile, xml);
                xml.Position = 0;
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                fromXML = Util.ReadXML(xml, header);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            using var hkx = new MemoryStream();
            Util.WriteHKX(fromXML, hkx);
            hkx.Position = 0;
            var actual = GetAnimation(Util.ReadHKX(hkx).Root);
            Assert.AreEqual(signalingNaNBits, BitConverter.SingleToInt32Bits(actual.m_duration));
            CollectionAssert.AreEqual(expectedBits,
                actual.m_floats.Select(BitConverter.SingleToInt32Bits).ToArray());
            var actualTransform = actual.m_transforms.Single();
            CollectionAssert.AreEqual(new[] { expectedBits[0], expectedBits[1], negativeQuietNaNBits, expectedBits[4], expectedBits[9] },
                new[] { actualTransform.M11, actualTransform.M12, actualTransform.M13, actualTransform.M14, actualTransform.M34 }
                    .Select(BitConverter.SingleToInt32Bits).ToArray());
        }

        [TestMethod]
        [DataRow(false, "67452301 67452301EFCDAB89 0080 00000080 0000000000000080 2143C5FF 0080 230100000000F8FF")]
        [DataRow(true, "01234567 89ABCDEF01234567 8000 80000000 8000000000000000 FFC54321 8000 FFF8000000000123")]
        public void PrimitiveCodecPreservesBitsInBothByteOrders(bool bigEndian, string expectedHex)
        {
            const uint offset = 0x0123_4567;
            const ulong pointer = 0x89AB_CDEF_0123_4567;
            const int singleBits = unchecked((int)0xFFC5_4321);
            const ushort halfBits = 0x8000;
            const ulong doubleBits = 0xFFF8_0000_0000_0123;
            byte[] expected = Convert.FromHexString(expectedHex.Replace(" ", ""));
            using var stream = new MemoryStream();
            var writer = new BinaryWriterEx(bigEndian, uSizeLong: true, stream);
            writer.WriteUInt32(offset);
            writer.WriteUSize(pointer);
            writer.WriteInt16(short.MinValue);
            writer.WriteInt32(int.MinValue);
            writer.WriteInt64(long.MinValue);
            writer.WriteSingle(BitConverter.Int32BitsToSingle(singleBits));
            writer.WriteHalf(BitConverter.UInt16BitsToHalf(halfBits));
            writer.WriteDouble(BitConverter.UInt64BitsToDouble(doubleBits));

            CollectionAssert.AreEqual(expected, stream.ToArray());

            using var input = new ChunkedPrimitiveStream(expected);
            var reader = new BinaryReaderEx(bigEndian, uSizeLong: true, input);
            Assert.AreEqual(offset, reader.ReadUInt32());
            Assert.AreEqual(pointer, reader.ReadUSize());
            Assert.AreEqual(short.MinValue, reader.ReadInt16());
            Assert.AreEqual(int.MinValue, reader.ReadInt32());
            Assert.AreEqual(long.MinValue, reader.ReadInt64());
            Assert.AreEqual(singleBits, BitConverter.SingleToInt32Bits(reader.ReadSingle()));
            Assert.AreEqual(halfBits, BitConverter.HalfToUInt16Bits(reader.ReadHalf()));
            Assert.AreEqual(doubleBits, BitConverter.DoubleToUInt64Bits(reader.ReadDouble()));
            Assert.AreEqual(expected.LongLength, reader.Position);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void TruncatedPrimitiveReadsConsumeRemainingBytes(bool bigEndian)
        {
            Check(sizeof(ushort), reader => reader.ReadUInt16());
            Check(sizeof(uint), reader => reader.ReadUInt32());
            Check(sizeof(ulong), reader => reader.ReadUInt64());

            void Check(int width, Action<BinaryReaderEx> read)
            {
                using var input = new ChunkedPrimitiveStream(new byte[width]);
                var reader = new BinaryReaderEx(bigEndian, uSizeLong: false, input);
                reader.ReadByte();

                var error = Assert.ThrowsExactly<EndOfStreamException>(() => read(reader));

                Assert.AreEqual(reader.Length, reader.Position);
                if (bigEndian)
                    StringAssert.Contains(error.Message, "Remaining size of stream was smaller");
            }
        }

        [TestMethod]
        [DataRow(false, "AA67452301BB4523CC")]
        [DataRow(true, "AA01234567BB2345CC")]
        public void BinaryWriterFillsTypedReservationsWithoutMovingTheCursor(bool bigEndian, string expectedHex)
        {
            const string name = "offset";
            using var stream = new MemoryStream();
            var writer = new BinaryWriterEx(bigEndian, uSizeLong: false, stream: stream);
            writer.WriteByte(0xAA);
            writer.ReserveUInt32(name);
            Assert.ThrowsExactly<ArgumentException>(() => writer.ReserveUInt32(name));
            writer.WriteByte(0xBB);
            writer.ReserveInt16(name);
            writer.WriteByte(0xCC);
            CollectionAssert.AreEqual(Convert.FromHexString("AAFEFEFEFEBBFEFECC"), stream.ToArray());

            const long returnPosition = 2;
            writer.Position = returnPosition;
            Assert.ThrowsExactly<ArgumentException>(() => writer.FillUInt16(name, 0));

            writer.FillInt16(name, 0x2345);
            Assert.AreEqual(returnPosition, writer.Position);
            writer.FillUInt32(name, 0x0123_4567);
            Assert.AreEqual(returnPosition, writer.Position);

            Assert.ThrowsExactly<ArgumentException>(() => writer.FillUInt32(name, 0));
            Assert.AreEqual(returnPosition, writer.Position);
            CollectionAssert.AreEqual(Convert.FromHexString(expectedHex), stream.ToArray());
        }

        [TestMethod]
        public void XMLPreservesHalfScalarAndArrayBitsAcrossCultures()
        {
            const short signalingNaNBits = 0x7C15;
            const short negativeQuietNaNBits = unchecked((short)0xFE53);
            var expectedBits = new[]
            {
                BitConverter.HalfToInt16Bits((Half)0.3333f),
                BitConverter.HalfToInt16Bits(Half.Epsilon),
                BitConverter.HalfToInt16Bits(-Half.Epsilon),
                BitConverter.HalfToInt16Bits((Half)0),
                short.MinValue,
                BitConverter.HalfToInt16Bits(Half.PositiveInfinity),
                BitConverter.HalfToInt16Bits(Half.NegativeInfinity),
                signalingNaNBits,
                negativeQuietNaNBits
            };
            var values = expectedBits.Select(BitConverter.Int16BitsToHalf).ToArray();
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                var node = new XElement("hkobject");
                var writer = new XMLSerializer();
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                writer.WriteFloat(node, "scalar", BitConverter.Int16BitsToHalf(signalingNaNBits));
                writer.WriteFloatArray(node, "array", values);

                var reader = new XMLDeserializer();
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Assert.AreEqual(signalingNaNBits, BitConverter.HalfToInt16Bits(reader.ReadHalf(node, "scalar")));
                CollectionAssert.AreEqual(expectedBits,
                    reader.ReadHalfArray(node, "array").Select(BitConverter.HalfToInt16Bits).ToArray());
                node.Elements("hkparam").Single(field => (string?)field.Attribute("name") == "array")
                    .SetAttributeValue("type", $"hkFixedArray{values.Length}");
                CollectionAssert.AreEqual(expectedBits,
                    reader.ReadHalfCStyleArray(node, "array", (short)values.Length)
                        .Select(BitConverter.HalfToInt16Bits).ToArray());
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [TestMethod]
        public void XMLReadsLegacyNaNsWithoutTurningThemIntoZero()
        {
            var node = new XElement("hkobject",
                new XElement("hkparam", new XAttribute("name", "scalar"), "NaN"),
                new XElement("hkparam", new XAttribute("name", "vector"), "(-1.#IND00 0 0 0)"));
            var reader = new XMLDeserializer();

            Assert.IsTrue(float.IsNaN(reader.ReadSingle(node, "scalar")));
            Assert.IsTrue(Half.IsNaN(reader.ReadHalf(node, "scalar")));
            Assert.AreEqual(0xFFC0_0000u, BitConverter.SingleToUInt32Bits(reader.ReadVector4(node, "vector").X));
        }

        [TestMethod]
        [DataRow("NaN:7F800000", "NaN:7C00")]
        [DataRow("NaN:3FC00000", "NaN:3E00")]
        [DataRow("NaN:1234", "NaN:12")]
        [DataRow("NaN:7FC0000G", "NaN:7E0G")]
        public void XMLRejectsMalformedNaNBitPatterns(string singleToken, string halfToken)
        {
            var node = new XElement("hkobject",
                new XElement("hkparam", new XAttribute("name", "single"), singleToken),
                new XElement("hkparam", new XAttribute("name", "half"), halfToken));
            var reader = new XMLDeserializer();

            Assert.ThrowsExactly<FormatException>(() => reader.ReadSingle(node, "single"));
            Assert.ThrowsExactly<FormatException>(() => reader.ReadHalf(node, "half"));
        }

        [TestMethod]
        public void XMLOptionalScalarsDistinguishOmittedFieldsFromEmptyFields()
        {
            var node = XElement.Parse("""
                <hkobject>
                  <hkparam name="empty"/>
                  <hkparam name="enabled">true</hkparam>
                  <hkparam name="legacyType">4294967295</hkparam>
                </hkobject>
                """);
            var reader = new XMLDeserializer();

            Assert.IsFalse(reader.ReadBoolean(node, "missing"));
            Assert.AreEqual((ushort)0, BitConverter.HalfToUInt16Bits(reader.ReadHalf(node, "missing")));
            Assert.AreEqual(0u, BitConverter.SingleToUInt32Bits(reader.ReadSingle(node, "missing")));
            Assert.AreEqual((short)0, reader.ReadFlag<RoleFlags, short>(node, "missing"));
            Assert.AreEqual((sbyte)0, reader.ReadEnum<VariableType, sbyte>(node, "missing"));

            Assert.ThrowsExactly<FormatException>(() => reader.ReadBoolean(node, "empty"));
            Assert.ThrowsExactly<FormatException>(() => reader.ReadHalf(node, "empty"));
            Assert.ThrowsExactly<FormatException>(() => reader.ReadSingle(node, "empty"));
            Assert.AreEqual((short)0, reader.ReadFlag<RoleFlags, short>(node, "empty"));
            Assert.ThrowsExactly<KeyNotFoundException>(() => reader.ReadEnum<VariableType, sbyte>(node, "empty"));

            Assert.IsTrue(reader.ReadBoolean(node, "enabled"));
            Assert.AreEqual((sbyte)-1, reader.ReadEnum<VariableType, sbyte>(node, "legacyType"));
        }

        [TestMethod]
        public void WriteXMLPreservesPhysicalHKXObjectOrder()
        {
            using var hkx = new MemoryStream();
            new PackFileSerializer().Serialize(CreateRoot(), new BinaryWriterEx(hkx), HKXHeader.SkyrimSE());
            var binaryOrder = ReadHKXObjectOrder(hkx);
            CollectionAssert.AreEqual(new[]
            {
                nameof(hkRootLevelContainer), nameof(hkaAnimationBinding),
                nameof(hkMemoryResourceContainer), nameof(hkaInterleavedUncompressedAnimation)
            }, binaryOrder, "The fixture must store the resource before the binding's animation.");

            hkx.Position = 0;
            var packFile = Util.ReadHKX(hkx);
            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;

            var documentRoot = XDocument.Load(xml).Root!;
            var definitions = documentRoot.Elements("hksection")
                .Single(section => (string?)section.Attribute("name") == "__data__")
                .Elements("hkobject")
                .ToArray();
            var xmlOrder = definitions.Select(obj => (string?)obj.Attribute("class")).ToArray();

            CollectionAssert.AreEqual(binaryOrder, xmlOrder,
                $"HKX order: {string.Join(", ", binaryOrder)}. XML order: {string.Join(", ", xmlOrder)}.");
            var ids = definitions.Select(obj => obj.Attribute("name")!.Value).ToArray();
            Assert.IsTrue(ids.All(id => Uri.IsWellFormedUriString(id, UriKind.Absolute)));
            Assert.AreEqual(definitions.Length, ids.Distinct().Count());
            Assert.AreEqual(ids[0], (string?)documentRoot.Attribute("toplevelobject"));
            Assert.AreEqual(ids[3], definitions[1].Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "animation").Value);
        }

        [TestMethod]
        public void RootOnlyWriterPreservesFirstDiscoveryOrderAcrossDeferredPointers()
        {
            var deep = new hkSimpleLocalFrame { m_name = "deep" };
            var shared = new hkSimpleLocalFrame { m_name = "shared" };
            var right = new hkSimpleLocalFrame { m_name = "right" };
            var secondChild = new hkSimpleLocalFrame { m_name = "second child", m_parentFrame = right };
            var firstChild = new hkSimpleLocalFrame { m_name = "first child", m_children = new[] { deep, shared } };
            var left = new hkSimpleLocalFrame
            {
                m_name = "left",
                m_children = new hkLocalFrame?[] { firstChild, shared, null, secondChild }
            };
            var root = new hkSimpleLocalFrame
            {
                m_name = "root",
                m_parentFrame = left,
                m_children = new[] { left, right, shared, left }
            };
            left.m_parentFrame = root;
            right.m_children = new[] { shared, secondChild };

            var header = HKXHeader.SkyrimSE();
            using var output = new MemoryStream();
            new PackFileSerializer().Serialize(root, new BinaryWriterEx(output), header);
            byte[] actual = output.ToArray();

            var orderedDefinitions = new Dictionary<uint, IHavokObject>
            {
                [0] = root,
                [1] = left,
                [2] = firstChild,
                [3] = deep,
                [4] = secondChild,
                [5] = right,
                [6] = shared
            };
            using var expected = new MemoryStream();
            Util.WriteHKX(new PackFile(header, root, orderedDefinitions), expected);
            CollectionAssert.AreEqual(expected.ToArray(), actual);
        }

        [TestMethod]
        public void XMLKeepsSameClassDefinitionOrderAndRestoresTheirReferences()
        {
            var first = new hkSimpleLocalFrame { m_name = "first" };
            var second = new hkSimpleLocalFrame { m_name = "second" };
            first.m_parentFrame = second;
            second.m_parentFrame = first;
            var root = new hkSimpleLocalFrame
            {
                m_name = "root",
                m_children = new hkLocalFrame?[] { second, null, first, second }
            };
            var header = HKXHeader.SkyrimSE();
            var packFile = new PackFile(header, root, new Dictionary<uint, IHavokObject>
            {
                [0] = first,
                [16] = root,
                [32] = second
            });

            using var xml = new MemoryStream();
            var serializer = new XMLSerializer();
            serializer.Serialize(packFile, xml);
            using var repeatedXML = new MemoryStream();
            serializer.Serialize(packFile, repeatedXML);
            CollectionAssert.AreEqual(xml.ToArray(), repeatedXML.ToArray());

            xml.Position = 0;
            var documentRoot = XDocument.Load(xml).Root!;
            var definitions = documentRoot.Element("hksection")!.Elements("hkobject").ToArray();
            var ids = definitions.Select(obj => obj.Attribute("name")!.Value).ToArray();
            Assert.IsTrue(ids.All(id => Uri.IsWellFormedUriString(id, UriKind.Absolute)));
            Assert.AreEqual(definitions.Length, ids.Distinct().Count());
            CollectionAssert.AreEqual(new[] { "first", "root", "second" },
                definitions.Select(obj => obj.Elements("hkparam")
                    .Single(parameter => (string?)parameter.Attribute("name") == "name").Value).ToArray());
            Assert.AreEqual(ids[1], (string?)documentRoot.Attribute("toplevelobject"));
            Assert.AreEqual($"{ids[2]} null {ids[0]} {ids[2]}", definitions[1].Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "children").Value);

            xml.Position = 0;
            var actual = (hkSimpleLocalFrame)Util.ReadXML(xml, header).Root;
            Assert.AreEqual("root", actual.m_name);
            Assert.IsNull(actual.m_children[1]);
            var secondDefinition = actual.m_children[0] as hkSimpleLocalFrame;
            var firstDefinition = actual.m_children[2] as hkSimpleLocalFrame;
            Assert.IsNotNull(secondDefinition);
            Assert.IsNotNull(firstDefinition);
            Assert.AreSame(secondDefinition, actual.m_children[3]);
            Assert.AreSame(firstDefinition, secondDefinition.m_parentFrame);
            Assert.AreSame(secondDefinition, firstDefinition.m_parentFrame);
        }

        [TestMethod]
        public void NormalizeXMLObjectIdsReplacesLegacyNumbersAndRetainsUrisAndReferences()
        {
            const string uri = "urn:uuid:179ca8bd-a09f-41a3-92c9-fde69e7ddf31";
            string input = $$"""
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="#0042">
                  <hksection name="__data__">
                    <hkobject name="{{uri}}" class="hkSimpleLocalFrame">
                      <hkparam name="name">existing</hkparam>
                      <hkparam name="parentFrame">7</hkparam>
                    </hkobject>
                    <hkobject name="#0042" class="hkSimpleLocalFrame">
                      <hkparam name="name">#0042</hkparam>
                      <hkparam name="children" numelements="4">7 {{uri}} <!-- keep this comment -->null <![CDATA[7]]></hkparam>
                    </hkobject>
                    <hkobject name="7" class="hkSimpleLocalFrame">
                      <hkparam name="name">integer</hkparam>
                      <hkparam name="parentFrame">#0042</hkparam>
                    </hkobject>
                    <hkobject name="18" class="hkSimpleLocalFrame">
                      <hkparam name="name">disconnected</hkparam>
                      <hkparam name="parentFrame">7</hkparam>
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """;
            var header = HKXHeader.SkyrimSE();
            using var sourceXML = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(input));
            using var normalizedXML = new MemoryStream();

            Util.NormalizeXMLObjectIds(sourceXML, normalizedXML);

            normalizedXML.Position = 0;
            var documentRoot = XDocument.Load(normalizedXML).Root!;
            var definitions = documentRoot.Element("hksection")!.Elements("hkobject").ToArray();
            var ids = definitions.Select(definition => definition.Attribute("name")!.Value).ToArray();
            CollectionAssert.AreEqual(new[] { "existing", "#0042", "integer", "disconnected" },
                definitions.Select(definition => definition.Elements("hkparam")
                    .Single(param => (string?)param.Attribute("name") == "name").Value).ToArray());
            Assert.IsTrue(ids.All(id => Uri.IsWellFormedUriString(id, UriKind.Absolute)));
            Assert.AreEqual(definitions.Length, ids.Distinct().Count());
            Assert.AreEqual(uri, ids[0]);
            Assert.AreEqual(ids[1], (string?)documentRoot.Attribute("toplevelobject"));
            Assert.AreEqual(" keep this comment ", documentRoot.DescendantNodes().OfType<XComment>().Single().Value);
            Assert.AreEqual(ids[2], definitions[3].Elements("hkparam")
                .Single(param => (string?)param.Attribute("name") == "parentFrame").Value);

            normalizedXML.Position = 0;
            var packFile = Util.ReadXML(normalizedXML, header);
            var root = (hkSimpleLocalFrame)packFile.Root;
            var integerChild = root.m_children[0] as hkSimpleLocalFrame;
            var uriChild = root.m_children[1] as hkSimpleLocalFrame;
            Assert.IsNotNull(integerChild);
            Assert.IsNotNull(uriChild);
            Assert.AreEqual("integer", integerChild.m_name);
            Assert.AreEqual("existing", uriChild.m_name);
            Assert.AreSame(root, integerChild.m_parentFrame);
            Assert.AreSame(integerChild, uriChild.m_parentFrame);
            Assert.IsNull(root.m_children[2]);
            Assert.AreSame(integerChild, root.m_children[3]);

            using var rewrittenXML = new MemoryStream();
            Util.WriteXML(packFile, rewrittenXML);
            rewrittenXML.Position = 0;
            CollectionAssert.AreEqual(ids, XDocument.Load(rewrittenXML).Root!.Element("hksection")!
                .Elements("hkobject").Select(definition => definition.Attribute("name")!.Value).ToArray());
        }

        [TestMethod]
        public void HKXThroughXMLPreservesMemoryResourceParent()
        {
            var parent = new hkMemoryResourceContainer { m_name = "parent" };
            var child = new hkMemoryResourceContainer { m_name = "child" };
            var parentProperty = typeof(hkMemoryResourceContainer).GetProperty("m_parent",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            parentProperty.SetValue(child, parent);
            var header = HKXHeader.SkyrimSE();
            var packFile = Util.ReadHKX(PackFileFixture.WriteHKX(child, header));

            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;
            var definitions = XDocument.Load(xml).Root!.Element("hksection")!.Elements("hkobject").ToArray();
            Assert.AreEqual(2, definitions.Length);
            Assert.AreEqual((string?)definitions[1].Attribute("name"), definitions[0].Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "parent").Value);

            xml.Position = 0;
            var actual = (hkMemoryResourceContainer)Util.ReadXML(xml, header).Root;
            Assert.AreEqual("child", actual.m_name);
            Assert.AreEqual("parent", ((hkMemoryResourceContainer)parentProperty.GetValue(actual)!).m_name);
        }

        [TestMethod]
        public void HKXThroughXMLPreservesInlineHandleAndItsFrameReference()
        {
            var modifier = new hkbEvaluateHandleModifier();
            var reader = new XMLDeserializer();
            modifier.ReadXML(reader, XElement.Parse("""
                <hkobject>
                  <hkparam name="memSizeAndFlags">42</hkparam>
                  <hkparam name="referenceCount">-3</hkparam>
                  <hkparam name="padModifier" type="hkFixedArray3">true false true</hkparam>
                </hkobject>
                """));
            OldHandleProperty.SetValue(modifier, new hkbHandle
            {
                m_animationBoneIndex = 17,
                m_frame = new hkSimpleLocalFrame { m_name = "local frame" }
            });
            var header = HKXHeader.SkyrimSE();
            var packFile = Util.ReadHKX(PackFileFixture.WriteHKX(modifier, header));

            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;
            var definitions = XDocument.Load(xml).Root!.Element("hksection")!.Elements("hkobject").ToArray();
            CollectionAssert.AreEqual(new[] { nameof(hkbEvaluateHandleModifier), nameof(hkSimpleLocalFrame) },
                definitions.Select(obj => (string?)obj.Attribute("class")).ToArray());
            Assert.AreEqual((ushort)42, reader.ReadUInt16(definitions[0], "memSizeAndFlags"));
            Assert.AreEqual((short)-3, reader.ReadInt16(definitions[0], "referenceCount"));
            CollectionAssert.AreEqual(new[] { true, false, true },
                reader.ReadBooleanCStyleArray(definitions[0], "padModifier", 3));
            var inlineHandle = definitions[0].Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "oldHandle").Element("hkobject")!;
            Assert.AreEqual((string?)definitions[1].Attribute("name"), inlineHandle.Elements("hkparam")
                .Single(parameter => (string?)parameter.Attribute("name") == "frame").Value);

            xml.Position = 0;
            var actual = (hkbEvaluateHandleModifier)Util.ReadXML(xml, header).Root;
            Assert.AreEqual(packFile.Root, actual);
            var oldHandle = (hkbHandle)OldHandleProperty.GetValue(actual)!;
            Assert.AreEqual((short)17, oldHandle.m_animationBoneIndex);
            Assert.AreEqual("local frame", ((hkSimpleLocalFrame)oldHandle.m_frame!).m_name);
        }

        [TestMethod]
        public void ReadXMLUsesRootLevelContainerWhenToplevelObjectIsOmitted()
        {
            const string xmlText = """
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1">
                  <hksection name="__data__">
                    <hkobject name="urn:uuid:74450464-0586-407a-9688-26fc27902181" class="hkRootLevelContainer" signature="0x2772c11e" />
                  </hksection>
                </hkx3packfile>
                """;
            using var xml = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xmlText));

            var root = Util.ReadXML(xml, HKXHeader.SkyrimSE()).Root;

            Assert.IsInstanceOfType(root, typeof(hkRootLevelContainer));
        }

        [TestMethod]
        public void XMLPackFileRestoresHeaderSignaturesAndDefinitionOrder()
        {
            var child = new hkSimpleLocalFrame { m_name = "  \t\r\n  ", Signature = 456 };
            var root = new hkSimpleLocalFrame { m_name = "  root  ", Signature = 123, m_children = new[] { child } };
            byte[] headerFixture = PackFileFixture.WriteHKXWithHeaderMetadata(userTag: 29, flags: 0x200, maxPredicate: 7);
            var header = Util.ReadHKX(headerFixture).Header;
            var input = new PackFile(header, root, new Dictionary<uint, IHavokObject> { [0] = child, [16] = root });
            using var xml = new MemoryStream();
            Util.WriteXML(input, xml);

            xml.Position = 0;
            var template = HKXHeader.SkyrimSE();
            int originalUserTag = template.UserTag;
            int originalFlags = template.Flags;
            short originalMaxPredicate = template.MaxPredicate;
            var actual = Util.ReadXML(xml, template);
            var rootDefinition = (hkSimpleLocalFrame)actual.Root;
            var childDefinition = rootDefinition.m_children.Single() as hkSimpleLocalFrame;
            Assert.IsNotNull(childDefinition);

            Assert.AreEqual(header.FileVersion, actual.Header.FileVersion);
            Assert.AreEqual(header.ContentsVersionString, actual.Header.ContentsVersionString);
            Assert.AreEqual(template.Endian, actual.Header.Endian);
            Assert.AreEqual(header.UserTag, actual.Header.UserTag);
            Assert.AreEqual(header.Flags, actual.Header.Flags);
            Assert.AreEqual(header.MaxPredicate, actual.Header.MaxPredicate);
            Assert.AreEqual(originalUserTag, template.UserTag);
            Assert.AreEqual(originalFlags, template.Flags);
            Assert.AreEqual(originalMaxPredicate, template.MaxPredicate);
            Assert.AreEqual(root.Signature, rootDefinition.Signature);
            Assert.AreEqual(child.Signature, childDefinition.Signature);
            Assert.AreEqual(root.m_name, rootDefinition.m_name);
            Assert.AreEqual(child.m_name, childDefinition.m_name);
            Assert.AreSame(childDefinition, actual.SortedObjects[0]);
            Assert.AreSame(rootDefinition, actual.SortedObjects[1]);

            using var binary = new MemoryStream();
            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(actual, binary));
            StringAssert.Contains(error.Message, nameof(hkSimpleLocalFrame));
            StringAssert.Contains(error.Message, "0x000001C8 and 0x0000007B");
            Assert.AreEqual(0L, binary.Length);
        }

        [TestMethod]
        [DataRow("late", "root", "early")]
        [DataRow("root", "early", "late")]
        public void XMLPackFilePreservesDocumentOrderWithOutOfOrderIds(string first, string second, string third)
        {
            const string earlyId = "urn:uuid:00000000-0000-4000-8000-000000000009";
            const string rootId = "urn:uuid:99999999-9999-4999-8999-999999999999";
            const string lateId = "urn:uuid:01000000-0000-4000-8000-000000000000";
            var definitions = new Dictionary<string, XElement>
            {
                ["early"] = Frame(earlyId, "early"),
                ["root"] = Frame(rootId, "root", new XElement("hkparam", new XAttribute("name", "children"),
                    new XAttribute("numelements", 3), $"{lateId} {earlyId} {lateId}")),
                ["late"] = Frame(lateId, "late", new XElement("hkparam", new XAttribute("name", "parentFrame"), earlyId))
            };
            var document = new XDocument(new XElement("hkx3packfile",
                new XAttribute("classversion", 8), new XAttribute("contentsversion", "hk_2010.2.0-r1"),
                new XAttribute("usertag", 0), new XAttribute("flags", 0), new XAttribute("maxpredicate", -1),
                new XAttribute("toplevelobject", rootId),
                new XElement("hksection", new XAttribute("name", "__data__"), definitions[first], definitions[second], definitions[third])));
            using var xml = new MemoryStream();
            document.Save(xml);
            xml.Position = 0;

            var packFile = Util.ReadXML(xml, HKXHeader.SkyrimSE());
            var root = (hkSimpleLocalFrame)packFile.Root;
            var sortedObjects = packFile.SortedObjects.Cast<hkSimpleLocalFrame>().ToArray();

            CollectionAssert.AreEqual(new[] { first, second, third }, sortedObjects.Select(frame => frame.m_name).ToArray());
            Assert.AreSame(root, sortedObjects.Single(frame => frame.m_name == "root"));
            var late = sortedObjects.Single(frame => frame.m_name == "late");
            Assert.AreSame(root.m_children[0], late);
            Assert.AreSame(root.m_children[1], sortedObjects.Single(frame => frame.m_name == "early"));
            Assert.AreSame(root.m_children[0], root.m_children[2]);
            Assert.AreSame(root.m_children[1], late.m_parentFrame);

            static XElement Frame(string id, string name, params XElement[] fields) =>
                new XElement("hkobject", new XAttribute("name", id), new XAttribute("class", nameof(hkSimpleLocalFrame)),
                    new XElement("hkparam", new XAttribute("name", "name"), name), fields);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void WriteHKXPreservesXMLDefinitionOrderWithRootInTheMiddle(bool includeSidecar)
        {
            const string input = """
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd">
                  <hksection name="__data__">
                    <hkobject name="urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56" class="hkSimpleLocalFrame">
                      <hkparam name="name">first</hkparam>
                      <hkparam name="children" numelements="2">urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7 urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7</hkparam>
                    </hkobject>
                    <hkobject name="urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd" class="hkRootLevelContainer">
                      <hkparam name="namedVariants" numelements="2">
                        <hkobject name="urn:uuid:6b149cc5-c9a5-44a2-8c2a-8292ef250835">
                          <hkparam name="name">Last variant</hkparam>
                          <hkparam name="className">hkSimpleLocalFrame</hkparam>
                          <hkparam name="variant">urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7</hkparam>
                        </hkobject>
                        <hkobject name="urn:uuid:6b149cc5-c9a5-44a2-8c2a-8292ef250836">
                          <hkparam name="name">First variant</hkparam>
                          <hkparam name="className">hkSimpleLocalFrame</hkparam>
                          <hkparam name="variant">urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56</hkparam>
                        </hkobject>
                      </hkparam>
                    </hkobject>
                    <hkobject name="urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7" class="hkSimpleLocalFrame">
                      <hkparam name="name">last</hkparam>
                      <hkparam name="parentFrame">urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56</hkparam>
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """;
            using var xml = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(input));
            var packFile = Util.ReadXML(xml, HKXHeader.SkyrimSE());
            int originalRootOffset = packFile.Header.ContentsSectionOffset;
            int originalClassOffset = packFile.Header.ContentsClassNameSectionOffset;
            using var hkx = new MemoryStream();
            using var sidecar = new MemoryStream();

            if (includeSidecar)
                Util.WriteHKX(packFile, hkx, sidecar);
            else
                Util.WriteHKX(packFile, hkx);

            var definitions = BinaryWriterOracle.ReadDefinitionsByOffset(hkx);
            CollectionAssert.AreEqual(new[] { nameof(hkSimpleLocalFrame), nameof(hkRootLevelContainer), nameof(hkSimpleLocalFrame) },
                definitions.Select(definition => definition.ClassName).ToArray());
            var headerReader = new BinaryReaderEx(hkx) { Position = 0x18 };
            Assert.AreEqual(2, headerReader.ReadInt32());
            Assert.AreEqual(definitions[1].Offset, headerReader.ReadUInt32());
            Assert.AreEqual(0, headerReader.ReadInt32());
            Assert.AreEqual(definitions[1].ClassOffset, headerReader.ReadUInt32());
            Assert.AreEqual(originalRootOffset, packFile.Header.ContentsSectionOffset);
            Assert.AreEqual(originalClassOffset, packFile.Header.ContentsClassNameSectionOffset);

            hkx.Position = 0;
            sidecar.Position = 0;
            var reloaded = includeSidecar ? Util.ReadHKX(hkx, sidecar) : Util.ReadHKX(hkx);
            var root = (hkRootLevelContainer)reloaded.Root;
            var first = (hkSimpleLocalFrame)reloaded.SortedObjects[0];
            var last = (hkSimpleLocalFrame)reloaded.SortedObjects[2];
            Assert.AreEqual("first", first.m_name);
            Assert.AreEqual("last", last.m_name);
            Assert.AreSame(root, reloaded.SortedObjects[1]);
            Assert.AreSame(last, root.m_namedVariants[0]!.m_variant);
            Assert.AreSame(first, root.m_namedVariants[1]!.m_variant);
            Assert.AreEqual(2, first.m_children.Count);
            Assert.AreSame(last, first.m_children[0]);
            Assert.AreSame(last, first.m_children[1]);
            Assert.AreSame(first, last.m_parentFrame);

            var rootOnly = Util.ReadHKX(PackFileFixture.WriteHKX(reloaded.Root, reloaded.Header));
            Assert.IsInstanceOfType(rootOnly.Root, typeof(hkRootLevelContainer));
            Assert.AreSame(rootOnly.Root, rootOnly.SortedObjects[0]);
            Assert.AreEqual(0, rootOnly.Header.ContentsSectionOffset);
            Assert.AreEqual((int)definitions[1].Offset, reloaded.Header.ContentsSectionOffset);

            if (includeSidecar)
            {
                using var output = new MemoryStream();
                Util.WriteXML(reloaded, output);
                output.Position = 0;
                var document = XDocument.Load(output);
                Assert.AreEqual("urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd", (string?)document.Root!.Attribute("toplevelobject"));
                CollectionAssert.AreEqual(new[] { "urn:uuid:45bc3c61-6935-40c5-bad5-4b0320f9fd56", "urn:uuid:807e26af-cd72-438f-9ed7-32ee66b096bd", "urn:uuid:a58e373b-e179-4f88-ae30-7329c394b7c7" },
                    document.Root.Element("hksection")!.Elements("hkobject")
                        .Select(definition => (string?)definition.Attribute("name")).ToArray());
            }
        }

        [TestMethod]
        [DataRow(1, 0)]
        [DataRow(2, -1)]
        [DataRow(2, 1)]
        [DataRow(2, int.MaxValue)]
        public void ReadHKXRejectsInvalidRootLocation(int rootSection, int rootOffset)
        {
            using var hkx = new MemoryStream();
            Util.WriteHKX(PackFileFixture.Create(new hkRootLevelContainer(), HKXHeader.SkyrimSE()), hkx);
            var headerWriter = new BinaryWriterEx(hkx) { Position = 0x18 };
            headerWriter.WriteInt32(rootSection);
            headerWriter.WriteInt32(rootOffset);
            hkx.Position = 0;

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(hkx));
        }

        [TestMethod]
        public void WriteHKXRejectsPointerToAnUnscheduledDefinitionBeforeWritingOutput()
        {
            var packFile = new PackFile(HKXHeader.SkyrimSE(), new FrameWithUnannotatedPointer(),
                new Dictionary<uint, IHavokObject>());
            using var hkx = new MemoryStream();

            Assert.ThrowsExactly<InvalidDataException>(() =>
                new PackFileSerializer().Serialize(packFile, new BinaryWriterEx(hkx)));
            Assert.AreEqual(0L, hkx.Length);
        }

        [TestMethod]
        public void HKXThroughXMLPreservesRotationWComponents()
        {
            var rotation = new Matrix4x4 { M14 = 7.25f, M24 = -0.0f, M34 = BitConverter.Int32BitsToSingle(0x7F812345) };
            var root = new hkpSetLocalRotationsConstraintAtom { m_rotationA = rotation };
            var header = HKXHeader.SkyrimSE();
            var input = Util.ReadHKX(PackFileFixture.WriteHKX(root, header));
            using var xml = new MemoryStream();
            Util.WriteXML(input, xml);
            xml.Position = 0;
            var actual = Util.ReadXML(xml, header);
            using var hkx = new MemoryStream();
            Util.WriteHKX(actual, hkx);
            hkx.Position = 0;
            var roundTrip = (hkpSetLocalRotationsConstraintAtom)Util.ReadHKX(hkx).Root;

            CollectionAssert.AreEqual(new[] { rotation.M14, rotation.M24, rotation.M34 }.Select(BitConverter.SingleToInt32Bits).ToArray(),
                new[] { roundTrip.m_rotationA.M14, roundTrip.m_rotationA.M24, roundTrip.m_rotationA.M34 }.Select(BitConverter.SingleToInt32Bits).ToArray());
        }

        [TestMethod]
        public void HKXThroughXMLPreservesTransformWComponents()
        {
            var scalarBits = new[] { 0x40E8_0000, int.MinValue, 0x7F81_2345, 0 };
            var childBits = new[] { 0x3F00_0000, 0, unchecked((int)0xC020_0000), 0x3E80_0000 };
            var defaults = new[] { 0, 0, 0, 0x3F80_0000 };
            var shape = new hkpShapeInfo
            {
                m_transform = TransformFromWBits(scalarBits),
                m_childTransforms = new[] { Matrix4x4.Identity, TransformFromWBits(childBits) }
            };
            var header = HKXHeader.SkyrimSE();
            byte[] hkx = PackFileFixture.WriteHKX(shape, header);
            var original = Util.ReadHKX(hkx);
            AssertStoredWBits((hkpShapeInfo)original.Root);

            using var xml = new MemoryStream();
            Util.WriteXML(original, xml);
            xml.Position = 0;
            var fromXML = Util.ReadXML(xml, header);
            AssertStoredWBits((hkpShapeInfo)fromXML.Root);

            using var roundTrip = new MemoryStream();
            Util.WriteHKX(fromXML, roundTrip);
            CollectionAssert.AreEqual(hkx, roundTrip.ToArray());

            void AssertStoredWBits(hkpShapeInfo actual)
            {
                CollectionAssert.AreEqual(scalarBits, WBits(actual.m_transform));
                Assert.AreEqual(2, actual.m_childTransforms.Count);
                CollectionAssert.AreEqual(defaults, WBits(actual.m_childTransforms[0]));
                CollectionAssert.AreEqual(childBits, WBits(actual.m_childTransforms[1]));
            }

            static int[] WBits(Matrix4x4 value) => new[] { value.M14, value.M24, value.M34, value.M44 }
                .Select(BitConverter.SingleToInt32Bits).ToArray();

            static Matrix4x4 TransformFromWBits(int[] bits)
            {
                var w = bits.Select(BitConverter.Int32BitsToSingle).ToArray();
                return new Matrix4x4(1, 0, 0, w[0], 0, 1, 0, w[1], 0, 0, 1, w[2], 2, 3, 4, w[3]);
            }
        }

        [TestMethod]
        public void XMLTransformsWithoutWComponentsUseAffineDefaults()
        {
            const string transform = "(1 0 0)(0 1 0)(0 0 1)(2 3 4)";
            var node = new XElement("hkobject",
                new XElement("hkparam", new XAttribute("name", "scalar"), transform),
                new XElement("hkparam", new XAttribute("name", "array"), new XAttribute("numelements", 1), transform));
            var reader = new XMLDeserializer();
            var expected = Matrix4x4.CreateTranslation(2, 3, 4);

            Assert.AreEqual(expected, reader.ReadTransform(node, "scalar"));
            Assert.AreEqual(expected, reader.ReadTransformArray(node, "array").Single());
        }

        [TestMethod]
        public void XMLOmitsOnlyBitwiseDefaultWComponents()
        {
            const string attribute = "wcomponents";
            var node = new XElement("hkobject");
            var writer = new XMLSerializer();
            var negativeZero = Matrix4x4.Identity;
            negativeZero.M24 = BitConverter.Int32BitsToSingle(int.MinValue);

            Assert.IsNull(writer.WriteMatrix3(node, "matrix", Matrix4x4.Identity).Attribute(attribute));
            Assert.IsNull(writer.WriteTransformArray(node, "transforms", new[] { Matrix4x4.Identity }).Attribute(attribute));
            Assert.AreEqual("0 -0 0", (string?)writer.WriteMatrix3(node, "signedZero", negativeZero).Attribute(attribute));
            Assert.AreEqual("0 0 0 1 0 -0 0 1", (string?)writer.WriteTransformArray(node, "signedZeroTransforms",
                new[] { Matrix4x4.Identity, negativeZero }).Attribute(attribute));

            Assert.IsNull(writer.WriteQSTransform(node, "quaternion", negativeZero).Attribute(attribute));
            var quaternion = new XMLDeserializer().ReadQSTransform(node, "quaternion");
            Assert.AreEqual(int.MinValue, BitConverter.SingleToInt32Bits(quaternion.M24));
        }

        [TestMethod]
        public void XMLQSTransformArrayStoresOnlyTheOmittedWComponents()
        {
            var node = new XElement("hkobject");
            var matrices = new[] { default(Matrix4x4), new Matrix4x4 { M14 = 6, M24 = 8, M34 = 9 } };
            var parameter = new XMLSerializer().WriteQSTransformArray(node, "transforms", matrices);
            Assert.AreEqual("0 0 6 9", (string?)parameter.Attribute("wcomponents"));

            var reader = new XMLDeserializer();
            CollectionAssert.AreEqual(matrices, reader.ReadQSTransformArray(node, "transforms").ToArray());

            parameter.SetAttributeValue("wcomponents", "0 0 6 8 9");
            var error = Assert.ThrowsExactly<FormatException>(() => reader.ReadQSTransformArray(node, "transforms"));
            Assert.AreEqual("Invalid W component count for 'transforms'.", error.Message);
        }

        [TestMethod]
        public void SanitizeHKXNormalizesTransformsAndOrdersGlobalFixups()
        {
            var shape = new hkpShapeInfo
            {
                m_transform = Matrix4x4.CreateTranslation(2, 3, 4),
                m_childTransforms = new[] { Matrix4x4.Identity, Matrix4x4.CreateTranslation(-3, 5, 7) }
            };
            var matrix = Matrix4x4.Identity;
            matrix.M14 = 13;
            matrix.M44 = 17;
            var attachment = new hkaBoneAttachment { m_boneFromAttachment = matrix };
            var skeleton = new hkaSkeleton
            {
                m_referencePose = new[] { new Matrix4x4(2, 3, 4, 13, 0.6f, 0, 0, 0.8f, 1, 1, 1, 17, 0, 0, 0, 0) }
            };
            var root = new hkRootLevelContainer { m_namedVariants = new[] { Variant(shape), Variant(attachment), Variant(skeleton) } };
            var header = HKXHeader.SkyrimSE();
            byte[] expected = PackFileFixture.WriteHKX(root, header);
            using var fixture = new MemoryStream(expected);
            var definitions = BinaryWriterOracle.ReadDefinitionsByOffset(fixture);
            var shapeDefinition = definitions.Single(entry => entry.ClassName == nameof(hkpShapeInfo));
            var attachmentDefinition = definitions.Single(entry => entry.ClassName == nameof(hkaBoneAttachment));
            var reader = new BinaryReaderEx(fixture) { Position = 0xB4 };
            uint dataStart = reader.ReadUInt32();
            uint localFixupsStart = dataStart + reader.ReadUInt32();
            uint globalFixupsStart = dataStart + reader.ReadUInt32();
            uint virtualFixupsStart = dataStart + reader.ReadUInt32();
            uint? childArrayOffset = null;
            for (reader.Position = localFixupsStart; reader.Position + 8 <= globalFixupsStart;)
            {
                uint source = reader.ReadUInt32();
                uint target = reader.ReadUInt32();
                if (source == shapeDefinition.Offset + 48)
                {
                    childArrayOffset = target;
                    break;
                }
            }
            uint childArray = childArrayOffset ?? throw new AssertFailedException("Missing child-transform array fixup.");

            // Re-root the fixture to make the shape unreachable from the top-level object.
            var headerWriter = new BinaryWriterEx(fixture) { Position = 0x1C };
            headerWriter.WriteUInt32(attachmentDefinition.Offset);
            headerWriter.Position = 0x24;
            headerWriter.WriteUInt32(attachmentDefinition.ClassOffset);
            // Nonzero padding detects any accidental reserialization of the fixture.
            expected[dataStart + shapeDefinition.Offset + 26] = 0x7A;

            // Reverse two complete fixups to exercise sorting without changing their pointers.
            const int fixupSize = 3 * sizeof(uint);
            Assert.IsTrue(virtualFixupsStart - globalFixupsStart >= 2 * fixupSize);
            reader.Position = globalFixupsStart;
            uint firstSource = reader.ReadUInt32();
            reader.Position = globalFixupsStart + fixupSize;
            uint secondSource = reader.ReadUInt32();
            Assert.IsTrue(firstSource < secondSource && secondSource != uint.MaxValue);

            byte[] unsanitized = (byte[])expected.Clone();
            var firstFixup = unsanitized.AsSpan((int)globalFixupsStart, fixupSize);
            var secondFixup = unsanitized.AsSpan((int)globalFixupsStart + fixupSize, fixupSize);
            Span<byte> savedFixup = stackalloc byte[fixupSize];
            firstFixup.CopyTo(savedFixup);
            secondFixup.CopyTo(firstFixup);
            savedFixup.CopyTo(secondFixup);

            using var input = new MemoryStream(unsanitized);
            var writer = new BinaryWriterEx(input);
            var transformOffsets = new[] { shapeDefinition.Offset + 64, childArray, childArray + 64 };
            var incorrectW = new[] { unchecked((int)0xFF80_0000), int.MinValue, 0x7F81_2345, 0 };
            foreach (uint offset in transformOffsets)
                for (int lane = 0; lane < incorrectW.Length; lane++)
                {
                    writer.Position = (long)dataStart + offset + 12 + lane * 16;
                    writer.WriteInt32(incorrectW[lane]);
                }
            input.Position = 0;
            var issues = new List<(HKXIssueKind Kind, string Message)>();
            Assert.IsTrue(Util.CheckHKX(input, (kind, message) => issues.Add((kind, message))));
            string structuralIssue = issues.Single(issue => issue.Kind == HKXIssueKind.Structure).Message;
            StringAssert.Contains(structuralIssue, $"File offset 0x{globalFixupsStart + fixupSize:X}");
            StringAssert.Contains(structuralIssue, "Unsorted global fixup in '__data__'");
            Assert.IsTrue(issues.Any(issue => issue.Kind == HKXIssueKind.NaN));
            Assert.IsTrue(issues.Any(issue => issue.Kind == HKXIssueKind.Infinity));
            var transformIssues = issues.Where(issue => issue.Kind == HKXIssueKind.Transform).ToArray();
            Assert.AreEqual(12, transformIssues.Length);
            foreach (uint offset in transformOffsets)
                for (int row = 0; row < incorrectW.Length; row++)
                {
                    long fileOffset = (long)dataStart + offset + 12 + row * 16;
                    string component = $"M{row + 1}4 (bits 0x{incorrectW[row]:X8}";
                    Assert.IsTrue(transformIssues.Any(issue => issue.Message.Contains($"File offset 0x{fileOffset:X}: ", StringComparison.Ordinal)
                        && issue.Message.Contains(component, StringComparison.Ordinal)),
                        $"Expected '{component}' at file offset 0x{fileOffset:X}.");
                }

            input.Position = 0;
            CollectionAssert.AreEqual(expected, Util.ReadSanitizedHKX(input));
            input.Position = 0;
            byte[] repaired = Util.ReadRepairedHKX(input, autoCorrect: false);
            CollectionAssert.AreEqual(expected, repaired);
            using var alreadySanitized = new MemoryStream(repaired);
            CollectionAssert.AreEqual(expected, Util.ReadSanitizedHKX(alreadySanitized));

            static hkRootLevelContainerNamedVariant Variant(hkReferencedObject value)
            {
                string className = value.GetType().Name;
                return new hkRootLevelContainerNamedVariant { m_name = className, m_className = className, m_variant = value };
            }
        }

        [TestMethod]
        public void XMLRoundTripPreservesStringArrayWhitespace()
        {
            var names = new[] { "  ", "\t first\r\n", "last " };
            var root = new hkbAuxiliaryNodeInfo { m_selfTransitionNames = names };
            var header = HKXHeader.SkyrimSE();
            using var xml = new MemoryStream();
            Util.WriteXML(new PackFile(header, root, new Dictionary<uint, IHavokObject>()), xml);
            xml.Position = 0;

            var actual = (hkbAuxiliaryNodeInfo)Util.ReadXML(xml, header).Root;

            CollectionAssert.AreEqual(names, actual.m_selfTransitionNames.ToArray());
        }

        [TestMethod]
        public void XMLRoundTripPreservesNullAndLiteralStringValues()
        {
            var strings = new[] { null, string.Empty, "null", "\u2400" };
            var root = new hkbProjectStringData
            {
                m_rootPath = strings[0],
                m_animationPath = strings[1],
                m_behaviorPath = strings[2],
                m_characterPath = strings[3],
                m_eventNames = strings
            };
            var header = HKXHeader.SkyrimSE();
            using var xml = new MemoryStream();
            Util.WriteXML(new PackFile(header, root, new Dictionary<uint, IHavokObject>()), xml);

            xml.Position = 0;
            var document = XDocument.Load(xml);
            var fields = document.Root!.Element("hksection")!.Element("hkobject")!.Elements("hkparam")
                .ToDictionary(parameter => (string)parameter.Attribute("name")!);
            Assert.AreEqual("true", (string?)fields["rootPath"].Attribute("null"));
            Assert.AreEqual(string.Empty, fields["rootPath"].Value);
            Assert.IsNull(fields["animationPath"].Attribute("null"));
            Assert.AreEqual("false", (string?)fields["characterPath"].Attribute("null"));
            var entries = fields["eventNames"].Elements("hkcstring").ToArray();
            Assert.AreEqual("true", (string?)entries[0].Attribute("null"));
            Assert.AreEqual("false", (string?)entries[3].Attribute("null"));

            xml.Position = 0;
            var actual = (hkbProjectStringData)Util.ReadXML(xml, header).Root;

            Assert.IsNull(actual.m_rootPath);
            Assert.AreEqual(string.Empty, actual.m_animationPath);
            Assert.AreEqual("null", actual.m_behaviorPath);
            Assert.AreEqual("\u2400", actual.m_characterPath);
            CollectionAssert.AreEqual(strings, actual.m_eventNames.ToArray());
        }

        [TestMethod]
        [DataRow("<!--rootPath SERIALIZE_IGNORED-->", true)]
        [DataRow("<hkparam name=\"rootPath\">&#x2400;</hkparam>", true)]
        [DataRow("<hkparam name=\"rootPath\" null=\"true\" />", true)]
        [DataRow("<hkparam name=\"rootPath\" />", false)]
        public void ReadXMLPreservesLegacyStringValues(string rootPathParameter, bool nullRootPath)
        {
            var actual = ReadXMLProjectStrings($"""
                <hkparam name="fullPathToSource">&#x2400;</hkparam>
                <hkparam name="eventNames" numelements="2"><hkcstring /> <hkcstring>&#x2400;</hkcstring></hkparam>
                {rootPathParameter}
                """);

            Assert.AreEqual(nullRootPath ? null : string.Empty, actual.m_rootPath);
            Assert.IsNull(actual.m_fullPathToSource);
            CollectionAssert.AreEqual(new[] { string.Empty, "\u2400" }, actual.m_eventNames.ToArray());

            var model = new hkbProjectStringData();
            model.ReadXML(new XMLDeserializer(), XElement.Parse($"<hkobject>{rootPathParameter}</hkobject>"));
            Assert.AreEqual(nullRootPath ? null : string.Empty, model.m_rootPath);
        }

        [TestMethod]
        [DataRow("<hkparam name=\"rootPath\" null=\"yes\" />")]
        [DataRow("<hkparam name=\"rootPath\" null=\"true\">unexpected path</hkparam>")]
        [DataRow("<hkparam name=\"eventNames\" numelements=\"1\"><hkcstring null=\"true\">unexpected name</hkcstring></hkparam>")]
        public void ReadXMLRejectsInvalidStringNullMarkers(string parameter)
        {
            Assert.ThrowsExactly<FormatException>(() => ReadXMLProjectStrings(parameter));
        }

        private static hkbProjectStringData ReadXMLProjectStrings(string parameters)
        {
            string xmlText = $"""
                <hkx3packfile classversion="8" contentsversion="hk_2010.2.0-r1" usertag="0" flags="0" maxpredicate="-1" toplevelobject="urn:uuid:74450464-0586-407a-9688-26fc27902181">
                  <hksection name="__data__">
                    <hkobject name="urn:uuid:74450464-0586-407a-9688-26fc27902181" class="hkbProjectStringData" signature="0x076ad60a">
                      {parameters}
                    </hkobject>
                  </hksection>
                </hkx3packfile>
                """;
            using var xml = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xmlText));
            return (hkbProjectStringData)Util.ReadXML(xml, HKXHeader.SkyrimSE()).Root;
        }

        private static hkRootLevelContainer CreateRoot()
        {
            // The first three rows store the translation, rotation quaternion, and scale.
            var transform = new Matrix4x4(
                2, 3, 4, 0,
                0, 0, 0, 1,
                1, 1, 1, 0,
                0, 0, 0, 0);
            var animation = new hkaInterleavedUncompressedAnimation
            {
                m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
                m_duration = 1.25f,
                m_numberOfTransformTracks = 1,
                m_numberOfFloatTracks = 2,
                m_transforms = new[] { transform },
                m_floats = new[] { 0.5f, -2.25f }
            };
            var binding = new hkaAnimationBinding
            {
                m_originalSkeletonName = "fixture & skeleton",
                m_animation = animation,
                m_transformTrackToBoneIndices = new short[] { 2 },
                m_floatTrackToFloatSlotIndices = new short[] { 0, 3 },
                m_blendHint = (sbyte)BlendHint.ADDITIVE
            };
            return new hkRootLevelContainer
            {
                m_namedVariants = new[]
                {
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "Binding", m_className = nameof(hkaAnimationBinding), m_variant = binding
                    },
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "Resources", m_className = nameof(hkMemoryResourceContainer),
                        m_variant = new hkMemoryResourceContainer { m_name = "fixture resources" }
                    },
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "Animation", m_className = nameof(hkaInterleavedUncompressedAnimation),
                        m_variant = animation
                    }
                }
            };
        }

        private static string[] ReadHKXObjectOrder(Stream hkx) => BinaryWriterOracle.ReadDefinitionsByOffset(hkx)
            .Select(definition => definition.ClassName).ToArray();

        private sealed class ChunkedPrimitiveStream(byte[] bytes) : MemoryStream(bytes)
        {
            public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);

            public override int Read(byte[] buffer, int offset, int count) =>
                base.Read(buffer, offset, Math.Min(count, 1));
        }

        private sealed class FrameWithUnannotatedPointer : hkSimpleLocalFrame
        {
            private readonly hkSimpleLocalFrame _target = new();

            internal override void Write(PackFileSerializer serializer, BinaryWriterEx writer)
            {
                base.Write(serializer, writer);
                serializer.WriteClassPointer(writer, _target);
            }
        }
    }
}
