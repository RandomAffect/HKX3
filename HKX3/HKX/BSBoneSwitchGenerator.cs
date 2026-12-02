using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // BSBoneSwitchGenerator Signature: 0xf33d3eea size: 112 flags: FLAGS_NONE

    // m_pDefaultGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_ChildrenA m_class: BSBoneSwitchGeneratorBoneData Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    public partial class BSBoneSwitchGenerator : hkbGenerator, IEquatable<BSBoneSwitchGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pDefaultGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<BSBoneSwitchGeneratorBoneData?> m_ChildrenA { set; get; } = Array.Empty<BSBoneSwitchGeneratorBoneData?>();

        public override uint Signature { get; internal set; } = 0xf33d3eea;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_pDefaultGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_ChildrenA = des.ReadClassPointerArray<BSBoneSwitchGeneratorBoneData>(br);
            br.Position += 8;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pDefaultGenerator);
            s.WriteClassPointerArray(bw, m_ChildrenA);
            bw.Position += 8;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pDefaultGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pDefaultGenerator));
            m_ChildrenA = xd.ReadClassPointerArray<BSBoneSwitchGeneratorBoneData>(xe, nameof(m_ChildrenA));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pDefaultGenerator), m_pDefaultGenerator);
            xs.WriteClassPointerArray(xe, nameof(m_ChildrenA), m_ChildrenA);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSBoneSwitchGenerator);
        }

        public bool Equals(BSBoneSwitchGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

