using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

[TestClass]
public class SplineFitterTests
{
    [TestMethod]
    public void EvaluatesClampedEndpointsAndRepeatedInteriorKnots()
    {
        Vector4 start = new(2, -4, 6, -8);
        Vector4 delta = new(8, 16, -24, 32);
        var curve = new SplineFitter.Curve(3, [0, 0, 0, 0, 1, 1, 1, 2, 2, 2, 2],
            [start, start, start, start + delta, start, start, start]);

        Assert.AreEqual(start, curve.Evaluate(0));
        Assert.AreEqual(start + delta / 8f, curve.Evaluate(0.5f));
        Assert.AreEqual(start + delta, curve.Evaluate(1));
        Assert.AreEqual(start + delta / 8f, curve.Evaluate(1.5f));
        Assert.AreEqual(start, curve.Evaluate(2));

        CollectionAssert.AreEqual(new[] { 0.125f, 0.375f, 0.375f, 0.125f, 0f, 0f, 0f },
            Enumerable.Range(0, 7).Select(i => SplineFitter.SingleBasis(curve.Knots, 3, i, 0.5f)).ToArray());
        Assert.AreEqual(1f, SplineFitter.SingleBasis(curve.Knots, 3, 0, 0));
        Assert.AreEqual(1f, SplineFitter.SingleBasis(curve.Knots, 3, 3, 1));
        Assert.AreEqual(1f, SplineFitter.SingleBasis(curve.Knots, 3, 6, 2));
    }

    [TestMethod]
    public void FitsAnExactLineAtZeroTolerance()
    {
        Vector4 start = new(2, 4, -8, -4);
        Vector4 delta = new(8, -16, 32, 24);
        var curve = SplineFitter.Fit([0, 1, 2], [start, start + delta / 2f, start + delta], 1, 0);

        CollectionAssert.AreEqual(new[] { 0f, 0f, 2f, 2f }, curve.Knots);
        CollectionAssert.AreEqual(new[] { start, start + delta }, curve.Controls);
        Assert.AreEqual(start + delta / 4f, curve.Evaluate(0.5f));
    }

