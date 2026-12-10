using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Xml;

namespace HKX3
{
    public static class Util
    {
        /// \brief Reads a Skyrim SE binary HKX packfile and leaves the stream open.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
        public static PackFile ReadHKX(Stream stream)
        {
            var des = new PackFileDeserializer();
            var br = new BinaryReaderEx(stream);

            return des.Deserialize(br);
        }

        public static PackFile ReadHKX(string filePath)
        {
            using FileStream stream = File.OpenRead(filePath);
            string sidecarPath = filePath + ".ids.json";
            using var sidecar = OpenOptionalSidecar(sidecarPath);
            return ReadHKX(stream, sidecar, filePath, sidecarPath);
        }

        public static PackFile ReadHKX(byte[] bytes)
        {
            return ReadHKX(new MemoryStream(bytes));
        }

        /// \brief Tests whether two native paths name the same entry or refer to the same existing file.
        /// Relative paths are resolved against the current working directory.
        public static bool FilePathsAlias(string firstPath, string secondPath) =>
            NativeFileIdentity.Aliases(Path.GetFullPath(firstPath), Path.GetFullPath(secondPath));

        /// \brief Returns HKX bytes with canonical TYPE_TRANSFORM W components and global fixup order, leaving the input stream open.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static byte[] ReadSanitizedHKX(Stream input) => PackFileDeserializer.ReadSanitizedPackFile(input);

        /// \brief Returns a validated, repaired HKX snapshot and leaves the input stream open.
        /// \param autoCorrect Allows lossy replacement of unrepresentable payload string bytes and non-finite values without a prescribed repair.
        /// \throws InvalidDataException If the result cannot be repaired and validated.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static byte[] ReadRepairedHKX(Stream input, bool autoCorrect) =>
            PackFileDeserializer.ReadRepairedPackFile(input, autoCorrect);

        /// \brief Repairs and validates a private HKX snapshot in place, leaving the stream open and rewound on success.
        /// \param staged A readable, writable, seekable stream containing a complete HKX from byte zero. A failure can leave partial repairs in this stream.
        /// \param autoCorrect Allows lossy replacement of unrepresentable payload string bytes and non-finite values without a prescribed repair.
        /// \throws InvalidDataException If the result cannot be repaired and validated.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static void RepairStagedHKX(Stream staged, bool autoCorrect) =>
            RepairStagedHKX(staged, autoCorrect, removeMismappings: false);

        /// \brief Repairs and validates a private HKX snapshot in place, leaving the stream open and rewound on success.
        /// \param staged A readable, writable, seekable stream containing a complete HKX from byte zero. Removing rows requires a resizable stream. A failure can leave partial repairs in this stream.
        /// \param autoCorrect Allows lossy replacement of unrepresentable payload string bytes and non-finite values without a prescribed repair.
        /// \param removeMismappings Removes unreciprocated crossed-side simple mappings when both endpoints have unique same-side reciprocal partners.
        public static void RepairStagedHKX(Stream staged, bool autoCorrect, bool removeMismappings)
        {
            ArgumentNullException.ThrowIfNull(staged);
            if (!staged.CanRead || !staged.CanWrite || !staged.CanSeek)
                throw new ArgumentException("HKX repair requires a readable, writable, seekable staging stream.", nameof(staged));

            PackFileDeserializer.RepairStagedPackFile(staged, autoCorrect, removeMismappings);
        }

        /// \brief Reports problems in a seekable stream positioned at the start of an HKX packfile.
        /// The input stream stays open.
        /// \returns True on completion, including checks that report diagnostic findings.
        /// \throws InvalidDataException If invalid packfile data prevents the reader from completing the check.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
        public static bool CheckHKX(Stream input, Action<HKXIssueKind, string> report)
        {
            ReadCheckedHKX(input, report);
            return true;
        }

