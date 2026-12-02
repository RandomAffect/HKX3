using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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

        /// \brief Returns HKX bytes with canonical TYPE_TRANSFORM W components and global fixup order, leaving the input stream open.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static byte[] ReadSanitizedHKX(Stream input) => PackFileDeserializer.ReadSanitizedPackFile(input);

        /// \brief Returns a validated, repaired HKX snapshot and leaves the input stream open.
        /// \param autoCorrect Allows replacement of non-finite values outside stored TYPE_TRANSFORM W components and unrepresentable payload string bytes.
        /// \throws InvalidDataException If the result cannot be repaired and validated.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static byte[] ReadRepairedHKX(Stream input, bool autoCorrect) =>
            PackFileDeserializer.ReadRepairedPackFile(input, autoCorrect);

        /// \brief Repairs and validates a private HKX snapshot in place, leaving the stream open and rewound on success.
        /// \param staged A readable, writable, seekable stream containing a complete HKX from byte zero. A failure can leave partial repairs in this stream.
        /// \param autoCorrect Allows replacement of non-finite values outside stored TYPE_TRANSFORM W components and unrepresentable payload string bytes.
        /// \throws InvalidDataException If the result cannot be repaired and validated.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        public static void RepairStagedHKX(Stream staged, bool autoCorrect)
        {
            ArgumentNullException.ThrowIfNull(staged);
            if (!staged.CanRead || !staged.CanWrite || !staged.CanSeek)
                throw new ArgumentException("HKX repair requires a readable, writable, seekable staging stream.", nameof(staged));

            PackFileDeserializer.RepairStagedPackFile(staged, autoCorrect);
        }

        /// \brief Reports problems in a seekable stream positioned at the start of an HKX packfile.
        /// The input stream stays open.
        /// \returns True on completion, including checks that report diagnostic findings.
        /// \throws InvalidDataException If invalid packfile data prevents the reader from completing the check.
        /// \throws HKXUnsupportedFormatException If the binary format, packfile layout, or section content is unsupported.
        /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
        public static bool CheckHKX(Stream input, Action<HKXIssueKind, string> report)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(report);
            if (!input.CanRead || !input.CanSeek)
                throw new ArgumentException("HKX checking requires a readable, seekable stream.", nameof(input));

            PackFileDeserializer.ValidatePackFile(input, report);
            return true;
        }

        /// \brief Reads HKX with the IDs from an optional sidecar for the same snapshot, leaving both streams open.
        /// \throws InvalidDataException If the supplied sidecar is stale.
        public static PackFile ReadHKX(Stream stream, Stream? sidecar) =>
            ReadHKX(stream, sidecar, (stream as FileStream)?.Name, (sidecar as FileStream)?.Name);

        private static PackFile ReadHKX(Stream stream, Stream? sidecar, string? hkxPath, string? sidecarPath) =>
            sidecar is null ? ReadHKX(stream) : HKXIdSidecar.ReadSnapshot(stream, sidecar, hkxPath, sidecarPath).Pack;

        /// \brief Creates a missing sidecar or retains IDs for the same HKX snapshot, defaulting to the HKX path plus .ids.json.
        /// \throws InvalidDataException If the existing sidecar is stale.
        public static PackFile UpdateHKXIdSidecar(string hkxPath, string? sidecarPath = null) =>
            WriteHKXIdSidecar(hkxPath, sidecarPath, keepExistingIds: true);

        /// \brief Generates new standalone object IDs from the HKX and atomically replaces the sidecar.
        public static void WriteHKXIdSidecar(string hkxPath, string sidecarPath) =>
            WriteHKXIdSidecar(hkxPath, sidecarPath, keepExistingIds: false);

        private static PackFile WriteHKXIdSidecar(string hkxPath, string? sidecarPath, bool keepExistingIds)
        {
            sidecarPath = Path.GetFullPath(sidecarPath ?? hkxPath + ".ids.json");
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.Equals(Path.GetFullPath(hkxPath), sidecarPath, comparison))
                throw new ArgumentException("The sidecar and HKX must use different paths.", nameof(sidecarPath));

            using var hkx = File.OpenRead(hkxPath);
            HKXIdSidecar.Snapshot snapshot;
            using (var previous = keepExistingIds ? OpenOptionalSidecar(sidecarPath) : null)
                snapshot = HKXIdSidecar.ReadSnapshot(hkx, previous, hkxPath, sidecarPath);

            WriteFileAtomically(sidecarPath, output => HKXIdSidecar.Write(snapshot, output));
            return snapshot.Pack;
        }

        private static void WriteFileAtomically(string filePath, Action<Stream> write)
        {
            string tempPath = Path.Combine(Path.GetDirectoryName(filePath)!, Path.GetRandomFileName());
            var output = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write);
            try
            {
                using (output)
                {
                    write(output);
                    output.Flush(flushToDisk: true);
                }
                File.Move(tempPath, filePath, overwrite: true);
            }
            finally
            {
                File.Delete(tempPath);
            }
        }

        private static FileStream? OpenOptionalSidecar(string path)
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

        /// \brief Writes ordered HKX and its matching sidecar, retaining the packfile's assigned standalone IDs.
        public static void WriteHKX(PackFile packFile, Stream stream, Stream sidecar)
        {
            if (ReferenceEquals(stream, sidecar))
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
        public static void WriteStagedHKX(PackFile packFile, Stream hkxStage, Stream sidecarStage)
        {
            if (ReferenceEquals(hkxStage, sidecarStage))
                throw new ArgumentException("The sidecar and HKX must use different streams.", nameof(sidecarStage));
            if (!hkxStage.CanRead || !hkxStage.CanWrite || !hkxStage.CanSeek || hkxStage.Length != 0 || hkxStage.Position != 0)
                throw new ArgumentException("The HKX stage must be empty, readable, writable, and seekable at position zero.", nameof(hkxStage));

            var objectOffsets = new PackFileSerializer().SerializeWithOffsets(packFile, new BinaryWriterEx(hkxStage));
            var snapshot = HKXIdSidecar.ReadOwnedSnapshot(hkxStage);
            var writtenObjects = objectOffsets.ToDictionary(entry => entry.Value, entry => entry.Key);
            var definitions = snapshot.Definitions;
            if (definitions.Count != writtenObjects.Count)
                throw new InvalidDataException("The written HKX definition count does not match its object offsets.");
            foreach (var (offset, value, _) in definitions)
            {
                if (!writtenObjects.TryGetValue(offset, out var original))
                    throw new InvalidDataException($"The written HKX definition at __data__ offset 0x{offset:X} has no corresponding object.");
                snapshot.Pack.SetObjectId(value, packFile.GetObjectId(original));
            }

            HKXIdSidecar.Write(snapshot, sidecarStage);
        }

        /// \brief Reads XML object definitions and retains their order and XML header values in a packfile.
        /// \throws FormatException If required XML header metadata is missing.
        public static PackFile ReadXML(Stream stream, HKXHeader header)
        {
            return new XMLDeserializer().DeserializePackFile(stream, header);
        }

        public static PackFile ReadXML(string filePath, HKXHeader header)
        {
            using FileStream stream = File.OpenRead(filePath);
            return new XMLDeserializer().DeserializePackFile(stream, header, inputPath: filePath);
        }

        /// \brief Rewrites legacy object names and linked references as UUID URNs in an XML copy.
        /// \throws FormatException If required XML header metadata is missing.
        public static void NormalizeXMLObjectIds(Stream input, Stream output)
        {
            if (ReferenceEquals(input, output))
                throw new ArgumentException("The input and output XML must use different streams.", nameof(output));

            var document = new XMLDeserializer().NormalizeObjectIds(input);
            using var writer = XmlWriter.Create(output, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize });
            document.Save(writer);
        }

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
        public static bool ScrambledEquals<T>(this IEnumerable<T?>? list1, IEnumerable<T?>? list2)
        {
            if (list1 is null && list2 is null) return true;
            if (list1 is null || list2 is null) return false;
            if (!list1.Any() && !list2.Any()) return true;
            if (list1.Count() != list2.Count()) return false;

            // A tuple key retains the element's equality semantics and can represent null.
            var counts = new Dictionary<ValueTuple<T?>, int>();
            foreach (var item in list1)
            {
                var key = ValueTuple.Create<T?>(item);
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
            }
            foreach (var item in list2)
            {
                var key = ValueTuple.Create<T?>(item);
                if (!counts.TryGetValue(key, out int count))
                    return false;
                counts[key] = count - 1;
            }
            return counts.Values.All(count => count == 0);
        }
        
        /// \brief Visits each object instance once in depth-first order.
        /// \throws HKXObjectDepthException If the next object would exceed the allowed depth or stack reserve.
        public static void TraverseDepthFirst(IHavokObject? root, Action<IHavokObject> action)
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

                const BindingFlags fields = BindingFlags.Instance
                                            | BindingFlags.Public
                                            | BindingFlags.NonPublic
                                            | BindingFlags.DeclaredOnly;

                // Walk stored C# references, including inherited fields and inline Havok records.
                for (System.Type? type = obj.GetType(); type is not null; type = type.BaseType)
                {
                    foreach (var field in type.GetFields(fields))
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
        }
    }
}
