namespace Moba.Server.History;

public sealed class ProfileResponse
{
    public string UserName { get; set; } = string.Empty;

    public int Wins { get; set; }

    public int Losses { get; set; }

    public List<MatchSummaryResponse> RecentMatches { get; set; } = new List<MatchSummaryResponse>();
}

public sealed class MatchSummaryResponse
{
    public Guid MatchId { get; set; }

    public DateTimeOffset EndedAt { get; set; }

    public int DurationSeconds { get; set; }

    public bool Won { get; set; }

    public string EndReason { get; set; } = string.Empty;

    public string Champion { get; set; } = string.Empty;

    public string Opponent { get; set; } = string.Empty;

    public int Kills { get; set; }

    public int Deaths { get; set; }

    public int CreepScore { get; set; }

    public int Level { get; set; }
}
