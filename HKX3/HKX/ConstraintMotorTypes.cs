using System.Numerics;

namespace HKX3;

/// \brief The coordinate driven by a motor slot when its units are established.
public enum MotorCoordinate
{
    Unspecified,
    Angular,
    Linear
}

/// \brief One authored motor link and its constraint-owned controls.
/// \details AxisIndex is the stored atom axis or index within a motor group. ChainLinkIndex identifies the
/// powered-chain group. TargetOrientation is the ragdoll motor atom's stored target basis.
public sealed record MotorSlotInfo(MotorSlot Slot, ConstraintMotor? Motor, MotorCoordinate Coordinate,
    int? AxisIndex = null, bool? Enabled = null, float? TargetAngleDegrees = null,
    float? TargetPositionMetres = null, Matrix4x4? TargetOrientation = null, int? ChainLinkIndex = null,
    bool? SwitchBodies = null)
{
    /// \brief Returns authored effort limits in newtons for linear slots or newton-metres for angular slots.
    /// \return Null when the slot has no limited-force motor or its coordinate is unresolved.
    public (float Minimum, float Maximum)? GetEffortLimits()
    {
        double? scale = Coordinate switch
        {
            MotorCoordinate.Linear => SkyrimActorUnits.GameUnitsPerMetre,
            MotorCoordinate.Angular => SkyrimActorUnits.SquaredLengthScale,
            _ => null
        };
        if (scale is not double divisor || Motor?.GetNativeDefinition() is not LimitedForceConstraintMotorDefinition limits)
            return null;
        return ((float)(limits.MinEffortNative / divisor), (float)(limits.MaxEffortNative / divisor));
    }

    /// \brief Returns the stored velocity-motor target in m/s or degrees/s, including an inactive target.
    public float? GetVelocityTarget() => Motor?.GetNativeDefinition() is VelocityConstraintMotorDefinition velocity
        ? DecodeRate(velocity.VelocityTargetNative) : null;

    /// \brief Returns a position motor's constant recovery speed in m/s or degrees/s.
    public float? GetConstantRecoveryVelocity() => Motor?.GetNativeDefinition() is NativePositionConstraintMotorDefinition position
        ? DecodeRate(position.ConstantRecoveryVelocityNative) : null;

    /// \brief Returns direct linear spring coefficients in N/m and N·s/m.
    /// \details The actor length scale cancels between linear effort and displacement or speed.
    /// Angular gains remain available through the native definition.
    public (float StiffnessNewtonsPerMetre, float DampingNewtonSecondsPerMetre)? GetLinearSpringDamperCoefficients() =>
        Coordinate == MotorCoordinate.Linear && Motor?.GetNativeDefinition() is SpringDamperConstraintMotorDefinition spring
            ? (spring.SpringConstantNative, spring.SpringDampingNative) : null;

    private float? DecodeRate(float rate) => Coordinate switch
    {
        MotorCoordinate.Angular => SkeletonPhysicsEdits.ToDegrees(rate),
        MotorCoordinate.Linear => (float)(rate / SkyrimActorUnits.GameUnitsPerMetre),
        _ => null
    };
}

/// \brief A motor's serialized discriminator and parameters before any slot-specific unit conversion.
public record NativeConstraintMotorDefinition(sbyte TypeDiscriminator) : ConstraintMotorDefinition;

/// \brief Stored signed motor bounds in the driven slot's native effort units.
public record LimitedForceConstraintMotorDefinition(sbyte TypeDiscriminator, float MinEffortNative,
    float MaxEffortNative) : NativeConstraintMotorDefinition(TypeDiscriminator);

/// \brief Stored position motor coefficients and recovery parameters.
public sealed record NativePositionConstraintMotorDefinition(float MinEffortNative, float MaxEffortNative,
    float Tau, float Damping, float ProportionalRecoveryVelocity, float ConstantRecoveryVelocityNative,
    sbyte TypeDiscriminator = (sbyte)MotorType.TYPE_POSITION)
    : LimitedForceConstraintMotorDefinition(TypeDiscriminator, MinEffortNative, MaxEffortNative);

/// \brief Stored spring-damper coefficients. Angular coefficients require a verified solver interpretation.
public sealed record SpringDamperConstraintMotorDefinition(float MinEffortNative, float MaxEffortNative,
    float SpringConstantNative, float SpringDampingNative, sbyte TypeDiscriminator = (sbyte)MotorType.TYPE_SPRING_DAMPER)
    : LimitedForceConstraintMotorDefinition(TypeDiscriminator, MinEffortNative, MaxEffortNative);

/// \brief Stored velocity motor coefficients and target source.
public sealed record VelocityConstraintMotorDefinition(float MinEffortNative, float MaxEffortNative, float Tau,
    float VelocityTargetNative, bool UseVelocityTargetFromConstraintTargets, sbyte TypeDiscriminator = (sbyte)MotorType.TYPE_VELOCITY)
    : LimitedForceConstraintMotorDefinition(TypeDiscriminator, MinEffortNative, MaxEffortNative);

/// \brief Stored callback selector and opaque user-data words.
public sealed record CallbackConstraintMotorDefinition(float MinEffortNative, float MaxEffortNative,
    uint CallbackType, ulong UserData0, ulong UserData1, ulong UserData2,
    sbyte TypeDiscriminator = (sbyte)MotorType.TYPE_CALLBACK)
    : LimitedForceConstraintMotorDefinition(TypeDiscriminator, MinEffortNative, MaxEffortNative);

/// \brief Changes signed motor effort bounds in native units.
public record LimitedForceConstraintMotorPatch(float? MinEffortNative = null, float? MaxEffortNative = null)
    : ConstraintMotorPatch;

/// \brief Changes stored position motor fields without assuming a slot coordinate.
public sealed record NativePositionConstraintMotorPatch(float? MinEffortNative = null, float? MaxEffortNative = null,
    float? Tau = null, float? Damping = null, float? ProportionalRecoveryVelocity = null,
    float? ConstantRecoveryVelocityNative = null) : LimitedForceConstraintMotorPatch(MinEffortNative, MaxEffortNative);

/// \brief Changes stored spring-damper fields. A null field retains its authored value.
public sealed record SpringDamperConstraintMotorPatch(float? MinEffortNative = null, float? MaxEffortNative = null,
    float? SpringConstantNative = null, float? SpringDampingNative = null)
    : LimitedForceConstraintMotorPatch(MinEffortNative, MaxEffortNative);

/// \brief Changes stored velocity fields, including target source independently of the stored target.
public sealed record VelocityConstraintMotorPatch(float? MinEffortNative = null, float? MaxEffortNative = null,
    float? Tau = null, float? VelocityTargetNative = null, bool? UseVelocityTargetFromConstraintTargets = null)
    : LimitedForceConstraintMotorPatch(MinEffortNative, MaxEffortNative);

/// \brief Changes stored callback fields. The selector and user-data values are carried as opaque values.
public sealed record CallbackConstraintMotorPatch(float? MinEffortNative = null, float? MaxEffortNative = null,
    uint? CallbackType = null, ulong? UserData0 = null, ulong? UserData1 = null, ulong? UserData2 = null)
    : LimitedForceConstraintMotorPatch(MinEffortNative, MaxEffortNative);
