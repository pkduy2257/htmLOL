namespace Moba.Protocol
{
    /// <summary>
    /// Gói tin chỉ mang loại, không có thân: RoomListChanged, RoomChanged, SessionReplaced.
    /// Client nhận xong thì tự tải lại dữ liệu qua REST, nên server không phải gửi cả trạng thái qua WebSocket.
    /// </summary>
    public static class SignalMessage
    {
        public static byte[] ToBytes(MessageType type)
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(type);
            return writer.ToArray();
        }
    }
}
