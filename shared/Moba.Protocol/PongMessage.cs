namespace Moba.Protocol
{
    /// <summary>
    /// Server trả lời <see cref="PingMessage"/>. Kèm giờ server để client ước lượng độ lệch đồng hồ
    /// khi cần nội suy theo thời gian server.
    /// </summary>
    public sealed class PongMessage
    {
        public uint Sequence { get; set; }

        public long ClientTimeMs { get; set; }

        /// <summary>
        /// Giờ UTC của server lúc trả lời, tính bằng mili giây kể từ mốc Unix.
        /// </summary>
        public long ServerTimeMs { get; set; }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.Pong);
            writer.WriteUInt32(Sequence);
            writer.WriteInt64(ClientTimeMs);
            writer.WriteInt64(ServerTimeMs);
            return writer.ToArray();
        }

        /// <summary>
        /// Đọc phần thân gói Pong. Byte loại gói phải được đọc trước đó.
        /// </summary>
        public static PongMessage ReadBody(PacketReader reader)
        {
            PongMessage message = new PongMessage();
            message.Sequence = reader.ReadUInt32();
            message.ClientTimeMs = reader.ReadInt64();
            message.ServerTimeMs = reader.ReadInt64();
            return message;
        }
    }
}
