using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbRigidBodyRagdollControlData Signature: 0x1e0bc068 size: 64 flags: FLAGS_NONE

    // m_keyFrameHierarchyControlData m_class: hkaKeyFrameHierarchyUtilityControlData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_durationToBlend m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    internal partial class hkbRigidBodyRagdollControlData : IHavokObject, IEquatable<hkbRigidBodyRagdollControlData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkaKeyFrameHierarchyUtilityControlData m_keyFrameHierarchyControlData { set; get; } = new();
        [field: HavokValueMember]
        public float m_durationToBlend { set; get; }

        public virtual uint Signature { get; internal set; } = 0x1e0bc068;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_keyFrameHierarchyControlData, nameof(m_keyFrameHierarchyControlData));
            m_durationToBlend = br.ReadSingle();
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_keyFrameHierarchyControlData, nameof(m_keyFrameHierarchyControlData));
            bw.WriteSingle(m_durationToBlend);
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_keyFrameHierarchyControlData = xd.ReadClass<hkaKeyFrameHierarchyUtilityControlData>(xe, nameof(m_keyFrameHierarchyControlData));
            m_durationToBlend = xd.ReadSingle(xe, nameof(m_durationToBlend));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkaKeyFrameHierarchyUtilityControlData>(xe, nameof(m_keyFrameHierarchyControlData), m_keyFrameHierarchyControlData);
            xs.WriteFloat(xe, nameof(m_durationToBlend), m_durationToBlend);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbRigidBodyRagdollControlData);
        }

        public bool Equals(hkbRigidBodyRagdollControlData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

