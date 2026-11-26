namespace Moba.Server.Tests.Support;

public sealed class TestPlayer
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public HttpClient Client { get; set; } = new HttpClient();
}
