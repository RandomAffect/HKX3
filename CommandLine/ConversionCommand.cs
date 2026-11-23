using System;
using System.IO;

namespace HKX2.CommandLine;

internal static class ConversionCommand
{
    /// \brief Converts one input file and publishes the output in the input directory.
    internal static int Run(string[] args, string command, string inputFormat, string outputExtension,
        Func<Stream, PackFile> read, Action<PackFile, Stream> write)
        => RunCore(args, command,
            $"Convert a {inputFormat} file to {outputExtension} beside the input, replacing an existing output on success.",
            outputExtension, read, write);

    /// \brief Replaces one input file on successful processing.
    internal static int RunInPlace<T>(string[] args, string command, string description,
        Func<Stream, T> read, Action<T, Stream> write)
        => RunCore(args, command, description, null, read, write);

    private static int RunCore<T>(string[] args, string command, string description, string? outputExtension,
        Func<Stream, T> read, Action<T, Stream> write)
    {
        string usage = $"Usage: {command} [--] FILE";
        if (args is ["-h"] or ["--help"])
        {
            Console.WriteLine(usage);
            Console.WriteLine(description);
            Console.WriteLine("  -h, --help  Show this help.");
            return 0;
        }

        string? input = args switch
        {
            ["--", var path] => path,
            [var path] when !path.StartsWith('-') => path,
            _ => null
        };
        if (string.IsNullOrEmpty(input))
        {
            Console.Error.WriteLine($"{command}: Expected one input file.");
            Console.Error.WriteLine(usage);
            return 2;
        }

        try
        {
            string inputPath = Path.GetFullPath(input);
            bool inPlace = outputExtension is null;
            if (inPlace)
                inputPath = File.ResolveLinkTarget(inputPath, returnFinalTarget: true)?.FullName ?? inputPath;

            string outputPath = inPlace ? inputPath : Path.ChangeExtension(inputPath, outputExtension);
            if (!inPlace && string.Equals(inputPath, outputPath, StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine($"{command}: Input and output must have different names.");
                return 2;
            }

            T data;
            using (var source = File.OpenRead(inputPath))
                data = read(source);

            string temporaryPath = Path.Combine(Path.GetDirectoryName(outputPath)!, Path.GetRandomFileName());
            var destination = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (destination)
                {
                    write(data, destination);
                    if (inPlace)
                        destination.Flush(flushToDisk: true);
                }

                if (inPlace && !OperatingSystem.IsWindows())
                    File.SetUnixFileMode(temporaryPath, File.GetUnixFileMode(inputPath));

                File.Move(temporaryPath, outputPath, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }

            Console.WriteLine(outputPath);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"{command}: {input}: {error.GetBaseException().Message}");
            return 1;
        }
    }
}
