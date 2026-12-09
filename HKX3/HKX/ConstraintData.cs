using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief A detached view of authored fields on a shared constraint definition.
public abstract record AuthoredConstraintData;

/// \brief Fields common to definition types with no additional authored projection.
public sealed record BaseConstraintData(string TypeName) : AuthoredConstraintData;

/// \brief Ordered local pivot positions relative to the instance's endpoint bodies.
public readonly record struct JointEndpointPivots(Vector3 AInMetres, Vector3 BInMetres);

/// \brief Ordered local orientation frames relative to the instance's endpoint bodies.
public readonly record struct JointEndpointRotations(Quaternion A, Quaternion B);

/// \brief An authored axis index and linear interval in metres.
public readonly record struct JointLinearLimit(byte Axis, float MinMetres, float MaxMetres);

/// \brief An authored angular interval with its axes and solver coefficient.
public readonly record struct JointAngularLimit(byte EnabledCode, byte Axis, float MinDegrees, float MaxDegrees, float TauFactor);

/// \brief An authored twist interval with the reference axis used for angle measurement.
public readonly record struct JointTwistLimit(JointAngularLimit Limit, byte ReferenceAxis);

/// \brief An authored cone or plane interval with its reference axis and measurement mode.
public readonly record struct JointConeLimit(JointAngularLimit Limit, byte ReferenceAxisInB, byte MeasurementMode);

/// \brief The three authored ragdoll angular limit rows.
public readonly record struct JointRagdollLimits(JointTwistLimit Twist, JointConeLimit Cone, JointConeLimit Plane);

/// \brief Authored angular friction with a torque cap in newton metres.
public readonly record struct JointAngularFriction(byte EnabledCode, byte FirstAxis, byte AxisCount, float MaxTorqueNewtonMetres);

/// \brief Authored linear friction with a force cap in newtons.
public readonly record struct JointLinearFriction(byte EnabledCode, byte Axis, float MaxForceNewtons);

/// \brief The basic hinge's body-local frames and free rotation axis.
public sealed record HingeConstraintData(JointEndpointFrames Frames, byte FreeRotationAxis) : AuthoredConstraintData;

/// \brief The limited hinge's body-local frames, rotation axis, angle limit, and friction.
public sealed record LimitedHingeConstraintData(JointEndpointFrames Frames, byte FreeRotationAxis,
    JointAngularLimit Limit, JointAngularFriction Friction) : AuthoredConstraintData;

/// \brief The ragdoll joint's body-local frames, angular limits, and friction.
public sealed record RagdollConstraintData(JointEndpointFrames Frames, JointRagdollLimits Limits,
    JointAngularFriction Friction) : AuthoredConstraintData;

/// \brief The authored pivots and ball-socket solver parameters.
public sealed record BallAndSocketConstraintData(JointEndpointPivots Pivots, byte SolvingMethod, byte BodiesToNotify,
    byte NativeVelocityStabilizationFactor, float NativeMaxImpulse, float InertiaStabilizationFactor) : AuthoredConstraintData;

/// \brief The authored stiff-spring pivots and rest length in metres.
public sealed record StiffSpringConstraintData(JointEndpointPivots Pivots, float RestLengthMetres) : AuthoredConstraintData;

/// \brief The authored point-to-plane frames and constrained axis.
public sealed record PointToPlaneConstraintData(JointEndpointFrames Frames, byte Axis) : AuthoredConstraintData;

/// \brief The authored local rotations and range of constrained axes.
public sealed record RotationalConstraintData(JointEndpointRotations Rotations, byte FirstConstrainedAxis,
    byte ConstrainedAxisCount) : AuthoredConstraintData;

/// \brief The authored hinge-limits rotations, free axis, and angular interval.
public sealed record HingeLimitsConstraintData(JointEndpointRotations Rotations, byte FreeRotationAxis,
    JointAngularLimit Limit) : AuthoredConstraintData;

/// \brief The authored ragdoll-limits rotations and angular intervals.
public sealed record RagdollLimitsConstraintData(JointEndpointRotations Rotations, JointRagdollLimits Limits) : AuthoredConstraintData;

/// \brief The authored prismatic frames, travel limits, constrained axes, and friction.
public sealed record PrismaticConstraintData(JointEndpointFrames Frames, JointLinearLimit Limit, JointLinearFriction Friction,
    byte LinearAxis0, byte LinearAxis1, byte FirstConstrainedAngularAxis, byte ConstrainedAngularAxisCount) : AuthoredConstraintData;

/// \brief The authored wheel suspension and steering frames, travel, and native solver values.
public sealed record WheelConstraintData(JointEndpointFrames SuspensionFrames, JointEndpointRotations SteeringRotations,
    JointLinearLimit Travel, byte SoftAxis, float NativeSoftTau, float NativeSoftDamping, byte LinearAxis1, byte LinearAxis2,
    byte FreeRotationAxis, Vector4 NativeInitialAxleInB, Vector4 NativeInitialSteeringAxisInB) : AuthoredConstraintData;

/// \brief The authored local and world pulley pivots, rope length, and leverage ratio.
public sealed record PulleyConstraintData(JointEndpointPivots LocalPivots, Vector3 FixedPivotAWorldMetres,
    Vector3 FixedPivotBWorldMetres, float RopeLengthMetres, float LeverageOnBodyB) : AuthoredConstraintData;

/// \brief The authored cog-wheel frames and radii. Metric radii are available in gear mode.
public sealed record CogWheelConstraintData(JointEndpointFrames Frames, bool IsScrew, float? RadiusAMetres,
    float? RadiusBMetres, float NativeRadiusA, float NativeRadiusB) : AuthoredConstraintData;

