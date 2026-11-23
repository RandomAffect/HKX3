using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Xml.Linq;

namespace HKX2.Tests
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
        public void ReadHkxAcceptsArrayFixupAtRootObjectOffset()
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
            var packFile = Util.ReadHKX(Util.WriteHKX(root, HKXHeader.SkyrimSE()));
            var variant = ((hkRootLevelContainer)packFile.Root).m_namedVariants.Single()!;

            Assert.AreEqual("payload", variant.m_name);
            Assert.AreEqual("data", ((hkbStringEventPayload)variant.m_variant!).m_data);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadHkxRejectsFixupForIgnoredEventSender(bool global)
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int fixupStart = dataStart + ReadWord(bytes, global ? GlobalFixupsField : LocalFixupsField);
            Assert.AreEqual(0L, BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(dataStart + EventSenderOffset)));

            WriteWord(bytes, fixupStart, EventSenderOffset);

            Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHkxRejectsLocalFixupAtClassPointer()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int localFixup = dataStart + ReadWord(bytes, LocalFixupsField);
            int globalFixup = dataStart + ReadWord(bytes, GlobalFixupsField);

            WriteWord(bytes, localFixup, EventPayloadOffset);
            WriteWord(bytes, globalFixup, EventSenderOffset);

            Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHkxRejectsConflictingFixupsAtClassPointer()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int localFixup = dataStart + ReadWord(bytes, LocalFixupsField);
            WriteWord(bytes, localFixup, EventPayloadOffset);

            Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHkxRejectsClassPointerWithoutTargetDefinition()
        {
            byte[] bytes = WriteEventFixture();
            int dataStart = ReadWord(bytes, DataStartField);
            int globalFixup = dataStart + ReadWord(bytes, GlobalFixupsField);
            WriteWord(bytes, globalFixup + 2 * sizeof(uint), EventSenderOffset);

            Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [DataTestMethod]
        [DataRow(1, 1)]
        [DataRow(2, 0)]
        public void ReadHkxRejectsInvalidVirtualClassNameTarget(int word, int value)
        {
            byte[] bytes = WriteEventFixture();
            int virtualFixup = ReadWord(bytes, DataStartField) + ReadWord(bytes, VirtualFixupsField);
            WriteWord(bytes, virtualFixup + word * sizeof(uint), value);

            var error = Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, "class-name virtual fixup");
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadHkxRejectsNonemptyArrayWithoutBackingStorage(bool ignored)
        {
            IHavokObject root = ignored ? new hkbTwistModifier() : new hkRootLevelContainer();
            byte[] bytes = Util.WriteHKX(root, HKXHeader.SkyrimSE());
            const int boneChainIndicesOffset = 112;
            int arrayOffset = ignored ? boneChainIndicesOffset : 0;
            int countOffset = ReadWord(bytes, DataStartField) + arrayOffset + sizeof(ulong);
            WriteWord(bytes, countOffset, 1);
            WriteWord(bytes, countOffset + sizeof(uint), unchecked((int)0x80000001));

            Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(bytes));
        }

        [TestMethod]
        public void ReadHkxAcceptsAnImportRegionWithOnlyPadding()
        {
            byte[] bytes = WriteEventFixtureWithImportRegion(0xFF);

            Assert.AreEqual(42, ((hkbEvent)Util.ReadHKX(bytes).Root).m_id);
        }

        [TestMethod]
        public void ReadHkxRejectsUnsupportedImportData()
        {
            byte[] bytes = WriteEventFixtureWithImportRegion(0);

            var error = Assert.ThrowsException<NotSupportedException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, "import");
        }

        [TestMethod]
        public void XmlMarksIgnoredPointerAndReadsMarkedValueOrLegacyOmission()
        {
            XDocument xml = WriteXml(new hkbEvent { m_id = 42 });
            XElement definition = Definition(xml);
            Assert.IsFalse(definition.Elements("hkparam").Any(field => (string?)field.Attribute("name") == "sender"));
            XComment marker = definition.Nodes().OfType<XComment>().Single(comment => comment.Value == "sender SERIALIZE_IGNORED");
            XElement sender = new("hkparam", new XAttribute("name", "sender"), "#005001");
            marker.AddAfterSelf(sender);
            Assert.AreEqual(42, ((hkbEvent)ReadXml(xml)).m_id);

            marker.Remove();
            sender.Remove();

            Assert.AreEqual(42, ((hkbEvent)ReadXml(xml)).m_id);
        }

        [DataTestMethod]
        [DataRow("null", "anotherField SERIALIZE_IGNORED")]
        [DataRow("#005001", "sender serialize_ignored")]
        public void XmlRejectsIgnoredPointerValueWithoutMatchingMarker(string value, string comment)
        {
            XDocument xml = WriteXml(new hkbEvent());
            Definition(xml).Nodes().OfType<XComment>().Single(node => node.Value == "sender SERIALIZE_IGNORED")
                .ReplaceWith(new XComment(comment), new XElement("hkparam", new XAttribute("name", "sender"), value));

            var error = Assert.ThrowsException<InvalidDataException>(() => ReadXml(xml));
            StringAssert.Contains(error.Message, "sender");
        }

        [TestMethod]
        public void XmlMarksIgnoredArrayAndReadsMarkedValueOrLegacyOmission()
        {
            var root = new hkbTwistModifier { m_boneChainIndices = new object[] { 1 } };
            XDocument xml = WriteXml(root);
            XElement definition = Definition(xml);
            Assert.IsFalse(definition.Elements("hkparam").Any(field => (string?)field.Attribute("name") == "boneChainIndices"));
            XComment marker = definition.Nodes().OfType<XComment>().Single(comment => comment.Value == "boneChainIndices SERIALIZE_IGNORED");
            XElement indices = new("hkparam", new XAttribute("name", "boneChainIndices"), new XAttribute("numelements", 1), "1");
            marker.AddAfterSelf(indices);
            Assert.AreEqual(0, ((hkbTwistModifier)ReadXml(xml)).m_boneChainIndices.Count);

            marker.Remove();
            indices.Remove();

            Assert.AreEqual(0, ((hkbTwistModifier)ReadXml(xml)).m_boneChainIndices.Count);
        }

        [DataTestMethod]
        [DataRow(0, "")]
        [DataRow(1, "1")]
        public void XmlRejectsIgnoredArrayValueWithoutMarker(int count, string contents)
        {
            XDocument xml = WriteXml(new hkbTwistModifier());
            Definition(xml).Nodes().OfType<XComment>().Single(comment => comment.Value == "boneChainIndices SERIALIZE_IGNORED")
                .ReplaceWith(new XElement("hkparam", new XAttribute("name", "boneChainIndices"), new XAttribute("numelements", count), contents));

            var error = Assert.ThrowsException<InvalidDataException>(() => ReadXml(xml));
            StringAssert.Contains(error.Message, "boneChainIndices");
        }

        [TestMethod]
        public void XmlReadsNormalFieldValueEvenWithLegacyIgnoredComment()
        {
            XDocument xml = WriteXml(new hkbEvent { m_id = 42 });
            XElement id = Definition(xml).Elements("hkparam").Single(field => (string?)field.Attribute("name") == "id");
            id.AddBeforeSelf(new XComment(" id SERIALIZE_IGNORED "));

            Assert.AreEqual(42, ((hkbEvent)ReadXml(xml)).m_id);

            id.Remove();

            Assert.AreEqual(0, ((hkbEvent)ReadXml(xml)).m_id);
        }

        private static byte[] WriteEventFixture()
        {
            return Util.WriteHKX(new hkbEvent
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

        private static XDocument WriteXml(IHavokObject root)
        {
            using var stream = new MemoryStream();
            var packFile = new PackFile(HKXHeader.SkyrimSE(), root, new Dictionary<uint, IHavokObject>());
            Util.WriteXml(packFile, stream);
            stream.Position = 0;
            return XDocument.Load(stream);
        }

        private static IHavokObject ReadXml(XDocument xml)
        {
            using var stream = new MemoryStream();
            xml.Save(stream);
            stream.Position = 0;
            return Util.ReadXml(stream, HKXHeader.SkyrimSE());
        }

        private static XElement Definition(XDocument xml)
        {
            return xml.Root!.Element("hksection")!.Element("hkobject")!;
        }
    }
}
