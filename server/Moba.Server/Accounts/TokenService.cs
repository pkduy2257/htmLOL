using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Moba.Server.Data.Entities;

namespace Moba.Server.Accounts;

/// <summary>
/// Phát token JWT cho người chơi sau khi đăng ký hoặc đăng nhập.
/// </summary>
public sealed class TokenService(IOptions<JwtSettings> options, TimeProvider time)
{
    public IssuedToken Issue(User user)
    {
        JwtSettings settings = options.Value;
        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset expiresAt = now.AddMinutes(settings.AccessTokenMinutes);

        List<Claim> claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.UserName)
        };

        SymmetricSecurityKey key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey));
        SecurityTokenDescriptor descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        JsonWebTokenHandler handler = new JsonWebTokenHandler();
        string token = handler.CreateToken(descriptor);
        return new IssuedToken { Token = token, ExpiresAt = expiresAt };
    }
}
