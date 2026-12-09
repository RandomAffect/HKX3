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

    internal SkeletonEditResult(Collider[] affectedColliders, ConstraintInstance[] affectedConstraints,
        MotorSlot[] affectedMotorSlots, string[] retiredIdentities, params string[] downstreamAssets) : this([], downstreamAssets)
    {
        AffectedColliders = Array.AsReadOnly(affectedColliders);
        AffectedConstraints = Array.AsReadOnly(affectedConstraints);
        AffectedMotorSlots = Array.AsReadOnly(affectedMotorSlots);
        RetiredIdentities = Array.AsReadOnly(retiredIdentities);
    }

    /// \brief Weak handles to bones whose authored values were affected.
    public IReadOnlyList<Bone> AffectedBones { get; }

    /// \brief Weak collider handles affected by the edit.
    public IReadOnlyList<Collider> AffectedColliders { get; } = Array.Empty<Collider>();

    /// \brief Weak constraint instance handles affected by the edit.
    public IReadOnlyList<ConstraintInstance> AffectedConstraints { get; } = Array.Empty<ConstraintInstance>();

    /// \brief Publicly reachable slots referencing the motor edited by EditMotor, captured when the edit succeeds.
    /// \details Each slot identifies its owning definition by weak handle and its authored index. Other edits return an empty list.
    public IReadOnlyList<MotorSlot> AffectedMotorSlots { get; } = Array.Empty<MotorSlot>();

    /// \brief Serialized object IDs retired from the staged HKX graph.
    public IReadOnlyList<string> RetiredIdentities { get; } = Array.Empty<string>();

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
