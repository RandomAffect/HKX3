using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpFixedRigidMotion Signature: 0x64abf85c size: 320 flags: FLAGS_NONE


    internal partial class hkpFixedRigidMotion : hkpKeyframedRigidMotion, IEquatable<hkpFixedRigidMotion?>
    {


        public override uint Signature { get; internal set; } = 0x64abf85c;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
        }

        public bool Equals(hkpFixedRigidMotion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

