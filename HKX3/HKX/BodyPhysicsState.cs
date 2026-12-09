using System;
using System.Numerics;

namespace HKX3;

/// \brief A snapshot of the body's authored material, collision filter, and motion records.
public sealed record BodyPhysicsState(
    BodyMaterialState Material, CollisionFilterSpec Filter, uint NativeCollisionFilterInfo,
    BodyMotionState LiveMotion, BodyMotionState? SavedMotion);

/// \brief Authored material coefficients and response code. Unknown native response codes are retained.
public readonly record struct BodyMaterialState(
    float Friction, float Restitution, float RollingFrictionMultiplier, BodyResponseType ResponseType);

/// \brief Authored motion values in actor API units, with native values for packed and sentinel fields.
/// \details Mass and inertia are null if their stored inverses do not encode positive finite quantities.
/// The motion enum retains unknown native codes. Velocity cap bytes use native Havok packing.
public sealed record BodyMotionState(
    BodyMotionType MotionType, int NativeQualityIndex, float? MassKilograms,
    InertiaTensor? InertiaAtCenterOfMass, Vector4 NativeInverseInertiaAndMass, Vector3 CenterOfMassMetres,
    Vector3 LinearVelocityMetresPerSecond, Vector3 AngularVelocityDegreesPerSecond,
    float ObjectRadiusMetres, float LinearDamping, float AngularDamping, float GravityMultiplier,
    float TimeFactor, byte PackedMaxLinearVelocity, byte PackedMaxAngularVelocity)
{
    /// \brief The interpreted quality category, when the native index is a known category.
    public BodyQualityType? QualityType => NativeQualityIndex is >= 0 and <= sbyte.MaxValue
        && Enum.IsDefined((BodyQualityType)NativeQualityIndex) ? (BodyQualityType)NativeQualityIndex : null;
}
