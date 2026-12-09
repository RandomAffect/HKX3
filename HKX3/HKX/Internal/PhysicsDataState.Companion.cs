using System;
using System.Linq;

namespace HKX3;

internal sealed partial class PhysicsDataState
{
    /// \brief Snapshots the companion belonging to this binding without assigning it the actor's unit profile.
    internal PhysicsCompanionState? GetCompanionState()
    {
        if (CompanionData is not { } data || CompanionSystem is not { } system)
            return null;

        var settings = data.m_worldCinfo is { } world ? new PhysicsWorldSettings(
            Identity(world), world.m_gravity, Bounds(world.m_broadPhaseWorldAabb),
            world.m_collisionTolerance, world.m_expectedMaxLinearVelocity,
            world.m_solverTau, world.m_solverDamp, world.m_solverIterations, world.m_solverMicrosteps,
            IdentityOrNull(world.m_collisionFilter)) : null;
        var actions = Array.AsReadOnly(system.m_actions.Select(action => action is null ? (PhysicsActionInfo?)null
            : new PhysicsActionInfo(Identity(action), action.m_name, action.m_userData)).ToArray());
        var phantoms = Array.AsReadOnly(system.m_phantoms.Select(ReadPhantom).ToArray());
        var contacts = system is hkpPhysicsSystemWithContacts stored
            ? Array.AsReadOnly(stored.m_contacts.Select(ReadContact).ToArray())
            : Array.AsReadOnly(Array.Empty<PhysicsContactAgent?>());
        return new PhysicsCompanionState(Identity(data), Identity(system), system.m_name, system.m_userData,
            system.m_active, settings, actions, phantoms, contacts);
    }

    private PhysicsPhantomInfo? ReadPhantom(hkpPhantom? phantom) => phantom is null ? null : new PhysicsPhantomInfo(
        Identity(phantom), phantom.m_name, phantom.m_userData, phantom.m_collidable.m_broadPhaseHandle.m_collisionFilterInfo,
        phantom is hkpAabbPhantom aabb ? Bounds(aabb.m_aabb) : null,
        phantom is hkpShapePhantom shape ? shape.m_motionState.m_transform : null,
        IdentityOrNull(phantom.m_collidable.m_shape));

    private PhysicsContactAgent? ReadContact(hkpSerializedAgentNnEntry? agent) => agent is null ? null : new PhysicsContactAgent(
        Identity(agent), IdentityOrNull(agent.m_bodyA), IdentityOrNull(agent.m_bodyB), agent.m_useEntityIds,
        agent.m_bodyAId, agent.m_bodyBId, agent.m_agentType, agent.m_version,
        Array.AsReadOnly(agent.m_contactPoints.Select(point =>
            new NativePhysicsContactPoint(Identity(point), point.m_position, point.m_separatingNormal)).ToArray()),
        Array.AsReadOnly(agent.m_propertiesStream.ToArray()));

    private HkxObjectIdentity Identity(IHavokObject value) => new(_pack.GetObjectId(value), value.GetType().Name);

    private HkxObjectIdentity? IdentityOrNull(IHavokObject? value) => value is null ? null : Identity(value);

    private static NativePhysicsBounds Bounds(hkAabb bounds) => new(bounds.m_min, bounds.m_max);
}
