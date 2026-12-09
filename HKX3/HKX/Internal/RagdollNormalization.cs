using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief A mapped ragdoll bone and its proposed animation-aligned model pose before the inertia rebase.
internal readonly record struct RagdollNormalizationBone(int RagdollBoneIndex, int AnimationBoneIndex,
    BoneTransform OriginalModelPose, BoneTransform AlignedModelPose);

/// \brief An authored body placement and the corresponding ordered old and target spans in model-space metres.
internal readonly record struct RagdollNormalizationBody(int BodySlot, RagdollNormalizationBone StartBone,
    int EndBoneIndex, RigidTransform OriginalBodyFrame, Vector3 OriginalEnd, Vector3 TargetEnd, float Scale)
{
    internal int StartBoneIndex => StartBone.RagdollBoneIndex;
    internal Vector3 OriginalStart => StartBone.OriginalModelPose.TranslationMetres;
    internal Vector3 TargetStart => StartBone.AlignedModelPose.TranslationMetres;

    /// \brief The shared rigid frame for the body and its owning bone before applying the principal-axis rotation.
    internal RigidTransform AlignedModelFrame => new(TargetStart, StartBone.AlignedModelPose.Rotation);
}

/// \brief Geometry and joint inputs for normalization, scoped to the source revision.
internal sealed record RagdollNormalizationPlan(IReadOnlyList<RagdollNormalizationBone> Bones,
    IReadOnlyList<RagdollNormalizationBody> Bodies, IReadOnlyList<RagdollNormalizationJoint> Joints,
    IReadOnlyList<RagdollConsistencyFinding> Findings)
{
    /// \brief A blocked plan may contain usable observations but must never be applied in part.
    internal bool CanApply => Findings.Count == 0;
}

