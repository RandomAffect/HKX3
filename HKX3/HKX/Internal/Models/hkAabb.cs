using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkAabb Signature: 0x4a948b16 size: 32 flags: FLAGS_NONE

    // m_min m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_max m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkAabb : IHavokObject, IEquatable<hkAabb?>
    {
        [field: HavokValueMember]
        public Vector4 m_min { set; get; }
        [field: HavokValueMember]
        public Vector4 m_max { set; get; }

        public virtual uint Signature { get; internal set; } = 0x4a948b16;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_min = br.ReadVector4();
            m_max = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_min);
            bw.WriteVector4(m_max);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_min = xd.ReadVector4(xe, nameof(m_min));
            m_max = xd.ReadVector4(xe, nameof(m_max));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_min), m_min);
            xs.WriteVector4(xe, nameof(m_max), m_max);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkAabb);
        }

        public bool Equals(hkAabb? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

