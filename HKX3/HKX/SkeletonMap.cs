using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief The authored source-from-destination offsets at the two ends of a mapping chain.
public readonly record struct SkeletonMapChainOffsets(BoneTransform Start, BoneTransform End);

/// \brief One endpoint of a skeleton map, identified by its animation or ragdoll bone handle.
public readonly record struct SkeletonMapBone
{
    internal SkeletonMapBone(Bone bone) => AnimationBone = bone;
    internal SkeletonMapBone(RagdollBone bone) => RagdollBone = bone;

    /// \brief The animation bone when this endpoint belongs to the armature.
    public Bone? AnimationBone { get; }

    /// \brief The ragdoll bone when this endpoint belongs to the ragdoll.
    public RagdollBone? RagdollBone { get; }
}

/// \brief A source bone, destination bone, and authored source-from-destination offset in API units.
public readonly record struct SkeletonMapSimpleMapping(SkeletonMapBone Source, SkeletonMapBone Destination, BoneTransform Offset);

/// \brief The source and destination chain endpoints and their authored offsets in API units.
public readonly record struct SkeletonMapChainMapping(SkeletonMapBone SourceStart, SkeletonMapBone SourceEnd,
    SkeletonMapBone DestinationStart, SkeletonMapBone DestinationEnd, SkeletonMapChainOffsets Offsets);

/// \brief A weak handle to the stored offsets and settings for one directional skeleton map.
public sealed class SkeletonMap
{
    private readonly WeakReference<SkeletonModel> _owner;
    private readonly bool _fromAnimation;

    internal SkeletonMap(WeakReference<SkeletonModel> owner, bool fromAnimation)
    {
        _owner = owner;
        _fromAnimation = fromAnimation;
    }

    /// \brief The model-local UUID of the serialized directional mapper.
    public string ObjectId => GetRecord().ObjectId;

    /// \brief Whether source bones belong to the armature. Otherwise source bones belong to the ragdoll.
    public bool FromAnimation => GetRecord().FromAnimation;

    /// \brief The authored Havok mapping type value.
    public int MappingType => GetRecord().MappingType;

    /// \brief Whether the mapper keeps unmapped destination bones in their local frames.
    public bool KeepUnmappedLocal => GetRecord().KeepUnmappedLocal;

    /// \brief The number of destination bones listed as unmapped.
    public int UnmappedBoneCount => GetRecord().UnmappedBones.Count;

    /// \brief A read-only snapshot of unmapped destination bones in the mapper's authored list order.
    public IReadOnlyList<SkeletonMapBone> UnmappedBones => GetRecord().UnmappedBones;

    /// \brief The authored extracted-motion offset in API units.
    public BoneTransform ExtractedMotionMapping => ArmaturePackFile.DecodePose(GetRecord().ExtractedMotionMapping);

    /// \brief A read-only snapshot of the single-bone offsets in source order and API units.
    public IReadOnlyList<BoneTransform> SimpleOffsets =>
        Array.AsReadOnly(Array.ConvertAll(GetRecord().SimpleMappings, mapping => ArmaturePackFile.DecodePose(mapping.Offset)));

    /// \brief A read-only snapshot of chain endpoint offsets in source order and API units.
    public IReadOnlyList<SkeletonMapChainOffsets> ChainOffsets =>
        Array.AsReadOnly(Array.ConvertAll(GetRecord().ChainMappings, DecodeChainOffsets));

    /// \brief A read-only snapshot of single-bone mappings in the mapper's authored order.
    public IReadOnlyList<SkeletonMapSimpleMapping> SimpleMappings => Array.AsReadOnly(
        Array.ConvertAll(GetRecord().SimpleMappings, mapping =>
            new SkeletonMapSimpleMapping(mapping.Source, mapping.Destination, ArmaturePackFile.DecodePose(mapping.Offset))));

    /// \brief A read-only snapshot of chain mappings in the mapper's authored order.
    public IReadOnlyList<SkeletonMapChainMapping> ChainMappings => Array.AsReadOnly(
        Array.ConvertAll(GetRecord().ChainMappings, mapping => new SkeletonMapChainMapping(mapping.SourceStart,
            mapping.SourceEnd, mapping.DestinationStart, mapping.DestinationEnd, DecodeChainOffsets(mapping))));

