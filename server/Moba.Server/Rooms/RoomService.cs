using Moba.Server.Accounts;
using Moba.Server.Errors;
using Moba.Simulation;

namespace Moba.Server.Rooms;

/// <summary>
/// Quản lý phòng 1v1 trong bộ nhớ. Mọi thay đổi chạy dưới một khóa duy nhất: số phòng nhỏ, thao tác ngắn,
/// nên một khóa đơn giản và chắc chắn hơn khóa từng phòng. Thông báo cho client gửi sau khi đã nhả khóa.
/// </summary>
public sealed class RoomService(IRoomNotifier notifier, TimeProvider time)
{
    public static readonly TimeSpan CountdownDuration = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan WaitingRoomIdleLimit = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan FailedJoinWindow = TimeSpan.FromMinutes(1);
    public const int MaxFailedJoinsPerWindow = 10;
    public const int MaxRoomNameLength = 32;

    private readonly object gate = new object();
    private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
    private readonly Dictionary<Guid, string> roomCodeByUser = new Dictionary<Guid, string>();
    private readonly Dictionary<Guid, List<DateTimeOffset>> failedJoinsByUser = new Dictionary<Guid, List<DateTimeOffset>>();

    /// <summary>
    /// Tạo phòng và cho người tạo làm chủ phòng.
    /// Lỗi: ROOM_ALREADY_IN_ROOM (đang ở phòng khác), VALIDATION_FAILED (tên quá dài, không bật điều kiện thắng nào).
    /// </summary>
    public RoomDetailResponse Create(CurrentPlayer player, string? name, bool isPrivate, WinConditions winConditions)
    {
        if (!winConditions.HasAny())
        {
            throw Validation("Cần bật ít nhất một điều kiện thắng.");
        }

        string roomName = string.Empty;
        if (name != null)
        {
            roomName = name.Trim();
        }
        if (roomName.Length == 0)
        {
            roomName = "Phòng của " + player.UserName;
        }
        if (roomName.Length > MaxRoomNameLength)
        {
            throw Validation("Tên phòng tối đa " + MaxRoomNameLength + " ký tự.");
        }

        RoomDetailResponse result;
        lock (gate)
        {
            EnsureNotInRoom(player.UserId);

            DateTimeOffset now = time.GetUtcNow();
            Room room = new Room
            {
                Code = GenerateUniqueCode(),
                Name = roomName,
                IsPrivate = isPrivate,
                HostUserId = player.UserId,
                WinConditions = winConditions.Copy(),
                CreatedAt = now,
                LastActivityAt = now
            };
            room.Players.Add(new RoomPlayer { UserId = player.UserId, UserName = player.UserName, JoinedAt = now });

            rooms[room.Code] = room;
            roomCodeByUser[player.UserId] = room.Code;
            result = room.ToDetail();
        }

        if (!isPrivate)
        {
            notifier.RoomListChanged();
        }
        return result;
    }

