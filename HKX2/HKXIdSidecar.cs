using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HKX2;

internal static class HKXIdSidecar
{
    private const int Version = 1;
    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private sealed record Entry([property: JsonRequired] uint Offset,
        [property: JsonRequired] string Fingerprint, [property: JsonRequired] string Id);

    private sealed record Document([property: JsonRequired] int Version,
        [property: JsonRequired, JsonPropertyName("hkxSha256")] string HKXSha256,
        [property: JsonRequired] Entry[] Objects);

    /// \brief Parses and hashes the same snapshot of the HKX bytes.
    internal static (PackFile Pack, string Hash) ReadSnapshot(Stream input)
    {
        if (input is MemoryStream memory && memory.Position == 0)
            return ReadBufferedSnapshot(memory);

        using var snapshot = new MemoryStream();
        input.CopyTo(snapshot);
        snapshot.Position = 0;
        return ReadBufferedSnapshot(snapshot);
    }

    private static (PackFile Pack, string Hash) ReadBufferedSnapshot(MemoryStream snapshot)
    {
        string hash = Convert.ToHexString(SHA256.HashData(snapshot)).ToLowerInvariant();
        snapshot.Position = 0;
        var pack = new PackFileDeserializer().Deserialize(new BinaryReaderEx(snapshot),
            ignoreNonFatalError: false, captureObjectFingerprints: true);
        return (pack, hash);
    }

    /// \brief Restores IDs by offset and fingerprint, then by unique remaining fingerprints.
    internal static void Apply(PackFile pack, string hash, Stream input)
    {
        var (previous, byOffset) = Read(input);
        var definitions = pack.BinaryDefinitions!;
        if (previous.HKXSha256 == hash)
        {
            if (byOffset.Count != definitions.Count)
                throw new InvalidDataException("The HKX ID sidecar has the wrong definition count for this snapshot.");

            foreach (var (offset, value, fingerprint) in definitions)
            {
                if (!byOffset.TryGetValue(offset, out var entry) || entry.Fingerprint != fingerprint)
                    throw new InvalidDataException($"The HKX ID sidecar does not match the definition at offset 0x{offset:X}.");
                pack.SetObjectId(value, entry.Id);
            }
        }
        else
        {
            var matchedOffsets = new HashSet<uint>();
            foreach (var (offset, value, fingerprint) in definitions)
            {
                if (byOffset.TryGetValue(offset, out var entry) && entry.Fingerprint == fingerprint)
                {
                    pack.SetObjectId(value, entry.Id);
                    matchedOffsets.Add(offset);
                }
            }

            var previousByFingerprint = previous.Objects.Where(entry => !matchedOffsets.Contains(entry.Offset))
                .ToLookup(entry => entry.Fingerprint, StringComparer.Ordinal);
            foreach (var group in definitions.Where(entry => !matchedOffsets.Contains(entry.Offset))
                .GroupBy(entry => entry.Fingerprint, StringComparer.Ordinal))
            {
                var matches = previousByFingerprint[group.Key];
                if (!matches.Any())
                    continue;

                if (matches.Count() != 1 || group.Count() != 1)
                    throw new InvalidDataException($"Ambiguous HKX ID match for fingerprint {group.Key}. " +
                        "The binary changed and multiple definitions share this fingerprint.");

                pack.SetObjectId(group.Single().Object, matches.Single().Id);
            }
        }

        pack.ReserveObjectIds(previous.Objects.Select(entry => entry.Id));
    }

    private static (Document Document, Dictionary<uint, Entry> Offsets) Read(Stream input)
    {
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(input, s_json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid HKX ID sidecar JSON.", ex);
        }

        if (document is null || document.Version != Version || !IsDigest(document.HKXSha256) || document.Objects is null)
            throw new InvalidDataException("Invalid HKX ID sidecar version or snapshot metadata.");

        var offsets = new Dictionary<uint, Entry>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in document.Objects)
        {
            if (entry is null || !IsDigest(entry.Fingerprint) || entry.Id is null || !PackFile.IsObjectId(entry.Id))
                throw new InvalidDataException("Invalid HKX ID sidecar definition entry.");
            if (!offsets.TryAdd(entry.Offset, entry) || !ids.Add(entry.Id))
                throw new InvalidDataException("Duplicate offset or URI in the HKX ID sidecar.");
        }

        return (document, offsets);
    }

    private static bool IsDigest(string? value) => value is { Length: 64 }
        && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    internal static void Write(PackFile pack, string hash, Stream output)
    {
        var entries = pack.BinaryDefinitions!.Select(entry =>
            new Entry(entry.Offset, entry.Fingerprint, pack.GetObjectId(entry.Object))).ToArray();
        JsonSerializer.Serialize(output, new Document(Version, hash, entries), s_json);
    }
}
