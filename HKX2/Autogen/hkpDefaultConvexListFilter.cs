using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkpDefaultConvexListFilter Signatire: 0xb69c1c02 size: 16 flags: FLAGS_NONE


    public partial class hkpDefaultConvexListFilter : hkpConvexListFilter, IEquatable<hkpDefaultConvexListFilter?>
    {


        public override uint Signature { set; get; } = 0xb69c1c02;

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
            return Equals(obj as hkpDefaultConvexListFilter);
        }

        public bool Equals(hkpDefaultConvexListFilter? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

