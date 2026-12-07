using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkDataObjectTypeAttribute Signature: 0x1e3857bb size: 8 flags: FLAGS_NONE

    // m_typeName m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkDataObjectTypeAttribute : IHavokObject, IEquatable<hkDataObjectTypeAttribute?>
    {
        [field: HavokValueMember]
        public string? m_typeName { set; get; } = "";

        public virtual uint Signature { get; internal set; } = 0x1e3857bb;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_typeName = des.ReadCString(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteCString(bw, m_typeName);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_typeName = xd.ReadString(xe, nameof(m_typeName));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_typeName), m_typeName);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkDataObjectTypeAttribute);
        }

        public bool Equals(hkDataObjectTypeAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

