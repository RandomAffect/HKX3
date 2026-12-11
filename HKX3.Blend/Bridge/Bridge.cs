using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HKX3.Blend;

/// \brief In-process native entry points for the Blender extension's managed reader.
public static partial class Bridge
{
    private record Snapshot(int SchemaVersion, string SourcePath, string RootObjectId, string PersistedSnapshotSha256,
        ArmatureSnapshot Armature, RagdollSnapshot? Ragdoll,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GroundBounds? GroundBounds,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GroundWarning,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? ColliderWarnings);

    private record ArmatureSnapshot(string ObjectId, string? Name, string?[] FloatSlots, float[] ReferenceFloats,
        BoneSnapshot[] Bones);

    private record BoneSnapshot(string ObjectId, string? ParentObjectId, string? Name, bool LockTranslation,
        float[] TranslationMetres, float[] RotationXyzw, float[] Scale);

    private record RagdollSnapshot(string ObjectId, string SkeletonObjectId, string? Name, RagdollBoneSnapshot[] Bones,
        string[] BodyObjectIds, MapSnapshot[] Maps, DisplayCollider[] Colliders, PhysicsSnapshot? Physics);

    private record RagdollBoneSnapshot(string ObjectId, string? ParentObjectId, string? Name, bool LockTranslation,
        float[] TranslationMetres, float[] RotationXyzw, float[] Scale, string? BodyObjectId);

    private record MapSnapshot(string ObjectId, bool FromAnimation, int MappingType, bool KeepUnmappedLocal,
        string[] UnmappedBoneObjectIds, TransformSnapshot ExtractedMotionMapping, SimpleMappingSnapshot[] SimpleMappings,
        ChainMappingSnapshot[] ChainMappings);

    private record SimpleMappingSnapshot(string SourceBoneObjectId, string DestinationBoneObjectId, TransformSnapshot Offset);

    private record ChainMappingSnapshot(string SourceStartBoneObjectId, string SourceEndBoneObjectId,
        string DestinationStartBoneObjectId, string DestinationEndBoneObjectId, TransformSnapshot StartOffset,
        TransformSnapshot EndOffset);

    private record TransformSnapshot(float[] TranslationMetres, float[] RotationXyzw, float[] Scale);

    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    /// \brief Loads the packaged HKX3 library and returns the same status and error format as the readers.
    [UnmanagedCallersOnly]
    public static unsafe int Initialize(nint* response, int* responseLength)
    {
        if (response == null || responseLength == null)
            return 2;

        *response = 0;
        *responseLength = 0;
        try
        {
            var context = AssemblyLoadContext.GetLoadContext(typeof(Bridge).Assembly)!;
            context.LoadFromAssemblyName(new AssemblyName("HKX3"));
            return 0;
        }
        catch (Exception ex)
        {
            return WriteError(ex, response, responseLength);
        }
    }

