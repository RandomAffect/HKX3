using System;

namespace HKX3;

internal static class HavokTransformW
{
    /// \brief Canonical hkTransform W components in row order, with positive zero in the rotation rows.
    internal static ReadOnlySpan<float> Defaults => [0f, 0f, 0f, 1f];
}
