using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCharacterControllerCinfo Signatire: 0xda8c7d7d size: 16 flags: FLAGS_NONE


    public partial class hkpCharacterControllerCinfo : hkReferencedObject, IEquatable<hkpCharacterControllerCinfo?>
    {


        public override uint Signature { set; get; } = 0xda8c7d7d;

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
            return Equals(obj as hkpCharacterControllerCinfo);
        }

        public bool Equals(hkpCharacterControllerCinfo? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

