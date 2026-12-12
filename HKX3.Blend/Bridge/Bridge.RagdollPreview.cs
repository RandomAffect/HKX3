using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record JoltSimulationSnapshot(int SchemaVersion, string RootObjectId, string PersistedSnapshotSha256,
        string RagdollObjectId, string SkeletonObjectId, JoltBody[] Bodies, JoltCollisionFilter CollisionFilter,
        JoltJoint[] Joints);

    private sealed record JoltBody(string ObjectId, string? Name, string[] BoneObjectIds, string? ShapeObjectId,
        string MotionObjectId, string? SavedMotionObjectId, PreviewFrame ReferenceFrame, JoltMotion LiveMotion,
        JoltMotion? SavedMotion, JoltBodyMaterial Material, CollisionFilterSpec Filter, uint NativeCollisionFilterInfo,
        JoltShapeOccurrence[] ShapeOccurrences);

    /// \brief Keeps API-unit values and native motion bytes independent of the solver's body settings.
    private sealed record JoltMotion(string MotionType, byte NativeMotionType, int NativeQualityIndex, float? MassKilograms,
        float[][]? InertiaAtCenterOfMassKgM2, float[] NativeInverseInertiaAndMass, float[] CenterOfMassMetres,
        float[] LinearVelocityMetresPerSecond, float[] AngularVelocityDegreesPerSecond, float? ObjectRadiusMetres,
        float? LinearDamping, float? AngularDamping, float? GravityMultiplier, float? TimeFactor,
        byte PackedMaxLinearVelocity, byte PackedMaxAngularVelocity);

    private sealed record JoltBodyMaterial(float? Friction, float? Restitution, float? RollingFrictionMultiplier,
        string ResponseType, sbyte NativeResponseType);

    /// \brief Records an authored shape occurrence in body space before any contact policy is applied.
    private sealed record JoltShapeOccurrence(string? ShapeObjectId, string OccurrencePath, PreviewFrame Frame,
        bool Enabled, string Kind, PreviewShape? Shape, string? NativeType, bool? SlotEnabled, uint? CollisionFilterInfo,
        string? Issue);

    private readonly record struct JoltShapeVisit(Shape? Shape, string Path, RigidTransform BodyFromShape, bool Enabled,
        bool? SlotEnabled = null, uint? CollisionFilterInfo = null, bool Exit = false);

    private sealed record JoltCollisionFilter(string Kind, uint[]? LayerMasks = null, string? NativeType = null);

    private sealed record PreviewShape(string Kind, float? RadiusMetres = null, float[]? PointAMetres = null,
        float[]? PointBMetres = null, float[]? HalfExtentsMetres = null, float? ConvexRadiusMetres = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float[][]? VerticesMetres = null);

    private sealed record PreviewFrame(float[] TranslationMetres, float[] RotationXyzw);

    /// \brief Reads the selected ragdoll's bodies and unique joint instances from one source model.
    private static JoltSimulationSnapshot ReadJoltSimulationSnapshot(string pathname) =>
        ReadJoltSimulationSnapshot(SkeletonModel.ReadSkeleton(pathname));

    private static JoltSimulationSnapshot ReadJoltSimulationSnapshot(SkeletonModel model)
    {
        var ragdoll = model.Armature.Ragdoll ?? throw new InvalidDataException("The linked skeleton has no ragdoll.");
        var referencePose = ragdoll.ValidateReferenceBodyPlacement();
        var bodies = ragdoll.PhysicsData.RagdollColliders.Select(occurrence => ReadJoltBody(occurrence, referencePose)).ToArray();
        if (bodies.Length == 0)
            throw new InvalidDataException("The ragdoll has no rigid bodies for simulation.");

        var physics = model.GetPhysicsData();
        var joints = ragdoll.Constraints.Distinct().Select(joint => ReadJoltJoint(joint, physics)).ToArray();
        var filter = ReadJoltCollisionFilter(physics.CompanionData?.m_worldCinfo?.m_collisionFilter);
        var snapshot = new JoltSimulationSnapshot(1, model.RootObjectId, model.PersistedSnapshotSha256, ragdoll.ObjectId,
            ragdoll.SkeletonObjectId, bodies, filter, joints);
        GC.KeepAlive(model);
        return snapshot;
    }

    private static JoltBody ReadJoltBody(RagdollCollider occurrence, BoneTransform?[] referencePose)
    {
        var collider = occurrence.AsCollider();
        var body = collider.Body;
        var bones = occurrence.Bones;
        var frame = bones.Count != 0 && referencePose[bones[0].Slot] is { } pose
            ? new RigidTransform(pose.TranslationMetres, pose.Rotation) : body.GetReferenceModelTransform();
        var state = body.GetPhysicsState();
        var material = state.Material;
        var shape = collider.Shape;
        var (motionId, savedMotionId) = ReadBodyMotionIds(collider);
        return new JoltBody(body.ObjectId, body.Name, bones.Select(bone => bone.ObjectId).ToArray(),
            shape?.ObjectId, motionId, savedMotionId, ReadPreviewFrame(frame),
            ReadJoltMotion(state.LiveMotion), state.SavedMotion is { } saved ? ReadJoltMotion(saved) : null,
            new JoltBodyMaterial(FiniteOrNull(material.Friction), FiniteOrNull(material.Restitution),
                FiniteOrNull(material.RollingFrictionMultiplier), PreviewResponseKind(material.ResponseType), (sbyte)material.ResponseType),
            state.Filter, state.NativeCollisionFilterInfo, ReadJoltShapeOccurrences(shape));
    }

    private static (string Live, string? Saved) ReadBodyMotionIds(Collider collider)
    {
        var data = collider.GetData();
        var motion = data.GetNative(collider).m_motion;
        return (data.GetObjectId(motion), motion.m_savedMotion is { } saved ? data.GetObjectId(saved) : null);
    }

    private static JoltMotion ReadJoltMotion(BodyMotionState motion)
    {
        var inverse = motion.NativeInverseInertiaAndMass;
        return new JoltMotion(PreviewMotionKind(motion.MotionType), (byte)motion.MotionType, motion.NativeQualityIndex,
            motion.MassKilograms, ReadPreviewInertia(motion.InertiaAtCenterOfMass), [inverse.X, inverse.Y, inverse.Z, inverse.W],
            MotionVector(motion.CenterOfMassMetres), MotionVector(motion.LinearVelocityMetresPerSecond),
            MotionVector(motion.AngularVelocityDegreesPerSecond), FiniteOrNull(motion.ObjectRadiusMetres),
            FiniteOrNull(motion.LinearDamping), FiniteOrNull(motion.AngularDamping), FiniteOrNull(motion.GravityMultiplier),
            FiniteOrNull(motion.TimeFactor), motion.PackedMaxLinearVelocity, motion.PackedMaxAngularVelocity);
    }

    private static float[] MotionVector(Vector3 value) => [value.X, value.Y, value.Z];

    /// \brief Retains every rigid-wrapper and list occurrence in source order, including disabled and absent children.
    private static JoltShapeOccurrence[] ReadJoltShapeOccurrences(Shape? root)
    {
        var occurrences = new List<JoltShapeOccurrence>();
        var active = new HashSet<Shape>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<JoltShapeVisit>();
        pending.Push(new JoltShapeVisit(root, "$", new RigidTransform(Vector3.Zero, Quaternion.Identity), true));
        while (pending.TryPop(out var visit))
        {
            var (shape, path, frame, enabled, slotEnabled, filter, exit) = visit;
            if (shape is null)
            {
                Add("absent", issue: "The collider occurrence has no shape.");
                continue;
            }
            if (exit)
            {
                active.Remove(shape);
                continue;
            }
            if (!active.Add(shape))
            {
                Add("unsupported", issue: "The collider shape graph contains a cycle.");
                continue;
            }

            pending.Push(visit with { Exit = true });
            try
            {
                var geometry = shape.GetGeometry();
                switch (geometry)
                {
                    case TransformedShapeGeometry transform:
                        var childFrame = ComposeColliderFrames(frame, transform.ShapeFromChild);
                        Add("transform");
                        pending.Push(new JoltShapeVisit(transform.Child, $"{path}.child", childFrame, enabled));
                        break;
                    case ListShapeGeometry list:
                        Add("list");
                        for (int index = list.Slots.Count - 1; index >= 0; index--)
                        {
                            var slot = list.Slots[index];
                            string childPath = FormattableString.Invariant($"{path}[{slot.Index}]");
                            pending.Push(new JoltShapeVisit(slot.Shape, childPath, frame, enabled && slot.IsEnabled,
                                slot.IsEnabled, slot.CollisionFilterInfo));
                        }
                        break;
                    default:
                        Add("leaf", ReadColliderShape(geometry, shape.TypeName));
                        break;
                }
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                Add("unsupported", issue: error.Message);
            }

            void Add(string kind, PreviewShape? geometry = null, string? issue = null) =>
                occurrences.Add(new JoltShapeOccurrence(shape?.ObjectId, path, ReadPreviewFrame(frame), enabled,
                    kind, geometry, shape?.TypeName, slotEnabled, filter, issue));
        }
        return occurrences.ToArray();
    }

    private static string PreviewMotionKind(BodyMotionType type) => type switch
    {
        BodyMotionType.Fixed => "fixed",
        BodyMotionType.Keyframed => "keyframed",
        BodyMotionType.Dynamic or BodyMotionType.SphereInertia or BodyMotionType.BoxInertia
            or BodyMotionType.ThinBoxInertia => "dynamic",
        _ => "unsupported"
    };

    private static string PreviewResponseKind(BodyResponseType type) => type switch
    {
        BodyResponseType.SimpleContact => "simpleContact",
        BodyResponseType.Reporting => "reporting",
        BodyResponseType.None => "none",
        _ => "unsupported"
    };

    /// \brief Reads authored body-local inertia rows about the center of mass, in kg·m².
    private static float[][]? ReadPreviewInertia(InertiaTensor? authored) => authored is InertiaTensor tensor
        ? [[tensor.XX, tensor.XY, tensor.XZ], [tensor.XY, tensor.YY, tensor.YZ], [tensor.XZ, tensor.YZ, tensor.ZZ]]
        : null;

    /// \brief Reads the explicit group table when the bound companion supplies one.
    private static JoltCollisionFilter ReadJoltCollisionFilter(hkpCollisionFilter? filter) => filter switch
    {
        null => new("default"),
        hkpGroupFilter group => new("group", group.m_collisionLookupTable.ToArray()),
        hkpNullCollisionFilter => new("null"),
        _ => new("unsupported", NativeType: filter.GetType().Name)
    };

    private static PreviewFrame ReadPreviewFrame(RigidTransform pose) => new(PreviewVector(pose.TranslationMetres),
        [pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W]);

    private static float[] PreviewVector(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z)
        ? [value.X, value.Y, value.Z] : throw new InvalidDataException("The physics data has a non-finite position.");

    private static float PositiveDimension(float value) => float.IsFinite(value) && value > 0f ? value
        : throw new InvalidDataException("The collision shape has a non-positive or non-finite dimension.");

    private static float NonnegativeDimension(float value) => float.IsFinite(value) && value >= 0f ? value
        : throw new InvalidDataException("The collision shape has a negative or non-finite convex radius.");

    private static float? FiniteOrNull(float? value) => value is float actual && float.IsFinite(actual) ? actual : null;
}
