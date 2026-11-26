using System.Collections.Concurrent;
using System.Security.Cryptography;
using Moba.Server.Accounts;

namespace Moba.Server.Realtime;

/// <summary>
/// Vé ngắn hạn để mở WebSocket. Trình duyệt không gửi được header Authorization khi mở WebSocket,
/// nên client đổi token lấy vé qua REST rồi gắn vé vào chuỗi truy vấn. Vé dùng một lần và hết hạn sau 30 giây,
/// để lỡ lọt vào log truy cập cũng không dùng lại được.
/// </summary>
public sealed class RealtimeTicketStore(TimeProvider time)
{
    public static readonly TimeSpan TicketLifetime = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<string, TicketEntry> tickets = new ConcurrentDictionary<string, TicketEntry>();

    public RealtimeTicket Issue(CurrentPlayer player)
    {
        RemoveExpired();

        string value = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        DateTimeOffset expiresAt = time.GetUtcNow().Add(TicketLifetime);
        TicketEntry entry = new TicketEntry { Player = player, ExpiresAt = expiresAt };
        tickets[value] = entry;
        return new RealtimeTicket { Ticket = value, ExpiresAt = expiresAt };
    }

    /// <summary>
    /// Lấy và xóa vé. Trả null khi vé không có hoặc đã hết hạn.
    /// </summary>
    public CurrentPlayer? Redeem(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            return null;
        }

        TicketEntry? entry;
        if (!tickets.TryRemove(ticket, out entry))
        {
            return null;
        }
        if (entry.ExpiresAt < time.GetUtcNow())
        {
            return null;
        }
        return entry.Player;
    }

    private void RemoveExpired()
    {
        DateTimeOffset now = time.GetUtcNow();
        foreach (KeyValuePair<string, TicketEntry> pair in tickets)
        {
            if (pair.Value.ExpiresAt < now)
            {
                tickets.TryRemove(pair.Key, out _);
            }
        }
    }

    private sealed class TicketEntry
    {
        public CurrentPlayer Player { get; set; } = new CurrentPlayer();

        public DateTimeOffset ExpiresAt { get; set; }
    }
}
