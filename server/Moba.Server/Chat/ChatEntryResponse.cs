namespace Moba.Server.Chat;

public sealed class ChatEntryResponse
{
    /// <summary>LOBBY hoặc ROOM.</summary>
    public string Channel { get; set; } = string.Empty;

    public string SenderName { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset SentAt { get; set; }
}
