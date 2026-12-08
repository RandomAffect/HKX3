using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HKX3.Tests;

public partial class CompareTests
{
    private const string RecompressionReportVariable = "HKX3_SPLINE_RECOMPRESSION_REPORT";

    private sealed record RecompressionInput(int Frames, int Capacity, float Duration, int TransformCount,
        Matrix4x4[] Transforms, Matrix4x4[] RightSeamTransforms, float[][] Floats, float[][] RightSeamFloats);

    private readonly record struct ErrorPeak(
        [property: JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)] double Error,
        int Animation, int Track, int Frame, int Block);

    private sealed record RecompressionIssue(int? Animation, string? TrackKind, int? Track, bool SourceExcluded,
        string ErrorType, string Message);

    private sealed class RecompressionFile(string path)
    {
        public string Path { get; } = path;
        public int Animations { get; set; }
        public int TransformTracks { get; set; }
        public int FloatTracks { get; set; }
        public int MeasuredTransformTracks { get; set; }
        public int MeasuredFloatTracks { get; set; }
        public ErrorPeak? Translation { get; set; }
        public ErrorPeak? Rotation { get; set; }
        public ErrorPeak? Scale { get; set; }
        public ErrorPeak? Float { get; set; }
        public ErrorPeak? RightSeamTranslation { get; set; }
        public ErrorPeak? RightSeamRotation { get; set; }
        public ErrorPeak? RightSeamScale { get; set; }
        public ErrorPeak? RightSeamFloat { get; set; }
        public List<RecompressionIssue> Issues { get; } = [];

        internal void RecordIssue(int? animation, string? kind, int? track, Exception error, bool sourceExcluded = false) =>
            Issues.Add(new RecompressionIssue(animation, kind, track, sourceExcluded, error.GetType().Name, error.Message));
    }

    [TestMethod]
    public void RecompressionErrorsAreRelativeToTheOriginalSample()
    {
        Assert.AreEqual(0.6d, RelativeVectorError(new Vector3(3, 7, 0), 3, 4, 0), 1e-12d);
        Assert.AreEqual(0.25d, RelativeFloatError(-5f, -4f));
        Assert.AreEqual(0d, RelativeFloatError(0f, -0f));
        Assert.IsTrue(double.IsPositiveInfinity(RelativeVectorError(Vector3.UnitX, 0, 0, 0)));

        float half = MathF.Sqrt(0.5f);
        var quarterTurnX = new Quaternion(half, 0f, 0f, half);
        var quarterTurnY = new Quaternion(0f, half, 0f, half);
        var source = InterleaveSample(new TransformSample(Rotation: quarterTurnX));
        Assert.AreEqual(4d / 3d, RelativeRotationError(quarterTurnY, source), 1e-12d);
        Assert.AreEqual(0d, RelativeRotationError(-quarterTurnX, source));
        var identity = InterleaveSample(new TransformSample(Rotation: -Quaternion.Identity));
        Assert.AreEqual(0d, RelativeRotationError(Quaternion.Identity, identity));
        Assert.IsTrue(double.IsPositiveInfinity(RelativeRotationError(quarterTurnX, identity)));
    }

    [TestMethod]
    [TestCategory("Corpus")]
    [TestCategory("SplineRecompression")]
    public void AdaptiveSplineRecompressionMeasuresEveryFrame()
    {
        var paths = GetFixturePaths(out string root);
        var files = new RecompressionFile[paths.Length];
        Parallel.For(0, paths.Length, index => files[index] = CompareRecompressedFile(paths[index], root));

        int measuredTransforms = files.Sum(file => file.MeasuredTransformTracks);
        int measuredFloats = files.Sum(file => file.MeasuredFloatTracks);
        int issueFiles = files.Count(file => file.Issues.Any(issue => !issue.SourceExcluded));
        int excludedTracks = files.Sum(file => file.Issues.Count(issue => issue.SourceExcluded));
        string? report = Environment.GetEnvironmentVariable(RecompressionReportVariable);
        if (!string.IsNullOrWhiteSpace(report))
            WriteRecompressionReport(report, root, files);

        Trace.WriteLine($"Compared {measuredTransforms} transform tracks and {measuredFloats} float tracks across " +
            $"{files.Count(file => file.Animations > 0)} animation files from {files.Length} packfiles. " +
            $"Excluded {excludedTracks} tracks with invalid source samples.");
        Trace.WriteLine($"Corpus-wide relative peaks: translation {files.Max(file => file.Translation?.Error):G9}, " +
            $"rotation {files.Max(file => file.Rotation?.Error):G9}, scale {files.Max(file => file.Scale?.Error):G9}, " +
            $"float {files.Max(file => file.Float?.Error):G9}.");
        foreach (var file in files.Where(file => file.Issues.Count != 0))
            foreach (var issue in file.Issues)
                Trace.WriteLine($"{file.Path}, animation {issue.Animation}, {issue.TrackKind} track {issue.Track}" +
                    $"{(issue.SourceExcluded ? " (invalid source)" : "")}: " +
                    $"{issue.ErrorType}: {issue.Message}");

        Assert.IsGreaterThan(0, measuredTransforms + measuredFloats, "Expected at least one measurable animation track.");
        Assert.AreEqual(0, issueFiles, $"{issueFiles} files had incomplete recompression comparisons. See the report or test output.");
    }

    private static RecompressionFile CompareRecompressedFile(string path, string root)
    {
        var result = new RecompressionFile(Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'));
        try
        {
            var pack = ReadHKX(path);
            foreach (var animation in pack.SortedObjects.OfType<hkaAnimation>())
            {
                int index = result.Animations++;
                result.TransformTracks += animation.m_numberOfTransformTracks;
                result.FloatTracks += animation.m_numberOfFloatTracks;
                try
                {
                    var input = animation switch
                    {
                        hkaSplineCompressedAnimation spline => SampleSplineForRecompression(spline),
                        hkaInterleavedUncompressedAnimation interleaved => CopyInterleavedForRecompression(interleaved),
                        _ => throw new NotSupportedException($"Unsupported source animation {animation.GetType().Name}.")
                    };
                    if (input.Frames < 2 || input.Capacity is < 2 or > 256)
                        throw new InvalidDataException("The source frame grid is outside the adaptive encoder's supported range.");
                    CompareTransformTracks(input, index, result);
                    CompareFloatTracks(input, index, result);
                }
                catch (Exception error) when (IsRecompressionDataError(error))
                {
                    result.RecordIssue(index, null, null, error);
                }
            }
        }
        catch (Exception error) when (IsRecompressionDataError(error))
        {
            result.RecordIssue(null, null, null, error);
        }
        return result;
    }

    private static bool IsRecompressionDataError(Exception error) =>
        error is ArgumentException or ArithmeticException or InvalidDataException or IOException or NotSupportedException;

    private static RecompressionInput SampleSplineForRecompression(hkaSplineCompressedAnimation animation)
    {
        var records = SplineTransformCodec.Unpack(animation);
        var layout = records.Layout;
        int tracks = layout.TransformTrackCount;
        int seams = Math.Max(0, layout.BlockCount - 1);
        var transforms = new Matrix4x4[checked(layout.FrameCount * tracks)];
        var rightTransforms = new Matrix4x4[checked(seams * tracks)];
        var floats = CreateFloatStorage(layout.FloatTrackCount, layout.FrameCount);
        var rightFloats = CreateFloatStorage(layout.FloatTrackCount, seams);

        for (int blockIndex = 0; blockIndex < layout.BlockCount; blockIndex++)
        {
            var block = records.Blocks[blockIndex];
            int first = blockIndex * (layout.MaxFramesPerBlock - 1);
            int frames = SplineTransformCodec.GetBlockFrameCount(layout, blockIndex);
            int start = blockIndex == 0 ? 0 : 1;
            for (int track = 0; track < tracks; track++)
            {
                var samples = SplineTransformCodec.SampleDenseTransformTrack(block.TransformTracks[track], frames);
                if (start != 0)
                    rightTransforms[(blockIndex - 1) * tracks + track] = InterleaveSample(samples[0]);
                for (int frame = start; frame < frames; frame++)
                    transforms[(first + frame) * tracks + track] = InterleaveSample(samples[frame]);
            }

            if (floats.Length == 0)
                continue;
            var blockFloats = SplineTransformCodec.SampleFloatBlock(layout, blockIndex, block);
            for (int track = 0; track < floats.Length; track++)
            {
                if (start != 0)
                    rightFloats[track][blockIndex - 1] = blockFloats[track][0];
                Array.Copy(blockFloats[track], start, floats[track], first + start, frames - start);
            }
        }

        return new RecompressionInput(layout.FrameCount, layout.MaxFramesPerBlock, animation.m_duration, tracks,
            transforms, rightTransforms, floats, rightFloats);
    }

    private static RecompressionInput CopyInterleavedForRecompression(hkaInterleavedUncompressedAnimation animation)
    {
        int tracks = animation.m_numberOfTransformTracks;
        int floatTracks = animation.m_numberOfFloatTracks;
        int frames = tracks > 0 ? animation.m_transforms.Count / tracks :
            floatTracks > 0 ? animation.m_floats.Count / floatTracks : 0;
        if (tracks < 0 || floatTracks < 0 || frames * tracks != animation.m_transforms.Count ||
            frames * floatTracks != animation.m_floats.Count)
            throw new InvalidDataException("The interleaved sample arrays disagree with the frame grid.");
        var floats = CreateFloatStorage(floatTracks, frames);
        for (int track = 0; track < floatTracks; track++)
            for (int frame = 0; frame < frames; frame++)
                floats[track][frame] = animation.m_floats[frame * floatTracks + track];
        return new RecompressionInput(frames, 256, animation.m_duration, tracks, animation.m_transforms.ToArray(),
            [], floats, CreateFloatStorage(floatTracks, 0));
    }

    private static float[][] CreateFloatStorage(int tracks, int frames)
    {
        var samples = new float[tracks][];
        for (int track = 0; track < tracks; track++)
            samples[track] = new float[frames];
        return samples;
    }

    private static Matrix4x4 InterleaveSample(TransformSample sample)
    {
        var (t, r, s) = sample.Resolve();
        return new Matrix4x4(t.X, t.Y, t.Z, 0f, r.X, r.Y, r.Z, r.W, s.X, s.Y, s.Z, 0f, 0f, 0f, 0f, 0f);
    }

    private static SplineRecordSet Recompress(RecompressionInput input, Matrix4x4[] transforms, int tracks, float[] floats)
    {
        var source = new hkaInterleavedUncompressedAnimation
        {
            m_type = (int)AnimationType.HK_INTERLEAVED_ANIMATION,
            m_duration = input.Duration,
            m_numberOfTransformTracks = tracks,
            m_transforms = transforms,
            m_numberOfFloatTracks = floats.Length == 0 ? 0 : 1,
            m_floats = floats
        };
        return SplineTransformCodec.Unpack(SplineTransformCodec.Compress(source, maxFramesPerBlock: input.Capacity));
    }

    private static void CompareTransformTracks(RecompressionInput input, int animation, RecompressionFile file)
    {
        if (input.TransformCount == 0)
            return;
        SplineRecordSet? batch = null;
        try
        {
            batch = Recompress(input, input.Transforms, input.TransformCount, []);
        }
        catch (Exception error) when (IsRecompressionDataError(error) && input.TransformCount > 1)
        {
            // Retry by track so one rejected curve does not hide errors in the remaining tracks.
        }
        catch (Exception error) when (IsRecompressionDataError(error))
        {
            file.RecordIssue(animation, "transform", 0, error, HasInvalidTransformSamples(input, 0));
            return;
        }

        for (int track = 0; track < input.TransformCount; track++)
        {
            try
            {
                var records = batch;
                if (records is null)
                {
                    var single = new Matrix4x4[input.Frames];
                    for (int frame = 0; frame < single.Length; frame++)
                        single[frame] = input.Transforms[frame * input.TransformCount + track];
                    records = Recompress(input, single, 1, []);
                }

                ErrorPeak? translation = null, rotation = null, scale = null;
                ErrorPeak? rightTranslation = null, rightRotation = null, rightScale = null;
                for (int blockIndex = 0; blockIndex < records.Layout.BlockCount; blockIndex++)
                {
                    int first = blockIndex * (input.Capacity - 1);
                    int frames = SplineTransformCodec.GetBlockFrameCount(records.Layout, blockIndex);
                    var samples = SplineTransformCodec.SampleDenseTransformTrack(
                        records.Blocks[blockIndex].TransformTracks[batch is null ? 0 : track], frames);
                    for (int local = 0; local < frames; local++)
                    {
                        int frame = first + local;
                        var original = input.Transforms[frame * input.TransformCount + track];
                        var (t, r, s) = samples[local].Resolve();
                        translation = IncludePeak(translation, RelativeVectorError(t, original.M11, original.M12, original.M13),
                            animation, track, frame, blockIndex);
                        scale = IncludePeak(scale, RelativeVectorError(s, original.M31, original.M32, original.M33),
                            animation, track, frame, blockIndex);
                        rotation = IncludePeak(rotation, RelativeRotationError(r, original), animation, track, frame, blockIndex);
                        if (local == 0 && blockIndex > 0 && input.RightSeamTransforms.Length != 0)
                        {
                            var right = input.RightSeamTransforms[(blockIndex - 1) * input.TransformCount + track];
                            rightTranslation = IncludePeak(rightTranslation, RelativeVectorError(t, right.M11, right.M12, right.M13),
                                animation, track, frame, blockIndex);
                            rightScale = IncludePeak(rightScale, RelativeVectorError(s, right.M31, right.M32, right.M33),
                                animation, track, frame, blockIndex);
                            rightRotation = IncludePeak(rightRotation, RelativeRotationError(r, right), animation, track, frame, blockIndex);
                        }
                    }
                }
                file.Translation = LargerPeak(file.Translation, translation);
                file.Rotation = LargerPeak(file.Rotation, rotation);
                file.Scale = LargerPeak(file.Scale, scale);
                file.RightSeamTranslation = LargerPeak(file.RightSeamTranslation, rightTranslation);
                file.RightSeamRotation = LargerPeak(file.RightSeamRotation, rightRotation);
                file.RightSeamScale = LargerPeak(file.RightSeamScale, rightScale);
                file.MeasuredTransformTracks++;
            }
            catch (Exception error) when (IsRecompressionDataError(error))
            {
                file.RecordIssue(animation, "transform", track, error, HasInvalidTransformSamples(input, track));
            }
        }
    }

    private static void CompareFloatTracks(RecompressionInput input, int animation, RecompressionFile file)
    {
        for (int track = 0; track < input.Floats.Length; track++)
        {
            try
            {
                var source = input.Floats[track];
                var rightSeams = input.RightSeamFloats[track];
                var records = Recompress(input, [], 0, source);
                ErrorPeak? peak = null, rightPeak = null;
                for (int blockIndex = 0; blockIndex < records.Layout.BlockCount; blockIndex++)
                {
                    int first = blockIndex * (input.Capacity - 1);
                    var samples = SplineTransformCodec.SampleFloatBlock(records.Layout, blockIndex, records.Blocks[blockIndex])[0];
                    for (int local = 0; local < samples.Length; local++)
                    {
                        int frame = first + local;
                        peak = IncludePeak(peak, RelativeFloatError(samples[local], source[frame]), animation, track, frame, blockIndex);
                        if (local == 0 && blockIndex > 0 && rightSeams.Length != 0)
                            rightPeak = IncludePeak(rightPeak, RelativeFloatError(samples[local], rightSeams[blockIndex - 1]),
                                animation, track, frame, blockIndex);
                    }
                }
                file.Float = LargerPeak(file.Float, peak);
                file.RightSeamFloat = LargerPeak(file.RightSeamFloat, rightPeak);
                file.MeasuredFloatTracks++;
            }
            catch (Exception error) when (IsRecompressionDataError(error))
            {
                file.RecordIssue(animation, "float", track, error, input.Floats[track].Any(value => !float.IsFinite(value)) ||
                    input.RightSeamFloats[track].Any(value => !float.IsFinite(value)));
            }
        }
    }

    private static bool HasInvalidTransformSamples(RecompressionInput input, int track)
    {
        for (int index = track; index < input.Transforms.Length; index += input.TransformCount)
            if (!IsValidTransformSample(input.Transforms[index]))
                return true;
        for (int index = track; index < input.RightSeamTransforms.Length; index += input.TransformCount)
            if (!IsValidTransformSample(input.RightSeamTransforms[index]))
                return true;
        return false;

        static bool IsValidTransformSample(Matrix4x4 value) =>
            float.IsFinite(value.M11) && float.IsFinite(value.M12) && float.IsFinite(value.M13) &&
            float.IsFinite(value.M21) && float.IsFinite(value.M22) && float.IsFinite(value.M23) && float.IsFinite(value.M24) &&
            new Quaternion(value.M21, value.M22, value.M23, value.M24) != default &&
            float.IsFinite(value.M31) && float.IsFinite(value.M32) && float.IsFinite(value.M33);
    }

    private static ErrorPeak? LargerPeak(ErrorPeak? first, ErrorPeak? second) =>
        second is { } candidate && (first is null || candidate.Error > first.Value.Error) ? candidate : first;

    private static ErrorPeak IncludePeak(ErrorPeak? peak, double error, int animation, int track, int frame, int block)
    {
        if (!(error >= 0d))
            throw new InvalidDataException($"A comparison error at frame {frame}, block {block} is invalid.");
        return peak is { } previous && previous.Error >= error ? previous : new ErrorPeak(error, animation, track, frame, block);
    }

    private static double RelativeFloatError(float value, float original) =>
        AbsoluteRelativeError(Math.Abs((double)value - original), Math.Abs((double)original));

    private static double RelativeVectorError(Vector3 value, double x, double y, double z)
    {
        double dx = value.X - x, dy = value.Y - y, dz = value.Z - z;
        return AbsoluteRelativeError(Math.Sqrt(dx * dx + dy * dy + dz * dz), Math.Sqrt(x * x + y * y + z * z));
    }

    private static double RelativeRotationError(Quaternion value, Matrix4x4 original)
    {
        double x = value.X, y = value.Y, z = value.Z, w = value.W;
        double a = original.M21, b = original.M22, c = original.M23, d = original.M24;
        double left = Math.Sqrt(x * x + y * y + z * z + w * w);
        double right = Math.Sqrt(a * a + b * b + c * c + d * d);
        if (x * a + y * b + z * c + w * d < 0d)
            right = -right;
        double dx = x / left - a / right, dy = y / left - b / right;
        double dz = z / left - c / right, dw = w / left - d / right;
        double halfChord = Math.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw) / 2d;
        double difference = 4d * Math.Asin(Math.Min(1d, halfChord));
        double originalAngle = 2d * Math.Atan2(Math.Sqrt(a * a + b * b + c * c), Math.Abs(d));
        return AbsoluteRelativeError(difference, originalAngle);
    }

    private static double AbsoluteRelativeError(double difference, double magnitude)
    {
        if (!double.IsFinite(difference) || !double.IsFinite(magnitude))
            return double.NaN;
        if (magnitude > 0d)
            return difference / magnitude;
        return difference == 0d ? 0d : double.PositiveInfinity;
    }

    private static void WriteRecompressionReport(string path, string root, RecompressionFile[] files)
    {
        string destination = Path.GetFullPath(path);
        string staging = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(staging, FileMode.CreateNew))
                JsonSerializer.Serialize(stream, new
                {
                    CorpusRoot = root,
                    Metric = "Absolute relative error (dimensionless). Translation and scale divide Euclidean distance by the original vector magnitude. Rotation divides the shortest angular difference by the original orientation's shortest angle from identity. Floats divide absolute difference by the original absolute value.",
                    ZeroReference = "An exact match gives zero. A nonzero difference gives positive infinity, stored as the string Infinity.",
                    SeamPolicy = "The earlier block supplies the dense input at a shared frame. Primary errors compare both output sides to that input. RightSeam errors compare the later output to the original later side.",
                    Files = files
                }, new JsonSerializerOptions { WriteIndented = true });
            File.Move(staging, destination, overwrite: true);
        }
        finally
        {
            File.Delete(staging);
        }
    }
}
