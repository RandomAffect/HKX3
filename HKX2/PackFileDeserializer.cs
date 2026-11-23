using HKX2.Utils;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace HKX2
{
    public class PackFileDeserializer
    {
        private HKXClassNames _classnames;
        private HKXSection _classSection;
        private HKXSection _dataSection;

        private Dictionary<uint, IHavokObject> _deserializedObjects;
        private Dictionary<uint, string>? _objectFingerprints;
        private IncrementalHash? _objectFingerprint;
        private HashSet<int>? _transformOffsets;
        public HKXHeader _header;
        private HKXSection _typeSection;

        private bool _ignoreNonFatalError;

        private enum FingerprintPart : byte
        {
            ClassName,
            Signature,
            Body,
            Array,
            String,
            NullPointer,
            LocalPointer,
            GlobalPointer
        }

        private void AppendFingerprintPart(FingerprintPart part, ReadOnlySpan<byte> data = default)
        {
            if (_objectFingerprint is null)
                return;

            Span<byte> header = stackalloc byte[5];
            header[0] = (byte)part;
            BinaryPrimitives.WriteInt32LittleEndian(header[1..], data.Length);
            _objectFingerprint.AppendData(header);
            _objectFingerprint.AppendData(data);
        }

        private void AppendFingerprintBytes(FingerprintPart part, uint start, long end)
        {
            if (_objectFingerprint is not null)
                AppendFingerprintPart(part, _dataSection.SectionData.AsSpan((int)start, checked((int)(end - start))));
        }

        private IHavokObject ConstructVirtualClass(BinaryReaderEx br, uint offset)
        {
            if (_deserializedObjects.ContainsKey(offset)) return _deserializedObjects[offset];

            if (!_dataSection._virtualMap.TryGetValue(offset, out var fixup)
                || fixup.DstSectionIndex != _classSection.SectionID
                || !_classnames.OffsetClassNamesMap.TryGetValue(fixup.Dst, out var className))
                throw new InvalidDataException($"Object at {_dataSection.SectionTag}+0x{offset:X} has no valid class-name virtual fixup.");

            var hkClassName = className.ClassName;

            var hkClass = System.Type.GetType($@"HKX2.{hkClassName}");
            if (hkClass is null) throw new Exception($@"Havok class type '{hkClassName}' not found!");

            var ret = (IHavokObject)Activator.CreateInstance(hkClass);
            if (ret is null) throw new Exception($@"Failed to Activator.CreateInstance({hkClass})");

            ret.Signature = className.Signature;
            // Register the instance before reading fields so cyclic references resolve to it.
            _deserializedObjects.Add(offset, ret);
            using var fingerprint = _objectFingerprints is null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var previousFingerprint = _objectFingerprint;
            br.StepIn(offset);
            _objectFingerprint = fingerprint;
            try
            {
                if (fingerprint is not null)
                {
                    AppendFingerprintPart(FingerprintPart.ClassName, Encoding.ASCII.GetBytes(hkClassName));
                    Span<byte> signature = stackalloc byte[4];
                    BinaryPrimitives.WriteUInt32LittleEndian(signature, className.Signature);
                    AppendFingerprintPart(FingerprintPart.Signature, signature);
                }

                ret.Read(this, br);

                if (fingerprint is not null)
                {
                    AppendFingerprintBytes(FingerprintPart.Body, offset, br.Position);
                    _objectFingerprints!.Add(offset, Convert.ToHexString(fingerprint.GetHashAndReset()).ToLowerInvariant());
                }
            }
            finally
            {
                _objectFingerprint = previousFingerprint;
                br.StepOut();
            }

            return ret;
        }

        public void DeserializePartially(BinaryReaderEx br)
        {
            br.StepIn(0x11);
            br.BigEndian = br.ReadByte() == 0x0;
            br.StepOut();

            _header = new HKXHeader(br);

            // Read the 3 sections in the file
            if (_header.SectionOffset == -1)
            {
                br.Position = 0x40;
            }
            else
            {
                br.Position = _header.SectionOffset + 0x40;
            }

            _classSection = new HKXSection(br, _header.ContentsVersionString) { SectionID = 0 };
            _typeSection = new HKXSection(br, _header.ContentsVersionString) { SectionID = 1 };
            _dataSection = new HKXSection(br, _header.ContentsVersionString) { SectionID = 2 };

            // Process the class names
            _classnames = _classSection.ReadClassnames(br);
        }

        private IHavokObject DeserializeImplementation(BinaryReaderEx br, bool ignoreNonFatalError = false)
        {
            _ignoreNonFatalError = ignoreNonFatalError;

            DeserializePartially(br);

            int rootOffset = _header.ContentsSectionOffset;
            if (_header.ContentsSectionIndex != _dataSection.SectionID
                || rootOffset < 0 || rootOffset >= _dataSection.SectionData.Length)
                throw new InvalidDataException($"Invalid HKX root location in section {_header.ContentsSectionIndex} at offset 0x{rootOffset:X}.");

            // Deserialize the objects
            _deserializedObjects = new Dictionary<uint, IHavokObject>();
            var br2 = new BinaryReaderEx(_header.Endian == 0, _header.PointerSize == 8, _dataSection.SectionData);
            var root = ConstructVirtualClass(br2, (uint)rootOffset);
            // Sidecar snapshots and sanitization also cover disconnected definitions.
            if (_objectFingerprints is not null || _transformOffsets is not null)
                foreach (uint offset in _dataSection._virtualMap.Keys)
                {
                    if (offset >= _dataSection.SectionData.Length)
                        throw new InvalidDataException($"Object at {_dataSection.SectionTag}+0x{offset:X} is outside the section.");
                    ConstructVirtualClass(br2, offset);
                }
            return root;
        }

        public PackFile Deserialize(BinaryReaderEx br, bool ignoreNonFatalError = false)
        {
            return Deserialize(br, ignoreNonFatalError, captureObjectFingerprints: false);
        }

        internal PackFile Deserialize(BinaryReaderEx br, bool ignoreNonFatalError, bool captureObjectFingerprints)
        {
            _objectFingerprints = captureObjectFingerprints ? new Dictionary<uint, string>() : null;
            var root = DeserializeImplementation(br, ignoreNonFatalError);

            return new PackFile(_header, root, _deserializedObjects, _objectFingerprints);
        }

        /// \brief Normalizes stored TYPE_TRANSFORM W components and global fixup order in the original layout.
        internal static byte[] ReadSanitizedPackFile(Stream input)
        {
            using var binary = new MemoryStream();
            input.CopyTo(binary);
            binary.Position = 0;

            var offsets = new HashSet<int>();
            var deserializer = new PackFileDeserializer { _transformOffsets = offsets };
            deserializer.DeserializeImplementation(new BinaryReaderEx(binary));

            int dataStart = checked((int)deserializer._dataSection.AbsoluteDataStart);
            bool bigEndian = deserializer._header.Endian == 0;
            var bytes = binary.GetBuffer().AsSpan(0, checked((int)binary.Length));
            foreach (int offset in offsets)
            {
                var transform = bytes.Slice(checked(dataStart + offset), 16 * sizeof(float));
                transform.Slice(12, sizeof(float)).Clear();
                transform.Slice(28, sizeof(float)).Clear();
                transform.Slice(44, sizeof(float)).Clear();
                if (bigEndian)
                    BinaryPrimitives.WriteSingleBigEndian(transform[60..], 1f);
                else
                    BinaryPrimitives.WriteSingleLittleEndian(transform[60..], 1f);
            }

            var writer = new BinaryWriterEx(binary) { BigEndian = bigEndian };
            deserializer._classSection.SortStoredGlobalFixups(writer);
            deserializer._typeSection.SortStoredGlobalFixups(writer);
            deserializer._dataSection.SortStoredGlobalFixups(writer);

            return binary.ToArray();
        }
        
        #region Read methods

        private void PadToPointerSizeIfPaddingOption(BinaryReaderEx br)
        {
            if (_header.PaddingOption == 1) br.Pad(_header.PointerSize);
        }

        /// \brief Reads the zero word and checks the relocation tables for its section-relative offset.
        private (uint Offset, LocalFixup? Local, GlobalFixup? Global) ReadPointerSlot(BinaryReaderEx br)
        {
            PadToPointerSizeIfPaddingOption(br);
            var offset = checked((uint)br.Position);
            br.AssertUSize(0);

            _dataSection._localMap.TryGetValue(offset, out var local);
            _dataSection._globalMap.TryGetValue(offset, out var global);
            if (local is not null && global is not null)
                throw PointerError(offset, "has both local and global fixups");

            // Record the kind of pointer without including its target offset or the target object's payload.
            AppendFingerprintPart(local is not null ? FingerprintPart.LocalPointer
                : global is not null ? FingerprintPart.GlobalPointer : FingerprintPart.NullPointer);
            return (offset, local, global);
        }

        private InvalidDataException PointerError(uint offset, string detail)
        {
            return new InvalidDataException($"Pointer slot {_dataSection.SectionTag}+0x{offset:X} {detail}.");
        }

        public void ReadEmptyPointer(BinaryReaderEx br)
        {
            var (offset, local, global) = ReadPointerSlot(br);
            if (local is not null)
                throw PointerError(offset, "must be empty but has a local fixup");
            if (global is not null)
                throw PointerError(offset, "must be empty but has a global fixup");
        }

        public void ReadEmptyArray(BinaryReaderEx br)
        {
            ReadEmptyPointer(br);
            br.AssertUInt32(0);
            br.AssertUInt32(0x8000_0000);
        }

        private LocalFixup? ReadLocalPointer(BinaryReaderEx br, out uint offset)
        {
            var (source, local, global) = ReadPointerSlot(br);
            offset = source;
            if (global is not null)
                throw PointerError(offset, "expects a local fixup but has a global fixup");
            if (local is not null && local.Dst >= _dataSection.SectionData.Length)
                throw PointerError(offset, $"has a local fixup outside the section at 0x{local.Dst:X}");
            return local;
        }

        private List<T> ReadArrayBase<T>(Func<BinaryReaderEx, T> func, BinaryReaderEx br)
        {
            var fixup = ReadLocalPointer(br, out var offset);
            var size = br.ReadUInt32();
            br.AssertUInt32(size | 0x8000_0000); // Capacity and flags
            var result = new List<T>();
            if (size == 0)
                return result;
            if (fixup is null)
                throw PointerError(offset, "has a nonempty array with no local storage fixup");

            br.StepIn(fixup.Dst);
            try
            {
                for (uint i = 0; i < size; i++)
                    result.Add(func(br));
                AppendFingerprintBytes(FingerprintPart.Array, fixup.Dst, br.Position);
            }
            finally
            {
                br.StepOut();
            }
            return result;
        }

        public List<T> ReadClassArray<T>(BinaryReaderEx br) where T : IHavokObject, new()
        {
            return ReadArrayBase(_br =>
            {
                var cls = new T();
                cls.Read(this, _br);
                return cls;
            }, br);
        }

        public T ReadClassPointer<T>(BinaryReaderEx br) where T : IHavokObject
        {
            var (offset, local, global) = ReadPointerSlot(br);
            if (local is not null)
                throw PointerError(offset, "expects a global fixup but has a local fixup");
            if (global is null)
                return default;
            if (global.DstSectionIndex != _dataSection.SectionID)
                throw PointerError(offset, $"references unsupported section {global.DstSectionIndex} at 0x{global.Dst:X}");
            if (global.Dst >= _dataSection.SectionData.Length || !_dataSection._virtualMap.ContainsKey(global.Dst))
                throw PointerError(offset, $"does not reference an object definition at 0x{global.Dst:X}");

            var klass = ConstructVirtualClass(br, global.Dst);

            if (klass.GetType().IsAssignableTo(typeof(T)))
                return (T)klass;

            if (!_ignoreNonFatalError)
                throw new Exception($@"Could not convert '{typeof(T)}' to '{klass.GetType()}'. Is source malformed?");

            // TODO: this assume klass was read on correct block
            return hkDummyBuilder.CreateDummy(klass, typeof(T));
        }

        public List<T> ReadClassPointerArray<T>(BinaryReaderEx br) where T : IHavokObject
        {
            return ReadArrayBase(ReadClassPointer<T>, br);
        }

        /// \brief Returns null when the string pointer has no fixup and preserves a stored empty string.
        public string? ReadStringPointer(BinaryReaderEx br)
        {
            return ReadLocalString(br);
        }

        public List<string?> ReadStringPointerArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadStringPointer, br);
        }

        public string ReadCString(BinaryReaderEx br)
        {
            var value = ReadLocalString(br);
            return value == string.Empty ? null : value;
        }

        private string? ReadLocalString(BinaryReaderEx br)
        {
            var fixup = ReadLocalPointer(br, out _);
            if (fixup is null)
                return null;

            br.StepIn(fixup.Dst);
            try
            {
                var value = br.ReadASCII();
                AppendFingerprintBytes(FingerprintPart.String, fixup.Dst, br.Position);
                return value;
            }
            finally
            {
                br.StepOut();
            }
        }

        public List<string> ReadCStringArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadCString, br);
        }

        public byte ReadByte(BinaryReaderEx br)
        {
            return br.ReadByte();
        }

        public List<byte> ReadByteArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadByte, br);
        }

        public sbyte ReadSByte(BinaryReaderEx br)
        {
            return br.ReadSByte();
        }

        public List<sbyte> ReadSByteArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadSByte, br);
        }

        public ushort ReadUInt16(BinaryReaderEx br)
        {
            return br.ReadUInt16();
        }

        public List<ushort> ReadUInt16Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt16, br);
        }


        public short ReadInt16(BinaryReaderEx br)
        {
            return br.ReadInt16();
        }

        public List<short> ReadInt16Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt16, br);
        }

        public uint ReadUInt32(BinaryReaderEx br)
        {
            return br.ReadUInt32();
        }

        public List<uint> ReadUInt32Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt32, br);
        }

        public int ReadInt32(BinaryReaderEx br)
        {
            return br.ReadInt32();
        }

        public List<int> ReadInt32Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt32, br);
        }

        public ulong ReadUInt64(BinaryReaderEx br)
        {
            return br.ReadUInt64();
        }

        public List<ulong> ReadUInt64Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadUInt64, br);
        }

        public long ReadInt64(BinaryReaderEx br)
        {
            return br.ReadInt64();
        }

        public List<long> ReadInt64Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadInt64, br);
        }

        public Half ReadHalf(BinaryReaderEx br)
        {
            return br.ReadHalf();
        }

        public List<Half> ReadHalfArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadHalf, br);
        }

        public float ReadSingle(BinaryReaderEx br)
        {
            return br.ReadSingle();
        }

        public List<float> ReadSingleArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadSingle, br);
        }

        public bool ReadBoolean(BinaryReaderEx br)
        {
            return br.ReadBoolean();
        }

        public List<bool> ReadBooleanArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadBoolean, br);
        }

        public Vector4 ReadVector4(BinaryReaderEx br)
        {
            return br.ReadVector4();
        }

        public List<Vector4> ReadVector4Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadVector4, br);
        }

        public Matrix4x4 ReadMatrix3(BinaryReaderEx br)
        {
            return new Matrix4x4(
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                0, 0, 0, 0);
        }

        public List<Matrix4x4> ReadMatrix3Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadMatrix3, br);
        }

        public Matrix4x4 ReadMatrix4(BinaryReaderEx br)
        {
            return new Matrix4x4(
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle(),
                br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        public List<Matrix4x4> ReadMatrix4Array(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadMatrix4, br);
        }

        public Matrix4x4 ReadTransform(BinaryReaderEx br)
        {
            long offset = br.Position;
            var transform = ReadMatrix4(br);
            _transformOffsets?.Add(checked((int)offset));
            return transform;
        }

        public List<Matrix4x4> ReadTransformArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadTransform, br);
        }

        public Matrix4x4 ReadQSTransform(BinaryReaderEx br)
        {
            return ReadMatrix3(br);
        }

        public List<Matrix4x4> ReadQSTransformArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadQSTransform, br);
        }

        public Quaternion ReadQuaternion(BinaryReaderEx br)
        {
            return new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        public List<Quaternion> ReadQuaternionArray(BinaryReaderEx br)
        {
            return ReadArrayBase(ReadQuaternion, br);
        }


        #region C Style Array
        private T[] ReadCStyleArrayBase<T>(Func<BinaryReaderEx, T> func, BinaryReaderEx br, short length)
        {
            var res = new T[length];
            for (int i = 0; i < length; i++)
            {
                res[i] = (func(br));
            }
            return res;
        }

        public bool[] ReadBooleanCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadBoolean, br, length);
        }

        public byte[] ReadByteCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadByte, br, length);
        }

        public sbyte[] ReadSByteCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadSByte, br, length);
        }

        public short[] ReadInt16CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadInt16, br, length);
        }

        public ushort[] ReadUInt16CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadUInt16, br, length);
        }
        public int[] ReadInt32CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadInt32, br, length);
        }
        public uint[] ReadUInt32CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadUInt32, br, length);
        }

        public long[] ReadInt64CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadInt64, br, length);
        }

        public ulong[] ReadUInt64CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadUInt64, br, length);
        }

        public Half[] ReadHalfCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadHalf, br, length);
        }

        public float[] ReadSingleCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadSingle, br, length);
        }

        public Vector4[] ReadVector4CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadVector4, br, length);
        }

        public Quaternion[] ReadQuaternionCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadQuaternion, br, length);
        }
        public Matrix4x4[] ReadMatrix3CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadMatrix3, br, length);
        }

        public Matrix4x4[] ReadRotationCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadMatrix3, br, length);
        }

        public Matrix4x4[] ReadQSTransformCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadQSTransform, br, length);
        }

        public Matrix4x4[] ReadMatrix4CStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadMatrix4, br, length);
        }

        public Matrix4x4[] ReadTransformCStyleArray(BinaryReaderEx br, short length)
        {
            return ReadCStyleArrayBase(ReadTransform, br, length);
        }

        public T[] ReadClassPointerCStyleArray<T>(BinaryReaderEx br, short length) where T : IHavokObject, new()
        {
            return ReadCStyleArrayBase(ReadClassPointer<T>, br, length);
        }

        public void ReadEmptyPointerCStyleArray(BinaryReaderEx br, short length)
        {
            for (int i = 0; i < length; i++)
            {
                ReadEmptyPointer(br);
            }
        }

        public T[] ReadStructCStyleArray<T>(BinaryReaderEx br, short length) where T : IHavokObject, new()
        {
            var res = new T[length];
            for (int i = 0; i < length; i++)
            {
                var s = new T();
                s.Read(this, br);
                res[i] = s;
            }
            return res;
        }

        #endregion

        #endregion
    }
}
