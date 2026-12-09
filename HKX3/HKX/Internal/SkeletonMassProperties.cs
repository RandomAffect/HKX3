using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

/// \brief Integrates uniform-density primitive shapes without editing the collision graph.
internal static class SkeletonMassProperties
{
    internal readonly record struct Tensor(double XX, double YY, double ZZ, double XY = 0, double XZ = 0, double YZ = 0)
    {
        internal double LargestDiagonal => Math.Max(XX, Math.Max(YY, ZZ));
        internal double LargestOffDiagonal => Math.Max(Math.Abs(XY), Math.Max(Math.Abs(XZ), Math.Abs(YZ)));

        /// \brief Expresses the centered tensor in the parent basis of a Numerics row-vector rotation.
        internal Tensor Rotate(Matrix4x4 rotation)
        {
            Vector3 x = new(rotation.M11, rotation.M21, rotation.M31);
            Vector3 y = new(rotation.M12, rotation.M22, rotation.M32);
            Vector3 z = new(rotation.M13, rotation.M23, rotation.M33);
            return new Tensor(Along(x, x), Along(y, y), Along(z, z), Along(x, y), Along(x, z), Along(y, z));
        }

        private double Along(Vector3 a, Vector3 b) => XX * a.X * b.X + YY * a.Y * b.Y + ZZ * a.Z * b.Z
            + XY * ((double)a.X * b.Y + (double)a.Y * b.X)
            + XZ * ((double)a.X * b.Z + (double)a.Z * b.X)
            + YZ * ((double)a.Y * b.Z + (double)a.Z * b.Y);
    }

    /// \brief Local center in metres, volume in cubic metres, and centered inertia per kilogram.
    internal readonly record struct Properties(Vector3 CenterMetres, double Volume, Tensor InertiaPerKilogram,
        double LargestPrincipalMomentPerKilogram);

    /// \brief Integrates one primitive, optionally placed by rigid single-child wrappers.
    internal static Properties Calculate(hkpShape shape)
    {
        var (geometry, placement) = ReadRigidPrimitive(shape);
        var properties = CalculatePrimitive(geometry);
        return properties with
        {
            CenterMetres = Vector3.Transform(properties.CenterMetres, placement.Rotation) + placement.TranslationMetres,
            InertiaPerKilogram = properties.InertiaPerKilogram.Rotate(Matrix4x4.CreateFromQuaternion(placement.Rotation))
        };
    }

    /// \brief Resolves one supported primitive and its placement through rigid single-child wrappers.
    internal static (ShapeGeometry Geometry, RigidTransform BodyFromShape) ReadRigidPrimitive(hkpShape shape)
    {
        var bodyFromShape = new RigidTransform(Vector3.Zero, Quaternion.Identity);
        HashSet<hkpShape>? visited = null;
        while (true)
        {
            (hkpShape? Child, Matrix4x4 NativeTransform)? wrapper = shape switch
            {
                hkpConvexTranslateShape translate => (translate.m_childShape.m_childShape, Matrix4x4.CreateTranslation(
                    translate.m_translation.X, translate.m_translation.Y, translate.m_translation.Z)),
                hkpConvexTransformShape transform => (transform.m_childShape.m_childShape, transform.m_transform),
                hkpTransformShape transform => (transform.m_childShape.m_childShape, transform.m_transform),
                _ => null
            };

            if (wrapper is not { } single)
                return (SkeletonShapeGeometry.ReadEditablePrimitive(shape), bodyFromShape);

            visited ??= new HashSet<hkpShape>(ReferenceEqualityComparer.Instance);
            if (!visited.Add(shape))
                throw new InvalidDataException("The collider has a cycle in its rigid shape wrappers.");

            var pose = RagdollData.DecodeRigidTransform(single.NativeTransform, "Collider wrapper");
            bodyFromShape = new RigidTransform(
                Vector3.Transform(pose.TranslationMetres, bodyFromShape.Rotation) + bodyFromShape.TranslationMetres,
                Quaternion.Normalize(Quaternion.Concatenate(pose.Rotation, bodyFromShape.Rotation)));
            shape = single.Child ?? throw new InvalidDataException("The collider has a rigid shape wrapper without a child.");
        }
    }

    /// \brief Returns the unprojected collider tensor, including products of inertia.
    internal static Properties CalculatePrimitive(ShapeGeometry geometry)
    {
        switch (geometry)
        {
            case SphereGeometry sphere:
            {
                double r = sphere.RadiusMetres;
                RequirePositive(r);
                double moment = 0.4 * r * r;
                return new Properties(Vector3.Zero, 4.0 / 3.0 * Math.PI * r * r * r,
                    new Tensor(moment, moment, moment), moment);
            }
            case BoxGeometry box:
            {
                double x = box.HalfExtentsMetres.X, y = box.HalfExtentsMetres.Y, z = box.HalfExtentsMetres.Z;
                RequirePositive(x);
                RequirePositive(y);
                RequirePositive(z);
                if (!float.IsFinite(box.ConvexRadiusMetres) || box.ConvexRadiusMetres < 0)
                    throw new InvalidDataException("The box has an invalid collision margin.");
                // Havok's authored box mass comes from the core half extents.
                Tensor tensor = new((y * y + z * z) / 3, (x * x + z * z) / 3, (x * x + y * y) / 3);
                return new Properties(Vector3.Zero, 8 * x * y * z, tensor, tensor.LargestDiagonal);
            }
            case CapsuleGeometry capsule:
                return CalculateCapsule(capsule);
            default:
                throw new NotSupportedException("The collision shape has no supported mass integration.");
        }
    }

    private static Properties CalculateCapsule(CapsuleGeometry capsule)
    {
        double ax = (double)capsule.EndpointBMetres.X - capsule.EndpointAMetres.X;
        double ay = (double)capsule.EndpointBMetres.Y - capsule.EndpointAMetres.Y;
        double az = (double)capsule.EndpointBMetres.Z - capsule.EndpointAMetres.Z;
        double length = Math.Sqrt(ax * ax + ay * ay + az * az);
        double radius = capsule.RadiusMetres;
        RequirePositive(radius);
        if (!double.IsFinite(length))
            throw new InvalidDataException("The capsule has a non-finite endpoint.");

        double r2 = radius * radius;
        double cylinderVolume = Math.PI * r2 * length;
        double endsVolume = 4.0 / 3.0 * Math.PI * r2 * radius;
        double volume = cylinderVolume + endsVolume;
        double along = (cylinderVolume * r2 / 2 + endsVolume * 0.4 * r2) / volume;
        double across = (cylinderVolume * (3 * r2 + length * length) / 12
            + endsVolume * (0.4 * r2 + length * length / 4 + 3 * length * radius / 8)) / volume;
        if (length != 0)
        {
            ax /= length;
            ay /= length;
            az /= length;
        }
        double anisotropy = along - across;
        var tensor = new Tensor(across + anisotropy * ax * ax, across + anisotropy * ay * ay,
            across + anisotropy * az * az, anisotropy * ax * ay, anisotropy * ax * az, anisotropy * ay * az);
        return new Properties(capsule.EndpointAMetres / 2f + capsule.EndpointBMetres / 2f, volume,
            tensor, Math.Max(along, across));
    }

    private static void RequirePositive(double length)
    {
        if (!double.IsFinite(length) || length <= 0)
            throw new InvalidDataException("The collider has a non-positive or non-finite dimension.");
    }
}
