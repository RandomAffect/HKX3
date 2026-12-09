using System;
using System.Numerics;

namespace HKX3;

/// \brief A rigid transform expressed in metres and a unit XYZW quaternion.
public readonly record struct RigidTransform(Vector3 TranslationMetres, Quaternion Rotation);

/// \brief A weak handle to a ragdoll or system-only rigid body.
public sealed class RigidBody
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal RigidBody(WeakReference<SkeletonModel> owner) => _owner = owner;

    /// \brief The model-local UUID of the serialized rigid body.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The authored rigid-body name, if present.
    public string? Name => GetRecord().m_name;

    /// \brief The authored model-from-body transform in API units.
    public RigidTransform GetReferenceModelTransform()
    {
        var body = GetRecord();
        return RagdollData.DecodeRigidTransform(body.m_motion.m_motionState.m_transform, $"Rigid body '{body.m_name}'");
    }

    /// \brief Reads the authored body data independently of its rigid transform and collision geometry.
    public BodyPhysicsState GetPhysicsState() => SkeletonPhysicsEdits.ReadBody(GetRecord());

    private hkpRigidBody GetRecord() => GetData().GetNative(this);

    private PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The rigid body is no longer available.");
}
