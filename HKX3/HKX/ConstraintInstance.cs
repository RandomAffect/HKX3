using System;

namespace HKX3;

/// \brief The ordered local frames of a joint, each relative to its endpoint body.
public readonly record struct JointEndpointFrames(RigidTransform A, RigidTransform B);

/// \brief A weak handle to a constraint instance owned by the ragdoll.
public sealed class ConstraintInstance
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal int Slot { get; }

    internal ConstraintInstance(WeakReference<SkeletonModel> owner, int slot)
    {
        _owner = owner;
        Slot = slot;
    }

    /// \brief The authored constraint name, if present.
    public string? Name => GetRecord().Name;

    /// \brief The authored Havok constraint priority.
    public byte Priority => GetRecord().Priority;

    /// \brief The endpoint bodies in the stored constraint order.
    public (RigidBody A, RigidBody B) Endpoints => GetRecord().Endpoints;

    /// \brief The authored body-local frames for ragdoll, hinge, and limited hinge constraints.
    /// \throws NotSupportedException If the constraint type has no supported frame representation.
    public JointEndpointFrames GetEndpointFrames()
    {
        var record = GetRecord();
        if (record.Frames is not { } frames)
            throw new NotSupportedException($"Ragdoll constraint {Slot} uses {record.DefinitionType}, which has no supported endpoint frames.");

        return new JointEndpointFrames(
            RagdollData.DecodeRigidTransform(frames.A, $"Ragdoll constraint {Slot} endpoint A"),
            RagdollData.DecodeRigidTransform(frames.B, $"Ragdoll constraint {Slot} endpoint B"));
    }

    private RagdollData.ConstraintRecord GetRecord() => _owner.TryGetTarget(out var model) && model.RagdollData is { } data
        ? data.GetConstraint(this) : throw new InvalidOperationException("The constraint instance is no longer available.");
}
