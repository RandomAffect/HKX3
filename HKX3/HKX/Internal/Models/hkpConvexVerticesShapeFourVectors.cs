using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexVerticesShapeFourVectors Signature: 0x3d80c5bf size: 48 flags: FLAGS_NONE

    // m_x m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_y m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_z m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    internal partial class hkpConvexVerticesShapeFourVectors : IHavokObject, IEquatable<hkpConvexVerticesShapeFourVectors?>
    {
        [field: HavokValueMember]
        public Vector4 m_x { set; get; }
        [field: HavokValueMember]
        public Vector4 m_y { set; get; }
        [field: HavokValueMember]
        public Vector4 m_z { set; get; }

        public virtual uint Signature { get; internal set; } = 0x3d80c5bf;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_x = br.ReadVector4();
            m_y = br.ReadVector4();
            m_z = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_x);
            bw.WriteVector4(m_y);
            bw.WriteVector4(m_z);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_x = xd.ReadVector4(xe, nameof(m_x));
            m_y = xd.ReadVector4(xe, nameof(m_y));
            m_z = xd.ReadVector4(xe, nameof(m_z));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_x), m_x);
            xs.WriteVector4(xe, nameof(m_y), m_y);
            xs.WriteVector4(xe, nameof(m_z), m_z);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConvexVerticesShapeFourVectors);
        }

        public bool Equals(hkpConvexVerticesShapeFourVectors? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

