using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpConstraintChainInstanceAction Signature: 0xc3971189 size: 56 flags: FLAGS_NONE

    // m_constraintInstance m_class: hkpConstraintChainInstance Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: NOT_OWNED|FLAGS_NONE enum: 
    public partial class hkpConstraintChainInstanceAction : hkpAction, IEquatable<hkpConstraintChainInstanceAction?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkpConstraintChainInstance? m_constraintInstance { set; get; }

        public override uint Signature { get; internal set; } = 0xc3971189;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_constraintInstance = des.ReadClassPointer<hkpConstraintChainInstance>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_constraintInstance);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_constraintInstance = xd.ReadClassPointer<hkpConstraintChainInstance>(xe, nameof(m_constraintInstance));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_constraintInstance), m_constraintInstance);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpConstraintChainInstanceAction);
        }

        public bool Equals(hkpConstraintChainInstanceAction? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

