using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkpPulleyConstraintDataAtoms Signature: 0xb149e5a size: 112 flags: FLAGS_NONE

    // m_translations m_class: hkpSetLocalTranslationsConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_pulley m_class: hkpPulleyConstraintAtom Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    internal partial class hkpPulleyConstraintDataAtoms : IHavokObject, IEquatable<hkpPulleyConstraintDataAtoms?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpSetLocalTranslationsConstraintAtom m_translations { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkpPulleyConstraintAtom m_pulley { set; get; } = new();

        public virtual uint Signature { get; internal set; } = 0xb149e5a;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            des.ReadInlineObject(br, m_translations, nameof(m_translations));
            des.ReadInlineObject(br, m_pulley, nameof(m_pulley));
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteInlineObject(bw, m_translations, nameof(m_translations));
            s.WriteInlineObject(bw, m_pulley, nameof(m_pulley));
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_translations = xd.ReadClass<hkpSetLocalTranslationsConstraintAtom>(xe, nameof(m_translations));
            m_pulley = xd.ReadClass<hkpPulleyConstraintAtom>(xe, nameof(m_pulley));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClass<hkpSetLocalTranslationsConstraintAtom>(xe, nameof(m_translations), m_translations);
            xs.WriteClass<hkpPulleyConstraintAtom>(xe, nameof(m_pulley), m_pulley);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkpPulleyConstraintDataAtoms);
        }

        public bool Equals(hkpPulleyConstraintDataAtoms? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

