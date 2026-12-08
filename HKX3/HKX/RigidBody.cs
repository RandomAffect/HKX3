using System;
using System.Numerics;

namespace HKX3;

/// \brief A rigid transform expressed in metres and a unit XYZW quaternion.
public readonly record struct RigidTransform(Vector3 TranslationMetres, Quaternion Rotation);

/// \brief A weak handle to a rigid body owned by the ragdoll.
public sealed class RigidBody
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal int Slot { get; }

    internal RigidBody(WeakReference<SkeletonModel> owner, int slot)
    {
        _owner = owner;
        Slot = slot;
    }

    /// \brief The authored rigid-body name, if present.
    public string? Name => GetRecord().Name;

    /// \brief The authored model-from-body transform in API units.
    public RigidTransform GetReferenceModelTransform() =>
        RagdollData.DecodeRigidTransform(GetRecord().Transform, $"Rigid body at slot {Slot}");

    private RagdollData.BodyRecord GetRecord() => _owner.TryGetTarget(out var model) && model.RagdollData is { } data
        ? data.GetBody(this) : throw new InvalidOperationException("The rigid body is no longer available.");
}
