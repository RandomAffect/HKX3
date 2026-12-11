using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;

namespace HKX3.Blend;

public static partial class Bridge
{
    private const string LegacyNativeFilterWarning = "The native preview approximates Havok collision filters and contact response.";

    private sealed record PreviewSnapshot(int SchemaVersion, string RootObjectId, string PersistedSnapshotSha256,
        string RagdollObjectId, string SkeletonObjectId, PreviewBody[] Bodies, PreviewJoint[] Joints,
        PreviewCollisionFilter CollisionFilter, string[] Warnings, string[] NativeWarnings, string[] LegacyNativeWarnings);

    private sealed record PreviewBody(string ObjectId, string? Name, string MotionType, float? MassKilograms,
        float[] CenterOfMassMetres, float Friction, float Restitution, float LinearDamping, float AngularDamping,
        PreviewShape? Shape, float[][]? InertiaAtCenterOfMassKgM2, float? GravityMultiplier, float? TimeFactor,
        CollisionFilterSpec Filter, string ResponseType, PreviewContactLeaf[] ContactLeaves, string? ContactIssue);

    private sealed record PreviewContactLeaf(string ShapeObjectId, string OccurrencePath, PreviewShape Shape,
        [property: JsonIgnore] RigidTransform BodyFromShape)
    {
        public PreviewFrame Frame => ReadPreviewFrame(BodyFromShape);
    }

    private sealed record PreviewCollisionFilter(string Kind, uint[]? LayerMasks = null, string? NativeType = null);

    private sealed record PreviewShape(string Kind, float? RadiusMetres = null, float[]? PointAMetres = null,
        float[]? PointBMetres = null, float[]? HalfExtentsMetres = null, float? ConvexRadiusMetres = null,
        PreviewFrame? Frame = null, PreviewShape? Child = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float[][]? VerticesMetres = null);

    private sealed record PreviewFrame(float[] TranslationMetres, float[] RotationXyzw);

    private sealed record PreviewJoint(string ObjectId, string? Name, string Kind, string BodyAObjectId,
        string BodyBObjectId, PreviewFrame FrameA, PreviewFrame FrameB, PreviewMotor[] Motors,
        byte? FreeRotationAxis = null, PreviewAngularLimit? HingeLimit = null, PreviewRagdollLimits? RagdollLimits = null,
        PreviewAngularFriction? AngularFriction = null, PreviewLinearLimit? LinearTravelLimit = null,
        PreviewLinearFriction? LinearFriction = null, int[]? LinearConstraintAxes = null, int[]? AngularConstraintAxes = null);

    private sealed record PreviewAngularLimit(bool Enabled, float MinDegrees, float MaxDegrees, byte? Axis);

    private sealed record PreviewRagdollLimits(float ConeMaxDegrees, float PlaneMinDegrees, float PlaneMaxDegrees,
        float TwistMinDegrees, float TwistMaxDegrees, bool ConeEnabled, bool PlaneEnabled, bool TwistEnabled);

    private sealed record PreviewAngularFriction(byte FirstAxis, byte AxisCount, float MaxTorqueNewtonMetres);

    private sealed record PreviewLinearLimit(float MinMetres, float MaxMetres, byte Axis);

    private sealed record PreviewLinearFriction(byte Axis, float MaxForceNewtons);

    /// \brief Effort and rates use newtons and metres per second for linear slots, or newton-metres and degrees per second for angular slots.
    private sealed record PreviewMotor(string ObjectId, int SlotIndex, string Coordinate, int? AxisIndex, bool? Enabled,
        float? TargetAngleDegrees, float? TargetPositionMetres, string Kind,
        float? MinEffort, float? MaxEffort, float? Tau = null, float? Damping = null,
        float? ProportionalRecoveryVelocity = null, float? ConstantRecoveryVelocity = null, float? VelocityTarget = null,
        bool? UseVelocityTargetFromConstraintTargets = null, float? LinearSpringStiffness = null, float? LinearSpringDamping = null);

    /// \brief Reads the authored ragdoll graph and selects the primitives and constraints used by the Blender preview.
    private static PreviewSnapshot ReadPreviewSnapshot(string pathname) => ReadPreviewSnapshot(SkeletonModel.ReadSkeleton(pathname));

