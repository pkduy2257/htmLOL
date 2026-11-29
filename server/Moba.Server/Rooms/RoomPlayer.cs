using Moba.Simulation;

namespace Moba.Server.Rooms;

public sealed class RoomPlayer
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public ChampionId Champion { get; set; } = ChampionId.None;

    /// <summary>Trang ngọc đã chọn; null là chưa chọn, vào trận không mang ngọc.</summary>
    public RunePage? Runes { get; set; }

    /// <summary>Phép bổ trợ ở ô D và ô F; mặc định Tốc Biến và Thiêu Đốt như trước khi có lựa chọn.</summary>
    public SummonerSpell SpellD { get; set; } = SummonerSpell.Flash;

    public SummonerSpell SpellF { get; set; } = SummonerSpell.Ignite;

    public bool IsReady { get; set; }

    public bool IsBot { get; set; }

    public Team Team { get; set; } = Team.Blue;

    public DateTimeOffset JoinedAt { get; set; }
}
