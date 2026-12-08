using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Owns animation bones, authored metadata, and the directional map records of an armature.
/// \details The SkeletonModel serializes access to the editable bone records.
internal sealed class ArmatureData
{
    internal sealed record BoneRecord(Bone Handle, string? Name, bool LockTranslation, Bone? Parent, BoneTransform Pose);

    private readonly WeakReference<SkeletonModel> _owner;
    private readonly bool _hasRagdoll;
    private readonly bool _hasAssociatedMap;
    private readonly SkeletonMap.OffsetRecord? _forwardMap;
    private readonly SkeletonMap.OffsetRecord? _reverseMap;
    private BoneRecord[] _bones;
    private readonly HashSet<int> _pendingPoseEdits = [];
    private readonly Dictionary<long, int> _boneIndices;
    private long _lastIdentity;

    internal ArmatureData(WeakReference<SkeletonModel> owner, PackFile pack, ArmatureData? previous = null)
    {
        _owner = owner;
        _lastIdentity = previous?._lastIdentity ?? 0;
        var skeleton = ArmaturePackFile.Find(pack);
        Name = skeleton.m_name;
        FloatSlots = Array.AsReadOnly(skeleton.m_floatSlots.ToArray());
        ReferenceFloats = Array.AsReadOnly(skeleton.m_referenceFloats.ToArray());

        var handles = new Bone[skeleton.m_bones.Count];
        // Appending is the only topology edit. A committed bone's HKX slot still identifies its handle.
        for (int index = 0; index < handles.Length; index++)
            handles[index] = previous is not null && index < previous._bones.Length
                ? previous._bones[index].Handle : new Bone(owner, checked(++_lastIdentity));

        _bones = new BoneRecord[handles.Length];
        for (int index = 0; index < _bones.Length; index++)
        {
            var source = skeleton.m_bones[index];
            int parent = skeleton.m_parentIndices[index];
            BoneTransform pose;
            try
            {
                pose = ArmaturePackFile.DecodePose(skeleton.m_referencePose[index]);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"Skeleton '{Name}' has an invalid reference pose at bone {index}.", ex);
            }
            _bones[index] = new BoneRecord(handles[index], source.m_name, source.m_lockTranslation,
                parent == -1 ? null : handles[parent], pose);
        }
        _boneIndices = IndexBones(_bones);

        var definitions = pack.GetRootDefinitions();
        var rig = FindUnique(definitions.OfType<hkaRagdollInstance>(), "ragdoll instance");
        var mappers = definitions.OfType<hkaSkeletonMapper>().ToArray();
        _hasRagdoll = rig is not null;
        _hasAssociatedMap = mappers.Any(map => ReferenceEquals(map.m_mapping.m_skeletonA, skeleton)
            || ReferenceEquals(map.m_mapping.m_skeletonB, skeleton));

