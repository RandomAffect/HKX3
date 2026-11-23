using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;

namespace HKX2
{
    public static class Util
    {
        public static PackFile ReadHKX(Stream stream)
        {
            var des = new PackFileDeserializer();
            var br = new BinaryReaderEx(stream);

            return des.Deserialize(br);
        }

        public static PackFile ReadHKX(string filePath)
        {
            using FileStream stream = File.OpenRead(filePath);
            using var sidecar = OpenOptionalSidecar(filePath + ".ids.json");
            return ReadHKX(stream, sidecar);
        }

        public static PackFile ReadHKX(byte[] bytes)
        {
            return ReadHKX(new MemoryStream(bytes));
        }

        /// \brief Returns HKX bytes with canonical TYPE_TRANSFORM W components and global fixup order, leaving the input stream open.
        public static byte[] ReadSanitizedHKX(Stream input) => PackFileDeserializer.ReadSanitizedPackFile(input);

        /// \brief Returns a validated, repaired HKX snapshot and leaves the input stream open.
        /// \param autoCorrect Allows replacement of non-finite values and unrepresentable payload string bytes.
        /// \throws InvalidDataException If the result cannot be repaired and validated.
        public static byte[] ReadRepairedHKX(Stream input, bool autoCorrect) =>
            PackFileDeserializer.ReadRepairedPackFile(input, autoCorrect);

        /// \brief Reports problems in a seekable stream positioned at the start of an HKX packfile.
        /// The input stream stays open.
        /// \returns True if the check finished scanning the supported data, including when it found problems.
        /// Returns false with a structural finding if the reader cannot continue.
        public static bool CheckHKX(Stream input, Action<HkxIssueKind, string> report)
        {
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(report);
            if (!input.CanRead || !input.CanSeek)
                throw new ArgumentException("HKX checking requires a readable, seekable stream.", nameof(input));

            try
            {
                PackFileDeserializer.ValidatePackFile(input, report);
                return true;
            }
            catch (Exception error) when (error is InvalidDataException or EndOfStreamException or NotSupportedException
                or NotImplementedException)
            {
                report(HkxIssueKind.Structure, error.Message);
                return false;
            }
        }

        /// \brief Reads HKX with the IDs from an optional sidecar, leaving both input streams open.
        public static PackFile ReadHKX(Stream stream, Stream? sidecar)
        {
            if (sidecar is null)
                return ReadHKX(stream);

            var (pack, hash) = HkxIdSidecar.ReadSnapshot(stream);
            HkxIdSidecar.Apply(pack, hash, sidecar);
            return pack;
        }

        /// \brief Reconciles standalone IDs and atomically replaces the sidecar, defaulting to the HKX path plus .ids.json.
        public static PackFile UpdateHkxIdSidecar(string hkxPath, string? sidecarPath = null)
        {
            sidecarPath = Path.GetFullPath(sidecarPath ?? hkxPath + ".ids.json");
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.Equals(Path.GetFullPath(hkxPath), sidecarPath, comparison))
                throw new ArgumentException("The sidecar and HKX must use different paths.", nameof(sidecarPath));

            using var hkx = File.OpenRead(hkxPath);
            var (pack, hash) = HkxIdSidecar.ReadSnapshot(hkx);
            using (var previous = OpenOptionalSidecar(sidecarPath))
                if (previous is not null)
                    HkxIdSidecar.Apply(pack, hash, previous);

            WriteFileAtomically(sidecarPath, output => HkxIdSidecar.Write(pack, hash, output));
            return pack;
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

        public static void WriteHKX(IHavokObject root, HKXHeader header, Stream stream)
        {
            var s = new PackFileSerializer();
            var bw = new BinaryWriterEx(stream);

            s.Serialize(root, bw, header);
        }

        public static void WriteHKX(IHavokObject root, HKXHeader header, string filePath)
        {
            using FileStream stream = File.OpenRead(filePath);
            WriteHKX(root, header, stream);
        }

