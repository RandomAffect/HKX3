using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkGeometry Signature: 0x98dd8bdc size: 32 flags: FLAGS_NONE

    // m_vertices m_class:  Type.TYPE_ARRAY Type.TYPE_VECTOR4 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_triangles m_class: hkGeometryTriangle Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkGeometry : IHavokObject, IEquatable<hkGeometry?>
    {
        [field: HavokValueMember]
        public IList<Vector4> m_vertices { set; get; } = Array.Empty<Vector4>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkGeometryTriangle> m_triangles { set; get; } = Array.Empty<hkGeometryTriangle>();

        public virtual uint Signature { get; internal set; } = 0x98dd8bdc;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_vertices = des.ReadVector4Array(br);
            m_triangles = des.ReadClassArray<hkGeometryTriangle>(br, nameof(m_triangles));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVector4Array(bw, m_vertices);
            s.WriteClassArray(bw, m_triangles, nameof(m_triangles));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_vertices = xd.ReadVector4Array(xe, nameof(m_vertices));
            m_triangles = xd.ReadClassArray<hkGeometryTriangle>(xe, nameof(m_triangles));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4Array(xe, nameof(m_vertices), m_vertices);
            xs.WriteClassArray(xe, nameof(m_triangles), m_triangles);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkGeometry);
        }

        public bool Equals(hkGeometry? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

