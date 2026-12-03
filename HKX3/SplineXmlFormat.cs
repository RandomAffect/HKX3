namespace HKX3;

/// \brief Selects how spline animation payloads are represented in packfile XML.
public enum SplineXmlFormat
{
    /// \brief Keeps the stored payload as a byte array.
    Packed,

    /// \brief Writes lossless records and requires every spline to support exact replay.
    Structured
}
