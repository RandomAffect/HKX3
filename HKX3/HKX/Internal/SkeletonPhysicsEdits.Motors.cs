using System;
using System.Collections.Generic;
using System.Linq;

namespace HKX3;

internal static partial class SkeletonPhysicsEdits
{
    /// \brief Returns the native slots in authored order, including empty slots.
    internal static IReadOnlyList<hkpConstraintMotor?> GetMotorSlots(hkpConstraintData definition) => definition switch
    {
        hkpLimitedHingeConstraintData hinge => [hinge.m_atoms.m_angMotor.m_motor],
        hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_ragdollMotors.m_motors,
        hkpPrismaticConstraintData prismatic => [prismatic.m_atoms.m_motor.m_motor],
        hkpPoweredChainData chain => chain.m_infos.SelectMany(info => info.m_motors).ToArray(),
        hkpGenericConstraintData generic => generic.m_scheme.m_motors.ToArray(),
        _ => []
    };

    /// \brief Describes a native slot's coordinate and the controls stored on its owner.
    internal static MotorSlotInfo DescribeMotorSlot(hkpConstraintData definition, MotorSlot slot, ConstraintMotor? motor)
    {
        switch (definition)
        {
            case hkpLimitedHingeConstraintData hinge:
                var angular = hinge.m_atoms.m_angMotor;
                return new(slot, motor, MotorCoordinate.Angular, angular.m_motorAxis, angular.m_isEnabled,
                    TargetAngleDegrees: ToDegrees(angular.m_targetAngle));
            case hkpPrismaticConstraintData prismatic:
                var linear = prismatic.m_atoms.m_motor;
                return new(slot, motor, MotorCoordinate.Linear, linear.m_motorAxis, linear.m_isEnabled,
                    TargetPositionMetres: (float)(linear.m_targetPosition / SkyrimActorUnits.GameUnitsPerMetre));
            case hkpRagdollConstraintData ragdoll:
                var group = ragdoll.m_atoms.m_ragdollMotors;
                return new(slot, motor, MotorCoordinate.Angular, slot.Index, group.m_isEnabled,
                    TargetOrientation: group.m_target_bRca);
            case hkpPoweredChainData chain:
                int linkIndex = Math.DivRem(slot.Index, chain.m_infos[0].m_motors.Count, out int axisIndex);
                return new(slot, motor, MotorCoordinate.Unspecified, axisIndex, ChainLinkIndex: linkIndex,
                    SwitchBodies: chain.m_infos[linkIndex].m_switchBodies);
            default:
                return new(slot, motor, MotorCoordinate.Unspecified);
        }
    }

    /// \brief The constraint definition classes with a verified rotational motor coordinate.
    internal static bool IsAngularMotorDefinition(hkpConstraintData definition) =>
        definition is hkpLimitedHingeConstraintData or hkpRagdollConstraintData;

    /// \brief Reads a position motor known to use angular slots.
    internal static PositionConstraintMotorDefinition GetAngularPositionMotorDefinition(hkpPositionConstraintMotor position) =>
        new(DecodeTorque(position.m_minForce), DecodeTorque(position.m_maxForce), position.m_tau, position.m_damping,
            position.m_proportionalRecoveryVelocity, ToDegrees(position.m_constantRecoveryVelocity));

    /// \brief Reads serialized parameters directly, independently of how the motor is linked.
    internal static NativeConstraintMotorDefinition GetNativeMotorDefinition(hkpConstraintMotor motor) => motor switch
    {
        hkpPositionConstraintMotor position => new NativePositionConstraintMotorDefinition(position.m_minForce,
            position.m_maxForce, position.m_tau, position.m_damping, position.m_proportionalRecoveryVelocity,
            position.m_constantRecoveryVelocity, position.m_type),
        hkpSpringDamperConstraintMotor spring => new SpringDamperConstraintMotorDefinition(spring.m_minForce,
            spring.m_maxForce, spring.m_springConstant, spring.m_springDamping, spring.m_type),
        hkpVelocityConstraintMotor velocity => new VelocityConstraintMotorDefinition(velocity.m_minForce,
            velocity.m_maxForce, velocity.m_tau, velocity.m_velocityTarget,
            velocity.m_useVelocityTargetFromConstraintTargets, velocity.m_type),
        hkpCallbackConstraintMotor callback => new CallbackConstraintMotorDefinition(callback.m_minForce,
            callback.m_maxForce, callback.m_callbackType, callback.m_userData0, callback.m_userData1,
            callback.m_userData2, callback.m_type),
        hkpLimitedForceConstraintMotor limited => new LimitedForceConstraintMotorDefinition(limited.m_type,
            limited.m_minForce, limited.m_maxForce),
        _ => new NativeConstraintMotorDefinition(motor.m_type)
    };

