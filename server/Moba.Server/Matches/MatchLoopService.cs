using System.Diagnostics;
using Moba.Simulation;

namespace Moba.Server.Matches;

/// <summary>
/// Vòng chạy trận: 30 nhịp mỗi giây cho mọi trận. Bộ hẹn giờ của Windows có độ phân giải khoảng 15 ms,
/// nên dùng đồng hồ nhịp để chạy bù theo thời gian thật thay vì tin vào mỗi lần hẹn giờ.
/// </summary>
public sealed class MatchLoopService(MatchService matchService, ILogger<MatchLoopService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(1000.0 / SimulationSettings.TicksPerSecond);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TickClock clock = new TickClock(SimulationSettings.TicksPerSecond, SimulationSettings.MaxTicksPerAdvance);
        Stopwatch stopwatch = Stopwatch.StartNew();
        double lastSeconds = 0;

        using PeriodicTimer timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            double nowSeconds = stopwatch.Elapsed.TotalSeconds;
            int ticks = clock.Advance(nowSeconds - lastSeconds);
            lastSeconds = nowSeconds;

            for (int index = 0; index < ticks; index++)
            {
                try
                {
                    matchService.StepAll();
                }
                catch (Exception exception)
                {
                    // Một lần lỗi không được làm dừng mọi trận đang chạy.
                    logger.LogError(exception, "Lỗi khi chạy nhịp trận.");
                }
            }
        }
    }
}
