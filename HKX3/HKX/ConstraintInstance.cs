using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief The ordered local frames of a joint, each relative to its endpoint body.
public readonly record struct JointEndpointFrames(RigidTransform A, RigidTransform B);

/// \brief A weak handle to a ragdoll or companion constraint instance.
public sealed class ConstraintInstance
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal ConstraintInstance(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized constraint instance.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The concrete Havok instance type, including chain instances.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief The authored constraint name, if present.
    public string? Name => GetRecord().Name;

    /// \brief The authored Havok constraint priority.
    public byte Priority => GetRecord().Priority;

    /// \brief The two stored endpoint slots, or the first two ordered chain bodies when inherited slots are absent.
    public (RigidBody A, RigidBody B) Endpoints => GetRecord().Endpoints;

    /// \brief The stored pair for a two-body joint, or the authored full body sequence for a chain.
    public IReadOnlyList<RigidBody> OrderedBodies => GetData().GetOrderedConstraintBodies(this);

    /// \brief The authored chain action metadata when present.
    public ConstraintChainActionData? ChainAction => GetData().GetChainAction(this);

    /// \brief The shared definition linked to the instance.
    public Constraint Definition => GetRecord().Definition;

    /// \brief The authored body-local frames when both endpoints store complete rigid transforms.
    /// \details Wheel definitions use the suspension frames. Other authored frame types are available from the definition.
    /// \throws NotSupportedException If the constraint type has no supported frame representation.
    public JointEndpointFrames GetEndpointFrames() => GetData().GetEndpointFrames(this);

    /// \brief The authored instance modifiers in child-link order.
    public IReadOnlyList<ConstraintModifierData> GetModifiers() => GetData().GetModifiers(this);

    private PhysicsDataState.ConstraintRecord GetRecord() => GetData().GetConstraintRecord(this);

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The constraint instance is no longer available.");
}
