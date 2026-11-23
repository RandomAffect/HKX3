using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollisionFilter Signatire: 0x60960336 size: 72 flags: FLAGS_NONE

    // m_prepad m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 2 offset: 48 flags: FLAGS_NONE enum: 
    // m_type m_class:  Type.TYPE_ENUM Type.TYPE_UINT32 arrSize: 0 offset: 56 flags: FLAGS_NONE enum: hkpFilterType
    // m_postpad m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 3 offset: 60 flags: FLAGS_NONE enum: 
    public partial class hkpCollisionFilter : hkReferencedObject, IEquatable<hkpCollisionFilter?>
    {
        [HavokValueMember]
        public uint[] m_prepad = new uint[2];
        [field: HavokValueMember]
        public uint m_type { set; get; }
        [HavokValueMember]
        public uint[] m_postpad = new uint[3];

        public override uint Signature { set; get; } = 0x60960336;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 32;
            m_prepad = des.ReadUInt32CStyleArray(br, 2);
            m_type = br.ReadUInt32();
            m_postpad = des.ReadUInt32CStyleArray(br, 3);
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 32;
            s.WriteUInt32CStyleArray(bw, m_prepad);
            bw.WriteUInt32(m_type);
            s.WriteUInt32CStyleArray(bw, m_postpad);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_prepad = xd.ReadUInt32CStyleArray(xe, nameof(m_prepad), 2);
            m_type = xd.ReadFlag<hkpFilterType, uint>(xe, nameof(m_type));
            m_postpad = xd.ReadUInt32CStyleArray(xe, nameof(m_postpad), 3);
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumberArray(xe, nameof(m_prepad), m_prepad);
            xs.WriteEnum<hkpFilterType, uint>(xe, nameof(m_type), m_type);
            xs.WriteNumberArray(xe, nameof(m_postpad), m_postpad);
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

