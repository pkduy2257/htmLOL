namespace Moba.Server.Data.Entities;

/// <summary>
/// Một trận đã kết thúc. Lưu lúc trận kết thúc, không sửa về sau.
/// </summary>
public class MatchRecord
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string RoomCode { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset EndedAt { get; set; }

    /// <summary>BLUE hoặc RED.</summary>
    public string WinnerTeam { get; set; } = string.Empty;

    /// <summary>FIRST_BLOOD, CREEP_SCORE_100, FIRST_TOWER, SURRENDER hoặc DISCONNECT.</summary>
    public string EndReason { get; set; } = string.Empty;

    public List<MatchParticipantRecord> Participants { get; set; } = new List<MatchParticipantRecord>();
}
