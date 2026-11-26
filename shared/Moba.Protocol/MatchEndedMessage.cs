namespace Moba.Protocol
{
    /// <summary>
    /// Trận kết thúc. WinnerTeam là giá trị Team (1 Xanh, 2 Đỏ), Reason là giá trị MatchEndReason.
    /// </summary>
    public sealed class MatchEndedMessage
    {
        public byte WinnerTeam { get; set; }

        public byte Reason { get; set; }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.MatchEnded);
            writer.WriteByte(WinnerTeam);
            writer.WriteByte(Reason);
            return writer.ToArray();
        }

        public static MatchEndedMessage ReadBody(PacketReader reader)
        {
            MatchEndedMessage message = new MatchEndedMessage();
            message.WinnerTeam = reader.ReadByte();
            message.Reason = reader.ReadByte();
            return message;
        }
    }
}
