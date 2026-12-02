using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbStateMachine Signature: 0x816c1dcb size: 264 flags: FLAGS_NONE

    // m_eventToSendWhenStateOrTransitionChanges m_class: hkbEvent Type.TYPE_STRUCT Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_startStateChooser m_class: hkbStateChooser Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_startStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 104 flags: FLAGS_NONE enum: 
    // m_returnToPreviousStateEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 108 flags: FLAGS_NONE enum: 
    // m_randomTransitionEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_transitionToNextHigherStateEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 116 flags: FLAGS_NONE enum: 
    // m_transitionToNextLowerStateEventId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 120 flags: FLAGS_NONE enum: 
    // m_syncVariableIndex m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 124 flags: FLAGS_NONE enum: 
    // m_currentStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_wrapAroundStateId m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 132 flags: FLAGS_NONE enum: 
    // m_maxSimultaneousTransitions m_class:  Type.TYPE_INT8 Type.TYPE_VOID arrSize: 0 offset: 133 flags: FLAGS_NONE enum: 
    // m_startStateMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 134 flags: FLAGS_NONE enum: StartStateMode
    // m_selfTransitionMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 135 flags: FLAGS_NONE enum: StateMachineSelfTransitionMode
    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 136 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_states m_class: hkbStateMachineStateInfo Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 144 flags: FLAGS_NONE enum: 
    // m_wildcardTransitions m_class: hkbStateMachineTransitionInfoArray Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 160 flags: FLAGS_NONE enum: 
    // m_stateIdToIndexMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 168 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_activeTransitions m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 176 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_transitionFlags m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 192 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_wildcardTransitionFlags m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 208 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_delayedTransitions m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 224 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_timeInState m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 240 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_lastLocalTime m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 244 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_previousStateId m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 248 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nextStartStateIndexOverride m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 252 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_stateOrTransitionChanged m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 256 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_echoNextUpdate m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 257 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_sCurrentStateIndexAndEntered m_class:  Type.TYPE_UINT16 Type.TYPE_VOID arrSize: 0 offset: 258 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    public partial class hkbStateMachine : hkbGenerator, IEquatable<hkbStateMachine?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public hkbEvent m_eventToSendWhenStateOrTransitionChanges { set; get; } = new();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbStateChooser? m_startStateChooser { set; get; }
        [field: HavokValueMember]
        public int m_startStateId { set; get; }
        [field: HavokValueMember]
        public int m_returnToPreviousStateEventId { set; get; }
        [field: HavokValueMember]
        public int m_randomTransitionEventId { set; get; }
        [field: HavokValueMember]
        public int m_transitionToNextHigherStateEventId { set; get; }
        [field: HavokValueMember]
        public int m_transitionToNextLowerStateEventId { set; get; }
        [field: HavokValueMember]
        public int m_syncVariableIndex { set; get; }
        [field: HavokValueMember]
        private int m_currentStateId { set; get; }
        [field: HavokValueMember]
        public bool m_wrapAroundStateId { set; get; }
        [field: HavokValueMember]
        public sbyte m_maxSimultaneousTransitions { set; get; }
        [field: HavokValueMember]
        public sbyte m_startStateMode { set; get; }
        [field: HavokValueMember]
        public sbyte m_selfTransitionMode { set; get; }
        [field: HavokValueMember]
        private bool m_isActive { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbStateMachineStateInfo?> m_states { set; get; } = Array.Empty<hkbStateMachineStateInfo?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbStateMachineTransitionInfoArray? m_wildcardTransitions { set; get; }
        private object? m_stateIdToIndexMap { set; get; }
        private IList<object> m_activeTransitions { set; get; } = Array.Empty<object>();
        private IList<object> m_transitionFlags { set; get; } = Array.Empty<object>();
        private IList<object> m_wildcardTransitionFlags { set; get; } = Array.Empty<object>();
        private IList<object> m_delayedTransitions { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private float m_timeInState { set; get; }
        [field: HavokValueMember]
        private float m_lastLocalTime { set; get; }
        [field: HavokValueMember]
        private int m_previousStateId { set; get; }
        [field: HavokValueMember]
        private int m_nextStartStateIndexOverride { set; get; }
        [field: HavokValueMember]
        private bool m_stateOrTransitionChanged { set; get; }
        [field: HavokValueMember]
        private bool m_echoNextUpdate { set; get; }
        [field: HavokValueMember]
        private ushort m_sCurrentStateIndexAndEntered { set; get; }

        public override uint Signature { get; internal set; } = 0x816c1dcb;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_eventToSendWhenStateOrTransitionChanges.Read(des, br);
            m_startStateChooser = des.ReadClassPointer<hkbStateChooser>(br);
            m_startStateId = br.ReadInt32();
            m_returnToPreviousStateEventId = br.ReadInt32();
            m_randomTransitionEventId = br.ReadInt32();
            m_transitionToNextHigherStateEventId = br.ReadInt32();
            m_transitionToNextLowerStateEventId = br.ReadInt32();
            m_syncVariableIndex = br.ReadInt32();
            m_currentStateId = br.ReadInt32();
            m_wrapAroundStateId = br.ReadBoolean();
            m_maxSimultaneousTransitions = br.ReadSByte();
            m_startStateMode = br.ReadSByte();
            m_selfTransitionMode = br.ReadSByte();
            m_isActive = br.ReadBoolean();
            br.Position += 7;
            m_states = des.ReadClassPointerArray<hkbStateMachineStateInfo>(br);
            m_wildcardTransitions = des.ReadClassPointer<hkbStateMachineTransitionInfoArray>(br);
            des.ReadEmptyPointer(br);
            des.ReadEmptyArray(br);
            des.ReadEmptyArray(br);
            des.ReadEmptyArray(br);
            des.ReadEmptyArray(br);
            m_timeInState = br.ReadSingle();
            m_lastLocalTime = br.ReadSingle();
            m_previousStateId = br.ReadInt32();
            m_nextStartStateIndexOverride = br.ReadInt32();
            m_stateOrTransitionChanged = br.ReadBoolean();
            m_echoNextUpdate = br.ReadBoolean();
            m_sCurrentStateIndexAndEntered = br.ReadUInt16();
            br.Position += 4;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            m_eventToSendWhenStateOrTransitionChanges.Write(s, bw);
            s.WriteClassPointer(bw, m_startStateChooser);
            bw.WriteInt32(m_startStateId);
            bw.WriteInt32(m_returnToPreviousStateEventId);
            bw.WriteInt32(m_randomTransitionEventId);
            bw.WriteInt32(m_transitionToNextHigherStateEventId);
            bw.WriteInt32(m_transitionToNextLowerStateEventId);
            bw.WriteInt32(m_syncVariableIndex);
            bw.WriteInt32(m_currentStateId);
            bw.WriteBoolean(m_wrapAroundStateId);
            bw.WriteSByte(m_maxSimultaneousTransitions);
            bw.WriteSByte(m_startStateMode);
            bw.WriteSByte(m_selfTransitionMode);
            bw.WriteBoolean(m_isActive);
            bw.Position += 7;
            s.WriteClassPointerArray(bw, m_states);
            s.WriteClassPointer(bw, m_wildcardTransitions);
            s.WriteVoidPointer(bw);
            s.WriteVoidArray(bw);
            s.WriteVoidArray(bw);
            s.WriteVoidArray(bw);
            s.WriteVoidArray(bw);
            bw.WriteSingle(m_timeInState);
            bw.WriteSingle(m_lastLocalTime);
            bw.WriteInt32(m_previousStateId);
            bw.WriteInt32(m_nextStartStateIndexOverride);
            bw.WriteBoolean(m_stateOrTransitionChanged);
            bw.WriteBoolean(m_echoNextUpdate);
            bw.WriteUInt16(m_sCurrentStateIndexAndEntered);
            bw.Position += 4;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_eventToSendWhenStateOrTransitionChanges = xd.ReadClass<hkbEvent>(xe, nameof(m_eventToSendWhenStateOrTransitionChanges));
            m_startStateChooser = xd.ReadClassPointer<hkbStateChooser>(xe, nameof(m_startStateChooser));
            m_startStateId = xd.ReadInt32(xe, nameof(m_startStateId));
            m_returnToPreviousStateEventId = xd.ReadInt32(xe, nameof(m_returnToPreviousStateEventId));
            m_randomTransitionEventId = xd.ReadInt32(xe, nameof(m_randomTransitionEventId));
            m_transitionToNextHigherStateEventId = xd.ReadInt32(xe, nameof(m_transitionToNextHigherStateEventId));
            m_transitionToNextLowerStateEventId = xd.ReadInt32(xe, nameof(m_transitionToNextLowerStateEventId));
            m_syncVariableIndex = xd.ReadInt32(xe, nameof(m_syncVariableIndex));
            m_currentStateId = xd.ReadInt32(xe, nameof(m_currentStateId));
            m_wrapAroundStateId = xd.ReadBoolean(xe, nameof(m_wrapAroundStateId));
            m_maxSimultaneousTransitions = xd.ReadSByte(xe, nameof(m_maxSimultaneousTransitions));
            m_startStateMode = xd.ReadFlag<StartStateMode, sbyte>(xe, nameof(m_startStateMode));
            m_selfTransitionMode = xd.ReadFlag<StateMachineSelfTransitionMode, sbyte>(xe, nameof(m_selfTransitionMode));
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
            m_states = xd.ReadClassPointerArray<hkbStateMachineStateInfo>(xe, nameof(m_states));
            m_wildcardTransitions = xd.ReadClassPointer<hkbStateMachineTransitionInfoArray>(xe, nameof(m_wildcardTransitions));
            xd.ReadEmptyPointer(xe, nameof(m_stateIdToIndexMap));
            xd.ReadEmptyArray(xe, nameof(m_activeTransitions));
            xd.ReadEmptyArray(xe, nameof(m_transitionFlags));
            xd.ReadEmptyArray(xe, nameof(m_wildcardTransitionFlags));
            xd.ReadEmptyArray(xe, nameof(m_delayedTransitions));
            m_timeInState = xd.ReadSingle(xe, nameof(m_timeInState));
            m_lastLocalTime = xd.ReadSingle(xe, nameof(m_lastLocalTime));
            m_previousStateId = xd.ReadInt32(xe, nameof(m_previousStateId));
            m_nextStartStateIndexOverride = xd.ReadInt32(xe, nameof(m_nextStartStateIndexOverride));
            m_stateOrTransitionChanged = xd.ReadBoolean(xe, nameof(m_stateOrTransitionChanged));
            m_echoNextUpdate = xd.ReadBoolean(xe, nameof(m_echoNextUpdate));
            m_sCurrentStateIndexAndEntered = xd.ReadUInt16(xe, nameof(m_sCurrentStateIndexAndEntered));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClass<hkbEvent>(xe, nameof(m_eventToSendWhenStateOrTransitionChanges), m_eventToSendWhenStateOrTransitionChanges);
            xs.WriteClassPointer(xe, nameof(m_startStateChooser), m_startStateChooser);
            xs.WriteNumber(xe, nameof(m_startStateId), m_startStateId);
            xs.WriteNumber(xe, nameof(m_returnToPreviousStateEventId), m_returnToPreviousStateEventId);
            xs.WriteNumber(xe, nameof(m_randomTransitionEventId), m_randomTransitionEventId);
            xs.WriteNumber(xe, nameof(m_transitionToNextHigherStateEventId), m_transitionToNextHigherStateEventId);
            xs.WriteNumber(xe, nameof(m_transitionToNextLowerStateEventId), m_transitionToNextLowerStateEventId);
            xs.WriteNumber(xe, nameof(m_syncVariableIndex), m_syncVariableIndex);
            xs.WriteNumber(xe, nameof(m_currentStateId), m_currentStateId);
            xs.WriteBoolean(xe, nameof(m_wrapAroundStateId), m_wrapAroundStateId);
            xs.WriteNumber(xe, nameof(m_maxSimultaneousTransitions), m_maxSimultaneousTransitions);
            xs.WriteEnum<StartStateMode, sbyte>(xe, nameof(m_startStateMode), m_startStateMode);
            xs.WriteEnum<StateMachineSelfTransitionMode, sbyte>(xe, nameof(m_selfTransitionMode), m_selfTransitionMode);
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
            xs.WriteClassPointerArray(xe, nameof(m_states), m_states);
            xs.WriteClassPointer(xe, nameof(m_wildcardTransitions), m_wildcardTransitions);
            xs.WriteEmptyPointer(xe, nameof(m_stateIdToIndexMap));
            xs.WriteEmptyArray(xe, nameof(m_activeTransitions));
            xs.WriteEmptyArray(xe, nameof(m_transitionFlags));
            xs.WriteEmptyArray(xe, nameof(m_wildcardTransitionFlags));
            xs.WriteEmptyArray(xe, nameof(m_delayedTransitions));
            xs.WriteFloat(xe, nameof(m_timeInState), m_timeInState);
            xs.WriteFloat(xe, nameof(m_lastLocalTime), m_lastLocalTime);
            xs.WriteNumber(xe, nameof(m_previousStateId), m_previousStateId);
            xs.WriteNumber(xe, nameof(m_nextStartStateIndexOverride), m_nextStartStateIndexOverride);
            xs.WriteBoolean(xe, nameof(m_stateOrTransitionChanged), m_stateOrTransitionChanged);
            xs.WriteBoolean(xe, nameof(m_echoNextUpdate), m_echoNextUpdate);
            xs.WriteNumber(xe, nameof(m_sCurrentStateIndexAndEntered), m_sCurrentStateIndexAndEntered);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkbStateMachine);
        }

        public bool Equals(hkbStateMachine? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

