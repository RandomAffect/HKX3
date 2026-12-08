using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpCogWheelConstraintDataAtoms Signature: 0xf855ba44 size: 160 flags: FLAGS_NONE

    // m_transforms m_class: hkpSetLocalTransformsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_cogWheels m_class: hkpCogWheelConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    internal partial class hkpCogWheelConstraintDataAtoms : IHavokObject, IEquatable<hkpCogWheelConstraintDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalTransformsConstraintAtom m_transforms { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpCogWheelConstraintAtom m_cogWheels { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xf855ba44;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_transforms, nameof(m_transforms));
            des.ReadInlineObject(br, m_cogWheels, nameof(m_cogWheels));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_transforms, nameof(m_transforms));
            s.WriteInlineObject(bw, m_cogWheels, nameof(m_cogWheels));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_transforms = xd.ReadClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms));
            m_cogWheels = xd.ReadClass<hkpCogWheelConstraintAtom>(xe, nameof(m_cogWheels));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms), m_transforms);
            xs.WriteClass<hkpCogWheelConstraintAtom>(xe, nameof(m_cogWheels), m_cogWheels);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpCogWheelConstraintDataAtoms);
        }

        public bool Equals(hkpCogWheelConstraintDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

