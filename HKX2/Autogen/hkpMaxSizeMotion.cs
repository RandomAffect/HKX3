using System;
using System.Xml.Linq;

namespace HKX2
{
    // hkpMaxSizeMotion Signatire: 0x64abf85c size: 320 flags: FLAGS_NONE


    public partial class hkpMaxSizeMotion : hkpKeyframedRigidMotion, IEquatable<hkpMaxSizeMotion?>
    {


        public override uint Signature { set; get; } = 0x64abf85c;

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
            return Equals(obj as hkpMaxSizeMotion);
        }

        public bool Equals(hkpMaxSizeMotion? other)
        {
            return other is not null &&
                   base.Equals(other) &&
                   Signature == other.Signature; ;
        }

        public override int GetHashCode()
        {
            var hashcode = new HashCode();
            hashcode.Add(base.GetHashCode());
            hashcode.Add(Signature);
            return hashcode.ToHashCode();
        }
    }
}

