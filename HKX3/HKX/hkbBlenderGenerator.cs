using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbBlenderGenerator Signature: 0x22df7147 size: 160 flags: FLAGS_NONE

    // m_referencePoseWeightThreshold m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 72 flags: FLAGS_NONE enum: 
    // m_blendParameter m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 76 flags: FLAGS_NONE enum: 
    // m_minCyclicBlendParameter m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 80 flags: FLAGS_NONE enum: 
    // m_maxCyclicBlendParameter m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 84 flags: FLAGS_NONE enum: 
    // m_indexOfSyncMasterChild m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 88 flags: FLAGS_NONE enum: 
    // m_flags m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 90 flags: FLAGS_NONE enum: 
    // m_subtractLastChild m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 92 flags: FLAGS_NONE enum: 
    // m_children m_class: hkbBlenderGeneratorChild Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 96 flags: FLAGS_NONE enum: 
    // m_childrenInternalStates m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 112 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_sortedChildren m_class:  Type.TYPE_ARRAY Type.TYPE_VOID arrSize: 0 offset: 128 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_endIntervalWeight m_class:  Type.TYPE_REAL Type.TYPE_VOID arrSize: 0 offset: 144 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_numActiveChildren m_class:  Type.TYPE_INT32 Type.TYPE_VOID arrSize: 0 offset: 148 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_beginIntervalIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 152 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_endIntervalIndex m_class:  Type.TYPE_INT16 Type.TYPE_VOID arrSize: 0 offset: 154 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_initSync m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 156 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_doSubtractiveBlend m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 157 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbBlenderGenerator : hkbGenerator, IEquatable<hkbBlenderGenerator?>
    {
        [field: HavokValueMember]
        public float m_referencePoseWeightThreshold { set; get; }
        [field: HavokValueMember]
        public float m_blendParameter { set; get; }
        [field: HavokValueMember]
        public float m_minCyclicBlendParameter { set; get; }
        [field: HavokValueMember]
        public float m_maxCyclicBlendParameter { set; get; }
        [field: HavokValueMember]
        public short m_indexOfSyncMasterChild { set; get; }
        [field: HavokValueMember]
        public short m_flags { set; get; }
        [field: HavokValueMember]
        public bool m_subtractLastChild { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkbBlenderGeneratorChild?> m_children { set; get; } = Array.Empty<hkbBlenderGeneratorChild?>();
        private IList<object> m_childrenInternalStates { set; get; } = Array.Empty<object>();
        private IList<object> m_sortedChildren { set; get; } = Array.Empty<object>();
        [field: HavokValueMember]
        private float m_endIntervalWeight { set; get; }
        [field: HavokValueMember]
        private int m_numActiveChildren { set; get; }
        [field: HavokValueMember]
        private short m_beginIntervalIndex { set; get; }
        [field: HavokValueMember]
        private short m_endIntervalIndex { set; get; }
        [field: HavokValueMember]
        private bool m_initSync { set; get; }
        [field: HavokValueMember]
        private bool m_doSubtractiveBlend { set; get; }

        /// \brief Names the ignored array slots starting at m_childrenInternalStates in serialization order.
        private static readonly string[] s_ignoredChildStateArrays =
        [
            nameof(m_childrenInternalStates),
            nameof(m_sortedChildren),
        ];

        public override uint Signature { get; internal set; } = 0x22df7147;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_referencePoseWeightThreshold = br.ReadSingle();
            m_blendParameter = br.ReadSingle();
            m_minCyclicBlendParameter = br.ReadSingle();
            m_maxCyclicBlendParameter = br.ReadSingle();
            m_indexOfSyncMasterChild = br.ReadInt16();
            m_flags = br.ReadInt16();
            m_subtractLastChild = br.ReadBoolean();
            br.Position += 3;
            m_children = des.ReadClassPointerArray<hkbBlenderGeneratorChild>(br);
            foreach (var _ in s_ignoredChildStateArrays)
                des.ReadEmptyArray(br);
            m_endIntervalWeight = br.ReadSingle();
            m_numActiveChildren = br.ReadInt32();
            m_beginIntervalIndex = br.ReadInt16();
            m_endIntervalIndex = br.ReadInt16();
            m_initSync = br.ReadBoolean();
            m_doSubtractiveBlend = br.ReadBoolean();
            br.Position += 2;
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            bw.WriteSingle(m_referencePoseWeightThreshold);
            bw.WriteSingle(m_blendParameter);
            bw.WriteSingle(m_minCyclicBlendParameter);
            bw.WriteSingle(m_maxCyclicBlendParameter);
            bw.WriteInt16(m_indexOfSyncMasterChild);
            bw.WriteInt16(m_flags);
            bw.WriteBoolean(m_subtractLastChild);
            bw.Position += 3;
            s.WriteClassPointerArray(bw, m_children);
            foreach (var _ in s_ignoredChildStateArrays)
                s.WriteVoidArray(bw);
            bw.WriteSingle(m_endIntervalWeight);
            bw.WriteInt32(m_numActiveChildren);
            bw.WriteInt16(m_beginIntervalIndex);
            bw.WriteInt16(m_endIntervalIndex);
            bw.WriteBoolean(m_initSync);
            bw.WriteBoolean(m_doSubtractiveBlend);
            bw.Position += 2;
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_referencePoseWeightThreshold = xd.ReadSingle(xe, nameof(m_referencePoseWeightThreshold));
            m_blendParameter = xd.ReadSingle(xe, nameof(m_blendParameter));
            m_minCyclicBlendParameter = xd.ReadSingle(xe, nameof(m_minCyclicBlendParameter));
            m_maxCyclicBlendParameter = xd.ReadSingle(xe, nameof(m_maxCyclicBlendParameter));
            m_indexOfSyncMasterChild = xd.ReadInt16(xe, nameof(m_indexOfSyncMasterChild));
            m_flags = xd.ReadInt16(xe, nameof(m_flags));
            m_subtractLastChild = xd.ReadBoolean(xe, nameof(m_subtractLastChild));
            m_children = xd.ReadClassPointerArray<hkbBlenderGeneratorChild>(xe, nameof(m_children));
            foreach (var name in s_ignoredChildStateArrays)
                xd.ReadEmptyArray(xe, name);
            m_endIntervalWeight = xd.ReadSingle(xe, nameof(m_endIntervalWeight));
            m_numActiveChildren = xd.ReadInt32(xe, nameof(m_numActiveChildren));
            m_beginIntervalIndex = xd.ReadInt16(xe, nameof(m_beginIntervalIndex));
            m_endIntervalIndex = xd.ReadInt16(xe, nameof(m_endIntervalIndex));
            m_initSync = xd.ReadBoolean(xe, nameof(m_initSync));
            m_doSubtractiveBlend = xd.ReadBoolean(xe, nameof(m_doSubtractiveBlend));
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteFloat(xe, nameof(m_referencePoseWeightThreshold), m_referencePoseWeightThreshold);
            xs.WriteFloat(xe, nameof(m_blendParameter), m_blendParameter);
            xs.WriteFloat(xe, nameof(m_minCyclicBlendParameter), m_minCyclicBlendParameter);
            xs.WriteFloat(xe, nameof(m_maxCyclicBlendParameter), m_maxCyclicBlendParameter);
            xs.WriteNumber(xe, nameof(m_indexOfSyncMasterChild), m_indexOfSyncMasterChild);
            xs.WriteNumber(xe, nameof(m_flags), m_flags);
            xs.WriteBoolean(xe, nameof(m_subtractLastChild), m_subtractLastChild);
            xs.WriteClassPointerArray(xe, nameof(m_children), m_children);
            foreach (var name in s_ignoredChildStateArrays)
                xs.WriteEmptyArray(xe, name);
            xs.WriteFloat(xe, nameof(m_endIntervalWeight), m_endIntervalWeight);
            xs.WriteNumber(xe, nameof(m_numActiveChildren), m_numActiveChildren);
            xs.WriteNumber(xe, nameof(m_beginIntervalIndex), m_beginIntervalIndex);
            xs.WriteNumber(xe, nameof(m_endIntervalIndex), m_endIntervalIndex);
            xs.WriteBoolean(xe, nameof(m_initSync), m_initSync);
            xs.WriteBoolean(xe, nameof(m_doSubtractiveBlend), m_doSubtractiveBlend);
        }

        public bool Equals(hkbBlenderGenerator? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

