using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Ngọc bổ trợ: danh mục năm hệ, mảnh ngọc, kiểm hợp lệ trang ngọc và hiệu ứng trong trận của các ngọc đã làm.
/// </summary>
public sealed class RuneTests
{
    private static MatchSimulation NewMatch(bool towers, bool minions)
    {
        MatchRules rules = new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnTowers = towers,
            SpawnMinions = minions
        };
        return new MatchSimulation(rules);
    }

    private static void Equip(MatchSimulation match, Unit unit, int primary, int secondary, params int[] runes)
    {
        RunePage page = new RunePage { PrimaryTree = primary, SecondaryTree = secondary, Runes = runes };
        Assert.Null(RuneCatalog.Validate(page));
        match.ApplyRunePage(unit, page);
    }

    /// <summary>Trang Áp Đảo chủ đạo với hệ phụ Kiên Định (Tàn Phá Hủy Diệt, Kiểm Soát Điều Kiện).</summary>
    private static void EquipDomination(MatchSimulation match, Unit unit, int keystone, int row2, int row3, int row4)
    {
        Equip(match, unit, RuneCatalog.Domination, RuneCatalog.Resolve, keystone, row2, row3, row4, RuneCatalog.Demolish, RuneCatalog.Conditioning);
    }

    private static void Face(Unit attacker, Unit target)
    {
        attacker.Position = new Vec2(2500f, 0f);
        target.Position = new Vec2(2650f, 0f);
    }

    private static void BigHealth(Unit unit)
    {
        unit.Stats.MaxHealth = 5000f;
        unit.Health = 5000f;
    }

    /// <summary>Chạy một khoảng thời gian, gom mọi sự kiện của từng nhịp vào danh sách.</summary>
    private static List<SimEvent> Run(MatchSimulation match, float seconds)
    {
        List<SimEvent> log = new List<SimEvent>();
        int ticks = (int)Math.Round(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks; index++)
        {
            match.Step();
            foreach (SimEvent simEvent in match.Events)
            {
                log.Add(simEvent);
            }
        }
        return log;
    }

    private static int CountRune(List<SimEvent> log, int runeId)
    {
        int count = 0;
        foreach (SimEvent simEvent in log)
        {
            if (simEvent.Kind == SimEventKind.RuneTriggered && (int)simEvent.Amount == runeId)
            {
                count++;
            }
        }
        return count;
    }

    private static List<float> AttackDamages(List<SimEvent> log, int attackerId)
    {
        List<float> amounts = new List<float>();
        foreach (SimEvent simEvent in log)
        {
            if (simEvent.Kind == SimEventKind.AttackLanded && simEvent.SourceId == attackerId)
            {
                amounts.Add(simEvent.Amount);
            }
        }
        return amounts;
    }

    private static void Attack(MatchSimulation match, Unit attacker, Unit target)
    {
        match.Enqueue(attacker.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = target.Id });
    }

    // ----- Danh mục và trang ngọc -----

    [Fact]
    public void DanhMuc_NamHe_MoiHeBonHang_MaKhongTrung()
    {
        Assert.Equal(5, RuneCatalog.Trees.Count);
        HashSet<int> seen = new HashSet<int>();
        foreach (RuneDefinition rune in RuneCatalog.All)
        {
            Assert.True(seen.Add(rune.Id), "mã ngọc trùng: " + rune.Name);
            Assert.True(RuneCatalog.IsTree(rune.TreeId));
            Assert.InRange(rune.Row, 1, 4);
        }
        foreach (int tree in RuneCatalog.Trees)
        {
            for (int row = 1; row <= 4; row++)
            {
                Assert.True(RuneCatalog.RowOf(tree, row).Count >= 3, "hệ " + tree + " hàng " + row + " thiếu ngọc");
            }
        }
        Assert.Equal(4, RuneCatalog.RowOf(RuneCatalog.Sorcery, 1).Count);
        Assert.Equal(4, RuneCatalog.RowOf(RuneCatalog.Precision, 1).Count);
        Assert.Equal(62, RuneCatalog.All.Count);
    }

    [Fact]
    public void TrangMacDinh_MoiHe_HopLe()
    {
        foreach (int tree in RuneCatalog.Trees)
        {
            Assert.Null(RuneCatalog.Validate(RuneCatalog.DefaultPage(tree)));
        }
    }

    [Fact]
    public void TrangNgoc_SaiLuat_BiTuChoi()
    {
        RunePage sameTree = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        sameTree.SecondaryTree = RuneCatalog.Domination;
        Assert.NotNull(RuneCatalog.Validate(sameTree));

        RunePage wrongRow = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        int swap = wrongRow.Runes[1];
        wrongRow.Runes[1] = wrongRow.Runes[2];
        wrongRow.Runes[2] = swap;
        Assert.NotNull(RuneCatalog.Validate(wrongRow));

        RunePage sameRow = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        sameRow.Runes[5] = RuneCatalog.RowOf(sameRow.SecondaryTree, 2)[1].Id;
        Assert.NotNull(RuneCatalog.Validate(sameRow));

        RunePage keystoneSecondary = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        keystoneSecondary.Runes[4] = RuneCatalog.RowOf(keystoneSecondary.SecondaryTree, 1)[0].Id;
        Assert.NotNull(RuneCatalog.Validate(keystoneSecondary));

        RunePage shortPage = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        shortPage.Runes = new int[3];
        Assert.NotNull(RuneCatalog.Validate(shortPage));
    }

    [Fact]
    public void ApDungTrangSai_KhongMangNgocNao()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        RunePage bad = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        bad.Runes[0] = 1;
        match.ApplyRunePage(lee, bad);
        Assert.False(MatchSimulation.HasRune(lee, RuneCatalog.Electrocute));
        Assert.Equal(0, lee.RuneIds[0]);
    }

    // ----- Áp Đảo -----

    [Fact]
    public void SocDien_BaDonTrongBaGiay_GayThemSatThuong_HoiChieu20Giay()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.Electrocute, RuneCatalog.CheapShot, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        lee.Stats.AttackSpeed = 4f;
        BigHealth(enemy);
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 3f);

        Assert.Equal(1, CountRune(log, RuneCatalog.Electrocute));
    }

    [Fact]
    public void ThuThapHacAm_MucTieuDuoi50PhanTramMau_GayThemVaThuHon()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.DarkHarvest, RuneCatalog.CheapShot, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        Face(lee, enemy);
        enemy.Health = 1f;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.True(CountRune(log, RuneCatalog.DarkHarvest) >= 1);
        Assert.Equal(1, lee.Rune.Souls);
        Assert.Equal(1, lee.Kills);
    }

    [Fact]
    public void MuaKiem_BaDonDau_TangTocDanhVaGayChuan_RoiHoiChieu()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.HailOfBlades, RuneCatalog.CheapShot, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        BigHealth(enemy);
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 10f);

        Assert.Equal(3, CountRune(log, RuneCatalog.HailOfBlades));
    }

    [Fact]
    public void PhatBanDonGian_MucTieuBiLamCham_GayThemSatThuongChuan()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.DarkHarvest, RuneCatalog.CheapShot, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        BigHealth(enemy);
        Face(lee, enemy);
        enemy.SlowStrength = 0.5f;
        enemy.SlowStartTick = match.Tick;
        enemy.SlowEndTick = match.Tick + 300;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.Equal(1, CountRune(log, RuneCatalog.CheapShot));
    }

    [Fact]
    public void ViMau_GayDameTuong_HoiMau()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.DarkHarvest, RuneCatalog.TasteOfBlood, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        BigHealth(enemy);
        Face(lee, enemy);
        lee.Health = 200f;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.Equal(1, CountRune(log, RuneCatalog.TasteOfBlood));
        Assert.True(lee.Health >= 200f + 16f);
    }

    [Fact]
    public void TacDongBatCho_SauTocBien_GayThemSatThuongChuan()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.DarkHarvest, RuneCatalog.SuddenImpact, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        BigHealth(enemy);
        lee.Position = new Vec2(2300f, 0f);
        enemy.Position = new Vec2(2650f, 0f);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(2500f, 0f) });
        match.Step();
        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.Equal(1, CountRune(log, RuneCatalog.SuddenImpact));
    }

    [Fact]
    public void ThoSanKhoBau_HaGucTuongLanDau_ThemVang_VaTichDonThoSan()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipDomination(match, lee, RuneCatalog.DarkHarvest, RuneCatalog.CheapShot, RuneCatalog.SixthSense, RuneCatalog.TreasureHunter);
        Face(lee, enemy);
        enemy.Health = 1f;
        float goldBefore = lee.Gold;

        Attack(match, lee, enemy);
        Run(match, 2f);

        Assert.Equal(1, lee.Rune.BountyStacks);
        Assert.True(lee.Gold >= goldBefore + LaneEconomy.ChampionKillGold + 50f);
    }

    // ----- Pháp Thuật -----

    [Fact]
    public void ThienThachBiAn_KyNangTrungTuong_ThaThienThach()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.Transcendence,
            RuneCatalog.Scorch, RuneCatalog.Demolish, RuneCatalog.Conditioning);
        BigHealth(enemy);
        Face(lee, enemy);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = AbilitySlot.E });
        match.Step();

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
        List<SimEvent> log = Run(match, 1f);

        Assert.Equal(1, CountRune(log, RuneCatalog.ArcaneComet));
    }

    [Fact]
    public void XungKichBaoTo_GayDuMauTrongBaGiay_TangTocDiChuyen()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.PhaseRush, RuneCatalog.NullifyingOrb, RuneCatalog.Transcendence,
            RuneCatalog.Scorch, RuneCatalog.Demolish, RuneCatalog.Conditioning);
        Face(lee, enemy);
        enemy.Stats.MaxHealth = 100f;
        enemy.Health = 100f;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.Equal(1, CountRune(log, RuneCatalog.PhaseRush));
        Assert.True(lee.Rune.PhaseActiveUntil > match.Tick);
        Assert.Equal(0.40f, lee.Rune.MoveSpeedRatio, 2);
    }

    [Fact]
    public void TapTrungTuyetDoi_TrenBayMuoiPhanTramMau_ThemSMCK_DuoiThiMat()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.AbsoluteFocus,
            RuneCatalog.Scorch, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        match.Step();
        Assert.Equal(1.8f, lee.Rune.AdaptiveAttackDamage, 2);

        lee.Health = lee.Stats.MaxHealth * 0.5f;
        match.Step();
        Assert.Equal(0f, lee.Rune.AdaptiveAttackDamage, 2);
    }

    [Fact]
    public void CuongPhongTichTu_MuoiPhut_ThemNamSMCK()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.Transcendence,
            RuneCatalog.GatheringStorm, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        Run(match, 601f);

        Assert.Equal(5f, lee.Rune.AdaptiveAttackDamage, 2);
        // Thăng Tiến Sức Mạnh chỉ cho điểm hồi kỹ năng từ cấp 5; tướng đang ở cấp 1.
        Assert.Equal(0f, lee.Rune.AbilityHaste, 2);
    }

    [Fact]
    public void ThangTienSucManh_CapNamVaCapTam_ThemNamDiemHoiKyNangMoiMoc()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.Transcendence,
            RuneCatalog.Scorch, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        lee.Level = 5;
        match.Step();
        Assert.Equal(5f, lee.Rune.AbilityHaste, 2);

        lee.Level = 8;
        match.Step();
        Assert.Equal(10f, lee.Rune.AbilityHaste, 2);
    }

    [Fact]
    public void ThuyThuongPhieu_DungTrenSong_ThemTocDoVaSMCK()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.Transcendence,
            RuneCatalog.Waterwalking, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        lee.Position = new Vec2(MapLayout.Length * 0.5f, 0f);
        match.Step();
        Assert.Equal(10f, lee.Rune.MoveSpeedFlat, 2);
        Assert.Equal(13f, lee.Rune.AdaptiveAttackDamage, 2);

        lee.Position = new Vec2(2000f, 0f);
        match.Step();
        Assert.Equal(0f, lee.Rune.MoveSpeedFlat, 2);
    }

    [Fact]
    public void MauLe_ThemMotPhanTramTocDo()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Sorcery, RuneCatalog.Resolve, RuneCatalog.ArcaneComet, RuneCatalog.NullifyingOrb, RuneCatalog.Celerity,
            RuneCatalog.Scorch, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        match.Step();

        Assert.Equal(0.01f, lee.Rune.MoveSpeedRatio, 3);
    }

    // ----- Cảm Hứng -----

    [Fact]
    public void DonPhuDau_KhoiDauGiaoTranh_ThemVang()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Inspiration, RuneCatalog.Resolve, RuneCatalog.FirstStrike, RuneCatalog.CashBack, RuneCatalog.TimeWarpTonic,
            RuneCatalog.CosmicInsight, RuneCatalog.Demolish, RuneCatalog.Conditioning);
        BigHealth(enemy);
        Face(lee, enemy);
        float goldBefore = lee.Gold;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 1.2f);

        // Một sự kiện khi khởi đầu giao tranh (cộng vàng), thêm một cho mỗi lần gây sát thương cộng thêm.
        Assert.True(CountRune(log, RuneCatalog.FirstStrike) >= 1);
        Assert.True(lee.Gold >= goldBefore + 10f);
    }

    [Fact]
    public void HoanTien_MuaDoHuyenThoai_NhanLai7PhanTramRuoi()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Inspiration, RuneCatalog.Resolve, RuneCatalog.FirstStrike, RuneCatalog.CashBack, RuneCatalog.TimeWarpTonic,
            RuneCatalog.CosmicInsight, RuneCatalog.Demolish, RuneCatalog.Conditioning);
        lee.Gold = 10000f;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = 37 });
        match.Step();

        Assert.Equal(10000f - 3400f + 255f, lee.Gold, 0);
    }

    [Fact]
    public void ThuocThoiGian_UongBinh_HoiNgay40PhanTram()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Inspiration, RuneCatalog.Resolve, RuneCatalog.FirstStrike, RuneCatalog.CashBack, RuneCatalog.TimeWarpTonic,
            RuneCatalog.CosmicInsight, RuneCatalog.Demolish, RuneCatalog.Conditioning);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = ItemCatalog.HealthPotionId });
        match.Step();
        lee.Position = new Vec2(3000f, 0f);
        lee.Health = 300f;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 0 });
        match.Step();

        Assert.True(lee.Health >= 300f + ItemCatalog.PotionHeal * 0.4f);
    }

    [Fact]
    public void ThauThiVuTru_TocBienHoiChieuNhanhHon()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Inspiration, RuneCatalog.Resolve, RuneCatalog.FirstStrike, RuneCatalog.CashBack, RuneCatalog.TimeWarpTonic,
            RuneCatalog.CosmicInsight, RuneCatalog.Demolish, RuneCatalog.Conditioning);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(500f, 0f) });
        match.Step();

        Assert.Equal(LeeSinKit.FlashCooldown * 100f / 118f, lee.FlashCooldown, 0);
    }

    // ----- Kiên Định -----

    [Fact]
    public void QuyenNangBatDiet_DanhTrungTuong_HoiMauVaTangMauToiDaVinhVien()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.Conditioning,
            RuneCatalog.Overgrowth, RuneCatalog.CheapShot, RuneCatalog.SixthSense);
        BigHealth(enemy);
        Face(lee, enemy);
        float maxBefore = lee.Stats.MaxHealth;
        lee.Health = 300f;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 1.5f);

        Assert.Equal(1, CountRune(log, RuneCatalog.GraspOfTheUndying));
        Assert.Equal(5f, lee.Rune.BonusHealth, 2);
        Assert.Equal(maxBefore + 5f, lee.Stats.MaxHealth, 1);
        Assert.True(lee.Health > 300f);
    }

    [Fact]
    public void KiemSoatDieuKien_SauMuoiHaiPhut_ThemGiapVaKhangPhep()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.Conditioning,
            RuneCatalog.Overgrowth, RuneCatalog.CheapShot, RuneCatalog.SixthSense);

        Run(match, 11f * 60f);
        Assert.Equal(0f, lee.Rune.Armor, 2);

        Run(match, 61f);
        Assert.Equal(8f + (lee.Stats.Armor + 8f) * 0.03f, lee.Rune.Armor, 2);
        Assert.Equal(8f + (lee.Stats.MagicResist + 8f) * 0.03f, lee.Rune.MagicResist, 2);
    }

    [Fact]
    public void GiapCot_BaDonSauDonDau_BiGiamSatThuong()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Equip(match, enemy, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.BonePlating,
            RuneCatalog.Overgrowth, RuneCatalog.CheapShot, RuneCatalog.SixthSense);
        lee.Stats.AttackSpeed = 4f;
        BigHealth(enemy);
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 3f);
        List<float> hits = AttackDamages(log, lee.Id);

        Assert.True(hits.Count >= 5);
        Assert.True(hits[0] > hits[1] + 25f);
        Assert.True(hits[0] > hits[3] + 25f);
        Assert.True(hits[4] > hits[1] + 25f);
    }

    [Fact]
    public void TiepSuc_BinhMauHoiNhieuHon5PhanTram()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.Conditioning,
            RuneCatalog.Revitalize, RuneCatalog.CheapShot, RuneCatalog.SixthSense);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = ItemCatalog.HealthPotionId });
        match.Step();
        lee.Position = new Vec2(3000f, 0f);
        lee.Health = 300f;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 0 });
        Run(match, 16f);

        Assert.Equal(300f + ItemCatalog.PotionHeal * 1.05f, lee.Health, 0);
    }

    [Fact]
    public void TanPhaHuyDiet_DonThuBaLenTru_GayThemSatThuong()
    {
        MatchSimulation match = NewMatch(true, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, lee, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.Conditioning,
            RuneCatalog.Overgrowth, RuneCatalog.CheapShot, RuneCatalog.SixthSense);
        Unit tower = null!;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Tower && unit.Team == Team.Red)
            {
                tower = unit;
            }
        }
        lee.Stats.AttackSpeed = 4f;
        lee.Position = new Vec2(tower.Position.X - 200f, 0f);

        Attack(match, lee, tower);
        List<SimEvent> log = Run(match, 1.5f);

        Assert.Equal(1, CountRune(log, RuneCatalog.Demolish));
    }

    [Fact]
    public void LanTran_LinhDichChetGanBan_DemTienDo()
    {
        MatchSimulation match = NewMatch(false, true);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Equip(match, blue, RuneCatalog.Resolve, RuneCatalog.Domination, RuneCatalog.GraspOfTheUndying, RuneCatalog.Demolish, RuneCatalog.Conditioning,
            RuneCatalog.Overgrowth, RuneCatalog.CheapShot, RuneCatalog.SixthSense);
        Run(match, LaneEconomy.FirstWaveSeconds + 0.1f);
        Unit minion = null!;
        foreach (Unit unit in match.Units)
        {
            if (unit.Kind == UnitKind.Minion && unit.Team == Team.Red)
            {
                minion = unit;
                break;
            }
        }
        minion.Health = 5f;
        blue.Position = new Vec2(minion.Position.X - 150f, minion.Position.Y);

        Attack(match, blue, minion);
        Run(match, 1f);

        Assert.Equal(1, blue.Rune.MinionsAbsorbed);
    }

    // ----- Chuẩn Xác -----

    /// <summary>Trang Chuẩn Xác chủ đạo với hệ phụ Kiên Định (Tàn Phá Hủy Diệt, Kiểm Soát Điều Kiện).</summary>
    private static void EquipPrecision(MatchSimulation match, Unit unit, int keystone, int row2, int row3, int row4)
    {
        Equip(match, unit, RuneCatalog.Precision, RuneCatalog.Resolve, keystone, row2, row3, row4, RuneCatalog.Demolish, RuneCatalog.Conditioning);
    }

    /// <summary>Sát thương của đòn đánh đầu tiên khi mang ngọc hàng 4 cho trước, với tỉ lệ máu của hai bên.</summary>
    private static float FirstHitWith(int row4, float enemyHealthRatio, float leeHealthRatio)
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.PressTheAttack, RuneCatalog.Triumph, RuneCatalog.LegendAlacrity, row4);
        BigHealth(enemy);
        enemy.Health = enemy.Stats.MaxHealth * enemyHealthRatio;
        lee.Health = lee.Stats.MaxHealth * leeHealthRatio;
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 1f);
        List<float> damages = AttackDamages(log, lee.Id);
        Assert.NotEmpty(damages);
        return damages[0];
    }

    [Fact]
    public void SanSangTanCong_BaDonLienTiep_GayThemVaKhuechDaiSatThuong()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.PressTheAttack, RuneCatalog.Triumph, RuneCatalog.LegendAlacrity, RuneCatalog.LastStand);
        lee.Stats.AttackSpeed = 4f;
        BigHealth(enemy);
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 3f);

        Assert.Equal(1, CountRune(log, RuneCatalog.PressTheAttack));
        List<float> damages = AttackDamages(log, lee.Id);
        Assert.True(damages.Count >= 5);
        // Từ đòn thứ tư mục tiêu bị làm lộ: sát thương tăng 8%.
        Assert.InRange(damages[3] / damages[0], 1.07f, 1.09f);
    }

    [Fact]
    public void NhipDoChetNguoi_SauSauDon_DuCongDonVaGayThem()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.LethalTempo, RuneCatalog.Triumph, RuneCatalog.LegendAlacrity, RuneCatalog.LastStand);
        lee.Stats.AttackSpeed = 4f;
        BigHealth(enemy);
        Face(lee, enemy);

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 4f);

        Assert.Equal(6, lee.Rune.LethalStacks);
        Assert.True(CountRune(log, RuneCatalog.LethalTempo) >= 1);
        Assert.True(lee.Rune.AttackSpeedBase > 0f);
    }

    [Fact]
    public void ChinhPhuc_MoiLanTrungCong2Dan_DuDanThiHoiMau()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.Conqueror, RuneCatalog.Triumph, RuneCatalog.LegendAlacrity, RuneCatalog.LastStand);
        lee.Stats.AttackSpeed = 4f;
        BigHealth(enemy);
        Face(lee, enemy);
        lee.Health = 200f;

        Attack(match, lee, enemy);
        Run(match, 3f);

        Assert.Equal(12, lee.Rune.ConquerorStacks);
        // 12 dồn x 1.8 sức mạnh thích ứng ở cấp 1.
        Assert.InRange(lee.Rune.AdaptiveAttackDamage, 21.5f, 21.7f);
        Assert.True(lee.Health > 200f);
    }

    [Fact]
    public void DacThang_HaGucTuong_HoiMauVaThemVang()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.PressTheAttack, RuneCatalog.Triumph, RuneCatalog.LegendAlacrity, RuneCatalog.LastStand);
        Face(lee, enemy);
        enemy.Health = 1f;
        lee.Health = 200f;

        Attack(match, lee, enemy);
        List<SimEvent> log = Run(match, 2f);

        Assert.Equal(1, CountRune(log, RuneCatalog.Triumph));
        Assert.Equal(1, lee.Kills);
        Assert.True(lee.Health > 200f + 0.025f * lee.Stats.MaxHealth);
    }

    [Fact]
    public void HienDienTriTue_GayDameTuong_HoiNoiNang_HaGucHoiMotPhan()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        EquipPrecision(match, lee, RuneCatalog.PressTheAttack, RuneCatalog.PresenceOfMind, RuneCatalog.LegendAlacrity, RuneCatalog.LastStand);
        BigHealth(enemy);
        Face(lee, enemy);
        lee.Energy = 50f;

        Attack(match, lee, enemy);
        Run(match, 1f);

        Assert.True(lee.Energy >= 56f);

        lee.Energy = 50f;
        enemy.Health = 1f;
        Run(match, 8f);
        Assert.True(lee.Energy >= 50f + lee.MaxEnergy * 0.15f);
    }

    [Fact]
    public void NhatChemAnHue_MucTieuDuoi40PhanTramMau_GayThem8PhanTram()
    {
        float control = FirstHitWith(RuneCatalog.LastStand, 0.3f, 1f);
        float amplified = FirstHitWith(RuneCatalog.CoupDeGrace, 0.3f, 1f);
        Assert.InRange(amplified / control, 1.07f, 1.09f);

        float healthy = FirstHitWith(RuneCatalog.CoupDeGrace, 1f, 1f);
        Assert.InRange(healthy / FirstHitWith(RuneCatalog.LastStand, 1f, 1f), 0.99f, 1.01f);
    }

    [Fact]
    public void DonHa_MucTieuTren60PhanTramMau_GayThem8PhanTram()
    {
        float control = FirstHitWith(RuneCatalog.LastStand, 1f, 1f);
        float amplified = FirstHitWith(RuneCatalog.CutDown, 1f, 1f);
        Assert.InRange(amplified / control, 1.07f, 1.09f);

        float low = FirstHitWith(RuneCatalog.CutDown, 0.5f, 1f);
        Assert.InRange(low / FirstHitWith(RuneCatalog.LastStand, 0.5f, 1f), 0.99f, 1.01f);
    }

    [Fact]
    public void ChotChanCuoiCung_MinhDuoi60PhanTramMau_GayThem5Den11PhanTram()
    {
        float control = FirstHitWith(RuneCatalog.CoupDeGrace, 1f, 1f);
        Assert.InRange(FirstHitWith(RuneCatalog.LastStand, 1f, 0.55f) / control, 1.06f, 1.08f);
        Assert.InRange(FirstHitWith(RuneCatalog.LastStand, 1f, 0.3f) / control, 1.10f, 1.12f);
        Assert.InRange(FirstHitWith(RuneCatalog.LastStand, 1f, 0.8f) / control, 0.99f, 1.01f);
    }

    // ----- Mảnh ngọc bổ trợ -----

    [Fact]
    public void MinhNgoc_HopLeVaSaiHang()
    {
        RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Precision);
        Assert.Null(RuneCatalog.Validate(page));

        page.Shards[0] = RuneShards.Health;
        Assert.NotNull(RuneCatalog.Validate(page));

        page.Shards = new int[2];
        Assert.NotNull(RuneCatalog.Validate(page));

        page.Shards = new int[RunePage.ShardCount];
        Assert.Null(RuneCatalog.Validate(page));
    }

    [Fact]
    public void MinhNgoc_TocDanhTocChayVaMau_TinhVaoChiSo()
    {
        MatchSimulation match = NewMatch(false, false);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        float baseHealth = lee.Stats.MaxHealth;
        float baseAttackSpeed = StatsCatalog.ForChampion(ChampionId.LeeSin, 1).AttackSpeed;
        RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Domination);
        page.Shards[0] = RuneShards.AttackSpeed;
        page.Shards[1] = RuneShards.MoveSpeed;
        page.Shards[2] = RuneShards.Health;

        match.ApplyRunePage(lee, page);
        match.Step();

        Assert.Equal(baseHealth + 65f, lee.Stats.MaxHealth, 1);
        Assert.Equal(0.10f * baseAttackSpeed, lee.Rune.AttackSpeedBase, 3);
        Assert.Equal(0.025f, lee.Rune.MoveSpeedRatio, 3);

        page.Shards[1] = RuneShards.HealthScaling;
        page.Shards[2] = RuneShards.HealthScaling;
        match.ApplyRunePage(lee, page);
        Assert.Equal(baseHealth + 20f, lee.Stats.MaxHealth, 1);
    }
}
