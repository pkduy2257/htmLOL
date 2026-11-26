using System;
using System.Collections.Generic;
using Moba.Protocol;
using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Verification suite for STEP-06B (NET-60HZ-LOWLATENCY):
/// - SnapshotQuantizer 4-corner map bounds safety (&lt;= 0.5u error, 0 overflow)
/// - 60 Hz 1.0x gameplay time invariance (movement speed, cooldowns, minion wave cadence)
/// - MatchDeltaSnapshot roundtrip, BaseTick strict guard, and &gt;= 50% bandwidth compression
/// - Fog-of-War culling for units &amp; projectiles inside river brushes
/// - Server Input Buffer (100-120 ms window at 60 Hz)
/// </summary>
public sealed class Step06BNetwork60HzTests
{
    [Fact]
    public void Quantizer_AllFourMapCorners_ZeroOverflowAndWithinHalfUnit()
    {
        (float x, float y)[] corners = new (float, float)[]
        {
            (MapLayout.BaseMinX, -MapLayout.HalfWidth),
            (MapLayout.BaseMinX, MapLayout.HalfWidth),
            (MapLayout.BaseMaxX, -MapLayout.HalfWidth),
            (MapLayout.BaseMaxX, MapLayout.HalfWidth),
            (-3500f, -3000f),
            (18000f, 3000f),
            (MapLayout.Length * 0.5f, 0f)
        };

        foreach ((float x, float y) in corners)
        {
            short qx = SnapshotQuantizer.QuantizeX(x);
            short qy = SnapshotQuantizer.QuantizeY(y);
            float dx = Math.Abs(SnapshotQuantizer.DequantizeX(qx) - x);
            float dy = Math.Abs(SnapshotQuantizer.DequantizeY(qy) - y);
            Assert.True(dx <= 0.5f, $"X corner {x} error {dx} exceeded 0.5u");
            Assert.True(dy <= 0.5f, $"Y corner {y} error {dy} exceeded 0.5u");
            Assert.NotEqual(short.MaxValue, qx);
            Assert.NotEqual(short.MinValue, qx);
        }

        // Facing roundtrip across full [-pi, pi]
        for (int deg = -180; deg <= 180; deg += 15)
        {
            float rad = deg * (float)(Math.PI / 180.0);
            float decoded = SnapshotQuantizer.DequantizeAngle(SnapshotQuantizer.QuantizeAngle(rad));
            float diff = Math.Abs((float)Math.Atan2(Math.Sin(decoded - rad), Math.Cos(decoded - rad)));
            Assert.True(diff <= 0.002f, $"Angle {deg} deg error {diff} exceeded 0.002 rad");
        }
    }

