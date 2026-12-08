using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to the ragdoll owned by an open SkeletonModel.
public sealed class Ragdoll
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Ragdoll(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The authored physics skeleton name, if present.
    public string? Name => GetData().Name;

    /// \brief A read-only snapshot of the physics skeleton's ordered bones.
    public IReadOnlyList<RagdollBone> Bones => GetData().Bones;

    /// \brief A read-only snapshot of the bodies in ragdoll instance order.
    public IReadOnlyList<RigidBody> Bodies => GetData().Bodies;

    /// \brief A read-only snapshot of the constraints in ragdoll instance order.
    public IReadOnlyList<ConstraintInstance> Constraints => GetData().Constraints;

    private RagdollData GetData() => _owner.TryGetTarget(out var model) && model.RagdollData is { } data
            && ReferenceEquals(this, data.Handle)
        ? data : throw new InvalidOperationException("The ragdoll is no longer available.");
}
