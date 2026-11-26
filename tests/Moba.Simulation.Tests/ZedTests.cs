using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Bộ chiêu của Zed: nội tại, Phi Tiêu Sắc Lẻm, Phân Thân Bóng Tối (đặt và đổi chỗ), Đường Kiếm Bóng Tối, Dấu Ấn Tử Thần.
/// </summary>
public sealed class ZedTests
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
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        zed.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4000f + distance, 0f);
        return zed;
    }

    private static Unit ShadowOf(MatchSimulation match, int kind)
    {
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Shadow && unit.ShadowKind == kind)
            {
                return unit;
            }
        }
        return null!;
    }

    [Fact]
    public void Zed_ChiSoGoc_CoNangLuong200_ChonDuocTrongSanh()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);

        Assert.True(ChampionCatalog.IsPlayable(ChampionId.Zed));
        Assert.Equal(200f, zed.MaxEnergy);
        Assert.Equal(654f, zed.Stats.MaxHealth);
    }

    [Fact]
    public void Q_PhiTieu_TrungKeDichDauTienGayTronSatThuong_TonNangLuong()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 700f);
        Learn(match, zed, 1, AbilitySlot.Q);
        float energyBefore = zed.Energy;

        Cast(match, zed, AbilitySlot.Q, enemy.Position, 0);
        match.Step();
        Assert.Contains(match.Projectiles, p => p.Kind == ProjectileKind.Shuriken);
        RunSeconds(match, 0.7f);

        Assert.True(enemy.Health < enemy.Stats.MaxHealth);
        // Năng lượng bị trừ phí Q, cộng chút hồi trong lúc phi tiêu bay.
        Assert.True(zed.Energy < energyBefore - ZedKit.QCost[0] + 15f);
        Assert.True(zed.Energy >= energyBefore - ZedKit.QCost[0]);
        Assert.True(zed.AbilityCooldowns[(int)AbilitySlot.Q] > 0f);
        Assert.Empty(match.Projectiles);
    }

    [Fact]
    public void Q_PhiTieuXuyen_KeThuHaChiuMotPhanSatThuong()
    {
        MatchSimulation match = NewMatch();
        Unit first;
        Unit zed = Duel(match, out first, 400f);
        Unit second = match.AddChampion(Team.Red, ChampionId.LeeSin);
        second.Position = new Vec2(4800f, 0f);
        Learn(match, zed, 1, AbilitySlot.Q);

        Cast(match, zed, AbilitySlot.Q, second.Position, 0);
        RunSeconds(match, 0.9f);

        float firstLost = first.Stats.MaxHealth - first.Health;
        float secondLost = second.Stats.MaxHealth - second.Health;
        Assert.True(firstLost > 0f);
        Assert.True(secondLost > 0f);
        // Cùng giáp và máu, nên kẻ thứ hai mất khoảng 60% so với kẻ thứ nhất.
        Assert.Equal(firstLost * ZedKit.QPassthroughRatio, secondLost, 1);
    }

    [Fact]
    public void W_DatPhanThan_ThiTrungPhanThanTungPhiTieuCungLuc_RoiDoiCho()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 1200f);
        Learn(match, zed, 3, AbilitySlot.W, AbilitySlot.Q, AbilitySlot.Q);

        Cast(match, zed, AbilitySlot.W, new Vec2(4600f, 0f), 0);
        match.Step();
        Unit shadow = ShadowOf(match, 1);
        Assert.NotNull(shadow);
        Assert.Equal(4600f, shadow.Position.X, 1);
        Assert.True(zed.RecastUntilTick[(int)AbilitySlot.W] >= match.Tick);

        // Q: Zed và phân thân cùng ném, tức hai phi tiêu.
        Cast(match, zed, AbilitySlot.Q, enemy.Position, 0);
        match.Step();
        int shurikens = 0;
        foreach (Projectile projectile in match.Projectiles)
        {
            if (projectile.Kind == ProjectileKind.Shuriken)
            {
                shurikens++;
            }
        }
        Assert.Equal(2, shurikens);

        // W lần hai: đổi chỗ với phân thân.
        RunSeconds(match, 1f);
        Vec2 zedBefore = zed.Position;
        Vec2 shadowBefore = shadow.Position;
        Cast(match, zed, AbilitySlot.W, Vec2.Zero, 0);
        match.Step();
        Assert.Equal(shadowBefore.X, zed.Position.X, 1);
        Assert.Equal(zedBefore.X, shadow.Position.X, 1);
        Assert.Equal(0L, zed.RecastUntilTick[(int)AbilitySlot.W]);
    }

    [Fact]
    public void W_PhanThanTanSauNamGiayRuoi()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        zed.Position = new Vec2(4000f, 0f);
        Learn(match, zed, 1, AbilitySlot.W);

        Cast(match, zed, AbilitySlot.W, new Vec2(4600f, 0f), 0);
        RunSeconds(match, 5.6f);

        Assert.Null(ShadowOf(match, 1));
        Assert.Equal(0, zed.ShadowWId);
    }

    [Fact]
    public void E_QuetQuanhZedVaPhanThan_SatThuongMotLan_PhanThanQuetThiLamCham()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 150f);
        Learn(match, zed, 3, AbilitySlot.E, AbilitySlot.W, AbilitySlot.E);

        // Phân thân đặt ngay chỗ kẻ địch: cả Zed và phân thân cùng quét trúng.
        Cast(match, zed, AbilitySlot.W, enemy.Position, 0);
        match.Step();
        float before = enemy.Health;
        float energyBefore = zed.Energy;
        Cast(match, zed, AbilitySlot.E, Vec2.Zero, 0);
        match.Step();

        float expected = ZedKit.EDamage[1];
        float lost = before - enemy.Health;
        // Một lần sát thương duy nhất dù trúng hai nhát quét.
        Assert.True(lost > 0f);
        Assert.True(lost < expected);
        Assert.True(enemy.SlowEndTick > match.Tick);
        Assert.True(enemy.SlowStrength > ZedKit.ESlow[1]);
        // Hai nhát trúng cùng một kẻ: nội tại của W hồi năng lượng (trừ phí E).
        Assert.True(zed.Energy > energyBefore - ZedKit.ECost);
    }

    [Fact]
    public void R_LuotToiTuongDich_KhacDauRoiNoSauBaGiay()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 500f);
        Learn(match, zed, 6, AbilitySlot.R);
        Vec2 startPosition = zed.Position;

        Cast(match, zed, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();

        Assert.True(zed.AbilityCooldowns[(int)AbilitySlot.R] > 0f);
        Assert.True(Vec2.Distance(zed.Position, enemy.Position) < 200f);
        Unit shadow = ShadowOf(match, 2);
        Assert.NotNull(shadow);
        Assert.Equal(startPosition.X, shadow.Position.X, 1);
        Assert.True(enemy.DeathMarkUntilTick > match.Tick);

        // Đánh thường lên mục tiêu trong lúc có dấu, rồi dấu nổ.
        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        RunSeconds(match, 2f);
        float beforePop = enemy.Health;
        Assert.True(beforePop < enemy.Stats.MaxHealth);

        RunSeconds(match, 1.5f);
        Assert.Equal(0L, enemy.DeathMarkUntilTick);
        Assert.True(enemy.Health < beforePop);
    }

    [Fact]
    public void R_LanHai_DoiChoVoiPhanThanCuaR()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 500f);
        Learn(match, zed, 6, AbilitySlot.R);
        Vec2 startPosition = zed.Position;

        Cast(match, zed, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();
        Vec2 nearEnemy = zed.Position;

        // Trong 0.5 giây đầu R2 bị khóa theo chuẩn LMHT.
        Cast(match, zed, AbilitySlot.R, Vec2.Zero, 0);
        match.Step();
        Assert.Equal(nearEnemy.X, zed.Position.X, 1);

        // Sau 0.5 giây bấm R2 đổi chỗ thành công với phân thân R.
        RunSeconds(match, ZedKit.RSwapDelaySeconds + 0.05f);
        Cast(match, zed, AbilitySlot.R, Vec2.Zero, 0);
        match.Step();

        Assert.Equal(startPosition.X, zed.Position.X, 1);
        Unit shadow = ShadowOf(match, 2);
        Assert.NotNull(shadow);
        Assert.Equal(nearEnemy.X, shadow.Position.X, 1);
    }

    [Fact]
    public void NoiTai_DanhThuongLenTuongDuoiNuaMau_GayThemSatThuongPhepMotLanMoiMuoiGiay()
    {
        MatchSimulation match = NewMatch();
        Unit enemy;
        Unit zed = Duel(match, out enemy, 150f);
        enemy.Health = enemy.Stats.MaxHealth * 0.4f;
        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });

        float start = enemy.Health;
        RunSeconds(match, 1.6f);
        float firstWindow = start - enemy.Health;
        Assert.True(firstWindow > 0f);
        Assert.True(zed.PassiveLockUntilTick.ContainsKey(enemy.Id));

        // Trong mười giây khóa không có thêm sát thương phép từ nội tại: các đòn sau chỉ là đòn đánh thường.
        long lock1 = zed.PassiveLockUntilTick[enemy.Id];
        RunSeconds(match, 2f);
        Assert.Equal(lock1, zed.PassiveLockUntilTick[enemy.Id]);
    }
}
