using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief The native records for the animation and ragdoll roles in one packfile.
internal readonly record struct SkeletonAssetBinding(hkaSkeleton Animation, hkaRagdollInstance? Ragdoll,
    hkaSkeleton? RagdollSkeleton, hkaSkeletonMapper? ForwardMap, hkaSkeletonMapper? ReverseMap);

/// \brief Validates the Skyrim SE skeleton asset boundary shared by open and save.
internal static class SkeletonAssetProfile
{
    /// \brief Validates the skeleton asset and returns the ordered definitions retained by the checkpoint.
    internal static IReadOnlyList<IHavokObject> Validate(PackFile pack, out SkeletonAssetBinding binding)
    {
        pack.Header.RequireSkyrimSELayout();
        binding = Bind(pack);
        ValidateHierarchy(binding.Animation);
        if (binding.Ragdoll is { } rig)
            RagdollData.Validate(rig);
        SkeletonMapperBinding.ValidateEndpoints((binding.ForwardMap, binding.ReverseMap));

        var definitions = pack.SortedObjects;
        foreach (var definition in definitions)
        {
            if (definition is hkaAnimation or hkbBehaviorGraph)
                throw new InvalidDataException($"The skeleton asset contains an unrelated {definition.GetType().Name} payload.");
        }

        return definitions;
    }

    /// \brief Resolves roles from the document root and preserves disconnected definitions privately.
    internal static SkeletonAssetBinding Bind(PackFile pack)
    {
        var definitions = pack.GetRootDefinitions();
        hkaRagdollInstance? rig = null;
        foreach (var candidate in definitions.OfType<hkaRagdollInstance>())
        {
            if (rig is not null)
                throw new InvalidDataException("The skeleton asset contains more than one ragdoll instance.");
            rig = candidate;
        }

        var ragdoll = rig?.m_skeleton;
        if (rig is not null && ragdoll is null)
            throw new InvalidDataException("The ragdoll instance has no skeleton.");

        var animation = FindAnimationSkeleton(pack.Root, ragdoll);
        var (forward, reverse) = SkeletonMapperBinding.Resolve(definitions.OfType<hkaSkeletonMapper>(), animation, ragdoll);
        return new SkeletonAssetBinding(animation, rig, ragdoll, forward, reverse);
    }

    private static hkaSkeleton FindAnimationSkeleton(IHavokObject root, hkaSkeleton? ragdoll)
    {
        if (root is hkaSkeleton standalone)
        {
            if (ReferenceEquals(standalone, ragdoll))
                throw new InvalidDataException("The ragdoll instance references the standalone animation skeleton.");
            return standalone;
        }

        hkaSkeleton? result = null;
        foreach (var container in GetAnimationContainers(root))
        {
            for (int index = 0; index < container.m_skeletons.Count; index++)
            {
                var skeleton = container.m_skeletons[index]
                    ?? throw new InvalidDataException($"The animation container's skeletons[{index}] is null.");
                if (ReferenceEquals(skeleton, ragdoll))
                    continue;
                if (result is not null && !ReferenceEquals(result, skeleton))
                    throw new InvalidDataException("The asset has more than one animation skeleton.");
                result = skeleton;
            }
        }

        return result ?? throw new InvalidDataException("The asset has no animation skeleton.");
    }

    private static IEnumerable<hkaAnimationContainer> GetAnimationContainers(IHavokObject root)
    {
        if (root is hkaAnimationContainer animationContainer)
        {
            yield return animationContainer;
            yield break;
        }

        if (root is not hkRootLevelContainer container)
            throw new InvalidDataException($"The asset root {root.GetType().Name} is not a skeleton or skeleton container.");

        foreach (var variant in container.m_namedVariants)
        {
            switch (variant.m_variant)
            {
                case hkaAnimationContainer animation:
                    yield return animation;
                    break;
                case null or hkaRagdollInstance or hkaSkeletonMapper or hkpPhysicsData or hkResourceContainer:
                    break;
                default:
                    throw new InvalidDataException($"The skeleton asset contains an unrelated root variant '{variant.m_name}' "
                        + $"of type {variant.m_variant.GetType().Name}.");
            }
        }
    }

    /// \brief Validates bone, pose, and parent entries for either skeleton role.
    internal static void ValidateHierarchy(hkaSkeleton skeleton)
    {
        int count = skeleton.m_bones.Count;
        var parents = skeleton.m_parentIndices;
        if (parents.Count != count || skeleton.m_referencePose.Count != count)
            throw new InvalidDataException($"Skeleton '{skeleton.m_name}' has {count} bones, {parents.Count} parent indices, "
                + $"and {skeleton.m_referencePose.Count} reference poses. The counts must agree.");

        var states = new VisitState[count];
        for (int index = 0; index < count; index++)
        {
            int bone = index;
            while (bone != -1 && states[bone] == VisitState.Unvisited)
            {
                states[bone] = VisitState.Visiting;
                int parent = parents[bone];
                if (parent < -1 || parent >= count)
                    throw new InvalidDataException($"Skeleton '{skeleton.m_name}' has invalid parent index {parent} at bone {bone}.");
                bone = parent;
            }

            if (bone != -1 && states[bone] == VisitState.Visiting)
                throw new InvalidDataException($"Skeleton '{skeleton.m_name}' has a parent cycle at bone {bone}.");

            for (bone = index; bone != -1 && states[bone] == VisitState.Visiting; bone = parents[bone])
                states[bone] = VisitState.Validated;
        }
    }

    private enum VisitState { Unvisited, Visiting, Validated }
}