    private static SkeletonMapChainOffsets DecodeChainOffsets(ChainRecord mapping) => new(
        ArmaturePackFile.DecodePose(mapping.StartOffset), ArmaturePackFile.DecodePose(mapping.EndOffset));

    private OffsetRecord GetRecord() => _owner.TryGetTarget(out var model)
        ? model.GetMap(_fromAnimation)
        : throw new InvalidOperationException("The skeleton map's model is no longer available.");

    internal readonly record struct SimpleRecord(SkeletonMapBone Source, SkeletonMapBone Destination, Matrix4x4 Offset);

    internal readonly record struct ChainRecord(SkeletonMapBone SourceStart, SkeletonMapBone SourceEnd,
        SkeletonMapBone DestinationStart, SkeletonMapBone DestinationEnd, Matrix4x4 StartOffset, Matrix4x4 EndOffset);

    /// \brief Stores the validated mapper bindings with weak endpoints and authored offset values.
    internal sealed record OffsetRecord
    {
        internal OffsetRecord(string objectId, hkaSkeletonMapperData source, bool fromAnimation,
            IReadOnlyList<Bone> animationBones, IReadOnlyList<RagdollBone> ragdollBones)
        {
            ObjectId = objectId;
            FromAnimation = fromAnimation;
            MappingType = source.m_mappingType;
            KeepUnmappedLocal = source.m_keepUnmappedLocal;
            ExtractedMotionMapping = source.m_extractedMotionMapping;

            SimpleMappings = new SimpleRecord[source.m_simpleMappings.Count];
            for (int index = 0; index < SimpleMappings.Length; index++)
            {
                var mapping = source.m_simpleMappings[index];
                SimpleMappings[index] = new SimpleRecord(Bind(mapping.m_boneA, fromAnimation),
                    Bind(mapping.m_boneB, !fromAnimation), mapping.m_aFromBTransform);
            }

            ChainMappings = new ChainRecord[source.m_chainMappings.Count];
            for (int index = 0; index < ChainMappings.Length; index++)
            {
                var mapping = source.m_chainMappings[index];
                ChainMappings[index] = new ChainRecord(Bind(mapping.m_startBoneA, fromAnimation),
                    Bind(mapping.m_endBoneA, fromAnimation), Bind(mapping.m_startBoneB, !fromAnimation),
                    Bind(mapping.m_endBoneB, !fromAnimation), mapping.m_startAFromBTransform, mapping.m_endAFromBTransform);
            }

            var unmappedBones = new SkeletonMapBone[source.m_unmappedBones.Count];
            for (int index = 0; index < unmappedBones.Length; index++)
                unmappedBones[index] = Bind(source.m_unmappedBones[index], !fromAnimation);
            UnmappedBones = Array.AsReadOnly(unmappedBones);

            SkeletonMapBone Bind(int index, bool animation) =>
                animation ? new SkeletonMapBone(animationBones[index]) : new SkeletonMapBone(ragdollBones[index]);
        }

        internal string ObjectId { get; }
        internal bool FromAnimation { get; }
        internal int MappingType { get; }
        internal bool KeepUnmappedLocal { get; }
        internal Matrix4x4 ExtractedMotionMapping { get; }
        internal SimpleRecord[] SimpleMappings { get; }
        internal ChainRecord[] ChainMappings { get; }
        internal IReadOnlyList<SkeletonMapBone> UnmappedBones { get; private init; }

        /// \brief Stages an appended animation bone in the reverse mapper's destination list.
        internal OffsetRecord WithAppendedUnmappedBone(Bone bone)
        {
            if (FromAnimation)
                throw new InvalidOperationException("An animation bone is a destination only in the ragdoll-to-animation mapper.");
            return this with { UnmappedBones = Array.AsReadOnly<SkeletonMapBone>([.. UnmappedBones, new SkeletonMapBone(bone)]) };
        }
    }
}
