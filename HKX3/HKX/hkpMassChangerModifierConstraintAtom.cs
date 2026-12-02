using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMassChangerModifierConstraintAtom Signature: 0xb6b28240 size: 80 flags: FLAGS_NONE

    // m_factorA m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_factorB m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    public partial class hkpMassChangerModifierConstraintAtom : hkpModifierConstraintAtom, IEquatable<hkpMassChangerModifierConstraintAtom?>
    {
        [field: HavokValueMember]
        public Vector4 m_factorA { set; get; }
        [field: HavokValueMember]
        public Vector4 m_factorB { set; get; }

        public override uint Signature { get; internal set; } = 0xb6b28240;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_factorA = br.ReadVector4();
            m_factorB = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_factorA);
            bw.WriteVector4(m_factorB);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_factorA = xd.ReadVector4(xe, nameof(m_factorA));
            m_factorB = xd.ReadVector4(xe, nameof(m_factorB));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_factorA), m_factorA);
            xs.WriteVector4(xe, nameof(m_factorB), m_factorB);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMassChangerModifierConstraintAtom);
        }

        public bool Equals(hkpMassChangerModifierConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

