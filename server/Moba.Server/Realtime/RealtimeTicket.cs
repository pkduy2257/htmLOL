namespace Moba.Server.Realtime;

public sealed class RealtimeTicket
{
    public string Ticket { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
