using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbEventInfo Signature: 0x5874eed4 size: 4 flags: FLAGS_NONE

    // m_flags m_class:  Type.TYPE_FLAGS Type.TYPE_UINT32 arrSize: 0 offset: 0 flags: FLAGS_NONE enum: Flags
    public partial class hkbEventInfo : IHavokObject, IEquatable<hkbEventInfo?>
    {
        [field: HavokValueMember]
        public uint m_flags { set; get; }

        public virtual uint Signature { set; get; } = 0x5874eed4;

        public virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_flags = br.ReadUInt32();
        }

        public virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            bw.WriteUInt32(m_flags);
        }

        public virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_flags = xd.ReadFlag<Flags, uint>(xe, nameof(m_flags));
        }

        public virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteFlag<Flags, uint>(xe, nameof(m_flags), m_flags);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbEventInfo);
        }

        public bool Equals(hkbEventInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

