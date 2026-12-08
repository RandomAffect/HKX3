using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPrismaticConstraintDataAtoms Signature: 0x7f516137 size: 208 flags: FLAGS_NONE

    // m_transforms m_class: hkpSetLocalTransformsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_motor m_class: hkpLinMotorConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    // m_friction m_class: hkpLinFrictionConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 168 flags: FLAGS_NONE enum: 
    // m_ang m_class: hkpAngConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 176 flags: FLAGS_NONE enum: 
    // m_lin0 m_class: hkpLinConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 180 flags: FLAGS_NONE enum: 
    // m_lin1 m_class: hkpLinConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 184 flags: FLAGS_NONE enum: 
    // m_linLimit m_class: hkpLinLimitConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 188 flags: FLAGS_NONE enum: 
    internal partial class hkpPrismaticConstraintDataAtoms : IHavokObject, IEquatable<hkpPrismaticConstraintDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalTransformsConstraintAtom m_transforms { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinMotorConstraintAtom m_motor { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinFrictionConstraintAtom m_friction { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpAngConstraintAtom m_ang { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinConstraintAtom m_lin0 { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinConstraintAtom m_lin1 { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpLinLimitConstraintAtom m_linLimit { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0x7f516137;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_transforms, nameof(m_transforms));
            des.ReadInlineObject(br, m_motor, nameof(m_motor));
            des.ReadInlineObject(br, m_friction, nameof(m_friction));
            des.ReadInlineObject(br, m_ang, nameof(m_ang));
            des.ReadInlineObject(br, m_lin0, nameof(m_lin0));
            des.ReadInlineObject(br, m_lin1, nameof(m_lin1));
            des.ReadInlineObject(br, m_linLimit, nameof(m_linLimit));
            br.Position += 8;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_transforms, nameof(m_transforms));
            s.WriteInlineObject(bw, m_motor, nameof(m_motor));
            s.WriteInlineObject(bw, m_friction, nameof(m_friction));
            s.WriteInlineObject(bw, m_ang, nameof(m_ang));
            s.WriteInlineObject(bw, m_lin0, nameof(m_lin0));
            s.WriteInlineObject(bw, m_lin1, nameof(m_lin1));
            s.WriteInlineObject(bw, m_linLimit, nameof(m_linLimit));
            bw.Position += 8;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_transforms = xd.ReadClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms));
            m_motor = xd.ReadClass<hkpLinMotorConstraintAtom>(xe, nameof(m_motor));
            m_friction = xd.ReadClass<hkpLinFrictionConstraintAtom>(xe, nameof(m_friction));
            m_ang = xd.ReadClass<hkpAngConstraintAtom>(xe, nameof(m_ang));
            m_lin0 = xd.ReadClass<hkpLinConstraintAtom>(xe, nameof(m_lin0));
            m_lin1 = xd.ReadClass<hkpLinConstraintAtom>(xe, nameof(m_lin1));
            m_linLimit = xd.ReadClass<hkpLinLimitConstraintAtom>(xe, nameof(m_linLimit));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms), m_transforms);
            xs.WriteClass<hkpLinMotorConstraintAtom>(xe, nameof(m_motor), m_motor);
            xs.WriteClass<hkpLinFrictionConstraintAtom>(xe, nameof(m_friction), m_friction);
            xs.WriteClass<hkpAngConstraintAtom>(xe, nameof(m_ang), m_ang);
            xs.WriteClass<hkpLinConstraintAtom>(xe, nameof(m_lin0), m_lin0);
            xs.WriteClass<hkpLinConstraintAtom>(xe, nameof(m_lin1), m_lin1);
            xs.WriteClass<hkpLinLimitConstraintAtom>(xe, nameof(m_linLimit), m_linLimit);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPrismaticConstraintDataAtoms);
        }

        public bool Equals(hkpPrismaticConstraintDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