    /// \brief Creates a specialized motor and links it to a supported constraint atom.
    internal static hkpConstraintMotor CreateMotorAndSetLink(ConstraintMotorDefinition definition,
        hkpConstraintData constraint, int index)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition is PositionConstraintMotorDefinition && !IsAngularMotorDefinition(constraint))
            throw new NotSupportedException("An angular position motor definition requires an angular slot. Use native parameters for a linear slot.");

        (hkpConstraintMotor Motor, ConstraintMotorPatch Patch) creation = definition switch
        {
            PositionConstraintMotorDefinition position => (new hkpPositionConstraintMotor { m_type = (sbyte)MotorType.TYPE_POSITION },
                new PositionConstraintMotorPatch(position.MinTorqueNewtonMetres, position.MaxTorqueNewtonMetres,
                    position.Tau, position.Damping, position.ProportionalRecoveryVelocity, position.ConstantRecoveryVelocityDegreesPerSecond)),
            NativePositionConstraintMotorDefinition position => (new hkpPositionConstraintMotor
                { m_type = ValidateMotorType(position, MotorType.TYPE_POSITION) },
                new NativePositionConstraintMotorPatch(position.MinEffortNative, position.MaxEffortNative,
                    position.Tau, position.Damping, position.ProportionalRecoveryVelocity, position.ConstantRecoveryVelocityNative)),
            SpringDamperConstraintMotorDefinition spring => (new hkpSpringDamperConstraintMotor
                { m_type = ValidateMotorType(spring, MotorType.TYPE_SPRING_DAMPER) },
                new SpringDamperConstraintMotorPatch(spring.MinEffortNative, spring.MaxEffortNative,
                    spring.SpringConstantNative, spring.SpringDampingNative)),
            VelocityConstraintMotorDefinition velocity => (new hkpVelocityConstraintMotor
                { m_type = ValidateMotorType(velocity, MotorType.TYPE_VELOCITY) },
                new VelocityConstraintMotorPatch(velocity.MinEffortNative, velocity.MaxEffortNative,
                    velocity.Tau, velocity.VelocityTargetNative, velocity.UseVelocityTargetFromConstraintTargets)),
            CallbackConstraintMotorDefinition callback => (new hkpCallbackConstraintMotor
                { m_type = ValidateMotorType(callback, MotorType.TYPE_CALLBACK) },
                new CallbackConstraintMotorPatch(callback.MinEffortNative, callback.MaxEffortNative, callback.CallbackType,
                    callback.UserData0, callback.UserData1, callback.UserData2)),
            _ => throw new NotSupportedException($"{definition.GetType().Name} has no supported motor builder.")
        };
        EditMotor(creation.Motor, creation.Patch);
        SetMotorLink(constraint, index, creation.Motor);
        return creation.Motor;
    }

    private static sbyte ValidateMotorType(NativeConstraintMotorDefinition definition, MotorType expected)
    {
        if (definition.TypeDiscriminator != (sbyte)expected)
            throw new ArgumentException("The motor discriminator does not match the requested motor class.", nameof(definition));
        return (sbyte)expected;
    }

    /// \brief Applies explicit field changes to a staged authored motor.
    internal static void EditMotor(hkpConstraintMotor motor, ConstraintMotorPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (motor is hkpPositionConstraintMotor && patch is PositionConstraintMotorPatch angular)
        {
            patch = new NativePositionConstraintMotorPatch(
                angular.MinTorqueNewtonMetres is float min ? EncodeTorque(min, nameof(patch)) : null,
                angular.MaxTorqueNewtonMetres is float max ? EncodeTorque(max, nameof(patch)) : null,
                angular.Tau, angular.Damping, angular.ProportionalRecoveryVelocity,
                angular.ConstantRecoveryVelocityDegreesPerSecond is float constant
                    ? ToRadians(RequireNonnegative(constant, nameof(patch))) : null);
        }
        if (motor is not hkpLimitedForceConstraintMotor limited || patch is not LimitedForceConstraintMotorPatch effort)
            throw new NotSupportedException($"{patch.GetType().Name} does not apply to {motor.GetType().Name}.");

        if (effort.MinEffortNative.HasValue || effort.MaxEffortNative.HasValue)
        {
            float minimum = effort.MinEffortNative is float min ? RequireFinite(min, nameof(patch)) : limited.m_minForce;
            float maximum = effort.MaxEffortNative is float max ? RequireFinite(max, nameof(patch)) : limited.m_maxForce;
            if (!(minimum <= maximum))
                throw new ArgumentException("The motor's minimum effort must not exceed its maximum effort.", nameof(patch));
            limited.m_minForce = minimum;
            limited.m_maxForce = maximum;
        }

        switch (effort)
        {
            case NativePositionConstraintMotorPatch edit when motor is hkpPositionConstraintMotor position:
                if (edit.Tau is float positionTau)
                    position.m_tau = RequireUnitInterval(positionTau, nameof(patch));
                if (edit.Damping is float damping)
                    position.m_damping = RequireUnitInterval(damping, nameof(patch));
                if (edit.ProportionalRecoveryVelocity is float proportional)
                    position.m_proportionalRecoveryVelocity = RequireNonnegative(proportional, nameof(patch));
                if (edit.ConstantRecoveryVelocityNative is float constant)
                    position.m_constantRecoveryVelocity = RequireNonnegative(constant, nameof(patch));
                break;
            case SpringDamperConstraintMotorPatch edit when motor is hkpSpringDamperConstraintMotor spring:
                if (edit.SpringConstantNative is float stiffness)
                    spring.m_springConstant = RequireNonnegative(stiffness, nameof(patch));
                if (edit.SpringDampingNative is float springDamping)
                    spring.m_springDamping = RequireNonnegative(springDamping, nameof(patch));
                break;
            case VelocityConstraintMotorPatch edit when motor is hkpVelocityConstraintMotor velocity:
                if (edit.Tau is float velocityTau)
                    velocity.m_tau = RequireUnitInterval(velocityTau, nameof(patch));
                if (edit.VelocityTargetNative is float target)
                    velocity.m_velocityTarget = RequireFinite(target, nameof(patch));
                if (edit.UseVelocityTargetFromConstraintTargets is bool useConstraintTargets)
                    velocity.m_useVelocityTargetFromConstraintTargets = useConstraintTargets;
                break;
            case CallbackConstraintMotorPatch edit when motor is hkpCallbackConstraintMotor callback:
                callback.m_callbackType = edit.CallbackType ?? callback.m_callbackType;
                callback.m_userData0 = edit.UserData0 ?? callback.m_userData0;
                callback.m_userData1 = edit.UserData1 ?? callback.m_userData1;
                callback.m_userData2 = edit.UserData2 ?? callback.m_userData2;
                break;
            case var _ when effort.GetType() == typeof(LimitedForceConstraintMotorPatch):
                break;
            default:
                throw new NotSupportedException($"{patch.GetType().Name} does not apply to {motor.GetType().Name}.");
        }
    }

    /// \brief Updates a motor slot while retaining its constraint's authored controls.
    internal static void SetMotorLink(hkpConstraintData definition, int index, hkpConstraintMotor? motor)
    {
        switch (definition)
        {
            case hkpLimitedHingeConstraintData hinge:
                var angular = hinge.m_atoms.m_angMotor;
                RequireMotorSlot(index, 1, angular.m_isEnabled, motor);
                angular.m_motor = motor;
                break;
            case hkpRagdollConstraintData ragdoll:
                var group = ragdoll.m_atoms.m_ragdollMotors;
                RequireMotorSlot(index, group.m_motors.Count, group.m_isEnabled, motor);
                group.m_motors[index] = motor;
                break;
            case hkpPrismaticConstraintData prismatic:
                var linear = prismatic.m_atoms.m_motor;
                RequireMotorSlot(index, 1, linear.m_isEnabled, motor);
                linear.m_motor = motor;
                break;
            default:
                throw new NotSupportedException($"{definition.GetType().Name} has no supported editable motor slots.");
        }
    }

    private static void RequireMotorSlot(int index, int count, bool enabled, hkpConstraintMotor? motor)
    {
        if ((uint)index >= (uint)count)
            throw new ArgumentOutOfRangeException(nameof(index), "The index is outside the authored motor slots.");
        if (enabled && motor is null)
            throw new InvalidOperationException("An enabled motor slot requires a motor.");
    }
}