    /// <summary>
    /// Create a private solo room for 1v1 Bot AI ("BOT") or Practice Tool ("PRACTICE")
    /// so a single player can pick champion/runes/spells and start immediately without a second account.
    /// </summary>
    public RoomDetailResponse CreateSolo(CurrentPlayer player, string mode, string? botChampionName)
    {
        string normalizedMode = (mode ?? "BOT").Trim().ToUpperInvariant();
        bool isPractice = normalizedMode == "PRACTICE";
        bool isBot = normalizedMode == "BOT";
        if (!isPractice && !isBot)
        {
            throw Validation("Chế độ solo không hợp lệ (chỉ hỗ trợ BOT hoặc PRACTICE).");
        }

        ChampionId botChamp = ChampionId.Yasuo;
        if (!string.IsNullOrWhiteSpace(botChampionName))
        {
            ChampionId parsed = ChampionCatalog.FromApiName(botChampionName);
            if (parsed != ChampionId.None && ChampionCatalog.IsPlayable(parsed))
            {
                botChamp = parsed;
            }
        }

        RoomDetailResponse result;
        lock (gate)
        {
            EnsureNotInRoom(player.UserId);

            DateTimeOffset now = time.GetUtcNow();
            Room room = new Room
            {
                Code = GenerateUniqueCode(),
                Name = isPractice ? "Phòng Tập" : "Đấu với Máy (1v1 AI)",
                IsPrivate = true,
                IsBotMatch = isBot,
                IsPracticeMode = isPractice,
                HostUserId = player.UserId,
                WinConditions = new WinConditions
                {
                    FirstBlood = false,
                    CreepScore100 = false,
                    FirstTower = false
                },
                State = RoomState.Full,
                CreatedAt = now,
                LastActivityAt = now
            };

            room.Players.Add(new RoomPlayer
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Champion = ChampionId.LeeSin,
                JoinedAt = now
            });

            if (isBot)
            {
                room.Players.Add(new RoomPlayer
                {
                    UserId = Guid.NewGuid(),
                    UserName = "Máy AI (" + ChampionCatalog.ToApiName(botChamp) + ")",
                    Champion = botChamp,
                    SpellD = SummonerSpell.Flash,
                    SpellF = SummonerSpell.Ignite,
                    IsReady = true,
                    IsBot = true,
                    JoinedAt = now
                });
            }

            rooms[room.Code] = room;
            roomCodeByUser[player.UserId] = room.Code;
            result = room.ToDetail();
        }

