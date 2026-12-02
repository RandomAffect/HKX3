using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbHandIkControlsModifier Signature: 0x9f0488bb size: 96 flags: FLAGS_NONE

    // m_hands m_class: hkbHandIkControlsModifierHand Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    public partial class hkbHandIkControlsModifier : hkbModifier, IEquatable<hkbHandIkControlsModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbHandIkControlsModifierHand> m_hands { set; get; } = Array.Empty<hkbHandIkControlsModifierHand>();

        public override uint Signature { get; internal set; } = 0x9f0488bb;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_hands = des.ReadClassArray<hkbHandIkControlsModifierHand>(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_hands, nameof(m_hands));
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_hands = xd.ReadClassArray<hkbHandIkControlsModifierHand>(xe, nameof(m_hands));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_hands), m_hands);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbHandIkControlsModifier);
        }

        public bool Equals(hkbHandIkControlsModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

