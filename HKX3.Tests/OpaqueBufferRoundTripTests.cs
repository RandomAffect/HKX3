using HKX3.Tests.Support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class OpaqueBufferRoundTripTests
    {
        [TestMethod]
        [DataRow(typeof(hkColor), 0, "D7")]
        [DataRow(typeof(hkpShapeContainer), 0, "001122337F80FAFF")]
        [DataRow(typeof(hkpBvShape), 40, "FEDCBA9876543210")]
        public void HKXThroughXMLPreservesOpaqueBuffer(System.Type objectType, int bufferOffset, string expectedHex)
        {
            var header = HKXHeader.SkyrimSE();
            var root = (IHavokObject)Activator.CreateInstance(objectType)!;
            byte[] bytes = PackFileFixture.WriteHKX(root, header);
            byte[] expected = Convert.FromHexString(expectedHex);

            // The Skyrim SE data section holds the root at offset zero.
            const int dataStartField = 0x40 + 2 * 0x30 + 0x14;
            int dataStart = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(dataStartField));
            expected.AsSpan().CopyTo(bytes.AsSpan(dataStart + bufferOffset));

            using var xml = new MemoryStream();
            PackFile packFile = Util.ReadHKX(bytes);
            Util.WriteXML(packFile, xml);

            xml.Position = 0;
            var document = XDocument.Load(xml);
            var field = document.Descendants("hkparam").Single(item => (string?)item.Attribute("name") == "unk0");
            Assert.AreEqual($"hkFixedArray{expected.Length}", (string?)field.Attribute("type"));
            Assert.IsNull(field.Attribute("numelements"));
            Assert.AreEqual(expectedHex, string.Concat(field.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

            xml.Position = 0;
            PackFile restored = Util.ReadXML(xml, packFile.Header);
            Assert.IsInstanceOfType(restored.Root, objectType);
            using var binary = new MemoryStream();
            Util.WriteHKX(restored, binary);
            CollectionAssert.AreEqual(bytes, binary.ToArray());
        }

        [TestMethod]
        public void HexWriterWrapsAndAlignsByteColumns()
        {
            byte[] expected = Enumerable.Range(0, 65).Select(value => (byte)value).ToArray();
            var node = new XElement("hkobject");
            new XMLSerializer().WriteHexBytes(node, "unk0", expected);

            string[] rows = node.Element("hkparam")!.Value.Split('\n')
                .Where(row => !string.IsNullOrWhiteSpace(row))
                .ToArray();
            Assert.AreEqual(3, rows.Length);
            int leadingSpaces = rows[0].Length - rows[0].TrimStart().Length;
            Assert.IsTrue(rows.All(row => row.Length - row.TrimStart().Length == leadingSpaces));
            Assert.AreEqual(95, rows[0].Trim().Length);
            Assert.AreEqual(95, rows[1].Trim().Length);
            StringAssert.StartsWith(rows[0].Trim(), "00 01 02 ");
            StringAssert.StartsWith(rows[1].Trim(), "20 21 22 ");
            Assert.AreEqual("40", rows[2].Trim());
            CollectionAssert.AreEqual(expected, new XMLDeserializer().ReadHexBytes(node, "unk0", expected.Length));
        }

        [TestMethod]
        public void HexReaderAllowsWhitespaceAndLowercaseAndDefaultsOmittedBuffers()
        {
            var node = new XElement("hkobject",
                new XElement("hkparam", new XAttribute("name", "unk0"), new XAttribute("type", "hkFixedArray2"), "  \n\tab\u2003Cd  "));

            CollectionAssert.AreEqual(new byte[] { 0xab, 0xcd }, new XMLDeserializer().ReadHexBytes(node, "unk0", 2));
            CollectionAssert.AreEqual(new byte[8], new XMLDeserializer().ReadHexBytes(node, "absent", 8));
        }

        [TestMethod]
        [DataRow("0G", 1, 1)]
        [DataRow("F", 1, 1)]
        [DataRow("FE FD", 2, 1)]
        [DataRow("FE", 2, 2)]
        [DataRow("", 1, 1)]
        public void HexReaderRejectsInvalidBytesOrLengths(string value, int typeLength, int expectedLength)
        {
            var node = new XElement("hkobject",
                new XElement("hkparam", new XAttribute("name", "unk0"), new XAttribute("type", $"hkFixedArray{typeLength}"), value));

            Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().ReadHexBytes(node, "unk0", expectedLength));
        }

        [TestMethod]
        public void HexReaderChecksCountBeforeWritingToDestination()
        {
            var node = XElement.Parse("<hkobject><hkparam name=\"unk0\" type=\"hkFixedArray2\">FE</hkparam></hkobject>");
            byte[] destination = [0xAA, 0xBB];

            var error = Assert.ThrowsExactly<FormatException>(() => new XMLDeserializer().ReadHexBytes(node, "unk0", destination));

            StringAssert.Contains(error.Message, "Expected 2 elements, found 1.");
            CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB }, destination);
        }
    }
}
