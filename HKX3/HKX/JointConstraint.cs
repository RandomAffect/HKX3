using System;

namespace HKX3;

/// \brief Collider endpoints in their serialized joint order.
public readonly record struct JointColliderEndpoints(Collider A, Collider B);

/// \brief A weak view of a ragdoll joint, companion joint, or unique pair of both.
public sealed class JointConstraint
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal JointConstraint(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The pair from the primary instance's Endpoints, in the same order.
    public JointColliderEndpoints Endpoints => GetRecord().Endpoints;

    /// \brief The ragdoll constraint instance when present.
    public ConstraintInstance? RagdollInstance => GetRecord().RagdollInstance;

    /// \brief The companion constraint instance when present.
    public ConstraintInstance? PhysicsSystemInstance => GetRecord().PhysicsSystemInstance;

    /// \brief The ragdoll's authored constraint definition when present.
    public Constraint? RagdollDefinition => GetRecord().RagdollDefinition;

    /// \brief The companion's authored constraint definition when present.
    public Constraint? PhysicsSystemDefinition => GetRecord().PhysicsSystemDefinition;

    private PhysicsDataState.JointRecord GetRecord() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData().GetJoint(this) : throw new InvalidOperationException("The joint is no longer available.");
}
