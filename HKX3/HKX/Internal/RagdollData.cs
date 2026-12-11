using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace HKX3;

/// \brief Owns the read-only ragdoll bones, bodies, and constraint instances imported from HKX.
internal sealed class RagdollData
{
    internal sealed record BoneRecord(RagdollBone Handle, string ObjectId, string? Name, bool LockTranslation,
        RagdollBone? Parent, RigidBody? Body, BoneTransform Pose);
    private readonly BoneRecord[] _bones;

    /// \brief Builds the ragdoll from a validated instance and preserves handles across a checkpoint restore.
    internal RagdollData(PackFile pack, WeakReference<SkeletonModel> owner, hkaRagdollInstance instance, hkaSkeleton skeleton,
        RagdollData? previous = null)
    {
        Handle = previous?.Handle ?? new Ragdoll(owner);
        ObjectId = pack.GetAssignedObjectId(instance);
        SkeletonObjectId = pack.GetAssignedObjectId(skeleton);
        Name = skeleton.m_name;

        var bodiesBySource = new Dictionary<hkpRigidBody, RigidBody>(ReferenceEqualityComparer.Instance);
        var bodies = new RigidBody[instance.m_rigidBodies.Count];
        for (int index = 0; index < bodies.Length; index++)
        {
            var source = instance.m_rigidBodies[index]!;
            if (!bodiesBySource.TryGetValue(source, out var handle))
            {
                handle = previous?.Bodies[index] ?? new RigidBody(owner);
                bodiesBySource.Add(source, handle);
            }
            bodies[index] = handle;
        }
        Bodies = Array.AsReadOnly(bodies);

        var bones = new RagdollBone[skeleton.m_bones.Count];
        for (int index = 0; index < bones.Length; index++)
            bones[index] = previous?.Bones[index] ?? new RagdollBone(owner, index);
        _bones = new BoneRecord[bones.Length];
        for (int index = 0; index < bones.Length; index++)
        {
            var source = skeleton.m_bones[index];
            string boneId = pack.GetAssignedObjectId(source);
            int parent = skeleton.m_parentIndices[index];
            int body = instance.m_boneToRigidBodyMap[index];
            BoneTransform pose;
            try
            {
                pose = ArmaturePackFile.DecodePose(skeleton.m_referencePose[index]);
            }
            catch (InvalidDataException ex)
            {
                var nativeBody = body < 0 ? null : instance.m_rigidBodies[body];
                string binding = nativeBody is null ? string.Empty
                    : $" bound to rigid body '{nativeBody.m_name}' ({pack.GetAssignedObjectId(nativeBody)})";
                throw new InvalidDataException($"Ragdoll skeleton '{Name}' has an invalid reference pose at bone {index} "
                    + $"'{source.m_name}' ({boneId}){binding}. {ex.Message}", ex);
            }
            _bones[index] = new BoneRecord(bones[index], boneId, source.m_name,
                source.m_lockTranslation, parent == -1 ? null : bones[parent], body == -1 ? null : Bodies[body], pose);
        }
        Bones = Array.AsReadOnly(bones);

        var constraintsBySource = new Dictionary<hkpConstraintInstance, ConstraintInstance>(ReferenceEqualityComparer.Instance);
        var constraints = new ConstraintInstance[instance.m_constraints.Count];
        for (int index = 0; index < constraints.Length; index++)
        {
            var source = instance.m_constraints[index]!;
            if (!constraintsBySource.TryGetValue(source, out var handle))
            {
                handle = previous?.Constraints[index] ?? new ConstraintInstance(owner);
                constraintsBySource.Add(source, handle);
            }
            constraints[index] = handle;
        }
        Constraints = Array.AsReadOnly(constraints);
    }

    internal Ragdoll Handle { get; }
    internal string ObjectId { get; }
    internal string SkeletonObjectId { get; }
    internal string? Name { get; }
    internal IReadOnlyList<RagdollBone> Bones { get; }
    internal IReadOnlyList<RigidBody> Bodies { get; }
    internal IReadOnlyList<ConstraintInstance> Constraints { get; }

    internal BoneRecord GetBone(RagdollBone handle) => ReferenceEquals(_bones[handle.Slot].Handle, handle)
        ? _bones[handle.Slot] : throw new InvalidOperationException("The ragdoll bone is no longer available.");

    /// \brief Returns the composed model-space bone poses after validating their bound body frames.
    /// \throws InvalidDataException If a ragdoll reference frame is invalid or a bound body differs from its bone.
    internal BoneTransform?[] ValidateReferenceBodyPlacement()
    {
        var modelPose = SkeletonReferencePose.ReadModelPose(_bones.Length, index => _bones[index].Parent?.Slot ?? -1,
            index => _bones[index].Pose, (index, error) => throw new InvalidDataException(
                $"{PlacementSubject(_bones[index])} has an invalid model-space reference pose. {error.Message}", error));

        for (int index = 0; index < _bones.Length; index++)
        {
            var bone = _bones[index];
            if (bone.Body is not { } body)
                continue;

            RigidTransform bodyFrame;
            try
            {
                bodyFrame = body.GetReferenceModelTransform();
            }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException($"{PlacementSubject(bone)} has an invalid saved body frame. {error.Message}", error);
            }

            if (RagdollConsistency.BodyPlacementMismatch(modelPose[index]!.Value, bodyFrame, BodySubject(body)) is { } mismatch)
                throw new InvalidDataException($"{BoneSubject(bone)}: {mismatch}");
        }

        return modelPose;

        static string BoneSubject(BoneRecord bone) => $"Ragdoll bone '{bone.Name}' ({bone.ObjectId})";
        static string BodySubject(RigidBody body) => $"Rigid body '{body.Name}' ({body.ObjectId})";
        static string PlacementSubject(BoneRecord bone) => bone.Body is { } body
            ? $"{BoneSubject(bone)} bound to {BodySubject(body)}" : BoneSubject(bone);
    }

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
            PhysicsDataState.ValidateConstraintMembership(constraint, bodies, $"Ragdoll constraint {index}", "the ragdoll instance");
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
