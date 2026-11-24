using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpKeyframedRigidMotion Signature: 0xbafa2bb7 size: 320 flags: FLAGS_NONE


    public partial class hkpKeyframedRigidMotion : hkpMotion, IEquatable<hkpKeyframedRigidMotion?>
    {


        public override uint Signature { set; get; } = 0xbafa2bb7;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpKeyframedRigidMotion);
        }

        public bool Equals(hkpKeyframedRigidMotion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

