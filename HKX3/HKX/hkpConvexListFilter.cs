using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConvexListFilter Signature: 0x81d074a4 size: 16 flags: FLAGS_NONE


    internal partial class hkpConvexListFilter : hkReferencedObject, IEquatable<hkpConvexListFilter?>
    {


        public override uint Signature { get; internal set; } = 0x81d074a4;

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

        public bool Equals(hkpConvexListFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

