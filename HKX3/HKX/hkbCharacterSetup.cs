using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace HKX3
{
    // hkbCharacterSetup Signature: 0xe5a2a413 size: 88 flags: FLAGS_NONE

    // m_retargetingSkeletonMappers m_class: hkaSkeletonMapper Type.TYPE_ARRAY Type.TYPE_POINTER arrSize: 0 offset: 16 flags: FLAGS_NONE enum: 
    // m_animationSkeleton m_class: hkaSkeleton Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 32 flags: FLAGS_NONE enum: 
    // m_ragdollToAnimationSkeletonMapper m_class: hkaSkeletonMapper Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 40 flags: FLAGS_NONE enum: 
    // m_animationToRagdollSkeletonMapper m_class: hkaSkeletonMapper Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 48 flags: FLAGS_NONE enum: 
    // m_animationBindingSet m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 56 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_data m_class: hkbCharacterData Type.TYPE_POINTER Type.TYPE_STRUCT arrSize: 0 offset: 64 flags: FLAGS_NONE enum: 
    // m_mirroredSkeleton m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 72 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    // m_characterPropertyIdMap m_class:  Type.TYPE_POINTER Type.TYPE_VOID arrSize: 0 offset: 80 flags: SERIALIZE_IGNORED|FLAGS_NONE enum: 
    internal partial class hkbCharacterSetup : hkReferencedObject, IEquatable<hkbCharacterSetup?>
    {
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public IList<hkaSkeletonMapper?> m_retargetingSkeletonMappers { set; get; } = Array.Empty<hkaSkeletonMapper?>();
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeleton? m_animationSkeleton { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeletonMapper? m_ragdollToAnimationSkeletonMapper { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkaSkeletonMapper? m_animationToRagdollSkeletonMapper { set; get; }
        private object? m_animationBindingSet { set; get; }
        [field: HKXBinaryMember(HKXBinaryMemberKind.Pointer)]
        [field: HavokValueMember]
        public hkbCharacterData? m_data { set; get; }
        private object? m_mirroredSkeleton { set; get; }
        private object? m_characterPropertyIdMap { set; get; }

        /// \brief Names the ignored pointer slots starting at m_mirroredSkeleton in serialization order.
        private static readonly string[] s_ignoredPointersAfterData =
        [
            nameof(m_mirroredSkeleton),
            nameof(m_characterPropertyIdMap),
        ];

        public override uint Signature { get; internal set; } = 0xe5a2a413;

        internal override void Read(PackFileDeserializer des, BinaryReaderEx br)
        {
            base.Read(des, br);
            m_retargetingSkeletonMappers = des.ReadClassPointerArray<hkaSkeletonMapper>(br);
            m_animationSkeleton = des.ReadClassPointer<hkaSkeleton>(br);
            m_ragdollToAnimationSkeletonMapper = des.ReadClassPointer<hkaSkeletonMapper>(br);
            m_animationToRagdollSkeletonMapper = des.ReadClassPointer<hkaSkeletonMapper>(br);
            des.ReadEmptyPointer(br);
            m_data = des.ReadClassPointer<hkbCharacterData>(br);
            foreach (var _ in s_ignoredPointersAfterData)
                des.ReadEmptyPointer(br);
        }

        internal override void Write(PackFileSerializer s, BinaryWriterEx bw)
        {
            base.Write(s, bw);
            s.WriteClassPointerArray(bw, m_retargetingSkeletonMappers);
            s.WriteClassPointer(bw, m_animationSkeleton);
            s.WriteClassPointer(bw, m_ragdollToAnimationSkeletonMapper);
            s.WriteClassPointer(bw, m_animationToRagdollSkeletonMapper);
            s.WriteVoidPointer(bw);
            s.WriteClassPointer(bw, m_data);
            foreach (var _ in s_ignoredPointersAfterData)
                s.WriteVoidPointer(bw);
        }

        internal override void ReadXML(XMLDeserializer xd, XElement xe)
        {
            base.ReadXML(xd, xe);
            m_retargetingSkeletonMappers = xd.ReadClassPointerArray<hkaSkeletonMapper>(xe, nameof(m_retargetingSkeletonMappers));
            m_animationSkeleton = xd.ReadClassPointer<hkaSkeleton>(xe, nameof(m_animationSkeleton));
            m_ragdollToAnimationSkeletonMapper = xd.ReadClassPointer<hkaSkeletonMapper>(xe, nameof(m_ragdollToAnimationSkeletonMapper));
            m_animationToRagdollSkeletonMapper = xd.ReadClassPointer<hkaSkeletonMapper>(xe, nameof(m_animationToRagdollSkeletonMapper));
            xd.ReadEmptyPointer(xe, nameof(m_animationBindingSet));
            m_data = xd.ReadClassPointer<hkbCharacterData>(xe, nameof(m_data));
            foreach (var name in s_ignoredPointersAfterData)
                xd.ReadEmptyPointer(xe, name);
        }

        internal override void WriteXML(XMLSerializer xs, XElement xe)
        {
            base.WriteXML(xs, xe);
            xs.WriteClassPointerArray(xe, nameof(m_retargetingSkeletonMappers), m_retargetingSkeletonMappers);
            xs.WriteClassPointer(xe, nameof(m_animationSkeleton), m_animationSkeleton);
            xs.WriteClassPointer(xe, nameof(m_ragdollToAnimationSkeletonMapper), m_ragdollToAnimationSkeletonMapper);
            xs.WriteClassPointer(xe, nameof(m_animationToRagdollSkeletonMapper), m_animationToRagdollSkeletonMapper);
            xs.WriteEmptyPointer(xe, nameof(m_animationBindingSet));
            xs.WriteClassPointer(xe, nameof(m_data), m_data);
            foreach (var name in s_ignoredPointersAfterData)
                xs.WriteEmptyPointer(xe, name);
        }

        public bool Equals(hkbCharacterSetup? other)
        {
            return HavokValueEquality.AreEqual(this, other);
        }
    }
}

