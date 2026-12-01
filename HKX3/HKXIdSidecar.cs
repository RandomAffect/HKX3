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
    private const int FingerprintRuleVersion = 2;
    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private sealed record Entry([property: JsonRequired] uint Offset,
        [property: JsonRequired] string Fingerprint, [property: JsonRequired] string Id);

    private sealed record Document(JsonElement Version,
        [property: JsonPropertyName("hkxSha256")] string? HKXSha256, Entry[]? Objects);

    /// \brief Hashes and parses a private snapshot, validating the supplied sidecar before restoring IDs.
    internal static (PackFile Pack, string Hash) ReadSnapshot(Stream input, Stream? sidecar,
        string? hkxPath, string? sidecarPath)
    {
        using var snapshot = new MemoryStream();
        input.CopyTo(snapshot);
        return ReadBufferedSnapshot(snapshot, sidecar, hkxPath, sidecarPath);
    }

    /// \brief Hashes and parses a buffer owned by the current operation from its beginning.
    internal static (PackFile Pack, string Hash) ReadBufferedSnapshot(MemoryStream snapshot, Stream? sidecar = null,
        string? hkxPath = null, string? sidecarPath = null)
    {
        snapshot.Position = 0;
        string hash = Convert.ToHexString(SHA256.HashData(snapshot)).ToLowerInvariant();
        var pack = sidecar is null ? ParseSnapshot(snapshot) : ReadValidatedSnapshot(snapshot, hash, sidecar, hkxPath, sidecarPath);
        return (pack, hash);
    }

    private static PackFile ParseSnapshot(MemoryStream snapshot)
    {
        snapshot.Position = 0;
        return new PackFileDeserializer().Deserialize(new BinaryReaderEx(snapshot),
            ignoreNonFatalError: false, captureObjectFingerprints: true);
    }

    /// \brief Restores IDs only after the complete sidecar matches the current fingerprint rules and snapshot.
    private static PackFile ReadValidatedSnapshot(MemoryStream snapshot, string hash, Stream input, string? hkxPath, string? sidecarPath)
    {
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(input, s_json);
        }
        catch (JsonException ex)
        {
            throw Stale($"Invalid sidecar JSON. {ex.Message}", ex);
        }

        if (document is null)
            throw Stale("The sidecar JSON must contain an object.");
        var storedVersion = document.Version;
        if (storedVersion.ValueKind == JsonValueKind.Undefined)
            throw Stale($"The fingerprint-rule version is missing. Required version is {FingerprintRuleVersion}.");
        if (storedVersion.ValueKind != JsonValueKind.Number || !storedVersion.TryGetInt32(out int version) || version != FingerprintRuleVersion)
            throw Stale($"Stored fingerprint-rule version is {storedVersion.GetRawText()}. Required version is {FingerprintRuleVersion}.");
        if (!IsDigest(document.HKXSha256))
            throw Stale("The whole-file HKX SHA-256 is missing or invalid.");
        if (!string.Equals(document.HKXSha256, hash, StringComparison.OrdinalIgnoreCase))
            throw Stale("The whole-file HKX SHA-256 does not match the current binary snapshot.");

        if (document.Objects is null)
            throw Stale("The object entries are missing.");
        var pack = ParseSnapshot(snapshot);
        var definitions = pack.BinaryDefinitions!;
        if (document.Objects.Length != definitions.Count)
            throw Stale($"The sidecar has {document.Objects.Length} object entries, but the binary snapshot has {definitions.Count} definitions.");
        var offsets = new Dictionary<uint, Entry>();
        var ids = new HashSet<Guid>();
        foreach (var entry in document.Objects)
        {
            if (entry is null)
                throw Stale("An object entry is null.");
            if (!IsDigest(entry.Fingerprint) || !PackFile.TryParseObjectId(entry.Id, out Guid uuid))
                throw Stale($"The object entry at __data__ offset 0x{entry.Offset:X} has an invalid SHA-256 or UUID.");
            if (!offsets.TryAdd(entry.Offset, entry))
                throw Stale($"The __data__ offset 0x{entry.Offset:X} appears more than once.");
            if (!ids.Add(uuid))
                throw Stale($"Duplicate UUID '{entry.Id}' in the object entries.");
        }

        foreach (var (offset, _, fingerprint) in definitions)
        {
            if (!offsets.TryGetValue(offset, out var entry))
                throw Stale($"No object entry matches the definition at __data__ offset 0x{offset:X}.");
            if (!string.Equals(entry.Fingerprint, fingerprint, StringComparison.OrdinalIgnoreCase))
                throw Stale($"The object SHA-256 does not match the definition at __data__ offset 0x{offset:X}.");
        }

        foreach (var (offset, value, _) in definitions)
            pack.SetObjectId(value, offsets[offset].Id);
        return pack;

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

    internal static void Write(PackFile pack, string hash, Stream output)
    {
        var entries = pack.BinaryDefinitions!.Select(entry =>
            new Entry(entry.Offset, entry.Fingerprint, pack.GetObjectId(entry.Object))).ToArray();
        JsonSerializer.Serialize(output, new Document(JsonSerializer.SerializeToElement(FingerprintRuleVersion), hash, entries), s_json);
    }
}
