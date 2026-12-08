using System.Numerics;

namespace HKX3;

/// \brief A symmetric body-local inertia tensor about the center of mass, in kg·m².
public readonly record struct InertiaTensor(float XX, float YY, float ZZ, float XY, float XZ, float YZ);

/// \brief An edit to one body. Omitted values retain their authored fields.
public sealed record BodyPhysicsEdit(
    RigidBody Body, float? MassKilograms = null,
    InertiaTensor? InertiaAtCenterOfMass = null, Vector3? CenterOfMassMetres = null,
    BodyMaterialEdit? Material = null, BodyMotionEdit? Motion = null,
    CollisionFilterSpec? Filter = null);

/// \brief Material coefficients and contact response for a body.
public sealed record BodyMaterialEdit(float? Friction = null, float? Restitution = null,
    float? RollingFrictionMultiplier = null, BodyResponseType? ResponseType = null);

/// \brief Contact response modes supported by the HKX body material.
public enum BodyResponseType : sbyte
{
    SimpleContact = (sbyte)ResponseType.RESPONSE_SIMPLE_CONTACT,
    Reporting = (sbyte)ResponseType.RESPONSE_REPORTING,
    None = (sbyte)ResponseType.RESPONSE_NONE
}

/// \brief Motion fields for the live or saved dynamic motion selected by UseSavedDynamicState.
public sealed record BodyMotionEdit(
    BodyMotionType? MotionType = null, BodyQualityType? QualityType = null,
    float? LinearDamping = null, float? AngularDamping = null, float? GravityMultiplier = null,
    Vector3? LinearVelocityMetresPerSecond = null, Vector3? AngularVelocityDegreesPerSecond = null,
    bool UseSavedDynamicState = false);

/// \brief Motion representations used by Skyrim SE HKX bodies.
public enum BodyMotionType : byte
{
    Dynamic = (byte)MotionType.MOTION_DYNAMIC,
    SphereInertia = (byte)MotionType.MOTION_SPHERE_INERTIA,
    BoxInertia = (byte)MotionType.MOTION_BOX_INERTIA,
    Keyframed = (byte)MotionType.MOTION_KEYFRAMED,
    Fixed = (byte)MotionType.MOTION_FIXED,
    ThinBoxInertia = (byte)MotionType.MOTION_THIN_BOX_INERTIA,
    Character = (byte)MotionType.MOTION_CHARACTER
}

/// \brief Collision quality categories used by Skyrim SE HKX bodies.
public enum BodyQualityType : sbyte
{
    Fixed = 0,
    Keyframed = 1,
    Debris = 2,
    DebrisSimpleToi = 3,
    Moving = 4,
    Critical = 5,
    Bullet = 6,
    User = 7,
    Character = 8,
    KeyframedReporting = 9
}

/// \brief Havok group filter fields for the HKX preview profile.
public readonly record struct CollisionFilterSpec(byte Layer, ushort SystemGroup = 0,
    byte SubsystemId = 0, byte SubsystemDontCollideWith = 0);

/// \brief Type-specific angular limits in degrees.
public abstract record JointLimits;

/// \brief Minimum and maximum angles for a limited hinge.
public sealed record HingeLimits(float MinDegrees, float MaxDegrees) : JointLimits;

/// \brief Cone half-angle and signed plane and twist limits for a ragdoll joint.
public sealed record RagdollLimits(float ConeMaxDegrees, float PlaneMinDegrees, float PlaneMaxDegrees,
    float TwistMinDegrees, float TwistMaxDegrees) : JointLimits;

/// \brief A patch to a shared joint definition and its authored body-local frames.
public sealed record JointPhysicsEdit(Constraint Definition, JointEndpointFrames? Frames = null,
    JointLimits? Limits = null, float? MaxFrictionTorqueNewtonMetres = null);

/// \brief One motor slot on a constraint definition.
public readonly record struct MotorSlot(Constraint Constraint, int Index);

/// \brief Assigns or clears one motor slot without changing the constraint's inline controls.
public sealed record MotorLinkEdit(MotorSlot Slot, ConstraintMotor? Motor);

/// \brief Assigns one authored definition to a joint instance.
public sealed record ConstraintDefinitionLinkEdit(ConstraintInstance Joint, Constraint Definition);

/// \brief Authored parameters for a supported motor type.
public abstract record ConstraintMotorDefinition;

/// \brief Parameters for a position motor in an angular joint slot.
public sealed record PositionConstraintMotorDefinition(float MinTorqueNewtonMetres, float MaxTorqueNewtonMetres,
    float Tau, float Damping, float ProportionalRecoveryVelocity,
    float ConstantRecoveryVelocityDegreesPerSecond) : ConstraintMotorDefinition;

/// \brief Optional parameters for an edit to a supported motor type.
public abstract record ConstraintMotorPatch;

/// \brief Optional changes to a position motor in an angular joint slot.
public sealed record PositionConstraintMotorPatch(float? MinTorqueNewtonMetres = null, float? MaxTorqueNewtonMetres = null,
    float? Tau = null, float? Damping = null, float? ProportionalRecoveryVelocity = null,
    float? ConstantRecoveryVelocityDegreesPerSecond = null) : ConstraintMotorPatch;
