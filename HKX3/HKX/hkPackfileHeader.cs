using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkPackfileHeader Signature: 0x79f9ffda size: 64 flags: FLAGS_NONE

    // m_magic m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 2 offset: 0 flags: FLAGS_NONE enum: 
    // m_userTag m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_fileVersion m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_layoutRules m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 4 offset: 16 flags: FLAGS_NONE enum: 
    // m_numSections m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 20 flags: FLAGS_NONE enum: 
    // m_contentsSectionIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 24 flags: FLAGS_NONE enum: 
    // m_contentsSectionOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    // m_contentsClassNameSectionIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_contentsClassNameSectionOffset m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    // m_contentsVersion m_class:  Type.TYPE_CHAR Type.TYPE_VOID arrSize: 16 offset: 40 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 56 flags: FLAGS_NONE enum: 
    // m_pad m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 1 offset: 60 flags: FLAGS_NONE enum: 
    public partial class hkPackfileHeader : IHavokObject, IEquatable<hkPackfileHeader?>
    {
        [field: HavokValueMember]
        public FixedArray<int> m_magic { get; } = new(2);
        [field: HavokValueMember]
        public int m_userTag { set; get; }
        [field: HavokValueMember]
        public int m_fileVersion { set; get; }
        [field: HavokValueMember]
        public FixedArray<byte> m_layoutRules { get; } = new(4);
        [field: HavokValueMember]
        public int m_numSections { set; get; }
        [field: HavokValueMember]
        public int m_contentsSectionIndex { set; get; }
        [field: HavokValueMember]
        public int m_contentsSectionOffset { set; get; }
        [field: HavokValueMember]
        public int m_contentsClassNameSectionIndex { set; get; }
        [field: HavokValueMember]
        public int m_contentsClassNameSectionOffset { set; get; }
        [field: HavokValueMember]
        public string? m_contentsVersion { set; get; } = "";
        [field: HavokValueMember]
        public int m_flags { set; get; }
        [field: HavokValueMember]
        public FixedArray<int> m_pad { get; } = new(1);

        public virtual uint Signature { get; internal set; } = 0x79f9ffda;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInt32CStyleArray(br, m_magic.Storage);
            m_userTag = br.ReadInt32();
            m_fileVersion = br.ReadInt32();
            des.ReadByteCStyleArray(br, m_layoutRules.Storage);
            m_numSections = br.ReadInt32();
            m_contentsSectionIndex = br.ReadInt32();
            m_contentsSectionOffset = br.ReadInt32();
            m_contentsClassNameSectionIndex = br.ReadInt32();
            m_contentsClassNameSectionOffset = br.ReadInt32();
            m_contentsVersion = br.ReadASCII(16).TrimEnd('\0');
            m_flags = br.ReadInt32();
            des.ReadInt32CStyleArray(br, m_pad.Storage);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInt32CStyleArray(bw, m_magic.Storage);
            bw.WriteInt32(m_userTag);
            bw.WriteInt32(m_fileVersion);
            s.WriteByteCStyleArray(bw, m_layoutRules.Storage);
            bw.WriteInt32(m_numSections);
            bw.WriteInt32(m_contentsSectionIndex);
            bw.WriteInt32(m_contentsSectionOffset);
            bw.WriteInt32(m_contentsClassNameSectionIndex);
            bw.WriteInt32(m_contentsClassNameSectionOffset);
            bw.WriteFixedASCII(m_contentsVersion, 16);
            bw.WriteInt32(m_flags);
            s.WriteInt32CStyleArray(bw, m_pad.Storage);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadInt32CStyleArray(xe, nameof(m_magic), m_magic.Storage);
            m_userTag = xd.ReadInt32(xe, nameof(m_userTag));
            m_fileVersion = xd.ReadInt32(xe, nameof(m_fileVersion));
            xd.ReadByteCStyleArray(xe, nameof(m_layoutRules), m_layoutRules.Storage);
            m_numSections = xd.ReadInt32(xe, nameof(m_numSections));
            m_contentsSectionIndex = xd.ReadInt32(xe, nameof(m_contentsSectionIndex));
            m_contentsSectionOffset = xd.ReadInt32(xe, nameof(m_contentsSectionOffset));
            m_contentsClassNameSectionIndex = xd.ReadInt32(xe, nameof(m_contentsClassNameSectionIndex));
            m_contentsClassNameSectionOffset = xd.ReadInt32(xe, nameof(m_contentsClassNameSectionOffset));
            m_contentsVersion = xd.ReadString(xe, nameof(m_contentsVersion));
            m_flags = xd.ReadInt32(xe, nameof(m_flags));
            xd.ReadInt32CStyleArray(xe, nameof(m_pad), m_pad.Storage);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_magic), m_magic.Storage, fixedLength: 2);
            xs.WriteNumber(xe, nameof(m_userTag), m_userTag);
            xs.WriteNumber(xe, nameof(m_fileVersion), m_fileVersion);
            xs.WriteNumberArray(xe, nameof(m_layoutRules), m_layoutRules.Storage, fixedLength: 4);
            xs.WriteNumber(xe, nameof(m_numSections), m_numSections);
            xs.WriteNumber(xe, nameof(m_contentsSectionIndex), m_contentsSectionIndex);
            xs.WriteNumber(xe, nameof(m_contentsSectionOffset), m_contentsSectionOffset);
            xs.WriteNumber(xe, nameof(m_contentsClassNameSectionIndex), m_contentsClassNameSectionIndex);
            xs.WriteNumber(xe, nameof(m_contentsClassNameSectionOffset), m_contentsClassNameSectionOffset);
            xs.WriteString(xe, nameof(m_contentsVersion), m_contentsVersion);
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
            xs.WriteNumberArray(xe, nameof(m_pad), m_pad.Storage, fixedLength: 1);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkPackfileHeader);
        }

        public bool Equals(hkPackfileHeader? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

