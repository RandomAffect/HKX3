using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A reference pose replacement for one animation bone.
public readonly record struct AnimationReferencePoseEdit(Bone Bone, BoneTransform ParentFromBone);

/// \brief The authored values for one new bone. A null parent selects a root bone.
public sealed record BoneDefinition(string Name, Bone? Parent, BoneTransform ParentFromBone, bool LockTranslation);

/// \brief Specifies how a reference-pose edit relates to a second skeleton.
public enum ReferencePosePropagation
{
    /// \brief Replace the supplied animation reference pose on an armature without an associated mapper.
    LocalOnly,
    /// \brief Propagate to a second skeleton using the existing offsets.
    PreserveOffsets,
    /// \brief Refit the offsets and retain the other skeleton's reference pose.
    RefitOffsets
}

/// \brief Reports a completed manipulation edit without holding the model alive.
public class SkeletonEditResult
{
    internal SkeletonEditResult(Bone[] affectedBones, params string[] downstreamAssets)
    {
        AffectedBones = Array.AsReadOnly(affectedBones);
        DownstreamAssets = Array.AsReadOnly(downstreamAssets);
    }

    /// \brief Weak handles to bones whose authored values were affected.
    public IReadOnlyList<Bone> AffectedBones { get; }

    /// \brief Kinds of downstream assets to regenerate or review for the edit.
    public IReadOnlyList<string> DownstreamAssets { get; }
}

/// \brief Reports an append and exposes the new bone handle.
public sealed class BoneAppendResult : SkeletonEditResult
{
    internal BoneAppendResult(Bone bone, params string[] downstreamAssets) : base([bone], downstreamAssets) => Bone = bone;

    /// \brief The newly appended bone.
    public Bone Bone { get; }
}