    private static PreviewSnapshot ReadPreviewSnapshot(SkeletonModel model)
    {
        var ragdoll = model.Armature.Ragdoll ?? throw new InvalidDataException("The linked skeleton has no ragdoll.");
        ragdoll.ValidateReferenceBodyPlacement();

        var warnings = new SortedSet<string>(StringComparer.Ordinal);
        var nativeWarnings = new SortedSet<string>(StringComparer.Ordinal);
        var legacyNativeWarnings = new SortedSet<string>(StringComparer.Ordinal);
        var world = model.GetPhysicsData().CompanionData?.m_worldCinfo;
        var filter = ReadPreviewCollisionFilter(world?.m_collisionFilter);
        var bodies = ragdoll.PhysicsData.RagdollColliders.Select(collider => ReadPreviewBody(collider,
            filter.Kind != "null", warnings, nativeWarnings, legacyNativeWarnings)).ToArray();
        if (bodies.Length == 0)
            throw new InvalidDataException("The ragdoll has no rigid bodies for simulation.");
        var joints = ragdoll.Constraints.Distinct().Select(joint => ReadPreviewJoint(joint, warnings, nativeWarnings)).ToArray();
        if (world is not null)
            warnings.Add("The preview uses its own gravity and solver settings for the stored Havok world.");
        if (filter.Kind != "default")
            legacyNativeWarnings.Add(LegacyNativeFilterWarning);

        var snapshot = new PreviewSnapshot(1, model.RootObjectId, model.PersistedSnapshotSha256, ragdoll.ObjectId,
            ragdoll.SkeletonObjectId, bodies, joints, filter, warnings.ToArray(), nativeWarnings.ToArray(),
            legacyNativeWarnings.ToArray());
        GC.KeepAlive(model);
        return snapshot;
    }

    private static PreviewBody ReadPreviewBody(RagdollCollider occurrence, bool filterContacts, ISet<string> warnings,
        ISet<string> nativeWarnings, ISet<string> legacyNativeWarnings)
    {
        var collider = occurrence.AsCollider();
        var body = collider.Body;
        try
        {
            if (occurrence.Bones.Count == 0)
                throw new InvalidDataException("The body has no bound ragdoll bone.");

            var state = body.GetPhysicsState();
            var motion = state.LiveMotion;
            var material = state.Material;
            string kind = motion.MotionType switch
            {
                BodyMotionType.Fixed => "fixed",
                BodyMotionType.Keyframed => "keyframed",
                BodyMotionType.Dynamic or BodyMotionType.SphereInertia or BodyMotionType.BoxInertia
                    or BodyMotionType.ThinBoxInertia => "dynamic",
                _ => throw new NotSupportedException($"Motion type {motion.MotionType} is unsupported by the preview.")
            };
            if (kind == "dynamic" && motion.MassKilograms is null)
                throw new InvalidDataException("The dynamic body mass must be positive and finite.");

            if (kind == "dynamic" && (motion.GravityMultiplier != 1f || motion.TimeFactor != 1f))
                nativeWarnings.Add("The native preview uses shared gravity and timeline speed for all bodies.");
            if (state.NativeCollisionFilterInfo != 0 || material.ResponseType != BodyResponseType.SimpleContact)
                legacyNativeWarnings.Add(LegacyNativeFilterWarning);
            if (material.RollingFrictionMultiplier != 0f)
                warnings.Add("The preview uses surface friction without Havok rolling friction.");

            var root = collider.Shape;
            var (leaves, contactIssue) = ReadPreviewContactLeaves(body, root, filterContacts ? state.NativeCollisionFilterInfo : null);
            var primitive = contactIssue is null ? ReadDetachedPreviewShape(leaves) : null;
            string response = material.ResponseType switch
            {
                BodyResponseType.SimpleContact => "simpleContact",
                BodyResponseType.Reporting => "reporting",
                BodyResponseType.None => "none",
                _ => "unsupported"
            };
            if (response is "reporting" or "unsupported")
                contactIssue ??= PreviewContactIssue(body, root, "$", $"Blender cannot preserve Havok contact response {material.ResponseType}.");
            return new PreviewBody(body.ObjectId, body.Name, kind, motion.MassKilograms, PreviewVector(motion.CenterOfMassMetres),
                PreviewCoefficient(material.Friction, "Friction"), PreviewCoefficient(material.Restitution, "Restitution"),
                PreviewDamping(motion.LinearDamping, "linear damping", nativeWarnings),
                PreviewDamping(motion.AngularDamping, "angular damping", nativeWarnings), primitive,
                ReadPreviewInertia(motion.InertiaAtCenterOfMass), FiniteOrNull(motion.GravityMultiplier), FiniteOrNull(motion.TimeFactor),
                state.Filter, response, leaves, contactIssue);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            throw new InvalidDataException($"Cannot preview rigid body '{body.Name}' ({body.ObjectId}). {error.Message}", error);
        }
    }

