using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace HKX3;

internal enum PackFileByteKind { Padding, Boolean, String }

internal readonly record struct PreservedPackFileByte(int Offset, PackFileByteKind Kind, byte Value)
{
    /// \brief Canonical byte for a true hkBool.
    internal const byte CanonicalTrue = 1;

    /// \brief Encoded replacement for an unrepresentable ASCII field byte.
    internal const byte AsciiReplacement = (byte)'?';

    /// \brief Indicates whether a field byte can be reproduced from the model without layout metadata.
    internal static bool IsRepresentable(PackFileByteKind kind, byte value) => kind switch
    {
        PackFileByteKind.Padding => value == 0,
        PackFileByteKind.Boolean => value <= CanonicalTrue,
        PackFileByteKind.String => value <= 0x7F && (value >= 0x20 || value is 0x09 or 0x0A or 0x0D),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal byte EncodedValue => Kind switch
    {
        PackFileByteKind.Padding => 0,
        PackFileByteKind.Boolean => CanonicalTrue,
        PackFileByteKind.String => AsciiReplacement,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind))
    };
}

/// \brief Original lengths of section padding where they differ from the writer's default.
internal readonly record struct PackFileSectionPadding(int? Data, int? LocalFixups, int? GlobalFixups,
    int? VirtualFixups, int? Exports, int? Imports);

/// \brief End of reserved string storage beyond the ordinary payload alignment.
internal readonly record struct PackFileStringStorage(uint Source, uint Destination, uint End)
{
    internal static long AlignedEnd(long end, int alignment) => end + (alignment - end % alignment) % alignment;
}

/// \brief Source layout details that are absent from the Havok object model.
internal sealed class PackFileLayout
{
    internal uint[]? LocalFixupOrder { get; init; }
    internal uint[]? GlobalFixupOrder { get; init; }
    internal uint[]? VirtualFixupOrder { get; init; }
    internal string? DataLayoutHash { get; init; }
    internal (int Section, int Offset)? RootClassReference { get; init; }
    internal PreservedPackFileByte[]? PreservedBytes { get; init; }
    internal PackFileSectionPadding[]? SectionPadding { get; init; }
    internal (uint Source, uint Destination)[]? EmptyArrayFixups { get; init; }
    internal PackFileStringStorage[]? StringStorage { get; init; }

    internal static PackFileLayout? Capture(HKXHeader header, HKXSection classNames, HKXSection types, HKXSection data,
        IReadOnlyDictionary<int, PreservedPackFileByte> bytes, IReadOnlyCollection<uint> stringOffsets,
        IReadOnlyDictionary<uint, uint> emptyArrayFixups, PackFileStringStorage[]? stringStorage)
    {
        bool hasEmptyArrayFixups = emptyArrayFixups.Count != 0;
        var local = hasEmptyArrayFixups
            ? data.LocalFixups.Select(fixup => fixup.Src).ToArray()
            : CaptureSourceOrder(data.LocalFixups, fixup => fixup.Dst, fixup => fixup.Src);
        var global = CaptureSourceOrder(data.GlobalFixups, fixup => fixup.Src, fixup => fixup.Src);
        var virtualOrder = CaptureSourceOrder(data.VirtualFixups, fixup => fixup.Src, fixup => fixup.Src);
        var root = data._virtualMap[(uint)header.ContentsSectionOffset];
        bool inconsistentRootClass = header.ContentsClassNameSectionIndex != root.DstSectionIndex
            || header.ContentsClassNameSectionOffset != root.Dst;
        bool hasSectionPadding = classNames.Padding != default || types.Padding != default || data.Padding != default;
        if (local is null && global is null && virtualOrder is null && !inconsistentRootClass
            && bytes.Count == 0 && !hasSectionPadding && stringStorage is null)
            return null;

        var storedStrings = bytes.Values.Any(value => value.Kind == PackFileByteKind.String) ? stringOffsets : null;
        return new PackFileLayout
        {
            LocalFixupOrder = local,
            GlobalFixupOrder = global,
            VirtualFixupOrder = virtualOrder,
            DataLayoutHash = inconsistentRootClass || bytes.Count != 0 || hasEmptyArrayFixups
                ? GetDataLayoutHash(header, classNames.SectionData, data, data.SectionData.Length & ~15, storedStrings) : null,
            RootClassReference = inconsistentRootClass
                ? (header.ContentsClassNameSectionIndex, header.ContentsClassNameSectionOffset) : null,
            PreservedBytes = bytes.Count == 0 ? null : bytes.Values.OrderBy(value => value.Offset).ToArray(),
            SectionPadding = hasSectionPadding ? [classNames.Padding, types.Padding, data.Padding] : null,
            EmptyArrayFixups = hasEmptyArrayFixups
                ? emptyArrayFixups.OrderBy(fixup => fixup.Key).Select(fixup => (fixup.Key, fixup.Value)).ToArray() : null,
            StringStorage = stringStorage,
        };
    }

    private static uint[]? CaptureSourceOrder<T>(List<T> fixups, Func<T, uint> sortKey, Func<T, uint> source)
    {
        for (int i = 1; i < fixups.Count; i++)
            if (sortKey(fixups[i - 1]) > sortKey(fixups[i]))
                return fixups.Select(source).ToArray();
        return null;
    }

    /// \brief Identifies physical field locations independently of table order and modeled payload values.
    internal static string GetDataLayoutHash(HKXHeader header, ReadOnlySpan<byte> classNameData, HKXSection data,
        int dataLength, IReadOnlyCollection<uint>? stringOffsets)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(header.Endian);
        Append(header.PointerSize);
        Append(header.PaddingOption);
        Append((uint)header.FileVersion);
        Append((uint)header.ContentsSectionOffset);
        Append(((uint)dataLength + 15) & ~15u);
        var classRecords = classNameData.TrimEnd((byte)0xFF);
        Append((uint)classRecords.Length);
        hash.AppendData(classRecords);

        Append((uint)data.LocalFixups.Count);
        foreach (var fixup in data.LocalFixups.OrderBy(fixup => fixup.Src))
        {
            Append(fixup.Src);
            Append(fixup.Dst);
        }
        Append((uint)data.GlobalFixups.Count);
        foreach (var fixup in data.GlobalFixups.OrderBy(fixup => fixup.Src))
            Append(fixup.Src);
        Append((uint)data.VirtualFixups.Count);
        foreach (var fixup in data.VirtualFixups.OrderBy(fixup => fixup.Src))
        {
            Append(fixup.Src);
            Append(fixup.DstSectionIndex);
            Append(fixup.Dst);
        }
        if (stringOffsets is not null)
        {
            Append((uint)stringOffsets.Count);
            foreach (uint offset in stringOffsets.Order())
                Append(offset);
        }

        return Convert.ToHexString(hash.GetHashAndReset());

        void Append(uint value)
        {
            Span<byte> bytes = stackalloc byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            hash.AppendData(bytes);
        }
    }
}
