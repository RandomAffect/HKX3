using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

internal sealed partial class PhysicsDataState
{
    /// \brief Projects the authored fields of a registered definition without exposing mutable native objects.
    internal AuthoredConstraintData GetAuthoredConstraintData(Constraint handle) => GetNative(handle) switch
    {
        hkpHingeConstraintData hinge => new HingeConstraintData(Frames(hinge.m_atoms.m_transforms),
            hinge.m_atoms.m_2dAng.m_freeRotationAxis),
        hkpLimitedHingeConstraintData limited => new LimitedHingeConstraintData(Frames(limited.m_atoms.m_transforms),
            limited.m_atoms.m_2dAng.m_freeRotationAxis, AngularLimit(limited.m_atoms.m_angLimit),
            AngularFriction(limited.m_atoms.m_angFriction)),
        hkpRagdollConstraintData ragdoll => new RagdollConstraintData(Frames(ragdoll.m_atoms.m_transforms),
            RagdollAngles(ragdoll.m_atoms.m_twistLimit, ragdoll.m_atoms.m_coneLimit, ragdoll.m_atoms.m_planesLimit),
            AngularFriction(ragdoll.m_atoms.m_angFriction)),
        hkpBallAndSocketConstraintData socket => ReadBallAndSocket(socket.m_atoms),
        hkpStiffSpringConstraintData spring => new StiffSpringConstraintData(
            Pivots(spring.m_atoms.m_pivots), Metres(spring.m_atoms.m_spring.m_length)),
        hkpPointToPlaneConstraintData plane => new PointToPlaneConstraintData(Frames(plane.m_atoms.m_transforms),
            plane.m_atoms.m_lin.m_axisIndex),
        hkpRotationalConstraintData rotational => new RotationalConstraintData(Rotations(rotational.m_atoms.m_rotations),
            rotational.m_atoms.m_ang.m_firstConstrainedAxis, rotational.m_atoms.m_ang.m_numConstrainedAxes),
        hkpHingeLimitsData hingeLimits => new HingeLimitsConstraintData(Rotations(hingeLimits.m_atoms.m_rotations),
            hingeLimits.m_atoms.m_2dAng.m_freeRotationAxis, AngularLimit(hingeLimits.m_atoms.m_angLimit)),
        hkpRagdollLimitsData ragdollLimits => new RagdollLimitsConstraintData(Rotations(ragdollLimits.m_atoms.m_rotations),
            RagdollAngles(ragdollLimits.m_atoms.m_twistLimit, ragdollLimits.m_atoms.m_coneLimit, ragdollLimits.m_atoms.m_planesLimit)),
        hkpPrismaticConstraintData prismatic => ReadPrismatic(prismatic.m_atoms),
        hkpWheelConstraintData wheel => ReadWheel(wheel),
        hkpPulleyConstraintData pulley => ReadPulley(pulley.m_atoms),
        hkpCogWheelConstraintData cog => ReadCogWheel(cog.m_atoms),
        hkpRackAndPinionConstraintData rack => ReadRackAndPinion(rack.m_atoms),
        hkpPointToPathConstraintData path => new PointToPathConstraintData(ReadCurve(path.m_path),
            Metres(path.m_maxFrictionForce), path.m_angularConstrainedDOF),
        hkpBreakableConstraintData breakable => new BreakableConstraintData(ChildDefinition(breakable.m_constraintData),
            breakable.m_solverResultLimit, breakable.m_removeWhenBroken, breakable.m_revertBackVelocityOnBreak,
            breakable.m_childRuntimeSize, breakable.m_childNumSolverResults),
        hkpMalleableConstraintData malleable => new MalleableConstraintData(ChildDefinition(malleable.m_constraintData),
            malleable.m_strength),
        hkpGenericConstraintData generic => ReadGeneric(generic.m_scheme),
        hkpBallSocketChainData socketChain => new BallSocketChainConstraintData(
            Snapshot(socketChain.m_infos.Select(link => Pivots(link.m_pivotInA, link.m_pivotInB))),
            socketChain.m_tau, socketChain.m_damping, socketChain.m_cfm, Metres(socketChain.m_maxErrorDistance)),
        hkpStiffSpringChainData springChain => new StiffSpringChainConstraintData(
            Snapshot(springChain.m_infos.Select(link => new StiffSpringChainLink(
                Pivots(link.m_pivotInA, link.m_pivotInB), Metres(link.m_springLength)))),
            springChain.m_tau, springChain.m_damping, springChain.m_cfm),
        hkpPoweredChainData powered => new PoweredChainConstraintData(
            Snapshot(powered.m_infos.Select(link => new PoweredChainLink(Pivots(link.m_pivotInA, link.m_pivotInB),
                link.m_aTc, link.m_bTc, link.m_switchBodies, MotorReferences(link.m_motors)))),
            powered.m_tau, powered.m_damping, powered.m_cfmLinAdd, powered.m_cfmLinMul, powered.m_cfmAngAdd,
            powered.m_cfmAngMul, Metres(powered.m_maxErrorDistance)),
        var source => new BaseConstraintData(source.GetType().Name)
    };

