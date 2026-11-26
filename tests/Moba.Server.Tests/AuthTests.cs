using System.Net;
using Moba.Server.Accounts;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

[Collection(ServerCollection.Name)]
public sealed class AuthTests(TestServerFactory factory)
{
    [Fact]
    public async Task DangKy_CoMaMoi_TraTokenVaDangNhapDuoc()
    {
        string invite = await factory.CreateInviteAsync();
        string userName = factory.NextUserName("dangky");
        HttpClient client = factory.CreateClient();

        AuthResult registered = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register",
            new { userName = userName, password = "matkhau123", inviteCode = invite.ToLowerInvariant() });
        AuthResult loggedIn = await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/login",
            new { userName = userName.ToUpperInvariant(), password = "matkhau123" });

        Assert.False(string.IsNullOrEmpty(registered.AccessToken));
        Assert.Equal(registered.UserId, loggedIn.UserId);
    }

    [Fact]
    public async Task DangKy_MaMoiDaDung_BiTuChoi()
    {
        string invite = await factory.CreateInviteAsync();
        HttpClient client = factory.CreateClient();
        await ApiClient.PostAsync<AuthResult>(client, "/api/v1/auth/register",
            new { userName = factory.NextUserName("motlan"), password = "matkhau123", inviteCode = invite });

        ApiError error = await ApiClient.PostExpectErrorAsync(client, "/api/v1/auth/register",
            new { userName = factory.NextUserName("hailan"), password = "matkhau123", inviteCode = invite });

        Assert.Equal(HttpStatusCode.BadRequest, error.Status);
        Assert.Equal("AUTH_INVITE_INVALID", error.Code);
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
    [InlineData("hople", "ngan")]
    public async Task DangKy_SaiQuyTac_TraValidationFailed(string userName, string password)
    {
        string invite = await factory.CreateInviteAsync();

        ApiError error = await ApiClient.PostExpectErrorAsync(factory.CreateClient(), "/api/v1/auth/register",
            new { userName = userName, password = password, inviteCode = invite });

        Assert.Equal(HttpStatusCode.BadRequest, error.Status);
        Assert.Equal("VALIDATION_FAILED", error.Code);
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
