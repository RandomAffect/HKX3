using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpNullCollisionFilter Signature: 0xb120a34f size: 72 flags: FLAGS_NONE


    internal partial class hkpNullCollisionFilter : hkpCollisionFilter, IEquatable<hkpNullCollisionFilter?>
    {


        public override uint Signature { get; internal set; } = 0xb120a34f;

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

        public bool Equals(hkpNullCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

