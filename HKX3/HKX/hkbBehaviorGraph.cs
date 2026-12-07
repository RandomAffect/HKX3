using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBehaviorGraph Signature: 0xb1218f86 size: 304 flags: FLAGS_NONE

    // m_variableMode m_class:  Type.TYPE_ENUM Type.TYPE_INT8 arrSize: 0 offset: 72 flags: FLAGS_NONE enum: VariableMode
    // m_uniqueIdPool m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 80 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_idToStateMachineTemplateMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 96 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_mirroredExternalIdMap m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 104 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_pseudoRandomGenerator m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 120 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_rootGenerator m_class: hkbGenerator Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 128 flags: FLAGS_NONE enum: 
    // m_data m_class: hkbBehaviorGraphData Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 136 flags: FLAGS_NONE enum: 
    // m_rootGeneratorClone m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 144 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_activeNodes m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 152 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_activeNodeTemplateToIndexMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 160 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_activeNodesChildrenIndices m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 168 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_globalTransitionData m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 176 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_eventIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 184 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_attributeIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 192 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_variableIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 200 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_characterPropertyIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 208 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_variableValueSet m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 216 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nodeTemplateToCloneMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 224 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nodeCloneToTemplateMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 232 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_stateListenerTemplateToCloneMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 240 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nodePartitionInfo m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 248 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_numIntermediateOutputs m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 256 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_jobs m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 264 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_allPartitionMemory m_class:  Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 280 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_numStaticNodes m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 296 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_nextUniqueId m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 298 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_isActive m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 300 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_isLinked m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 301 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_updateActiveNodes m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 302 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_stateOrTransitionChanged m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 303 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbBehaviorGraph : hkbGenerator, IEquatable<hkbBehaviorGraph?>
    {
        [field: HavokValueMember]
        public sbyte m_variableMode { set; get; }
        private IList<object> m_uniqueIdPool { set; get; } = Array.Empty<object>();
        private object? m_idToStateMachineTemplateMap { set; get; }
        private IList<object> m_mirroredExternalIdMap { set; get; } = Array.Empty<object>();
        private object? m_pseudoRandomGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbGenerator? m_rootGenerator { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbBehaviorGraphData? m_data { set; get; }
        private object? m_rootGeneratorClone { set; get; }
        private object? m_activeNodes { set; get; }
        private object? m_activeNodeTemplateToIndexMap { set; get; }
        private object? m_activeNodesChildrenIndices { set; get; }
        private object? m_globalTransitionData { set; get; }
        private object? m_eventIdMap { set; get; }
        private object? m_attributeIdMap { set; get; }
        private object? m_variableIdMap { set; get; }
        private object? m_characterPropertyIdMap { set; get; }
        private object? m_variableValueSet { set; get; }
        private object? m_nodeTemplateToCloneMap { set; get; }
        private object? m_nodeCloneToTemplateMap { set; get; }
        private object? m_stateListenerTemplateToCloneMap { set; get; }
        private object? m_nodePartitionInfo { set; get; }
        [field: HavokValueMember]
        private int m_numIntermediateOutputs { set; get; }
        private IList<object> m_jobs { set; get; } = Array.Empty<object>();
        private IList<object> m_allPartitionMemory { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private short m_numStaticNodes { set; get; }
        [field: HavokValueMember]
        private short m_nextUniqueId { set; get; }
        [field: HavokValueMember]
        private bool m_isActive { set; get; }
        [field: HavokValueMember]
        private bool m_isLinked { set; get; }
        [field: HavokValueMember]
        private bool m_updateActiveNodes { set; get; }
        [field: HavokValueMember]
        private bool m_stateOrTransitionChanged { set; get; }

        /// \brief Names the contiguous ignored pointer slots that follow m_data in serialization order.
        private static readonly string[] s_ignoredPointersAfterData =
        [
            nameof(m_rootGeneratorClone),
            nameof(m_activeNodes),
            nameof(m_activeNodeTemplateToIndexMap),
            nameof(m_activeNodesChildrenIndices),
            nameof(m_globalTransitionData),
            nameof(m_eventIdMap),
            nameof(m_attributeIdMap),
            nameof(m_variableIdMap),
            nameof(m_characterPropertyIdMap),
            nameof(m_variableValueSet),
            nameof(m_nodeTemplateToCloneMap),
            nameof(m_nodeCloneToTemplateMap),
            nameof(m_stateListenerTemplateToCloneMap),
            nameof(m_nodePartitionInfo),
        ];

        /// \brief Lists the ignored slots between m_variableMode and m_rootGenerator in serialization order.
        private static readonly (string Name, bool IsArray)[] s_ignoredSlotsBeforeRootGenerator =
        [
            (nameof(m_uniqueIdPool), IsArray: true),
            (nameof(m_idToStateMachineTemplateMap), IsArray: false),
            (nameof(m_mirroredExternalIdMap), IsArray: true),
            (nameof(m_pseudoRandomGenerator), IsArray: false),
        ];

        /// \brief Names the ignored job and partition memory arrays in serialization order.
        private static readonly string[] s_ignoredJobAndPartitionArrays =
        [
            nameof(m_jobs),
            nameof(m_allPartitionMemory),
        ];

        public override uint Signature { get; internal set; } = 0xb1218f86;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_variableMode = br.ReadSByte();
            br.Position += 7;
            des.ReadIgnoredSlots(br, s_ignoredSlotsBeforeRootGenerator);
            m_rootGenerator = des.ReadClassPointer<hkbGenerator>(br);
            m_data = des.ReadClassPointer<hkbBehaviorGraphData>(br);
            foreach (var _ in s_ignoredPointersAfterData)
                des.ReadEmptyPointer(br);
            m_numIntermediateOutputs = br.ReadInt32();
            br.Position += 4;
            foreach (var _ in s_ignoredJobAndPartitionArrays)
                des.ReadEmptyArray(br);
            m_numStaticNodes = br.ReadInt16();
            m_nextUniqueId = br.ReadInt16();
            m_isActive = br.ReadBoolean();
            m_isLinked = br.ReadBoolean();
            m_updateActiveNodes = br.ReadBoolean();
            m_stateOrTransitionChanged = br.ReadBoolean();
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSByte(m_variableMode);
            bw.Position += 7;
            s.WriteIgnoredSlots(bw, s_ignoredSlotsBeforeRootGenerator);
            s.WriteClassPointer(bw, m_rootGenerator);
            s.WriteClassPointer(bw, m_data);
            foreach (var _ in s_ignoredPointersAfterData)
                s.WriteVoidPointer(bw);
            bw.WriteInt32(m_numIntermediateOutputs);
            bw.Position += 4;
            foreach (var _ in s_ignoredJobAndPartitionArrays)
                s.WriteVoidArray(bw);
            bw.WriteInt16(m_numStaticNodes);
            bw.WriteInt16(m_nextUniqueId);
            bw.WriteBoolean(m_isActive);
            bw.WriteBoolean(m_isLinked);
            bw.WriteBoolean(m_updateActiveNodes);
            bw.WriteBoolean(m_stateOrTransitionChanged);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_variableMode = xd.ReadFlag<VariableMode, sbyte>(xe, nameof(m_variableMode));
            xd.ReadIgnoredSlots(xe, s_ignoredSlotsBeforeRootGenerator);
            m_rootGenerator = xd.ReadClassPointer<hkbGenerator>(xe, nameof(m_rootGenerator));
            m_data = xd.ReadClassPointer<hkbBehaviorGraphData>(xe, nameof(m_data));
            foreach (var name in s_ignoredPointersAfterData)
                xd.ReadEmptyPointer(xe, name);
            m_numIntermediateOutputs = xd.ReadInt32(xe, nameof(m_numIntermediateOutputs));
            foreach (var name in s_ignoredJobAndPartitionArrays)
                xd.ReadEmptyArray(xe, name);
            m_numStaticNodes = xd.ReadInt16(xe, nameof(m_numStaticNodes));
            m_nextUniqueId = xd.ReadInt16(xe, nameof(m_nextUniqueId));
            m_isActive = xd.ReadBoolean(xe, nameof(m_isActive));
            m_isLinked = xd.ReadBoolean(xe, nameof(m_isLinked));
            m_updateActiveNodes = xd.ReadBoolean(xe, nameof(m_updateActiveNodes));
            m_stateOrTransitionChanged = xd.ReadBoolean(xe, nameof(m_stateOrTransitionChanged));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteEnum<VariableMode, sbyte>(xe, nameof(m_variableMode), m_variableMode);
            xs.WriteIgnoredSlots(xe, s_ignoredSlotsBeforeRootGenerator);
            xs.WriteClassPointer(xe, nameof(m_rootGenerator), m_rootGenerator);
            xs.WriteClassPointer(xe, nameof(m_data), m_data);
            foreach (var name in s_ignoredPointersAfterData)
                xs.WriteEmptyPointer(xe, name);
            xs.WriteNumber(xe, nameof(m_numIntermediateOutputs), m_numIntermediateOutputs);
            foreach (var name in s_ignoredJobAndPartitionArrays)
                xs.WriteEmptyArray(xe, name);
            xs.WriteNumber(xe, nameof(m_numStaticNodes), m_numStaticNodes);
            xs.WriteNumber(xe, nameof(m_nextUniqueId), m_nextUniqueId);
            xs.WriteBoolean(xe, nameof(m_isActive), m_isActive);
            xs.WriteBoolean(xe, nameof(m_isLinked), m_isLinked);
            xs.WriteBoolean(xe, nameof(m_updateActiveNodes), m_updateActiveNodes);
            xs.WriteBoolean(xe, nameof(m_stateOrTransitionChanged), m_stateOrTransitionChanged);
        }

        public bool Equals(hkbBehaviorGraph? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

