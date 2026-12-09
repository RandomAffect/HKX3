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
    /// \brief Writes a newly opened skeleton with UUIDs from the same packfile and zero-based references.
    internal static void Write(SkeletonModel model, PackFile pack, SkeletonAssetBinding binding, TextWriter output)
    {
        var armature = model.Armature;
        var bones = armature.Bones;
        var boneIndices = Indices(bones);
        output.WriteLine($"Root UUID {pack.GetObjectId(pack.Root)}");
        output.WriteLine($"Armature {Name(armature.Name)}  UUID {pack.GetObjectId(binding.Animation)}");
        output.WriteLine($"  Bones ({bones.Count})");
        for (int index = 0; index < bones.Count; index++)
        {
            var bone = bones[index];
            string parent = bone.Parent is { } p ? Reference(boneIndices[p], p.Name) : "(root)";
            WriteBone(output, index, bone.Name, parent, bone.LockTranslation, bone.GetReferenceLocalTransform(),
                pack.GetObjectId(binding.Animation.m_bones[index]));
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
                WriteMap(output, forward, binding.ForwardMap!, pack, MapBone);
            if (armature.RagdollToAnimation is { } reverse)
                WriteMap(output, reverse, binding.ReverseMap!, pack, MapBone);

            WriteRagdoll(output, ragdoll, ragdollBones, ragdollBoneIndices, pack, binding.Ragdoll!, model.GetPhysicsData());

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

    private static void WriteBone(TextWriter output, int index, string? name, string parent, bool locked, BoneTransform pose,
        string uuid)
    {
        output.WriteLine($"    {Reference(index, name)}  UUID {uuid}");
        output.WriteLine($"      Parent {parent}");
        output.WriteLine($"      Lock translation {YesNo(locked)}");
        output.WriteLine($"      Reference local transform  {Transform(pose)}");
    }

    private static void WriteMap(TextWriter output, SkeletonMap map, hkaSkeletonMapper mapper, PackFile pack,
        Func<SkeletonMapBone, string> boneReference)
    {
        string title = map.FromAnimation ? "Animation to ragdoll map" : "Ragdoll to animation map";
        var mapData = mapper.m_mapping;
        output.WriteLine($"{title}  UUID {pack.GetObjectId(mapper)}");
        output.WriteLine($"  Mapping data UUID {pack.GetObjectId(mapData)}");
        output.WriteLine($"  Mapping type {map.MappingType}");
        output.WriteLine($"  Keep unmapped local {YesNo(map.KeepUnmappedLocal)}");
        output.WriteLine($"  Extracted motion offset  {Transform(map.ExtractedMotionMapping)}");

        var simple = map.SimpleMappings;
        output.WriteLine($"  Simple mappings ({simple.Count})");
        for (int index = 0; index < simple.Count; index++)
        {
            var mapping = simple[index];
            output.WriteLine($"    {boneReference(mapping.Source)} -> {boneReference(mapping.Destination)}"
                + $"  UUID {pack.GetObjectId(mapData.m_simpleMappings[index])}");
            output.WriteLine($"      Source-from-destination offset  {Transform(mapping.Offset)}");
        }

        var chains = map.ChainMappings;
        output.WriteLine($"  Chain mappings ({chains.Count})");
        for (int index = 0; index < chains.Count; index++)
        {
            var mapping = chains[index];
            output.WriteLine($"    {boneReference(mapping.SourceStart)} to {boneReference(mapping.SourceEnd)}"
                + $" -> {boneReference(mapping.DestinationStart)} to {boneReference(mapping.DestinationEnd)}"
                + $"  UUID {pack.GetObjectId(mapData.m_chainMappings[index])}");
            output.WriteLine($"      Start offset  {Transform(mapping.Offsets.Start)}");
            output.WriteLine($"      End offset    {Transform(mapping.Offsets.End)}");
        }

        output.WriteLine($"  Unmapped destination bones ({map.UnmappedBoneCount})");
        foreach (var bone in map.UnmappedBones)
            output.WriteLine($"    {boneReference(bone)}");
        output.WriteLine();
    }

    private static void WriteRagdoll(TextWriter output, Ragdoll ragdoll, IReadOnlyList<RagdollBone> bones,
        Dictionary<RagdollBone, int> boneIndices, PackFile pack, hkaRagdollInstance instance, PhysicsDataState nativePhysics)
    {
        var physics = ragdoll.PhysicsData;
        var ragdollColliders = physics.RagdollColliders;
        var namedColliders = physics.NamedColliders;
        var ragdollBodies = ragdoll.Bodies;
        var bodyIndices = Indices(ragdollBodies.Concat(namedColliders.Select(collider => collider.AsCollider().Body)).Distinct());
        var shapes = new List<Shape>();
        var shapeIndices = new Dictionary<Shape, int>();

        var skeleton = instance.m_skeleton!;
        output.WriteLine($"Ragdoll {Name(ragdoll.Name)}  UUID {pack.GetObjectId(instance)}");
        output.WriteLine($"  Skeleton UUID {pack.GetObjectId(skeleton)}");
        output.WriteLine($"  Bones ({bones.Count})");
        for (int index = 0; index < bones.Count; index++)
        {
            var bone = bones[index];
            string parent = bone.Parent is { } p ? Reference(boneIndices[p], p.Name) : "(root)";
            WriteBone(output, index, bone.Name, parent, bone.LockTranslation, bone.GetReferenceLocalTransform(),
                pack.GetObjectId(skeleton.m_bones[index]));
            output.WriteLine($"      Rigid body {BodyReference(bone.Body)}");
        }

        if (nativePhysics.CompanionSystem is { } system)
            output.WriteLine($"  Companion physics system yes  UUID {pack.GetObjectId(system)}");
        else
            output.WriteLine("  Companion physics system no");
        if (nativePhysics.CompanionData is { } data)
            output.WriteLine($"  Companion physics data UUID {pack.GetObjectId(data)}");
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
            var native = nativePhysics.GetNative(shape);
            output.WriteLine($"    [{index}] {shape.TypeName}  UUID {pack.GetObjectId(native)}");
            output.WriteLine($"      Geometry  {Describe(() => Geometry(shape.GetGeometry(), ShapeReference))}");
            if (native is hkpMoppBvTreeShape { m_code: { } code })
                output.WriteLine($"      MOPP code UUID {pack.GetObjectId(code)}");
            var children = shape.Children;
            if (children.Count != 0)
                output.WriteLine($"      Children  {string.Join(", ", children.Select(ShapeReference))}");
        }

        WriteJoints(output, ragdoll, physics.JointConstraints, pack, nativePhysics, BodyReference);
        foreach (string diagnostic in physics.Diagnostics)
            output.WriteLine($"  Physics diagnostic  {Name(diagnostic)}");

        string BodyReference(RigidBody? body) => body is null ? "(none)" : Reference(bodyIndices[body], body.Name);

        string ShapeReference(Shape? shape)
        {
            if (shape is null)
                return "(none)";
            if (shapeIndices.TryAdd(shape, shapes.Count))
                shapes.Add(shape);
            return $"[{shapeIndices[shape]}]";
        }

        void WriteCollider(Collider collider)
        {
            var body = collider.Body;
            output.WriteLine($"    {BodyReference(body)}  UUID {pack.GetObjectId(nativePhysics.GetNative(body))}");
            output.WriteLine($"      Model-from-body transform  {Transform(collider.ModelFromBody)}");
            output.WriteLine($"      Shape {(collider.Shape is { } shape ? ShapeReference(shape) : "(none)")}");
        }
    }

    private static void WriteJoints(TextWriter output, Ragdoll ragdoll, IReadOnlyList<JointConstraint> joints,
        PackFile pack, PhysicsDataState nativePhysics, Func<RigidBody?, string> bodyReference)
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
            output.WriteLine($"      {role} {Name(instance.Name)}  priority {instance.Priority}"
                + $"  UUID {pack.GetObjectId(nativePhysics.GetNative(instance))}");
            output.WriteLine($"        Body-local frames  {Describe(() => Frames(instance.GetEndpointFrames()))}");
            var definition = instance.Definition;
            bool firstUse = constraintIndices.TryAdd(definition, constraintIndices.Count);
            output.WriteLine($"        Definition [{constraintIndices[definition]}] {definition.TypeName}"
                + $"  UUID {pack.GetObjectId(nativePhysics.GetNative(definition))}");
            if (!firstUse)
                return;

            output.WriteLine($"          Angular limits (degrees)  {Describe(() => Limits(definition.GetLimits()))}");
            var motors = definition.Motors;
            for (int slot = 0; slot < motors.Count; slot++)
            {
                if (motors[slot] is { } motor)
                {
                    bool firstMotorUse = motorIndices.TryAdd(motor, motorIndices.Count);
                    output.WriteLine($"          Motor slot [{slot}]  motor [{motorIndices[motor]}] {motor.TypeName}"
                        + $"  UUID {pack.GetObjectId(nativePhysics.GetNative(motor))}");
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

    private static string Geometry(ShapeGeometry geometry, Func<Shape?, string> shapeReference) => geometry switch
    {
        CapsuleGeometry capsule => $"endpoint A (m) {Vector(capsule.EndpointAMetres)}  endpoint B (m) {Vector(capsule.EndpointBMetres)}"
            + $"  radius (m) {Number(capsule.RadiusMetres)}",
        SphereGeometry sphere => $"radius (m) {Number(sphere.RadiusMetres)}",
        BoxGeometry box => $"half extents (m) {Vector(box.HalfExtentsMetres)}  convex radius (m) {Number(box.ConvexRadiusMetres)}",
        TransformedShapeGeometry wrapper => $"child {shapeReference(wrapper.Child)}  shape-from-child {Transform(wrapper.ShapeFromChild)}",
        ConvexHullGeometry hull => $"vertices {hull.VerticesMetres.Count}  planes {hull.Planes.Count}  {Bounds(hull.LocalBounds)}"
            + $"  convex radius (m) {Number(hull.ConvexRadiusMetres)}",
        ListShapeGeometry list => $"slots {list.Slots.Count}  disabled {list.StoredDisabledChildCount}  {Bounds(list.LocalBounds)}",
        MoppTreeGeometry tree => $"collection {shapeReference(tree.Collection)}  MOPP bytes {tree.Code?.Bytes.Count ?? 0}",
        CylinderGeometry cylinder => $"endpoint A (m) {Vector(cylinder.EndpointAMetres)}  endpoint B (m) {Vector(cylinder.EndpointBMetres)}"
            + $"  radius (m) {Number(cylinder.RadiusMetres)}  convex radius (m) {Number(cylinder.ConvexRadiusMetres)}",
        TriangleGeometry triangle => $"vertices (m) {Vector(triangle.VertexAMetres)} {Vector(triangle.VertexBMetres)} {Vector(triangle.VertexCMetres)}"
            + $"  convex radius (m) {Number(triangle.ConvexRadiusMetres)}",
        MultiSphereGeometry spheres => $"spheres {spheres.Spheres.Count}",
        MultiRayGeometry rays => $"rays {rays.Rays.Count}  penetration distance (m) {Number(rays.PenetrationDistanceMetres)}",
        PlaneGeometry plane => $"normal {Vector(plane.Plane.Normal)}  signed offset (m) {Number(plane.Plane.OffsetMetres)}  {Bounds(plane.LocalBounds)}",
        PhantomCallbackGeometry => "phantom callback",
        BoundingVolumeGeometry bounded => $"proxy {shapeReference(bounded.Proxy)}  child {shapeReference(bounded.Child)}",
        ConvexListGeometry list => $"slots {list.Slots.Count}  {Bounds(list.LocalBounds)}",
        HeightFieldTreeGeometry tree => $"collection {shapeReference(tree.Collection)}  AABB rejection {YesNo(tree.UsesAabbRejection)}",
        HeightFieldCollectionGeometry collection => $"heightfield {shapeReference(collection.HeightField)}"
            + $"  triangle radius (m) {Number(collection.TriangleRadiusMetres)}",
        StoredHeightFieldGeometry heightfield => $"grid {heightfield.Grid.XResolution} x {heightfield.Grid.ZResolution}"
            + $"  native samples {heightfield.NativeSamples.Count}",
        CompressedHeightFieldGeometry heightfield => $"grid {heightfield.Grid.XResolution} x {heightfield.Grid.ZResolution}"
            + $"  packed samples {heightfield.NativeSamples.Count}",
        MeshGeometry mesh => $"subparts {mesh.Subparts.Count}  stored buffers {mesh.Storage.Count(part => part is not null)}",
        CompressedMeshGeometry mesh => $"explicit vertices {mesh.ExplicitVerticesMetres.Count}  chunks {mesh.Chunks.Count}"
            + $"  convex pieces {mesh.ConvexPieces.Count}  {Bounds(mesh.LocalBounds)}",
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
        NativePositionConstraintMotorDefinition position => $"{NativeEffort(position)}  tau {Number(position.Tau)}"
            + $"  damping {Number(position.Damping)}  proportional recovery velocity {Number(position.ProportionalRecoveryVelocity)}"
            + $"  constant recovery velocity (native) {Number(position.ConstantRecoveryVelocityNative)}",
        SpringDamperConstraintMotorDefinition spring => $"{NativeEffort(spring)}"
            + $"  spring constant (native) {Number(spring.SpringConstantNative)}  damping (native) {Number(spring.SpringDampingNative)}",
        VelocityConstraintMotorDefinition velocity => $"{NativeEffort(velocity)}  tau {Number(velocity.Tau)}"
            + $"  target velocity (native) {Number(velocity.VelocityTargetNative)}"
            + $"  use constraint target {YesNo(velocity.UseVelocityTargetFromConstraintTargets)}",
        CallbackConstraintMotorDefinition callback => $"{NativeEffort(callback)}  callback selector {callback.CallbackType}"
            + $"  user data ({callback.UserData0}, {callback.UserData1}, {callback.UserData2})",
        LimitedForceConstraintMotorDefinition limited => NativeEffort(limited),
        NativeConstraintMotorDefinition native => $"native discriminator {native.TypeDiscriminator}",
        _ => throw new NotSupportedException($"No formatter for {motor.GetType().Name}.")
    };

    private static string NativeEffort(LimitedForceConstraintMotorDefinition motor) =>
        $"effort (native) {Range(motor.MinEffortNative, motor.MaxEffortNative)}";

    private static string Bounds(ShapeBounds bounds) =>
        $"center (m) {Vector(bounds.CenterMetres)}  half extents (m) {Vector(bounds.HalfExtentsMetres)}";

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
