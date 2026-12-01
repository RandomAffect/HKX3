using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkPackedVector3 Signature: 0x9c16df5b size: 8 flags: FLAGS_NONE

    // m_values m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 4 offset: 0 flags: FLAGS_NONE enum: 
    public partial class hkPackedVector3 : IHavokObject, IEquatable<hkPackedVector3?>
    {
        [field: HavokValueMember]
        public FixedArray<short> m_values { get; } = new(4);

        public virtual uint Signature { set; get; } = 0x9c16df5b;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_values.CopyFrom(des.ReadInt16CStyleArray(br, 4), nameof(m_values));
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInt16CStyleArray(bw, m_values.Storage);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_values.CopyFrom(xd.ReadInt16CStyleArray(xe, nameof(m_values), 4), nameof(m_values));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_values), m_values.Storage, fixedLength: 4);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkPackedVector3);
        }

        public bool Equals(hkPackedVector3? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

