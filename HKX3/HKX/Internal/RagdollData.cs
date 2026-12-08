using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

/// \brief Owns the read-only ragdoll bones, bodies, and constraint instances imported from HKX.
internal sealed class RagdollData
{
    internal sealed record BoneRecord(RagdollBone Handle, string? Name, bool LockTranslation, RagdollBone? Parent,
        RigidBody? Body, BoneTransform Pose);
    internal sealed record BodyRecord(RigidBody Handle, string? Name, Matrix4x4 Transform);
    internal sealed record ConstraintRecord(ConstraintInstance Handle, string? Name, byte Priority,
        (RigidBody A, RigidBody B) Endpoints, string DefinitionType, (Matrix4x4 A, Matrix4x4 B)? Frames);

    private readonly BoneRecord[] _bones;
    private readonly BodyRecord[] _bodies;
    private readonly ConstraintRecord[] _constraints;

    /// \brief Builds the ragdoll from a validated instance and preserves handles across a checkpoint restore.
    internal RagdollData(WeakReference<SkeletonModel> owner, hkaRagdollInstance instance, hkaSkeleton skeleton,
        RagdollData? previous = null)
    {
        Handle = previous?.Handle ?? new Ragdoll(owner);
        Name = skeleton.m_name;

        var bodiesBySource = new Dictionary<hkpRigidBody, BodyRecord>(ReferenceEqualityComparer.Instance);
        _bodies = new BodyRecord[instance.m_rigidBodies.Count];
        for (int index = 0; index < _bodies.Length; index++)
        {
            var source = instance.m_rigidBodies[index]!;
            if (!bodiesBySource.TryGetValue(source, out var record))
            {
                var handle = previous?.Bodies[index] ?? new RigidBody(owner, index);
                record = new BodyRecord(handle, source.m_name, source.m_motion.m_motionState.m_transform);
                bodiesBySource.Add(source, record);
            }
            _bodies[index] = record;
        }
        Bodies = Array.AsReadOnly(Array.ConvertAll(_bodies, body => body.Handle));

        var bones = new RagdollBone[skeleton.m_bones.Count];
        for (int index = 0; index < bones.Length; index++)
            bones[index] = previous?.Bones[index] ?? new RagdollBone(owner, index);
        _bones = new BoneRecord[bones.Length];
        for (int index = 0; index < bones.Length; index++)
        {
            var source = skeleton.m_bones[index];
            int parent = skeleton.m_parentIndices[index];
            int body = instance.m_boneToRigidBodyMap[index];
            BoneTransform pose;
            try
            {
                pose = ArmaturePackFile.DecodePose(skeleton.m_referencePose[index]);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"Ragdoll skeleton '{Name}' has an invalid reference pose at bone {index}.", ex);
            }
            _bones[index] = new BoneRecord(bones[index], source.m_name, source.m_lockTranslation,
                parent == -1 ? null : bones[parent], body == -1 ? null : Bodies[body], pose);
        }
        Bones = Array.AsReadOnly(bones);

