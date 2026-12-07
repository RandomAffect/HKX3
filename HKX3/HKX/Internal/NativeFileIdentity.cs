using Microsoft.Win32.SafeHandles;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace HKX3;

/// \brief Identifies files by volume and file ID, following links with native filesystem rules.
internal static class NativeFileIdentity
{
    private readonly record struct Identity(ulong Device, ulong FileId, ulong FileIdHigh = 0);

    /// \brief Tests whether two absolute paths refer to the same file or directory entry.
    internal static bool Aliases(string first, string second) =>
        first == second || (Read(first) is { } identity && identity == Read(second));

    /// \brief Tests stream object identity and, for two file streams, their open file handles.
    /// \details Accessing the handles can flush writes already buffered by the caller.
    internal static bool Aliases(Stream first, Stream second) =>
        ReferenceEquals(first, second) ||
        (first is FileStream firstFile && second is FileStream secondFile && Read(firstFile) == Read(secondFile));

    /// \brief Returns null for a missing target and reports other lookup failures.
    private static Identity? Read(string path)
    {
        if (OperatingSystem.IsWindows())
            return ReadWindows(path);

        if (OperatingSystem.IsLinux())
        {
            const int currentDirectory = -100; // AT_FDCWD
            if (LinuxNative.Stat(currentDirectory, path, 0, LinuxNative.InodeMask, out var stat) != 0)
                return MissingOrThrow(path);
            return ReadLinuxIdentity(stat, path);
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

    private static Identity Read(FileStream stream)
    {
        string path = stream.Name;
        var handle = stream.SafeFileHandle;
        if (OperatingSystem.IsWindows())
            return ReadWindows(handle, path);

        bool addedReference = false;
        try
        {
            handle.DangerousAddRef(ref addedReference);
            int descriptor = handle.DangerousGetHandle().ToInt32();
            if (OperatingSystem.IsLinux())
            {
                const int emptyPath = 0x1000; // AT_EMPTY_PATH
                if (LinuxNative.Stat(descriptor, "", emptyPath, LinuxNative.InodeMask, out var stat) != 0)
                    throw LookupError(path, Marshal.GetLastPInvokeError());
                return ReadLinuxIdentity(stat, path);
            }

            if (OperatingSystem.IsMacOS())
            {
                int result = RuntimeInformation.ProcessArchitecture == Architecture.X64
                    ? FStatMacIntel(descriptor, out var stat)
                    : FStatMac(descriptor, out stat);
                if (result != 0)
                    throw LookupError(path, Marshal.GetLastPInvokeError());
                return new Identity(stat.Device, stat.Inode);
            }

            throw new PlatformNotSupportedException("Native file identity is unavailable on this platform.");
        }
        finally
        {
            if (addedReference)
                handle.DangerousRelease();
        }
    }

    private static Identity ReadLinuxIdentity(LinuxStat stat, string path)
    {
        if ((stat.Mask & LinuxNative.InodeMask) == 0)
            throw new IOException($"The filesystem did not report a file ID for '{path}'.");
        return new Identity(((ulong)stat.DeviceMajor << 32) | stat.DeviceMinor, stat.Inode);
    }

    private static Identity? ReadWindows(string path)
    {
        const uint openExisting = 3;
        const uint backupSemantics = 0x02000000; // Permits opening directory entries as well as files.

        using var handle = CreateFile(WindowsNativePath(path), 0, FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
        if (handle.IsInvalid)
            return MissingOrThrow(path, windows: true);
        return ReadWindows(handle, path);
    }

    private static Identity ReadWindows(SafeFileHandle handle, string path)
    {
        const int fileIdInfo = 18;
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
        internal const uint InodeMask = 0x100; // STATX_INO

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

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "fstat", SetLastError = true)]
    private static extern int FStatMac(int descriptor, out DarwinStat stat);

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "fstat$INODE64", SetLastError = true)]
    private static extern int FStatMacIntel(int descriptor, out DarwinStat stat);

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