/// \brief Resolves the HKX graph and computes target geometry before staging any mutation.
internal static partial class RagdollNormalization
{
    internal static RagdollNormalizationPlan Plan(PackFile pack)
    {
        var bones = new List<RagdollNormalizationBone>();
        var bodies = new List<RagdollNormalizationBody>();
        var joints = new List<RagdollNormalizationJoint>();
        var findings = new List<RagdollConsistencyFinding>();
        RagdollNormalizationPlan Snapshot() => new(bones.AsReadOnly(), bodies.AsReadOnly(), joints.AsReadOnly(), findings.AsReadOnly());

        SkeletonAssetBinding binding;
        try
        {
            SkeletonAssetProfile.Validate(pack, out binding);
        }
        catch (InvalidDataException error)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "skeleton-profile", "Skeleton asset", error.Message));
            return Snapshot();
        }

        if (binding.Ragdoll is not { } rig)
        {
            Unsupported(findings, "missing-ragdoll", "Skeleton asset", "Normalization requires a paired ragdoll.");
            return Snapshot();
        }
        if (binding.ForwardMap is not { } forward || binding.ReverseMap is not { } reverse)
        {
            Unsupported(findings, "mapper-missing", "Skeleton asset", "Normalization requires both directional ragdoll mappers.");
            return Snapshot();
        }

        var animation = binding.Animation;
        var ragdoll = binding.RagdollSkeleton!;
        var animationPose = ReadPose(animation, "animation");
        var ragdollPose = ReadPose(ragdoll, "ragdoll");
        var alignment = ResolveAlignments(ragdoll, animationPose, ragdollPose, forward.m_mapping, reverse.m_mapping, findings);
        foreach (var pose in alignment)
            if (pose is { } bone)
                bones.Add(bone);

        var bodySlots = PlanBodies(rig, animation, ragdoll, alignment, bodies, findings);
        PlanJoints(pack, rig, bodySlots, joints, findings);
        return Snapshot();

        BoneTransform?[] ReadPose(hkaSkeleton skeleton, string role) =>
            SkeletonReferencePose.ReadModelPose(skeleton, (index, error) =>
                findings.Add(new(RagdollConsistencyKind.Inconsistency, "reference-transform",
                    BoneSubject(skeleton, index, role), error.Message)));
    }

    /// \brief A simple pair is authoritative only when there is exactly one matching row in each direction.
    private static RagdollNormalizationBone?[] ResolveAlignments(hkaSkeleton ragdoll,
        BoneTransform?[] animationPose, BoneTransform?[] ragdollPose, hkaSkeletonMapperData forward,
        hkaSkeletonMapperData reverse, List<RagdollConsistencyFinding> findings)
    {
        var toRagdoll = forward.m_simpleMappings.ToLookup(row => (Ragdoll: (int)row.m_boneB, Animation: (int)row.m_boneA));
        var toAnimation = reverse.m_simpleMappings.ToLookup(row => (Ragdoll: (int)row.m_boneA, Animation: (int)row.m_boneB));
        var simplePairs = toRagdoll.Select(rows => rows.Key).Union(toAnimation.Select(rows => rows.Key))
            .ToLookup(pair => pair.Ragdoll);
        var chainEndpoints = forward.m_chainMappings.SelectMany(row => new[] { (int)row.m_startBoneB, row.m_endBoneB })
            .Concat(reverse.m_chainMappings.SelectMany(row => new[] { (int)row.m_startBoneA, row.m_endBoneA })).ToHashSet();

        var resolved = new RagdollNormalizationBone?[ragdollPose.Length];
        for (int index = 0; index < resolved.Length; index++)
        {
            var candidates = simplePairs[index];
            var reciprocal = candidates.Where(pair => toRagdoll.Contains(pair) && toAnimation.Contains(pair)).ToArray();
            if (reciprocal.Length == 0 && !candidates.Any() && !chainEndpoints.Contains(index))
                continue;
            if (reciprocal.Length != 1 || toRagdoll[reciprocal[0]].Count() != 1 || toAnimation[reciprocal[0]].Count() != 1)
            {
                Unsupported(findings, "mapper-correspondence", BoneSubject(ragdoll, index),
                    "Normalization requires a unique reciprocal simple pair with one row in each direction.");
                continue;
            }

            int animationIndex = reciprocal[0].Animation;
            if (ragdollPose[index] is { } original && animationPose[animationIndex] is { } target)
                resolved[index] = new(index, animationIndex, original, target with { Scale = original.Scale });
        }
        return resolved;
    }

    private static Dictionary<hkpRigidBody, int> PlanBodies(hkaRagdollInstance rig, hkaSkeleton animation,
        hkaSkeleton ragdoll, RagdollNormalizationBone?[] alignment, List<RagdollNormalizationBody> bodies,
        List<RagdollConsistencyFinding> findings)
    {
        var owners = new Dictionary<hkpRigidBody, List<int>>(ReferenceEqualityComparer.Instance);
        for (int index = 0; index < rig.m_boneToRigidBodyMap.Count; index++)
        {
            int slot = rig.m_boneToRigidBodyMap[index];
            if (slot < 0)
                continue;
            var body = rig.m_rigidBodies[slot]!;
            if (!owners.TryGetValue(body, out var bones))
                owners.Add(body, bones = []);
            bones.Add(index);
        }

        var children = Enumerable.Range(0, ragdoll.m_parentIndices.Count).ToLookup(index => (int)ragdoll.m_parentIndices[index]);
        var seen = new HashSet<hkpRigidBody>(ReferenceEqualityComparer.Instance);
        var slots = new Dictionary<hkpRigidBody, int>(ReferenceEqualityComparer.Instance);
        for (int slot = 0; slot < rig.m_rigidBodies.Count; slot++)
        {
            var body = rig.m_rigidBodies[slot]!;
            if (!seen.Add(body))
                continue;
            string subject = $"Ragdoll body {slot} '{body.m_name}'";
            if (!owners.TryGetValue(body, out var bones) || bones.Count != 1)
            {
                string ownerList = bones is null ? "none" : string.Join(", ", bones.Select(index => BoneSubject(ragdoll, index)));
                Unsupported(findings, "body-ownership", subject, $"Expected one owning ragdoll bone. Found {ownerList}.");
                continue;
            }

            int startIndex = bones[0];
            int[] outgoing = children[startIndex].ToArray();
            if (outgoing.Length != 1)
            {
                Unsupported(findings, "body-span", subject,
                    $"{BoneSubject(ragdoll, startIndex)} has {outgoing.Length} outgoing segments. Normalization requires one direct child.");
                continue;
            }
            int endIndex = outgoing[0];
            if (alignment[startIndex] is not { } start || alignment[endIndex] is not { } end
                || !IsDescendant(animation, end.AnimationBoneIndex, start.AnimationBoneIndex))
            {
                Unsupported(findings, "body-span", subject,
                    $"{BoneSubject(ragdoll, startIndex)} to {BoneSubject(ragdoll, endIndex)} needs mapped endpoints "
                    + "in the same ancestor-to-descendant order in animation.");
                continue;
            }

            var originalStart = start.OriginalModelPose.TranslationMetres;
            var originalEnd = end.OriginalModelPose.TranslationMetres;
            var targetStart = start.AlignedModelPose.TranslationMetres;
            var targetEnd = end.AlignedModelPose.TranslationMetres;
            float originalLength = Vector3.Distance(originalStart, originalEnd);
            float targetLength = Vector3.Distance(targetStart, targetEnd);
            float scale = targetLength / originalLength;
            if (!float.IsFinite(originalLength) || !float.IsFinite(targetLength) || !float.IsFinite(scale) || scale <= 0)
            {
                Unsupported(findings, "body-span", subject, FormattableString.Invariant(
                    $"Expected finite positive old and revised lengths and scale. Found {originalLength:G9} m, {targetLength:G9} m, and scale {scale:G9}."));
                continue;
            }

            try
            {
                var originalBody = RagdollData.DecodeRigidTransform(body.m_motion.m_motionState.m_transform, subject);
                bodies.Add(new(slot, start, endIndex, originalBody, originalEnd, targetEnd, scale));
                slots.Add(body, slot);
            }
            catch (InvalidDataException error)
            {
                findings.Add(new(RagdollConsistencyKind.Inconsistency, "body-transform", subject, error.Message));
            }
        }
        return slots;
    }

    private static bool IsDescendant(hkaSkeleton skeleton, int bone, int ancestor)
    {
        for (int parent = skeleton.m_parentIndices[bone]; parent >= 0; parent = skeleton.m_parentIndices[parent])
            if (parent == ancestor)
                return true;
        return false;
    }

    private static string BoneSubject(hkaSkeleton skeleton, int index, string role = "ragdoll") =>
        $"{role} bone {index} '{skeleton.m_bones[index].m_name}'";

    private static void Unsupported(List<RagdollConsistencyFinding> findings, string code, string subject, string detail) =>
        findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, code, subject, detail));
}
