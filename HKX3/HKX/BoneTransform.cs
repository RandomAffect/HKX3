using System;
using System.Numerics;

namespace HKX3;

/// \brief A parent-local transform with translation in metres, XYZW rotation, and dimensionless scale.
public readonly record struct BoneTransform(Vector3 TranslationMetres, Quaternion Rotation, Vector3 Scale)
{
    /// \brief Constructs a transform from a unit axis and an angle in degrees.
    public static BoneTransform FromAxisAngleDegrees(Vector3 translationMetres, Vector3 unitAxis, float angleDegrees,
        Vector3 scale)
    {
        float lengthSquared = unitAxis.LengthSquared();
        if (!float.IsFinite(lengthSquared) || MathF.Abs(lengthSquared - 1f) > 1e-5f)
            throw new ArgumentException("The rotation axis must be a finite unit vector.", nameof(unitAxis));
        if (!float.IsFinite(angleDegrees))
            throw new ArgumentOutOfRangeException(nameof(angleDegrees), "The rotation angle must be finite.");

        var rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(unitAxis), angleDegrees * (MathF.PI / 180f));
        return new BoneTransform(translationMetres, rotation, scale);
    }
}
