// SPDX-License-Identifier: GPL-3.0-or-later
// Based on Kalmarv's havok-formats 0.10.0, src/spline_fit.rs, revision fa2697877d204b7680907bedcb7854db03389b65.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

/// \brief Fits four-component samples with binary32 knots and control points.
internal static partial class SplineFitter
{
    private const int MaxDegree = 3;

    /// \brief Clamped curve in the input time domain, before knot or control quantization.
    internal sealed class Curve(int degree, List<float> knots, List<Vector4> controls)
    {
        internal int Degree { get; set; } = degree;
        internal List<float> Knots { get; } = knots;
        internal List<Vector4> Controls { get; set; } = controls;

        /// \brief Evaluates a curve using the active basis functions in control order.
        internal Vector4 Evaluate(float time)
        {
            int span = FindSpan(Knots, Degree, Controls.Count, time);
            Span<float> basis = stackalloc float[MaxDegree + 1];
            Span<float> left = stackalloc float[MaxDegree + 1];
            Span<float> right = stackalloc float[MaxDegree + 1];
            basis[0] = 1f;
            for (int level = 1; level <= Degree; level++)
            {
                left[level] = time - Knots[span + 1 - level];
                right[level] = Knots[span + level] - time;
                float saved = 0f;
                for (int i = 0; i < level; i++)
                {
                    float rightDistance = right[i + 1];
                    float leftDistance = left[level - i];
                    float term = basis[i] / (rightDistance + leftDistance);
                    basis[i] = saved + rightDistance * term;
                    saved = leftDistance * term;
                }
                basis[level] = saved;
            }

            int first = span - Degree;
            Vector4 value = Scale(Controls[first], basis[0]);
            for (int i = 1; i <= Degree; i++)
                value = Add(value, Scale(Controls[first + i], basis[i]));
            if (!IsFinite(value))
                throw new ArithmeticException("Spline evaluation produced a nonfinite value.");
            return value;
        }
    }

    /// \brief Finds the right-hand span at an interior knot and the final span at the right endpoint.
    private static int FindSpan(IReadOnlyList<float> knots, int degree, int controlCount, float time)
    {
        if (!(time >= knots[degree] && time <= knots[controlCount]))
            throw new ArgumentOutOfRangeException(nameof(time), "Time must be in the curve domain.");
        if (time == knots[controlCount])
            return controlCount - 1;

        int low = degree;
        int high = controlCount;
        while (high - low > 1)
        {
            int middle = low + (high - low) / 2;
            if (time < knots[middle])
                high = middle;
            else
                low = middle;
        }
        return low;
    }

    /// \brief Evaluates a single basis function over a valid clamped knot vector.
    internal static float SingleBasis(IReadOnlyList<float> knots, int degree, int index, float time)
    {
        int end = index + degree + 1;
        int last = knots.Count - 1;
        if ((index == 0 && time == knots[0]) || (end == last && time == knots[last]))
            return 1f;
        if (time < knots[index] || time >= knots[end])
            return 0f;

        Span<float> basis = stackalloc float[MaxDegree + 1];
        for (int i = 0; i <= degree; i++)
            basis[i] = time >= knots[index + i] && time < knots[index + i + 1] ? 1f : 0f;

        for (int level = 1; level <= degree; level++)
        {
            float first = basis[0];
            float saved = first == 0f ? 0f : ((time - knots[index]) * first) / (knots[index + level] - knots[index]);
            for (int i = 0; i <= degree - level; i++)
            {
                float left = knots[index + i + 1];
                float right = knots[index + i + level + 1];
                float next = basis[i + 1];
                if (next == 0f)
                {
                    basis[i] = saved;
                    saved = 0f;
                }
                else
                {
                    float term = next / (right - left);
                    basis[i] = saved + (right - time) * term;
                    saved = (time - left) * term;
                }
            }
        }
        if (!float.IsFinite(basis[0]))
            throw new ArithmeticException("Spline basis evaluation produced a nonfinite value.");
        return basis[0];
    }

    /// \brief Selects the requested degree, retrying at degree one when its control count exceeds the sample count.
    internal static Curve Fit(IReadOnlyList<float> times, IReadOnlyList<Vector4> samples, int degree, float tolerance)
    {
        Curve curve = Approximate(times, samples, degree, tolerance);
        return curve.Controls.Count > samples.Count ? ApproximateValidated(times, samples, 1, tolerance) : curve;
    }