    [TestMethod]
    public void ChargesAccumulatedErrorAndBreaksCandidateTiesInKnotOrder()
    {
        float[] times = [0, 1, 2, 3];
        Vector4[] samples = [Vector4.Zero, Vector4.UnitX, -0.25f * Vector4.UnitX, Vector4.Zero];

        // After the first removal, the next local bound is 1. Its cumulative charge at t = 2 is 1.25.
        var keep = SplineFitter.Fit(times, samples, 1, 1f);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 1f, 3f, 3f }, keep.Knots);
        Assert.AreEqual(1f, keep.Evaluate(1).X);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 3f, 3f }, SplineFitter.Fit(times, samples, 1, 1.25f).Knots);

        Vector4[] tiedSamples = [Vector4.Zero, Vector4.UnitX, Vector4.UnitX, Vector4.Zero];
        var tied = SplineFitter.Fit(times, tiedSamples, 1, 0.5f);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 2f, 3f, 3f }, tied.Knots);
    }

    [TestMethod]
    public void ElevatesAPiecewiseLineWithoutChangingItsShape()
    {
        Vector4 first = new(0, 1, 2, -3);
        Vector4 middle = new(1, -2, 3, 8);
        Vector4 last = new(-3, 1, -2, 1);
        var curve = new SplineFitter.Curve(1, [0, 0, 1, 3, 3], [first, middle, last]);

        SplineFitter.ElevateCurve(curve);
        Assert.AreEqual(2, curve.Degree);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 1f, 1f, 3f, 3f, 3f }, curve.Knots);
        SplineFitter.ElevateCurve(curve);
        Assert.AreEqual(3, curve.Degree);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 0f, 1f, 1f, 1f, 3f, 3f, 3f, 3f }, curve.Knots);
        Assert.AreEqual(first, curve.Evaluate(0));
        Assert.AreEqual(middle, curve.Evaluate(1));
        Assert.AreEqual(last, curve.Evaluate(3));
        Assert.AreEqual(0f, Vector4.Distance((first + middle) / 2f, curve.Evaluate(0.5f)), 2e-6f);
        Assert.AreEqual(0f, Vector4.Distance((middle + last) / 2f, curve.Evaluate(2)), 2e-6f);
    }

    [TestMethod]
    public void RefitsACubicAndRefusesUncoveredAndInaccurateFits()
    {
        float[] times = Enumerable.Range(0, 9).Select(i => i / 8f).ToArray();
        Vector4 a = new(0, 1, 2, -3);
        Vector4 b = new(1, -2, 3, 8);
        Vector4 c = new(-3, 1, -2, 1);
        Vector4 d = new(8, 4, -8, 6);
        Vector4[] samples = times.Select(t =>
        {
            float s = 1f - t;
            return a * (s * s * s) + b * (3 * s * s * t) + c * (3 * s * t * t) + d * (t * t * t);
        }).ToArray();
        List<float> knots = [0, 0, 0, 0, 1, 1, 1, 1];

        var controls = SplineFitter.LeastSquares(3, knots, samples, times, 0.001f);
        Assert.IsNotNull(controls);
        Assert.AreEqual(a, controls[0]);
        Assert.AreEqual(d, controls[3]);
        Assert.AreEqual(0f, Vector4.Distance(b, controls[1]), 1e-5f);
        Assert.AreEqual(0f, Vector4.Distance(c, controls[2]), 1e-5f);

        Assert.IsNull(SplineFitter.LeastSquares(3, [0, 0, 0, 0, 0.95f, 1, 1, 1, 1], samples, times, 1f));
        samples[4] += 4 * Vector4.UnitW;
        Assert.IsNull(SplineFitter.LeastSquares(3, knots, samples, times, 0.001f));
    }

    [TestMethod]
    public void FallsBackWhenTheCubicNeedsMoreControlsThanSamples()
    {
        float[] times = [0, 0.125f];
        Vector4[] samples = [new(1, 2, 3, 4), new(5, 6, 7, 8)];
        var requested = SplineFitter.Approximate(times, samples, 3, 0.001f);
        Assert.AreEqual(3, requested.Degree);
        Assert.HasCount(4, requested.Controls);

        var selected = SplineFitter.Fit(times, samples, 3, 0.001f);
        Assert.AreEqual(1, selected.Degree);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0.125f, 0.125f }, selected.Knots);
        CollectionAssert.AreEqual(samples, selected.Controls);
    }

    [TestMethod]
    public void ReportsMalformedInputAndNonfiniteArithmeticSeparately()
    {
        Vector4[] samples = [Vector4.Zero, Vector4.One];
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SplineFitter.Fit([0, 1], samples, 4, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => SplineFitter.Fit([0, 1], samples, 1, float.NaN));
        Assert.ThrowsExactly<ArgumentException>(() => SplineFitter.Fit([0, 1, 2], samples, 1, 0));
        Assert.ThrowsExactly<ArgumentException>(() => SplineFitter.Fit([0, 0], samples, 1, 0));
        Assert.ThrowsExactly<ArgumentException>(() => SplineFitter.Fit([1, 0], samples, 1, 0));
        Assert.ThrowsExactly<ArgumentException>(() => SplineFitter.Fit([0, float.PositiveInfinity], samples, 1, 0));
        Assert.ThrowsExactly<ArgumentException>(() => SplineFitter.Fit([0, 1], [Vector4.Zero, new(0, 0, 0, float.NaN)], 1, 0));
        Assert.ThrowsExactly<ArithmeticException>(() =>
            SplineFitter.Fit([0, 1, 2], [Vector4.Zero, new(float.MaxValue, 0, 0, 0), Vector4.Zero], 1, 0));
    }

    [TestMethod]
    [TestCategory("SplineReference")]
    public void MatchesPinnedRustFitCapturesBitForBit()
    {
        const string pathVariable = "HKX3_SPLINE_REFERENCE";
        string? path = Environment.GetEnvironmentVariable(pathVariable);
        if (string.IsNullOrEmpty(path))
            Assert.Inconclusive($"Set {pathVariable} to the Stage 1 reference.json file.");

        using var stream = File.OpenRead(path);
        using var snapshot = JsonDocument.Parse(stream);
        var reference = snapshot.RootElement.GetProperty("reference");
        Assert.AreEqual(1, reference.GetProperty("schema_version").GetInt32());
        int compared = 0;
        foreach (var fixture in reference.GetProperty("cases").EnumerateArray())
        {
            string? name = fixture.GetProperty("name").GetString();
            var input = fixture.GetProperty("input");
            var frames = input.GetProperty("frames");
            var options = input.GetProperty("options").GetProperty("transform_tracks");
            foreach (var block in fixture.GetProperty("fits").EnumerateArray())
            {
                int first = block.GetProperty("first_frame").GetInt32();
                float[] times = block.GetProperty("sample_time_bits").EnumerateArray().Select(ReadFloat).ToArray();
                var tracks = block.GetProperty("tracks");
                for (int track = 0; track < tracks.GetArrayLength(); track++)
                {
                    foreach (var part in tracks[track].EnumerateObject())
                    {
                        if (part.Value.ValueKind == JsonValueKind.Null)
                            continue;

                        int degree = options[track].GetProperty(part.Name + "_degree").GetInt32();
                        float tolerance = ReadFloat(options[track].GetProperty(part.Name + "_tolerance_bits"));
                        var samples = new Vector4[times.Length];
                        for (int i = 0; i < samples.Length; i++)
                        {
                            var lanes = frames[first + i].GetProperty("transforms")[track].GetProperty(part.Name + "_bits");
                            samples[i] = new(ReadFloat(lanes[0]), ReadFloat(lanes[1]), ReadFloat(lanes[2]),
                                part.Name == "rotation" ? ReadFloat(lanes[3]) : 0f);
                        }

                        string context = $"{name}, first frame {first}, track {track}, {part.Name}";
                        CheckCurve(part.Value[0], SplineFitter.Approximate(times, samples, degree, tolerance), context + " requested");
                        CheckCurve(part.Value[part.Value.GetArrayLength() - 1],
                            SplineFitter.Fit(times, samples, degree, tolerance), context + " selected");
                        compared++;
                    }
                }
            }
        }
        Assert.IsGreaterThan(0, compared);
    }

    private static void CheckCurve(JsonElement expected, SplineFitter.Curve actual, string context)
    {
        Assert.AreEqual(expected.GetProperty("degree").GetInt32(), actual.Degree, context);
        CollectionAssert.AreEqual(expected.GetProperty("knot_bits").EnumerateArray().Select(ReadBits).ToArray(),
            actual.Knots.Select(BitConverter.SingleToUInt32Bits).ToArray(), context);

        var controls = expected.GetProperty("control_bits");
        Assert.AreEqual(controls.GetArrayLength(), actual.Controls.Count, context);
        for (int i = 0; i < actual.Controls.Count; i++)
            for (int lane = 0; lane < 4; lane++)
                Assert.AreEqual(ReadBits(controls[i][lane]), BitConverter.SingleToUInt32Bits(actual.Controls[i][lane]),
                    $"{context}, control {i}, component {lane}");
    }

    private static uint ReadBits(JsonElement value) =>
        uint.Parse(value.GetString()!, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    private static float ReadFloat(JsonElement value) => BitConverter.UInt32BitsToSingle(ReadBits(value));
}
