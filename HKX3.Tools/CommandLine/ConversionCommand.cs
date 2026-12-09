using System;
using System.IO;

namespace HKX3.CommandLine;

internal static class ConversionCommand
{
    internal enum SidecarMode { None, Read, Write }

    /// \brief Converts one input file and publishes the output in the input directory.
    internal static int Run(string[] args, string command, string inputFormat, string outputExtension,
        SidecarMode sidecarMode, Func<Stream, Stream?, PackFile> read, Action<PackFile, Stream, Stream?> write)
        => RunCore(args, command,
            $"Convert a {inputFormat} file to {outputExtension} beside the input, replacing an existing output on success.",
            outputExtension, sidecarMode, (inputPath, sidecarPath) =>
            {
                using var input = File.OpenRead(inputPath);
                using var sidecar = sidecarPath is null ? null : File.OpenRead(sidecarPath);
                return read(input, sidecar);
            }, write);

    /// \brief Repairs a private copy of the input and publishes it on success.
    internal static int RunInPlace(string[] args, string command, string description, Action<Stream, bool, bool> repair)
    {
        bool autoCorrect = false;
        bool removeMismappings = false;
        int firstInput = 0;
        for (; firstInput < args.Length; firstInput++)
        {
            if (args[firstInput] is "-a" or "--auto-correct" && !autoCorrect)
                autoCorrect = true;
            else if (args[firstInput] is "-m" or "--remove-mismappings" && !removeMismappings)
                removeMismappings = true;
            else
                break;
        }

        return RunCore(args[firstInput..], command, description, null, SidecarMode.None,
            (inputPath, _) => inputPath, (inputPath, stage, _) =>
            {
                using (var input = File.OpenRead(inputPath))
                    input.CopyTo(stage);
                repair(stage, autoCorrect, removeMismappings);
            });
    }

    /// \brief Generates the XML object ID sidecar beside one binary HKX input.
    internal static int RunIdSidecar(string[] args, string command)
    {
        string usage = $"Usage: {command} [--] FILE";
        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine("Read a Skyrim SE HKX and write fresh XML object IDs to FILE.ids.json.");
            Console.WriteLine("  -h, --help  Show this help.");
            Console.WriteLine("Exit statuses: 0 success or help, 1 processing or file error, 2 invalid arguments.");
            return 0;
        }

        string? input = ReadInputPath(args, command, usage);
        if (input is null)
            return 2;

