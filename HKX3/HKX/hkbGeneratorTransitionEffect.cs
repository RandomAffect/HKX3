using System;
using System.Xml.Linq;

namespace HKX3
{
    // hkbGeneratorTransitionEffect Signature: 0x5f771b12 size: 144 flags: FLAGS_NONE

    // m_transitionGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_blendInDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_blendOutDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    // m_syncToGeneratorStartTime m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_fromGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_toGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_timeInTransition m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 120 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_duration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 124 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_effectiveBlendInDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_effectiveBlendOutDuration m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 132 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_toGeneratorState m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 136 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_echoTransitionGenerator m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 137 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_echoToGenerator m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 138 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_justActivated m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 139 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_updateActiveNodes m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 140 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_stage m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 141 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbGeneratorTransitionEffect : hkbTransitionEffect, IEquatable<hkbGeneratorTransitionEffect?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_transitionGenerator { set; get; }
        [field: HavokValueMember]
        public float m_blendInDuration { set; get; }
        [field: HavokValueMember]
        public float m_blendOutDuration { set; get; }
        [field: HavokValueMember]
        public bool m_syncToGeneratorStartTime { set; get; }
        private object? m_fromGenerator { set; get; }
        private object? m_toGenerator { set; get; }
        [field: HavokValueMember]
        private float m_timeInTransition { set; get; }
        [field: HavokValueMember]
        private float m_duration { set; get; }
        [field: HavokValueMember]
        private float m_effectiveBlendInDuration { set; get; }
        [field: HavokValueMember]
        private float m_effectiveBlendOutDuration { set; get; }
        [field: HavokValueMember]
        private sbyte m_toGeneratorState { set; get; }
        [field: HavokValueMember]
        private bool m_echoTransitionGenerator { set; get; }
        [field: HavokValueMember]
        private bool m_echoToGenerator { set; get; }
        [field: HavokValueMember]
        private bool m_justActivated { set; get; }
        [field: HavokValueMember]
        private bool m_updateActiveNodes { set; get; }
        [field: HavokValueMember]
        private sbyte m_stage { set; get; }

        /// \brief Names the ignored pointer slots starting at m_fromGenerator in serialization order.
        private static readonly string[] s_ignoredGeneratorPointers =
        [
            nameof(m_fromGenerator),
            nameof(m_toGenerator),
        ];

        public override uint Signature { get; internal set; } = 0x5f771b12;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_transitionGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_blendInDuration = br.ReadSingle();
            m_blendOutDuration = br.ReadSingle();
            m_syncToGeneratorStartTime = br.ReadBoolean();
            br.Position += 7;
            foreach (var _ in s_ignoredGeneratorPointers)
                des.ReadEmptyPointer(br);
            m_timeInTransition = br.ReadSingle();
            m_duration = br.ReadSingle();
            m_effectiveBlendInDuration = br.ReadSingle();
            m_effectiveBlendOutDuration = br.ReadSingle();
            m_toGeneratorState = br.ReadSByte();
            m_echoTransitionGenerator = br.ReadBoolean();
            m_echoToGenerator = br.ReadBoolean();
            m_justActivated = br.ReadBoolean();
            m_updateActiveNodes = br.ReadBoolean();
            m_stage = br.ReadSByte();
            br.Position += 2;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointer(bw, m_transitionGenerator);
            bw.WriteSingle(m_blendInDuration);
            bw.WriteSingle(m_blendOutDuration);
            bw.WriteBoolean(m_syncToGeneratorStartTime);
            bw.Position += 7;
            foreach (var _ in s_ignoredGeneratorPointers)
                s.WriteVoidPointer(bw);
            bw.WriteSingle(m_timeInTransition);
            bw.WriteSingle(m_duration);
            bw.WriteSingle(m_effectiveBlendInDuration);
            bw.WriteSingle(m_effectiveBlendOutDuration);
            bw.WriteSByte(m_toGeneratorState);
            bw.WriteBoolean(m_echoTransitionGenerator);
            bw.WriteBoolean(m_echoToGenerator);
            bw.WriteBoolean(m_justActivated);
            bw.WriteBoolean(m_updateActiveNodes);
            bw.WriteSByte(m_stage);
            bw.Position += 2;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_transitionGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_transitionGenerator));
            m_blendInDuration = xd.ReadSingle(xe, nameof(m_blendInDuration));
            m_blendOutDuration = xd.ReadSingle(xe, nameof(m_blendOutDuration));
            m_syncToGeneratorStartTime = xd.ReadBoolean(xe, nameof(m_syncToGeneratorStartTime));
            foreach (var name in s_ignoredGeneratorPointers)
                xd.ReadEmptyPointer(xe, name);
            m_timeInTransition = xd.ReadSingle(xe, nameof(m_timeInTransition));
            m_duration = xd.ReadSingle(xe, nameof(m_duration));
            m_effectiveBlendInDuration = xd.ReadSingle(xe, nameof(m_effectiveBlendInDuration));
            m_effectiveBlendOutDuration = xd.ReadSingle(xe, nameof(m_effectiveBlendOutDuration));
            m_toGeneratorState = xd.ReadSByte(xe, nameof(m_toGeneratorState));
            m_echoTransitionGenerator = xd.ReadBoolean(xe, nameof(m_echoTransitionGenerator));
            m_echoToGenerator = xd.ReadBoolean(xe, nameof(m_echoToGenerator));
            m_justActivated = xd.ReadBoolean(xe, nameof(m_justActivated));
            m_updateActiveNodes = xd.ReadBoolean(xe, nameof(m_updateActiveNodes));
            m_stage = xd.ReadSByte(xe, nameof(m_stage));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointer(xe, nameof(m_transitionGenerator), m_transitionGenerator);
            xs.WriteFloat(xe, nameof(m_blendInDuration), m_blendInDuration);
            xs.WriteFloat(xe, nameof(m_blendOutDuration), m_blendOutDuration);
            xs.WriteBoolean(xe, nameof(m_syncToGeneratorStartTime), m_syncToGeneratorStartTime);
            foreach (var name in s_ignoredGeneratorPointers)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteFloat(xe, nameof(m_timeInTransition), m_timeInTransition);
            xs.WriteFloat(xe, nameof(m_duration), m_duration);
            xs.WriteFloat(xe, nameof(m_effectiveBlendInDuration), m_effectiveBlendInDuration);
            xs.WriteFloat(xe, nameof(m_effectiveBlendOutDuration), m_effectiveBlendOutDuration);
            xs.WriteNumber(xe, nameof(m_toGeneratorState), m_toGeneratorState);
            xs.WriteBoolean(xe, nameof(m_echoTransitionGenerator), m_echoTransitionGenerator);
            xs.WriteBoolean(xe, nameof(m_echoToGenerator), m_echoToGenerator);
            xs.WriteBoolean(xe, nameof(m_justActivated), m_justActivated);
            xs.WriteBoolean(xe, nameof(m_updateActiveNodes), m_updateActiveNodes);
            xs.WriteNumber(xe, nameof(m_stage), m_stage);
        }

        public bool Equals(hkbGeneratorTransitionEffect? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

