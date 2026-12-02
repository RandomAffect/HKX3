using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbModifierWrapper Signature: 0x3697e044 size: 88 flags: FLAGS_NONE

    // m_modifier m_class: hkbModifier Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbModifierWrapper : hkbModifier, IEquatable<hkbModifierWrapper?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbModifier? m_modifier { set; get; }

        public override uint Signature { get; internal set; } = 0x3697e044;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_modifier = des.ReadClassPointer<hkbModifier>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_modifier);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_modifier = xd.ReadClassPointer<hkbModifier>(xe, nameof(m_modifier));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_modifier), m_modifier);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbModifierWrapper);
        }

        public bool Equals(hkbModifierWrapper? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

