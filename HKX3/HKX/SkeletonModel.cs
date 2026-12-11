using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace HKX3;

/// \brief Owns an open Skyrim SE skeleton and its private in-memory HKX checkpoint.
public sealed class SkeletonModel
{
    private enum ReadMode { ReadOnly, BinaryImport, Import, Linked }

    private readonly record struct SkeletonCandidate(PackFile Pack, RagdollData? Ragdoll, PhysicsDataState? Physics);
    private readonly record struct PersistedSnapshot(string Sha256,
        (PackFileLayout? Layout, PackFileBinaryLayout BinaryLayout)? Binary = null);

    private readonly object _gate = new();
    private readonly WeakReference<SkeletonModel> _owner;
    private PackFile _checkpoint;
    private ArmatureData _armatureData;
    private RagdollData? _ragdollData;
    private PhysicsDataState? _physicsData;
    private PackFile? _pendingPhysics;
    private string _persistedSnapshotSha256;

    private SkeletonModel(PackFile source, SkeletonAssetBinding binding, string sha256)
    {
        _checkpoint = source;
        _persistedSnapshotSha256 = sha256;
        _owner = new WeakReference<SkeletonModel>(this);
        RootObjectId = source.GetAssignedObjectId(source.Root);
        _ragdollData = BuildRagdoll(source, binding);
        _physicsData = BuildPhysics(source, binding, _ragdollData);
        _armatureData = new ArmatureData(source, _owner, binding, _ragdollData);
        Armature = new Armature(_owner);
    }

    /// \brief The model-local UUID of the serialized packfile root.
    public string RootObjectId { get; }

    /// \brief Lowercase hexadecimal SHA-256 of the exact HKX or XML bytes last accepted from or published to disk.
    /// \details In-memory edits and checkpoint operations retain this digest. A paired save adopts it when both files are published.
    public string PersistedSnapshotSha256
    {
        get
        {
            lock (_gate)
                return _persistedSnapshotSha256;
        }
    }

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

