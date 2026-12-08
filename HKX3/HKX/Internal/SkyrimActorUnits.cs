using System.Numerics;

namespace HKX3;

/// \brief Length conversion for the Skyrim SE actor HKX profile.
internal static class SkyrimActorUnits
{
    internal const double GameUnitsPerMetre = 69.99125;
    internal const double SquaredLengthScale = GameUnitsPerMetre * GameUnitsPerMetre;

    internal static Vector3 ToMetres(Vector3 gameUnits) => new(
        (float)(gameUnits.X / GameUnitsPerMetre), (float)(gameUnits.Y / GameUnitsPerMetre),
        (float)(gameUnits.Z / GameUnitsPerMetre));

    internal static Vector3 ToGameUnits(Vector3 metres) => new(
        (float)(metres.X * GameUnitsPerMetre), (float)(metres.Y * GameUnitsPerMetre),
        (float)(metres.Z * GameUnitsPerMetre));
}
