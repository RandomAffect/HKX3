using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkCustomAttributesAttribute Signature: 0x1388d601 size: 24 flags: FLAGS_NONE

    // m_name m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_value m_class:  Type.TYPE_VARIANT Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkCustomAttributesAttribute : IHavokObject, IEquatable<hkCustomAttributesAttribute?>
    {
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        private object? m_value { set; get; }

        public virtual uint Signature { get; internal set; } = 0x1388d601;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_name = des.ReadCString(br);
            throw new NotImplementedException("TYPE_VARIANT");
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteCString(bw, m_name);
            throw new NotImplementedException("TYPE_VARIANT");
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_name = xd.ReadString(xe, nameof(m_name));
            throw new NotImplementedException("TYPE_VARIANT");
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_name), m_name);
            throw new NotImplementedException("TYPE_VARIANT");
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkCustomAttributesAttribute);
        }

        public bool Equals(hkCustomAttributesAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

