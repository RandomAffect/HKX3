using System;
using System.IO;
using System.Numerics;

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
    internal static void EditJoint(hkpConstraintData definition, JointPhysicsEdit edit, bool preserveUnchangedComponents = false)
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
            var transformA = EncodeJointFrame(frames.A, atoms.m_transformA, preserveUnchangedComponents);
            var transformB = EncodeJointFrame(frames.B, atoms.m_transformB, preserveUnchangedComponents);
            atoms.m_transformA = transformA;
            atoms.m_transformB = transformB;
        }

        if (edit.Limits is not null)
        {
            switch (definition, edit.Limits)
            {
                case (hkpLimitedHingeConstraintData hinge, HingeLimits limits):
                    ValidateAngleRange(limits.MinDegrees, limits.MaxDegrees);
                    hinge.m_atoms.m_angLimit.m_minAngle = EncodeAngle(hinge.m_atoms.m_angLimit.m_minAngle, limits.MinDegrees);
                    hinge.m_atoms.m_angLimit.m_maxAngle = EncodeAngle(hinge.m_atoms.m_angLimit.m_maxAngle, limits.MaxDegrees);
                    break;
                case (hkpRagdollConstraintData ragdoll, RagdollLimits limits):
                    ValidateAngleRange(limits.PlaneMinDegrees, limits.PlaneMaxDegrees);
                    ValidateAngleRange(limits.TwistMinDegrees, limits.TwistMaxDegrees);
                    if (!float.IsFinite(limits.ConeMaxDegrees) || limits.ConeMaxDegrees < 0 || limits.ConeMaxDegrees > 180)
                        throw new ArgumentOutOfRangeException(nameof(edit), "The cone half-angle must be in [0, 180] degrees.");
                    ragdoll.m_atoms.m_coneLimit.m_maxAngle = EncodeAngle(ragdoll.m_atoms.m_coneLimit.m_maxAngle, limits.ConeMaxDegrees);
                    ragdoll.m_atoms.m_planesLimit.m_minAngle = EncodeAngle(ragdoll.m_atoms.m_planesLimit.m_minAngle, limits.PlaneMinDegrees);
                    ragdoll.m_atoms.m_planesLimit.m_maxAngle = EncodeAngle(ragdoll.m_atoms.m_planesLimit.m_maxAngle, limits.PlaneMaxDegrees);
                    ragdoll.m_atoms.m_twistLimit.m_minAngle = EncodeAngle(ragdoll.m_atoms.m_twistLimit.m_minAngle, limits.TwistMinDegrees);
                    ragdoll.m_atoms.m_twistLimit.m_maxAngle = EncodeAngle(ragdoll.m_atoms.m_twistLimit.m_maxAngle, limits.TwistMaxDegrees);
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

        float EncodeAngle(float native, float degrees) => preserveUnchangedComponents && ToDegrees(native).Equals(degrees)
            ? native : ToRadians(degrees);
    }

    /// \brief Preserves the native lanes that a partial edit supplied from its decoded baseline.
    private static Matrix4x4 EncodeJointFrame(RigidTransform placement, Matrix4x4 original, bool preserveUnchangedComponents)
    {
        if (!preserveUnchangedComponents)
            return SkeletonColliderEdits.EncodePlacement(placement, original);

        var baseline = RagdollData.DecodeRigidTransform(original, "Joint endpoint frame");
        if (placement == baseline)
            return original;

        var encoded = SkeletonColliderEdits.EncodePlacement(placement, original);
        var translation = encoded.Translation;
        for (int axis = 0; axis < 3; axis++)
            if (placement.TranslationMetres[axis].Equals(baseline.TranslationMetres[axis]))
                translation[axis] = original.Translation[axis];

        if (placement.Rotation == baseline.Rotation)
            encoded = original;
        encoded.Translation = translation;
        return encoded;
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
        if (joint is hkpConstraintChainInstance || definition is hkpConstraintChainData)
            throw new NotSupportedException("Relinking a chain requires its ordered body endpoints.");
        if (joint[0] is not hkpRigidBody || joint[1] is not hkpRigidBody || ReferenceEquals(joint[0], joint[1]))
            throw new InvalidDataException("A joint requires two distinct rigid-body endpoints.");
        var current = joint.m_data;
        if (current is not null && current.GetType() != definition.GetType()
            && !(current is (hkpHingeConstraintData or hkpLimitedHingeConstraintData)
                && definition is (hkpHingeConstraintData or hkpLimitedHingeConstraintData)))
            throw new ArgumentException($"A {definition.GetType().Name} definition is incompatible with {current.GetType().Name}.", nameof(definition));
    }

    private static void ValidateAngleRange(float minimum, float maximum)
    {
        if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum < -180 || maximum > 180 || minimum > maximum)
            throw new ArgumentException("Angular limits must be ordered and in [-180, 180] degrees.");
    }

    private static float ToRadians(float degrees) => (float)(degrees * (Math.PI / 180));

    internal static float ToDegrees(float radians) => (float)(radians * (180 / Math.PI));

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
