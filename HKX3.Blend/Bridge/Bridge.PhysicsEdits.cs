using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record PhysicsSnapshot(PhysicsRecord[] Records, PhysicsBody[] Bodies, PhysicsJoint[] Joints)
    {
        public string IdentitySha256 => PhysicsIdentity(this);
    }
    private sealed record PhysicsRecord(string ObjectId, string? Name, string Kind, string TypeName, PhysicsField[] Fields);
    private sealed record PhysicsField(string Key, string Label, object? Value, bool Editable = false);
    private sealed record PhysicsBody(string ObjectId, string? BoneObjectId, float[]? CenterOfMassMetres, PreviewFrame? ModelFrame,
        string? ShapeObjectId, string MotionObjectId, string? SavedMotionObjectId);
    private sealed record PhysicsJoint(string ObjectId, string DefinitionObjectId, string? Name, string Variant,
        string BodyAObjectId, string BodyBObjectId, PreviewFrame? FrameA, PreviewFrame? FrameB, PhysicsSlot[] MotorSlots);
    private sealed record PhysicsSlot(int Index, string? MotorObjectId, string Coordinate, int? AxisIndex, bool? Enabled,
        float? TargetAngleDegrees, float? TargetPositionMetres, float[]? TargetOrientation, int? ChainLinkIndex, bool? SwitchBodies);
    private sealed record PhysicsPatch(string ObjectId, Dictionary<string, float> Values);
    private sealed record PhysicsBinding(PhysicsRecord Record, Action<IReadOnlyDictionary<string, float>> Apply);

    /// \brief Projects the authored records used by the non-solver Blender physics inspector.
    private static PhysicsSnapshot? ReadAuthoredPhysics(SkeletonModel model)
    {
        var snapshot = model.Armature.Ragdoll is { } ragdoll ? ReadAuthoredPhysics(ragdoll, out _) : null;
        GC.KeepAlive(model);
        return snapshot;
    }

    private static PhysicsSnapshot ReadAuthoredPhysics(Ragdoll ragdoll, out Dictionary<string, PhysicsBinding> bindings)
    {
        var data = ragdoll.PhysicsData;
        var records = new Dictionary<string, PhysicsBinding>(StringComparer.OrdinalIgnoreCase);
        var bodies = new List<PhysicsBody>();
        foreach (var occurrence in data.RagdollColliders)
            ReadBody(occurrence.AsCollider(), occurrence.Bones.FirstOrDefault()?.ObjectId);
        foreach (var occurrence in data.NamedColliders)
            ReadBody(occurrence.AsCollider(), null);

        var instances = new Dictionary<string, (ConstraintInstance Joint, string Variant)>(StringComparer.OrdinalIgnoreCase);
        foreach (var instance in ragdoll.Constraints)
            instances.TryAdd(instance.ObjectId, (instance, "ragdoll"));
        foreach (var pair in data.JointConstraints)
        {
            if (pair.PhysicsSystemInstance is { } instance)
                instances[instance.ObjectId] = (instance, instances.ContainsKey(instance.ObjectId) ? "both" : "companion");
        }

        var definitions = new Dictionary<string, (JointEndpointFrames? Frames, PhysicsSlot[] Slots)>(StringComparer.OrdinalIgnoreCase);
        var joints = new List<PhysicsJoint>();
        foreach (var (instance, variant) in instances.Values)
        {
            var definition = instance.Definition;
            if (!definitions.TryGetValue(definition.ObjectId, out var projection))
            {
                projection = ReadJoint(definition);
                definitions.Add(definition.ObjectId, projection);
            }
            var (a, b) = instance.Endpoints;
            var (frames, slots) = projection;
            joints.Add(new PhysicsJoint(instance.ObjectId, definition.ObjectId, instance.Name, variant,
                a.ObjectId, b.ObjectId, InspectorFrame(frames?.A), InspectorFrame(frames?.B), slots));
        }

        bindings = records;
        return new PhysicsSnapshot(records.Values.Select(binding => binding.Record).ToArray(), bodies.ToArray(), joints.ToArray());

        void ReadBody(Collider collider, string? boneId)
        {
            var body = collider.Body;
            var state = body.GetPhysicsState();
            var motion = state.LiveMotion;
            var fields = new List<PhysicsField>
            {
                new("motionType", "Motion type", motion.MotionType.ToString()),
                Number("massKg", "Mass (kg)", motion.MassKilograms, IsEditableMass(motion)),
                Number("inertiaXX", "Inertia XX (kg·m²)", motion.InertiaAtCenterOfMass?.XX),
                Number("inertiaYY", "Inertia YY (kg·m²)", motion.InertiaAtCenterOfMass?.YY),
                Number("inertiaZZ", "Inertia ZZ (kg·m²)", motion.InertiaAtCenterOfMass?.ZZ),
                Number("friction", "Friction", state.Material.Friction),
                Number("restitution", "Restitution", state.Material.Restitution),
                Number("linearDamping", "Linear damping", motion.LinearDamping),
                Number("angularDamping", "Angular damping", motion.AngularDamping)
            };
            AddVector(fields, "centerOfMass", "Center of mass", motion.CenterOfMassMetres, " (m)");
            if (state.SavedMotion is { } saved)
            {
                fields.Add(Number("savedMassKg", "Saved dynamic mass (kg)", saved.MassKilograms, IsEditableMass(saved)));
                fields.Add(Number("savedInertiaXX", "Saved inertia XX (kg·m²)", saved.InertiaAtCenterOfMass?.XX));
                fields.Add(Number("savedInertiaYY", "Saved inertia YY (kg·m²)", saved.InertiaAtCenterOfMass?.YY));
                fields.Add(Number("savedInertiaZZ", "Saved inertia ZZ (kg·m²)", saved.InertiaAtCenterOfMass?.ZZ));
            }
            PreviewFrame? frame = null;
            if (boneId is null)
            {
                try { frame = ReadPreviewFrame(body.GetReferenceModelTransform()); }
                catch (InvalidDataException error) { fields.Add(new("placementDiagnostic", "Placement", error.Message)); }
            }
            var center = motion.CenterOfMassMetres;
            var (motionId, savedMotionId) = ReadBodyMotionIds(collider);
            bodies.Add(new PhysicsBody(body.ObjectId, boneId,
                float.IsFinite(center.X) && float.IsFinite(center.Y) && float.IsFinite(center.Z) ? PreviewVector(center) : null,
                frame, collider.Shape?.ObjectId, motionId, savedMotionId));
            Add(body.ObjectId, body.Name, "body", "hkpRigidBody", fields, values => ApplyBody(data, body, values));
        }

        (JointEndpointFrames? Frames, PhysicsSlot[] Slots) ReadJoint(Constraint definition)
        {
            var fields = new List<PhysicsField>();
            JointEndpointFrames? frames = null;
            try
            {
                var authored = definition.GetAuthoredData();
                frames = ReadPhysicsJointFields(authored, fields);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                fields.Add(new("definitionDiagnostic", "Definition", error.Message));
            }
            Add(definition.ObjectId, null, "joint", definition.TypeName, fields,
                values => ApplyJoint(data, definition, frames, values));

            var slots = new List<PhysicsSlot>();
            foreach (var slot in definition.MotorSlots)
            {
                var target = slot.TargetOrientation;
                slots.Add(new PhysicsSlot(slot.Slot.Index, slot.Motor?.ObjectId, slot.Coordinate.ToString().ToLowerInvariant(),
                    slot.AxisIndex, slot.Enabled, slot.TargetAngleDegrees, slot.TargetPositionMetres,
                    target is { } matrix ? [matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
                        matrix.M31, matrix.M32, matrix.M33] : null, slot.ChainLinkIndex, slot.SwitchBodies));
                if (slot.Motor is { } motor && !records.ContainsKey(motor.ObjectId))
                {
                    var motorDefinition = motor.GetDefinition();
                    Add(motor.ObjectId, null, "motor", motor.TypeName, ReadMotorFields(motorDefinition),
                        values => ApplyMotor(data, motor, motorDefinition, values));
                }
            }
            return (frames, slots.ToArray());
        }

        void Add(string id, string? name, string kind, string type, List<PhysicsField> fields,
            Action<IReadOnlyDictionary<string, float>> apply) => records.Add(id,
                new PhysicsBinding(new PhysicsRecord(id, name, kind, type, fields.ToArray()), apply));
    }

    /// \brief Applies pending Blender values to typed handles in one verified and exclusively owned source model.
    private static int ApplyAuthoredPhysicsEdits(SkeletonModel model, PhysicsPatch[] patches)
    {
        if (patches.Length == 0)
            return 0;
        var ragdoll = model.Armature.Ragdoll ?? throw new InvalidDataException("The skeleton has no editable ragdoll physics.");
        ReadAuthoredPhysics(ragdoll, out var bindings);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new List<(PhysicsBinding Binding, Dictionary<string, float> Values)>();
        foreach (var patch in patches)
        {
            if (patch is null || string.IsNullOrEmpty(patch.ObjectId) || patch.Values is null || patch.Values.Count == 0)
                throw new InvalidDataException("An HKX physics patch must identify one record and at least one edited value.");
            if (!seen.Add(patch.ObjectId))
                throw new InvalidDataException($"Duplicate HKX physics patch for '{patch.ObjectId}'.");
            if (!bindings.TryGetValue(patch.ObjectId, out var binding))
                throw new InvalidDataException($"HKX physics record '{patch.ObjectId}' does not resolve in the linked skeleton.");

            var allowed = binding.Record.Fields.Where(field => field.Editable).ToDictionary(field => field.Key);
            var changed = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var (key, value) in patch.Values)
            {
                if (!allowed.TryGetValue(key, out var field) || !float.IsFinite(value))
                    throw new InvalidDataException($"Field '{key}' on HKX physics record '{patch.ObjectId}' is not a finite editable value.");
                if (field.Value is not float original || !value.Equals(original))
                    changed.Add(key, value);
            }
            if (changed.Count != 0)
                pending.Add((binding, changed));
        }

        foreach (var (binding, values) in pending)
        {
            try { binding.Apply(values); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException)
            {
                throw new InvalidDataException($"Cannot edit HKX physics record '{binding.Record.ObjectId}'. {error.Message}", error);
            }
        }
        GC.KeepAlive(model);
        return pending.Count;
    }

    private static PreviewFrame? InspectorFrame(RigidTransform? frame) => frame is { } value
        && float.IsFinite(value.TranslationMetres.X) && float.IsFinite(value.TranslationMetres.Y)
        && float.IsFinite(value.TranslationMetres.Z) ? ReadPreviewFrame(value) : null;

    private static bool IsEditableMass(BodyMotionState motion) => motion.MotionType is BodyMotionType.Dynamic
        or BodyMotionType.SphereInertia or BodyMotionType.BoxInertia or BodyMotionType.ThinBoxInertia or BodyMotionType.Character;

    private static void ApplyBody(PhysicsData data, RigidBody body, IReadOnlyDictionary<string, float> values)
    {
        if (values.TryGetValue("massKg", out float mass))
            data.EditBodyPhysics(new BodyPhysicsEdit(body, MassKilograms: mass));
        if (values.TryGetValue("savedMassKg", out float savedMass))
            data.EditBodyPhysics(new BodyPhysicsEdit(body, MassKilograms: savedMass,
                Motion: new BodyMotionEdit(UseSavedDynamicState: true)));
    }

    private static JointEndpointFrames? ReadPhysicsJointFields(AuthoredConstraintData authored, List<PhysicsField> fields)
    {
        var (frames, frameEditable) = authored switch
        {
            HingeConstraintData hinge => (hinge.Frames, true),
            LimitedHingeConstraintData hinge => (hinge.Frames, true),
            RagdollConstraintData ragdoll => (ragdoll.Frames, true),
            BallAndSocketConstraintData ball => (PivotFrames(ball.Pivots), false),
            StiffSpringConstraintData spring => (PivotFrames(spring.Pivots), false),
            PulleyConstraintData pulley => (PivotFrames(pulley.LocalPivots), false),
            PointToPlaneConstraintData plane => (plane.Frames, false),
            PrismaticConstraintData prismatic => (prismatic.Frames, false),
            WheelConstraintData wheel => (wheel.SuspensionFrames, false),
            CogWheelConstraintData cog => (cog.Frames, false),
            RackAndPinionConstraintData rack => (rack.Frames, false),
            _ => ((JointEndpointFrames?)null, false)
        };
        if (frames is { } ordered)
        {
            AddFrame(fields, "A", ordered.A, frameEditable);
            AddFrame(fields, "B", ordered.B, frameEditable);
        }
        switch (authored)
        {
            case HingeConstraintData hinge:
                fields.Add(Number("freeRotationAxis", "Free rotation axis", hinge.FreeRotationAxis));
                break;
            case LimitedHingeConstraintData hinge:
                fields.Add(Number("freeRotationAxis", "Free rotation axis", hinge.FreeRotationAxis));
                AddHingeLimit(fields, hinge.Limit, editable: true);
                AddFriction(fields, hinge.Friction);
                break;
            case RagdollConstraintData ragdoll:
                AddRagdollLimits(fields, ragdoll.Limits, editable: true);
                AddFriction(fields, ragdoll.Friction);
                break;
            case HingeLimitsConstraintData hinge:
                AddHingeLimit(fields, hinge.Limit, editable: false);
                break;
            case RagdollLimitsConstraintData ragdoll:
                AddRagdollLimits(fields, ragdoll.Limits, editable: false);
                break;
            case PrismaticConstraintData prismatic:
                fields.Add(Number("minTravelMetres", "Minimum travel (m)", prismatic.Limit.MinMetres));
                fields.Add(Number("maxTravelMetres", "Maximum travel (m)", prismatic.Limit.MaxMetres));
                fields.Add(Number("maxFrictionForceNewtons", "Friction force (N)", prismatic.Friction.MaxForceNewtons));
                break;
            case StiffSpringConstraintData spring:
                fields.Add(Number("restLengthMetres", "Rest length (m)", spring.RestLengthMetres));
                break;
        }
        return frames;
    }

    private static void ApplyJoint(PhysicsData data, Constraint definition, JointEndpointFrames? originalFrames,
        IReadOnlyDictionary<string, float> values)
    {
        JointEndpointFrames? frames = null;
        if (originalFrames is { } pair && values.Keys.Any(key => key.StartsWith("frame", StringComparison.Ordinal)))
            frames = new JointEndpointFrames(PatchFrame(pair.A, "A", values), PatchFrame(pair.B, "B", values));

        JointLimits? limits = null;
        if (values.Keys.Any(key => key.EndsWith("Degrees", StringComparison.Ordinal)))
        {
            limits = definition.GetLimits() switch
            {
                HingeLimits hinge => new HingeLimits(Value(values, "minDegrees") ?? hinge.MinDegrees,
                    Value(values, "maxDegrees") ?? hinge.MaxDegrees),
                RagdollLimits ragdoll => new RagdollLimits(Value(values, "coneMaxDegrees") ?? ragdoll.ConeMaxDegrees,
                    Value(values, "planeMinDegrees") ?? ragdoll.PlaneMinDegrees, Value(values, "planeMaxDegrees") ?? ragdoll.PlaneMaxDegrees,
                    Value(values, "twistMinDegrees") ?? ragdoll.TwistMinDegrees, Value(values, "twistMaxDegrees") ?? ragdoll.TwistMaxDegrees),
                _ => throw new NotSupportedException("The joint's limits cannot be edited.")
            };
        }
        data.EditJointPhysics(new JointPhysicsEdit(definition, frames, limits, Value(values, "maxFrictionTorqueNewtonMetres")),
            preserveUnchangedComponents: true);
    }

    private static JointEndpointFrames PivotFrames(JointEndpointPivots pivots) => new(
        new RigidTransform(pivots.AInMetres, Quaternion.Identity), new RigidTransform(pivots.BInMetres, Quaternion.Identity));

    private static void AddFrame(List<PhysicsField> fields, string endpoint, RigidTransform frame, bool editable)
    {
        AddVector(fields, $"frame{endpoint}.position", $"Pivot {endpoint}", frame.TranslationMetres, " (m)", editable);
        for (int index = 0; index < 4; index++)
        {
            char axis = "XYZW"[index];
            fields.Add(Number($"frame{endpoint}.rotation{axis}", $"Frame {endpoint} quaternion {axis}", frame.Rotation[index], editable));
        }
    }

    private static RigidTransform PatchFrame(RigidTransform frame, string endpoint, IReadOnlyDictionary<string, float> values)
    {
        string prefix = $"frame{endpoint}.";
        var position = frame.TranslationMetres;
        var rotation = frame.Rotation;
        for (int index = 0; index < 4; index++)
        {
            char axis = "XYZW"[index];
            if (index < 3 && Value(values, $"{prefix}position{axis}") is float coordinate)
                position[index] = coordinate;
            if (Value(values, $"{prefix}rotation{axis}") is float lane)
                rotation[index] = lane;
        }
        return new RigidTransform(position, rotation);
    }

    private static void AddHingeLimit(List<PhysicsField> fields, JointAngularLimit limit, bool editable)
    {
        fields.Add(new("limitEnabled", "Hinge limit enabled", limit.EnabledCode != 0));
        fields.Add(Number("minDegrees", "Minimum angle (°)", limit.MinDegrees, editable));
        fields.Add(Number("maxDegrees", "Maximum angle (°)", limit.MaxDegrees, editable));
    }

    private static void AddRagdollLimits(List<PhysicsField> fields, JointRagdollLimits limits, bool editable)
    {
        fields.Add(new("coneLimitEnabled", "Cone limit enabled", limits.Cone.Limit.EnabledCode != 0));
        fields.Add(new("planeLimitEnabled", "Plane limit enabled", limits.Plane.Limit.EnabledCode != 0));
        fields.Add(new("twistLimitEnabled", "Twist limit enabled", limits.Twist.Limit.EnabledCode != 0));
        fields.Add(Number("coneMaxDegrees", "Cone half angle (°)", limits.Cone.Limit.MaxDegrees, editable));
        fields.Add(Number("planeMinDegrees", "Plane minimum (°)", limits.Plane.Limit.MinDegrees, editable));
        fields.Add(Number("planeMaxDegrees", "Plane maximum (°)", limits.Plane.Limit.MaxDegrees, editable));
        fields.Add(Number("twistMinDegrees", "Twist minimum (°)", limits.Twist.Limit.MinDegrees, editable));
        fields.Add(Number("twistMaxDegrees", "Twist maximum (°)", limits.Twist.Limit.MaxDegrees, editable));
    }

    private static void AddFriction(List<PhysicsField> fields, JointAngularFriction friction)
    {
        fields.Add(new("frictionEnabled", "Joint friction enabled", friction.EnabledCode != 0));
        fields.Add(Number("maxFrictionTorqueNewtonMetres", "Friction torque (N·m)", friction.MaxTorqueNewtonMetres, true));
    }

    private static List<PhysicsField> ReadMotorFields(ConstraintMotorDefinition definition)
    {
        var fields = new List<PhysicsField>();
        if (definition is LimitedForceConstraintMotorDefinition effort)
        {
            bool editable = definition is not CallbackConstraintMotorDefinition;
            fields.Add(Number("minEffortNative", "Minimum effort (native)", effort.MinEffortNative, editable));
            fields.Add(Number("maxEffortNative", "Maximum effort (native)", effort.MaxEffortNative, editable));
        }
        switch (definition)
        {
            case PositionConstraintMotorDefinition angular:
                fields.Add(Number("minTorqueNewtonMetres", "Minimum torque (N·m)", angular.MinTorqueNewtonMetres, true));
                fields.Add(Number("maxTorqueNewtonMetres", "Maximum torque (N·m)", angular.MaxTorqueNewtonMetres, true));
                AddPosition(angular.Tau, angular.Damping, angular.ProportionalRecoveryVelocity);
                fields.Add(Number("constantRecoveryVelocityDegreesPerSecond", "Constant recovery speed (°/s)",
                    angular.ConstantRecoveryVelocityDegreesPerSecond, true));
                break;
            case NativePositionConstraintMotorDefinition position:
                AddPosition(position.Tau, position.Damping, position.ProportionalRecoveryVelocity);
                fields.Add(Number("constantRecoveryVelocityNative", "Constant recovery speed (native)",
                    position.ConstantRecoveryVelocityNative, true));
                break;
            case SpringDamperConstraintMotorDefinition spring:
                fields.Add(Number("springConstantNative", "Spring stiffness (native)", spring.SpringConstantNative, true));
                fields.Add(Number("springDampingNative", "Spring damping (native)", spring.SpringDampingNative, true));
                break;
            case VelocityConstraintMotorDefinition velocity:
                fields.Add(Number("tau", "Tau", velocity.Tau, true));
                fields.Add(Number("velocityTargetNative", "Target velocity (native)", velocity.VelocityTargetNative, true));
                fields.Add(new("usesConstraintTargets", "Uses constraint targets", velocity.UseVelocityTargetFromConstraintTargets));
                break;
            case CallbackConstraintMotorDefinition callback:
                fields.Add(new("callbackType", "Callback selector", callback.CallbackType));
                fields.Add(new("callbackData0", "Callback data 0", $"0x{callback.UserData0:X16}"));
                fields.Add(new("callbackData1", "Callback data 1", $"0x{callback.UserData1:X16}"));
                fields.Add(new("callbackData2", "Callback data 2", $"0x{callback.UserData2:X16}"));
                break;
        }
        return fields;

        void AddPosition(float tau, float damping, float recovery)
        {
            fields.Add(Number("tau", "Tau", tau, true));
            fields.Add(Number("damping", "Damping", damping, true));
            fields.Add(Number("proportionalRecoveryVelocity", "Proportional recovery speed", recovery, true));
        }
    }

    private static void ApplyMotor(PhysicsData data, ConstraintMotor motor, ConstraintMotorDefinition definition,
        IReadOnlyDictionary<string, float> values)
    {
        var minimum = Value(values, "minEffortNative");
        var maximum = Value(values, "maxEffortNative");
        var tau = Value(values, "tau");
        var damping = Value(values, "damping");
        var recovery = Value(values, "proportionalRecoveryVelocity");
        ConstraintMotorPatch patch = definition switch
        {
            PositionConstraintMotorDefinition => new PositionConstraintMotorPatch(Value(values, "minTorqueNewtonMetres"),
                Value(values, "maxTorqueNewtonMetres"), tau, damping, recovery,
                Value(values, "constantRecoveryVelocityDegreesPerSecond")),
            NativePositionConstraintMotorDefinition => new NativePositionConstraintMotorPatch(minimum, maximum, tau, damping,
                recovery, Value(values, "constantRecoveryVelocityNative")),
            SpringDamperConstraintMotorDefinition => new SpringDamperConstraintMotorPatch(minimum, maximum,
                Value(values, "springConstantNative"), Value(values, "springDampingNative")),
            VelocityConstraintMotorDefinition => new VelocityConstraintMotorPatch(minimum, maximum, tau,
                Value(values, "velocityTargetNative")),
            _ => new LimitedForceConstraintMotorPatch(minimum, maximum)
        };
        data.EditMotor(motor, patch);
    }

    private static void AddVector(List<PhysicsField> fields, string key, string label, Vector3 vector, string unit,
        bool editable = false)
    {
        for (int index = 0; index < 3; index++)
        {
            char axis = "XYZ"[index];
            fields.Add(Number($"{key}{axis}", $"{label} {axis}{unit}", vector[index], editable));
        }
    }

    private static PhysicsField Number(string key, string label, float? value, bool editable = false) =>
        new(key, label, value, editable && value is float scalar && float.IsFinite(scalar));

    private static float? Value(IReadOnlyDictionary<string, float> values, string key) =>
        values.TryGetValue(key, out float value) ? value : null;
}
