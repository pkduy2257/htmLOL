using Moba.Simulation;

namespace Moba.Simulation.Tests;

public sealed class TickClockTests
{
    [Fact]
    public void Advance_MotGiayChiaNhieuKhungHinh_ChayDungSoNhipCauHinh()
    {
        TickClock clock = new TickClock(SimulationSettings.TicksPerSecond, SimulationSettings.MaxTicksPerAdvance);

        int totalTicks = 0;
        for (int frame = 0; frame < 60; frame++)
        {
            totalTicks += clock.Advance(1.0 / 60);
        }

        Assert.Equal(SimulationSettings.TicksPerSecond, totalTicks);
        Assert.Equal(SimulationSettings.TicksPerSecond, clock.CurrentTick);
    }

    [Fact]
    public void Advance_ThoiGianNhoHonMotNhip_KhongChayNhipNao()
    {
        TickClock clock = new TickClock(30, 5);

        int ticks = clock.Advance(0.01);

        Assert.Equal(0, ticks);
    }

    [Fact]
    public void Advance_BiKhungLau_ChiChayToiDaSoNhipChoPhepVaBoPhanDu()
    {
        TickClock clock = new TickClock(30, 5);

        int ticksAfterStall = clock.Advance(2.0);
        int ticksNextFrame = clock.Advance(0.0);

        Assert.Equal(5, ticksAfterStall);
        Assert.Equal(0, ticksNextFrame);
    }

    [Fact]
    public void Advance_ThoiGianAm_NemLoi()
    {
        TickClock clock = new TickClock(30, 5);

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1));
    }
}
