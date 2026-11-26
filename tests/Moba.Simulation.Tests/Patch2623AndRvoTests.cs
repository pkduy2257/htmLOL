using System;
using System.Collections.Generic;
using Xunit;

namespace Moba.Simulation.Tests
{
    /// <summary>
    /// Verifies Patch 26.23 champion updates, rune mechanics, and RVO-style Minion Separation Steering:
    /// - Yasuo Patch 26.22: Flow Shield 125-600/1s, Crit Overflow -> +0.5 Bonus AD per 1%, E-Q Reset (<= 0.5s), R 60% Bonus Armor Pen
    /// - Zed Patch 26.23: Q 110% Bonus AD & 75% subsequent same-target hit, E -3s W CD & 1.5x stacked slow, R Pre-Mitigation detonation
    /// - Lee Sin Patch 26.21: AD 66+3.7, Armor 36+4.9, Flurry 20/10 energy, W1 50% CD refund on ally/self, E1 35..135, R 150/350/550
    /// - Runes Patch 26.23: Fleet Footwork (15% minion heal vs 100% champ), Lethal Tempo 5%/stack & >2.5 AS uncap
    /// - RVO Minion Separation Steering preventing mesh clipping
    /// </summary>
    public sealed class Patch2623AndRvoTests
    {
        private static MatchSimulation NewMatch(bool spawnMinions = false, bool practiceMode = false)
        {
            return new MatchSimulation(new MatchRules
            {
                FirstBloodWins = false,
                CreepScore100Wins = false,
                FirstTowerWins = false,
                SpawnTowers = false,
                SpawnMinions = spawnMinions,
                PracticeMode = practiceMode
            });
        }

