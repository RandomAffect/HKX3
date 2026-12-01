using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkAabbHalf Signature: 0x1d716a17 size: 16 flags: FLAGS_NONE

    // m_data m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 6 offset: 0 flags: FLAGS_NONE enum: 
    // m_extras m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 2 offset: 12 flags: FLAGS_NONE enum: 
    public partial class hkAabbHalf : IHavokObject, IEquatable<hkAabbHalf?>
    {
        [field: HavokValueMember]
        public FixedArray<ushort> m_data { get; } = new(6);
        [field: HavokValueMember]
        public FixedArray<ushort> m_extras { get; } = new(2);

        public virtual uint Signature { set; get; } = 0x1d716a17;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_data.CopyFrom(des.ReadUInt16CStyleArray(br, 6), nameof(m_data));
            m_extras.CopyFrom(des.ReadUInt16CStyleArray(br, 2), nameof(m_extras));
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteUInt16CStyleArray(bw, m_data.Storage);
            s.WriteUInt16CStyleArray(bw, m_extras.Storage);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_data.CopyFrom(xd.ReadUInt16CStyleArray(xe, nameof(m_data), 6), nameof(m_data));
            m_extras.CopyFrom(xd.ReadUInt16CStyleArray(xe, nameof(m_extras), 2), nameof(m_extras));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteNumberArray(xe, nameof(m_data), m_data.Storage, fixedLength: 6);
            xs.WriteNumberArray(xe, nameof(m_extras), m_extras.Storage, fixedLength: 2);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkAabbHalf);
        }

        public bool Equals(hkAabbHalf? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

