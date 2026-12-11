using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

/// \brief Reads and composes authored reference poses without editing the skeleton.
internal static class SkeletonReferencePose
{
    /// \brief Resolves each pose parent-first because the stored bone order need not be topological.
    /// \details Requires a validated skeleton hierarchy. A pose with an invalid ancestor remains unresolved.
    internal static BoneTransform?[] ReadModelPose(hkaSkeleton skeleton, Action<int, InvalidDataException> reportInvalid) =>
        ReadModelPose(skeleton.m_bones.Count, index => skeleton.m_parentIndices[index],
            index => ArmaturePackFile.DecodePose(skeleton.m_referencePose[index]), reportInvalid);

    /// \brief Composes a validated hierarchy supplied with parent indices and decoded local poses.
    internal static BoneTransform?[] ReadModelPose(int count, Func<int, int> getParent, Func<int, BoneTransform> readLocal,
        Action<int, InvalidDataException> reportInvalid)
    {
        var result = new BoneTransform?[count];
        var resolved = new bool[result.Length];
        var path = new Stack<int>();
        for (int index = 0; index < result.Length; index++)
        {
            for (int current = index; current >= 0 && !resolved[current]; current = getParent(current))
                path.Push(current);
            while (path.TryPop(out int current))
            {
                int parent = getParent(current);
                resolved[current] = true;
                try
                {
                    var local = readLocal(current);
                    result[current] = parent < 0 ? local
                        : result[parent] is { } parentPose ? Compose(parentPose, local) : null;
                }
                catch (InvalidDataException exception)
                {
                    reportInvalid(current, exception);
                }
            }
        }
        return result;
    }

    /// \brief Composes Havok hkQsTransform poses. Scale is multiplied separately from rigid placement.
    internal static BoneTransform Compose(BoneTransform parent, BoneTransform child)
    {
        var translation = parent.TranslationMetres + Vector3.Transform(child.TranslationMetres, parent.Rotation);
        var scale = parent.Scale * child.Scale;
        if (!IsFinite(translation) || !IsFinite(scale))
            throw new InvalidDataException("The composed HKX reference transform exceeds the representable range.");
        return new BoneTransform(translation, Quaternion.Normalize(parent.Rotation * child.Rotation), scale);
    }

    private static bool IsFinite(Vector3 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);
}
