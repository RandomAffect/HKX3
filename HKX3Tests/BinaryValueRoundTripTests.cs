using HKX3.Tests.Support;
using System.Buffers.Binary;
using System.Numerics;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests
{
    [TestClass]
    public class BinaryValueRoundTripTests
    {
        private const int DataSectionHeader = 0x40 + 2 * 0x30;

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
                m_fullPathToSource = null,
                m_rootPath = string.Empty,
                m_eventNames = new[] { null, string.Empty, "event" }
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

        [TestMethod]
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
                var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(packFile, output));
                StringAssert.Contains(error.Message, "ASCII text at offset");
                Assert.AreEqual(0, output.Length);
            }
        }

        [TestMethod]
        [DataRow(0xE9)]
        [DataRow(0x01)]
        public void CStringPointersPreserveUnrepresentableBytesAcrossBothFormats(int invalidByte)
        {
            var header = HKXHeader.SkyrimSE();
            var sequence = new BGSGamebryoSequenceGenerator { m_pSequence = "sequence_text" };
            byte[] binary = PackFileFixture.WriteHKX(sequence, header);
            int position = binary.AsSpan().IndexOf("sequence_text"u8);
            Assert.IsTrue(position >= 0);
            binary[position] = (byte)invalidByte;

            var restored = AssertBothRoundTrips(binary, header);
            ((BGSGamebryoSequenceGenerator)restored.Root).m_pSequence = "Sequence_text";
            binary[position] = (byte)'S';
            CollectionAssert.AreEqual(binary, WritePackFile(restored));
        }

        [TestMethod]
        public void FixedWidthAsciiReportsAndPreservesInvalidBytesBeforeTrailingFill()
        {
            var header = HKXHeader.SkyrimSE();
            byte[] binary = PackFileFixture.WriteHKX(new hkxTextureInplace { m_fileType = "DDS9" }, header);
            int position = binary.AsSpan().IndexOf("DDS9"u8);
            Assert.IsTrue(position >= 0);
            binary[position] = 0;
            binary[position + 1] = 0xE9;
            binary[position + 2] = 0;
            binary[position + 3] = 0;

            using var input = new MemoryStream(binary);
            var issues = new List<string>();
            Assert.IsTrue(Util.CheckHKX(input, (kind, message) =>
            {
                Assert.AreEqual(HKXIssueKind.String, kind);
                issues.Add(message);
            }));

            Assert.AreEqual(2, issues.Count);
            StringAssert.Contains(issues[0], $"File offset 0x{position:X}");
            StringAssert.Contains(issues[0], "ASCII control byte 0x00");
            StringAssert.Contains(issues[1], $"File offset 0x{position + 1:X}");
            StringAssert.Contains(issues[1], "Non-ASCII byte 0xE9");

            var restored = (hkxTextureInplace)AssertBothRoundTrips(binary, header).Root;
            Assert.AreEqual("??", restored.m_fileType);
        }

        [TestMethod]
        public void NullTerminatedAsciiWithoutCallbacksRejectsHighBytes()
        {
            using var input = new MemoryStream([(byte)'A', 0xE9, 0]);
            var reader = new BinaryReaderEx(input);

            var error = Assert.ThrowsExactly<InvalidDataException>(() => reader.ReadASCII());

            StringAssert.Contains(error.Message, "0xE9");
            StringAssert.Contains(error.Message, "offset 0x1");
            Assert.AreEqual(2L, reader.Position);
        }

        [TestMethod]
        public void AsciiReadersRespectFieldBoundariesOnNonseekableStreams()
        {
            using var input = new NonseekableMemoryStream([(byte)'A', 0, (byte)'B', 0, 0, (byte)'C']);
            var reader = new BinaryReaderEx(input);

            Assert.AreEqual("A", reader.ReadASCII());
            Assert.AreEqual("B\0\0", reader.ReadASCII(3));
            Assert.AreEqual((byte)'C', reader.ReadByte());
        }

        [TestMethod]
        public void InlineStringsRejectAmbiguousPreservedByteAfterFieldBoundariesShift()
        {
            var header = HKXHeader.SkyrimSE();
            var source = new hkaFootstepAnalysisInfo { m_name = "a", m_nameStrike = "?XY" };
            byte[] binary = PackFileFixture.WriteHKX(source, header);
            int nameStart = binary.AsSpan().IndexOf("a\0?XY\0"u8);
            Assert.IsTrue(nameStart >= 0);
            binary[nameStart + 2] = 0xE9;

            var fromBinary = Util.ReadHKX(binary);
            var fromXml = AssertBothRoundTrips(binary, header);
            foreach (var restored in new[] { fromBinary, fromXml })
            {
                var info = (hkaFootstepAnalysisInfo)restored.Root;
                // The '?' moves to the first string while the two strings occupy the same number of bytes.
                info.m_name = "ab?";
                info.m_nameStrike = "Z";

                using var output = new MemoryStream();
                Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(restored, output));
                Assert.AreEqual(0L, output.Length);
            }
        }

        [TestMethod]
        public void NoncanonicalBooleanAndFieldPaddingSurviveBothRoundTrips()
        {
            var header = HKXHeader.SkyrimSE();
            byte[] binary = PackFileFixture.WriteHKX(new hkaBone { m_lockTranslation = true }, header);
            int booleanOffset = ReadDataStart(binary) + sizeof(ulong);
            binary[booleanOffset] = 0xFE;
            binary[booleanOffset + 1] = 0x7A;
            binary[booleanOffset + 7] = 0xB3;

            var restored = AssertBothRoundTrips(binary, header);
            var bone = (hkaBone)restored.Root;
            Assert.IsTrue(bone.m_lockTranslation);
            bone.m_lockTranslation = false;
            binary[booleanOffset] = 0;
            CollectionAssert.AreEqual(binary, WritePackFile(restored));
        }

        [TestMethod]
        [DataRow("padding", "00")]
        [DataRow("boolean", "00")]
        [DataRow("boolean", "01")]
        [DataRow("string", "09")]
        [DataRow("string", "0A")]
        [DataRow("string", "0D")]
        [DataRow("string", "20")]
        [DataRow("string", "7F")]
        public void XMLRejectsPreservedBytesAlreadyRepresentedByTheModel(string kind, string value)
        {
            var header = HKXHeader.SkyrimSE();
            byte[] binary = PackFileFixture.WriteHKX(new hkaBone { m_lockTranslation = true }, header);
            binary[ReadDataStart(binary) + sizeof(ulong)] = 0xFE;
            using var xml = new MemoryStream();
            Util.WriteXML(Util.ReadHKX(binary), xml);
            xml.Position = 0;
            var document = XDocument.Load(xml);
            XNamespace layout = "urn:hkx3:layout";
            var preserved = document.Descendants(layout + "byte").Single();
            preserved.SetAttributeValue("kind", kind);
            preserved.SetAttributeValue("value", value);
            using var edited = new MemoryStream();
            document.Save(edited);
            edited.Position = 0;

            var error = Assert.ThrowsExactly<FormatException>(() => Util.ReadXML(edited, header));
            StringAssert.Contains(error.Message, $"The value '{value}' is already representable as {kind}");
        }

        [TestMethod]
        public void FinalFieldPaddingWithNoFollowingWritesSurvivesBothRoundTrips()
        {
            var header = HKXHeader.SkyrimSE();
            byte[] binary = PackFileFixture.WriteHKX(new hkaBone { m_name = null }, header);
            int dataLength = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(DataSectionHeader + 0x18));
            Assert.AreEqual(16, dataLength);
            binary[ReadDataStart(binary) + dataLength - 1] = 0xB3;

            var restored = AssertBothRoundTrips(binary, header);
            Assert.IsNull(((hkaBone)restored.Root).m_name);
        }

        [TestMethod]
        public void SameLayoutPointerEditsRetainUnrelatedPadding()
        {
            var header = HKXHeader.SkyrimSE();
            var root = new hkSimpleLocalFrame
            {
                m_transform = Matrix4x4.Identity,
                m_children = new[]
                {
                    new hkSimpleLocalFrame { m_name = "first", m_transform = Matrix4x4.Identity },
                    new hkSimpleLocalFrame { m_name = "second", m_transform = Matrix4x4.Identity }
                }
            };
            byte[] binary = PackFileFixture.WriteHKX(root, header);
            int dataStart = ReadDataStart(binary);
            binary[dataStart + 120] = 0x7A;
            var restored = AssertBothRoundTrips(binary, header);
            var children = ((hkSimpleLocalFrame)restored.Root).m_children;
            (children[0], children[1]) = (children[1], children[0]);

            // Only the destination words of the two global fixup records should change.
            int globalStart = dataStart + BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(DataSectionHeader + 0x1C));
            var firstDestination = binary.AsSpan(globalStart + 2 * sizeof(uint));
            var secondDestination = binary.AsSpan(globalStart + 5 * sizeof(uint));
            uint first = BinaryPrimitives.ReadUInt32LittleEndian(firstDestination);
            uint second = BinaryPrimitives.ReadUInt32LittleEndian(secondDestination);
            Assert.AreNotEqual(first, second);
            BinaryPrimitives.WriteUInt32LittleEndian(firstDestination, second);
            BinaryPrimitives.WriteUInt32LittleEndian(secondDestination, first);
            CollectionAssert.AreEqual(binary, WritePackFile(restored));
        }

        [TestMethod]
        public void InconsistentRootClassReferenceSurvivesBothRoundTrips()
        {
            var header = HKXHeader.SkyrimSE();
            byte[] binary = PackFileFixture.WriteHKX(new hkbStringEventPayload { m_data = "actual root" }, header);
            BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(0x20), 1);
            BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(0x24), 0);

            var restored = AssertBothRoundTrips(binary, header);
            Assert.AreEqual("actual root", ((hkbStringEventPayload)restored.Root).m_data);
        }

        [TestMethod]
        public void DisconnectedDefinitionsSurviveBothRoundTrips()
        {
            var header = HKXHeader.SkyrimSE();
            var root = new hkSimpleLocalFrame
            {
                m_name = "now disconnected",
                m_transform = Matrix4x4.Identity,
                m_children = new[] { new hkSimpleLocalFrame { m_name = "new root", m_transform = Matrix4x4.Identity } }
            };
            byte[] binary = PackFileFixture.WriteHKX(root, header);
            int virtualStart = ReadDataStart(binary)
                + BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(DataSectionHeader + 0x20));
            int newRootOffset = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(virtualStart + 3 * sizeof(uint)));
            Assert.IsTrue(newRootOffset > 0);
            // Both definitions have the same class, so only the root object offset needs to change.
            BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(0x1C), newRootOffset);

            var restored = AssertBothRoundTrips(binary, header);
            Assert.AreEqual("new root", ((hkSimpleLocalFrame)restored.Root).m_name);
            var disconnected = (hkSimpleLocalFrame)restored.SortedObjects[0];
            Assert.AreEqual("now disconnected", disconnected.m_name);
            Assert.AreSame(restored.Root, disconnected.m_children.Single());
        }

        [TestMethod]
        public void RestoresSignatureFromBinaryClassNameRecord()
        {
            var root = new hkbEvent { Signature = 0x1122_3344 };

            Assert.AreEqual(root.Signature, RoundTrip(root).Signature);
        }

        [TestMethod]
        public void ClassNameRecordCanBeWrittenToANonseekableStream()
        {
            var className = new HKXClassName(nameof(hkbEvent), 0x1122_3344);
            byte[] expected = [0x44, 0x33, 0x22, 0x11, 0x09, .. "hkbEvent\0"u8];
            using var output = new NonseekableMemoryStream(new byte[expected.Length]);

            className.Write(new BinaryWriterEx(output));

            CollectionAssert.AreEqual(expected, output.ToArray());
        }

        [TestMethod]
        public void UnpaddedIgnoredPointerAndArrayCanBeWrittenToANonseekableStream()
        {
            var serializer = new PackFileSerializer { _header = HKXHeader.SkyrimSE() };
            var expected = new byte[2 * sizeof(ulong) + 2 * sizeof(uint)];
            expected[^1] = 0x80;
            var initial = new byte[expected.Length];
            initial.AsSpan().Fill(0xFF);
            using var output = new NonseekableMemoryStream(initial);
            var writer = new BinaryWriterEx(false, true, output);

            serializer.WriteVoidPointer(writer);
            serializer.WriteVoidArray(writer);

            CollectionAssert.AreEqual(expected, output.ToArray());
        }

        [TestMethod]
        public void RejectsConflictingSignaturesDiscoveredFromRootBeforeWriting()
        {
            var child = new hkSimpleLocalFrame { Signature = 0x5566_7788 };
            var root = new hkSimpleLocalFrame { Signature = 0x1122_3344, m_children = new[] { child } };
            using var output = new MemoryStream();

            var packFile = PackFileFixture.Create(root, HKXHeader.SkyrimSE());
            var error = Assert.ThrowsExactly<InvalidDataException>(() => Util.WriteHKX(packFile, output));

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

            Assert.ThrowsExactly<ArgumentException>(() => PackFileFixture.WriteHKX(texture, HKXHeader.SkyrimSE()));
        }

        [TestMethod]
        public void MatrixThreeAndQsTransformPreserveAllStoredLanes()
        {
            var matrix = new Matrix4x4(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 0, 0, 0, 0);
            var atom = new hkpSetLocalRotationsConstraintAtom { m_rotationA = matrix };
            var animation = new hkaInterleavedUncompressedAnimation
            {
                m_transforms = new[] { matrix, default },
                m_floats = new[] { 19f }
            };
            byte[] binary = PackFileFixture.WriteHKX(animation, HKXHeader.SkyrimSE());
            int dataStart = ReadDataStart(binary);
            int localFixups = dataStart + BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(DataSectionHeader + 0x18));
            const int transformsOffset = 56;
            Assert.AreEqual(transformsOffset, BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(localFixups)));
            int transforms = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(localFixups + sizeof(uint)));
            int floats = BinaryPrimitives.ReadInt32LittleEndian(binary.AsSpan(localFixups + 3 * sizeof(uint)));
            var expected = new byte[2 * 12 * sizeof(float)];
            for (int lane = 0; lane < 12; lane++)
                BinaryPrimitives.WriteSingleLittleEndian(expected.AsSpan(lane * sizeof(float)), lane + 1);

            Assert.AreEqual(expected.Length, floats - transforms);
            CollectionAssert.AreEqual(expected, binary.AsSpan(dataStart + transforms, expected.Length).ToArray());
            Assert.AreEqual(matrix, RoundTrip(atom).m_rotationA);
            var restored = (hkaInterleavedUncompressedAnimation)Util.ReadHKX(binary).Root;
            CollectionAssert.AreEqual(animation.m_transforms.ToArray(), restored.m_transforms.ToArray());
            Assert.AreEqual(19f, restored.m_floats.Single());
        }

        [TestMethod]
        public void MatrixScalarsAndFixedArraysPreserveBytesAndCursor()
        {
            var matrix = new Matrix4x4(1, 2, 3, -0.0f, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
            var matrix3 = matrix with { M41 = 0, M42 = 0, M43 = 0, M44 = 0 };
            Matrix4x4[] fixedValues = [matrix, default];
            var serializer = new PackFileSerializer();
            var deserializer = new PackFileDeserializer();

            Verify(16, [matrix], bw => serializer.WriteMatrix4(bw, matrix), br => [deserializer.ReadMatrix4(br)]);
            Verify(12, [matrix3, default], bw => serializer.WriteRotationCStyleArray(bw, fixedValues),
                br => deserializer.ReadRotationCStyleArray(br, 2));
            Verify(12, [matrix3, default], bw => serializer.WriteQSTransformCStyleArray(bw, fixedValues),
                br => deserializer.ReadQSTransformCStyleArray(br, 2));
            Verify(16, fixedValues, bw => serializer.WriteTransformCStyleArray(bw, fixedValues),
                br => deserializer.ReadTransformCStyleArray(br, 2));

            static void Verify(int lanes, Matrix4x4[] values, Action<BinaryWriterEx> write,
                Func<BinaryReaderEx, Matrix4x4[]> read)
            {
                var expected = new byte[values.Length * lanes * sizeof(float)];
                for (int lane = 0; lane < lanes; lane++)
                    BinaryPrimitives.WriteSingleLittleEndian(expected.AsSpan(lane * sizeof(float)), lane == 3 ? -0.0f : lane + 1);

                using var stream = new MemoryStream();
                write(new BinaryWriterEx(stream));
                Assert.AreEqual((long)expected.Length, stream.Position);
                CollectionAssert.AreEqual(expected, stream.ToArray());
                stream.WriteByte(0xA5);
                stream.Position = 0;

                var reader = new BinaryReaderEx(stream);
                var decoded = read(reader);
                CollectionAssert.AreEqual(values, decoded);
                Assert.AreEqual(0x8000_0000u, BitConverter.SingleToUInt32Bits(decoded[0].M14));
                Assert.AreEqual((long)expected.Length, reader.Position);
                Assert.AreEqual((byte)0xA5, reader.ReadByte());
            }
        }

        private static PackFile AssertBothRoundTrips(byte[] source, HKXHeader header)
        {
            var packFile = Util.ReadHKX(source);
            CollectionAssert.AreEqual(source, WritePackFile(packFile), "HKX to HKX changed the fixture bytes.");

            using var xml = new MemoryStream();
            Util.WriteXML(packFile, xml);
            xml.Position = 0;
            var restored = Util.ReadXML(xml, header);
            CollectionAssert.AreEqual(source, WritePackFile(restored), "HKX through XML changed the fixture bytes.");
            return restored;
        }

        private static byte[] WritePackFile(PackFile packFile)
        {
            using var stream = new MemoryStream();
            Util.WriteHKX(packFile, stream);
            return stream.ToArray();
        }

        private static int ReadDataStart(byte[] bytes) =>
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(DataSectionHeader + 0x14));

        private static T RoundTrip<T>(T source) where T : IHavokObject
        {
            return (T)Util.ReadHKX(PackFileFixture.WriteHKX(source, HKXHeader.SkyrimSE())).Root;
        }

        private sealed class NonseekableMemoryStream(byte[] bytes) : MemoryStream(bytes)
        {
            public override bool CanSeek => false;

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override long Seek(long offset, SeekOrigin loc) => throw new NotSupportedException();
        }
    }
}
