using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief The model-local UUID and native class of a stored Havok object.
public readonly record struct HkxObjectIdentity(string ObjectId, string TypeName);

/// \brief A snapshot of the bound companion system and its stored settings and diagnostic records.
/// \details Optional action, phantom, and contact links retain their authored slot order and nulls.
public sealed record PhysicsCompanionState(
    HkxObjectIdentity PhysicsData, HkxObjectIdentity System, string? Name, ulong UserData, bool IsActive,
    PhysicsWorldSettings? WorldSettings, IReadOnlyList<PhysicsActionInfo?> Actions,
    IReadOnlyList<PhysicsPhantomInfo?> Phantoms, IReadOnlyList<PhysicsContactAgent?> Contacts);

/// \brief An authored axis-aligned bounding box in the enclosing record's native coordinates.
public readonly record struct NativePhysicsBounds(Vector4 Min, Vector4 Max);

/// \brief Authored world settings. Length-dependent fields use the serialized world's native unit profile.
public sealed record PhysicsWorldSettings(
    HkxObjectIdentity Identity, Vector4 NativeGravity, NativePhysicsBounds NativeBroadPhaseBounds,
    float NativeCollisionTolerance, float NativeExpectedMaxLinearVelocity,
    float SolverTau, float SolverDamping, int SolverIterations, int SolverMicrosteps,
    HkxObjectIdentity? CollisionFilter);

/// \brief The common authored fields of an action.
public readonly record struct PhysicsActionInfo(HkxObjectIdentity Identity, string? Name, ulong UserData);

/// \brief Authored phantom metadata and bounds or placement when its class stores them.
/// \details The placement, bounds, and filter retain their native representation.
public sealed record PhysicsPhantomInfo(
    HkxObjectIdentity Identity, string? Name, ulong UserData, uint NativeCollisionFilterInfo,
    NativePhysicsBounds? NativeBounds, Matrix4x4? NativeTransform, HkxObjectIdentity? Shape);

/// \brief A stored contact-agent record for inspection. Its data describes the serialized state.
public sealed record PhysicsContactAgent(
    HkxObjectIdentity Identity, HkxObjectIdentity? BodyA, HkxObjectIdentity? BodyB,
    bool UsesEntityIds, ulong NativeBodyAId, ulong NativeBodyBId, sbyte NativeAgentType, uint Version,
    IReadOnlyList<NativePhysicsContactPoint> ContactPoints, IReadOnlyList<byte> NativeProperties);

/// \brief A contact point with its original vector lanes and its own model-local identity.
public readonly record struct NativePhysicsContactPoint(
    HkxObjectIdentity Identity, Vector4 Position, Vector4 SeparatingNormal);
