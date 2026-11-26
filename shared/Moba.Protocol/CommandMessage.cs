namespace Moba.Protocol
{
    /// <summary>
    /// Lệnh của người chơi gửi lên server. Kind là giá trị CommandKind; X, Y là điểm nhắm (điểm đến, hướng chiêu,
    /// chỗ cắm mắt); TargetId là mục tiêu; Slot là ô kỹ năng (0-3). Server tự xác định tướng của người gửi,
    /// không nhận mã tướng từ client.
    /// </summary>
    public sealed class CommandMessage
    {
        public byte Kind { get; set; }

        public float X { get; set; }

        public float Y { get; set; }

        public int TargetId { get; set; }

        public byte Slot { get; set; }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.Command);
            writer.WriteByte(Kind);
            writer.WriteFloat(X);
            writer.WriteFloat(Y);
            writer.WriteInt32(TargetId);
            writer.WriteByte(Slot);
            return writer.ToArray();
        }

        public static CommandMessage ReadBody(PacketReader reader)
        {
            CommandMessage message = new CommandMessage();
            message.Kind = reader.ReadByte();
            message.X = reader.ReadFloat();
            message.Y = reader.ReadFloat();
            message.TargetId = reader.ReadInt32();
            message.Slot = reader.ReadByte();
            return message;
        }
    }
}
