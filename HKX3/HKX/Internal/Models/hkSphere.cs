using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkSphere Signature: 0x143dff99 size: 16 flags: FLAGS_NONE

    // m_pos m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkSphere : IHavokObject, IEquatable<hkSphere?>
    {
        [field: HavokValueMember]
        public Vector4 m_pos { set; get; }

        public virtual uint Signature { get; internal set; } = 0x143dff99;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_pos = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_pos);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_pos = xd.ReadVector4(xe, nameof(m_pos));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_pos), m_pos);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkSphere);
        }

        public bool Equals(hkSphere? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

