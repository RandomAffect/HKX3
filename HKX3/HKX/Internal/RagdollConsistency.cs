using System.Collections.Generic;
using System.IO;

namespace HKX3;

/// \brief Inspects the stored ragdoll against its mapped animation pose and physical geometry.
internal static partial class RagdollConsistency
{
    /// \brief Reuses a decoded packfile and validates native relationships before inspecting either pose.
    internal static RagdollConsistencyReport Check(PackFile pack)
    {
        SkeletonAssetBinding binding = default;
        try
        {
            SkeletonAssetProfile.Validate(pack, out binding);
        }
        catch (InvalidDataException error)
        {
            return new RagdollConsistencyReport(binding.Ragdoll is not null,
                [new(RagdollConsistencyKind.Inconsistency, "skeleton-profile", "Skeleton asset", error.Message)]);
        }

        if (binding.Ragdoll is null)
            return new RagdollConsistencyReport(false, []);

        var findings = new List<RagdollConsistencyFinding>();
        CheckPoseAndAssembly(pack, binding, findings);
        var (storedCenter, colliderCenter) = CheckMass(binding, findings);
        return new RagdollConsistencyReport(true, findings.ToArray(), storedCenter, colliderCenter);
    }
}
