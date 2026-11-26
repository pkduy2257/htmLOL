using Moba.Server.Rooms;

namespace Moba.Server.Tests.Support;

/// <summary>
/// Ghi lại các thông báo phòng thay vì gửi qua mạng.
/// </summary>
public sealed class RecordingNotifier : IRoomNotifier
{
    public int RoomListChangedCount { get; private set; }

    public List<List<Guid>> RoomChangedCalls { get; } = new List<List<Guid>>();

    public void RoomListChanged()
    {
        RoomListChangedCount++;
    }

    public void RoomChanged(List<Guid> userIds)
    {
        RoomChangedCalls.Add(new List<Guid>(userIds));
    }
}
