using System;
using System.Numerics;

namespace HKX3;

internal static partial class SkeletonPhysicsEdits
{
    /// \brief Reads authored fields without normalizing motion types or changing packed data.
    internal static BodyPhysicsState ReadBody(hkpRigidBody body)
    {
        var material = body.m_material;
        var broadPhase = body.m_collidable.m_broadPhaseHandle;
        uint filterBits = broadPhase.m_collisionFilterInfo;
        CollisionFilterSpec filter = new((byte)(filterBits & 31), (ushort)(filterBits >> 16),
            (byte)((filterBits >> 5) & 31), (byte)((filterBits >> 10) & 31));
        var motion = body.m_motion;
        return new BodyPhysicsState(
            new BodyMaterialState(material.m_friction, material.m_restitution,
                DecodeHalf(material.m_rollingFrictionMultiplier), (BodyResponseType)material.m_responseType),
            filter, filterBits, ReadMotion(motion, broadPhase.m_objectQualityType),
            motion.m_savedMotion is { } saved ? ReadMotion(saved, motion.m_savedQualityTypeIndex) : null);
    }

    private static BodyMotionState ReadMotion(hkpMotion motion, int qualityIndex)
    {
        var inverse = motion.m_inertiaAndMassInv;
        const double inertiaScale = SkyrimActorUnits.SquaredLengthScale;
        float? xx = DecodeInverse(inverse.X, inertiaScale);
        float? yy = DecodeInverse(inverse.Y, inertiaScale);
        float? zz = DecodeInverse(inverse.Z, inertiaScale);
        var state = motion.m_motionState;
        return new BodyMotionState((BodyMotionType)motion.m_type, qualityIndex, DecodeInverse(inverse.W, 1d),
            xx.HasValue && yy.HasValue && zz.HasValue ? new InertiaTensor(xx.Value, yy.Value, zz.Value, 0f, 0f, 0f) : null,
            inverse, SkyrimActorUnits.ToMetres(Xyz(state.m_sweptTransform.m_centerOfMassLocal)),
            SkyrimActorUnits.ToMetres(Xyz(motion.m_linearVelocity)),
            new Vector3(ToDegrees(motion.m_angularVelocity.X), ToDegrees(motion.m_angularVelocity.Y), ToDegrees(motion.m_angularVelocity.Z)),
            (float)(state.m_objectRadius / SkyrimActorUnits.GameUnitsPerMetre),
            DecodeHalf(state.m_linearDamping), DecodeHalf(state.m_angularDamping), DecodeHalf(motion.m_gravityFactor),
            DecodeHalf(state.m_timeFactor), state.m_maxLinearVelocity, state.m_maxAngularVelocity);
    }

    private static float? DecodeInverse(float inverse, double scale)
    {
        if (!float.IsFinite(inverse) || inverse <= 0)
            return null;
        float value = (float)(1d / (inverse * scale));
        return float.IsFinite(value) && value > 0 ? value : null;
    }

    private static float DecodeHalf(Half value) => HavokHalf.ToSingle(BitConverter.HalfToUInt16Bits(value));

    /// \brief Applies one body's material, motion, mass, and group-filter patch.
    internal static void EditBody(hkpRigidBody body, BodyPhysicsEdit edit)
    {
        var motion = GetEditedMotion(body, edit.Motion);
        if (edit.Motion is { } motionEdit)
            EditMotion(body, motion, motionEdit);

        if (edit.MassKilograms.HasValue || edit.InertiaAtCenterOfMass.HasValue)
            SetMassProperties(motion, edit.MassKilograms, edit.InertiaAtCenterOfMass);
        if (edit.CenterOfMassMetres is { } center)
            SetCenterOfMassGameUnits(motion, SkyrimActorUnits.ToGameUnits(center));

        if (edit.Material is { } material)
            EditMaterial(body.m_material, material);
        if (edit.Filter is { } filter)
        {
            var handle = body.m_collidable.m_broadPhaseHandle;
            handle.m_collisionFilterInfo = EncodeCollisionFilter(filter, handle.m_collisionFilterInfo);
        }
    }

    /// \brief Resolves the authored live motion or a verified saved dynamic state selected for editing.
    internal static hkpMotion GetEditedMotion(hkpRigidBody body, BodyMotionEdit? edit)
    {
        if (edit?.UseSavedDynamicState != true)
            return body.m_motion;
        var saved = body.m_motion.m_savedMotion;
        if (saved is null || !IsDynamic((BodyMotionType)saved.m_type))
            throw new InvalidOperationException("The body has no saved dynamic motion to edit.");
        return saved;
    }

