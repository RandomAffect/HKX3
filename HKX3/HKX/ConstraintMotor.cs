using System;

namespace HKX3;

/// \brief A weak handle to a shared joint motor definition.
public sealed class ConstraintMotor
{
    private readonly WeakReference<SkeletonModel> _owner;

    internal ConstraintMotor(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized motor definition.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The concrete authored Havok motor type.
    public string TypeName => GetData().GetNative(this).GetType().Name;

    /// \brief Returns the angular position profile for a position motor with verified angular slots.
    /// \details Other motor types and unresolved position motor uses return their typed native definitions.
    public ConstraintMotorDefinition GetDefinition() => GetData().GetMotorDefinition(this);

    /// \brief Returns the motor's stored discriminator, effort bounds and type-specific parameters.
    public NativeConstraintMotorDefinition GetNativeDefinition() => SkeletonPhysicsEdits.GetNativeMotorDefinition(GetData().GetNative(this));

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The constraint motor is no longer available.");
}