        var constraintsBySource = new Dictionary<hkpConstraintInstance, ConstraintRecord>(ReferenceEqualityComparer.Instance);
        _constraints = new ConstraintRecord[instance.m_constraints.Count];
        for (int index = 0; index < _constraints.Length; index++)
        {
            var source = instance.m_constraints[index]!;
            if (!constraintsBySource.TryGetValue(source, out var record))
            {
                var handle = previous?.Constraints[index] ?? new ConstraintInstance(owner, index);
                var definition = source.m_data!;
                var transforms = definition switch
                {
                    hkpRagdollConstraintData ragdoll => ragdoll.m_atoms.m_transforms,
                    hkpHingeConstraintData hinge => hinge.m_atoms.m_transforms,
                    hkpLimitedHingeConstraintData limitedHinge => limitedHinge.m_atoms.m_transforms,
                    _ => null
                };
                record = new ConstraintRecord(handle, source.m_name, source.m_priority,
                    (bodiesBySource[(hkpRigidBody)source[0]!].Handle, bodiesBySource[(hkpRigidBody)source[1]!].Handle),
                    definition.GetType().Name, transforms is null ? null : (transforms.m_transformA, transforms.m_transformB));
                constraintsBySource.Add(source, record);
            }
            _constraints[index] = record;
        }
        Constraints = Array.AsReadOnly(Array.ConvertAll(_constraints, constraint => constraint.Handle));
    }

    internal Ragdoll Handle { get; }
    internal string? Name { get; }
    internal IReadOnlyList<RagdollBone> Bones { get; }
    internal IReadOnlyList<RigidBody> Bodies { get; }
    internal IReadOnlyList<ConstraintInstance> Constraints { get; }

    internal BoneRecord GetBone(RagdollBone handle) => ReferenceEquals(_bones[handle.Slot].Handle, handle)
        ? _bones[handle.Slot] : throw new InvalidOperationException("The ragdoll bone is no longer available.");

    internal BodyRecord GetBody(RigidBody handle) => ReferenceEquals(_bodies[handle.Slot].Handle, handle)
        ? _bodies[handle.Slot] : throw new InvalidOperationException("The rigid body is no longer available.");

    internal ConstraintRecord GetConstraint(ConstraintInstance handle) => ReferenceEquals(_constraints[handle.Slot].Handle, handle)
        ? _constraints[handle.Slot] : throw new InvalidOperationException("The constraint instance is no longer available.");

    /// \brief Resolves the required ragdoll skeleton and validates owner-local bone, body, and joint links.
    internal static hkaSkeleton Validate(hkaRagdollInstance instance)
    {
        var skeleton = instance.m_skeleton ?? throw new InvalidDataException("The ragdoll instance has no skeleton.");
        SkeletonAssetProfile.ValidateHierarchy(skeleton);

        var bodyMap = instance.m_boneToRigidBodyMap;
        if (bodyMap.Count != skeleton.m_bones.Count)
            throw new InvalidDataException($"The ragdoll boneToRigidBodyMap has {bodyMap.Count} entries for {skeleton.m_bones.Count} bones.");

        var bodies = new HashSet<hkpRigidBody>(ReferenceEqualityComparer.Instance);
        for (int index = 0; index < instance.m_rigidBodies.Count; index++)
        {
            var body = instance.m_rigidBodies[index]
                ?? throw new InvalidDataException($"Ragdoll rigidBodies[{index}] is null.");
            bodies.Add(body);
        }

        for (int index = 0; index < bodyMap.Count; index++)
        {
            int slot = bodyMap[index];
            if (slot < -1 || slot >= instance.m_rigidBodies.Count)
                throw new InvalidDataException($"Ragdoll boneToRigidBodyMap[{index}] references invalid rigid-body slot {slot}.");
        }

        for (int index = 0; index < instance.m_constraints.Count; index++)
        {
            var constraint = instance.m_constraints[index]
                ?? throw new InvalidDataException($"Ragdoll constraint {index} is null.");
            for (int endpoint = 0; endpoint < 2; endpoint++)
            {
                if (constraint[endpoint] is not hkpRigidBody body || !bodies.Contains(body))
                    throw new InvalidDataException($"Ragdoll constraint {index} endpoint {endpoint} does not reference a body in the ragdoll instance.");
            }
            if (constraint.m_data is null)
                throw new InvalidDataException($"Ragdoll constraint {index} has no definition.");
        }

        return skeleton;
    }

    /// \brief Converts a stored Havok hkTransform to a rigid pose in API units.
    internal static RigidTransform DecodeRigidTransform(Matrix4x4 transform, string location)
    {
        var translation = SkyrimActorUnits.ToMetres(transform.Translation);
        if (!float.IsFinite(translation.X) || !float.IsFinite(translation.Y) || !float.IsFinite(translation.Z))
            throw new InvalidDataException($"{location} has a non-finite translation.");

        // Havok stores basis columns as tuples. The codec's tuple rows already match Numerics' row-vector convention.
        var rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(transform));
        var rigidBasis = Matrix4x4.CreateFromQuaternion(rotation);
        const float basisToleranceSquared = 1e-6f;
        for (int row = 0; row < 3; row++)
        {
            var stored = new Vector3(transform[row, 0], transform[row, 1], transform[row, 2]);
            var rigid = new Vector3(rigidBasis[row, 0], rigidBasis[row, 1], rigidBasis[row, 2]);
            if (!(Vector3.DistanceSquared(stored, rigid) <= basisToleranceSquared))
                throw new InvalidDataException($"{location} has a basis that cannot be represented as a rigid rotation.");
        }
        return new RigidTransform(translation, rotation);
    }
}