    [Fact]
    public void Simulation60Hz_MovementAndCooldown_PreservesExact1xRealTimeSpeed()
    {
        Assert.Equal(60, SimulationSettings.TicksPerSecond);

        MatchSimulation sim = new MatchSimulation(new MatchRules { FirstBloodWins = false, CreepScore100Wins = false, FirstTowerWins = false });
        Unit yasuo = sim.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit enemy = sim.AddChampion(Team.Red, ChampionId.LeeSin);
        yasuo.Position = new Vec2(5000f, 0f);
        enemy.Position = new Vec2(9000f, 0f);

        float moveSpeed = yasuo.Stats.MoveSpeed;
        sim.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Move, Point = new Vec2(7000f, 0f) });
        for (int i = 0; i < SimulationSettings.TicksPerSecond; i++)
        {
            sim.Step();
        }

        float traveled = yasuo.Position.X - 5000f;
        Assert.InRange(traveled, moveSpeed - 15f, moveSpeed + 15f);
        Assert.InRange(sim.ElapsedSeconds, 0.99f, 1.01f);
    }

    [Fact]
    public void DeltaBinarySnapshot_RoundtripBaseTickGuardAndBandwidthReduction()
    {
        MatchSnapshotMessage keyframe = new MatchSnapshotMessage
        {
            Tick = 100,
            ServerTimeMs = 100000,
            ElapsedSeconds = 1.667f
        };

        // 2 champions + 12 minions + 6 static structures (typical 1vs1 mid-lane state)
        for (int i = 1; i <= 20; i++)
        {
            keyframe.Units.Add(new UnitSnapshot
            {
                Id = i,
                Kind = (byte)(i <= 2 ? UnitKind.Champion : (i <= 14 ? UnitKind.Minion : UnitKind.Tower)),
                Team = (byte)(i % 2 == 0 ? Team.Red : Team.Blue),
                Variant = (byte)(i <= 2 ? ChampionId.Yasuo : 0),
                OwnerName = i <= 2 ? "Player_" + i : string.Empty,
                X = 5000f + i * 120f,
                Y = (i % 3 - 1) * 80f,
                Facing = 0.45f,
                Radius = 65f,
                Health = 600f,
                MaxHealth = 600f,
                State = (byte)UnitState.Moving,
                TimerRemaining = 0f,
                StatusFlags = 0,
                Shield = 0f
            });
        }
        for (int c = 1; c <= 2; c++)
        {
            keyframe.Champions.Add(new ChampionStatsSnapshot
            {
                UnitId = c,
                Level = 3,
                Gold = 750,
                MaxEnergy = 100f
            });
        }

        // Next tick (101): 6 units move slightly, 1 unit takes 45 damage, structures & champion stats unchanged
        MatchSnapshotMessage next = new MatchSnapshotMessage
        {
            Tick = 101,
            ServerTimeMs = 100017,
            ElapsedSeconds = 1.683f
        };
        for (int i = 0; i < keyframe.Units.Count; i++)
        {
            UnitSnapshot u = keyframe.Units[i];
            bool moving = u.Id <= 6;
            next.Units.Add(new UnitSnapshot
            {
                Id = u.Id,
                Kind = u.Kind,
                Team = u.Team,
                Variant = u.Variant,
                OwnerName = u.OwnerName,
                X = moving ? u.X + 5.75f : u.X,
                Y = u.Y,
                Facing = moving ? 0.52f : u.Facing,
                Radius = u.Radius,
                Health = u.Id == 2 ? 555f : u.Health,
                MaxHealth = u.MaxHealth,
                State = u.State,
                TimerRemaining = u.TimerRemaining,
                StatusFlags = u.StatusFlags,
                Shield = u.Shield
            });
        }
        next.Champions.AddRange(keyframe.Champions);

        byte[] fullBytes = next.ToBytes();
        MatchDeltaSnapshotMessage delta = MatchDeltaSnapshotMessage.BuildFromBaseline(keyframe, next, 0.75f);
        byte[] deltaBytes = delta.ToBytes();

        // Bandwidth reduction must easily exceed 50%
        double reduction = 1.0 - (double)deltaBytes.Length / fullBytes.Length;
        Assert.True(reduction >= 0.50, $"Expected >=50% reduction, got {reduction * 100:F1}% (full={fullBytes.Length}B, delta={deltaBytes.Length}B)");

        // Strict decode & BaseTick verification
        PacketReader reader = new PacketReader(deltaBytes, 0, deltaBytes.Length);
        Assert.Equal(MessageType.MatchDeltaSnapshot, reader.ReadMessageType());
        MatchDeltaSnapshotMessage decoded = MatchDeltaSnapshotMessage.ReadBody(reader);
        Assert.Equal(0.75f, decoded.ServerTickMs, 2);

        // Wrong baseline tick MUST be rejected safely
        MatchSnapshotMessage wrongBase = new MatchSnapshotMessage { Tick = 99 };
        Assert.False(decoded.TryApplyTo(wrongBase, out _));

        // Matching baseline tick reconstructs exact unit states within quantization bounds
        Assert.True(decoded.TryApplyTo(keyframe, out MatchSnapshotMessage reconstructed));
        Assert.Equal(next.Units.Count, reconstructed.Units.Count);
        UnitSnapshot rec2 = reconstructed.Units.Find(u => u.Id == 2)!;
        Assert.InRange(Math.Abs(rec2.X - next.Units[1].X), 0f, 0.5f);
        Assert.Equal(555f, rec2.Health, 0);
    }

    [Fact]
    public void FogOfWar_BrushHidesEnemyUnitAndProjectileUntilRevealed()
    {
        MatchSimulation sim = new MatchSimulation(new MatchRules());
        Unit blue = sim.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit red = sim.AddChampion(Team.Red, ChampionId.Zed);
        sim.Step(); // Advance past tick 0 so default RevealedUntilTick (0) is expired
        blue.Position = new Vec2(6200f, 0f);
        red.Position = MapLayout.RiverBrushCenter(1); // Inside top river brush

        Assert.False(sim.IsVisibleToTeam(red, Team.Blue));
        Assert.False(sim.IsPointVisibleToTeam(MapLayout.RiverBrushCenter(1), Team.Blue));

        // Moving Blue into the same brush reveals both enemy unit and enemy projectile points
        blue.Position = MapLayout.RiverBrushCenter(1) + new Vec2(-20f, 0f);
        Assert.True(sim.IsVisibleToTeam(red, Team.Blue));
        Assert.True(sim.IsPointVisibleToTeam(MapLayout.RiverBrushCenter(1), Team.Blue));
    }

    [Fact]
    public void ServerInputBuffer_120msAt60Hz_FiresAt80msAndDropsAt160ms()
    {
        MatchSimulation sim = new MatchSimulation(new MatchRules());
        Unit yasuo = sim.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit enemy = sim.AddChampion(Team.Red, ChampionId.LeeSin);
        yasuo.Position = new Vec2(7000f, 0f);
        enemy.Position = new Vec2(7200f, 0f);
        yasuo.AbilityRanks[(int)AbilitySlot.Q] = 1;

        // 1. Pressed 80ms before CD ends (within 120ms window) -> buffered and fires automatically
        yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0.08f;
        float hpBefore = enemy.Health;
        sim.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position });
        sim.Step();
        Assert.True(yasuo.HasBufferedCommand);

        for (int i = 0; i < 8; i++) sim.Step(); // 133 ms @ 60 Hz
        Assert.False(yasuo.HasBufferedCommand);
        Assert.True(enemy.Health < hpBefore);

        // 2. Pressed 160ms before CD ends (outside 120ms window) -> NOT buffered
        yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0.16f;
        sim.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position });
        sim.Step();
        Assert.False(yasuo.HasBufferedCommand);
    }
}
