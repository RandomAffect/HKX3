// SPDX-License-Identifier: GPL-3.0-or-later
// Adapted from Kalmarv's havok-formats 0.10.0, revision fa2697877d204b7680907bedcb7854db03389b65, src/spline_fit.rs.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HKX3;

internal static partial class SplineFitter
{
    /// \brief Increases each knot's multiplicity by one for the higher-degree refit.
    private static void ElevateKnots(List<float> knots)
    {
        var elevated = new List<float>(checked(knots.Count + DistinctKnotCount(knots)));
        for (int i = 0; i < knots.Count; i++)
        {
            float knot = knots[i];
            elevated.Add(knot);
            if (i + 1 == knots.Count || knot != knots[i + 1])
                elevated.Add(knot);
        }

        knots.Clear();
        knots.AddRange(elevated);
    }

    /// \brief Raises the degree of a linear or quadratic curve by one while preserving its shape.
    internal static void ElevateCurve(Curve curve)
    {
        int degree = curve.Degree;
        if (degree is not (1 or 2))
            throw new ArgumentException("Exact elevation requires degree one or two.", nameof(curve));

        int elevatedDegree = degree + 1;
        var knots = curve.Knots;
        var controls = curve.Controls;
        int controlCount = checked(controls.Count + DistinctKnotCount(knots) - 1);
        var elevatedControls = new Vector4[controlCount];
        var elevatedKnots = new float[checked(controlCount + elevatedDegree + 1)];

        Span<Vector4> bezier = stackalloc Vector4[degree + 1];
        for (int i = 0; i <= degree; i++)
            bezier[i] = controls[i];

        float firstWeight = 1f / elevatedDegree;
        float secondWeight = firstWeight * degree;
        int leftEnd = degree;
        int rightEnd = degree + 1;
        int lastKnot = knots.Count - 1;
        float leftKnot = knots[0];
        int controlWrite = 1;
        int knotWrite = elevatedDegree + 1;
        int leftInsertions = -1;
        elevatedControls[0] = controls[0];
        elevatedKnots.AsSpan(0, knotWrite).Fill(leftKnot);

        while (rightEnd < lastKnot)
        {
            int rightStart = rightEnd;
            while (rightEnd < lastKnot && knots[rightEnd] == knots[rightEnd + 1])
                rightEnd++;

            float rightKnot = knots[rightEnd];
            int rightMultiplicity = rightEnd - rightStart + 1;
            int rightInsertions = degree - rightMultiplicity;
            // At most one insertion is needed with degrees one and two. The upstream
            // recombination pass for more than one insertion cannot occur in this range.
            if (rightInsertions == 1)
            {
                float alpha = (rightKnot - leftKnot) / (knots[leftEnd + degree] - leftKnot);
                bezier[degree] = Add(Scale(bezier[degree], alpha), Scale(bezier[degree - 1], 1f - alpha));
            }

            if (leftEnd != degree)
            {
                int leftMultiplicity = elevatedDegree - leftInsertions;
                elevatedKnots.AsSpan(knotWrite, leftMultiplicity).Fill(leftKnot);
                knotWrite += leftMultiplicity;
            }

            for (int i = 1; i <= degree; i++)
            {
                float leftWeight = i == 1 ? firstWeight : secondWeight;
                float rightWeight = i == 1 ? secondWeight : firstWeight;
                Vector4 point = Add(Vector4.Zero, Scale(bezier[i - 1], leftWeight));
                elevatedControls[controlWrite++] = Add(point, Scale(bezier[i], rightWeight));
            }
            if (rightInsertions <= 0)
                elevatedControls[controlWrite++] = Add(Vector4.Zero, Scale(bezier[degree], 1f));

            if (rightEnd == lastKnot)
            {
                elevatedKnots.AsSpan(knotWrite, elevatedDegree + 1).Fill(rightKnot);
                knotWrite += elevatedDegree + 1;
                break;
            }

            if (rightInsertions == 1)
                bezier[0] = bezier[degree];
            for (int i = Math.Max(rightInsertions, 0); i <= degree; i++)
                bezier[i] = controls[rightEnd + i - degree];

            leftEnd = rightEnd;
            rightEnd++;
            leftKnot = rightKnot;
            leftInsertions = rightInsertions;
        }

        if (controlWrite != elevatedControls.Length || knotWrite != elevatedKnots.Length)
            throw new InvalidOperationException("Degree elevation produced an inconsistent knot or control count.");

        controls.Clear();
        controls.AddRange(elevatedControls);
        knots.Clear();
        knots.AddRange(elevatedKnots);
        curve.Degree = elevatedDegree;
    }
}
