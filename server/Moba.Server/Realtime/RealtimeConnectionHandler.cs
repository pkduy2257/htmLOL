using System.IO;
using System.Net.WebSockets;
using Moba.Protocol;
using Moba.Server.Accounts;
using Moba.Server.Matches;
using Moba.Server.Rooms;

namespace Moba.Server.Realtime;

/// <summary>
/// Xử lý một kết nối WebSocket của người chơi đã xác thực: ghi vào sổ kết nối, đọc từng gói nhị phân và trả lời.
/// Gói hỏng, gói quá lớn hoặc gói dạng chữ đều làm đóng kết nối, vì client hợp lệ không bao giờ gửi chúng.
/// Kết nối đóng thì người chơi rời phòng đang chờ (nếu có).
/// </summary>
public sealed class RealtimeConnectionHandler(
    ConnectionHub hub,
    RoomService roomService,
    MatchService matchService,
    IConfiguration configuration,
    TimeProvider time,
    ILogger<RealtimeConnectionHandler> logger)
{
    public async Task HandleAsync(WebSocket socket, CurrentPlayer player, CancellationToken ct)
    {
        // Giả lập độ trễ + jitter chỉ để thử trên máy dev (Realtime:SimulatedLatencyMs / SimulatedJitterMs); mặc định 0 là gửi ngay.
        int simulatedLatencyMs = configuration.GetValue("Realtime:SimulatedLatencyMs", 0);
        int simulatedJitterMs = configuration.GetValue("Realtime:SimulatedJitterMs", 0);
        PlayerConnection connection = new PlayerConnection(player.UserId, player.UserName, socket, simulatedLatencyMs, simulatedJitterMs);
        hub.Register(connection);
        // Kết nối lại giữa trận: bỏ đếm giờ giữ chỗ và gửi lại thông tin trận để client dựng lại cảnh đấu.
        matchService.MarkConnected(player.UserId);
        byte[] buffer = new byte[PacketLimits.MaxMessageBytes];

        try
        {
            while (socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await connection.CloseAsync(WebSocketCloseStatus.NormalClosure, "Đóng kết nối.", ct);
                    return;
                }
                if (!result.EndOfMessage)
                {
                    await connection.CloseAsync(WebSocketCloseStatus.MessageTooBig, "Gói tin quá lớn.", ct);
                    return;
                }
                if (result.MessageType != WebSocketMessageType.Binary)
                {
                    await connection.CloseAsync(WebSocketCloseStatus.InvalidMessageType, "Chỉ nhận gói nhị phân.", ct);
                    return;
                }

                byte[]? reply = BuildReply(player, buffer, result.Count);
                if (reply != null)
                {
                    await connection.SendAsync(reply, ct);
                }
            }
        }
        catch (InvalidDataException exception)
        {
            logger.LogWarning("Đóng kết nối của {UserName} vì gói tin không hợp lệ: {Reason}", player.UserName, exception.Message);
            await connection.CloseAsync(WebSocketCloseStatus.ProtocolError, "Gói tin không hợp lệ.", ct);
        }
        catch (WebSocketException exception)
        {
            // Người chơi tắt tab hoặc rớt mạng: không phải lỗi của server.
            logger.LogDebug("Kết nối của {UserName} bị ngắt: {Reason}", player.UserName, exception.Message);
        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("Kết nối của {UserName} bị hủy do yêu cầu kết thúc.", player.UserName);
        }
        finally
        {
            // Kết nối đã bị kết nối mới thay chỗ thì người chơi vẫn đang trực tuyến, không cho rời phòng.
            bool wasCurrent = hub.Unregister(connection);
            if (wasCurrent)
            {
                roomService.HandleDisconnect(player.UserId);
                matchService.MarkDisconnected(player.UserId);
            }
        }
    }

    private byte[]? BuildReply(CurrentPlayer player, byte[] buffer, int count)
    {
        PacketReader reader = new PacketReader(buffer, 0, count);
        MessageType type = reader.ReadMessageType();

        if (type == MessageType.Command)
        {
            CommandMessage command = CommandMessage.ReadBody(reader);
            matchService.Enqueue(player.UserId, command);
            return null;
        }

        if (type == MessageType.Ping)
        {
            PingMessage ping = PingMessage.ReadBody(reader);
            PongMessage pong = new PongMessage
            {
                Sequence = ping.Sequence,
                ClientTimeMs = ping.ClientTimeMs,
                ServerTimeMs = time.GetUtcNow().ToUnixTimeMilliseconds()
            };
            return pong.ToBytes();
        }

        // Các loại còn lại chỉ đi từ server xuống; client gửi lên là sai giao thức.
        throw new InvalidDataException("Server không nhận gói loại " + type + ".");
    }
}
