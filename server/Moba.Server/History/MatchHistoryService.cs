using Microsoft.EntityFrameworkCore;
using Moba.Server.Accounts;
using Moba.Server.Data;
using Moba.Server.Data.Entities;

namespace Moba.Server.History;

/// <summary>
/// Lưu kết quả trận và đọc hồ sơ người chơi (tổng thắng thua, 20 trận gần nhất).
/// </summary>
public sealed class MatchHistoryService(GameDbContext dbContext)
{
    public const int RecentLimit = 20;

    public async Task SaveAsync(MatchOutcome outcome, CancellationToken ct)
    {
        MatchRecord record = new MatchRecord
        {
            Id = outcome.MatchId,
            RoomCode = outcome.RoomCode,
            StartedAt = outcome.StartedAt,
            EndedAt = outcome.EndedAt,
            WinnerTeam = outcome.WinnerTeam,
            EndReason = outcome.EndReason
        };

        foreach (ParticipantOutcome participant in outcome.Participants)
        {
            record.Participants.Add(new MatchParticipantRecord
            {
                MatchId = record.Id,
                UserId = participant.UserId,
                UserName = participant.UserName,
                Team = participant.Team,
                Champion = participant.Champion,
                Won = participant.Team == outcome.WinnerTeam,
                Kills = participant.Kills,
                Deaths = participant.Deaths,
                CreepScore = participant.CreepScore,
                GoldEarned = participant.GoldEarned,
                Level = participant.Level
            });
        }

        dbContext.Set<MatchRecord>().Add(record);
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task<ProfileResponse> GetProfileAsync(CurrentPlayer player, CancellationToken ct)
    {
        int wins = await dbContext.Set<MatchParticipantRecord>()
            .CountAsync(item => item.UserId == player.UserId && item.Won, ct);
        int losses = await dbContext.Set<MatchParticipantRecord>()
            .CountAsync(item => item.UserId == player.UserId && !item.Won, ct);

        // Include quay vòng (người chơi → trận → mọi người chơi) cần nhận diện bản ghi; AsNoTracking thường không cho phép vòng.
        List<MatchParticipantRecord> recent = await dbContext.Set<MatchParticipantRecord>()
            .AsNoTrackingWithIdentityResolution()
            .Include(item => item.Match)
            .ThenInclude(match => match.Participants)
            .Where(item => item.UserId == player.UserId)
            .OrderByDescending(item => item.Match.EndedAt)
            .ThenBy(item => item.Id)
            .Take(RecentLimit)
            .ToListAsync(ct);

        ProfileResponse profile = new ProfileResponse
        {
            UserName = player.UserName,
            Wins = wins,
            Losses = losses
        };
        foreach (MatchParticipantRecord mine in recent)
        {
            profile.RecentMatches.Add(ToSummary(mine));
        }
        return profile;
    }

    private static MatchSummaryResponse ToSummary(MatchParticipantRecord mine)
    {
        string opponent = string.Empty;
        foreach (MatchParticipantRecord other in mine.Match.Participants)
        {
            if (other.UserId != mine.UserId)
            {
                opponent = other.UserName;
            }
        }

        return new MatchSummaryResponse
        {
            MatchId = mine.MatchId,
            EndedAt = mine.Match.EndedAt,
            DurationSeconds = (int)(mine.Match.EndedAt - mine.Match.StartedAt).TotalSeconds,
            Won = mine.Won,
            EndReason = mine.Match.EndReason,
            Champion = mine.Champion,
            Opponent = opponent,
            Kills = mine.Kills,
            Deaths = mine.Deaths,
            CreepScore = mine.CreepScore,
            Level = mine.Level
        };
    }
}
