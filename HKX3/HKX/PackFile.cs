using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace HKX3;

/// \brief A loaded HKX3 document for binary and XML packfile operations.
public class PackFile
{
    private const string ObjectIdPrefix = "urn:uuid:";
    private static readonly ConcurrentDictionary<System.Type, (FieldInfo Field, bool IsPointer)[]> s_binaryMembers = new();

    internal HKXHeader Header { get; }

    internal IHavokObject Root { get; }

    /// \brief Preserves source order when an object stays alive and is attached again.
    private readonly WeakReference<IHavokObject>[] _originalOrder;

    /// \brief Owns standalone definitions that were disconnected from the root on import.
    private readonly IHavokObject[] _importedDisconnected;

    private readonly ConditionalWeakTable<IHavokObject, string> _objectIds = new();

    private readonly ConditionalWeakTable<IHavokObject, Dictionary<int, string>> _inlineCopyIds = new();

    /// \brief Checks UUID uniqueness within this pack without holding its objects.
    private readonly HashSet<Guid> _assignedIds = new();

    /// \brief Shares UUID reservations, including pending and retired records, across skeleton edit stages.
    private HashSet<Guid>? _editIdReservations;

    internal PackFileLayout? Layout { get; private set; }

    internal PackFileBinaryLayout? BinaryLayout { get; set; }
    internal PackFileLayoutCapture? CapturedBinaryLayout { get; set; }

    /// \brief Adopts the verified layout of a published binary while preserving the model's object identities.
    internal void AdoptBinaryLayout(PackFileLayout? layout, PackFileBinaryLayout baseline)
    {
        Layout = layout;
        BinaryLayout = baseline;
    }

    /// \brief Keeps only UUID-bound layout data once the import's object IDs are available.
    internal void BindCapturedBinaryLayout()
    {
        if (CapturedBinaryLayout is not { } capture)
            return;
        BinaryLayout = capture.Bind(this);
        CapturedBinaryLayout = null;
    }

    /// \brief Measures the current graph against the last known binary layout without publishing it.
    internal PackFileLayoutChange ClassifyBinaryLayout() => BinaryLayout is { } layout
        ? layout.Classify(new PackFileSerializer().DescribeLayout(this)) : PackFileLayoutChange.Unknown;

    /// \brief Stages a private edit while preserving object IDs, aliases, ordering, and layout metadata.
    internal PackFile CloneForEdit()
    {
        using var stream = new MemoryStream();
        Util.WriteXML(this, stream);
        stream.Position = 0;
        var copy = Util.ReadXML(stream, Header);
        copy._editIdReservations = _editIdReservations;
        return copy;
    }

