using Moba.Simulation;

namespace Moba.Server.Rooms;

/// <summary>
/// Thông tin để mở trận khi phòng hết đếm ngược. Chủ phòng là phe Xanh, người còn lại phe Đỏ.
/// </summary>
public sealed class MatchStartRequest
{
    public string RoomCode { get; set; } = string.Empty;

    public WinConditions WinConditions { get; set; } = new WinConditions();

    public bool IsBotMatch { get; set; }

    public bool IsPracticeMode { get; set; }

    public List<MatchStartPlayer> Players { get; set; } = new List<MatchStartPlayer>();
}

public sealed class MatchStartPlayer
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public ChampionId Champion { get; set; }

    /// <summary>Trang ngọc đã chọn trong phòng; null là không mang ngọc.</summary>
    public RunePage? Runes { get; set; }

    /// <summary>Phép bổ trợ ở ô D và ô F đã chọn trong phòng.</summary>
    public SummonerSpell SpellD { get; set; } = SummonerSpell.Flash;

    public SummonerSpell SpellF { get; set; } = SummonerSpell.Ignite;

    public Team Team { get; set; }

    public bool IsBot { get; set; }
}
