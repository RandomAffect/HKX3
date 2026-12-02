using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkAabbUint32 Signature: 0x11e7c11 size: 32 flags: FLAGS_NONE

    // m_min m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 0 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_expansionMin m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 3 offset: 12 flags: FLAGS_NONE enum: 
    // m_expansionShift m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 15 flags: FLAGS_NONE enum: 
    // m_max m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 16 flags: FLAGS_NONE enum: 
    // m_expansionMax m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 3 offset: 28 flags: FLAGS_NONE enum: 
    // m_shapeKeyByte m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 31 flags: FLAGS_NONE enum: 
    public partial class hkAabbUint32 : IHavokObject, IEquatable<hkAabbUint32?>
    {
        [field: HavokValueMember]
        public FixedArray<uint> m_min { get; } = new(3);
        [field: HavokValueMember]
        public FixedArray<byte> m_expansionMin { get; } = new(3);
        [field: HavokValueMember]
        public byte m_expansionShift { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_max { get; } = new(3);
        [field: HavokValueMember]
        public FixedArray<byte> m_expansionMax { get; } = new(3);
        [field: HavokValueMember]
        public byte m_shapeKeyByte { set; get; }

        public virtual uint Signature { get; internal set; } = 0x11e7c11;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadUInt32CStyleArray(br, m_min.Storage);
            des.ReadByteCStyleArray(br, m_expansionMin.Storage);
            m_expansionShift = br.ReadByte();
            des.ReadUInt32CStyleArray(br, m_max.Storage);
            des.ReadByteCStyleArray(br, m_expansionMax.Storage);
            m_shapeKeyByte = br.ReadByte();
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteUInt32CStyleArray(bw, m_min.Storage);
            s.WriteByteCStyleArray(bw, m_expansionMin.Storage);
            bw.WriteByte(m_expansionShift);
            s.WriteUInt32CStyleArray(bw, m_max.Storage);
            s.WriteByteCStyleArray(bw, m_expansionMax.Storage);
            bw.WriteByte(m_shapeKeyByte);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadUInt32CStyleArray(xe, nameof(m_min), m_min.Storage);
            xd.ReadByteCStyleArray(xe, nameof(m_expansionMin), m_expansionMin.Storage);
            m_expansionShift = xd.ReadByte(xe, nameof(m_expansionShift));
            xd.ReadUInt32CStyleArray(xe, nameof(m_max), m_max.Storage);
            xd.ReadByteCStyleArray(xe, nameof(m_expansionMax), m_expansionMax.Storage);
            m_shapeKeyByte = xd.ReadByte(xe, nameof(m_shapeKeyByte));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_min), m_min.Storage, fixedLength: 3);
            xs.WriteNumberArray(xe, nameof(m_expansionMin), m_expansionMin.Storage, fixedLength: 3);
            xs.WriteNumber(xe, nameof(m_expansionShift), m_expansionShift);
            xs.WriteNumberArray(xe, nameof(m_max), m_max.Storage, fixedLength: 3);
            xs.WriteNumberArray(xe, nameof(m_expansionMax), m_expansionMax.Storage, fixedLength: 3);
            xs.WriteNumber(xe, nameof(m_shapeKeyByte), m_shapeKeyByte);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkAabbUint32);
        }

        public bool Equals(hkAabbUint32? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

