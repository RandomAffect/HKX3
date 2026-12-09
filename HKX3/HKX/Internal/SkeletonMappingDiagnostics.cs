using System;
using System.Collections.Generic;
using System.Linq;

namespace HKX3;

/// \brief Checks competing simple mappings and identifies rows with reciprocal evidence for a side correction.
internal static class SkeletonMappingDiagnostics
{
    /// \brief Reports every destination that has more than one distinct simple source.
    internal static void ReportMultipleSources(hkaSkeletonMapperData map, Action<string> report)
    {
        foreach (var destination in map.m_simpleMappings.GroupBy(row => row.m_boneB))
        {
            var sources = destination.Select(row => row.m_boneA).Distinct().ToArray();
            if (sources.Length < 2)
                continue;

            string sourceBones = string.Join(", ", sources.Select(index => DescribeBone(map.m_skeletonA, index)));
            report($"In skeleton mapper '{map.m_skeletonA?.m_name}' -> '{map.m_skeletonB?.m_name}', " +
                $"multiple source bones {sourceBones} map to destination bone {DescribeBone(map.m_skeletonB, destination.Key)}.");
        }
    }

    /// \brief Removes unreciprocated crossed-side rows when both endpoints have unique same-side reciprocal partners.
    internal static bool RemoveCrossedRows(IEnumerable<hkaSkeletonMapper> mappers)
    {
        var maps = mappers.Select(mapper => mapper.m_mapping)
            .Where(map => map.m_mappingType == (int)MappingType.HK_RAGDOLL_MAPPING &&
                map.m_skeletonA is not null && map.m_skeletonB is not null &&
                !ReferenceEquals(map.m_skeletonA, map.m_skeletonB))
            .ToArray();
        bool changed = false;
        foreach (var map in maps)
        {
            if (maps.Count(candidate => Connects(candidate, map.m_skeletonA!, map.m_skeletonB!)) != 1)
                continue;
            var reverse = maps.Where(candidate => Connects(candidate, map.m_skeletonB!, map.m_skeletonA!))
                .Take(2).ToArray();
            if (reverse.Length != 1)
                continue;

            var reversePairs = reverse[0].m_simpleMappings.Select(row => (row.m_boneB, row.m_boneA)).ToHashSet();
            var reciprocal = map.m_simpleMappings.Select(row => (row.m_boneA, row.m_boneB))
                .Where(reversePairs.Contains).Distinct().ToArray();
            var bySource = reciprocal.ToLookup(pair => pair.m_boneA, pair => pair.m_boneB);
            var byDestination = reciprocal.ToLookup(pair => pair.m_boneB, pair => pair.m_boneA);
            var kept = map.m_simpleMappings.Where(row =>
            {
                char sourceSide = GetSide(GetBoneName(map.m_skeletonA, row.m_boneA));
                char destinationSide = GetSide(GetBoneName(map.m_skeletonB, row.m_boneB));
                if (sourceSide == '\0' || destinationSide == '\0' || sourceSide == destinationSide ||
                    reversePairs.Contains((row.m_boneA, row.m_boneB)))
                    return true;

                return !HasUniquePartner(bySource[row.m_boneA], map.m_skeletonB!, sourceSide) ||
                    !HasUniquePartner(byDestination[row.m_boneB], map.m_skeletonA!, destinationSide);
            }).ToArray();
            if (kept.Length == map.m_simpleMappings.Count)
                continue;

            map.m_simpleMappings = kept;
            changed = true;
        }
        return changed;
    }

    private static bool Connects(hkaSkeletonMapperData map, hkaSkeleton source, hkaSkeleton destination) =>
        ReferenceEquals(map.m_skeletonA, source) && ReferenceEquals(map.m_skeletonB, destination);

    private static bool HasUniquePartner(IEnumerable<short> partners, hkaSkeleton skeleton, char side)
    {
        using var indices = partners.GetEnumerator();
        return indices.MoveNext() && GetSide(GetBoneName(skeleton, indices.Current)) == side && !indices.MoveNext();
    }

    private static string DescribeBone(hkaSkeleton? skeleton, short index) =>
        GetBoneName(skeleton, index) is { } name ? $"[{index}] '{name}'" : $"[{index}]";

    private static string? GetBoneName(hkaSkeleton? skeleton, short index) =>
        skeleton is not null && index >= 0 && index < skeleton.m_bones.Count ? skeleton.m_bones[index].m_name : null;

    /// \brief Recognizes explicit underscore-delimited side tags such as those in Leg_R[01] and Ragdoll_Leg_L[01]01.
    private static char GetSide(string? name)
    {
        if (name is null)
            return '\0';

        char side = '\0';
        for (int index = 0; index + 1 < name.Length; index++)
        {
            if (name[index] != '_' || (index + 2 < name.Length && name[index + 2] is not ('_' or '[')))
                continue;

            char token = char.ToUpperInvariant(name[index + 1]);
            if (token is not ('L' or 'R'))
                continue;
            if (side != '\0' && side != token)
                return '\0';
            side = token;
        }
        return side;
    }
}
