using System.Net.WebSockets;
using Moba.Protocol;
using Moba.Server.Rooms;

namespace Moba.Server.Realtime;

/// <summary>
/// Sổ kết nối đang mở, mỗi tài khoản một kết nối. Gửi tin cho một người, một nhóm hoặc tất cả.
/// Các lần gửi chạy nền (không chờ) để thao tác phòng không bị chậm bởi người chơi mạng yếu.
/// </summary>
public sealed class ConnectionHub(ILogger<ConnectionHub> logger) : IRoomNotifier
{
    private readonly object gate = new object();
    private readonly Dictionary<Guid, PlayerConnection> connections = new Dictionary<Guid, PlayerConnection>();

    /// <summary>
    /// Ghi nhận kết nối mới. Nếu tài khoản đã có kết nối khác thì báo cho kết nối cũ và đóng nó.
    /// </summary>
    public void Register(PlayerConnection connection)
    {
        PlayerConnection? previous = null;
        lock (gate)
        {
            if (connections.TryGetValue(connection.UserId, out PlayerConnection? existing))
            {
                previous = existing;
            }
            connections[connection.UserId] = connection;
        }

        if (previous != null)
        {
            _ = ReplaceAsync(previous);
        }
    }

    /// <summary>
    /// Bỏ kết nối khỏi sổ. Trả true nếu đó đúng là kết nối hiện tại của tài khoản
    /// (false khi nó đã bị kết nối mới thay chỗ).
    /// </summary>
    public bool Unregister(PlayerConnection connection)
    {
        lock (gate)
        {
            if (connections.TryGetValue(connection.UserId, out PlayerConnection? current) && current == connection)
            {
                connections.Remove(connection.UserId);
                return true;
            }
            return false;
        }
    }

    public bool IsOnline(Guid userId)
    {
        lock (gate)
        {
            return connections.ContainsKey(userId);
        }
    }

    public void SendTo(List<Guid> userIds, byte[] payload)
    {
        List<PlayerConnection> targets = new List<PlayerConnection>(userIds.Count);
        lock (gate)
        {
            foreach (Guid userId in userIds)
            {
                if (connections.TryGetValue(userId, out PlayerConnection? connection))
                {
                    targets.Add(connection);
                }
            }
        }
        SendInBackground(targets, payload);
    }

    /// <summary>
    /// Zero-GC pooled broadcast [STEP-06B]: transfers ownership of caller's initial ref to ConnectionHub,
    /// retaining one ref per target connection and releasing back to ArrayPool only after all sends complete.
    /// </summary>
    public void SendPooledTo(List<Guid> userIds, PooledPacketBuffer packet)
    {
        try
        {
            lock (gate)
            {
                for (int i = 0; i < userIds.Count; i++)
                {
                    if (connections.TryGetValue(userIds[i], out PlayerConnection? connection))
                    {
                        _ = SendPooledSafelyAsync(connection, packet);
                    }
                }
            }
        }
        finally
        {
            packet.Release();
        }
    }

    private async Task SendPooledSafelyAsync(PlayerConnection target, PooledPacketBuffer packet)
    {
        try
        {
            await target.SendPooledAsync(packet, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogDebug("Không gửi được gói pooled tới {UserId}: {Reason}", target.UserId, exception.Message);
        }
    }

    public void SendToAll(byte[] payload)
    {
        List<PlayerConnection> targets;
        lock (gate)
        {
            targets = new List<PlayerConnection>(connections.Values);
        }
        SendInBackground(targets, payload);
    }

    public void RoomListChanged()
    {
        SendToAll(SignalMessage.ToBytes(MessageType.RoomListChanged));
    }

    public void RoomChanged(List<Guid> userIds)
    {
        SendTo(userIds, SignalMessage.ToBytes(MessageType.RoomChanged));
    }

    private void SendInBackground(List<PlayerConnection> targets, byte[] payload)
    {
        foreach (PlayerConnection target in targets)
        {
            _ = SendSafelyAsync(target, payload);
        }
    }

    private async Task SendSafelyAsync(PlayerConnection target, byte[] payload)
    {
        try
        {
            await target.SendAsync(payload, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogDebug("Không gửi được tới {UserId}: {Reason}", target.UserId, exception.Message);
        }
    }

    private async Task ReplaceAsync(PlayerConnection previous)
    {
        try
        {
            await previous.SendAsync(SignalMessage.ToBytes(MessageType.SessionReplaced), CancellationToken.None);
            await previous.CloseAsync(WebSocketCloseStatus.PolicyViolation, "Tài khoản đăng nhập ở nơi khác.", CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogDebug("Không đóng được kết nối cũ của {UserId}: {Reason}", previous.UserId, exception.Message);
        }
    }
}
