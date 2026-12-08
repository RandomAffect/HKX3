using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpEntityExtendedListeners Signature: 0xf557023c size: 32 flags: FLAGS_NONE

    // m_activationListeners m_class: hkpEntitySmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_entityListeners m_class: hkpEntitySmallArraySerializeOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 16 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkpEntityExtendedListeners : IHavokObject, IEquatable<hkpEntityExtendedListeners?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpEntitySmallArraySerializeOverrideType m_activationListeners { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpEntitySmallArraySerializeOverrideType m_entityListeners { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xf557023c;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_activationListeners, nameof(m_activationListeners));
            des.ReadInlineObject(br, m_entityListeners, nameof(m_entityListeners));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_activationListeners, nameof(m_activationListeners));
            s.WriteInlineObject(bw, m_entityListeners, nameof(m_entityListeners));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_activationListeners = xd.ReadClass<hkpEntitySmallArraySerializeOverrideType>(xe, nameof(m_activationListeners));
            m_entityListeners = xd.ReadClass<hkpEntitySmallArraySerializeOverrideType>(xe, nameof(m_entityListeners));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass(xe, nameof(m_activationListeners), m_activationListeners);
            xs.WriteClass(xe, nameof(m_entityListeners), m_entityListeners);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpEntityExtendedListeners);
        }

        public bool Equals(hkpEntityExtendedListeners? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

