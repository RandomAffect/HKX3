using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCharacterMotion Signature: 0xbafa2bb7 size: 320 flags: FLAGS_NONE


    public partial class hkpCharacterMotion : hkpMotion, IEquatable<hkpCharacterMotion?>
    {


        public override uint Signature { get; internal set; } = 0xbafa2bb7;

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
            return Equals(obj as hkpCharacterMotion);
        }

        public bool Equals(hkpCharacterMotion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

