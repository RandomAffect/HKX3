using System;

namespace HKX3;

internal static class HavokHalf
{
    /// \brief Interprets the stored hkHalf bits as the high 16 bits of an IEEE binary32 value.
    internal static float ToSingle(ushort bits) => BitConverter.UInt32BitsToSingle((uint)bits << 16);
}
