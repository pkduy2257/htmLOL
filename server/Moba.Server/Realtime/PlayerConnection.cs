using System.Diagnostics;
using System.Net.WebSockets;
using System.Threading.Channels;

namespace Moba.Server.Realtime;

/// <summary>
/// Một kết nối WebSocket đang mở của người chơi. WebSocket không cho hai lần gửi chạy song song,
/// nên mọi lần gửi đi qua một khóa riêng của kết nối.
/// Khi bật giả lập độ trễ (chỉ dùng trên máy dev), gói tin được xếp hàng và gửi trễ đúng số mili giây cấu hình,
/// giữ nguyên thứ tự, để thử cảm giác chơi ở ping cao mà không cần mạng thật.
/// </summary>
public sealed class PlayerConnection
{
    private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
    private readonly Channel<DelayedPacket>? delayed;
    private readonly int simulatedLatencyMs;

    public PlayerConnection(Guid userId, string userName, WebSocket socket, int simulatedLatencyMs)
    {
        UserId = userId;
        UserName = userName;
        Socket = socket;
        this.simulatedLatencyMs = simulatedLatencyMs;
        if (simulatedLatencyMs > 0)
        {
            delayed = Channel.CreateUnbounded<DelayedPacket>(new UnboundedChannelOptions { SingleReader = true });
            _ = PumpDelayedAsync();
        }
    }

    public Guid UserId { get; }

    public string UserName { get; }

    public WebSocket Socket { get; }

    /// <summary>
    /// Gửi một gói nhị phân. Kết nối đã đóng hoặc lỗi thì bỏ qua: người chơi sẽ tải lại trạng thái khi kết nối lại.
    /// </summary>
    public Task SendAsync(byte[] payload, CancellationToken ct)
    {
        if (delayed != null)
        {
            long dueAt = Stopwatch.GetTimestamp() + Stopwatch.Frequency * simulatedLatencyMs / 1000;
            delayed.Writer.TryWrite(new DelayedPacket { DueAt = dueAt, Payload = payload });
            return Task.CompletedTask;
        }
        return SendNowAsync(payload, ct);
    }

    /// <summary>
    /// Đóng kết nối với lý do cho client. Dùng khi tài khoản đăng nhập ở nơi khác.
    /// </summary>
    public async Task CloseAsync(WebSocketCloseStatus status, string reason, CancellationToken ct)
    {
        if (delayed != null)
        {
            delayed.Writer.TryComplete();
        }

        await sendLock.WaitAsync(ct);
        try
        {
            if (Socket.State == WebSocketState.Open)
            {
                await Socket.CloseOutputAsync(status, reason, ct);
            }
        }
        catch (WebSocketException)
        {
            // Đã đứt sẵn thì không cần đóng nữa.
        }
        finally
        {
            sendLock.Release();
        }
    }

    private async Task SendNowAsync(byte[] payload, CancellationToken ct)
    {
        await sendLock.WaitAsync(ct);
        try
        {
            if (Socket.State == WebSocketState.Open)
            {
                await Socket.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Binary, true, ct);
            }
        }
        catch (WebSocketException)
        {
            // Kết nối vừa đứt giữa chừng; vòng nhận của kết nối sẽ tự dọn dẹp.
        }
        finally
        {
            sendLock.Release();
        }
    }

    private async Task PumpDelayedAsync()
    {
        ChannelReader<DelayedPacket> reader = delayed!.Reader;
        try
        {
            while (await reader.WaitToReadAsync())
            {
                DelayedPacket packet;
                while (reader.TryRead(out packet!))
                {
                    long waitTicks = packet.DueAt - Stopwatch.GetTimestamp();
                    if (waitTicks > 0)
                    {
                        await Task.Delay(TimeSpan.FromSeconds((double)waitTicks / Stopwatch.Frequency));
                    }
                    if (Socket.State != WebSocketState.Open)
                    {
                        return;
                    }
                    await SendNowAsync(packet.Payload, CancellationToken.None);
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // Socket đã được giải phóng khi kết nối đóng.
        }
    }

    private sealed class DelayedPacket
    {
        public long DueAt { get; set; }

        public byte[] Payload { get; set; } = Array.Empty<byte>();
    }
}
