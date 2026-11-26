using System.Collections.Generic;
using System.Linq;
using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Comprehensive tests for Phase 1 core MOBA mechanics:
/// 7-structure mid lane progression + Super Minions, structure collision,
/// river brush stealth + ward reveal, BotController AI, and Practice Tool sandbox.
/// </summary>
public sealed class Phase1MechanicsTests
{
    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int i = 0; i < ticks && !match.IsFinished; i++)
        {
            match.Step();
        }
    }

    [Fact]
    public void FullLaneStructures_SequentialInvulnerability_SuperMinions_AndNexusWin()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnMinions = true,
            SpawnTowers = true,
            SpawnBaseStructures = true
        });

        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        blue.Stats.AttackDamage = 20000f; // Fast siege for deterministic progression test.
        blue.Stats.MaxHealth = 500000f;
        blue.Health = 500000f;

        List<Unit> redStructures = match.Units.Where(u => u.Team == Team.Red && MatchSimulation.IsStructure(u.Kind)).ToList();
        Assert.Equal(7, redStructures.Count);

        Unit t1 = redStructures.Single(u => u.StructureTier == 1);
        Unit t2 = redStructures.Single(u => u.StructureTier == 2);
        Unit t3 = redStructures.Single(u => u.StructureTier == 3);
        Unit inhib = redStructures.Single(u => u.Kind == UnitKind.Inhibitor);
        List<Unit> nexusTurrets = redStructures.Where(u => u.StructureTier == 5).ToList();
        Unit nexus = redStructures.Single(u => u.Kind == UnitKind.Nexus);

        Assert.Equal(2, nexusTurrets.Count);
        Assert.False(t1.IsInvulnerable);
        Assert.True(t2.IsInvulnerable);
        Assert.True(t3.IsInvulnerable);
        Assert.True(inhib.IsInvulnerable);
        Assert.All(nexusTurrets, nt => Assert.True(nt.IsInvulnerable));
        Assert.True(nexus.IsInvulnerable);

        // Attacking invulnerable T2 while T1 stands does nothing.
        blue.Position = t2.Position - new Vec2(180f, 0f);
        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = t2.Id });
        RunSeconds(match, 1.5f);
        Assert.Equal(t2.Stats.MaxHealth, t2.Health);

        // Destroy T1 -> T2 becomes vulnerable.
        DestroyStructure(match, blue, t1);
        Assert.False(t2.IsInvulnerable);
        Assert.True(t3.IsInvulnerable);

        // Destroy T2 -> T3 becomes vulnerable.
        DestroyStructure(match, blue, t2);
        Assert.False(t3.IsInvulnerable);
        Assert.True(inhib.IsInvulnerable);

        // Destroy T3 -> Inhibitor becomes vulnerable.
        DestroyStructure(match, blue, t3);
        Assert.False(inhib.IsInvulnerable);
        Assert.All(nexusTurrets, nt => Assert.True(nt.IsInvulnerable));

        // Destroy Inhibitor -> Nexus turrets unlock AND next Blue wave spawns a Super Minion.
        DestroyStructure(match, blue, inhib);
        Assert.False(inhib.IsAlive);
        Assert.All(nexusTurrets, nt => Assert.False(nt.IsInvulnerable));
        Assert.True(nexus.IsInvulnerable);

        RunSeconds(match, LaneEconomy.FirstWaveSeconds + 1f);
        Assert.Contains(match.Units, u => u.Team == Team.Blue && u.Kind == UnitKind.Minion && u.MinionType == MinionType.Super);

        // Destroy first Nexus Turret -> Nexus still invulnerable until both are down.
        DestroyStructure(match, blue, nexusTurrets[0]);
        Assert.True(nexus.IsInvulnerable);

        // Destroy second Nexus Turret -> Nexus unlocks.
        DestroyStructure(match, blue, nexusTurrets[1]);
        Assert.False(nexus.IsInvulnerable);

        // Destroy Nexus -> Match ends with Blue victory via NexusDestroyed.
        DestroyStructure(match, blue, nexus);
        Assert.True(match.IsFinished);
        Assert.Equal(Team.Blue, match.WinnerTeam);
        Assert.Equal(MatchEndReason.NexusDestroyed, match.EndReason);
    }

    [Fact]
    public void Inhibitor_RespawnsAfterFiveMinutes_AndReprotectsNexusTurrets()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnMinions = false,
            SpawnTowers = true,
            SpawnBaseStructures = true
        });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        blue.Stats.AttackDamage = 20000f;
        blue.Stats.MaxHealth = 500000f;
        blue.Health = 500000f;

        List<Unit> redStructures = match.Units.Where(u => u.Team == Team.Red && MatchSimulation.IsStructure(u.Kind)).ToList();
        DestroyStructure(match, blue, redStructures.Single(u => u.StructureTier == 1));
        DestroyStructure(match, blue, redStructures.Single(u => u.StructureTier == 2));
        DestroyStructure(match, blue, redStructures.Single(u => u.StructureTier == 3));
        Unit inhib = redStructures.Single(u => u.Kind == UnitKind.Inhibitor);
        Unit nexTurret = redStructures.First(u => u.StructureTier == 5);

        DestroyStructure(match, blue, inhib);
        Assert.False(inhib.IsAlive);
        Assert.False(nexTurret.IsInvulnerable);

        RunSeconds(match, LaneEconomy.InhibitorRespawnSeconds + 1f);
        Assert.True(inhib.IsAlive);
        Assert.Equal(inhib.Stats.MaxHealth, inhib.Health);
        Assert.True(nexTurret.IsInvulnerable);
    }

    [Fact]
    public void StructureCollision_ChampionSlidesAroundLivingTower()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules
        {
            SpawnMinions = false,
            SpawnTowers = true
        });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit blueTower = match.Units.Single(u => u.Kind == UnitKind.Tower && u.Team == Team.Blue);

        // Place champion directly west of tower and order movement straight through tower center.
        blue.Position = new Vec2(blueTower.Position.X - 250f, blueTower.Position.Y);
        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Move, Point = blueTower.Position });
        RunSeconds(match, 2f);

        float dist = Vec2.Distance(blue.Position, blueTower.Position);
        float minAllowed = blue.Stats.Radius + blueTower.Stats.Radius;
        Assert.True(dist >= minAllowed - 1f, $"Champion overlapped tower body: dist={dist}, min={minAllowed}");
    }

    [Fact]
    public void BrushStealth_HidesChampionFromEnemy_UntilWardedOrSharedOrAttacking()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules
        {
            SpawnMinions = false,
            SpawnTowers = false,
            FirstBloodWins = false
        });
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.Yasuo);

        Vec2 topBrush = MapLayout.RiverBrushCenter(1);
        Assert.Equal(1, MapLayout.BrushIndexAt(topBrush));

        blue.Position = topBrush;
        red.Position = new Vec2(MapLayout.Length * 0.5f, 0f);
        match.Step();

        // Blue is hidden from Red while inside brush.
        Assert.False(match.IsVisibleToTeam(blue, Team.Red));
        Assert.True(match.IsVisibleToTeam(blue, Team.Blue));

        // Red cannot target hidden Blue for attack.
        match.Enqueue(red.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = blue.Id });
        match.Step();
        Assert.NotEqual(CommandKind.Attack, red.OrderKind);

        // Red places a Ward in the brush -> Blue is immediately revealed.
        match.Enqueue(red.Id, new PlayerCommand { Kind = CommandKind.PlaceWard, Point = topBrush });
        match.Step();
        Assert.True(match.IsVisibleToTeam(blue, Team.Red));

        // Move Blue to bottom brush (unwarded) -> hidden again.
        Vec2 botBrush = MapLayout.RiverBrushCenter(2);
        blue.Position = botBrush;
        match.Step();
        Assert.False(match.IsVisibleToTeam(blue, Team.Red));

        // Red steps into the same bottom brush -> Blue is revealed.
        red.Position = botBrush;
        match.Step();
        Assert.True(match.IsVisibleToTeam(blue, Team.Red));
    }

    [Fact]
    public void BotController_LevelsUpBuysItemsAndEngagesMidLane()
    {
        MatchSimulation match = new MatchSimulation(new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnMinions = true,
            SpawnTowers = true,
            SpawnBaseStructures = true
        });
        Unit player = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit botUnit = match.AddChampion(Team.Red, ChampionId.Yasuo);
        BotController bot = new BotController(botUnit.Id);

        float startX = botUnit.Position.X;
        int ticks = 25 * SimulationSettings.TicksPerSecond;
        for (int i = 0; i < ticks; i++)
        {
            bot.Think(match);
            match.Step();
        }

        // Bot must have leveled a skill, bought starting item (Doran's Blade = 8), and advanced toward mid lane.
        Assert.True(botUnit.AbilityRanks.Sum() >= 1);
        Assert.Contains((byte)8, botUnit.Inventory);
        Assert.True(botUnit.Position.X < startX - 2000f);
        Assert.NotNull(player);
    }

    [Fact]
    public void PracticeMode_CommandsWorkInPracticeMode_AndIgnoredInNormalMode()
    {
        MatchSimulation normal = new MatchSimulation(new MatchRules { PracticeMode = false, SpawnMinions = false, SpawnTowers = false });
        Unit normalHero = normal.AddChampion(Team.Blue, ChampionId.LeeSin);
        float normalGoldBefore = normalHero.Gold;
        normal.Enqueue(normalHero.Id, new PlayerCommand { Kind = CommandKind.PracticeAddGold });
        normal.Enqueue(normalHero.Id, new PlayerCommand { Kind = CommandKind.PracticeLevelUp });
        normal.Step();
        Assert.Equal(normalGoldBefore, normalHero.Gold);
        Assert.Equal(1, normalHero.Level);

        MatchSimulation practice = new MatchSimulation(new MatchRules { PracticeMode = true, SpawnMinions = false, SpawnTowers = false });
        Unit hero = practice.AddChampion(Team.Blue, ChampionId.LeeSin);
        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.PracticeAddGold });
        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.PracticeLevelUp });
        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.PracticeToggleZeroCooldowns });
        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnDummy, Point = new Vec2(7200f, 0f) });
        practice.Step();

        Assert.True(hero.Gold >= LaneEconomy.StartingGold + MatchSimulation.PracticeGoldGrant);
        Assert.Equal(2, hero.Level);
        Unit dummy = practice.Units.Single(u => u.Kind == UnitKind.Dummy);
        Assert.Equal(10000f, dummy.Stats.MaxHealth);

        // Attack dummy -> dummy survives at >= 1 HP and regenerates back to full after 3s.
        hero.Stats.AttackDamage = 20000f;
        hero.Position = dummy.Position - new Vec2(100f, 0f);
        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = dummy.Id });
        RunSeconds(practice, 1f);
        Assert.True(dummy.IsAlive);
        Assert.True(dummy.Health >= 1f && dummy.Health < dummy.Stats.MaxHealth);

        practice.Enqueue(hero.Id, new PlayerCommand { Kind = CommandKind.Stop });
        RunSeconds(practice, 8f);
        Assert.Equal(dummy.Stats.MaxHealth, dummy.Health);
    }

    private static void DestroyStructure(MatchSimulation match, Unit attacker, Unit structure)
    {
        attacker.Position = structure.Position - new Vec2(structure.Stats.Radius + attacker.Stats.Radius + 40f, 0f);
        match.Enqueue(attacker.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = structure.Id });
        int maxTicks = 2 * SimulationSettings.TicksPerSecond;
        for (int i = 0; i < maxTicks && structure.IsAlive && !match.IsFinished; i++)
        {
            match.Step();
        }
        Assert.False(structure.IsAlive, $"Expected structure tier {structure.StructureTier} ({structure.Kind}) to be destroyed.");
    }
}
