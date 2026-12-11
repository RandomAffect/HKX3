using System.IO;
using System.Numerics;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record GroundBounds(float[] MinimumMetres, float[] MaximumMetres);
    private readonly record struct Extents(Vector3 Minimum, Vector3 Maximum);

    /// \brief Reads the union of physical collider bounds in the validated reference bone frames.
    private static (GroundBounds? Bounds, string? Warning) ReadGroundBounds(BoneTransform?[]? referencePose,
        DisplayCollider[] colliders, ColliderIssue[] issues)
    {
        if (referencePose is null)
            return (null, "Ground plane skipped. The imported skeleton has no ragdoll.");
        if (issues.Length != 0)
            return (null, $"Ground plane skipped. Automatic collider bounds are unavailable for {issues[0].Subject}. {issues[0].Detail}");
        if (colliders.Length == 0)
            return (null, "Ground plane skipped. The ragdoll has no enabled physical collider bounds.");

        string? bodyId = null;
        try
        {
            Extents? total = null;
            foreach (var collider in colliders)
            {
                bodyId = collider.BodyObjectId;
                var pose = referencePose[collider.BoneSlot]!.Value;
                var modelFromShape = ComposeColliderFrames(new RigidTransform(pose.TranslationMetres, pose.Rotation),
                    collider.BodyFromShape);
                var bounds = ReadShapeExtents(collider.Shape, modelFromShape);
                total = total is { } a ? new Extents(Vector3.Min(a.Minimum, bounds.Minimum),
                    Vector3.Max(a.Maximum, bounds.Maximum)) : bounds;
            }

            var footprint = total!.Value;
            return (new GroundBounds(PreviewVector(footprint.Minimum), PreviewVector(footprint.Maximum)), null);
        }
        catch (InvalidDataException error)
        {
            return (null, $"Ground plane skipped. Automatic collider bounds are unavailable for rigid body {bodyId}. {error.Message}");
        }
    }

    /// \brief Computes exact extrema directly from the authored primitive rather than a tessellated display mesh.
    private static Extents ReadShapeExtents(PreviewShape shape, RigidTransform frame)
    {
        switch (shape.Kind)
        {
            case "sphere":
                return Padded(frame.TranslationMetres, frame.TranslationMetres, shape.RadiusMetres!.Value);
            case "capsule":
                return Padded(ModelPoint(frame, new Vector3(shape.PointAMetres!)),
                    ModelPoint(frame, new Vector3(shape.PointBMetres!)), shape.RadiusMetres!.Value);
            case "box":
                var half = new Vector3(shape.HalfExtentsMetres!);
                var rotatedHalf = Vector3.Abs(Vector3.Transform(Vector3.UnitX, frame.Rotation)) * half.X
                    + Vector3.Abs(Vector3.Transform(Vector3.UnitY, frame.Rotation)) * half.Y
                    + Vector3.Abs(Vector3.Transform(Vector3.UnitZ, frame.Rotation)) * half.Z;
                return Padded(frame.TranslationMetres - rotatedHalf, frame.TranslationMetres + rotatedHalf,
                    shape.ConvexRadiusMetres!.Value);
            case "hull":
                var vertices = shape.VerticesMetres!;
                var lower = ModelPoint(frame, new Vector3(vertices[0]));
                var upper = lower;
                for (int index = 1; index < vertices.Length; index++)
                {
                    var point = ModelPoint(frame, new Vector3(vertices[index]));
                    lower = Vector3.Min(lower, point);
                    upper = Vector3.Max(upper, point);
                }
                return Padded(lower, upper, shape.ConvexRadiusMetres!.Value);
            default:
                throw new InvalidDataException($"Collider bounds for {shape.Kind} are unsupported.");
        }
    }

    private static Vector3 ModelPoint(RigidTransform frame, Vector3 point)
    {
        var transformed = Vector3.Transform(point, frame.Rotation) + frame.TranslationMetres;
        if (!FiniteExtentsPoint(transformed))
            throw new InvalidDataException("A collider point has no finite model-space position.");
        return transformed;
    }

    private static Extents Padded(Vector3 a, Vector3 b, float radius)
    {
        var padding = new Vector3(radius);
        var bounds = new Extents(Vector3.Min(a, b) - padding, Vector3.Max(a, b) + padding);
        if (!FiniteExtentsPoint(bounds.Minimum) || !FiniteExtentsPoint(bounds.Maximum))
            throw new InvalidDataException("The collider has no finite model-space bounds.");
        return bounds;
    }

    private static bool FiniteExtentsPoint(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
