using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbHandIkModifier Signature: 0xef8bc2f7 size: 120 flags: FLAGS_NONE

    // m_hands m_class: hkbHandIkModifierHand Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_fadeInOutCurve m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 96 flags: FLAGS_NONE enum: BlendCurve
    // m_internalHandData m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbHandIkModifier : hkbModifier, IEquatable<hkbHandIkModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbHandIkModifierHand> m_hands { set; get; } = Array.Empty<hkbHandIkModifierHand>();
        [field: HavokValueMember]
        public sbyte m_fadeInOutCurve { set; get; }
        private IList<object> m_internalHandData { set; get; } = Array.Empty<object>();

        public override uint Signature { get; internal set; } = 0xef8bc2f7;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_hands = des.ReadClassArray<hkbHandIkModifierHand>(br);
            m_fadeInOutCurve = br.ReadSByte();
            br.Position += 7;
            des.ReadEmptyArray(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassArray(bw, m_hands, nameof(m_hands));
            bw.WriteSByte(m_fadeInOutCurve);
            bw.Position += 7;
            s.WriteVoidArray(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_hands = xd.ReadClassArray<hkbHandIkModifierHand>(xe, nameof(m_hands));
            m_fadeInOutCurve = xd.ReadFlag<BlendCurve, sbyte>(xe, nameof(m_fadeInOutCurve));
            xd.ReadEmptyArray(xe, nameof(m_internalHandData));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassArray(xe, nameof(m_hands), m_hands);
            xs.WriteEnum<BlendCurve, sbyte>(xe, nameof(m_fadeInOutCurve), m_fadeInOutCurve);
            xs.WriteEmptyArray(xe, nameof(m_internalHandData));
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbHandIkModifier);
        }

        public bool Equals(hkbHandIkModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

