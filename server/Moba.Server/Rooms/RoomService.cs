using Moba.Server.Accounts;
using Moba.Server.Errors;
using Moba.Simulation;

namespace Moba.Server.Rooms;

/// <summary>
/// Quản lý phòng trong bộ nhớ (Solo 1v1, Đấu với Máy AI, Phòng Tập, và Tùy chọn 5v5, hỗ trợ mật khẩu & Room Browser).
/// Mọi thay đổi chạy dưới một khóa duy nhất; thông báo cho client gửi sau khi đã nhả khóa.
/// </summary>
public sealed class RoomService(IRoomNotifier notifier, TimeProvider time)
{
    public static readonly TimeSpan CountdownDuration = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan WaitingRoomIdleLimit = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan FailedJoinWindow = TimeSpan.FromMinutes(1);
    public const int MaxFailedJoinsPerWindow = 10;
    public const int MaxRoomNameLength = 32;
    public const int MaxPasswordLength = 32;

    private static readonly ChampionId[] BotRoster = new ChampionId[]
    {
        ChampionId.Yasuo,
        ChampionId.Zed,
        ChampionId.LeeSin
    };

    private readonly object gate = new object();
    private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
    private readonly Dictionary<Guid, string> roomCodeByUser = new Dictionary<Guid, string>();
    private readonly Dictionary<Guid, List<DateTimeOffset>> failedJoinsByUser = new Dictionary<Guid, List<DateTimeOffset>>();

    /// <summary>
    /// Overload tương thích ngược cho 1v1 mặc định (không mật khẩu).
    /// </summary>
    public RoomDetailResponse Create(CurrentPlayer player, string? name, bool isPrivate, WinConditions winConditions)
    {
        return Create(player, name, isPrivate, winConditions, "1V1", null, false);
    }

