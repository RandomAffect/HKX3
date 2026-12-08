using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief Binds the ragdoll and companion physics records to stable, non-owning handles.
internal sealed class PhysicsDataState
{
    internal sealed record JointRecord(JointColliderEndpoints Endpoints, ConstraintInstance? RagdollInstance,
        ConstraintInstance? PhysicsSystemInstance, Constraint? RagdollDefinition, Constraint? PhysicsSystemDefinition);
    internal readonly record struct ConstraintRecord(string? Name, byte Priority, (RigidBody A, RigidBody B) Endpoints,
        Constraint Definition, string DefinitionType, (Matrix4x4 A, Matrix4x4 B)? Frames);

    private readonly Objects<hkpRigidBody, RigidBody> _bodies = new();
    private readonly Objects<hkpConstraintInstance, ConstraintInstance> _instances = new();
    private readonly Objects<hkpShape, Shape> _shapes = new();
    private readonly Objects<hkpConstraintData, Constraint> _constraints = new();
    private readonly Objects<hkpConstraintMotor, ConstraintMotor> _motors = new();
    private readonly Dictionary<RigidBody, Collider> _colliders = new();
    private readonly Dictionary<Collider, NamedCollider> _named = new();
    private readonly Dictionary<Collider, RagdollCollider> _ragdollColliders = new();
    private readonly Dictionary<RagdollCollider, IReadOnlyList<RagdollBone>> _colliderBones = new();
    private readonly Dictionary<ConstraintInstance, JointConstraint> _jointHandles = new();
    private readonly Dictionary<JointConstraint, JointRecord> _jointRecords = new();
    private readonly PackFile _pack;

