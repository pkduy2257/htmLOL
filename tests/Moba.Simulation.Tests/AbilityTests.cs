using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Bộ chiêu của Lee Sin, phép bổ trợ, mắt và các tương tác với lính.
/// </summary>
public sealed class AbilityTests
{
    private static MatchSimulation NewMatch(bool withMinions)
    {
        MatchRules rules = new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnTowers = false,
            SpawnMinions = withMinions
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

    /// <summary>Cho tướng lên cấp và học sẵn các chiêu theo thứ tự cho trước.</summary>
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

    private static Unit FirstEnemyMinion(MatchSimulation match, Team enemyOf)
    {
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Minion && unit.Team != enemyOf)
            {
                return unit;
            }
        }
        throw new InvalidOperationException("Chưa có lính.");
    }

    private static Unit FirstAllyMinion(MatchSimulation match, Team team)
    {
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Minion && unit.Team == team)
            {
                return unit;
            }
        }
        throw new InvalidOperationException("Chưa có lính.");
    }

    [Fact]
    public void NangChieu_Cap1HocMotChieu_ChieuCuoiCanCap6()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        Learn(match, lee, 1, AbilitySlot.R, AbilitySlot.Q, AbilitySlot.W);

        Assert.Equal(0, lee.AbilityRanks[(int)AbilitySlot.R]);
        Assert.Equal(1, lee.AbilityRanks[(int)AbilitySlot.Q]);
        Assert.Equal(0, lee.AbilityRanks[(int)AbilitySlot.W]);

        Learn(match, lee, 6, AbilitySlot.R, AbilitySlot.Q, AbilitySlot.Q, AbilitySlot.Q, AbilitySlot.W);
        Assert.Equal(1, lee.AbilityRanks[(int)AbilitySlot.R]);
        Assert.Equal(3, lee.AbilityRanks[(int)AbilitySlot.Q]);
        Assert.Equal(1, lee.AbilityRanks[(int)AbilitySlot.W]);
        // Q đã chạm trần 3 ở cấp 6 nên lần cộng Q thứ ba bị bỏ, còn dư một điểm.
        Assert.Equal(1, MatchSimulation.UnspentSkillPoints(lee));
    }

    [Fact]
    public void Q1_TrungTuong_GaySatThuongDanhDauTonNangLuong_Q2LuotToiVaDanhTiep()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(2000f, 0f);
        enemy.Position = new Vec2(2900f, 0f);
        Learn(match, lee, 1, AbilitySlot.Q);
        float energyBefore = lee.Energy;

        Cast(match, lee, AbilitySlot.Q, enemy.Position, 0);
        RunSeconds(match, 0.7f);

        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
        Assert.True(enemy.ResonateMarkUntilTick >= match.Tick);
        Assert.True(lee.AbilityCooldowns[(int)AbilitySlot.Q] > 0f);
        Assert.True(lee.Energy < energyBefore);
        float afterQ1 = enemy.Health;

        Cast(match, lee, AbilitySlot.Q, Vec2.Zero, 0);
        RunSeconds(match, 1.2f);

        float contact = lee.Stats.Radius + enemy.Stats.Radius;
        Assert.True(Vec2.Distance(lee.Position, enemy.Position) <= contact + 1f);
        Assert.True(enemy.Health < afterQ1);
    }

    [Fact]
    public void Q1_LinhDungTruoc_LinhChanDan()
    {
        MatchSimulation match = NewMatch(true);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit blocker = FirstEnemyMinion(match, Team.Blue);
        lee.Position = new Vec2(2000f, 0f);
        blocker.Position = new Vec2(2400f, 0f);
        enemy.Position = new Vec2(2900f, 0f);
        Learn(match, lee, 1, AbilitySlot.Q);

        Cast(match, lee, AbilitySlot.Q, enemy.Position, 0);
        RunSeconds(match, 0.7f);

        Assert.Equal(enemy.Stats.MaxHealth, enemy.Health);
        Assert.Equal(blocker.Id, lee.ResonateTargetId);
    }

    [Fact]
    public void W_LuotToiLinhPheMinh_NhanKhien()
    {
        MatchSimulation match = NewMatch(true);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit ally = FirstAllyMinion(match, Team.Blue);
        lee.Position = new Vec2(ally.Position.X + 500f, ally.Position.Y);
        Learn(match, lee, 1, AbilitySlot.W);

        Cast(match, lee, AbilitySlot.W, Vec2.Zero, ally.Id);
        RunSeconds(match, 0.6f);

        Assert.True(Vec2.Distance(lee.Position, ally.Position) <= lee.Stats.Radius + ally.Stats.Radius + 60f);
        Assert.Equal(LeeSinKit.WShield[0], lee.Shield, 1);
    }

    [Fact]
    public void W_TuDung_NhanKhienTaiCho_KhienHutSatThuong()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3150f, 0f);
        Learn(match, lee, 1, AbilitySlot.W);

        Cast(match, lee, AbilitySlot.W, Vec2.Zero, 0);
        match.Step();
        Assert.Equal(3000f, lee.Position.X, 1);
        Assert.True(lee.Shield > 0f);

        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = lee.Id });
        RunSeconds(match, 0.6f);

        Assert.Equal(lee.Stats.MaxHealth, lee.Health);
        Assert.True(lee.Shield < LeeSinKit.WShield[0]);
    }

    [Fact]
    public void W2_HutMau_DanhThuongHoiMau()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3150f, 0f);
        Learn(match, lee, 5, AbilitySlot.W, AbilitySlot.W, AbilitySlot.W);
        lee.Health = 200f;

        Cast(match, lee, AbilitySlot.W, Vec2.Zero, 0);
        match.Step();
        Cast(match, lee, AbilitySlot.W, Vec2.Zero, 0);
        match.Step();
        Assert.True(lee.LifestealRatio > 0f);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        RunSeconds(match, 1.5f);

        Assert.True(lee.Health > 200f);
    }

    [Fact]
    public void E_TrungDoiPhuongXungQuanh_E2LamCham()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3250f, 0f);
        Learn(match, lee, 1, AbilitySlot.E);

        Cast(match, lee, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();
        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
        Assert.True(lee.RecastUntilTick[(int)AbilitySlot.E] > 0);

        Cast(match, lee, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();
        float startX = enemy.Position.X;
        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.Move, Point = new Vec2(6000f, 0f) });
        RunSeconds(match, 1f);

        float moved = enemy.Position.X - startX;
        Assert.True(moved < enemy.Stats.MoveSpeed * 0.95f);
    }

    [Fact]
    public void E_KhongTrungAi_KhongDuocBamLanHai()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        match.AddChampion(Team.Red, ChampionId.LeeSin);
        Learn(match, lee, 1, AbilitySlot.E);

        Cast(match, lee, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();

        Assert.Equal(0, lee.RecastUntilTick[(int)AbilitySlot.E]);
    }

    [Fact]
    public void R_DaTuongBayRa700_BiHatTungKhongLamGiDuoc_VaVaoLinhPheNoThiLinhCungBiHatTung()
    {
        MatchSimulation match = NewMatch(true);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit enemyMinion = FirstEnemyMinion(match, Team.Blue);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3200f, 0f);
        enemyMinion.Position = new Vec2(3500f, 0f);
        Learn(match, lee, 6, AbilitySlot.R);

        Cast(match, lee, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();
        Assert.True(enemy.IsAirborne);
        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.Move, Point = new Vec2(0f, 0f) });
        RunSeconds(match, 0.2f);
        Assert.True(enemyMinion.IsAirborne || !enemyMinion.IsAlive);

        RunSeconds(match, 0.5f);
        Assert.False(enemy.IsAirborne);
        Assert.Equal(3200f + LeeSinKit.RKnockbackDistance, enemy.Position.X, 5);
        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
    }

    [Fact]
    public void R_MucTieuQuaXa_KhongDungDuoc()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3800f, 0f);
        Learn(match, lee, 6, AbilitySlot.R);

        Cast(match, lee, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();

        Assert.False(enemy.IsAirborne);
        Assert.Equal(0f, lee.AbilityCooldowns[(int)AbilitySlot.R]);
    }

    [Fact]
    public void ThieuNangLuong_KhongDungDuocChieu_NangLuongTuHoi()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Learn(match, lee, 1, AbilitySlot.E);
        lee.Energy = 10f;

        Cast(match, lee, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();
        Assert.Equal(0f, lee.AbilityCooldowns[(int)AbilitySlot.E]);

        RunSeconds(match, 2f);
        Assert.Equal(30f, lee.Energy, 0);
    }

    [Fact]
    public void NoiTai_SauChieu_HaiDonDanhHoiNangLuong()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3150f, 0f);
        Learn(match, lee, 1, AbilitySlot.E);

        Cast(match, lee, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();
        Assert.Equal(LeeSinKit.FlurryAttacks, lee.FlurryStacks);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        RunSeconds(match, 2.5f);

        Assert.Equal(0, lee.FlurryStacks);
    }

    [Fact]
    public void TocBien_DichToiDa400_HoiChieu300Giay()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(4000f, 0f) });
        match.Step();

        Assert.Equal(3400f, lee.Position.X, 1);
        Assert.True(lee.FlashCooldown > 290f);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(5000f, 0f) });
        match.Step();
        Assert.Equal(3400f, lee.Position.X, 1);
    }

    [Fact]
    public void ThieuDot_GaySatThuongChuanTrong5Giay_HaGucTinhChoNguoiDung()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3400f, 0f);
        float total = LeeSinKit.IgniteTotalDamage(1);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ignite, TargetId = enemy.Id });
        RunSeconds(match, 6f);
        Assert.Equal(enemy.Stats.MaxHealth - total, enemy.Health, 0);

        lee.IgniteCooldown = 0f;
        enemy.Health = 20f;
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ignite, TargetId = enemy.Id });
        RunSeconds(match, 3f);
        Assert.False(enemy.IsAlive);
        Assert.Equal(1, lee.Kills);
    }

    [Fact]
    public void Mat_CamDuocHaiLan_NapLaiSau60Giay_LuotWToiMat()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        Learn(match, lee, 1, AbilitySlot.W);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.PlaceWard, Point = new Vec2(3500f, 200f) });
        match.Step();
        Unit? ward = null;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Ward)
            {
                ward = unit;
            }
        }
        Assert.NotNull(ward);
        Assert.Equal(1, lee.WardCharges);

        Cast(match, lee, AbilitySlot.W, Vec2.Zero, ward.Id);
        RunSeconds(match, 0.6f);
        Assert.True(Vec2.Distance(lee.Position, ward.Position) <= lee.Stats.Radius + ward.Stats.Radius + 60f);
        Assert.True(lee.Shield > 0f);

        RunSeconds(match, LeeSinKit.WardRechargeSeconds);
        Assert.Equal(2, lee.WardCharges);
    }

    [Fact]
    public void Mat_BiDanhBaLanThiVo()
    {
        MatchSimulation match = NewMatch(false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        enemy.Position = new Vec2(3300f, 0f);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.PlaceWard, Point = new Vec2(3200f, 0f) });
        match.Step();
        int wardId = 0;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Ward)
            {
                wardId = unit.Id;
            }
        }

        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = wardId });
        RunSeconds(match, 6f);

        Assert.Null(match.Find(wardId));
    }
}