    /// \brief Reads authored body-local inertia rows about the center of mass, in kg·m².
    private static float[][]? ReadPreviewInertia(InertiaTensor? authored) => authored is InertiaTensor tensor
        ? [[tensor.XX, tensor.XY, tensor.XZ], [tensor.XY, tensor.YY, tensor.YZ], [tensor.XZ, tensor.YZ, tensor.ZZ]]
        : null;

    /// \brief Reads the explicit group table when the bound companion supplies one.
    private static PreviewCollisionFilter ReadPreviewCollisionFilter(hkpCollisionFilter? filter) => filter switch
    {
        null => new("default"),
        hkpGroupFilter group => new("group", group.m_collisionLookupTable.ToArray()),
        hkpNullCollisionFilter => new("null"),
        _ => new("unsupported", NativeType: filter.GetType().Name)
    };

    /// \brief Reads native contact leaves and diagnoses the first unsupported or invalid occurrence.
    private static (PreviewContactLeaf[] Leaves, string? Issue) ReadPreviewContactLeaves(RigidBody body, Shape? root,
        uint? bodyFilterInfo)
    {
        if (root is null)
            return ([], PreviewContactIssue(body, null, "$", "The rigid body has no collision shape."));

        var leaves = new List<PreviewContactLeaf>();
        string? issue = null;
        ReadColliderLeaves(root, (shape, frame, path, geometry) => leaves.Add(new PreviewContactLeaf(shape.ObjectId,
            path, geometry, frame)), (shape, path, reason) => issue ??= PreviewContactIssue(body, shape, path, reason),
            nativeContact: true, bodyFilterInfo: bodyFilterInfo);
        if (leaves.Count == 0)
            issue ??= PreviewContactIssue(body, root, "$", "The rigid body has no enabled contact shapes.");
        return (leaves.ToArray(), issue);
    }

    private static string PreviewContactIssue(RigidBody body, Shape? shape, string path, string reason)
    {
        string subject = $"rigid body '{body.Name}' ({body.ObjectId})";
        if (shape is not null)
            subject += $", shape {shape.TypeName} ({shape.ObjectId})";
        return $"Cannot project native contact for {subject} at {path}. {reason}";
    }

    /// \brief Keeps the detached solver's single primitive and rigid wrapper representation.
    private static PreviewShape? ReadDetachedPreviewShape(PreviewContactLeaf[] leaves)
    {
        if (leaves is not [var leaf] || leaf.OccurrencePath.Contains('[') || leaf.Shape.Kind == "hull")
            return null;
        var placement = leaf.BodyFromShape;
        return placement.TranslationMetres == Vector3.Zero && placement.Rotation == Quaternion.Identity
            ? leaf.Shape : new PreviewShape("transform", Frame: ReadPreviewFrame(placement), Child: leaf.Shape);
    }

    /// \brief Reads geometry shared by the native solver and viewport primitive meshes.
    private static PreviewShape? ReadPrimitiveShape(ShapeGeometry geometry) => geometry switch
    {
        SphereGeometry sphere => new PreviewShape("sphere", RadiusMetres: PositiveDimension(sphere.RadiusMetres)),
        CapsuleGeometry capsule => new PreviewShape("capsule", RadiusMetres: PositiveDimension(capsule.RadiusMetres),
            PointAMetres: PreviewVector(capsule.EndpointAMetres), PointBMetres: PreviewVector(capsule.EndpointBMetres)),
        BoxGeometry box => new PreviewShape("box", HalfExtentsMetres: [PositiveDimension(box.HalfExtentsMetres.X),
            PositiveDimension(box.HalfExtentsMetres.Y), PositiveDimension(box.HalfExtentsMetres.Z)],
            ConvexRadiusMetres: NonnegativeDimension(box.ConvexRadiusMetres)),
        _ => null
    };

