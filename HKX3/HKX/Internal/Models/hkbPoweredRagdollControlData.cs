using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbPoweredRagdollControlData Signature: 0xf5ba21b size: 32 flags: FLAGS_NONE

    // m_maxForce m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_tau m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_damping m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_proportionalRecoveryVelocity m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_constantRecoveryVelocity m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkbPoweredRagdollControlData : IHavokObject, IEquatable<hkbPoweredRagdollControlData?>
    {
        [field: HavokValueMember]
        public float m_maxForce { set; get; }
        [field: HavokValueMember]
        public float m_tau { set; get; }
        [field: HavokValueMember]
        public float m_damping { set; get; }
        [field: HavokValueMember]
        public float m_proportionalRecoveryVelocity { set; get; }
        [field: HavokValueMember]
        public float m_constantRecoveryVelocity { set; get; }

        public virtual uint Signature { get; internal set; } = 0xf5ba21b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_maxForce = br.ReadSingle();
            m_tau = br.ReadSingle();
            m_damping = br.ReadSingle();
            m_proportionalRecoveryVelocity = br.ReadSingle();
            m_constantRecoveryVelocity = br.ReadSingle();
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSingle(m_maxForce);
            bw.WriteSingle(m_tau);
            bw.WriteSingle(m_damping);
            bw.WriteSingle(m_proportionalRecoveryVelocity);
            bw.WriteSingle(m_constantRecoveryVelocity);
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_maxForce = xd.ReadSingle(xe, nameof(m_maxForce));
            m_tau = xd.ReadSingle(xe, nameof(m_tau));
            m_damping = xd.ReadSingle(xe, nameof(m_damping));
            m_proportionalRecoveryVelocity = xd.ReadSingle(xe, nameof(m_proportionalRecoveryVelocity));
            m_constantRecoveryVelocity = xd.ReadSingle(xe, nameof(m_constantRecoveryVelocity));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFloat(xe, nameof(m_maxForce), m_maxForce);
            xs.WriteFloat(xe, nameof(m_tau), m_tau);
            xs.WriteFloat(xe, nameof(m_damping), m_damping);
            xs.WriteFloat(xe, nameof(m_proportionalRecoveryVelocity), m_proportionalRecoveryVelocity);
            xs.WriteFloat(xe, nameof(m_constantRecoveryVelocity), m_constantRecoveryVelocity);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbPoweredRagdollControlData);
        }

        public bool Equals(hkbPoweredRagdollControlData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

