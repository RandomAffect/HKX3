using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX2
{
    // BSRagdollContactListenerModifier Signatire: 0x8003d8ce size: 136 flags: FLAGS_NONE

    // m_contactEvent m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_bones m_class: hkbBoneIndexArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_throwEvent m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_ragdollRigidBodies m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 120 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSRagdollContactListenerModifier : hkbModifier, IEquatable<BSRagdollContactListenerModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        public hkbEventProperty m_contactEvent { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        public hkbBoneIndexArray? m_bones { set; get; }
        private bool m_throwEvent { set; get; }
        private IList<object> m_ragdollRigidBodies { set; get; } = Array.Empty<object>();

        public override uint Signature { set; get; } = 0x8003d8ce;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_contactEvent.Read(des, br);
            m_bones = des.ReadClassPointer<hkbBoneIndexArray>(br);
            m_throwEvent = br.ReadBoolean();
            br.Position += 7;
            des.ReadEmptyArray(br);
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            m_contactEvent.Write(s, bw);
            s.WriteClassPointer(bw, m_bones);
            bw.WriteBoolean(m_throwEvent);
            bw.Position += 7;
            s.WriteVoidArray(bw);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_contactEvent = xd.ReadClass<hkbEventProperty>(xe, nameof(m_contactEvent));
            m_bones = xd.ReadClassPointer<hkbBoneIndexArray>(xe, nameof(m_bones));
            m_throwEvent = xd.ReadBoolean(xe, nameof(m_throwEvent));
            xd.ReadEmptyArray(xe, nameof(m_ragdollRigidBodies));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_contactEvent), m_contactEvent);
            xs.WriteClassPointer(xe, nameof(m_bones), m_bones);
            xs.WriteBoolean(xe, nameof(m_throwEvent), m_throwEvent);
            xs.WriteEmptyArray(xe, nameof(m_ragdollRigidBodies));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSRagdollContactListenerModifier);
        }

        public bool Equals(BSRagdollContactListenerModifier? other)
        {
            return other is not null &&
                   base.Equals(other) &&
                   ((m_contactEvent is null && other.m_contactEvent is null) || (m_contactEvent is not null && other.m_contactEvent is not null && m_contactEvent.Equals((IHavokObject)other.m_contactEvent))) &&
                   ((m_bones is null && other.m_bones is null) || (m_bones is not null && other.m_bones is not null && m_bones.Equals((IHavokObject)other.m_bones))) &&
                   Signature == other.Signature; ;
        }

        public override int GetHashCode()
        {
            var hashcode = new HashCode();
            hashcode.Add(base.GetHashCode());
            hashcode.Add(m_contactEvent);
            hashcode.Add(m_bones);
            hashcode.Add(Signature);
            return hashcode.ToHashCode();
        }
    }
}

