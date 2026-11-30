using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moba.Server.Accounts;
using Moba.Server.Chat;
using Moba.Server.Matches;
using Moba.Server.Rooms;

namespace Moba.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/rooms")]
[Produces("application/json")]
public sealed class RoomsController(RoomService roomService, ChatService chatService, MatchService matchService) : ControllerBase
{
    /// <summary>
    /// Phòng công khai còn chỗ (bao gồm phòng có mật khẩu [KHÓA]), mới nhất trước; hỗ trợ tìm kiếm & lọc chế độ.
    /// </summary>
    [HttpGet]
    [ProducesResponseType<List<RoomSummaryResponse>>(StatusCodes.Status200OK)]
    public List<RoomSummaryResponse> ListOpen([FromQuery] string? search = null, [FromQuery] string? mode = null)
    {
        return roomService.ListOpenPublicRooms(search, mode);
    }

    /// <summary>
    /// Phòng người chơi đang ở; 204 nếu không ở phòng nào. Client gọi lúc mở game để vào lại đúng phòng.
    /// </summary>
    [HttpGet("mine")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult GetMine()
    {
        RoomDetailResponse? room = roomService.FindMyRoom(CurrentPlayer.From(User));
        if (room == null)
        {
            return NoContent();
        }
        return Ok(room);
    }

    [HttpPost]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public IActionResult Create(CreateRoomRequest request)
    {
        WinConditions conditions = new WinConditions
        {
            FirstBlood = request.FirstBlood,
            CreepScore100 = request.CreepScore100,
            FirstTower = request.FirstTower
        };
        RoomDetailResponse room = roomService.Create(
            CurrentPlayer.From(User),
            request.Name,
            request.IsPrivate,
            conditions,
            request.Mode,
            request.Password,
            request.FillBots);
        return CreatedAtAction(nameof(Get), new { code = room.Code }, room);
    }

    /// <summary>
    /// Create a solo room for 1v1 vs Bot AI or Practice Tool sandbox.
    /// </summary>
    [HttpPost("solo")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public IActionResult CreateSolo(CreateSoloRoomRequest request)
    {
        RoomDetailResponse room = roomService.CreateSolo(CurrentPlayer.From(User), request.Mode, request.BotChampion);
        return CreatedAtAction(nameof(Get), new { code = room.Code }, room);
    }

    [HttpGet("{code}")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public RoomDetailResponse Get(string code)
    {
        return roomService.GetForMember(CurrentPlayer.From(User), code);
    }

    [HttpPost("{code}/join")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public RoomDetailResponse Join(string code, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] JoinRoomRequest? request = null)
    {
        return roomService.Join(CurrentPlayer.From(User), code, request?.Password, request?.Team);
    }

    [HttpPost("{code}/bots")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse AddBot(string code, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] AddBotRequest? request = null)
    {
        return roomService.AddBot(CurrentPlayer.From(User), code, request?.Team, request?.Champion, request?.FillAll ?? false);
    }

    [HttpDelete("{code}/bots/{botId:guid}")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public RoomDetailResponse RemoveBot(string code, Guid botId)
    {
        return roomService.RemoveBot(CurrentPlayer.From(User), code, botId);
    }

    [HttpPost("{code}/team")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse SwitchTeam(string code, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] SwitchTeamRequest? request = null)
    {
        return roomService.SwitchTeam(CurrentPlayer.From(User), code, request?.Team);
    }

    [HttpPost("{code}/start")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse HostStart(string code, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] StartRoomRequest? request = null)
    {
        return roomService.HostStartMatch(CurrentPlayer.From(User), code, request?.FillBots ?? false);
    }

    [HttpPost("{code}/leave")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult Leave(string code)
    {
        CurrentPlayer player = CurrentPlayer.From(User);
        // Rời phòng giữa trận là đầu hàng: kết thúc trận trước, rồi mới đóng phòng.
        matchService.Surrender(player.UserId);
        roomService.Leave(player, code);
        return NoContent();
    }

    [HttpPost("{code}/pick")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse Pick(string code, PickChampionRequest request)
    {
        return roomService.Pick(CurrentPlayer.From(User), code, request.Champion);
    }

    [HttpPost("{code}/runes")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse SetRunes(string code, SetRunesRequest request)
    {
        return roomService.SetRunes(CurrentPlayer.From(User), code, request.PrimaryTree, request.SecondaryTree, request.Runes, request.Shards);
    }

    [HttpPost("{code}/spells")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse SetSpells(string code, SetSpellsRequest request)
    {
        return roomService.SetSpells(CurrentPlayer.From(User), code, request.SpellD, request.SpellF);
    }

    [HttpPost("{code}/ready")]
    [ProducesResponseType<RoomDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public RoomDetailResponse Ready(string code, SetReadyRequest request)
    {
        return roomService.SetReady(CurrentPlayer.From(User), code, request.Ready);
    }

    /// <summary>
    /// Lịch sử chat của phòng người chơi đang ở.
    /// </summary>
    [HttpGet("mine/chat")]
    [ProducesResponseType<List<ChatEntryResponse>>(StatusCodes.Status200OK)]
    public List<ChatEntryResponse> RoomChatHistory()
    {
        return chatService.RoomHistory(CurrentPlayer.From(User));
    }

    [HttpPost("mine/chat")]
    [ProducesResponseType<ChatEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public ChatEntryResponse SendRoomChat(SendChatRequest request)
    {
        return chatService.SendToRoom(CurrentPlayer.From(User), request.Text);
    }
}
