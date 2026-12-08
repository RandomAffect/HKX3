using System;
using System.Collections.Generic;
using System.IO;

namespace HKX3;

/// \brief Validates the Skyrim SE skeleton asset boundary shared by open and save.
internal static class SkeletonAssetProfile
{
    /// \brief Validates the animation skeleton and returns the ordered definitions retained by the checkpoint.
    internal static IReadOnlyList<IHavokObject> Validate(PackFile pack)
    {
        pack.Header.RequireSkyrimSELayout();
        ValidateHierarchy(FindAnimationSkeleton(pack.Root));

        var definitions = pack.SortedObjects;
        foreach (var definition in definitions)
        {
            if (definition is hkaAnimation or hkbBehaviorGraph)
                throw new InvalidDataException($"The skeleton asset contains an unrelated {definition.GetType().Name} payload.");
        }

        return definitions;
    }

    /// \brief Resolves the standalone animation skeleton or the unique reference in animation containers.
    internal static hkaSkeleton FindAnimationSkeleton(IHavokObject root)
    {
        if (root is hkaSkeleton standalone)
            return standalone;

        hkaSkeleton? result = null;
        foreach (var container in GetAnimationContainers(root))
        {
            for (int index = 0; index < container.m_skeletons.Count; index++)
            {
                var skeleton = container.m_skeletons[index]
                    ?? throw new InvalidDataException($"The animation container's skeletons[{index}] is null.");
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

    private static void ValidateHierarchy(hkaSkeleton skeleton)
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
