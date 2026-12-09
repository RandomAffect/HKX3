using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief Distinguishes comparison results from invalid or unavailable physics data.
public enum RagdollConsistencyKind
{
    /// \brief A reference-pose difference or a discrepancy under the collider mass model.
    AlignmentDifference,
    /// \brief Invalid data or an internally inconsistent relationship.
    Inconsistency,
    /// \brief A comparison for which the input or its representation is insufficient.
    UnsupportedComparison
}

/// \brief A consistency finding identified by a stable code and its affected record or relationship.
public sealed record RagdollConsistencyFinding(RagdollConsistencyKind Kind, string Code, string Subject, string Detail);

/// \brief The mass-weighted center of the contributing ragdoll bodies in common model space.
public readonly record struct RagdollCenterOfMass(double TotalMassKilograms, Vector3 ModelPositionMetres, int BodyCount);

/// \brief A detached read-only report for one skeleton revision.
public sealed class RagdollConsistencyReport
{
    internal RagdollConsistencyReport(bool hasRagdoll, RagdollConsistencyFinding[] findings,
        RagdollCenterOfMass? storedCenterOfMass = null, RagdollCenterOfMass? colliderCenterOfMass = null)
    {
        HasRagdoll = hasRagdoll;
        Findings = Array.AsReadOnly(findings);
        StoredCenterOfMass = storedCenterOfMass;
        ColliderCenterOfMass = colliderCenterOfMass;
    }

    /// \brief Whether a ragdoll instance was resolved in the skeleton asset.
    public bool HasRagdoll { get; }

    /// \brief Reference differences, inconsistencies, and unsupported comparisons in inspection order.
    public IReadOnlyList<RagdollConsistencyFinding> Findings { get; }

    /// \brief Weighted center from stored body mass, pose, and local COM, when available for the complete contributing set.
    public RagdollCenterOfMass? StoredCenterOfMass { get; }

    /// \brief Weighted center from the same body masses and poses using the supported uniform-density colliders.
    /// \details A missing or unsupported contributor makes the aggregate unavailable.
    public RagdollCenterOfMass? ColliderCenterOfMass { get; }
}
