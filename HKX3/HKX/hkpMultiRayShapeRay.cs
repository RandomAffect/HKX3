using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMultiRayShapeRay Signature: 0xffdc0b65 size: 32 flags: FLAGS_NONE

    // m_start m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_end m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkpMultiRayShapeRay : IHavokObject, IEquatable<hkpMultiRayShapeRay?>
    {
        [field: HavokValueMember]
        public Vector4 m_start { set; get; }
        [field: HavokValueMember]
        public Vector4 m_end { set; get; }

        public virtual uint Signature { get; internal set; } = 0xffdc0b65;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_start = br.ReadVector4();
            m_end = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_start);
            bw.WriteVector4(m_end);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_start = xd.ReadVector4(xe, nameof(m_start));
            m_end = xd.ReadVector4(xe, nameof(m_end));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_start), m_start);
            xs.WriteVector4(xe, nameof(m_end), m_end);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMultiRayShapeRay);
        }

        public bool Equals(hkpMultiRayShapeRay? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

