using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace HKX3
{
    public class BinaryReaderEx
    {
        private const string ShortReadMessage = "Remaining size of stream was smaller than requested number of bytes.";
        private readonly BinaryReader br;
        private readonly Stack<long> steps;

        public BinaryReaderEx(byte[] input) : this(false, false, input)
        {
        }

        public BinaryReaderEx(Stream stream) : this(false, false, stream)
        {
        }

        public BinaryReaderEx(bool bigEndian, bool uSizeLong, byte[] input) : this(bigEndian, uSizeLong,
            new MemoryStream(input))
        {
        }

        public BinaryReaderEx(bool bigEndian, bool uSizeLong, Stream stream)
        {
            BigEndian = bigEndian;
            USizeLong = uSizeLong;
            steps = new Stack<long>();
            Stream = stream;
            br = new BinaryReader(stream);
        }

        public bool BigEndian { get; set; }

        public bool USizeLong { get; }

        public Stream Stream { get; }

        /// \brief Reports a value issue at an offset relative to this reader's stream during validation.
        internal Action<long, HKXIssueKind, string>? ValidationIssue { get; set; }

        /// \brief Proposes a replacement for a known-width value in an object data section.
        internal Action<long, int, ulong>? ProposeRepair { get; set; }

        /// \brief Captures a raw payload byte at a stream-relative offset when ordinary serialization replaces it.
        internal Action<long, PackFileByteKind, byte>? PreserveByte { get; set; }

        /// \brief Accepts noncanonical payload values while reading their original bytes for fingerprints.
        internal bool AcceptNoncanonicalPayload { get; init; }

        /// \brief Reports the stream-relative start of each payload string read as ASCII.
        internal Action<long>? ReadStringField { get; set; }

        /// \brief Gets or sets the stream position, capturing bytes skipped by forward assignments when enabled.
        public long Position
        {
            get => Stream.Position;
            set
            {
                PreservePadding(value);
                Stream.Position = value;
            }
        }

        public long Length => Stream.Length;


        /// \brief Reads the requested number of bytes.
        /// \throws EndOfStreamException If the stream ends early, after consuming the available bytes.
        public byte[] ReadBytes(int count)
        {
            var result = br.ReadBytes(count);
            if (result.Length != count)
                throw new EndOfStreamException(ShortReadMessage);
            return result;
        }

        /// \brief Fills an existing byte buffer, including across short stream reads.
        /// \throws EndOfStreamException If the buffer cannot be filled.
        internal void ReadBytes(Span<byte> destination)
        {
            if (destination.IsEmpty)
                return;
            if (Stream.CanSeek && destination.Length > Length - Position)
                throw new EndOfStreamException(ShortReadMessage);
            ReadBytesConsuming(destination);
        }

        /// \brief Fills a byte buffer or consumes the available bytes before reporting a short read.
        private void ReadBytesConsuming(Span<byte> destination)
        {
            if (Stream.ReadAtLeast(destination, destination.Length, false) != destination.Length)
                throw new EndOfStreamException(ShortReadMessage);
        }

        private T AssertValue<T>(T value, string typeName, string valueFormat, T[] options) where T : IEquatable<T>
        {
            foreach (var option in options)
                if (value.Equals(option))
                    return value;

            var strValue = string.Format(valueFormat, value);
            var strOptions = string.Join(", ", options.Select(o => string.Format(valueFormat, o)));
            throw new InvalidDataException(
                $"Read {typeName}: {strValue} | Expected: {strOptions} | Ending position: 0x{Position:X}");
        }

        public void StepIn(long offset)
        {
            steps.Push(Stream.Position);
            Stream.Position = offset;
        }

        public void StepOut()
        {
            if (steps.Count == 0)
                throw new InvalidOperationException("Reader is already stepped all the way out.");

            Stream.Position = steps.Pop();
        }

        public void Pad(int align)
        {
            long remainder = Position % align;
            if (remainder > 0)
                Position += align - remainder;
        }

        /// \brief Captures nonzero skipped bytes up to the given offset, leaving the current position intact.
        internal void PreservePadding(long end)
        {
            if (PreserveByte is not { } preserve)
                return;
            long start = Stream.Position;
            if (end <= start)
                return;
            if (end > Stream.Length)
                throw new EndOfStreamException("Padding extends beyond the remaining section data.");

            try
            {
                for (long offset = start; offset < end; offset++)
                {
                    byte original = br.ReadByte();
                    if (!PreservedPackFileByte.IsRepresentable(PackFileByteKind.Padding, original))
                        preserve(offset, PackFileByteKind.Padding, original);
                }
            }
            finally
            {
                Stream.Position = start;
            }
        }

        public ulong ReadUSize()
        {
            if (USizeLong)
                return ReadUInt64();
            return ReadUInt32();
        }

        public ulong AssertUSize(params ulong[] options)
        {
            return AssertValue(ReadUSize(), USizeLong ? "USize64" : "USize32", "0x{0:X}", options);
        }

        #region Other

        public Vector4 ReadVector4()
        {
            var x = ReadSingle();
            var y = ReadSingle();
            var z = ReadSingle();
            var w = ReadSingle();
            return new Vector4(x, y, z, w);
        }

        #endregion

        #region Boolean

        public bool ReadBoolean()
        {
            var b = ReadByte();
            if (PreservedPackFileByte.IsRepresentable(PackFileByteKind.Boolean, b))
                return b == PreservedPackFileByte.CanonicalTrue;

            if (ValidationIssue is null && PreserveByte is null && !AcceptNoncanonicalPayload)
                throw new InvalidDataException($"ReadBoolean encountered non-boolean value: 0x{b:X2}");

            long offset = Position - 1;
            if (ValidationIssue is { } report)
            {
                report(offset, HKXIssueKind.Structure, $"Noncanonical hkBool byte 0x{b:X2}; expected 0 or 1.");
                ProposeRepair?.Invoke(offset, sizeof(byte), PreservedPackFileByte.CanonicalTrue);
            }

            PreserveByte?.Invoke(offset, PackFileByteKind.Boolean, b);
            return true;
        }

        public bool AssertBoolean(bool option)
        {
            return AssertValue(ReadBoolean(), "Boolean", "{0}", new[] { option });
        }

        #endregion

        #region SByte

        public sbyte ReadSByte()
        {
            return (sbyte)ReadByte();
        }

        public sbyte AssertSByte(params sbyte[] options)
        {
            return AssertValue(ReadSByte(), "SByte", "0x{0:X}", options);
        }

        #endregion

        #region Byte

        public byte ReadByte()
        {
            int value = Stream.ReadByte();
            if (value < 0)
                throw new EndOfStreamException(ShortReadMessage);
            return (byte)value;
        }

        public byte AssertByte(params byte[] options)
        {
            return AssertValue(ReadByte(), "Byte", "0x{0:X}", options);
        }

        #endregion

        #region Int16

        public short ReadInt16() => unchecked((short)ReadUInt16());

        public short AssertInt16(params short[] options)
        {
            return AssertValue(ReadInt16(), "Int16", "0x{0:X}", options);
        }

        #endregion

        #region UInt16

        public ushort ReadUInt16()
        {
            if (!BigEndian)
                return br.ReadUInt16();

            Span<byte> bytes = stackalloc byte[sizeof(ushort)];
            ReadBytesConsuming(bytes);
            return BinaryPrimitives.ReadUInt16BigEndian(bytes);
        }

        public ushort AssertUInt16(params ushort[] options)
        {
            return AssertValue(ReadUInt16(), "UInt16", "0x{0:X}", options);
        }

        #endregion

        #region Int32

        public int ReadInt32() => unchecked((int)ReadUInt32());

        public int AssertInt32(params int[] options)
        {
            return AssertValue(ReadInt32(), "Int32", "0x{0:X}", options);
        }

        #endregion

        #region UInt32

        public uint ReadUInt32()
        {
            if (!BigEndian)
                return br.ReadUInt32();

            Span<byte> bytes = stackalloc byte[sizeof(uint)];
            ReadBytesConsuming(bytes);
            return BinaryPrimitives.ReadUInt32BigEndian(bytes);
        }

        public uint AssertUInt32(params uint[] options)
        {
            return AssertValue(ReadUInt32(), "UInt32", "0x{0:X}", options);
        }

        #endregion

        #region Int64

        public long ReadInt64() => unchecked((long)ReadUInt64());

        public long AssertInt64(params long[] options)
        {
            return AssertValue(ReadInt64(), "Int64", "0x{0:X}", options);
        }

        #endregion

        #region UInt64

        public ulong ReadUInt64()
        {
            if (!BigEndian)
                return br.ReadUInt64();

            Span<byte> bytes = stackalloc byte[sizeof(ulong)];
            ReadBytesConsuming(bytes);
            return BinaryPrimitives.ReadUInt64BigEndian(bytes);
        }

        public ulong AssertUInt64(params ulong[] options)
        {
            return AssertValue(ReadUInt64(), "UInt64", "0x{0:X}", options);
        }

        #endregion

        #region Half

        public Half ReadHalf()
        {
            ushort bits = ReadUInt16();
            if (ValidationIssue is { } report)
            {
                // Havok hkHalf stores the high 16 bits of an IEEE single.
                float nativeValue = BitConverter.UInt32BitsToSingle((uint)bits << 16);
                if (!float.IsFinite(nativeValue))
                    ReportNonFinite(report, Position - sizeof(ushort), sizeof(ushort), nativeValue, "hkHalf", $"{bits:X4}");
            }
            return BitConverter.UInt16BitsToHalf(bits);
        }

        public Half AssertHalf(params Half[] options)
        {
            return AssertValue(ReadHalf(), "Half", "{0}", options);
        }

        #endregion

        #region Single

        public float ReadSingle()
        {
            float value = BitConverter.UInt32BitsToSingle(ReadUInt32());
            if (ValidationIssue is { } report && !float.IsFinite(value))
                ReportNonFinite(report, Position - sizeof(float), sizeof(float), value, "float32", $"{BitConverter.SingleToUInt32Bits(value):X8}");
            return value;
        }

        public float AssertSingle(params float[] options)
        {
            return AssertValue(ReadSingle(), "Single", "{0}", options);
        }

        #endregion

        #region Double

        public double ReadDouble()
        {
            double value = BitConverter.UInt64BitsToDouble(ReadUInt64());
            if (ValidationIssue is { } report && !double.IsFinite(value))
                ReportNonFinite(report, Position - sizeof(double), sizeof(double), value, "float64", $"{BitConverter.DoubleToUInt64Bits(value):X16}");
            return value;
        }

        public double AssertDouble(params double[] options)
        {
            return AssertValue(ReadDouble(), "Double", "{0}", options);
        }

        #endregion

        private void ReportNonFinite(Action<long, HKXIssueKind, string> report, long offset, int width, double value,
            string type, string bits)
        {
            bool nan = double.IsNaN(value);
            bool negative = double.IsNegativeInfinity(value);
            string description = nan ? "NaN" : negative ? "-Infinity" : "+Infinity";
            var kind = nan ? HKXIssueKind.NaN : HKXIssueKind.Infinity;
            report(offset, kind, $"Non-finite {type} value {description} (bits 0x{bits}).");

            if (ProposeRepair is { } repair)
            {
                ulong replacement = 0;
                if (!nan)
                {
                    replacement = width switch
                    {
                        sizeof(ushort) => 0x7F7F,
                        sizeof(float) => 0x7F7F_FFFF,
                        sizeof(double) => 0x7FEF_FFFF_FFFF_FFFF,
                        _ => throw new ArgumentOutOfRangeException(nameof(width))
                    };
                    if (negative)
                        replacement |= 1UL << (width * 8 - 1);
                }

                repair(offset, width, replacement);
            }
        }

        #region String

        /// \brief Reports and optionally substitutes an unrepresentable field byte, preserving the original when requested.
        private byte ProcessAsciiByte(byte value, long offset, Action<long, HKXIssueKind, string>? report,
            Action<long, PackFileByteKind, byte>? preserve, bool substitute)
        {
            if (PreservedPackFileByte.IsRepresentable(PackFileByteKind.String, value))
                return value;

            if (report is not null)
            {
                string problem = value > 0x7F
                    ? $"Non-ASCII byte 0x{value:X2} is unrepresentable in an HKX ASCII string."
                    : $"ASCII control byte 0x{value:X2} is unrepresentable in an XML 1.0 string.";
                report(offset, HKXIssueKind.String, problem);
                ProposeRepair?.Invoke(offset, sizeof(byte), PreservedPackFileByte.AsciiReplacement);
            }

            if (!substitute)
                return value;

            preserve?.Invoke(offset, PackFileByteKind.String, value);
            return PreservedPackFileByte.AsciiReplacement;
        }

        /// \brief Reads a NUL-terminated ASCII string and supports capturing unrepresentable payload bytes.
        public string ReadASCII()
        {
            ReadStringField?.Invoke(Position);
            var bytes = new List<byte>();
            var report = ValidationIssue;
            var preserve = PreserveByte;
            bool substitute = preserve is not null || AcceptNoncanonicalPayload;
            bool processBytes = report is not null || substitute;

            var b = ReadByte();
            while (b != 0)
            {
                if (processBytes)
                    b = ProcessAsciiByte(b, Position - 1, report, preserve, substitute);
                else if (b > 0x7F)
                    throw new InvalidDataException($"Non-ASCII byte 0x{b:X2} in a NUL-terminated string at offset 0x{Position - 1:X}.");

                bytes.Add(b);
                b = ReadByte();
            }

            return Encoding.ASCII.GetString(CollectionsMarshal.AsSpan(bytes));
        }

        /// \brief Reads fixed-width ASCII and excludes trailing NUL fill from validation and capture.
        public string ReadASCII(int length)
        {
            ReadStringField?.Invoke(Position);
            var bytes = ReadBytes(length);
            var report = ValidationIssue;
            var preserve = PreserveByte;
            bool substitute = preserve is not null || AcceptNoncanonicalPayload;
            if (report is not null || substitute)
            {
                long fieldOffset = Position - length;
                var text = bytes.AsSpan().TrimEnd((byte)0);
                for (int i = 0; i < text.Length; i++)
                    text[i] = ProcessAsciiByte(text[i], fieldOffset + i, report, preserve, substitute);
            }
            return Encoding.ASCII.GetString(bytes);
        }

        public string ReadFixStr(int size) => ReadFixStr(size, null, "fixed-width ASCII field");

        /// \brief Reads an ASCII field and optionally validates every byte after its terminator.
        internal string ReadFixStr(int size, byte? padding, string field)
        {
            var bytes = ReadBytes(size);
            int terminator = bytes.AsSpan().IndexOf((byte)0);
            int textLength = terminator < 0 ? size : terminator;
            long offset = Position - size;
            if (padding is { } fill && terminator >= 0)
            {
                int paddingStart = terminator + 1;
                int invalid = bytes.AsSpan(paddingStart).IndexOfAnyExcept(fill);
                if (invalid >= 0)
                    throw new HKXUnsupportedFormatException($"Unsupported bytes after the terminator in HKX {field} at file offset 0x{offset + paddingStart + invalid:X}.");
            }

            if (ValidationIssue is { } report)
            {
                for (int i = 0; i < textLength; i++)
                    ProcessAsciiByte(bytes[i], offset + i, report, preserve: null, substitute: false);
            }
            return Encoding.ASCII.GetString(bytes, 0, textLength);
        }

        #endregion
    }
}
