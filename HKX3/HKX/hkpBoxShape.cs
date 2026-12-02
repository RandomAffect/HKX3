using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBoxShape Signature: 0x3444d2d5 size: 64 flags: FLAGS_NONE

    // m_halfExtents m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpBoxShape : hkpConvexShape, IEquatable<hkpBoxShape?>
    {
        [field: HavokValueMember]
        public Vector4 m_halfExtents { set; get; }

        public override uint Signature { get; internal set; } = 0x3444d2d5;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_halfExtents = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            bw.WriteVector4(m_halfExtents);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_halfExtents = xd.ReadVector4(xe, nameof(m_halfExtents));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_halfExtents), m_halfExtents);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpBoxShape);
        }

        public bool Equals(hkpBoxShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

