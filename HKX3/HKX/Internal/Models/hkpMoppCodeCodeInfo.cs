using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMoppCodeCodeInfo Signature: 0xd8fdbb08 size: 16 flags: FLAGS_NONE

    // m_offset m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkpMoppCodeCodeInfo : IHavokObject, IEquatable<hkpMoppCodeCodeInfo?>
    {
        [field: HavokValueMember]
        public Vector4 m_offset { set; get; }

        public virtual uint Signature { get; internal set; } = 0xd8fdbb08;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_offset = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_offset);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_offset = xd.ReadVector4(xe, nameof(m_offset));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_offset), m_offset);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMoppCodeCodeInfo);
        }

        public bool Equals(hkpMoppCodeCodeInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

