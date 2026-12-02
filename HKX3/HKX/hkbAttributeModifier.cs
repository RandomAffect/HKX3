using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbAttributeModifier Signature: 0x1245d97d size: 96 flags: FLAGS_NONE

    // m_assignments m_class: hkbAttributeModifierAssignment Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbAttributeModifier : hkbModifier, IEquatable<hkbAttributeModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbAttributeModifierAssignment> m_assignments { set; get; } = Array.Empty<hkbAttributeModifierAssignment>();

        public override uint Signature { get; internal set; } = 0x1245d97d;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_assignments = des.ReadClassArray<hkbAttributeModifierAssignment>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_assignments, nameof(m_assignments));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_assignments = xd.ReadClassArray<hkbAttributeModifierAssignment>(xe, nameof(m_assignments));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_assignments), m_assignments);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbAttributeModifier);
        }

        public bool Equals(hkbAttributeModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

