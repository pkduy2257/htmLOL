using System;
using System.IO;
using System.Text;

namespace Moba.Protocol
{
    /// <summary>
    /// Đọc gói tin nhị phân do <see cref="PacketWriter"/> ghi ra.
    /// Gói thiếu byte hoặc sai loại thì ném <see cref="InvalidDataException"/>; bên nhận đóng kết nối,
    /// không cố đoán phần còn lại.
    /// </summary>
    public sealed class PacketReader
    {
        private readonly byte[] buffer;
        private readonly int end;
        private int position;

        public PacketReader(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }
            if (offset < 0 || count < 0 || offset + count > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Vùng đọc nằm ngoài bộ đệm.");
            }

            this.buffer = buffer;
            this.position = offset;
            this.end = offset + count;
        }

        /// <summary>
        /// Số byte chưa đọc.
        /// </summary>
        public int Remaining
        {
            get { return end - position; }
        }

        public MessageType ReadMessageType()
        {
            byte raw = ReadByte();
            if (!Enum.IsDefined(typeof(MessageType), raw))
            {
                throw new InvalidDataException("Loại gói tin không hợp lệ: " + raw + ".");
            }
            return (MessageType)raw;
        }

        public byte ReadByte()
        {
            EnsureAvailable(1);
            byte value = buffer[position];
            position++;
            return value;
        }

        public uint ReadUInt32()
        {
            EnsureAvailable(4);
            uint value = buffer[position];
            value |= (uint)buffer[position + 1] << 8;
            value |= (uint)buffer[position + 2] << 16;
            value |= (uint)buffer[position + 3] << 24;
            position += 4;
            return value;
        }

        public int ReadInt32()
        {
            return (int)ReadUInt32();
        }

        /// <summary>
        /// Đọc số thực 4 byte. NaN hoặc vô cực coi là gói hỏng, vì luật chơi không bao giờ tạo ra chúng.
        /// </summary>
        public float ReadFloat()
        {
            float value = BitConverter.Int32BitsToSingle((int)ReadUInt32());
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new InvalidDataException("Số thực trong gói tin không hợp lệ.");
            }
            return value;
        }

        public bool ReadBool()
        {
            byte raw = ReadByte();
            if (raw > 1)
            {
                throw new InvalidDataException("Giá trị đúng sai trong gói tin không hợp lệ.");
            }
            return raw == 1;
        }

        public ushort ReadUInt16()
        {
            EnsureAvailable(2);
            ushort value = (ushort)(buffer[position] | (buffer[position + 1] << 8));
            position += 2;
            return value;
        }

        public short ReadInt16()
        {
            return (short)ReadUInt16();
        }

        /// <summary>
        /// Đọc chuỗi UTF-8 do <see cref="PacketWriter.WriteString"/> ghi. Độ dài vượt giới hạn coi là gói hỏng.
        /// </summary>
        public string ReadString()
        {
            int length = ReadUInt16();
            if (length > PacketLimits.MaxStringBytes)
            {
                throw new InvalidDataException("Chuỗi trong gói tin dài quá giới hạn.");
            }
            EnsureAvailable(length);

            string value;
            try
            {
                UTF8Encoding strict = new UTF8Encoding(false, true);
                value = strict.GetString(buffer, position, length);
            }
            catch (DecoderFallbackException)
            {
                throw new InvalidDataException("Chuỗi trong gói tin không phải UTF-8 hợp lệ.");
            }
            position += length;
            return value;
        }

        public long ReadInt64()
        {
            EnsureAvailable(8);
            ulong raw = 0;
            for (int index = 0; index < 8; index++)
            {
                raw |= (ulong)buffer[position + index] << (index * 8);
            }
            position += 8;
            return (long)raw;
        }

        private void EnsureAvailable(int size)
        {
            if (Remaining < size)
            {
                throw new InvalidDataException("Gói tin bị thiếu dữ liệu.");
            }
        }
    }
}
