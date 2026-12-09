using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace HKX3;

/// \brief Owns an open Skyrim SE skeleton and its private in-memory HKX checkpoint.
public sealed class SkeletonModel
{
    private readonly record struct SkeletonCandidate(PackFile Pack, RagdollData? Ragdoll, PhysicsDataState? Physics);

    private readonly object _gate = new();
    private readonly WeakReference<SkeletonModel> _owner;
    private PackFile _checkpoint;
    private ArmatureData _armatureData;
    private RagdollData? _ragdollData;
    private PhysicsDataState? _physicsData;
    private PackFile? _pendingPhysics;

    private SkeletonModel(PackFile source, SkeletonAssetBinding binding)
    {
        _checkpoint = source;
        _owner = new WeakReference<SkeletonModel>(this);
        RootObjectId = source.GetAssignedObjectId(source.Root);
        _ragdollData = BuildRagdoll(source, binding);
        _physicsData = BuildPhysics(source, binding, _ragdollData);
        _armatureData = new ArmatureData(source, _owner, binding, _ragdollData);
        Armature = new Armature(_owner);
    }

    /// \brief The model-local UUID of the serialized packfile root.
    public string RootObjectId { get; }

    /// \brief A weak handle to the owned animation skeleton.
    public Armature Armature { get; }

    /// \brief Returns a detached, read-only inventory of current HKX object UUIDs and native classes.
    /// \details Includes pending, private, and disconnected records. Ordering can change as edits are accepted.
    public IReadOnlyList<HkxObjectIdentity> GetObjectIdentities()
    {
        lock (_gate)
        {
            var identities = (_pendingPhysics ?? _checkpoint).CopyObjectIdentities();
            _armatureData.AddPendingObjectIdentities(identities);
            return identities.AsReadOnly();
        }
    }

    internal ArmatureData ArmatureData
    {
        get
        {
            lock (_gate)
                return _armatureData;
        }
    }

    internal RagdollData? RagdollData
    {
        get
        {
            lock (_gate)
                return _ragdollData;
        }
    }

    internal PhysicsDataState GetPhysicsData()
    {
        lock (_gate)
            return _physicsData ?? throw new InvalidOperationException("The skeleton has no ragdoll physics data.");
    }

    /// \brief Opens a Skyrim SE skeleton from HKX binary or HKX XML, detected by content.
    /// \details A binary source may have a matching adjacent .ids.json file. The source files stay unchanged.
    /// \throws InvalidDataException If the decoded asset violates the skeleton profile or the sidecar is stale.
    /// \throws HKXUnsupportedFormatException If the input uses an unsupported HKX format or layout.
    public static SkeletonModel ReadSkeleton(string pathname) => ReadSkeleton(pathname, out _, out _);

    /// \brief Opens a skeleton and returns the decoded packfile and bindings used by the read-only dump.
    internal static SkeletonModel ReadSkeleton(string pathname, out PackFile pack, out SkeletonAssetBinding binding)
    {
        using var input = File.OpenRead(pathname);
        if (HKXHeader.HasHavokBinarySignature(input))
        {
            using var sidecar = Util.OpenOptionalSidecar(input.Name + ".ids.json");
            pack = Util.ReadHKX(input, sidecar);
        }
        else
        {
            try
            {
                pack = Util.ReadXML(input);
            }
            catch (XmlException ex)
            {
                throw new InvalidDataException($"'{pathname}' is not readable HKX XML.", ex);
            }
        }

        SkeletonAssetProfile.Validate(pack, out binding);
        pack.InitializeObjectIds();

        return new SkeletonModel(pack, binding);
    }

