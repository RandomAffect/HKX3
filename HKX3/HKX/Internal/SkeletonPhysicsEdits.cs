using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Applies physics edits to a private staged HKX graph using the Skyrim SE actor unit profile.
internal static partial class SkeletonPhysicsEdits
{
    /// \brief Reads the authored angular limits for supported concrete definitions.
    internal static JointLimits GetLimits(hkpConstraintData definition) => definition switch
    {
        hkpLimitedHingeConstraintData hinge => new HingeLimits(
            ToDegrees(hinge.m_atoms.m_angLimit.m_minAngle), ToDegrees(hinge.m_atoms.m_angLimit.m_maxAngle)),
        hkpRagdollConstraintData ragdoll => new RagdollLimits(
            ToDegrees(ragdoll.m_atoms.m_coneLimit.m_maxAngle),
            ToDegrees(ragdoll.m_atoms.m_planesLimit.m_minAngle), ToDegrees(ragdoll.m_atoms.m_planesLimit.m_maxAngle),
            ToDegrees(ragdoll.m_atoms.m_twistLimit.m_minAngle), ToDegrees(ragdoll.m_atoms.m_twistLimit.m_maxAngle)),
        _ => throw new NotSupportedException($"{definition.GetType().Name} has no supported angular-limit fields.")
    };

    /// \brief Changes one definition without replacing the records or links shared by its instances.
    internal static void EditJoint(hkpConstraintData definition, JointPhysicsEdit edit)
    {
        if (edit.Frames is { } frames)
        {
            var atoms = definition switch
            {
                hkpLimitedHingeConstraintData hinge => hinge.m_atoms.m_transforms,
                hkpHingeConstraintData hinge => hinge.m_atoms.m_transforms,
                hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_transforms,
                _ => throw new NotSupportedException($"{definition.GetType().Name} has no supported authored frame fields.")
            };
            var transformA = SkeletonColliderEdits.EncodePlacement(frames.A, atoms.m_transformA);
            var transformB = SkeletonColliderEdits.EncodePlacement(frames.B, atoms.m_transformB);
            atoms.m_transformA = transformA;
            atoms.m_transformB = transformB;
        }

        if (edit.Limits is not null)
        {
            switch (definition, edit.Limits)
            {
                case (hkpLimitedHingeConstraintData hinge, HingeLimits limits):
                    ValidateAngleRange(limits.MinDegrees, limits.MaxDegrees);
                    hinge.m_atoms.m_angLimit.m_minAngle = ToRadians(limits.MinDegrees);
                    hinge.m_atoms.m_angLimit.m_maxAngle = ToRadians(limits.MaxDegrees);
                    break;
                case (hkpRagdollConstraintData ragdoll, RagdollLimits limits):
                    ValidateAngleRange(limits.PlaneMinDegrees, limits.PlaneMaxDegrees);
                    ValidateAngleRange(limits.TwistMinDegrees, limits.TwistMaxDegrees);
                    if (!float.IsFinite(limits.ConeMaxDegrees) || limits.ConeMaxDegrees < 0 || limits.ConeMaxDegrees > 180)
                        throw new ArgumentOutOfRangeException(nameof(edit), "The cone half-angle must be in [0, 180] degrees.");
                    ragdoll.m_atoms.m_coneLimit.m_maxAngle = ToRadians(limits.ConeMaxDegrees);
                    ragdoll.m_atoms.m_planesLimit.m_minAngle = ToRadians(limits.PlaneMinDegrees);
                    ragdoll.m_atoms.m_planesLimit.m_maxAngle = ToRadians(limits.PlaneMaxDegrees);
                    ragdoll.m_atoms.m_twistLimit.m_minAngle = ToRadians(limits.TwistMinDegrees);
                    ragdoll.m_atoms.m_twistLimit.m_maxAngle = ToRadians(limits.TwistMaxDegrees);
                    break;
                default:
                    throw new NotSupportedException($"{edit.Limits.GetType().Name} does not apply to {definition.GetType().Name}.");
            }
        }

        if (edit.MaxFrictionTorqueNewtonMetres is float torque)
        {
            var atom = definition switch
            {
                hkpLimitedHingeConstraintData hinge => hinge.m_atoms.m_angFriction,
                hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_angFriction,
                _ => throw new NotSupportedException($"{definition.GetType().Name} has no supported angular friction field.")
            };
            atom.m_maxFrictionTorque = EncodeTorque(RequireNonnegative(torque, nameof(edit)), nameof(edit));
        }
    }

