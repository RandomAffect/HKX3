using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpHingeLimitsDataAtoms Signature: 0x555876ff size: 144 flags: FLAGS_NONE

    // m_rotations m_class: hkpSetLocalRotationsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_angLimit m_class: hkpAngLimitConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_2dAng m_class: hkp2dAngConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    internal partial class hkpHingeLimitsDataAtoms : IHavokObject, IEquatable<hkpHingeLimitsDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalRotationsConstraintAtom m_rotations { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpAngLimitConstraintAtom m_angLimit { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkp2dAngConstraintAtom m_2dAng { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0x555876ff;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_rotations, nameof(m_rotations));
            des.ReadInlineObject(br, m_angLimit, nameof(m_angLimit));
            des.ReadInlineObject(br, m_2dAng, nameof(m_2dAng));
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_rotations, nameof(m_rotations));
            s.WriteInlineObject(bw, m_angLimit, nameof(m_angLimit));
            s.WriteInlineObject(bw, m_2dAng, nameof(m_2dAng));
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_rotations = xd.ReadClass<hkpSetLocalRotationsConstraintAtom>(xe, nameof(m_rotations));
            m_angLimit = xd.ReadClass<hkpAngLimitConstraintAtom>(xe, nameof(m_angLimit));
            m_2dAng = xd.ReadClass<hkp2dAngConstraintAtom>(xe, nameof(m_2dAng));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalRotationsConstraintAtom>(xe, nameof(m_rotations), m_rotations);
            xs.WriteClass<hkpAngLimitConstraintAtom>(xe, nameof(m_angLimit), m_angLimit);
            xs.WriteClass<hkp2dAngConstraintAtom>(xe, nameof(m_2dAng), m_2dAng);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpHingeLimitsDataAtoms);
        }

        public bool Equals(hkpHingeLimitsDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

