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
public static class Bridge
{
    private record Snapshot(int SchemaVersion, string SourcePath, string RootObjectId, string PersistedSnapshotSha256,
        ArmatureSnapshot Armature);

    private record ArmatureSnapshot(string ObjectId, string? Name, string?[] FloatSlots, float[] ReferenceFloats,
        BoneSnapshot[] Bones);

    private record BoneSnapshot(string ObjectId, string? ParentObjectId, string? Name, bool LockTranslation,
        float[] TranslationMetres, float[] RotationXyzw, float[] Scale);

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
    /// \details Returns 0 for an animation snapshot, 1 for an error message, or 2 when no response can be returned.
    /// The native caller releases the response with FreeResponse.
    [UnmanagedCallersOnly]
    public static unsafe int ReadBinarySkeleton(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadSkeletonCore(utf8Path, pathLength, response, responseLength, binaryOnly: true);

    /// \brief Opens binary HKX or HKX3 XML by content and returns owned UTF-8 JSON.
    /// \details Creates a missing binary UUID sidecar. XML retains UUIDs from the document.
    /// The status and response contract matches ReadBinarySkeleton.
    [UnmanagedCallersOnly]
    public static unsafe int ReadSkeleton(nint utf8Path, int pathLength, nint* response, int* responseLength) =>
        ReadSkeletonCore(utf8Path, pathLength, response, responseLength, binaryOnly: false);

    private static unsafe int ReadSkeletonCore(nint utf8Path, int pathLength, nint* response, int* responseLength,
        bool binaryOnly)
    {
        if (response == null || responseLength == null)
            return 2;

        *response = 0;
        *responseLength = 0;
        try
        {
            if (utf8Path == 0 || pathLength <= 0)
                throw new ArgumentException(binaryOnly ? "A binary HKX pathname is required." : "An HKX pathname is required.");

            string pathname = StrictUtf8.GetString(new ReadOnlySpan<byte>((void*)utf8Path, pathLength));
            var snapshot = ReadSnapshot(Path.GetFullPath(pathname), binaryOnly);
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

    private static Snapshot ReadSnapshot(string pathname, bool binaryOnly)
    {
        var model = binaryOnly ? SkeletonModel.ReadBinarySkeletonWithSidecar(pathname)
            : SkeletonModel.ReadSkeletonForImport(pathname);
        var armature = model.Armature;
        var animation = new ArmatureSnapshot(armature.ObjectId, armature.Name, armature.FloatSlots.ToArray(),
            armature.ReferenceFloats.ToArray(), armature.Bones.Select(ReadBone).ToArray());
        var snapshot = new Snapshot(1, pathname, model.RootObjectId, model.PersistedSnapshotSha256, animation);
        // The armature and bone handles keep only weak references to their model.
        GC.KeepAlive(model);
        return snapshot;
    }

    private static BoneSnapshot ReadBone(Bone bone)
    {
        var pose = bone.GetReferenceLocalTransform();
        return new BoneSnapshot(bone.ObjectId, bone.Parent?.ObjectId, bone.Name, bone.LockTranslation,
            [pose.TranslationMetres.X, pose.TranslationMetres.Y, pose.TranslationMetres.Z],
            [pose.Rotation.X, pose.Rotation.Y, pose.Rotation.Z, pose.Rotation.W],
            [pose.Scale.X, pose.Scale.Y, pose.Scale.Z]);
    }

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
