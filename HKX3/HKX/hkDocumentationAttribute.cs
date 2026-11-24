using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkDocumentationAttribute Signature: 0x630edd9e size: 8 flags: FLAGS_NONE

    // m_docsSectionTag m_class:  Type.TYPE_CSTRING Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    public partial class hkDocumentationAttribute : IHavokObject, IEquatable<hkDocumentationAttribute?>
    {
        [field: HavokValueMember]
        public string? m_docsSectionTag { set; get; } = "";

        public virtual uint Signature { set; get; } = 0x630edd9e;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_docsSectionTag = des.ReadCString(br);
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteCString(bw, m_docsSectionTag);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_docsSectionTag = xd.ReadString(xe, nameof(m_docsSectionTag));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteString(xe, nameof(m_docsSectionTag), m_docsSectionTag);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkDocumentationAttribute);
        }

        public bool Equals(hkDocumentationAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

