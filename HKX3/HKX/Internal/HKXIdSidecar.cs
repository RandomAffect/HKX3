using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HKX3;

internal static class HKXIdSidecar
{
    private const int FingerprintRuleVersion = 3;
    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private sealed record Entry([property: JsonRequired] uint Offset,
        [property: JsonRequired] uint DefinitionOffset,
        [property: JsonRequired] string InlinePath,
        [property: JsonRequired] string Id,
        [property: JsonRequired] string Fingerprint);

    private sealed record Document(int Version,
        [property: JsonPropertyName("hkxSha256")] string? HKXSha256, Entry[]? Objects);

    /// \brief Holds a decoded packfile and the object UUIDs and fingerprints of its binary snapshot.
    internal sealed record Snapshot(PackFile Pack, string Hash,
        IReadOnlyDictionary<PackFileObjectLocation, (IHavokObject Object, string Id, string Fingerprint)> Objects);

    /// \brief Hashes and parses a private snapshot, validating the supplied sidecar before restoring IDs.
    internal static Snapshot ReadSnapshot(Stream input, Stream? sidecar,
        string? hkxPath, string? sidecarPath, bool captureBinaryLayout = false)
    {
        using var snapshot = new MemoryStream();
        input.CopyTo(snapshot);
        string hash = HashSnapshot(snapshot);
        return sidecar is null ? CreateSnapshot(snapshot, hash, captureBinaryLayout)
            : ReadValidatedSnapshot(snapshot, hash, sidecar, hkxPath, sidecarPath, captureBinaryLayout);
    }

    /// \brief Hashes an owned snapshot in full and rewinds it for parsing.
    private static string HashSnapshot(Stream snapshot)
    {
        snapshot.Position = 0;
        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(snapshot, digest);
        snapshot.Position = 0;
        return Convert.ToHexStringLower(digest);
    }

    /// \brief Allocates provisional UUIDs for fingerprinting a snapshot without a previous sidecar.
    private static Snapshot CreateSnapshot(Stream snapshot, string hash, bool captureBinaryLayout)
    {
        var assignedIds = new HashSet<Guid>();
        var pack = new PackFileDeserializer().DeserializeWithFingerprints(new BinaryReaderEx(snapshot),
            _ => PackFile.ReserveObjectId(assignedIds), out var objects, captureBinaryLayout);
        RestoreIds(pack, objects);
        return new Snapshot(pack, hash, objects);
    }

    /// \brief Restores IDs only after the complete sidecar matches the current fingerprint rules and snapshot.
    private static Snapshot ReadValidatedSnapshot(Stream snapshot, string hash, Stream input, string? hkxPath,
        string? sidecarPath, bool captureBinaryLayout)
    {
        Document document;
        try
        {
            using var json = JsonDocument.Parse(input);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw Stale("The sidecar JSON must contain an object.");
            if (!root.TryGetProperty("version", out var storedVersion))
                throw Stale($"The fingerprint-rule version is missing. Required version is {FingerprintRuleVersion}.");
            if (storedVersion.ValueKind != JsonValueKind.Number || !storedVersion.TryGetInt32(out int version) || version != FingerprintRuleVersion)
                throw Stale($"Stored fingerprint-rule version is {storedVersion.GetRawText()}. Required version is {FingerprintRuleVersion}.");

            document = root.Deserialize<Document>(s_json)!;
        }
        catch (JsonException ex)
        {
            throw Stale($"Invalid sidecar JSON. {ex.Message}", ex);
        }

        if (!IsDigest(document.HKXSha256))
            throw Stale("The whole-file HKX SHA-256 is missing or invalid.");
        if (!string.Equals(document.HKXSha256, hash, StringComparison.OrdinalIgnoreCase))
            throw Stale("The whole-file HKX SHA-256 does not match the current binary snapshot.");

        if (document.Objects is null)
            throw Stale("The object entries are missing.");
        var entries = new Dictionary<PackFileObjectLocation, Entry>(document.Objects.Length);
        var ids = new HashSet<Guid>();
        foreach (var entry in document.Objects)
        {
            if (entry is null)
                throw Stale("An object entry is null.");
            if (entry.InlinePath is null)
                throw Stale($"The object entry at __data__ offset 0x{entry.Offset:X} has an invalid inline path.");
            var location = new PackFileObjectLocation(entry.DefinitionOffset, entry.InlinePath, entry.Offset);
            if (!IsDigest(entry.Fingerprint) || !PackFile.TryParseObjectId(entry.Id, out Guid uuid))
                throw Stale($"The object entry at {DescribeLocation(location)} has an invalid SHA-256 or UUID.");
            if (!entries.TryAdd(location, entry))
                throw Stale($"The object locator at {DescribeLocation(location)} appears more than once.");
            if (!ids.Add(uuid))
                throw Stale($"Duplicate UUID '{entry.Id}' in the object entries.");
        }

        var pack = new PackFileDeserializer().DeserializeWithFingerprints(new BinaryReaderEx(snapshot), GetId, out var objects,
            captureBinaryLayout);
        if (entries.Count != objects.Count)
            throw Stale($"The sidecar has {entries.Count} object entries, but the binary snapshot has {objects.Count} objects.");
        foreach (var (location, value) in objects)
            if (!string.Equals(entries[location].Fingerprint, value.Fingerprint, StringComparison.OrdinalIgnoreCase))
                throw Stale($"The object SHA-256 does not match the record at {DescribeLocation(location)}.");

        RestoreIds(pack, objects);
        return new Snapshot(pack, hash, objects);

        string GetId(PackFileObjectLocation location) => entries.TryGetValue(location, out var entry)
            ? entry.Id : throw Stale($"No object entry matches the record at {DescribeLocation(location)}.");

        InvalidDataException Stale(string detail, Exception? cause = null)
        {
            string sidecar = sidecarPath is null ? "" : $" '{sidecarPath}'";
            string hkx = hkxPath is null ? "" : $" for HKX '{hkxPath}'";
            return new InvalidDataException($"The HKX ID sidecar{sidecar} is stale{hkx}. {detail} " +
                "Request a new sidecar with hkx-id-sidecar.", cause);
        }
    }

