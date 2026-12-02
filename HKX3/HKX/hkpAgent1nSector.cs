using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpAgent1nSector Signature: 0x626e55a size: 512 flags: FLAGS_NONE

    // m_bytesAllocated m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_pad0 m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 4 flags: FLAGS_NONE enum: 
    // m_pad1 m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_pad2 m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    // m_data m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 496 offset: 16 flags: FLAGS_NONE enum: 
    public partial class hkpAgent1nSector : IHavokObject, IEquatable<hkpAgent1nSector?>
    {
        [field: HavokValueMember]
        public uint m_bytesAllocated { set; get; }
        [field: HavokValueMember]
        private uint m_pad0 { set; get; }
        [field: HavokValueMember]
        private uint m_pad1 { set; get; }
        [field: HavokValueMember]
        private uint m_pad2 { set; get; }
        [field: HavokValueMember]
        public FixedArray<byte> m_data { get; } = new(496);

        public virtual uint Signature { get; internal set; } = 0x626e55a;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_bytesAllocated = br.ReadUInt32();
            m_pad0 = br.ReadUInt32();
            m_pad1 = br.ReadUInt32();
            m_pad2 = br.ReadUInt32();
            des.ReadByteCStyleArray(br, m_data.Storage);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_bytesAllocated);
            bw.WriteUInt32(m_pad0);
            bw.WriteUInt32(m_pad1);
            bw.WriteUInt32(m_pad2);
            s.WriteByteCStyleArray(bw, m_data.Storage);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_bytesAllocated = xd.ReadUInt32(xe, nameof(m_bytesAllocated));
            m_pad0 = xd.ReadUInt32(xe, nameof(m_pad0));
            m_pad1 = xd.ReadUInt32(xe, nameof(m_pad1));
            m_pad2 = xd.ReadUInt32(xe, nameof(m_pad2));
            xd.ReadByteCStyleArray(xe, nameof(m_data), m_data.Storage);
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_bytesAllocated), m_bytesAllocated);
            xs.WriteNumber(xe, nameof(m_pad0), m_pad0);
            xs.WriteNumber(xe, nameof(m_pad1), m_pad1);
            xs.WriteNumber(xe, nameof(m_pad2), m_pad2);
            xs.WriteNumberArray(xe, nameof(m_data), m_data.Storage, fixedLength: 496);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpAgent1nSector);
        }

        public bool Equals(hkpAgent1nSector? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

