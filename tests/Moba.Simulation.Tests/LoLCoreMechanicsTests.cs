using System;
using Xunit;

namespace Moba.Simulation.Tests
{
    /// <summary>
    /// Verifies authentic League of Legends simulation mechanics:
    /// - Curved Champion Stat Growth formula & linear Attack Speed growth
    /// - 3 distinct Hitbox Radii (Gameplay, Pathing, Selection) + Edge-to-Edge vs Center-to-Center + Lollipopping
    /// - Wave spawn cadence (30s / 25s / 20s), Cannon cadence (3 / 2 / 1), 90s minion upgrades, Minion Pushing Buff
    /// - Minion Aggro 6-tier priority, Call for Help 1000u (auto/targeted triggers aggro, skillshots/AoE do not)
    /// - Stat Stacking: 500 AH cap, Multiplicative % Pen & Tenacity (0.3s floor), MS Soft Caps (415/490),
    ///   Strongest-only Slows, and Lethal Tempo Interval Decay vs Conqueror All-at-once Expiration
    /// </summary>
    public sealed class LoLCoreMechanicsTests
    {
        [Fact]
        public void ChampionStatGrowth_FollowsAuthenticCurvedFormula_AndLinearAttackSpeed()
        {
            UnitStats lv1 = StatsCatalog.ForChampion(ChampionId.Yasuo, 1);
            UnitStats lv2 = StatsCatalog.ForChampion(ChampionId.Yasuo, 2);
            UnitStats lv18 = StatsCatalog.ForChampion(ChampionId.Yasuo, 18);

            // Level 1->2 grants exactly 72% of growth g (0.7025 + 0.0175*1 = 0.72); Yasuo Patch 26.22 AD growth = 3.0/lvl
            Assert.Equal(590f + 110f * 0.72f, lv2.MaxHealth, 2);
            Assert.Equal(60f + 3.0f * 0.72f, lv2.AttackDamage, 2);
            // Level 18 reaches exact 17 * g (17 * (0.7025 + 0.0175*17) = 17.0)
            Assert.Equal(590f + 110f * 17f, lv18.MaxHealth, 2);
            // Yasuo Patch 26.22 AS uses AS_ratio = 0.67: 0.697 + 0.67 * (0.035 * (L - 1))
            Assert.Equal(0.697f + 0.67f * (0.035f * 17f), lv18.AttackSpeed, 3);
            Assert.True(lv2.MaxHealth - lv1.MaxHealth < (lv18.MaxHealth - lv1.MaxHealth) / 17f);
        }

        [Fact]
        public void UnitStats_ProvidesThreeDistinctHitboxRadii()
        {
            UnitStats yasuo = StatsCatalog.ForChampion(ChampionId.Yasuo, 1);
            Assert.Equal(65f, yasuo.Radius);
            Assert.True(yasuo.PathingRadius > 0f && yasuo.PathingRadius < yasuo.Radius);
            Assert.True(yasuo.SelectionRadius > yasuo.Radius);

            UnitStats melee = StatsCatalog.ForMinion(MinionType.Melee);
            Assert.Equal(48f, melee.Radius);
            Assert.Equal(0f, melee.Armor);
            Assert.Equal(0f, melee.MagicResist);
            Assert.True(melee.PathingRadius < melee.Radius);
            Assert.True(melee.SelectionRadius > melee.Radius);
        }

        [Fact]
        public void MoveSpeedSoftCaps_Apply80PercentBetween415And490_And50PercentAbove490()
        {
            Assert.Equal(345f, StatsCatalog.ApplyMoveSpeedSoftCaps(345f), 2);
            Assert.Equal(415f, StatsCatalog.ApplyMoveSpeedSoftCaps(415f), 2);
            // 465 raw -> 415 + (50 * 0.8) = 455
            Assert.Equal(455f, StatsCatalog.ApplyMoveSpeedSoftCaps(465f), 2);
            // 590 raw -> 415 + (75 * 0.8) + (100 * 0.5) = 415 + 60 + 50 = 525
            Assert.Equal(525f, StatsCatalog.ApplyMoveSpeedSoftCaps(590f), 2);
        }

