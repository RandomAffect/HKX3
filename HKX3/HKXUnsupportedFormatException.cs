using System;

namespace HKX3;

/// \brief Indicates that HKX3 cannot read the input format, packfile layout, or binary section content.
public sealed class HKXUnsupportedFormatException : NotSupportedException
{
    public HKXUnsupportedFormatException(string message) : base(message) { }

    internal HKXUnsupportedFormatException(string message, Exception innerException) : base(message, innerException) { }
}
