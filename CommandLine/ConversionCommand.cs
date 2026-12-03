using System;
using System.IO;
using System.Runtime.ExceptionServices;

namespace HKX3.CommandLine;

internal static class ConversionCommand
{
    internal enum SidecarMode { None, Read, Write }

    /// \brief Converts one input file and publishes the output in the input directory.
    internal static int Run(string[] args, string command, string inputFormat, string outputExtension,
        SidecarMode sidecarMode, Func<Stream, Stream?, PackFile> read, Action<PackFile, Stream, Stream?> write,
        Action<PackFile, Stream, Stream?>? writeStructuredSplines = null)
        => RunCore(args, command,
            $"Convert a {inputFormat} file to {outputExtension} beside the input, replacing an existing output on success.",
            outputExtension, sidecarMode, (inputPath, sidecarPath) =>
            {
                using var input = File.OpenRead(inputPath);
                using var sidecar = sidecarPath is null ? null : File.OpenRead(sidecarPath);
                return read(input, sidecar);
            }, write, writeStructuredSplines);

    /// \brief Repairs a private copy of the input and publishes it on success.
    internal static int RunInPlace(string[] args, string command, string description, Action<Stream, bool> repair)
    {
        bool autoCorrect = args is ["-a" or "--auto-correct", ..];
        return RunCore(autoCorrect ? args[1..] : args, command, description, null, SidecarMode.None,
            (inputPath, _) => inputPath, (inputPath, stage, _) =>
            {
                using (var input = File.OpenRead(inputPath))
                    input.CopyTo(stage);
                repair(stage, autoCorrect);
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
            if (NativeFileIdentity.Aliases(outputPath, inputPath))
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
    internal static int RunCheck(string[] args, string command, Func<Stream, Action<HKXIssueKind, string>, bool> check)
    {
        string usage = $"Usage: {command} [--diagnostic] [--] FILE";
        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine("Check a Skyrim SE binary HKX packfile and print problem counts.");
            Console.WriteLine("  -h, --help        Show this help.");
            Console.WriteLine("  -d, --diagnostic  Show individual findings and their file locations.");
            Console.WriteLine("Exit statuses: 0 clean or help, 1 findings or processing error, 2 invalid arguments, 3 file error.");
            return 0;
        }

        bool diagnostic = args is ["-d" or "--diagnostic", ..];
        string? input = ReadInputPath(diagnostic ? args[1..] : args, command, usage);
        if (input is null)
            return 2;

        try
        {
            using var stream = File.OpenRead(input);
            var counts = new int[Enum.GetValues<HKXIssueKind>().Length];
            int total = 0;
            check(stream, (kind, detail) =>
            {
                counts[(int)kind]++;
                total++;
                if (diagnostic)
                    Console.WriteLine($"{input}: {detail}");
            });

            Console.WriteLine($"{input}: {total} problem(s).");
            Console.WriteLine($"  NaNs: {counts[(int)HKXIssueKind.NaN]}");
            Console.WriteLine($"  Infinities: {counts[(int)HKXIssueKind.Infinity]}");
            Console.WriteLine($"  Transform problems: {counts[(int)HKXIssueKind.Transform]}");
            Console.WriteLine($"  String problems: {counts[(int)HKXIssueKind.String]}");
            Console.WriteLine($"  Structural problems: {counts[(int)HKXIssueKind.Structure]}");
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

    private static int RunCore<T>(string[] args, string command, string description, string? outputExtension,
        SidecarMode sidecarMode, Func<string, string?, T> prepare, Action<T, Stream, Stream?> write,
        Action<T, Stream, Stream?>? writeStructuredSplines = null)
    {
        bool inPlace = outputExtension is null;
        string optionUsage = inPlace ? " [--auto-correct]" : sidecarMode == SidecarMode.None ? "" : " [--sidecar]";
        if (writeStructuredSplines is not null)
            optionUsage += " [--structured-splines]";
        string usage = $"Usage: {command}{optionUsage} [--] FILE";
        bool withSidecar = false;
        bool structured = false;
        int firstArgument = 0;
        for (; firstArgument < args.Length; firstArgument++)
        {
            string option = args[firstArgument];
            if (!withSidecar && sidecarMode != SidecarMode.None && option is ("-s" or "--sidecar"))
                withSidecar = true;
            else if (!structured && writeStructuredSplines is not null && option is ("-S" or "--structured-splines"))
                structured = true;
            else
                break;
        }
        args = args[firstArgument..];
        if (structured)
            write = writeStructuredSplines!;

        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine(description);
            Console.WriteLine("  -h, --help  Show this help.");
            if (inPlace)
                Console.WriteLine("  -a, --auto-correct  Replace non-finite values and unrepresentable payload string bytes.");
            if (writeStructuredSplines is not null)
                Console.WriteLine("  -S, --structured-splines  Write exact spline records in XML. Packed byte arrays are the default.");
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

            if (!inPlace && (NativeFileIdentity.Aliases(outputPath, inputPath) ||
                (sidecarInput is not null && NativeFileIdentity.Aliases(outputPath, sidecarInput)) ||
                (sidecarOutput is not null && NativeFileIdentity.Aliases(sidecarOutput, inputPath))))
            {
                Console.Error.WriteLine($"{command}: An output path refers to an input file.");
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
                    PublishPair(temporaryPath, outputPath, temporarySidecarPath!, sidecarOutput);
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

    private static string? ReadInputPath(string[] args, string command, string usage)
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

    /// \brief Publishes both staged files, restoring the previous sidecar if the HKX rename fails.
    private static void PublishPair(string stagedHKX, string hkx, string stagedSidecar, string sidecar)
    {
        string backup = TemporaryPath(sidecar);
        bool hadSidecar = MovePreviousSidecar(sidecar, backup);
        bool publishedSidecar = false;
        Exception? failure = null;
        try
        {
            File.Move(stagedSidecar, sidecar);
            publishedSidecar = true;
            File.Move(stagedHKX, hkx, overwrite: true);
        }
        catch (Exception error)
        {
            failure = error;
        }

        if (failure is null)
        {
            if (hadSidecar)
                File.Delete(backup);
            return;
        }

        try
        {
            if (hadSidecar)
                File.Move(backup, sidecar, overwrite: publishedSidecar);
            else if (publishedSidecar)
                File.Delete(sidecar);
        }
        catch (Exception rollbackError)
        {
            string detail = hadSidecar
                ? $"The previous sidecar is saved at '{backup}'."
                : $"The new sidecar may remain at '{sidecar}'.";
            throw new IOException($"Could not publish the HKX and its sidecar. {failure.Message} " +
                $"Could not restore the sidecar. {rollbackError.Message} {detail}",
                new AggregateException(failure, rollbackError));
        }

        ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static bool MovePreviousSidecar(string sidecar, string backup)
    {
        try
        {
            File.Move(sidecar, backup);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }
}
