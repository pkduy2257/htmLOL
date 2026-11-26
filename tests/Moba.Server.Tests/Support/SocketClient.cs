using System.Net.Http.Json;
using System.Net.WebSockets;
using Microsoft.AspNetCore.TestHost;
using Moba.Protocol;
using Moba.Server.Realtime;

namespace Moba.Server.Tests.Support;

/// <summary>
/// WebSocket của một người chơi trong test: lấy vé, mở kết nối, đọc gói tới khi gặp loại mong đợi.
/// </summary>
public sealed class SocketClient : IAsyncDisposable
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(10);

    private readonly WebSocket socket;

    private SocketClient(WebSocket socket)
    {
        this.socket = socket;
    }

    public WebSocket Socket
    {
        get { return socket; }
    }

    public static async Task<SocketClient> ConnectAsync(TestServerFactory factory, TestPlayer player)
    {
        RealtimeTicket ticket = await ApiClient.PostAsync<RealtimeTicket>(player.Client, "/api/v1/auth/realtime-ticket", null);
        WebSocketClient client = factory.Server.CreateWebSocketClient();
        Uri uri = new Uri("ws://localhost/ws?ticket=" + ticket.Ticket);
        WebSocket socket = await client.ConnectAsync(uri, CancellationToken.None);
        return new SocketClient(socket);
    }

    public Task SendAsync(byte[] payload)
    {
        return socket.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Binary, true, CancellationToken.None);
    }

    /// <summary>
    /// Đọc gói tin cho tới khi gặp loại mong đợi (bỏ qua các loại khác), quá 10 giây thì báo lỗi.
    /// Trả về bộ đọc đã đứng sau byte loại gói.
    /// </summary>
    public async Task<PacketReader> WaitForAsync(MessageType expected)
    {
        using CancellationTokenSource timeout = new CancellationTokenSource(ReceiveTimeout);
        byte[] buffer = new byte[PacketLimits.MaxMessageBytes];
        while (true)
        {
            // Gói trạng thái trận có thể lớn hơn một khung WebSocket: gom đủ các khung rồi mới đọc.
            using MemoryStream message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    throw new InvalidOperationException("Kết nối bị đóng khi đang chờ " + expected + ".");
                }
                message.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            byte[] copy = message.ToArray();
            PacketReader reader = new PacketReader(copy, 0, copy.Length);
            MessageType type = reader.ReadMessageType();
            if (type == expected)
            {
                return reader;
            }
        }
    }

    /// <summary>
    /// Chỉ gửi khung đóng, không chờ server trả lời: WebSocket của TestHost báo lỗi khi server đóng trước.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Xong test.", CancellationToken.None);
            }
        }
        catch (IOException)
        {
            // Server đã đóng phía bên kia.
        }
        catch (ObjectDisposedException)
        {
            // Socket đã được TestHost giải phóng.
        }
        socket.Dispose();
    }
}
