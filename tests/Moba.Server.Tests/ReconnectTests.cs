using Moba.Protocol;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;
using Moba.Simulation;

namespace Moba.Server.Tests;

/// <summary>
/// Rớt mạng giữa trận: kết nối lại trong thời gian giữ chỗ thì vào lại đúng trận; quá hạn thì xử thua.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class ReconnectTests(TestServerFactory factory)
{
    private async Task<(TestPlayer Host, TestPlayer Guest, SocketClient HostSocket, SocketClient GuestSocket)> StartMatchAsync()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("recoA");
        TestPlayer guest = await factory.RegisterPlayerAsync("recoB");
        SocketClient hostSocket = await SocketClient.ConnectAsync(factory, host);
        SocketClient guestSocket = await SocketClient.ConnectAsync(factory, guest);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });
        string basePath = "/api/v1/rooms/" + room.Code;
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/join", null);
        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, basePath + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, basePath + "/ready", new { ready = true });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, basePath + "/ready", new { ready = true });

        await hostSocket.WaitForAsync(MessageType.MatchStarted);
        await guestSocket.WaitForAsync(MessageType.MatchStarted);
        return (host, guest, hostSocket, guestSocket);
    }

    [Fact]
    public async Task RotMangRoiKetNoiLaiTrongHan_NhanLaiThongTinTranVaVanDangDau()
    {
        (TestPlayer host, TestPlayer guest, SocketClient hostSocket, SocketClient guestSocket) = await StartMatchAsync();
        await using SocketClient hostKeep = hostSocket;

        await guestSocket.DisposeAsync();
        await using SocketClient reconnected = await SocketClient.ConnectAsync(factory, guest);

        MatchStartedMessage again = MatchStartedMessage.ReadBody(await reconnected.WaitForAsync(MessageType.MatchStarted));
        Assert.Equal((byte)Team.Red, again.MyTeam);
        await reconnected.WaitForAsync(MessageType.MatchSnapshot);

        // Chờ quá thời gian giữ chỗ (2 giây trong test): đã kết nối lại nên trận vẫn tiếp tục.
        await Task.Delay(TimeSpan.FromSeconds(3));
        RoomDetailResponse mine = await ApiClient.GetAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/mine");
        Assert.Equal("IN_GAME", mine.State);
    }

    [Fact]
    public async Task RotMangQuaHanGiuCho_XuThua()
    {
        (TestPlayer host, TestPlayer guest, SocketClient hostSocket, SocketClient guestSocket) = await StartMatchAsync();
        await using SocketClient hostKeep = hostSocket;

        await guestSocket.DisposeAsync();

        MatchEndedMessage ended = MatchEndedMessage.ReadBody(await hostSocket.WaitForAsync(MessageType.MatchEnded));
        Assert.Equal((byte)Team.Blue, ended.WinnerTeam);
        Assert.Equal((byte)MatchEndReason.Disconnect, ended.Reason);
    }
}
