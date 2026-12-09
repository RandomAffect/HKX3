using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace HKX3;

/// \brief Edits collider records in an isolated candidate graph and refreshes shape dependencies.
internal static class SkeletonColliderEdits
{
    private readonly record struct Bounds(Vector3 Minimum, Vector3 Maximum);

    /// \brief Creates a named collider using the Skyrim actor fixed-body serialization profile.
    internal static hkpRigidBody Add(PackFile pack, hkpPhysicsSystem system, string name, RigidTransform placement,
        ShapeGeometry geometry)
    {
        ValidateName(system, null, name);
        var shape = BuildGeometry(geometry);
        var body = new hkpRigidBody
        {
            m_name = name,
            m_damageMultiplier = 1,
            m_storageIndex = ushort.MaxValue,
            m_contactPointCallbackDelay = ushort.MaxValue,
            m_uid = uint.MaxValue,
            m_material = new hkpMaterial { m_responseType = (sbyte)ResponseType.RESPONSE_SIMPLE_CONTACT, m_friction = 0.5f, m_restitution = 0.4f },
            m_spuCollisionCallback = new hkpEntitySpuCollisionCallback { m_eventFilter = 3, m_userFilter = 1 },
            m_collidable = new hkpLinkedCollidable
            {
                m_shape = shape,
                m_shapeKey = uint.MaxValue,
                m_allowedPenetrationDepth = float.MaxValue,
                m_broadPhaseHandle = new hkpTypedBroadPhaseHandle { m_type = 1 }
            }
        };
        var motion = body.m_motion;
        motion.m_type = (byte)MotionType.MOTION_FIXED;
        motion.m_deactivationIntegrateCounter = 15;
        motion.m_deactivationNumInactiveFrames[0] = motion.m_deactivationNumInactiveFrames[1] = 49152;
        motion.m_gravityFactor = HavokHalf.FromSingle(1);
        var motionState = motion.m_motionState;
        // Match the fixed CharacterBumper profile's authored damping and velocity caps.
        motionState.m_angularDamping = HavokHalf.FromSingle(0.05f);
        motionState.m_timeFactor = HavokHalf.FromSingle(1);
        motionState.m_maxLinearVelocity = motionState.m_maxAngularVelocity = 127;
        motionState.m_deactivationClass = 1;
        motionState.m_transform = EncodePlacement(placement);
        SetSweptPlacement(motionState);
        RefreshBodyShape(pack, body);
        system.m_rigidBodies = [.. system.m_rigidBodies, body];
        AddResourceMetadata(pack, body, shape);
        return body;
    }

    /// \brief Renames a named collider and labels that identify it by native reference.
    internal static void Rename(PackFile pack, hkpPhysicsSystem system, hkpRigidBody body, string name)
    {
        ValidateName(system, body, name);
        string? original = body.m_name;
        if (original == name)
            return;

        foreach (var resource in BodyResources(pack, body))
        {
            if (resource.m_name == original && resource.m_resourceHandles.Count(IsBodyHandle) == 1)
                resource.m_name = name;
        }
        foreach (var handle in pack.SortedObjects.OfType<hkMemoryResourceHandle>())
        {
            if (ReferenceEquals(handle.m_variant, body) && handle.m_name == original)
                handle.m_name = name;
        }
        foreach (var info in LinkedShapeInfo(pack, body))
            info.m_childShapeNames = info.m_childShapeNames.Select(label => label == original ? name : label).ToArray();
        body.m_name = name;
    }

    /// \brief Replaces the body's authored pose and refreshes its swept pose and linked metadata.
    internal static void Place(PackFile pack, hkpRigidBody body, RigidTransform placement)
    {
        var state = body.m_motion.m_motionState;
        var transform = EncodePlacement(placement, state.m_transform);
        var infos = LinkedShapeInfo(pack, body);
        state.m_transform = transform;
        SetSweptPlacement(state);
        state.m_deltaAngle = Vector4.Zero;
        foreach (var info in infos)
            info.m_transform = EncodePlacement(placement, info.m_transform);
        body.m_collidable.ClearShapeCaches();
        InvalidateContacts(pack, body);
    }