    /// \brief Copies the authored definition and clears its motor assignments and enable controls.
    internal static hkpConstraintData CopyConstraintDefinition(hkpConstraintData source)
    {
        using var stream = new MemoryStream();
        Util.WriteXML(new PackFile(HKXHeader.SkyrimSE(), source, []), stream);
        stream.Position = 0;
        var copy = Util.ReadXML(stream);
        var definition = (hkpConstraintData)copy.Root;
        switch (definition)
        {
            case hkpLimitedHingeConstraintData hinge:
                hinge.m_atoms.m_angMotor.m_isEnabled = false;
                hinge.m_atoms.m_angMotor.m_motor = null;
                break;
            case hkpRagdollConstraintData ragdoll:
                ragdoll.m_atoms.m_ragdollMotors.m_isEnabled = false;
                Array.Clear(ragdoll.m_atoms.m_ragdollMotors.m_motors.Storage);
                break;
            case hkpPrismaticConstraintData prismatic:
                prismatic.m_atoms.m_motor.m_isEnabled = false;
                prismatic.m_atoms.m_motor.m_motor = null;
                break;
            case hkpPoweredChainData:
                throw new NotSupportedException("A powered chain requires its motor slots and cannot be copied as a disabled joint.");
        }
        if (copy.GetRootDefinitions().Count != 1)
            throw new NotSupportedException($"Copying {source.GetType().Name} requires preserving external definition links.");
        return definition;
    }

    /// \brief Creates a distinct definition and assigns it to one compatible instance.
    internal static hkpConstraintData CopyConstraintAndSetLink(hkpConstraintData source, hkpConstraintInstance joint)
    {
        ValidateConstraintLink(joint, source);
        var copy = CopyConstraintDefinition(source);
        joint.m_data = copy;
        return copy;
    }

    /// \brief Changes one instance's definition link and returns the previous definition.
    internal static hkpConstraintData? SetConstraintDefinitionLink(hkpConstraintInstance joint, hkpConstraintData definition)
    {
        ValidateConstraintLink(joint, definition);
        var previous = joint.m_data;
        joint.m_data = definition;
        return previous;
    }

    private static void ValidateConstraintLink(hkpConstraintInstance joint, hkpConstraintData definition)
    {
        if (joint[0] is not hkpRigidBody || joint[1] is not hkpRigidBody || ReferenceEquals(joint[0], joint[1]))
            throw new InvalidDataException("A joint requires two distinct rigid-body endpoints.");
        var current = joint.m_data;
        if (current is not null && current.GetType() != definition.GetType()
            && !(current is (hkpHingeConstraintData or hkpLimitedHingeConstraintData)
                && definition is (hkpHingeConstraintData or hkpLimitedHingeConstraintData)))
            throw new ArgumentException($"A {definition.GetType().Name} definition is incompatible with {current.GetType().Name}.", nameof(definition));
    }

    /// \brief Returns the native slots in authored order for supported motor-bearing definitions.
    internal static IReadOnlyList<hkpConstraintMotor?> GetMotorSlots(hkpConstraintData definition) => definition switch
    {
        hkpLimitedHingeConstraintData hinge => [hinge.m_atoms.m_angMotor.m_motor],
        hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_ragdollMotors.m_motors,
        hkpPrismaticConstraintData prismatic => [prismatic.m_atoms.m_motor.m_motor],
        hkpPoweredChainData chain => chain.m_infos.SelectMany(info => info.m_motors).ToArray(),
        _ => []
    };

    /// \brief Identifies the definitions for which the motor editing profile has verified angular units.
    internal static bool IsAngularMotorDefinition(hkpConstraintData definition) =>
        definition is hkpLimitedHingeConstraintData or hkpRagdollConstraintData;

    /// \brief Reads a position motor from an angular joint slot.
    internal static ConstraintMotorDefinition GetMotorDefinition(hkpConstraintMotor motor) => motor switch
    {
        hkpPositionConstraintMotor position => new PositionConstraintMotorDefinition(
            DecodeTorque(position.m_minForce), DecodeTorque(position.m_maxForce),
            position.m_tau, position.m_damping, position.m_proportionalRecoveryVelocity,
            ToDegrees(position.m_constantRecoveryVelocity)),
        _ => throw new NotSupportedException($"{motor.GetType().Name} has no supported authored motor parameter profile.")
    };

