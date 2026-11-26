using Moba.Server.Chat;
using Moba.Server.Matches;

namespace Moba.Server.Rooms;

/// <summary>
/// Chạy nền mỗi nửa giây: phòng hết đếm ngược thì mở trận, đóng phòng chờ bỏ không,
/// dọn lịch sử chat của phòng đã đóng.
/// </summary>
public sealed class RoomMaintenanceService(
    RoomService roomService,
    ChatService chatService,
    MatchService matchService,
    ILogger<RoomMaintenanceService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                List<MatchStartRequest> started = roomService.Tick();
                foreach (MatchStartRequest request in started)
                {
                    matchService.Start(request);
                }
                chatService.PruneClosedRooms();
            }
            catch (Exception exception)
            {
                // Một lần lỗi không được làm dừng hẳn việc dọn phòng.
                logger.LogError(exception, "Lỗi khi dọn phòng định kỳ.");
            }
        }
    }
}
