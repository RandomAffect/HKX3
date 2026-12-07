using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbAttributeModifierAssignment Signature: 0x48b8ad52 size: 8 flags: FLAGS_NONE

    // m_attributeIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_attributeValue m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    internal partial class hkbAttributeModifierAssignment : IHavokObject, IEquatable<hkbAttributeModifierAssignment?>
    {
        [field: HavokValueMember]
        public int m_attributeIndex { set; get; }
        [field: HavokValueMember]
        public float m_attributeValue { set; get; }

        public virtual uint Signature { get; internal set; } = 0x48b8ad52;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_attributeIndex = br.ReadInt32();
            m_attributeValue = br.ReadSingle();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_attributeIndex);
            bw.WriteSingle(m_attributeValue);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_attributeIndex = xd.ReadInt32(xe, nameof(m_attributeIndex));
            m_attributeValue = xd.ReadSingle(xe, nameof(m_attributeValue));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_attributeIndex), m_attributeIndex);
            xs.WriteFloat(xe, nameof(m_attributeValue), m_attributeValue);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbAttributeModifierAssignment);
        }

        public bool Equals(hkbAttributeModifierAssignment? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

