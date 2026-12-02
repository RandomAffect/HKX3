using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkp2dAngConstraintAtom Signature: 0xdcdb8b8b size: 4 flags: FLAGS_NONE

    // m_freeRotationAxis m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    public partial class hkp2dAngConstraintAtom : hkpConstraintAtom, IEquatable<hkp2dAngConstraintAtom?>
    {
        [field: HavokValueMember]
        public byte m_freeRotationAxis { set; get; }

        public override uint Signature { get; internal set; } = 0xdcdb8b8b;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_freeRotationAxis = br.ReadByte();
            br.Position += 1;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_freeRotationAxis);
            bw.Position += 1;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_freeRotationAxis = xd.ReadByte(xe, nameof(m_freeRotationAxis));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_freeRotationAxis), m_freeRotationAxis);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkp2dAngConstraintAtom);
        }

        public bool Equals(hkp2dAngConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

