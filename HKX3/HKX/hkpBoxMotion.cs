using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpBoxMotion Signature: 0xbafa2bb7 size: 320 flags: FLAGS_NONE


    public partial class hkpBoxMotion : hkpMotion, IEquatable<hkpBoxMotion?>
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
            return Equals(obj as hkpBoxMotion);
        }

        public bool Equals(hkpBoxMotion? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

