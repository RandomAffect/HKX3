using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpGenericConstraintData Signature: 0xfa824640 size: 128 flags: FLAGS_NONE

    // m_atoms m_class: hkpBridgeAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_scheme m_class: hkpGenericConstraintDataScheme Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpGenericConstraintData : hkpConstraintData, IEquatable<hkpGenericConstraintData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpBridgeAtoms m_atoms { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpGenericConstraintDataScheme m_scheme { set; get; } = new();

        public override uint Signature { get; internal set; } = 0xfa824640;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_atoms.Read(des, br);
            m_scheme.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_atoms.Write(s, bw);
            m_scheme.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_atoms = xd.ReadClass<hkpBridgeAtoms>(xe, nameof(m_atoms));
            m_scheme = xd.ReadClass<hkpGenericConstraintDataScheme>(xe, nameof(m_scheme));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpBridgeAtoms>(xe, nameof(m_atoms), m_atoms);
            xs.WriteClass<hkpGenericConstraintDataScheme>(xe, nameof(m_scheme), m_scheme);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpGenericConstraintData);
        }

        public bool Equals(hkpGenericConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

