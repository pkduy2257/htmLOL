using System;
using System.Buffers;
using System.Text;

namespace Moba.Protocol
{
    /// <summary>
    /// Ghi gói tin nhị phân theo thứ tự byte little-endian (tương thích Unity IL2CPP & .NET 10).
    /// Hỗ trợ mượn bộ đệm từ ArrayPool&lt;byte&gt; để đạt 0-GC trên vòng lặp snapshot 60 Hz [STEP-06B].
    /// </summary>
    public sealed class PacketWriter : IDisposable
    {
        private readonly bool usePool;
        private byte[] buffer;
        private int count;

        public PacketWriter() : this(256, false)
        {
        }

        public PacketWriter(int initialCapacity, bool pooled)
        {
            usePool = pooled;
            int cap = initialCapacity < 64 ? 64 : initialCapacity;
            buffer = pooled ? ArrayPool<byte>.Shared.Rent(cap) : new byte[cap];
            count = 0;
        }

        public int Length
        {
            get { return count; }
        }

        public void Reset()
        {
            count = 0;
        }

        private void EnsureCapacity(int extra)
        {
            int needed = count + extra;
            if (needed <= buffer.Length)
            {
                return;
            }
            int nextSize = buffer.Length * 2;
            while (nextSize < needed)
            {
                nextSize *= 2;
            }
            byte[] next = usePool ? ArrayPool<byte>.Shared.Rent(nextSize) : new byte[nextSize];
            Buffer.BlockCopy(buffer, 0, next, 0, count);
            if (usePool)
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
            buffer = next;
        }

        public void WriteMessageType(MessageType type)
        {
            WriteByte((byte)type);
        }

        public void WriteByte(byte value)
        {
            EnsureCapacity(1);
            buffer[count++] = value;
        }

        public void WriteUInt16(ushort value)
        {
            EnsureCapacity(2);
            buffer[count++] = (byte)value;
            buffer[count++] = (byte)(value >> 8);
        }

        public void WriteInt16(short value)
        {
            WriteUInt16((ushort)value);
        }

        public void WriteUInt32(uint value)
        {
            EnsureCapacity(4);
            buffer[count++] = (byte)value;
            buffer[count++] = (byte)(value >> 8);
            buffer[count++] = (byte)(value >> 16);
            buffer[count++] = (byte)(value >> 24);
        }

        public void WriteInt32(int value)
        {
            WriteUInt32((uint)value);
        }

        /// <summary>Ghi số thực 4 byte theo chuẩn IEEE 754.</summary>
        public void WriteFloat(float value)
        {
            WriteUInt32((uint)BitConverter.SingleToInt32Bits(value));
        }

        public void WriteBool(bool value)
        {
            WriteByte(value ? (byte)1 : (byte)0);
        }

        /// <summary>Ghi chuỗi UTF-8 trực tiếp vào bộ đệm đích (0-GC) với 2 byte độ dài đứng trước.</summary>
        public void WriteString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                WriteUInt16(0);
                return;
            }

            int byteCount = Encoding.UTF8.GetByteCount(value);
            if (byteCount > PacketLimits.MaxStringBytes)
            {
                throw new ArgumentException("Chuỗi dài quá " + PacketLimits.MaxStringBytes + " byte.", nameof(value));
            }

            WriteUInt16((ushort)byteCount);
            EnsureCapacity(byteCount);
            Encoding.UTF8.GetBytes(value, 0, value.Length, buffer, count);
            count += byteCount;
        }

        public void WriteInt64(long value)
        {
            EnsureCapacity(8);
            ulong raw = (ulong)value;
            for (int shift = 0; shift < 64; shift += 8)
            {
                buffer[count++] = (byte)(raw >> shift);
            }
        }

        public byte[] ToArray()
        {
            byte[] result = new byte[count];
            Buffer.BlockCopy(buffer, 0, result, 0, count);
            return result;
        }

        /// <summary>
        /// Chuyển quyền sở hữu bộ đệm ArrayPool cho caller (0-copy, 0-GC).
        /// Caller có trách nhiệm trả mảng về ArrayPool&lt;byte&gt;.Shared sau khi gửi xong.
        /// </summary>
        public void DetachPooledBuffer(out byte[] rentedBuffer, out int length)
        {
            if (!usePool)
            {
                throw new InvalidOperationException("PacketWriter was not created in pooled mode.");
            }
            rentedBuffer = buffer;
            length = count;
            buffer = null;
            count = 0;
        }

        public void Dispose()
        {
            if (usePool && buffer != null)
            {
                ArrayPool<byte>.Shared.Return(buffer);
                buffer = null;
            }
        }
    }
}
