using System.Security.Cryptography;
using System.Text;
using Moba.Simulation;

namespace Moba.Server.Rooms;

/// <summary>
/// In-memory custom room supporting 1v1, Co-op vs AI (Bot), Practice, and 5v5 Custom modes.
/// Only <see cref="RoomService"/> mutates instances under its lock.
/// </summary>
public sealed class Room
{
    public const int DefaultCapacity = 2;
    public const int MaxCustomCapacity = 10;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Normalized mode: "1V1", "BOT", "PRACTICE", or "5V5".</summary>
    public string Mode { get; set; } = "1V1";

    public int Capacity { get; set; } = DefaultCapacity;

    public bool IsPrivate { get; set; }

    public byte[]? PasswordSalt { get; set; }

    public byte[]? PasswordHash { get; set; }

    /// <summary>Plaintext password kept only in memory for host copy-invite convenience; never exposed in public summaries.</summary>
    public string? InvitePassword { get; set; }

    public bool HasPassword => PasswordHash is { Length: > 0 };

    public bool IsBotMatch { get; set; }

    public bool IsPracticeMode { get; set; }

    public Guid HostUserId { get; set; }

    public RoomState State { get; set; } = RoomState.Waiting;

    public WinConditions WinConditions { get; set; } = new WinConditions();

    public List<RoomPlayer> Players { get; set; } = new List<RoomPlayer>();

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastActivityAt { get; set; }

    public DateTimeOffset? CountdownEndsAt { get; set; }

    public int TeamCapacity => Math.Max(1, Capacity / 2);

    public void SetPassword(string? password)
    {
        string trimmed = (password ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            PasswordSalt = null;
            PasswordHash = null;
            InvitePassword = null;
            return;
        }

        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = HashPassword(trimmed, salt);
        PasswordSalt = salt;
        PasswordHash = hash;
        InvitePassword = trimmed;
    }

    public bool VerifyPassword(string? candidate)
    {
        if (!HasPassword)
        {
            return true;
        }
        if (string.IsNullOrEmpty(candidate) || PasswordSalt == null || PasswordHash == null)
        {
            return false;
        }
        byte[] candidateHash = HashPassword(candidate.Trim(), PasswordSalt);
        return CryptographicOperations.FixedTimeEquals(candidateHash, PasswordHash);
    }

    private static byte[] HashPassword(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            10_000,
            HashAlgorithmName.SHA256,
            32);
    }

    public int CountTeam(Team team)
    {
        int count = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            if (Players[i].Team == team)
            {
                count++;
            }
        }
        return count;
    }

    public int CountHumans()
    {
        int count = 0;
        for (int i = 0; i < Players.Count; i++)
        {
            if (!Players[i].IsBot)
            {
                count++;
            }
        }
        return count;
    }

    public bool HasAnyBot()
    {
        for (int i = 0; i < Players.Count; i++)
        {
            if (Players[i].IsBot)
            {
                return true;
            }
        }
        return false;
    }

    public RoomPlayer? FindPlayer(Guid userId)
    {
        foreach (RoomPlayer player in Players)
        {
            if (player.UserId == userId)
            {
                return player;
            }
        }
        return null;
    }

    public List<Guid> MemberIds()
    {
        List<Guid> ids = new List<Guid>();
        foreach (RoomPlayer player in Players)
        {
            if (!player.IsBot)
            {
                ids.Add(player.UserId);
            }
        }
        return ids;
    }
}
