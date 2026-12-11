using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

internal static partial class RagdollConsistency
{
    internal const float PoseDistanceTolerance = 0.0001f;
    private const float PoseAngleTolerance = 0.1f;
    private const float PoseScaleTolerance = 0.001f;

    private readonly record struct MapperEndpoint(int Animation, int Ragdoll, bool Simple, bool Forward,
        BoneTransform? Offset);

    /// \brief Compares reference frames, mapper target poses, and authored physics placements without changing the pack.
    private static void CheckPoseAndAssembly(PackFile pack, SkeletonAssetBinding binding,
        List<RagdollConsistencyFinding> findings)
    {
        var animation = binding.Animation;
        var ragdoll = binding.RagdollSkeleton!;
        var animationPose = ReadModelPose(animation, "animation", findings);
        var ragdollPose = ReadModelPose(ragdoll, "ragdoll", findings);
        var forward = ReadMapper(binding.ForwardMap, true);
        var reverse = ReadMapper(binding.ReverseMap, false);
        var correspondences = new Dictionary<int, int>();
        var rowsByRagdoll = forward.Concat(reverse).ToLookup(row => row.Ragdoll);
        CheckMapperReciprocity();

        foreach (var group in rowsByRagdoll.OrderBy(group => group.Key))
        {
            var rows = group.ToArray();
            var simple = rows.Where(row => row.Simple).ToArray();
            var reciprocal = simple.Where(row => row.Forward).Select(row => row.Animation)
                .Intersect(simple.Where(row => !row.Forward).Select(row => row.Animation)).ToArray();
            int[] candidates = rows.Select(row => row.Animation).Distinct().Order().ToArray();
            string subject = BoneSubject("ragdoll", ragdoll, group.Key);
            if (candidates.Length > 1)
            {
                string choices = string.Join(", ", candidates.Select(index => BoneSubject("animation", animation, index)));
                string decision = reciprocal.Length == 1
                    ? $" Using the unique reciprocal simple pair with {BoneSubject("animation", animation, reciprocal[0])}."
                    : " There is no unique reciprocal simple pair.";
                findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "mapper-correspondence", subject,
                    $"Competing animation correspondences are {choices}.{decision}"));
            }
            if (reciprocal.Length == 1)
                correspondences.Add(group.Key, reciprocal[0]);
            else if (candidates.Length == 1)
                correspondences.Add(group.Key, candidates[0]);
        }

        foreach (var (ragdollIndex, animationIndex) in correspondences)
        {
            if (animationPose[animationIndex] is not { } expected || ragdollPose[ragdollIndex] is not { } actual)
                continue;
            string subject = BoneSubject("ragdoll", ragdoll, ragdollIndex);
            string counterpart = BoneSubject("animation", animation, animationIndex);
            string positionCode = ragdoll.m_parentIndices[ragdollIndex] < 0 ? "root-offset" : "bone-position";
            var delta = actual.TranslationMetres - expected.TranslationMetres;
            if (delta.Length() > PoseDistanceTolerance)
                findings.Add(new(RagdollConsistencyKind.AlignmentDifference, positionCode, subject,
                    FormattableString.Invariant($"Model position {PoseVector(actual.TranslationMetres)} m vs {counterpart} at {PoseVector(expected.TranslationMetres)} m, delta {PoseVector(delta)} m ({delta.Length():G6} m), tolerance {PoseDistanceTolerance:G6} m.")));
            float angle = PoseAngleDegrees(expected.Rotation, actual.Rotation);
            if (angle > PoseAngleTolerance)
                findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "bone-rotation", subject,
                    FormattableString.Invariant($"Model orientation differs from {counterpart} by {angle:G6} deg, expected difference 0 deg, tolerance {PoseAngleTolerance:G6} deg.")));
            float scale = PoseScaleDifference(expected.Scale, actual.Scale);
            if (scale > PoseScaleTolerance)
                findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "bone-scale", subject,
                    FormattableString.Invariant($"Model scale {PoseVector(actual.Scale)} vs {counterpart} at {PoseVector(expected.Scale)}, maximum component difference {scale:G6}, tolerance {PoseScaleTolerance:G6}.")));

            // An intermediate bone without a correspondence does not remove the next measurable span.
            for (int parent = ragdoll.m_parentIndices[ragdollIndex]; parent >= 0; parent = ragdoll.m_parentIndices[parent])
            {
                if (!correspondences.TryGetValue(parent, out int animationParent))
                    continue;
                if (ragdollPose[parent] is { } actualParent && animationPose[animationParent] is { } expectedParent)
                {
                    float measured = Vector3.Distance(actual.TranslationMetres, actualParent.TranslationMetres);
                    float target = Vector3.Distance(expected.TranslationMetres, expectedParent.TranslationMetres);
                    if (MathF.Abs(measured - target) > PoseDistanceTolerance)
                        findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "link-length", subject,
                            FormattableString.Invariant($"Model span to {BoneSubject("ragdoll", ragdoll, parent)} is {measured:G6} m vs {target:G6} m between {counterpart} and {BoneSubject("animation", animation, animationParent)}, tolerance {PoseDistanceTolerance:G6} m.")));
                }
                break;
            }
        }

        CheckPhysicalAssembly(pack, binding.Ragdoll!, ragdoll, ragdollPose, animation, animationPose, correspondences, findings);

        void CheckMapperReciprocity()
        {
            foreach (var group in forward.Concat(reverse).Where(row => row.Simple)
                .GroupBy(row => (row.Animation, row.Ragdoll)))
            {
                var toRagdoll = group.Where(row => row.Forward).ToArray();
                var toAnimation = group.Where(row => !row.Forward).ToArray();
                if (toRagdoll.Length == 0 || toAnimation.Length == 0)
                    continue;
                var (animationIndex, ragdollIndex) = group.Key;
                string subject = $"{BoneSubject("animation", animation, animationIndex)} and {BoneSubject("ragdoll", ragdoll, ragdollIndex)}";
                if (toRagdoll.Length != 1 || toAnimation.Length != 1)
                {
                    findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "mapper-reciprocity", subject,
                        $"A round trip needs one simple row in each direction. Found {toRagdoll.Length} forward and {toAnimation.Length} reverse rows."));
                    continue;
                }
                if (toRagdoll[0].Offset is not { } forwardOffset || toAnimation[0].Offset is not { } reverseOffset)
                    continue;
                try
                {
                    var identity = new BoneTransform(Vector3.Zero, Quaternion.Identity, Vector3.One);
                    var roundTrip = SkeletonReferencePose.Compose(forwardOffset, reverseOffset);
                    AddPoseResidual(RagdollConsistencyKind.Inconsistency, "mapper-reciprocity", subject,
                        "Forward then reverse simple transforms", roundTrip, identity);
                }
                catch (InvalidDataException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "mapper-reciprocity", subject, exception.Message));
                }
            }
        }

        List<MapperEndpoint> ReadMapper(hkaSkeletonMapper? mapper, bool isForward)
        {
            List<MapperEndpoint> rows = [];
            string direction = isForward ? "animation-to-ragdoll" : "ragdoll-to-animation";
            if (mapper is null)
            {
                findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "mapper-missing", direction,
                    "There is no authored mapper in this direction."));
                return rows;
            }

            var map = mapper.m_mapping;
            for (int index = 0; index < map.m_simpleMappings.Count; index++)
            {
                var row = map.m_simpleMappings[index];
                CheckRow(row.m_boneA, row.m_boneB, row.m_aFromBTransform, $"simple row {index}", true);
            }
            for (int index = 0; index < map.m_chainMappings.Count; index++)
            {
                var row = map.m_chainMappings[index];
                CheckRow(row.m_startBoneA, row.m_startBoneB, row.m_startAFromBTransform, $"chain row {index} start", false);
                CheckRow(row.m_endBoneA, row.m_endBoneB, row.m_endAFromBTransform, $"chain row {index} end", false);
            }
            return rows;

            void CheckRow(int source, int destination, Matrix4x4 nativeOffset, string row, bool simple)
            {
                var (sourcePose, destinationPose) = isForward ? (animationPose, ragdollPose) : (ragdollPose, animationPose);
                var (sourceSkeleton, destinationSkeleton) = isForward ? (animation, ragdoll) : (ragdoll, animation);
                string subject = $"{direction} {row}, '{sourceSkeleton.m_bones[source].m_name}' to '{destinationSkeleton.m_bones[destination].m_name}'";
                BoneTransform? offset = null;
                try
                {
                    offset = ArmaturePackFile.DecodePose(nativeOffset);
                    if (sourcePose[source] is { } sourceFrame && destinationPose[destination] is { } target)
                        AddPoseResidual(RagdollConsistencyKind.AlignmentDifference, "mapper-residual", subject,
                            "Mapper-predicted model pose", SkeletonReferencePose.Compose(sourceFrame, offset.Value), target);
                }
                catch (InvalidDataException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "mapper-transform", subject, exception.Message));
                }
                rows.Add(new(isForward ? source : destination, isForward ? destination : source, simple, isForward, offset));
            }
        }

        void AddPoseResidual(RagdollConsistencyKind kind, string code, string subject, string measurement,
            BoneTransform measured, BoneTransform expected)
        {
            float distance = Vector3.Distance(expected.TranslationMetres, measured.TranslationMetres);
            float angle = PoseAngleDegrees(expected.Rotation, measured.Rotation);
            float scale = PoseScaleDifference(expected.Scale, measured.Scale);
            if (distance > PoseDistanceTolerance || angle > PoseAngleTolerance || scale > PoseScaleTolerance)
                findings.Add(new(kind, code, subject,
                    FormattableString.Invariant($"{measurement} puts the origin at {PoseVector(measured.TranslationMetres)} m vs {PoseVector(expected.TranslationMetres)} m. Position, orientation, and scale differences are {distance:G6} m, {angle:G6} deg, and {scale:G6}. Comparison tolerances are {PoseDistanceTolerance:G6} m, {PoseAngleTolerance:G6} deg, and {PoseScaleTolerance:G6}.")));
        }
    }

    /// \brief Reads composed reference frames and reports malformed poses using the skeleton's role.
    private static BoneTransform?[] ReadModelPose(hkaSkeleton skeleton, string role, List<RagdollConsistencyFinding> findings) =>
        SkeletonReferencePose.ReadModelPose(skeleton, (index, exception) =>
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "reference-transform",
                BoneSubject(role, skeleton, index), exception.Message)));

    private static string BoneSubject(string role, hkaSkeleton skeleton, int index) =>
        $"{role} bone {index} '{skeleton.m_bones[index].m_name}'";

    private static string PoseVector(Vector3 vector) =>
        FormattableString.Invariant($"({vector.X:G6}, {vector.Y:G6}, {vector.Z:G6})");

    private static bool PoseFinite(Vector3 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);

    private static float PoseAngleDegrees(Quaternion expected, Quaternion actual)
    {
        var rotation = Quaternion.Conjugate(expected) * actual;
        return 2f * MathF.Atan2(new Vector3(rotation.X, rotation.Y, rotation.Z).Length(), MathF.Abs(rotation.W)) * 180f / MathF.PI;
    }

    /// \brief Describes a saved body frame outside the tolerances of its model-space reference bone.
    internal static string? BodyPlacementMismatch(BoneTransform bone, RigidTransform frame, string bodySubject)
    {
        float distance = Vector3.Distance(bone.TranslationMetres, frame.TranslationMetres);
        float angle = PoseAngleDegrees(bone.Rotation, frame.Rotation);
        if (distance > PoseDistanceTolerance || angle > PoseAngleTolerance)
            return FormattableString.Invariant($"{bodySubject} is at {PoseVector(frame.TranslationMetres)} m vs bone at {PoseVector(bone.TranslationMetres)} m in model space. Differences are {distance:G6} m and {angle:G6} deg, expected zero within {PoseDistanceTolerance:G6} m and {PoseAngleTolerance:G6} deg.");
        return null;
    }

    private static float PoseScaleDifference(Vector3 expected, Vector3 actual)
    {
        var difference = Vector3.Abs(actual - expected);
        return MathF.Max(difference.X, MathF.Max(difference.Y, difference.Z));
    }

    private static Vector3 PhysicalPoint(RigidTransform frame, Vector3 point) =>
        frame.TranslationMetres + Vector3.Transform(point, frame.Rotation);

    private static Vector3 PoseMetres(Vector4 nativePoint) =>
        SkyrimActorUnits.ToMetres(new Vector3(nativePoint.X, nativePoint.Y, nativePoint.Z));

    /// \brief Checks native body links and compares every distinct rig and companion constraint in its saved model frame.
    private static void CheckPhysicalAssembly(PackFile pack, hkaRagdollInstance rig, hkaSkeleton ragdoll,
        BoneTransform?[] ragdollPose, hkaSkeleton animation, BoneTransform?[] animationPose,
        Dictionary<int, int> correspondences, List<RagdollConsistencyFinding> findings)
    {
        var bodyFrames = new Dictionary<hkpRigidBody, RigidTransform?>(ReferenceEqualityComparer.Instance);
        var coverage = new Dictionary<hkpRigidBody, (ShapeGeometry Geometry, RigidTransform Frame)>(ReferenceEqualityComparer.Instance);
        var checkedJoints = new HashSet<hkpConstraintInstance>(ReferenceEqualityComparer.Instance);
        var jointPivots = new Dictionary<hkpRigidBody, List<(string Joint, Vector3 Pivot)>>(ReferenceEqualityComparer.Instance);
        ReadBodies(rig.m_rigidBodies, "ragdoll");
        CheckJoints(rig.m_constraints, "ragdoll", null);

        hkpPhysicsSystem? companion = null;
        try
        {
            companion = PhysicsDataState.FindCompanion(pack, rig).System;
        }
        catch (InvalidDataException exception)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "companion-system", "ragdoll", exception.Message));
        }
        if (companion is not null)
        {
            ReadBodies(companion.m_rigidBodies, "companion");
            var members = new HashSet<hkpRigidBody>(companion.m_rigidBodies.OfType<hkpRigidBody>(), ReferenceEqualityComparer.Instance);
            CheckJoints(companion.m_constraints, "companion", members);
        }

        for (int index = 0; index < ragdollPose.Length; index++)
        {
            int bodyIndex = rig.m_boneToRigidBodyMap[index];
            if (bodyIndex < 0 || bodyFrames[rig.m_rigidBodies[bodyIndex]!] is not { } frame || ragdollPose[index] is not { } bone)
                continue;
            var body = rig.m_rigidBodies[bodyIndex]!;
            string subject = BoneSubject("ragdoll", ragdoll, index);
            if (BodyPlacementMismatch(bone, frame, $"Body {bodyIndex} '{body.m_name}'") is { } mismatch)
                findings.Add(new(RagdollConsistencyKind.Inconsistency, "body-placement", subject, mismatch));
            if (!correspondences.TryGetValue(index, out int mapped) || animationPose[mapped] is not { } anchor
                || !IsHumanFoot(animation.m_bones[mapped].m_name))
                continue;
            CheckFootSupport(body, subject, anchor, bone);
        }

        void ReadBodies(IList<hkpRigidBody?> bodies, string role)
        {
            for (int index = 0; index < bodies.Count; index++)
            {
                var body = bodies[index];
                string subject = $"{role} body {index} '{body?.m_name}'";
                if (body is null)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "body-link", subject, "The body reference is empty."));
                    continue;
                }
                if (!bodyFrames.TryAdd(body, null))
                    continue;
                try
                {
                    var frame = RagdollData.DecodeRigidTransform(body.m_motion.m_motionState.m_transform, subject);
                    bodyFrames[body] = frame;
                    if (body.m_collidable.m_shape is { } shape)
                        coverage.Add(body, ReadCoverageShape(shape, frame));
                    else
                        findings.Add(new(RagdollConsistencyKind.Inconsistency, "body-shape", subject, "The body has no collider shape."));
                }
                catch (NotSupportedException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "collider-coverage", subject, exception.Message));
                }
                catch (InvalidDataException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency,
                        bodyFrames[body] is null ? "body-transform" : "collider-bounds", subject, exception.Message));
                }
            }
        }

        void CheckJoints(IList<hkpConstraintInstance?> joints, string role, HashSet<hkpRigidBody>? members)
        {
            for (int index = 0; index < joints.Count; index++)
            {
                var joint = joints[index];
                string subject = $"{role} joint {index} '{joint?.m_name}'";
                if (joint is null)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "joint-link", subject, "The constraint reference is empty."));
                    continue;
                }
                if (members is not null)
                {
                    try
                    {
                        PhysicsDataState.ValidateConstraintMembership(joint, members, subject, "its physics system");
                    }
                    catch (InvalidDataException exception)
                    {
                        findings.Add(new(RagdollConsistencyKind.Inconsistency, "joint-link", subject, exception.Message));
                        continue;
                    }
                }
                if (!checkedJoints.Add(joint))
                    continue;

                try
                {
                    var frame = ReadClosureFrames(joint.m_data!, subject, findings);
                    if (joint[0] is not hkpRigidBody bodyA || joint[1] is not hkpRigidBody bodyB
                        || bodyFrames[bodyA] is not { } restA || bodyFrames[bodyB] is not { } restB)
                        continue;
                    var pivotA = PhysicalPoint(restA, frame.A.TranslationMetres);
                    var pivotB = PhysicalPoint(restB, frame.B.TranslationMetres);
                    if (!PoseFinite(pivotA) || !PoseFinite(pivotB))
                        throw new InvalidDataException("Model-space joint pivots exceed the representable range.");
                    float separation = Vector3.Distance(pivotA, pivotB);
                    if (separation > PoseDistanceTolerance)
                        findings.Add(new(RagdollConsistencyKind.Inconsistency, "joint-pivot", subject,
                            FormattableString.Invariant($"Model pivots A {PoseVector(pivotA)} m and B {PoseVector(pivotB)} m are {separation:G6} m apart, expected zero within {PoseDistanceTolerance:G6} m.")));
                    if (frame.Axes is { } axes)
                    {
                        var directionA = Vector3.Transform(axes.A, restA.Rotation * frame.A.Rotation);
                        var directionB = Vector3.Transform(axes.B, restB.Rotation * frame.B.Rotation);
                        float angle = MathF.Atan2(Vector3.Cross(directionA, directionB).Length(),
                            MathF.Abs(Vector3.Dot(directionA, directionB))) * 180f / MathF.PI;
                        if (angle > PoseAngleTolerance)
                            findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "joint-axis", subject,
                                FormattableString.Invariant($"The saved model-space hinge axes differ by {angle:G6} deg from coincident lines, tolerance {PoseAngleTolerance:G6} deg.")));
                    }
                    CheckCoverage(bodyA, "A", pivotA, subject);
                    CheckCoverage(bodyB, "B", pivotB, subject);
                }
                catch (NotSupportedException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "joint-comparison", subject, exception.Message));
                }
                catch (InvalidDataException exception)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "joint-frame", subject, exception.Message));
                }
            }
        }

        void CheckCoverage(hkpRigidBody body, string endpoint, Vector3 pivot, string joint)
        {
            if (!jointPivots.TryGetValue(body, out var pivots))
                jointPivots.Add(body, pivots = []);
            pivots.Add(($"{joint} endpoint {endpoint}", pivot));
            if (!coverage.TryGetValue(body, out var shape))
                return;
            var local = Vector3.Transform(pivot - shape.Frame.TranslationMetres, Quaternion.Conjugate(shape.Frame.Rotation));
            float gap = OutsideDistance(shape.Geometry, local);
            if (gap > PoseDistanceTolerance)
                findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "joint-coverage", $"{joint} endpoint {endpoint}",
                    FormattableString.Invariant($"The pivot is {gap:G6} m outside the '{body.m_name}' collider, compared with zero surface clearance within {PoseDistanceTolerance:G6} m. The model pivot is at {PoseVector(pivot)} m.")));
        }

        void CheckFootSupport(hkpRigidBody body, string subject, BoneTransform anchor, BoneTransform bone)
        {
            if (!coverage.TryGetValue(body, out var shape))
            {
                findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "foot-support", subject,
                    "Foot support cannot be measured without valid primitive collider geometry and a rigid placement."));
                return;
            }
            var (height, center) = FootPlacement(shape.Geometry, shape.Frame);
            var origin = bone.TranslationMetres;
            var target = anchor.TranslationMetres;
            var displacement = origin - target;
            float angle = PoseAngleDegrees(anchor.Rotation, shape.Frame.Rotation);
            string pivots = jointPivots.TryGetValue(body, out var points)
                ? string.Join("; ", points.Select(point => $"{point.Joint} at {PoseVector(point.Pivot)} m"))
                : "No supported model-space joint pivot";
            if (displacement.Length() > PoseDistanceTolerance || angle > PoseAngleTolerance)
                findings.Add(new(RagdollConsistencyKind.AlignmentDifference, "foot-support", subject,
                    FormattableString.Invariant($"Model support height is {height:G6} m and collider center is {PoseVector(center)} m (X lateral). Collider frame differs from the animation foot by {angle:G6} deg. Ragdoll and animation ankle origins are {PoseVector(origin)} m and {PoseVector(target)} m. {pivots}. Ankle origin and orientation comparison tolerances are {PoseDistanceTolerance:G6} m and {PoseAngleTolerance:G6} deg.")));
        }
    }

    /// \brief Identifies the explicit left and right ankle landmarks in the human animation skeleton.
    private static bool IsHumanFoot(string? name) => name is "NPC L Foot" or "NPC R Foot"
        || name?.StartsWith("NPC L Foot [", StringComparison.Ordinal) == true
        || name?.StartsWith("NPC R Foot [", StringComparison.Ordinal) == true;

    /// \brief Reads a joint's rigid endpoint frames only for families that constrain their pivots to coincide.
    internal static (RigidTransform A, RigidTransform B, (Vector3 A, Vector3 B)? Axes) ReadClosureFrames(hkpConstraintData data,
        string subject, List<RagdollConsistencyFinding> findings)
    {
        hkpSetLocalTransformsConstraintAtom transforms;
        (Vector3 A, Vector3 B)? axes = null;
        switch (data)
        {
            case hkpBallAndSocketConstraintData ball:
                var translations = ball.m_atoms.m_pivots;
                var a = PoseMetres(translations.m_translationA);
                var b = PoseMetres(translations.m_translationB);
                if (!PoseFinite(a) || !PoseFinite(b))
                    throw new InvalidDataException("A joint pivot has a non-finite translation.");
                return (new(a, Quaternion.Identity), new(b, Quaternion.Identity), null);
            case hkpHingeConstraintData hinge:
                transforms = hinge.m_atoms.m_transforms;
                var freeAxis = HingeAxis(hinge.m_atoms.m_2dAng.m_freeRotationAxis);
                axes = (freeAxis, freeAxis);
                break;
            case hkpLimitedHingeConstraintData hinge:
                transforms = hinge.m_atoms.m_transforms;
                var angle = hinge.m_atoms.m_angLimit;
                var axisB = HingeAxis(hinge.m_atoms.m_2dAng.m_freeRotationAxis);
                CheckLimits("hinge", angle.m_isEnabled, angle.m_minAngle, angle.m_maxAngle, angle.m_limitAxis < 3);
                if (angle.m_isEnabled == 0)
                    axes = (axisB, axisB);
                else if (angle.m_limitAxis < 3)
                    axes = (HingeAxis(angle.m_limitAxis), axisB);
                break;
            case hkpRagdollConstraintData ragdoll:
                transforms = ragdoll.m_atoms.m_transforms;
                var twist = ragdoll.m_atoms.m_twistLimit;
                CheckLimits("twist", twist.m_isEnabled, twist.m_minAngle, twist.m_maxAngle,
                    twist.m_twistAxis < 3 && twist.m_refAxis < 3 && twist.m_twistAxis != twist.m_refAxis);
                CheckCone("cone", ragdoll.m_atoms.m_coneLimit);
                CheckCone("plane", ragdoll.m_atoms.m_planesLimit);
                break;
            default:
                throw new NotSupportedException($"Saved pivot closure and angular comparisons are unsupported for {data.GetType().Name}.");
        }

        return (RagdollData.DecodeRigidTransform(transforms.m_transformA, $"{subject} endpoint A"),
            RagdollData.DecodeRigidTransform(transforms.m_transformB, $"{subject} endpoint B"), axes);

        void CheckCone(string label, hkpConeLimitConstraintAtom atom) => CheckLimits(label, atom.m_isEnabled,
            atom.m_minAngle, atom.m_maxAngle, atom.m_twistAxisInA < 3 && atom.m_refAxisInB < 3);

        void CheckLimits(string label, byte enabled, float minimum, float maximum, bool validAxes)
        {
            if (enabled != 0 && (!validAxes || !float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum > maximum))
                findings.Add(new(RagdollConsistencyKind.Inconsistency, "joint-limit", subject,
                    FormattableString.Invariant($"Enabled {label} limit runs from {minimum * (180d / Math.PI):G6} to {maximum * (180d / Math.PI):G6} deg. Expected finite, ordered limits and valid reference axes, with axes {(validAxes ? "valid" : "invalid")}.")));
        }

        static Vector3 HingeAxis(byte index) => index switch
        {
            0 => Vector3.UnitX,
            1 => Vector3.UnitY,
            2 => Vector3.UnitZ,
            _ => throw new InvalidDataException($"The joint's free hinge axis {index} is outside the valid range 0 through 2.")
        };
    }

    /// \brief Reads exact primitive coverage through supported rigid single-child wrappers.
    private static (ShapeGeometry Geometry, RigidTransform Frame) ReadCoverageShape(hkpShape shape, RigidTransform frame)
    {
        var (primitive, local) = SkeletonMassProperties.ReadRigidPrimitive(shape);
        frame = new(PhysicalPoint(frame, local.TranslationMetres), Quaternion.Normalize(frame.Rotation * local.Rotation));
        if (!PoseFinite(frame.TranslationMetres))
            throw new InvalidDataException("The collider has invalid model-space placement.");
        bool valid = primitive switch
        {
            CapsuleGeometry capsule => PoseFinite(capsule.EndpointAMetres) && PoseFinite(capsule.EndpointBMetres)
                && float.IsFinite(capsule.RadiusMetres) && capsule.RadiusMetres > 0f,
            SphereGeometry sphere => float.IsFinite(sphere.RadiusMetres) && sphere.RadiusMetres > 0f,
            BoxGeometry box => PoseFinite(box.HalfExtentsMetres) && box.HalfExtentsMetres.X > 0f
                && box.HalfExtentsMetres.Y > 0f && box.HalfExtentsMetres.Z > 0f
                && float.IsFinite(box.ConvexRadiusMetres) && box.ConvexRadiusMetres >= 0f,
            _ => false
        };
        if (!valid)
            throw new InvalidDataException($"The {shape.GetType().Name} collider has non-finite or invalid dimensions.");
        return (primitive, frame);
    }

    /// \brief Computes distance beyond an unscaled primitive's exterior, including the rounded margin of a box.
    private static float OutsideDistance(ShapeGeometry shape, Vector3 point) => shape switch
    {
        CapsuleGeometry capsule => CapsuleDistance(capsule, point),
        SphereGeometry sphere => point.Length() - sphere.RadiusMetres,
        BoxGeometry box => Vector3.Max(Vector3.Zero, Vector3.Abs(point) - box.HalfExtentsMetres).Length() - box.ConvexRadiusMetres,
        _ => throw new InvalidOperationException("An unexpected primitive was encountered.")
    };

    private static float CapsuleDistance(CapsuleGeometry capsule, Vector3 point)
    {
        var segment = capsule.EndpointBMetres - capsule.EndpointAMetres;
        var offset = point - capsule.EndpointAMetres;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared == 0f)
            return offset.Length() - capsule.RadiusMetres;
        float projection = Math.Clamp(Vector3.Dot(offset, segment) / lengthSquared, 0f, 1f);
        return (offset - projection * segment).Length() - capsule.RadiusMetres;
    }

    /// \brief Returns the primitive's lowest Z support and geometric center in the saved model frame.
    private static (float Height, Vector3 Center) FootPlacement(ShapeGeometry shape, RigidTransform frame)
    {
        switch (shape)
        {
            case CapsuleGeometry capsule:
                var a = PhysicalPoint(frame, capsule.EndpointAMetres);
                var b = PhysicalPoint(frame, capsule.EndpointBMetres);
                return (MathF.Min(a.Z, b.Z) - capsule.RadiusMetres, (a + b) * 0.5f);
            case SphereGeometry sphere:
                return (frame.TranslationMetres.Z - sphere.RadiusMetres, frame.TranslationMetres);
            case BoxGeometry box:
                var upInShape = Vector3.Abs(Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(frame.Rotation)));
                float extent = Vector3.Dot(upInShape, box.HalfExtentsMetres) + box.ConvexRadiusMetres;
                return (frame.TranslationMetres.Z - extent, frame.TranslationMetres);
            default:
                throw new InvalidOperationException("An unexpected primitive was encountered.");
        }
    }
}
