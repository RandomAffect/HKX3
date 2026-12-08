using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief The authored source-to-destination offsets at the two ends of a mapping chain.
public readonly record struct SkeletonMapChainOffsets(BoneTransform Start, BoneTransform End);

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

    /// \brief The authored Havok mapping type value.
    public int MappingType => GetRecord().MappingType;

    /// \brief Whether the mapper keeps unmapped destination bones in their local frames.
    public bool KeepUnmappedLocal => GetRecord().KeepUnmappedLocal;

    /// \brief The number of destination bones listed as unmapped.
    public int UnmappedBoneCount => GetRecord().UnmappedBoneCount;

    /// \brief The authored extracted-motion offset in API units.
    public BoneTransform ExtractedMotionMapping => ArmaturePackFile.DecodePose(GetRecord().ExtractedMotionMapping);

    /// \brief A read-only snapshot of the single-bone offsets in source order and API units.
    public IReadOnlyList<BoneTransform> SimpleOffsets =>
        Array.AsReadOnly(Array.ConvertAll(GetRecord().SimpleOffsets, ArmaturePackFile.DecodePose));

    /// \brief A read-only snapshot of chain endpoint offsets in source order and API units.
    public IReadOnlyList<SkeletonMapChainOffsets> ChainOffsets => Array.AsReadOnly(Array.ConvertAll(GetRecord().ChainOffsets,
        chain => new SkeletonMapChainOffsets(ArmaturePackFile.DecodePose(chain.Start), ArmaturePackFile.DecodePose(chain.End))));

    private OffsetRecord GetRecord() => _owner.TryGetTarget(out var model)
        ? model.ArmatureData.GetMap(_fromAnimation)
        : throw new InvalidOperationException("The skeleton map's model is no longer available.");

    internal sealed class OffsetRecord(hkaSkeletonMapperData source)
    {
        internal int MappingType { get; } = source.m_mappingType;
        internal bool KeepUnmappedLocal { get; } = source.m_keepUnmappedLocal;
        internal int UnmappedBoneCount { get; } = source.m_unmappedBones.Count;
        internal Matrix4x4 ExtractedMotionMapping { get; } = source.m_extractedMotionMapping;
        internal Matrix4x4[] SimpleOffsets { get; } = source.m_simpleMappings.Select(entry => entry.m_aFromBTransform).ToArray();
        internal (Matrix4x4 Start, Matrix4x4 End)[] ChainOffsets { get; } = source.m_chainMappings
            .Select(entry => (entry.m_startAFromBTransform, entry.m_endAFromBTransform)).ToArray();
    }
}