        public static byte[] WriteHKX(IHavokObject root, HKXHeader header)
        {
            var ms = new MemoryStream();
            WriteHKX(root, header, ms);
            return ms.ToArray();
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
            var serializer = new PackFileSerializer();
            serializer.Serialize(packFile, new BinaryWriterEx(binary));
            binary.Position = 0;
            var (snapshot, hash) = HkxIdSidecar.ReadSnapshot(binary);
            var writtenObjects = serializer.ObjectOffsets.ToDictionary(entry => entry.Value, entry => entry.Key);
            var definitions = snapshot.BinaryDefinitions!;
            if (definitions.Count != writtenObjects.Count)
                throw new InvalidDataException("The written HKX definition count does not match its object offsets.");
            foreach (var (offset, value, _) in definitions)
                snapshot.SetObjectId(value, packFile.GetObjectId(writtenObjects[offset]));

            using var sidecarData = new MemoryStream();
            HkxIdSidecar.Write(snapshot, hash, sidecarData);
            binary.Position = 0;
            binary.CopyTo(stream);
            sidecarData.Position = 0;
            sidecarData.CopyTo(sidecar);
        }

        public static IHavokObject ReadXml(Stream stream, HKXHeader header)
        {
            var xd = new XmlDeserializer();
            return xd.Deserialize(stream, header);
        }

        public static IHavokObject ReadXml(string filePath, HKXHeader header)
        {
            using FileStream stream = File.OpenRead(filePath);
            return ReadXml(stream, header);
        }

        /// \brief Reads XML object definitions and retains their order and XML header values in a packfile.
        public static PackFile ReadXmlPackFile(Stream stream, HKXHeader header)
        {
            return new XmlDeserializer().DeserializePackFile(stream, header);
        }

        public static PackFile ReadXmlPackFile(string filePath, HKXHeader header)
        {
            using FileStream stream = File.OpenRead(filePath);
            return ReadXmlPackFile(stream, header);
        }

        /// \brief Rewrites legacy object names and linked references as persistent URIs in an XML copy.
        public static void NormalizeXmlObjectIds(Stream input, Stream output)
        {
            if (ReferenceEquals(input, output))
                throw new ArgumentException("The input and output XML must use different streams.", nameof(output));

            var document = new XmlDeserializer().NormalizeObjectIds(input);
            using var writer = XmlWriter.Create(output, new XmlWriterSettings { NewLineHandling = NewLineHandling.Entitize });
            document.Save(writer);
        }

        public static void WriteXml(PackFile packFile, Stream stream)
        {
            var s = new XmlSerializer();
            s.Serialize(packFile, stream);
        }

        /// \brief Writes XML to a file, replacing an existing output only after serialization succeeds.
        public static void WriteXml(PackFile packFile, string filePath)
        {
            WriteFileAtomically(Path.GetFullPath(filePath), stream => WriteXml(packFile, stream));
        }

        public static bool ScrambledEquals<T>(this IEnumerable<T?>? list1, IEnumerable<T?>? list2)
        {
            if (list1 is null && list2 is null) return true;
            if (list1 is null || list2 is null) return false;
            if (!list1.Any() && !list2.Any()) return true;
            if (list1.Count() != list2.Count()) return false;

            //var firstNotSecond = list1.Except(list2);
            //var secondNotFirst = list2.Except(list1);

            //return !firstNotSecond.Any() && !secondNotFirst.Any();

            var nullCounter = 0;
            var cnt = new Dictionary<T, int>();
            foreach (var s in list1)
            {
                if (s is null)
                {
                    nullCounter++;
                }
                else if (cnt.ContainsKey(s))
                {
                    cnt[s]++;
                }
                else
                {
                    cnt.Add(s, 1);
                }
            }
            foreach (var s in list2)
            {
                if (s is null)
                {
                    nullCounter--;
                }
                else if (cnt.ContainsKey(s))
                {
                    cnt[s]--;
                }
                else
                {
                    return false;
                }
            }
            return nullCounter == 0 && cnt.Values.All(c => c == 0);
        }
        
        public static void TraverseDepthFirst(IHavokObject? root, Action<IHavokObject> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            var visited = new HashSet<IHavokObject>(ReferenceEqualityComparer.Instance);

            Visit(root);

            return;

            void Visit(IHavokObject? obj)
            {
                if (obj is null || !visited.Add(obj))
                    return;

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
                            Visit((IHavokObject?)field.GetValue(obj));
                        }
                        else if (typeof(IEnumerable<IHavokObject>).IsAssignableFrom(field.FieldType)
                                 && field.GetValue(obj) is IEnumerable<IHavokObject?> children)
                        {
                            foreach (var child in children)
                                Visit(child);
                        }
                    }
                }
            }
        }
    }
}
