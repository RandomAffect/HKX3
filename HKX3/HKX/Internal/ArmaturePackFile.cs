using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

/// \brief A pending armature bone with its parent already resolved to a serialized index.
internal readonly record struct ArmatureBoneAppend(
    string Name, short ParentIndex, BoneTransform ParentFromBone, bool LockTranslation);

/// \brief Converts armature transforms and synchronizes edits into a private HKX candidate.
internal static class ArmaturePackFile
{
    /// \brief Decodes Havok translation, quaternion, and scale rows into API units.
    internal static BoneTransform DecodePose(Matrix4x4 matrix)
    {
        var translation = SkyrimActorUnits.ToMetres(new Vector3(matrix.M11, matrix.M12, matrix.M13));
        var rotation = new Quaternion(matrix.M21, matrix.M22, matrix.M23, matrix.M24);
        var scale = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        if (!IsFinite(translation) || !IsFinite(scale) || !TryNormalize(rotation, out var normalized))
            throw new InvalidDataException("The HKX transform has a non-finite component or a zero-length rotation.");

        return new BoneTransform(translation, normalized, scale);
    }

    /// \brief Checks an authored pose before editing and returns its unit quaternion representation.
    /// \throws ArgumentException If a translation or scale is non-finite, an HKX translation would overflow, or the rotation is invalid.
    internal static BoneTransform ValidatePose(BoneTransform transform, string parameterName)
    {
        if (!IsFinite(SkyrimActorUnits.ToGameUnits(transform.TranslationMetres)))
            throw new ArgumentException("A pose translation must be finite and representable in HKX game units.", parameterName);
        if (!IsFinite(transform.Scale))
            throw new ArgumentException("A pose scale must be finite.", parameterName);
        if (!TryNormalize(transform.Rotation, out var rotation))
            throw new ArgumentException("A pose rotation must be a finite nonzero quaternion.", parameterName);

        return transform with { Rotation = rotation };
    }

    /// \brief Packs an authored transform while retaining the existing translation and scale W lanes.
    private static Matrix4x4 EncodePose(BoneTransform transform, Matrix4x4 original = default)
    {
        Vector3 translation = SkyrimActorUnits.ToGameUnits(transform.TranslationMetres);
        Quaternion rotation = transform.Rotation;
        Vector3 scale = transform.Scale;
        return new Matrix4x4(translation.X, translation.Y, translation.Z, original.M14,
            rotation.X, rotation.Y, rotation.Z, rotation.W, scale.X, scale.Y, scale.Z, original.M34,
            original.M41, original.M42, original.M43, original.M44);
    }

    private static bool IsFinite(Vector3 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);

    private static bool TryNormalize(Quaternion rotation, out Quaternion normalized)
    {
        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        double length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!(length > 0) || !double.IsFinite(length))
        {
            normalized = default;
            return false;
        }

        normalized = new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
        return true;
    }

    /// \brief Stages edits without changing the checkpoint or its shared references.
    /// \param poseEdits Entries indexed by their bone slots in the checkpoint. Null entries preserve the raw pose.
    /// \param appended New bones in final serialized order.
    internal static PackFile Synchronize(PackFile checkpoint, IReadOnlyList<BoneTransform?> poseEdits,
        IReadOnlyList<ArmatureBoneAppend> appended)
    {
        // The HKX3 XML codec retains standalone identities, source ordering, and binary layout metadata.
        using var stream = new MemoryStream();
        Util.WriteXML(checkpoint, stream);
        stream.Position = 0;
        var candidate = Util.ReadXML(stream, checkpoint.Header);
        var binding = SkeletonAssetProfile.Bind(candidate);
        var skeleton = binding.Animation;

        var poses = new List<Matrix4x4>(skeleton.m_referencePose);
        for (int index = 0; index < poseEdits.Count; index++)
        {
            if (poseEdits[index] is { } pose)
                poses[index] = EncodePose(pose, poses[index]);
        }

        if (appended.Count > 0)
        {
            var bones = new List<hkaBone>(skeleton.m_bones);
            var parents = new List<short>(skeleton.m_parentIndices);
            int originalCount = bones.Count;
            foreach (var bone in appended)
            {
                bones.Add(new hkaBone { m_name = bone.Name, m_lockTranslation = bone.LockTranslation });
                parents.Add(bone.ParentIndex);
                poses.Add(EncodePose(bone.ParentFromBone));
            }

            skeleton.m_bones = bones;
            skeleton.m_parentIndices = parents;

            if (binding.Ragdoll is not null)
            {
                var reverse = binding.ReverseMap?.m_mapping
                    ?? throw new InvalidDataException("Appending a bone to this rig requires a ragdoll-to-animation mapper.");
                var unmapped = new List<short>(reverse.m_unmappedBones);
                for (int index = originalCount; index < bones.Count; index++)
                    unmapped.Add(checked((short)index));
                reverse.m_unmappedBones = unmapped;
            }
        }

        skeleton.m_referencePose = poses;
        return candidate;
    }
}
