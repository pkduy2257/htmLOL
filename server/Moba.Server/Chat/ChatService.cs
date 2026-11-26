using System.Text;
using Moba.Protocol;
using Moba.Server.Accounts;
using Moba.Server.Errors;
using Moba.Server.Realtime;
using Moba.Server.Rooms;

namespace Moba.Server.Chat;

/// <summary>
/// Chat kênh sảnh và kênh phòng. Không lưu cơ sở dữ liệu: mỗi kênh giữ 50 tin gần nhất trong bộ nhớ.
/// Mỗi người gửi tối đa 1 tin mỗi giây.
/// </summary>
public sealed class ChatService(ConnectionHub hub, RoomService roomService, TimeProvider time)
{
    public const int HistoryLimit = 50;
    public static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    private readonly object gate = new object();
    private readonly List<ChatEntryResponse> lobbyHistory = new List<ChatEntryResponse>();
    private readonly Dictionary<string, List<ChatEntryResponse>> roomHistories = new Dictionary<string, List<ChatEntryResponse>>();
    private readonly Dictionary<Guid, DateTimeOffset> lastSentByUser = new Dictionary<Guid, DateTimeOffset>();

    /// <summary>
    /// Lỗi: CHAT_INVALID (rỗng hoặc dài quá 200 ký tự), CHAT_RATE_LIMITED, ROOM_NOT_MEMBER (chat kênh phòng khi không ở phòng nào).
    /// </summary>
    public ChatEntryResponse SendToLobby(CurrentPlayer player, string text)
    {
        string clean = Sanitize(text);
        ChatEntryResponse entry;
        lock (gate)
        {
            DateTimeOffset now = EnsureNotRateLimited(player.UserId);
            entry = new ChatEntryResponse { Channel = "LOBBY", SenderName = player.UserName, Text = clean, SentAt = now };
            Append(lobbyHistory, entry);
        }

        hub.SendToAll(ToPacket(ChatChannel.Lobby, entry));
        return entry;
    }

    public ChatEntryResponse SendToRoom(CurrentPlayer player, string text)
    {
        string clean = Sanitize(text);
        string? roomCode = roomService.FindRoomCodeOf(player.UserId);
        if (roomCode == null)
        {
            throw new GameException(StatusCodes.Status403Forbidden, ErrorCode.ROOM_NOT_MEMBER, "Bạn chưa ở trong phòng nào.");
        }

        ChatEntryResponse entry;
        lock (gate)
        {
            DateTimeOffset now = EnsureNotRateLimited(player.UserId);
            entry = new ChatEntryResponse { Channel = "ROOM", SenderName = player.UserName, Text = clean, SentAt = now };

            List<ChatEntryResponse>? history;
            if (!roomHistories.TryGetValue(roomCode, out history))
            {
                history = new List<ChatEntryResponse>();
                roomHistories[roomCode] = history;
            }
            Append(history, entry);
        }

        hub.SendTo(roomService.MembersOf(roomCode), ToPacket(ChatChannel.Room, entry));
        return entry;
    }

    public List<ChatEntryResponse> LobbyHistory()
    {
        lock (gate)
        {
            return new List<ChatEntryResponse>(lobbyHistory);
        }
    }

    /// <summary>
    /// Lịch sử chat của phòng người chơi đang ở; không ở phòng nào thì trả danh sách rỗng.
    /// </summary>
    public List<ChatEntryResponse> RoomHistory(CurrentPlayer player)
    {
        string? roomCode = roomService.FindRoomCodeOf(player.UserId);
        if (roomCode == null)
        {
            return new List<ChatEntryResponse>();
        }

        lock (gate)
        {
            List<ChatEntryResponse>? history;
            if (roomHistories.TryGetValue(roomCode, out history))
            {
                return new List<ChatEntryResponse>(history);
            }
            return new List<ChatEntryResponse>();
        }
    }

    /// <summary>
    /// Bỏ lịch sử của các phòng đã đóng, gọi định kỳ cùng lúc với dọn phòng.
    /// </summary>
    public void PruneClosedRooms()
    {
        lock (gate)
        {
            List<string> closed = new List<string>();
            foreach (string code in roomHistories.Keys)
            {
                if (roomService.MembersOf(code).Count == 0)
                {
                    closed.Add(code);
                }
            }
            foreach (string code in closed)
            {
                roomHistories.Remove(code);
            }
        }
    }

    /// <summary>
    /// Bỏ ký tự điều khiển và khoảng trắng hai đầu, rồi kiểm tra độ dài.
    /// </summary>
    public static string Sanitize(string text)
    {
        StringBuilder builder = new StringBuilder();
        foreach (char character in text)
        {
            if (!char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        string clean = builder.ToString().Trim();
        if (clean.Length == 0 || clean.Length > PacketLimits.MaxChatCharacters)
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.CHAT_INVALID, "Tin nhắn phải có từ 1 đến " + PacketLimits.MaxChatCharacters + " ký tự.");
        }
        return clean;
    }

    private DateTimeOffset EnsureNotRateLimited(Guid userId)
    {
        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset lastSent;
        if (lastSentByUser.TryGetValue(userId, out lastSent) && now - lastSent < MinInterval)
        {
            throw new GameException(StatusCodes.Status429TooManyRequests, ErrorCode.CHAT_RATE_LIMITED, "Bạn gửi tin quá nhanh, chờ một chút.");
        }
        lastSentByUser[userId] = now;
        return now;
    }

    private static void Append(List<ChatEntryResponse> history, ChatEntryResponse entry)
    {
        history.Add(entry);
        if (history.Count > HistoryLimit)
        {
            history.RemoveAt(0);
        }
    }

    private static byte[] ToPacket(ChatChannel channel, ChatEntryResponse entry)
    {
        ChatMessage message = new ChatMessage
        {
            Channel = channel,
            SenderName = entry.SenderName,
            Text = entry.Text,
            SentAtMs = entry.SentAt.ToUnixTimeMilliseconds()
        };
        return message.ToBytes();
    }
}
