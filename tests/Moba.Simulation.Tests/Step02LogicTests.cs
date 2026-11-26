using System;
using System.Collections.Generic;
using Xunit;

namespace Moba.Simulation.Tests;

/// <summary>
/// Regression & verification tests for STEP-02 (LOGIC-01):
/// 1. Exact Blue Fountain spawn coordinates shared identically across MatchStart, Respawn, and RecallComplete.
/// 2. Hard Circle-vs-StaticCircle turret collision preventing walking, dashing (Yasuo E), or degenerate overlap from penetrating Turret.PathingRadius.
/// 3. MinionAI marching into turret range and attacking simultaneously at each minion's own attack range without queuing outside turret range.
/// </summary>
public sealed class Step02LogicTests
{
    private static MatchSimulation CreateFullBaseMatch(bool spawnMinions = false)
    {
        return new MatchSimulation(new MatchRules
        {
            SpawnTowers = true,
            SpawnBaseStructures = true,
            SpawnMinions = spawnMinions,
            FirstBloodWins = false,
            FirstTowerWins = false,
            CreepScore100Wins = false,
            PracticeMode = true
        });
    }

    private static void AdvanceSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)Math.Ceiling(seconds * SimulationSettings.TicksPerSecond);
        for (int i = 0; i < ticks; i++)
        {
            match.Step();
        }
    }

    private static Unit FindTower(MatchSimulation match, Team team, byte tier = 1)
    {
        foreach (Unit u in match.Units)
        {
            if (u.Kind == UnitKind.Tower && u.Team == team && u.StructureTier == tier)
            {
                return u;
            }
        }
        throw new InvalidOperationException($"Missing tier {tier} tower for team {team}.");
    }

    [Fact]
    public void Respawn_And_Recall_AlwaysLandAtBlueFountainExactCoordinates()
    {
        MatchSimulation match = CreateFullBaseMatch(spawnMinions: false);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit redTower = FindTower(match, Team.Red, tier: 1);

        Vec2 expectedSpawn = MapLayout.BaseFountainSpawnSlot(Team.Blue, yasuo.SpawnSlotIndex);

        // 1. MatchStart must match exact Blue Base Fountain slot
        Assert.Equal(expectedSpawn.X, yasuo.Position.X, 3);
        Assert.Equal(expectedSpawn.Y, yasuo.Position.Y, 3);
        Assert.True(MapLayout.IsInOwnBaseFountain(Team.Blue, yasuo.Position));

        // 2. Move out to Red T1 turret, let Yasuo die, wait for Respawn -> must land at exact same Fountain coordinates
        yasuo.Position = new Vec2(redTower.Position.X - 250f, redTower.Position.Y);
        yasuo.Health = 50f;
        AdvanceSeconds(match, 2.5f);
        Assert.False(yasuo.IsAlive);

        float respawnSec = LaneEconomy.RespawnSeconds(yasuo.Level);
        AdvanceSeconds(match, respawnSec + 0.5f);
        Assert.True(yasuo.IsAlive);
        Assert.Equal(expectedSpawn.X, yasuo.Position.X, 3);
        Assert.Equal(expectedSpawn.Y, yasuo.Position.Y, 3);
        Assert.True(MapLayout.IsInOwnBaseFountain(Team.Blue, yasuo.Position));

        // 3. Move to Mid Lane and Recall -> must land at exact same Fountain coordinates
        yasuo.Position = new Vec2(MapLayout.Length * 0.5f, 0f);
        Assert.False(MapLayout.IsInOwnBaseFountain(Team.Blue, yasuo.Position));
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Recall });
        AdvanceSeconds(match, MatchRules.RecallDuration + 0.3f);
        Assert.Equal(expectedSpawn.X, yasuo.Position.X, 3);
        Assert.Equal(expectedSpawn.Y, yasuo.Position.Y, 3);
        Assert.True(MapLayout.IsInOwnBaseFountain(Team.Blue, yasuo.Position));
    }

    [Fact]
    public void UnitMovement_And_YasuoDash_NeverPenetrateTurretPathingRadius()
    {
        MatchSimulation match = CreateFullBaseMatch(spawnMinions: false);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit redTower = FindTower(match, Team.Red, tier: 1);

        // Learn Yasuo E
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = AbilitySlot.E });
        match.Step();

        float minAllowed = yasuo.Stats.PathingRadius + redTower.Stats.PathingRadius;

        // 1. Direct click-to-move straight through Red T1 center -> must never penetrate rMin
        yasuo.Position = new Vec2(redTower.Position.X - 220f, redTower.Position.Y);
        yasuo.Health = 10000f;
        yasuo.Stats.MaxHealth = 10000f;
        match.Enqueue(yasuo.Id, new PlayerCommand
        {
            Kind = CommandKind.Move,
            Point = new Vec2(redTower.Position.X + 220f, redTower.Position.Y)
        });
        for (int t = 0; t < 45; t++)
        {
            match.Step();
            float dist = Vec2.Distance(yasuo.Position, redTower.Position);
            Assert.False(float.IsNaN(yasuo.Position.X) || float.IsNaN(yasuo.Position.Y));
            Assert.True(dist >= minAllowed - 0.01f, $"Walk penetrated turret on tick {t}: dist={dist} < minAllowed={minAllowed}");
        }

        // 2. Yasuo E (Sweeping Blade) dashing through a Dummy placed right in front of Red T1 -> must never penetrate on ANY dash tick
        Unit dummy = match.SpawnDummy(Team.Blue, new Vec2(redTower.Position.X - 180f, redTower.Position.Y));
        yasuo.Position = new Vec2(redTower.Position.X - 360f, redTower.Position.Y);
        yasuo.Health = 10000f;
        match.Enqueue(yasuo.Id, new PlayerCommand
        {
            Kind = CommandKind.Ability,
            Slot = AbilitySlot.E,
            TargetId = dummy.Id
        });
        for (int t = 0; t < 20; t++)
        {
            match.Step();
            float dist = Vec2.Distance(yasuo.Position, redTower.Position);
            Assert.False(float.IsNaN(yasuo.Position.X) || float.IsNaN(yasuo.Position.Y));
            Assert.True(dist >= minAllowed - 0.01f, $"Yasuo E dash penetrated turret on tick {t}: dist={dist} < minAllowed={minAllowed}");
        }

        // 3. Degenerate overlap (exact center ||d|| == 0) -> must push out cleanly with zero NaN
        yasuo.Position = redTower.Position;
        match.Step();
        Assert.False(float.IsNaN(yasuo.Position.X) || float.IsNaN(yasuo.Position.Y));
        Assert.True(Vec2.Distance(yasuo.Position, redTower.Position) >= minAllowed);
    }

    [Fact]
    public void Minions_EnterTurretRange_AndStopAtMinionAttackRange()
    {
        MatchSimulation match = CreateFullBaseMatch(spawnMinions: false);
        Unit blueChamp = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit redTower = FindTower(match, Team.Red, tier: 1);

        // Spawn one wave via Practice command, remove enemy red minions so Blue wave marches straight into Red T1 unopposed
        match.Enqueue(blueChamp.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnWave });
        match.Step();

        List<Unit> blueMinions = new List<Unit>();
        foreach (Unit u in match.Units)
        {
            if (u.Kind == UnitKind.Minion)
            {
                if (u.Team == Team.Red)
                {
                    u.Health = 0f;
                    u.State = UnitState.Dead;
                }
                else
                {
                    // Place Blue wave just outside Red T1 turret attack range (~980u away) across lane Y spread
                    float xOff = u.MinionType == MinionType.Caster ? -1120f : -980f;
                    u.Position = new Vec2(redTower.Position.X + xOff, u.Position.Y);
                    u.Stats.MaxHealth = 5000f;
                    u.Health = 5000f;
                    blueMinions.Add(u);
                }
            }
        }

        Assert.True(blueMinions.Count >= 6);
        float towerInitialHp = redTower.Health;

        // Advance 7 seconds so all melee and caster minions march inside Red T1 range and attack simultaneously
        AdvanceSeconds(match, 7.0f);

        Assert.True(redTower.Health < towerInitialHp, "Blue minions must damage Red T1 turret.");

        int attackingTowerCount = 0;
        foreach (Unit m in blueMinions)
        {
            Assert.True(m.IsAlive);
            float dist = Vec2.Distance(m.Position, redTower.Position);
            float minHardDist = m.Stats.PathingRadius + redTower.Stats.PathingRadius;
            float maxAttackDist = m.Stats.AttackRange + redTower.Stats.Radius + 20f;

            // Every minion must be well inside turret attack range (775 + 88.4 = 863.4u), NOT queued outside it!
            Assert.True(dist < redTower.Stats.AttackRange, $"Minion {m.MinionType} stayed outside turret range: dist={dist}");
            // Must never penetrate turret pathing radius
            Assert.True(dist >= minHardDist - 0.01f, $"Minion {m.MinionType} penetrated turret: dist={dist} < {minHardDist}");
            // Must reach and attack at its own attack range
            Assert.True(dist <= maxAttackDist, $"Minion {m.MinionType} stopped too far from turret: dist={dist} > {maxAttackDist}");
            if (m.OrderKind == CommandKind.Attack && m.OrderTargetId == redTower.Id)
            {
                attackingTowerCount++;
            }
        }

        Assert.Equal(blueMinions.Count, attackingTowerCount);
    }
}
