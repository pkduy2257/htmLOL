namespace Moba.Server.Rooms;

/// <summary>
/// Một dòng trong danh sách phòng công khai ở sảnh.
/// </summary>
public sealed class RoomSummaryResponse
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string HostName { get; set; } = string.Empty;

    /// <summary>Chế độ chơi: "1V1", "BOT", hoặc "5V5".</summary>
    public string Mode { get; set; } = "1V1";

    /// <summary>True nếu phòng được bảo vệ bằng mật khẩu.</summary>
    public bool HasPassword { get; set; }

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

    /// <summary>Chế độ chơi: "1V1", "BOT", "PRACTICE", hoặc "5V5".</summary>
    public string Mode { get; set; } = "1V1";

    public int Capacity { get; set; } = 2;

    public bool IsPrivate { get; set; }

    public bool HasPassword { get; set; }

    /// <summary>Chỉ gửi cho chủ phòng để sao chép mời bạn bè; rỗng với người không phải chủ phòng.</summary>
    public string InvitePassword { get; set; } = string.Empty;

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

    /// <summary>"BLUE" hoặc "RED".</summary>
    public string Team { get; set; } = "BLUE";

    public bool IsBot { get; set; }

    public bool IsReady { get; set; }
}
