namespace Moba.Server.History;

/// <summary>
/// Kết quả một trận gửi sang để lưu lịch sử. Tách khỏi luật chơi để phần lưu trữ không phụ thuộc Moba.Simulation.
/// </summary>
public sealed class MatchOutcome
{
    public Guid MatchId { get; set; }

    public string RoomCode { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset EndedAt { get; set; }

    public string WinnerTeam { get; set; } = string.Empty;

    public string EndReason { get; set; } = string.Empty;

    public List<ParticipantOutcome> Participants { get; set; } = new List<ParticipantOutcome>();
}

public sealed class ParticipantOutcome
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Team { get; set; } = string.Empty;

    public string Champion { get; set; } = string.Empty;

    public int Kills { get; set; }

    public int Deaths { get; set; }

    public int CreepScore { get; set; }

    public int GoldEarned { get; set; }

    public int Level { get; set; }
}
