using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpLimitedForceConstraintMotor Signature: 0x3377b0b0 size: 32 flags: FLAGS_NONE

    // m_minForce m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_maxForce m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    public partial class hkpLimitedForceConstraintMotor : hkpConstraintMotor, IEquatable<hkpLimitedForceConstraintMotor?>
    {
        [field: HavokValueMember]
        public float m_minForce { set; get; }
        [field: HavokValueMember]
        public float m_maxForce { set; get; }

        public override uint Signature { get; internal set; } = 0x3377b0b0;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_minForce = br.ReadSingle();
            m_maxForce = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_minForce);
            bw.WriteSingle(m_maxForce);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_minForce = xd.ReadSingle(xe, nameof(m_minForce));
            m_maxForce = xd.ReadSingle(xe, nameof(m_maxForce));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_minForce), m_minForce);
            xs.WriteFloat(xe, nameof(m_maxForce), m_maxForce);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpLimitedForceConstraintMotor);
        }

        public bool Equals(hkpLimitedForceConstraintMotor? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