    /// \brief Reads full body-local frames from definition types that store a transform on each endpoint.
    internal JointEndpointFrames GetEndpointFrames(ConstraintInstance handle)
    {
        var source = GetNative(handle);
        var transforms = source.m_data switch
        {
            hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_transforms,
            hkpHingeConstraintData hinge => hinge.m_atoms.m_transforms,
            hkpLimitedHingeConstraintData limited => limited.m_atoms.m_transforms,
            hkpPointToPlaneConstraintData plane => plane.m_atoms.m_transforms,
            hkpPrismaticConstraintData prismatic => prismatic.m_atoms.m_transforms,
            hkpWheelConstraintData wheel => wheel.m_atoms.m_suspensionBase,
            hkpCogWheelConstraintData cog => cog.m_atoms.m_transforms,
            hkpRackAndPinionConstraintData rack => rack.m_atoms.m_transforms,
            _ => throw new NotSupportedException($"Constraint '{source.m_name}' uses {source.m_data!.GetType().Name}, which has no supported endpoint frames.")
        };
        return Frames(transforms, $"Constraint '{source.m_name}'");
    }

    /// \brief Reads the authored angular limits for full joints and limits-only definitions.
    internal JointLimits GetConstraintLimits(Constraint handle) => GetNative(handle) switch
    {
        hkpHingeLimitsData hinge => new HingeLimits(Degrees(hinge.m_atoms.m_angLimit.m_minAngle),
            Degrees(hinge.m_atoms.m_angLimit.m_maxAngle)),
        hkpRagdollLimitsData ragdoll => new RagdollLimits(Degrees(ragdoll.m_atoms.m_coneLimit.m_maxAngle),
            Degrees(ragdoll.m_atoms.m_planesLimit.m_minAngle), Degrees(ragdoll.m_atoms.m_planesLimit.m_maxAngle),
            Degrees(ragdoll.m_atoms.m_twistLimit.m_minAngle), Degrees(ragdoll.m_atoms.m_twistLimit.m_maxAngle)),
        var source => SkeletonPhysicsEdits.GetLimits(source)
    };

    /// \brief Returns snapshots of serialized modifier atoms in child-link order.
    internal IReadOnlyList<ConstraintModifierData> GetModifiers(ConstraintInstance handle)
    {
        var seen = new HashSet<hkpModifierConstraintAtom>(ReferenceEqualityComparer.Instance);
        var modifiers = new List<ConstraintModifierData>();
        for (var modifier = GetNative(handle).m_constraintModifiers; modifier is not null;
            modifier = modifier.m_child as hkpModifierConstraintAtom)
        {
            if (!seen.Add(modifier))
                throw new InvalidDataException("The constraint modifier chain contains a cycle.");
            var info = new ConstraintModifierInfo(_pack.GetObjectId(modifier), modifier.GetType().Name, modifier.m_type,
                modifier.m_modifierAtomSize, modifier.m_childSize, modifier.m_child?.GetType().Name);
            modifiers.Add(modifier switch
            {
                hkpCenterOfMassChangerModifierConstraintAtom center => new CenterOfMassConstraintModifierData(info,
                    Metres(center.m_displacementA), Metres(center.m_displacementB), center.m_displacementA.W, center.m_displacementB.W),
                hkpMassChangerModifierConstraintAtom mass => new MassConstraintModifierData(info, mass.m_factorA, mass.m_factorB),
                hkpMovingSurfaceModifierConstraintAtom moving => new MovingSurfaceConstraintModifierData(info,
                    Metres(moving.m_velocity), moving.m_velocity.W),
                hkpSoftContactModifierConstraintAtom soft => new SoftContactConstraintModifierData(info,
                    Metres(soft.m_maxAcceleration), soft.m_tau),
                _ => new ConstraintModifierData(info)
            });
        }

        return modifiers.AsReadOnly();
    }

