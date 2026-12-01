using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace HKX3
{
    public class BinaryWriterEx
    {
        public readonly BinaryWriter bw;
        private readonly Dictionary<string, long> reservations;
        private readonly Stack<long> steps;

        public BinaryWriterEx() : this(false, false)
        {
        }

        public BinaryWriterEx(Stream stream) : this(false, false, stream)
        {
        }

        public BinaryWriterEx(bool bigEndian, bool uSizeLong) : this(bigEndian, uSizeLong, new MemoryStream())
        {
        }

        public BinaryWriterEx(bool bigEndian, bool uSizeLong, Stream stream)
        {
            BigEndian = bigEndian;
            USizeLong = uSizeLong;
            steps = new Stack<long>();
            reservations = new Dictionary<string, long>();
            Stream = stream;
            bw = new BinaryWriter(stream);
        }

        public bool BigEndian { get; set; }

        private bool USizeLong { get; }

        public Stream Stream { get; }

        /// \brief Records model fields where opaque source bytes can be restored.
        internal Action<long, int, PackFileByteKind, bool>? PreservableField { get; set; }

        /// \brief Records string starts so edits cannot move opaque bytes into a different string field.
        internal Action<long>? WriteStringField { get; set; }

        public long Position
        {
            get => Stream.Position;
            set
            {
                if (PreservableField is { } preserve && value > Stream.Position)
                    preserve(Stream.Position, checked((int)(value - Stream.Position)), PackFileByteKind.Padding, false);
                Stream.Position = value;
            }
        }

        public long Length => Stream.Length;

        public void WriteBytes(byte[] value)
        {
            bw.Write(value);
        }

        private void WriteReversedBytes(byte[] value)
        {
            Array.Reverse(value);
            bw.Write(value);
        }

        private void Reserve(string name, string typeName, int length)
        {
            name = $"{name}:{typeName}";
            if (reservations.ContainsKey(name))
                throw new ArgumentException("Key already reserved: " + name);

            reservations[name] = Stream.Position;
            for (var i = 0; i < length; i++)
                WriteByte(0xFE);
        }

        private long Fill(string name, string typeName)
        {
            name = $"{name}:{typeName}";
            if (!reservations.TryGetValue(name, out var jump))
                throw new ArgumentException("Key is not reserved: " + name);

            reservations.Remove(name);
            return jump;
        }

        public void StepIn(long offset)
        {
            steps.Push(Stream.Position);
            Stream.Position = offset;
        }

        public void StepOut()
        {
            if (steps.Count == 0)
                throw new InvalidOperationException("Writer is already stepped all the way out.");

            Stream.Position = steps.Pop();
        }

        public void Pad(int align)
        {
            int remainder = (int)(Stream.Position % align);
            if (remainder != 0)
                WritePadding(align - remainder);
        }

        internal void WritePadding(int size)
        {
            PreservableField?.Invoke(Position, size, PackFileByteKind.Padding, false);
            for (int i = 0; i < size; i++)
                WriteByte(0);
        }

        public void WriteUSize(ulong value)
        {
            if (USizeLong)
                WriteUInt64(value);
            else
                WriteUInt32((uint)value);
        }

        internal void WriteUnusedUSize() => WritePadding(USizeLong ? sizeof(ulong) : sizeof(uint));

        #region Other

        public void WriteVector4(Vector4 vector)
        {
            WriteSingle(vector.X);
            WriteSingle(vector.Y);
            WriteSingle(vector.Z);
            WriteSingle(vector.W);
        }

        #endregion

        #region Boolean

        public void WriteBoolean(bool value)
        {
            PreservableField?.Invoke(Position, sizeof(byte), PackFileByteKind.Boolean, false);
            bw.Write(value);
        }

        public void ReserveBoolean(string name)
        {
            Reserve(name, "Boolean", 1);
        }

        public void FillBoolean(string name, bool value)
        {
            StepIn(Fill(name, "Boolean"));
            WriteBoolean(value);
            StepOut();
        }

        #endregion

        #region SByte

        public void WriteSByte(sbyte value)
        {
            bw.Write(value);
        }

        public void ReserveSByte(string name)
        {
            Reserve(name, "SByte", 1);
        }

        public void FillSByte(string name, sbyte value)
        {
            StepIn(Fill(name, "SByte"));
            WriteSByte(value);
            StepOut();
        }

        #endregion

        #region Byte

        public void WriteByte(byte value)
        {
            bw.Write(value);
        }

        public void ReserveByte(string name)
        {
            Reserve(name, "Byte", 1);
        }

        public void FillByte(string name, byte value)
        {
            StepIn(Fill(name, "Byte"));
            WriteByte(value);
            StepOut();
        }

        #endregion

        #region Int16

        public void WriteInt16(short value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveInt16(string name)
        {
            Reserve(name, "Int16", 2);
        }

        public void FillInt16(string name, short value)
        {
            StepIn(Fill(name, "Int16"));
            WriteInt16(value);
            StepOut();
        }

        #endregion

        #region UInt16

        public void WriteUInt16(ushort value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveUInt16(string name)
        {
            Reserve(name, "UInt16", 2);
        }

        public void FillUInt16(string name, ushort value)
        {
            StepIn(Fill(name, "UInt16"));
            WriteUInt16(value);
            StepOut();
        }

        #endregion

        #region Int32

        public void WriteInt32(int value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveInt32(string name)
        {
            Reserve(name, "Int32", 4);
        }

        public void FillInt32(string name, int value)
        {
            StepIn(Fill(name, "Int32"));
            WriteInt32(value);
            StepOut();
        }

        #endregion

        #region UInt32

        public void WriteUInt32(uint value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveUInt32(string name)
        {
            Reserve(name, "UInt32", 4);
        }

        public void FillUInt32(string name, uint value)
        {
            StepIn(Fill(name, "UInt32"));
            WriteUInt32(value);
            StepOut();
        }

        #endregion

        #region Int64

        public void WriteInt64(long value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveInt64(string name)
        {
            Reserve(name, "Int64", 8);
        }

        public void FillInt64(string name, long value)
        {
            StepIn(Fill(name, "Int64"));
            WriteInt64(value);
            StepOut();
        }

        #endregion

        #region UInt64

        public void WriteUInt64(ulong value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveUInt64(string name)
        {
            Reserve(name, "UInt64", 8);
        }

        public void FillUInt64(string name, ulong value)
        {
            StepIn(Fill(name, "UInt64"));
            WriteUInt64(value);
            StepOut();
        }

        #endregion

        #region Half

        public void WriteHalf(Half value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveHalf(string name)
        {
            Reserve(name, "Half", 2);
        }

        public void FillHalf(string name, Half value)
        {
            StepIn(Fill(name, "Half"));
            WriteHalf(value);
            StepOut();
        }

        #endregion

        #region Single

        public void WriteSingle(float value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);
        }

        public void ReserveSingle(string name)
        {
            Reserve(name, "Single", 4);
        }

        public void FillSingle(string name, float value)
        {
            StepIn(Fill(name, "Single"));
            WriteSingle(value);
            StepOut();
        }

        #endregion

        #region Double

        public void WriteDouble(double value)
        {
            if (BigEndian)
                WriteReversedBytes(BitConverter.GetBytes(value));
            else
                bw.Write(value);

        }

        public void ReserveDouble(string name)
        {
            Reserve(name, "Double", 8);
        }

        public void FillDouble(string name, double value)
        {
            StepIn(Fill(name, "Double"));
            WriteDouble(value);
            StepOut();
        }

        #endregion

        #region String

        /// \brief Writes ASCII text, rejecting non-ASCII characters and NUL within terminated text.
        public void WriteASCII(string text, bool terminate = false)
        {
            char firstAllowedCharacter = terminate ? '\u0001' : '\0';
            int invalidIndex = text.AsSpan().IndexOfAnyExceptInRange(firstAllowedCharacter, '\u007F');
            if (invalidIndex >= 0)
                throw new InvalidDataException($"Cannot write U+{(int)text[invalidIndex]:X4} in ASCII text at offset 0x{Position:X}.");

            WriteStringField?.Invoke(Position);
            PreservableField?.Invoke(Position, text.Length + (terminate ? 1 : 0), PackFileByteKind.String, terminate);
            if (terminate)
                text += '\0';
            bw.Write(Encoding.ASCII.GetBytes(text));
        }

        /// \brief Writes a fixed-width ASCII field and fills unused bytes with zeros.
        public void WriteFixedASCII(string? text, int size)
        {
            text ??= string.Empty;
            if (text.Length > size)
                throw new ArgumentException($"ASCII text must fit in {size} bytes.", nameof(text));

            foreach (char character in text)
                if (character > 0x7F)
                    throw new ArgumentException("Fixed-width ASCII text contains a non-ASCII character.", nameof(text));

            WriteFixStr(text, size);
        }

        public void WriteFixStr(string text, int size, byte padding = 0)
        {
            WriteStringField?.Invoke(Position);
            PreservableField?.Invoke(Position, size, PackFileByteKind.String, false);
            var value = new byte[size];
            for (var i = 0; i < size; i++)
                value[i] = padding;

            var bytes = Encoding.ASCII.GetBytes(text + '\0');
            Array.Copy(bytes, value, Math.Min(size, bytes.Length));
            bw.Write(value);
        }

        #endregion
    }
}