    /// \brief Checks the current skeleton and physics revision, including staged edits.
    /// \details The report is detached. The operation neither commits edits nor writes an asset.
    public RagdollConsistencyReport CheckRagdollConsistency()
    {
        lock (_gate)
            return RagdollConsistency.Check(_armatureData.PrepareCandidate(_pendingPhysics ?? _checkpoint));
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

    /// \brief Opens a binary Skyrim SE skeleton and creates its adjacent .ids.json if absent.
    /// \details The HKX is never rewritten. An existing sidecar must match the accepted snapshot and is left unchanged.
    /// \throws InvalidDataException If the input is not binary HKX, violates the skeleton profile, or has a stale sidecar.
    /// \throws UnauthorizedAccessException If file permissions prevent reading the input or creating a required sidecar.
    /// \throws HKXUnsupportedFormatException If the binary format or layout is unsupported.
    public static SkeletonModel ReadBinarySkeletonWithSidecar(string pathname) =>
        ReadSkeleton(pathname, out _, out _, ReadMode.BinaryImport);

    /// \brief Opens a Skyrim SE skeleton for import from HKX binary or HKX3 XML, detected by content.
    /// \details Binary input restores a valid adjacent sidecar or creates one from the accepted snapshot.
    /// XML input supplies its object UUIDs directly. Both formats retain the input file unchanged.
    /// \throws InvalidDataException If the asset violates the skeleton profile or a binary sidecar is stale.
    /// \throws FormatException If the XML packfile has invalid object UUIDs or fields.
    /// \throws UnauthorizedAccessException If file permissions prevent reading the input or creating a required sidecar.
    /// \throws HKXUnsupportedFormatException If the input uses an unsupported HKX format or layout.
    public static SkeletonModel ReadSkeletonForImport(string pathname) =>
        ReadSkeleton(pathname, out _, out _, ReadMode.Import);

    /// \brief Opens a skeleton and returns the decoded packfile and bindings used by the read-only dump.
    internal static SkeletonModel ReadSkeleton(string pathname, out PackFile pack, out SkeletonAssetBinding binding) =>
        ReadSkeleton(pathname, out pack, out binding, ReadMode.ReadOnly);

    /// \brief Opens the existing linked skeleton and requires a matching UUID sidecar for binary input.
    /// \details The model is read without creating or replacing either file.
    internal static SkeletonModel ReadLinkedSkeleton(string pathname, out bool binary) =>
        ReadSkeleton(pathname, out _, out _, ReadMode.Linked, out binary);

    private static SkeletonModel ReadSkeleton(string pathname, out PackFile pack, out SkeletonAssetBinding binding,
        ReadMode mode) => ReadSkeleton(pathname, out pack, out binding, mode, out _);

    private static SkeletonModel ReadSkeleton(string pathname, out PackFile pack, out SkeletonAssetBinding binding,
        ReadMode mode, out bool binary)
    {
        using var input = File.OpenRead(pathname);
        using var snapshot = new MemoryStream();
        input.CopyTo(snapshot);
        string hash = Util.HashSnapshot(snapshot);
        binary = HKXHeader.HasHavokBinarySignature(snapshot);
        if (binary)
        {
            string sidecarPath = input.Name + ".ids.json";
            using var sidecar = Util.OpenOptionalSidecar(sidecarPath);
            if (sidecar is not null)
                pack = HKXIdSidecar.ReadValidatedSnapshot(snapshot, hash, sidecar, input.Name, sidecarPath, captureBinaryLayout: true).Pack;
            else if (mode == ReadMode.Linked)
                throw new FileNotFoundException($"The linked binary skeleton requires its UUID sidecar '{sidecarPath}'.", sidecarPath);
            else if (mode is ReadMode.Import or ReadMode.BinaryImport)
                return ReadAndCreateBinarySidecar(snapshot, hash, input.Name, sidecarPath, out pack, out binding);
            else
                pack = Util.ReadHKXWithLayout(snapshot);
        }
        else
        {
            if (mode == ReadMode.BinaryImport)
                throw new InvalidDataException($"'{pathname}' is not a binary Skyrim SE HKX packfile.");

            try
            {
                pack = Util.ReadXML(snapshot, HKXHeader.SkyrimSE(), input.Name);
            }
            catch (XmlException ex)
            {
                throw new InvalidDataException($"'{pathname}' is not readable HKX XML.", ex);
            }
        }

        return CreateModel(pack, hash, out binding);
    }

    /// \brief Publishes IDs for a validated model, or reopens the same snapshot with a concurrently published sidecar.
    private static SkeletonModel ReadAndCreateBinarySidecar(Stream snapshot, string hash, string pathname, string sidecarPath,
        out PackFile pack, out SkeletonAssetBinding binding)
    {
        var identified = HKXIdSidecar.CreateSnapshot(snapshot, hash, captureBinaryLayout: true);
        pack = identified.Pack;
        var model = CreateModel(pack, hash, out binding);
        try
        {
            if (Util.TryCreateFileAtomically(sidecarPath, output => HKXIdSidecar.Write(identified, output)))
                return model;
        }
        catch (UnauthorizedAccessException error)
        {
            throw new UnauthorizedAccessException($"Could not prepare the required UUID sidecar '{sidecarPath}'. "
                + "Import a copy of the HKX from a writable directory or provide a matching sidecar beside the source.", error);
        }

        using var published = File.OpenRead(sidecarPath);
        snapshot.Position = 0;
        pack = HKXIdSidecar.ReadValidatedSnapshot(snapshot, hash, published, pathname, sidecarPath, captureBinaryLayout: true).Pack;
        return CreateModel(pack, hash, out binding);
    }

    private static SkeletonModel CreateModel(PackFile pack, string hash, out SkeletonAssetBinding binding)
    {
        SkeletonAssetProfile.Validate(pack, out binding);
        pack.InitializeObjectIds();
        return new SkeletonModel(pack, binding, hash);
    }

    /// \brief Saves XML or binary HKX and advances the checkpoint after publishing the file.
    /// \details Binary saves adopt the published layout and leave any adjacent UUID sidecar in place.
    /// \param pathname Destination with a case-insensitive .hkx or .xml extension.
    /// \param model The open skeleton to save.
    /// \throws ArgumentException If the destination extension is unsupported.
    /// \throws InvalidDataException If the snapshot fails validation.
    public static void WriteSkeleton(string pathname, SkeletonModel model) =>
        WriteSkeleton(pathname, model, writeSidecar: false);

    /// \brief Saves a validated skeleton snapshot, optionally publishing a matching binary UUID sidecar.
    /// \param pathname Destination with a case-insensitive .hkx or .xml extension.
    /// \param model The open skeleton to save.
    /// \param writeSidecar Whether to replace the adjacent .ids.json file with one derived from the staged binary.
    /// \details The checkpoint and persisted digest advance once the requested output is published. Binary saves
    /// adopt the layout of the validated stage at that point. On recoverable paired publication failure, the prior output and
    /// checkpoint are retained and edits remain pending.
    /// \throws ArgumentException If the extension is unsupported, a sidecar is requested for XML, or the outputs alias.
    /// \throws InvalidDataException If the snapshot fails validation.
    public static void WriteSkeleton(string pathname, SkeletonModel model, bool writeSidecar)
    {
        ArgumentNullException.ThrowIfNull(model);
        string destination = Path.GetFullPath(pathname);
        string extension = Path.GetExtension(destination);
        bool binary = extension.Equals(".hkx", StringComparison.OrdinalIgnoreCase);
        if (!binary && !extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The skeleton destination must have a .hkx or .xml extension.", nameof(pathname));
        if (writeSidecar && !binary)
            throw new ArgumentException("A UUID sidecar can only be written for a binary .hkx destination.", nameof(writeSidecar));

        string? sidecar = writeSidecar ? destination + ".ids.json" : null;
        if (sidecar is not null && Util.FilePathsAlias(destination, sidecar))
            throw new ArgumentException($"The HKX destination '{destination}' and its sidecar '{sidecar}' must use different files.", nameof(pathname));

        lock (model._gate)
        {
            var candidate = model.PrepareCandidate();
            if (sidecar is not null)
            {
                model.WriteWithSidecar(candidate, destination, sidecar);
                return;
            }

            var persisted = Util.WriteFileAtomically(destination, output =>
            {
                if (binary)
                {
                    var (hash, layout) = Util.WriteStagedHKXWithLayout(candidate.Pack, output);
                    return new PersistedSnapshot(hash, layout);
                }
                Util.WriteXML(candidate.Pack, output);
                return new PersistedSnapshot(Util.HashSnapshot(output));
            });
            model.AdvanceCheckpoint(candidate, persisted);
        }
    }

    private void WriteWithSidecar(SkeletonCandidate candidate, string destination, string sidecar)
    {
        string directory = Path.GetDirectoryName(destination)!;
        string? hkxStage = null;
        string? sidecarStage = null;
        PersistedSnapshot? persisted = null;
        bool published = false;
        try
        {
            using (FileStream hkxOutput = CreateStage(directory))
            {
                hkxStage = hkxOutput.Name;
                using FileStream sidecarOutput = CreateStage(directory);
                sidecarStage = sidecarOutput.Name;
                var (hash, layout) = Util.WriteStagedHKXWithLayout(candidate.Pack, hkxOutput, sidecarOutput);
                persisted = new PersistedSnapshot(hash, layout);
                hkxOutput.Flush(flushToDisk: true);
                sidecarOutput.Flush(flushToDisk: true);
            }

            Util.PublishStagedHKX(hkxStage, destination, sidecarStage, sidecar, out published);
        }
        catch (Exception error)
        {
            if (!published)
                RemoveFailedStages(hkxStage, sidecarStage, error);
            throw;
        }
        finally
        {
            if (published)
                AdvanceCheckpoint(candidate, persisted);
        }
    }

    private static FileStream CreateStage(string directory) => new(Path.Combine(directory, Path.GetRandomFileName()),
        FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);

    private static void RemoveFailedStages(string? hkxStage, string? sidecarStage, Exception failure)
    {
        var failures = new List<Exception> { failure };
        foreach (string? stage in new[] { hkxStage, sidecarStage })
        {
            if (stage is null)
                continue;
            try
            {
                File.Delete(stage);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                failures.Add(new IOException($"Could not remove staging file '{stage}'. {error.Message}", error));
            }
        }

        if (failures.Count > 1)
            throw new IOException(string.Join(" ", failures.ConvertAll(error => error.Message)), new AggregateException(failures));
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

    /// \brief Classifies the current edits against the binary baseline, including any in-memory commits.
    internal PackFileLayoutChange ClassifyBinaryLayout()
    {
        lock (_gate)
            return PrepareCandidate().Pack.ClassifyBinaryLayout();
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

    private void AdvanceCheckpoint(SkeletonCandidate candidate, PersistedSnapshot? persisted = null)
    {
        if (persisted is { } snapshot)
        {
            if (snapshot.Binary is { } binary)
                candidate.Pack.AdoptBinaryLayout(binary.Layout, binary.BinaryLayout);
            _persistedSnapshotSha256 = snapshot.Sha256;
        }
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
