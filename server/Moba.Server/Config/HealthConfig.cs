using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Moba.Server.Config;

/// <summary>
/// Chia kiểm tra sức khỏe thành hai mức: liveness chỉ cần tiến trình còn chạy,
/// readiness cần thêm kết nối được cơ sở dữ liệu.
/// </summary>
public static class HealthConfig
{
    public const string ReadyTag = "ready";

    public static HealthCheckOptions CreateLiveOptions()
    {
        HealthCheckOptions options = new HealthCheckOptions();
        options.Predicate = SkipAllChecks;
        return options;
    }

    public static HealthCheckOptions CreateReadyOptions()
    {
        HealthCheckOptions options = new HealthCheckOptions();
        options.Predicate = IsReadyCheck;
        return options;
    }

    private static bool SkipAllChecks(HealthCheckRegistration registration)
    {
        return false;
    }

    private static bool IsReadyCheck(HealthCheckRegistration registration)
    {
        return registration.Tags.Contains(ReadyTag);
    }
}
