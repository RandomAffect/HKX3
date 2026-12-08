using System;

namespace HKX3;

/// \brief A weak handle to a shared joint motor definition.
public sealed class ConstraintMotor
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal ConstraintMotor(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The concrete authored Havok motor type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief Returns the authored motor parameters for supported motor types.
    public ConstraintMotorDefinition GetDefinition() => GetData().GetMotorDefinition(this);

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The constraint motor is no longer available.");
}
