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

    private readonly record struct ColliderVisit(Shape? Shape, Shape Parent, RigidTransform BodyFromShape,
        string Path, uint? ChildFilterInfo = null, bool Exit = false);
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
            ReadColliderLeaves(root, (shape, frame, _, geometry) => colliders.Add(new DisplayCollider(body.ObjectId,
                bone.ObjectId, shape.ObjectId, body.Name, geometry, bone.Slot, frame)),
                (shape, _, reason) => issues.Add(new ColliderIssue($"{subject}, shape {shape.TypeName} ({shape.ObjectId})", reason)));
        }
        return (colliders.ToArray(), issues.ToArray());
    }

    /// \brief Visits shared definitions once per enabled occurrence, rejecting only cycles on the active path.
    private static void ReadColliderLeaves(Shape root, Action<Shape, RigidTransform, string, PreviewShape> read,
        Action<Shape, string, string> warn, bool nativeContact = false, uint? bodyFilterInfo = null)
    {
        var active = new HashSet<Shape>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<ColliderVisit>();
        pending.Push(new ColliderVisit(root, root, new RigidTransform(Vector3.Zero, Quaternion.Identity), "$"));

        while (pending.TryPop(out var visit))
        {
            var (shape, parent, frame, path, childFilterInfo, exit) = visit;
            if (shape is null)
            {
                warn(parent, path, "An enabled collider occurrence has no child shape.");
                continue;
            }
            if (exit)
            {
                active.Remove(shape);
                continue;
            }
            if (!active.Add(shape))
            {
                warn(shape, path, "The collider shape graph contains a cycle.");
                continue;
            }
            // Havok's all-ones sentinel takes the filter from the root collidable.
            if (bodyFilterInfo is uint filter && childFilterInfo is uint childFilter
                && childFilter != filter && childFilter != uint.MaxValue)
                warn(shape, path, "Blender's compound collider cannot use a different filter for this child.");

            pending.Push(visit with { Exit = true });
            try
            {
                var geometry = shape.GetGeometry();
                switch (geometry)
                {
                    case TransformedShapeGeometry transform:
                        pending.Push(new ColliderVisit(transform.Child, shape, ComposeColliderFrames(frame, transform.ShapeFromChild),
                            $"{path}.child"));
                        break;
                    case ListShapeGeometry list:
                        for (int index = list.Slots.Count - 1; index >= 0; index--)
                        {
                            if (list.Slots[index] is not { IsEnabled: true } slot)
                                continue;
                            string childPath = FormattableString.Invariant($"{path}[{slot.Index}]");
                            pending.Push(new ColliderVisit(slot.Shape, shape, frame, childPath, slot.CollisionFilterInfo));
                        }
                        break;
                    case MoppTreeGeometry tree when !nativeContact:
                        pending.Push(new ColliderVisit(tree.Collection, shape, frame, $"{path}.child"));
                        break;
                    case BoundingVolumeGeometry wrapper when !nativeContact:
                        pending.Push(new ColliderVisit(wrapper.Child, shape, frame, $"{path}.child"));
                        break;
                    case MoppTreeGeometry or BoundingVolumeGeometry:
                        throw new NotSupportedException("The native contact projection cannot preserve this collision wrapper's semantics.");
                    default:
                        read(shape, frame, path, ReadColliderShape(geometry, shape.TypeName));
                        break;
                }
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                warn(shape, path, error.Message);
            }
        }
    }

    private static PreviewShape ReadColliderShape(ShapeGeometry geometry, string typeName)
    {
        if (geometry is ConvexHullGeometry hull)
        {
            if (hull.VerticesMetres.Count == 0)
                throw new InvalidDataException("The collider hull has no authored vertices.");
            return new PreviewShape("hull", ConvexRadiusMetres: NonnegativeDimension(hull.ConvexRadiusMetres),
                VerticesMetres: hull.VerticesMetres.Select(PreviewVector).ToArray());
        }
        return ReadPrimitiveShape(geometry) ?? throw new NotSupportedException($"Collider surfaces for {typeName} are unsupported.");
    }

    private static RigidTransform ComposeColliderFrames(RigidTransform parent, RigidTransform child) => new(
        ModelPoint(parent, child.TranslationMetres), Quaternion.Normalize(parent.Rotation * child.Rotation));
}
