using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief Authored model-space targets to preserve when re-expressing an affected joint in its final body frames.
/// \details Each nullable body slot identifies a body with a planned frame edit. The instance's ordered endpoints remain unchanged.
internal readonly record struct RagdollNormalizationJoint(bool InCompanion, int Slot,
    int? PlannedBodySlotA, int? PlannedBodySlotB, RigidTransform ModelFrameA, RigidTransform ModelFrameB);

internal static partial class RagdollNormalization
{
    /// \brief Captures both endpoint frames for affected joints and rejects uses that would require a separate definition.
    private static void PlanJoints(PackFile pack, hkaRagdollInstance rig,
        IReadOnlyDictionary<hkpRigidBody, int> plannedBodySlots, List<RagdollNormalizationJoint> joints,
        List<RagdollConsistencyFinding> findings)
    {
        if (plannedBodySlots.Count == 0)
            return;

        hkpPhysicsSystem? companion = null;
        try
        {
            companion = PhysicsDataState.FindCompanion(pack, rig).System;
        }
        catch (InvalidDataException error)
        {
            findings.Add(new(RagdollConsistencyKind.Inconsistency, "normalization-companion", "ragdoll", error.Message));
        }

        var visited = new HashSet<hkpConstraintInstance>(ReferenceEqualityComparer.Instance);
        var plannedDefinitions = new Dictionary<hkpConstraintData, (hkpRigidBody A, hkpRigidBody B, string Subject)>(
            ReferenceEqualityComparer.Instance);
        ReadJoints(rig.m_constraints, false, null);
        if (companion is not null)
        {
            var members = new HashSet<hkpRigidBody>(companion.m_rigidBodies.OfType<hkpRigidBody>(),
                ReferenceEqualityComparer.Instance);
            ReadJoints(companion.m_constraints, true, members);
        }
        CheckSharedDefinitions();

        bool IsPlanned(hkpEntity? entity) => entity is hkpRigidBody body && plannedBodySlots.ContainsKey(body);

        void ReadJoints(IList<hkpConstraintInstance?> instances, bool inCompanion, HashSet<hkpRigidBody>? members)
        {
            for (int slot = 0; slot < instances.Count; slot++)
            {
                var joint = instances[slot];
                var chain = joint as hkpConstraintChainInstance;
                if (joint is null || (!IsPlanned(joint[0]) && !IsPlanned(joint[1])
                    && (chain is null || !chain.m_chainedEntities.Any(IsPlanned))))
                    continue;

                string role = inCompanion ? "companion" : "ragdoll";
                string subject = $"{role} joint {slot} '{joint.m_name}'";
                if (members is not null)
                {
                    try
                    {
                        PhysicsDataState.ValidateConstraintMembership(joint, members, subject, "its physics system");
                    }
                    catch (InvalidDataException error)
                    {
                        findings.Add(new(RagdollConsistencyKind.Inconsistency, "normalization-joint-link", subject,
                            error.Message));
                        continue;
                    }
                }
                if (!visited.Add(joint))
                    continue;
                if (chain is not null)
                {
                    findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "normalization-joint", subject,
                        "An affected constraint chain requires an ordered-link frame policy."));
                    continue;
                }

                // Ragdoll membership was validated when binding, and companion membership was validated above.
                var bodyA = (hkpRigidBody)joint[0]!;
                var bodyB = (hkpRigidBody)joint[1]!;
                var definition = joint.m_data!;
                try
                {
                    int previousFindings = findings.Count;
                    var local = RagdollConsistency.ReadClosureFrames(definition, subject, findings);
                    if (findings.Count != previousFindings)
                        continue;
                    var modelA = ReadModelFrame(bodyA, local.A, $"{subject} endpoint A");
                    var modelB = ReadModelFrame(bodyB, local.B, $"{subject} endpoint B");
                    float gap = Vector3.Distance(modelA.TranslationMetres, modelB.TranslationMetres);
                    if (gap > RagdollConsistency.PoseDistanceTolerance)
                    {
                        findings.Add(new(RagdollConsistencyKind.Inconsistency, "normalization-joint-pivot", subject,
                            FormattableString.Invariant($"Authored model-space pivots are {gap:G6} m apart. Expected closure within {RagdollConsistency.PoseDistanceTolerance:G6} m.")));
                        continue;
                    }
                    plannedDefinitions.TryAdd(definition, (bodyA, bodyB, subject));
                    joints.Add(new(inCompanion, slot, PlannedSlot(bodyA), PlannedSlot(bodyB), modelA, modelB));
                }
                catch (NotSupportedException error)
                {
                    findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "normalization-joint", subject,
                        error.Message));
                }
                catch (InvalidDataException error)
                {
                    findings.Add(new(RagdollConsistencyKind.Inconsistency, "normalization-joint-frame", subject,
                        error.Message));
                }
            }
        }

        int? PlannedSlot(hkpRigidBody body) => plannedBodySlots.TryGetValue(body, out int slot) ? slot : null;

        void CheckSharedDefinitions()
        {
            if (plannedDefinitions.Count == 0)
                return;
            var reported = new HashSet<hkpConstraintData>(ReferenceEqualityComparer.Instance);
            foreach (var instance in pack.SortedObjects.OfType<hkpConstraintInstance>())
            {
                // A wrapper's child definition is shared with its instance just like a direct definition.
                var definition = instance.m_data;
                HashSet<hkpConstraintData>? wrappers = null;
                while (definition is hkpBreakableConstraintData or hkpMalleableConstraintData)
                {
                    wrappers ??= new(ReferenceEqualityComparer.Instance);
                    if (!wrappers.Add(definition))
                        break;
                    definition = definition is hkpBreakableConstraintData breakable
                        ? breakable.m_constraintData : ((hkpMalleableConstraintData)definition).m_constraintData;
                }
                if (definition is null || !plannedDefinitions.TryGetValue(definition, out var use)
                    || (instance is not hkpConstraintChainInstance && ReferenceEquals(instance[0], use.A)
                        && ReferenceEquals(instance[1], use.B)) || !reported.Add(definition))
                    continue;
                findings.Add(new(RagdollConsistencyKind.UnsupportedComparison, "normalization-joint-sharing", use.Subject,
                    $"Its definition also serves joint '{instance.m_name}' with different ordered endpoints."));
            }
        }
    }

    private static RigidTransform ReadModelFrame(hkpRigidBody body, RigidTransform local, string subject)
    {
        var model = RagdollData.DecodeRigidTransform(body.m_motion.m_motionState.m_transform, $"{subject} body");
        var point = model.TranslationMetres + Vector3.Transform(local.TranslationMetres, model.Rotation);
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z))
            throw new InvalidDataException($"{subject} model-space pivot exceeds the representable range.");
        return new(point, Quaternion.Normalize(model.Rotation * local.Rotation));
    }
}
