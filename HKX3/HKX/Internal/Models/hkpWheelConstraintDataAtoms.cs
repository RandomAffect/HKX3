using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpWheelConstraintDataAtoms Signature: 0x1188cbe1 size: 304 flags: FLAGS_NONE

    // m_suspensionBase m_class: hkpSetLocalTransformsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_lin0Limit m_class: hkpLinLimitConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    // m_lin0Soft m_class: hkpLinSoftConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 156 flags: FLAGS_NONE enum: 
    // m_lin1 m_class: hkpLinConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 168 flags: FLAGS_NONE enum: 
    // m_lin2 m_class: hkpLinConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 172 flags: FLAGS_NONE enum: 
    // m_steeringBase m_class: hkpSetLocalRotationsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 176 flags: FLAGS_NONE enum: 
    // m_2dAng m_class: hkp2dAngConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 288 flags: FLAGS_NONE enum: 
    internal partial class hkpWheelConstraintDataAtoms : IHavokObject, IEquatable<hkpWheelConstraintDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalTransformsConstraintAtom m_suspensionBase { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinLimitConstraintAtom m_lin0Limit { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinSoftConstraintAtom m_lin0Soft { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinConstraintAtom m_lin1 { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinConstraintAtom m_lin2 { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalRotationsConstraintAtom m_steeringBase { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkp2dAngConstraintAtom m_2dAng { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0x1188cbe1;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_suspensionBase, nameof(m_suspensionBase));
            des.ReadInlineObject(br, m_lin0Limit, nameof(m_lin0Limit));
            des.ReadInlineObject(br, m_lin0Soft, nameof(m_lin0Soft));
            des.ReadInlineObject(br, m_lin1, nameof(m_lin1));
            des.ReadInlineObject(br, m_lin2, nameof(m_lin2));
            des.ReadInlineObject(br, m_steeringBase, nameof(m_steeringBase));
            des.ReadInlineObject(br, m_2dAng, nameof(m_2dAng));
            br.Position += 12;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_suspensionBase, nameof(m_suspensionBase));
            s.WriteInlineObject(bw, m_lin0Limit, nameof(m_lin0Limit));
            s.WriteInlineObject(bw, m_lin0Soft, nameof(m_lin0Soft));
            s.WriteInlineObject(bw, m_lin1, nameof(m_lin1));
            s.WriteInlineObject(bw, m_lin2, nameof(m_lin2));
            s.WriteInlineObject(bw, m_steeringBase, nameof(m_steeringBase));
            s.WriteInlineObject(bw, m_2dAng, nameof(m_2dAng));
            bw.Position += 12;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_suspensionBase = xd.ReadClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_suspensionBase));
            m_lin0Limit = xd.ReadClass<hkpLinLimitConstraintAtom>(xe, nameof(m_lin0Limit));
            m_lin0Soft = xd.ReadClass<hkpLinSoftConstraintAtom>(xe, nameof(m_lin0Soft));
            m_lin1 = xd.ReadClass<hkpLinConstraintAtom>(xe, nameof(m_lin1));
            m_lin2 = xd.ReadClass<hkpLinConstraintAtom>(xe, nameof(m_lin2));
            m_steeringBase = xd.ReadClass<hkpSetLocalRotationsConstraintAtom>(xe, nameof(m_steeringBase));
            m_2dAng = xd.ReadClass<hkp2dAngConstraintAtom>(xe, nameof(m_2dAng));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_suspensionBase), m_suspensionBase);
            xs.WriteClass<hkpLinLimitConstraintAtom>(xe, nameof(m_lin0Limit), m_lin0Limit);
            xs.WriteClass<hkpLinSoftConstraintAtom>(xe, nameof(m_lin0Soft), m_lin0Soft);
            xs.WriteClass<hkpLinConstraintAtom>(xe, nameof(m_lin1), m_lin1);
            xs.WriteClass<hkpLinConstraintAtom>(xe, nameof(m_lin2), m_lin2);
            xs.WriteClass<hkpSetLocalRotationsConstraintAtom>(xe, nameof(m_steeringBase), m_steeringBase);
            xs.WriteClass<hkp2dAngConstraintAtom>(xe, nameof(m_2dAng), m_2dAng);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpWheelConstraintDataAtoms);
        }

        public bool Equals(hkpWheelConstraintDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

