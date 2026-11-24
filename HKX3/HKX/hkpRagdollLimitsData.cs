using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRagdollLimitsData Signature: 0xcbdb44aa size: 208 flags: FLAGS_NONE

    // m_atoms m_class: hkpRagdollLimitsDataAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: ALIGN_16|FLAGS_NONE enum: 
    public partial class hkpRagdollLimitsData : hkpConstraintData, IEquatable<hkpRagdollLimitsData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpRagdollLimitsDataAtoms m_atoms { set; get; } = new();

        public override uint Signature { set; get; } = 0xcbdb44aa;

        public override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_atoms.Read(des, br);
        }

        public override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            m_atoms.Write(s, bw);
        }

        public override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_atoms = xd.ReadClass<hkpRagdollLimitsDataAtoms>(xe, nameof(m_atoms));
        }

        public override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpRagdollLimitsDataAtoms>(xe, nameof(m_atoms), m_atoms);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpRagdollLimitsData);
        }

        public bool Equals(hkpRagdollLimitsData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

