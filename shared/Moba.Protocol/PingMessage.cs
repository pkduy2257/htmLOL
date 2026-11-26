namespace Moba.Protocol
{
    /// <summary>
    /// Client gửi để đo độ trễ khứ hồi. Server trả lại <see cref="PongMessage"/> mang nguyên số thứ tự
    /// và mốc giờ của client, nên client tự tính được ping mà không cần đồng bộ đồng hồ.
    /// </summary>
    public sealed class PingMessage
    {
        public uint Sequence { get; set; }

        /// <summary>
        /// Mốc giờ phía client, tính bằng mili giây. Server không diễn giải, chỉ gửi trả lại.
        /// </summary>
        public long ClientTimeMs { get; set; }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.Ping);
            writer.WriteUInt32(Sequence);
            writer.WriteInt64(ClientTimeMs);
            return writer.ToArray();
        }

        /// <summary>
        /// Đọc phần thân gói Ping. Byte loại gói phải được đọc trước đó.
        /// </summary>
        public static PingMessage ReadBody(PacketReader reader)
        {
            PingMessage message = new PingMessage();
            message.Sequence = reader.ReadUInt32();
            message.ClientTimeMs = reader.ReadInt64();
            return message;
        }
    }
}
