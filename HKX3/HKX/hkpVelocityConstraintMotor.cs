using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpVelocityConstraintMotor Signature: 0xfca2fcc3 size: 48 flags: FLAGS_NONE

    // m_tau m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_velocityTarget m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_useVelocityTargetFromConstraintTargets m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    public partial class hkpVelocityConstraintMotor : hkpLimitedForceConstraintMotor, IEquatable<hkpVelocityConstraintMotor?>
    {
        [field: HavokValueMember]
        public float m_tau { set; get; }
        [field: HavokValueMember]
        public float m_velocityTarget { set; get; }
        [field: HavokValueMember]
        public bool m_useVelocityTargetFromConstraintTargets { set; get; }

        public override uint Signature { get; internal set; } = 0xfca2fcc3;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_tau = br.ReadSingle();
            m_velocityTarget = br.ReadSingle();
            m_useVelocityTargetFromConstraintTargets = br.ReadBoolean();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_tau);
            bw.WriteSingle(m_velocityTarget);
            bw.WriteBoolean(m_useVelocityTargetFromConstraintTargets);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_tau = xd.ReadSingle(xe, nameof(m_tau));
            m_velocityTarget = xd.ReadSingle(xe, nameof(m_velocityTarget));
            m_useVelocityTargetFromConstraintTargets = xd.ReadBoolean(xe, nameof(m_useVelocityTargetFromConstraintTargets));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_tau), m_tau);
            xs.WriteFloat(xe, nameof(m_velocityTarget), m_velocityTarget);
            xs.WriteBoolean(xe, nameof(m_useVelocityTargetFromConstraintTargets), m_useVelocityTargetFromConstraintTargets);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpVelocityConstraintMotor);
        }

        public bool Equals(hkpVelocityConstraintMotor? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

