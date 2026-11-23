using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Xml;

namespace HKX2.Tests
{
    /// \brief Checks decoded hierarchies and complete round-trip files against sanitized inputs using diff and cmp on PATH.
    [TestClass]
    public class CompareTests
    {
        [TestMethod]
        public void XmlToXmlDeepCompare()
        {
            CheckFixtures("XML to XML", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var originalXml = Path.Combine(directory, "input.xml");
                var resultXml = Path.Combine(directory, "result.xml");
                var fromXml = RoundTripXml(input, expected, originalXml, failures);
                WriteXml(fromXml, resultXml);
                CheckFile("diff", originalXml, resultXml, failures);
                CheckHierarchy(expected, Util.ReadXmlPackFile(resultXml, input.Header), "XML to XML", failures);
            });
        }

        [TestMethod]
        public void HkxToHkxDeepCompare()
        {
            CheckFixtures("HKX to HKX", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var resultHkx = Path.Combine(directory, "result.hkx");
                WriteHkx(input, resultHkx);
                CheckFile("cmp", path, resultHkx, failures);
                CheckHierarchy(expected, Util.ReadHKX(resultHkx), "HKX to HKX", failures);
            });
        }

        [TestMethod]
        public void HkxToXmlToHkxDeepCompare()
        {
            CheckFixtures("HKX to XML to HKX", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var fromXml = RoundTripXml(input, expected, Path.Combine(directory, "intermediate.xml"), failures);
                var resultHkx = Path.Combine(directory, "result.hkx");
                WriteHkx(fromXml, resultHkx);
                CheckFile("cmp", path, resultHkx, failures);
                CheckHierarchy(expected, Util.ReadHKX(resultHkx), "HKX to XML to HKX", failures);
            });
        }

        [TestMethod]
        public void XmlToHkxToXmlDeepCompare()
        {
            CheckFixtures("XML to HKX to XML", (path, directory, failures) =>
            {
                var (expected, input) = ReadFixture(path);
                var originalXml = Path.Combine(directory, "input.xml");
                var intermediateHkx = Path.Combine(directory, "intermediate.hkx");
                var resultXml = Path.Combine(directory, "result.xml");
                var fromXml = RoundTripXml(input, expected, originalXml, failures);
                WriteHkx(fromXml, intermediateHkx, preserveXmlIds: true);
                var fromHkx = Util.ReadHKX(intermediateHkx);
                CheckHierarchy(expected, fromHkx, "XML to HKX", failures);
                WriteXml(fromHkx, resultXml);
                CheckFile("diff", originalXml, resultXml, failures);
                CheckHierarchy(expected, Util.ReadXmlPackFile(resultXml, input.Header), "XML to HKX to XML", failures);
            });
        }

        /// \brief Reports all failed fixtures before failing the test.
        private static void CheckFixtures(string route, Action<string, string, List<string>> check)
        {
            var paths = GetFixturePaths();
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
                check(SanitizeFixture(path, directory), directory, failures);
            }
            catch (Exception exception)
            {
                failures.Add($"Round-trip error: {exception}");
            }
        }

        /// \brief Creates a sanitized scratch input and retains its optional object ID sidecar.
        private static string SanitizeFixture(string path, string directory)
        {
            var sanitizedPath = Path.Combine(directory, "sanitized.hkx");
            using (var input = File.OpenRead(path))
                File.WriteAllBytes(sanitizedPath, Util.ReadSanitizedHKX(input));

            var sanitizedSidecar = sanitizedPath + ".ids.json";
            try
            {
                File.Copy(path + ".ids.json", sanitizedSidecar, overwrite: true);
            }
            catch (FileNotFoundException)
            {
                File.Delete(sanitizedSidecar);
            }

            return sanitizedPath;
        }

        private static string[] GetFixturePaths()
        {
            var dataDirectory = Path.GetFullPath("data");
            if (!Directory.Exists(dataDirectory))
            {
                dataDirectory = typeof(CompareTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .Single(attribute => attribute.Key == "WorkspaceDataDirectory").Value!;
            }

            var paths = Directory.EnumerateFiles(dataDirectory, "*.hkx", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MatchCasing = MatchCasing.CaseInsensitive,
                IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint,
            }).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            Assert.IsTrue(paths.Length > 0, $"No HKX fixtures found under '{dataDirectory}'.");
            return paths;
        }

        /// \brief Loads an independent expected packfile so a writer cannot change the comparison baseline.
        private static (PackFile Expected, PackFile Input) ReadFixture(string path) => (Util.ReadHKX(path), Util.ReadHKX(path));

        private static void WriteHkx(PackFile packFile, string path, bool preserveXmlIds = false)
        {
            using var stream = File.Create(path);
            if (preserveXmlIds)
            {
                using var sidecar = File.Create(path + ".ids.json");
                Util.WriteHKX(packFile, stream, sidecar);
            }
            else
            {
                Util.WriteHKX(packFile, stream);
            }
        }

        private static void WriteXml(PackFile packFile, string path)
        {
            using var stream = File.Create(path);
            Util.WriteXml(packFile, stream);
        }

        private static PackFile RoundTripXml(PackFile input, PackFile expected, string path, List<string> failures)
        {
            WriteXml(input, path);
            using (var reader = XmlReader.Create(path))
            {
                reader.MoveToContent();
                if (reader.GetAttribute("classversion") != expected.Header.FileVersion.ToString(CultureInfo.InvariantCulture))
                    failures.Add("XML classversion changed.");
                if (reader.GetAttribute("contentsversion") != expected.Header.ContentsVersionString)
                    failures.Add("XML contentsversion changed.");
            }

            var result = Util.ReadXmlPackFile(path, input.Header);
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

        private static void CheckFile(string tool, string expected, string actual, List<string> failures)
        {
            var startInfo = new ProcessStartInfo(tool)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (tool == "diff")
                startInfo.ArgumentList.Add("-q");
            startInfo.ArgumentList.Add("--");
            startInfo.ArgumentList.Add(expected);
            startInfo.ArgumentList.Add(actual);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start {tool}.");
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            var stdout = output.GetAwaiter().GetResult().Trim();
            var stderr = error.GetAwaiter().GetResult().Trim();
            var diagnostic = stdout.Length > 0 ? stdout : stderr;

            if (process.ExitCode == 1)
                failures.Add($"File mismatch ({tool}): {diagnostic}");
            else if (process.ExitCode != 0)
                failures.Add($"Comparison tool error ({tool}, exit {process.ExitCode}): {diagnostic}");
        }
    }
}
