namespace Moba.Server.Rooms;

/// <summary>
/// Phòng 1v1 nằm trong bộ nhớ. Chỉ <see cref="RoomService"/> được sửa, và chỉ khi đang giữ khóa của nó.
/// </summary>
public sealed class Room
{
    public const int Capacity = 2;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsPrivate { get; set; }

    public bool IsBotMatch { get; set; }

    public bool IsPracticeMode { get; set; }

    public Guid HostUserId { get; set; }

    public RoomState State { get; set; } = RoomState.Waiting;

    public WinConditions WinConditions { get; set; } = new WinConditions();

    public List<RoomPlayer> Players { get; set; } = new List<RoomPlayer>();

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastActivityAt { get; set; }

    public DateTimeOffset? CountdownEndsAt { get; set; }

    public RoomPlayer? FindPlayer(Guid userId)
    {
        foreach (RoomPlayer player in Players)
        {
            if (player.UserId == userId)
            {
                return player;
            }
        }
        return null;
    }

    public List<Guid> MemberIds()
    {
        List<Guid> ids = new List<Guid>();
        foreach (RoomPlayer player in Players)
        {
            if (!player.IsBot)
            {
                ids.Add(player.UserId);
            }
        }
        return ids;
    }
}
