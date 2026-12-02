using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkpMovingSurfaceModifierConstraintAtom Signature: 0x79ab517d size: 64 flags: FLAGS_NONE

    // m_velocity m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    public partial class hkpMovingSurfaceModifierConstraintAtom : hkpModifierConstraintAtom, IEquatable<hkpMovingSurfaceModifierConstraintAtom?>
    {
        [field: HavokValueMember]
        public Vector4 m_velocity { set; get; }

        public override uint Signature { get; internal set; } = 0x79ab517d;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_velocity = br.ReadVector4();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_velocity);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_velocity = xd.ReadVector4(xe, nameof(m_velocity));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_velocity), m_velocity);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpMovingSurfaceModifierConstraintAtom);
        }

        public bool Equals(hkpMovingSurfaceModifierConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