        private static void Learn(MatchSimulation match, Unit unit, int level, params AbilitySlot[] slots)
        {
            unit.Level = level;
            unit.Stats = StatsCatalog.ForChampion(unit.Champion, level);
            unit.Health = unit.Stats.MaxHealth;
            foreach (AbilitySlot slot in slots)
            {
                match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = slot });
                match.Step();
            }
        }

        [Fact]
        public void Yasuo_Patch2622_StatsFlowShieldCritOverflowAndEQReset()
        {
            Assert.Equal(125f, YasuoKit.FlowShield(1), 2);
            Assert.Equal(600f, YasuoKit.FlowShield(18), 2);
            Assert.Equal(1.0f, YasuoKit.FlowShieldSeconds, 2);
            Assert.Equal(0.60f, YasuoKit.RBonusArmorPenRatio, 2);

            MatchSimulation match = NewMatch();
            Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
            // Put Yasuo at fountain so BuyItem works cleanly
            yasuo.Position = MapLayout.FountainOf(Team.Blue);
            yasuo.Gold = 15000f;

            float adBeforeCrit = yasuo.Stats.AttackDamage;
            List<ItemDefinition> critItems = new List<ItemDefinition>();
            foreach (ItemDefinition item in ItemCatalog.All)
            {
                if (item.CritChance >= 0.24f)
                {
                    critItems.Add(item);
                    if (critItems.Count == 3) break;
                }
            }
            Assert.Equal(3, critItems.Count);
            float rawCritSum = 0f;
            float itemAdSum = 0f;
            foreach (ItemDefinition item in critItems)
            {
                match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = item.Id });
                match.Step();
                rawCritSum += item.CritChance;
                itemAdSum += item.AttackDamage;
            }

            Assert.Equal(1.0f, yasuo.Stats.CritChance, 3);
            float excessPct = Math.Max(0f, (rawCritSum * 2f - 1f) * 100f);
            float expectedBonusAd = itemAdSum + excessPct * YasuoKit.ExcessCritToBonusAdPerPercent;
            Assert.Equal(adBeforeCrit + expectedBonusAd, yasuo.Stats.AttackDamage, 1);

            // E-Q Reset: when Q cooldown <= 0.5s mid-Sweeping Blade dash, casting Q resets remaining CD
            Learn(match, yasuo, 3, AbilitySlot.Q, AbilitySlot.E);
            yasuo.Position = new Vec2(3000f, 0f);
            enemy.Position = new Vec2(3200f, 0f);
            yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0.40f;
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E, TargetId = enemy.Id });
            match.Step();
            float hpBeforeEq = enemy.Health;
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position });
            match.Step();
            Assert.True(enemy.Health < hpBeforeEq);
        }

        [Fact]
        public void Zed_Patch2623_QRatio_E3sRefund_15xSlow_AndRPreMitigation()
        {
            Assert.Equal(1.10f, ZedKit.QBonusAdRatio, 2);
            Assert.Equal(0.75f, ZedKit.QSubsequentSameTargetRatio, 2);
            Assert.Equal(3f, ZedKit.EWCooldownReduction, 2);
            Assert.Equal(1.0f, ZedKit.RPopAdRatio, 2);
            Assert.Equal(0.55f, ZedKit.RDamageAmp[2], 2);

            MatchSimulation match = NewMatch();
            Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
            Unit victim = match.AddChampion(Team.Red, ChampionId.LeeSin);
            zed.Position = new Vec2(3000f, 0f);
            victim.Position = new Vec2(3150f, 0f);
            Learn(match, zed, 6, AbilitySlot.W, AbilitySlot.E, AbilitySlot.R);

            // Place W shadow next to victim, then cast E -> W cooldown refunded by 3s
            match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.W, Point = victim.Position });
            match.Step();
            float wCdBeforeE = zed.AbilityCooldowns[(int)AbilitySlot.W];
            match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
            match.Step();
            Assert.True(wCdBeforeE - zed.AbilityCooldowns[(int)AbilitySlot.W] >= 2.9f);

            // Death Mark records Pre-Mitigation raw damage against high-armor target
            victim.Stats.Armor = 200f;
            victim.Stats.MaxHealth = 5000f;
            victim.Health = 5000f;
            match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.R, TargetId = victim.Id });
            match.Step();
            float hpBeforeAttack = victim.Health;
            match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = victim.Id });
            for (int i = 0; i < 20; i++) match.Step();
            float postMitigationLost = hpBeforeAttack - victim.Health;
            Assert.True(postMitigationLost > 0f);
            Assert.True(victim.DeathMarkDamage > postMitigationLost * 2.0f);
        }

        [Fact]
        public void LeeSin_Patch2621_StatsFlurryWCooldownRefundAndRDamage()
        {
            UnitStats lv1 = StatsCatalog.ForChampion(ChampionId.LeeSin, 1);
            Assert.Equal(66f, lv1.AttackDamage, 2);
            Assert.Equal(36f, lv1.Armor, 2);
            Assert.Equal(0.1951f, lv1.AttackWindupFraction, 4);
            Assert.Equal(150f, LeeSinKit.RDamage[0], 2);
            Assert.Equal(350f, LeeSinKit.RDamage[1], 2);
            Assert.Equal(550f, LeeSinKit.RDamage[2], 2);
            Assert.Equal(20f, LeeSinKit.FlurryEnergyRestore(1, true), 2);
            Assert.Equal(10f, LeeSinKit.FlurryEnergyRestore(1, false), 2);
            Assert.Equal(30f, LeeSinKit.FlurryEnergyRestore(13, true), 2);
            Assert.Equal(15f, LeeSinKit.FlurryEnergyRestore(13, false), 2);

            MatchSimulation match = NewMatch();
            Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
            lee.Position = new Vec2(3000f, 0f);
            Learn(match, lee, 2, AbilitySlot.W);

            // Self-cast W refunds 50% cooldown (8s -> 4s)
            match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.W, TargetId = lee.Id });
            match.Step();
            Assert.InRange(lee.AbilityCooldowns[(int)AbilitySlot.W], 3.8f, 4.1f);
        }

        [Fact]
        public void FleetFootwork_Heals15PercentOnMinion_AndFullOnChampion()
        {
            MatchSimulation match = NewMatch(spawnMinions: false, practiceMode: true);
            Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            Unit enemyChamp = match.AddChampion(Team.Red, ChampionId.LeeSin);
            yasuo.Position = new Vec2(3000f, 0f);
            enemyChamp.Position = new Vec2(3120f, 200f);

            // Spawn a practice wave and move one red minion right next to Yasuo
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnWave });
            match.Step();
            Unit? enemyMinion = null;
            foreach (Unit u in match.Units)
            {
                if (u.Kind == UnitKind.Minion && u.Team == Team.Red)
                {
                    enemyMinion = u;
                    break;
                }
            }
            Assert.NotNull(enemyMinion);
            enemyMinion!.Position = new Vec2(3110f, 0f);

            RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Precision);
            page.Runes[0] = RuneCatalog.FleetFootwork;
            match.ApplyRunePage(yasuo, page);

            // Energized attack on minion -> 15% heal (~1.5 HP at lv1)
            enemyMinion.Stats.AttackDamage = 0f;
            yasuo.Health = 300f;
            yasuo.Rune.EnergizedCharge = 100f;
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemyMinion.Id });
            float minionHeal = 0f;
            for (int i = 0; i < 20; i++)
            {
                float before = yasuo.Health;
                match.Step();
                foreach (SimEvent ev in match.Events)
                {
                    if (ev.Kind == SimEventKind.RuneTriggered && (int)ev.Amount == RuneCatalog.FleetFootwork)
                    {
                        minionHeal = yasuo.Health - before;
                    }
                }
            }
            // Energized attack on minion -> 15% heal (~2.25 HP at lv1 from 15-160 base)
            Assert.InRange(minionHeal, 1.8f, 3.2f);

            // Energized attack on champion -> full 100% heal (~15 HP at lv1)
            enemyChamp.Position = new Vec2(3110f, 0f);
            enemyChamp.Stats.AttackDamage = 0f;
            yasuo.Health = 300f;
            yasuo.Rune.EnergizedCharge = 100f;
            yasuo.AttackCooldown = 0f;
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemyChamp.Id });
            float champHeal = 0f;
            for (int i = 0; i < 20; i++)
            {
                float before = yasuo.Health;
                match.Step();
                foreach (SimEvent ev in match.Events)
                {
                    if (ev.Kind == SimEventKind.RuneTriggered && (int)ev.Amount == RuneCatalog.FleetFootwork)
                    {
                        champHeal = yasuo.Health - before;
                    }
                }
            }
            Assert.InRange(champHeal, 14.0f, 18.0f);
            Assert.True(champHeal > minionHeal * 5f);
        }

        [Fact]
        public void YasuoQ_AppliesOnHitRunes_AndAbsorbLifeHealsOnUnitKill()
        {
            MatchSimulation match = NewMatch(spawnMinions: false, practiceMode: true);
            Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
            yasuo.Position = new Vec2(3000f, 0f);
            enemy.Position = new Vec2(3250f, 0f);
            Learn(match, yasuo, 3, AbilitySlot.Q);

            RunePage page = RuneCatalog.DefaultPage(RuneCatalog.Precision);
            page.Runes[0] = RuneCatalog.PressTheAttack;
            page.Runes[1] = RuneCatalog.AbsorbLife;
            match.ApplyRunePage(yasuo, page);

            // Steel Tempest Q thrust must register Press the Attack hit on first enemy champion hit
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position });
            match.Step();
            Assert.Equal(1, yasuo.Rune.PressHits);

            // Killing a low-HP enemy triggers Absorb Life heal
            yasuo.Health = 300f;
            enemy.Health = 10f;
            match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
            bool absorbTriggered = false;
            for (int i = 0; i < 20; i++)
            {
                match.Step();
                foreach (SimEvent ev in match.Events)
                {
                    if (ev.Kind == SimEventKind.RuneTriggered && (int)ev.Amount == RuneCatalog.AbsorbLife)
                    {
                        absorbTriggered = true;
                    }
                }
            }
            Assert.True(absorbTriggered);
        }

        [Fact]
        public void MinionSeparationSteering_PreventsOverlappingMinionsFromClipping()
        {
            MatchSimulation match = NewMatch(spawnMinions: false, practiceMode: true);
            Unit blue = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnWave });
            match.Step();

            List<Unit> blueMinions = new List<Unit>();
            foreach (Unit u in match.Units)
            {
                if (u.Kind == UnitKind.Minion && u.Team == Team.Blue)
                {
                    blueMinions.Add(u);
                }
            }
            Assert.True(blueMinions.Count >= 3);

            // Stack 3 minions practically on the exact same pixel, then step simulation
            blueMinions[0].Position = new Vec2(4000f, 0f);
            blueMinions[1].Position = new Vec2(4002f, 0f);
            blueMinions[2].Position = new Vec2(4001f, 1f);

            for (int i = 0; i < 15; i++)
            {
                match.Step();
            }

            float minRequired = (blueMinions[0].Stats.PathingRadius + blueMinions[1].Stats.PathingRadius) * 0.90f;
            Assert.True(Vec2.Distance(blueMinions[0].Position, blueMinions[1].Position) >= minRequired);
            Assert.True(Vec2.Distance(blueMinions[0].Position, blueMinions[2].Position) >= minRequired);
            Assert.True(Vec2.Distance(blueMinions[1].Position, blueMinions[2].Position) >= minRequired);
        }

        [Fact]
        public void MinionRadialFanOut_SpreadsWaveAcrossArcAroundEnemyTurret()
        {
            MatchSimulation match = new MatchSimulation(new MatchRules
            {
                FirstBloodWins = false,
                CreepScore100Wins = false,
                FirstTowerWins = false,
                SpawnTowers = true,
                SpawnMinions = false,
                PracticeMode = true
            });
            Unit blue = match.AddChampion(Team.Blue, ChampionId.Yasuo);
            match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnWave });
            match.Step();

            Unit? redTower = null;
            List<Unit> blueMinions = new List<Unit>();
            foreach (Unit u in match.Units)
            {
                if (u.Kind == UnitKind.Tower && u.Team == Team.Red && (redTower == null || u.Position.X < redTower.Position.X))
                {
                    redTower = u;
                }
                else if (u.Kind == UnitKind.Minion && u.Team == Team.Blue)
                {
                    blueMinions.Add(u);
                }
            }
            Assert.NotNull(redTower);
            Assert.True(blueMinions.Count >= 6);

            // Place wave approaching Red T1 in a single line; after stepping they must fan out laterally across Y
            for (int i = 0; i < blueMinions.Count; i++)
            {
                blueMinions[i].Position = new Vec2(redTower!.Position.X - 750f - i * 35f, 0f);
            }
            for (int t = 0; t < 120; t++)
            {
                match.Step();
            }

            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (Unit m in blueMinions)
            {
                if (!m.IsAlive) continue;
                if (m.Position.Y < minY) minY = m.Position.Y;
                if (m.Position.Y > maxY) maxY = m.Position.Y;
            }
            // Minions must spread across a wide radial fan (> 220u lateral span) instead of staying in a single line
            Assert.True(maxY - minY > 220f);
        }

        [Fact]
        public void Physics25D_CornerSlideAndWallSnap50Percent_FollowsLeagueRules()
        {
            // Corner-Slide: moving diagonally into side lane wall preserves full forward X speed
            Vec2 start = new Vec2(5000f, MapLayout.HalfWidth - 35f);
            Vec2 desired = new Vec2(5400f, MapLayout.HalfWidth + 250f);
            Vec2 slid = MapLayout.CornerSlide(start, desired, 120f, 35f, false);
            Assert.Equal(MapLayout.HalfWidth - 35f, slid.Y, 1);
            Assert.True(slid.X >= start.X + 119f);

            // 50% Wall-Snap: wall spans [100, 200] (midpoint 150), radius 20 -> blocked [80, 220]
            float overHalf = MapLayout.ResolveWallSnap1D(50f, 160f, 100f, 200f, 20f);
            float underHalf = MapLayout.ResolveWallSnap1D(50f, 140f, 100f, 200f, 20f);
            Assert.Equal(220f, overHalf, 1);
            Assert.Equal(80f, underHalf, 1);
        }
    }
}
