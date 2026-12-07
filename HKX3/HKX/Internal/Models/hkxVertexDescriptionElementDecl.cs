using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkxVertexDescriptionElementDecl Signature: 0x483a429b size: 16 flags: FLAGS_NONE

    // m_byteOffset m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT16 arrSize: 0 offset: 4 flags: FLAGS_NONE enum: DataType
    // m_usage m_class:  Type.TYPE_ENUM Type.TYPE_UINT16 arrSize: 0 offset: 6 flags: FLAGS_NONE enum: DataUsage
    // m_byteStride m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_numElements m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 12 flags: FLAGS_NONE enum: 
    internal partial class hkxVertexDescriptionElementDecl : IHavokObject, IEquatable<hkxVertexDescriptionElementDecl?>
    {
        [field: HavokValueMember]
        public uint m_byteOffset { set; get; }
        [field: HavokValueMember]
        public ushort m_type { set; get; }
        [field: HavokValueMember]
        public ushort m_usage { set; get; }
        [field: HavokValueMember]
        public uint m_byteStride { set; get; }
        [field: HavokValueMember]
        public byte m_numElements { set; get; }

        public virtual uint Signature { get; internal set; } = 0x483a429b;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_byteOffset = br.ReadUInt32();
            m_type = br.ReadUInt16();
            m_usage = br.ReadUInt16();
            m_byteStride = br.ReadUInt32();
            m_numElements = br.ReadByte();
            br.Position += 3;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_byteOffset);
            bw.WriteUInt16(m_type);
            bw.WriteUInt16(m_usage);
            bw.WriteUInt32(m_byteStride);
            bw.WriteByte(m_numElements);
            bw.Position += 3;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_byteOffset = xd.ReadUInt32(xe, nameof(m_byteOffset));
            m_type = xd.ReadFlag<DataType, ushort>(xe, nameof(m_type));
            m_usage = xd.ReadFlag<DataUsage, ushort>(xe, nameof(m_usage));
            m_byteStride = xd.ReadUInt32(xe, nameof(m_byteStride));
            m_numElements = xd.ReadByte(xe, nameof(m_numElements));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumber(xe, nameof(m_byteOffset), m_byteOffset);
            xs.WriteEnum<DataType, ushort>(xe, nameof(m_type), m_type);
            xs.WriteEnum<DataUsage, ushort>(xe, nameof(m_usage), m_usage);
            xs.WriteNumber(xe, nameof(m_byteStride), m_byteStride);
            xs.WriteNumber(xe, nameof(m_numElements), m_numElements);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkxVertexDescriptionElementDecl);
        }

        public bool Equals(hkxVertexDescriptionElementDecl? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

