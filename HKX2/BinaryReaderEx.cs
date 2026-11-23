using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace HKX2
{
    public class BinaryReaderEx
    {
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

        public long Position
        {
            get => Stream.Position;
            set => Stream.Position = value;
        }

        public long Length => Stream.Length;


        public byte[] ReadBytes(int count)
        {
            var result = br.ReadBytes(count);
            if (result.Length != count)
                throw new EndOfStreamException("Remaining size of stream was smaller than requested number of bytes.");
            return result;
        }

        private byte[] ReadReversedBytes(int length)
        {
            var bytes = ReadBytes(length);
            Array.Reverse(bytes);
            return bytes;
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
            if (Stream.Position % align > 0)
                Stream.Position += align - Stream.Position % align;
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
            if (b > 1 && ValidationIssue is { } report)
            {
                long offset = Position - 1;
                report(offset, HKXIssueKind.Structure, $"Noncanonical hkBool byte 0x{b:X2}; expected 0 or 1.");
                ProposeRepair?.Invoke(offset, sizeof(byte), 1);
                return true;
            }

            return b switch
            {
                0 => false,
                1 => true,
                _ => throw new InvalidDataException($"ReadBoolean encountered non-boolean value: 0x{b:X2}")
            };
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
            return ReadBytes(1)[0];
        }

        public byte AssertByte(params byte[] options)
        {
            return AssertValue(ReadByte(), "Byte", "0x{0:X}", options);
        }

        #endregion

        #region Int16

        public short ReadInt16()
        {
            if (BigEndian)
                return BitConverter.ToInt16(ReadReversedBytes(2));
            return br.ReadInt16();
        }

        public short AssertInt16(params short[] options)
        {
            return AssertValue(ReadInt16(), "Int16", "0x{0:X}", options);
        }

        #endregion

        #region UInt16

        public ushort ReadUInt16()
        {
            if (BigEndian)
                return BitConverter.ToUInt16(ReadReversedBytes(2), 0);
            return br.ReadUInt16();
        }

        public ushort AssertUInt16(params ushort[] options)
        {
            return AssertValue(ReadUInt16(), "UInt16", "0x{0:X}", options);
        }

        #endregion

        #region Int32

        public int ReadInt32()
        {
            if (BigEndian)
                return BitConverter.ToInt32(ReadReversedBytes(4), 0);
            return br.ReadInt32();
        }

        public int AssertInt32(params int[] options)
        {
            return AssertValue(ReadInt32(), "Int32", "0x{0:X}", options);
        }

        #endregion

        #region UInt32

        public uint ReadUInt32()
        {
            if (BigEndian)
                return BitConverter.ToUInt32(ReadReversedBytes(4), 0);
            return br.ReadUInt32();
        }

        public uint AssertUInt32(params uint[] options)
        {
            return AssertValue(ReadUInt32(), "UInt32", "0x{0:X}", options);
        }

        #endregion

        #region Int64

        public long ReadInt64()
        {
            if (BigEndian)
                return BitConverter.ToInt64(ReadReversedBytes(8), 0);
            return br.ReadInt64();
        }

        public long AssertInt64(params long[] options)
        {
            return AssertValue(ReadInt64(), "Int64", "0x{0:X}", options);
        }

        #endregion

        #region UInt64

        public ulong ReadUInt64()
        {
            if (BigEndian)
                return BitConverter.ToUInt64(ReadReversedBytes(8), 0);
            return br.ReadUInt64();
        }

        public ulong AssertUInt64(params ulong[] options)
        {
            return AssertValue(ReadUInt64(), "UInt64", "0x{0:X}", options);
        }

        #endregion

        #region Half

        public Half ReadHalf()
        {
            var value = BigEndian ? BitConverter.ToHalf(ReadReversedBytes(2), 0) : br.ReadHalf();
            if (ValidationIssue is { } report)
            {
                ushort bits = BitConverter.HalfToUInt16Bits(value);
                // Havok hkHalf stores the high 16 bits of an IEEE single.
                float nativeValue = BitConverter.UInt32BitsToSingle((uint)bits << 16);
                if (!float.IsFinite(nativeValue))
                    ReportNonFinite(report, Position - sizeof(ushort), sizeof(ushort), nativeValue, "hkHalf", $"{bits:X4}");
            }
            return value;
        }

        public Half AssertHalf(params Half[] options)
        {
            return AssertValue(ReadHalf(), "Half", "{0}", options);
        }

        #endregion

        #region Single

        public float ReadSingle()
        {
            float value = BigEndian ? BitConverter.ToSingle(ReadReversedBytes(4), 0) : br.ReadSingle();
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
            double value = BigEndian ? BitConverter.ToDouble(ReadReversedBytes(8), 0) : br.ReadDouble();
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

        private void CheckAsciiByte(Action<long, HKXIssueKind, string> report, long offset, byte value)
        {
            if (value > 0x7F)
                report(offset, HKXIssueKind.String, $"Non-ASCII byte 0x{value:X2} is unrepresentable in an HKX ASCII string.");
            else if (value < 0x20 && value is not (0x09 or 0x0A or 0x0D))
                report(offset, HKXIssueKind.String, $"ASCII control byte 0x{value:X2} is unrepresentable in an XML 1.0 string.");
            else
                return;

            ProposeRepair?.Invoke(offset, sizeof(byte), (byte)'?');
        }

        /// \brief Reads a NUL-terminated ASCII string and rejects bytes outside ASCII during ordinary reads.
        public string ReadASCII()
        {
            var bytes = new List<byte>();
            var report = ValidationIssue;

            var b = ReadByte();
            while (b != 0)
            {
                if (report is not null)
                    CheckAsciiByte(report, Position - 1, b);
                else if (b > 0x7F)
                    throw new InvalidDataException($"Non-ASCII byte 0x{b:X2} in a NUL-terminated string at offset 0x{Position - 1:X}.");

                bytes.Add(b);
                b = ReadByte();
            }

            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        public string ReadASCII(int length)
        {
            var bytes = ReadBytes(length);
            if (ValidationIssue is { } report)
            {
                long offset = Position - length;
                var text = bytes.AsSpan().TrimEnd((byte)0);
                for (int i = 0; i < text.Length; i++)
                    CheckAsciiByte(report, offset + i, text[i]);
            }
            return Encoding.ASCII.GetString(bytes);
        }

        public string ReadFixStr(int size)
        {
            var bytes = ReadBytes(size);
            int terminator;
            for (terminator = 0; terminator < size; terminator++)
                if (bytes[terminator] == 0)
                    break;

            if (ValidationIssue is { } report)
            {
                long offset = Position - size;
                for (int i = 0; i < terminator; i++)
                    CheckAsciiByte(report, offset + i, bytes[i]);
            }
            return Encoding.ASCII.GetString(bytes, 0, terminator);
        }

        #endregion
    }
}
