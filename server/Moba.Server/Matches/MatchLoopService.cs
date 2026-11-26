using System.Diagnostics;
using System.Runtime.InteropServices;
using Moba.Simulation;

namespace Moba.Server.Matches;

/// <summary>
/// Vòng chạy trận 60 Hz (16.667 ms/tick) ổn định trên Windows &amp; Linux [STEP-06B]:
/// - Không busy-spin 100% CPU: dùng PeriodicTimer độ mịn cao (4 ms) + TickClock tích lũy chính xác theo Stopwatch.
/// - Trên Windows nâng độ phân giải multimedia timer lên 1 ms trong suốt vòng chạy (timeBeginPeriod/timeEndPeriod)
///   để PeriodicTimer phát nhịp 16.67 ms đều đặn thay vì bị gom 15.6 ms / 31.2 ms.
/// - Đo ServerTickMs (avg &amp; P99) mỗi tick để kiểm soát ngân sách &lt;= 2.0 ms.
/// </summary>
public sealed class MatchLoopService(MatchService matchService, ILogger<MatchLoopService> logger) : BackgroundService
{
    private static readonly TimeSpan WakeInterval = TimeSpan.FromMilliseconds(4);

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint uPeriod);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool timerBoosted = false;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                timerBoosted = TimeBeginPeriod(1) == 0;
            }
            catch
            {
                timerBoosted = false;
            }
        }

        try
        {
            TickClock clock = new TickClock(SimulationSettings.TicksPerSecond, SimulationSettings.MaxTicksPerAdvance);
            Stopwatch wallClock = Stopwatch.StartNew();
            Stopwatch stepClock = new Stopwatch();
            double lastSeconds = 0;

            using PeriodicTimer timer = new PeriodicTimer(WakeInterval);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                double nowSeconds = wallClock.Elapsed.TotalSeconds;
                int ticks = clock.Advance(nowSeconds - lastSeconds);
                lastSeconds = nowSeconds;

                for (int index = 0; index < ticks; index++)
                {
                    stepClock.Restart();
                    try
                    {
                        matchService.StepAll();
                    }
                    catch (Exception exception)
                    {
                        // Một lần lỗi không được làm dừng mọi trận đang chạy.
                        logger.LogError(exception, "Lỗi khi chạy nhịp trận.");
                    }
                    finally
                    {
                        stepClock.Stop();
                        matchService.ReportServerTickMs((float)stepClock.Elapsed.TotalMilliseconds);
                    }
                }
            }
        }
        finally
        {
            if (timerBoosted)
            {
                try
                {
                    TimeEndPeriod(1);
                }
                catch
                {
                    // Ignore cleanup error on shutdown
                }
            }
        }
    }
}