    private static bool IsDigest(string? value) => value is { Length: 64 }
        && value.All(Uri.IsHexDigit);

    private static string DescribeLocation(PackFileObjectLocation location) =>
        $"__data__ offset 0x{location.Offset:X} (definition offset 0x{location.DefinitionOffset:X}, inline path '{location.InlinePath}')";

    /// \brief Installs provisional UUIDs after all checks on the decoded snapshot have completed.
    private static void RestoreIds(PackFile pack,
        IReadOnlyDictionary<PackFileObjectLocation, (IHavokObject Object, string Id, string Fingerprint)> objects)
    {
        foreach (var (obj, id, _) in objects.Values)
            pack.SetObjectId(obj, id);
        pack.BindCapturedBinaryLayout();
    }

    internal static void Write(Snapshot snapshot, Stream output) => Write(output, snapshot.Hash, snapshot.Objects);

    /// \brief Fingerprints the exact emitted snapshot and uses the original objects to supply the UUIDs.
    /// \details When requested, binds the layout from this same reread to the emitted UUIDs.
    internal static PackFile WriteEmittedSnapshot(Stream binary,
        IReadOnlyDictionary<PackFileObjectLocation, string> writtenIds, Stream output, bool captureBinaryLayout = false)
    {
        string hash = HashSnapshot(binary);
        var pack = new PackFileDeserializer().DeserializeWithFingerprints(new BinaryReaderEx(binary), GetId, out var objects,
            captureBinaryLayout);
        if (writtenIds.Count != objects.Count)
            throw new InvalidDataException($"The emitted HKX has {objects.Count} objects, but its UUID map has {writtenIds.Count} entries.");
        if (captureBinaryLayout)
            RestoreIds(pack, objects);
        Write(output, hash, objects);
        return pack;

        string GetId(PackFileObjectLocation location) => writtenIds.TryGetValue(location, out var id)
            ? id : throw new InvalidDataException($"The emitted HKX object at {DescribeLocation(location)} has no source UUID.");
    }

    private static void Write(Stream output, string hash,
        IReadOnlyDictionary<PackFileObjectLocation, (IHavokObject Object, string Id, string Fingerprint)> objects)
    {
        var entries = objects.Select(entry => new Entry(entry.Key.Offset, entry.Key.DefinitionOffset, entry.Key.InlinePath,
            entry.Value.Id, entry.Value.Fingerprint)).OrderBy(entry => entry.Offset).ThenBy(entry => entry.DefinitionOffset)
            .ThenBy(entry => entry.InlinePath, StringComparer.Ordinal).ToArray();
        JsonSerializer.Serialize(output, new Document(FingerprintRuleVersion, hash, entries), s_json);
    }
}
