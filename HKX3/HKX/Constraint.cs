using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to a shared joint constraint definition.
public sealed class Constraint
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Constraint(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized constraint definition.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The concrete authored Havok constraint type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief The motor slot links in order, with null for unassigned slots.
    public IReadOnlyList<ConstraintMotor?> Motors => GetData().GetMotorSlots(this);

    /// \brief Authored slot controls and coordinate roles, with unassigned links retained.
    public IReadOnlyList<MotorSlotInfo> MotorSlots => GetData().GetMotorSlotInfo(this);

    /// \brief The authored angle limits in degrees for supported joint types.
    public JointLimits GetLimits() => GetData().GetConstraintLimits(this);

    /// \brief Reads a detached definition view with ordered links to shared definitions and motors.
    public AuthoredConstraintData GetAuthoredData() => GetData().GetAuthoredConstraintData(this);

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The constraint definition is no longer available.");
}