/// \brief The authored rack-and-pinion frames and native radius or screw pitch. Metric radius is available in gear mode.
public sealed record RackAndPinionConstraintData(JointEndpointFrames Frames, bool IsScrew, float? PinionRadiusMetres,
    float NativePinionRadiusOrScrewPitch) : AuthoredConstraintData;

/// \brief A detached view of the path and control fields stored by a point-to-path definition.
public sealed record PointToPathConstraintData(ConstraintCurveData? Path, float MaxFrictionForceNewtons,
    sbyte NativeAngularConstrainedDegreesOfFreedom) : AuthoredConstraintData;

/// \brief A curve's type and UUID within its skeleton model.
public record ConstraintCurveData(string TypeName, string ObjectId);

/// \brief A stored curve point's position and unprojected fourth vector lane.
public readonly record struct ConstraintCurvePoint(Vector3 PositionMetres, float NativeW);

/// \brief The stored point sequence and authored distance table, in metres.
public sealed record LinearConstraintCurveData(string ObjectId, float NativeSmoothingFactor, bool ClosedLoop,
    Vector4 NativeNonParallelDirection, IReadOnlyList<ConstraintCurvePoint> Points, IReadOnlyList<float> DistancesMetres)
    : ConstraintCurveData("hkpLinearParametricCurve", ObjectId);

/// \brief A shared child definition and the wrapper's native break threshold and behavior.
public sealed record BreakableConstraintData(Constraint? Child, float NativeSolverResultLimit, bool RemoveWhenBroken,
    bool RevertBackVelocityOnBreak, ushort NativeChildRuntimeSize, ushort NativeChildSolverResultCount) : AuthoredConstraintData;

/// \brief A shared child definition and its authored strength factor.
public sealed record MalleableConstraintData(Constraint? Child, float Strength) : AuthoredConstraintData;

/// \brief Native constraint instructions, operands, and motor slots in their stored order.
public sealed record GenericConstraintData(IReadOnlyList<int> Opcodes, IReadOnlyList<Vector4> NativeOperands,
    IReadOnlyList<ConstraintMotor?> Motors, int NativeMaxSchemaSize, int NativeSchemaSize, int NativeSolverResultCount,
    int NativeSolverTemporaryCount) : AuthoredConstraintData;

/// \brief The ball-socket chain's ordered links, native solver tuning, and error distance.
public sealed record BallSocketChainConstraintData(IReadOnlyList<JointEndpointPivots> Links, float NativeTau,
    float NativeDamping, float NativeCfm, float MaxErrorDistanceMetres) : AuthoredConstraintData;

/// \brief One stiff-spring chain link's authored pivots and rest length.
public readonly record struct StiffSpringChainLink(JointEndpointPivots Pivots, float RestLengthMetres);

/// \brief A stiff-spring chain's ordered links and native solver tuning.
public sealed record StiffSpringChainConstraintData(IReadOnlyList<StiffSpringChainLink> Links, float NativeTau,
    float NativeDamping, float NativeCfm) : AuthoredConstraintData;

/// \brief A powered chain link with authored frames, swap flag, and shared nullable motor references.
public readonly record struct PoweredChainLink(JointEndpointPivots Pivots, Quaternion NativeATc, Quaternion NativeBTc,
    bool SwitchBodies, IReadOnlyList<ConstraintMotor?> Motors);

/// \brief A powered chain's ordered links, native solver tuning, and error distance.
public sealed record PoweredChainConstraintData(IReadOnlyList<PoweredChainLink> Links, float NativeTau, float NativeDamping,
    float NativeLinearCfmAdd, float NativeLinearCfmMultiply, float NativeAngularCfmAdd, float NativeAngularCfmMultiply,
    float MaxErrorDistanceMetres) : AuthoredConstraintData;

/// \brief An authored chain action's identity and stored metadata.
public readonly record struct ConstraintChainActionData(string ObjectId, string? Name, ulong UserData);

/// \brief The UUID, type, and layout metadata of an authored modifier atom.
public readonly record struct ConstraintModifierInfo(string ObjectId, string TypeName, ushort NativeAtomType,
    ushort NativeAtomSize, ushort NativeChildSize, string? ChildAtomTypeName);

/// \brief A detached modifier snapshot. Opaque and fieldless modifiers expose this metadata alone.
public record ConstraintModifierData(ConstraintModifierInfo Info);

/// \brief Authored center-of-mass offsets and their unprojected fourth lanes.
public sealed record CenterOfMassConstraintModifierData(ConstraintModifierInfo Info, Vector3 DisplacementAMetres,
    Vector3 DisplacementBMetres, float NativeWA, float NativeWB) : ConstraintModifierData(Info);

/// \brief Authored mass and inertia multiplier vectors in their native lane order.
public sealed record MassConstraintModifierData(ConstraintModifierInfo Info, Vector4 NativeFactorA,
    Vector4 NativeFactorB) : ConstraintModifierData(Info);

/// \brief An authored moving-surface velocity and its unprojected fourth lane.
public sealed record MovingSurfaceConstraintModifierData(ConstraintModifierInfo Info, Vector3 VelocityMetresPerSecond,
    float NativeW) : ConstraintModifierData(Info);

/// \brief Maximum contact acceleration and the native solver tau coefficient.
public sealed record SoftContactConstraintModifierData(ConstraintModifierInfo Info, float MaxAccelerationMetresPerSecondSquared,
    float NativeTau) : ConstraintModifierData(Info);