    private static PreviewJoint ReadPreviewJoint(ConstraintInstance joint, ISet<string> warnings, ISet<string> nativeWarnings)
    {
        var definition = joint.Definition;
        try
        {
            var (a, b) = joint.Endpoints;
            if (a.ObjectId == b.ObjectId)
                throw new InvalidDataException("The constraint has the same rigid body at both endpoints.");

            if (joint.GetModifiers().Count != 0)
                warnings.Add("The preview omits Havok constraint instance modifiers.");
            var motors = definition.MotorSlots.Where(slot => slot.Motor is not null).Select(ReadPreviewMotor).ToArray();
            if (motors.Any(motor => motor.Enabled != false))
                nativeWarnings.Add("The native preview omits enabled Havok joint motors.");

            var result = definition.GetAuthoredData() switch
            {
                HingeConstraintData hinge => MakeJoint("hinge", hinge.Frames, PreviewAxis(hinge.FreeRotationAxis)),
                LimitedHingeConstraintData hinge => MakeJoint("limitedHinge", hinge.Frames,
                    PreviewAxis(hinge.FreeRotationAxis), ReadAngularLimit(hinge.Limit)) with
                    { AngularFriction = ReadAngularFriction(hinge.Friction) },
                RagdollConstraintData ragdoll => MakeJoint("ragdoll", ragdoll.Frames,
                    ragdollLimits: ReadRagdollLimits(ragdoll.Limits)) with
                    { AngularFriction = ReadAngularFriction(ragdoll.Friction) },
                BallAndSocketConstraintData ball => MakeJoint("point", new JointEndpointFrames(
                    new RigidTransform(ball.Pivots.AInMetres, Quaternion.Identity),
                    new RigidTransform(ball.Pivots.BInMetres, Quaternion.Identity))),
                PrismaticConstraintData slider => MakeJoint("prismatic", slider.Frames) with
                {
                    LinearTravelLimit = ReadLinearLimit(slider.Limit),
                    LinearFriction = slider.Friction is { EnabledCode: not 0, MaxForceNewtons: > 0 } friction
                        ? new PreviewLinearFriction(PreviewAxis(friction.Axis), PreviewCoefficient(friction.MaxForceNewtons, "Joint friction force")) : null,
                    LinearConstraintAxes = ReadPrismaticAxes(slider),
                    AngularConstraintAxes = Enumerable.Range(slider.FirstConstrainedAngularAxis, slider.ConstrainedAngularAxisCount)
                        .Select(axis => (int)PreviewAxis((byte)axis)).ToArray()
                },
                _ => throw new NotSupportedException($"Constraint type {definition.TypeName} is unsupported by the preview.")
            };
            if (result.AngularFriction is not null || result.LinearFriction is not null)
                nativeWarnings.Add("The native preview omits Havok joint friction.");
            return result;

            PreviewJoint MakeJoint(string kind, JointEndpointFrames frames, byte? freeAxis = null,
                PreviewAngularLimit? hingeLimit = null, PreviewRagdollLimits? ragdollLimits = null) => new(
                joint.ObjectId, joint.Name, kind, a.ObjectId, b.ObjectId, ReadPreviewFrame(frames.A),
                ReadPreviewFrame(frames.B), motors, freeAxis, hingeLimit, ragdollLimits);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            throw new InvalidDataException($"Cannot preview ragdoll joint '{joint.Name}' ({joint.ObjectId}). {error.Message}", error);
        }
    }

