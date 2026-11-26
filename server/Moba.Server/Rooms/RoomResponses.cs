namespace Moba.Server.Rooms;

/// <summary>
/// Một dòng trong danh sách phòng công khai ở sảnh.
/// </summary>
public sealed class RoomSummaryResponse
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string HostName { get; set; } = string.Empty;

    public int PlayerCount { get; set; }

    public int Capacity { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Chi tiết phòng cho người trong phòng.
/// </summary>
public sealed class RoomDetailResponse
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public bool IsPrivate { get; set; }

    /// <summary>WAITING, FULL, COUNTDOWN hoặc IN_GAME.</summary>
    public string State { get; set; } = string.Empty;

    public Guid HostUserId { get; set; }

    public WinConditions WinConditions { get; set; } = new WinConditions();

    public DateTimeOffset? CountdownEndsAt { get; set; }

    public List<RoomPlayerResponse> Players { get; set; } = new List<RoomPlayerResponse>();
}

public sealed class RoomPlayerResponse
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    /// <summary>NONE, LEE_SIN, YASUO hoặc ZED.</summary>
    public string Champion { get; set; } = string.Empty;

    /// <summary>Phép bổ trợ ở ô D và ô F: FLASH, IGNITE hoặc HEAL.</summary>
    public string SpellD { get; set; } = string.Empty;

    public string SpellF { get; set; } = string.Empty;

    public bool IsReady { get; set; }
}
