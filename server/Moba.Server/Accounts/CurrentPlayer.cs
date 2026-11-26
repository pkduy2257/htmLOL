using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Moba.Server.Errors;

namespace Moba.Server.Accounts;

/// <summary>
/// Người chơi của một yêu cầu, lấy từ token đã được middleware xác thực.
/// </summary>
public sealed class CurrentPlayer
{
    public Guid UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public static CurrentPlayer From(ClaimsPrincipal principal)
    {
        string? subject = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        string? userName = principal.FindFirstValue(JwtRegisteredClaimNames.UniqueName);
        Guid userId;
        if (subject == null || userName == null || !Guid.TryParse(subject, out userId))
        {
            throw new GameException(StatusCodes.Status401Unauthorized, ErrorCode.AUTH_INVALID_CREDENTIALS, "Phiên đăng nhập không hợp lệ.");
        }

        return new CurrentPlayer { UserId = userId, UserName = userName };
    }
}
