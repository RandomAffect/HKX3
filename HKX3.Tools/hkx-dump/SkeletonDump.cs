using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace HKX3.CommandLine;

internal static class SkeletonDump
{
    /// \brief Writes the public skeleton records and their zero-based references.
    internal static void Write(SkeletonModel model, TextWriter output)
    {
        var armature = model.Armature;
        var bones = armature.Bones;
        var boneIndices = Indices(bones);
        output.WriteLine($"Armature {Name(armature.Name)}");
        output.WriteLine($"  Bones ({bones.Count})");
        for (int index = 0; index < bones.Count; index++)
        {
            var bone = bones[index];
            string parent = bone.Parent is { } p ? Reference(boneIndices[p], p.Name) : "(root)";
            WriteBone(output, index, bone.Name, parent, bone.LockTranslation, bone.GetReferenceLocalTransform());
        }

        var slots = armature.FloatSlots;
        output.WriteLine($"  Float slots ({slots.Count})");
        for (int index = 0; index < slots.Count; index++)
            output.WriteLine($"    {Reference(index, slots[index])}");

        var floats = armature.ReferenceFloats;
        output.WriteLine($"  Reference floats ({floats.Count})");
        for (int index = 0; index < floats.Count; index++)
            output.WriteLine($"    [{index}] {Number(floats[index])}");

        output.WriteLine();
        if (armature.Ragdoll is { } ragdoll)
        {
            var ragdollBones = ragdoll.Bones;
            var ragdollBoneIndices = Indices(ragdollBones);
            if (armature.AnimationToRagdoll is { } forward)
                WriteMap(output, forward, MapBone);
            if (armature.RagdollToAnimation is { } reverse)
                WriteMap(output, reverse, MapBone);

            WriteRagdoll(output, ragdoll, ragdollBones, ragdollBoneIndices);

            string MapBone(SkeletonMapBone bone) => bone.AnimationBone is { } animation
                ? Reference(boneIndices[animation], animation.Name)
                : Reference(ragdollBoneIndices[bone.RagdollBone!], bone.RagdollBone!.Name);
        }
        else
        {
            output.WriteLine("Ragdoll (none)");
        }

        // The public skeleton handles only hold weak references to the model.
        GC.KeepAlive(model);
    }

    private static void WriteBone(TextWriter output, int index, string? name, string parent, bool locked, BoneTransform pose)
    {
        output.WriteLine($"    {Reference(index, name)}");
        output.WriteLine($"      Parent {parent}");
        output.WriteLine($"      Lock translation {YesNo(locked)}");
        output.WriteLine($"      Reference local transform  {Transform(pose)}");
    }

    private static void WriteMap(TextWriter output, SkeletonMap map, Func<SkeletonMapBone, string> boneReference)
    {
        output.WriteLine(map.FromAnimation ? "Animation to ragdoll map" : "Ragdoll to animation map");
        output.WriteLine($"  Mapping type {map.MappingType}");
        output.WriteLine($"  Keep unmapped local {YesNo(map.KeepUnmappedLocal)}");
        output.WriteLine($"  Extracted motion offset  {Transform(map.ExtractedMotionMapping)}");

        var simple = map.SimpleMappings;
        output.WriteLine($"  Simple mappings ({simple.Count})");
        foreach (var mapping in simple)
        {
            output.WriteLine($"    {boneReference(mapping.Source)} -> {boneReference(mapping.Destination)}");
            output.WriteLine($"      Source-from-destination offset  {Transform(mapping.Offset)}");
        }

        var chains = map.ChainMappings;
        output.WriteLine($"  Chain mappings ({chains.Count})");
        foreach (var mapping in chains)
        {
            output.WriteLine($"    {boneReference(mapping.SourceStart)} to {boneReference(mapping.SourceEnd)}"
                + $" -> {boneReference(mapping.DestinationStart)} to {boneReference(mapping.DestinationEnd)}");
            output.WriteLine($"      Start offset  {Transform(mapping.Offsets.Start)}");
            output.WriteLine($"      End offset    {Transform(mapping.Offsets.End)}");
        }

        output.WriteLine($"  Unmapped destination bones ({map.UnmappedBoneCount})");
        foreach (var bone in map.UnmappedBones)
            output.WriteLine($"    {boneReference(bone)}");
        output.WriteLine();
    }

