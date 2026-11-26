using System;
using System.Collections.Generic;
using System.Text;

namespace Moba.Protocol
{
    /// <summary>
    /// Ghi gói tin nhị phân theo thứ tự byte little-endian.
    /// Viết tay thay vì dùng thư viện tuần tự hóa, vì bản build web của Unity (IL2CPP) hay lỗi
    /// với thư viện dựa vào sinh mã lúc chạy.
    /// </summary>
    public sealed class PacketWriter
    {
        private readonly List<byte> bytes = new List<byte>();

        public int Length
        {
            get { return bytes.Count; }
        }

        public void WriteMessageType(MessageType type)
        {
            bytes.Add((byte)type);
        }

        public void WriteByte(byte value)
        {
            bytes.Add(value);
        }

        public void WriteUInt32(uint value)
        {
            bytes.Add((byte)value);
            bytes.Add((byte)(value >> 8));
            bytes.Add((byte)(value >> 16));
            bytes.Add((byte)(value >> 24));
        }

        public void WriteInt32(int value)
        {
            WriteUInt32((uint)value);
        }

        /// <summary>
        /// Ghi số thực 4 byte theo chuẩn IEEE 754.
        /// </summary>
        public void WriteFloat(float value)
        {
            WriteUInt32((uint)BitConverter.SingleToInt32Bits(value));
        }

        public void WriteBool(bool value)
        {
            if (value)
            {
                bytes.Add(1);
            }
            else
            {
                bytes.Add(0);
            }
        }

        public void WriteUInt16(ushort value)
        {
            bytes.Add((byte)value);
            bytes.Add((byte)(value >> 8));
        }

        /// <summary>
        /// Ghi chuỗi UTF-8 có 2 byte độ dài đứng trước. Chuỗi rỗng hoặc null đều ghi thành độ dài 0.
        /// </summary>
        public void WriteString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                WriteUInt16(0);
                return;
            }

            byte[] encoded = Encoding.UTF8.GetBytes(value);
            if (encoded.Length > PacketLimits.MaxStringBytes)
            {
                throw new ArgumentException("Chuỗi dài quá " + PacketLimits.MaxStringBytes + " byte.", nameof(value));
            }

            WriteUInt16((ushort)encoded.Length);
            bytes.AddRange(encoded);
        }

        public void WriteInt64(long value)
        {
            ulong raw = (ulong)value;
            for (int shift = 0; shift < 64; shift += 8)
            {
                bytes.Add((byte)(raw >> shift));
            }
        }

        public byte[] ToArray()
        {
            return bytes.ToArray();
        }
    }
}
