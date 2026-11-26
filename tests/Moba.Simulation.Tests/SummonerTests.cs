using Moba.Protocol;
using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Phép bổ trợ chọn được ở phòng chờ: Hồi Máu (lượng máu theo cấp, tăng tốc chạy, giảm nửa khi nhận lại, hồi cho đồng minh) và việc chỉ dùng được phép đang mang.
/// </summary>
public sealed class SummonerTests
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

    private static void SetLevel(Unit unit, int level)
    {
        unit.Level = level;
        unit.Stats = StatsCatalog.ForChampion(unit.Champion, level);
        unit.Health = unit.Stats.MaxHealth;
    }

    /// <summary>Một tướng Lee Sin đứng giữa làn (ngoài bệ đá hồi máu, nơi máu tự hồi nhanh làm lệch số đo).</summary>
    private static Unit LoneUnit(MatchSimulation match, SummonerSpell spellD, SummonerSpell spellF)
    {
        Unit unit = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        unit.Position = new Vec2(4000f, 0f);
        match.SetSummonerSpells(unit, spellD, spellF);
        return unit;
    }

    private static bool HasEvent(MatchSimulation match, SimEventKind kind)
    {
        foreach (SimEvent simEvent in match.Events)
        {
            if (simEvent.Kind == kind)
            {
                return true;
            }
        }
        return false;
    }

    [Fact]
    public void MacDinh_TocBienODVaThieuDotOF()
    {
        MatchSimulation match = NewMatch();
        Unit unit = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        Assert.Equal(SummonerSpell.Flash, unit.SpellD);
        Assert.Equal(SummonerSpell.Ignite, unit.SpellF);
    }

    [Fact]
    public void SetSummonerSpells_CapTrungNhauHoacRong_BoQua()
    {
        MatchSimulation match = NewMatch();
        Unit unit = match.AddChampion(Team.Blue, ChampionId.LeeSin);

        match.SetSummonerSpells(unit, SummonerSpell.Heal, SummonerSpell.Heal);
        match.SetSummonerSpells(unit, SummonerSpell.None, SummonerSpell.Flash);

        Assert.Equal(SummonerSpell.Flash, unit.SpellD);
        Assert.Equal(SummonerSpell.Ignite, unit.SpellF);
    }

    [Fact]
    public void HoiMau_CapDo1_Hoi90VaTangToc()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        SetLevel(unit, 1);
        unit.Health = unit.Stats.MaxHealth - 300f;
        float before = unit.Health;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.Equal(before + 90f, unit.Health, 1);
        Assert.True(unit.HealCooldown > 200f);
        Assert.True(unit.HasteUntilTick > match.Tick);
        Assert.True(HasEvent(match, SimEventKind.Healed));
    }

    [Fact]
    public void HoiMau_CapDo18_Hoi345()
    {
        Assert.Equal(90f, SummonerKit.HealAmount(1), 3);
        Assert.Equal(345f, SummonerKit.HealAmount(18), 3);
        Assert.Equal(345f, SummonerKit.HealAmount(30), 3);
    }

    [Fact]
    public void HoiMau_DangHoiChieu_KhongDungDuoc()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        SetLevel(unit, 5);
        unit.Health = unit.Stats.MaxHealth - 400f;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();
        float afterFirst = unit.Health;
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.True(afterFirst > unit.Stats.MaxHealth - 400f);
        Assert.Equal(afterFirst, unit.Health, 1);
    }

    [Fact]
    public void HoiMau_KhongMangPhepNay_BoQua()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Flash, SummonerSpell.Ignite);
        unit.Health = unit.Stats.MaxHealth - 300f;
        float before = unit.Health;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.Equal(before, unit.Health, 1);
        Assert.Equal(0f, unit.HealCooldown, 3);
    }

    [Fact]
    public void TocBien_KhongMangPhepNay_BoQua()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Ignite);
        Vec2 start = unit.Position;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = start + new Vec2(300f, 0f) });
        match.Step();

        Assert.Equal(start.X, unit.Position.X, 1);
        Assert.Equal(0f, unit.FlashCooldown, 3);
    }

    [Fact]
    public void TocBien_DoiSangOF_VanDungDuoc()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Ignite, SummonerSpell.Flash);
        Vec2 start = unit.Position;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = start + new Vec2(300f, 0f) });
        match.Step();

        Assert.True(unit.Position.X > start.X + 250f);
        Assert.True(unit.FlashCooldown > 0f);
    }

    [Fact]
    public void HoiMau_NhanLaiTrong35Giay_ChiDuocMotNua()
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        SetLevel(unit, 1);
        unit.Health = unit.Stats.MaxHealth - 500f;

        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();
        float afterFirst = unit.Health;
        // Bỏ hồi chiêu để thử lần nhận thứ hai ngay: lần này chỉ còn một nửa.
        unit.HealCooldown = 0f;
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.Equal(afterFirst + 45f, unit.Health, 1);
    }

    [Fact]
    public void HoiMau_CoDongMinhTrongTam_HoiCaHai()
    {
        MatchSimulation match = NewMatch();
        Unit caster = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        Unit ally = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        ally.Position = caster.Position + new Vec2(300f, 0f);
        SetLevel(caster, 1);
        SetLevel(ally, 1);
        caster.Health = caster.Stats.MaxHealth - 200f;
        ally.Health = ally.Stats.MaxHealth - 200f;
        float casterBefore = caster.Health;
        float allyBefore = ally.Health;

        match.Enqueue(caster.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.Equal(casterBefore + 90f, caster.Health, 1);
        Assert.Equal(allyBefore + 90f, ally.Health, 1);
        Assert.True(ally.HasteUntilTick > match.Tick);
    }

    [Fact]
    public void HoiMau_DongMinhNgoaiTam_KhongDuocHoi()
    {
        MatchSimulation match = NewMatch();
        Unit caster = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        Unit ally = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        ally.Position = caster.Position + new Vec2(SummonerKit.HealRange + 200f, 0f);
        SetLevel(ally, 1);
        ally.Health = ally.Stats.MaxHealth - 200f;
        float allyBefore = ally.Health;

        match.Enqueue(caster.Id, new PlayerCommand { Kind = CommandKind.Heal });
        match.Step();

        Assert.Equal(allyBefore, ally.Health, 1);
    }

    [Fact]
    public void HoiMau_TangTocChayTrong1Giay_DiXaHon()
    {
        float distanceWithHaste = MoveFor(true);
        float distanceWithout = MoveFor(false);

        Assert.True(distanceWithHaste > distanceWithout * 1.2f);
    }

    private static float MoveFor(bool useHeal)
    {
        MatchSimulation match = NewMatch();
        Unit unit = LoneUnit(match, SummonerSpell.Heal, SummonerSpell.Flash);
        float startX = unit.Position.X;
        if (useHeal)
        {
            match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Heal });
        }
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Move, Point = unit.Position + new Vec2(3000f, 0f) });
        RunSeconds(match, 1f);
        return Math.Abs(unit.Position.X - startX);
    }

    [Fact]
    public void ChampionStats_GhiRoiDoc_GiuNguyenPhepBoTro()
    {
        ChampionStatsSnapshot original = new ChampionStatsSnapshot();
        original.UnitId = 7;
        original.SpellD = (byte)SummonerSpell.Heal;
        original.SpellF = (byte)SummonerSpell.Flash;
        original.HealCooldown = 123.5f;

        PacketWriter writer = new PacketWriter();
        original.Write(writer);
        byte[] bytes = writer.ToArray();
        PacketReader reader = new PacketReader(bytes, 0, bytes.Length);
        ChampionStatsSnapshot copy = ChampionStatsSnapshot.Read(reader);

        Assert.Equal(original.UnitId, copy.UnitId);
        Assert.Equal((byte)SummonerSpell.Heal, copy.SpellD);
        Assert.Equal((byte)SummonerSpell.Flash, copy.SpellF);
        Assert.Equal(123.5f, copy.HealCooldown, 3);
        Assert.Equal(0, reader.Remaining);
    }

    [Fact]
    public void TenApi_QuaLai_GiuNguyenPhep()
    {
        Assert.Equal("HEAL", SummonerKit.ToApiName(SummonerSpell.Heal));
        Assert.Equal(SummonerSpell.Ignite, SummonerKit.FromApiName("IGNITE"));
        Assert.Equal(SummonerSpell.None, SummonerKit.FromApiName("SMITE"));
        Assert.True(SummonerKit.IsValidPair(SummonerSpell.Heal, SummonerSpell.Flash));
        Assert.False(SummonerKit.IsValidPair(SummonerSpell.Flash, SummonerSpell.Flash));
    }
}
