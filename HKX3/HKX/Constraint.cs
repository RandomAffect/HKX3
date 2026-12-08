using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak handle to a shared joint constraint definition.
public sealed class Constraint
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal Constraint(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The concrete authored Havok constraint type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief The motor slot links in order, with null for unassigned slots.
    public IReadOnlyList<ConstraintMotor?> Motors => GetData().GetMotorSlots(this);

    /// \brief The authored angle limits in degrees for supported joint types.
    public JointLimits GetLimits() => SkeletonPhysicsEdits.GetLimits(GetData().GetNative(this));

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The constraint definition is no longer available.");
}
