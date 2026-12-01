namespace HKX3.Tests;

public partial class FixedArrayTests
{
    private static IEnumerable<(System.Type Model, string Member, int Length)> PhysicsFixedArrayFields() =>
    [
        (typeof(hkpAgent1nSector), nameof(hkpAgent1nSector.m_data), 496),
        (typeof(hkpCollidableBoundingVolumeData), nameof(hkpCollidableBoundingVolumeData.m_min), 3),
        (typeof(hkpCollidableBoundingVolumeData), nameof(hkpCollidableBoundingVolumeData.m_expansionMin), 3),
        (typeof(hkpCollidableBoundingVolumeData), nameof(hkpCollidableBoundingVolumeData.m_max), 3),
        (typeof(hkpCollidableBoundingVolumeData), nameof(hkpCollidableBoundingVolumeData.m_expansionMax), 3),
        (typeof(hkpCollisionFilter), nameof(hkpCollisionFilter.m_prepad), 2),
        (typeof(hkpCollisionFilter), nameof(hkpCollisionFilter.m_postpad), 3),
        (typeof(hkpDashpotAction), nameof(hkpDashpotAction.m_point), 2),
        (typeof(hkpGroupCollisionFilter), nameof(hkpGroupCollisionFilter.m_collisionGroups), 32),
        (typeof(hkpGroupFilter), nameof(hkpGroupFilter.m_collisionLookupTable), 32),
        (typeof(hkpGroupFilter), nameof(hkpGroupFilter.m_pad256), 4),
        (typeof(hkpListShape), nameof(hkpListShape.m_enabledChildren), 8),
        (typeof(hkpMeshShape), nameof(hkpMeshShape.m_pad), 3),
        (typeof(hkpModifierConstraintAtom), nameof(hkpModifierConstraintAtom.m_pad), 2),
        (typeof(hkpMotion), nameof(hkpMotion.m_deactivationNumInactiveFrames), 2),
        (typeof(hkpMotion), nameof(hkpMotion.m_deactivationRefPosition), 2),
        (typeof(hkpMotion), nameof(hkpMotion.m_deactivationRefOrientation), 2),
        (typeof(hkpMultiSphereShape), nameof(hkpMultiSphereShape.m_spheres), 8),
        (typeof(hkpPointToPathConstraintData), nameof(hkpPointToPathConstraintData.m_transform_OS_KS), 2),
        (typeof(hkpPoweredChainDataConstraintInfo), nameof(hkpPoweredChainDataConstraintInfo.m_motors), 3),
        (typeof(hkpRagdollMotorConstraintAtom), nameof(hkpRagdollMotorConstraintAtom.m_motors), 3),
        (typeof(hkpSerializedAgentNnEntry), nameof(hkpSerializedAgentNnEntry.m_nnEntryData), 160),
        (typeof(hkpSerializedAgentNnEntry), nameof(hkpSerializedAgentNnEntry.m_endianCheckBuffer), 4),
        (typeof(hkpSetupStabilizationAtom), nameof(hkpSetupStabilizationAtom.m_padding), 8),
        (typeof(hkpSimpleContactConstraintDataInfo), nameof(hkpSimpleContactConstraintDataInfo.m_data), 5),
        (typeof(hkpSphereShape), nameof(hkpSphereShape.m_pad16), 3),
        (typeof(hkpTriSampledHeightFieldBvTreeShape), nameof(hkpTriSampledHeightFieldBvTreeShape.m_padding), 12),
        (typeof(hkpWorld), nameof(hkpWorld.m_broadPhaseExtents), 2),
    ];
}
