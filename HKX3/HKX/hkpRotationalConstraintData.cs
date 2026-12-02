using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRotationalConstraintData Signature: 0x74867d9e size: 160 flags: FLAGS_NONE

    // m_atoms m_class: hkpRotationalConstraintDataAtoms Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 32 flags: ALIGN_16|FLAGS_NONE enum: 
    public partial class hkpRotationalConstraintData : hkpConstraintData, IEquatable<hkpRotationalConstraintData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpRotationalConstraintDataAtoms m_atoms { set; get; } = new();

        public override uint Signature { get; internal set; } = 0x74867d9e;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_atoms.Read(des, br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            m_atoms.Write(s, bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_atoms = xd.ReadClass<hkpRotationalConstraintDataAtoms>(xe, nameof(m_atoms));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkpRotationalConstraintDataAtoms>(xe, nameof(m_atoms), m_atoms);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpRotationalConstraintData);
        }

        public bool Equals(hkpRotationalConstraintData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

