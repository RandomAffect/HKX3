namespace HKX3.Tests;

public partial class FixedArrayTests
{
    private static IEnumerable<(System.Type Model, string Member, int Length)> CoreFixedArrayFields() =>
    [
        (typeof(hkAabbHalf), nameof(hkAabbHalf.m_data), 6),
        (typeof(hkAabbHalf), nameof(hkAabbHalf.m_extras), 2),
        (typeof(hkAabbUint32), nameof(hkAabbUint32.m_min), 3),
        (typeof(hkAabbUint32), nameof(hkAabbUint32.m_expansionMin), 3),
        (typeof(hkAabbUint32), nameof(hkAabbUint32.m_max), 3),
        (typeof(hkAabbUint32), nameof(hkAabbUint32.m_expansionMax), 3),
        (typeof(hkHalf8), nameof(hkHalf8.m_quad), 8),
        (typeof(hkPackedVector3), nameof(hkPackedVector3.m_values), 4),
        (typeof(hkPackfileHeader), nameof(hkPackfileHeader.m_magic), 2),
        (typeof(hkPackfileHeader), nameof(hkPackfileHeader.m_layoutRules), 4),
        (typeof(hkPackfileHeader), nameof(hkPackfileHeader.m_pad), 1),
        (typeof(hkbGeneratorSyncInfo), nameof(hkbGeneratorSyncInfo.m_syncPoints), 8),
        (typeof(hkbModifier), nameof(hkbModifier.m_padModifier), 3),
        (typeof(hkbNode), nameof(hkbNode.m_padNode), 1),
    ];
}
