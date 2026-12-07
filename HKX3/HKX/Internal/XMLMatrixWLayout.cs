using System;

namespace HKX3;

/// \brief Lists the zero-based rows whose W values are absent from each XML tuple format.
/// \details The row order is also the order of the values in the wcomponents attribute.
internal static class XMLMatrixWLayout
{
    internal const string AttributeName = "wcomponents";
    internal const int WColumn = 3;

    internal static ReadOnlySpan<int> Matrix3 => [0, 1, 2];
    internal static ReadOnlySpan<int> QSTransform => [0, 2];
    internal static ReadOnlySpan<int> Transform => [0, 1, 2, 3];
}