    /// \brief Saves a validated HKX snapshot and advances the checkpoint after atomic publication.
    /// \param pathname Destination with a case-insensitive .hkx or .xml extension.
    /// \param model The open skeleton to save.
    /// \throws ArgumentException If the destination extension is unsupported.
    /// \throws InvalidDataException If the snapshot fails validation or would invalidate an existing binary ID sidecar.
    public static void WriteSkeleton(string pathname, SkeletonModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        string destination = Path.GetFullPath(pathname);
        string extension = Path.GetExtension(destination);
        bool binary = extension.Equals(".hkx", StringComparison.OrdinalIgnoreCase);
        if (!binary && !extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The skeleton destination must have a .hkx or .xml extension.", nameof(pathname));

        lock (model._gate)
        {
            var candidate = model.PrepareCandidate();
            Util.WriteFileAtomically(destination, output =>
            {
                if (!binary)
                {
                    Util.WriteXML(candidate.Pack, output);
                    return;
                }

                Util.WriteHKX(candidate.Pack, output);
                string sidecarPath = destination + ".ids.json";
                using var sidecar = Util.OpenOptionalSidecar(sidecarPath);
                if (sidecar is not null)
                {
                    output.Position = 0;
                    HKXIdSidecar.ReadSnapshot(output, sidecar, destination, sidecarPath);
                }
            });
            model.AdvanceCheckpoint(candidate);
        }
    }

    /// \brief Applies the current manipulation records to the in-memory HKX object graph.
    public void Commit()
    {
        lock (_gate)
            AdvanceCheckpoint(PrepareCandidate());
    }

    /// \brief Rebuilds the manipulation hierarchy from the in-memory HKX checkpoint.
    /// \details Surviving records keep their handles. Handles to discarded records become invalid.
    public void Restore()
    {
        lock (_gate)
        {
            var binding = SkeletonAssetProfile.Bind(_checkpoint);
            var ragdoll = BuildRagdoll(_checkpoint, binding);
            var armature = new ArmatureData(_checkpoint, _owner, binding, ragdoll, _armatureData);
            var physics = BuildPhysics(_checkpoint, binding, ragdoll);
            _ragdollData = ragdoll;
            _armatureData = armature;
            _physicsData = physics;
            _pendingPhysics = null;
        }
    }

    /// \brief Compatibility alias for Restore.
    public void Reset() => Restore();

    internal IReadOnlyList<Bone> GetBones()
    {
        lock (_gate)
            return _armatureData.GetBones();
    }

    internal ArmatureData.BoneRecord GetBoneRecord(Bone handle)
    {
        lock (_gate)
            return _armatureData.GetBoneRecord(handle);
    }

    internal SkeletonMap.OffsetRecord GetMap(bool fromAnimation)
    {
        lock (_gate)
            return _armatureData.GetMap(fromAnimation);
    }

    internal BoneAppendResult AppendBone(BoneDefinition bone)
    {
        lock (_gate)
            return _armatureData.AppendBone(_pendingPhysics ?? _checkpoint, bone);
    }

    internal SkeletonEditResult SetReferencePose(AnimationReferencePoseEdit edit, ReferencePosePropagation propagation)
    {
        lock (_gate)
            return _armatureData.SetReferencePose(edit, propagation);
    }

    private SkeletonCandidate PrepareCandidate()
    {
        var source = _pendingPhysics ?? _checkpoint;
        var candidate = _armatureData.PrepareCandidate(source);
        SkeletonAssetProfile.Validate(candidate, out var binding);
        if (ReferenceEquals(source, candidate))
            return new SkeletonCandidate(candidate, _ragdollData, _physicsData);

        var ragdoll = BuildRagdoll(candidate, binding);
        var physics = BuildPhysics(candidate, binding, ragdoll);
        return new SkeletonCandidate(candidate, ragdoll, physics);
    }

    private RagdollData? BuildRagdoll(PackFile pack, SkeletonAssetBinding binding) => binding.Ragdoll is { } source
        ? new RagdollData(pack, _owner, source, binding.RagdollSkeleton!, _ragdollData)
        : null;

    private PhysicsDataState? BuildPhysics(PackFile pack, SkeletonAssetBinding binding, RagdollData? ragdoll) =>
        ragdoll is not null ? new PhysicsDataState(_owner, pack, binding.Ragdoll!, ragdoll, _physicsData) : null;

    private void AdvanceCheckpoint(SkeletonCandidate candidate)
    {
        _checkpoint = candidate.Pack;
        _ragdollData = candidate.Ragdoll;
        _physicsData = candidate.Physics;
        _pendingPhysics = null;
        _armatureData.ClearPendingEdits();
    }

    internal TResult EditPhysics<TNative, TResult>(PhysicsData owner, Func<PhysicsEditContext, TNative> apply,
        Func<PhysicsDataState, TNative, SkeletonEditResult, TResult> finish)
    {
        lock (_gate)
        {
            var current = GetPhysicsData();
            if (!ReferenceEquals(current.Handle, owner))
                throw new InvalidOperationException("The physics data is no longer available.");

            var edit = new PhysicsEditContext(_pendingPhysics ?? _checkpoint, current);
            var value = apply(edit);
            var definitions = SkeletonAssetProfile.Validate(edit.Pack, out var binding);
            edit.Pack.InitializeObjectIds();
            var ragdoll = BuildRagdoll(edit.Pack, binding);
            var physics = BuildPhysics(edit.Pack, binding, ragdoll)!;
            var result = finish(physics, value, edit.GetResult(physics, definitions));
            _ragdollData = ragdoll;
            _physicsData = physics;
            _pendingPhysics = edit.Pack;
            return result;
        }
    }

    internal SkeletonEditResult EditPhysics(PhysicsData owner, Action<PhysicsEditContext> apply) =>
        EditPhysics(owner, context => { apply(context); return true; }, static (_, _, result) => result);
}
