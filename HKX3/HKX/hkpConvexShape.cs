using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexShape Signature: 0xf8f74f85 size: 40 flags: FLAGS_NONE

    // m_radius m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    public partial class hkpConvexShape : hkpSphereRepShape, IEquatable<hkpConvexShape?>
    {
        [field: HavokValueMember]
        public float m_radius { set; get; }

        public override uint Signature { get; internal set; } = 0xf8f74f85;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_radius = br.ReadSingle();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_radius);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_radius = xd.ReadSingle(xe, nameof(m_radius));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_radius), m_radius);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConvexShape);
        }

        public bool Equals(hkpConvexShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

