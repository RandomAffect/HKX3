using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class PackFilePointerTests
    {
        private const int DataSectionHeader = 0x40 + 2 * 0x30;
        private const int DataStartField = DataSectionHeader + 0x14;
        private const int LocalFixupsField = DataSectionHeader + 0x18;
        private const int GlobalFixupsField = DataSectionHeader + 0x1C;
        private const int VirtualFixupsField = DataSectionHeader + 0x20;
        private const int ImportsOffsetField = DataSectionHeader + 0x28;
        private const int EndOffsetField = DataSectionHeader + 0x2C;
        private const int EventPayloadOffset = 8;
        private const int EventSenderOffset = 16;

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void WriteHKXPreservesPointerSlotBytesAndFixupOffsets(bool padded)
        {
            var header = padded ? HKXHeader.BotwNx() : HKXHeader.SkyrimSE();
            byte[] bytes = PackFileFixture.WriteHKX(new PointerSlotFixture(), header);
            const int slotWidth = sizeof(ulong);
            int headerShift = padded ? 2 * 0x10 : 0;
            int dataStart = ReadWord(bytes, DataStartField + headerShift);
            int localStart = dataStart + ReadWord(bytes, LocalFixupsField + headerShift);
            int globalStart = dataStart + ReadWord(bytes, GlobalFixupsField + headerShift);
            int virtualStart = dataStart + ReadWord(bytes, VirtualFixupsField + headerShift);
            int arraySlot = padded ? 24 : 10;
            int classSlot = padded ? 48 : 27;
            int emptyStringSlot = padded ? 80 : 45;
            int arrayData = padded ? 96 : 64;
            int emptyStringData = arrayData + 16;
            int[] markerOffsets = padded ? [0, 16, 40, 56, 72] : [0, 9, 26, 35, 44];

            var expectedData = new byte[emptyStringData + 16];
            foreach (int offset in markerOffsets)
                expectedData[offset] = PointerSlotFixture.Marker;
            WriteWord(expectedData, arraySlot + slotWidth, 1);
            WriteWord(expectedData, arraySlot + slotWidth + sizeof(uint), unchecked((int)0x80000001));
            expectedData[arrayData] = 0xA5;
            CollectionAssert.AreEqual(expectedData, bytes[dataStart..localStart]);
            CollectionAssert.AreEqual(new[] { arraySlot, arrayData, emptyStringSlot, emptyStringData },
                ReadFixupWords(localStart, globalStart));
            CollectionAssert.AreEqual(new[] { classSlot, 2, 0, -1 }, ReadFixupWords(globalStart, virtualStart));

            int[] ReadFixupWords(int start, int end) => Enumerable.Range(0, (end - start) / sizeof(uint))
                .Select(index => ReadWord(bytes, start + index * sizeof(uint))).ToArray();
        }

        [TestMethod]
        public void ReadHKXAcceptsArrayFixupAtRootObjectOffset()
        {
            var root = new hkRootLevelContainer
            {
                m_namedVariants = new[]
                {
                    new hkRootLevelContainerNamedVariant
                    {
                        m_name = "payload",
                        m_className = nameof(hkbStringEventPayload),
                        m_variant = new hkbStringEventPayload { m_data = "data" }
                    }
                }
            };

            // The array is the first field, so its local fixup and the virtual fixup share offset zero.
            var packFile = Util.ReadHKX(PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE()));
            var variant = ((hkRootLevelContainer)packFile.Root).m_namedVariants.Single()!;

            Assert.AreEqual("payload", variant.m_name);
            Assert.AreEqual("data", ((hkbStringEventPayload)variant.m_variant!).m_data);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadHKXRejectsFixupForIgnoredEventSender(bool global)
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int fixupStart = dataStart + ReadWord(bytes, global ? GlobalFixupsField : LocalFixupsField);
            Assert.AreEqual(0L, BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(dataStart + EventSenderOffset)));

            WriteWord(bytes, fixupStart, EventSenderOffset);

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHKXRejectsLocalFixupAtClassPointer()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int localFixup = dataStart + ReadWord(bytes, LocalFixupsField);
            int globalFixup = dataStart + ReadWord(bytes, GlobalFixupsField);

            WriteWord(bytes, localFixup, EventPayloadOffset);
            WriteWord(bytes, globalFixup, EventSenderOffset);

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHKXRejectsConflictingFixupsAtClassPointer()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int localFixup = dataStart + ReadWord(bytes, LocalFixupsField);
            WriteWord(bytes, localFixup, EventPayloadOffset);

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHKXRejectsClassPointerWithoutTargetDefinition()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int globalFixup = dataStart + ReadWord(bytes, GlobalFixupsField);
            WriteWord(bytes, globalFixup + 2 * sizeof(uint), EventSenderOffset);

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadAndCheckHKXRejectIncompatibleClassPointer(bool targetAlreadyRead)
        {
            byte[] bytes = PackFileFixture.WriteHKXWithIncompatibleEventPayload(targetAlreadyRead);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, "Pointer slot __data__+0x");
            StringAssert.Contains(error.Message, "file offset 0x");
            StringAssert.Contains(error.Message, "expects 'hkbEventPayload' but refers to 'hkbEvent'");

            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<InvalidDataException>(() => Util.CheckHKX(stream,
                (_, message) => Assert.Fail(message)));
            Assert.AreEqual(error.Message, checkError.Message);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadXMLRejectsIncompatibleClassPointer(bool targetAlreadyRead)
        {
            using var stream = new MemoryStream();
            PackFileFixture.WriteXMLWithIncompatibleEventPayload(stream, targetAlreadyRead);
            stream.Position = 0;

            var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(stream, HKXHeader.SkyrimSE()));
            StringAssert.Contains(error.Message, "urn:uuid:");
            StringAssert.Contains(error.Message, "property 'm_payload' at line 4");
            StringAssert.Contains(error.Message, "expects 'hkbEventPayload' but refers to 'hkbEvent'");

            stream.Position = 0;
            var rootError = Assert.ThrowsExactly<FormatException>(() =>
                new XMLDeserializer().Deserialize(stream, HKXHeader.SkyrimSE()));
            Assert.AreEqual(error.Message, rootError.Message);
        }

        [TestMethod]
        [DataRow(1, 1)]
        [DataRow(2, 0)]
        public void ReadHKXRejectsInvalidVirtualClassNameTarget(int word, int value)
        {
            byte[] bytes = WriteEventFixture();
            int virtualFixup = ReadWord(bytes, DataStartField) + ReadWord(bytes, VirtualFixupsField);
            WriteWord(bytes, virtualFixup + word * sizeof(uint), value);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, "class-name virtual fixup");
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadHKXRejectsNonemptyArrayWithoutBackingStorage(bool ignored)
        {
            IHavokObject root = ignored ? new hkbTwistModifier() : new hkRootLevelContainer();
            byte[] bytes = PackFileFixture.WriteHKX(root, HKXHeader.SkyrimSE());
            const int boneChainIndicesOffset = 112;
            int arrayOffset = ignored ? boneChainIndicesOffset : 0;
            int countOffset = ReadWord(bytes, DataStartField) + arrayOffset + sizeof(ulong);
            WriteWord(bytes, countOffset, 1);
            WriteWord(bytes, countOffset + sizeof(uint), unchecked((int)0x80000001));

            Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadAndCheckHKXRejectByteArrayPastDataSection()
        {
            byte[] payload = [0, 0x7F, 0x80, 0xFF];
            var texture = new hkxTextureInplace { m_fileType = "DDS9", m_data = payload };
            byte[] bytes = PackFileFixture.WriteHKX(texture, HKXHeader.SkyrimSE());
            CollectionAssert.AreEqual(payload, ((hkxTextureInplace)Util.ReadHKX(bytes).Root).m_data.ToArray());

            const int arrayOffset = 24;
            int dataStart = ReadWord(bytes, DataStartField);
            int dataLength = ReadWord(bytes, LocalFixupsField);
            int arrayFixup = dataStart + dataLength;
            Assert.AreEqual(arrayOffset, ReadWord(bytes, arrayFixup));
            int storageOffset = ReadWord(bytes, arrayFixup + sizeof(uint));
            int count = dataLength - storageOffset + 1;
            int countOffset = dataStart + arrayOffset + sizeof(ulong);
            WriteWord(bytes, countOffset, count);
            WriteWord(bytes, countOffset + sizeof(uint), count | int.MinValue);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, "exceeding the bytes available");
            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<InvalidDataException>(() => Util.CheckHKX(stream,
                (_, message) => Assert.Fail(message)));
            Assert.AreEqual(error.Message, checkError.Message);
        }

        [TestMethod]
        public void ReadHKXAcceptsAnImportRegionWithOnlyPadding()
        {
            byte[] bytes = WriteEventFixtureWithImportRegion(0xFF);

            Assert.AreEqual(42, ((hkbEvent)Util.ReadHKX(bytes).Root).m_id);
        }

        [TestMethod]
        public void ReadAndCheckRejectUnsupportedImportData()
        {
            byte[] bytes = WriteEventFixtureWithImportRegion(0);

            var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(bytes));
            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.CheckHKX(stream,
                (_, _) => Assert.Fail("Unsupported sections are rejected before checking objects.")));
            StringAssert.Contains(error.Message, "import");
            Assert.AreEqual(error.Message, checkError.Message);
        }

        [TestMethod]
        public void BehaviorGraphIgnoredPointersPreserveBinarySlotsAndXmlOrder()
        {
            const int uniqueIdPoolOffset = 80;
            const int mirroredExternalIdMapOffset = 104;
            const int firstPointerOffset = 144;
            const int lastPointerOffset = 248;
            const int intermediateOutputsOffset = 256;
            var header = HKXHeader.SkyrimSE();
            byte[] bytes = PackFileFixture.WriteHKX(new hkbBehaviorGraph { m_name = null }, header);
            int dataStart = ReadWord(bytes, DataStartField);
            byte[] emptyArray = Convert.FromHexString("00000000000000000000000000000080");
            foreach (int offset in new[] { uniqueIdPoolOffset, mirroredExternalIdMapOffset })
                CollectionAssert.AreEqual(emptyArray, bytes.AsSpan(dataStart + offset, emptyArray.Length).ToArray());
            foreach (int offset in new[] { 96, 120 })
                Assert.AreEqual(0UL, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(dataStart + offset)));
            for (int offset = firstPointerOffset; offset <= lastPointerOffset; offset += sizeof(ulong))
                Assert.AreEqual(0UL, BinaryPrimitives.ReadUInt64LittleEndian(bytes.AsSpan(dataStart + offset)));

            WriteWord(bytes, dataStart + intermediateOutputsOffset, 37);
            using var xml = new MemoryStream();
            Util.WriteXML(Util.ReadHKX(bytes), xml);
            xml.Position = 0;
            var fromXml = Util.ReadXML(xml, header);
            using var roundTrip = new MemoryStream();
            Util.WriteHKX(fromXml, roundTrip);
            CollectionAssert.AreEqual(bytes, roundTrip.ToArray());

            xml.Position = 0;
            var document = XDocument.Load(xml);
            var fields = Definition(document).Elements("hkparam");
            var variableMode = fields.Single(field => (string?)field.Attribute("name") == "variableMode");
            string[] expectedPrefix = ["uniqueIdPool", "idToStateMachineTemplateMap", "mirroredExternalIdMap", "pseudoRandomGenerator"];
            var prefixComments = variableMode.NodesAfterSelf().Take(expectedPrefix.Length).OfType<XComment>().ToArray();
            CollectionAssert.AreEqual(expectedPrefix.Select(name => name + " SERIALIZE_IGNORED").ToArray(),
                prefixComments.Select(comment => comment.Value).ToArray());
            Assert.AreEqual("rootGenerator", (string?)((XElement)prefixComments[^1].NextNode!).Attribute("name"));

            var data = fields.Single(field => (string?)field.Attribute("name") == "data");
            string[] expected =
            [
                "rootGeneratorClone", "activeNodes", "activeNodeTemplateToIndexMap", "activeNodesChildrenIndices",
                "globalTransitionData", "eventIdMap", "attributeIdMap", "variableIdMap", "characterPropertyIdMap",
                "variableValueSet", "nodeTemplateToCloneMap", "nodeCloneToTemplateMap", "stateListenerTemplateToCloneMap",
                "nodePartitionInfo",
            ];
            var comments = data.NodesAfterSelf().Take(expected.Length).OfType<XComment>().ToArray();
            CollectionAssert.AreEqual(expected.Select(name => name + " SERIALIZE_IGNORED").ToArray(),
                comments.Select(comment => comment.Value).ToArray());
            var intermediateOutputs = (XElement)comments[^1].NextNode!;
            Assert.AreEqual("numIntermediateOutputs", (string?)intermediateOutputs.Attribute("name"));
            Assert.AreEqual("37", intermediateOutputs.Value);

            var unmarkedArray = new XElement("hkparam", new XAttribute("name", "mirroredExternalIdMap"),
                new XAttribute("numelements", 1), "1");
            prefixComments[2].ReplaceWith(unmarkedArray);
            var arrayXmlError = Assert.ThrowsExactly<InvalidDataException>(() => ReadXML(document));
            StringAssert.Contains(arrayXmlError.Message, "Ignored XML field 'mirroredExternalIdMap' requires a SERIALIZE_IGNORED marker.");
            unmarkedArray.ReplaceWith(prefixComments[2]);

            comments[^1].ReplaceWith(new XElement("hkparam", new XAttribute("name", "nodePartitionInfo"), "null"));
            var xmlError = Assert.ThrowsExactly<InvalidDataException>(() => ReadXML(document));
            StringAssert.Contains(xmlError.Message, "Ignored XML field 'nodePartitionInfo' requires a SERIALIZE_IGNORED marker.");

            int mirroredExternalIdMapSize = dataStart + mirroredExternalIdMapOffset + sizeof(ulong);
            WriteWord(bytes, mirroredExternalIdMapSize, 1);
            var arrayBinaryError = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(arrayBinaryError.Message, "Read UInt32: 0x1 | Expected: 0x0 | Ending position: 0x74");
            WriteWord(bytes, mirroredExternalIdMapSize, 0);

            WriteWord(bytes, dataStart + lastPointerOffset, 1);
            var binaryError = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(binaryError.Message, "Read USize64: 0x1 | Expected: 0x0 | Ending position: 0x100");
        }

        [TestMethod]
        public void XMLMarksIgnoredPointerAndReadsMarkedValueOrLegacyOmission()
        {
            XDocument xml = WriteXML(new hkbEvent { m_id = 42 });
            XElement definition = Definition(xml);
            Assert.IsFalse(definition.Elements("hkparam").Any(field => (string?)field.Attribute("name") == "sender"));
            XComment marker = definition.Nodes().OfType<XComment>().Single(comment => comment.Value == "sender SERIALIZE_IGNORED");
            XElement sender = new("hkparam", new XAttribute("name", "sender"), "#005001");
            marker.AddAfterSelf(sender);
            Assert.AreEqual(42, ((hkbEvent)ReadXML(xml)).m_id);

            marker.Remove();
            sender.Remove();

            Assert.AreEqual(42, ((hkbEvent)ReadXML(xml)).m_id);
        }

        [TestMethod]
        [DataRow("null", "anotherField SERIALIZE_IGNORED")]
        [DataRow("#005001", "sender serialize_ignored")]
        public void XMLRejectsIgnoredPointerValueWithoutMatchingMarker(string value, string comment)
        {
            XDocument xml = WriteXML(new hkbEvent());
            Definition(xml).Nodes().OfType<XComment>().Single(node => node.Value == "sender SERIALIZE_IGNORED")
                .ReplaceWith(new XComment(comment), new XElement("hkparam", new XAttribute("name", "sender"), value));

            var error = Assert.ThrowsExactly<InvalidDataException>(() => ReadXML(xml));
            StringAssert.Contains(error.Message, "sender");
        }

        [TestMethod]
        public void XMLMarksIgnoredArrayAndReadsMarkedValueOrLegacyOmission()
        {
            var root = new hkbTwistModifier { m_startBoneIndex = 3 };
            XDocument xml = WriteXML(root);
            XElement definition = Definition(xml);
            Assert.IsFalse(definition.Elements("hkparam").Any(field => (string?)field.Attribute("name") == "boneChainIndices"));
            XComment marker = definition.Nodes().OfType<XComment>().Single(comment => comment.Value == "boneChainIndices SERIALIZE_IGNORED");
            XElement indices = new("hkparam", new XAttribute("name", "boneChainIndices"), new XAttribute("numelements", 1), "1");
            marker.AddAfterSelf(indices);
            Assert.AreEqual(3, ((hkbTwistModifier)ReadXML(xml)).m_startBoneIndex);

            marker.Remove();
            indices.Remove();

            Assert.AreEqual(3, ((hkbTwistModifier)ReadXML(xml)).m_startBoneIndex);
        }

        [TestMethod]
        [DataRow(0, "")]
        [DataRow(1, "1")]
        public void XMLRejectsIgnoredArrayValueWithoutMarker(int count, string contents)
        {
            XDocument xml = WriteXML(new hkbTwistModifier());
            Definition(xml).Nodes().OfType<XComment>().Single(comment => comment.Value == "boneChainIndices SERIALIZE_IGNORED")
                .ReplaceWith(new XElement("hkparam", new XAttribute("name", "boneChainIndices"), new XAttribute("numelements", count), contents));

            var error = Assert.ThrowsExactly<InvalidDataException>(() => ReadXML(xml));
            StringAssert.Contains(error.Message, "boneChainIndices");
        }

        [TestMethod]
        public void XMLReadsNormalFieldValueEvenWithLegacyIgnoredComment()
        {
            XDocument xml = WriteXML(new hkbEvent { m_id = 42 });
            XElement id = Definition(xml).Elements("hkparam").Single(field => (string?)field.Attribute("name") == "id");
            id.AddBeforeSelf(new XComment(" id SERIALIZE_IGNORED "));

            Assert.AreEqual(42, ((hkbEvent)ReadXML(xml)).m_id);

            id.Remove();

            Assert.AreEqual(0, ((hkbEvent)ReadXML(xml)).m_id);
        }

        private static byte[] WriteEventFixture()
        {
            return PackFileFixture.WriteHKX(new hkbEvent
            {
                m_id = 42,
                m_payload = new hkbStringEventPayload { m_data = "payload" }
            }, HKXHeader.SkyrimSE());
        }

        private static byte[] WriteEventFixtureWithImportRegion(byte firstByte)
        {
            byte[] bytes = WriteEventFixture();
            int importsOffset = ReadWord(bytes, ImportsOffsetField);
            int importsStart = ReadWord(bytes, DataStartField) + importsOffset;
            Assert.AreEqual(bytes.Length, importsStart);

            const int regionLength = 16;
            Array.Resize(ref bytes, importsStart + regionLength);
            bytes.AsSpan(importsStart).Fill(0xFF);
            bytes[importsStart] = firstByte;
            WriteWord(bytes, EndOffsetField, importsOffset + regionLength);
            return bytes;
        }

        private static int ReadWord(byte[] bytes, int offset)
        {
            return BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset));
        }

        private static void WriteWord(byte[] bytes, int offset, int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), value);
        }

        private static XDocument WriteXML(IHavokObject root)
        {
            using var stream = new MemoryStream();
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, new Dictionary<uint, IHavokObject>());
            Util.WriteXML(packFile, stream);
            stream.Position = 0;
            return XDocument.Load(stream);
        }

        private static IHavokObject ReadXML(XDocument xml)
        {
            using var stream = new MemoryStream();
            xml.Save(stream);
            stream.Position = 0;
            return Util.ReadXML(stream, HKXHeader.SkyrimSE()).Root;
        }

        private static XElement Definition(XDocument xml)
        {
            return xml.Root!.Element("hksection")!.Element("hkobject")!;
        }

        private sealed class PointerSlotFixture : hkBaseObject
        {
            internal const byte Marker = 0xFE;

            internal override void Write(PackFileSerializer serializer, BinaryWriterEx writer)
            {
                writer.WriteByte(Marker);
                serializer.WriteVoidPointer(writer);
                writer.WriteByte(Marker);
                serializer.WriteByteArray(writer, new byte[] { 0xA5 });
                writer.WriteByte(Marker);
                serializer.WriteClassPointer(writer, this);
                writer.WriteByte(Marker);
                serializer.WriteStringPointer(writer, null);
                writer.WriteByte(Marker);
                serializer.WriteStringPointer(writer, string.Empty);
            }
        }
    }
}
