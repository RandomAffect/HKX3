using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkContactPoint Signature: 0x91d7dd8e size: 32 flags: FLAGS_NONE

    // m_position m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_separatingNormal m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    internal partial class hkContactPoint : IHavokObject, IEquatable<hkContactPoint?>
    {
        [field: HavokValueMember]
        public Vector4 m_position { set; get; }
        [field: HavokValueMember]
        public Vector4 m_separatingNormal { set; get; }

        public virtual uint Signature { get; internal set; } = 0x91d7dd8e;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_position = br.ReadVector4();
            m_separatingNormal = br.ReadVector4();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteVector4(m_position);
            bw.WriteVector4(m_separatingNormal);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_position = xd.ReadVector4(xe, nameof(m_position));
            m_separatingNormal = xd.ReadVector4(xe, nameof(m_separatingNormal));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteVector4(xe, nameof(m_position), m_position);
            xs.WriteVector4(xe, nameof(m_separatingNormal), m_separatingNormal);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkContactPoint);
        }

        public bool Equals(hkContactPoint? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