    /// \brief Parses a UUID URN without changing the spelling retained for XML output.
    internal static bool TryParseObjectId(string? id, out Guid uuid)
    {
        uuid = default;
        if (id is null || id.Length != ObjectIdPrefix.Length + 36
            || !id.StartsWith(ObjectIdPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var value = id.AsSpan(ObjectIdPrefix.Length);
        foreach (char character in value)
            if (character != '-' && !Uri.IsHexDigit(character))
                return false;

        return Guid.TryParseExact(value, "D", out uuid);
    }

    internal void SetObjectId(IHavokObject value, string id)
    {
        if (!TryParseObjectId(id, out var uuid))
            throw new InvalidDataException($"Invalid HKX object UUID '{id}'.");

        lock (_assignedIds)
        {
            if (_objectIds.TryGetValue(value, out string? existing) && existing == id)
                return;
            if (existing is not null || !_assignedIds.Add(uuid))
                throw new InvalidDataException($"Conflicting HKX object UUID '{id}'.");
            _objectIds.Add(value, id);
        }
    }

    internal string GetObjectId(IHavokObject value)
    {
        lock (_assignedIds)
        {
            if (_objectIds.TryGetValue(value, out string? existing))
                return existing;

            string id = ReserveNewObjectId();
            _objectIds.Add(value, id);
            return id;
        }
    }

    /// \brief Returns an existing UUID without adding to the registry.
    internal string GetAssignedObjectId(IHavokObject value) => _objectIds.TryGetValue(value, out string? id)
        ? id : throw new InvalidDataException($"HKX object '{value.GetType().Name}' has no assigned UUID.");

    /// \brief Uses existing UUIDs for skeletons and assigns missing ones for generic authored packs.
    internal string GetSerializedObjectId(IHavokObject value) => _editIdReservations is null
        ? GetObjectId(value) : GetAssignedObjectId(value);

    /// \brief Assigns inline UUIDs in standalone definition order and ordinal containment path order.
    /// \details XML and binary writers supply this same order so deferred binary array writes
    /// do not change which UUID a shared managed instance receives at each inline placement.
    internal IEnumerable<(T Target, string Id)> GetInlineObjectIds<T>(
        IEnumerable<(T Target, IHavokObject Object)> inlineObjects, Predicate<IHavokObject> isStandalone)
    {
        if (_editIdReservations is not null)
        {
            foreach (var (target, obj) in inlineObjects)
                yield return (target, GetAssignedObjectId(obj));
            yield break;
        }

        var occurrences = new Dictionary<IHavokObject, int>(ReferenceEqualityComparer.Instance);
        foreach (var (target, obj) in inlineObjects)
        {
            int occurrence = occurrences.GetValueOrDefault(obj);
            occurrences[obj] = occurrence + 1;
            string id = occurrence == 0 && !isStandalone(obj) ? GetObjectId(obj) : GetInlineCopyId(obj, occurrence);
            yield return (target, id);
        }
    }

    /// \brief Assigns a separate ID to an additional inline occurrence of a shared instance.
    private string GetInlineCopyId(IHavokObject value, int occurrence)
    {
        lock (_assignedIds)
        {
            var copies = _inlineCopyIds.GetOrCreateValue(value);
            if (!copies.TryGetValue(occurrence, out string? id))
            {
                id = ReserveObjectId(_assignedIds);
                copies.Add(occurrence, id);
            }

            return id;
        }
    }

    /// \brief Reserves a fresh UUID in a set to which the caller has exclusive access.
    internal static string ReserveObjectId(HashSet<Guid> assignedIds) => $"{ObjectIdPrefix}{ReserveUuid(assignedIds):D}";

    private static Guid ReserveUuid(HashSet<Guid> assignedIds)
    {
        Guid uuid;
        do
        {
            uuid = Guid.NewGuid();
        } while (!assignedIds.Add(uuid));

        return uuid;
    }

    private string ReserveNewObjectId()
    {
        if (_editIdReservations is not { } reservations)
            return ReserveObjectId(_assignedIds);

        Guid uuid;
        lock (reservations)
            uuid = ReserveUuid(reservations);
        _assignedIds.Add(uuid);
        return $"{ObjectIdPrefix}{uuid:D}";
    }

    /// \brief Assigns missing UUIDs before accepting an imported or newly edited skeleton graph.
    internal void InitializeObjectIds()
    {
        lock (_assignedIds)
            _editIdReservations ??= new HashSet<Guid>(_assignedIds);
        foreach (var obj in GetDistinctObjects())
            GetObjectId(obj);
    }

    /// \brief Copies current UUIDs and native class names, including private and disconnected records.
    internal List<HkxObjectIdentity> CopyObjectIdentities()
    {
        var objects = GetDistinctObjects();
        return objects.ConvertAll(obj => new HkxObjectIdentity(GetAssignedObjectId(obj), obj.GetType().Name));
    }

    private List<IHavokObject> GetDistinctObjects()
    {
        var objects = new List<IHavokObject>();
        CollectStandaloneObjects(new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance), _importedDisconnected,
            objects);
        return objects;
    }

    /// \brief Returns a read-only snapshot of standalone definitions reachable from the root or an imported disconnected definition.
    /// Definitions from the input retain their relative order. Other definitions follow in depth-first order.
    /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
    internal IReadOnlyList<IHavokObject> SortedObjects
    {
        get
        {
            var reachable = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
            var traversalOrder = CollectStandaloneObjects(reachable, _importedDisconnected);

            var sorted = new List<IHavokObject>(reachable.Count);
            foreach (var original in _originalOrder)
                if (original.TryGetTarget(out var obj) && reachable.Remove(obj))
                    sorted.Add(obj);
            sorted.AddRange(traversalOrder.Where(reachable.Contains));

            return sorted.AsReadOnly();
        }
    }

    /// \brief Returns the standalone definitions reachable from the document root.
    internal IReadOnlyList<IHavokObject> GetRootDefinitions() =>
        CollectStandaloneObjects(new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance), []).AsReadOnly();

