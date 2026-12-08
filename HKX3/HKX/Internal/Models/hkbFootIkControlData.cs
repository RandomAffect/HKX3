using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbFootIkControlData Signature: 0xa111b704 size: 48 flags: FLAGS_NONE

    // m_gains m_class: hkbFootIkGains Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    internal partial class hkbFootIkControlData : IHavokObject, IEquatable<hkbFootIkControlData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbFootIkGains m_gains { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xa111b704;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_gains, nameof(m_gains));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_gains, nameof(m_gains));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_gains = xd.ReadClass<hkbFootIkGains>(xe, nameof(m_gains));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkbFootIkGains>(xe, nameof(m_gains), m_gains);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkControlData);
        }

        public bool Equals(hkbFootIkControlData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