        if (rig?.m_skeleton is { } ragdoll && !ReferenceEquals(skeleton, ragdoll))
        {
            var forward = FindMap(mappers, skeleton, ragdoll, "animation-to-ragdoll mapper");
            if (forward is not null)
            {
                _forwardMap = new SkeletonMap.OffsetRecord(forward.m_mapping);
                AnimationToRagdoll = previous?.AnimationToRagdoll ?? new SkeletonMap(owner, fromAnimation: true);
            }

            var reverse = FindMap(mappers, ragdoll, skeleton, "ragdoll-to-animation mapper");
            if (reverse is not null)
            {
                _reverseMap = new SkeletonMap.OffsetRecord(reverse.m_mapping);
                RagdollToAnimation = previous?.RagdollToAnimation ?? new SkeletonMap(owner, fromAnimation: false);
            }
        }
    }

    internal string? Name { get; }
    internal IReadOnlyList<string?> FloatSlots { get; }
    internal IReadOnlyList<float> ReferenceFloats { get; }
    internal SkeletonMap? AnimationToRagdoll { get; }
    internal SkeletonMap? RagdollToAnimation { get; }

    internal SkeletonMap.OffsetRecord GetMap(bool fromAnimation) => (fromAnimation ? _forwardMap : _reverseMap)
        ?? throw new InvalidOperationException("The directional skeleton map is absent.");

    internal IReadOnlyList<Bone> GetBones() => Array.AsReadOnly(Array.ConvertAll(_bones, bone => bone.Handle));

    internal BoneRecord GetBoneRecord(Bone handle) => _bones[ResolveBone(handle, nameof(handle))];

    internal BoneAppendResult AppendBone(BoneDefinition bone)
    {
        ArgumentNullException.ThrowIfNull(bone);
        if (_hasRagdoll || _hasAssociatedMap)
            throw new NotSupportedException("Appending to an armature with a ragdoll or an associated skeleton map requires ragdoll binding.");
        if (bone.Name is null || bone.Name.Any(character => character > 0x7f
                || !PreservedPackFileByte.IsRepresentable(PackFileByteKind.String, (byte)character)))
            throw new ArgumentException("The bone name must be representable in binary HKX and HKX XML.", nameof(bone));

        int parentIndex = bone.Parent is { } parent ? ResolveBone(parent, nameof(bone)) : -1;
        if (parentIndex > short.MaxValue)
            throw new ArgumentException($"The parent index {parentIndex} is outside the HKX Int16 range.", nameof(bone));

        var pose = ArmaturePackFile.ValidatePose(bone.ParentFromBone, nameof(bone));
        var handle = new Bone(_owner, checked(_lastIdentity + 1));
        int index = _bones.Length;
        var staged = new BoneRecord[checked(index + 1)];
        Array.Copy(_bones, staged, index);
        staged[index] = new BoneRecord(handle, bone.Name, bone.LockTranslation, bone.Parent, pose);

        var result = new BoneAppendResult(handle, "Skyrim skeleton NIF", "Affected skinned meshes",
            "Affected animation clips", "Applicable character and behavior assets");
        _boneIndices.Add(handle.Identity, index);
        _bones = staged;
        _lastIdentity = handle.Identity;
        return result;
    }

    internal SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation)
    {
        if (!Enum.IsDefined(propagation))
            throw new ArgumentOutOfRangeException(nameof(propagation));
        if (propagation != ReferencePosePropagation.LocalOnly || _hasAssociatedMap)
            throw new NotSupportedException("A reference-pose edit that uses a skeleton map requires ragdoll pose propagation.");
        int index = ResolveBone(edit.Bone, nameof(edit));
        var pose = ArmaturePackFile.ValidatePose(edit.ParentFromBone, nameof(edit));
        var updated = _bones[index] with { Pose = pose };
        var result = new SkeletonEditResult([edit.Bone], "Skyrim skeleton NIF", "Affected mesh binds and animation clips");
        _pendingPoseEdits.Add(index);
        _bones[index] = updated;
        return result;
    }

    internal PackFile PrepareCandidate(PackFile pack)
    {
        int committedCount = ArmaturePackFile.Find(pack).m_bones.Count;
        if (_bones.Length == committedCount && _pendingPoseEdits.Count == 0)
            return pack;

        var poseEdits = new BoneTransform?[committedCount];
        foreach (int index in _pendingPoseEdits)
        {
            if (index < committedCount)
                poseEdits[index] = _bones[index].Pose;
        }

        var appended = new ArmatureBoneAppend[_bones.Length - committedCount];
        for (int index = 0; index < appended.Length; index++)
        {
            var bone = _bones[committedCount + index];
            int parent = bone.Parent is { } handle ? ResolveBone(handle, nameof(bone)) : -1;
            appended[index] = new ArmatureBoneAppend(bone.Name!, checked((short)parent), bone.Pose, bone.LockTranslation);
        }
        return ArmaturePackFile.Synchronize(pack, poseEdits, appended);
    }

    internal void ClearPendingPoseEdits() => _pendingPoseEdits.Clear();

    private int ResolveBone(Bone? handle, string parameterName)
    {
        if (handle is null || !ReferenceEquals(handle.Owner, _owner))
            throw new ArgumentException("The bone must belong to this skeleton model.", parameterName);
        if (!_boneIndices.TryGetValue(handle.Identity, out int index))
            throw new InvalidOperationException($"Bone identity {handle.Identity} is no longer available.");
        return index;
    }

    private static Dictionary<long, int> IndexBones(BoneRecord[] bones)
    {
        var result = new Dictionary<long, int>(bones.Length);
        for (int index = 0; index < bones.Length; index++)
            result.Add(bones[index].Handle.Identity, index);
        return result;
    }

    private static hkaSkeletonMapper? FindMap(hkaSkeletonMapper[] mappers, hkaSkeleton from, hkaSkeleton to, string role) =>
        FindUnique(mappers.Where(map => ReferenceEquals(map.m_mapping.m_skeletonA, from)
            && ReferenceEquals(map.m_mapping.m_skeletonB, to)), role);

    private static T? FindUnique<T>(IEnumerable<T> candidates, string role) where T : class
    {
        T? result = null;
        foreach (T candidate in candidates)
        {
            if (result is not null && !ReferenceEquals(result, candidate))
                throw new InvalidDataException($"The skeleton asset contains more than one {role}.");
            result = candidate;
        }
        return result;
    }
}
