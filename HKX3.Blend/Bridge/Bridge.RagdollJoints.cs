using System;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record JoltJoint(string ObjectId, string DefinitionObjectId, string? Name, string TypeName,
        string InstanceType, byte Priority, bool WantRuntime, string BodyAObjectId, string BodyBObjectId,
        string[] OrderedBodyObjectIds, JoltJointMotorSlot[] MotorSlots, JoltJointModifier[] Modifiers,
        string Kind = "unsupported", JoltJointFrame? FrameA = null, JoltJointFrame? FrameB = null,
        byte? FreeRotationAxis = null, JoltAngularLimit? HingeLimit = null, JoltRagdollLimits? RagdollLimits = null,
        JoltLinearLimit? LinearTravelLimit = null, int[]? LinearConstraintAxes = null, byte? AngularFirstAxis = null,
        byte? AngularAxisCount = null, JointAngularFriction? AngularFriction = null, JointLinearFriction? LinearFriction = null,
        JoltBallSocket? BallSocket = null, JoltStabilization? Stabilization = null, string? Issue = null);

    private sealed record JoltJointFrame(float[]? TranslationMetres, float[] RotationXyzw);

    private sealed record JoltAngularLimit(byte EnabledCode, byte AxisInA, byte AxisInB, byte? ReferenceAxis,
        byte? MeasurementMode, float MinDegrees, float MaxDegrees, float NativeMinRadians, float NativeMaxRadians,
        float TauFactor, byte? NativeAngleOffsetIndex);

    private sealed record JoltRagdollLimits(JoltAngularLimit Twist, JoltAngularLimit Cone, JoltAngularLimit Plane);

    private sealed record JoltLinearLimit(byte Axis, float MinMetres, float MaxMetres, float NativeMin, float NativeMax);

    private sealed record JoltBallSocket(byte SolvingMethod, byte BodiesToNotify, byte NativeVelocityStabilizationFactor,
        float NativeMaxImpulse, float InertiaStabilizationFactor);

    private sealed record JoltStabilization(bool Enabled, float NativeMaxAngleRadians);

    private sealed record JoltJointMotorSlot(int Index, string? MotorObjectId, string? MotorType, string Coordinate,
        int? AxisIndex, bool? Enabled, float? TargetAngleDegrees, float? TargetPositionMetres, float? NativeTarget,
        float[]? TargetOrientation, int? ChainLinkIndex, bool? SwitchBodies, JoltMotorParameters? MetricParameters,
        object? NativeDefinition, short? NativeAngularLimitSolverResultOffset, float? SpringStiffness, float? SpringDamping);

    /// \brief Effort and rates use newtons and metres per second for linear slots, or newton-metres and degrees per second for angular slots.
    private sealed record JoltMotorParameters(string Kind, float? MinEffort, float? MaxEffort, float? Tau = null,
        float? Damping = null, float? ProportionalRecoveryVelocity = null, float? ConstantRecoveryVelocity = null,
        float? VelocityTarget = null, bool? UseVelocityTargetFromConstraintTargets = null);

    private sealed record JoltJointModifier(string ObjectId, string TypeName, ushort NativeAtomType,
        ushort NativeAtomSize, ushort NativeChildSize, string? ChildAtomTypeName, object? Parameters);

    /// \brief Detaches geometry and authored controls without requiring all instances to run in Jolt.
    private static JoltJoint ReadJoltJoint(ConstraintInstance joint, PhysicsDataState physics)
    {
        var definition = joint.Definition;
        var native = physics.GetNative(definition);
        var (a, b) = joint.Endpoints;
        var result = new JoltJoint(joint.ObjectId, definition.ObjectId, joint.Name, definition.TypeName,
            joint.TypeName, joint.Priority, physics.GetNative(joint).m_wantRuntime, a.ObjectId, b.ObjectId,
            joint.OrderedBodies.Select(body => body.ObjectId).ToArray(), [], []);
        try
        {
            result = result with { Modifiers = joint.GetModifiers().Select(ReadJoltModifier).ToArray() };
            (float? Target, short? LimitResultOffset) motorGeometry = native switch
            {
                hkpLimitedHingeConstraintData hinge => (hinge.m_atoms.m_angMotor.m_targetAngle,
                    hinge.m_atoms.m_angMotor.m_correspondingAngLimitSolverResultOffset),
                hkpPrismaticConstraintData slider => (slider.m_atoms.m_motor.m_targetPosition, null),
                _ => (null, null)
            };
            result = result with
            {
                MotorSlots = definition.MotorSlots.Select(slot => ReadJoltMotorSlot(slot, motorGeometry.Target,
                    motorGeometry.LimitResultOffset)).ToArray()
            };
            // Typed geometry supplies metric transforms and controls. Native records supply the exact
            // bound lanes and solver metadata that the public geometry model does not expose.
            result = (definition.GetAuthoredData(), native) switch
            {
                (BallAndSocketConstraintData point, hkpBallAndSocketConstraintData raw) => WithPivotFrames(result, "point", new JointEndpointFrames(
                    new RigidTransform(point.Pivots.AInMetres, Quaternion.Identity),
                    new RigidTransform(point.Pivots.BInMetres, Quaternion.Identity)),
                    raw.m_atoms.m_ballSocket, raw.m_atoms.m_setupStabilization),
                (HingeConstraintData hinge, hkpHingeConstraintData raw) => WithPivotFrames(result, "hinge", hinge.Frames,
                    raw.m_atoms.m_ballSocket, raw.m_atoms.m_setupStabilization) with
                    { FreeRotationAxis = hinge.FreeRotationAxis },
                (LimitedHingeConstraintData hinge, hkpLimitedHingeConstraintData raw) => WithPivotFrames(result, "limitedHinge", hinge.Frames,
                    raw.m_atoms.m_ballSocket, raw.m_atoms.m_setupStabilization) with
                {
                    FreeRotationAxis = hinge.FreeRotationAxis,
                    HingeLimit = ReadJoltHingeLimit(hinge.Limit, raw.m_atoms.m_angLimit),
                    AngularFriction = hinge.Friction
                },
                (RagdollConstraintData ragdoll, hkpRagdollConstraintData raw) => WithPivotFrames(result, "ragdoll", ragdoll.Frames,
                    raw.m_atoms.m_ballSocket, raw.m_atoms.m_setupStabilization) with
                {
                    RagdollLimits = ReadJoltRagdollLimits(ragdoll.Limits, raw.m_atoms.m_twistLimit,
                        raw.m_atoms.m_coneLimit, raw.m_atoms.m_planesLimit),
                    AngularFriction = ragdoll.Friction
                },
                (PrismaticConstraintData slider, hkpPrismaticConstraintData raw) => WithPivotFrames(result, "prismatic", slider.Frames) with
                {
                    LinearTravelLimit = new JoltLinearLimit(slider.Limit.Axis, slider.Limit.MinMetres,
                        slider.Limit.MaxMetres, raw.m_atoms.m_linLimit.m_min, raw.m_atoms.m_linLimit.m_max),
                    LinearConstraintAxes = [slider.LinearAxis0, slider.LinearAxis1],
                    AngularFirstAxis = slider.FirstConstrainedAngularAxis,
                    AngularAxisCount = slider.ConstrainedAngularAxisCount,
                    LinearFriction = slider.Friction
                },
                (HingeLimitsConstraintData hinge, hkpHingeLimitsData raw) => WithRotationFrames(result, "hingeLimits", hinge.Rotations) with
                    { FreeRotationAxis = hinge.FreeRotationAxis, HingeLimit = ReadJoltHingeLimit(hinge.Limit, raw.m_atoms.m_angLimit) },
                (RagdollLimitsConstraintData ragdoll, hkpRagdollLimitsData raw) => WithRotationFrames(result, "ragdollLimits", ragdoll.Rotations) with
                {
                    RagdollLimits = ReadJoltRagdollLimits(ragdoll.Limits, raw.m_atoms.m_twistLimit,
                        raw.m_atoms.m_coneLimit, raw.m_atoms.m_planesLimit)
                },
                _ => result
            };
            return result with { Issue = ValidateJoltJoint(result) };
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return result with { Issue = error.Message };
        }
    }

    private static JoltJoint WithPivotFrames(JoltJoint joint, string kind, JointEndpointFrames frames,
        hkpBallSocketConstraintAtom? socket = null, hkpSetupStabilizationAtom? setup = null) => joint with
    {
        Kind = kind,
        FrameA = new JoltJointFrame(PreviewVector(frames.A.TranslationMetres), QuaternionLanes(frames.A.Rotation)),
        FrameB = new JoltJointFrame(PreviewVector(frames.B.TranslationMetres), QuaternionLanes(frames.B.Rotation)),
        BallSocket = socket is null ? null : new JoltBallSocket(socket.m_solvingMethod, socket.m_bodiesToNotify,
            socket.m_velocityStabilizationFactor, socket.m_maxImpulse, socket.m_inertiaStabilizationFactor),
        Stabilization = setup is null ? null : new JoltStabilization(setup.m_enabled, setup.m_maxAngle)
    };

    private static JoltJoint WithRotationFrames(JoltJoint joint, string kind, JointEndpointRotations rotations) => joint with
    {
        Kind = kind,
        FrameA = new JoltJointFrame(null, QuaternionLanes(rotations.A)),
        FrameB = new JoltJointFrame(null, QuaternionLanes(rotations.B))
    };

    private static float[] QuaternionLanes(Quaternion value) => [value.X, value.Y, value.Z, value.W];

    private static JoltAngularLimit ReadJoltAngularLimit(JointAngularLimit limit, byte axisInB, float min, float max,
        byte? referenceAxis = null, byte? mode = null, byte? offset = null) => new(limit.EnabledCode, limit.Axis,
        axisInB, referenceAxis, mode, limit.MinDegrees, limit.MaxDegrees, min, max, limit.TauFactor, offset);

    private static JoltAngularLimit ReadJoltHingeLimit(JointAngularLimit limit, hkpAngLimitConstraintAtom native) =>
        ReadJoltAngularLimit(limit, limit.Axis, native.m_minAngle, native.m_maxAngle);

    private static JoltRagdollLimits ReadJoltRagdollLimits(JointRagdollLimits limits, hkpTwistLimitConstraintAtom twist,
        hkpConeLimitConstraintAtom cone, hkpConeLimitConstraintAtom plane) => new(
        ReadJoltAngularLimit(limits.Twist.Limit, limits.Twist.Limit.Axis, twist.m_minAngle, twist.m_maxAngle, limits.Twist.ReferenceAxis),
        ReadJoltConeLimit(limits.Cone, cone), ReadJoltConeLimit(limits.Plane, plane));

    private static JoltAngularLimit ReadJoltConeLimit(JointConeLimit limit, hkpConeLimitConstraintAtom native) => ReadJoltAngularLimit(
        limit.Limit, limit.ReferenceAxisInB, native.m_minAngle, native.m_maxAngle, mode: limit.MeasurementMode,
        offset: native.m_memOffsetToAngleOffset);

    private static JoltJointMotorSlot ReadJoltMotorSlot(MotorSlotInfo slot, float? nativeTarget, short? limitResultOffset)
    {
        var motor = slot.Motor;
        var native = motor?.GetNativeDefinition();
        var (stiffness, damping) = ReadJoltSpringCoefficients(slot.Coordinate, native);
        return new JoltJointMotorSlot(slot.Slot.Index, motor?.ObjectId, motor?.TypeName,
            slot.Coordinate.ToString().ToLowerInvariant(), slot.AxisIndex, slot.Enabled, slot.TargetAngleDegrees,
            slot.TargetPositionMetres, nativeTarget,
            slot.TargetOrientation is { } matrix ? [matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
                matrix.M31, matrix.M32, matrix.M33] : null,
            slot.ChainLinkIndex, slot.SwitchBodies, native is null ? null : ReadJoltMotorParameters(slot, native), native,
            limitResultOffset, stiffness, damping);
    }

    /// \brief Resolves motor parameters in the metric coordinate of the referring slot.
    private static JoltMotorParameters ReadJoltMotorParameters(MotorSlotInfo slot, NativeConstraintMotorDefinition definition)
    {
        var effort = slot.GetEffortLimits();
        var result = new JoltMotorParameters("unsupported", FiniteOrNull(effort?.Minimum), FiniteOrNull(effort?.Maximum));
        return definition switch
        {
            NativePositionConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_POSITION } position => result with
            {
                Kind = "position", Tau = FiniteOrNull(position.Tau), Damping = FiniteOrNull(position.Damping),
                ProportionalRecoveryVelocity = FiniteOrNull(position.ProportionalRecoveryVelocity),
                ConstantRecoveryVelocity = FiniteOrNull(slot.GetConstantRecoveryVelocity())
            },
            VelocityConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_VELOCITY } velocity => result with
            {
                Kind = "velocity", Tau = FiniteOrNull(velocity.Tau), VelocityTarget = FiniteOrNull(slot.GetVelocityTarget()),
                UseVelocityTargetFromConstraintTargets = velocity.UseVelocityTargetFromConstraintTargets
            },
            SpringDamperConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_SPRING_DAMPER } => result with
            { Kind = "springDamper" },
            CallbackConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_CALLBACK } => result with { Kind = "callback" },
            _ => result
        };
    }

    /// \brief Converts linear spring gains and projects angular gains in torque per radian for the Jolt preview.
    private static (float? Stiffness, float? Damping) ReadJoltSpringCoefficients(MotorCoordinate coordinate,
        NativeConstraintMotorDefinition? native)
    {
        if (native is not SpringDamperConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_SPRING_DAMPER } spring ||
            coordinate == MotorCoordinate.Unspecified)
            return (null, null);
        // Linear effort and displacement share a length scale. Radians are dimensionless, so the
        // angular preview uses the torque scale for both raw gains. Havok's angular response may differ.
        double divisor = coordinate == MotorCoordinate.Angular ? SkyrimActorUnits.SquaredLengthScale : 1d;
        return (FiniteOrNull((float)(spring.SpringConstantNative / divisor)),
            FiniteOrNull((float)(spring.SpringDampingNative / divisor)));
    }

    private static JoltJointModifier ReadJoltModifier(ConstraintModifierData modifier)
    {
        var info = modifier.Info;
        object? parameters = modifier switch
        {
            CenterOfMassConstraintModifierData center => new
            {
                DisplacementAMetres = MotionVector(center.DisplacementAMetres),
                DisplacementBMetres = MotionVector(center.DisplacementBMetres), center.NativeWA, center.NativeWB
            },
            MassConstraintModifierData mass => new
            {
                NativeFactorA = VectorLanes(mass.NativeFactorA), NativeFactorB = VectorLanes(mass.NativeFactorB)
            },
            MovingSurfaceConstraintModifierData moving => new { VelocityMetresPerSecond = MotionVector(moving.VelocityMetresPerSecond), moving.NativeW },
            SoftContactConstraintModifierData soft => new { soft.MaxAccelerationMetresPerSecondSquared, soft.NativeTau },
            _ => null
        };
        return new JoltJointModifier(info.ObjectId, info.TypeName, info.NativeAtomType, info.NativeAtomSize,
            info.NativeChildSize, info.ChildAtomTypeName, parameters);
    }

    private static float[] VectorLanes(Vector4 value) => [value.X, value.Y, value.Z, value.W];

    /// \brief Rejects unsupported instance features and invalid active geometry while retaining the original lanes.
    private static string? ValidateJoltJoint(JoltJoint joint)
    {
        if (joint.InstanceType != nameof(hkpConstraintInstance) || joint.OrderedBodyObjectIds.Length != 2)
            return $"Constraint instance type {joint.InstanceType} is unsupported.";
        if (joint.BodyAObjectId == joint.BodyBObjectId)
            return "The constraint has the same rigid body at both endpoints.";
        if (joint.Modifiers is [var modifier, ..])
            return $"Constraint modifier {modifier.TypeName} ({modifier.ObjectId}) is unsupported.";
        if (joint.Kind == "unsupported")
            return $"Constraint definition {joint.TypeName} is unsupported.";
        if (joint.FreeRotationAxis is > 2)
            return $"The joint has an invalid free rotation axis {joint.FreeRotationAxis}.";
        if (joint.LinearTravelLimit is { } travel &&
            (travel.Axis > 2 || !float.IsFinite(travel.MinMetres) || !float.IsFinite(travel.MaxMetres) || travel.MinMetres > travel.MaxMetres))
            return "The joint has an invalid linear interval.";
        if (joint is { LinearConstraintAxes: [var first, var second], LinearTravelLimit: { } linear } &&
            (first > 2 || second > 2 || first == second || first == linear.Axis || second == linear.Axis))
            return "The prismatic joint has invalid constrained linear axes.";
        if (joint.AngularAxisCount is > 0 && joint.AngularFirstAxis + joint.AngularAxisCount > 3)
            return "The prismatic joint has an invalid constrained angular axis range.";
        if (joint.HingeLimit is { } hinge)
            return ValidateJoltAngularLimit(hinge, "hinge");
        if (joint.RagdollLimits is { } ragdoll)
            return ValidateJoltAngularLimit(ragdoll.Twist, "twist") ?? ValidateJoltAngularLimit(ragdoll.Cone, "cone")
                ?? ValidateJoltAngularLimit(ragdoll.Plane, "plane");
        return null;
    }

    private static string? ValidateJoltAngularLimit(JoltAngularLimit limit, string label)
    {
        if (limit.EnabledCode == 0)
            return null;
        if (limit.AxisInA > 2 || limit.AxisInB > 2 || limit.ReferenceAxis is > 2 || limit.ReferenceAxis == limit.AxisInA)
            return $"The enabled {label} atom has invalid axis indices.";
        if (limit.MeasurementMode is > 1)
            return $"The enabled {label} atom has unsupported measurement mode {limit.MeasurementMode}.";
        if (!float.IsFinite(limit.NativeMinRadians) || !float.IsFinite(limit.NativeMaxRadians))
            return $"The enabled {label} atom has nonfinite bounds.";
        return null;
    }
}