    internal PhysicsDataState(WeakReference<SkeletonModel> owner, PackFile pack, hkaRagdollInstance rig,
        RagdollData ragdoll, PhysicsDataState? previous = null)
    {
        _pack = pack;
        Handle = previous?.Handle ?? new PhysicsData(owner);
        (CompanionData, CompanionSystem) = FindCompanion(pack, rig);
        var rigBodies = rig.m_rigidBodies.Select(body => body!).ToArray();
        var rigInstances = rig.m_constraints.Select(instance => instance!).ToArray();
        var systemBodies = ReadSystemBodies(CompanionSystem);
        var systemInstances = ReadSystemInstances(CompanionSystem, systemBodies);

        for (int index = 0; index < rigBodies.Length; index++)
            RegisterBody(rigBodies[index], ragdoll.Bodies[index]);
        foreach (var source in systemBodies)
        {
            if (_bodies.Find(source) is null)
                RegisterBody(source, _bodies.Existing(pack, source, previous?._bodies) ?? new RigidBody(owner));
        }

        for (int index = 0; index < rigInstances.Length; index++)
            RegisterInstance(rigInstances[index], ragdoll.Constraints[index]);
        foreach (var source in systemInstances)
        {
            if (_instances.Find(source) is null)
                RegisterInstance(source, _instances.Existing(pack, source, previous?._instances) ?? new ConstraintInstance(owner));
        }

        var ragdollViews = new List<RagdollCollider>();
        foreach (var source in rigBodies.Distinct<hkpRigidBody>(ReferenceEqualityComparer.Instance))
        {
            var collider = FindCollider(source)!;
            var view = previous?._ragdollColliders.GetValueOrDefault(collider) ?? new RagdollCollider(collider);
            _ragdollColliders.Add(collider, view);
            _colliderBones.Add(view, Array.AsReadOnly(ragdoll.Bones.Where(bone =>
                ReferenceEquals(ragdoll.GetBone(bone).Body, collider.BodyHandle)).ToArray()));
            ragdollViews.Add(view);
        }
        RagdollColliders = ragdollViews.AsReadOnly();

        var namedViews = new List<NamedCollider>();
        foreach (var source in systemBodies.Distinct<hkpRigidBody>(ReferenceEqualityComparer.Instance))
        {
            var collider = FindCollider(source)!;
            if (_ragdollColliders.ContainsKey(collider))
                continue;
            var view = previous?._named.GetValueOrDefault(collider) ?? new NamedCollider(collider);
            _named.Add(collider, view);
            namedViews.Add(view);
        }
        NamedColliders = namedViews.AsReadOnly();

        var jointViews = new List<JointConstraint>();
        var diagnostics = new List<string>();
        var rigGroups = rigInstances.Distinct<hkpConstraintInstance>(ReferenceEqualityComparer.Instance).ToLookup(Key);
        var systemGroups = systemInstances.Distinct<hkpConstraintInstance>(ReferenceEqualityComparer.Instance).ToLookup(Key);
        var paired = new HashSet<hkpConstraintInstance>(ReferenceEqualityComparer.Instance);
        foreach (var source in rigInstances.Distinct<hkpConstraintInstance>(ReferenceEqualityComparer.Instance))
        {
            var key = Key(source);
            var companions = systemGroups[key];
            hkpConstraintInstance? companion = null;
            if (companions.Count() == 1 && rigGroups[key].Count() == 1)
            {
                companion = companions.Single();
                paired.Add(companion);
            }
            else if (companions.Any())
            {
                diagnostics.Add($"Ambiguous companion match for ragdoll joint '{source.m_name}' "
                    + $"between '{GetNative(key.A).m_name}' and '{GetNative(key.B).m_name}'.");
            }
            AddJoint(source, companion);
        }
        foreach (var source in systemInstances.Distinct<hkpConstraintInstance>(ReferenceEqualityComparer.Instance))
        {
            if (!paired.Contains(source) && !_jointHandles.ContainsKey(_instances.Find(source)!))
                AddJoint(null, source);
        }
        JointConstraints = jointViews.AsReadOnly();
        Diagnostics = diagnostics.AsReadOnly();

        var shapePath = new HashSet<hkpShape>(ReferenceEqualityComparer.Instance);
        foreach (var body in _bodies.NativeObjects)
            RegisterShape(body.m_collidable.m_shape);
        foreach (var joint in _instances.NativeObjects)
            RegisterConstraint(joint.m_data!);
        if (previous is not null)
        {
            // An existing definition remains live while a retained private HKX record references it.
            foreach (var definition in pack.SortedObjects)
            {
                switch (definition)
                {
                    case hkpShape shape when _shapes.Existing(pack, shape, previous._shapes) is not null:
                        RegisterShape(shape);
                        break;
                    case hkpConstraintData constraint when _constraints.Existing(pack, constraint, previous._constraints) is not null:
                        RegisterConstraint(constraint);
                        break;
                    case hkpConstraintMotor motor when _motors.Existing(pack, motor, previous._motors) is not null:
                        RegisterMotor(motor);
                        break;
                }
            }
        }

        void RegisterBody(hkpRigidBody source, RigidBody handle)
        {
            if (_bodies.Find(source) is not null)
                return;
            _bodies.Add(pack, source, handle);
            _colliders.Add(handle, previous?._colliders.GetValueOrDefault(handle) ?? new Collider(owner, handle));
        }

        void RegisterInstance(hkpConstraintInstance source, ConstraintInstance handle)
        {
            if (_instances.Find(source) is null)
                _instances.Add(pack, source, handle);
        }

        (RigidBody A, RigidBody B, System.Type Type) Key(hkpConstraintInstance joint)
        {
            var definition = joint.m_data!;
            var type = definition is hkpHingeConstraintData or hkpLimitedHingeConstraintData
                ? typeof(hkpHingeConstraintData) : definition.GetType();
            return (_bodies.Find((hkpRigidBody)joint[0]!)!, _bodies.Find((hkpRigidBody)joint[1]!)!, type);
        }

        void AddJoint(hkpConstraintInstance? ragdollInstance, hkpConstraintInstance? companionInstance)
        {
            var source = ragdollInstance ?? companionInstance!;
            var primary = _instances.Find(source)!;
            var view = previous?._jointHandles.GetValueOrDefault(primary) ?? new JointConstraint(owner);
            var key = Key(source);
            var record = new JointRecord(new JointColliderEndpoints(_colliders[key.A], _colliders[key.B]),
                ragdollInstance is null ? null : _instances.Find(ragdollInstance),
                companionInstance is null ? null : _instances.Find(companionInstance),
                ragdollInstance is null ? null : RegisterConstraint(ragdollInstance.m_data!),
                companionInstance is null ? null : RegisterConstraint(companionInstance.m_data!));
            _jointHandles.Add(primary, view);
            _jointRecords.Add(view, record);
            jointViews.Add(view);
        }

        void RegisterShape(hkpShape? source)
        {
            if (source is null)
                return;
            if (shapePath.Contains(source))
                throw new InvalidDataException("A collider shape graph contains a cycle.");
            if (_shapes.Find(source) is not null)
                return;
            _shapes.Add(pack, source, _shapes.Existing(pack, source, previous?._shapes) ?? new Shape(owner));
            shapePath.Add(source);
            foreach (var child in GetShapeChildren(source))
                RegisterShape(child);
            shapePath.Remove(source);
        }

        Constraint RegisterConstraint(hkpConstraintData source)
        {
            var handle = _constraints.Find(source);
            if (handle is not null)
                return handle;
            handle = _constraints.Existing(pack, source, previous?._constraints) ?? new Constraint(owner);
            _constraints.Add(pack, source, handle);
            foreach (var child in PackFile.GetLinkedObjects<hkpConstraintData>(source))
                RegisterConstraint(child);
            foreach (var motor in PackFile.GetLinkedObjects<hkpConstraintMotor>(source))
                RegisterMotor(motor);
            return handle;
        }

        void RegisterMotor(hkpConstraintMotor source)
        {
            if (_motors.Find(source) is null)
                _motors.Add(pack, source, _motors.Existing(pack, source, previous?._motors) ?? new ConstraintMotor(owner));
        }
    }