    private List<IHavokObject> CollectStandaloneObjects(HashSet<IHavokObject> standalone,
        IEnumerable<IHavokObject> additionalRoots, List<IHavokObject>? distinctObjects = null)
    {
        var order = new List<IHavokObject>();
        var scanned = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);
        Visit(Root, true, 1);
        foreach (var definition in additionalRoots)
            Visit(definition, true, 1);
        return order;

        void Visit(IHavokObject? obj, bool isStandalone, int depth)
        {
            if (obj is null) return;

            if (distinctObjects is not null && scanned.Contains(obj) && !(isStandalone && standalone.Contains(obj)))
                throw new InvalidDataException($"HKX inline occurrence of '{obj.GetType().Name}' shares its managed record.");

            if (isStandalone && standalone.Add(obj))
                order.Add(obj);

            // A later pointer can promote an instance whose fields were already scanned inline.
            if (!scanned.Add(obj)) return;
            if (!HKXGraphDepth.CanEnter(depth))
            {
                string location = _objectIds.TryGetValue(obj, out var id) ? $"UUID '{id}'" : $"depth-first visit #{scanned.Count}";
                throw new HKXObjectDepthException(depth, $"'{obj.GetType().Name}' ({location})");
            }

            distinctObjects?.Add(obj);

            foreach (var (field, isPointer) in s_binaryMembers.GetOrAdd(obj.GetType(), GetBinaryMembers))
            {
                var value = field.GetValue(obj);
                if (value is IEnumerable<IHavokObject?> children)
                {
                    foreach (var child in children)
                        Visit(child, isPointer, depth + 1);
                }
                else
                {
                    Visit((IHavokObject?)value, isPointer, depth + 1);
                }
            }
        }
    }

    private static (FieldInfo Field, bool IsPointer)[] GetBinaryMembers(System.Type type)
    {
        var members = new List<(FieldInfo Field, bool IsPointer)>();
        foreach (var field in Util.EnumerateInstanceFields(type))
        {
            var member = field.GetCustomAttribute<HKXBinaryMemberAttribute>();
            if (member is null || member.Kind == HKXBinaryMemberKind.Ignored) continue;

            members.Add((field, member.Kind == HKXBinaryMemberKind.Pointer));
        }
        return members.ToArray();
    }

    /// \brief Collects typed pointers owned by a definition or its inline members.
    internal static IEnumerable<T> GetLinkedObjects<T>(IHavokObject definition) where T : class, IHavokObject
    {
        foreach (var (field, isPointer) in s_binaryMembers.GetOrAdd(definition.GetType(), GetBinaryMembers))
        {
            var value = field.GetValue(definition);
            if (value is IEnumerable<IHavokObject?> members)
            {
                foreach (var member in members)
                {
                    foreach (var link in Visit(member, isPointer))
                        yield return link;
                }
            }
            else
            {
                foreach (var link in Visit((IHavokObject?)value, isPointer))
                    yield return link;
            }
        }

        static IEnumerable<T> Visit(IHavokObject? member, bool isPointer)
        {
            if (isPointer)
            {
                if (member is T target)
                    yield return target;
            }
            else if (member is not null)
            {
                foreach (var link in GetLinkedObjects<T>(member))
                    yield return link;
            }
        }
    }

    internal PackFile(HKXHeader header, IHavokObject root, Dictionary<uint, IHavokObject> deserializedObjects)
        : this(header, root, deserializedObjects, null)
    {
    }

    internal PackFile(HKXHeader header, IHavokObject root, Dictionary<uint, IHavokObject> deserializedObjects,
        IEnumerable<IHavokObject>? importedDisconnected, PackFileLayout? layout = null)
    {
        Header = header;

        Root = root;
        Layout = layout;
        _importedDisconnected = importedDisconnected?.ToArray() ?? Array.Empty<IHavokObject>();

        _originalOrder = deserializedObjects.OrderBy(entry => entry.Key)
            .Select(entry => new WeakReference<IHavokObject>(entry.Value)).ToArray();

        if (layout is not null)
        {
            if (root is hkaSplineCompressedAnimation splineRoot)
                splineRoot.SetSourcePack(this);
            foreach (var animation in deserializedObjects.Values.OfType<hkaSplineCompressedAnimation>())
                animation.SetSourcePack(this);
        }
    }
}