    /// \brief Reads the action link carried by a serialized chain instance.
    internal ConstraintChainActionData? GetChainAction(ConstraintInstance handle) =>
        GetNative(handle) is hkpConstraintChainInstance { m_action: { } action }
            ? new ConstraintChainActionData(_pack.GetObjectId(action), action.m_name, action.m_userData) : null;

    private static BallAndSocketConstraintData ReadBallAndSocket(hkpBallAndSocketConstraintDataAtoms atoms)
    {
        var socket = atoms.m_ballSocket;
        return new BallAndSocketConstraintData(Pivots(atoms.m_pivots), socket.m_solvingMethod, socket.m_bodiesToNotify,
            socket.m_velocityStabilizationFactor, socket.m_maxImpulse, socket.m_inertiaStabilizationFactor);
    }

    private static PrismaticConstraintData ReadPrismatic(hkpPrismaticConstraintDataAtoms atoms)
    {
        var friction = atoms.m_friction;
        return new PrismaticConstraintData(Frames(atoms.m_transforms), LinearLimit(atoms.m_linLimit),
            new JointLinearFriction(friction.m_isEnabled, friction.m_frictionAxis, Metres(friction.m_maxFrictionForce)),
            atoms.m_lin0.m_axisIndex, atoms.m_lin1.m_axisIndex, atoms.m_ang.m_firstConstrainedAxis,
            atoms.m_ang.m_numConstrainedAxes);
    }

    private static WheelConstraintData ReadWheel(hkpWheelConstraintData wheel)
    {
        var atoms = wheel.m_atoms;
        return new WheelConstraintData(Frames(atoms.m_suspensionBase), Rotations(atoms.m_steeringBase),
            LinearLimit(atoms.m_lin0Limit), atoms.m_lin0Soft.m_axisIndex, atoms.m_lin0Soft.m_tau, atoms.m_lin0Soft.m_damping,
            atoms.m_lin1.m_axisIndex, atoms.m_lin2.m_axisIndex, atoms.m_2dAng.m_freeRotationAxis,
            wheel.m_initialAxleInB, wheel.m_initialSteeringAxisInB);
    }

    private static PulleyConstraintData ReadPulley(hkpPulleyConstraintDataAtoms atoms)
    {
        var pulley = atoms.m_pulley;
        return new PulleyConstraintData(Pivots(atoms.m_translations), Metres(pulley.m_fixedPivotAinWorld),
            Metres(pulley.m_fixedPivotBinWorld), Metres(pulley.m_ropeLength), pulley.m_leverageOnBodyB);
    }

    private static CogWheelConstraintData ReadCogWheel(hkpCogWheelConstraintDataAtoms atoms)
    {
        var cog = atoms.m_cogWheels;
        return new CogWheelConstraintData(Frames(atoms.m_transforms), cog.m_isScrew,
            cog.m_isScrew ? null : Metres(cog.m_cogWheelRadiusA), cog.m_isScrew ? null : Metres(cog.m_cogWheelRadiusB),
            cog.m_cogWheelRadiusA, cog.m_cogWheelRadiusB);
    }

    private static RackAndPinionConstraintData ReadRackAndPinion(hkpRackAndPinionConstraintDataAtoms atoms)
    {
        var rack = atoms.m_rackAndPinion;
        return new RackAndPinionConstraintData(Frames(atoms.m_transforms), rack.m_isScrew,
            rack.m_isScrew ? null : Metres(rack.m_pinionRadiusOrScrewPitch), rack.m_pinionRadiusOrScrewPitch);
    }

    private ConstraintCurveData? ReadCurve(hkpParametricCurve? curve) => curve switch
    {
        null => null,
        hkpLinearParametricCurve linear => new LinearConstraintCurveData(_pack.GetObjectId(linear),
            linear.m_smoothingFactor, linear.m_closedLoop, linear.m_dirNotParallelToTangentAlongWholePath,
            Snapshot(linear.m_points.Select(point => new ConstraintCurvePoint(Metres(point), point.W))),
            Snapshot(linear.m_distance.Select(Metres))),
        _ => new ConstraintCurveData(curve.GetType().Name, _pack.GetObjectId(curve))
    };

