using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HKX3.Blend;

public static partial class Bridge
{
    private sealed record LinkedSkeleton(string SourcePath, string RootObjectId, string PersistedSnapshotSha256,
        string[] RigObjectIds, string[]? EditableObjectIds, string? PhysicsIdentitySha256);

    private sealed record SimulationRequest(LinkedSkeleton Link, PhysicsPatch[] Patches);

    private sealed record ExportRequest(LinkedSkeleton Link, PhysicsPatch[] Patches, string DestinationPath, bool WriteSidecar);

    private sealed record ExportResult(int SchemaVersion, string SourcePath, string PersistedSnapshotSha256, bool Resumable,
        PhysicsSnapshot? Physics);

    private static readonly JsonSerializerOptions RequestOptions = new()
    {
        AllowDuplicateProperties = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// \brief Reads authored physics for an existing Blender import without writing the source or sidecar.
    [UnmanagedCallersOnly]
    public static unsafe int ReadLinkedPhysics(nint request, int length, nint* response, int* responseLength) =>
        ReadResponse(request, length, response, responseLength, "A linked skeleton request is required.", static json =>
        {
            var model = OpenLinked(DecodeRequest<LinkedSkeleton>(json), out _, out var physics);
            GC.KeepAlive(model);
            return new { SchemaVersion = 1, Physics = physics };
        });

    /// \brief Reads the bodies and joints together from one verified model with staged edits applied.
    [UnmanagedCallersOnly]
    public static unsafe int ReadEditedRagdollSimulation(nint request, int length, nint* response, int* responseLength) =>
        ReadResponse(request, length, response, responseLength, "An edited simulation request is required.", static json =>
        {
            var input = DecodeRequest<SimulationRequest>(json);
            var model = OpenLinked(input.Link, out _, out _);
            ApplyLinkedPatches(model, input.Link, input.Patches);
            return ReadJoltSimulationSnapshot(model);
        });

    /// \brief Applies Blender physics edits to the verified linked model and publishes an explicit export.
    [UnmanagedCallersOnly]
    public static unsafe int ExportSkeleton(nint request, int length, nint* response, int* responseLength) =>
        ReadResponse(request, length, response, responseLength, "An HKX export request is required.",
            static json => ExportLinked(DecodeRequest<ExportRequest>(json)));

    private static ExportResult ExportLinked(ExportRequest request)
    {
        var model = OpenLinked(request.Link, out bool binarySource, out _);
        string destination = Path.GetFullPath(request.DestinationPath);
        string extension = Path.GetExtension(destination);
        bool binary = extension.Equals(".hkx", StringComparison.OrdinalIgnoreCase);
        bool resumable = !binary || request.WriteSidecar;
        if (!binary && !extension.Equals(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The export must have a .hkx or .xml extension.");
        CheckLinkedDestinations(request.Link.SourcePath, binarySource, destination, request.WriteSidecar, resumable);

        ApplyLinkedPatches(model, request.Link, request.Patches);
        SkeletonModel.WriteSkeleton(destination, model, request.WriteSidecar);
        string digest = model.PersistedSnapshotSha256;
        if (!resumable)
            return new ExportResult(1, destination, digest, false, null);

        try
        {
            var reopened = SkeletonModel.ReadLinkedSkeleton(destination, out _);
            var physics = VerifyLinked(reopened, request.Link with { PersistedSnapshotSha256 = digest });
            GC.KeepAlive(reopened);
            return new ExportResult(1, destination, digest, true, physics);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException
            or InvalidDataException or InvalidOperationException or NotSupportedException)
        {
            throw new IOException($"Published '{destination}', but could not verify it for adoption. {error.Message}", error);
        }
    }

    private static void CheckLinkedDestinations(string source, bool binarySource, string destination, bool writeSidecar,
        bool resumable)
    {
        string? sourceSidecar = binarySource ? source + ".ids.json" : null;
        if (sourceSidecar is not null && Util.FilePathsAlias(destination, sourceSidecar))
            throw new IOException("The HKX export would replace the linked UUID sidecar.");
        if (!resumable && Util.FilePathsAlias(destination, source))
            throw new IOException("A binary delivery export requires a destination separate from the linked HKX source.");
        if (writeSidecar && Util.FilePathsAlias(destination + ".ids.json", source))
            throw new IOException("The exported UUID sidecar would replace the linked HKX source.");
    }

    private static T DecodeRequest<T>(string json) where T : class =>
        JsonSerializer.Deserialize<T>(json, RequestOptions) ?? throw new InvalidDataException("The bridge request is empty.");

    private static SkeletonModel OpenLinked(LinkedSkeleton link, out bool binary, out PhysicsSnapshot? physics)
    {
        ArgumentNullException.ThrowIfNull(link);
        var model = SkeletonModel.ReadLinkedSkeleton(link.SourcePath, out binary);
        physics = VerifyLinked(model, link);
        return model;
    }

    private static PhysicsSnapshot? VerifyLinked(SkeletonModel model, LinkedSkeleton link)
    {
        if (!StringComparer.Ordinal.Equals(model.PersistedSnapshotSha256, link.PersistedSnapshotSha256))
            throw new InvalidDataException("The linked HKX digest changed since import or export. Reimport the source to continue.");
        if (!StringComparer.Ordinal.Equals(model.RootObjectId, link.RootObjectId))
            throw new InvalidDataException("The linked HKX root UUID does not match the Blender collection.");
        VerifyObjectIds(link.RigObjectIds, LinkedRigObjectIds(model), "rig", ordered: true);

        var physics = ReadAuthoredPhysics(model);
        if (link.EditableObjectIds is { } editableIds)
        {
            VerifyObjectIds(editableIds, physics?.Records.Where(record => record.Fields.Any(field => field.Editable))
                .Select(record => record.ObjectId) ?? [], "editable physics");
            if (!StringComparer.Ordinal.Equals(physics?.IdentitySha256, link.PhysicsIdentitySha256))
                throw new InvalidDataException("The linked HKX physics UUID bindings do not match the Blender collection.");
        }
        return physics;
    }

    /// \brief Identifies the ordered body bindings, joint instances and motor uses independently of edited values.
    private static string PhysicsIdentity(PhysicsSnapshot physics)
    {
        var bindings = new
        {
            Bodies = physics.Bodies.Select(body => new { body.ObjectId, body.BoneObjectId }),
            Joints = physics.Joints.Select(joint => new
            {
                joint.ObjectId, joint.DefinitionObjectId, joint.Variant, joint.BodyAObjectId, joint.BodyBObjectId,
                MotorSlots = joint.MotorSlots.Select(slot => new { slot.Index, slot.MotorObjectId, slot.ChainLinkIndex })
            }),
        };
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(bindings, JsonOptions)));
    }

    private static IEnumerable<string> LinkedRigObjectIds(SkeletonModel model)
    {
        var armature = model.Armature;
        yield return armature.ObjectId;
        foreach (var bone in armature.Bones)
            yield return bone.ObjectId;
        if (armature.Ragdoll is not { } ragdoll)
            yield break;
        yield return ragdoll.ObjectId;
        yield return ragdoll.SkeletonObjectId;
        foreach (var bone in ragdoll.Bones)
            yield return bone.ObjectId;
        foreach (var bodyId in ragdoll.Bodies.Select(body => body.ObjectId).Distinct(StringComparer.Ordinal))
            yield return bodyId;
    }

    private static void VerifyObjectIds(string[] expected, IEnumerable<string> actual, string role, bool ordered = false)
    {
        if (expected is null || expected.Any(id => id is null || !id.StartsWith("urn:uuid:", StringComparison.Ordinal)
                || !Guid.TryParseExact(id.AsSpan(9), "D", out _)))
            throw new InvalidDataException($"The Blender collection has missing or malformed {role} UUIDs.");
        var ids = new HashSet<string>(expected, StringComparer.Ordinal);
        if (ids.Count != expected.Length)
            throw new InvalidDataException($"The Blender collection has duplicate {role} UUIDs.");
        if (ordered ? !expected.SequenceEqual(actual, StringComparer.Ordinal) : !ids.SetEquals(actual))
            throw new InvalidDataException($"The linked HKX {role} UUIDs do not match the Blender collection.");
    }

    private static void ApplyLinkedPatches(SkeletonModel model, LinkedSkeleton link, PhysicsPatch[] patches)
    {
        ArgumentNullException.ThrowIfNull(patches);
        if (patches.Length == 0)
            return;
        if (link.EditableObjectIds is null)
            throw new InvalidDataException("Load the linked physics records before applying Blender edits.");
        ApplyAuthoredPhysicsEdits(model, patches);
    }
}
