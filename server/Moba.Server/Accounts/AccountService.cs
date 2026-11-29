using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moba.Server.Data;
using Moba.Server.Data.Entities;
using Moba.Server.Errors;

namespace Moba.Server.Accounts;

/// <summary>
/// Đăng ký tự do và đăng nhập bằng tên với mật khẩu.
/// Bảo mật tối thiểu: PasswordHasher (PBKDF2-SHA512), chống brute-force lockout, chống timing user enumeration,
/// kiểm tra độ mạnh mật khẩu tối thiểu (chữ + số, không trùng tên) và rate limit đăng ký theo IP.
/// </summary>
public sealed partial class AccountService(
    GameDbContext dbContext,
    TokenService tokenService,
    TimeProvider time,
    AuthSecurityGuard securityGuard)
{
    public const int MinPasswordLength = 8;

    private readonly PasswordHasher<User> passwordHasher = new PasswordHasher<User>();
    private static readonly User DummyUser = new User { UserName = "__dummy__", NormalizedUserName = "__DUMMY__" };
    private static readonly string DummyPasswordHash = new PasswordHasher<User>().HashPassword(DummyUser, "DummyTimingGuard!2026");

    /// <summary>
    /// Tạo tài khoản mới (đăng ký tự do, không cần mã mời).
    /// Lỗi: VALIDATION_FAILED (tên hoặc mật khẩu sai quy tắc), AUTH_USERNAME_TAKEN (tên đã có người dùng),
    /// AUTH_TOO_MANY_ATTEMPTS (đăng ký quá nhanh từ cùng IP).
    /// </summary>
    public async Task<AuthResult> RegisterAsync(string userName, string password, string? inviteCode, CancellationToken ct, string? clientIp = null)
    {
        string trimmedName = userName.Trim();
        ValidateUserName(trimmedName);
        ValidatePassword(password, trimmedName);

        if (!securityGuard.TryConsumeRegistrationQuota(clientIp))
        {
            throw new GameException(
                StatusCodes.Status429TooManyRequests,
                ErrorCode.AUTH_TOO_MANY_ATTEMPTS,
                "Bạn đã tạo quá nhiều tài khoản trong thời gian ngắn. Vui lòng thử lại sau ít phút.");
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

        dbContext.Set<User>().Add(user);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai người đăng ký cùng tên trong cùng lúc: chỉ index unique chặn được.
            throw new GameException(StatusCodes.Status409Conflict, ErrorCode.AUTH_USERNAME_TAKEN, "Tên này vừa được người khác dùng.");
        }

        return BuildResult(user);
    }

    /// <summary>
    /// Lỗi: AUTH_INVALID_CREDENTIALS khi sai tên hoặc mật khẩu (không nói rõ sai phần nào),
    /// AUTH_TOO_MANY_ATTEMPTS khi nhập sai mật khẩu quá 5 lần liên tiếp.
    /// </summary>
    public async Task<AuthResult> LoginAsync(string userName, string password, CancellationToken ct)
    {
        string normalizedName = userName.Trim().ToUpperInvariant();
        if (securityGuard.TryGetLoginLockoutRemaining(normalizedName, out TimeSpan remaining))
        {
            int waitSeconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
            throw new GameException(
                StatusCodes.Status429TooManyRequests,
                ErrorCode.AUTH_TOO_MANY_ATTEMPTS,
                $"Nhập sai mật khẩu quá nhiều lần. Vui lòng thử lại sau {waitSeconds} giây.");
        }

        User? user = await dbContext.Set<User>()
            .FirstOrDefaultAsync(item => item.NormalizedUserName == normalizedName, ct);
        if (user == null)
        {
            // Constant-work verification prevents timing-based username enumeration.
            passwordHasher.VerifyHashedPassword(DummyUser, DummyPasswordHash, password);
            securityGuard.RecordFailedLogin(normalizedName);
            throw InvalidCredentials();
        }

        PasswordVerificationResult verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            bool lockedNow = securityGuard.RecordFailedLogin(normalizedName);
            if (lockedNow)
            {
                throw new GameException(
                    StatusCodes.Status429TooManyRequests,
                    ErrorCode.AUTH_TOO_MANY_ATTEMPTS,
                    "Nhập sai mật khẩu quá nhiều lần. Tài khoản tạm khóa 2 phút để bảo vệ.");
            }
            throw InvalidCredentials();
        }
        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = passwordHasher.HashPassword(user, password);
            await dbContext.SaveChangesAsync(ct);
        }

        securityGuard.ClearLoginFailures(normalizedName);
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

    private static void ValidatePassword(string password, string userName)
    {
        if (password.Length < MinPasswordLength)
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, "Mật khẩu cần ít nhất " + MinPasswordLength + " ký tự.");
        }
        bool hasLetter = false;
        bool hasDigit = false;
        for (int i = 0; i < password.Length; i++)
        {
            char c = password[i];
            if (char.IsLetter(c)) hasLetter = true;
            else if (char.IsDigit(c)) hasDigit = true;
        }
        if (!hasLetter || !hasDigit)
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, "Mật khẩu cần có ít nhất 1 chữ cái và 1 chữ số.");
        }
        if (string.Equals(password.Trim(), userName, StringComparison.OrdinalIgnoreCase))
        {
            throw new GameException(StatusCodes.Status400BadRequest, ErrorCode.VALIDATION_FAILED, "Mật khẩu không được trùng với tên đăng nhập.");
        }
    }

    private static GameException InvalidCredentials()
    {
        return new GameException(StatusCodes.Status401Unauthorized, ErrorCode.AUTH_INVALID_CREDENTIALS, "Sai tên đăng nhập hoặc mật khẩu.");
    }

    [GeneratedRegex("^[A-Za-z0-9_]{3,20}$")]
    private static partial Regex UserNamePattern();
}
