using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollisionFilter Signature: 0x60960336 size: 72 flags: FLAGS_NONE

    // m_prepad m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 2 offset: 48 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT32 arrSize: 0 offset: 56 flags: FLAGS_NONE enum: hkpFilterType
    // m_postpad m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 60 flags: FLAGS_NONE enum: 
    public partial class hkpCollisionFilter : hkReferencedObject, IEquatable<hkpCollisionFilter?>
    {
        [field: HavokValueMember]
        public FixedArray<uint> m_prepad { get; } = new(2);
        [field: HavokValueMember]
        public uint m_type { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_postpad { get; } = new(3);

        public override uint Signature { set; get; } = 0x60960336;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 32;
            m_prepad.CopyFrom(des.ReadUInt32CStyleArray(br, 2), nameof(m_prepad));
            m_type = br.ReadUInt32();
            m_postpad.CopyFrom(des.ReadUInt32CStyleArray(br, 3), nameof(m_postpad));
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 32;
            s.WriteUInt32CStyleArray(bw, m_prepad.Storage);
            bw.WriteUInt32(m_type);
            s.WriteUInt32CStyleArray(bw, m_postpad.Storage);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_prepad.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_prepad), 2), nameof(m_prepad));
            m_type = xd.ReadFlag<hkpFilterType, uint>(xe, nameof(m_type));
            m_postpad.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_postpad), 3), nameof(m_postpad));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_prepad), m_prepad.Storage, fixedLength: 2);
            xs.WriteEnum<hkpFilterType, uint>(xe, nameof(m_type), m_type);
            xs.WriteNumberArray(xe, nameof(m_postpad), m_postpad.Storage, fixedLength: 3);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollisionFilter);
        }

        public bool Equals(hkpCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

