using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX2.Tests
{
    [TestClass]
    public class PackFileHeaderTests
    {
        [DataTestMethod]
        [DataRow(8, "hk_2010.2.0-r1")]
        [DataRow(11, "0123456789abcdef")]
        public void BinaryHeaderMetadataSurvivesXml(int classVersion, string contentsVersion)
        {
            var originalHeader = HKXHeader.SkyrimSE();
            originalHeader.FileVersion = classVersion;
            originalHeader.ContentsVersionString = contentsVersion;
            originalHeader.UserTag = 17;
            originalHeader.Flags = unchecked((int)0x8000_0100);
            originalHeader.MaxPredicate = 12;
            byte[] original = Util.WriteHKX(new hkRootLevelContainer(), originalHeader);

            using var xml = new MemoryStream();
            Util.WriteXml(Util.ReadHKX(original), xml);
            xml.Position = 0;

            var restored = Util.ReadXmlPackFile(xml, HKXHeader.SkyrimSE());
            using var binary = new MemoryStream();
            Util.WriteHKX(restored, binary);

            CollectionAssert.AreEqual(original, binary.ToArray());
        }

        [TestMethod]
        public void LegacyXmlUsesSuppliedHeaderMetadata()
        {
            var header = HKXHeader.SkyrimSE();
            header.UserTag = 17;
            header.Flags = 0x100;
            header.MaxPredicate = 12;
            using var xml = LegacyXml();

            var restored = Util.ReadXmlPackFile(xml, header).Header;

            Assert.AreEqual(header.UserTag, restored.UserTag);
            Assert.AreEqual(header.Flags, restored.Flags);
            Assert.AreEqual(header.MaxPredicate, restored.MaxPredicate);
        }

        [DataTestMethod]
        [DataRow("classversion=\"9\"", "classversion")]
        [DataRow("contentsversion=\"0123456789abcdef0\"", "contentsversion")]
        [DataRow("contentsversion=\"hk_2010.2.0-ré\"", "contentsversion")]
        public void UnrepresentableXmlHeaderIsRejected(string attribute, string field)
        {
            using var xml = LegacyXml(attribute);

            var error = Assert.ThrowsException<InvalidDataException>(
                () => Util.ReadXmlPackFile(xml, HKXHeader.SkyrimSE()));

            StringAssert.Contains(error.Message, field);
        }

        private static MemoryStream LegacyXml(string attributes = "")
        {
            return new MemoryStream(Encoding.UTF8.GetBytes($"""
                <hkpackfile {attributes}>
                  <hksection name="__data__">
                    <hkobject name="#0001" class="hkRootLevelContainer" />
                  </hksection>
                </hkpackfile>
                """));
        }
    }
}
