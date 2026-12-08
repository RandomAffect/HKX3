using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Numerics;
using System.Reflection;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class HavokValueEqualityTests
    {
        [TestMethod]
        public void DefaultModelsCompareAndHash()
        {
            var models = typeof(IHavokObject).Assembly.GetTypes().Where(type =>
                typeof(IHavokObject).IsAssignableFrom(type) && !type.IsAbstract &&
                type.GetConstructor(System.Type.EmptyTypes) is not null);

            foreach (var type in models)
            {
                var first = (IHavokObject)Activator.CreateInstance(type)!;
                var second = (IHavokObject)Activator.CreateInstance(type)!;
                Assert.IsTrue(first.Equals(second), type.Name);
                Assert.AreEqual(first.GetHashCode(), second.GetHashCode(), type.Name);
            }
        }

        [TestMethod]
        public void NullStringsAreHashableAndDistinctFromStoredEmptyStrings()
        {
            var first = new hkbProjectStringData { m_eventNames = new[] { "start", null }, m_rootPath = null };
            var second = new hkbProjectStringData { m_eventNames = new List<string?> { "start", null }, m_rootPath = null };
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            second.m_rootPath = string.Empty;
            Assert.AreNotEqual(first, second);
            second.m_rootPath = null;
            second.m_eventNames[1] = string.Empty;
            Assert.AreNotEqual(first, second);
        }

        [TestMethod]
        public void CollectionHashUsesOrderAndRepeatedValues()
        {
            var values = new hkbProjectStringData();
            var orderedHashes = new HashSet<int>();
            var repeatedHashes = new HashSet<int>();
            for (int i = 0; i < 8; i++)
            {
                values.m_eventNames = Enumerable.Range(i, 8).Select(index => ((char)('a' + index % 8)).ToString()).ToArray();
                orderedHashes.Add(values.GetHashCode());
                values.m_eventNames = new[] { i.ToString(), i.ToString() };
                repeatedHashes.Add(values.GetHashCode());
            }

            Assert.IsTrue(orderedHashes.Count > 1);
            Assert.IsTrue(repeatedHashes.Count > 1);
        }

        [TestMethod]
        public void BaseTypedEqualityAndHashUseDerivedAndInheritedFields()
        {
            hkBaseObject first = new hkbRealEventPayload { m_data = 1 };
            hkBaseObject second = new hkbRealEventPayload { m_data = 2 };
            Assert.IsFalse(first.Equals(second));
            Assert.IsFalse(EqualityComparer<hkBaseObject>.Default.Equals(first, second));
            Assert.IsFalse(((object)first).Equals(second));

            ((hkbRealEventPayload)second).m_data = 1;
            Assert.IsTrue(new HashSet<hkBaseObject> { first }.Contains(second));
            second.ReadXML(new XMLDeserializer(), XElement.Parse("""
                <hkobject>
                  <hkparam name="data">1</hkparam>
                  <hkparam name="referenceCount">3</hkparam>
                </hkobject>
                """));
            Assert.IsFalse(first.Equals(second));
        }

        [TestMethod]
        public void InheritedConstraintAtomEqualityUsesRuntimeTypesAndDerivedFields()
        {
            var first = new hkpMassChangerModifierConstraintAtom { m_factorA = Vector4.UnitX };
            var second = new hkpMassChangerModifierConstraintAtom();
            object firstObject = first;
            hkpConstraintAtom firstAtom = first;
            IEquatable<hkpMassChangerModifierConstraintAtom?> firstEquatable = first;

            Assert.IsFalse(firstObject.Equals(second));
            Assert.IsFalse(firstAtom.Equals(second));
            Assert.IsFalse(firstEquatable.Equals(second));

            second.m_factorA = Vector4.UnitX;
            Assert.IsTrue(firstObject.Equals(second));
            Assert.IsTrue(firstAtom.Equals(second));
            Assert.IsTrue(firstEquatable.Equals(second));
            Assert.AreEqual(firstObject.GetHashCode(), second.GetHashCode());

            var sibling = new hkpCenterOfMassChangerModifierConstraintAtom { m_displacementA = Vector4.UnitX };
            Assert.IsFalse(firstObject.Equals(sibling));
            Assert.IsFalse(firstAtom.Equals(sibling));
        }

        [TestMethod]
        public void ScalarFloatEqualityAndHashAgreeForZerosAndNaNs()
        {
            var first = new hkbRealEventPayload { m_data = 0f };
            var second = new hkbRealEventPayload { m_data = -0f };
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            first.m_data = BitConverter.Int32BitsToSingle(0x7fc00001);
            second.m_data = BitConverter.Int32BitsToSingle(0x7fc00002);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void HavokHalfUsesTheHavokFloatEncoding()
        {
            var first = new hkHalf8();
            var second = new hkHalf8();
            first.m_quad[0] = BitConverter.UInt16BitsToHalf(0x7C01);
            second.m_quad[0] = BitConverter.UInt16BitsToHalf(0x7C02);
            Assert.AreNotEqual(first, second);

            first.m_quad[0] = BitConverter.UInt16BitsToHalf(0x7F80);
            second.m_quad[0] = BitConverter.UInt16BitsToHalf(0x7FC1);
            Assert.AreNotEqual(first, second);

            first.m_quad[0] = BitConverter.UInt16BitsToHalf(0x7FC2);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void OpaqueBytesParticipateInValueEquality()
        {
            var first = new hkColor();
            var second = new hkColor();
            var node = new XElement("hkobject");
            new XMLSerializer().WriteHexBytes(node, "unk0", new byte[] { 0x37 });
            second.ReadXML(new XMLDeserializer(), node);
            Assert.AreNotEqual(first, second);

            first.ReadXML(new XMLDeserializer(), node);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void ByteBuffersHashTheSameAcrossCollectionTypes()
        {
            var first = new hkaQuantizedAnimation { m_data = new byte[] { 0x37, 0x48, 0x37 } };
            var second = new hkaQuantizedAnimation { m_data = new List<byte> { 0x37, 0x48, 0x37 } };
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            second.m_data[1] = 0x37;
            Assert.AreNotEqual(first, second);
        }

        [TestMethod]
        public void FieldsWrittenOnlyByTheBinaryWriterParticipateInEquality()
        {
            var first = new hkbCharacter();
            var second = new hkbCharacter();
            var flag = typeof(hkbCharacter).GetProperty("m_deletePoseLocal", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(flag);
            flag!.SetValue(second, true);
            Assert.AreNotEqual(first, second);

            flag.SetValue(first, true);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void Matrix3OmitsTheUnwrittenRowAndKeepsTheStoredFourthComponents()
        {
            var first = new hkxScene { m_appliedTransform = Matrix4x4.Identity };
            var matrix = Matrix4x4.Identity;
            matrix.M41 = 27;
            matrix.M44 = 12;
            var second = new hkxScene { m_appliedTransform = matrix };
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            matrix.M14 = 9;
            second.m_appliedTransform = matrix;
            Assert.AreNotEqual(first, second);
        }

        [TestMethod]
        public void PointerCyclesHashAndPreserveSharing()
        {
            var first = new hkbModifierList();
            first.m_modifiers = new hkbModifier?[] { first, null, first };
            var second = new hkbModifierList();
            second.m_modifiers = new hkbModifier?[] { second, null, second };

            Assert.IsTrue(new HashSet<hkbModifier> { first }.Contains(second));

            var duplicate = new hkbModifierList { m_modifiers = second.m_modifiers };
            second.m_modifiers[2] = duplicate;
            Assert.IsFalse(first.Equals(second));
            Assert.IsFalse(second.Equals(first));
            _ = second.GetHashCode();
        }

        [TestMethod]
        public void InlineOccurrencesCompareByValue()
        {
            var value = new hkbVariableInfo { m_type = 7 };
            var first = new hkbBehaviorGraphData { m_variableInfos = new[] { value, value } };
            var second = new hkbBehaviorGraphData
            {
                m_variableInfos = new[] { new hkbVariableInfo { m_type = 7 }, new hkbVariableInfo { m_type = 7 } }
            };

            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void DeepPointerChainsCompareAndHash()
        {
            var first = new hkSimpleLocalFrame();
            var second = new hkSimpleLocalFrame();
            for (int i = 0; i < 10_000; i++)
            {
                first = new hkSimpleLocalFrame { m_parentFrame = first };
                second = new hkSimpleLocalFrame { m_parentFrame = second };
            }

            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }

        [TestMethod]
        public void FixupUsesTheSerializedDestinationSection()
        {
            var first = new GlobalFixup { Src = 4, DstSectionIndex = 2, Dst = 20 };
            var second = new GlobalFixup { Src = 4, DstSectionIndex = 2, Dst = 20 };
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());

            second.DstSectionIndex = 0;
            Assert.AreNotEqual(first, second);
        }
    }
}
