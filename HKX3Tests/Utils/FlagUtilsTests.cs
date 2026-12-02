using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Xml.Linq;

namespace HKX3.Tests
{
    [TestClass]
    public class FlagUtilsTests
    {
        [TestMethod]
        public void EnumToNumber()
        {
            var test = VariableType.VARIABLE_TYPE_BOOL;
            Assert.AreEqual<uint>(0, test.ToEnumValue<VariableType, uint>());
        }

        [TestMethod]
        public void StringToEnumNumber()
        {
            var test = "VARIABLE_TYPE_BOOL";
            Assert.AreEqual<uint>(0, test.ToEnumValue<VariableType, uint>());
        }

        [TestMethod]
        public void StringToEnumNumberNotExist()
        {
            var test = "NOT_EXIST";
            Assert.ThrowsExactly<KeyNotFoundException>(() =>
            {
                test.ToEnumValue<VariableType, uint>();
            });
        }

        [TestMethod]
        public void StringToEnumNumberNotExistConvered()
        {
            // not exist, maybe custom enum
            string test = "9";
            Assert.AreEqual<uint>(9, test.ToEnumValue<VariableType, uint>());
        }

        [TestMethod]
        public void ValueToEnumName()
        {
            uint test = 0;
            Assert.AreEqual("VARIABLE_TYPE_BOOL", test.ToEnumName<VariableType, uint>());
        }

        [TestMethod]
        public void ValueToEnumNameNotExist()
        {
            // not exist, maybe custom enum
            uint test = 80;
            Assert.AreEqual("80", test.ToEnumName<VariableType, uint>());
        }

        [TestMethod]
        public void ValueToFlagString()
        {
            // FLAG_NOT_VARIABLE|FLAG_NORMALIZED|FLAG_RAGDOLL
            short flagValue = 4 | 2 | 1;
            Assert.AreEqual("FLAG_NOT_VARIABLE|FLAG_NORMALIZED|FLAG_RAGDOLL", flagValue.ToFlagString<RoleFlags, short>());
        }

        [TestMethod]
        public void ValueToFlagStringWithNotExist()
        {
            // FLAG_NOT_VARIABLE|FLAG_NORMALIZED|FLAG_RAGDOLL|192
            short flagValue = 4 | 2 | 1 | 192;
            Assert.AreEqual("FLAG_NOT_VARIABLE|FLAG_NORMALIZED|FLAG_RAGDOLL|192", flagValue.ToFlagString<RoleFlags, short>());
        }
        [TestMethod]
        public void ValueToFlagStringWithNotExist2()
        {
            // FLAG_NOT_VARIABLE|FLAG_RAGDOLL|FLAG_NONE|0x4c0
            short flagValue = 4 | 1 | 0 | 0x4c0;
            Assert.AreEqual("FLAG_NOT_VARIABLE|FLAG_RAGDOLL|1216", flagValue.ToFlagString<RoleFlags, short>());
        }

        [TestMethod]
        public void FlagStringToValueWithNotExist2()
        {
            // FLAG_NOT_VARIABLE|FLAG_RAGDOLL|FLAG_NONE|0x4c0
            string flagString = "FLAG_NOT_VARIABLE | FLAG_RAGDOLL | 0x4c0 ";
            Assert.AreEqual(4 | 1 | 0 | 0x4c0, flagString.ToFlagValue<RoleFlags, short>());
        }

        [TestMethod]
        public void ValueToFlagStringZero()
        {
            // FLAG_NONE
            short flagValue = 0;
            Assert.AreEqual("FLAG_NONE", flagValue.ToFlagString<RoleFlags, short>());
        }

        [TestMethod]
        public void ValueToFlagStringUsesDecimalZeroWhenUnnamed()
        {
            Assert.AreEqual("0", 0.ToFlagString<OverlappingFlags, int>());
        }

        [TestMethod]
        public void ValueToFlagStringPreservesCompositeOrderAndAliasSpelling()
        {
            int flagValue = 1 | 2 | 4 | 8;
            string fourth = OverlappingFlags.Fourth.ToString();

            Assert.AreEqual($"{fourth}|SecondAndThird|First", flagValue.ToFlagString<OverlappingFlags, int>());
        }

