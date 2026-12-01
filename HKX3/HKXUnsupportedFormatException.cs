using System;

namespace HKX3;

/// \brief Indicates that HKX3 cannot read the input format, packfile layout, or binary section content.
public sealed class HKXUnsupportedFormatException(string message) : NotSupportedException(message)
{
}
