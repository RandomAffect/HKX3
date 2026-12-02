using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpDisableEntityCollisionFilter Signature: 0xfac3351c size: 96 flags: FLAGS_NONE

    // m_disabledEntities m_class: hkpEntity Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkpDisableEntityCollisionFilter : hkpCollisionFilter, IEquatable<hkpDisableEntityCollisionFilter?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkpEntity?> m_disabledEntities { set; get; } = Array.Empty<hkpEntity?>();

        public override uint Signature { get; internal set; } = 0xfac3351c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_disabledEntities = des.ReadClassPointerArray<hkpEntity>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointerArray(bw, m_disabledEntities);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_disabledEntities = xd.ReadClassPointerArray<hkpEntity>(xe, nameof(m_disabledEntities));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_disabledEntities), m_disabledEntities);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpDisableEntityCollisionFilter);
        }

        public bool Equals(hkpDisableEntityCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

