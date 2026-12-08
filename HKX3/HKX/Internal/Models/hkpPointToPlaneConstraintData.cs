using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPointToPlaneConstraintData Signature: 0x65c56e17 size: 192 flags: FLAGS_NONE

    // m_atoms m_class: hkpPointToPlaneConstraintDataAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: ALIGN_16|FLAGS_NONE enum: 
    internal partial class hkpPointToPlaneConstraintData : hkpConstraintData, IEquatable<hkpPointToPlaneConstraintData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpPointToPlaneConstraintDataAtoms m_atoms { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x65c56e17;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            des.ReadInlineObject(br, m_atoms, nameof(m_atoms));
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteInlineObject(bw, m_atoms, nameof(m_atoms));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_atoms = xd.ReadClass<hkpPointToPlaneConstraintDataAtoms>(xe, nameof(m_atoms));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpPointToPlaneConstraintDataAtoms>(xe, nameof(m_atoms), m_atoms);
        }

        public bool Equals(hkpPointToPlaneConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

