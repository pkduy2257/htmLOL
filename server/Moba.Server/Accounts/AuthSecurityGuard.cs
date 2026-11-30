using System.Collections.Concurrent;

namespace Moba.Server.Accounts;

/// <summary>
/// In-memory brute-force lockout &amp; registration rate limiter for basic account protection.
/// - Account login lockout: 5 failed attempts within 10 minutes -> 2-minute temporary lock.
/// - Registration IP rate limit: 10 registrations per IP within 10 minutes (skips empty IP from in-memory TestServer).
/// </summary>
public sealed class AuthSecurityGuard(TimeProvider time)
{
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan FailedLoginWindow = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan LoginLockoutDuration = TimeSpan.FromMinutes(2);

    public const int MaxRegistrationsPerIpWindow = 10;
    public static readonly TimeSpan RegistrationWindow = TimeSpan.FromMinutes(10);

    private sealed class LoginFailureState
    {
        public readonly object Gate = new object();
        public int FailedCount;
        public DateTimeOffset WindowStartUtc;
        public DateTimeOffset? LockedUntilUtc;
    }

    private sealed class IpWindowState
    {
        public readonly object Gate = new object();
        public readonly Queue<DateTimeOffset> Timestamps = new Queue<DateTimeOffset>();
    }

    private readonly ConcurrentDictionary<string, LoginFailureState> loginFailures = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, IpWindowState> registrationByIp = new(StringComparer.Ordinal);

    public bool TryGetLoginLockoutRemaining(string normalizedUserName, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!loginFailures.TryGetValue(normalizedUserName, out LoginFailureState? state))
        {
            return false;
        }

        DateTimeOffset now = time.GetUtcNow();
        lock (state.Gate)
        {
            if (state.LockedUntilUtc.HasValue && state.LockedUntilUtc.Value > now)
            {
                remaining = state.LockedUntilUtc.Value - now;
                return true;
            }
            if (state.LockedUntilUtc.HasValue && state.LockedUntilUtc.Value <= now)
            {
                state.LockedUntilUtc = null;
                state.FailedCount = 0;
                state.WindowStartUtc = now;
            }
            return false;
        }
    }

    public bool RecordFailedLogin(string normalizedUserName)
    {
        DateTimeOffset now = time.GetUtcNow();
        LoginFailureState state = loginFailures.GetOrAdd(normalizedUserName, _ => new LoginFailureState { WindowStartUtc = now });
        lock (state.Gate)
        {
            if (now - state.WindowStartUtc > FailedLoginWindow)
            {
                state.FailedCount = 0;
                state.WindowStartUtc = now;
            }
            state.FailedCount++;
            if (state.FailedCount >= MaxFailedLoginAttempts)
            {
                state.LockedUntilUtc = now + LoginLockoutDuration;
                state.FailedCount = 0;
                return true;
            }
            return false;
        }
    }

    public void ClearLoginFailures(string normalizedUserName)
    {
        loginFailures.TryRemove(normalizedUserName, out _);
    }

    public bool TryConsumeRegistrationQuota(string? clientIp)
    {
        if (string.IsNullOrWhiteSpace(clientIp))
        {
            return true;
        }

        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset cutoff = now - RegistrationWindow;
        IpWindowState state = registrationByIp.GetOrAdd(clientIp.Trim(), _ => new IpWindowState());
        lock (state.Gate)
        {
            while (state.Timestamps.Count > 0 && state.Timestamps.Peek() <= cutoff)
            {
                state.Timestamps.Dequeue();
            }
            if (state.Timestamps.Count >= MaxRegistrationsPerIpWindow)
            {
                return false;
            }
            state.Timestamps.Enqueue(now);
            return true;
        }
    }
}
