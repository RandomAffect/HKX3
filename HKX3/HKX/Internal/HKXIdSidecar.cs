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
        [property: JsonRequired] string Fingerprint)
    {
        [JsonRequired]
        public string Id { get; set; } = "";
    }

    private sealed record Document(JsonElement Version,
        [property: JsonPropertyName("hkxSha256")] string? HKXSha256, Entry[]? Objects);

    /// \brief Keeps binary definitions available until the current sidecar operation finishes.
    internal sealed record Snapshot(PackFile Pack, string Hash,
        IReadOnlyList<(uint Offset, IHavokObject Object, string Fingerprint)> Definitions);

    /// \brief Hashes and parses a private snapshot, validating the supplied sidecar before restoring IDs.
    internal static Snapshot ReadSnapshot(Stream input, Stream? sidecar,
        string? hkxPath, string? sidecarPath)
    {
        using var snapshot = new MemoryStream();
        input.CopyTo(snapshot);
        string hash = HashSnapshot(snapshot);
        return sidecar is null ? ParseSnapshot(snapshot, hash) : ReadValidatedSnapshot(snapshot, hash, sidecar, hkxPath, sidecarPath);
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

    private static Snapshot ParseSnapshot(Stream snapshot, string hash)
    {
        var pack = new PackFileDeserializer().Deserialize(new BinaryReaderEx(snapshot), captureObjectFingerprints: true, out var definitions);
        return new Snapshot(pack, hash, definitions!);
    }

    /// \brief Restores IDs only after the complete sidecar matches the current fingerprint rules and snapshot.
    private static Snapshot ReadValidatedSnapshot(Stream snapshot, string hash, Stream input, string? hkxPath, string? sidecarPath)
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
        var parsed = ParseSnapshot(snapshot, hash);
        var definitions = parsed.Definitions;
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
            parsed.Pack.SetObjectId(value, offsets[offset].Id);
        return parsed;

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

    internal static void Write(Snapshot snapshot, Stream output)
    {
        var entries = snapshot.Definitions.Select(entry =>
            new Entry(entry.Offset, entry.Fingerprint) { Id = snapshot.Pack.GetObjectId(entry.Object) }).ToArray();
        Write(output, snapshot.Hash, entries);
    }

    /// \brief Fingerprints the exact emitted snapshot and uses the original objects to supply the UUIDs.
    internal static void WriteEmittedSnapshot(Stream binary, PackFile pack, PackFileSerializer.WrittenDefinitions written, Stream output)
    {
        string hash = HashSnapshot(binary);
        var entries = new Entry[written.Order.Count];
        PackFileDeserializer.ReadEmittedFingerprints(new BinaryReaderEx(binary), written,
            (index, offset, digest) => entries[index] = new Entry(offset, digest));
        for (int index = 0; index < entries.Length; index++)
            entries[index].Id = pack.GetObjectId(written.Order[index]);
        Write(output, hash, entries);
    }

    private static void Write(Stream output, string hash, Entry[] entries) =>
        JsonSerializer.Serialize(output, new Document(JsonSerializer.SerializeToElement(FingerprintRuleVersion), hash, entries), s_json);
}
