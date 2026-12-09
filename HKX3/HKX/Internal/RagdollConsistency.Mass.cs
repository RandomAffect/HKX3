using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

internal static partial class RagdollConsistency
{
    private const double CenterToleranceMetres = 0.0001;
    private const double MomentRelativeTolerance = 0.001;
    private const double MomentAbsoluteTolerance = 1e-9;

    /// \brief Checks each body's authored mass properties and totals unique live dynamic bodies in model space.
    private static (RagdollCenterOfMass? Stored, RagdollCenterOfMass? Collider) CheckMass(
        SkeletonAssetBinding binding, List<RagdollConsistencyFinding> findings)
    {
        var rig = binding.Ragdoll!;
        var seen = new HashSet<hkpRigidBody>(ReferenceEqualityComparer.Instance);
        var stored = new MassSum();
        var collider = new MassSum();
        for (int index = 0; index < rig.m_rigidBodies.Count; index++)
        {
            if (rig.m_rigidBodies[index] is not { } body || !seen.Add(body))
                continue;

            string subject = $"Ragdoll rigidBodies[{index}] '{body.m_name}'";
            var motion = body.m_motion;
            if ((BodyMotionType)motion.m_type is BodyMotionType.Fixed or BodyMotionType.Keyframed)
            {
                if (motion.m_inertiaAndMassInv != Vector4.Zero)
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-motion-sentinel", subject,
                        "Fixed and keyframed live motion require zero inverse mass and inertia."));
            }
            else
            {
                var centers = CheckMotionMass(body.m_collidable.m_shape, motion, subject, findings);
                RigidTransform? modelFromBody = null;
                try
                {
                    modelFromBody = RagdollData.DecodeRigidTransform(motion.m_motionState.m_transform, subject);
                }
                catch (InvalidDataException error)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-body-transform", subject, error.Message));
                }

