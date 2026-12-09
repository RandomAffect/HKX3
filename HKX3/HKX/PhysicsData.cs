using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to the physics records associated with an open ragdoll.
public sealed partial class PhysicsData
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal PhysicsData(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The system-only colliders in companion body order.
    public IReadOnlyList<NamedCollider> NamedColliders => GetModel().GetPhysicsData().NamedColliders;

    /// \brief The colliders in ragdoll body order.
    public IReadOnlyList<RagdollCollider> RagdollColliders => GetModel().GetPhysicsData().RagdollColliders;

    /// \brief Ragdoll joints followed by unmatched companion joints in source order.
    public IReadOnlyList<JointConstraint> JointConstraints => GetModel().GetPhysicsData().JointConstraints;

    /// \brief Whether the ragdoll has a bound companion system.
    public bool HasCompanion => GetModel().GetPhysicsData().CompanionSystem is not null;

    /// \brief Reads the bound companion's world settings and stored action, phantom, and contact records.
    /// \returns A read-only snapshot, or null if there is no bound companion.
    public PhysicsCompanionState? GetCompanionState() => GetModel().GetPhysicsData().GetCompanionState();

    /// \brief Describes ambiguous joint matches that are exposed as separate joints.
    public IReadOnlyList<string> Diagnostics => GetModel().GetPhysicsData().Diagnostics;

    internal SkeletonModel GetModel() => _owner.TryGetTarget(out var model)
        ? model : throw new InvalidOperationException("The physics data is no longer available.");
}
