using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMountedBallGun Signature: 0x6791ffce size: 128 flags: FLAGS_NONE

    // m_position m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    public partial class hkpMountedBallGun : hkpBallGun, IEquatable<hkpMountedBallGun?>
    {
        [field: HavokValueMember]
        public Vector4 m_position { set; get; }

        public override uint Signature { get; internal set; } = 0x6791ffce;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_position = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_position);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_position = xd.ReadVector4(xe, nameof(m_position));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_position), m_position);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMountedBallGun);
        }

        public bool Equals(hkpMountedBallGun? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

