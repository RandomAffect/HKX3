using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HKX3;

/// \brief Stages one edit to the physics graph without changing the committed data or live handles.
internal sealed class PhysicsEditContext
{
    private readonly PackFile _source;
    private readonly Dictionary<string, IHavokObject> _stagedObjects;
    private readonly HashSet<IHavokObject> _affected = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IHavokObject> _removed = new(ReferenceEqualityComparer.Instance);

    internal PhysicsEditContext(PackFile source, PhysicsDataState current)
    {
        _source = source;
        Current = current;
        Pack = source.CloneForEdit();
        _stagedObjects = Pack.SortedObjects.ToDictionary(Pack.GetAssignedObjectId, StringComparer.Ordinal);
        Ragdoll = SkeletonAssetProfile.Bind(Pack).Ragdoll!;
        Companion = current.CompanionSystem is { } system ? Resolve(system) : null;
    }

    internal PhysicsDataState Current { get; }
    internal PackFile Pack { get; }
    internal hkaRagdollInstance Ragdoll { get; }
    internal hkpPhysicsSystem? Companion { get; private set; }
    internal bool ReviewNamedConsumers { get; set; }

    internal T Resolve<T>(T source) where T : class, IHavokObject => (T)_stagedObjects[_source.GetAssignedObjectId(source)];

    internal void Affect(IHavokObject record) => _affected.Add(record);
    internal void Affect(IEnumerable<hkpRigidBody> bodies) => _affected.UnionWith(bodies);
    internal void Remove(IHavokObject record) => _removed.Add(record);

    internal hkpPhysicsSystem EnsureCompanion()
    {
        if (Companion is { } existing)
            return existing;
        if (Pack.Root is not hkRootLevelContainer root || Ragdoll.m_rigidBodies.Count == 0)
            throw new NotSupportedException("Creating a companion requires a root container and at least one shared ragdoll body.");

        var constraints = new List<hkpConstraintInstance?>(Ragdoll.m_constraints.Count);
        foreach (var source in Ragdoll.m_constraints.OfType<hkpConstraintInstance>())
        {
            if (source is hkpConstraintChainInstance || source.m_data is hkpConstraintChainData)
                throw new NotSupportedException("Creating a companion for a constraint chain requires copying its ordered topology.");
            var instance = new hkpConstraintInstance
            {
                m_data = SkeletonPhysicsEdits.CopyConstraintDefinition(source.m_data!),
                m_constraintModifiers = source.m_constraintModifiers,
                m_name = source.m_name,
                m_priority = source.m_priority,
                m_wantRuntime = source.m_wantRuntime,
                m_destructionRemapInfo = source.m_destructionRemapInfo,
                m_userData = source.m_userData
            };
            instance[0] = source[0];
            instance[1] = source[1];
            constraints.Add(instance);
            Affect(instance);
        }

        var system = new hkpPhysicsSystem
        {
            m_name = "Default Physics System",
            m_active = true,
            m_rigidBodies = Ragdoll.m_rigidBodies.ToList(),
            m_constraints = constraints
        };
        var physics = new hkpPhysicsData { m_systems = [system] };
        var variants = root.m_namedVariants.ToList();
        variants.Add(new hkRootLevelContainerNamedVariant
        {
            m_name = "Physics Data", m_className = nameof(hkpPhysicsData), m_variant = physics
        });
        root.m_namedVariants = variants;
        Companion = system;
        return system;
    }

    internal hkpPhysicsSystem RequireCompanion() => Companion
        ?? throw new InvalidOperationException("The ragdoll has no companion physics system.");

    internal SkeletonEditResult GetResult(PhysicsDataState state, IReadOnlyList<IHavokObject> retained)
    {
        var retainedIds = new HashSet<string>(retained.Select(Pack.GetAssignedObjectId), StringComparer.Ordinal);
        var retired = Current.Definitions.Select(_source.GetAssignedObjectId).Concat(_removed.Select(Pack.GetAssignedObjectId))
            .Where(id => !retainedIds.Contains(id)).Distinct(StringComparer.Ordinal).ToArray();

        var colliders = _affected.OfType<hkpRigidBody>().Select(state.FindCollider).OfType<Collider>().ToArray();
        var joints = Joints().Where(IsAffected).Select(state.FindInstance).OfType<ConstraintInstance>().Distinct().ToArray();
        var motorSlots = _affected.OfType<hkpConstraintMotor>().SelectMany(state.GetSlotsReferencingMotor).ToArray();
        string[] downstream = ReviewNamedConsumers ? ["Skyrim skeleton NIF", "Named collider consumers"] : ["Skyrim skeleton NIF"];
        return new SkeletonEditResult(colliders, joints, motorSlots, retired, downstream);
    }

    private bool IsAffected(hkpConstraintInstance instance)
    {
        if (_affected.Contains(instance))
            return true;
        if (instance.m_data is not { } definition)
            return false;
        if (DefinitionIsAffected(definition))
            return true;

        var pending = new Stack<hkpConstraintData>(PackFile.GetLinkedObjects<hkpConstraintData>(definition));
        if (pending.Count == 0)
            return false;

        var visited = new HashSet<hkpConstraintData>(ReferenceEqualityComparer.Instance) { definition };
        while (pending.TryPop(out var child))
        {
            if (!visited.Add(child))
                continue;
            if (DefinitionIsAffected(child))
                return true;
            foreach (var nested in PackFile.GetLinkedObjects<hkpConstraintData>(child))
                pending.Push(nested);
        }
        return false;
    }

    private bool DefinitionIsAffected(hkpConstraintData definition) => _affected.Contains(definition)
        || PackFile.GetLinkedObjects<hkpConstraintMotor>(definition).Any(motor => _affected.Contains(motor));

    private IEnumerable<hkpConstraintInstance> Joints() => Ragdoll.m_constraints
        .Concat(Companion?.m_constraints ?? Array.Empty<hkpConstraintInstance?>()).OfType<hkpConstraintInstance>();
}
