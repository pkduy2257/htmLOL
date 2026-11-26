namespace Moba.Server.Data.Entities;

/// <summary>
/// Kết quả của một người chơi trong một trận.
/// </summary>
public class MatchParticipantRecord
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid MatchId { get; set; }

    public MatchRecord Match { get; set; } = null!;

    public Guid UserId { get; set; }

    public User User { get; set; } = null!;

    /// <summary>Tên lúc đấu, giữ lại phòng khi sau này cho đổi tên.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>BLUE hoặc RED.</summary>
    public string Team { get; set; } = string.Empty;

    /// <summary>LEE_SIN, YASUO hoặc ZED.</summary>
    public string Champion { get; set; } = string.Empty;

    public bool Won { get; set; }

    public int Kills { get; set; }

    public int Deaths { get; set; }

    public int CreepScore { get; set; }

    public int GoldEarned { get; set; }

    public int Level { get; set; }
}
