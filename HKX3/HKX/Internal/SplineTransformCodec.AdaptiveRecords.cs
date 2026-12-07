// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from Kalmarv's havok-formats 0.10.0, src/spline_encode.rs, revision fa2697877d204b7680907bedcb7854db03389b65.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;

namespace HKX3;

internal static partial class SplineTransformCodec
{
    private readonly record struct AdaptivePart(byte Flags, Vector4 Mean, SplineFitter.Curve? Curve);

    /// \brief Fits a block-local transform track with the selected arithmetic and storage selectors.
    /// \details Inputs are in source order, with zero padding on vectors. The caller supplies the quaternion signs
    /// and normalization policy. Both varying and static axes participate in a vector part's shared fit.
    internal static SplineTransformTrackRecord FitAdaptiveTrack(IReadOnlyList<Vector4> translation,
        IReadOnlyList<Vector4> rotation, IReadOnlyList<Vector4> scale, IReadOnlyList<float> times,
        float knotFrequency, int frameCount, SplineTrackCompressionOptions options, SplineCompressionFlavor flavor,
        string context, bool validateRotationControls)
    {
        string translationContext = $"{context}, translation";
        string rotationContext = $"{context}, rotation";
        string scaleContext = $"{context}, scale";
        var position = ClassifyAdaptivePart(translation, times, options.TranslationDegree, options.TranslationTolerance,
            Vector4.Zero, false, flavor, translationContext);
        var orientation = ClassifyAdaptivePart(rotation, times, options.RotationDegree, options.RotationTolerance,
            Vector4.UnitW, true, flavor, rotationContext);
        var sizing = ClassifyAdaptivePart(scale, times, options.ScaleDegree, options.ScaleTolerance,
            new Vector4(1f, 1f, 1f, 0f), false, flavor, scaleContext);
        var encoding = new SplineTrackEncoding(options.TranslationQuantization, options.RotationQuantization,
            options.ScaleQuantization, (SplineScalarFlags)position.Flags, (SplineRotationFlags)orientation.Flags,
            (SplineScalarFlags)sizing.Flags);
        return new SplineTransformTrackRecord(encoding,
            CreateAdaptiveScalarRecord(position, knotFrequency, frameCount, options.TranslationQuantization,
                flavor, translationContext),
            CreateAdaptiveRotationRecord(orientation, knotFrequency, frameCount, options.RotationQuantization,
                flavor, rotationContext, validateRotationControls),
            CreateAdaptiveScalarRecord(sizing, knotFrequency, frameCount, options.ScaleQuantization, flavor, scaleContext));
    }

    /// \brief Fits and packs one float record starting at a four-byte boundary.
    private static (byte Mask, byte[] Bytes) FitAdaptiveFloat(IReadOnlyList<float> samples, IReadOnlyList<float> times,
        float knotFrequency, int frameCount, SplineFloatCompressionOptions options, SplineCompressionFlavor flavor,
        string context)
    {
        var points = new Vector4[samples.Count];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Vector4(samples[i], 0f, 0f, 0f);
        var part = ClassifyAdaptivePart(points, times, options.Degree, options.Tolerance, Vector4.Zero, false, flavor, context);

        using var bytes = new MemoryStream();
        var writer = new BlockWriter(bytes, 0, int.MaxValue, default, context);
        if (part.Curve is not { } curve)
        {
            writer.WriteUInt32(BitConverter.SingleToUInt32Bits(part.Mean.X));
            return (AdaptiveStaticFloatMask, bytes.ToArray());
        }

        var knots = PackAdaptiveKnots(curve, knotFrequency, frameCount, context);
        (var low, var high) = GetAdaptiveBounds(curve, context);
        var axis = CreateAdaptiveAxis(curve, 0, low.X, high.X, ushort.MaxValue, flavor);
        WriteKnots(writer, knots, frameCount, allowDegreeTwo: true);
        writer.Align(4);
        writer.WriteUInt32(axis.MinBits);
        writer.WriteUInt32(axis.MaxBits);
        foreach (ushort code in axis.Codes)
            writer.WriteUInt16(code);
        writer.Align(4);
        return (AdaptiveSplineFloatMask, bytes.ToArray());
    }

    private static AdaptivePart ClassifyAdaptivePart(IReadOnlyList<Vector4> samples, IReadOnlyList<float> times,
        int degree, float tolerance, Vector4 neutral, bool rotation, SplineCompressionFlavor flavor, string context)
    {
        Vector4 sum = samples[0];
        Vector4 minimum = sum;
        Vector4 maximum = sum;
        for (int i = 1; i < samples.Count; i++)
        {
            var sample = samples[i];
            sum += sample;
            UpdateAdaptiveBounds(sample, ref minimum, ref maximum);
        }

        Vector4 mean = sum * (1f / samples.Count);
        if (!IsFiniteAdaptivePoint(mean))
            throw Invalid(context, "the component mean is nonfinite.");
        if (rotation)
        {
            mean = AdaptiveRotationLengthSquared(mean) > 0f ? NormalizeAdaptiveRotation(mean, flavor) : Vector4.Zero;
        }

        byte flags = 0;
        for (int lane = 0; lane < 4; lane++)
        {
            float value = mean[lane];
            if (MathF.Abs(value - minimum[lane]) <= tolerance && MathF.Abs(value - maximum[lane]) <= tolerance)
            {
                if (MathF.Abs(value - neutral[lane]) > tolerance)
                    flags |= (byte)(1 << lane);
            }
            else
                flags |= (byte)(0x10 << lane);
        }

        SplineFitter.Curve? curve = null;
        if ((flags & 0xF0) != 0)
        {
            try
            {
                curve = SplineFitter.Fit(times, samples, degree, tolerance);
            }
            catch (ArithmeticException error)
            {
                throw new InvalidDataException($"{context}: spline fitting failed.", error);
            }
        }
        return new AdaptivePart(flags, mean, curve);
    }

