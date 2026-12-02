using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkxTextureFile Signature: 0x1e289259 size: 40 flags: FLAGS_NONE

    // m_filename m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_name m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_originalFilename m_class:  Type.TYPE_STRINGPTR Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkxTextureFile : hkReferencedObject, IEquatable<hkxTextureFile?>
    {
        [field: HavokValueMember]
        public string? m_filename { set; get; } = "";
        [field: HavokValueMember]
        public string? m_name { set; get; } = "";
        [field: HavokValueMember]
        public string? m_originalFilename { set; get; } = "";

        public override uint Signature { get; internal set; } = 0x1e289259;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_filename = des.ReadStringPointer(br);
            m_name = des.ReadStringPointer(br);
            m_originalFilename = des.ReadStringPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteStringPointer(bw, m_filename);
            s.WriteStringPointer(bw, m_name);
            s.WriteStringPointer(bw, m_originalFilename);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_filename = xd.ReadString(xe, nameof(m_filename));
            m_name = xd.ReadString(xe, nameof(m_name));
            m_originalFilename = xd.ReadString(xe, nameof(m_originalFilename));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteString(xe, nameof(m_filename), m_filename);
            xs.WriteString(xe, nameof(m_name), m_name);
            xs.WriteString(xe, nameof(m_originalFilename), m_originalFilename);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxTextureFile);
        }

        public bool Equals(hkxTextureFile? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

