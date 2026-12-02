using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbModifierList Signature: 0xa4180ca1 size: 96 flags: FLAGS_NONE

    // m_modifiers m_class: hkbModifier Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbModifierList : hkbModifier, IEquatable<hkbModifierList?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbModifier?> m_modifiers { set; get; } = Array.Empty<hkbModifier?>();

        public override uint Signature { get; internal set; } = 0xa4180ca1;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_modifiers = des.ReadClassPointerArray<hkbModifier>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_modifiers);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_modifiers = xd.ReadClassPointerArray<hkbModifier>(xe, nameof(m_modifiers));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_modifiers), m_modifiers);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbModifierList);
        }

        public bool Equals(hkbModifierList? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