    private GenericConstraintData ReadGeneric(hkpGenericConstraintDataScheme scheme)
    {
        var info = scheme.m_info;
        return new GenericConstraintData(Snapshot(scheme.m_commands), Snapshot(scheme.m_data), MotorReferences(scheme.m_motors),
            info.m_maxSizeOfSchema, info.m_sizeOfSchemas, info.m_numSolverResults, info.m_numSolverElemTemps);
    }

    private Constraint? ChildDefinition(hkpConstraintData? child) => child is null ? null : GetConstraint(child);

    private IReadOnlyList<ConstraintMotor?> MotorReferences(IEnumerable<hkpConstraintMotor?> links) =>
        Snapshot(links.Select(link => link is null ? null : GetMotor(link)));

    private static IReadOnlyList<T> Snapshot<T>(IEnumerable<T> values) => Array.AsReadOnly(values.ToArray());

    private static Vector3 Metres(Vector4 native) => SkyrimActorUnits.ToMetres(new(native.X, native.Y, native.Z));
    private static float Metres(float native) => (float)(native / SkyrimActorUnits.GameUnitsPerMetre);
    private static float Degrees(float radians) => (float)(radians * (180 / Math.PI));

    private static JointEndpointFrames Frames(hkpSetLocalTransformsConstraintAtom frames, string location = "Constraint") => new(
        RagdollData.DecodeRigidTransform(frames.m_transformA, $"{location} endpoint A"),
        RagdollData.DecodeRigidTransform(frames.m_transformB, $"{location} endpoint B"));

    private static JointEndpointPivots Pivots(hkpSetLocalTranslationsConstraintAtom pivots) =>
        Pivots(pivots.m_translationA, pivots.m_translationB);

    private static JointEndpointPivots Pivots(Vector4 a, Vector4 b) => new(Metres(a), Metres(b));

    private static JointEndpointRotations Rotations(hkpSetLocalRotationsConstraintAtom rotations) =>
        new(ReadRotation(rotations.m_rotationA, "Constraint rotation A"), ReadRotation(rotations.m_rotationB, "Constraint rotation B"));

    private static Quaternion ReadRotation(Matrix4x4 rotation, string location)
    {
        rotation.Translation = Vector3.Zero;
        return RagdollData.DecodeRigidTransform(rotation, location).Rotation;
    }

    private static JointLinearLimit LinearLimit(hkpLinLimitConstraintAtom limit) =>
        new(limit.m_axisIndex, Metres(limit.m_min), Metres(limit.m_max));

    private static JointAngularLimit AngularLimit(hkpAngLimitConstraintAtom limit) =>
        new(limit.m_isEnabled, limit.m_limitAxis, Degrees(limit.m_minAngle), Degrees(limit.m_maxAngle), limit.m_angularLimitsTauFactor);

    private static JointConeLimit ConeLimit(hkpConeLimitConstraintAtom limit) =>
        new(new JointAngularLimit(limit.m_isEnabled, limit.m_twistAxisInA, Degrees(limit.m_minAngle), Degrees(limit.m_maxAngle),
            limit.m_angularLimitsTauFactor), limit.m_refAxisInB, limit.m_angleMeasurementMode);

    private static JointRagdollLimits RagdollAngles(hkpTwistLimitConstraintAtom twist, hkpConeLimitConstraintAtom cone,
        hkpConeLimitConstraintAtom plane) => new(
            new JointTwistLimit(new JointAngularLimit(twist.m_isEnabled, twist.m_twistAxis, Degrees(twist.m_minAngle),
                Degrees(twist.m_maxAngle), twist.m_angularLimitsTauFactor), twist.m_refAxis), ConeLimit(cone), ConeLimit(plane));

    private static JointAngularFriction AngularFriction(hkpAngFrictionConstraintAtom friction) =>
        new(friction.m_isEnabled, friction.m_firstFrictionAxis, friction.m_numFrictionAxes,
            (float)(friction.m_maxFrictionTorque / SkyrimActorUnits.SquaredLengthScale));
}
