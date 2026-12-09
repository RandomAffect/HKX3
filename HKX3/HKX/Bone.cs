using System;

namespace HKX3;

/// \brief A weak handle to one animation bone. Repeated navigation returns the same handle for a surviving bone.
public sealed class Bone
{
    internal WeakReference<SkeletonModel> Owner { get; }

    internal Bone(WeakReference<SkeletonModel> owner, long identity)
    {
        Owner = owner;
        Identity = identity;
    }

    /// \brief A stable identity unique within the owning skeleton model.
    public long Identity { get; }

    /// \brief The model-local UUID of the serialized bone, available as soon as the bone is appended.
    public string ObjectId => GetRecord().ObjectId;

    /// \brief The authored bone name, if present.
    public string? Name => GetRecord().Name;

    /// \brief Whether translation of this bone is locked.
    public bool LockTranslation => GetRecord().LockTranslation;

    /// \brief The bone's parent, or null for a root bone.
    public Bone? Parent => GetRecord().Parent;

    /// \brief The parent-local reference pose in metres, a unit XYZW quaternion, and dimensionless scale.
    public BoneTransform GetReferenceLocalTransform() => GetRecord().Pose;

    private ArmatureData.BoneRecord GetRecord() => Owner.TryGetTarget(out var model)
        ? model.GetBoneRecord(this) : throw new InvalidOperationException("The bone's skeleton model is no longer available.");
}
