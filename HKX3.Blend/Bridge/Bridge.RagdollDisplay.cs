using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Serialization;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record DisplayCollider(string BodyObjectId, string BoneObjectId, string ShapeObjectId, string? Name,
        PreviewShape Shape, [property: JsonIgnore] int BoneSlot, [property: JsonIgnore] RigidTransform BodyFromShape)
    {
        public PreviewFrame Frame => ReadPreviewFrame(BodyFromShape);
    }

    private readonly record struct ColliderVisit(Shape? Shape, Shape Parent, RigidTransform BodyFromShape, bool Exit = false);
    private readonly record struct ColliderIssue(string Subject, string Detail);

    /// \brief Reads physical leaf occurrences for the viewport and optional ground bounds without solver approximations.
    private static (DisplayCollider[] Colliders, ColliderIssue[] Issues) ReadDisplayColliders(Ragdoll? ragdoll)
    {
        if (ragdoll is null)
            return ([], []);

        var colliders = new List<DisplayCollider>();
        var issues = new List<ColliderIssue>();
        foreach (var occurrence in ragdoll.PhysicsData.RagdollColliders)
        {
            var collider = occurrence.AsCollider();
            var body = collider.Body;
            string subject = $"rigid body '{body.Name}' ({body.ObjectId})";
            if (collider.Shape is not { } root)
            {
                issues.Add(new ColliderIssue(subject, "The rigid body has no collision shape."));
                continue;
            }
            if (occurrence.Bones.Count == 0)
            {
                issues.Add(new ColliderIssue(subject, "The rigid body has no bound reference bone."));
                continue;
            }

            var bone = occurrence.Bones[0];
            ReadColliderLeaves(root, (shape, frame, geometry) => colliders.Add(new DisplayCollider(body.ObjectId,
                bone.ObjectId, shape.ObjectId, body.Name, geometry, bone.Slot, frame)),
                (shape, reason) => issues.Add(new ColliderIssue($"{subject}, shape {shape.TypeName} ({shape.ObjectId})", reason)));
        }
        return (colliders.ToArray(), issues.ToArray());
    }

    /// \brief Visits shared definitions once per enabled occurrence, rejecting only cycles on the active path.
    private static void ReadColliderLeaves(Shape root, Action<Shape, RigidTransform, PreviewShape> read,
        Action<Shape, string> warn)
    {
        var active = new HashSet<Shape>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<ColliderVisit>();
        pending.Push(new ColliderVisit(root, root, new RigidTransform(Vector3.Zero, Quaternion.Identity)));

        while (pending.TryPop(out var visit))
        {
            var (shape, parent, frame, exit) = visit;
            if (shape is null)
            {
                warn(parent, "An enabled collider occurrence has no child shape.");
                continue;
            }
            if (exit)
            {
                active.Remove(shape);
                continue;
            }
            if (!active.Add(shape))
            {
                warn(shape, "The collider shape graph contains a cycle.");
                continue;
            }

            pending.Push(visit with { Exit = true });
            try
            {
                var geometry = shape.GetGeometry();
                switch (geometry)
                {
                    case TransformedShapeGeometry transform:
                        pending.Push(new ColliderVisit(transform.Child, shape, ComposeColliderFrames(frame, transform.ShapeFromChild)));
                        break;
                    case ListShapeGeometry list:
                        for (int index = list.Slots.Count - 1; index >= 0; index--)
                        {
                            if (list.Slots[index] is not { IsEnabled: true } slot)
                                continue;
                            pending.Push(new ColliderVisit(slot.Shape, shape, frame));
                        }
                        break;
                    case MoppTreeGeometry tree:
                        pending.Push(new ColliderVisit(tree.Collection, shape, frame));
                        break;
                    case BoundingVolumeGeometry wrapper:
                        pending.Push(new ColliderVisit(wrapper.Child, shape, frame));
                        break;
                    default:
                        read(shape, frame, ReadColliderShape(geometry, shape.TypeName));
                        break;
                }
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                warn(shape, error.Message);
            }
        }
    }

    /// \brief Reads primitive geometry shared by Jolt, display meshes, and ground bounds.
    private static PreviewShape ReadColliderShape(ShapeGeometry geometry, string typeName) => geometry switch
    {
        SphereGeometry sphere => new("sphere", RadiusMetres: PositiveDimension(sphere.RadiusMetres)),
        CapsuleGeometry capsule => new("capsule", RadiusMetres: PositiveDimension(capsule.RadiusMetres),
            PointAMetres: PreviewVector(capsule.EndpointAMetres), PointBMetres: PreviewVector(capsule.EndpointBMetres)),
        BoxGeometry box => new("box", HalfExtentsMetres: [PositiveDimension(box.HalfExtentsMetres.X),
            PositiveDimension(box.HalfExtentsMetres.Y), PositiveDimension(box.HalfExtentsMetres.Z)],
            ConvexRadiusMetres: NonnegativeDimension(box.ConvexRadiusMetres)),
        ConvexHullGeometry { VerticesMetres.Count: 0 } => throw new InvalidDataException("The collider hull has no authored vertices."),
        ConvexHullGeometry hull => new("hull", ConvexRadiusMetres: NonnegativeDimension(hull.ConvexRadiusMetres),
            VerticesMetres: hull.VerticesMetres.Select(PreviewVector).ToArray()),
        _ => throw new NotSupportedException($"Collider surfaces for {typeName} are unsupported.")
    };

    private static RigidTransform ComposeColliderFrames(RigidTransform parent, RigidTransform child) => new(
        ModelPoint(parent, child.TranslationMetres), Quaternion.Normalize(parent.Rotation * child.Rotation));
}
