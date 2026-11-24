using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkMemoryResourceHandleExternalLink Signature: 0x3144d17c size: 16 flags: FLAGS_NONE

    // m_memberName m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_externalId m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    public partial class hkMemoryResourceHandleExternalLink : IHavokObject, IEquatable<hkMemoryResourceHandleExternalLink?>
    {
        [field: HavokValueMember]
        public string? m_memberName { set; get; } = "";
        [field: HavokValueMember]
        public string? m_externalId { set; get; } = "";

        public virtual uint Signature { set; get; } = 0x3144d17c;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_memberName = des.ReadStringPointer(br);
            m_externalId = des.ReadStringPointer(br);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteStringPointer(bw, m_memberName);
            s.WriteStringPointer(bw, m_externalId);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_memberName = xd.ReadString(xe, nameof(m_memberName));
            m_externalId = xd.ReadString(xe, nameof(m_externalId));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_memberName), m_memberName);
            xs.WriteString(xe, nameof(m_externalId), m_externalId);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkMemoryResourceHandleExternalLink);
        }

        public bool Equals(hkMemoryResourceHandleExternalLink? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

