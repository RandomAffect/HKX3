using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;

namespace HKX3
{
    // hkaSkeletonMapperData Signature: 0x95687ea0 size: 128 flags: FLAGS_NONE

    // m_skeletonA m_class: hkaSkeleton Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 0 flags: FLAGS_NONE enum: 
    // m_skeletonB m_class: hkaSkeleton Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 8 flags: FLAGS_NONE enum: 
    // m_simpleMappings m_class: hkaSkeletonMapperDataSimpleMapping Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_chainMappings m_class: hkaSkeletonMapperDataChainMapping Type.TYPE_ARRAY Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_unmappedBones m_class:  Type.TYPE_ARRAY Type.TYPE_INT16 arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_extractedMotionMapping m_class:  Type.TYPE_QSTRANSFORM Type.TYPE_VOID arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_keepUnmappedLocal m_class:  Type.TYPE_BOOL Type.TYPE_VOID arrSize: 0 offset: 112 flags: FLAGS_NONE enum: 
    // m_mappingType m_class:  Type.TYPE_ENUM Type.TYPE_INT32 arrSize: 0 offset: 116 flags: FLAGS_NONE enum: MappingType
    internal partial class hkaSkeletonMapperData : IHavokObject, IEquatable<hkaSkeletonMapperData?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeleton? m_skeletonA { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeleton? m_skeletonB { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaSkeletonMapperDataSimpleMapping> m_simpleMappings { set; get; } = Array.Empty<hkaSkeletonMapperDataSimpleMapping>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Inline)]
        [field: HavokValueMember]
        public IList<hkaSkeletonMapperDataChainMapping> m_chainMappings { set; get; } = Array.Empty<hkaSkeletonMapperDataChainMapping>();
        [field: HavokValueMember]
        public IList<short> m_unmappedBones { set; get; } = Array.Empty<short>();
        [field: HavokValueMember(HavokValueProjection.Matrix3)]
        public Matrix4x4 m_extractedMotionMapping { set; get; }
        [field: HavokValueMember]
        public bool m_keepUnmappedLocal { set; get; }
        [field: HavokValueMember]
        public int m_mappingType { set; get; }

        public virtual uint Signature { get; internal set; } = 0x95687ea0;

        uint IHavokObject.Signature { get => Signature; set => Signature = value; }
        void IHavokObject.Read(PackFileDeserializer des, BinaryReaderEx br) => Read(des, br);
        void IHavokObject.Write(PackFileSerializer s, BinaryWriterEx bw) => Write(s, bw);
        void IHavokObject.ReadXML(XMLDeserializer xd, XElement xe) => ReadXML(xd, xe);
        void IHavokObject.WriteXML(XMLSerializer xs, XElement xe) => WriteXML(xs, xe);

        internal virtual void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            m_skeletonA = des.ReadClassPointer<hkaSkeleton>(br);
            m_skeletonB = des.ReadClassPointer<hkaSkeleton>(br);
            m_simpleMappings = des.ReadClassArray<hkaSkeletonMapperDataSimpleMapping>(br, nameof(m_simpleMappings));
            m_chainMappings = des.ReadClassArray<hkaSkeletonMapperDataChainMapping>(br, nameof(m_chainMappings));
            m_unmappedBones = des.ReadInt16Array(br);
            m_extractedMotionMapping = des.ReadExtractedMotionMapping(br);
            m_keepUnmappedLocal = br.ReadBoolean();
            br.Position += 3;
            m_mappingType = br.ReadInt32();
            br.Position += 8;
        }

        internal virtual void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            s.WriteClassPointer(bw, m_skeletonA);
            s.WriteClassPointer(bw, m_skeletonB);
            s.WriteClassArray(bw, m_simpleMappings, nameof(m_simpleMappings));
            s.WriteClassArray(bw, m_chainMappings, nameof(m_chainMappings));
            s.WriteInt16Array(bw, m_unmappedBones);
            s.WriteQSTransform(bw, m_extractedMotionMapping);
            bw.WriteBoolean(m_keepUnmappedLocal);
            bw.Position += 3;
            bw.WriteInt32(m_mappingType);
            bw.Position += 8;
        }

        internal virtual void ReadXML(XMLDeserializer xd, XElement xe)
        {
            m_skeletonA = xd.ReadClassPointer<hkaSkeleton>(xe, nameof(m_skeletonA));
            m_skeletonB = xd.ReadClassPointer<hkaSkeleton>(xe, nameof(m_skeletonB));
            m_simpleMappings = xd.ReadClassArray<hkaSkeletonMapperDataSimpleMapping>(xe, nameof(m_simpleMappings));
            m_chainMappings = xd.ReadClassArray<hkaSkeletonMapperDataChainMapping>(xe, nameof(m_chainMappings));
            m_unmappedBones = xd.ReadInt16Array(xe, nameof(m_unmappedBones));
            m_extractedMotionMapping = xd.ReadQSTransform(xe, nameof(m_extractedMotionMapping));
            m_keepUnmappedLocal = xd.ReadBoolean(xe, nameof(m_keepUnmappedLocal));
            m_mappingType = xd.ReadFlag<MappingType, int>(xe, nameof(m_mappingType));
        }

        internal virtual void WriteXML(XMLSerializer xs, XElement xe)
        {
            xs.WriteClassPointer(xe, nameof(m_skeletonA), m_skeletonA);
            xs.WriteClassPointer(xe, nameof(m_skeletonB), m_skeletonB);
            xs.WriteClassArray(xe, nameof(m_simpleMappings), m_simpleMappings);
            xs.WriteClassArray(xe, nameof(m_chainMappings), m_chainMappings);
            xs.WriteNumberArray(xe, nameof(m_unmappedBones), m_unmappedBones);
            xs.WriteQSTransform(xe, nameof(m_extractedMotionMapping), m_extractedMotionMapping);
            xs.WriteBoolean(xe, nameof(m_keepUnmappedLocal), m_keepUnmappedLocal);
            xs.WriteEnum<MappingType, int>(xe, nameof(m_mappingType), m_mappingType);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as hkaSkeletonMapperData);
        }

        public bool Equals(hkaSkeletonMapperData? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }

        public override int GetHashCode()
        {
            return HavokValueEquality.GetHashCode(this);
        }
    }
}

