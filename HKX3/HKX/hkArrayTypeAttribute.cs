using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkArrayTypeAttribute Signature: 0xd404a39a size: 1 flags: FLAGS_NONE

    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: ArrayType
    public partial class hkArrayTypeAttribute : IHavokObject, IEquatable<hkArrayTypeAttribute?>
    {
        [field: HavokValueMember]
        public sbyte m_type { set; get; }

        public virtual uint Signature { set; get; } = 0xd404a39a;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_type = br.ReadSByte();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteSByte(m_type);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_type = xd.ReadFlag<ArrayType, sbyte>(xe, nameof(m_type));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteEnum<ArrayType, sbyte>(xe, nameof(m_type), m_type);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkArrayTypeAttribute);
        }

        public bool Equals(hkArrayTypeAttribute? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

