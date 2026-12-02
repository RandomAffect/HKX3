using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstrainedSystemFilter Signature: 0x20a447fe size: 88 flags: FLAGS_NONE

    // m_otherFilter m_class: hkpCollisionFilter Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkpConstrainedSystemFilter : hkpCollisionFilter, IEquatable<hkpConstrainedSystemFilter?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpCollisionFilter? m_otherFilter { set; get; }

        public override uint Signature { get; internal set; } = 0x20a447fe;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_otherFilter = des.ReadClassPointer<hkpCollisionFilter>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_otherFilter);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_otherFilter = xd.ReadClassPointer<hkpCollisionFilter>(xe, nameof(m_otherFilter));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_otherFilter), m_otherFilter);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstrainedSystemFilter);
        }

        public bool Equals(hkpConstrainedSystemFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

