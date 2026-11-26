using System.Net;
using System.Net.Http.Json;
using Moba.Protocol;
using Moba.Simulation;
using Moba.Server.Chat;
using Moba.Server.Rooms;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

/// <summary>
/// Luồng sảnh và phòng qua REST thật, kiểm tra cả tín hiệu đẩy xuống qua WebSocket.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class RoomFlowTests(TestServerFactory factory)
{
    [Fact]
    public async Task TaoPhong_NguoiOSanhNhanTinHieuVaThayPhongTrongDanhSach()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        TestPlayer watcher = await factory.RegisterPlayerAsync("watch");
        await using SocketClient watcherSocket = await SocketClient.ConnectAsync(factory, watcher);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { name = "Solo mid" });
        await watcherSocket.WaitForAsync(MessageType.RoomListChanged);
        List<RoomSummaryResponse> open = await ApiClient.GetAsync<List<RoomSummaryResponse>>(watcher.Client, "/api/v1/rooms");

        Assert.Contains(open, item => item.Code == room.Code && item.HostName == host.UserName);

        HttpResponseMessage left = await host.Client.PostAsync("/api/v1/rooms/" + room.Code + "/leave", null);
        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
    }

    [Fact]
    public async Task VaoPhongBangMa_ChonTuong_SanSang_ChuPhongNhanTinHieuVaPhongDemNguoc()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        TestPlayer guest = await factory.RegisterPlayerAsync("guest");
        await using SocketClient hostSocket = await SocketClient.ConnectAsync(factory, host);
        await using SocketClient guestSocket = await SocketClient.ConnectAsync(factory, guest);

        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/" + room.Code + "/join", null);
        await hostSocket.WaitForAsync(MessageType.RoomChanged);

        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms/" + room.Code + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/" + room.Code + "/pick", new { champion = "LEE_SIN" });
        await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms/" + room.Code + "/ready", new { ready = true });
        RoomDetailResponse counting = await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/" + room.Code + "/ready", new { ready = true });

        Assert.Equal("COUNTDOWN", counting.State);
        RoomDetailResponse mine = await ApiClient.GetAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/mine");
        Assert.Equal(room.Code, mine.Code);
    }

    [Fact]
    public async Task DatTrangNgoc_HopLeThiNhan200_SaiLuatThiBi400()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });
        RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Sorcery);

        RoomDetailResponse saved = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms/" + room.Code + "/runes",
            new { primaryTree = page.PrimaryTree, secondaryTree = page.SecondaryTree, runes = page.Runes, shards = page.Shards });
        Assert.Equal(room.Code, saved.Code);

        HttpResponseMessage bad = await host.Client.PostAsJsonAsync("/api/v1/rooms/" + room.Code + "/runes",
            new { primaryTree = page.PrimaryTree, secondaryTree = page.PrimaryTree, runes = page.Runes });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task PhongRiengTu_NguoiNgoaiXemChiTiet_Bi403()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        TestPlayer outsider = await factory.RegisterPlayerAsync("outsider");
        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });

        HttpResponseMessage response = await outsider.Client.GetAsync("/api/v1/rooms/" + room.Code);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChatPhong_CaHaiNguoiNhanQuaWebSocket_LichSuCoTin()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        TestPlayer guest = await factory.RegisterPlayerAsync("guest");
        await using SocketClient guestSocket = await SocketClient.ConnectAsync(factory, guest);
        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/" + room.Code + "/join", null);

        await ApiClient.PostAsync<ChatEntryResponse>(host.Client, "/api/v1/rooms/mine/chat", new { text = "  Chào bạn, solo không?  " });
        PacketReader reader = await guestSocket.WaitForAsync(MessageType.ChatMessage);
        ChatMessage message = ChatMessage.ReadBody(reader);
        List<ChatEntryResponse> history = await ApiClient.GetAsync<List<ChatEntryResponse>>(guest.Client, "/api/v1/rooms/mine/chat");

        Assert.Equal(ChatChannel.Room, message.Channel);
        Assert.Equal(host.UserName, message.SenderName);
        Assert.Equal("Chào bạn, solo không?", message.Text);
        Assert.Single(history);
    }

    [Fact]
    public async Task ChatSanh_GuiHaiTinLienTiep_TinThuHaiBiChan()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("spam");
        await ApiClient.PostAsync<ChatEntryResponse>(player.Client, "/api/v1/lobby/chat", new { text = "Xin chào" });

        ApiError error = await ApiClient.PostExpectErrorAsync(player.Client, "/api/v1/lobby/chat", new { text = "Xin chào lần nữa" });

        Assert.Equal(HttpStatusCode.TooManyRequests, error.Status);
        Assert.Equal("CHAT_RATE_LIMITED", error.Code);
    }

    [Fact]
    public async Task MatKetNoiKhiChuaVaoTran_RoiPhong()
    {
        TestPlayer host = await factory.RegisterPlayerAsync("host");
        TestPlayer guest = await factory.RegisterPlayerAsync("guest");
        await using SocketClient hostSocket = await SocketClient.ConnectAsync(factory, host);
        RoomDetailResponse room = await ApiClient.PostAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms", new { isPrivate = true });

        SocketClient guestSocket = await SocketClient.ConnectAsync(factory, guest);
        await ApiClient.PostAsync<RoomDetailResponse>(guest.Client, "/api/v1/rooms/" + room.Code + "/join", null);
        await hostSocket.WaitForAsync(MessageType.RoomChanged);
        await guestSocket.DisposeAsync();
        await hostSocket.WaitForAsync(MessageType.RoomChanged);

        RoomDetailResponse after = await ApiClient.GetAsync<RoomDetailResponse>(host.Client, "/api/v1/rooms/" + room.Code);
        Assert.Single(after.Players);
        Assert.Equal("WAITING", after.State);
    }
}
