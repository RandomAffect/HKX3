using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbDelayedModifier Signature: 0x8e101a7a size: 104 flags: FLAGS_NONE

    // m_delaySeconds m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_durationSeconds m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    // m_secondsElapsed m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 100 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbDelayedModifier : hkbModifierWrapper, IEquatable<hkbDelayedModifier?>
    {
        [field: HavokValueMember]
        public float m_delaySeconds { set; get; }
        [field: HavokValueMember]
        public float m_durationSeconds { set; get; }
        [field: HavokValueMember]
        private float m_secondsElapsed { set; get; }
        [field: HavokValueMember]
        private bool m_isActive { set; get; }

        public override uint Signature { get; internal set; } = 0x8e101a7a;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_delaySeconds = br.ReadSingle();
            m_durationSeconds = br.ReadSingle();
            m_secondsElapsed = br.ReadSingle();
            m_isActive = br.ReadBoolean();
            br.Position += 3;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_delaySeconds);
            bw.WriteSingle(m_durationSeconds);
            bw.WriteSingle(m_secondsElapsed);
            bw.WriteBoolean(m_isActive);
            bw.Position += 3;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_delaySeconds = xd.ReadSingle(xe, nameof(m_delaySeconds));
            m_durationSeconds = xd.ReadSingle(xe, nameof(m_durationSeconds));
            m_secondsElapsed = xd.ReadSingle(xe, nameof(m_secondsElapsed));
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_delaySeconds), m_delaySeconds);
            xs.WriteFloat(xe, nameof(m_durationSeconds), m_durationSeconds);
            xs.WriteFloat(xe, nameof(m_secondsElapsed), m_secondsElapsed);
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbDelayedModifier);
        }

        public bool Equals(hkbDelayedModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