        try
        {
            string requestedInput = Path.GetFullPath(input);
            string requestedSidecar = requestedInput + ".ids.json";
            string inputPath = ResolveFileTarget(ResolveEntry(requestedInput));
            string outputPath = ResolveEntry(requestedSidecar);
            if (Util.FilePathsAlias(outputPath, inputPath))
            {
                Console.Error.WriteLine($"{command}: An output path refers to an input file.");
                return 2;
            }

            Util.WriteHKXIdSidecar(inputPath, outputPath);
            Console.WriteLine(requestedSidecar);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{command}: {input}: {error.Message}");
            return 1;
        }
    }

    /// \brief Checks one input file and prints counts, optionally preceded by individual findings.
    internal static int RunCheck(string[] args, string command)
    {
        string usage = $"Usage: {command} [--diagnostic] [--ragdoll-consistency] [--] FILE";
        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine("Check a Skyrim SE binary HKX packfile and print problem counts.");
            Console.WriteLine("  -h, --help                 Show this help.");
            Console.WriteLine("  -d, --diagnostic           Show individual findings and their locations.");
            Console.WriteLine("  -r, --ragdoll-consistency  Compare ragdoll poses, physics, and model centers of mass.");
            Console.WriteLine("Exit statuses: 0 clean or help, 1 findings or processing error, 2 invalid arguments, 3 file error.");
            return 0;
        }

        bool diagnostic = false;
        bool ragdollConsistency = false;
        int firstInput = 0;
        for (; firstInput < args.Length; firstInput++)
        {
            if ((args[firstInput] is "-d" or "--diagnostic") && !diagnostic)
                diagnostic = true;
            else if ((args[firstInput] is "-r" or "--ragdoll-consistency") && !ragdollConsistency)
                ragdollConsistency = true;
            else
                break;
        }
        string? input = ReadInputPath(args[firstInput..], command, usage);
        if (input is null)
            return 2;

        try
        {
            using var stream = File.OpenRead(input);
            var counts = new int[Enum.GetValues<HKXIssueKind>().Length];
            int total = 0;
            void Report(HKXIssueKind kind, string detail)
            {
                counts[(int)kind]++;
                total++;
                if (diagnostic)
                    Console.WriteLine($"{input}: {detail}");
            }

            RagdollConsistencyReport? ragdoll = null;
            if (ragdollConsistency)
                Util.CheckHKX(stream, Report, out ragdoll);
            else
                Util.CheckHKX(stream, Report);

            Console.WriteLine($"{input}: {total} problem(s).");
            Console.WriteLine($"  NaNs: {counts[(int)HKXIssueKind.NaN]}");
            Console.WriteLine($"  Infinities: {counts[(int)HKXIssueKind.Infinity]}");
            Console.WriteLine($"  Transform problems: {counts[(int)HKXIssueKind.Transform]}");
            Console.WriteLine($"  String problems: {counts[(int)HKXIssueKind.String]}");
            Console.WriteLine($"  Structural problems: {counts[(int)HKXIssueKind.Structure]}");
            if (ragdoll is not null)
                total += PrintRagdollConsistency(input, ragdoll, diagnostic);
            return total == 0 ? 0 : 1;
        }
        catch (Exception error) when (error is (IOException and not EndOfStreamException)
            or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"{command}: {input}: {error.Message}");
            return 3;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{command}: {input}: {error.Message}");
            return 1;
        }
    }

    /// \brief Prints optional ragdoll results and returns the count of inconsistent records.
    private static int PrintRagdollConsistency(string input, RagdollConsistencyReport report, bool diagnostic)
    {
        if (!report.HasRagdoll && report.Findings.Count == 0)
        {
            Console.WriteLine("  Ragdoll consistency: no ragdoll present.");
            return 0;
        }

        var counts = new int[Enum.GetValues<RagdollConsistencyKind>().Length];
        foreach (var finding in report.Findings)
        {
            counts[(int)finding.Kind]++;
            if (diagnostic)
                Console.WriteLine($"{input}: [{finding.Kind}/{finding.Code}] {finding.Subject}. {finding.Detail}");
        }

        int inconsistencies = counts[(int)RagdollConsistencyKind.Inconsistency];
        Console.WriteLine($"  Ragdoll alignment or mass-model differences: {counts[(int)RagdollConsistencyKind.AlignmentDifference]}");
        Console.WriteLine($"  Ragdoll inconsistencies: {inconsistencies}");
        Console.WriteLine($"  Unsupported ragdoll comparisons: {counts[(int)RagdollConsistencyKind.UnsupportedComparison]}");
        if (report.HasRagdoll)
        {
            PrintCenter("Stored model center of mass", report.StoredCenterOfMass);
            PrintCenter("Collider-derived model center of mass", report.ColliderCenterOfMass);
        }

        return inconsistencies;

        static void PrintCenter(string label, RagdollCenterOfMass? center)
        {
            if (center is not { } value)
            {
                Console.WriteLine($"  {label}: unavailable");
                return;
            }

            var position = value.ModelPositionMetres;
            Console.WriteLine(FormattableString.Invariant(
                $"  {label}: ({position.X:G9}, {position.Y:G9}, {position.Z:G9}) m, {value.TotalMassKilograms:G9} kg across {value.BodyCount} bodies"));
        }
    }

    private static int RunCore<T>(string[] args, string command, string description, string? outputExtension,
        SidecarMode sidecarMode, Func<string, string?, T> prepare, Action<T, Stream, Stream?> write)
    {
        bool inPlace = outputExtension is null;
        string optionUsage = inPlace ? " [--auto-correct] [--remove-mismappings]" :
            sidecarMode == SidecarMode.None ? "" : " [--sidecar]";
        string usage = $"Usage: {command}{optionUsage} [--] FILE";
        bool withSidecar = sidecarMode != SidecarMode.None && args is ["-s" or "--sidecar", ..];
        if (withSidecar)
            args = args[1..];

        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine(description);
            Console.WriteLine("  -h, --help  Show this help.");
            if (inPlace)
            {
                Console.WriteLine("  -a, --auto-correct  Replace non-finite values and unrepresentable payload string bytes.");
                Console.WriteLine("  -m, --remove-mismappings  Remove crossed-side rows with reciprocal same-side alternatives.");
            }
            switch (sidecarMode)
            {
                case SidecarMode.Read:
                    Console.WriteLine("  -s, --sidecar  Read object IDs from FILE.ids.json for this exact HKX snapshot.");
                    break;
                case SidecarMode.Write:
                    Console.WriteLine("  -s, --sidecar  Write object IDs to the output HKX path plus .ids.json.");
                    break;
            }
            Console.WriteLine("Exit statuses: 0 success or help, 1 processing or file error, 2 invalid arguments.");
            return 0;
        }

        string? input = ReadInputPath(args, command, usage);
        if (input is null)
            return 2;

        try
        {
            string requestedInputPath = Path.GetFullPath(input);
            string inputPath = inPlace
                ? File.ResolveLinkTarget(requestedInputPath, returnFinalTarget: true)?.FullName ?? requestedInputPath
                : ResolveFileTarget(ResolveEntry(requestedInputPath));
            string requestedOutputPath = inPlace ? inputPath : Path.ChangeExtension(requestedInputPath, outputExtension);
            string outputPath = inPlace ? inputPath : ResolveEntry(requestedOutputPath);
            string? sidecarInput = withSidecar && sidecarMode == SidecarMode.Read
                ? ResolveFileTarget(ResolveEntry(requestedInputPath + ".ids.json"))
                : null;
            string? sidecarOutput = withSidecar && sidecarMode == SidecarMode.Write ? outputPath + ".ids.json" : null;

            if (!inPlace && (Util.FilePathsAlias(outputPath, inputPath) ||
                (sidecarInput is not null && Util.FilePathsAlias(outputPath, sidecarInput)) ||
                (sidecarOutput is not null && Util.FilePathsAlias(sidecarOutput, inputPath))))
            {
                Console.Error.WriteLine($"{command}: An output path refers to an input file.");
                return 2;
            }

            if (sidecarOutput is not null && Util.FilePathsAlias(outputPath, sidecarOutput))
            {
                Console.Error.WriteLine($"{command}: The HKX and sidecar must use different output files.");
                return 2;
            }

            T data = prepare(inputPath, sidecarInput);

            string temporaryPath = TemporaryPath(outputPath);
            var access = inPlace || sidecarOutput is not null ? FileAccess.ReadWrite : FileAccess.Write;
            var destination = new FileStream(temporaryPath, FileMode.CreateNew, access, FileShare.None);
            string? temporarySidecarPath = null;
            try
            {
                using (destination)
                {
                    if (sidecarOutput is null)
                    {
                        write(data, destination, null);
                    }
                    else
                    {
                        string path = TemporaryPath(sidecarOutput);
                        using var sidecar = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                        temporarySidecarPath = path;
                        write(data, destination, sidecar);
                    }

                    if (inPlace)
                        destination.Flush(flushToDisk: true);
                }

                if (inPlace && !OperatingSystem.IsWindows())
                    File.SetUnixFileMode(temporaryPath, File.GetUnixFileMode(inputPath));

                if (sidecarOutput is null)
                    File.Move(temporaryPath, outputPath, overwrite: true);
                else
                    Util.PublishStagedHKX(temporaryPath, outputPath, temporarySidecarPath!, sidecarOutput);
            }
            finally
            {
                File.Delete(temporaryPath);
                if (temporarySidecarPath is not null)
                    File.Delete(temporarySidecarPath);
            }

            Console.WriteLine(requestedOutputPath);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{command}: {input}: {error.Message}");
            return 1;
        }
    }

    internal static string? ReadInputPath(string[] args, string command, string usage)
    {
        string? input = args switch
        {
            ["--", var path] => path,
            [var path] when !path.StartsWith('-') => path,
            _ => null
        };
        if (!string.IsNullOrEmpty(input))
            return input;

        Console.Error.WriteLine($"{command}: Expected one input file.");
        Console.Error.WriteLine(usage);
        return null;
    }

    private static string TemporaryPath(string destination) =>
        Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());

    /// \brief Resolves links in parent directories while retaining the final directory entry.
    private static string ResolveEntry(string path)
    {
        string? parent = Path.GetDirectoryName(path);
        if (parent is null)
            return path;

        string parentEntry = ResolveEntry(parent);
        var target = Directory.ResolveLinkTarget(parentEntry, returnFinalTarget: true);
        if (target is not null)
            parentEntry = ResolveEntry(target.FullName);
        return Path.Combine(parentEntry, Path.GetFileName(path));
    }

    private static string ResolveFileTarget(string entry) =>
        File.ResolveLinkTarget(entry, returnFinalTarget: true) is { } target
            ? ResolveEntry(target.FullName)
            : entry;
}
