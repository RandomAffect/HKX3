// SPDX-License-Identifier: GPL-3.0-or-later
// Translated from Kalmarv/havok-formats 0.10.0, revision fa2697877d204b7680907bedcb7854db03389b65.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

internal static partial class SplineFitter
{
    private static bool IsLastInKnotRun(IReadOnlyList<float> knots, int knotIndex) =>
        knotIndex + 1 == knots.Count || knots[knotIndex] != knots[knotIndex + 1];

    /// \brief Counts identical knots ending at the given run's final index.
    private static int KnotMultiplicity(IReadOnlyList<float> knots, int knotIndex)
    {
        int first = knotIndex;
        while (first > 0 && knots[first - 1] == knots[knotIndex])
            first--;
        return knotIndex - first + 1;
    }

    private static int DistinctKnotCount(IReadOnlyList<float> knots)
    {
        int distinct = 1;
        for (int index = 1; index < knots.Count; index++)
            if (knots[index - 1] != knots[index])
                distinct++;
        return distinct;
    }

    /// \brief Reverses single-knot insertion from both sides and measures disagreement at the center (A5.8).
    private static float PrepareKnotRemoval(Curve curve, int knotIndex, int multiplicity,
        Span<Vector4> replacements, out int first, out int last)
    {
        int order = curve.Degree + 1;
        first = knotIndex - curve.Degree;
        last = knotIndex - multiplicity;
        int offset = first - 1;
        var knots = curve.Knots;
        var controls = curve.Controls;
        float knot = knots[knotIndex];

        int left = first;
        int right = last;
        int leftWork = 1;
        int rightWork = last - offset;
        replacements[0] = controls[offset];
        replacements[rightWork + 1] = controls[last + 1];
        while (right > left)
        {
            float leftWeight = (knot - knots[left]) / (knots[left + order] - knots[left]);
            float rightWeight = (knot - knots[right]) / (knots[right + order] - knots[right]);
            replacements[leftWork] = Divide(
                Subtract(controls[left], Scale(replacements[leftWork - 1], 1f - leftWeight)), leftWeight);
            replacements[rightWork] = Divide(
                Subtract(controls[right], Scale(replacements[rightWork + 1], rightWeight)), 1f - rightWeight);
            left++;
            right--;
            leftWork++;
            rightWork--;
        }

        var leftEstimate = replacements[leftWork - 1];
        if (right < left)
            return Distance(replacements[rightWork + 1], leftEstimate);

        // The passes met on an old control. Reinsert the knot between the new neighbors.
        float weight = (knot - knots[left]) / (knots[left + order] - knots[left]);
        var blend = Add(Scale(replacements[leftWork + 1], weight), Scale(leftEstimate, 1f - weight));
        return Distance(controls[left], blend);
    }

    private static void RemoveKnot(Curve curve, int knotIndex, int multiplicity)
    {
        Span<Vector4> replacements = stackalloc Vector4[2 * curve.Degree + 3];
        PrepareKnotRemoval(curve, knotIndex, multiplicity, replacements, out int first, out int last);

        int offset = first - 1;
        for (int left = first, right = last; right > left; left++, right--)
        {
            curve.Controls[left] = replacements[left - offset];
            curve.Controls[right] = replacements[right - offset];
        }

        curve.Knots.RemoveAt(knotIndex);
        curve.Controls.RemoveAt(knotIndex - (multiplicity + curve.Degree + 1) / 2);
    }

    /// \brief Returns the first index with a value at least the target, or the count if absent.
    private static int FirstAtLeast(IReadOnlyList<float> values, float target)
    {
        int low = 0;
        int high = values.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (values[middle] < target)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    private static void UpdateRemovalBounds(Curve curve, List<float> bounds, int start, int end)
    {
        Span<Vector4> replacements = stackalloc Vector4[2 * curve.Degree + 3];
        for (int index = start; index <= end; index++)
        {
            bounds[index] = IsLastInKnotRun(curve.Knots, index)
                ? PrepareKnotRemoval(curve, index, KnotMultiplicity(curve.Knots, index), replacements,
                    out _, out _)
                : float.PositiveInfinity;
        }
    }

    /// \brief Removes the cheapest eligible knots while charging the affected sample budgets (A9.8 and A9.9).
    private static int RemoveWithin(Curve curve, IReadOnlyList<float> times, float[] errors, float tolerance)
    {
        int degree = curve.Degree;
        int initialControlCount = curve.Controls.Count;
        var knots = curve.Knots;
        var bounds = new List<float>(knots.Count);
        for (int index = 0; index < knots.Count; index++)
            bounds.Add(float.PositiveInfinity);

        int firstInterior = degree + 1;
        UpdateRemovalBounds(curve, bounds, firstInterior, knots.Count - 1 - firstInterior);
        var tentativeErrors = new float[times.Count];
        while (true)
        {
            int candidate = 0;
            for (int index = 1; index < bounds.Count; index++)
                if (bounds[index] < bounds[candidate])
                    candidate = index;

            float bound = bounds[candidate];
            if (float.IsPositiveInfinity(bound))
                break;

            int multiplicity = KnotMultiplicity(knots, candidate);
            int degreeAndMultiplicity = degree + multiplicity;
            int basisIndex;
            float alpha;
            if (degreeAndMultiplicity % 2 == 0)
            {
                alpha = 0f;
                basisIndex = candidate - degreeAndMultiplicity / 2;
            }
            else
            {
                basisIndex = candidate + 1 - (degreeAndMultiplicity + 1) / 2;
                float start = knots[basisIndex];
                float end = knots[basisIndex + degree + 1];
                alpha = (knots[candidate] - start) / (end - start);
            }

            int firstSample = FirstAtLeast(times, knots[basisIndex]);
            int endSample = FirstAtLeast(times, knots[basisIndex + degree + 1]);
            float worst = 0f;
            for (int sample = firstSample; sample < endSample; sample++)
            {
                float grown = errors[sample] + bound * (1f - alpha) *
                    SingleBasis(knots, degree, basisIndex, times[sample]);
                tentativeErrors[sample] = grown;
                if (grown > worst)
                    worst = grown;
            }

            if (worst > tolerance)
            {
                bounds[candidate] = float.PositiveInfinity;
                continue;
            }

            Array.Copy(tentativeErrors, firstSample, errors, firstSample, endSample - firstSample);
            RemoveKnot(curve, candidate, multiplicity);
            if (knots.Count <= 2 * firstInterior)
                break;

            bounds.RemoveAt(candidate);
            int startRefresh = Math.Max(candidate - degree, firstInterior);
            int endRefresh = Math.Min(candidate + degree - multiplicity, curve.Controls.Count - 1);
            while (!IsLastInKnotRun(knots, startRefresh))
                startRefresh++;
            while (!IsLastInKnotRun(knots, endRefresh))
                endRefresh++;
            UpdateRemovalBounds(curve, bounds, startRefresh, endRefresh);
        }

        return initialControlCount - curve.Controls.Count;
    }
}
