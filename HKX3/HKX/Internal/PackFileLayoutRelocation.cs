using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Maps original byte positions to surviving binary records and payload allocations.
internal static class PackFileLayoutRelocation
{
    private readonly record struct RegionKey(Guid Owner, string? Slot);
    private readonly record struct Region(RegionKey Key, string ClassName, uint Start, int Length, bool IsArray, int Depth)
    {
        internal long End => (long)Start + Length;
        internal (int Length, int Priority, int Depth) Priority => (Length, Key.Slot is null ? 0 : 1, -Depth);
    }

    /// \brief Relocates preservation bytes whose most specific owner and byte index still identify a matching region.
    /// \details The writer verifies each result against the emitted field kind and modeled byte before replaying it.
    internal static PreservedPackFileByte[] MapPreservedBytes(PackFileBinaryLayout original, PackFileBinaryLayout emitted,
        IReadOnlyList<PreservedPackFileByte> source)
    {
        if (source.Count == 0)
            return [];

        var sourceRegions = new RegionLookup(GetRegions(original));
        var emittedRegions = GetRegions(emitted).ToArray();
        var emittedByKey = emittedRegions.ToDictionary(region => region.Key);
        var moved = new List<(PreservedPackFileByte Byte, RegionKey Owner)>();

        foreach (var preserved in source.OrderBy(value => value.Offset))
        {
            if (sourceRegions.Find(preserved.Offset) is not { } from ||
                !emittedByKey.TryGetValue(from.Key, out var to) || from.ClassName != to.ClassName || from.IsArray != to.IsArray)
                continue;
            // A resized body or primitive array can change which field or element occupies an index.
            if ((from.Key.Slot is null || from.IsArray) && from.Length != to.Length)
                continue;

            long index = preserved.Offset - (long)from.Start;
            long offset = to.Start + index;
            if (index < to.Length && offset <= int.MaxValue)
                moved.Add((preserved with { Offset = (int)offset }, from.Key));
        }

        // An enclosing array or record may now contain a different inline object at the mapped byte.
        var targetRegions = new RegionLookup(emittedRegions);
        return moved.OrderBy(item => item.Byte.Offset)
            .Where(item => targetRegions.Find(item.Byte.Offset)?.Key == item.Owner)
            .Select(item => item.Byte).ToArray();
    }

    private static IEnumerable<Region> GetRegions(PackFileBinaryLayout layout)
    {
        var records = layout.Records.ToDictionary(record => ReadId(record.ObjectId));
        foreach (var (id, record) in records)
        {
            if (record.Length != 0)
            {
                int depth = record.Location.InlinePath.Count(character => character is '.' or '[');
                if (record.Location.InlinePath.Length != 0)
                    depth++;
                yield return new Region(new RegionKey(id, null), record.ClassName,
                    record.Location.Offset, record.Length, IsArray: false, depth);
            }
        }

        foreach (var allocation in layout.Allocations)
        {
            if (allocation.Offset is { } offset && allocation.Length != 0)
            {
                Guid owner = ReadId(allocation.ObjectId);
                yield return new Region(new RegionKey(owner, allocation.Slot), records[owner].ClassName,
                    offset, allocation.Length, allocation.Count.HasValue, Depth: 0);
            }
        }
    }

    private static Guid ReadId(string id) => PackFile.TryParseObjectId(id, out var uuid) ? uuid
        : throw new InvalidDataException($"Invalid object UUID '{id}' in HKX binary layout.");

    /// \brief Finds the innermost region for byte offsets visited in increasing order.
    private sealed class RegionLookup(IEnumerable<Region> regions)
    {
        private readonly Region[] _ordered = regions.OrderBy(region => region.Start).ToArray();
        private readonly PriorityQueue<Region, (int Length, int Priority, int Depth)> _active = new();
        private int _next;

        internal Region? Find(int offset)
        {
            while (_next < _ordered.Length && _ordered[_next].Start <= offset)
            {
                var region = _ordered[_next++];
                _active.Enqueue(region, region.Priority);
            }

            while (_active.TryPeek(out var region, out _))
            {
                if (offset < region.End)
                    return region;
                _active.Dequeue();
            }
            return null;
        }
    }
}
