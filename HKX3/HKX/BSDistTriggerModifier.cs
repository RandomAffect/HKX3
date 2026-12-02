using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // BSDistTriggerModifier Signature: 0xb34d2bbd size: 128 flags: FLAGS_NONE

    // m_targetPosition m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_distance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_distanceTrigger m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 100 flags: FLAGS_NONE enum: 
    // m_triggerEvent m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    public partial class BSDistTriggerModifier : hkbModifier, IEquatable<BSDistTriggerModifier?>
    {
        [field: HavokValueMember]
        public Vector4 m_targetPosition { set; get; }
        [field: HavokValueMember]
        public float m_distance { set; get; }
        [field: HavokValueMember]
        public float m_distanceTrigger { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_triggerEvent { set; get; } = new();

        public override uint Signature { get; internal set; } = 0xb34d2bbd;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_targetPosition = br.ReadVector4();
            m_distance = br.ReadSingle();
            m_distanceTrigger = br.ReadSingle();
            m_triggerEvent.Read(des, br);
            br.Position += 8;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_targetPosition);
            bw.WriteSingle(m_distance);
            bw.WriteSingle(m_distanceTrigger);
            m_triggerEvent.Write(s, bw);
            bw.Position += 8;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_targetPosition = xd.ReadVector4(xe, nameof(m_targetPosition));
            m_distance = xd.ReadSingle(xe, nameof(m_distance));
            m_distanceTrigger = xd.ReadSingle(xe, nameof(m_distanceTrigger));
            m_triggerEvent = xd.ReadClass<hkbEventProperty>(xe, nameof(m_triggerEvent));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_targetPosition), m_targetPosition);
            xs.WriteFloat(xe, nameof(m_distance), m_distance);
            xs.WriteFloat(xe, nameof(m_distanceTrigger), m_distanceTrigger);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_triggerEvent), m_triggerEvent);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSDistTriggerModifier);
        }

        public bool Equals(BSDistTriggerModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

