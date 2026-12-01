using System;

namespace HKX3;

/// \brief Indicates that the input does not use a supported Skyrim SE HKX format.
public sealed class HKXUnsupportedFormatException(string message) : NotSupportedException(message)
{
}
