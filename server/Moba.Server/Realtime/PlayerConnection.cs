using System.Diagnostics;
using System.Net.WebSockets;
using System.Threading.Channels;

namespace Moba.Server.Realtime;

/// <summary>
/// Một kết nối WebSocket đang mở của người chơi. WebSocket không cho hai lần gửi chạy song song,
/// nên mọi lần gửi đi qua một khóa riêng của kết nối.
/// Hỗ trợ PooledPacketBuffer (ArrayPool 0-GC) và giả lập độ trễ + jitter (SimulatedLatencyMs ± SimulatedJitterMs)
/// giữ nguyên thứ tự gói đơn điệu để kiểm chứng mạng Internet thật [STEP-06B].
/// </summary>
public sealed class PlayerConnection
{
    private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
    private readonly Channel<DelayedPacket>? delayed;
    private readonly int simulatedLatencyMs;
    private readonly int simulatedJitterMs;
    private long lastScheduledDueAt;

    public PlayerConnection(Guid userId, string userName, WebSocket socket, int simulatedLatencyMs, int simulatedJitterMs = 0)
    {
        UserId = userId;
        UserName = userName;
        Socket = socket;
        this.simulatedLatencyMs = Math.Max(0, simulatedLatencyMs);
        this.simulatedJitterMs = Math.Max(0, simulatedJitterMs);
        if (this.simulatedLatencyMs > 0 || this.simulatedJitterMs > 0)
        {
            delayed = Channel.CreateUnbounded<DelayedPacket>(new UnboundedChannelOptions { SingleReader = true });
            _ = PumpDelayedAsync();
        }
    }

    public Guid UserId { get; }

    public string UserName { get; }

    public WebSocket Socket { get; }

    public Task SendAsync(byte[] payload, CancellationToken ct)
    {
        if (delayed != null)
        {
            long dueAt = ComputeMonotonicDueAt();
            delayed.Writer.TryWrite(new DelayedPacket { DueAt = dueAt, Payload = payload });
            return Task.CompletedTask;
        }
        return SendNowAsync(new ReadOnlyMemory<byte>(payload), null, ct);
    }

    /// <summary>
    /// Zero-GC pooled send: retains a reference on <paramref name="pooled"/> until the socket send (or delayed queue) finishes.
    /// </summary>
    public Task SendPooledAsync(PooledPacketBuffer pooled, CancellationToken ct)
    {
        if (!pooled.TryAddRef())
        {
            return Task.CompletedTask;
        }
        if (delayed != null)
        {
            long dueAt = ComputeMonotonicDueAt();
            if (!delayed.Writer.TryWrite(new DelayedPacket { DueAt = dueAt, Pooled = pooled }))
            {
                pooled.Release();
            }
            return Task.CompletedTask;
        }
        return SendNowAsync(pooled.Memory, pooled, ct);
    }

    private long ComputeMonotonicDueAt()
    {
        int offsetMs = simulatedLatencyMs;
        if (simulatedJitterMs > 0)
        {
            offsetMs += Random.Shared.Next(-simulatedJitterMs, simulatedJitterMs + 1);
            if (offsetMs < 0) offsetMs = 0;
        }
        long target = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * (offsetMs / 1000.0));
        // Keep WebSocket TCP delivery strictly in-order even under positive/negative jitter
        while (true)
        {
            long prev = Volatile.Read(ref lastScheduledDueAt);
            long mono = target > prev ? target : prev;
            if (Interlocked.CompareExchange(ref lastScheduledDueAt, mono, prev) == prev)
            {
                return mono;
            }
        }
    }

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

    private async Task SendNowAsync(ReadOnlyMemory<byte> memory, PooledPacketBuffer? pooled, CancellationToken ct)
    {
        try
        {
            await sendLock.WaitAsync(ct);
            try
            {
                if (Socket.State == WebSocketState.Open && memory.Length > 0)
                {
                    await Socket.SendAsync(memory, WebSocketMessageType.Binary, true, ct);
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
        finally
        {
            pooled?.Release();
        }
    }

    private async Task PumpDelayedAsync()
    {
        ChannelReader<DelayedPacket> reader = delayed!.Reader;
        try
        {
            while (await reader.WaitToReadAsync())
            {
                while (reader.TryRead(out DelayedPacket packet))
                {
                    try
                    {
                        long waitTicks = packet.DueAt - Stopwatch.GetTimestamp();
                        if (waitTicks > 0)
                        {
                            double waitMs = waitTicks * 1000.0 / Stopwatch.Frequency;
                            if (waitMs >= 1.0)
                            {
                                await Task.Delay(TimeSpan.FromMilliseconds(waitMs));
                            }
                        }
                        if (Socket.State != WebSocketState.Open)
                        {
                            packet.Pooled?.Release();
                            continue;
                        }
                        if (packet.Pooled != null)
                        {
                            await SendNowAsync(packet.Pooled.Memory, packet.Pooled, CancellationToken.None);
                        }
                        else if (packet.Payload != null)
                        {
                            await SendNowAsync(new ReadOnlyMemory<byte>(packet.Payload), null, CancellationToken.None);
                        }
                    }
                    catch
                    {
                        packet.Pooled?.Release();
                    }
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // Socket đã được giải phóng khi kết nối đóng.
        }
        finally
        {
            // Drain any unread pooled packets on close so ArrayPool buffers never leak
            while (reader.TryRead(out DelayedPacket leftover))
            {
                leftover.Pooled?.Release();
            }
        }
    }

    private struct DelayedPacket
    {
        public long DueAt;
        public byte[]? Payload;
        public PooledPacketBuffer? Pooled;
    }
}
