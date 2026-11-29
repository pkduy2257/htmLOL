using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Server-side AI opponent controller for 1v1 Bot Matches.
    /// Executes tactical decisions (skill leveling, shop purchases, last-hitting minions,
    /// turret safety, champion combos, recall when low HP, and objective pushing) using the same
    /// PlayerCommand pipeline as human players.
    /// </summary>
    public sealed class BotController
    {
        // Keep exact 1.0x AI decision cadence (~133 ms = 7.5 Hz) independent of SimulationSettings.TicksPerSecond
        private static readonly int DecisionIntervalTicks = Math.Max(1, (int)Math.Round(SimulationSettings.TicksPerSecond * 4.0 / 30.0));
        private const float SafeRetreatHealthRatio = 0.28f;
        private const float PotionUseHealthRatio = 0.62f;
        private const float TowerDangerBuffer = 860f;
        private const float EngageRange = 850f;
        private const float LastHitHealthThreshold = 115f;

        private static readonly byte[] BruiserBuild = new byte[] { 8, 6, 26, 24, 36, 33, 22, 17, 37 };
        private static readonly byte[] CritBuild = new byte[] { 8, 6, 32, 22, 17, 37, 26, 36 };

        public int UnitId { get; }

        public BotController(int unitId)
        {
            UnitId = unitId;
        }

        public void Think(MatchSimulation sim)
        {
            if (sim.IsFinished || (sim.Tick + UnitId) % DecisionIntervalTicks != 0)
            {
                return;
            }

            Unit bot = sim.Find(UnitId);
            if (bot == null || bot.Kind != UnitKind.Champion)
            {
                return;
            }

            LevelUpIfAvailable(sim, bot);

            if (MatchSimulation.CanShop(bot))
            {
                TryBuyItems(sim, bot);
            }

            if (!bot.IsAlive)
            {
                return;
            }

            // Wait in fountain until healthy.
            if ((MapLayout.IsInOwnFountain(bot.Team, bot.Position) || MapLayout.IsInOwnBaseFountain(bot.Team, bot.Position))
                && bot.Health < bot.Stats.MaxHealth * 0.92f)
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Stop });
                return;
            }

            float hpRatio = bot.Stats.MaxHealth > 0f ? bot.Health / bot.Stats.MaxHealth : 1f;
            if (hpRatio < PotionUseHealthRatio && bot.PotionUntilTick < sim.Tick)
            {
                TryUseHealthPotion(sim, bot);
            }

            if (hpRatio < 0.30f && bot.HealCooldown <= 0f && HasSpell(bot, SummonerSpell.Heal))
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Heal });
            }

            // If currently recalling safely, keep recalling.
            Unit enemyChamp = FindVisibleEnemyChampion(sim, bot);
            if (bot.State == UnitState.Recalling)
            {
                if (enemyChamp == null || Vec2.Distance(bot.Position, enemyChamp.Position) > 1100f)
                {
                    return;
                }
            }

            // 1. Retreat if standing under an enemy tower without allied minions tanking.
            Unit threateningTower = FindDangerousEnemyTower(sim, bot);
            if (threateningTower != null)
            {
                Vec2 retreatPoint = RetreatPointFor(sim, bot);
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Move, Point = retreatPoint });
                return;
            }

            // 1.5. Sidestep Dodge incoming enemy linear skillshots (Yasuo Q3 Tornado, Lee Sin Sonic Wave, Zed Shuriken).
            Vec2 dodgePoint;
            if (TryFindSkillshotDodgePoint(sim, bot, out dodgePoint))
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Move, Point = dodgePoint });
                return;
            }

            // 2. Low health (<28%) OR banked enough gold for a major item (>=1300g) -> retreat safely and Recall to shop.
            bool shouldRecallForShop = bot.Gold >= 1300f && (enemyChamp == null || Vec2.Distance(bot.Position, enemyChamp.Position) > 1050f);
            if (hpRatio < SafeRetreatHealthRatio || shouldRecallForShop)
            {
                Vec2 safePos = RetreatPointFor(sim, bot);
                float distToSafe = Vec2.Distance(bot.Position, safePos);
                bool enemyFar = enemyChamp == null || Vec2.Distance(bot.Position, enemyChamp.Position) > 1050f;
                if (enemyFar && (distToSafe < 450f || shouldRecallForShop))
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Recall });
                }
                else
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Move, Point = safePos });
                }
                return;
            }

            // 3. Utility Trading / All-in Lethal Check on visible enemy champion when safe.
            if (enemyChamp != null)
            {
                float distToEnemy = Vec2.Distance(bot.Position, enemyChamp.Position);
                if (distToEnemy <= EngageRange && !IsPositionUnderUnsupportedEnemyTower(sim, bot.Team, enemyChamp.Position))
                {
                    TryCombatSpells(sim, bot, enemyChamp, distToEnemy);

                    float enemyHpRatio = enemyChamp.Stats.MaxHealth > 0f ? enemyChamp.Health / enemyChamp.Stats.MaxHealth : 1f;
                    float estBurst = bot.Stats.AttackDamage * 2.4f + (bot.IgniteCooldown <= 0f ? 140f : 0f);
                    bool lethalAllIn = enemyChamp.Health <= estBurst && hpRatio >= 0.30f;
                    bool shouldTrade = lethalAllIn || (distToEnemy <= 420f && (hpRatio >= enemyHpRatio - 0.12f || enemyHpRatio < 0.35f));
                    if (shouldTrade)
                    {
                        sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemyChamp.Id });
                        return;
                    }
                }
            }

            // 4. Last-hit low HP enemy minion.
            Unit lastHitMinion = FindBestMinionTarget(sim, bot, true);
            if (lastHitMinion != null)
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Attack, TargetId = lastHitMinion.Id });
                return;
            }

            // 5. Push targetable enemy structure when allied minions are near it.
            Unit targetStructure = FindPushableStructure(sim, bot);
            if (targetStructure != null)
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Attack, TargetId = targetStructure.Id });
                return;
            }

            // 6. Farm nearest safe enemy minion.
            Unit anyMinion = FindBestMinionTarget(sim, bot, false);
            if (anyMinion != null)
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Attack, TargetId = anyMinion.Id });
                return;
            }

            // 7. Advance along the mid lane to meet the wave / contest mid.
            Vec2 laneTarget = ChooseLaneAnchor(sim, bot);
            if (Vec2.Distance(bot.Position, laneTarget) > 90f)
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Move, Point = laneTarget });
            }
            else
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Stop });
            }
        }

        /// <summary>
        /// Phase 4 Tactical Sidestep: detects enemy linear skillshots (Yasuo Q3 Tornado, Sonic Wave, Shuriken)
        /// heading toward the bot within 1.0s and steps perpendicular to the projectile vector without walking under enemy towers.
        /// </summary>
        private bool TryFindSkillshotDodgePoint(MatchSimulation sim, Unit bot, out Vec2 dodgePoint)
        {
            dodgePoint = Vec2.Zero;
            foreach (Projectile proj in sim.Projectiles)
            {
                if (proj.Team == bot.Team) continue;
                Vec2 rel = bot.Position - proj.Position;
                float along = rel.X * proj.Direction.X + rel.Y * proj.Direction.Y;
                float lookAhead = Math.Min(proj.RangeRemaining, proj.Speed * 0.95f);
                if (along < -bot.Stats.Radius || along > lookAhead + bot.Stats.Radius) continue;

                // Perpendicular signed distance from projectile ray to bot
                Vec2 perp = new Vec2(-proj.Direction.Y, proj.Direction.X);
                float signedLat = rel.X * perp.X + rel.Y * perp.Y;
                float dangerRadius = bot.Stats.Radius + proj.HalfWidth + 45f;
                if (Math.Abs(signedLat) > dangerRadius) continue;

                float sideSign = signedLat >= 0f ? 1f : -1f;
                Vec2 candA = MapLayout.Clamp(bot.Position + perp * (sideSign * 220f), bot.Stats.Radius);
                Vec2 candB = MapLayout.Clamp(bot.Position - perp * (sideSign * 220f), bot.Stats.Radius);
                if (!IsPositionUnderUnsupportedEnemyTower(sim, bot.Team, candA) && Vec2.Distance(bot.Position, candA) > 60f)
                {
                    dodgePoint = candA;
                    return true;
                }
                if (!IsPositionUnderUnsupportedEnemyTower(sim, bot.Team, candB) && Vec2.Distance(bot.Position, candB) > 60f)
                {
                    dodgePoint = candB;
                    return true;
                }
            }
            return false;
        }

        private void LevelUpIfAvailable(MatchSimulation sim, Unit bot)
        {
            if (MatchSimulation.UnspentSkillPoints(bot) <= 0)
            {
                return;
            }

            AbilitySlot[] priority = new AbilitySlot[] { AbilitySlot.R, AbilitySlot.Q, AbilitySlot.E, AbilitySlot.W };
            foreach (AbilitySlot slot in priority)
            {
                if (CanLevelSlot(bot, slot))
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = slot });
                    return;
                }
            }
        }

        private static bool CanLevelSlot(Unit unit, AbilitySlot slot)
        {
            int rank = unit.AbilityRanks[(int)slot];
            if (slot == AbilitySlot.R)
            {
                int maxRank = unit.Level >= 16 ? 3 : (unit.Level >= 11 ? 2 : (unit.Level >= 6 ? 1 : 0));
                return rank < maxRank;
            }
            int cap = Math.Min(5, (unit.Level + 1) / 2);
            return rank < cap;
        }

        private void TryBuyItems(MatchSimulation sim, Unit bot)
        {
            byte[] build = bot.Champion == ChampionId.Yasuo ? CritBuild : BruiserBuild;
            foreach (byte itemId in build)
            {
                if (OwnsItem(bot, itemId))
                {
                    continue;
                }
                ItemDefinition item = ItemCatalog.Find(itemId);
                if (item == null)
                {
                    continue;
                }
                PurchasePlan plan = ItemCatalog.PlanPurchase(bot.Inventory, bot.InventoryCounts, item);
                if (!ItemCatalog.BootsRuleAllows(bot.Inventory, item, plan))
                {
                    continue;
                }
                if (bot.Gold >= plan.Cost)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = itemId });
                    return;
                }
            }

            // Buy 1 health potion if carrying none and has spare gold.
            if (!OwnsItem(bot, ItemCatalog.HealthPotionId) && bot.Gold >= 50 && HasFreeSlot(bot))
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = ItemCatalog.HealthPotionId });
            }
        }

        private static bool OwnsItem(Unit bot, byte itemId)
        {
            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                if (bot.Inventory[slot] == itemId)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasFreeSlot(Unit bot)
        {
            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                if (bot.Inventory[slot] == 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void TryUseHealthPotion(MatchSimulation sim, Unit bot)
        {
            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                if (bot.Inventory[slot] == ItemCatalog.HealthPotionId && bot.InventoryCounts[slot] > 0)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = slot });
                    return;
                }
            }
        }

        private void TryCombatSpells(MatchSimulation sim, Unit bot, Unit enemy, float dist)
        {
            float enemyHpRatio = enemy.Stats.MaxHealth > 0f ? enemy.Health / enemy.Stats.MaxHealth : 1f;
            float botHpRatio = bot.Stats.MaxHealth > 0f ? bot.Health / bot.Stats.MaxHealth : 1f;

            // Ignite to finish low HP targets.
            if (enemyHpRatio < 0.36f && dist <= LeeSinKit.IgniteRange + enemy.Stats.Radius
                && bot.IgniteCooldown <= 0f && HasSpell(bot, SummonerSpell.Ignite))
            {
                sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ignite, TargetId = enemy.Id, Point = enemy.Position });
            }

            // Ultimate execution / combo.
            if (CanCastSlot(sim, bot, AbilitySlot.R))
            {
                if (bot.Champion == ChampionId.Yasuo && enemy.IsAirborne && dist <= YasuoKit.RRange)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.R, TargetId = enemy.Id, Point = enemy.Position });
                    return;
                }
                if (bot.Champion == ChampionId.LeeSin && enemyHpRatio < 0.42f && dist <= LeeSinKit.RRange + enemy.Stats.Radius + bot.Stats.Radius)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.R, TargetId = enemy.Id, Point = enemy.Position });
                    return;
                }
                if (bot.Champion == ChampionId.Zed && enemyHpRatio < 0.55f && dist <= ZedKit.RRange + enemy.Stats.Radius)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.R, TargetId = enemy.Id, Point = enemy.Position });
                    return;
                }
            }

            // Q poke / follow-up.
            if (CanCastSlot(sim, bot, AbilitySlot.Q))
            {
                bool isLeeQ2 = bot.Champion == ChampionId.LeeSin && bot.RecastUntilTick[(int)AbilitySlot.Q] >= sim.Tick;
                float qRange = bot.Champion == ChampionId.Yasuo
                    ? (bot.WindStacks >= 2 ? YasuoKit.QTornadoRange : YasuoKit.QRange)
                    : (bot.Champion == ChampionId.Zed ? ZedKit.QRange : LeeSinKit.QRange);
                if (isLeeQ2 || dist <= qRange)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position, TargetId = enemy.Id });
                    return;
                }
            }

            // E close-range burst / gap closer.
            if (CanCastSlot(sim, bot, AbilitySlot.E))
            {
                float eRange = bot.Champion == ChampionId.Yasuo ? YasuoKit.ERange : (bot.Champion == ChampionId.Zed ? ZedKit.ERadius : LeeSinKit.ERadius);
                if (dist <= eRange + enemy.Stats.Radius)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E, Point = enemy.Position, TargetId = enemy.Id });
                    return;
                }
            }

            // W defensive shield / shadow / windwall.
            if (CanCastSlot(sim, bot, AbilitySlot.W))
            {
                if (bot.Champion == ChampionId.LeeSin && botHpRatio < 0.72f && dist <= 450f)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.W, Point = bot.Position, TargetId = 0 });
                }
                else if (bot.Champion == ChampionId.Zed && dist <= 650f && dist >= 220f)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.W, Point = enemy.Position, TargetId = 0 });
                }
                else if (bot.Champion == ChampionId.Yasuo && botHpRatio < 0.65f && dist <= 550f)
                {
                    sim.Enqueue(UnitId, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.W, Point = enemy.Position, TargetId = 0 });
                }
            }
        }

        private static bool CanCastSlot(MatchSimulation sim, Unit bot, AbilitySlot slot)
        {
            int index = (int)slot;
            if (bot.AbilityRanks[index] <= 0)
            {
                return false;
            }
            if (bot.RecastUntilTick[index] >= sim.Tick)
            {
                return true;
            }
            return bot.AbilityCooldowns[index] <= 0f;
        }

        private static bool HasSpell(Unit bot, SummonerSpell spell)
        {
            return bot.SpellD == spell || bot.SpellF == spell;
        }

        private static Unit FindVisibleEnemyChampion(MatchSimulation sim, Unit bot)
        {
            Unit closest = null;
            float bestDist = float.MaxValue;
            foreach (Unit unit in sim.Units)
            {
                if (unit.Kind == UnitKind.Champion && unit.Team != bot.Team && unit.IsAlive && sim.IsVisibleToTeam(unit, bot.Team))
                {
                    float dist = Vec2.Distance(bot.Position, unit.Position);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        closest = unit;
                    }
                }
            }
            return closest;
        }

        private static Unit FindDangerousEnemyTower(MatchSimulation sim, Unit bot)
        {
            foreach (Unit tower in sim.Units)
            {
                if (tower.Kind != UnitKind.Tower || tower.Team == bot.Team || !tower.IsAlive)
                {
                    continue;
                }
                float dist = Vec2.Distance(bot.Position, tower.Position);
                if (dist > TowerDangerBuffer)
                {
                    continue;
                }
                if (tower.OrderTargetId == bot.Id || !HasAlliedMinionUnderTower(sim, bot.Team, tower))
                {
                    return tower;
                }
            }
            return null;
        }

        private static bool IsPositionUnderUnsupportedEnemyTower(MatchSimulation sim, Team myTeam, Vec2 pos)
        {
            foreach (Unit tower in sim.Units)
            {
                if (tower.Kind != UnitKind.Tower || tower.Team == myTeam || !tower.IsAlive)
                {
                    continue;
                }
                if (Vec2.Distance(pos, tower.Position) <= TowerDangerBuffer && !HasAlliedMinionUnderTower(sim, myTeam, tower))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasAlliedMinionUnderTower(MatchSimulation sim, Team myTeam, Unit enemyTower)
        {
            foreach (Unit minion in sim.Units)
            {
                if (minion.Kind == UnitKind.Minion && minion.Team == myTeam && minion.IsAlive
                    && Vec2.Distance(minion.Position, enemyTower.Position) <= enemyTower.Stats.AttackRange + 60f)
                {
                    return true;
                }
            }
            return false;
        }

        private static Unit FindBestMinionTarget(MatchSimulation sim, Unit bot, bool lastHitOnly)
        {
            Unit best = null;
            float bestScore = float.MaxValue;
            foreach (Unit unit in sim.Units)
            {
                if (unit.Kind != UnitKind.Minion || unit.Team == bot.Team || !unit.IsAlive)
                {
                    continue;
                }
                if (!sim.IsVisibleToTeam(unit, bot.Team))
                {
                    continue;
                }
                float dist = Vec2.Distance(bot.Position, unit.Position);
                if (dist > 780f)
                {
                    continue;
                }
                if (IsPositionUnderUnsupportedEnemyTower(sim, bot.Team, unit.Position))
                {
                    continue;
                }
                if (lastHitOnly && unit.Health > LastHitHealthThreshold)
                {
                    continue;
                }
                float score = lastHitOnly ? unit.Health : dist;
                if (score < bestScore)
                {
                    best = unit;
                    bestScore = score;
                }
            }
            return best;
        }

        private static Unit FindPushableStructure(MatchSimulation sim, Unit bot)
        {
            Unit best = null;
            float bestDist = 900f;
            foreach (Unit unit in sim.Units)
            {
                if (!MatchSimulation.IsStructure(unit.Kind) || unit.Team == bot.Team || !unit.IsAlive || unit.IsInvulnerable)
                {
                    continue;
                }
                float dist = Vec2.Distance(bot.Position, unit.Position);
                if (dist > bestDist)
                {
                    continue;
                }
                if (unit.Kind == UnitKind.Tower && !HasAlliedMinionUnderTower(sim, bot.Team, unit))
                {
                    continue;
                }
                best = unit;
                bestDist = dist;
            }
            return best;
        }

        private static Vec2 RetreatPointFor(MatchSimulation sim, Unit bot)
        {
            float dirHome = bot.Team == Team.Blue ? -1f : 1f;
            Unit closestAlliedTower = null;
            float bestDist = float.MaxValue;
            foreach (Unit unit in sim.Units)
            {
                if (unit.Kind == UnitKind.Tower && unit.Team == bot.Team && unit.IsAlive)
                {
                    float dist = Vec2.Distance(bot.Position, unit.Position);
                    if (dist < bestDist)
                    {
                        closestAlliedTower = unit;
                        bestDist = dist;
                    }
                }
            }
            if (closestAlliedTower != null)
            {
                return new Vec2(closestAlliedTower.Position.X + dirHome * 380f, 0f);
            }
            return MapLayout.FountainOf(bot.Team);
        }

        private static Vec2 ChooseLaneAnchor(MatchSimulation sim, Unit bot)
        {
            // Follow the furthest allied minion, staying slightly behind it for safety.
            float dirHome = bot.Team == Team.Blue ? -1f : 1f;
            Unit frontline = null;
            float bestProgress = float.MinValue;
            foreach (Unit minion in sim.Units)
            {
                if (minion.Kind != UnitKind.Minion || minion.Team != bot.Team || !minion.IsAlive)
                {
                    continue;
                }
                float progress = bot.Team == Team.Blue ? minion.Position.X : -minion.Position.X;
                if (progress > bestProgress)
                {
                    bestProgress = progress;
                    frontline = minion;
                }
            }
            if (frontline != null)
            {
                Vec2 behind = new Vec2(frontline.Position.X + dirHome * 240f, 0f);
                if (!IsPositionUnderUnsupportedEnemyTower(sim, bot.Team, behind))
                {
                    return behind;
                }
            }

            // Default mid-lane standby position before minions arrive.
            float standbyX = bot.Team == Team.Blue ? MapLayout.Length * 0.5f - 650f : MapLayout.Length * 0.5f + 650f;
            return new Vec2(standbyX, 0f);
        }
    }
}