    private static void EditMotion(hkpRigidBody body, hkpMotion motion, BodyMotionEdit edit)
    {
        var type = (BodyMotionType)motion.m_type;
        BodyQualityType? quality = edit.QualityType;
        if (edit.MotionType is { } requested && requested != type)
        {
            if (edit.UseSavedDynamicState || !IsInfiniteMass(type) || !IsInfiniteMass(requested)
                || motion.m_inertiaAndMassInv != Vector4.Zero)
                throw new NotSupportedException($"The HKX motion transition from {type} to {requested} is unsupported for this body.");
            motion.m_type = (byte)requested;
            motion.m_linearVelocity = ReplaceXyz(motion.m_linearVelocity, Vector3.Zero);
            motion.m_angularVelocity = ReplaceXyz(motion.m_angularVelocity, Vector3.Zero);
            type = requested;
            quality ??= type == BodyMotionType.Fixed ? BodyQualityType.Fixed : BodyQualityType.Keyframed;
        }
        if (quality is { } value)
        {
            bool compatible = type switch
            {
                BodyMotionType.Fixed => value == BodyQualityType.Fixed,
                BodyMotionType.Keyframed => value is BodyQualityType.Keyframed or BodyQualityType.KeyframedReporting,
                _ => IsDynamic(type) && (sbyte)value >= (sbyte)BodyQualityType.Debris
                    && (sbyte)value <= (sbyte)BodyQualityType.Character
            };
            if (!compatible)
                throw new ArgumentException($"Collision quality {value} is incompatible with {type} motion.", nameof(edit));
            if (edit.UseSavedDynamicState)
                body.m_motion.m_savedQualityTypeIndex = (ushort)value;
            else
                body.m_collidable.m_broadPhaseHandle.m_objectQualityType = (sbyte)value;
        }

        if (edit.LinearDamping is float linearDamping)
            motion.m_motionState.m_linearDamping = HavokHalf.FromSingle(RequireNonnegative(linearDamping, nameof(edit)));
        if (edit.AngularDamping is float angularDamping)
            motion.m_motionState.m_angularDamping = HavokHalf.FromSingle(RequireNonnegative(angularDamping, nameof(edit)));
        if (edit.GravityMultiplier is float gravity)
            motion.m_gravityFactor = HavokHalf.FromSingle(RequireFinite(gravity, nameof(edit)));

        if (edit.LinearVelocityMetresPerSecond is { } linear)
            motion.m_linearVelocity = SetVelocity(motion.m_linearVelocity, SkyrimActorUnits.ToGameUnits(linear), type);
        if (edit.AngularVelocityDegreesPerSecond is { } angular)
            motion.m_angularVelocity = SetVelocity(motion.m_angularVelocity,
                new Vector3(ToRadians(angular.X), ToRadians(angular.Y), ToRadians(angular.Z)), type);
    }

    private static bool IsDynamic(BodyMotionType type) => type is BodyMotionType.Dynamic or BodyMotionType.BoxInertia
        or BodyMotionType.SphereInertia or BodyMotionType.ThinBoxInertia or BodyMotionType.Character;

    private static bool IsInfiniteMass(BodyMotionType type) => type is BodyMotionType.Fixed or BodyMotionType.Keyframed;

    private static Vector4 SetVelocity(Vector4 stored, Vector3 value, BodyMotionType type)
    {
        RequireFiniteVector(value, nameof(value));
        if (type == BodyMotionType.Fixed && value != Vector3.Zero)
            throw new ArgumentException("Fixed bodies cannot have nonzero authored velocities.", nameof(value));
        return ReplaceXyz(stored, value);
    }

    private static void SetMassProperties(hkpMotion motion, float? mass, InertiaTensor? inertia)
    {
        var type = (BodyMotionType)motion.m_type;
        if (!IsDynamic(type))
            throw new NotSupportedException("Mass and inertia require dynamic motion. Select its saved dynamic state when present.");

        var inverse = motion.m_inertiaAndMassInv;
        if (mass is float kilograms)
            inverse.W = EncodeInverse(kilograms, 1d, nameof(mass));
        if (inertia is { } tensor)
        {
            if (tensor.XY != 0 || tensor.XZ != 0 || tensor.YZ != 0)
                throw new NotSupportedException("The HKX motion representation cannot encode off-diagonal inertia.");
            if (type == BodyMotionType.SphereInertia && (tensor.XX != tensor.YY || tensor.XX != tensor.ZZ))
                throw new ArgumentException("Sphere inertia motion requires equal principal moments.", nameof(inertia));
            inverse.X = EncodeInverse(tensor.XX, SkyrimActorUnits.SquaredLengthScale, nameof(inertia));
            inverse.Y = EncodeInverse(tensor.YY, SkyrimActorUnits.SquaredLengthScale, nameof(inertia));
            inverse.Z = EncodeInverse(tensor.ZZ, SkyrimActorUnits.SquaredLengthScale, nameof(inertia));
        }
        motion.m_inertiaAndMassInv = inverse;
    }

