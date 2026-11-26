using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moba.Server.Accounts;
using Moba.Server.Data;

namespace Moba.Server.Tests.Support;

/// <summary>
/// Server chạy trong bộ nhớ, dùng database riêng MobaWeb_Tests trên SQL Server của máy (tạo mới mỗi lần chạy test).
/// Mọi test tích hợp dùng chung một server qua <see cref="ServerCollection"/> và chạy tuần tự.
/// </summary>
public sealed class TestServerFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestConnectionString =
        "Server=localhost;Database=MobaWeb_Tests;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5";

    private int userCounter;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", TestConnectionString);
        // Rút ngắn thời gian giữ chỗ khi rớt mạng để test bỏ trận không phải chờ 60 giây.
        builder.UseSetting("Match:DisconnectGraceSeconds", "2");
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        GameDbContext dbContext = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
    }

    public new Task DisposeAsync()
    {
        return base.DisposeAsync().AsTask();
    }

    public async Task<string> CreateInviteAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        InviteService inviteService = scope.ServiceProvider.GetRequiredService<InviteService>();
        List<string> codes = await inviteService.CreateAsync(1, CancellationToken.None);
        return codes[0];
    }

    /// <summary>
    /// Tên người chơi không trùng giữa các test trong cùng một lần chạy.
    /// </summary>
    public string NextUserName(string prefix)
    {
        int number = Interlocked.Increment(ref userCounter);
        return prefix + "_" + number;
    }

    /// <summary>
    /// Đăng ký một người chơi mới bằng mã mời vừa tạo, trả client đã gắn token.
    /// </summary>
    public async Task<TestPlayer> RegisterPlayerAsync(string prefix)
    {
        string invite = await CreateInviteAsync();
        string userName = NextUserName(prefix);
        HttpClient client = CreateClient();
        AuthResult auth = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register", new
        {
            userName = userName,
            password = "matkhau123",
            inviteCode = invite
        });
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return new TestPlayer { UserId = auth.UserId, UserName = userName, Client = client };
    }
}
