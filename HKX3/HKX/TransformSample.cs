using System.Numerics;

namespace HKX3;

/// \brief Holds the optional transform channels for one track at one frame.
/// \param Translation XYZ translation or null to omit the channel.
/// \param Rotation XYZW quaternion or null to omit the channel.
/// \param Scale XYZ scale or null to omit the channel.
public readonly record struct TransformSample(
    Vector3? Translation = null,
    Quaternion? Rotation = null,
    Vector3? Scale = null)
{
    /// \brief Returns the supplied channels with identity values for omitted channels.
    public (Vector3 Translation, Quaternion Rotation, Vector3 Scale) Resolve() =>
        (Translation ?? Vector3.Zero, Rotation ?? Quaternion.Identity, Scale ?? Vector3.One);
}
