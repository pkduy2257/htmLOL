using System;
using System.IO;

namespace Moba.Protocol
{
    /// <summary>
    /// Đọc byte kênh chat và từ chối giá trị không tồn tại.
    /// </summary>
    public static class ChatChannelReader
    {
        public static ChatChannel Read(PacketReader reader)
        {
            byte raw = reader.ReadByte();
            if (!Enum.IsDefined(typeof(ChatChannel), raw))
            {
                throw new InvalidDataException("Kênh chat không hợp lệ: " + raw + ".");
            }
            return (ChatChannel)raw;
        }
    }
}
