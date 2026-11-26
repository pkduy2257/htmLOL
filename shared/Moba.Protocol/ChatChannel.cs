namespace Moba.Protocol
{
    /// <summary>
    /// Kênh chat. Sảnh là kênh chung của mọi người đang trực tuyến; kênh phòng chỉ gồm người trong phòng
    /// và dùng tiếp trong trận.
    /// </summary>
    public enum ChatChannel : byte
    {
        Lobby = 1,
        Room = 2
    }
}
