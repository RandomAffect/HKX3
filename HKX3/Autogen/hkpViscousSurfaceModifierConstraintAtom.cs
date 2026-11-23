using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpViscousSurfaceModifierConstraintAtom Signatire: 0x5c6aa14d size: 48 flags: FLAGS_NONE


    public partial class hkpViscousSurfaceModifierConstraintAtom : hkpModifierConstraintAtom, IEquatable<hkpViscousSurfaceModifierConstraintAtom?>
    {


        public override uint Signature { set; get; } = 0x5c6aa14d;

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
            return Equals(obj as hkpViscousSurfaceModifierConstraintAtom);
        }

        public bool Equals(hkpViscousSurfaceModifierConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

