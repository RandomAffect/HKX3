using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCharacterControllerCinfo Signature: 0xda8c7d7d size: 16 flags: FLAGS_NONE


    internal partial class hkpCharacterControllerCinfo : hkReferencedObject, IEquatable<hkpCharacterControllerCinfo?>
    {


        public override uint Signature { get; internal set; } = 0xda8c7d7d;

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

        public bool Equals(hkpCharacterControllerCinfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

