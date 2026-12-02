using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxMesh Signature: 0xf2edcc5f size: 48 flags: FLAGS_NONE

    // m_sections m_class: hkxMeshSection Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_userChannelInfos m_class: hkxMeshUserChannelInfo Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkxMesh : hkReferencedObject, IEquatable<hkxMesh?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkxMeshSection?> m_sections { set; get; } = Array.Empty<hkxMeshSection?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkxMeshUserChannelInfo?> m_userChannelInfos { set; get; } = Array.Empty<hkxMeshUserChannelInfo?>();

        public override uint Signature { get; internal set; } = 0xf2edcc5f;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_sections = des.ReadClassPointerArray<hkxMeshSection>(br);
            m_userChannelInfos = des.ReadClassPointerArray<hkxMeshUserChannelInfo>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_sections);
            s.WriteClassPointerArray(bw, m_userChannelInfos);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_sections = xd.ReadClassPointerArray<hkxMeshSection>(xe, nameof(m_sections));
            m_userChannelInfos = xd.ReadClassPointerArray<hkxMeshUserChannelInfo>(xe, nameof(m_userChannelInfos));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_sections), m_sections);
            xs.WriteClassPointerArray(xe, nameof(m_userChannelInfos), m_userChannelInfos);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxMesh);
        }

        public bool Equals(hkxMesh? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

