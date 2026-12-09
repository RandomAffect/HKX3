using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Describes the storage change relative to the last known binary layout.
internal enum PackFileLayoutChange { Unknown, FitsExistingStorage, AddsOrGrowsData, RestructuresData }

/// \brief A snapshot of UUID-bound record locations and payload extents, excluding alignment padding.
internal sealed class PackFileBinaryLayout(
    IReadOnlyList<PackFileBinaryLayout.Record> records, IReadOnlyList<PackFileBinaryLayout.Allocation> allocations)
{
    internal readonly record struct Record(string ObjectId, string ClassName, PackFileObjectLocation Location, int Length);
    internal readonly record struct Allocation(string ObjectId, string Slot, uint Source, uint? Offset, int Length, uint? Count);

    internal IReadOnlyList<Record> Records { get; } = records;
    internal IReadOnlyList<Allocation> Allocations { get; } = allocations;

    /// \brief Finds each string's encoded length and the upper bound set by the next addressed storage.
    internal IReadOnlyDictionary<(uint Source, uint Destination), (int Length, uint Next)> GetStringStorage()
    {
        var positions = Records.Select(record => record.Location.Offset)
            .Concat(Allocations.Where(slot => slot.Count != 0 && slot.Offset.HasValue).Select(slot => slot.Offset!.Value))
            .Distinct().Order().ToArray();
        var result = new Dictionary<(uint Source, uint Destination), (int Length, uint Next)>();
        foreach (var slot in Allocations)
        {
            if (slot.Count is not null || slot.Offset is not { } destination)
                continue;
            int next = Array.BinarySearch(positions, destination) + 1;
            uint limit = next < positions.Length ? positions[next] : (uint)Array.MaxLength;
            if (!result.TryAdd((slot.Source, destination), (slot.Length, limit)))
                throw new InvalidDataException($"Duplicate HKX string storage at __data__+0x{slot.Source:X}.");
        }
        return result;
    }

    /// \brief Compares encoded extents and record membership independently of aligned output size.
    internal PackFileLayoutChange Classify(PackFileBinaryLayout candidate)
    {
        var originalRecords = Records.ToDictionary(record => record.ObjectId, StringComparer.OrdinalIgnoreCase);
        bool restructure = Records.Count != candidate.Records.Count;
        var originalDefinitions = DefinitionsByOffset(Records);
        var candidateDefinitions = DefinitionsByOffset(candidate.Records);
        foreach (var record in candidate.Records)
        {
            if (!originalRecords.TryGetValue(record.ObjectId, out var original) || record.Length > original.Length)
                return PackFileLayoutChange.AddsOrGrowsData;
            restructure |= record.ClassName != original.ClassName || record.Location.InlinePath != original.Location.InlinePath ||
                !StringComparer.OrdinalIgnoreCase.Equals(originalDefinitions[original.Location.DefinitionOffset],
                    candidateDefinitions[record.Location.DefinitionOffset]);
        }
        restructure |= !originalDefinitions.OrderBy(entry => entry.Key).Select(entry => entry.Value)
            .SequenceEqual(candidateDefinitions.OrderBy(entry => entry.Key).Select(entry => entry.Value), StringComparer.OrdinalIgnoreCase);

        // Compare owner UUIDs case-insensitively while retaining the slot path's exact spelling.
        var originalAllocations = Allocations.ToDictionary(AllocationKey);
        restructure |= Allocations.Count != candidate.Allocations.Count;
        foreach (var allocation in candidate.Allocations)
        {
            if (!originalAllocations.TryGetValue(AllocationKey(allocation), out var original))
            {
                if (allocation.Length != 0 || allocation.Count > 0)
                    return PackFileLayoutChange.AddsOrGrowsData;
                restructure = true;
                continue;
            }
            if (allocation.Length > original.Length || allocation.Count > original.Count)
                return PackFileLayoutChange.AddsOrGrowsData;
            restructure |= allocation.Count != original.Count || (allocation.Length == 0) != (original.Length == 0);
        }

        return restructure ? PackFileLayoutChange.RestructuresData : PackFileLayoutChange.FitsExistingStorage;

        static Dictionary<uint, string> DefinitionsByOffset(IReadOnlyList<Record> records) => records
            .Where(record => record.Location.InlinePath.Length == 0)
            .ToDictionary(record => record.Location.DefinitionOffset, record => record.ObjectId);
    }

    /// \brief Checks the record and allocation offsets after a value-only edit.
    internal void VerifyStableLocations(PackFileBinaryLayout emitted)
    {
        var originals = Records.ToDictionary(record => record.ObjectId, StringComparer.OrdinalIgnoreCase);
        foreach (var record in emitted.Records)
        {
            var original = originals[record.ObjectId];
            if (record.Location.Offset != original.Location.Offset)
                throw new InvalidDataException($"This HKX value edit would move '{record.ClassName}' {record.ObjectId} " +
                    $"from __data__+0x{original.Location.Offset:X} to __data__+0x{record.Location.Offset:X}.");
        }

        var allocations = Allocations.ToDictionary(AllocationKey);
        foreach (var slot in emitted.Allocations)
        {
            var original = allocations[AllocationKey(slot)];
            // Preserved empty-array targets are restored after this check.
            if (slot.Source != original.Source || (slot.Count != 0 && slot.Offset != original.Offset))
                throw new InvalidDataException($"This HKX value edit would move storage for {slot.ObjectId} at slot '{slot.Slot}' " +
                    $"(original source __data__+0x{original.Source:X}).");
        }
    }

    private static (Guid Owner, string Slot) AllocationKey(Allocation allocation) =>
        PackFile.TryParseObjectId(allocation.ObjectId, out var owner) ? (owner, allocation.Slot)
            : throw new InvalidDataException($"Invalid HKX allocation owner UUID '{allocation.ObjectId}'.");
}

