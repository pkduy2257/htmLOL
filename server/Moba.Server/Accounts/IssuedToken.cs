namespace Moba.Server.Accounts;

public sealed class IssuedToken
{
    public string Token { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