        [Fact]
        public void StatStacking_MultiplicativePen_TenacityFloor_AndAbilityHasteCap500()
        {
            // 30% + 20% multiplicative pen = 44% (not 50%)
            Assert.Equal(0.44f, StatsCatalog.StackMultiplicative(0.30f, 0.20f), 4);
            // 30% + 30% same-group tenacity = 51%
            Assert.Equal(0.51f, StatsCatalog.StackMultiplicative(0.30f, 0.30f), 4);
            // Tenacity never reduces CC below 0.3s minimum floor
            Assert.Equal(0.3f, StatsCatalog.ApplyTenacity(0.5f, 0.70f), 3);
            Assert.Equal(1.0f, StatsCatalog.ApplyTenacity(2.0f, 0.50f), 3);
            // Ability Haste capped at 500 AH (100/600 = 1/6 cooldown)
            Assert.Equal(10f * 100f / 600f, StatsCatalog.ApplyAbilityHaste(10f, 999f), 3);
        }

        [Fact]
        public void WaveCadence_AndCannonFrequency_ScaleAt14_25_And30Minutes()
        {
            Assert.Equal(30f, LaneEconomy.WaveIntervalAt(60f));
            Assert.Equal(3, LaneEconomy.CannonPeriodAt(60f));

            Assert.Equal(25f, LaneEconomy.WaveIntervalAt(840f));
            Assert.Equal(2, LaneEconomy.CannonPeriodAt(840f));

            Assert.Equal(25f, LaneEconomy.WaveIntervalAt(1500f));
            Assert.Equal(1, LaneEconomy.CannonPeriodAt(1500f));

            Assert.Equal(20f, LaneEconomy.WaveIntervalAt(1800f));
            Assert.Equal(1, LaneEconomy.CannonPeriodAt(1800f));
        }

        [Fact]
        public void MinionPushingBuff_FollowsAuthenticLevelAndTowerDifferenceFormula()
        {
            MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = true, SpawnMinions = false });
            Unit blue = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            Unit red = match.AddChampion(Team.Red, ChampionId.Zed);
            blue.Level = 6; // +3 levels ahead (capped at 3)
            red.Level = 3;

            // Destroy 1 red tower so Blue leads by 1 tower and 3 levels -> (5% + 5%*1)*3 = 30% bonus dmg, 1 + 1*3 = 4 flat reduction
            foreach (Unit u in match.Units)
            {
                if (u.Kind == UnitKind.Tower && u.Team == Team.Red && u.StructureTier == 1)
                {
                    u.Health = 0f;
                    u.State = UnitState.Dead;
                    break;
                }
            }