    private static void WriteRagdoll(TextWriter output, Ragdoll ragdoll, IReadOnlyList<RagdollBone> bones,
        Dictionary<RagdollBone, int> boneIndices)
    {
        var physics = ragdoll.PhysicsData;
        var ragdollColliders = physics.RagdollColliders;
        var namedColliders = physics.NamedColliders;
        var ragdollBodies = ragdoll.Bodies;
        var bodyIndices = Indices(ragdollBodies.Concat(namedColliders.Select(collider => collider.AsCollider().Body)).Distinct());
        var shapes = new List<Shape>();
        var shapeIndices = new Dictionary<Shape, int>();

        output.WriteLine($"Ragdoll {Name(ragdoll.Name)}");
        output.WriteLine($"  Bones ({bones.Count})");
        for (int index = 0; index < bones.Count; index++)
        {
            var bone = bones[index];
            string parent = bone.Parent is { } p ? Reference(boneIndices[p], p.Name) : "(root)";
            WriteBone(output, index, bone.Name, parent, bone.LockTranslation, bone.GetReferenceLocalTransform());
            output.WriteLine($"      Rigid body {BodyReference(bone.Body)}");
        }

        output.WriteLine($"  Companion physics system {YesNo(physics.HasCompanion)}");
        WriteSlots(output, "Ragdoll rigid body slots", ragdollBodies, bodyIndices);
        output.WriteLine($"  Ragdoll colliders ({ragdollColliders.Count})");
        foreach (var collider in ragdollColliders)
            WriteCollider(collider.AsCollider());
        output.WriteLine($"  Companion-only colliders ({namedColliders.Count})");
        foreach (var collider in namedColliders)
            WriteCollider(collider.AsCollider());

        output.WriteLine("  Collision shapes");
        for (int index = 0; index < shapes.Count; index++)
        {
            var shape = shapes[index];
            output.WriteLine($"    [{index}] {shape.TypeName}");
            output.WriteLine($"      Geometry  {Describe(() => Geometry(shape.GetGeometry()))}");
            var children = shape.Children;
            if (children.Count != 0)
                output.WriteLine($"      Children  {string.Join(", ", children.Select(ShapeReference))}");
        }

        WriteJoints(output, ragdoll, physics.JointConstraints, BodyReference);
        foreach (string diagnostic in physics.Diagnostics)
            output.WriteLine($"  Physics diagnostic  {Name(diagnostic)}");

        string BodyReference(RigidBody? body) => body is null ? "(none)" : Reference(bodyIndices[body], body.Name);

        string ShapeReference(Shape shape)
        {
            if (shapeIndices.TryAdd(shape, shapes.Count))
                shapes.Add(shape);
            return $"[{shapeIndices[shape]}]";
        }

        void WriteCollider(Collider collider)
        {
            output.WriteLine($"    {BodyReference(collider.Body)}");
            output.WriteLine($"      Model-from-body transform  {Transform(collider.ModelFromBody)}");
            output.WriteLine($"      Shape {(collider.Shape is { } shape ? ShapeReference(shape) : "(none)")}");
        }
    }

    private static void WriteJoints(TextWriter output, Ragdoll ragdoll, IReadOnlyList<JointConstraint> joints,
        Func<RigidBody?, string> bodyReference)
    {
        var ragdollJointIndices = new Dictionary<ConstraintInstance, int>();
        var constraintIndices = new Dictionary<Constraint, int>();
        var motorIndices = new Dictionary<ConstraintMotor, int>();
        output.WriteLine($"  Joints ({joints.Count})");
        for (int index = 0; index < joints.Count; index++)
        {
            var joint = joints[index];
            var endpoints = joint.Endpoints;
            output.WriteLine($"    [{index}] {bodyReference(endpoints.A.Body)} -> {bodyReference(endpoints.B.Body)}");
            var ragdollInstance = joint.RagdollInstance;
            var companionInstance = joint.PhysicsSystemInstance;
            if (ragdollInstance is not null)
            {
                ragdollJointIndices.Add(ragdollInstance, index);
                WriteInstance(ReferenceEquals(ragdollInstance, companionInstance)
                    ? "Shared ragdoll and companion instance" : "Ragdoll instance", ragdollInstance);
            }
            if (companionInstance is not null && !ReferenceEquals(ragdollInstance, companionInstance))
                WriteInstance("Companion instance", companionInstance);
        }

        WriteSlots(output, "Ragdoll constraint slots", ragdoll.Constraints, ragdollJointIndices);

        void WriteInstance(string role, ConstraintInstance instance)
        {
            output.WriteLine($"      {role} {Name(instance.Name)}  priority {instance.Priority}");
            output.WriteLine($"        Body-local frames  {Describe(() => Frames(instance.GetEndpointFrames()))}");
            var definition = instance.Definition;
            bool firstUse = constraintIndices.TryAdd(definition, constraintIndices.Count);
            output.WriteLine($"        Definition [{constraintIndices[definition]}] {definition.TypeName}");
            if (!firstUse)
                return;

            output.WriteLine($"          Angular limits (degrees)  {Describe(() => Limits(definition.GetLimits()))}");
            var motors = definition.Motors;
            for (int slot = 0; slot < motors.Count; slot++)
            {
                if (motors[slot] is { } motor)
                {
                    bool firstMotorUse = motorIndices.TryAdd(motor, motorIndices.Count);
                    output.WriteLine($"          Motor slot [{slot}]  motor [{motorIndices[motor]}] {motor.TypeName}");
                    if (firstMotorUse)
                        output.WriteLine($"            {Describe(() => Motor(motor.GetDefinition()))}");
                }
                else
                {
                    output.WriteLine($"          Motor slot [{slot}]  (none)");
                }
            }
        }
    }

