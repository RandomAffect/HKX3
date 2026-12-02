using HKX3.Tests.Support;
using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests
{
    [TestClass]
    public class PackFileHeaderTests
    {
        private const string AdditionalHeaderAttributes = "usertag=\"0\" flags=\"0\" maxpredicate=\"-1\"";
        private const string SkyrimHeaderAttributes = "classversion=\"8\" contentsversion=\"hk_2010.2.0-r1\" "
            + AdditionalHeaderAttributes;

        [TestMethod]
        public void PublicHeaderApiOnlyAllowsUserTagToBeSet()
        {
            const BindingFlags publicInstance = BindingFlags.Public | BindingFlags.Instance;
            var header = typeof(HKXHeader);
            var writable = header.GetFields(publicInstance).Where(field => !field.IsInitOnly).Select(field => field.Name)
                .Concat(header.GetProperties(publicInstance).Where(property => property.SetMethod?.IsPublic == true)
                    .Select(property => property.Name)).ToArray();

            CollectionAssert.AreEqual(new[] { nameof(HKXHeader.UserTag) }, writable);
            foreach (string name in new[] { "Unk40", "Unk42", "Unk44", "Unk48", "Unk4C" })
                Assert.IsTrue(header.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.IsPrivate == true,
                    $"{name} must be private.");
        }

        [TestMethod]
        [DataRow("1E0DB0CACEFA11D0", "legacy Havok binary tagfile")]
        [DataRow("4000000854414730", "Havok TAG0 tagfile")]
        [DataRow("54414730", "Havok TAG0 tagfile")]
        [DataRow("DEADBEEF00000000", "binary format")]
        public void UnsupportedBinarySignatureHasSpecificDiagnostic(string signature, string format)
        {
            using var stream = new MemoryStream(Convert.FromHexString(signature));

            var readError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(stream));
            stream.Position = 0;
            var checkError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.CheckHKX(stream,
                (_, _) => Assert.Fail("Unsupported formats are rejected before structural validation.")));

            StringAssert.Contains(readError.Message, $"Unsupported {format}");
            StringAssert.Contains(readError.Message, "Skyrim SE");
            Assert.AreEqual(readError.Message, checkError.Message);
        }

        [TestMethod]
        [DataRow(0x0C, (byte)11, "classversion 11")]
        [DataRow(0x10, (byte)4, "pointer size 4")]
        [DataRow(0x11, (byte)0, "endian marker 0")]
        [DataRow(0x12, (byte)1, "padding option 1")]
        [DataRow(0x13, (byte)0, "base class 0")]
        [DataRow(0x14, (byte)4, "4 sections")]
        public void UnsupportedBinaryLayoutReportsDeclaredField(int offset, byte value, string field)
        {
            var bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
            bytes[offset] = value;

            var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(bytes));

            StringAssert.Contains(error.Message, "Unsupported HKX packfile layout");
            StringAssert.Contains(error.Message, field);
        }

        [TestMethod]
        public void BinaryPackfileWithForeignHavokVersionIsUnsupported()
        {
            var bytes = PackFileFixture.WriteHKX(new hkRootLevelContainer(), HKXHeader.SkyrimSE());
            "hk_2014.1.0-r1"u8.CopyTo(bytes.AsSpan(0x28));

            var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(bytes));

            StringAssert.Contains(error.Message, "Unsupported HKX packfile layout");
            StringAssert.Contains(error.Message, "contentsversion 'hk_2014.1.0-r1'");
        }

        [TestMethod]
        public void TruncatedPackfileWithSupportedSignatureIsInvalidData()
        {
            using var stream = new MemoryStream(Convert.FromHexString("57E0E05710C0C010"));

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(stream));

            StringAssert.Contains(error.Message, "Truncated HKX header");
        }

        [TestMethod]
        [DataRow(false, "exports", "__data__")]
        [DataRow(true, "type data", "__types__")]
        public void ReadAndCheckRejectNonPaddingInUnmodeledRegions(bool typeSection, string region, string section)
        {
            var (bytes, start) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection, 0xFF);
            int offset = start + 5;
            bytes[offset] = 0x42;

            var readError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(bytes));
            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.CheckHKX(stream,
                (_, _) => Assert.Fail("Unsupported sections are rejected before checking objects.")));

            StringAssert.Contains(readError.Message, region);
            StringAssert.Contains(readError.Message, section);
            StringAssert.Contains(readError.Message, $"file offset 0x{offset:X}");
            Assert.AreEqual(readError.Message, checkError.Message);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReadAndCheckAcceptPaddingInUnmodeledRegions(bool typeSection)
        {
            var (bytes, _) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection, 0xFF);

            Assert.IsInstanceOfType<hkRootLevelContainer>(Util.ReadHKX(bytes).Root);
            using var stream = new MemoryStream(bytes);
            Assert.IsTrue(Util.CheckHKX(stream, (_, message) => Assert.Fail(message)));
        }

        [TestMethod]
        public void ReadAndCheckRejectFixupsOutsideDataSection()
        {
            var (bytes, offset) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection: true, 0x42);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x40 + 0x30 + 0x18), 0);

            var readError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadHKX(bytes));
            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.CheckHKX(stream,
                (_, _) => Assert.Fail("Unsupported sections are rejected before checking objects.")));

            StringAssert.Contains(readError.Message, "fixup tables outside __data__");
            StringAssert.Contains(readError.Message, $"file offset 0x{offset:X}");
            Assert.AreEqual(readError.Message, checkError.Message);
        }

        [TestMethod]
        [DataRow(0x40 + 0x14, 0x90, "starts inside the section headers")]
        [DataRow(0x40 + 0x30 + 0x14, 0xD0, "overlap")]
        [DataRow(0x40 + 2 * 0x30 + 0x20, 0, "Invalid region bounds")]
        [DataRow(0x40 + 2 * 0x30 + 0x2C, int.MaxValue, "Invalid region bounds")]
        public void ReadAndCheckRejectInvalidSectionBoundaries(int field, int value, string diagnostic)
        {
            var (bytes, _) = PackFileFixture.WriteHKXWithUnmodeledRegion(typeSection: true, 0xFF);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(field), value);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.ReadHKX(bytes));
            StringAssert.Contains(error.Message, diagnostic);
            using var stream = new MemoryStream(bytes);
            var checkError = Assert.ThrowsExactly<InvalidDataException>(() => Util.CheckHKX(stream,
                (_, message) => Assert.Fail(message)));
            Assert.AreEqual(error.Message, checkError.Message);
        }

        [TestMethod]
        public void BinaryHeaderMetadataSurvivesXML()
        {
            byte[] original = PackFileFixture.WriteHKXWithHeaderMetadata(
                userTag: 17, flags: unchecked((int)0x8000_0100), maxPredicate: 12);

            using var xml = new MemoryStream();
            Util.WriteXML(Util.ReadHKX(original), xml);
            xml.Position = 0;

            var restored = Util.ReadXML(xml, HKXHeader.SkyrimSE());
            using var binary = new MemoryStream();
            Util.WriteHKX(restored, binary);

            CollectionAssert.AreEqual(original, binary.ToArray());
        }

        [TestMethod]
        [DataRow("classversion")]
        [DataRow("contentsversion")]
        [DataRow("usertag")]
        [DataRow("flags")]
        [DataRow("maxpredicate")]
        public void XMLWithMissingHeaderMetadataIsRejected(string missingAttribute)
        {
            string attributes = string.Join(' ', SkyrimHeaderAttributes.Split(' ')
                .Where(attribute => !attribute.StartsWith($"{missingAttribute}=", StringComparison.Ordinal)));
            using var xml = CreateXML(attributes);
            var header = HKXHeader.SkyrimSE();

            var readError = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(xml, header));
            xml.Position = 0;
            var deserializeError = Assert.ThrowsExactly<FormatException>(
                () => new XMLDeserializer().Deserialize(xml, header));
            xml.Position = 0;
            using var normalized = new MemoryStream();
            var normalizeError = Assert.ThrowsExactly<FormatException>(() => Util.NormalizeXMLObjectIds(xml, normalized));

            StringAssert.Contains(readError.Message, $"Missing required XML attribute '{missingAttribute}' on <hkx3packfile>");
            Assert.AreEqual(readError.Message, deserializeError.Message);
            Assert.AreEqual(readError.Message, normalizeError.Message);
            Assert.AreEqual(0L, normalized.Length);
        }

        [TestMethod]
        [DataRow("0123456789abcdef0")]
        [DataRow("hk_2010.2.0-ré")]
        public void UnrepresentableXMLHeaderIsRejected(string contentsVersion)
        {
            using var xml = CreateXML(SkyrimHeaderAttributes.Replace("hk_2010.2.0-r1", contentsVersion,
                StringComparison.Ordinal));

            var error = Assert.ThrowsExactly<InvalidDataException>(
                () => Util.ReadXML(xml, HKXHeader.SkyrimSE()));

            StringAssert.Contains(error.Message, "contentsversion");
        }

        [TestMethod]
        [DataRow("classversion=\"9\" contentsversion=\"hk_2010.2.0-r1\"", "classversion 9")]
        [DataRow("classversion=\"11\" contentsversion=\"hk_2014.1.0-r1\"", "hk_2014.1.0-r1")]
        public void UnsupportedXMLLayoutIsRejectedBeforeReadingObjects(string attributes, string diagnostic)
        {
            using var xml = new MemoryStream(Encoding.UTF8.GetBytes($"<hkx3packfile {attributes} {AdditionalHeaderAttributes} />"));
            var header = HKXHeader.SkyrimSE();

            var readError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadXML(xml, header));
            xml.Position = 0;
            var deserializeError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(
                () => new XMLDeserializer().Deserialize(xml, header));
            xml.Position = 0;
            using var normalized = new MemoryStream();
            var normalizeError = Assert.ThrowsExactly<HKXUnsupportedFormatException>(
                () => Util.NormalizeXMLObjectIds(xml, normalized));

            StringAssert.Contains(readError.Message, "Unsupported HKX packfile layout");
            StringAssert.Contains(readError.Message, diagnostic);
            Assert.AreEqual(readError.Message, deserializeError.Message);
            Assert.AreEqual(readError.Message, normalizeError.Message);
            Assert.AreEqual(0L, normalized.Length);
        }

        [TestMethod]
        public void GenericHavokXMLRootIsUnsupportedWithSkyrimSEMetadata()
        {
            using var xml = new MemoryStream(Encoding.UTF8.GetBytes("""
                <hkpackfile classversion="8" contentsversion="hk_2010.2.0-r1" toplevelobject="#0001">
                  <hksection name="__data__">
                    <hkobject name="#0001" class="hkRootLevelContainer" />
                  </hksection>
                </hkpackfile>
                """));

            var error = Assert.ThrowsExactly<HKXUnsupportedFormatException>(() => Util.ReadXML(xml, HKXHeader.SkyrimSE()));

            StringAssert.Contains(error.Message, "hkx3packfile");
        }

        private static MemoryStream CreateXML(string attributes)
        {
            return new MemoryStream(Encoding.UTF8.GetBytes($"""
                <hkx3packfile {attributes}>
                  <hksection name="__data__">
                    <hkobject name="urn:uuid:74450464-0586-407a-9688-26fc27902181" class="hkRootLevelContainer" />
                  </hksection>
                </hkx3packfile>
                """));
        }
    }
}
