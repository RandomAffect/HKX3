using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintCollisionFilter Signature: 0xc3b577b1 size: 104 flags: FLAGS_NONE


    public partial class hkpConstraintCollisionFilter : hkpPairCollisionFilter, IEquatable<hkpConstraintCollisionFilter?>
    {


        public override uint Signature { get; internal set; } = 0xc3b577b1;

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

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintCollisionFilter);
        }

        public bool Equals(hkpConstraintCollisionFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

