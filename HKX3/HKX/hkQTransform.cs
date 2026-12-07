using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkQTransform Signature: 0x471a21ee size: 32 flags: FLAGS_NONE

    // m_rotation m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_translation m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkQTransform : IHavokObject, IEquatable<hkQTransform?>
    {
        [field: HavokValueMember]
        public Quaternion m_rotation { set; get; }
        [field: HavokValueMember]
        public Vector4 m_translation { set; get; }

        public virtual uint Signature { get; internal set; } = 0x471a21ee;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_rotation = des.ReadQuaternion(br);
            m_translation = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteQuaternion(bw, m_rotation);
            bw.WriteVector4(m_translation);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_rotation = xd.ReadQuaternion(xe, nameof(m_rotation));
            m_translation = xd.ReadVector4(xe, nameof(m_translation));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteQuaternion(xe, nameof(m_rotation), m_rotation);
            xs.WriteVector4(xe, nameof(m_translation), m_translation);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkQTransform);
        }

        public bool Equals(hkQTransform? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

