using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Luật đường giữa: đợt lính, trụ, vàng, kinh nghiệm, lên cấp và điều kiện thắng.
/// </summary>
public sealed class LaneTests
{
    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks && !match.IsFinished; index++)
        {
            match.Step();
        }
    }

    private static List<Unit> UnitsOf(MatchSimulation match, UnitKind kind, Team team)
    {
        List<Unit> result = new List<Unit>();
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == kind && unit.Team == team)
            {
                result.Add(unit);
            }
        }
        return result;
    }

    [Fact]
    public void BatDauTran_MoiPheMotTru()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules());

        Assert.Single(UnitsOf(match, UnitKind.Tower, Team.Blue));
        Assert.Single(UnitsOf(match, UnitKind.Tower, Team.Red));
    }

    [Fact]
    public void DotLinhDau_RaDungGio_3CanChien3DanhXa()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false });

        RunSeconds(match, LaneEconomy.FirstWaveSeconds - 0.5f);
        Assert.Empty(UnitsOf(match, UnitKind.Minion, Team.Blue));

        RunSeconds(match, 1f);
        List<Unit> blue = UnitsOf(match, UnitKind.Minion, Team.Blue);
        Assert.Equal(6, blue.Count);
        Assert.Equal(6, UnitsOf(match, UnitKind.Minion, Team.Red).Count);
        int casters = 0;
        foreach (Unit minion in blue)
        {
            if (minion.MinionType == MinionType.Caster)
            {
                casters++;
            }
        }
        Assert.Equal(3, casters);
    }

    [Fact]
    public void DotThuBa_CoXePhao()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false, FirstTowerWins = false });
        bool sawCannon = false;
        int ticks = (int)((LaneEconomy.FirstWaveSeconds + 2 * LaneEconomy.WaveIntervalSeconds + 1f) * SimulationSettings.TicksPerSecond);

        for (int tick = 0; tick < ticks; tick++)
        {
            match.Step();
            foreach (Unit unit in match.Units)
            {
                if (unit.MinionType == MinionType.Cannon)
                {
                    sawCannon = true;
                }
            }
        }

        Assert.True(sawCannon);
    }

    [Fact]
    public void LinhHaiPhe_GapNhauGiuaDuong_DanhNhau()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false });
        bool minionHitMinion = false;

        // Hai đợt lính ra cách đầu bản đồ MinionSpawnOffset, đi cùng tốc độ tới giữa đường rồi giáp mặt.
        float secondsToMeet = (MapLayout.Length * 0.5f - MapLayout.MinionSpawnOffset) / StatsCatalog.ForMinion(MinionType.Melee).MoveSpeed;
        int ticks = (int)((LaneEconomy.FirstWaveSeconds + secondsToMeet + 15f) * SimulationSettings.TicksPerSecond);

        for (int tick = 0; tick < ticks && !minionHitMinion; tick++)
        {
            match.Step();
            foreach (SimEvent simEvent in match.Events)
            {
                if (simEvent.Kind == SimEventKind.AttackLanded)
                {
                    Unit source = match.Find(simEvent.SourceId);
                    Unit target = match.Find(simEvent.TargetId);
                    if (source != null && source.Kind == UnitKind.Minion && (target == null || target.Kind == UnitKind.Minion))
                    {
                        minionHitMinion = true;
                    }
                }
            }
        }

        Assert.True(minionHitMinion);
    }

    [Fact]
    public void Tru_BanTuongDichDungTrongTam_SatThuongTangDan()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnMinions = false });
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        red.Position = new Vec2(MapLayout.TowerOffset + 400f, 0f);
        red.Stats.MaxHealth = 100000f;
        red.Health = 100000f;
        List<float> hits = new List<float>();

        for (int tick = 0; tick < 8 * SimulationSettings.TicksPerSecond; tick++)
        {
            match.Step();
            foreach (SimEvent simEvent in match.Events)
            {
                if (simEvent.Kind == SimEventKind.AttackLanded && simEvent.TargetId == red.Id)
                {
                    hits.Add(simEvent.Amount);
                }
            }
        }

        // Phát đầu 100%, mỗi phát sau thêm 40%, tới phát thứ tư thì chạm trần 220% và giữ nguyên.
        Assert.True(hits.Count >= 5);
        Assert.True(hits[1] > hits[0]);
        float capped = hits[0] * (1f + MatchSimulation.TowerRampPerHit * MatchSimulation.TowerRampMaxHits);
        Assert.Equal(capped, hits[3], 1);
        Assert.Equal(capped, hits[4], 1);
    }

    [Fact]
    public void Tru_UuTienLinhTruocTuong()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { FirstTowerWins = false });
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit redMinion = UnitsOf(match, UnitKind.Minion, Team.Red)[0];
        Unit blueTower = UnitsOf(match, UnitKind.Tower, Team.Blue)[0];
        redMinion.Position = new Vec2(blueTower.Position.X + 300f, 0f);
        red.Position = new Vec2(blueTower.Position.X + 250f, 100f);

        match.Step();
        match.Step();

        Assert.Equal(redMinion.Id, blueTower.OrderTargetId);
    }

    [Fact]
    public void GoiTroGiup_TuongDanhTuongDuoiTru_TruQuaySangTuongGaySu()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { FirstBloodWins = false, FirstTowerWins = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit redMinion = UnitsOf(match, UnitKind.Minion, Team.Red)[0];
        Unit blueTower = UnitsOf(match, UnitKind.Tower, Team.Blue)[0];
        redMinion.Position = new Vec2(blueTower.Position.X + 300f, -200f);
        blue.Position = new Vec2(blueTower.Position.X + 100f, 200f);
        red.Position = new Vec2(blueTower.Position.X + 250f, 200f);
        match.Step();
        Assert.Equal(redMinion.Id, blueTower.OrderTargetId);

        match.Enqueue(red.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = blue.Id });
        RunSeconds(match, 1.5f);

        Assert.Equal(red.Id, blueTower.OrderTargetId);
    }

    [Fact]
    public void AnLinh_DuocVangCongDiemLinhVaKinhNghiem()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit redMinion = UnitsOf(match, UnitKind.Minion, Team.Red)[0];
        redMinion.Health = 5f;
        blue.Position = new Vec2(redMinion.Position.X - 150f, redMinion.Position.Y);
        float goldBefore = blue.Gold;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = redMinion.Id });
        RunSeconds(match, 1f);

        Assert.Equal(1, blue.CreepScore);
        Assert.True(blue.Gold >= goldBefore + LaneEconomy.MinionGold(redMinion.MinionType));
        Assert.True(blue.Experience > 0f);
        Assert.Null(match.Find(redMinion.Id));
    }

    [Fact]
    public void HaGucTuong_DuKinhNghiem_LenCap_ChiSoVaMauTangTheo()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false, SpawnMinions = false, FirstBloodWins = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.LeeSin);
        blue.Position = new Vec2(2500f, 0f);
        red.Position = new Vec2(2700f, 0f);
        red.Health = 1f;
        blue.Health = 300f;
        // Thiếu ít hơn 140 kinh nghiệm để lên cấp 2: một mạng hạ gục là đủ.
        blue.Experience = LaneEconomy.ExperienceForNextLevel(1) - 10f;
        float maxBefore = blue.Stats.MaxHealth;
        float damageBefore = blue.Stats.AttackDamage;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        RunSeconds(match, 1f);

        Assert.Equal(1, blue.Kills);
        Assert.Equal(1, red.Deaths);
        Assert.Equal(2, blue.Level);
        Assert.True(blue.Stats.MaxHealth > maxBefore);
        Assert.True(blue.Stats.AttackDamage > damageBefore);
        // Máu hiện tại tăng đúng bằng phần máu tối đa tăng thêm (đứng ngoài bệ đá nên không hồi máu).
        Assert.Equal(300f + (blue.Stats.MaxHealth - maxBefore), blue.Health, 1);
    }

    [Fact]
    public void PhaTruDau_ThangKhiBatLuat()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnMinions = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit redTower = UnitsOf(match, UnitKind.Tower, Team.Red)[0];
        redTower.Health = 10f;
        redTower.Stats.AttackDamage = 0f;
        blue.Position = new Vec2(redTower.Position.X - 200f, 0f);

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = redTower.Id });
        RunSeconds(match, 2f);

        Assert.True(match.IsFinished);
        Assert.Equal(Team.Blue, match.WinnerTeam);
        Assert.Equal(MatchEndReason.FirstTower, match.EndReason);
    }

    [Fact]
    public void Du100Linh_ThangKhiBatLuat()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnMinions = false, SpawnTowers = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        blue.CreepScore = MatchRules.CreepScoreToWin;

        match.Step();

        Assert.True(match.IsFinished);
        Assert.Equal(MatchEndReason.CreepScore100, match.EndReason);
    }

    [Fact]
    public void VangTheoThoiGian_BatDauTuDotLinhDau()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnMinions = false, SpawnTowers = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        // Nhịp chạm đúng mốc 20 giây đã được cộng vàng, nên cho phép lệch tối đa một nhịp.
        RunSeconds(match, LaneEconomy.FirstWaveSeconds);
        float oneTick = LaneEconomy.PassiveGoldPerSecond / SimulationSettings.TicksPerSecond;
        Assert.InRange(blue.Gold, LaneEconomy.StartingGold, LaneEconomy.StartingGold + oneTick + 0.001f);

        RunSeconds(match, 10f);
        Assert.Equal(LaneEconomy.StartingGold + 10f * LaneEconomy.PassiveGoldPerSecond, blue.Gold, 0);
    }

    [Fact]
    public void ThoiGianHoiSinh_TangTheoCap()
    {
        Assert.True(LaneEconomy.RespawnSeconds(6) > LaneEconomy.RespawnSeconds(1));
        Assert.Equal(8f, LaneEconomy.RespawnSeconds(1));
    }
}