    /// <summary>
    /// Tạo phòng với chế độ chơi ("1V1", "BOT", "5V5"), tùy chọn mật khẩu bảo vệ và tùy chọn bù Bot AI.
    /// Phòng công khai có mật khẩu vẫn hiển thị trong danh sách phòng với trạng thái HasPassword=true.
    /// </summary>
    public RoomDetailResponse Create(
        CurrentPlayer player,
        string? name,
        bool isPrivate,
        WinConditions winConditions,
        string? mode,
        string? password,
        bool fillBots = false)
    {
        string normalizedMode = NormalizeCustomMode(mode);
        if (normalizedMode == "1V1" && !winConditions.HasAny())
        {
            throw Validation("Cần bật ít nhất một điều kiện thắng.");
        }

        string roomName = (name ?? string.Empty).Trim();
        if (roomName.Length == 0)
        {
            roomName = normalizedMode == "5V5"
                ? "Phòng 5v5 của " + player.UserName
                : (normalizedMode == "BOT" ? "Đấu Máy của " + player.UserName : "Phòng của " + player.UserName);
        }
        if (roomName.Length > MaxRoomNameLength)
        {
            throw Validation("Tên phòng tối đa " + MaxRoomNameLength + " ký tự.");
        }

        string trimmedPassword = (password ?? string.Empty).Trim();
        if (trimmedPassword.Length > MaxPasswordLength)
        {
            throw Validation("Mật khẩu phòng tối đa " + MaxPasswordLength + " ký tự.");
        }

        int capacity = normalizedMode == "5V5" ? Room.MaxCustomCapacity : Room.DefaultCapacity;

        RoomDetailResponse result;
        lock (gate)
        {
            EnsureNotInRoom(player.UserId);

            DateTimeOffset now = time.GetUtcNow();
            Room room = new Room
            {
                Code = GenerateUniqueCode(),
                Name = roomName,
                Mode = normalizedMode,
                Capacity = capacity,
                IsPrivate = isPrivate,
                IsBotMatch = normalizedMode == "BOT",
                HostUserId = player.UserId,
                WinConditions = winConditions.Copy(),
                CreatedAt = now,
                LastActivityAt = now
            };
            room.SetPassword(trimmedPassword);
            room.Players.Add(new RoomPlayer
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Team = Team.Blue,
                JoinedAt = now
            });

            if (fillBots || normalizedMode == "BOT")
            {
                if (normalizedMode == "BOT")
                {
                    AddSingleBotLocked(room, Team.Red, ChampionId.Yasuo, now);
                }
                else if (fillBots)
                {
                    FillBotsLocked(room, now);
                }
                room.IsBotMatch = room.HasAnyBot();
            }

            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            rooms[room.Code] = room;
            roomCodeByUser[player.UserId] = room.Code;
            result = room.ToDetail(player.UserId);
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
                Mode = normalizedMode,
                Capacity = isPractice ? 1 : Room.DefaultCapacity,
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
                Team = Team.Blue,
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
                    Team = Team.Red,
                    IsReady = true,
                    IsBot = true,
                    JoinedAt = now
                });
            }

            rooms[room.Code] = room;
            roomCodeByUser[player.UserId] = room.Code;
            result = room.ToDetail(player.UserId);
        }

        return result;
    }

    /// <summary>
    /// Danh sách phòng công khai còn chỗ (mới nhất trước), hỗ trợ lọc theo từ khóa tìm kiếm và chế độ chơi.
    /// Phòng riêng tư (IsPrivate=true) không hiện ở đây; phòng công khai có mật khẩu vẫn hiện với HasPassword=true.
    /// </summary>
    public List<RoomSummaryResponse> ListOpenPublicRooms(string? search = null, string? modeFilter = null)
    {
        string q = (search ?? string.Empty).Trim();
        string mf = (modeFilter ?? string.Empty).Trim().ToUpperInvariant();
        List<Room> open = new List<Room>();
        lock (gate)
        {
            foreach (Room room in rooms.Values)
            {
                if (room.IsPrivate || room.State != RoomState.Waiting || room.Players.Count >= room.Capacity)
                {
                    continue;
                }
                if (mf.Length > 0 && mf != "ALL" && !string.Equals(room.Mode, mf, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (q.Length > 0)
                {
                    RoomPlayer? host = room.FindPlayer(room.HostUserId);
                    string hostName = host?.UserName ?? string.Empty;
                    bool matches = room.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || room.Code.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || hostName.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || room.Mode.Contains(q, StringComparison.OrdinalIgnoreCase);
                    if (!matches)
                    {
                        continue;
                    }
                }
                open.Add(room);
            }

            open.Sort(CompareNewestFirst);

            List<RoomSummaryResponse> result = new List<RoomSummaryResponse>(open.Count);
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
            if (!roomCodeByUser.TryGetValue(player.UserId, out string? code))
            {
                return null;
            }
            return rooms[code].ToDetail(player.UserId);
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
            return room.ToDetail(player.UserId);
        }
    }

    /// <summary>
    /// Overload tương thích ngược cho Join không truyền mật khẩu.
    /// </summary>
    public RoomDetailResponse Join(CurrentPlayer player, string code)
    {
        return Join(player, code, null, null);
    }

    /// <summary>
    /// Vào phòng bằng mã hoặc từ danh sách phòng, có xác thực mật khẩu phòng (nếu phòng có đặt mật khẩu)
    /// và tự động xếp phe cân bằng (hoặc phe chỉ định còn chỗ).
    /// </summary>
    public RoomDetailResponse Join(CurrentPlayer player, string code, string? password, string? preferredTeam = null)
    {
        string normalized = RoomCodeGenerator.Normalize(code);
        RoomDetailResponse result;
        List<Guid> members;
        bool publicRoom;

        lock (gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            EnsureJoinNotRateLimited(player.UserId, now);

            if (!rooms.TryGetValue(normalized, out Room? room))
            {
                RecordFailedJoin(player.UserId, now);
                throw new GameException(StatusCodes.Status404NotFound, ErrorCode.ROOM_NOT_FOUND, "Không tìm thấy phòng với mã này.");
            }

            if (roomCodeByUser.TryGetValue(player.UserId, out string? currentCode))
            {
                if (currentCode == room.Code)
                {
                    return room.ToDetail(player.UserId);
                }
                throw AlreadyInRoom();
            }

            if (room.State == RoomState.Countdown || room.State == RoomState.InGame)
            {
                throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_IN_GAME, "Phòng đang vào trận.");
            }
            if (room.Players.Count >= room.Capacity)
            {
                throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_FULL, "Phòng đã đủ người.");
            }
            if (room.HasPassword && !room.VerifyPassword(password))
            {
                RecordFailedJoin(player.UserId, now);
                throw new GameException(StatusCodes.Status403Forbidden, ErrorCode.ROOM_INVALID_PASSWORD, "Mật khẩu phòng không chính xác.");
            }

            Team assignedTeam = ChooseTeamForJoin(room, preferredTeam);
            room.Players.Add(new RoomPlayer
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Team = assignedTeam,
                JoinedAt = now
            });
            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            room.LastActivityAt = now;
            roomCodeByUser[player.UserId] = room.Code;

            result = room.ToDetail(player.UserId);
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
    /// Chủ phòng thêm 1 Bot AI hoặc lấp đầy Bot vào các slot trống (hỗ trợ 1v1, BOT, 5v5).
    /// </summary>
    public RoomDetailResponse AddBot(CurrentPlayer player, string code, string? teamName, string? championName, bool fillAll)
    {
        RoomDetailResponse result;
        List<Guid> members;
        bool publicRoom;

        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);
            EnsureHost(room, player.UserId);
            if (room.IsPracticeMode)
            {
                throw Validation("Phòng Tập không hỗ trợ thêm Bot.");
            }

            DateTimeOffset now = time.GetUtcNow();
            if (fillAll)
            {
                FillBotsLocked(room, now);
            }
            else
            {
                if (room.Players.Count >= room.Capacity)
                {
                    throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_FULL, "Phòng đã đủ người.");
                }
                Team targetTeam = ChooseTeamForJoin(room, teamName);
                ChampionId champ = ParseBotChampion(championName, room.Players.Count);
                AddSingleBotLocked(room, targetTeam, champ, now);
            }

            room.IsBotMatch = room.HasAnyBot();
            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            room.LastActivityAt = now;
            UpdateCountdown(room, now);

            result = room.ToDetail(player.UserId);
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
    /// Chủ phòng gỡ 1 Bot AI khỏi phòng chờ.
    /// </summary>
    public RoomDetailResponse RemoveBot(CurrentPlayer player, string code, Guid botUserId)
    {
        RoomDetailResponse result;
        List<Guid> members;
        bool publicRoom;

        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);
            EnsureHost(room, player.UserId);

            RoomPlayer? bot = room.FindPlayer(botUserId);
            if (bot == null || !bot.IsBot)
            {
                throw Validation("Không tìm thấy Bot này trong phòng.");
            }

            room.Players.Remove(bot);
            room.IsBotMatch = room.HasAnyBot();
            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            room.CountdownEndsAt = null;
            room.LastActivityAt = time.GetUtcNow();

            result = room.ToDetail(player.UserId);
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
    /// Người chơi đổi phe Blue <-> Red trong phòng chờ nếu phe đích còn chỗ.
    /// </summary>
    public RoomDetailResponse SwitchTeam(CurrentPlayer player, string code, string? targetTeamName)
    {
        RoomDetailResponse result;
        List<Guid> members;

        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);
            if (room.IsPracticeMode)
            {
                throw Validation("Phòng Tập không hỗ trợ đổi phe.");
            }

            RoomPlayer member = room.FindPlayer(player.UserId)!;
            Team desired = ParseTeam(targetTeamName) ?? (member.Team == Team.Blue ? Team.Red : Team.Blue);
            if (member.Team != desired)
            {
                if (room.CountTeam(desired) >= room.TeamCapacity)
                {
                    throw new GameException(StatusCodes.Status409Conflict, ErrorCode.ROOM_FULL, "Phe này đã đủ người.");
                }
                member.Team = desired;
                member.IsReady = false;
                room.LastActivityAt = time.GetUtcNow();
            }

            result = room.ToDetail(player.UserId);
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Chủ phòng chủ động bắt đầu trận linh hoạt (đặc biệt cho 5v5 chưa đủ 10 người hoặc phòng có Bot):
    /// có thể bật fillBots=true để tự lấp Bot AI vào các slot còn trống, rồi đếm ngược vào trận ngay.
    /// </summary>
    public RoomDetailResponse HostStartMatch(CurrentPlayer player, string code, bool fillBots)
    {
        RoomDetailResponse result;
        List<Guid> members;
        bool publicRoom;

        lock (gate)
        {
            Room room = FindMemberRoom(player.UserId, code);
            EnsureNotStarted(room);
            EnsureHost(room, player.UserId);

            DateTimeOffset now = time.GetUtcNow();
            RoomPlayer host = room.FindPlayer(player.UserId)!;
            if (host.Champion == ChampionId.None)
            {
                host.Champion = ChampionId.Yasuo;
            }
            host.IsReady = true;

            if (fillBots)
            {
                FillBotsLocked(room, now);
            }
            else if (!room.IsPracticeMode)
            {
                // Ensure both sides have at least 1 champion so match is playable without queue deadlock
                if (room.CountTeam(Team.Blue) == 0)
                {
                    AddSingleBotLocked(room, Team.Blue, ParseBotChampion(null, room.Players.Count), now);
                }
                if (room.CountTeam(Team.Red) == 0)
                {
                    AddSingleBotLocked(room, Team.Red, ParseBotChampion(null, room.Players.Count), now);
                }
            }

            foreach (RoomPlayer member in room.Players)
            {
                if (member.Champion == ChampionId.None)
                {
                    member.Champion = ChampionId.LeeSin;
                }
                member.IsReady = true;
            }

            room.IsBotMatch = room.HasAnyBot();
            room.State = RoomState.Countdown;
            room.CountdownEndsAt = now.Add(CountdownDuration);
            room.LastActivityAt = now;

            result = room.ToDetail(player.UserId);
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
    /// Rời phòng. Chủ phòng rời thì người thật còn lại thành chủ; phòng hết người thật thì đóng.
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

            result = room.ToDetail(player.UserId);
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Đặt trang ngọc cho trận. Đổi trang thì bỏ trạng thái sẵn sàng của chính người đó.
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

            result = room.ToDetail(player.UserId);
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Chọn phép bổ trợ cho hai ô D và F (FLASH, IGNITE, HEAL; hai ô phải khác nhau).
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

            result = room.ToDetail(player.UserId);
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    /// <summary>
    /// Bật hoặc tắt sẵn sàng. Khi đủ người (hoặc 2 bên đều có ít nhất 1 người và tất cả cùng sẵn sàng ở chế độ 5v5/1v1) thì bắt đầu đếm ngược.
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

            result = room.ToDetail(player.UserId);
            members = room.MemberIds();
        }

        notifier.RoomChanged(members);
        return result;
    }

    public void HandleDisconnect(Guid userId)
    {
        List<Guid>? notify = null;
        bool listChanged = false;
        lock (gate)
        {
            if (!roomCodeByUser.TryGetValue(userId, out string? code))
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

    public string? FindRoomCodeOf(Guid userId)
    {
        lock (gate)
        {
            if (roomCodeByUser.TryGetValue(userId, out string? code))
            {
                return code;
            }
            return null;
        }
    }

    public List<Guid> MembersOf(string code)
    {
        lock (gate)
        {
            if (rooms.TryGetValue(code, out Room? room))
            {
                return room.MemberIds();
            }
            return new List<Guid>();
        }
    }

    public void FinishMatch(string code)
    {
        List<Guid> members;
        bool listChanged;
        lock (gate)
        {
            if (!rooms.TryGetValue(code, out Room? room) || room.State != RoomState.InGame)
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
            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            room.LastActivityAt = time.GetUtcNow();
            members = room.MemberIds();
            listChanged = !room.IsPrivate && room.State == RoomState.Waiting;
        }

        notifier.RoomChanged(members);
        if (listChanged)
        {
            notifier.RoomListChanged();
        }
    }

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
            IsBotMatch = room.IsBotMatch || room.HasAnyBot(),
            IsPracticeMode = room.IsPracticeMode
        };
        foreach (RoomPlayer player in room.Players)
        {
            request.Players.Add(new MatchStartPlayer
            {
                UserId = player.UserId,
                UserName = player.UserName,
                Champion = player.Champion,
                Runes = player.Runes,
                SpellD = player.SpellD,
                SpellF = player.SpellF,
                Team = player.Team,
                IsBot = player.IsBot
            });
        }
        return request;
    }

    private bool RemovePlayer(Room room, Guid userId)
    {
        if (room.State == RoomState.InGame || room.IsPracticeMode || room.CountHumans() <= 1)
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

        if (room.HostUserId == userId)
        {
            foreach (RoomPlayer candidate in room.Players)
            {
                if (!candidate.IsBot)
                {
                    room.HostUserId = candidate.UserId;
                    break;
                }
            }
        }

        foreach (RoomPlayer p in room.Players)
        {
            if (!p.IsBot)
            {
                p.IsReady = false;
            }
        }
        room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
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
        bool canStart;
        if (room.IsPracticeMode)
        {
            canStart = room.Players.Count >= 1;
        }
        else if (room.Mode == "5V5")
        {
            // In 5v5 custom rooms, start automatically once all slots are full and ready (or host uses HostStartMatch earlier)
            canStart = room.Players.Count >= room.Capacity && room.CountTeam(Team.Blue) >= 1 && room.CountTeam(Team.Red) >= 1;
        }
        else
        {
            canStart = room.Players.Count >= room.Capacity;
        }

        bool everyoneReady = canStart;
        foreach (RoomPlayer player in room.Players)
        {
            if (!player.IsReady)
            {
                everyoneReady = false;
            }
        }

        if (everyoneReady && (room.State == RoomState.Full || room.State == RoomState.Waiting))
        {
            room.State = RoomState.Countdown;
            room.CountdownEndsAt = now.Add(CountdownDuration);
        }
        else if (!everyoneReady && room.State == RoomState.Countdown)
        {
            room.State = room.Players.Count >= room.Capacity ? RoomState.Full : RoomState.Waiting;
            room.CountdownEndsAt = null;
        }
    }

    private static string NormalizeCustomMode(string? mode)
    {
        string normalized = (mode ?? "1V1").Trim().ToUpperInvariant();
        if (normalized == "1V1" || normalized == "SOLO" || normalized == "SOLO_1V1")
        {
            return "1V1";
        }
        if (normalized == "BOT" || normalized == "COOP" || normalized == "AI")
        {
            return "BOT";
        }
        if (normalized == "5V5" || normalized == "5VS5" || normalized == "CUSTOM_5V5")
        {
            return "5V5";
        }
        throw Validation("Chế độ chơi không hợp lệ (hỗ trợ: 1V1, BOT, 5V5).");
    }

    private static Team? ParseTeam(string? teamName)
    {
        if (string.IsNullOrWhiteSpace(teamName))
        {
            return null;
        }
        string t = teamName.Trim().ToUpperInvariant();
        if (t == "BLUE") return Team.Blue;
        if (t == "RED") return Team.Red;
        return null;
    }

    private static Team ChooseTeamForJoin(Room room, string? preferredTeam)
    {
        Team? wanted = ParseTeam(preferredTeam);
        if (wanted.HasValue && room.CountTeam(wanted.Value) < room.TeamCapacity)
        {
            return wanted.Value;
        }
        int blue = room.CountTeam(Team.Blue);
        int red = room.CountTeam(Team.Red);
        if (blue <= red && blue < room.TeamCapacity)
        {
            return Team.Blue;
        }
        return Team.Red;
    }

    private static ChampionId ParseBotChampion(string? championName, int seed)
    {
        if (!string.IsNullOrWhiteSpace(championName))
        {
            ChampionId parsed = ChampionCatalog.FromApiName(championName);
            if (parsed != ChampionId.None && ChampionCatalog.IsPlayable(parsed))
            {
                return parsed;
            }
        }
        return BotRoster[Math.Abs(seed) % BotRoster.Length];
    }

    private static void AddSingleBotLocked(Room room, Team team, ChampionId champ, DateTimeOffset now)
    {
        if (room.Players.Count >= room.Capacity || room.CountTeam(team) >= room.TeamCapacity)
        {
            return;
        }
        int botIndex = 1;
        for (int i = 0; i < room.Players.Count; i++)
        {
            if (room.Players[i].IsBot) botIndex++;
        }
        room.Players.Add(new RoomPlayer
        {
            UserId = Guid.NewGuid(),
            UserName = $"Bot #{botIndex} ({ChampionCatalog.ToApiName(champ)})",
            Champion = champ,
            SpellD = SummonerSpell.Flash,
            SpellF = SummonerSpell.Ignite,
            Team = team,
            IsReady = true,
            IsBot = true,
            JoinedAt = now
        });
    }

    private static void FillBotsLocked(Room room, DateTimeOffset now)
    {
        int safety = room.Capacity;
        while (room.Players.Count < room.Capacity && safety-- > 0)
        {
            Team team = ChooseTeamForJoin(room, null);
            ChampionId champ = ParseBotChampion(null, room.Players.Count);
            AddSingleBotLocked(room, team, champ, now);
        }
    }

    private static void EnsureHost(Room room, Guid userId)
    {
        if (room.HostUserId != userId)
        {
            throw new GameException(StatusCodes.Status403Forbidden, ErrorCode.ROOM_HOST_ONLY, "Chỉ chủ phòng mới có quyền thực hiện thao tác này.");
        }
    }

    private Room FindMemberRoom(Guid userId, string code)
    {
        string normalized = RoomCodeGenerator.Normalize(code);
        if (!rooms.TryGetValue(normalized, out Room? room))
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
        if (!failedJoinsByUser.TryGetValue(userId, out List<DateTimeOffset>? failures))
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
            throw new GameException(StatusCodes.Status429TooManyRequests, ErrorCode.ROOM_JOIN_RATE_LIMITED, "Nhập sai mã/mật khẩu quá nhiều lần, thử lại sau một phút.");
        }
    }

    private void RecordFailedJoin(Guid userId, DateTimeOffset now)
    {
        if (!failedJoinsByUser.TryGetValue(userId, out List<DateTimeOffset>? failures))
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
