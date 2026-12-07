using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkDescriptionAttribute Signature: 0xe9f9578a size: 8 flags: FLAGS_NONE

    // m_string m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkDescriptionAttribute : IHavokObject, IEquatable<hkDescriptionAttribute?>
    {
        [field: HavokValueMember]
        public string? m_string { set; get; } = "";

        public virtual uint Signature { get; internal set; } = 0xe9f9578a;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_string = des.ReadCString(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteCString(bw, m_string);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_string = xd.ReadString(xe, nameof(m_string));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_string), m_string);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkDescriptionAttribute);
        }

        public bool Equals(hkDescriptionAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

