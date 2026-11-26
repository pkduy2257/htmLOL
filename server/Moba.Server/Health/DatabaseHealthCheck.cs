using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moba.Server.Data;

namespace Moba.Server.Health;

/// <summary>
/// Readiness chỉ đạt khi mở được kết nối tới database, để bộ cân bằng tải không chuyển người chơi
/// vào một server không lưu được tài khoản và lịch sử trận.
/// </summary>
public sealed class DatabaseHealthCheck(GameDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        bool canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        if (canConnect)
        {
            return HealthCheckResult.Healthy();
        }
        return HealthCheckResult.Unhealthy("Không kết nối được cơ sở dữ liệu.");
    }
}
