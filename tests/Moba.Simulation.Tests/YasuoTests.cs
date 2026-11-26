using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Bộ chiêu của Yasuo: nội tại Nhịp, Bão Kiếm và Tụ Bão, Tường Gió, Quét Kiếm, Trăng Trối.
/// </summary>
public sealed class YasuoTests
{
    private static MatchSimulation NewMatch()
    {
        MatchRules rules = new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnTowers = false,
            SpawnMinions = false
        };
        return new MatchSimulation(rules);
    }

    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)Math.Round(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks; index++)
        {
            match.Step();
        }
    }

    private static void Learn(MatchSimulation match, Unit unit, int level, params AbilitySlot[] slots)
    {
        unit.Level = level;
        unit.Stats = StatsCatalog.ForChampion(unit.Champion, level);
        unit.Health = unit.Stats.MaxHealth;
        foreach (AbilitySlot slot in slots)
        {
            match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = slot });
        }
        match.Step();
    }

    private static void Cast(MatchSimulation match, Unit unit, AbilitySlot slot, Vec2 point, int targetId)
    {
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = slot, Point = point, TargetId = targetId });
    }

    private static Unit Duel(MatchSimulation match, out Unit enemy, float distance)
    {
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        yasuo.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4000f + distance, 0f);
        return yasuo;
    }

    [Fact]
    public void Yasuo_ChiSoGoc_KhongNangLuong_ChonDuocTrongSanh()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);

        Assert.True(ChampionCatalog.IsPlayable(ChampionId.Yasuo));
        Assert.Equal(0f, yasuo.MaxEnergy);
        Assert.Equal(590f, yasuo.Stats.MaxHealth);
        Assert.Equal(175f, yasuo.Stats.AttackRange);
    }

    [Fact]
    public void NoiTai_DiChuyenLapDayNhip_ChiuSatThuongTuongDichThiCoKhien()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit yasuo = Duel(match, out enemy, 300f);
        yasuo.Position = new Vec2(1500f, 0f);
        enemy.Position = new Vec2(5000f, 0f);
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Move, Point = new Vec2(4100f, 0f) });
        RunSeconds(match, 9f);

        Assert.Equal(YasuoKit.MaxFlow, yasuo.Flow, 1);

        enemy.Position = new Vec2(yasuo.Position.X + 120f, 0f);
        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = yasuo.Id });
        RunSeconds(match, 2f);

        Assert.True(yasuo.Flow < YasuoKit.MaxFlow);
        Assert.True(yasuo.Shield > 0f || yasuo.Health >= yasuo.Stats.MaxHealth - 1f || yasuo.ShieldUntilTick > 0);
    }

    [Fact]
    public void Q_Dam_GaySatThuongVaCongDonTuBao_BaDonThiBanLocXoay()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit yasuo = Duel(match, out enemy, 300f);
        Learn(match, yasuo, 1, AbilitySlot.Q);

        Cast(match, yasuo, AbilitySlot.Q, enemy.Position, 0);
        match.Step();

        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
        Assert.Equal(1, yasuo.WindStacks);
        Assert.True(yasuo.AbilityCooldowns[(int)AbilitySlot.Q] > 0f);
        Assert.Equal(0f, yasuo.Energy);

        yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0f;
        Cast(match, yasuo, AbilitySlot.Q, enemy.Position, 0);
        match.Step();
        Assert.Equal(2, yasuo.WindStacks);

        // Lần thứ ba: lốc xoáy bay ra, trúng thì hất tung, và về 0 tầng.
        yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0f;
        enemy.Position = new Vec2(yasuo.Position.X + 800f, 0f);
        float before = enemy.Health;
        Cast(match, yasuo, AbilitySlot.Q, enemy.Position, 0);
        match.Step();
        Assert.Equal(0, yasuo.WindStacks);
        Assert.Contains(match.Projectiles, p => p.Kind == ProjectileKind.Tornado);
        RunSeconds(match, 0.8f);
        Assert.True(enemy.Health < before);
        Assert.True(enemy.IsAirborne);
    }

    [Fact]
    public void Q_KhiDangLuotBangE_QuetHinhTron()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit yasuo = Duel(match, out enemy, 300f);
        Unit side = match.AddChampion(Team.Red, ChampionId.LeeSin);
        side.Position = new Vec2(yasuo.Position.X, 200f);
        Learn(match, yasuo, 3, AbilitySlot.Q, AbilitySlot.E, AbilitySlot.Q);

        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, enemy.Id);
        match.Step();
        Assert.True(yasuo.IsDisplaced);
        Assert.Equal(DisplacementPurpose.SweepingBlade, yasuo.Displacement.Purpose);

        float sideBefore = side.Health;
        Cast(match, yasuo, AbilitySlot.Q, enemy.Position, 0);
        match.Step();

        // Kẻ đứng ngang bên người (ngoài đường đâm thẳng) vẫn trúng vì Q quét tròn.
        Assert.True(side.Health < sideBefore);
    }

    [Fact]
    public void E_LuotXuyenMucTieu_KhoaTrenCungKeDich_CongDonSatThuong()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit yasuo = Duel(match, out enemy, 300f);
        Learn(match, yasuo, 1, AbilitySlot.E);
        float startX = yasuo.Position.X;

        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, enemy.Id);
        RunSeconds(match, 0.6f);

        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
        Assert.True(yasuo.Position.X > enemy.Position.X);
        Assert.Equal(startX + YasuoKit.EDashDistance, yasuo.Position.X, 1);
        Assert.Equal(1, yasuo.SweepStacks);

        // Chưa hết khóa theo mục tiêu thì E lần hai lên cùng kẻ địch bị bỏ qua.
        yasuo.AbilityCooldowns[(int)AbilitySlot.E] = 0f;
        float after = enemy.Health;
        enemy.Position = new Vec2(yasuo.Position.X + 200f, 0f);
        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, enemy.Id);
        RunSeconds(match, 0.2f);
        Assert.Equal(after, enemy.Health, 3);
    }

    [Fact]
    public void W_TuongGio_ChanDanCuaKeDich()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        yasuo.Position = new Vec2(4000f, 0f);
        lee.Position = new Vec2(5600f, 0f);
        Learn(match, yasuo, 1, AbilitySlot.W);
        Learn(match, lee, 1, AbilitySlot.Q);

        // Tường dựng cách Yasuo 400 đơn vị, hướng về phía Lee Sin.
        Cast(match, yasuo, AbilitySlot.W, lee.Position, 0);
        match.Step();
        bool hasWall = false;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.WindWall)
            {
                hasWall = true;
            }
        }
        Assert.True(hasWall);

        Cast(match, lee, AbilitySlot.Q, yasuo.Position, 0);
        RunSeconds(match, 1.2f);

        Assert.Equal(yasuo.Stats.MaxHealth, yasuo.Health);
        Assert.Empty(match.Projectiles);
    }

    [Fact]
    public void W_TuongGio_TanSauBonGiay()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        yasuo.Position = new Vec2(4000f, 0f);
        Learn(match, yasuo, 1, AbilitySlot.W);

        Cast(match, yasuo, AbilitySlot.W, new Vec2(5000f, 0f), 0);
        RunSeconds(match, 4.5f);

        foreach (Unit unit in match.Units)
        {
            Assert.NotEqual(UnitKind.WindWall, unit.Kind);
        }
    }

    [Fact]
    public void R_ChiDungKhiMucTieuDangBiHatLen_DichChuyenGayDamVaDayNhip()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit yasuo = Duel(match, out enemy, 900f);
        Learn(match, yasuo, 6, AbilitySlot.R, AbilitySlot.Q, AbilitySlot.Q, AbilitySlot.Q, AbilitySlot.E);

        // Mục tiêu chưa bị hất lên: chiêu không dùng được.
        Cast(match, yasuo, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();
        Assert.Equal(0f, yasuo.AbilityCooldowns[(int)AbilitySlot.R]);

        Displacement knockup = new Displacement
        {
            From = enemy.Position,
            To = enemy.Position,
            Duration = 1.5f,
            Airborne = true
        };
        enemy.Displacement = knockup;
        yasuo.WindStacks = 2;
        yasuo.WindStacksUntilTick = match.Tick + 500;

        float before = enemy.Health;
        float airTime = knockup.Duration;
        Cast(match, yasuo, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();

        Assert.True(yasuo.AbilityCooldowns[(int)AbilitySlot.R] > 0f);
        Assert.True(Vec2.Distance(yasuo.Position, enemy.Position) < 200f);
        Assert.True(enemy.Health < before);
        Assert.Equal(YasuoKit.MaxFlow, yasuo.Flow);
        Assert.Equal(0, yasuo.WindStacks);
        Assert.Equal(airTime + YasuoKit.RHoldSeconds, enemy.Displacement.Duration, 3);
    }

    [Fact]
    public void YasuoVaZed_KhongBiChonLamMucTieuDanhThuong_ChoPhanThanVaTuongGio()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Red, ChampionId.Zed);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        zed.Position = new Vec2(4500f, 0f);
        yasuo.Position = new Vec2(4300f, 0f);
        Learn(match, zed, 1, AbilitySlot.W);
        Cast(match, zed, AbilitySlot.W, new Vec2(4800f, 0f), 0);
        match.Step();

        Unit? shadow = null;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Shadow)
            {
                shadow = unit;
            }
        }
        Assert.NotNull(shadow);

        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = shadow.Id });
        RunSeconds(match, 1f);

        Assert.True(shadow.IsAlive);
        Assert.Equal(shadow.Stats.MaxHealth, shadow.Health);
    }
}
