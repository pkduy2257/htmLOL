namespace Moba.Server.Accounts;

public sealed class AuthResult
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string AccessToken { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
