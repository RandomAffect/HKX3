using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbPoweredRagdollControlsModifier Signature: 0x7cb54065 size: 144 flags: FLAGS_NONE

    // m_controlData m_class: hkbPoweredRagdollControlData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_bones m_class: hkbBoneIndexArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_worldFromModelModeData m_class: hkbWorldFromModelModeData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    // m_boneWeights m_class: hkbBoneWeightArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    public partial class hkbPoweredRagdollControlsModifier : hkbModifier, IEquatable<hkbPoweredRagdollControlsModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbPoweredRagdollControlData m_controlData { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbBoneIndexArray? m_bones { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbWorldFromModelModeData m_worldFromModelModeData { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbBoneWeightArray? m_boneWeights { set; get; }

        public override uint Signature { get; internal set; } = 0x7cb54065;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_controlData.Read(des, br);
            m_bones = des.ReadClassPointer<hkbBoneIndexArray>(br);
            m_worldFromModelModeData.Read(des, br);
            m_boneWeights = des.ReadClassPointer<hkbBoneWeightArray>(br);
            br.Position += 8;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_controlData.Write(s, bw);
            s.WriteClassPointer(bw, m_bones);
            m_worldFromModelModeData.Write(s, bw);
            s.WriteClassPointer(bw, m_boneWeights);
            bw.Position += 8;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_controlData = xd.ReadClass<hkbPoweredRagdollControlData>(xe, nameof(m_controlData));
            m_bones = xd.ReadClassPointer<hkbBoneIndexArray>(xe, nameof(m_bones));
            m_worldFromModelModeData = xd.ReadClass<hkbWorldFromModelModeData>(xe, nameof(m_worldFromModelModeData));
            m_boneWeights = xd.ReadClassPointer<hkbBoneWeightArray>(xe, nameof(m_boneWeights));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkbPoweredRagdollControlData>(xe, nameof(m_controlData), m_controlData);
            xs.WriteClassPointer(xe, nameof(m_bones), m_bones);
            xs.WriteClass<hkbWorldFromModelModeData>(xe, nameof(m_worldFromModelModeData), m_worldFromModelModeData);
            xs.WriteClassPointer(xe, nameof(m_boneWeights), m_boneWeights);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbPoweredRagdollControlsModifier);
        }

        public bool Equals(hkbPoweredRagdollControlsModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