    internal PhysicsData Handle { get; }
    internal hkpPhysicsData? CompanionData { get; }
    internal hkpPhysicsSystem? CompanionSystem { get; }
    internal IReadOnlyList<NamedCollider> NamedColliders { get; }
    internal IReadOnlyList<RagdollCollider> RagdollColliders { get; }
    internal IReadOnlyList<JointConstraint> JointConstraints { get; }
    internal IReadOnlyList<string> Diagnostics { get; }

    /// \brief The owned native shape, constraint, and motor definitions, excluding private disconnected data.
    internal IEnumerable<IHavokObject> Definitions => _shapes.NativeObjects.Cast<IHavokObject>()
        .Concat(_constraints.NativeObjects).Concat(_motors.NativeObjects);

    /// \brief Resolves a unique companion by shared body references, keeping unrelated systems private.
    internal static (hkpPhysicsData? Data, hkpPhysicsSystem? System) FindCompanion(PackFile pack, hkaRagdollInstance rig)
    {
        var bodies = new HashSet<hkpRigidBody>(rig.m_rigidBodies.OfType<hkpRigidBody>(), ReferenceEqualityComparer.Instance);
        (hkpPhysicsData? Data, hkpPhysicsSystem? System) result = default;
        foreach (var data in pack.GetRootDefinitions().OfType<hkpPhysicsData>())
        {
            foreach (var system in data.m_systems.OfType<hkpPhysicsSystem>())
            {
                if (!system.m_rigidBodies.OfType<hkpRigidBody>().Any(bodies.Contains))
                    continue;
                if (result.System is not null && (!ReferenceEquals(result.System, system) || !ReferenceEquals(result.Data, data)))
                    throw new InvalidDataException("More than one companion physics system shares bodies with the ragdoll.");
                result = (data, system);
            }
        }
        return result;
    }

    /// \brief Enumerates authored child shape links including those in inline wrappers.
    internal static IEnumerable<hkpShape> GetShapeChildren(hkpShape shape) => PackFile.GetLinkedObjects<hkpShape>(shape);

    internal Collider? FindCollider(hkpRigidBody source) => _bodies.Find(source) is { } body ? _colliders[body] : null;
    internal ConstraintInstance? FindInstance(hkpConstraintInstance source) => _instances.Find(source);
    internal NamedCollider? GetNamedCollider(Collider collider) => _named.GetValueOrDefault(collider);
    internal NamedCollider GetNamedCollider(hkpRigidBody source) => FindCollider(source) is { } collider
        && GetNamedCollider(collider) is { } named ? named : throw new InvalidOperationException("The named collider is no longer available.");
    internal Shape? GetShape(hkpShape? source) => source is null ? null : _shapes.Find(source);
    internal Constraint GetConstraint(hkpConstraintData source) => _constraints.Find(source)
        ?? throw new InvalidOperationException("The constraint definition is no longer available.");
    internal ConstraintMotor GetMotor(hkpConstraintMotor source) => _motors.Find(source)
        ?? throw new InvalidOperationException("The constraint motor is no longer available.");

    internal hkpRigidBody GetNative(Collider collider) => _colliders.GetValueOrDefault(collider.BodyHandle) == collider
        ? GetNative(collider.BodyHandle) : throw new InvalidOperationException("The collider is no longer available in this model.");
    internal hkpRigidBody GetNative(RigidBody body) => _bodies.Get(body);
    internal hkpShape GetNative(Shape shape) => _shapes.Get(shape);
    internal hkpConstraintData GetNative(Constraint definition) => _constraints.Get(definition);
    internal hkpConstraintMotor GetNative(ConstraintMotor motor) => _motors.Get(motor);
    internal hkpConstraintInstance GetNative(ConstraintInstance instance) => _instances.Get(instance);

