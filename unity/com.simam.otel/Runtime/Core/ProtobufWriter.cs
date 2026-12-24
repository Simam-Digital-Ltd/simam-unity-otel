using System;
using System.Text;

namespace Simam.Otel
{
    /// <summary>
    /// The few parts of the protobuf wire format OTLP needs. Plain numbers and strings are left out when zero or empty,
    /// as proto3 does; the <c>Always</c> versions are for oneof members, where being present is the point.
    /// </summary>
    internal sealed class ProtobufWriter
    {
        private const int Varint = 0;
        private const int Fixed64 = 1;
        private const int LengthDelimited = 2;

        private byte[] buffer = new byte[4096];
        private int position;

        public void Reset() => position = 0;

        public byte[] ToArray() => buffer.AsSpan(0, position).ToArray();

        /// <summary>Starts a nested message. Pass the result to <see cref="EndMessage"/>.</summary>
        public int BeginMessage(int field)
        {
            WriteTag(field, LengthDelimited);
            return position;
        }

        /// <summary>Puts the length, now known, in front of the message that began at <paramref name="start"/>.</summary>
        public void EndMessage(int start)
        {
            var length = position - start;
            var prefix = VarintSize((ulong)length);
            Reserve(prefix);
            Buffer.BlockCopy(buffer, start, buffer, start + prefix, length);
            position = start;
            WriteVarint((ulong)length);
            position += length;
        }

        public void WriteString(int field, string value)
        {
            if (!string.IsNullOrEmpty(value)) WriteStringAlways(field, value);
        }

        public void WriteStringAlways(int field, string value)
        {
            WriteTag(field, LengthDelimited);
            var length = Encoding.UTF8.GetByteCount(value);
            WriteVarint((ulong)length);
            Reserve(length);
            position += Encoding.UTF8.GetBytes(value, 0, value.Length, buffer, position);
        }

        public void WriteEnum(int field, int value)
        {
            if (value != 0) WriteInt64Always(field, value);
        }

        public void WriteInt64Always(int field, long value)
        {
            WriteTag(field, Varint);
            WriteVarint((ulong)value);
        }

        public void WriteFixed64(int field, ulong value)
        {
            if (value != 0) WriteFixed64Always(field, value);
        }

        public void WriteFixed64Always(int field, ulong value)
        {
            WriteTag(field, Fixed64);
            WritePackedItem(value);
        }

        public void WriteDoubleAlways(int field, double value) =>
            WriteFixed64Always(field, (ulong)BitConverter.DoubleToInt64Bits(value));

        /// <summary>Starts a packed list of 8-byte numbers. Follow with <paramref name="count"/> items.</summary>
        public void BeginPackedFixed64(int field, int count)
        {
            WriteTag(field, LengthDelimited);
            WriteVarint((ulong)count * 8);
        }

        public void WritePackedItem(ulong value)
        {
            Reserve(8);
            for (var i = 0; i < 8; i++) buffer[position++] = (byte)(value >> (8 * i));
        }

        public void WritePackedItem(double value) => WritePackedItem((ulong)BitConverter.DoubleToInt64Bits(value));

        public void WriteId(int field, TraceId id)
        {
            WriteTag(field, LengthDelimited);
            WriteVarint(16);
            WriteBigEndian(id.High);
            WriteBigEndian(id.Low);
        }

        public void WriteId(int field, SpanId id)
        {
            WriteTag(field, LengthDelimited);
            WriteVarint(8);
            WriteBigEndian(id.Value);
        }

        private static int VarintSize(ulong value)
        {
            var size = 1;
            while ((value >>= 7) != 0) size++;
            return size;
        }

        private void WriteTag(int field, int wireType) => WriteVarint((ulong)((field << 3) | wireType));

        private void WriteVarint(ulong value)
        {
            Reserve(10);
            while (value >= 0x80)
            {
                buffer[position++] = (byte)(value | 0x80);
                value >>= 7;
            }

            buffer[position++] = (byte)value;
        }

        private void WriteBigEndian(ulong value)
        {
            Reserve(8);
            for (var shift = 56; shift >= 0; shift -= 8) buffer[position++] = (byte)(value >> shift);
        }

        private void Reserve(int count)
        {
            if (position + count > buffer.Length)
            {
                Array.Resize(ref buffer, Math.Max(buffer.Length * 2, position + count));
            }
        }
    }
}
