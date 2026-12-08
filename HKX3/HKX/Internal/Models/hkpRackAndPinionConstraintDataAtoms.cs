using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpRackAndPinionConstraintDataAtoms Signature: 0xa58a9659 size: 160 flags: FLAGS_NONE

    // m_transforms m_class: hkpSetLocalTransformsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_rackAndPinion m_class: hkpRackAndPinionConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    internal partial class hkpRackAndPinionConstraintDataAtoms : IHavokObject, IEquatable<hkpRackAndPinionConstraintDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalTransformsConstraintAtom m_transforms { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpRackAndPinionConstraintAtom m_rackAndPinion { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xa58a9659;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_transforms, nameof(m_transforms));
            des.ReadInlineObject(br, m_rackAndPinion, nameof(m_rackAndPinion));
            br.Position += 4;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_transforms, nameof(m_transforms));
            s.WriteInlineObject(bw, m_rackAndPinion, nameof(m_rackAndPinion));
            bw.Position += 4;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_transforms = xd.ReadClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms));
            m_rackAndPinion = xd.ReadClass<hkpRackAndPinionConstraintAtom>(xe, nameof(m_rackAndPinion));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalTransformsConstraintAtom>(xe, nameof(m_transforms), m_transforms);
            xs.WriteClass<hkpRackAndPinionConstraintAtom>(xe, nameof(m_rackAndPinion), m_rackAndPinion);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpRackAndPinionConstraintDataAtoms);
        }

        public bool Equals(hkpRackAndPinionConstraintDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