    private static string Describe(Func<string> read)
    {
        try
        {
            return read();
        }
        catch (NotSupportedException error)
        {
            return $"(unavailable) {Name(error.Message)}";
        }
    }

    private static string Geometry(ShapeGeometry geometry) => geometry switch
    {
        CapsuleGeometry capsule => $"endpoint A (m) {Vector(capsule.EndpointAMetres)}  endpoint B (m) {Vector(capsule.EndpointBMetres)}"
            + $"  radius (m) {Number(capsule.RadiusMetres)}",
        SphereGeometry sphere => $"radius (m) {Number(sphere.RadiusMetres)}",
        BoxGeometry box => $"half extents (m) {Vector(box.HalfExtentsMetres)}  convex radius (m) {Number(box.ConvexRadiusMetres)}",
        _ => throw new NotSupportedException($"No formatter for {geometry.GetType().Name}.")
    };

    private static string Limits(JointLimits limits) => limits switch
    {
        HingeLimits hinge => Range(hinge.MinDegrees, hinge.MaxDegrees),
        RagdollLimits ragdoll => $"cone half-angle {Number(ragdoll.ConeMaxDegrees)}  plane {Range(ragdoll.PlaneMinDegrees, ragdoll.PlaneMaxDegrees)}"
            + $"  twist {Range(ragdoll.TwistMinDegrees, ragdoll.TwistMaxDegrees)}",
        _ => throw new NotSupportedException($"No formatter for {limits.GetType().Name}.")
    };

    private static string Motor(ConstraintMotorDefinition motor) => motor switch
    {
        PositionConstraintMotorDefinition position => $"torque (N m) {Range(position.MinTorqueNewtonMetres, position.MaxTorqueNewtonMetres)}"
            + $"  tau {Number(position.Tau)}  damping {Number(position.Damping)}"
            + $"  proportional recovery velocity {Number(position.ProportionalRecoveryVelocity)}"
            + $"  constant recovery velocity (degrees/s) {Number(position.ConstantRecoveryVelocityDegreesPerSecond)}",
        _ => throw new NotSupportedException($"No formatter for {motor.GetType().Name}.")
    };

    private static void WriteSlots<T>(TextWriter output, string title, IReadOnlyList<T> slots,
        Dictionary<T, int> indices) where T : class
    {
        output.WriteLine($"  {title} ({slots.Count})");
        for (int index = 0; index < slots.Count; index++)
            output.WriteLine($"    [{index}] -> [{indices[slots[index]]}]");
    }

    private static Dictionary<T, int> Indices<T>(IEnumerable<T> items) where T : class =>
        items.Select((item, index) => (item, index)).ToDictionary(pair => pair.item, pair => pair.index);

    private static string Name(string? name) => name is null ? "(null)"
        : $"\"{JsonEncodedText.Encode(name, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";

    private static string Reference(int index, string? name) => $"[{index}] {Name(name)}";
    private static string YesNo(bool value) => value ? "yes" : "no";
    private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string Range(float min, float max) => $"[{Number(min)}, {Number(max)}]";
    private static string Vector(Vector3 value) => $"({Number(value.X)}, {Number(value.Y)}, {Number(value.Z)})";

    private static string Transform(BoneTransform pose) =>
        $"{Transform(new RigidTransform(pose.TranslationMetres, pose.Rotation))}  scale {Vector(pose.Scale)}";

    private static string Transform(RigidTransform pose) => $"translation (m) {Vector(pose.TranslationMetres)}"
        + $"  rotation (xyzw) ({Number(pose.Rotation.X)}, {Number(pose.Rotation.Y)}, {Number(pose.Rotation.Z)}, {Number(pose.Rotation.W)})";

    private static string Frames(JointEndpointFrames frames) => $"A {Transform(frames.A)}  B {Transform(frames.B)}";
}