    /// \brief Removes the named collider and its owned resource labels or rejects a retained reference.
    internal static void Remove(PackFile pack, hkpPhysicsSystem system, hkpRigidBody body)
    {
        var infos = LinkedShapeInfo(pack, body);
        var definitions = pack.SortedObjects;
        bool RemovedHandle(hkMemoryResourceHandle? handle) => handle is not null && (ReferenceEquals(handle.m_variant, body)
            || (handle.m_variant is hkpShapeInfo info && infos.Contains(info, ReferenceEqualityComparer.Instance)));
        if (definitions.OfType<hkMemoryResourceHandle>().Any(handle => RemovedHandle(handle) && handle.m_references.Count != 0))
            throw new InvalidOperationException($"Named collider '{body.m_name}' has external resource references.");

        var emptied = new HashSet<hkMemoryResourceContainer>(ReferenceEqualityComparer.Instance);
        foreach (var resource in definitions.OfType<hkMemoryResourceContainer>())
        {
            if (!resource.m_resourceHandles.Any(RemovedHandle))
                continue;
            var retainedHandles = resource.m_resourceHandles.Where(handle => !RemovedHandle(handle)).ToArray();
            if (retainedHandles.Length == 0 && resource.m_children.Count == 0 && resource.m_name == body.m_name)
                emptied.Add(resource);
            resource.m_resourceHandles = retainedHandles;
        }
        foreach (var parent in definitions.OfType<hkMemoryResourceContainer>())
        {
            if (parent.m_children.Any(child => child is not null && emptied.Contains(child)))
                parent.m_children = parent.m_children.Where(child => child is null || !emptied.Contains(child)).ToArray();
        }
        InvalidateContacts(pack, body);
        system.m_rigidBodies = system.m_rigidBodies.Where(other => !ReferenceEquals(other, body)).ToArray();
        if (pack.SortedObjects.Any(definition => ReferenceEquals(definition, body)
                || (definition is hkpShapeInfo info && infos.Contains(info, ReferenceEqualityComparer.Instance))))
            throw new InvalidOperationException($"Named collider '{body.m_name}' is still referenced by retained HKX records.");
    }

    /// \brief Reassigns a collider's root shape and returns the body and existing users of the new link.
    internal static IReadOnlyList<hkpRigidBody> SetShapeLink(PackFile pack, hkpRigidBody body, hkpShape shape)
    {
        var infos = LinkedShapeInfo(pack, body);
        var oldShape = body.m_collidable.m_shape;
        body.m_collidable.m_shape = shape;
        foreach (var info in infos)
            UpdateShapeInfo(info, body, oldShape, shape);
        RefreshShapeMotions(pack, body);
        return GetBodiesUsingShape(pack, shape);
    }

    /// \brief Changes one shape occurrence or a shared definition, including affected bounds.
    internal static IReadOnlyList<hkpRigidBody> SetShape(PackFile pack, hkpRigidBody body, IReadOnlyList<int> childPath,
        ShapeGeometry geometry, ShapeEditOptions options)
    {
        ArgumentNullException.ThrowIfNull(childPath);
        ArgumentNullException.ThrowIfNull(options);
        if (!Enum.IsDefined(options.Scope) || !Enum.IsDefined(options.MassProperties))
            throw new ArgumentException("Unsupported shape edit or mass-property policy.", nameof(options));
        var root = body.m_collidable.m_shape;
        if (root is null)
        {
            if (childPath.Count != 0 || options.Scope != ShapeEditScope.ReplaceOccurrence)
                throw new InvalidOperationException($"Collider '{body.m_name}' has no root shape to edit.");
            var rootShape = BuildGeometry(geometry);
            var rootInfos = LinkedShapeInfo(pack, body);
            body.m_collidable.m_shape = rootShape;
            foreach (var info in rootInfos)
                UpdateShapeInfo(info, body, null, rootShape);
            FinishShapeEdit(pack, body, options);
            return [body];
        }

        var path = new List<(hkpShape Parent, int Slot)>();
        var target = root;
        foreach (int slot in childPath)
        {
            path.Add((target, slot));
            target = GetChild(target, slot);
        }

        var replacement = BuildGeometry(geometry, target);
        if (options.Scope == ShapeEditScope.EditSharedDefinition)
        {
            if (replacement.GetType() != target.GetType())
                throw new ArgumentException("A shared shape edit requires geometry of the same concrete type.", nameof(geometry));
            var ancestors = pack.SortedObjects.OfType<hkpShape>()
                .Where(shape => !ReferenceEquals(shape, target) && ContainsShape(shape, target)).ToArray();
            foreach (var ancestor in ancestors)
                RequireEditableParent(ancestor);

            var affected = GetBodiesUsingShape(pack, target);
            CopyGeometry(replacement, target);
            foreach (var ancestor in ancestors)
                RefreshCompound(ancestor);
            foreach (var affectedBody in affected)
                FinishShapeEdit(pack, affectedBody, options);
            return affected;
        }

        var infos = LinkedShapeInfo(pack, body);
        var copyParent = new bool[path.Count];
        bool shared = false;
        for (int index = 0; index < path.Count; index++)
        {
            RequireEditableParent(path[index].Parent);
            shared |= IsShared(pack, path[index].Parent, infos);
            copyParent[index] = shared;
        }
        for (int index = path.Count - 1; index >= 0; index--)
        {
            var (parent, slot) = path[index];
            var nextParent = copyParent[index] ? CopyCompoundForOccurrence(parent) : parent;
            SetChild(nextParent, slot, replacement);
            RefreshCompound(nextParent);
            replacement = nextParent;
        }
        body.m_collidable.m_shape = replacement;
        foreach (var info in infos)
            UpdateShapeInfo(info, body, root, replacement);
        FinishShapeEdit(pack, body, options);
        return [body];
    }

