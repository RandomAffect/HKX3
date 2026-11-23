using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbAttributeModifierAssignment Signatire: 0x48b8ad52 size: 8 flags: FLAGS_NONE

    // m_attributeIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_attributeValue m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    public partial class hkbAttributeModifierAssignment : IHavokObject, IEquatable<hkbAttributeModifierAssignment?>
    {
        [field: HavokValueMember]
        public int m_attributeIndex { set; get; }
        [field: HavokValueMember]
        public float m_attributeValue { set; get; }

        public virtual uint Signature { set; get; } = 0x48b8ad52;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_attributeIndex = br.ReadInt32();
            m_attributeValue = br.ReadSingle();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteInt32(m_attributeIndex);
            bw.WriteSingle(m_attributeValue);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_attributeIndex = xd.ReadInt32(xe, nameof(m_attributeIndex));
            m_attributeValue = xd.ReadSingle(xe, nameof(m_attributeValue));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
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

