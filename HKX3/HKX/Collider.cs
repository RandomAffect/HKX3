using System;
using System.Collections.Generic;

namespace HKX3;

/// \brief A weak view of a body's authored shape and placement.
public sealed class Collider
{
    private readonly WeakReference<SkeletonModel> _owner;
    internal RigidBody BodyHandle { get; }

    internal Collider(WeakReference<SkeletonModel> owner, RigidBody body)
    {
        _owner = owner;
        BodyHandle = body;
    }

    /// \brief The model-local UUID of the rigid body behind this collider.
    public string ObjectId
    {
        get
        {
            var data = GetData();
            return data.GetObjectId(data.GetNative(this));
        }
    }

    /// \brief The rigid body behind this collider.
    public RigidBody Body
    {
        get
        {
            GetData().GetNative(this);
            return BodyHandle;
        }
    }

    /// \brief The body's shape, if present.
    public Shape? Shape
    {
        get
        {
            var data = GetData();
            return data.GetShape(data.GetNative(this).m_collidable.m_shape);
        }
    }

    /// \brief The body's authored model-space placement.
    public RigidTransform ModelFromBody => Body.GetReferenceModelTransform();

    internal PhysicsDataState GetData() => _owner.TryGetTarget(out var model)
        ? model.GetPhysicsData() : throw new InvalidOperationException("The collider is no longer available.");
}

/// \brief A weak view of a body that belongs only to the companion system.
public sealed class NamedCollider
{
    internal Collider Handle { get; }

    internal NamedCollider(Collider collider) => Handle = collider;

    /// \brief The model-local UUID of this collider's companion rigid body.
    public string ObjectId => AsCollider().ObjectId;

    /// \brief The body's authored name.
    public string Name => AsCollider().Body.Name ?? "";

    /// \brief The common collider handle for this body.
    public Collider AsCollider() => Handle.GetData().GetNamedCollider(Handle) == this
        ? Handle : throw new InvalidOperationException("The named collider is no longer available.");
}

/// \brief A weak view of a body owned by the ragdoll.
public sealed class RagdollCollider
{
    internal Collider Handle { get; }

    internal RagdollCollider(Collider collider) => Handle = collider;

    /// \brief The model-local UUID of this collider's ragdoll rigid body.
    public string ObjectId => AsCollider().ObjectId;

    /// \brief The bones mapped to this body in ragdoll order.
    public IReadOnlyList<RagdollBone> Bones => Handle.GetData().GetColliderBones(this);

    /// \brief The common collider handle for this body.
    public Collider AsCollider()
    {
        Handle.GetData().GetColliderBones(this);
        return Handle;
    }
}