        /// \brief Reports packfile issues and returns a typed ragdoll consistency report using the same decoded snapshot.
        /// \details The input stream stays open. True indicates completion, including checks with findings.
        public static bool CheckHKX(Stream input, Action<HKXIssueKind, string> report, out RagdollConsistencyReport ragdoll)
        {
            ragdoll = RagdollConsistency.Check(ReadCheckedHKX(input, report));
            return true;
        }

        private static PackFile ReadCheckedHKX(Stream input, Action<HKXIssueKind, string> report)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(report);
            if (!input.CanRead || !input.CanSeek)
                throw new ArgumentException("HKX checking requires a readable, seekable stream.", nameof(input));

            return PackFileDeserializer.ValidatePackFile(input, report, checkSkeletonMappings: true);
        }

        /// \brief Reads HKX with the IDs from an optional sidecar for the same snapshot, leaving both streams open.
        /// \throws InvalidDataException If the supplied sidecar is stale.
        public static PackFile ReadHKX(Stream stream, Stream? sidecar) =>
            ReadHKX(stream, sidecar, (stream as FileStream)?.Name, (sidecar as FileStream)?.Name);

        private static PackFile ReadHKX(Stream stream, Stream? sidecar, string? hkxPath, string? sidecarPath) =>
            sidecar is null ? ReadHKX(stream) : HKXIdSidecar.ReadSnapshot(stream, sidecar, hkxPath, sidecarPath).Pack;

        /// \brief Reads an editable binary snapshot and its original record and payload layout.
        internal static PackFile ReadHKXWithLayout(Stream stream, Stream? sidecar = null) => sidecar is null
            ? new PackFileDeserializer().DeserializeWithLayout(new BinaryReaderEx(stream))
            : HKXIdSidecar.ReadSnapshot(stream, sidecar, (stream as FileStream)?.Name, (sidecar as FileStream)?.Name,
                captureBinaryLayout: true).Pack;

        /// \brief Creates a missing sidecar or retains IDs for the same HKX snapshot, defaulting to the HKX path plus .ids.json.
        /// \throws ArgumentException If the sidecar path refers to the source HKX.
        /// \throws InvalidDataException If the existing sidecar is stale.
        public static PackFile UpdateHKXIdSidecar(string hkxPath, string? sidecarPath = null) =>
            WriteHKXIdSidecar(hkxPath, sidecarPath, keepExistingIds: true);

        /// \brief Generates new standalone and inline object IDs from the HKX and atomically replaces the sidecar.
        /// \throws ArgumentException If the sidecar path refers to the source HKX.
        public static void WriteHKXIdSidecar(string hkxPath, string sidecarPath) =>
            WriteHKXIdSidecar(hkxPath, sidecarPath, keepExistingIds: false);

        private static PackFile WriteHKXIdSidecar(string hkxPath, string? sidecarPath, bool keepExistingIds)
        {
            string inputPath = Path.GetFullPath(hkxPath);
            sidecarPath = sidecarPath is null ? inputPath + ".ids.json" : Path.GetFullPath(sidecarPath);
            if (NativeFileIdentity.Aliases(sidecarPath, inputPath))
                throw new ArgumentException("The sidecar and HKX must use different paths.", nameof(sidecarPath));

            using var hkx = File.OpenRead(inputPath);
            HKXIdSidecar.Snapshot snapshot;
            using (var previous = keepExistingIds ? OpenOptionalSidecar(sidecarPath) : null)
                snapshot = HKXIdSidecar.ReadSnapshot(hkx, previous, hkxPath, sidecarPath);

            WriteFileAtomically(sidecarPath, output => HKXIdSidecar.Write(snapshot, output));
            return snapshot.Pack;
        }

        /// \brief Publishes a complete file after writing and flushing its private sibling stage.
        internal static void WriteFileAtomically(string filePath, Action<Stream> write) =>
            WriteFileAtomically(filePath, output =>
            {
                write(output);
                return true;
            });

