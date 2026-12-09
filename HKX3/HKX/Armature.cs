using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to the animation skeleton owned by an open SkeletonModel.
public sealed class Armature
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Armature(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized animation skeleton.
    public string ObjectId => GetModel().ArmatureData.ObjectId;

    /// \brief The authored skeleton name, if present.
    public string? Name => GetModel().ArmatureData.Name;

    /// \brief A read-only snapshot of the animation bones in skeleton order.
    public IReadOnlyList<Bone> Bones => GetModel().GetBones();

    /// \brief The ordered float slot names, including unnamed slots.
    public IReadOnlyList<string?> FloatSlots => GetModel().ArmatureData.FloatSlots;

    /// \brief The ordered reference float values in their authored channel units.
    public IReadOnlyList<float> ReferenceFloats => GetModel().ArmatureData.ReferenceFloats;

    /// \brief The associated ragdoll, if present.
    public Ragdoll? Ragdoll => GetModel().RagdollData?.Handle;

    /// \brief The stored animation-to-ragdoll map, if present.
    public SkeletonMap? AnimationToRagdoll => GetModel().ArmatureData.AnimationToRagdoll;

    /// \brief The stored ragdoll-to-animation map, if present.
    public SkeletonMap? RagdollToAnimation => GetModel().ArmatureData.RagdollToAnimation;

    /// \brief Appends one bone after validating its name, parent, and reference pose.
    /// \details Use SkeletonModel.Commit and Restore to recover from an error in a sequence of edits.
    /// \throws NotSupportedException If a ragdoll has no reverse mapper or the new mapped index cannot be stored.
    public BoneAppendResult AppendBone(BoneDefinition bone) => GetModel().AppendBone(bone);

    /// \brief Replaces one bone's parent-local reference pose.
    /// \throws NotSupportedException If the armature has an associated mapper or propagation is requested.
    public SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation) =>
        GetModel().SetReferencePose(edit, propagation);

    private SkeletonModel GetModel() => _owner.TryGetTarget(out var model)
        ? model : throw new InvalidOperationException("The armature's skeleton model is no longer available.");
}
