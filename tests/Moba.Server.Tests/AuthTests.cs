using System.Net;
using System.Net.Http.Json;
using Moba.Server.Accounts;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

[Collection(ServerCollection.Name)]
public sealed class AuthTests(TestServerFactory factory)
{
    [Fact]
    public async Task DangKy_KhongCanMaMoi_TraTokenVaDangNhapDuoc()
    {
        string userName = factory.NextUserName("dangky");
        HttpClient client = factory.CreateClient();

        AuthResult registered = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register",
            new { userName = userName, password = "matkhau123" });
        AuthResult loggedIn = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/login",
            new { userName = userName.ToUpperInvariant(), password = "matkhau123" });

        Assert.False(string.IsNullOrEmpty(registered.AccessToken));
        Assert.Equal(registered.UserId, loggedIn.UserId);
    }

    [Fact]
    public async Task DangKy_NhieuTaiKhoanTuDo_KhongCanMaMoi()
    {
        HttpClient client = factory.CreateClient();
        AuthResult first = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register",
            new { userName = factory.NextUserName("tudoa"), password = "matkhau123" });
        AuthResult second = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register",
            new { userName = factory.NextUserName("tudob"), password = "matkhau123", inviteCode = "" });

        Assert.False(string.IsNullOrEmpty(first.AccessToken));
        Assert.False(string.IsNullOrEmpty(second.AccessToken));
        Assert.NotEqual(first.UserId, second.UserId);
    }

    [Fact]
    public async Task DangKy_TrungTen_BiTuChoi()
    {
        TestPlayer existing = await factory.RegisterPlayerAsync("trungten");
        string invite = await factory.CreateInviteAsync();

        ApiError error = await ApiClient.PostExpectErrorAsync(factory.CreateClient(), "/api/v1/auth/register",
            new { userName = existing.UserName.ToLowerInvariant(), password = "matkhau123", inviteCode = invite });

        Assert.Equal(HttpStatusCode.Conflict, error.Status);
        Assert.Equal("AUTH_USERNAME_TAKEN", error.Code);
    }

    [Theory]
    [InlineData("ab", "matkhau123")]
    [InlineData("co dau cach", "matkhau123")]
    [InlineData("hople", "ngan1")]
    [InlineData("hople", "chicochuoi")]
    [InlineData("hople", "12345678")]
    [InlineData("trungmk1", "trungmk1")]
    public async Task DangKy_SaiQuyTac_TraValidationFailed(string userName, string password)
    {
        ApiError error = await ApiClient.PostExpectErrorAsync(factory.CreateClient(), "/api/v1/auth/register",
            new { userName = userName, password = password });

        Assert.Equal(HttpStatusCode.BadRequest, error.Status);
        Assert.Equal("VALIDATION_FAILED", error.Code);
    }

    [Fact]
    public async Task DangNhap_SaiMatKhauQua5Lan_BiKhoaTam429()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("lockout");
        HttpClient client = factory.CreateClient();

        for (int i = 0; i < 4; i++)
        {
            ApiError err = await ApiClient.PostExpectErrorAsync(client, "/api/v1/auth/login",
                new { userName = player.UserName, password = "sai_mat_khau_1" });
            Assert.Equal(HttpStatusCode.Unauthorized, err.Status);
            Assert.Equal("AUTH_INVALID_CREDENTIALS", err.Code);
        }

        ApiError locked = await ApiClient.PostExpectErrorAsync(client, "/api/v1/auth/login",
            new { userName = player.UserName, password = "sai_mat_khau_1" });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.Status);
        Assert.Equal("AUTH_TOO_MANY_ATTEMPTS", locked.Code);
    }

    [Fact]
    public async Task DangNhap_CoHeaderBaoMatVaKhongCache()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("sec_hdr");
        HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userName = player.UserName, password = "matkhau123" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty);
        Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out IEnumerable<string>? nosniff));
        Assert.Contains("nosniff", nosniff);
    }

    [Fact]
    public async Task DangNhap_SaiMatKhau_Tra401()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("saimk");

        ApiError error = await ApiClient.PostExpectErrorAsync(factory.CreateClient(), "/api/v1/auth/login",
            new { userName = player.UserName, password = "sai_mat_khau" });

        Assert.Equal(HttpStatusCode.Unauthorized, error.Status);
        Assert.Equal("AUTH_INVALID_CREDENTIALS", error.Code);
    }

    [Fact]
    public async Task ApiPhong_KhongCoToken_Tra401()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync("/api/v1/rooms");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
