using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpHeightFieldShape Signature: 0xe7eca7eb size: 32 flags: FLAGS_NONE


    internal partial class hkpHeightFieldShape : hkpShape, IEquatable<hkpHeightFieldShape?>
    {


        public override uint Signature { get; internal set; } = 0xe7eca7eb;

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

        public bool Equals(hkpHeightFieldShape? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

