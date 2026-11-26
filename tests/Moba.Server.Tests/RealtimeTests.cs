using System.Net;
using System.Net.WebSockets;
using Microsoft.AspNetCore.TestHost;
using Moba.Protocol;
using Moba.Server.Realtime;
using Moba.Server.Tests.Support;

namespace Moba.Server.Tests;

[Collection(ServerCollection.Name)]
public sealed class RealtimeTests(TestServerFactory factory)
{
    [Fact]
    public async Task Ping_CoVe_ServerTraPongCungSoThuTu()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("ping");
        await using SocketClient socket = await SocketClient.ConnectAsync(factory, player);

        PingMessage ping = new PingMessage { Sequence = 42, ClientTimeMs = 123456 };
        await socket.SendAsync(ping.ToBytes());
        PacketReader reader = await socket.WaitForAsync(MessageType.Pong);
        PongMessage pong = PongMessage.ReadBody(reader);

        Assert.Equal(42u, pong.Sequence);
        Assert.Equal(123456, pong.ClientTimeMs);
        Assert.True(pong.ServerTimeMs > 0);
    }

    [Fact]
    public async Task KhongCoVe_KhongMoDuocKetNoi()
    {
        WebSocketClient client = factory.Server.CreateWebSocketClient();

        await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None));
    }

    [Fact]
    public async Task Ve_ChiDungDuocMotLan()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("ticket");
        RealtimeTicket ticket = await ApiClient.PostAsync<RealtimeTicket>(player.Client, "/api/v1/auth/realtime-ticket", null);
        Uri uri = new Uri("ws://localhost/ws?ticket=" + ticket.Ticket);

        WebSocket first = await factory.Server.CreateWebSocketClient().ConnectAsync(uri, CancellationToken.None);
        first.Dispose();

        await Assert.ThrowsAnyAsync<Exception>(() => factory.Server.CreateWebSocketClient().ConnectAsync(uri, CancellationToken.None));
    }

    [Fact]
    public async Task GoiSaiLoai_ServerDongKetNoiVoiLoiGiaoThuc()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("badpacket");
        await using SocketClient socket = await SocketClient.ConnectAsync(factory, player);

        await socket.SendAsync(new byte[] { 250 });
        byte[] buffer = new byte[256];
        using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        WebSocketReceiveResult result = await socket.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);

        Assert.Equal(WebSocketMessageType.Close, result.MessageType);
        Assert.Equal(WebSocketCloseStatus.ProtocolError, result.CloseStatus);
    }

    [Fact]
    public async Task YeuCauHttpThuong_Tra400()
    {
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/ws");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DangNhapNoiKhac_KetNoiCuNhanSessionReplaced()
    {
        TestPlayer player = await factory.RegisterPlayerAsync("replace");
        await using SocketClient oldSocket = await SocketClient.ConnectAsync(factory, player);
        await using SocketClient newSocket = await SocketClient.ConnectAsync(factory, player);

        PacketReader reader = await oldSocket.WaitForAsync(MessageType.SessionReplaced);

        Assert.Equal(0, reader.Remaining);
    }
}
