using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPropertyValue Signature: 0xc75925aa size: 8 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_UINT64 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    internal partial class hkpPropertyValue : IHavokObject, IEquatable<hkpPropertyValue?>
    {
        [field: HavokValueMember]
        public ulong m_data { set; get; }

        public virtual uint Signature { get; internal set; } = 0xc75925aa;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_data = br.ReadUInt64();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt64(m_data);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_data = xd.ReadUInt64(xe, nameof(m_data));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_data), m_data);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPropertyValue);
        }

        public bool Equals(hkpPropertyValue? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

