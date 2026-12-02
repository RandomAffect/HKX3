using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollidableBoundingVolumeData Signature: 0xb5f0e6b1 size: 56 flags: FLAGS_NONE

    // m_min m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 0 flags: FLAGS_NONE enum: 
    // m_expansionMin m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 3 offset: 12 flags: FLAGS_NONE enum: 
    // m_expansionShift m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 15 flags: FLAGS_NONE enum: 
    // m_max m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 16 flags: FLAGS_NONE enum: 
    // m_expansionMax m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 3 offset: 28 flags: FLAGS_NONE enum: 
    // m_padding m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 31 flags: FLAGS_NONE enum: 
    // m_numChildShapeAabbs m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 32 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_capacityChildShapeAabbs m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 34 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_childShapeAabbs m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 40 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_childShapeKeys m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 48 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkpCollidableBoundingVolumeData : IHavokObject, IEquatable<hkpCollidableBoundingVolumeData?>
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
        private byte m_padding { set; get; }
        [field: HavokValueMember]
        private ushort m_numChildShapeAabbs { set; get; }
        [field: HavokValueMember]
        private ushort m_capacityChildShapeAabbs { set; get; }
        private object? m_childShapeAabbs { set; get; }
        private object? m_childShapeKeys { set; get; }

        public virtual uint Signature { get; internal set; } = 0xb5f0e6b1;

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
            m_padding = br.ReadByte();
            m_numChildShapeAabbs = br.ReadUInt16();
            m_capacityChildShapeAabbs = br.ReadUInt16();
            br.Position += 4;
            des.ReadEmptyPointer(br);
            des.ReadEmptyPointer(br);
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteUInt32CStyleArray(bw, m_min.Storage);
            s.WriteByteCStyleArray(bw, m_expansionMin.Storage);
            bw.WriteByte(m_expansionShift);
            s.WriteUInt32CStyleArray(bw, m_max.Storage);
            s.WriteByteCStyleArray(bw, m_expansionMax.Storage);
            bw.WriteByte(m_padding);
            bw.WriteUInt16(m_numChildShapeAabbs);
            bw.WriteUInt16(m_capacityChildShapeAabbs);
            bw.Position += 4;
            s.WriteVoidPointer(bw);
            s.WriteVoidPointer(bw);
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadUInt32CStyleArray(xe, nameof(m_min), m_min.Storage);
            xd.ReadByteCStyleArray(xe, nameof(m_expansionMin), m_expansionMin.Storage);
            m_expansionShift = xd.ReadByte(xe, nameof(m_expansionShift));
            xd.ReadUInt32CStyleArray(xe, nameof(m_max), m_max.Storage);
            xd.ReadByteCStyleArray(xe, nameof(m_expansionMax), m_expansionMax.Storage);
            m_padding = xd.ReadByte(xe, nameof(m_padding));
            m_numChildShapeAabbs = xd.ReadUInt16(xe, nameof(m_numChildShapeAabbs));
            m_capacityChildShapeAabbs = xd.ReadUInt16(xe, nameof(m_capacityChildShapeAabbs));
            xd.ReadEmptyPointer(xe, nameof(m_childShapeAabbs));
            xd.ReadEmptyPointer(xe, nameof(m_childShapeKeys));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_min), m_min.Storage, fixedLength: 3);
            xs.WriteNumberArray(xe, nameof(m_expansionMin), m_expansionMin.Storage, fixedLength: 3);
            xs.WriteNumber(xe, nameof(m_expansionShift), m_expansionShift);
            xs.WriteNumberArray(xe, nameof(m_max), m_max.Storage, fixedLength: 3);
            xs.WriteNumberArray(xe, nameof(m_expansionMax), m_expansionMax.Storage, fixedLength: 3);
            xs.WriteNumber(xe, nameof(m_padding), m_padding);
            xs.WriteNumber(xe, nameof(m_numChildShapeAabbs), m_numChildShapeAabbs);
            xs.WriteNumber(xe, nameof(m_capacityChildShapeAabbs), m_capacityChildShapeAabbs);
            xs.WriteEmptyPointer(xe, nameof(m_childShapeAabbs));
            xs.WriteEmptyPointer(xe, nameof(m_childShapeKeys));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollidableBoundingVolumeData);
        }

        public bool Equals(hkpCollidableBoundingVolumeData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

