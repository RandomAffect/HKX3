using System;
using System.Collections.Generic;
using System.IO;

namespace HKX3;

/// \brief Resolves and validates the directional mapper records of a skeleton asset.
internal static class SkeletonMapperBinding
{
    /// \brief Identifies each mapper by the ordered source and destination skeleton references.
    /// \details Leaves mappers wholly unrelated to the armature and ragdoll in the private file model.
    internal static (hkaSkeletonMapper? Forward, hkaSkeletonMapper? Reverse) Resolve(
        IEnumerable<hkaSkeletonMapper> mappers, hkaSkeleton animation, hkaSkeleton? ragdoll)
    {
        hkaSkeletonMapper? forward = null;
        hkaSkeletonMapper? reverse = null;
        foreach (var mapper in mappers)
        {
            var source = mapper.m_mapping.m_skeletonA;
            var destination = mapper.m_mapping.m_skeletonB;
            if (ragdoll is not null && ReferenceEquals(source, animation) && ReferenceEquals(destination, ragdoll))
                Assign(ref forward, mapper, "animation-to-ragdoll");
            else if (ragdoll is not null && ReferenceEquals(source, ragdoll) && ReferenceEquals(destination, animation))
                Assign(ref reverse, mapper, "ragdoll-to-animation");
            else if (ReferenceEquals(source, animation) || ReferenceEquals(destination, animation)
                || (ragdoll is not null && (ReferenceEquals(source, ragdoll) || ReferenceEquals(destination, ragdoll))))
                throw new InvalidDataException($"A skeleton mapper with source '{source?.m_name}' and destination "
                    + $"'{destination?.m_name}' must connect the animation skeleton and its associated ragdoll.");
        }
        return (forward, reverse);

        static void Assign(ref hkaSkeletonMapper? existing, hkaSkeletonMapper mapper, string role)
        {
            if (existing is not null && !ReferenceEquals(existing, mapper))
                throw new InvalidDataException($"The skeleton asset contains more than one {role} mapper.");
            existing = mapper;
        }
    }

    /// \brief Validates bone indices against their owning skeletons for the mappers resolved by Resolve.
    internal static void ValidateEndpoints((hkaSkeletonMapper? Forward, hkaSkeletonMapper? Reverse) maps)
    {
        if (maps.Forward is not null)
            ValidateEndpoints(maps.Forward.m_mapping, "animation-to-ragdoll");
        if (maps.Reverse is not null)
            ValidateEndpoints(maps.Reverse.m_mapping, "ragdoll-to-animation");
    }

    private static void ValidateEndpoints(hkaSkeletonMapperData map, string role)
    {
        int sourceCount = map.m_skeletonA!.m_bones.Count;
        int destinationCount = map.m_skeletonB!.m_bones.Count;
        for (int index = 0; index < map.m_simpleMappings.Count; index++)
        {
            var mapping = map.m_simpleMappings[index];
            ValidateIndex(mapping.m_boneA, sourceCount, "simpleMappings", index, ".boneA", "source");
            ValidateIndex(mapping.m_boneB, destinationCount, "simpleMappings", index, ".boneB", "destination");
        }
        for (int index = 0; index < map.m_chainMappings.Count; index++)
        {
            var mapping = map.m_chainMappings[index];
            ValidateIndex(mapping.m_startBoneA, sourceCount, "chainMappings", index, ".startBoneA", "source");
            ValidateIndex(mapping.m_endBoneA, sourceCount, "chainMappings", index, ".endBoneA", "source");
            ValidateIndex(mapping.m_startBoneB, destinationCount, "chainMappings", index, ".startBoneB", "destination");
            ValidateIndex(mapping.m_endBoneB, destinationCount, "chainMappings", index, ".endBoneB", "destination");
        }
        for (int index = 0; index < map.m_unmappedBones.Count; index++)
            ValidateIndex(map.m_unmappedBones[index], destinationCount, "unmappedBones", index, "", "destination");

        void ValidateIndex(int bone, int count, string member, int index, string field, string side)
        {
            if (bone < 0 || bone >= count)
                throw new InvalidDataException($"The {role} mapper's {member}[{index}]{field} refers to bone {bone} "
                    + $"outside its {side} skeleton's {count} bones.");
        }
    }
}