        /// \brief Returns the result from the private stage after publishing it.
        internal static TResult WriteFileAtomically<TResult>(string filePath, Func<Stream, TResult> write) =>
            WriteFileAtomically(filePath, write, overwrite: true).Result;

        /// \brief Publishes a private stage without replacing an existing file.
        /// \returns False if another file already occupies the destination.
        internal static bool TryCreateFileAtomically(string filePath, Action<Stream> write) =>
            WriteFileAtomically(filePath, output =>
            {
                write(output);
                return true;
            }, overwrite: false).Published;

        private static (TResult Result, bool Published) WriteFileAtomically<TResult>(string filePath,
            Func<Stream, TResult> write, bool overwrite)
        {
            string tempPath = Path.Combine(Path.GetDirectoryName(filePath)!, Path.GetRandomFileName());
            var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.ReadWrite);
            bool moved = false;
            bool linked = false;
            try
            {
                TResult result;
                using (output)
                {
                    result = write(output);
                    output.Flush(flushToDisk: true);
                }
                if (!overwrite && !OperatingSystem.IsWindows())
                {
                    linked = TryLinkNewFile(tempPath, filePath);
                    return (result, linked);
                }

                try
                {
                    File.Move(tempPath, filePath, overwrite);
                }
                catch (IOException) when (!overwrite && File.Exists(filePath))
                {
                    return (result, false);
                }
                moved = true;
                return (result, true);
            }
            finally
            {
                if (!moved)
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (Exception error) when (linked && error is IOException or UnauthorizedAccessException)
                    {
                        throw new IOException($"Published '{filePath}', but could not remove the stage '{tempPath}'.", error);
                    }
                }
            }
        }

        /// \brief Creates the destination atomically on Unix, where File.Move can race with another creator.
        /// \details The sibling stage remains for the caller to unlink after creating the destination entry.
        private static bool TryLinkNewFile(string stage, string destination)
        {
            if (UnixNative.Link(stage, destination) == 0)
                return true;

            const int alreadyExists = 17; // EEXIST on the supported Unix platforms.
            int error = Marshal.GetLastPInvokeError();
            if (error == alreadyExists)
                return false;

            var cause = new Win32Exception(error);
            throw new IOException($"Could not publish '{destination}' without replacing an existing file: {cause.Message}", cause);
        }

        private static class UnixNative
        {
            [UnmanagedFunctionPointer(CallingConvention.Cdecl, SetLastError = true)]
            internal delegate int LinkFunction([MarshalAs(UnmanagedType.LPUTF8Str)] string stage,
                [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);

            internal static readonly LinkFunction Link = Marshal.GetDelegateForFunctionPointer<LinkFunction>(
                NativeLibrary.GetExport(NativeLibrary.GetMainProgramHandle(), "link"));
        }

        /// \brief Computes the lowercase SHA-256 of a complete private snapshot and rewinds the stream.
        internal static string HashSnapshot(Stream snapshot)
        {
            snapshot.Position = 0;
            Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(snapshot, digest);
            snapshot.Position = 0;
            return Convert.ToHexStringLower(digest);
        }

        /// \brief Opens a sidecar if present and propagates other file access errors.
        internal static FileStream? OpenOptionalSidecar(string path)
        {
            try
            {
                return File.OpenRead(path);
            }
            catch (FileNotFoundException)
            {
                // A missing sidecar is the first export of this HKX.
                return null;
            }
        }

        /// \brief Writes standalone definitions in the order provided by the packfile.
        public static void WriteHKX(PackFile packFile, Stream stream)
        {
            new PackFileSerializer().Serialize(packFile, new BinaryWriterEx(stream));
        }

        /// \brief Writes ordered HKX and its matching sidecar, retaining the packfile's assigned standalone and inline IDs.
        /// \throws ArgumentException If the streams are the same object or are file streams for the same file.
        public static void WriteHKX(PackFile packFile, Stream stream, Stream sidecar)
        {
            if (NativeFileIdentity.Aliases(stream, sidecar))
                throw new ArgumentException("The sidecar and HKX must use different streams.", nameof(sidecar));

            using var binary = new MemoryStream();
            using var sidecarData = new MemoryStream();
            WriteStagedHKX(packFile, binary, sidecarData);
            binary.Position = 0;
            binary.CopyTo(stream);
            sidecarData.Position = 0;
            sidecarData.CopyTo(sidecar);
        }

        /// \brief Writes ordered HKX and its matching sidecar to private staging streams, leaving both open.
        /// \param hkxStage An empty, readable, writable, seekable HKX staging stream at position zero.
        /// \param sidecarStage An empty, writable sidecar staging stream.
        /// Either stage may hold partial output on failure.
        /// \throws ArgumentException If the streams are the same object, refer to the same file, or the HKX stage has unsuitable stream capabilities.
        /// \throws InvalidDataException If the emitted HKX does not match the object UUID map.
        public static void WriteStagedHKX(PackFile packFile, Stream hkxStage, Stream sidecarStage)
        {
            ArgumentNullException.ThrowIfNull(sidecarStage);
            var writtenIds = WriteHKXStage(packFile, hkxStage, sidecarStage);
            HKXIdSidecar.WriteEmittedSnapshot(hkxStage, writtenIds, sidecarStage);
        }

        /// \brief Validates staged HKX and captures its digest, preservation metadata, and UUID-bound layout.
        /// \details When publishing a sidecar, reuse the same reread for its hashes and the captured layout.
        internal static (string Sha256, (PackFileLayout? Layout, PackFileBinaryLayout BinaryLayout) Binary) WriteStagedHKXWithLayout(
            PackFile packFile, Stream hkxStage, Stream? sidecarStage = null)
        {
            var writtenIds = WriteHKXStage(packFile, hkxStage, sidecarStage);
            PackFile emitted;
            string hash;
            if (sidecarStage is null)
            {
                hash = HashSnapshot(hkxStage);
                emitted = new PackFileDeserializer().DeserializeWithObjectIds(new BinaryReaderEx(hkxStage), writtenIds,
                    captureBinaryLayout: true);
            }
            else
            {
                (emitted, hash) = HKXIdSidecar.WriteEmittedSnapshot(hkxStage, writtenIds, sidecarStage, captureBinaryLayout: true);
            }
            return (hash, (emitted.Layout, emitted.BinaryLayout
                ?? throw new InvalidOperationException("The staged HKX has no captured binary layout.")));
        }

        private static IReadOnlyDictionary<PackFileObjectLocation, string> WriteHKXStage(
            PackFile packFile, Stream hkxStage, Stream? sidecarStage)
        {
            if (sidecarStage is not null && NativeFileIdentity.Aliases(hkxStage, sidecarStage))
                throw new ArgumentException("The sidecar and HKX must use different streams.", nameof(sidecarStage));
            if (!hkxStage.CanRead || !hkxStage.CanWrite || !hkxStage.CanSeek || hkxStage.Length != 0 || hkxStage.Position != 0)
                throw new ArgumentException("The HKX stage must be empty, readable, writable, and seekable at position zero.", nameof(hkxStage));

            return new PackFileSerializer().SerializeWithObjectIds(packFile, new BinaryWriterEx(hkxStage));
        }

        /// \brief Publishes a closed HKX stage and its matching sidecar stage, replacing the destinations.
        /// \details Each stage must be a private sibling file of its destination. The caller owns any remaining
        /// stage files. Publication installs the sidecar first and restores the previous sidecar if the HKX
        /// replacement fails. Concurrent writers to the same destinations must coordinate outside this operation.
        /// \throws ArgumentException If any paths refer to the same native file.
        /// \throws IOException If publication, sidecar recovery, or backup removal fails.
        public static void PublishStagedHKX(string hkxStage, string hkxPath, string sidecarStage, string sidecarPath) =>
            PublishStagedHKX(hkxStage, hkxPath, sidecarStage, sidecarPath, out _);

        /// \brief Reports whether both files were installed even when subsequent backup cleanup fails.
        internal static void PublishStagedHKX(string hkxStage, string hkxPath, string sidecarStage, string sidecarPath,
            out bool published)
        {
            published = false;
            hkxStage = Path.GetFullPath(hkxStage);
            hkxPath = Path.GetFullPath(hkxPath);
            sidecarStage = Path.GetFullPath(sidecarStage);
            sidecarPath = Path.GetFullPath(sidecarPath);

            if (NativeFileIdentity.Aliases(hkxPath, sidecarPath))
                throw new ArgumentException($"The HKX '{hkxPath}' and sidecar '{sidecarPath}' must use different paths.",
                    nameof(sidecarPath));

            if (NativeFileIdentity.Aliases(hkxStage, sidecarStage) || NativeFileIdentity.Aliases(hkxStage, hkxPath) ||
                NativeFileIdentity.Aliases(hkxStage, sidecarPath) || NativeFileIdentity.Aliases(sidecarStage, hkxPath) ||
                NativeFileIdentity.Aliases(sidecarStage, sidecarPath))
                throw new ArgumentException($"The HKX stage '{hkxStage}' and sidecar stage '{sidecarStage}' must use " +
                    $"distinct files separate from the destinations '{hkxPath}' and '{sidecarPath}'.");

            string backup = Path.Combine(Path.GetDirectoryName(sidecarPath)!, Path.GetRandomFileName());
            bool hadSidecar = MovePreviousSidecar(sidecarPath, backup);
            bool publishedSidecar = false;
            Exception? failure = null;
            try
            {
                File.Move(sidecarStage, sidecarPath);
                publishedSidecar = true;
                File.Move(hkxStage, hkxPath, overwrite: true);
            }
            catch (Exception error)
            {
                failure = error;
            }

            if (failure is null)
            {
                published = true;
                if (hadSidecar)
                    DeleteSidecarBackup(hkxPath, sidecarPath, backup);
                return;
            }

            string operation = publishedSidecar
                ? $"Could not replace HKX '{hkxPath}' after publishing sidecar '{sidecarPath}'."
                : $"Could not publish sidecar '{sidecarPath}' for HKX '{hkxPath}'.";
            try
            {
                if (hadSidecar)
                    File.Move(backup, sidecarPath, overwrite: publishedSidecar);
                else if (publishedSidecar)
                    File.Delete(sidecarPath);
            }
            catch (Exception rollbackError)
            {
                string detail = hadSidecar
                    ? $"The previous sidecar is saved at '{backup}'."
                    : $"The new sidecar may remain at '{sidecarPath}'.";
                throw new IOException($"{operation} {failure.Message} Could not restore the sidecar. " +
                    $"{rollbackError.Message} {detail}", new AggregateException(failure, rollbackError));
            }

            throw new IOException($"{operation} {failure.Message}", failure);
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
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Could not back up sidecar '{sidecar}' to '{backup}'. {error.Message}", error);
            }
        }

        private static void DeleteSidecarBackup(string hkx, string sidecar, string backup)
        {
            try
            {
                File.Delete(backup);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Published HKX '{hkx}' and sidecar '{sidecar}', but could not remove " +
                    $"the previous sidecar backup '{backup}'. {error.Message}", error);
            }
        }

        /// \brief Reads HKX3 XML using the Skyrim SE binary layout.
        /// \throws FormatException If required XML header metadata is missing.
        public static PackFile ReadXML(Stream stream) => ReadXML(stream, HKXHeader.SkyrimSE());

        /// \brief Reads an HKX3 XML file using the Skyrim SE binary layout.
        /// \throws FormatException If required XML header metadata is missing.
        public static PackFile ReadXML(string filePath) => ReadXML(filePath, HKXHeader.SkyrimSE());

        /// \brief Reads XML object definitions and retains their order and XML header values in a packfile.
        /// \throws FormatException If required XML header metadata is missing.
        internal static PackFile ReadXML(Stream stream, HKXHeader header, string? inputPath = null) =>
            new XMLDeserializer().DeserializePackFile(stream, header, inputPath);

        internal static PackFile ReadXML(string filePath, HKXHeader header)
        {
            using FileStream stream = File.OpenRead(filePath);
            return ReadXML(stream, header, filePath);
        }

        /// \brief Adds missing inline UUIDs and rewrites legacy standalone names and references as UUID URNs in an XML copy.
        /// \throws ArgumentException If the streams are the same object or are file streams for the same file.
        /// \throws FormatException If required XML header metadata is missing.
        public static void NormalizeXMLObjectIds(Stream input, Stream output)
        {
            if (NativeFileIdentity.Aliases(input, output))
                throw new ArgumentException("The input and output XML must use different streams.", nameof(output));

            var document = new XMLDeserializer().NormalizeObjectIds(input);
            using var writer = XmlWriter.Create(output, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize });
            document.Save(writer);
        }

        /// \brief Writes packfile XML with structured records for spline animations.
        public static void WriteXML(PackFile packFile, Stream stream)
        {
            var s = new XMLSerializer();
            s.Serialize(packFile, stream);
        }

        /// \brief Writes XML to a file, replacing an existing output only after serialization succeeds.
        public static void WriteXML(PackFile packFile, string filePath)
        {
            WriteFileAtomically(Path.GetFullPath(filePath), stream => WriteXML(packFile, stream));
        }

        /// \brief Compares element multiplicities, including null entries, regardless of order.
        /// \details Enumerates each input at most once.
        public static bool ScrambledEquals<T>(this IEnumerable<T?>? list1, IEnumerable<T?>? list2)
        {
            if (list1 is null && list2 is null) return true;
            if (list1 is null || list2 is null) return false;

            // A tuple key retains the element's equality semantics and can represent null.
            var counts = new Dictionary<ValueTuple<T?>, long>();
            foreach (var item in list1)
            {
                var key = ValueTuple.Create<T?>(item);
                counts.TryGetValue(key, out long count);
                counts[key] = count + 1;
            }
            foreach (var item in list2)
            {
                var key = ValueTuple.Create<T?>(item);
                if (!counts.TryGetValue(key, out long count))
                    return false;
                if (count == 1)
                    counts.Remove(key);
                else
                    counts[key] = count - 1;
            }
            return counts.Count == 0;
        }
        
        /// \brief Visits each object instance once in depth-first order.
        /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
        internal static void TraverseDepthFirst(IHavokObject? root, Action<IHavokObject> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            var visited = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);

            Visit(root, 1);

            return;

            void Visit(IHavokObject? obj, int depth)
            {
                if (obj is null || !visited.Add(obj))
                    return;
                if (!HKXGraphDepth.CanEnter(depth))
                    throw new HKXObjectDepthException(depth, $"'{obj.GetType().Name}' (depth-first visit #{visited.Count})");

                action(obj);

                // Walk stored C# references, including inherited fields and inline Havok records.
                foreach (var field in EnumerateInstanceFields(obj.GetType()))
                {
                    if (typeof(IHavokObject).IsAssignableFrom(field.FieldType))
                    {
                        Visit((IHavokObject?)field.GetValue(obj), depth + 1);
                    }
                    else if (typeof(IEnumerable<IHavokObject>).IsAssignableFrom(field.FieldType)
                             && field.GetValue(obj) is IEnumerable<IHavokObject?> children)
                    {
                        foreach (var child in children)
                            Visit(child, depth + 1);
                    }
                }
            }
        }

        /// \brief Enumerates public and nonpublic instance fields from the given type through its base types.
        internal static IEnumerable<FieldInfo> EnumerateInstanceFields(System.Type type)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public
                | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (System.Type? current = type; current is not null; current = current.BaseType)
            {
                foreach (var field in current.GetFields(fields))
                    yield return field;
            }
        }
    }
}
