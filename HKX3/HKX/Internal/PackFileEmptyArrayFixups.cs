using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Rebuilds present-empty array pointers when growth changes the binary layout.
internal static class PackFileEmptyArrayFixups
{
    /// \brief Preserves the presence of each surviving empty array by owner UUID and codec slot.
    /// \details Empty arrays have no payload. Point to their own aligned pointer slot so that the
    /// fixup stays non-null and in bounds without depending on the previous destination.
    internal static void Rebuild(PackFileLayout? layout, PackFileBinaryLayout original, PackFileBinaryLayout emitted,
        List<LocalFixup> fixups)
    {
        if (layout?.EmptyArrayFixups is not { Length: > 0 } emptyArrays)
            return;

        var savedFixups = emptyArrays.ToDictionary(fixup => fixup.Source, fixup => fixup.Destination);
        var originalClasses = original.Records.ToDictionary(record => record.ObjectId, record => record.ClassName,
            StringComparer.OrdinalIgnoreCase);
        var emittedClasses = emitted.Records.ToDictionary(record => record.ObjectId, record => record.ClassName,
            StringComparer.OrdinalIgnoreCase);
        var originalSlots = new HashSet<(Guid Owner, string Slot)>();
        foreach (var allocation in original.Allocations)
        {
            if (allocation.Count == 0 && allocation.Offset is uint offset &&
                savedFixups.TryGetValue(allocation.Source, out uint savedOffset) && savedOffset == offset &&
                emittedClasses.TryGetValue(allocation.ObjectId, out string? emittedClass) &&
                emittedClass == originalClasses[allocation.ObjectId])
                originalSlots.Add(Key(allocation));
        }

        foreach (var allocation in emitted.Allocations)
        {
            if (allocation.Count == 0 && originalSlots.Contains(Key(allocation)))
                fixups.Add(new LocalFixup { Src = allocation.Source, Dst = allocation.Source });
        }

        static (Guid Owner, string Slot) Key(PackFileBinaryLayout.Allocation allocation) =>
            PackFile.TryParseObjectId(allocation.ObjectId, out var owner) ? (owner, allocation.Slot)
                : throw new InvalidDataException($"Invalid HKX allocation owner UUID '{allocation.ObjectId}'.");
    }
}
