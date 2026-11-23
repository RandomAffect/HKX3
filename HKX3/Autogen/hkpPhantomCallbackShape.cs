using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPhantomCallbackShape Signatire: 0xe7eca7eb size: 32 flags: FLAGS_NONE


    public partial class hkpPhantomCallbackShape : hkpShape, IEquatable<hkpPhantomCallbackShape?>
    {


        public override uint Signature { set; get; } = 0xe7eca7eb;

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
            return Equals(obj as hkpPhantomCallbackShape);
        }

        public bool Equals(hkpPhantomCallbackShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

