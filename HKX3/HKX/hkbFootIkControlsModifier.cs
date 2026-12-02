using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbFootIkControlsModifier Signature: 0xe5b6f544 size: 176 flags: FLAGS_NONE

    // m_controlData m_class: hkbFootIkControlData Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_legs m_class: hkbFootIkControlsModifierLeg Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    // m_errorOutTranslation m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    // m_alignWithGroundRotation m_class:  Type.TYPE_QUATERNION Type.TYPE_VOID arrSize: 0 offset: 160 flags: FLAGS_NONE enum: 
    public partial class hkbFootIkControlsModifier : hkbModifier, IEquatable<hkbFootIkControlsModifier?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbFootIkControlData m_controlData { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkbFootIkControlsModifierLeg> m_legs { set; get; } = Array.Empty<hkbFootIkControlsModifierLeg>();
        [field: HavokValueMember]
        public Vector4 m_errorOutTranslation { set; get; }
        [field: HavokValueMember]
        public Quaternion m_alignWithGroundRotation { set; get; }

        public override uint Signature { get; internal set; } = 0xe5b6f544;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_controlData.Read(des, br);
            m_legs = des.ReadClassArray<hkbFootIkControlsModifierLeg>(br);
            m_errorOutTranslation = br.ReadVector4();
            m_alignWithGroundRotation = des.ReadQuaternion(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_controlData.Write(s, bw);
            s.WriteClassArray(bw, m_legs, nameof(m_legs));
            bw.WriteVector4(m_errorOutTranslation);
            s.WriteQuaternion(bw, m_alignWithGroundRotation);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_controlData = xd.ReadClass<hkbFootIkControlData>(xe, nameof(m_controlData));
            m_legs = xd.ReadClassArray<hkbFootIkControlsModifierLeg>(xe, nameof(m_legs));
            m_errorOutTranslation = xd.ReadVector4(xe, nameof(m_errorOutTranslation));
            m_alignWithGroundRotation = xd.ReadQuaternion(xe, nameof(m_alignWithGroundRotation));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkbFootIkControlData>(xe, nameof(m_controlData), m_controlData);
            xs.WriteClassArray(xe, nameof(m_legs), m_legs);
            xs.WriteVector4(xe, nameof(m_errorOutTranslation), m_errorOutTranslation);
            xs.WriteQuaternion(xe, nameof(m_alignWithGroundRotation), m_alignWithGroundRotation);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbFootIkControlsModifier);
        }

        public bool Equals(hkbFootIkControlsModifier? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

