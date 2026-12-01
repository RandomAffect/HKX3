using System;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpGroupFilter Signature: 0x65ee88e4 size: 272 flags: FLAGS_NONE

    // m_nextFreeSystemGroup m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_collisionLookupTable m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 32 offset: 76 flags: FLAGS_NONE enum: 
    // m_pad256 m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 4 offset: 208 flags: FLAGS_NONE enum: 
    public partial class hkpGroupFilter : hkpCollisionFilter, IEquatable<hkpGroupFilter?>
    {
        [field: HavokValueMember]
        public int m_nextFreeSystemGroup { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_collisionLookupTable { get; } = new(32);
        [field: HavokValueMember]
        public FixedArray<Vector4> m_pad256 { get; } = new(4);

        public override uint Signature { set; get; } = 0x65ee88e4;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_nextFreeSystemGroup = br.ReadInt32();
            m_collisionLookupTable.CopyFrom(des.ReadUInt32CStyleArray(br, 32), nameof(m_collisionLookupTable));
            br.Position += 4;
            m_pad256.CopyFrom(des.ReadVector4CStyleArray(br, 4), nameof(m_pad256));
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteInt32(m_nextFreeSystemGroup);
            s.WriteUInt32CStyleArray(bw, m_collisionLookupTable.Storage);
            bw.Position += 4;
            s.WriteVector4CStyleArray(bw, m_pad256.Storage);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_nextFreeSystemGroup = xd.ReadInt32(xe, nameof(m_nextFreeSystemGroup));
            m_collisionLookupTable.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_collisionLookupTable), 32), nameof(m_collisionLookupTable));
            m_pad256.CopyFrom(xd.ReadVector4CStyleArray(xe, nameof(m_pad256), 4), nameof(m_pad256));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_nextFreeSystemGroup), m_nextFreeSystemGroup);
            xs.WriteNumberArray(xe, nameof(m_collisionLookupTable), m_collisionLookupTable.Storage, fixedLength: 32);
            xs.WriteVector4Array(xe, nameof(m_pad256), m_pad256.Storage, fixedLength: 4);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpGroupFilter);
        }

        public bool Equals(hkpGroupFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

