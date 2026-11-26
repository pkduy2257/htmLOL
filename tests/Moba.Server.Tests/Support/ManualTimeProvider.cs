namespace Moba.Server.Tests.Support;

/// <summary>
/// Đồng hồ do test điều khiển, để kiểm tra đếm ngược và thời gian chờ mà không phải ngủ thật.
/// </summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset now = new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow()
    {
        return now;
    }

    public void Advance(TimeSpan duration)
    {
        now = now.Add(duration);
    }
}
