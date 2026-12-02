using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpSpringDamperConstraintMotor Signature: 0x7ead26f6 size: 40 flags: FLAGS_NONE

    // m_springConstant m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_springDamping m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    public partial class hkpSpringDamperConstraintMotor : hkpLimitedForceConstraintMotor, IEquatable<hkpSpringDamperConstraintMotor?>
    {
        [field: HavokValueMember]
        public float m_springConstant { set; get; }
        [field: HavokValueMember]
        public float m_springDamping { set; get; }

        public override uint Signature { get; internal set; } = 0x7ead26f6;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_springConstant = br.ReadSingle();
            m_springDamping = br.ReadSingle();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_springConstant);
            bw.WriteSingle(m_springDamping);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_springConstant = xd.ReadSingle(xe, nameof(m_springConstant));
            m_springDamping = xd.ReadSingle(xe, nameof(m_springDamping));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_springConstant), m_springConstant);
            xs.WriteFloat(xe, nameof(m_springDamping), m_springDamping);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpSpringDamperConstraintMotor);
        }

        public bool Equals(hkpSpringDamperConstraintMotor? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

