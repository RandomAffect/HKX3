using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGenerator Signature: 0xd68aefc size: 72 flags: FLAGS_NONE


    internal partial class hkbGenerator : hkbNode, IEquatable<hkbGenerator?>
    {


        public override uint Signature { get; internal set; } = 0xd68aefc;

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

        public bool Equals(hkbGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