    /// \brief Retains the later lane's bits on equal bounds, including opposite signed zeros.
    private static void UpdateAdaptiveBounds(Vector4 point, ref Vector4 minimum, ref Vector4 maximum)
    {
        for (int lane = 0; lane < 4; lane++)
        {
            float value = point[lane];
            minimum[lane] = minimum[lane] < value ? minimum[lane] : value;
            maximum[lane] = maximum[lane] > value ? maximum[lane] : value;
        }
    }

    private static bool IsFiniteAdaptivePoint(Vector4 point) => float.IsFinite(point.X) && float.IsFinite(point.Y)
        && float.IsFinite(point.Z) && float.IsFinite(point.W);

    private static SplineKnotVector PackAdaptiveKnots(SplineFitter.Curve curve, float frequency,
        int frameCount, string context)
    {
        byte degree = checked((byte)curve.Degree);
        ValidateDegree(degree, context, allowDegreeTwo: true);
        int count = curve.Controls.Count;
        if (curve.Knots.Count != count + degree + 1)
            throw Invalid(context, "control count disagrees with the fitted knot vector.");

        var knots = new byte[curve.Knots.Count];
        for (int i = 0; i < knots.Length; i++)
        {
            float frame = MathF.Truncate(curve.Knots[i] * frequency + 0.5f);
            if (!(frame >= 0f && frame <= byte.MaxValue))
                throw Invalid(context, $"knot time {curve.Knots[i]} maps to frame {frame}, outside the byte range.");
            knots[i] = (byte)frame;
        }
        ValidateKnots(knots, degree, count, frameCount, context);
        if (knots[degree] != 0 || knots[count] != frameCount - 1)
            throw Invalid(context, "the packed knot domain does not cover the block endpoints.");
        return new SplineKnotVector(degree, ImmutableCollectionsMarshal.AsImmutableArray(knots));
    }

    private static SplineScalarChannelRecord? CreateAdaptiveScalarRecord(AdaptivePart part, float frequency,
        int frameCount, ScalarQuantization quantization, SplineCompressionFlavor flavor, string context)
    {
        if (part.Flags == 0)
            return null;

        var curve = part.Curve;
        SplineKnotVector? knots = curve is null ? null : PackAdaptiveKnots(curve, frequency, frameCount, context);
        (var minimum, var maximum) = curve is null ? (Vector4.Zero, Vector4.Zero) : GetAdaptiveBounds(curve, context);
        ushort top = quantization == ScalarQuantization.BITS8 ? byte.MaxValue : ushort.MaxValue;
        var flags = (SplineScalarFlags)part.Flags;
        SplineScalarAxisRecord? CreateAxis(int lane)
        {
            if (curve is not null && HasSpline(flags, lane))
                return CreateAdaptiveAxis(curve, lane, minimum[lane], maximum[lane], top, flavor);
            return HasConstant(flags, lane) ? new SplineConstantAxis(BitConverter.SingleToUInt32Bits(part.Mean[lane]))
                : null;
        }

        return new SplineScalarChannelRecord(CreateAxis(0), CreateAxis(1), CreateAxis(2), knots);
    }

    private static (Vector4 Minimum, Vector4 Maximum) GetAdaptiveBounds(SplineFitter.Curve curve, string context)
    {
        Vector4 minimum = curve.Controls[0];
        Vector4 maximum = minimum;
        for (int i = 0; i < curve.Controls.Count; i++)
        {
            var control = curve.Controls[i];
            if (!IsFiniteAdaptivePoint(control))
                throw Invalid(context, $"scalar control {i} is nonfinite.");
            UpdateAdaptiveBounds(control, ref minimum, ref maximum);
        }
        return (minimum, maximum);
    }

    private static SplineQuantizedAxis CreateAdaptiveAxis(SplineFitter.Curve curve, int lane, float low, float high,
        ushort top, SplineCompressionFlavor flavor)
    {
        var codes = ImmutableArray.CreateBuilder<ushort>(curve.Controls.Count);
        foreach (var control in curve.Controls)
            codes.Add(QuantizeAdaptiveScalar(low, high, control[lane], top, flavor));
        return new SplineQuantizedAxis(BitConverter.SingleToUInt32Bits(low),
            BitConverter.SingleToUInt32Bits(high), codes.MoveToImmutable());
    }

    private static SplineRotationRecord? CreateAdaptiveRotationRecord(AdaptivePart part, float frequency,
        int frameCount, RotationQuantization quantization, SplineCompressionFlavor flavor, string context,
        bool validateControls)
    {
        if (part.Flags == 0)
            return null;

        var curve = part.Curve;
        SplineKnotVector? knots = curve is null ? null : PackAdaptiveKnots(curve, frequency, frameCount, context);
        int count = curve?.Controls.Count ?? 1;
        int stride = GetRotationCodeSize(quantization, context);
        var codes = new byte[checked(count * stride)];
        for (int i = 0; i < count; i++)
        {
            Vector4 control = curve is null ? part.Mean : curve.Controls[i];
            if (!IsFiniteAdaptivePoint(control))
                throw Invalid(context, $"rotation control {i} is nonfinite.");
            var packed = codes.AsSpan(i * stride, stride);
            PackAdaptiveQuaternion(NormalizeAdaptiveRotation(control, flavor), packed, quantization, flavor);
            if (validateControls)
                ValidateAdaptiveRotationControl(control, packed, quantization, $"{context}, control {i}");
        }
        return new SplineRotationRecord(knots, ImmutableCollectionsMarshal.AsImmutableArray(codes));
    }
}
