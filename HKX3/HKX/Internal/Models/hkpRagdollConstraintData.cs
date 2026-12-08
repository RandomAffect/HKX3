using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRagdollConstraintData Signature: 0x8fb5dd29 size: 384 flags: FLAGS_NONE

    // m_atoms m_class: hkpRagdollConstraintDataAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: ALIGN_16|FLAGS_NONE enum: 
    internal partial class hkpRagdollConstraintData : hkpConstraintData, IEquatable<hkpRagdollConstraintData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpRagdollConstraintDataAtoms m_atoms { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x8fb5dd29;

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
            m_atoms = xd.ReadClass<hkpRagdollConstraintDataAtoms>(xe, nameof(m_atoms));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpRagdollConstraintDataAtoms>(xe, nameof(m_atoms), m_atoms);
        }

        public bool Equals(hkpRagdollConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

