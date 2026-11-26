using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Cửa hàng: mua bán ở bệ đá, chỉ số cộng từ trang bị, bình máu, hút máu từ trang bị.
/// </summary>
public sealed class ShopTests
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

    private static void Buy(MatchSimulation match, Unit unit, byte itemId)
    {
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = itemId });
        match.Step();
    }

    [Fact]
    public void Mua_OBeDa_TruVangCongChiSo()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        float adBefore = lee.Stats.AttackDamage;

        Buy(match, lee, 2);

        Assert.Equal(LaneEconomy.StartingGold - 350, lee.Gold, 0);
        Assert.Equal(adBefore + 10f, lee.Stats.AttackDamage, 2);
        Assert.Equal(10f, lee.Stats.BonusAttackDamage, 2);
        Assert.Equal(2, lee.Inventory[0]);
    }

    [Fact]
    public void Mua_NgoaiBeDa_KhongDuoc()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);

        Buy(match, lee, 2);

        Assert.Equal(LaneEconomy.StartingGold, lee.Gold, 0);
        Assert.Equal(0, lee.Inventory[0]);
    }

    [Fact]
    public void Mua_KhongDuVang_KhongDuoc()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        Buy(match, lee, 37);

        Assert.Equal(0, lee.Inventory[0]);
    }

    [Fact]
    public void Mua_DoMau_MauHienTaiTangTheo_Ban_Nhan70PhanTram()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        float maxBefore = lee.Stats.MaxHealth;

        Buy(match, lee, 4);
        Assert.Equal(maxBefore + 150f, lee.Stats.MaxHealth, 1);
        Assert.Equal(maxBefore + 150f, lee.Health, 1);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.SellItem, TargetId = 0 });
        match.Step();
        Assert.Equal(LaneEconomy.StartingGold - 400 + 280, lee.Gold, 0);
        Assert.Equal(maxBefore, lee.Stats.MaxHealth, 1);
    }

    [Fact]
    public void BinhMau_XepChong_UongThiHoiMauDan()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Buy(match, lee, ItemCatalog.HealthPotionId);
        Buy(match, lee, ItemCatalog.HealthPotionId);
        Assert.Equal(2, lee.InventoryCounts[0]);

        lee.Position = new Vec2(3000f, 0f);
        lee.Health = 300f;
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 0 });
        for (int tick = 0; tick < 16 * SimulationSettings.TicksPerSecond; tick++)
        {
            match.Step();
        }

        Assert.Equal(300f + ItemCatalog.PotionHeal, lee.Health, 0);
        Assert.Equal(1, lee.InventoryCounts[0]);
    }

    [Fact]
    public void Mua_KhiDangChoHoiSinh_DuocMua()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Position = new Vec2(3000f, 0f);
        lee.State = UnitState.Dead;
        lee.RespawnRemaining = 10f;

        Buy(match, lee, 3);

        Assert.Equal(3, lee.Inventory[0]);
    }

    [Fact]
    public void LenCap_GiuChiSoTrangBi()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Buy(match, lee, 2);
        lee.Position = new Vec2(2500f, 0f);
        enemy.Position = new Vec2(2700f, 0f);
        enemy.Health = 1f;
        lee.Experience = LaneEconomy.ExperienceForNextLevel(1) - 10f;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        for (int tick = 0; tick < SimulationSettings.TicksPerSecond; tick++)
        {
            match.Step();
        }

        Assert.Equal(2, lee.Level);
        Assert.Equal(StatsCatalog.ForChampion(ChampionId.LeeSin, 2).AttackDamage + 10f, lee.Stats.AttackDamage, 2);
    }

    [Fact]
    public void HutMauTuTrangBi_DanhThuongHoiMau()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        lee.Gold = 2000f;
        Buy(match, lee, 22);
        Assert.Equal(22, lee.Inventory[0]);
        lee.Position = new Vec2(2500f, 0f);
        enemy.Position = new Vec2(2650f, 0f);
        lee.Health = 200f;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        for (int tick = 0; tick < 2 * SimulationSettings.TicksPerSecond; tick++)
        {
            match.Step();
        }

        Assert.True(lee.Health > 200f);
    }
}