    /// \brief Creates one motor and publishes it only by linking a verified angular slot.
    internal static hkpConstraintMotor CreateMotorAndSetLink(ConstraintMotorDefinition definition,
        hkpConstraintData constraint, int index)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition is not PositionConstraintMotorDefinition position)
            throw new NotSupportedException($"{definition.GetType().Name} has no supported motor builder.");
        var motor = new hkpPositionConstraintMotor { m_type = (sbyte)MotorType.TYPE_POSITION };
        EditMotor(motor, new PositionConstraintMotorPatch(position.MinTorqueNewtonMetres, position.MaxTorqueNewtonMetres,
            position.Tau, position.Damping, position.ProportionalRecoveryVelocity, position.ConstantRecoveryVelocityDegreesPerSecond));
        SetMotorLink(constraint, index, motor);
        return motor;
    }

    /// \brief Applies a patch to one motor already bound to verified angular slots.
    internal static void EditMotor(hkpConstraintMotor motor, ConstraintMotorPatch patch)
    {
        ArgumentNullException.ThrowIfNull(patch);
        if (motor is not hkpPositionConstraintMotor position || patch is not PositionConstraintMotorPatch edit)
            throw new NotSupportedException($"{patch.GetType().Name} does not apply to {motor.GetType().Name}.");

        float minimum = edit.MinTorqueNewtonMetres is float min ? EncodeTorque(min, nameof(patch)) : position.m_minForce;
        float maximum = edit.MaxTorqueNewtonMetres is float max ? EncodeTorque(max, nameof(patch)) : position.m_maxForce;
        if ((edit.MinTorqueNewtonMetres.HasValue || edit.MaxTorqueNewtonMetres.HasValue) && !(minimum <= maximum))
            throw new ArgumentException("The motor's minimum torque must not exceed its maximum torque.", nameof(patch));
        position.m_minForce = minimum;
        position.m_maxForce = maximum;
        if (edit.Tau is float tau)
            position.m_tau = RequireUnitInterval(tau, nameof(patch));
        if (edit.Damping is float damping)
            position.m_damping = RequireUnitInterval(damping, nameof(patch));
        if (edit.ProportionalRecoveryVelocity is float proportional)
            position.m_proportionalRecoveryVelocity = RequireNonnegative(proportional, nameof(patch));
        if (edit.ConstantRecoveryVelocityDegreesPerSecond is float constant)
            position.m_constantRecoveryVelocity = ToRadians(RequireNonnegative(constant, nameof(patch)));
    }

    /// \brief Updates a motor slot while retaining its constraint's authored controls.
    internal static hkpConstraintMotor? SetMotorLink(hkpConstraintData definition, int index, hkpConstraintMotor? motor)
    {
        switch (definition)
        {
            case hkpLimitedHingeConstraintData hinge:
            {
                if (index != 0)
                    throw new ArgumentOutOfRangeException(nameof(index), "A limited hinge has one motor slot at index zero.");
                var slot = hinge.m_atoms.m_angMotor;
                if (motor is null && slot.m_isEnabled)
                    throw new InvalidOperationException("An enabled hinge motor slot requires a motor.");
                var previous = slot.m_motor;
                slot.m_motor = motor;
                return previous;
            }
            case hkpRagdollConstraintData ragdoll:
            {
                var atom = ragdoll.m_atoms.m_ragdollMotors;
                if ((uint)index >= (uint)atom.m_motors.Count)
                    throw new ArgumentOutOfRangeException(nameof(index), "The ragdoll motor slot is outside the stored array.");
                if (motor is null && atom.m_isEnabled)
                    throw new InvalidOperationException("An enabled ragdoll motor slot requires a motor.");
                var previous = atom.m_motors[index];
                atom.m_motors[index] = motor;
                return previous;
            }
            default:
                throw new NotSupportedException($"{definition.GetType().Name} has no supported editable angular slots.");
        }
    }

    private static void ValidateAngleRange(float minimum, float maximum)
    {
        if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum < -180 || maximum > 180 || minimum > maximum)
            throw new ArgumentException("Angular limits must be ordered and in [-180, 180] degrees.");
    }

    private static float ToRadians(float degrees) => (float)(degrees * (Math.PI / 180));

    private static float ToDegrees(float radians) => (float)(radians * (180 / Math.PI));

    private static float EncodeTorque(float torque, string parameterName) =>
        RequireFinite((float)(torque * SkyrimActorUnits.SquaredLengthScale), parameterName);

    private static float DecodeTorque(float torque) => (float)(torque / SkyrimActorUnits.SquaredLengthScale);

    private static float RequireFinite(float value, string parameterName)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameterName, "The supplied value must be finite in HKX units.");
        return value;
    }

    private static float RequireNonnegative(float value, string parameterName)
    {
        if (RequireFinite(value, parameterName) < 0)
            throw new ArgumentOutOfRangeException(parameterName, "The supplied value must be nonnegative.");
        return value;
    }

    private static float RequireUnitInterval(float value, string parameterName)
    {
        if (!float.IsFinite(value) || value < 0 || value > 1)
            throw new ArgumentOutOfRangeException(parameterName, "The supplied coefficient must be in [0, 1].");
        return value;
    }
}
