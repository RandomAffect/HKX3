using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbModifierGenerator Signature: 0x1f81fae6 size: 88 flags: FLAGS_NONE

    // m_modifier m_class: hkbModifier Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_generator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbModifierGenerator : hkbGenerator, IEquatable<hkbModifierGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbModifier? m_modifier { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_generator { set; get; }

        public override uint Signature { get; internal set; } = 0x1f81fae6;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_modifier = des.ReadClassPointer<hkbModifier>(br);
            m_generator = des.ReadClassPointer<hkbGenerator>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_modifier);
            s.WriteClassPointer(bw, m_generator);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_modifier = xd.ReadClassPointer<hkbModifier>(xe, nameof(m_modifier));
            m_generator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_generator));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_modifier), m_modifier);
            xs.WriteClassPointer(xe, nameof(m_generator), m_generator);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbModifierGenerator);
        }

        public bool Equals(hkbModifierGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

