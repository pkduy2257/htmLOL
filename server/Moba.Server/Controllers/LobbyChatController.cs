using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moba.Server.Accounts;
using Moba.Server.Chat;

namespace Moba.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/lobby/chat")]
[Produces("application/json")]
public sealed class LobbyChatController(ChatService chatService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<ChatEntryResponse>>(StatusCodes.Status200OK)]
    public List<ChatEntryResponse> History()
    {
        return chatService.LobbyHistory();
    }

    [HttpPost]
    [ProducesResponseType<ChatEntryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public ChatEntryResponse Send(SendChatRequest request)
    {
        return chatService.SendToLobby(CurrentPlayer.From(User), request.Text);
    }
}
