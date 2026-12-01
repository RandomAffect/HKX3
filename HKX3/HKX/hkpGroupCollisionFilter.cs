using System;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpGroupCollisionFilter Signature: 0x5cc01561 size: 208 flags: FLAGS_NONE

    // m_noGroupCollisionEnabled m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_collisionGroups m_class:  Type.TYPE_UINT32 Type.TYPE_VOID arrSize: 32 offset: 76 flags: FLAGS_NONE enum: 
    public partial class hkpGroupCollisionFilter : hkpCollisionFilter, IEquatable<hkpGroupCollisionFilter?>
    {
        [field: HavokValueMember]
        public bool m_noGroupCollisionEnabled { set; get; }
        [field: HavokValueMember]
        public FixedArray<uint> m_collisionGroups { get; } = new(32);

        public override uint Signature { set; get; } = 0x5cc01561;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_noGroupCollisionEnabled = br.ReadBoolean();
            br.Position += 3;
            m_collisionGroups.CopyFrom(des.ReadUInt32CStyleArray(br, 32), nameof(m_collisionGroups));
            br.Position += 4;
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteBoolean(m_noGroupCollisionEnabled);
            bw.Position += 3;
            s.WriteUInt32CStyleArray(bw, m_collisionGroups.Storage);
            bw.Position += 4;
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_noGroupCollisionEnabled = xd.ReadBoolean(xe, nameof(m_noGroupCollisionEnabled));
            m_collisionGroups.CopyFrom(xd.ReadUInt32CStyleArray(xe, nameof(m_collisionGroups), 32), nameof(m_collisionGroups));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteBoolean(xe, nameof(m_noGroupCollisionEnabled), m_noGroupCollisionEnabled);
            xs.WriteNumberArray(xe, nameof(m_collisionGroups), m_collisionGroups.Storage, fixedLength: 32);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpGroupCollisionFilter);
        }

        public bool Equals(hkpGroupCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

