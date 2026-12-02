using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkxMeshSection Signature: 0xe2286cf8 size: 64 flags: FLAGS_NONE

    // m_vertexBuffer m_class: hkxVertexBuffer Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_indexBuffers m_class: hkxIndexBuffer Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_material m_class: hkxMaterial Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_userChannels m_class: hkReferencedObject Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkxMeshSection : hkReferencedObject, IEquatable<hkxMeshSection?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkxVertexBuffer? m_vertexBuffer { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkxIndexBuffer?> m_indexBuffers { set; get; } = Array.Empty<hkxIndexBuffer?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkxMaterial? m_material { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkReferencedObject?> m_userChannels { set; get; } = Array.Empty<hkReferencedObject?>();

        public override uint Signature { get; internal set; } = 0xe2286cf8;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_vertexBuffer = des.ReadClassPointer<hkxVertexBuffer>(br);
            m_indexBuffers = des.ReadClassPointerArray<hkxIndexBuffer>(br);
            m_material = des.ReadClassPointer<hkxMaterial>(br);
            m_userChannels = des.ReadClassPointerArray<hkReferencedObject>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_vertexBuffer);
            s.WriteClassPointerArray(bw, m_indexBuffers);
            s.WriteClassPointer(bw, m_material);
            s.WriteClassPointerArray(bw, m_userChannels);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_vertexBuffer = xd.ReadClassPointer<hkxVertexBuffer>(xe, nameof(m_vertexBuffer));
            m_indexBuffers = xd.ReadClassPointerArray<hkxIndexBuffer>(xe, nameof(m_indexBuffers));
            m_material = xd.ReadClassPointer<hkxMaterial>(xe, nameof(m_material));
            m_userChannels = xd.ReadClassPointerArray<hkReferencedObject>(xe, nameof(m_userChannels));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_vertexBuffer), m_vertexBuffer);
            xs.WriteClassPointerArray(xe, nameof(m_indexBuffers), m_indexBuffers);
            xs.WriteClassPointer(xe, nameof(m_material), m_material);
            xs.WriteClassPointerArray(xe, nameof(m_userChannels), m_userChannels);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxMeshSection);
        }

        public bool Equals(hkxMeshSection? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

