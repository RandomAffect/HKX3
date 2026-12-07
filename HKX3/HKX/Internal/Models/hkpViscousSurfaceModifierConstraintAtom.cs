using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpViscousSurfaceModifierConstraintAtom Signature: 0x5c6aa14d size: 48 flags: FLAGS_NONE


    internal partial class hkpViscousSurfaceModifierConstraintAtom : hkpModifierConstraintAtom, IEquatable<hkpViscousSurfaceModifierConstraintAtom?>
    {


        public override uint Signature { get; internal set; } = 0x5c6aa14d;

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

        public bool Equals(hkpViscousSurfaceModifierConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

