using System;
using System.Xml.Linq;

namespace HKX3
{
    // BSCyclicBlendTransitionGenerator Signature: 0x5119eb06 size: 176 flags: FLAGS_NONE

    // m_pBlenderGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: ALIGN_16|FLAGS_NONE enum: 
    // m_EventToFreezeBlendValue m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_EventToCrossBlend m_class: hkbEventProperty Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_fBlendParameter m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    // m_fTransitionDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 124 flags: FLAGS_NONE enum: 
    // m_eBlendCurve m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 128 flags: FLAGS_NONE enum: BlendCurve
    // m_pTransitionBlenderGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 144 flags: SERIALIZE_IGNORED|ALIGN_16|FLAGS_NONE enum: 
    // m_pTransitionEffect m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 160 flags: SERIALIZE_IGNORED|ALIGN_16|FLAGS_NONE enum: 
    // m_currentMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 168 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class BSCyclicBlendTransitionGenerator : hkbGenerator, IEquatable<BSCyclicBlendTransitionGenerator?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_pBlenderGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_EventToFreezeBlendValue { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEventProperty m_EventToCrossBlend { set; get; } = new();
        [field: HavokValueMember]
        public float m_fBlendParameter { set; get; }
        [field: HavokValueMember]
        public float m_fTransitionDuration { set; get; }
        [field: HavokValueMember]
        public sbyte m_eBlendCurve { set; get; }
        private object? m_pTransitionBlenderGenerator { set; get; }
        private object? m_pTransitionEffect { set; get; }
        [field: HavokValueMember]
        private sbyte m_currentMode { set; get; }

        public override uint Signature { get; internal set; } = 0x5119eb06;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            br.Position += 8;
            m_pBlenderGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_EventToFreezeBlendValue.Read(des, br);
            m_EventToCrossBlend.Read(des, br);
            m_fBlendParameter = br.ReadSingle();
            m_fTransitionDuration = br.ReadSingle();
            m_eBlendCurve = br.ReadSByte();
            br.Position += 15;
            des.ReadEmptyPointer(br);
            br.Position += 8;
            des.ReadEmptyPointer(br);
            m_currentMode = br.ReadSByte();
            br.Position += 7;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.Position += 8;
            s.WriteClassPointer(bw, m_pBlenderGenerator);
            m_EventToFreezeBlendValue.Write(s, bw);
            m_EventToCrossBlend.Write(s, bw);
            bw.WriteSingle(m_fBlendParameter);
            bw.WriteSingle(m_fTransitionDuration);
            bw.WriteSByte(m_eBlendCurve);
            bw.Position += 15;
            s.WriteVoidPointer(bw);
            bw.Position += 8;
            s.WriteVoidPointer(bw);
            bw.WriteSByte(m_currentMode);
            bw.Position += 7;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_pBlenderGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_pBlenderGenerator));
            m_EventToFreezeBlendValue = xd.ReadClass<hkbEventProperty>(xe, nameof(m_EventToFreezeBlendValue));
            m_EventToCrossBlend = xd.ReadClass<hkbEventProperty>(xe, nameof(m_EventToCrossBlend));
            m_fBlendParameter = xd.ReadSingle(xe, nameof(m_fBlendParameter));
            m_fTransitionDuration = xd.ReadSingle(xe, nameof(m_fTransitionDuration));
            m_eBlendCurve = xd.ReadFlag<BlendCurve, sbyte>(xe, nameof(m_eBlendCurve));
            xd.ReadEmptyPointer(xe, nameof(m_pTransitionBlenderGenerator));
            xd.ReadEmptyPointer(xe, nameof(m_pTransitionEffect));
            m_currentMode = xd.ReadSByte(xe, nameof(m_currentMode));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_pBlenderGenerator), m_pBlenderGenerator);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_EventToFreezeBlendValue), m_EventToFreezeBlendValue);
            xs.WriteClass<hkbEventProperty>(xe, nameof(m_EventToCrossBlend), m_EventToCrossBlend);
            xs.WriteFloat(xe, nameof(m_fBlendParameter), m_fBlendParameter);
            xs.WriteFloat(xe, nameof(m_fTransitionDuration), m_fTransitionDuration);
            xs.WriteEnum<BlendCurve, sbyte>(xe, nameof(m_eBlendCurve), m_eBlendCurve);
            xs.WriteEmptyPointer(xe, nameof(m_pTransitionBlenderGenerator));
            xs.WriteEmptyPointer(xe, nameof(m_pTransitionEffect));
            xs.WriteNumber(xe, nameof(m_currentMode), m_currentMode);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as BSCyclicBlendTransitionGenerator);
        }

        public bool Equals(BSCyclicBlendTransitionGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