    /// \brief Converts a positive mass or principal moment to its finite, nonzero HKX inverse.
    internal static float EncodeInverse(double value, double scale, string parameterName)
    {
        if (!double.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(parameterName, "Mass and principal moments must be positive and finite.");
        float inverse = (float)(1d / (value * scale));
        if (!float.IsFinite(inverse) || inverse <= 0)
            throw new ArgumentOutOfRangeException(parameterName, "The inverse value cannot be stored in the HKX motion.");
        return inverse;
    }

    /// \brief Updates authored local and swept centers without changing the body's placement.
    internal static void SetCenterOfMassGameUnits(hkpMotion motion, Vector3 local)
    {
        var state = motion.m_motionState;
        var sweep = state.m_sweptTransform;
        RequireFiniteVector(local, nameof(local));
        var current = Vector3.Transform(local, state.m_transform);
        RequireFiniteVector(current, nameof(local));

        var oldLocal = Xyz(sweep.m_centerOfMassLocal);
        var previous = Xyz(sweep.m_centerOfMass0);
        // Preserve the swept start's body origin by applying the change in its own frame.
        float previousRotationLength = sweep.m_rotation0.LengthSquared();
        if (float.IsFinite(previousRotationLength) && previousRotationLength > 0)
            previous += Vector3.Transform(local - oldLocal, Quaternion.Normalize(sweep.m_rotation0));
        else
        {
            var authored = RagdollData.DecodeRigidTransform(state.m_transform, "Body motion");
            sweep.m_rotation0 = authored.Rotation;
            previous = current;
        }
        float currentRotationLength = sweep.m_rotation1.LengthSquared();
        if (!float.IsFinite(currentRotationLength) || currentRotationLength == 0)
            sweep.m_rotation1 = RagdollData.DecodeRigidTransform(state.m_transform, "Body motion").Rotation;
        RequireFiniteVector(previous, nameof(local));
        sweep.m_centerOfMassLocal = ReplaceXyz(sweep.m_centerOfMassLocal, local);
        sweep.m_centerOfMass0 = ReplaceXyz(sweep.m_centerOfMass0, previous);
        sweep.m_centerOfMass1 = ReplaceXyz(sweep.m_centerOfMass1, current);
    }

    private static Vector3 Xyz(Vector4 value) => new(value.X, value.Y, value.Z);

    private static Vector4 ReplaceXyz(Vector4 stored, Vector3 value) => new(value, stored.W);

    private static void RequireFiniteVector(Vector3 value, string parameterName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
            throw new ArgumentOutOfRangeException(parameterName, "The supplied vector must be finite in HKX units.");
    }

    private static void EditMaterial(hkpMaterial material, BodyMaterialEdit edit)
    {
        if (edit.Friction is float friction)
            material.m_friction = RequireNonnegative(friction, nameof(edit));
        if (edit.Restitution is float restitution)
            material.m_restitution = RequireUnitInterval(restitution, nameof(edit));
        if (edit.RollingFrictionMultiplier is float rolling)
            material.m_rollingFrictionMultiplier = HavokHalf.FromSingle(RequireNonnegative(rolling, nameof(edit)));
        if (edit.ResponseType is { } response)
        {
            if (!Enum.IsDefined(response))
                throw new ArgumentOutOfRangeException(nameof(edit), "The contact response mode is invalid.");
            material.m_responseType = (sbyte)response;
        }
    }

    private static uint EncodeCollisionFilter(CollisionFilterSpec filter, uint previous)
    {
        if (filter.Layer > 31 || filter.SubsystemId > 31 || filter.SubsystemDontCollideWith > 31)
            throw new ArgumentOutOfRangeException(nameof(filter), "Layer and subsystem fields are five-bit Havok group-filter values.");

        // Bit 15 is outside the hkpGroupFilter fields and retains its authored value.
        uint reserved = previous & (1u << 15);
        return reserved | filter.Layer | ((uint)filter.SubsystemId << 5)
            | ((uint)filter.SubsystemDontCollideWith << 10) | ((uint)filter.SystemGroup << 16);
    }
}
