using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace HKX2;

public class PackFile
{
    private static readonly ConcurrentDictionary<System.Type, (FieldInfo Field, bool IsPointer)[]> s_binaryMembers = new();

    public HKXHeader Header { get; }

    public IHavokObject Root { get; }

    private readonly List<IHavokObject> m_sortedObjects;
    private readonly Dictionary<IHavokObject, string> _objectIds = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> _assignedIds = new(StringComparer.Ordinal);

    internal IReadOnlyList<(uint Offset, IHavokObject Object, string Fingerprint)>? BinaryDefinitions { get; }

    internal static bool IsObjectId(string id) =>
        !id.Any(char.IsWhiteSpace) && Uri.IsWellFormedUriString(id, UriKind.Absolute);

    internal void SetObjectId(IHavokObject value, string id)
    {
        if (!IsObjectId(id))
            throw new InvalidDataException($"Invalid HKX object URI '{id}'.");
        if (_objectIds.TryGetValue(value, out string? existing) && existing == id)
            return;
        if (existing is not null || !_assignedIds.Add(id))
            throw new InvalidDataException($"Conflicting HKX object URI '{id}'.");
        _objectIds.Add(value, id);
    }

    internal void ReserveObjectIds(IEnumerable<string> ids) => _assignedIds.UnionWith(ids);

    internal string GetObjectId(IHavokObject value)
    {
        if (_objectIds.TryGetValue(value, out string? existing))
            return existing;

        string id;
        do
        {
            id = $"urn:uuid:{Guid.NewGuid():D}";
        } while (!_assignedIds.Add(id));

        _objectIds.Add(value, id);
        return id;
    }

    /// \brief Refreshes the read-only list of standalone binary object definitions.
    /// Existing objects retain their relative order. New objects are appended in depth-first order.
    public IReadOnlyList<IHavokObject> SortedObjects
    {
        get
        {
            var reachable = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
            var traversalOrder = CollectStandaloneObjects(reachable);

            m_sortedObjects.RemoveAll(obj => !reachable.Contains(obj));
            reachable.ExceptWith(m_sortedObjects);
            m_sortedObjects.AddRange(traversalOrder.Where(reachable.Contains));

            return m_sortedObjects.AsReadOnly();
        }
    }

    private List<IHavokObject> CollectStandaloneObjects(HashSet<IHavokObject> standalone)
    {
        var order = new List<IHavokObject>();
        var scanned = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
        Visit(Root, true);
        return order;

        void Visit(IHavokObject? obj, bool isStandalone)
        {
            if (obj is null) return;

            if (isStandalone && standalone.Add(obj))
                order.Add(obj);

            // A later pointer can promote an instance whose fields were already scanned inline.
            if (!scanned.Add(obj)) return;

            foreach (var (field, isPointer) in s_binaryMembers.GetOrAdd(obj.GetType(), GetBinaryMembers))
            {
                var value = field.GetValue(obj);
                if (value is IEnumerable<IHavokObject?> children)
                {
                    foreach (var child in children)
                        Visit(child, isPointer);
                }
                else
                {
                    Visit((IHavokObject?)value, isPointer);
                }
            }
        }
    }

    private static (FieldInfo Field, bool IsPointer)[] GetBinaryMembers(System.Type type)
    {
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var members = new List<(FieldInfo Field, bool IsPointer)>();
        for (System.Type? current = type; current is not null; current = current.BaseType)
        {
            var replacesBaseFields = false;
            foreach (var field in current.GetFields(fields))
            {
                var member = field.GetCustomAttribute<HkxBinaryMemberAttribute>();
                if (member is null || member.Kind == HkxBinaryMemberKind.Ignored) continue;

                members.Add((field, member.Kind == HkxBinaryMemberKind.Pointer));
                replacesBaseFields |= member.ReplacesBaseFields;
            }
            if (replacesBaseFields) break;
        }
        return members.ToArray();
    }
    
    public PackFile(HKXHeader header, IHavokObject root, Dictionary<uint, IHavokObject> deserializedObjects)
        : this(header, root, deserializedObjects, null)
    {
    }

    internal PackFile(HKXHeader header, IHavokObject root, Dictionary<uint, IHavokObject> deserializedObjects,
        Dictionary<uint, string>? fingerprints)
    {
        Header = header;

        Root = root;

        var ordered = deserializedObjects.OrderBy(entry => entry.Key);
        m_sortedObjects = ordered.Select(entry => entry.Value).ToList();
        if (fingerprints is not null)
            BinaryDefinitions = ordered.Select(entry => (entry.Key, entry.Value, fingerprints[entry.Key])).ToArray();
    }
}
