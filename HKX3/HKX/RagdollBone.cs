using System;

namespace HKX3;

/// \brief A weak handle to one bone in the ragdoll skeleton.
public sealed class RagdollBone
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal int Slot { get; }

    internal RagdollBone(WeakReference<SkeletonModel> owner, int slot)
    {
        _owner = owner;
        Slot = slot;
    }

    /// \brief The model-local UUID of this bone's inline HKX record.
    public string ObjectId => GetRecord().ObjectId;

    /// \brief The authored bone name, if present.
    public string? Name => GetRecord().Name;

    /// \brief Whether translation of this bone is locked.
    public bool LockTranslation => GetRecord().LockTranslation;

    /// \brief The parent in the ragdoll skeleton, or null for a root bone.
    public RagdollBone? Parent => GetRecord().Parent;

    /// \brief The associated rigid body, or null for an unmapped bone.
    public RigidBody? Body => GetRecord().Body;

    /// \brief The parent-local reference pose in API units.
    public BoneTransform GetReferenceLocalTransform() => GetRecord().Pose;

    private RagdollData.BoneRecord GetRecord() => _owner.TryGetTarget(out var model) && model.RagdollData is { } data
        ? data.GetBone(this) : throw new InvalidOperationException("The ragdoll bone is no longer available.");
}
