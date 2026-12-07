using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkTraceStreamTitle Signature: 0x6a4ca82c size: 32 flags: FLAGS_NOT_SERIALIZABLE

    // m_value m_class:  Type.TYPE_CHAR Type.TYPE_VOID arrSize: 32 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkTraceStreamTitle : IHavokObject, IEquatable<hkTraceStreamTitle?>
    {
        [field: HavokValueMember]
        public string? m_value { set; get; } = "";

        public virtual uint Signature { get; internal set; } = 0x6a4ca82c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_value = br.ReadASCII(32).TrimEnd('\0');
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteFixedASCII(m_value, 32);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_value = xd.ReadString(xe, nameof(m_value));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_value), m_value);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkTraceStreamTitle);
        }

        public bool Equals(hkTraceStreamTitle? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