    /// \brief Opens a binary snapshot from a UTF-8 path and returns owned UTF-8 JSON.
    /// \details Returns 0 for a skeleton snapshot, 1 for an error message, or 2 when no response can be returned.
    /// The native caller releases the response with FreeResponse.
    [UnmanagedCallersOnly]
    public static unsafe int ReadBinarySkeleton(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadPathResponse(utf8Path, pathLength, response, responseLength, "A binary HKX pathname is required.",
            static pathname => ReadSnapshot(pathname, binaryOnly: true));

    /// \brief Opens binary HKX or HKX3 XML by content and returns owned UTF-8 JSON.
    /// \details Creates a missing binary UUID sidecar. XML retains UUIDs from the document.
    /// The status and response contract matches ReadBinarySkeleton.
    [UnmanagedCallersOnly]
    public static unsafe int ReadSkeleton(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadPathResponse(utf8Path, pathLength, response, responseLength, "An HKX pathname is required.",
            static pathname => ReadSnapshot(pathname, binaryOnly: false));

    /// \brief Opens either skeleton encoding and includes the optional ground footprint or its diagnostic.
    /// \details Shares import and sidecar behavior with ReadSkeleton.
    [UnmanagedCallersOnly]
    public static unsafe int ReadSkeletonWithGround(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadPathResponse(utf8Path, pathLength, response, responseLength, "An HKX pathname is required.",
            static pathname => ReadSnapshot(pathname, binaryOnly: false, includeGround: true));

    /// \brief Reopens the linked skeleton read-only and returns the detached ragdoll physics for simulation.
    /// \details The status and response contract matches ReadBinarySkeleton.
    [UnmanagedCallersOnly]
    public static unsafe int ReadRagdollPreview(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadPathResponse(utf8Path, pathLength, response, responseLength, "An HKX pathname is required.", ReadPreviewSnapshot);

    private static unsafe int ReadPathResponse<T>(nint utf8Path, int pathLength, nint* response, int* responseLength,
        string missingPath, Func<string, T> read) => ReadResponse(utf8Path, pathLength, response, responseLength,
            missingPath, text => read(Path.GetFullPath(text)));

    private static unsafe int ReadResponse<T>(nint utf8Value, int valueLength, nint* response, int* responseLength,
        string missingValue, Func<string, T> read)
    {
        if (response == null || responseLength == null)
            return 2;

        *response = 0;
        *responseLength = 0;
        try
        {
            if (utf8Value == 0 || valueLength <= 0)
                throw new ArgumentException(missingValue);

            string value = StrictUtf8.GetString(new ReadOnlySpan<byte>((void*)utf8Value, valueLength));
            var snapshot = read(value);
            WriteResponse(JsonSerializer.SerializeToUtf8Bytes(snapshot, JsonOptions), response, responseLength);
            return 0;
        }
        catch (Exception ex)
        {
            return WriteError(ex, response, responseLength);
        }
    }

    /// \brief Releases a response allocated by the bridge.
    [UnmanagedCallersOnly]
    public static void FreeResponse(nint response) => Marshal.FreeHGlobal(response);

    private static Snapshot ReadSnapshot(string pathname, bool binaryOnly, bool includeGround = false)
    {
        var model = binaryOnly ? SkeletonModel.ReadBinarySkeletonWithSidecar(pathname)
            : SkeletonModel.ReadSkeletonForImport(pathname);
        var armature = model.Armature;
        var ragdoll = armature.Ragdoll;
        var referencePose = ragdoll?.ValidateReferenceBodyPlacement();
        var animation = new ArmatureSnapshot(armature.ObjectId, armature.Name, armature.FloatSlots.ToArray(),
            armature.ReferenceFloats.ToArray(), armature.Bones.Select(ReadBone).ToArray());
        var (colliders, colliderIssues) = ReadDisplayColliders(ragdoll);
        var physical = ragdoll is null ? null : new RagdollSnapshot(ragdoll.ObjectId, ragdoll.SkeletonObjectId,
            ragdoll.Name, ragdoll.Bones.Select(ReadRagdollBone).ToArray(), ragdoll.Bodies.Select(body => body.ObjectId).ToArray(),
            new[] { armature.AnimationToRagdoll, armature.RagdollToAnimation }.OfType<SkeletonMap>().Select(ReadMap).ToArray(),
            colliders, ReadAuthoredPhysics(model));
        var (groundBounds, groundWarning) = includeGround ? ReadGroundBounds(referencePose, colliders, colliderIssues) : (null, null);
        var colliderWarnings = colliderIssues.Length == 0 ? null : Array.ConvertAll(colliderIssues,
            issue => $"Collider display skipped for {issue.Subject}. {issue.Detail}");
        var snapshot = new Snapshot(2, pathname, model.RootObjectId, model.PersistedSnapshotSha256, animation, physical,
            groundBounds, groundWarning, colliderWarnings);
        // The skeleton handles keep only weak references to their model.
        GC.KeepAlive(model);
        return snapshot;
    }

    private static BoneSnapshot ReadBone(Bone bone)
    {
        var pose = ReadTransform(bone.GetReferenceLocalTransform());
        return new BoneSnapshot(bone.ObjectId, bone.Parent?.ObjectId, bone.Name, bone.LockTranslation,
            pose.TranslationMetres, pose.RotationXyzw, pose.Scale);
    }

    private static RagdollBoneSnapshot ReadRagdollBone(RagdollBone bone)
    {
        var pose = ReadTransform(bone.GetReferenceLocalTransform());
        return new RagdollBoneSnapshot(bone.ObjectId, bone.Parent?.ObjectId, bone.Name, bone.LockTranslation,
            pose.TranslationMetres, pose.RotationXyzw, pose.Scale, bone.Body?.ObjectId);
    }

    private static MapSnapshot ReadMap(SkeletonMap map)
    {
        try
        {
            return new MapSnapshot(map.ObjectId, map.FromAnimation, map.MappingType, map.KeepUnmappedLocal,
                map.UnmappedBones.Select(ReadMapBoneId).ToArray(), ReadTransform(map.ExtractedMotionMapping),
                map.SimpleMappings.Select(mapping => new SimpleMappingSnapshot(ReadMapBoneId(mapping.Source),
                    ReadMapBoneId(mapping.Destination), ReadTransform(mapping.Offset))).ToArray(),
                map.ChainMappings.Select(mapping => new ChainMappingSnapshot(ReadMapBoneId(mapping.SourceStart),
                    ReadMapBoneId(mapping.SourceEnd), ReadMapBoneId(mapping.DestinationStart), ReadMapBoneId(mapping.DestinationEnd),
                    ReadTransform(mapping.Offsets.Start), ReadTransform(mapping.Offsets.End))).ToArray());
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"Skeleton map '{map.ObjectId}' has an invalid transform. {error.Message}", error);
        }
    }

    private static string ReadMapBoneId(SkeletonMapBone bone) => bone.AnimationBone?.ObjectId ?? bone.RagdollBone!.ObjectId;

    private static TransformSnapshot ReadTransform(BoneTransform pose) => new(
        [pose.TranslationMetres.X, pose.TranslationMetres.Y, pose.TranslationMetres.Z],
        [pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W],
        [pose.Scale.X, pose.Scale.Y, pose.Scale.Z]);

    private static unsafe void WriteResponse(byte[] payload, nint* response, int* responseLength)
    {
        nint buffer = Marshal.AllocHGlobal(payload.Length);
        try
        {
            Marshal.Copy(payload, 0, buffer, payload.Length);
        }
        catch
        {
            Marshal.FreeHGlobal(buffer);
            throw;
        }

        *response = buffer;
        *responseLength = payload.Length;
    }

    private static unsafe int WriteError(Exception exception, nint* response, int* responseLength)
    {
        try
        {
            var error = new { error = exception.Message, details = exception.ToString() };
            WriteResponse(JsonSerializer.SerializeToUtf8Bytes(error), response, responseLength);
            return 1;
        }
        catch (Exception)
        {
            return 2;
        }
    }
}
