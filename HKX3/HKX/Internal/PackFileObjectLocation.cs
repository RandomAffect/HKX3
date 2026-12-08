using System.Globalization;

namespace HKX3;

/// \brief Locates one object occurrence within a particular binary packfile snapshot.
/// \details Both offsets are relative to __data__. A standalone record has an empty inline path.
/// Inline records have a field and array-index path from that standalone definition, which
/// distinguishes records whose codecs start at the same byte. Locations can change when the packfile is rewritten.
internal readonly record struct PackFileObjectLocation(uint DefinitionOffset, string InlinePath, uint Offset)
{
    /// \brief Appends a model field name and an optional zero-based array index to an inline path.
    internal static string AppendInlinePath(string parent, string fieldName, int? index)
    {
        string field = index is int slot ? $"{fieldName}[{slot.ToString(CultureInfo.InvariantCulture)}]" : fieldName;
        return parent.Length == 0 ? field : $"{parent}/{field}";
    }
}
