using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSBoneSwitchGeneratorBoneData Signature: 0xc1215be6 size: 64 flags: FLAGS_NONE

    // m_pGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_spBoneWeight m_class: hkbBoneWeightArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    public partial class BSBoneSwitchGeneratorBoneData : hkbBindable, IEquatable<BSBoneSwitchGeneratorBoneData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbBoneWeightArray? m_spBoneWeight { set; get; }

        public override uint Signature { get; internal set; } = 0xc1215be6;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_pGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_spBoneWeight = des.ReadClassPointer<hkbBoneWeightArray>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_pGenerator);
            s.WriteClassPointer(bw, m_spBoneWeight);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pGenerator));
            m_spBoneWeight = xd.ReadClassPointer<hkbBoneWeightArray>(xe, nameof(m_spBoneWeight));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pGenerator), m_pGenerator);
            xs.WriteClassPointer(xe, nameof(m_spBoneWeight), m_spBoneWeight);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSBoneSwitchGeneratorBoneData);
        }

        public bool Equals(BSBoneSwitchGeneratorBoneData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

