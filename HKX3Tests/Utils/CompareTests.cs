using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics;
using System.Globalization;
using System.Xml;

namespace HKX3.Tests
{
    /// \brief Checks decoded hierarchies and compares complete round trips from untouched packfile fixtures.
    [TestClass]
    public class CompareTests
    {
        private const string CorpusRootVariable = "HKX3_TEST_CORPUS";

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
            CheckFixtures("XML to XML", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var originalXML = Path.Combine(directory, "input.xml");
                var resultXML = Path.Combine(directory, "result.xml");
                var fromXML = RoundTripXML(input, expected, originalXML, failures);
                WriteXML(fromXML, resultXML);
                CheckFile(originalXML, resultXML, failures);
                CheckHierarchy(expected, Util.ReadXML(resultXML, input.Header), "XML to XML", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void HKXToHKXDeepCompare()
        {
            CheckFixtures("HKX to HKX", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var resultHKX = Path.Combine(directory, "result.hkx");
                WriteHKX(input, resultHKX);
                CheckFile(path, resultHKX, failures);
                CheckHierarchy(expected, ReadHKX(resultHKX), "HKX to HKX", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void HKXToXMLToHKXDeepCompare()
        {
            CheckFixtures("HKX to XML to HKX", (path, directory, failures) =>
            {
                var expected = ReadHKX(path);
                var originalSidecar = Path.Combine(directory, "input.hkx.ids.json");
                Util.WriteHKXIdSidecar(path, originalSidecar);
                var input = ReadHKX(path, originalSidecar);
                var fromXML = RoundTripXML(input, expected, Path.Combine(directory, "intermediate.xml"), failures);
                var resultHKX = Path.Combine(directory, "result.hkx");
                var resultSidecar = resultHKX + ".ids.json";
                WriteHKX(fromXML, resultHKX, preserveXMLIds: true);
                CheckFile(path, resultHKX, failures);
                CheckFile(originalSidecar, resultSidecar, failures);
                CheckHierarchy(expected, ReadHKX(resultHKX, resultSidecar), "HKX to XML to HKX", failures);
            });
        }

        [TestMethod]
        [TestCategory("Corpus")]
        public void XMLToHKXToXMLDeepCompare()
        {
            CheckFixtures("XML to HKX to XML", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var originalXML = Path.Combine(directory, "input.xml");
                var intermediateHKX = Path.Combine(directory, "intermediate.hkx");
                var resultXML = Path.Combine(directory, "result.xml");
                var fromXML = RoundTripXML(input, expected, originalXML, failures);
                WriteHKX(fromXML, intermediateHKX, preserveXMLIds: true);
                var fromHKX = ReadHKX(intermediateHKX, intermediateHKX + ".ids.json");
                CheckHierarchy(expected, fromHKX, "XML to HKX", failures);
                WriteXML(fromHKX, resultXML);
                CheckFile(originalXML, resultXML, failures);
                CheckHierarchy(expected, Util.ReadXML(resultXML, input.Header), "XML to HKX to XML", failures);
            });
        }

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

        /// \brief Reads the HKX and opens a sidecar only when its path is supplied.
        private static PackFile ReadHKX(string path, string? sidecarPath = null)
        {
            using var stream = File.OpenRead(path);
            using var sidecar = sidecarPath is null ? null : File.OpenRead(sidecarPath);
            return Util.ReadHKX(stream, sidecar);
        }

        private static void WriteHKX(PackFile packFile, string path, bool preserveXMLIds = false)
        {
            using var stream = File.Create(path);
            if (preserveXMLIds)
            {
                using var sidecar = File.Create(path + ".ids.json");
                Util.WriteHKX(packFile, stream, sidecar);
            }
            else
            {
                Util.WriteHKX(packFile, stream);
            }
        }

        private static void WriteXML(PackFile packFile, string path)
        {
            using var stream = File.Create(path);
            Util.WriteXML(packFile, stream);
        }

        private static PackFile RoundTripXML(PackFile input, PackFile expected, string path, List<string> failures)
        {
            WriteXML(input, path);
            using (var reader = XmlReader.Create(path))
            {
                reader.MoveToContent();
                if (reader.GetAttribute("classversion") != expected.Header.FileVersion.ToString(CultureInfo.InvariantCulture))
                    failures.Add("XML classversion changed.");
                if (reader.GetAttribute("contentsversion") != expected.Header.ContentsVersionString)
                    failures.Add("XML contentsversion changed.");
            }

            var result = Util.ReadXML(path, input.Header);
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
            long expectedLength = expectedFile.Length;
            long actualLength = actualFile.Length;
            if (expectedLength != actualLength)
            {
                failures.Add($"File mismatch: '{Path.GetFileName(expected)}' has {expectedLength} bytes, " +
                    $"'{Path.GetFileName(actual)}' has {actualLength} bytes.");
                return;
            }

            Span<byte> expectedBuffer = stackalloc byte[4096];
            Span<byte> actualBuffer = stackalloc byte[4096];
            for (long offset = 0; offset < expectedLength;)
            {
                int count = (int)Math.Min(expectedBuffer.Length, expectedLength - offset);
                var expectedBytes = expectedBuffer[..count];
                var actualBytes = actualBuffer[..count];
                expectedFile.ReadExactly(expectedBytes);
                actualFile.ReadExactly(actualBytes);
                if (!expectedBytes.SequenceEqual(actualBytes))
                {
                    int difference = expectedBytes.CommonPrefixLength(actualBytes);
                    failures.Add($"File mismatch at byte offset {offset + difference}: " +
                        $"'{Path.GetFileName(expected)}' has 0x{expectedBytes[difference]:X2}, " +
                        $"'{Path.GetFileName(actual)}' has 0x{actualBytes[difference]:X2}.");
                    return;
                }

                offset += count;
            }
        }
    }
}
