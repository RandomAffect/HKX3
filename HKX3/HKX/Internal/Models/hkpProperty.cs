using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpProperty Signature: 0x9ce308e9 size: 16 flags: FLAGS_NONE

    // m_key m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_alignmentPadding m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_value m_class: hkpPropertyValue Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    internal partial class hkpProperty : IHavokObject, IEquatable<hkpProperty?>
    {
        [field: HavokValueMember]
        public uint m_key { set; get; }
        [field: HavokValueMember]
        private uint m_alignmentPadding { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpPropertyValue m_value { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0x9ce308e9;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_key = br.ReadUInt32();
            m_alignmentPadding = br.ReadUInt32();
            des.ReadInlineObject(br, m_value, nameof(m_value));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_key);
            bw.WriteUInt32(m_alignmentPadding);
            s.WriteInlineObject(bw, m_value, nameof(m_value));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_key = xd.ReadUInt32(xe, nameof(m_key));
            m_alignmentPadding = xd.ReadUInt32(xe, nameof(m_alignmentPadding));
            m_value = xd.ReadClass<hkpPropertyValue>(xe, nameof(m_value));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_key), m_key);
            xs.WriteNumber(xe, nameof(m_alignmentPadding), m_alignmentPadding);
            xs.WriteClass<hkpPropertyValue>(xe, nameof(m_value), m_value);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpProperty);
        }

        public bool Equals(hkpProperty? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

