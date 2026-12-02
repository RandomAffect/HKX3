using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMultiRayShape Signature: 0xea2e7ec9 size: 56 flags: FLAGS_NONE

    // m_rays m_class: hkpMultiRayShapeRay Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_rayPenetrationDistance m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpMultiRayShape : hkpShape, IEquatable<hkpMultiRayShape?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkpMultiRayShapeRay> m_rays { set; get; } = Array.Empty<hkpMultiRayShapeRay>();
        [field: HavokValueMember]
        public float m_rayPenetrationDistance { set; get; }

        public override uint Signature { get; internal set; } = 0xea2e7ec9;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_rays = des.ReadClassArray<hkpMultiRayShapeRay>(br);
            m_rayPenetrationDistance = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_rays, nameof(m_rays));
            bw.WriteSingle(m_rayPenetrationDistance);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_rays = xd.ReadClassArray<hkpMultiRayShapeRay>(xe, nameof(m_rays));
            m_rayPenetrationDistance = xd.ReadSingle(xe, nameof(m_rayPenetrationDistance));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_rays), m_rays);
            xs.WriteFloat(xe, nameof(m_rayPenetrationDistance), m_rayPenetrationDistance);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMultiRayShape);
        }

        public bool Equals(hkpMultiRayShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

