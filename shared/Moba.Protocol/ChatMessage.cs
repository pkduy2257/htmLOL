namespace Moba.Protocol
{
    /// <summary>
    /// Server phát một tin chat tới mọi người trong kênh.
    /// </summary>
    public sealed class ChatMessage
    {
        public ChatChannel Channel { get; set; }

        public string SenderName { get; set; }

        public string Text { get; set; }

        /// <summary>
        /// Giờ UTC lúc server nhận tin, tính bằng mili giây kể từ mốc Unix.
        /// </summary>
        public long SentAtMs { get; set; }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.ChatMessage);
            writer.WriteByte((byte)Channel);
            writer.WriteString(SenderName);
            writer.WriteString(Text);
            writer.WriteInt64(SentAtMs);
            return writer.ToArray();
        }

        /// <summary>
        /// Đọc phần thân gói. Byte loại gói phải được đọc trước đó.
        /// </summary>
        public static ChatMessage ReadBody(PacketReader reader)
        {
            ChatMessage message = new ChatMessage();
            message.Channel = ChatChannelReader.Read(reader);
            message.SenderName = reader.ReadString();
            message.Text = reader.ReadString();
            message.SentAtMs = reader.ReadInt64();
            return message;
        }
    }
}