    internal IReadOnlyList<RagdollBone> GetColliderBones(RagdollCollider view) => _colliderBones.GetValueOrDefault(view)
        ?? throw new InvalidOperationException("The ragdoll collider is no longer available.");
    internal JointRecord GetJoint(JointConstraint joint) => _jointRecords.GetValueOrDefault(joint)
        ?? throw new InvalidOperationException("The joint is no longer available.");
    internal IReadOnlyList<Shape> GetChildren(Shape shape) => Array.AsReadOnly(GetShapeChildren(GetNative(shape)).Select(
        child => GetShape(child)!).ToArray());
    internal IReadOnlyList<ConstraintMotor?> GetMotorSlots(Constraint definition) => Array.AsReadOnly(
        SkeletonPhysicsEdits.GetMotorSlots(GetNative(definition)).Select(motor => motor is null ? null : GetMotor(motor)).ToArray());

    internal ConstraintMotorDefinition GetMotorDefinition(ConstraintMotor handle)
    {
        var source = GetNative(handle);
        RequireAngularMotor(_pack, source);
        return SkeletonPhysicsEdits.GetMotorDefinition(source);
    }

    /// \brief Rejects metric motor operations if a retained link has unverified units.
    internal static void RequireAngularMotor(PackFile pack, hkpConstraintMotor motor)
    {
        if (pack.SortedObjects.OfType<hkpConstraintData>().Any(definition => !SkeletonPhysicsEdits.IsAngularMotorDefinition(definition)
            && PackFile.GetLinkedObjects<hkpConstraintMotor>(definition).Any(link => ReferenceEquals(motor, link))))
            throw new NotSupportedException("The motor has a link whose units have not been verified.");
    }

    internal ConstraintRecord GetConstraintRecord(ConstraintInstance handle)
    {
        var source = GetNative(handle);
        var definition = source.m_data!;
        var transforms = definition switch
        {
            hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_transforms,
            hkpHingeConstraintData hinge => hinge.m_atoms.m_transforms,
            hkpLimitedHingeConstraintData limitedHinge => limitedHinge.m_atoms.m_transforms,
            _ => null
        };
        return new ConstraintRecord(source.m_name, source.m_priority,
            (_bodies.Find((hkpRigidBody)source[0]!)!, _bodies.Find((hkpRigidBody)source[1]!)!),
            GetConstraint(definition), definition.GetType().Name,
            transforms is null ? null : (transforms.m_transformA, transforms.m_transformB));
    }

    private static hkpRigidBody[] ReadSystemBodies(hkpPhysicsSystem? system)
    {
        if (system is null)
            return [];
        return system.m_rigidBodies.Select((body, index) => body
            ?? throw new InvalidDataException($"Companion rigidBodies[{index}] is null.")).ToArray();
    }

    private static hkpConstraintInstance[] ReadSystemInstances(hkpPhysicsSystem? system, hkpRigidBody[] bodies)
    {
        if (system is null)
            return [];
        var membership = new HashSet<hkpRigidBody>(bodies, ReferenceEqualityComparer.Instance);
        var instances = new hkpConstraintInstance[system.m_constraints.Count];
        for (int index = 0; index < instances.Length; index++)
        {
            var instance = system.m_constraints[index]
                ?? throw new InvalidDataException($"Companion constraint {index} is null.");
            for (int endpoint = 0; endpoint < 2; endpoint++)
            {
                if (instance[endpoint] is not hkpRigidBody body || !membership.Contains(body))
                    throw new InvalidDataException($"Companion constraint {index} endpoint {endpoint} has no body in its system.");
            }
            if (instance.m_data is null)
                throw new InvalidDataException($"Companion constraint {index} has no definition.");
            instances[index] = instance;
        }
        return instances;
    }

    private sealed class Objects<TNative, THandle> where TNative : class, IHavokObject where THandle : class
    {
        private readonly Dictionary<TNative, THandle> _byNative = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<THandle, TNative> _byHandle = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<string, THandle> _byId = new(StringComparer.OrdinalIgnoreCase);

        internal IEnumerable<TNative> NativeObjects => _byNative.Keys;

        internal void Add(PackFile pack, TNative source, THandle handle)
        {
            _byNative.Add(source, handle);
            _byHandle.Add(handle, source);
            _byId.Add(pack.GetObjectId(source), handle);
        }

        internal THandle? Existing(PackFile pack, TNative source, Objects<TNative, THandle>? previous) =>
            previous?._byId.GetValueOrDefault(pack.GetObjectId(source));

        internal THandle? Find(TNative source) => _byNative.GetValueOrDefault(source);

        internal TNative Get(THandle handle) => _byHandle.GetValueOrDefault(handle)
            ?? throw new InvalidOperationException($"The {typeof(THandle).Name} handle is no longer available in this model.");
    }
}
