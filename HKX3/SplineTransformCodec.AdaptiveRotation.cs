using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    private static void ValidateAdaptiveRotationControl(Vector4 fitted, ReadOnlySpan<byte> packed,
        RotationQuantization quantization, string context)
    {
        double length = Math.Sqrt(CompressionDot(fitted, fitted));
        if (!(length > 0d && double.IsFinite(length)))
            throw Invalid(context, "the fitted rotation control is zero or nonfinite.");
        Quaternion decoded = DecodeQuaternion(packed, quantization);
        Vector4 unpacked = new(decoded.X, decoded.Y, decoded.Z, decoded.W);
        double cosine = CompressionDot(fitted, unpacked) / (length * Math.Sqrt(CompressionDot(unpacked, unpacked)));

        // Three retained errors of one 40-bit step and the reconstructed lane give
        // a chord bound of about 0.00120, with a margin for binary32 rounding.
        double maximumControlChord = quantization == RotationQuantization.THREECOMP40 ? 0.00125 : 0.001;
        if (!(cosine >= 1d - maximumControlChord * maximumControlChord / 2d))
            throw Invalid(context, "the packed rotation control does not preserve the fitted orientation and sign.");
    }

    /// \brief Measures the raw blend norm at source and half frames and angular error at source frames.
    /// \details The angle uses sign-aligned controls as in the decoder. The raw norm uses the stored control signs.
    internal static (double MinimumRawNorm, double MaximumAngularErrorRadians) MeasureAdaptiveRotation(
        SplineRotationRecord? rotation, IReadOnlyList<Vector4> samples, string context,
        RotationQuantization quantization = RotationQuantization.THREECOMP48)
    {
        var vector = rotation?.KnotVector;
        Quaternion[] raw = rotation is null ? [Quaternion.Identity]
            : DecodeRotationControls(rotation, quantization, context, alignSigns: false);
        var aligned = raw;
        if (vector is not null)
        {
            aligned = (Quaternion[])raw.Clone();
            AlignRotationControls(aligned);
        }

        var first = (X: (double)raw[0].X, Y: (double)raw[0].Y, Z: (double)raw[0].Z, W: (double)raw[0].W);
        double minimum = RotationBlendLength(first);
        double maximumAngle = 0d;
        for (int frame = 0; frame < samples.Count; frame++)
        {
            var blend = first;
            if (vector is not null)
            {
                if (frame > 0)
                    minimum = Math.Min(minimum, RotationBlendLength(BlendRotationControls(vector, raw, frame - 0.5d)));
                minimum = Math.Min(minimum, RotationBlendLength(BlendRotationControls(vector, raw, frame)));
                blend = BlendRotationControls(vector, aligned, frame);
            }

            var reference = samples[frame];
            double dot = blend.X * reference.X + blend.Y * reference.Y + blend.Z * reference.Z + blend.W * reference.W;
            double normProduct = RotationBlendLength(blend) * Math.Sqrt(CompressionDot(reference, reference));
            double angle = 2d * Math.Acos(Math.Min(1d, Math.Abs(dot) / normProduct));
            maximumAngle = Math.Max(maximumAngle, angle);
        }
        return (minimum, maximumAngle);
    }

    private static double RotationBlendLength((double X, double Y, double Z, double W) value) =>
        Math.Sqrt(value.X * value.X + value.Y * value.Y + value.Z * value.Z + value.W * value.W);
}
