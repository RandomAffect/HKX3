using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventDrivenModifier Signature: 0x7ed3f44e size: 104 flags: FLAGS_NONE

    // m_activateEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_deactivateEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    // m_activeByDefault m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 97 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbEventDrivenModifier : hkbModifierWrapper, IEquatable<hkbEventDrivenModifier?>
    {
        [field: HavokValueMember]
        public int m_activateEventId { set; get; }
        [field: HavokValueMember]
        public int m_deactivateEventId { set; get; }
        [field: HavokValueMember]
        public bool m_activeByDefault { set; get; }
        [field: HavokValueMember]
        private bool m_isActive { set; get; }

        public override uint Signature { get; internal set; } = 0x7ed3f44e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_activateEventId = br.ReadInt32();
            m_deactivateEventId = br.ReadInt32();
            m_activeByDefault = br.ReadBoolean();
            m_isActive = br.ReadBoolean();
            br.Position += 6;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_activateEventId);
            bw.WriteInt32(m_deactivateEventId);
            bw.WriteBoolean(m_activeByDefault);
            bw.WriteBoolean(m_isActive);
            bw.Position += 6;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_activateEventId = xd.ReadInt32(xe, nameof(m_activateEventId));
            m_deactivateEventId = xd.ReadInt32(xe, nameof(m_deactivateEventId));
            m_activeByDefault = xd.ReadBoolean(xe, nameof(m_activeByDefault));
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_activateEventId), m_activateEventId);
            xs.WriteNumber(xe, nameof(m_deactivateEventId), m_deactivateEventId);
            xs.WriteBoolean(xe, nameof(m_activeByDefault), m_activeByDefault);
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventDrivenModifier);
        }

        public bool Equals(hkbEventDrivenModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