    /// \brief Encodes a model- or body-local rigid transform, retaining native W lanes on edits.
    internal static Matrix4x4 EncodePlacement(RigidTransform placement, Matrix4x4? original = null)
    {
        var translation = SkyrimActorUnits.ToGameUnits(placement.TranslationMetres);
        if (!IsFinite(translation))
            throw new ArgumentException("The placement translation must be finite and representable in HKX game units.", nameof(placement));
        var rotation = placement.Rotation;
        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        double length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!(length > 0) || !double.IsFinite(length))
            throw new ArgumentException("The placement rotation must be a finite nonzero quaternion.", nameof(placement));

        var result = Matrix4x4.CreateFromQuaternion(new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length)));
        result.Translation = translation;
        if (original is { } raw)
        {
            result.M14 = raw.M14;
            result.M24 = raw.M24;
            result.M34 = raw.M34;
            result.M44 = raw.M44;
        }
        return result;
    }

    /// \brief Recomputes radius relative to the motion's local center of mass and invalidates cached contacts.
    internal static void RefreshBodyShape(PackFile pack, hkpRigidBody body, hkpMotion? motion = null)
    {
        var ownMotion = motion ?? body.m_motion;
        if (body.m_collidable.m_shape is { } shape)
        {
            var bounds = GetBounds(shape);
            var com = Xyz(ownMotion.m_motionState.m_sweptTransform.m_centerOfMassLocal);
            var furthest = Vector3.Max(Vector3.Abs(bounds.Minimum - com), Vector3.Abs(bounds.Maximum - com));
            double x = furthest.X, y = furthest.Y, z = furthest.Z;
            float radius = (float)Math.Sqrt(x * x + y * y + z * z);
            if (!float.IsFinite(radius))
                throw new InvalidDataException($"Collider '{body.m_name}' has an object radius outside the HKX range.");
            ownMotion.m_motionState.m_objectRadius = radius;
        }
        body.m_collidable.ClearShapeCaches();
        InvalidateContacts(pack, body);
    }

    /// \brief Drops serialized contacts involving the edited body.
    internal static void InvalidateContacts(PackFile pack, hkpRigidBody body)
    {
        foreach (var system in pack.SortedObjects.OfType<hkpPhysicsSystemWithContacts>())
        {
            bool containsBody = system.m_rigidBodies.Contains(body, ReferenceEqualityComparer.Instance);
            bool IsAffected(hkpSerializedAgentNnEntry? contact) => contact is not null
                && (ReferenceEquals(contact.m_bodyA, body) || ReferenceEquals(contact.m_bodyB, body)
                    || (containsBody && contact.m_useEntityIds));
            if (system.m_contacts.Any(IsAffected))
                system.m_contacts = system.m_contacts.Where(contact => !IsAffected(contact)).ToArray();
        }
    }

    private static void SetSweptPlacement(hkMotionState state)
    {
        var transform = state.m_transform;
        var swept = state.m_sweptTransform;
        var center = Vector3.Transform(Xyz(swept.m_centerOfMassLocal), transform);
        if (!IsFinite(center))
            throw new InvalidDataException("The body's swept center of mass is outside the HKX range.");
        swept.m_centerOfMass0 = new Vector4(center, swept.m_centerOfMass0.W);
        swept.m_centerOfMass1 = new Vector4(center, swept.m_centerOfMass1.W);
        swept.m_rotation0 = swept.m_rotation1 = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform));
    }

    private static void ValidateName(hkpPhysicsSystem system, hkpRigidBody? body, string name)
    {
        if (string.IsNullOrEmpty(name) || name.Any(character => character > 0x7f
                || !PreservedPackFileByte.IsRepresentable(PackFileByteKind.String, (byte)character)))
            throw new ArgumentException("A collider needs a nonempty name representable in HKX.", nameof(name));
        if (system.m_rigidBodies.Any(other => other is not null && !ReferenceEquals(other, body) && other.m_name == name))
            throw new ArgumentException($"Body name '{name}' already exists in the physics system.", nameof(name));
    }

    private static bool IsBodyHandle(hkMemoryResourceHandle? handle) => handle?.m_variant is hkpRigidBody;

    private static hkMemoryResourceContainer[] BodyResources(PackFile pack, hkpRigidBody body) => pack.SortedObjects
        .OfType<hkMemoryResourceContainer>().Where(resource => resource.m_resourceHandles.Any(handle => ReferenceEquals(handle?.m_variant, body))).ToArray();

    private static hkpShapeInfo[] LinkedShapeInfo(PackFile pack, hkpRigidBody body)
    {
        var shape = body.m_collidable.m_shape;
        var result = new HashSet<hkpShapeInfo>(ReferenceEqualityComparer.Instance);
        var definitions = pack.SortedObjects;
        var resources = definitions.OfType<hkMemoryResourceContainer>().ToArray();
        foreach (var resource in resources.Where(ReferencesBody))
        {
            var matches = resource.m_resourceHandles.Select(handle => handle?.m_variant).OfType<hkpShapeInfo>()
                .Where(info => ReferenceEquals(info.m_shape, shape)).ToArray();
            if (matches.Length != 0 && HasAnotherBodyWithShape(resource))
            {
                var matchesByLabel = matches.Where(info => body.m_name is not null
                    && info.m_childShapeNames.Contains(body.m_name)).ToArray();
                if (matchesByLabel.Length != 1)
                    throw new InvalidOperationException($"The shape metadata for collider '{body.m_name}' is ambiguous.");
                matches = matchesByLabel;
            }
            result.UnionWith(matches);
        }
        bool uniqueBody = shape is not null && !definitions.OfType<hkpRigidBody>().Any(other => !ReferenceEquals(other, body)
            && ReferenceEquals(other.m_collidable.m_shape, shape));
        if (uniqueBody)
        {
            result.UnionWith(definitions.OfType<hkpShapeInfo>().Where(info => ReferenceEquals(info.m_shape, shape)
                && ((body.m_name is not null && info.m_childShapeNames.Contains(body.m_name))
                    || info.m_transform == body.m_motion.m_motionState.m_transform)));
        }
        foreach (var resource in resources)
        {
            if (!ReferencesBody(resource) && HasAnotherBodyWithShape(resource)
                && resource.m_resourceHandles.Any(handle => handle?.m_variant is hkpShapeInfo info && result.Contains(info)))
                throw new InvalidOperationException($"The shape metadata for collider '{body.m_name}' is shared by another body.");
        }
        return result.ToArray();

        bool ReferencesBody(hkMemoryResourceContainer resource) => resource.m_resourceHandles.Any(handle => ReferenceEquals(handle?.m_variant, body));
        bool HasAnotherBodyWithShape(hkMemoryResourceContainer resource) => resource.m_resourceHandles.Any(handle =>
            handle?.m_variant is hkpRigidBody other && !ReferenceEquals(other, body) && ReferenceEquals(other.m_collidable.m_shape, shape));
    }

    private static void AddResourceMetadata(PackFile pack, hkpRigidBody body, hkpShape shape)
    {
        if (pack.Root is not hkRootLevelContainer container)
            throw new InvalidOperationException("Named collider metadata requires a root level container.");
        var resourceRoots = container.m_namedVariants.Select(variant => variant.m_variant).OfType<hkMemoryResourceContainer>()
            .Distinct<hkMemoryResourceContainer>(ReferenceEqualityComparer.Instance).ToArray();
        if (resourceRoots.Length > 1)
            throw new InvalidOperationException("The target Resource Data container is ambiguous.");
        var root = resourceRoots.SingleOrDefault();
        if (root is null)
        {
            root = new hkMemoryResourceContainer();
            container.m_namedVariants = [.. container.m_namedVariants, new hkRootLevelContainerNamedVariant
            {
                m_name = "Resource Data",
                m_className = nameof(hkMemoryResourceContainer),
                m_variant = root
            }];
        }
        var info = new hkpShapeInfo
        {
            m_shape = shape,
            m_transform = body.m_motion.m_motionState.m_transform,
            m_childShapeNames = [body.m_name],
            m_childTransforms = [Matrix4x4.Identity]
        };
        root.m_children = [.. root.m_children, new hkMemoryResourceContainer
        {
            m_name = body.m_name,
            m_resourceHandles = [new hkMemoryResourceHandle { m_name = "hkRigidBody", m_variant = body },
                new hkMemoryResourceHandle { m_name = nameof(hkpShapeInfo), m_variant = info }]
        }];
    }

    private static void UpdateShapeInfo(hkpShapeInfo info, hkpRigidBody body, hkpShape? oldShape, hkpShape shape)
    {
        info.m_shape = shape;
        if (oldShape?.GetType() == shape.GetType())
            return;
        if (shape is hkpCapsuleShape or hkpSphereShape or hkpBoxShape)
        {
            info.m_childShapeNames = [body.m_name];
            info.m_childTransforms = [Matrix4x4.Identity];
            info.m_isHierarchicalCompound = false;
            info.m_hkdShapesCollected = false;
        }
        else if (info.m_childShapeNames.Count != 0 || info.m_childTransforms.Count != 0)
        {
            throw new NotSupportedException("Changing a linked resource to this compound shape requires a child metadata builder.");
        }
    }

    private static hkpShape BuildGeometry(ShapeGeometry geometry, hkpShape? source = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        hkpShape shape = geometry switch
        {
            CapsuleGeometry capsule => BuildCapsule(capsule),
            SphereGeometry sphere => new hkpSphereShape { m_radius = ToNativeLength(sphere.RadiusMetres, false) },
            BoxGeometry box => BuildBox(box),
            _ => throw new NotSupportedException($"No HKX builder is available for {geometry.GetType().Name}.")
        };
        if (source?.GetType() == shape.GetType())
        {
            var preserved = source.CopyForColliderEdit();
            CopyGeometry(shape, preserved);
            return preserved;
        }
        shape.m_userData = source?.m_userData ?? 0;
        return shape;

        static hkpCapsuleShape BuildCapsule(CapsuleGeometry capsule)
        {
            float radius = ToNativeLength(capsule.RadiusMetres, false);
            var endpointA = SkyrimActorUnits.ToGameUnits(capsule.EndpointAMetres);
            var endpointB = SkyrimActorUnits.ToGameUnits(capsule.EndpointBMetres);
            if (!IsFinite(endpointA) || !IsFinite(endpointB))
                throw new ArgumentException("Capsule endpoints must be representable in HKX game units.", nameof(geometry));
            return new hkpCapsuleShape { m_radius = radius, m_vertexA = new Vector4(endpointA, radius), m_vertexB = new Vector4(endpointB, radius) };
        }

        static hkpBoxShape BuildBox(BoxGeometry box)
        {
            var extent = SkyrimActorUnits.ToGameUnits(box.HalfExtentsMetres);
            if (!IsFinite(extent) || extent.X <= 0 || extent.Y <= 0 || extent.Z <= 0)
                throw new ArgumentException("Box half extents must be positive and representable in HKX game units.", nameof(geometry));
            return new hkpBoxShape { m_radius = ToNativeLength(box.ConvexRadiusMetres, true), m_halfExtents = new Vector4(extent, 0f) };
        }
    }

    private static void CopyGeometry(hkpShape source, hkpShape target)
    {
        ((hkpConvexShape)target).m_radius = ((hkpConvexShape)source).m_radius;
        switch (source)
        {
            case hkpCapsuleShape capsule:
                var targetCapsule = (hkpCapsuleShape)target;
                targetCapsule.m_vertexA = capsule.m_vertexA;
                targetCapsule.m_vertexB = capsule.m_vertexB;
                break;
            case hkpBoxShape box:
                var targetBox = (hkpBoxShape)target;
                targetBox.m_halfExtents = new Vector4(Xyz(box.m_halfExtents), targetBox.m_halfExtents.W);
                break;
        }
    }

    private static IReadOnlyList<hkpRigidBody> GetBodiesUsingShape(PackFile pack, hkpShape target) => pack.SortedObjects
        .OfType<hkpRigidBody>().Where(body => body.m_collidable.m_shape is { } root && ContainsShape(root, target)).ToArray();

    private static bool ContainsShape(hkpShape root, hkpShape target)
    {
        var pending = new Stack<hkpShape>();
        var seen = new HashSet<hkpShape>(ReferenceEqualityComparer.Instance);
        pending.Push(root);
        while (pending.TryPop(out var shape))
        {
            if (ReferenceEquals(shape, target))
                return true;
            if (seen.Add(shape))
            {
                foreach (var child in PackFile.GetLinkedObjects<hkpShape>(shape))
                    pending.Push(child);
            }
        }
        return false;
    }

    private static bool IsShared(PackFile pack, hkpShape target, hkpShapeInfo[] bodyMetadata)
    {
        int references = 0;
        foreach (var definition in pack.SortedObjects)
        {
            if (definition is hkpShapeInfo info && bodyMetadata.Contains(info, ReferenceEqualityComparer.Instance))
                continue;
            references += PackFile.GetLinkedObjects<hkpShape>(definition).Count(child => ReferenceEquals(child, target));
            if (references > 1)
                return true;
        }
        return false;
    }

    private static hkpShape GetChild(hkpShape parent, int slot)
    {
        RequireEditableParent(parent);
        var child = parent switch
        {
            hkpListShape list when slot >= 0 && slot < list.m_childInfo.Count => list.m_childInfo[slot].m_shape,
            hkpTransformShape transform when slot == 0 => transform.m_childShape.m_childShape,
            hkpConvexTransformShapeBase transform when slot == 0 => transform.m_childShape.m_childShape,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, $"Invalid child slot on {parent.GetType().Name}.")
        };
        return child ?? throw new InvalidDataException($"Child slot {slot} on {parent.GetType().Name} has no shape.");
    }

    private static void RequireEditableParent(hkpShape shape)
    {
        if (shape is not (hkpListShape or hkpTransformShape or hkpConvexTransformShape or hkpConvexTranslateShape))
            throw new NotSupportedException($"Editing a child of {shape.GetType().Name} requires a matching compound builder.");
    }

    private static hkpShape CopyCompoundForOccurrence(hkpShape parent)
    {
        var copy = parent.CopyForColliderEdit();
        switch (copy)
        {
            case hkpListShape list:
                list.m_childInfo = list.m_childInfo.Select(info => info.CopyForColliderEdit()).ToArray();
                break;
            case hkpTransformShape transform:
                transform.m_childShape = transform.m_childShape.CopyForColliderEdit();
                break;
            case hkpConvexTransformShapeBase transform:
                transform.m_childShape = transform.m_childShape.CopyForColliderEdit();
                break;
        }
        return copy;
    }

    private static void SetChild(hkpShape parent, int slot, hkpShape child)
    {
        switch (parent)
        {
            case hkpListShape list:
                list.m_childInfo[slot].SetColliderShape(child);
                break;
            case hkpTransformShape transform:
                transform.SetColliderChild(child);
                break;
            case hkpConvexTransformShapeBase transform when child is hkpConvexShape convex:
                transform.SetColliderChild(convex);
                break;
            case hkpConvexTransformShapeBase:
                throw new ArgumentException("A convex transform wrapper requires a convex child shape.", nameof(child));
        }
    }

    private static void RefreshCompound(hkpShape shape)
    {
        switch (shape)
        {
            case hkpListShape list:
                var bounds = GetBounds(list);
                var halfExtent = bounds.Maximum / 2f - bounds.Minimum / 2f;
                var center = bounds.Minimum / 2f + bounds.Maximum / 2f;
                list.m_aabbHalfExtents = new Vector4(halfExtent, list.m_aabbHalfExtents.W);
                list.m_aabbCenter = new Vector4(center, list.m_aabbCenter.W);
                break;
            case hkpConvexTransformShapeBase transform:
                var child = transform.m_childShape.m_childShape;
                while (child is hkpConvexTransformShapeBase wrapper)
                    child = wrapper.m_childShape.m_childShape;
                if (child is not hkpConvexShape convex)
                    throw new InvalidDataException("A convex transform wrapper has no convex child shape.");
                transform.m_radius = convex.m_radius;
                break;
        }
    }

    private static Bounds GetBounds(hkpShape shape)
    {
        var active = new HashSet<hkpShape>(ReferenceEqualityComparer.Instance);
        return Get(shape);

        Bounds Get(hkpShape current)
        {
            if (!active.Add(current))
                throw new InvalidDataException("The collider shape graph has a cycle.");
            var bounds = current switch
            {
                hkpCapsuleShape capsule => Extend(Xyz(capsule.m_vertexA), Xyz(capsule.m_vertexB), capsule.m_radius),
                hkpSphereShape sphere => Extend(Vector3.Zero, Vector3.Zero, sphere.m_radius),
                hkpBoxShape box => Extend(-Xyz(box.m_halfExtents), Xyz(box.m_halfExtents), box.m_radius),
                hkpListShape list => ListBounds(list),
                hkpTransformShape transform => TransformBounds(Get(RequireChild(transform.m_childShape)), transform.m_transform),
                hkpConvexTransformShape transform => TransformBounds(Get(RequireChild(transform.m_childShape)), transform.m_transform),
                hkpConvexTranslateShape transform => TransformBounds(Get(RequireChild(transform.m_childShape)),
                    Matrix4x4.CreateTranslation(Xyz(transform.m_translation))),
                hkpConvexVerticesShape hull => Extend(Xyz(hull.m_aabbCenter) - Xyz(hull.m_aabbHalfExtents),
                    Xyz(hull.m_aabbCenter) + Xyz(hull.m_aabbHalfExtents), hull.m_radius),
                hkpMoppBvTreeShape tree => Get(RequireChild(tree.m_child)),
                _ => throw new NotSupportedException($"Rebuilding collider bounds does not support {current.GetType().Name}.")
            };
            active.Remove(current);
            if (!IsFinite(bounds.Minimum) || !IsFinite(bounds.Maximum))
                throw new InvalidDataException($"The bounds for {current.GetType().Name} are outside the HKX range.");
            return bounds;
        }

        Bounds ListBounds(hkpListShape list)
        {
            Bounds? result = null;
            for (int index = 0; index < list.m_childInfo.Count; index++)
            {
                if (!list.IsColliderChildEnabled(index))
                    continue;
                var child = list.m_childInfo[index].m_shape
                    ?? throw new InvalidDataException($"List collision shape child slot {index} is empty.");
                var bounds = Get(child);
                result = result is { } previous
                    ? new Bounds(Vector3.Min(previous.Minimum, bounds.Minimum), Vector3.Max(previous.Maximum, bounds.Maximum))
                    : bounds;
            }
            return result ?? new Bounds(Vector3.Zero, Vector3.Zero);
        }

        static hkpShape RequireChild(hkpSingleShapeContainer container) => container.m_childShape
            ?? throw new InvalidDataException("A collision shape wrapper has no child shape.");

        static Bounds Extend(Vector3 a, Vector3 b, float radius)
        {
            if (!float.IsFinite(radius) || radius < 0f)
                throw new InvalidDataException("A stored collision shape has an invalid radius.");
            return new Bounds(Vector3.Min(a, b) - new Vector3(radius), Vector3.Max(a, b) + new Vector3(radius));
        }

        static Bounds TransformBounds(Bounds bounds, Matrix4x4 transform)
        {
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            for (int mask = 0; mask < 8; mask++)
            {
                var corner = new Vector3((mask & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
                    (mask & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
                    (mask & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z);
                var transformed = Vector3.Transform(corner, transform);
                min = Vector3.Min(min, transformed);
                max = Vector3.Max(max, transformed);
            }
            return new Bounds(min, max);
        }
    }

    private static void FinishShapeEdit(PackFile pack, hkpRigidBody body, ShapeEditOptions options)
    {
        if (options.MassProperties != MassPropertyPolicy.Preserve)
            RefitMass(body, options);
        RefreshShapeMotions(pack, body);
    }

    private static void RefreshShapeMotions(PackFile pack, hkpRigidBody body)
    {
        RefreshBodyShape(pack, body);
        if (body.m_motion.m_savedMotion is { } saved)
            RefreshBodyShape(pack, body, saved);
    }

    private static void RefitMass(hkpRigidBody body, ShapeEditOptions options)
    {
        var motion = body.m_motion;
        if (motion.m_type == (byte)MotionType.MOTION_KEYFRAMED && motion.m_savedMotion is { } saved)
            motion = saved;
        if (motion.m_type is not ((byte)MotionType.MOTION_DYNAMIC or (byte)MotionType.MOTION_SPHERE_INERTIA
            or (byte)MotionType.MOTION_BOX_INERTIA or (byte)MotionType.MOTION_THIN_BOX_INERTIA))
            throw new NotSupportedException("Mass refit requires a dynamic motion or an authored saved dynamic state.");

        var shape = body.m_collidable.m_shape!;
        Vector3 center = Vector3.Zero;
        double volume, iX, iY, iZ;
        switch (SkeletonShapeGeometry.ReadEditablePrimitive(shape))
        {
            case SphereGeometry sphere:
                double r = sphere.RadiusMetres;
                volume = 4.0 / 3.0 * Math.PI * r * r * r;
                iX = iY = iZ = 0.4 * r * r;
                break;
            case BoxGeometry box:
                double x = box.HalfExtentsMetres.X, y = box.HalfExtentsMetres.Y, z = box.HalfExtentsMetres.Z;
                // Havok's authored box mass comes from the core box half extents. The collision margin is independent.
                volume = 8 * x * y * z;
                iX = (y * y + z * z) / 3;
                iY = (x * x + z * z) / 3;
                iZ = (x * x + y * y) / 3;
                break;
            case CapsuleGeometry capsule:
                center = capsule.EndpointAMetres / 2f + capsule.EndpointBMetres / 2f;
                double ax = (double)capsule.EndpointBMetres.X - capsule.EndpointAMetres.X;
                double ay = (double)capsule.EndpointBMetres.Y - capsule.EndpointAMetres.Y;
                double az = (double)capsule.EndpointBMetres.Z - capsule.EndpointAMetres.Z;
                double length = Math.Sqrt(ax * ax + ay * ay + az * az);
                double radius = capsule.RadiusMetres;
                double r2 = radius * radius;
                double cylinderVolume = Math.PI * r2 * length;
                double endsVolume = 4.0 / 3.0 * Math.PI * r2 * radius;
                volume = cylinderVolume + endsVolume;
                double along = (cylinderVolume * r2 / 2 + endsVolume * 0.4 * r2) / volume;
                double across = (cylinderVolume * (3 * r2 + length * length) / 12
                    + endsVolume * (0.4 * r2 + length * length / 4 + 3 * length * radius / 8)) / volume;
                if (length != 0)
                {
                    ax /= length;
                    ay /= length;
                    az /= length;
                }
                double anisotropy = along - across;
                double tolerance = Math.Max(along, across) * 1e-6;
                if (Math.Abs(anisotropy * ax * ay) > tolerance || Math.Abs(anisotropy * ax * az) > tolerance
                    || Math.Abs(anisotropy * ay * az) > tolerance)
                    throw new NotSupportedException("The capsule inertia is not diagonal in the existing body frame.");
                iX = across + anisotropy * ax * ax;
                iY = across + anisotropy * ay * ay;
                iZ = across + anisotropy * az * az;
                break;
            default:
                throw new NotSupportedException("The collision shape has no supported mass integration.");
        }

        if (motion.m_type == (byte)MotionType.MOTION_SPHERE_INERTIA
            && Math.Max(iX, Math.Max(iY, iZ)) - Math.Min(iX, Math.Min(iY, iZ)) > Math.Max(iX, Math.Max(iY, iZ)) * 1e-6)
            throw new NotSupportedException("This motion type requires spherical inertia.");

        double mass;
        if (options.MassProperties == MassPropertyPolicy.RefitAtDensity)
        {
            if (options.DensityKilogramsPerCubicMetre is not { } density || !float.IsFinite(density) || density <= 0f)
                throw new ArgumentException("Refitting at density requires a positive density in kilograms per cubic metre.", nameof(options));
            mass = volume * density;
        }
        else
        {
            float inverseMass = motion.m_inertiaAndMassInv.W;
            if (!float.IsFinite(inverseMass) || inverseMass <= 0f)
                throw new InvalidOperationException("The body's stored motion has no positive authored mass.");
            mass = 1.0 / inverseMass;
        }

        double nativeInertiaScale = mass * SkyrimActorUnits.SquaredLengthScale;
        motion.m_inertiaAndMassInv = new Vector4(Invert(nativeInertiaScale * iX), Invert(nativeInertiaScale * iY),
            Invert(nativeInertiaScale * iZ), Invert(mass));
        var state = motion.m_motionState;
        var swept = state.m_sweptTransform;
        var local = SkyrimActorUnits.ToGameUnits(center);
        swept.m_centerOfMassLocal = new Vector4(local, swept.m_centerOfMassLocal.W);
        SetSweptPlacement(state);

        static float Invert(double value)
        {
            float inverse = (float)(1 / value);
            if (!float.IsFinite(inverse) || inverse <= 0f)
                throw new ArgumentException("The refitted mass or inertia cannot be represented by HKX inverse values.");
            return inverse;
        }
    }

    private static float ToNativeLength(float metres, bool allowZero)
    {
        float units = (float)(metres * SkyrimActorUnits.GameUnitsPerMetre);
        if (!float.IsFinite(units) || metres < 0 || (!allowZero && units <= 0f))
            throw new ArgumentException("The shape radius is outside the supported HKX range.");
        return units;
    }

    private static Vector3 Xyz(Vector4 value) => new(value.X, value.Y, value.Z);
    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}

internal partial class hkpShape
{
    /// \brief Copies a staged shape while retaining private values and unrelated child links.
    internal hkpShape CopyForColliderEdit() => (hkpShape)MemberwiseClone();
}

internal partial class hkpCollidable
{
    /// \brief Clears derived bounds and SPU geometry data while retaining the inline cache identity.
    internal void ClearShapeCaches()
    {
        m_boundingVolumeData.Clear();
        m_shapeSizeOnSpu = 0;
    }
}

internal partial class hkpCollidableBoundingVolumeData
{
    /// \brief Resets cached bounds and child AABB storage in the existing record.
    internal void Clear()
    {
        Array.Clear(m_min.Storage);
        Array.Clear(m_expansionMin.Storage);
        m_expansionShift = 0;
        Array.Clear(m_max.Storage);
        Array.Clear(m_expansionMax.Storage);
        m_padding = 0;
        m_numChildShapeAabbs = 0;
        m_capacityChildShapeAabbs = 0;
        m_childShapeAabbs = null;
        m_childShapeKeys = null;
    }
}

internal partial class hkpSingleShapeContainer
{
    /// \brief Copies an inline wrapper slot for a newly created wrapper occurrence.
    internal hkpSingleShapeContainer CopyForColliderEdit() => (hkpSingleShapeContainer)MemberwiseClone();
}

internal partial class hkpListShape
{
    /// \brief Reads the list enable mask, including lists authored with zero disabled children.
    internal bool IsColliderChildEnabled(int index) => m_numDisabledChildren == 0
        || index / 32 >= m_enabledChildren.Count || (m_enabledChildren[index / 32] & (1u << (index % 32))) != 0;
}

internal partial class hkpListShapeChildInfo
{
    /// \brief Copies an inline list slot for a newly created list occurrence.
    internal hkpListShapeChildInfo CopyForColliderEdit() => (hkpListShapeChildInfo)MemberwiseClone();

    /// \brief Updates the staged slot while retaining its identity and authored filter.
    internal void SetColliderShape(hkpShape shape)
    {
        m_shape = shape;
        m_shapeSize = 0;
        m_numChildShapes = 0;
    }
}

internal partial class hkpTransformShape
{
    internal void SetColliderChild(hkpShape shape)
    {
        m_childShape.m_childShape = shape;
        m_childShapeSize = 0;
    }
}

internal partial class hkpConvexTransformShapeBase
{
    internal void SetColliderChild(hkpConvexShape shape)
    {
        m_childShape.m_childShape = shape;
        m_childShapeSize = 0;
    }
}
