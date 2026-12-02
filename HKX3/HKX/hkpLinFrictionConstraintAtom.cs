using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpLinFrictionConstraintAtom Signature: 0x3e94ef7c size: 8 flags: FLAGS_NONE

    // m_isEnabled m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    // m_frictionAxis m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 3 flags: FLAGS_NONE enum: 
    // m_maxFrictionForce m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    public partial class hkpLinFrictionConstraintAtom : hkpConstraintAtom, IEquatable<hkpLinFrictionConstraintAtom?>
    {
        [field: HavokValueMember]
        public byte m_isEnabled { set; get; }
        [field: HavokValueMember]
        public byte m_frictionAxis { set; get; }
        [field: HavokValueMember]
        public float m_maxFrictionForce { set; get; }

        public override uint Signature { get; internal set; } = 0x3e94ef7c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_isEnabled = br.ReadByte();
            m_frictionAxis = br.ReadByte();
            m_maxFrictionForce = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_isEnabled);
            bw.WriteByte(m_frictionAxis);
            bw.WriteSingle(m_maxFrictionForce);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_isEnabled = xd.ReadByte(xe, nameof(m_isEnabled));
            m_frictionAxis = xd.ReadByte(xe, nameof(m_frictionAxis));
            m_maxFrictionForce = xd.ReadSingle(xe, nameof(m_maxFrictionForce));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_isEnabled), m_isEnabled);
            xs.WriteNumber(xe, nameof(m_frictionAxis), m_frictionAxis);
            xs.WriteFloat(xe, nameof(m_maxFrictionForce), m_maxFrictionForce);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpLinFrictionConstraintAtom);
        }

        public bool Equals(hkpLinFrictionConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

