using System;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkbLookAtModifierInternalState Signature: 0xa14caba6 size: 48 flags: FLAGS_NONE

    // m_lookAtLastTargetWS m_class:  Type.TYPE_VECTOR4 Type.TYPE_VOID arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_lookAtWeight m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_isTargetInsideLimitCone m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 36 flags: FLAGS_NONE enum: 
    public partial class hkbLookAtModifierInternalState : hkReferencedObject, IEquatable<hkbLookAtModifierInternalState?>
    {
        [field: HavokValueMember]
        public Vector4 m_lookAtLastTargetWS { set; get; }
        [field: HavokValueMember]
        public float m_lookAtWeight { set; get; }
        [field: HavokValueMember]
        public bool m_isTargetInsideLimitCone { set; get; }

        public override uint Signature { get; internal set; } = 0xa14caba6;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_lookAtLastTargetWS = br.ReadVector4();
            m_lookAtWeight = br.ReadSingle();
            m_isTargetInsideLimitCone = br.ReadBoolean();
            br.Position += 11;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteVector4(m_lookAtLastTargetWS);
            bw.WriteSingle(m_lookAtWeight);
            bw.WriteBoolean(m_isTargetInsideLimitCone);
            bw.Position += 11;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_lookAtLastTargetWS = xd.ReadVector4(xe, nameof(m_lookAtLastTargetWS));
            m_lookAtWeight = xd.ReadSingle(xe, nameof(m_lookAtWeight));
            m_isTargetInsideLimitCone = xd.ReadBoolean(xe, nameof(m_isTargetInsideLimitCone));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteVector4(xe, nameof(m_lookAtLastTargetWS), m_lookAtLastTargetWS);
            xs.WriteFloat(xe, nameof(m_lookAtWeight), m_lookAtWeight);
            xs.WriteBoolean(xe, nameof(m_isTargetInsideLimitCone), m_isTargetInsideLimitCone);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbLookAtModifierInternalState);
        }

        public bool Equals(hkbLookAtModifierInternalState? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

