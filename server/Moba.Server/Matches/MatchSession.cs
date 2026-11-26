using Moba.Simulation;

namespace Moba.Server.Matches;

/// <summary>
/// Một trận đang chạy: bộ luật chơi và ánh xạ người chơi sang tướng. Mọi truy cập vào <see cref="Simulation"/>
/// phải giữ <see cref="Gate"/>, vì vòng chạy trận và luồng nhận lệnh WebSocket chạy song song.
/// </summary>
public sealed class MatchSession
{
    public object Gate { get; } = new object();

    public Guid MatchId { get; set; } = Guid.CreateVersion7();

    public string RoomCode { get; set; } = string.Empty;

    public MatchSimulation Simulation { get; set; } = new MatchSimulation(new MatchRules());

    public MatchRules Rules { get; set; } = new MatchRules();

    public bool IsBotMatch { get; set; }

    public bool IsPracticeMode { get; set; }

    public List<BotController> Bots { get; } = new List<BotController>();

    public DateTimeOffset StartedAt { get; set; }

    public Dictionary<Guid, MatchParticipant> ParticipantsByUser { get; } = new Dictionary<Guid, MatchParticipant>();

    public Dictionary<int, MatchParticipant> ParticipantsByUnit { get; } = new Dictionary<int, MatchParticipant>();

    public List<Guid> UserIds()
    {
        return new List<Guid>(ParticipantsByUser.Keys);
    }
}

public sealed class MatchParticipant
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public int UnitId { get; set; }

    public Team Team { get; set; }

    /// <summary>Hệ chính, hệ phụ và ngọc chủ đạo của trang ngọc đã lưu; 0 khi chưa lưu trang nào. Gửi cho cả hai bên để bảng điểm hiện ngọc.</summary>
    public int PrimaryTree { get; set; }

    public int SecondaryTree { get; set; }

    public int Keystone { get; set; }

    /// <summary>Lúc mất kết nối giữa trận; null khi đang kết nối.</summary>
    public DateTimeOffset? DisconnectedAt { get; set; }
}
