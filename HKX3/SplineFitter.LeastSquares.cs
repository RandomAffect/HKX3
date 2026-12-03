// SPDX-License-Identifier: GPL-3.0-or-later
// Ported from havok-formats 0.10.0, spline_fit.rs (fa2697877d204b7680907bedcb7854db03389b65).

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

internal static partial class SplineFitter
{
    private readonly record struct BasisEntry(int Row, int Column, float Weight);

    /// \brief Computes output += A^T A x using row-major sparse basis entries and sequential binary32 sums.
    private static void MultiplyNormalAdd(List<BasisEntry> entries, int rowCount, float[] output, float[] x)
    {
        var rowProducts = new float[rowCount];
        foreach (var entry in entries)
            rowProducts[entry.Row] += entry.Weight * x[entry.Column];
        foreach (var entry in entries)
            output[entry.Column] += entry.Weight * rowProducts[entry.Row];
    }

    private static float InnerProduct(float[] left, float[] right)
    {
        float sum = 0f;
        for (int i = 0; i < left.Length; i++)
            sum += left[i] * right[i];
        return sum;
    }

    /// \brief Solves A^T A x = b from the supplied initial guess, preserving the reference's stopping order.
    private static bool SolveConjugateGradient(List<BasisEntry> entries, int rowCount, float[] x, float[] b,
        float tolerance)
    {
        const int iterations = 50;
        var residual = new float[x.Length];
        MultiplyNormalAdd(entries, rowCount, residual, x);
        for (int i = 0; i < x.Length; i++)
            residual[i] = b[i] - residual[i];

        var direction = (float[])residual.Clone();
        var product = new float[x.Length];
        float squaredResidual = InnerProduct(residual, residual);
        float bound = tolerance * tolerance;
        for (int iteration = 1; iteration <= iterations; iteration++)
        {
            if (squaredResidual < bound)
                return true;
            if (!float.IsFinite(squaredResidual))
                return false;

            Array.Clear(product);
            MultiplyNormalAdd(entries, rowCount, product, direction);
            float step = squaredResidual / InnerProduct(direction, product);
            for (int i = 0; i < x.Length; i++)
                x[i] += step * direction[i];

            if (iteration == iterations)
            {
                for (int i = 0; i < residual.Length; i++)
                    residual[i] = -b[i];
                MultiplyNormalAdd(entries, rowCount, residual, x);
                for (int i = 0; i < residual.Length; i++)
                    residual[i] = -residual[i];
            }
            else
            {
                for (int i = 0; i < residual.Length; i++)
                    residual[i] += -step * product[i];
            }

            float previous = squaredResidual;
            squaredResidual = InnerProduct(residual, residual);
            float beta = squaredResidual / previous;
            for (int i = 0; i < direction.Length; i++)
                direction[i] = residual[i] + beta * direction[i];
        }
        return false;
    }

    /// \brief Requires a sample at least margin inside every nonempty knot span.
    private static bool HasInteriorCoverage(int degree, IReadOnlyList<float> knots, int controlCount,
        IReadOnlyList<float> times, float margin)
    {
        var covered = new bool[controlCount];
        foreach (float time in times)
        {
            int span = FindSpan(knots, degree, controlCount, time);
            float low = knots[span] + margin;
            float high = knots[span + 1] - margin;
            if (time >= low && time <= high)
                covered[span - degree] = true;
        }

        for (int i = 0; i < covered.Length; i++)
        {
            int span = i + degree;
            if (IsLastInKnotRun(knots, span) && !covered[i])
                return false;
        }
        return true;
    }

    /// \brief Refits controls on the supplied knots with both endpoints fixed to the source samples.
    /// \return The fitted controls, or null for an underdetermined system, uncovered spans, failed convergence, or excessive error.
    internal static List<Vector4>? LeastSquares(int degree, List<float> knots, IReadOnlyList<Vector4> samples,
        IReadOnlyList<float> times, float tolerance)
    {
        const float numericTolerance = 1e-5f;
        int controlCount = knots.Count - degree - 1;
        int lastControl = controlCount - 1;
        int lastSample = samples.Count - 1;
        if (lastControl > lastSample)
            return null;

        var entries = new List<BasisEntry>();
        for (int row = 1; row < lastSample; row++)
        {
            for (int column = 1; column < lastControl; column++)
            {
                float weight = SingleBasis(knots, degree, column, times[row]);
                if (weight != 0f)
                    entries.Add(new BasisEntry(row - 1, column - 1, weight));
            }
        }

        Vector4 first = samples[0];
        Vector4 last = samples[lastSample];
        var remainder = new Vector4[samples.Count];
        for (int row = 1; row < lastSample; row++)
        {
            float time = times[row];
            Vector4 afterFirst = Subtract(samples[row], Scale(first, SingleBasis(knots, degree, 0, time)));
            remainder[row] = Subtract(afterFirst, Scale(last, SingleBasis(knots, degree, lastControl, time)));
        }

        int unknownCount = lastControl - 1;
        var rightHandSide = new Vector4[unknownCount];
        for (int column = 1; column < lastControl; column++)
        {
            Vector4 sum = Vector4.Zero;
            for (int row = 1; row < lastSample; row++)
                sum = Add(sum, Scale(remainder[row], SingleBasis(knots, degree, column, times[row])));
            rightHandSide[column - 1] = sum;
        }

        if (!HasInteriorCoverage(degree, knots, controlCount, times, numericTolerance))
            return null;

        var solution = new Vector4[unknownCount];
        for (int i = 0; i < solution.Length; i++)
            solution[i] = samples[i + 1];

        var x = new float[unknownCount];
        var b = new float[unknownCount];
        for (int lane = 0; lane < 4; lane++)
        {
            for (int i = 0; i < unknownCount; i++)
            {
                x[i] = solution[i][lane];
                b[i] = rightHandSide[i][lane];
            }
            if (!SolveConjugateGradient(entries, lastSample - 1, x, b, numericTolerance))
                return null;
            for (int i = 0; i < unknownCount; i++)
                solution[i][lane] = x[i];
        }

        var controls = new List<Vector4>(controlCount) { first };
        controls.AddRange(solution);
        controls.Add(last);
        var fitted = new Curve(degree, knots, controls);
        float limit = tolerance * 1.1f;
        bool within = true;
        for (int i = 0; i < samples.Count; i++)
        {
            if (Distance(samples[i], fitted.Evaluate(times[i])) > limit)
                within = false;
        }
        return within ? controls : null;
    }
}
