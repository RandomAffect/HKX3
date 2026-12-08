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
    private readonly SkeletonMap.OffsetRecord? _forwardMap;
    private SkeletonMap.OffsetRecord? _reverseMap;
    private BoneRecord[] _bones;
    private readonly HashSet<int> _pendingPoseEdits = [];
    private readonly Dictionary<long, int> _boneIndices;
    private long _lastIdentity;

    internal ArmatureData(WeakReference<SkeletonModel> owner, SkeletonAssetBinding binding, RagdollData? ragdoll,
        ArmatureData? previous = null)
    {
        _owner = owner;
        _lastIdentity = previous?._lastIdentity ?? 0;
        var skeleton = binding.Animation;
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

        _hasRagdoll = ragdoll is not null;
        if (ragdoll is not null)
        {
            if (binding.ForwardMap is { } forward)
            {
                _forwardMap = new SkeletonMap.OffsetRecord(forward.m_mapping, true, handles, ragdoll.Bones);
                AnimationToRagdoll = previous?.AnimationToRagdoll ?? new SkeletonMap(owner, fromAnimation: true);
            }

            if (binding.ReverseMap is { } reverse)
            {
                _reverseMap = new SkeletonMap.OffsetRecord(reverse.m_mapping, false, handles, ragdoll.Bones);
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
        if (_hasRagdoll && _reverseMap is null)
            throw new NotSupportedException("Appending a bone to this rig requires a ragdoll-to-animation mapper.");
        if (bone.Name is null || bone.Name.Any(character => character > 0x7f
                || !PreservedPackFileByte.IsRepresentable(PackFileByteKind.String, (byte)character)))
            throw new ArgumentException("The bone name must be representable in binary HKX and HKX XML.", nameof(bone));

        int parentIndex = bone.Parent is { } parent ? ResolveBone(parent, nameof(bone)) : -1;
        if (parentIndex > short.MaxValue)
            throw new ArgumentException($"The parent index {parentIndex} is outside the HKX Int16 range.", nameof(bone));

        int index = _bones.Length;
        if (_reverseMap is not null && index > short.MaxValue)
            throw new NotSupportedException($"The new unmapped bone index {index} is outside the HKX Int16 range.");

        var pose = ArmaturePackFile.ValidatePose(bone.ParentFromBone, nameof(bone));
        var handle = new Bone(_owner, checked(_lastIdentity + 1));
        var staged = new BoneRecord[checked(index + 1)];
        Array.Copy(_bones, staged, index);
        staged[index] = new BoneRecord(handle, bone.Name, bone.LockTranslation, bone.Parent, pose);
        var reverse = _reverseMap?.WithAppendedUnmappedBone(handle);

        var result = new BoneAppendResult(handle, "Skyrim skeleton NIF", "Affected skinned meshes",
            "Affected animation clips", "Applicable character and behavior assets");
        _boneIndices.Add(handle.Identity, index);
        _bones = staged;
        _reverseMap = reverse;
        _lastIdentity = handle.Identity;
        return result;
    }

    internal SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation)
    {
        if (!Enum.IsDefined(propagation))
            throw new ArgumentOutOfRangeException(nameof(propagation));
        if (propagation != ReferencePosePropagation.LocalOnly || _forwardMap is not null || _reverseMap is not null)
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
        int committedCount = SkeletonAssetProfile.Bind(pack).Animation.m_bones.Count;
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

}
