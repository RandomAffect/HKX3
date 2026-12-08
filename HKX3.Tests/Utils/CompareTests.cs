using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Xml;
using System.Xml.Linq;

namespace HKX3.Tests
{
    /// \brief Checks decoded hierarchies and compares complete round trips from untouched packfile fixtures.
    [TestClass]
    public partial class CompareTests
    {
        private const string CorpusRootVariable = "HKX3_TEST_CORPUS";
        private const string SplineNamespace = "urn:hkx3:spline";

        [TestMethod]
        [TestCategory("Corpus")]
        public void ReportLargestBinaryReadDepth()
        {
            var paths = GetFixturePaths(out var dataDirectory);
            var deepest = (Path: string.Empty, Level: 0, ClassName: string.Empty, Offset: 0u);
            foreach (var path in paths)
            {
                var reader = new PackFileDeserializer();
                try
                {
                    using var stream = File.OpenRead(path);
                    reader.Deserialize(new BinaryReaderEx(stream));
                }
                catch (Exception error)
                {
                    throw new InvalidDataException(
                        $"Could not measure binary read depth in '{Path.GetRelativePath(dataDirectory, path)}'. {error.Message}", error);
                }

                var reached = reader.DeepestObject ?? throw new AssertFailedException($"No object was read from '{path}'.");
                if (reached.Level > deepest.Level)
                    deepest = (path, reached.Level, reached.ClassName, reached.Offset);
            }

            Console.WriteLine($"Largest binary read first-visit depth was {deepest.Level} across {paths.Length} HKX packfiles. " +
                $"Object '{deepest.ClassName}' at __data__+0x{deepest.Offset:X} in '{Path.GetRelativePath(dataDirectory, deepest.Path)}'.");
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void XMLToXMLDeepCompare()
        {
            CheckFixtures("XML to XML", (path, _, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                using var originalXML = new MemoryStream();
                using var resultXML = new MemoryStream();
                var fromXML = RoundTripXML(input, expected, originalXML, failures);
                Util.WriteXML(fromXML, resultXML);
                CheckStreams(originalXML, "input.xml", resultXML, "result.xml", failures);
                resultXML.Position = 0;
                CheckHierarchy(expected, Util.ReadXML(resultXML), "XML to XML", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void HKXToHKXDeepCompare()
        {
            CheckFixtures("HKX to HKX", (path, _, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                using var source = File.OpenRead(path);
                using var resultHKX = new MemoryStream();
                var ids = new PackFileSerializer().SerializeWithObjectIds(input, new BinaryWriterEx(resultHKX));
                CheckStreams(source, Path.GetFileName(path), resultHKX, "result.hkx", failures);
                resultHKX.Position = 0;
                var restored = new PackFileDeserializer().DeserializeWithObjectIds(new BinaryReaderEx(resultHKX), ids);
                CheckHierarchy(expected, restored, "HKX to HKX", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void HKXToXMLToHKXDeepCompare()
        {
            CheckFixtures("HKX to XML to HKX", (path, _, failures) =>
            {
                using var source = File.OpenRead(path);
                using var originalSidecar = new MemoryStream();
                using var intermediateXML = new MemoryStream();
                using var resultHKX = new MemoryStream();
                using var resultSidecar = new MemoryStream();
                var expected = Util.ReadHKX(source);
                source.Position = 0;
                var snapshot = HKXIdSidecar.ReadSnapshot(source, null, path, null);
                HKXIdSidecar.Write(snapshot, originalSidecar);
                source.Position = 0;
                originalSidecar.Position = 0;
                var input = Util.ReadHKX(source, originalSidecar);
                var fromXML = RoundTripXML(input, expected, intermediateXML, failures);
                Util.WriteStagedHKX(fromXML, resultHKX, resultSidecar);
                CheckStreams(source, Path.GetFileName(path), resultHKX, "result.hkx", failures);
                CheckStreams(originalSidecar, "input.hkx.ids.json", resultSidecar, "result.hkx.ids.json", failures);
                resultHKX.Position = 0;
                resultSidecar.Position = 0;
                CheckHierarchy(expected, Util.ReadHKX(resultHKX, resultSidecar), "HKX to XML to HKX", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void XMLToHKXToXMLDeepCompare()
        {
            CheckFixtures("XML to HKX to XML", (path, _, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                using var originalXML = new MemoryStream();
                using var intermediateHKX = new MemoryStream();
                using var intermediateSidecar = new MemoryStream();
                using var resultXML = new MemoryStream();
                var fromXML = RoundTripXML(input, expected, originalXML, failures);
                Util.WriteStagedHKX(fromXML, intermediateHKX, intermediateSidecar);
                intermediateHKX.Position = 0;
                intermediateSidecar.Position = 0;
                var fromHKX = Util.ReadHKX(intermediateHKX, intermediateSidecar);
                CheckHierarchy(expected, fromHKX, "XML to HKX", failures);
                Util.WriteXML(fromHKX, resultXML);
                using var originalWithSidecarIds = WithoutInlineObjectIds(originalXML);
                using var resultWithSidecarIds = WithoutInlineObjectIds(resultXML);
                CheckStreams(originalWithSidecarIds, "input.xml", resultWithSidecarIds, "result.xml", failures);
                resultXML.Position = 0;
                CheckHierarchy(expected, Util.ReadXML(resultXML), "XML to HKX to XML", failures);
            });
        }

        /// \brief Retains XML payloads and all IDs carried through the binary step by the version 2 sidecar.
        private static MemoryStream WithoutInlineObjectIds(Stream input)
        {
            input.Position = 0;
            var document = XDocument.Load(input, LoadOptions.PreserveWhitespace);
            foreach (var element in document.Descendants("hkobject").Where(element => element.Parent?.Name == "hkparam"))
                element.Attribute("name")?.Remove();
            var output = new MemoryStream();
            document.Save(output, SaveOptions.DisableFormatting);
            return output;
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void NativeSplineSamplesRetainSourceTimesAndApplyWithoutEdits()
        {
            int clipCount = 0;
            int noOpPackCount = 0;
            bool skippedFrames = false;
            bool differentKnotSets = false;
            bool differentSeamSamples = false;
            CheckFixtures("Native spline samples", (path, directory, failures) =>
            {
                var pack = ReadHKX(path);
                bool appliedSamples = false;
                foreach (var animation in pack.SortedObjects.OfType<hkaSplineCompressedAnimation>())
                {
                    var records = SplineTransformCodec.Unpack(animation);
                    var clip = SplineTransformCodec.Decode(animation);
                    CheckSampleTimes(records, clip, ref skippedFrames, ref differentKnotSets, ref differentSeamSamples);
                    clipCount++;

                    if (clip.BlockCount < 2)
                        continue;

                    using var xml = new MemoryStream();
                    SparseTransformClipXml.Write(clip, xml);
                    xml.Position = 0;
                    SplineTransformCodec.EncodeInto(animation, SparseTransformClipXml.Read(xml));
                    appliedSamples = true;
                }

                if (appliedSamples)
                {
                    var result = Path.Combine(directory, "sample-no-op.hkx");
                    WriteHKX(pack, result);
                    CheckFile(path, result, failures);
                    noOpPackCount++;
                }
            });

            Trace.WriteLine($"Checked sparse times for {clipCount} spline clips and whole-file sample no-ops for {noOpPackCount} multi-block packfiles.");
            Assert.IsGreaterThan(0, noOpPackCount, "The corpus needs a packfile with a multi-block spline clip.");
            Assert.IsTrue(skippedFrames, "The corpus needs a varying channel that skips frames.");
            Assert.IsTrue(differentKnotSets, "The corpus needs a track with varying channels sampled at different knots.");
            Assert.IsTrue(differentSeamSamples, "The corpus needs different explicit samples on the two sides of a shared frame.");
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void NativeSplineConstantEditsChangeOnlyTheAuthoredBytes()
        {
            int editedPackCount = 0;
            CheckFixtures("Native spline constant edits", (path, directory, failures) =>
            {
                const int block = 1;
                const int track = 0;
                var pack = ReadHKX(path);
                var objects = pack.SortedObjects;
                var bindings = objects.OfType<hkaAnimationBinding>().ToArray();
                var animations = objects.OfType<hkaSplineCompressedAnimation>().ToArray();
                for (int animationIndex = 0; animationIndex < animations.Length; animationIndex++)
                {
                    var animation = animations[animationIndex];
                    if (animation.m_numBlocks < 2 || animation.m_numberOfTransformTracks == 0 || animation.m_numberOfFloatTracks == 0
                        || !bindings.Any(binding => ReferenceEquals(binding.m_animation, animation)
                            && binding.m_floatTrackToFloatSlotIndices.Count == animation.m_numberOfFloatTracks)
                        || GetConstantTranslationEdit(animation, block) is not { } edit)
                        continue;

                    byte[] expected = File.ReadAllBytes(path);
                    var sourcePayload = animation.m_data.AsSpan();
                    int payloadOffset = expected.AsSpan().IndexOf(sourcePayload);
                    Assert.IsTrue(payloadOffset >= 0 && expected.AsSpan().LastIndexOf(sourcePayload) == payloadOffset,
                        "The native spline payload must occupy one identifiable location in the source HKX.");
                    BinaryPrimitives.WriteSingleLittleEndian(expected.AsSpan(payloadOffset + edit.Offset), edit.Component);

                    var samples = SplineTransformCodec.Decode(animation);
                    int earlierFrame = samples.GetBlockFrameCount(block - 1) - 1;
                    var earlierSeam = samples[block - 1, track, earlierFrame];
                    Assert.AreEqual(edit.Original, samples[block, track, 0].Translation);
                    samples[block, track, 0] = samples[block, track, 0] with { Translation = edit.Edited };
                    SplineTransformCodec.EncodeInto(animation, samples);

                    var expectedPath = Path.Combine(directory, "constant-edit-expected.hkx");
                    var actualPath = Path.Combine(directory, "constant-edit-actual.hkx");
                    File.WriteAllBytes(expectedPath, expected);
                    WriteHKX(pack, actualPath);
                    CheckFile(expectedPath, actualPath, failures);

                    var reopened = ReadHKX(actualPath).SortedObjects.OfType<hkaSplineCompressedAnimation>().ElementAt(animationIndex);
                    var edited = SplineTransformCodec.Decode(reopened);
                    Assert.AreEqual(earlierSeam, edited[block - 1, track, earlierFrame]);
                    Assert.AreEqual(edit.Edited, edited[block, track, 0].Translation);
                    editedPackCount++;
                    break;
                }
            });

            Trace.WriteLine($"Checked byte-exact constant translation edits in {editedPackCount} native multi-block packfiles with bound float tracks.");
            Assert.IsGreaterThan(0, editedPackCount, "The corpus needs a bound, float-bearing, multi-block spline with an editable first translation track.");
        }

        /// \brief Locates a size-preserving translation edit from the first track's native flags and scalar bytes.
        private static (int Offset, float Component, Vector3 Original, Vector3 Edited)? GetConstantTranslationEdit(
            hkaSplineCompressedAnimation animation, int block)
        {
            var payload = animation.m_data.AsSpan();
            int blockStart = checked((int)animation.m_blockOffsets[block]);
            byte flags = payload[blockStart + 1]; // Translation flags are byte one of the first track mask.
            if ((flags & 0x70) != 0 || (flags & 7) == 0)
                return null;

            int offset = blockStart + animation.m_maskAndQuantizationSize;
            int firstAxis = -1;
            var original = Vector3.Zero;
            for (int axis = 0; axis < 3; axis++)
            {
                if ((flags & (1 << axis)) == 0)
                    continue;

                float value = BinaryPrimitives.ReadSingleLittleEndian(payload[offset..]);
                if (!float.IsFinite(value) || value == 0f)
                    return null;
                original[axis] = value;
                if (firstAxis < 0)
                    firstAxis = axis;
                offset += sizeof(float);
            }

            float component = original[firstAxis] + MathF.CopySign(1f, original[firstAxis]);
            if (!float.IsFinite(component) || component == original[firstAxis])
                return null;

            var edited = original;
            edited[firstAxis] = component;
            return (blockStart + animation.m_maskAndQuantizationSize, component, original, edited);
        }

        /// \brief Derives each channel's expected presence from the source records before checking the decoded clip.
        private static void CheckSampleTimes(SplineRecordSet records, SparseTransformClip clip, ref bool skippedFrames,
            ref bool differentKnotSets, ref bool differentSeamSamples)
        {
            var layout = records.Layout;
            Assert.AreEqual(layout.TransformTrackCount, clip.TrackCount);
            Assert.AreEqual(layout.FrameCount, clip.FrameCount);
            Assert.AreEqual(layout.BlockCount, clip.BlockCount);
            Assert.AreEqual(layout.MaxFramesPerBlock, clip.MaxFramesPerBlock);
            Assert.AreEqual(layout.FrameDurationBits, BitConverter.SingleToUInt32Bits(clip.FrameDuration));
            Assert.AreEqual(layout.DurationBits, BitConverter.SingleToUInt32Bits(clip.Duration));

            long expectedChannelSamples = 0;
            for (int block = 0; block < records.Blocks.Length; block++)
            {
                int frameCount = clip.GetBlockFrameCount(block);
                int previousEnd = block > 0 ? clip.GetBlockFrameCount(block - 1) - 1 : 0;
                if (block > 0)
                    Assert.AreEqual(clip.GetFrameTimestamp(block - 1, previousEnd), clip.GetFrameTimestamp(block, 0));

                var tracks = records.Blocks[block].TransformTracks;
                for (int track = 0; track < tracks.Length; track++)
                {
                    var record = tracks[track];
                    var translation = SourceFrames(record.Translation is not null, record.Translation?.KnotVector);
                    var rotation = SourceFrames(record.Rotation is not null, record.Rotation?.KnotVector);
                    var scale = SourceFrames(record.Scale is not null, record.Scale?.KnotVector);
                    RequireSamples(clip, block, track, translation, "translation", static sample => sample.Translation.HasValue);
                    RequireSamples(clip, block, track, rotation, "rotation", static sample => sample.Rotation.HasValue);
                    RequireSamples(clip, block, track, scale, "scale", static sample => sample.Scale.HasValue);
                    expectedChannelSamples += translation.Length + rotation.Length + scale.Length;

                    if (!skippedFrames)
                        skippedFrames = (record.Translation?.KnotVector is not null && translation.Length < frameCount)
                            || (record.Rotation?.KnotVector is not null && rotation.Length < frameCount)
                            || (record.Scale?.KnotVector is not null && scale.Length < frameCount);
                    if (!differentKnotSets)
                        differentKnotSets = HaveDifferentFrameSets(translation, rotation) || HaveDifferentFrameSets(translation, scale)
                            || HaveDifferentFrameSets(rotation, scale);
                    if (block > 0 && !differentSeamSamples)
                    {
                        var earlier = clip[block - 1, track, previousEnd];
                        var later = clip[block, track, 0];
                        differentSeamSamples = Differ(earlier.Translation, later.Translation) || Differ(earlier.Rotation, later.Rotation)
                            || Differ(earlier.Scale, later.Scale);
                    }
                }
            }

            long actualChannelSamples = clip.Entries.Sum(static entry =>
                (entry.Value.Translation.HasValue ? 1L : 0) + (entry.Value.Rotation.HasValue ? 1L : 0) + (entry.Value.Scale.HasValue ? 1L : 0));
            Assert.AreEqual(expectedChannelSamples, actualChannelSamples, "The decoded clip contains samples outside the source times.");
        }

        private static byte[] SourceFrames(bool present, SplineKnotVector? vector)
        {
            if (!present)
                return [];
            if (vector is null)
                return [0];

            int first = vector.Knots[vector.Degree];
            int last = vector.Knots[vector.Knots.Length - vector.Degree - 1];
            return vector.Knots.Where(frame => frame >= first && frame <= last).Distinct().ToArray();
        }

        private static void RequireSamples(SparseTransformClip clip, int block, int track, ReadOnlySpan<byte> frames,
            string channel, Func<TransformSample, bool> isPresent)
        {
            foreach (int frame in frames)
                if (!isPresent(clip[block, track, frame]))
                    Assert.Fail($"Missing {channel} sample at block {block}, track {track}, frame {frame}.");
        }

        private static bool HaveDifferentFrameSets(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right) =>
            left.Length > 1 && right.Length > 1 && !left.SequenceEqual(right);

        private static bool Differ<T>(T? left, T? right) where T : struct, IEquatable<T> =>
            left is T before && right is T after && !before.Equals(after);

        [TestMethod]
        public void FileComparisonReportsLengthAndByteMismatches()
        {
            var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N")));
            try
            {
                string expected = Path.Combine(directory.FullName, "expected.hkx");
                string actual = Path.Combine(directory.FullName, "actual.hkx");
                var bytes = new byte[8_195];
                File.WriteAllBytes(expected, bytes);
                File.WriteAllBytes(actual, bytes);
                var failures = new List<string>();

                CheckFile(expected, actual, failures);
                Assert.AreEqual(0, failures.Count);

                bytes[^1] = 0xFF;
                File.WriteAllBytes(actual, bytes);
                CheckFile(expected, actual, failures);
                StringAssert.Contains(failures.Single(), "byte offset 8194");

                failures.Clear();
                File.WriteAllBytes(actual, bytes[..^1]);
                CheckFile(expected, actual, failures);
                string lengthMismatch = failures.Single();
                StringAssert.Contains(lengthMismatch, "8195 bytes");
                StringAssert.Contains(lengthMismatch, "8194 bytes");
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }

        /// \brief Reports all failed fixtures before failing the test.
        private static void CheckFixtures(string route, Action<string, string, List<string>> check)
        {
            var paths = GetFixturePaths(out _);
            var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"compare-{Guid.NewGuid():N}")).FullName;
            int failed = 0;
            try
            {
                foreach (var path in paths)
                {
                    Trace.WriteLine(path);
                    var failures = new List<string>();
                    CheckFixture(path, directory, check, failures);
                    if (failures.Count == 0)
                        continue;

                    failed++;
                    Trace.WriteLine($"Failed fixture: {path}");
                    foreach (var failure in failures)
                        Trace.WriteLine($"  {failure}");
                }
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }

            var summary = $"{route}: {failed} of {paths.Length} fixtures failed.";
            Trace.WriteLine(summary);
            Assert.AreEqual(0, failed, $"{summary} See the test output for fixture diagnostics.");
        }

        private static void CheckFixture(string path, string directory, Action<string, string, List<string>> check,
            List<string> failures)
        {
            try
            {
                check(path, directory, failures);
            }
            catch (Exception exception)
            {
                failures.Add($"Round-trip error: {exception}");
            }
        }

        /// \brief Routes only the full, known legacy tagfile signature away from the packfile comparisons.
        private static bool HasLegacyBinaryTagfileSignature(string path)
        {
            ReadOnlySpan<byte> expected = [0x1E, 0x0D, 0xB0, 0xCA, 0xCE, 0xFA, 0x11, 0xD0];
            Span<byte> signature = stackalloc byte[expected.Length];
            using var stream = File.OpenRead(path);
            return stream.ReadAtLeast(signature, signature.Length, false) == signature.Length
                && signature.SequenceEqual(expected);
        }

        private static string[] GetFixturePaths(out string dataDirectory)
        {
            var configuredRoot = Environment.GetEnvironmentVariable(CorpusRootVariable);
            if (string.IsNullOrWhiteSpace(configuredRoot))
                Assert.Inconclusive($"Set {CorpusRootVariable} to the HKX fixture corpus directory to run corpus tests.");

            dataDirectory = Path.GetFullPath(configuredRoot);
            Assert.IsTrue(Directory.Exists(dataDirectory),
                $"The HKX fixture corpus directory configured by {CorpusRootVariable} does not exist: '{dataDirectory}'.");

            var paths = Directory.EnumerateFiles(dataDirectory, "*.hkx", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MatchCasing = MatchCasing.CaseInsensitive,
                IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint,
            }).Where(path => !HasLegacyBinaryTagfileSignature(path)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            Assert.IsTrue(paths.Length > 0, $"No HKX packfile fixtures found under '{dataDirectory}'.");
            return paths;
        }

        /// \brief Loads an independent expected packfile so a writer cannot change the comparison baseline.
        private static (PackFile Expected, PackFile Input) ReadFixture(string path) => (ReadHKX(path), ReadHKX(path));

        private static PackFile ReadHKX(string path)
        {
            using var stream = File.OpenRead(path);
            return Util.ReadHKX(stream);
        }

        private static void WriteHKX(PackFile packFile, string path)
        {
            using var stream = File.Create(path);
            Util.WriteHKX(packFile, stream);
        }

        private static PackFile RoundTripXML(PackFile input, PackFile expected, Stream xml, List<string> failures)
        {
            Util.WriteXML(input, xml);
            xml.Position = 0;
            using (var reader = XmlReader.Create(xml))
            {
                reader.MoveToContent();
                if (reader.GetAttribute("classversion") != expected.Header.FileVersion.ToString(CultureInfo.InvariantCulture))
                    failures.Add("XML classversion changed.");
                if (reader.GetAttribute("contentsversion") != expected.Header.ContentsVersionString)
                    failures.Add("XML contentsversion changed.");

                int expectedSplineCount = expected.SortedObjects.OfType<hkaSplineCompressedAnimation>().Count();
                if (expectedSplineCount != 0)
                {
                    int actualSplineCount = 0;
                    while (reader.ReadToFollowing("splineBlocks", SplineNamespace))
                    {
                        actualSplineCount++;
                        if (reader.GetAttribute("version") != "1")
                            failures.Add("Expected version 1 structured spline XML.");
                    }
                    if (expectedSplineCount != actualSplineCount)
                        failures.Add($"Expected {expectedSplineCount} structured spline payloads, found {actualSplineCount}.");
                }
            }

            xml.Position = 0;
            var result = Util.ReadXML(xml);
            CheckHierarchy(expected, result, "HKX to XML", failures);
            return result;
        }

        private static void CheckHierarchy(PackFile expected, PackFile actual, string route, List<string> failures)
        {
            try
            {
                PackFileAssert.AreEqual(expected, actual, route);
            }
            catch (AssertFailedException exception)
            {
                failures.Add($"Hierarchy mismatch: {exception.Message}");
            }
        }

        /// \brief Compares files in fixed-size chunks and reports a length or first-byte mismatch.
        private static void CheckFile(string expected, string actual, List<string> failures)
        {
            using var expectedFile = File.OpenRead(expected);
            using var actualFile = File.OpenRead(actual);
            CheckStreams(expectedFile, Path.GetFileName(expected), actualFile, Path.GetFileName(actual), failures);
        }

        private static void CheckStreams(Stream expected, string expectedName, Stream actual, string actualName, List<string> failures)
        {
            long expectedLength = expected.Length;
            long actualLength = actual.Length;
            if (expectedLength != actualLength)
            {
                failures.Add($"File mismatch: '{expectedName}' has {expectedLength} bytes, '{actualName}' has {actualLength} bytes.");
                return;
            }

            expected.Position = 0;
            actual.Position = 0;
            Span<byte> expectedBuffer = stackalloc byte[4096];
            Span<byte> actualBuffer = stackalloc byte[4096];
            for (long offset = 0; offset < expectedLength;)
            {
                int count = (int)Math.Min(expectedBuffer.Length, expectedLength - offset);
                var expectedBytes = expectedBuffer[..count];
                var actualBytes = actualBuffer[..count];
                expected.ReadExactly(expectedBytes);
                actual.ReadExactly(actualBytes);
                if (!expectedBytes.SequenceEqual(actualBytes))
                {
                    int difference = expectedBytes.CommonPrefixLength(actualBytes);
                    failures.Add($"File mismatch at byte offset {offset + difference}: " +
                        $"'{expectedName}' has 0x{expectedBytes[difference]:X2}, '{actualName}' has 0x{actualBytes[difference]:X2}.");
                    return;
                }

                offset += count;
            }
        }
    }
}
