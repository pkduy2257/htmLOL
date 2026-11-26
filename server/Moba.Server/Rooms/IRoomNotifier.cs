namespace Moba.Server.Rooms;

/// <summary>
/// Báo cho client khi phòng thay đổi. Tách ra interface để <see cref="RoomService"/> không phụ thuộc WebSocket
/// và test được không cần mạng.
/// </summary>
public interface IRoomNotifier
{
    /// <summary>Danh sách phòng công khai đổi: báo mọi người đang trực tuyến.</summary>
    void RoomListChanged();

    /// <summary>Một phòng đổi: báo những người trong phòng (kể cả người vừa rời).</summary>
    void RoomChanged(List<Guid> userIds);
}
