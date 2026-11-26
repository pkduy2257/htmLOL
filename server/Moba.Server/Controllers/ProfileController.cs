using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moba.Server.Accounts;
using Moba.Server.History;

namespace Moba.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/profile")]
[Produces("application/json")]
public sealed class ProfileController(MatchHistoryService historyService) : ControllerBase
{
    /// <summary>
    /// Hồ sơ của chính mình: tổng thắng thua và 20 trận gần nhất.
    /// </summary>
    [HttpGet("me")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    public Task<ProfileResponse> GetMine(CancellationToken ct)
    {
        return historyService.GetProfileAsync(CurrentPlayer.From(User), ct);
    }
}