        return result;
    }

    /// <summary>
    /// Phòng công khai còn chỗ, mới nhất trước. Phòng riêng tư không bao giờ hiện ở đây.
    /// </summary>
    public List<RoomSummaryResponse> ListOpenPublicRooms()
    {
        List<Room> open = new List<Room>();
        lock (gate)
        {
            foreach (Room room in rooms.Values)
            {
                if (!room.IsPrivate && room.State == RoomState.Waiting)
                {
                    open.Add(room);
                }
            }

            open.Sort(CompareNewestFirst);

            List<RoomSummaryResponse> result = new List<RoomSummaryResponse>();
            foreach (Room room in open)
            {
                result.Add(room.ToSummary());
            }
            return result;
        }
    }

    /// <summary>
    /// Phòng người chơi đang ở, hoặc null nếu không ở phòng nào.
    /// </summary>
    public RoomDetailResponse? FindMyRoom(CurrentPlayer player)
    {
        lock (gate)
        {
            string? code;
            if (!roomCodeByUser.TryGetValue(player.UserId, out code))
            {
                return null;
            }
            return rooms[code].ToDetail();
        }
    }

    /// <summary>
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER (phòng của người khác).
    /// </summary>
    public RoomDetailResponse GetForMember(CurrentPlayer player, string code)
    {
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            return room.ToDetail();
        }
    }

    /// <summary>
    /// Vào phòng bằng mã (gõ tay hoặc bấm từ danh sách). Vào lại đúng phòng đang ở thì trả về phòng đó.
    /// Lỗi: ROOM_JOIN_RATE_LIMITED (sai mã quá nhiều), ROOM_NOT_FOUND, ROOM_ALREADY_IN_ROOM, ROOM_IN_GAME, ROOM_FULL.
    /// </summary>
    public RoomDetailResponse Join(CurrentPlayer player, string code)
    {
        string normalized = RoomCodeGenerator.Normalize(code);
        RoomDetailResponse result;
        List<Guid> members;
        bool publicRoom;

        lock (gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            EnsureJoinNotRateLimited(player.UserId, now);

            Room? room;
            if (!rooms.TryGetValue(normalized, out room))
            {
                RecordFailedJoin(player.UserId, now);
                throw new GameException(StatusCodes.Status404NotFound, ErrorCode.ROOM_NOT_FOUND, "Không tìm thấy phòng với mã này.");
            }

            string? currentCode;
            if (roomCodeByUser.TryGetValue(player.UserId, out currentCode))
            {
                if (currentCode == room.Code)
                {
                    return room.ToDetail();
                }
                throw AlreadyInRoom();
            }

            if (room.State == RoomState.Countdown || room.State == RoomState.InGame)
            {
                throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_IN_GAME, "Phòng đang vào trận.");
            }
            if (room.Players.Count >= Room.Capacity)
            {
                throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_FULL, "Phòng đã đủ người.");
            }

            room.Players.Add(new RoomPlayer { UserId = player.UserId, UserName = player.UserName, JoinedAt = now });
            room.State = RoomState.Full;
            room.LastActivityAt = now;
            roomCodeByUser[player.UserId] = room.Code;

            result = room.ToDetail();
            members = room.MemberIds();
            publicRoom = !room.IsPrivate;
        }

        notifier.RoomChanged(members);
        if (publicRoom)
        {
            notifier.RoomListChanged();
        }
        return result;
    }

    /// <summary>
    /// Rời phòng. Chủ phòng rời thì người còn lại thành chủ; phòng hết người thì đóng.
    /// Đang trong trận mà rời thì đóng luôn phòng (bản đầu chưa có kết nối lại).
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER.
    /// </summary>
    public void Leave(CurrentPlayer player, string code)
    {
        List<Guid> notify;
        bool listChanged;
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            notify = room.MemberIds();
            listChanged = RemovePlayer(room, player.UserId);
        }

        notifier.RoomChanged(notify);
        if (listChanged)
        {
            notifier.RoomListChanged();
        }
    }

    /// <summary>
    /// Chọn tướng. Đổi tướng thì bỏ trạng thái sẵn sàng của chính người đó.
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER, ROOM_IN_GAME, VALIDATION_FAILED (tên tướng sai), ROOM_CHAMPION_LOCKED.
    /// </summary>
    public RoomDetailResponse Pick(CurrentPlayer player, string code, string championName)
    {
        ChampionId champion = ChampionCatalog.FromApiName(championName);
        if (champion == ChampionId.None)
        {
            throw Validation("Tướng không tồn tại.");
        }
        if (!ChampionCatalog.IsPlayable(champion))
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.ROOM_CHAMPION_LOCKED, "Tướng này chưa mở ở bản hiện tại.");
        }

        RoomDetailResponse result;
        List<Guid> members;
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);

            RoomPlayer member = room.FindPlayer(player.UserId)!;
            if (member.Champion != champion)
            {
                member.Champion = champion;
                member.IsReady = false;
            }
            room.LastActivityAt = time.GetUtcNow();

            result = room.ToDetail();
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Đặt trang ngọc cho trận. Đổi trang thì bỏ trạng thái sẵn sàng của chính người đó, như khi đổi tướng.
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER, ROOM_IN_GAME, VALIDATION_FAILED (trang ngọc hoặc mảnh ngọc sai luật).
    /// </summary>
    public RoomDetailResponse SetRunes(CurrentPlayer player, string code, int primaryTree, int secondaryTree, int[] runes, int[] shards)
    {
        RunePage page = new RunePage { PrimaryTree = primaryTree, SecondaryTree = secondaryTree, Runes = runes, Shards = shards };
        string? problem = RuneCatalog.Validate(page);
        if (problem != null)
        {
            throw Validation(problem);
        }

        RoomDetailResponse result;
        List<Guid> members;
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);

            RoomPlayer member = room.FindPlayer(player.UserId)!;
            member.Runes = page;
            member.IsReady = false;
            room.LastActivityAt = time.GetUtcNow();

            result = room.ToDetail();
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Chọn phép bổ trợ cho hai ô D và F (FLASH, IGNITE, HEAL; hai ô phải khác nhau). Đổi phép thì bỏ trạng thái sẵn sàng của chính người đó, như khi đổi tướng.
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER, ROOM_IN_GAME, VALIDATION_FAILED (tên phép lạ hoặc hai ô trùng nhau).
    /// </summary>
    public RoomDetailResponse SetSpells(CurrentPlayer player, string code, string spellD, string spellF)
    {
        SummonerSpell parsedD = SummonerKit.FromApiName(spellD);
        SummonerSpell parsedF = SummonerKit.FromApiName(spellF);
        if (parsedD == SummonerSpell.None || parsedF == SummonerSpell.None)
        {
            throw Validation("Phép bổ trợ không tồn tại.");
        }
        if (parsedD == parsedF)
        {
            throw Validation("Hai ô phép bổ trợ phải khác nhau.");
        }

        RoomDetailResponse result;
        List<Guid> members;
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);

            RoomPlayer member = room.FindPlayer(player.UserId)!;
            if (member.SpellD != parsedD || member.SpellF != parsedF)
            {
                member.SpellD = parsedD;
                member.SpellF = parsedF;
                member.IsReady = false;
            }
            room.LastActivityAt = time.GetUtcNow();

            result = room.ToDetail();
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Bật hoặc tắt sẵn sàng. Khi đủ hai người cùng sẵn sàng thì bắt đầu đếm ngược; ai bỏ sẵn sàng lúc đếm thì hủy đếm.
    /// Lỗi: ROOM_NOT_FOUND, ROOM_NOT_MEMBER, ROOM_IN_GAME, VALIDATION_FAILED (chưa chọn tướng).
    /// </summary>
    public RoomDetailResponse SetReady(CurrentPlayer player, string code, bool ready)
    {
        RoomDetailResponse result;
        List<Guid> members;
        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            if (room.State == RoomState.InGame)
            {
                throw InGame();
            }

            RoomPlayer member = room.FindPlayer(player.UserId)!;
            if (ready && member.Champion == ChampionId.None)
            {
                throw Validation("Chọn tướng trước khi sẵn sàng.");
            }

            DateTimeOffset now = time.GetUtcNow();
            member.IsReady = ready;
            room.LastActivityAt = now;
            UpdateCountdown(room, now);

            result = room.ToDetail();
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Người chơi mất kết nối WebSocket. Chưa vào trận thì cho rời phòng để phòng không bị giữ chỗ;
    /// đang trong trận thì giữ nguyên (bản sau thêm thời gian chờ kết nối lại).
    /// </summary>
    public void HandleDisconnect(Guid userId)
    {
        List<Guid>? notify = null;
        bool listChanged = false;
        lock (gate)
        {
            string? code;
            if (!roomCodeByUser.TryGetValue(userId, out code))
            {
                return;
            }

            Room room = rooms[code];
            if (room.State == RoomState.InGame)
            {
                return;
            }

            notify = room.MemberIds();
            listChanged = RemovePlayer(room, userId);
        }

        notifier.RoomChanged(notify);
        if (listChanged)
        {
            notifier.RoomListChanged();
        }
    }

    /// <summary>
    /// Mã phòng người chơi đang ở, hoặc null. Dùng để định tuyến chat kênh phòng.
    /// </summary>
    public string? FindRoomCodeOf(Guid userId)
    {
        lock (gate)
        {
            string? code;
            if (roomCodeByUser.TryGetValue(userId, out code))
            {
                return code;
            }
            return null;
        }
    }

    /// <summary>
    /// Danh sách người trong phòng, hoặc danh sách rỗng nếu phòng không còn.
    /// </summary>
    public List<Guid> MembersOf(string code)
    {
        lock (gate)
        {
            Room? room;
            if (rooms.TryGetValue(code, out room))
            {
                return room.MemberIds();
            }
            return new List<Guid>();
        }
    }

    /// <summary>
    /// Trận của phòng đã kết thúc: phòng về trạng thái đủ người, cả hai bỏ sẵn sàng để chọn đấu lại hoặc rời phòng.
    /// Phòng đã đóng (ai đó rời giữa trận) thì bỏ qua.
    /// </summary>
    public void FinishMatch(string code)
    {
        List<Guid> members;
        lock (gate)
        {
            Room? room;
            if (!rooms.TryGetValue(code, out room) || room.State != RoomState.InGame)
            {
                return;
            }

            foreach (RoomPlayer player in room.Players)
            {
                if (!player.IsBot)
                {
                    player.IsReady = false;
                }
            }
            room.State = RoomState.Full;
            room.LastActivityAt = time.GetUtcNow();
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
    }

    /// <summary>
    /// Gọi định kỳ: hết đếm ngược thì vào trận, đóng phòng chờ bỏ không quá lâu, dọn bộ đếm nhập sai mã.
    /// Trả về các phòng vừa vào trận để bên gọi mở trận đấu.
    /// </summary>
    public List<MatchStartRequest> Tick()
    {
        List<List<Guid>> changedRooms = new List<List<Guid>>();
        List<MatchStartRequest> started = new List<MatchStartRequest>();
        bool listChanged = false;

        lock (gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            List<Room> idleRooms = new List<Room>();

            foreach (Room room in rooms.Values)
            {
                if (room.State == RoomState.Countdown && room.CountdownEndsAt != null && room.CountdownEndsAt <= now)
                {
                    room.State = RoomState.InGame;
                    room.CountdownEndsAt = null;
                    room.LastActivityAt = now;
                    changedRooms.Add(room.MemberIds());
                    started.Add(BuildStartRequest(room));
                }
                else if (room.State == RoomState.Waiting && now - room.LastActivityAt > WaitingRoomIdleLimit)
                {
                    idleRooms.Add(room);
                }
            }

            foreach (Room room in idleRooms)
            {
                changedRooms.Add(room.MemberIds());
                CloseRoom(room);
                if (!room.IsPrivate)
                {
                    listChanged = true;
                }
            }

            PruneFailedJoins(now);
        }

        foreach (List<Guid> members in changedRooms)
        {
            notifier.RoomChanged(members);
        }
        if (listChanged)
        {
            notifier.RoomListChanged();
        }
        return started;
    }

    private static MatchStartRequest BuildStartRequest(Room room)
    {
        MatchStartRequest request = new MatchStartRequest
        {
            RoomCode = room.Code,
            WinConditions = room.WinConditions.Copy(),
            IsBotMatch = room.IsBotMatch,
            IsPracticeMode = room.IsPracticeMode
        };
        foreach (RoomPlayer player in room.Players)
        {
            Team team = Team.Red;
            if (player.UserId == room.HostUserId)
            {
                team = Team.Blue;
            }
            request.Players.Add(new MatchStartPlayer
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Champion = player.Champion,
                Runes = player.Runes,
                SpellD = player.SpellD,
                SpellF = player.SpellF,
                Team = team,
                IsBot = player.IsBot
            });
        }
        return request;
    }

    /// <summary>
    /// Bỏ người chơi khỏi phòng (đã giữ khóa). Trả true nếu danh sách phòng công khai cần cập nhật.
    /// </summary>
    private bool RemovePlayer(Room room, Guid userId)
    {
        if (room.State == RoomState.InGame || room.IsBotMatch || room.IsPracticeMode || room.Players.Count <= 1)
        {
            CloseRoom(room);
            return !room.IsPrivate;
        }

        RoomPlayer? leaving = room.FindPlayer(userId);
        if (leaving != null)
        {
            room.Players.Remove(leaving);
        }
        roomCodeByUser.Remove(userId);

        RoomPlayer remaining = room.Players[0];
        remaining.IsReady = false;
        room.HostUserId = remaining.UserId;
        room.State = RoomState.Waiting;
        room.CountdownEndsAt = null;
        room.LastActivityAt = time.GetUtcNow();
        return !room.IsPrivate;
    }

    private void CloseRoom(Room room)
    {
        foreach (RoomPlayer player in room.Players)
        {
            if (!player.IsBot)
            {
                roomCodeByUser.Remove(player.UserId);
            }
        }
        rooms.Remove(room.Code);
    }

    private static void UpdateCountdown(Room room, DateTimeOffset now)
    {
        int requiredPlayers = room.IsPracticeMode ? 1 : Room.Capacity;
        bool everyoneReady = room.Players.Count >= requiredPlayers;
        foreach (RoomPlayer player in room.Players)
        {
            if (!player.IsReady)
            {
                everyoneReady = false;
            }
        }

        if (everyoneReady && room.State == RoomState.Full)
        {
            room.State = RoomState.Countdown;
            room.CountdownEndsAt = now.Add(CountdownDuration);
        }
        else if (!everyoneReady && room.State == RoomState.Countdown)
        {
            room.State = RoomState.Full;
            room.CountdownEndsAt = null;
        }
    }

    private Room FindMemberRoom(Guid userId, string code)
    {
        string normalized = RoomCodeGenerator.Normalize(code);
        Room? room;
        if (!rooms.TryGetValue(normalized, out room))
        {
            throw new GameException(StatusCodes.Status404NotFound, ErrorCode.ROOM_NOT_FOUND, "Không tìm thấy phòng với mã này.");
        }
        if (room.FindPlayer(userId) == null)
        {
            throw new GameException(StatusCodes.Status403Forbidden, ErrorCode.ROOM_NOT_MEMBER, "Bạn không ở trong phòng này.");
        }
        return room;
    }

    private void EnsureNotInRoom(Guid userId)
    {
        if (roomCodeByUser.ContainsKey(userId))
        {
            throw AlreadyInRoom();
        }
    }

    private static void EnsureNotStarted(Room room)
    {
        if (room.State == RoomState.Countdown || room.State == RoomState.InGame)
        {
            throw InGame();
        }
    }

    private void EnsureJoinNotRateLimited(Guid userId, DateTimeOffset now)
    {
        List<DateTimeOffset>? failures;
        if (!failedJoinsByUser.TryGetValue(userId, out failures))
        {
            return;
        }

        int recent = 0;
        foreach (DateTimeOffset failedAt in failures)
        {
            if (now - failedAt < FailedJoinWindow)
            {
                recent++;
            }
        }
        if (recent >= MaxFailedJoinsPerWindow)
        {
            throw new GameException(StatusCodes.Status429TooManyRequests, ErrorCode.ROOM_JOIN_RATE_LIMITED, "Nhập sai mã quá nhiều lần, thử lại sau một phút.");
        }
    }

    private void RecordFailedJoin(Guid userId, DateTimeOffset now)
    {
        List<DateTimeOffset>? failures;
        if (!failedJoinsByUser.TryGetValue(userId, out failures))
        {
            failures = new List<DateTimeOffset>();
            failedJoinsByUser[userId] = failures;
        }
        failures.Add(now);
    }

    private void PruneFailedJoins(DateTimeOffset now)
    {
        List<Guid> emptyUsers = new List<Guid>();
        foreach (KeyValuePair<Guid, List<DateTimeOffset>> pair in failedJoinsByUser)
        {
            List<DateTimeOffset> stillRecent = new List<DateTimeOffset>();
            foreach (DateTimeOffset failedAt in pair.Value)
            {
                if (now - failedAt < FailedJoinWindow)
                {
                    stillRecent.Add(failedAt);
                }
            }
            pair.Value.Clear();
            pair.Value.AddRange(stillRecent);
            if (stillRecent.Count == 0)
            {
                emptyUsers.Add(pair.Key);
            }
        }
        foreach (Guid userId in emptyUsers)
        {
            failedJoinsByUser.Remove(userId);
        }
    }

    private string GenerateUniqueCode()
    {
        string code = RoomCodeGenerator.Generate();
        while (rooms.ContainsKey(code))
        {
            code = RoomCodeGenerator.Generate();
        }
        return code;
    }

    private static int CompareNewestFirst(Room left, Room right)
    {
        int byTime = right.CreatedAt.CompareTo(left.CreatedAt);
        if (byTime != 0)
        {
            return byTime;
        }
        return string.CompareOrdinal(left.Code, right.Code);
    }

    private static GameException Validation(string message)
    {
        return new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, message);
    }

    private static GameException AlreadyInRoom()
    {
        return new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_ALREADY_IN_ROOM, "Bạn đang ở một phòng khác, hãy rời phòng đó trước.");
    }

    private static GameException InGame()
    {
        return new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_IN_GAME, "Phòng đang vào trận.");
    }
}
