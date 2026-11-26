using System.Net.WebSockets;
using Microsoft.AspNetCore.Mvc;
using Moba.Server.Accounts;
using Moba.Server.Realtime;

namespace Moba.Server.Controllers;

[ApiController]
[Route("ws")]
public sealed class RealtimeController(RealtimeConnectionHandler connectionHandler, RealtimeTicketStore ticketStore) : ControllerBase
{
    /// <summary>
    /// Mở kênh WebSocket nhị phân. Cần vé lấy từ POST /api/v1/auth/realtime-ticket trong tham số ticket.
    /// Thiếu vé hoặc vé hết hạn trả 401; yêu cầu HTTP thường trả 400.
    /// </summary>
    [HttpGet]
    public async Task Connect([FromQuery] string? ticket, CancellationToken ct)
    {
        if (!HttpContext.WebSockets.IsWebSocketRequest)
        {
            HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        CurrentPlayer? player = ticketStore.Redeem(ticket);
        if (player == null)
        {
            HttpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        using WebSocket socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        await connectionHandler.HandleAsync(socket, player, ct);
    }
}
