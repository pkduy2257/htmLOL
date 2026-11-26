using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Hệ thống đồ: công thức ghép tự động, giày một đôi, và hiệu ứng của đồ lên tướng và lính
/// (Cull, hút máu toàn phần, Vết thương sâu, Xẻ giáp, Đâm, tăng tốc kỹ năng).
/// </summary>
public sealed class ItemSystemTests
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

    private static void Give(MatchSimulation match, Unit unit, params byte[] itemIds)
    {
        for (int index = 0; index < itemIds.Length; index++)
        {
            unit.Inventory[index] = itemIds[index];
            unit.InventoryCounts[index] = 1;
        }
        match.RecalculateStats(unit);
    }

    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks && !match.IsFinished; index++)
        {
            match.Step();
        }
    }

    /// <summary>
    /// Cho kẻ đánh đánh thường vào mục tiêu trong một khoảng thời gian, trả về sát thương từng đòn trúng.
    /// </summary>
    private static List<float> Attack(MatchSimulation match, Unit attacker, Unit target, float seconds)
    {
        List<float> amounts = new List<float>();
        match.Enqueue(attacker.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = target.Id });
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks; index++)
        {
            match.Step();
            foreach (SimEvent simEvent in match.Events)
            {
                if (simEvent.Kind == SimEventKind.AttackLanded && simEvent.SourceId == attacker.Id)
                {
                    amounts.Add(simEvent.Amount);
                }
            }
        }
        return amounts;
    }

    private static void FaceOff(Unit attacker, Unit target)
    {
        attacker.Position = new Vec2(2500f, 0f);
        target.Position = new Vec2(2650f, 0f);
    }

    // ----- Danh mục -----

    [Fact]
    public void DanhMuc_MoiLinhKienTonTai_GiaGhepKhongAm_BoMaCu()
    {
        foreach (ItemDefinition item in ItemCatalog.All)
        {
            foreach (byte componentId in item.Components)
            {
                Assert.NotNull(ItemCatalog.Find(componentId));
            }
            Assert.True(item.RecipeCost >= 0, item.Name + " có công thức rẻ hơn linh kiện");
        }
        for (byte retired = 9; retired <= 15; retired++)
        {
            Assert.Null(ItemCatalog.Find(retired));
        }
        Assert.Equal(350, ItemCatalog.Find(26).RecipeCost);
        Assert.Equal(225, ItemCatalog.Find(36).RecipeCost);
    }

    // ----- Ghép đồ -----

    [Fact]
    public void GhepPhage_LayLinhKien_ChiTraPhanThieu()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Gold = 2000f;
        float healthBefore = lee.Stats.MaxHealth;

        Buy(match, lee, 4);
        Buy(match, lee, 2);
        Buy(match, lee, 26);

        Assert.Equal(26, lee.Inventory[0]);
        Assert.Equal(0, lee.Inventory[1]);
        Assert.Equal(2000f - 400f - 350f - 350f, lee.Gold, 0);
        Assert.Equal(healthBefore + 200f, lee.Stats.MaxHealth, 1);
        Assert.Equal(15f, lee.Stats.BonusAttackDamage, 1);
    }

    [Fact]
    public void GiaGhep_TruGiaLinhKienDangCo()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Give(match, lee, 4);

        PurchasePlan plan = ItemCatalog.PlanPurchase(lee.Inventory, lee.InventoryCounts, ItemCatalog.Find(26));

        Assert.Equal(700, plan.Cost);
        Assert.Equal(new int[] { 0 }, plan.ConsumedSlots.ToArray());
    }

    [Fact]
    public void GhepNhieuTang_RiuCheDen_LayCaLinhKienCon()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Give(match, lee, 4, 2, 4, 18, 16);

        PurchasePlan plan = ItemCatalog.PlanPurchase(lee.Inventory, lee.InventoryCounts, ItemCatalog.Find(36));
        Assert.Equal(3000 - (400 + 350 + 400 + 250 + 875), plan.Cost);
        Assert.Equal(5, plan.ConsumedSlots.Count);

        lee.Gold = plan.Cost;
        Buy(match, lee, 36);

        Assert.Equal(36, lee.Inventory[0]);
        for (int slot = 1; slot < ItemCatalog.InventorySlots; slot++)
        {
            Assert.Equal(0, lee.Inventory[slot]);
        }
        Assert.Equal(0f, lee.Gold, 0);
        Assert.Equal(45f, lee.Stats.BonusAttackDamage, 1);
        Assert.Equal(20f, lee.ItemAbilityHaste, 1);
    }

    [Fact]
    public void TuiDay_VanGhepDuoc_NhungMuaMonKhacThiKhong()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Gold = 3000f;
        Give(match, lee, 2, 4, 3, 3, 3, 3);

        Buy(match, lee, 26);

        Assert.Equal(26, lee.Inventory[0]);
        Assert.Equal(0, lee.Inventory[1]);

        Give(match, lee, 3, 3, 3, 3, 3, 3);
        float goldBefore = lee.Gold;
        Buy(match, lee, 23);

        Assert.Equal(3, lee.Inventory[0]);
        Assert.Equal(goldBefore, lee.Gold, 0);
    }

    [Fact]
    public void BanMonDaGhep_Nhan70PhanTramGiaMon()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Give(match, lee, 26);
        float goldBefore = lee.Gold;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.SellItem, TargetId = 0 });
        match.Step();

        Assert.Equal(goldBefore + 770f, lee.Gold, 0);
        Assert.Equal(0, lee.Inventory[0]);
    }

    // ----- Giày -----

    [Fact]
    public void Giay_ChiGiuMotDoi_NangCapTuDoiDangCo()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        lee.Gold = 5000f;

        Buy(match, lee, 6);
        Buy(match, lee, 6);
        Assert.Equal(6, lee.Inventory[0]);
        Assert.Equal(0, lee.Inventory[1]);

        Buy(match, lee, 5);
        Buy(match, lee, 5);
        Buy(match, lee, 32);
        Assert.Equal(32, lee.Inventory[0]);
        Assert.Equal(45f, lee.Stats.MoveSpeed - StatsCatalog.ForChampion(ChampionId.LeeSin, 1).MoveSpeed, 1);

        Buy(match, lee, 35);
        for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
        {
            Assert.NotEqual(35, lee.Inventory[slot]);
        }
    }

    // ----- Cull và lính -----

    [Fact]
    public void Cull_TuHaLinh_ThemMotVang()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Give(match, blue, 23);
        Unit redMinion = FirstMinion(match, Team.Red);
        redMinion.Health = 5f;
        blue.Position = new Vec2(redMinion.Position.X - 150f, redMinion.Position.Y);
        float goldBefore = blue.Gold;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = redMinion.Id });
        RunSeconds(match, 1f);

        Assert.Equal(1, blue.CreepScore);
        Assert.Equal(1, blue.MinionKillGoldCount);
        Assert.True(blue.Gold >= goldBefore + LaneEconomy.MinionGold(redMinion.MinionType) + 1);
    }

    [Fact]
    public void Cull_DuMotTramLinh_NhanThem350VangMotLan()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Give(match, blue, 23);
        blue.MinionKillGoldCount = 99;
        Unit redMinion = FirstMinion(match, Team.Red);
        redMinion.Health = 5f;
        blue.Position = new Vec2(redMinion.Position.X - 150f, redMinion.Position.Y);
        float goldBefore = blue.Gold;

        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = redMinion.Id });
        RunSeconds(match, 1f);

        Assert.Equal(100, blue.MinionKillGoldCount);
        Assert.True(blue.Gold >= goldBefore + LaneEconomy.MinionGold(redMinion.MinionType) + 1 + 350);

        // Đã đủ số lính: lính kế tiếp không còn thưởng thêm.
        Unit nextMinion = FirstMinion(match, Team.Red);
        nextMinion.Health = 5f;
        blue.Position = new Vec2(nextMinion.Position.X - 150f, nextMinion.Position.Y);
        goldBefore = blue.Gold;
        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = nextMinion.Id });
        RunSeconds(match, 1f);

        Assert.Equal(100, blue.MinionKillGoldCount);
        Assert.True(blue.Gold < goldBefore + LaneEconomy.MinionGold(nextMinion.MinionType) + 50);
    }

    [Fact]
    public void BanCull_TienDoDemLinhVeKhong()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Give(match, lee, 23);
        lee.MinionKillGoldCount = 40;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.SellItem, TargetId = 0 });
        match.Step();

        Assert.Equal(0, lee.MinionKillGoldCount);
        Assert.Equal(0, lee.ItemMinionKillGold);
    }

    [Fact]
    public void Cull_ThuHoach_MoiDonDanhHoi3Mau()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, lee, 23);
        FaceOff(lee, enemy);
        lee.Health = 200f;

        List<float> hits = Attack(match, lee, enemy, 2f);

        Assert.True(hits.Count >= 1);
        Assert.Equal(200f + 3f * hits.Count, lee.Health, 1);
    }

    // ----- Hiệu ứng lên tướng -----

    [Fact]
    public void KiemTapSu_HutMauToanPhan_HoiTheoMoiSatThuong()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, lee, 8);
        FaceOff(lee, enemy);
        lee.Health = 200f;

        List<float> hits = Attack(match, lee, enemy, 2f);

        float total = 0f;
        foreach (float amount in hits)
        {
            total += amount;
        }
        Assert.True(hits.Count >= 1);
        Assert.Equal(200f + total * 0.025f, lee.Health, 1);
    }

    [Fact]
    public void CungCong_MoiDonDanhGayThem15SatThuongVatLy()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, lee, 29);
        FaceOff(lee, enemy);

        List<float> hits = Attack(match, lee, enemy, 2f);

        Assert.True(hits.Count >= 1);
        float expected = MatchSimulation.PhysicalDamage(lee.Stats.AttackDamage + 15f, enemy.Stats.Armor);
        Assert.Equal(expected, hits[0], 2);
    }

    [Fact]
    public void LoiGoiDaoPhu_DanhTrungTuong_GiamHoiMau40PhanTram()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, lee, 28);
        FaceOff(lee, enemy);

        List<float> hits = Attack(match, lee, enemy, 2f);

        Assert.True(hits.Count >= 1);
        Assert.Equal(0.4f, enemy.GrievousRatio, 3);
        Assert.True(enemy.GrievousUntilTick >= match.Tick);
    }

    [Fact]
    public void VetThuongSau_GiamLuongMauBinhMauHoi()
    {
        MatchSimulation match = NewMatch();
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Buy(match, enemy, ItemCatalog.HealthPotionId);
        enemy.Position = new Vec2(3000f, 0f);
        enemy.Health = 300f;
        enemy.GrievousRatio = 0.4f;
        enemy.GrievousUntilTick = match.Tick + 100000;

        match.Enqueue(enemy.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 0 });
        RunSeconds(match, 16f);

        Assert.Equal(300f + ItemCatalog.PotionHeal * 0.6f, enemy.Health, 0);
    }

    [Fact]
    public void RiuCheDen_XeGiapTungDon_ChiLenTuong_KhongLenLinh()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, lee, 36);
        FaceOff(lee, enemy);

        List<float> hits = Attack(match, lee, enemy, 4f);

        Assert.True(hits.Count >= 2);
        Assert.True(hits[1] > hits[0]);
        Assert.True(enemy.ArmorShredStacks >= 2 && enemy.ArmorShredStacks <= 5);

        MatchSimulation lane = new MatchSimulation(new MatchRules { SpawnTowers = false });
        Unit blue = lane.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunSeconds(lane, LaneEconomy.FirstWaveSeconds + 0.1f);
        Give(lane, blue, 36);
        Unit minion = FirstMinion(lane, Team.Red);
        minion.Health = 5000f;
        blue.Position = new Vec2(minion.Position.X - 150f, minion.Position.Y);
        lane.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = minion.Id });
        RunSeconds(lane, 1.5f);

        Assert.Equal(0, minion.ArmorShredStacks);
    }

    [Fact]
    public void TangTocKyNang_HoiChieuTroiNhanhHon()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Give(match, lee, 36);
        lee.AbilityCooldowns[0] = 10f;

        RunSeconds(match, 1f);

        Assert.Equal(10f - 1.2f, lee.AbilityCooldowns[0], 1);
    }

    private static Unit FirstMinion(MatchSimulation match, Team team)
    {
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Minion && unit.Team == team)
            {
                return unit;
            }
        }
        throw new System.InvalidOperationException("Chưa có lính nào để thử.");
    }
}