    /// \brief Resolves detached motor parameters in the metric coordinate of the referring slot.
    private static PreviewMotor ReadPreviewMotor(MotorSlotInfo slot)
    {
        var motor = slot.Motor!;
        var definition = motor.GetNativeDefinition();
        var effort = slot.GetEffortLimits();
        var result = new PreviewMotor(motor.ObjectId, slot.Slot.Index, slot.Coordinate switch
        {
            MotorCoordinate.Angular => "angular",
            MotorCoordinate.Linear => "linear",
            _ => "unspecified"
        }, slot.AxisIndex, slot.Enabled, FiniteOrNull(slot.TargetAngleDegrees), FiniteOrNull(slot.TargetPositionMetres),
            "unsupported", FiniteOrNull(effort?.Minimum), FiniteOrNull(effort?.Maximum));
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
            {
                Kind = "springDamper",
                LinearSpringStiffness = FiniteOrNull(slot.GetLinearSpringDamperCoefficients()?.StiffnessNewtonsPerMetre),
                LinearSpringDamping = FiniteOrNull(slot.GetLinearSpringDamperCoefficients()?.DampingNewtonSecondsPerMetre)
            },
            CallbackConstraintMotorDefinition { TypeDiscriminator: (sbyte)MotorType.TYPE_CALLBACK } => result with { Kind = "callback" },
            _ => result
        };
    }

    private static PreviewAngularFriction? ReadAngularFriction(JointAngularFriction friction)
    {
        if (friction is not { EnabledCode: not 0, MaxTorqueNewtonMetres: > 0 })
            return null;
        if (friction.AxisCount == 0 || friction.FirstAxis + friction.AxisCount > 3)
            throw new InvalidDataException("The joint has an invalid angular friction axis range.");
        return new(friction.FirstAxis, friction.AxisCount, PreviewCoefficient(friction.MaxTorqueNewtonMetres, "Joint friction torque"));
    }

    private static int[] ReadPrismaticAxes(PrismaticConstraintData slider)
    {
        var a = PreviewAxis(slider.LinearAxis0);
        var b = PreviewAxis(slider.LinearAxis1);
        if (a == b || a == slider.Limit.Axis || b == slider.Limit.Axis)
            throw new InvalidDataException("The prismatic joint must constrain two distinct axes perpendicular to its travel axis.");
        return [a, b];
    }

    private static PreviewLinearLimit ReadLinearLimit(JointLinearLimit limit) =>
        float.IsFinite(limit.MinMetres) && float.IsFinite(limit.MaxMetres) && limit.MinMetres <= limit.MaxMetres
            ? new(limit.MinMetres, limit.MaxMetres, PreviewAxis(limit.Axis))
            : throw new InvalidDataException("The joint has an invalid linear interval.");

    private static PreviewRagdollLimits ReadRagdollLimits(JointRagdollLimits limits)
    {
        var cone = ReadAngularLimit(limits.Cone.Limit);
        var plane = ReadAngularLimit(limits.Plane.Limit);
        var twist = ReadAngularLimit(limits.Twist.Limit);
        return new PreviewRagdollLimits(cone.MaxDegrees, plane.MinDegrees, plane.MaxDegrees, twist.MinDegrees,
            twist.MaxDegrees, cone.Enabled, plane.Enabled, twist.Enabled);
    }

    private static PreviewAngularLimit ReadAngularLimit(JointAngularLimit limit)
    {
        if (limit.EnabledCode == 0)
            return new PreviewAngularLimit(false, 0f, 0f, null);
        if (!float.IsFinite(limit.MinDegrees) || !float.IsFinite(limit.MaxDegrees) || limit.MinDegrees > limit.MaxDegrees)
            throw new InvalidDataException("The joint has an invalid angular interval.");
        return new PreviewAngularLimit(true, limit.MinDegrees, limit.MaxDegrees, PreviewAxis(limit.Axis));
    }

    private static byte PreviewAxis(byte axis) => axis < 3 ? axis
        : throw new InvalidDataException($"The joint has an invalid axis index {axis}.");

    private static PreviewFrame ReadPreviewFrame(RigidTransform pose) => new(PreviewVector(pose.TranslationMetres),
        [pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W]);

    private static float[] PreviewVector(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z)
        ? [value.X, value.Y, value.Z] : throw new InvalidDataException("The physics data has a non-finite position.");

    private static float PositiveDimension(float value) => float.IsFinite(value) && value > 0f ? value
        : throw new InvalidDataException("The collision shape has a non-positive or non-finite dimension.");

    private static float NonnegativeDimension(float value) => float.IsFinite(value) && value >= 0f ? value
        : throw new InvalidDataException("The collision shape has a negative or non-finite convex radius.");

    private static float PreviewCoefficient(float value, string name) => float.IsFinite(value) && value >= 0f ? value
        : throw new InvalidDataException($"{name} must be finite and nonnegative.");

    private static float? FiniteOrNull(float? value) => value is float actual && float.IsFinite(actual) ? actual : null;

    private static float PreviewDamping(float value, string name, ISet<string> nativeWarnings)
    {
        PreviewCoefficient(value, name);
        if (value > 1f)
            nativeWarnings.Add($"The native preview limits {name} to 1.");
        return value;
    }
}
