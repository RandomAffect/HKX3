using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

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
            if (AliasesInput(outputPath, inputPath))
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

            if (!inPlace && (AliasesInput(outputPath, inputPath) ||
                (sidecarInput is not null && AliasesInput(outputPath, sidecarInput)) ||
                (sidecarOutput is not null && AliasesInput(sidecarOutput, inputPath))))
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

    /// \brief Tests whether the filesystem resolves the output and input to the same file.
    private static bool AliasesInput(string output, string input) =>
        output == input ||
        (NativeFileIdentity.Read(output) is { } outputIdentity && outputIdentity == NativeFileIdentity.Read(input));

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

/// \brief Identifies files by volume and file ID, following links with native filesystem rules.
file static class NativeFileIdentity
{
    internal readonly record struct Identity(ulong Device, ulong FileId, ulong FileIdHigh = 0);

    /// \brief Returns null for a missing target and reports other lookup failures.
    internal static Identity? Read(string path)
    {
        if (OperatingSystem.IsWindows())
            return ReadWindows(path);

        if (OperatingSystem.IsLinux())
        {
            const int currentDirectory = -100; // AT_FDCWD
            const uint inodeMask = 0x100; // STATX_INO
            if (LinuxNative.Stat(currentDirectory, path, 0, inodeMask, out var stat) != 0)
                return MissingOrThrow(path);
            if ((stat.Mask & inodeMask) == 0)
                throw new IOException($"The filesystem did not report a file ID for '{path}'.");
            return new Identity(((ulong)stat.DeviceMajor << 32) | stat.DeviceMinor, stat.Inode);
        }

        if (OperatingSystem.IsMacOS())
        {
            int result = RuntimeInformation.ProcessArchitecture == Architecture.X64
                ? StatMacIntel(path, out var stat)
                : StatMac(path, out stat);
            return result == 0 ? new Identity(stat.Device, stat.Inode) : MissingOrThrow(path);
        }

        throw new PlatformNotSupportedException("Native file identity is unavailable on this platform.");
    }

    private static Identity? ReadWindows(string path)
    {
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000; // Permits opening directory entries as well as files.
        const int fileIdInfo = 18;

        using var handle = CreateFile(WindowsNativePath(path), 0, FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
            return MissingOrThrow(path, windows: true);

        if (GetFileInformationByHandleEx(handle, fileIdInfo, out var id, Marshal.SizeOf<WindowsFileId>()))
        {
            if (id.Low != 0 || id.High != 0)
                return new Identity(id.Volume, id.Low, id.High);
        }
        else
        {
            int error = Marshal.GetLastPInvokeError();
            if (error is not (1 or 50 or 87)) // Unsupported file information class.
                throw LookupError(path, error);
        }

        // Some filesystems supply only the older 64-bit file index.
        if (!GetFileInformationByHandle(handle, out var legacy))
            throw LookupError(path, Marshal.GetLastPInvokeError());
        if (legacy.FileIndexLow == 0 && legacy.FileIndexHigh == 0)
            throw new IOException($"The filesystem did not report a file ID for '{path}'.");
        return new Identity(legacy.Volume, ((ulong)legacy.FileIndexHigh << 32) | legacy.FileIndexLow);
    }

    /// \brief Preserves long paths and any trailing characters retained after normalization.
    private static string WindowsNativePath(string path)
    {
        if ((path.Length < 260 && path[^1] is not ('.' or ' ')) ||
            path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal) ||
            path.StartsWith(@"\??\", StringComparison.Ordinal))
            return path;
        return path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path[2..] : @"\\?\" + path;
    }

    private static Identity? MissingOrThrow(string path, bool windows = false)
    {
        int error = Marshal.GetLastPInvokeError();
        if (error == 2 || (windows && error == 3)) // ENOENT, ERROR_FILE_NOT_FOUND, or ERROR_PATH_NOT_FOUND.
            return null;
        throw LookupError(path, error);
    }

    private static IOException LookupError(string path, int error)
    {
        var cause = new Win32Exception(error);
        return new IOException($"Could not look up file identity for '{path}': {cause.Message}", cause);
    }

    /// \brief Identity fields of Linux's architecture-independent 256-byte statx buffer.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct LinuxStat
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(136)] public uint DeviceMajor;
        [FieldOffset(140)] public uint DeviceMinor;
    }

    /// \brief Identity fields of the 64-bit inode version of Darwin's struct stat.
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct DarwinStat
    {
        [FieldOffset(0)] public uint Device;
        [FieldOffset(8)] public ulong Inode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowsFileId
    {
        public ulong Volume;
        public ulong Low;
        public ulong High;
    }

    /// \brief Identity fields of Win32's BY_HANDLE_FILE_INFORMATION structure.
    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private struct WindowsFileInformation
    {
        [FieldOffset(28)] public uint Volume;
        [FieldOffset(44)] public uint FileIndexHigh;
        [FieldOffset(48)] public uint FileIndexLow;
    }

    private static class LinuxNative
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, SetLastError = true)]
        internal delegate int StatFunction(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
            int flags, uint mask, out LinuxStat stat);

        /// \brief Resolves statx from the loaded libc regardless of its glibc or musl library name.
        internal static readonly StatFunction Stat = Marshal.GetDelegateForFunctionPointer<StatFunction>(
            NativeLibrary.GetExport(NativeLibrary.GetMainProgramHandle(), "statx"));
    }

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "stat", SetLastError = true)]
    private static extern int StatMac([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out DarwinStat stat);

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "stat$INODE64", SetLastError = true)]
    private static extern int StatMacIntel([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out DarwinStat stat);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, FileShare share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle handle, int informationClass,
        out WindowsFileId information, int size);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out WindowsFileInformation information);
}