/// \brief Collects offsets and unpadded lengths during ordinary serialization without assigning object UUIDs.
internal sealed class PackFileLayoutCapture
{
    internal sealed record Record(IHavokObject Value, PackFileObjectLocation Location)
    {
        internal int Length { get; set; }
    }

    /// \brief Numbers payload slots in codec order within a record body or array payload.
    internal sealed class Scope(Record owner, string prefix)
    {
        private int _nextSlot;

        internal Slot ReserveSlot(uint source) => new(owner, source, $"{prefix}{_nextSlot++:X}");
    }

    internal readonly record struct Slot(Record Owner, uint Source, string Path)
    {
        internal Scope PayloadScope() => new(Owner, Path + "/");
    }

    private readonly List<Record> _records = [];
    private readonly List<(Slot Slot, uint? Offset, int Length, uint? Count)> _allocations = [];

    internal Scope? CurrentScope { get; set; }

    internal void Clear()
    {
        _records.Clear();
        _allocations.Clear();
        CurrentScope = null;
    }

    internal Record AddRecord(IHavokObject value, PackFileObjectLocation location)
    {
        var record = new Record(value, location);
        _records.Add(record);
        return record;
    }

    internal Slot GetSlot(uint source)
    {
        var scope = CurrentScope ?? throw new InvalidOperationException("A payload slot requires a binary record owner.");
        return scope.ReserveSlot(source);
    }

    internal void AddAllocation(Slot slot, uint? offset, int length, uint? count) =>
        _allocations.Add((slot, offset, length, count));

    /// \brief Binds captured positions to the model's UUIDs after any sidecar IDs have been installed.
    internal PackFileBinaryLayout Bind(PackFile pack)
    {
        var standalone = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
        var ids = new Dictionary<PackFileObjectLocation, string>(_records.Count);
        foreach (var record in _records.Where(record => record.Location.InlinePath.Length == 0))
        {
            standalone.Add(record.Value);
            ids.Add(record.Location, pack.GetSerializedObjectId(record.Value));
        }

        var inline = _records.Where(record => record.Location.InlinePath.Length != 0)
            .OrderBy(record => record.Location.DefinitionOffset).ThenBy(record => record.Location.InlinePath, StringComparer.Ordinal)
            .Select(record => (record.Location, record.Value));
        foreach (var (location, id) in pack.GetInlineObjectIds(inline, standalone.Contains))
            ids.Add(location, id);

        return new PackFileBinaryLayout(
            Array.AsReadOnly(_records.Select(record => new PackFileBinaryLayout.Record(ids[record.Location],
                record.Value.GetType().Name, record.Location, record.Length)).ToArray()),
            Array.AsReadOnly(_allocations.Select(allocation => new PackFileBinaryLayout.Allocation(
                ids[allocation.Slot.Owner.Location], allocation.Slot.Path, allocation.Slot.Source, allocation.Offset,
                allocation.Length, allocation.Count)).ToArray()));
    }
}