    /// \brief Finds a curve at the requested degree even when it requires more controls than samples.
    /// \details The sample times must be finite and strictly increasing within a finite span. Tolerance applies to
    /// the sampled four-component fit. The least-squares refit uses the upstream 1.1 multiplier on that tolerance.
    /// \exception ArgumentException The sample or timing input is malformed.
    /// \exception ArithmeticException An evaluated value or error magnitude is nonfinite.
    internal static Curve Approximate(IReadOnlyList<float> times, IReadOnlyList<Vector4> samples, int degree, float tolerance)
    {
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(samples);
        if (degree is < 1 or > MaxDegree)
            throw new ArgumentOutOfRangeException(nameof(degree), "Spline degree must be between one and three.");
        if (!(tolerance >= 0f && float.IsFinite(tolerance)))
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance must be finite and nonnegative.");
        if (times.Count < 2 || samples.Count != times.Count)
            throw new ArgumentException("At least two sample times and a point for each time are required.", nameof(samples));
        if (!float.IsFinite(times[^1] - times[0]))
            throw new ArgumentException("Sample times must span a finite duration.", nameof(times));
        for (int i = 0; i < times.Count; i++)
        {
            if (!float.IsFinite(times[i]) || (i > 0 && times[i] <= times[i - 1]))
                throw new ArgumentException("Sample times must be finite and strictly increasing.", nameof(times));
            if (!IsFinite(samples[i]))
                throw new ArgumentException("All four sample components must be finite.", nameof(samples));
        }
        return ApproximateValidated(times, samples, degree, tolerance);
    }

    private static Curve ApproximateValidated(IReadOnlyList<float> times, IReadOnlyList<Vector4> samples, int degree, float tolerance)
    {
        var knots = new List<float>(checked(times.Count + 2)) { times[0] };
        knots.AddRange(times);
        knots.Add(times[^1]);
        var curve = new Curve(1, knots, new List<Vector4>(samples));
        var errors = new float[times.Count];

        while (true)
        {
            int removed = RemoveWithin(curve, times, errors, tolerance);
            if (curve.Degree == degree)
            {
                if (removed > 0)
                {
                    curve.Controls = LeastSquares(curve.Degree, curve.Knots, samples, times, tolerance) ?? curve.Controls;
                    UpdateErrors(curve, samples, times, errors);
                    RemoveWithin(curve, times, errors, tolerance);
                }
                return curve;
            }

            var raisedKnots = new List<float>(curve.Knots);
            ElevateKnots(raisedKnots);
            int nextDegree = curve.Degree + 1;
            List<Vector4>? refitted = LeastSquares(nextDegree, raisedKnots, samples, times, tolerance);
            if (refitted is null)
                ElevateCurve(curve);
            else
                curve = new Curve(nextDegree, raisedKnots, refitted);
            UpdateErrors(curve, samples, times, errors);
        }
    }

    private static void UpdateErrors(Curve curve, IReadOnlyList<Vector4> samples, IReadOnlyList<float> times, float[] errors)
    {
        for (int i = 0; i < errors.Length; i++)
            errors[i] = Distance(samples[i], curve.Evaluate(times[i]));
    }

    private static Vector4 Scale(Vector4 point, float factor) => point * factor;
    private static Vector4 Subtract(Vector4 left, Vector4 right) => left - right;
    private static Vector4 Add(Vector4 left, Vector4 right) => left + right;
    private static Vector4 Divide(Vector4 point, float divisor) => point / divisor;

    private static bool IsFinite(Vector4 point) =>
        float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z) && float.IsFinite(point.W);

    /// \brief Computes a four-component residual with sequential binary32 accumulation.
    private static float Distance(Vector4 left, Vector4 right)
    {
        Vector4 delta = Subtract(left, right);
        float squared = delta.X * delta.X + delta.Y * delta.Y + delta.Z * delta.Z + delta.W * delta.W;
        if (!float.IsFinite(squared))
            throw new ArithmeticException("Spline fitting produced a nonfinite squared distance.");
        return MathF.Sqrt(squared);
    }
}