        [TestMethod]
        public void FlagStringToValue()
        {
            string flagString = "FLAG_NOT_VARIABLE| FLAG_NORMALIZED | FLAG_RAGDOLL";
            Assert.AreEqual(4 | 2 | 1, flagString.ToFlagValue<RoleFlags, short>());
        }

        [TestMethod]
        public void FlagStringToValueWithNotExist()
        {
            string flagString = "FLAG_NOT_VARIABLE| FLAG_NORMALIZED | FLAG_RAGDOLL | 192";
            Assert.AreEqual(4 | 2 | 1 | 192, flagString.ToFlagValue<RoleFlags, short>());
        }

        [TestMethod]
        public void FlagStringToValueWithNotExistHex()
        {
            string flagString = "FLAG_NOT_VARIABLE| FLAG_NORMALIZED | FLAG_RAGDOLL | 0xC0";
            Assert.AreEqual(4 | 2 | 1 | 192, flagString.ToFlagValue<RoleFlags, short>());
        }

        [TestMethod]
        [DataRow("VARIABLE_TYPE_INVALID")]
        [DataRow("4294967295")]
        [DataRow("-1")]
        [DataRow("0xFF")]
        public void VariableTypeAcceptsLegacyAndFieldWidthValues(string token)
        {
            Assert.AreEqual((sbyte)-1, token.ToEnumValue<VariableType, sbyte>());
        }

        [TestMethod]
        [DataRow("256")]
        [DataRow("0x100")]
        [DataRow("0xGG")]
        public void InvalidFieldWidthNumbersAreRejected(string token)
        {
            Assert.ThrowsExactly<KeyNotFoundException>(() => token.ToEnumValue<VariableType, byte>());
        }

        [TestMethod]
        public void XMLRoundTripsEnumsWithDifferentBackingAndFieldWidths()
        {
            var command = new hkbSetWordVariableCommand { m_type = (byte)VariableType.VARIABLE_TYPE_INT16 };
            var variable = new hkbVariableInfo { m_type = -1 };
            var unknownVariable = new hkbVariableInfo { m_type = -2 };
            var member = new hkClassMember { m_flags = (ushort)FlagValues.FLAGS_NOT_SERIALIZABLE };

            Assert.AreEqual(command.m_type, RoundTripXML(command).m_type);
            Assert.AreEqual(variable.m_type, RoundTripXML(variable).m_type);
            Assert.AreEqual(unknownVariable.m_type, RoundTripXML(unknownVariable).m_type);
            Assert.AreEqual(member.m_flags, RoundTripXML(member).m_flags);
        }

        [TestMethod]
        public void XMLRoundTripsSignedFlagsWithUnknownHighBit()
        {
            var role = new hkbRoleAttribute { m_flags = unchecked((short)0x8001) };

            Assert.AreEqual("FLAG_RAGDOLL|-32768", role.m_flags.ToFlagString<RoleFlags, short>());
            Assert.AreEqual(role.m_flags, RoundTripXML(role).m_flags);
        }

        [TestMethod]
        public void XMLReadsMixedFlagTokensAndDefaultsAnOmittedFieldToZero()
        {
            var element = XElement.Parse("""
                <hkobject>
                  <hkparam name="flags"> | FLAG_RAGDOLL | | 0xC0 | </hkparam>
                </hkobject>
                """);
            var reader = new XMLDeserializer();

            Assert.AreEqual((short)0xC1, reader.ReadFlag<RoleFlags, short>(element, "m_flags"));
            Assert.AreEqual((short)0, reader.ReadFlag<RoleFlags, short>(element, "m_missing"));
        }

        [Flags]
        private enum OverlappingFlags
        {
            First = 1,
            Second = 2,
            FirstAndSecond = First | Second,
            Third = 4,
            SecondAndThird = Second | Third,
            Fourth = 8,
            FourthAlias = Fourth,
        }

        private static T RoundTripXML<T>(T root) where T : IHavokObject
        {
            var header = HKXHeader.SkyrimSE();
            var packFile = new PackFile(header, root, new Dictionary<uint, IHavokObject>());
            using var stream = new MemoryStream();
            Util.WriteXML(packFile, stream);
            stream.Position = 0;
            return (T)Util.ReadXML(stream, header).Root;
        }
    }
}
