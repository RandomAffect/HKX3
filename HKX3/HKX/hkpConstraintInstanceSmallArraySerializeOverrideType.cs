using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintInstanceSmallArraySerializeOverrideType Signature: 0xee3c2aec size: 16 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 0 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_size m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_capacityAndFlags m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 10 flags: FLAGS_NONE enum: 
    internal partial class hkpConstraintInstanceSmallArraySerializeOverrideType : IHavokObject, IEquatable<hkpConstraintInstanceSmallArraySerializeOverrideType?>
    {
        private object? m_data { set; get; }
        [field: HavokValueMember]
        private ushort m_size { set; get; }
        [field: HavokValueMember]
        private ushort m_capacityAndFlags { set; get; }

        public virtual uint Signature { get; internal set; } = 0xee3c2aec;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadEmptyPointer(br);
            m_size = br.ReadUInt16();
            m_capacityAndFlags = br.ReadUInt16();
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteVoidPointer(bw);
            bw.WriteUInt16(m_size);
            bw.WriteUInt16(m_capacityAndFlags);
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            xd.ReadEmptyPointer(xe, nameof(m_data));
            m_size = xd.ReadUInt16(xe, nameof(m_size));
            m_capacityAndFlags = xd.ReadUInt16(xe, nameof(m_capacityAndFlags));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEmptyPointer(xe, nameof(m_data));
            xs.WriteNumber(xe, nameof(m_size), m_size);
            xs.WriteNumber(xe, nameof(m_capacityAndFlags), m_capacityAndFlags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintInstanceSmallArraySerializeOverrideType);
        }

        public bool Equals(hkpConstraintInstanceSmallArraySerializeOverrideType? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

