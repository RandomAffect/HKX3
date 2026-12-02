using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPairCollisionFilter Signature: 0x4abc140e size: 96 flags: FLAGS_NONE

    // m_disabledPairs m_class: hkpPairCollisionFilterMapPairFilterKeyOverrideType Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 72 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_childFilter m_class: hkpCollisionFilter Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    public partial class hkpPairCollisionFilter : hkpCollisionFilter, IEquatable<hkpPairCollisionFilter?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        private hkpPairCollisionFilterMapPairFilterKeyOverrideType m_disabledPairs { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpCollisionFilter? m_childFilter { set; get; }

        public override uint Signature { get; internal set; } = 0x4abc140e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_disabledPairs.Read(des, br);
            m_childFilter = des.ReadClassPointer<hkpCollisionFilter>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_disabledPairs.Write(s, bw);
            s.WriteClassPointer(bw, m_childFilter);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_disabledPairs = xd.ReadClass<hkpPairCollisionFilterMapPairFilterKeyOverrideType>(xe, nameof(m_disabledPairs));
            m_childFilter = xd.ReadClassPointer<hkpCollisionFilter>(xe, nameof(m_childFilter));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass(xe, nameof(m_disabledPairs), m_disabledPairs);
            xs.WriteClassPointer(xe, nameof(m_childFilter), m_childFilter);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPairCollisionFilter);
        }

        public bool Equals(hkpPairCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

