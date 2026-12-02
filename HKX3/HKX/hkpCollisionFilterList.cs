using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCollisionFilterList Signature: 0x2603bf04 size: 88 flags: FLAGS_NONE

    // m_collisionFilters m_class: hkpCollisionFilter Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    public partial class hkpCollisionFilterList : hkpCollisionFilter, IEquatable<hkpCollisionFilterList?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpCollisionFilter?> m_collisionFilters { set; get; } = Array.Empty<hkpCollisionFilter?>();

        public override uint Signature { get; internal set; } = 0x2603bf04;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_collisionFilters = des.ReadClassPointerArray<hkpCollisionFilter>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_collisionFilters);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_collisionFilters = xd.ReadClassPointerArray<hkpCollisionFilter>(xe, nameof(m_collisionFilters));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_collisionFilters), m_collisionFilters);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCollisionFilterList);
        }

        public bool Equals(hkpCollisionFilterList? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

