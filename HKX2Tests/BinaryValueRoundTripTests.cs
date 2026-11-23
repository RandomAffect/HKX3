using HKX2.Tests.Support;
using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX2.Tests
{
    [TestClass]
    public class BinaryValueRoundTripTests
    {
        [TestMethod]
        public void StringPointerPreservesSurroundingWhitespace()
        {
            var binding = new hkaAnimationBinding { m_originalSkeletonName = " skeleton \t" };

            Assert.AreEqual(binding.m_originalSkeletonName, RoundTrip(binding).m_originalSkeletonName);
        }

        [TestMethod]
        public void StringPointersDistinguishNullFromStoredEmptyStrings()
        {
            var source = new hkbProjectStringData
            {
                m_fullPathToSource = null!,
                m_rootPath = string.Empty,
                m_eventNames = new[] { null!, string.Empty, "event" }
            };

            var restored = RoundTrip(source);

            Assert.IsNull(restored.m_fullPathToSource);
            Assert.AreEqual(string.Empty, restored.m_rootPath);
            CollectionAssert.AreEqual(source.m_eventNames.ToArray(), restored.m_eventNames.ToArray());
        }

        [TestMethod]
        public void CStringPointersDistinguishNullFromStoredEmptyStringsAcrossXML()
        {
            var header = HKXHeader.SkyrimSE();
            foreach (string? value in new[] { null, string.Empty, " scene \t" })
            {
                var source = new BGSGamebryoSequenceGenerator { m_pSequence = value! };
                byte[] binary = PackFileFixture.WriteHKX(source, header);
                var pack = Util.ReadHKX(binary);
                var restored = (BGSGamebryoSequenceGenerator)pack.Root;
                Assert.AreEqual(value, restored.m_pSequence);

                using var xml = new MemoryStream();
                Util.WriteXML(pack, xml);
                xml.Position = 0;
                using var result = new MemoryStream();
                Util.WriteHKX(Util.ReadXML(xml, header), result);
                CollectionAssert.AreEqual(binary, result.ToArray());
            }
        }

        [DataTestMethod]
        [DataRow("Café")]
        [DataRow("\u2400")]
        [DataRow("prefix\0suffix")]
        public void BinaryWriterRejectsUnrepresentableTerminatedStrings(string value)
        {
            var header = HKXHeader.SkyrimSE();
            var sequence = new BGSGamebryoSequenceGenerator { m_pSequence = value };
            var payload = new hkbStringEventPayload { m_data = value };

            foreach (var source in new IHavokObject[] { sequence, payload })
            {
                var packFile = PackFileFixture.Create(source, header);
                using var output = new MemoryStream();
                var error = Assert.ThrowsException<InvalidDataException>(() => Util.WriteHKX(packFile, output));
                StringAssert.Contains(error.Message, "ASCII text at offset");
                Assert.AreEqual(0, output.Length);
            }
        }

        [TestMethod]
        public void BinaryReaderRejectsNonAsciiBytesInCStringPointers()
        {
            var sequence = new BGSGamebryoSequenceGenerator { m_pSequence = "sequence_text" };
            byte[] binary = PackFileFixture.WriteHKX(sequence, HKXHeader.SkyrimSE());
            int position = binary.AsSpan().IndexOf("sequence_text"u8);
            Assert.IsTrue(position >= 0);
            binary[position] = 0xE9;

            var error = Assert.ThrowsException<InvalidDataException>(() => Util.ReadHKX(binary));
            StringAssert.Contains(error.Message, "Non-ASCII byte 0xE9");
        }

        [TestMethod]
        public void RestoresSignatureFromBinaryClassNameRecord()
        {
            var root = new hkbEvent { Signature = 0x1122_3344 };

            Assert.AreEqual(root.Signature, RoundTrip(root).Signature);
        }

        [TestMethod]
        public void RejectsConflictingSignaturesDiscoveredFromRootBeforeWriting()
        {
            var child = new hkSimpleLocalFrame { Signature = 0x5566_7788 };
            var root = new hkSimpleLocalFrame { Signature = 0x1122_3344, m_children = new[] { child } };
            using var output = new MemoryStream();

            var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
            var error = Assert.ThrowsException<InvalidDataException>(() => Util.WriteHKX(packFile, output));

            StringAssert.Contains(error.Message, nameof(hkSimpleLocalFrame));
            StringAssert.Contains(error.Message, "0x11223344 and 0x55667788");
            Assert.AreEqual(0L, output.Length);
        }

        [TestMethod]
        public void ShortStringsPreserveFixedWidthLayouts()
        {
            var texture = new hkxTextureInplace { m_fileType = "DDS", m_data = new byte[] { 1, 2 } };
            var title = new hkTraceStreamTitle { m_value = " title " };
            var header = new hkPackfileHeader { m_contentsVersion = "hk_version", m_flags = 0x1234 };
            var section = new hkPackfileSectionHeader
            {
                m_sectionTag = "__data__",
                m_nullByte = "\u00FF",
                m_absoluteDataStart = 0x5678,
                m_endOffset = 0x9ABC
            };

            var restoredTexture = RoundTrip(texture);
            Assert.AreEqual(texture.m_fileType, restoredTexture.m_fileType);
            CollectionAssert.AreEqual(texture.m_data.ToArray(), restoredTexture.m_data.ToArray());
            Assert.AreEqual(title.m_value, RoundTrip(title).m_value);
            var restoredHeader = RoundTrip(header);
            Assert.AreEqual(header.m_contentsVersion, restoredHeader.m_contentsVersion);
            Assert.AreEqual(header.m_flags, restoredHeader.m_flags);
            var restoredSection = RoundTrip(section);
            Assert.AreEqual(section.m_sectionTag, restoredSection.m_sectionTag);
            Assert.AreEqual(section.m_nullByte, restoredSection.m_nullByte);
            Assert.AreEqual(section.m_absoluteDataStart, restoredSection.m_absoluteDataStart);
            Assert.AreEqual(section.m_endOffset, restoredSection.m_endOffset);
        }

        [TestMethod]
        public void OversizeFixedStringFailsBeforeWritingFollowingFields()
        {
            var texture = new hkxTextureInplace { m_fileType = "DDS10" };

            Assert.ThrowsException<ArgumentException>(() => PackFileFixture.WriteHKX(texture, HKXHeader.SkyrimSE()));
        }

        [TestMethod]
        public void MatrixThreeAndQsTransformPreserveAllStoredLanes()
        {
            var matrix = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 0, 0, 0, 0);
            var atom = new hkpSetLocalRotationsConstraintAtom { m_rotationA = matrix };
            var animation = new hkaInterleavedUncompressedAnimation { m_transforms = new[] { matrix } };

            Assert.AreEqual(matrix, RoundTrip(atom).m_rotationA);
            Assert.AreEqual(matrix, RoundTrip(animation).m_transforms.Single());
        }

        private static T RoundTrip<T>(T source) where T : IHavokObject
        {
            return (T)Util.ReadHKX(PackFileFixture.WriteHKX(source, HKXHeader.SkyrimSE())).Root;
        }
    }
}
