using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moba.Server.Data;
using Moba.Server.Data.Entities;
using Moba.Server.Errors;

namespace Moba.Server.Accounts;

/// <summary>
/// Đăng ký bằng mã mời và đăng nhập bằng tên với mật khẩu. Mật khẩu băm bằng PasswordHasher của ASP.NET Core.
/// </summary>
public sealed partial class AccountService(GameDbContext dbContext, TokenService tokenService, TimeProvider time)
{
    public const int MinPasswordLength = 8;

    private readonly PasswordHasher<User> passwordHasher = new PasswordHasher<User>();

    /// <summary>
    /// Tạo tài khoản và dùng hết mã mời trong cùng một lần lưu.
    /// Lỗi: VALIDATION_FAILED (tên hoặc mật khẩu sai quy tắc), AUTH_INVITE_INVALID (mã không có hoặc đã dùng),
    /// AUTH_USERNAME_TAKEN (tên đã có người dùng).
    /// </summary>
    public async Task<AuthResult> RegisterAsync(string userName, string password, string inviteCode, CancellationToken ct)
    {
        string trimmedName = userName.Trim();
        ValidateUserName(trimmedName);
        ValidatePassword(password);

        string normalizedInvite = inviteCode.Trim().ToUpperInvariant();
        InviteCode? invite = await dbContext.Set<InviteCode>()
            .FirstOrDefaultAsync(item => item.Code == normalizedInvite, ct);
        if (invite == null || invite.UsedAt != null)
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.AUTH_INVITE_INVALID, "Mã mời không đúng hoặc đã được dùng.");
        }

        string normalizedName = trimmedName.ToUpperInvariant();
        bool taken = await dbContext.Set<User>().AnyAsync(item => item.NormalizedUserName == normalizedName, ct);
        if (taken)
        {
            throw new GameException(StatusCodes.Status409Conflict, ErrorCode.AUTH_USERNAME_TAKEN, "Tên này đã có người dùng.");
        }

        DateTimeOffset now = time.GetUtcNow();
        User user = new User
        {
            UserName = trimmedName,
            NormalizedUserName = normalizedName,
            CreatedAt = now
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);

        invite.UsedAt = now;
        invite.UsedByUserId = user.Id;
        dbContext.Set<User>().Add(user);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai người đăng ký cùng tên hoặc cùng mã mời trong cùng lúc: chỉ index unique chặn được.
            throw new GameException(StatusCodes.Status409Conflict, ErrorCode.AUTH_USERNAME_TAKEN, "Tên hoặc mã mời vừa được người khác dùng.");
        }

        return BuildResult(user);
    }

    /// <summary>
    /// Lỗi: AUTH_INVALID_CREDENTIALS khi sai tên hoặc mật khẩu (không nói rõ sai phần nào).
    /// </summary>
    public async Task<AuthResult> LoginAsync(string userName, string password, CancellationToken ct)
    {
        string normalizedName = userName.Trim().ToUpperInvariant();
        User? user = await dbContext.Set<User>()
            .FirstOrDefaultAsync(item => item.NormalizedUserName == normalizedName, ct);
        if (user == null)
        {
            throw InvalidCredentials();
        }

        PasswordVerificationResult verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            throw InvalidCredentials();
        }
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            await dbContext.SaveChangesAsync(ct);
        }

        return BuildResult(user);
    }

    private AuthResult BuildResult(User user)
    {
        IssuedToken token = tokenService.Issue(user);
        return new AuthResult
        {
            UserId = user.Id,
            UserName = user.UserName,
            AccessToken = token.Token,
            ExpiresAt = token.ExpiresAt
        };
    }

    private static void ValidateUserName(string userName)
    {
        if (!UserNamePattern().IsMatch(userName))
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, "Tên dài 3-20 ký tự, chỉ gồm chữ không dấu, số và dấu gạch dưới.");
        }
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < MinPasswordLength)
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, "Mật khẩu cần ít nhất " + MinPasswordLength + " ký tự.");
        }
    }

    private static GameException InvalidCredentials()
    {
        return new GameException(StatusCodes.Status401Unauthorized, ErrorCode.AUTH_INVALID_CREDENTIALS, "Sai tên đăng nhập hoặc mật khẩu.");
    }

    [GeneratedRegex("^[A-Za-z0-9_]{3,20}$")]
    private static partial Regex UserNamePattern();
}
