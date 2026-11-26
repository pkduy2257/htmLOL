using Moba.Simulation;

namespace Moba.Simulation.Tests;

public sealed class MatchSimulationTests
{
    private static MatchSimulation NewMatch(bool firstBloodWins)
    {
        MatchRules rules = new MatchRules { FirstBloodWins = firstBloodWins, CreepScore100Wins = false, FirstTowerWins = false, SpawnMinions = false, SpawnTowers = false };
        return new MatchSimulation(rules);
    }

    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks; index++)
        {
            match.Step();
        }
    }

    private static PlayerCommand MoveTo(float x, float y)
    {
        return new PlayerCommand { Kind = CommandKind.Move, Point = new Vec2(x, y) };
    }

    [Fact]
    public void Champion_XuatHienOBeDaPheMinh()
    {
        MatchSimulation match = NewMatch(true);

        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);

        Assert.True(MapLayout.IsInOwnFountain(Team.Blue, blue.Position));
        Assert.True(MapLayout.IsInOwnFountain(Team.Red, red.Position));
        Assert.Equal(blue.Stats.MaxHealth, blue.Health);
    }

    [Fact]
    public void Move_DiDungTocDoMoiGiay()
    {
        MatchSimulation match = NewMatch(true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        float startX = blue.Position.X;

        match.Enqueue(blue.Id, MoveTo(5000f, 0f));
        RunSeconds(match, 1f);

        Assert.Equal(startX + blue.Stats.MoveSpeed, blue.Position.X, 1);
        Assert.Equal(UnitState.Moving, blue.State);
    }

    [Fact]
    public void Move_DiemNgoaiBanDo_DungLaiOMepHanhLang()
    {
        MatchSimulation match = NewMatch(true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        match.Enqueue(blue.Id, MoveTo(300f, 5000f));
        RunSeconds(match, 5f);

        Assert.Equal(MapLayout.HalfWidth - blue.Stats.Radius, blue.Position.Y, 1);
        Assert.Equal(UnitState.Idle, blue.State);
    }

    [Fact]
    public void Attack_NgoaiTam_DuoiTheoRoiDanh()
    {
        MatchSimulation match = NewMatch(false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(1500f, 0f);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        RunSeconds(match, 6f);

        Assert.True(red.Health < red.Stats.MaxHealth);
        float edgeDistance = Vec2.Distance(blue.Position, red.Position) - blue.Stats.Radius - red.Stats.Radius;
        Assert.True(edgeDistance <= blue.Stats.AttackRange + 0.5f);
    }

    [Fact]
    public void Attack_SatThuongGiamTheoGiap_DungTocDanh()
    {
        MatchSimulation match = NewMatch(false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(blue.Position.X + 200f, 0f);
        float expectedPerHit = MatchSimulation.PhysicalDamage(blue.Stats.AttackDamage, red.Stats.Armor);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        int landed = 0;
        for (int tick = 0; tick < 10 * SimulationSettings.TicksPerSecond; tick++)
        {
            match.Step();
            foreach (SimEvent simEvent in match.Events)
            {
                if (simEvent.Kind == SimEventKind.AttackLanded)
                {
                    landed++;
                    Assert.Equal(expectedPerHit, simEvent.Amount, 3);
                }
            }
        }

        // 0,651 đòn mỗi giây trong 10 giây: 6 hoặc 7 đòn tùy lúc bắt đầu.
        Assert.InRange(landed, 6, 7);
    }

    [Fact]
    public void Move_TrongLucVungTay_HuyDonDanh()
    {
        MatchSimulation match = NewMatch(false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(blue.Position.X + 200f, 0f);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        match.Step();
        Assert.True(blue.IsWindingUp);

        match.Enqueue(blue.Id, MoveTo(100f, 0f));
        RunSeconds(match, 1f);

        Assert.Equal(red.Stats.MaxHealth, red.Health);
    }

    [Fact]
    public void Kill_MangDau_KetThucTranKhiBatLuat()
    {
        MatchSimulation match = NewMatch(true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(blue.Position.X + 200f, 0f);
        red.Health = 10f;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        RunSeconds(match, 2f);

        Assert.True(match.IsFinished);
        Assert.Equal(Team.Blue, match.WinnerTeam);
        Assert.Equal(MatchEndReason.FirstBlood, match.EndReason);
    }

    [Fact]
    public void Kill_KhongBatLuatMangDau_HoiSinhOBeDa()
    {
        MatchSimulation match = NewMatch(false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(3000f, 0f);
        blue.Position = new Vec2(2800f, 0f);
        red.Health = 10f;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        RunSeconds(match, 1f);
        Assert.Equal(UnitState.Dead, red.State);
        Assert.False(match.IsFinished);

        RunSeconds(match, LaneEconomy.RespawnSeconds(1));

        Assert.True(red.IsAlive);
        Assert.Equal(red.Stats.MaxHealth, red.Health);
        Assert.True(MapLayout.IsInOwnFountain(Team.Red, red.Position));
    }

    [Fact]
    public void Recall_Du8Giay_VeBeDa()
    {
        MatchSimulation match = NewMatch(true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        blue.Position = new Vec2(3000f, 0f);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Recall });
        RunSeconds(match, MatchRules.RecallDuration + 0.1f);

        Assert.True(MapLayout.IsInOwnFountain(Team.Blue, blue.Position));
        Assert.Equal(UnitState.Idle, blue.State);
    }

    [Fact]
    public void Recall_BiDanhTrungGiuaChung_BiHuy()
    {
        MatchSimulation match = NewMatch(false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        blue.Position = new Vec2(3000f, 0f);
        red.Position = new Vec2(3200f, 0f);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Recall });
        match.Enqueue(red.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = blue.Id });
        RunSeconds(match, 2f);

        Assert.NotEqual(UnitState.Recalling, blue.State);
        Assert.Equal(3000f, blue.Position.X, 1);
    }

    [Fact]
    public void BeDa_HoiMauKhiDungTrong()
    {
        MatchSimulation match = NewMatch(true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        blue.Health = 100f;

        RunSeconds(match, 1f);

        Assert.Equal(100f + blue.Stats.MaxHealth * MapLayout.FountainHealPercentPerSecond, blue.Health, 0);
    }

    [Fact]
    public void Attack_DongDoi_BiBoQua()
    {
        MatchSimulation match = NewMatch(true);
        Unit first = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit second = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        match.Enqueue(first.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = second.Id });
        RunSeconds(match, 2f);

        Assert.Equal(second.Stats.MaxHealth, second.Health);
    }
}