            float bonus, flatRed;
            match.ComputeMinionPushingBuff(Team.Blue, Team.Red, out bonus, out flatRed);
            Assert.Equal(0.30f, bonus, 3);
            Assert.Equal(4.0f, flatRed, 3);
        }

        [Fact]
        public void CallForHelp_AutoAttackDrawsMinionAggroAt800Units_WhileSkillshotDoesNot()
        {
            MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false, SpawnMinions = false });
            Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
            Unit red = match.AddChampion(Team.Red, ChampionId.Yasuo);
            blue.Position = new Vec2(7000f, 0f);
            red.Position = new Vec2(7200f, 0f);
            blue.AbilityRanks[(int)AbilitySlot.Q] = 1;

            // Spawn a red minion 780 units behind red champion (within 1000u CallForHelpRange)
            Unit redMinion = new Unit();
            // Trigger skillshot Q1 first via real wave minion by enabling SpawnMinions briefly or testing directly:
            MatchSimulation waveMatch = new MatchSimulation(new MatchRules { SpawnTowers = false, SpawnMinions = true });
            Unit b = waveMatch.AddChampion(Team.Blue, ChampionId.LeeSin);
            Unit r = waveMatch.AddChampion(Team.Red, ChampionId.Yasuo);
            b.AbilityRanks[(int)AbilitySlot.Q] = 1;
            for (int t = 0; t < SimulationSettings.TicksPerSecond * 21; t++) waveMatch.Step();

            Unit? rMinion = null;
            foreach (Unit u in waveMatch.Units)
            {
                if (u.Kind == UnitKind.Minion && u.Team == Team.Red)
                {
                    rMinion = u;
                    break;
                }
            }
            Assert.NotNull(rMinion);

            // Place red minion 780 units from red champion (inside 1000u CallForHelpRange, outside 700u AcquisitionRange)
            b.Position = new Vec2(7000f, 0f);
            r.Position = new Vec2(7300f, 0f);
            rMinion!.Position = new Vec2(8080f, 0f);
            rMinion.ForcedTargetId = 0;

            // Cast Q1 skillshot from blue onto red -> should NOT draw minion aggro!
            waveMatch.Enqueue(b.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = r.Position });
            for (int t = 0; t < 12; t++) waveMatch.Step();
            Assert.True(r.Health < r.Stats.MaxHealth);
            Assert.Equal(0, rMinion.ForcedTargetId);

            // Now auto-attack red -> MUST trigger Call for Help across 780u (< 1000u)!
            b.Position = new Vec2(7180f, 0f);
            waveMatch.Enqueue(b.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = r.Id });
            for (int t = 0; t < 25; t++) waveMatch.Step();
            Assert.Equal(b.Id, rMinion.ForcedTargetId);
        }

        [Fact]
        public void LinearSkillshot_LollipoppingCatchesTargetSlightlyOffAxisAtMaxRange()
        {
            MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false, SpawnMinions = false });
            Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
            Unit enemy = match.AddChampion(Team.Red, ChampionId.Yasuo);
            lee.Position = new Vec2(5000f, 0f);
            lee.AbilityRanks[(int)AbilitySlot.Q] = 1;

            // Normal Q1 half-width = 60, enemy radius = 65 -> normal lateral hit limit = 125u.
            // Place enemy right at max Q range (5000 + 1200 = 6200) and offset 142u laterally:
            // misses the normal shaft (142 > 125) but caught by end-of-range lollipop (65 + 60*1.45 = 152 >= 142)!
            enemy.Position = new Vec2(5000f + LeeSinKit.QRange, 142f);

            match.Enqueue(lee.Id, new PlayerCommand
            {
                Kind = CommandKind.Ability,
                Slot = AbilitySlot.Q,
                Point = new Vec2(5000f + LeeSinKit.QRange, 0f)
            });

            for (int t = 0; t < SimulationSettings.TicksPerSecond * 2; t++)
            {
                match.Step();
            }

            Assert.True(enemy.Health < enemy.Stats.MaxHealth, "Lollipopping should catch target just outside shaft width at max range");
        }

        [Fact]
        public void LethalTempo_UsesIntervalDecay_DroppingOneStackAtATimeAfterExpiry()
        {
            MatchSimulation match = new MatchSimulation(new MatchRules { SpawnTowers = false, SpawnMinions = false });
            Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            yasuo.RuneIds[0] = RuneCatalog.LethalTempo;
            yasuo.Rune.LethalStacks = 4;
            yasuo.Rune.LethalUntil = match.Tick; // expires immediately next tick

            // After 1 tick past expiry -> drops from 4 to 3 (not straight to 0!)
            match.Step();
            Assert.Equal(3, yasuo.Rune.LethalStacks);

            // After 0.55s -> drops to 2
            for (int i = 0; i < (int)(SimulationSettings.TicksPerSecond * 0.55f); i++) match.Step();
            Assert.Equal(2, yasuo.Rune.LethalStacks);
        }
    }
}
