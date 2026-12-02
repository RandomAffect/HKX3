using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCharacterInfo Signature: 0xd9709ff2 size: 32 flags: FLAGS_NONE

    // m_characterId m_class:  Type.TYPE_UINT64 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_event m_class:  Type.TYPE_ENUM Type.TYPE_UINT8 arrSize: 0 offset: 24 flags: FLAGS_NONE enum: Event
    // m_padding m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 28 flags: FLAGS_NONE enum: 
    public partial class hkbCharacterInfo : hkReferencedObject, IEquatable<hkbCharacterInfo?>
    {
        [field: HavokValueMember]
        public ulong m_characterId { set; get; }
        [field: HavokValueMember]
        public byte m_event { set; get; }
        [field: HavokValueMember]
        private int m_padding { set; get; }

        public override uint Signature { get; internal set; } = 0xd9709ff2;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_characterId = br.ReadUInt64();
            m_event = br.ReadByte();
            br.Position += 3;
            m_padding = br.ReadInt32();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteUInt64(m_characterId);
            bw.WriteByte(m_event);
            bw.Position += 3;
            bw.WriteInt32(m_padding);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_characterId = xd.ReadUInt64(xe, nameof(m_characterId));
            m_event = xd.ReadFlag<Event, byte>(xe, nameof(m_event));
            m_padding = xd.ReadInt32(xe, nameof(m_padding));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_characterId), m_characterId);
            xs.WriteEnum<Event, byte>(xe, nameof(m_event), m_event);
            xs.WriteNumber(xe, nameof(m_padding), m_padding);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbCharacterInfo);
        }

        public bool Equals(hkbCharacterInfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

