using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moba.Server.Accounts;
using Moba.Server.Realtime;

namespace Moba.Server.Controllers;

[ApiController]
[Route("api/v1/auth")]
[Produces("application/json")]
public sealed class AuthController(AccountService accountService, RealtimeTicketStore ticketStore) : ControllerBase
{
    /// <summary>
    /// Đăng ký bằng mã mời, trả token để dùng ngay.
    /// </summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AuthResult> Register(RegisterRequest request, CancellationToken ct)
    {
        return accountService.RegisterAsync(request.UserName, request.Password, request.InviteCode, ct);
    }

    [HttpPost("login")]
    [ProducesResponseType<AuthResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<AuthResult> Login(LoginRequest request, CancellationToken ct)
    {
        return accountService.LoginAsync(request.UserName, request.Password, ct);
    }

    /// <summary>
    /// Đổi token lấy vé mở WebSocket (dùng một lần, hết hạn sau 30 giây).
    /// </summary>
    [Authorize]
    [HttpPost("realtime-ticket")]
    [ProducesResponseType<RealtimeTicket>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public RealtimeTicket IssueRealtimeTicket()
    {
        CurrentPlayer player = CurrentPlayer.From(User);
        return ticketStore.Issue(player);
    }
}
