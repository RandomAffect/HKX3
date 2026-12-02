using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // BSPassByTargetTriggerModifier Signature: 0x703d7b66 size: 160 flags: FLAGS_NONE

    // m_targetPosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_radius m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_movementDirection m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_triggerEvent m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    // m_targetPassed m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 144 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSPassByTargetTriggerModifier : hkbModifier, IEquatable<BSPassByTargetTriggerModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_targetPosition { set; get; }
        [field: HavokValueMember]
        public float m_radius { set; get; }
        [field: HavokValueMember]
        public Vector4 m_movementDirection { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_triggerEvent { set; get; } = new();
        [field: HavokValueMember]
        private bool m_targetPassed { set; get; }

        public override uint Signature { get; internal set; } = 0x703d7b66;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_targetPosition = br.ReadVector4();
            m_radius = br.ReadSingle();
            br.Position += 12;
            m_movementDirection = br.ReadVector4();
            m_triggerEvent.Read(des, br);
            m_targetPassed = br.ReadBoolean();
            br.Position += 15;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_targetPosition);
            bw.WriteSingle(m_radius);
            bw.Position += 12;
            bw.WriteVector4(m_movementDirection);
            m_triggerEvent.Write(s, bw);
            bw.WriteBoolean(m_targetPassed);
            bw.Position += 15;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_targetPosition = xd.ReadVector4(xe, nameof(m_targetPosition));
            m_radius = xd.ReadSingle(xe, nameof(m_radius));
            m_movementDirection = xd.ReadVector4(xe, nameof(m_movementDirection));
            m_triggerEvent = xd.ReadClass<hkbEventProperty>(xe, nameof(m_triggerEvent));
            m_targetPassed = xd.ReadBoolean(xe, nameof(m_targetPassed));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_targetPosition), m_targetPosition);
            xs.WriteFloat(xe, nameof(m_radius), m_radius);
            xs.WriteVector4(xe, nameof(m_movementDirection), m_movementDirection);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_triggerEvent), m_triggerEvent);
            xs.WriteBoolean(xe, nameof(m_targetPassed), m_targetPassed);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSPassByTargetTriggerModifier);
        }

        public bool Equals(BSPassByTargetTriggerModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