                stored.Include(centers.Mass, ModelPosition(centers.Stored, modelFromBody));
                collider.Include(centers.Mass, ModelPosition(centers.Collider, modelFromBody));
            }

            if (motion.m_savedMotion is { } saved)
                CheckMotionMass(body.m_collidable.m_shape, saved, $"{subject} saved motion", findings);
        }

        var storedSummary = stored.CompleteCenter;
        var colliderSummary = collider.CompleteCenter;
        string model = $"Ragdoll '{binding.RagdollSkeleton?.m_name}' model-space COM";
        if (stored.IsIncomplete || collider.IsIncomplete)
        {
            findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "model-com-unavailable", model,
                stored.IsIncomplete
                    ? "A live dynamic body lacks usable mass, a center, or a body transform for the complete comparison."
                    : "The collider-derived center is unavailable for at least one live dynamic body."));
        }
        if (storedSummary is { } actual && colliderSummary is { } expected)
            CompareCenters("model-com", model, actual.ModelPositionMetres, expected.ModelPositionMetres, findings);
        return (storedSummary, colliderSummary);
    }

    private static (double Mass, Vector3? Stored, Vector3? Collider) CheckMotionMass(
        hkpShape? shape, hkpMotion motion, string subject, List<RagdollConsistencyFinding> findings)
    {
        var type = (BodyMotionType)motion.m_type;
        if (type is not (BodyMotionType.Dynamic or BodyMotionType.BoxInertia or BodyMotionType.SphereInertia
            or BodyMotionType.ThinBoxInertia or BodyMotionType.Character))
        {
            findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "unsupported-motion", subject,
                $"Mass comparison is unavailable for motion type {motion.m_type}."));
            return (0, null, null);
        }

        var inverse = motion.m_inertiaAndMassInv;
        double mass = PositiveFinite(inverse.W) ? 1d / inverse.W : 0;
        if (mass == 0)
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-mass", subject,
                FormattableString.Invariant($"Expected positive finite inverse mass in dynamic motion. Stored inverse mass is {inverse.W:R}.")));

        var local = motion.m_motionState.m_sweptTransform.m_centerOfMassLocal;
        var center = SkyrimActorUnits.ToMetres(new Vector3(local.X, local.Y, local.Z));
        Vector3? stored = IsFiniteCenter(center) ? center : null;
        if (!stored.HasValue)
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-body-com", subject,
                "The body-local center of mass is non-finite."));

        var inertia = DecodeMoments(inverse, type, subject, findings);
        if (shape is null)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "missing-collider", subject,
                "The dynamic body has no collider shape."));
            return (mass, stored, null);
        }

        SkeletonMassProperties.Properties properties;
        try
        {
            properties = SkeletonMassProperties.Calculate(shape);
            if (!IsFiniteCenter(properties.CenterMetres))
                throw new InvalidDataException("The collider's body-local center of mass is non-finite.");
        }
        catch (NotSupportedException error)
        {
            findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "unsupported-shape", subject, error.Message));
            return (mass, stored, null);
        }
        catch (InvalidDataException error)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-collider", subject, error.Message));
            return (mass, stored, null);
        }

        if (stored is { } actual)
            CompareCenters("body-com", subject, actual, properties.CenterMetres, findings);
        if (type == BodyMotionType.Character)
            findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "unsupported-motion-inertia", subject,
                "The collider inertia comparison is unavailable for character motion."));
        else if (inertia is { } moments && mass > 0)
            CompareInertia(moments, properties.InertiaPerKilogram, mass, type, subject, findings);

        return (mass, stored, properties.CenterMetres);
    }

    private static SkeletonMassProperties.Tensor? DecodeMoments(
        Vector4 inverse, BodyMotionType type, string subject, List<RagdollConsistencyFinding> findings)
    {
        if (!PositiveFinite(inverse.X) || !PositiveFinite(inverse.Y) || !PositiveFinite(inverse.Z))
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-inertia", subject,
                "Expected three positive finite inverse moments in dynamic motion."));
            return null;
        }

        const double scale = SkyrimActorUnits.SquaredLengthScale;
        SkeletonMassProperties.Tensor moments = new(1d / (scale * inverse.X), 1d / (scale * inverse.Y), 1d / (scale * inverse.Z));
        double maximum = moments.LargestDiagonal;
        double minimum = Math.Min(moments.XX, Math.Min(moments.YY, moments.ZZ));
        double roundingTolerance = maximum * 1e-6;
        string? error = null;
        if (2 * maximum - moments.XX - moments.YY - moments.ZZ > roundingTolerance)
            error = "The largest principal moment exceeds the sum of the other two.";
        else if (type == BodyMotionType.SphereInertia && maximum - minimum > roundingTolerance)
            error = "Sphere inertia motion requires equal principal moments.";
        if (error is not null)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "invalid-inertia", subject, error));
            return null;
        }
        return moments;
    }

    private static void CompareInertia(SkeletonMassProperties.Tensor actual, SkeletonMassProperties.Tensor perKilogram,
        double mass, BodyMotionType type, string subject, List<RagdollConsistencyFinding> findings)
    {
        double xx = mass * perKilogram.XX, yy = mass * perKilogram.YY, zz = mass * perKilogram.ZZ;
        if (type == BodyMotionType.SphereInertia)
            xx = yy = zz = mass * perKilogram.LargestDiagonal;
        else
            CompareInertiaAxes(perKilogram, mass, subject, findings);
        if (MomentMatches(actual.XX, xx) && MomentMatches(actual.YY, yy) && MomentMatches(actual.ZZ, zz))
            return;

        findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "body-inertia", subject, FormattableString.Invariant(
            $"Stored moments ({actual.XX:G9}, {actual.YY:G9}, {actual.ZZ:G9}) kg·m² differ from the uniform-density collider model ({xx:G9}, {yy:G9}, {zz:G9}) kg·m² in the body axes about the respective centers of mass (tolerance 0.1% plus 1E-9 kg·m²).")));
    }

    private static void CompareInertiaAxes(SkeletonMassProperties.Tensor perKilogram, double mass, string subject,
        List<RagdollConsistencyFinding> findings)
    {
        double tolerance = MomentAbsoluteTolerance + mass * perKilogram.LargestDiagonal * MomentRelativeTolerance;
        if (mass * perKilogram.LargestOffDiagonal <= tolerance)
            return;

        findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "body-inertia-cross-terms", subject, FormattableString.Invariant(
            $"The uniform-density collider model has products of inertia (XY {mass * perKilogram.XY:G9}, XZ {mass * perKilogram.XZ:G9}, YZ {mass * perKilogram.YZ:G9}) kg·m² in the body axes. The stored diagonal-only motion omits these terms (tolerance {tolerance:G6} kg·m²).")));
    }

    private static bool MomentMatches(double actual, double expected) =>
        Math.Abs(actual - expected) <= MomentAbsoluteTolerance + Math.Abs(expected) * MomentRelativeTolerance;

    private static void CompareCenters(string code, string subject, Vector3 actual, Vector3 expected,
        List<RagdollConsistencyFinding> findings)
    {
        double x = (double)actual.X - expected.X;
        double y = (double)actual.Y - expected.Y;
        double z = (double)actual.Z - expected.Z;
        double delta = Math.Sqrt(x * x + y * y + z * z);
        if (delta <= CenterToleranceMetres)
            return;

        findings.Add(new(RagdollConsistencyKind.AlignmentDifference, code, subject, FormattableString.Invariant(
            $"Stored center of mass ({actual.X:G9}, {actual.Y:G9}, {actual.Z:G9}) m differs from the uniform-density collider center ({expected.X:G9}, {expected.Y:G9}, {expected.Z:G9}) m by {delta * 1000:G6} mm (tolerance 0.1 mm).")));
    }

    private static bool PositiveFinite(float value) => float.IsFinite(value) && value > 0;

    private static bool IsFiniteCenter(Vector3 center) =>
        float.IsFinite(center.X) && float.IsFinite(center.Y) && float.IsFinite(center.Z);

    private static Vector3? ModelPosition(Vector3? local, RigidTransform? placement)
    {
        if (local is not { } center || placement is not { } body)
            return null;

        var position = Vector3.Transform(center, body.Rotation) + body.TranslationMetres;
        return IsFiniteCenter(position) ? position : null;
    }

    /// \brief Preserves separate completeness for the authored and collider-derived model centers.
    private sealed class MassSum
    {
        private double _mass, _x, _y, _z;
        private int _count;

        internal bool IsIncomplete { get; private set; }

        internal RagdollCenterOfMass? CompleteCenter => IsIncomplete || _count == 0 ? null
            : new RagdollCenterOfMass(_mass, new Vector3((float)(_x / _mass), (float)(_y / _mass), (float)(_z / _mass)), _count);

        internal void Include(double mass, Vector3? position)
        {
            if (mass <= 0 || position is not { } center)
            {
                IsIncomplete = true;
                return;
            }

            _mass += mass;
            _x += mass * center.X;
            _y += mass * center.Y;
            _z += mass * center.Z;
            _count++;
        }
    }
}
