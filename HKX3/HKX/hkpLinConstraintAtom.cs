using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpLinConstraintAtom Signature: 0x7b6b0210 size: 4 flags: FLAGS_NONE

    // m_axisIndex m_class:  Type.TYPE_UINT8 Type.TYPE_VOID arrSize: 0 offset: 2 flags: FLAGS_NONE enum: 
    public partial class hkpLinConstraintAtom : hkpConstraintAtom, IEquatable<hkpLinConstraintAtom?>
    {
        [field: HavokValueMember]
        public byte m_axisIndex { set; get; }

        public override uint Signature { get; internal set; } = 0x7b6b0210;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_axisIndex = br.ReadByte();
            br.Position += 1;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteByte(m_axisIndex);
            bw.Position += 1;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_axisIndex = xd.ReadByte(xe, nameof(m_axisIndex));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteNumber(xe, nameof(m_axisIndex), m_axisIndex);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpLinConstraintAtom);
        }

        public bool Equals(hkpLinConstraintAtom? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

