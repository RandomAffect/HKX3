using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpOverwritePivotConstraintAtom Signature: 0x1f11b467 size: 4 flags: FLAGS_NONE

    // m_copyToPivotBFromPivotA m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    public partial class hkpOverwritePivotConstraintAtom : hkpConstraintAtom, IEquatable<hkpOverwritePivotConstraintAtom?>
    {
        [field: HavokValueMember]
        public byte m_copyToPivotBFromPivotA { set; get; }

        public override uint Signature { get; internal set; } = 0x1f11b467;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_copyToPivotBFromPivotA = br.ReadByte();
            br.Position += 1;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_copyToPivotBFromPivotA);
            bw.Position += 1;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_copyToPivotBFromPivotA = xd.ReadByte(xe, nameof(m_copyToPivotBFromPivotA));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_copyToPivotBFromPivotA), m_copyToPivotBFromPivotA);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpOverwritePivotConstraintAtom);
        }

        public bool Equals(hkpOverwritePivotConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

