using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>Snapshot of inventory and gold prior to a shop buy/sell transaction for Undo.</summary>
    public sealed class ShopUndoEntry
    {
        public float GoldBefore { get; set; }
        public byte[] InventoryBefore { get; set; }
        public int[] CountsBefore { get; set; }
        public int MinionKillGoldCountBefore { get; set; }
    }

    /// <summary>
    /// Advanced LoL gameplay mechanics:
    /// - Deterministic Critical Strikes + Yasuo Intent (2x Crit Chance, -10% Crit Damage) + Yasuo Q Crit
    /// - Lethality & Percent Armor Penetration
    /// - Unique Item Passives (Spellblade, Cleave, Lifeline, Eclipse, % Current HP, Serylda Slow, Guardian Angel, Edge of Night Spell Shield)
    /// - Active Items (Youmuu's Ghostblade speed boost, Refillable Potion auto-refill, Control Ward true vision)
    /// - Shop Undo stack (cleared upon leaving fountain or combat)
    /// - Advanced Economy (T1 Turret Plating 5x125g + Bulwark + Backdoor Armor, First Blood +100g & Shutdown Bounty, natural HP5 regen, minion wave scaling)
    /// - Tactical Ping system (4 LoL ping types)
    /// </summary>
    public sealed partial class MatchSimulation
    {
        public const float BaseCritMultiplier = 1.75f;
        public const float YasuoCritDamageScale = 0.90f;
        public const int TurretPlatingCount = 5;
        public const float TurretPlatingExpireSeconds = 840f; // 14:00
        public const int TurretPlateGold = 125;
        public const float TurretBulwarkArmorPerPlate = 40f;
        public const float TurretBulwarkDurationSeconds = 20f;
        public const float TurretBackdoorRange = 900f;
        public const float TurretBackdoorDamageReduction = 0.66f;
        public const int FirstBloodBonusGold = 100;

        private bool firstBloodAwarded;

        // ----- Critical Strike & Armor Penetration -----

        /// <summary>
        /// Deterministic pseudo-random critical strike roll based on CritChance and unit attack sequence.
        /// Guarantees 0% never crits and 100% always crits while keeping server and tests deterministic.
        /// </summary>
        private bool RollCriticalStrike(Unit attacker)
        {
            float chance = attacker.Stats.CritChance;
            if (chance <= 0.0001f)
            {
                return false;
            }
            if (chance >= 0.9999f)
            {
                return true;
            }
            attacker.CritRollCounter++;
            // Halton/golden-ratio quasi-random sequence: smooth, streak-free, 100% deterministic.
            float sample = ((attacker.CritRollCounter * 0.61803398875f) + (attacker.Id * 0.137f)) % 1f;
            return sample < chance;
        }

        /// <summary>
        /// Computes target effective armor against a specific attacker, following LoL order of operations:
        /// 1. Armor Shred % (Black Cleaver)
        /// 2. Percent Armor Penetration (Last Whisper, Serylda's Grudge)
        /// 3. Flat Armor Penetration / Lethality (Serrated Dirk, Youmuu's, Edge of Night)
        /// Penetration cannot reduce positive armor below 0.
        /// </summary>
        private float EffectiveArmorAgainst(Unit source, Unit target, bool isCrit = false)
        {
            float armor = EffectiveArmor(target);
            if (target.Kind == UnitKind.Tower && target.TurretBulwarkUntilTick >= Tick)
            {
                armor += target.TurretBulwarkArmor;
            }
            if (source == null || armor <= 0f)
            {
                return armor;
            }
            // Yasuo R bonus: critical strikes ignore 50% of the target's bonus armor for 15s.
            if (isCrit && source.Champion == ChampionId.Yasuo && source.LastBreathArmorPenUntilTick >= Tick)
            {
                float baseArmor = target.Kind == UnitKind.Champion
                    ? StatsCatalog.ForChampion(target.Champion, target.Level).Armor
                    : target.Stats.Armor;
                float bonusArmor = Math.Max(0f, armor - baseArmor);
                armor = Math.Max(0f, armor - bonusArmor * YasuoKit.RBonusArmorPenRatio);
            }
            if (source.Stats.ArmorPenetrationPercent > 0f)
            {
                armor = armor * (1f - Math.Min(0.85f, source.Stats.ArmorPenetrationPercent));
            }
            if (source.Stats.Lethality > 0f)
            {
                armor = Math.Max(0f, armor - source.Stats.Lethality);
            }
            return armor;
        }

        // ----- Item Passives: Spellblade, Cleave, BotRK, Lifeline, Eclipse, Serylda, GA, SpellShield -----

        /// <summary>Arm Spellblade (Sheen / Trinity Force) whenever the champion casts an ability.</summary>
        private void TriggerSpellbladeOnCast(Unit unit)
        {
            if (unit == null || unit.Kind != UnitKind.Champion || unit.ItemSpellbladeRatio <= 0f)
            {
                return;
            }
            if (unit.SpellbladeCooldownUntilTick > Tick)
            {
                return;
            }
            unit.SpellbladeReadyUntilTick = Tick + TicksFor(ItemCatalog.SpellbladeWindowSeconds);
        }

        /// <summary>Consume armed Spellblade on basic attack and return bonus physical damage.</summary>
        private float ConsumeSpellbladeBonusDamage(Unit attacker)
        {
            if (attacker.ItemSpellbladeRatio <= 0f || attacker.SpellbladeReadyUntilTick < Tick)
            {
                return 0f;
            }
            attacker.SpellbladeReadyUntilTick = 0;
            attacker.SpellbladeCooldownUntilTick = Tick + TicksFor(ItemCatalog.SpellbladeCooldownSeconds);
            float bonus = attacker.Stats.BaseAttackDamage * attacker.ItemSpellbladeRatio;
            AddEvent(SimEventKind.ItemTriggered, attacker.Id, attacker.ItemSpellbladeRatio >= 1.5f ? 49 : 42, bonus);
            return bonus;
        }

        /// <summary>Tiamat / Ravenous Hydra Cleave: splash physical damage to nearby enemies around target.</summary>
        private void ApplyCleaveSplash(Unit attacker, Unit primaryTarget)
        {
            if (attacker.ItemCleaveRatio <= 0f || primaryTarget.Kind == UnitKind.Ward || IsStructure(primaryTarget.Kind))
            {
                return;
            }
            float splashRaw = attacker.Stats.AttackDamage * attacker.ItemCleaveRatio;
            List<Unit> candidates = new List<Unit>(units);
            bool hitAny = false;
            foreach (Unit other in candidates)
            {
                if (other.Id == primaryTarget.Id || !IsHittableByAbility(attacker, other))
                {
                    continue;
                }
                if (Vec2.Distance(primaryTarget.Position, other.Position) <= ItemCatalog.CleaveRadius + other.Stats.Radius)
                {
                    hitAny = true;
                    ApplyDamage(attacker, other, splashRaw, DamageType.Physical);
                    if (other.Health <= 0f && other.IsAlive)
                    {
                        Kill(other, attacker);
                    }
                }
            }
            if (hitAny)
            {
                AddEvent(SimEventKind.ItemTriggered, attacker.Id, attacker.ItemCleaveRatio >= 0.35f ? 50 : 27, splashRaw);
            }
        }

        /// <summary>Eclipse passive: 2 separate attacks/abilities within 2s against an enemy champion -> 6% max HP damage + shield.</summary>
        private void TrackEclipseProc(Unit attacker, Unit target)
        {
            if (!attacker.ItemHasEclipse || attacker.Kind != UnitKind.Champion || target.Kind != UnitKind.Champion)
            {
                return;
            }
            if (attacker.EclipseCooldownUntilTick > Tick)
            {
                return;
            }
            if (attacker.EclipseStackTargetId != target.Id || attacker.EclipseWindowUntilTick < Tick)
            {
                attacker.EclipseStackTargetId = target.Id;
                attacker.EclipseStacks = 1;
                attacker.EclipseWindowUntilTick = Tick + TicksFor(ItemCatalog.EclipseWindowSeconds);
                return;
            }
            attacker.EclipseStacks++;
            if (attacker.EclipseStacks >= 2)
            {
                attacker.EclipseStacks = 0;
                attacker.EclipseStackTargetId = 0;
                attacker.EclipseCooldownUntilTick = Tick + TicksFor(ItemCatalog.EclipseCooldownSeconds);

                float bonusDamage = target.Stats.MaxHealth * ItemCatalog.EclipseMaxHpDamageRatio;
                ApplyDamage(attacker, target, bonusDamage, DamageType.Physical);
                float shield = 160f + 0.40f * attacker.Stats.BonusAttackDamage;
                GiveShield(attacker, shield, Tick + TicksFor(2f));
                AddEvent(SimEventKind.ItemTriggered, attacker.Id, 52, shield);
            }
        }

        /// <summary>Serylda's Grudge passive: abilities hitting enemies below 50% HP slow them by 30% for 1s.</summary>
        private void ApplySeryldaSlowIfEligible(Unit source, Unit target)
        {
            if (!source.ItemHasSeryldaSlow || !target.IsAlive)
            {
                return;
            }
            if (target.Health <= target.Stats.MaxHealth * 0.50f)
            {
                ApplySlow(target, 0.30f, 1f, decaying: false);
            }
        }

        /// <summary>Edge of Night Spell Shield: absorbs an incoming enemy ability if off cooldown.</summary>
        private bool TryConsumeSpellShield(Unit source, Unit target)
        {
            if (target == null || !target.ItemHasSpellShield || target.Kind != UnitKind.Champion)
            {
                return false;
            }
            if (source == null || source.Team == target.Team)
            {
                return false;
            }
            if (target.SpellShieldCooldownUntilTick > Tick)
            {
                return false;
            }
            target.SpellShieldCooldownUntilTick = Tick + TicksFor(ItemCatalog.SpellShieldCooldownSeconds);
            AddEvent(SimEventKind.ItemTriggered, target.Id, 56, 1f);
            AddEvent(SimEventKind.Blocked, target.Id, source.Id, 56f);
            return true;
        }

        /// <summary>Lifeline (Immortal Shieldbow / Sterak's Gage): grants emergency shield when dropping below 30% HP.</summary>
        private void TryTriggerLifeline(Unit target)
        {
            if (target.Kind != UnitKind.Champion || !target.IsAlive)
            {
                return;
            }
            if (target.ItemLifelineBase <= 0f && target.ItemLifelineBonusHpRatio <= 0f)
            {
                return;
            }
            if (target.LifelineCooldownUntilTick > Tick)
            {
                return;
            }
            if (target.Health > target.Stats.MaxHealth * ItemCatalog.LifelineThresholdRatio)
            {
                return;
            }

            float shield = 0f;
            float duration = 3f;
            int itemId = 47;
            if (target.ItemLifelineBonusHpRatio > 0f)
            {
                float baseHp = StatsCatalog.ForChampion(target.Champion, target.Level).MaxHealth;
                float bonusHp = Math.Max(0f, target.Stats.MaxHealth - baseHp);
                shield = Math.Max(250f, bonusHp * target.ItemLifelineBonusHpRatio);
                duration = 4f;
                itemId = 54;
            }
            else
            {
                shield = target.ItemLifelineBase + (target.Level - 1) * 12.35f;
            }

            target.LifelineCooldownUntilTick = Tick + TicksFor(ItemCatalog.LifelineCooldownSeconds);
            GiveShield(target, shield, Tick + TicksFor(duration));
            AddEvent(SimEventKind.ItemTriggered, target.Id, itemId, shield);
        }

        /// <summary>Guardian Angel: prevents death once every 300s, reviving with 50% base HP and brief untargetability.</summary>
        private bool TryTriggerGuardianAngel(Unit victim)
        {
            if (victim.Kind != UnitKind.Champion || !victim.ItemHasGuardianAngel)
            {
                return false;
            }
            if (victim.GuardianAngelCooldownUntilTick > Tick)
            {
                return false;
            }
            victim.GuardianAngelCooldownUntilTick = Tick + TicksFor(ItemCatalog.GuardianAngelCooldownSeconds);
            float baseHp = StatsCatalog.ForChampion(victim.Champion, victim.Level).MaxHealth;
            victim.Health = Math.Min(victim.Stats.MaxHealth, baseHp * 0.50f);
            victim.UntargetableUntilTick = Tick + TicksFor(ItemCatalog.GuardianAngelStasisSeconds);
            victim.BurnUntilTick = 0;
            victim.DeathMarkUntilTick = 0;
            victim.Displacement = null;
            AddEvent(SimEventKind.GuardianAngelRevive, victim.Id, 0, victim.Health);
            AddEvent(SimEventKind.ItemTriggered, victim.Id, 55, victim.Health);
            return true;
        }

        // ----- Shop Undo & Fountain Refill -----

        private void PushShopUndoSnapshot(Unit unit)
        {
            ShopUndoEntry entry = new ShopUndoEntry
            {
                GoldBefore = unit.Gold,
                InventoryBefore = (byte[])unit.Inventory.Clone(),
                CountsBefore = (int[])unit.InventoryCounts.Clone(),
                MinionKillGoldCountBefore = unit.MinionKillGoldCount
            };
            unit.ShopUndoHistory.Add(entry);
            if (unit.ShopUndoHistory.Count > 12)
            {
                unit.ShopUndoHistory.RemoveAt(0);
            }
        }

        private void ClearShopUndo(Unit unit)
        {
            if (unit != null && unit.ShopUndoHistory.Count > 0)
            {
                unit.ShopUndoHistory.Clear();
            }
        }

        private void UndoShop(Unit unit)
        {
            if (!CanShop(unit) || unit.ShopUndoHistory.Count == 0)
            {
                return;
            }
            ShopUndoEntry last = unit.ShopUndoHistory[unit.ShopUndoHistory.Count - 1];
            unit.ShopUndoHistory.RemoveAt(unit.ShopUndoHistory.Count - 1);

            unit.Gold = last.GoldBefore;
            for (int i = 0; i < ItemCatalog.InventorySlots; i++)
            {
                unit.Inventory[i] = last.InventoryBefore[i];
                unit.InventoryCounts[i] = last.CountsBefore[i];
            }
            unit.MinionKillGoldCount = last.MinionKillGoldCountBefore;
            RecalculateStats(unit);
            AddEvent(SimEventKind.ItemTriggered, unit.Id, 0, -1f);
        }

        /// <summary>Refills Refillable Potion to 2 charges when champion is in their own fountain.</summary>
        private void RefillPotionsInFountain(Unit unit)
        {
            if (!IsUnitInOwnFountain(unit))
            {
                ClearShopUndo(unit);
                return;
            }
            for (int i = 0; i < ItemCatalog.InventorySlots; i++)
            {
                if (unit.Inventory[i] == ItemCatalog.RefillablePotionId && unit.InventoryCounts[i] < ItemCatalog.RefillableMaxCharges)
                {
                    unit.InventoryCounts[i] = ItemCatalog.RefillableMaxCharges;
                }
            }
        }

        /// <summary>Places a Control Ward (4 HP, permanent, max 1 per champion, reveals brush & enemy wards).</summary>
        private void PlaceControlWard(Unit unit, Vec2 point)
        {
            Vec2 target = point;
            if (target.Length() < 1f)
            {
                target = unit.Position + new Vec2((float)Math.Cos(unit.Facing), (float)Math.Sin(unit.Facing)) * 260f;
            }
            Vec2 offset = target - unit.Position;
            float distance = offset.Length();
            if (distance > LeeSinKit.WardRange)
            {
                target = unit.Position + offset * (LeeSinKit.WardRange / distance);
            }
            target = ClampToMap(target, 30f);

            // Replace existing Control Ward owned by this champion (LoL rule: max 1 active Control Ward).
            if (unit.ActiveControlWardId != 0)
            {
                Unit oldWard = Find(unit.ActiveControlWardId);
                if (oldWard != null && oldWard.IsAlive)
                {
                    oldWard.State = UnitState.Dead;
                    removedThisTick.Add(oldWard);
                }
            }

            UnitStats stats = new UnitStats
            {
                MaxHealth = ItemCatalog.ControlWardHealth,
                Radius = 32f
            };
            Unit ward = CreateUnit(UnitKind.Ward, unit.Team, stats, target);
            ward.OwnerId = unit.Id;
            ward.IsControlWard = true;
            ward.LifetimeRemaining = 999999f;
            unit.ActiveControlWardId = ward.Id;
            AddEvent(SimEventKind.WardPlaced, ward.Id, unit.Id, 2f); // Amount=2 marks Control Ward
        }

        // ----- Advanced Economy: Turret Plating, Backdoor Armor, Shutdown Bounty, Natural HP5 -----

        private void InitTurretPlating(Unit tower)
        {
            if (rules.EnableAdvancedEconomy && tower.StructureTier == 1)
            {
                tower.TurretPlatesRemaining = TurretPlatingCount;
            }
        }

        /// <summary>Checks if a T1 tower lost a 20% health plate during the first 14 minutes and rewards 125g.</summary>
        private void CheckTurretPlateDestroyed(Unit source, Unit tower)
        {
            if (!rules.EnableAdvancedEconomy || tower.Kind != UnitKind.Tower || tower.StructureTier != 1)
            {
                return;
            }
            if (ElapsedSeconds > TurretPlatingExpireSeconds)
            {
                tower.TurretPlatesRemaining = 0;
                return;
            }
            if (tower.TurretPlatesRemaining <= 0)
            {
                return;
            }

            // 5 plates: broken at 80%, 60%, 40%, 20%, 0% remaining health
            while (tower.TurretPlatesRemaining > 0)
            {
                float threshold = (tower.TurretPlatesRemaining - 1) * (tower.Stats.MaxHealth / TurretPlatingCount);
                if (tower.Health > threshold)
                {
                    break;
                }
                tower.TurretPlatesRemaining--;
                tower.TurretBulwarkArmor = (TurretPlatingCount - tower.TurretPlatesRemaining) * TurretBulwarkArmorPerPlate;
                tower.TurretBulwarkUntilTick = Tick + TicksFor(TurretBulwarkDurationSeconds);

                Unit beneficiary = source;
                if (beneficiary == null || beneficiary.Kind != UnitKind.Champion)
                {
                    // Award to nearest opposing champion within 1200 units if a minion cracked the plate
                    beneficiary = FindNearestChampionOfTeam(MapLayout.Opponent(tower.Team), tower.Position, 1200f);
                }
                if (beneficiary != null)
                {
                    AddGold(beneficiary, TurretPlateGold);
                    AddEvent(SimEventKind.GoldGained, beneficiary.Id, tower.Id, TurretPlateGold);
                    AddEvent(SimEventKind.TurretPlateDestroyed, beneficiary.Id, tower.Id, TurretPlateGold);
                }
                else
                {
                    AddEvent(SimEventKind.TurretPlateDestroyed, 0, tower.Id, TurretPlateGold);
                }
            }
        }

        private Unit FindNearestChampionOfTeam(Team team, Vec2 point, float maxRange)
        {
            Unit best = null;
            float bestDist = maxRange;
            foreach (Unit u in units)
            {
                if (u.Kind == UnitKind.Champion && u.Team == team && u.IsAlive)
                {
                    float d = Vec2.Distance(u.Position, point);
                    if (d <= bestDist)
                    {
                        best = u;
                        bestDist = d;
                    }
                }
            }
            return best;
        }

        /// <summary>Backdoor Protection: enemy towers without nearby opposing minions take 66% reduced damage.</summary>
        private float ApplyTowerBackdoorProtection(Unit tower, float damage)
        {
            if (!rules.EnableAdvancedEconomy || tower.Kind != UnitKind.Tower)
            {
                return damage;
            }
            Team enemyTeam = MapLayout.Opponent(tower.Team);
            foreach (Unit u in units)
            {
                if (u.Kind == UnitKind.Minion && u.Team == enemyTeam && u.IsAlive
                    && Vec2.Distance(u.Position, tower.Position) <= TurretBackdoorRange)
                {
                    return damage;
                }
            }
            return damage * (1f - TurretBackdoorDamageReduction);
        }

        /// <summary>Computes champion kill bounty including First Blood (+100g) and Shutdown/Death streak adjustments.</summary>
        private int ComputeChampionKillBounty(Unit victim, Unit killer)
        {
            if (!rules.EnableAdvancedEconomy)
            {
                return LaneEconomy.ChampionKillGold;
            }

            int bounty = LaneEconomy.ChampionKillGold;
            if (!firstBloodAwarded)
            {
                firstBloodAwarded = true;
                bounty += FirstBloodBonusGold;
            }
            else if (victim.KillStreak >= 2)
            {
                // Shutdown bounty: +150g per streak kill beyond 1, capped at 1000g total
                int extra = Math.Min(700, (victim.KillStreak - 1) * 150);
                bounty += extra;
            }
            else if (victim.DeathStreak >= 1)
            {
                // Dying repeatedly reduces bounty down to minimum 100g
                bounty = Math.Max(100, LaneEconomy.ChampionKillGold - victim.DeathStreak * 45);
            }

            victim.KillStreak = 0;
            victim.DeathStreak++;
            killer.KillStreak++;
            killer.DeathStreak = 0;
            return bounty;
        }

        /// <summary>Natural champion HP5 regeneration (when EnableAdvancedEconomy is on).</summary>
        private void UpdateNaturalHealthRegen(Unit unit)
        {
            if (!rules.EnableAdvancedEconomy || unit.Kind != UnitKind.Champion || !unit.IsAlive)
            {
                return;
            }
            if (unit.Health >= unit.Stats.MaxHealth || unit.Stats.HealthRegenPerSecond <= 0f)
            {
                return;
            }
            unit.Health = Math.Min(unit.Stats.MaxHealth, unit.Health + unit.Stats.HealthRegenPerSecond * tickSeconds);
        }

        /// <summary>Scales minion stats slightly every 90 seconds like League of Legends.</summary>
        private void ApplyMinionWaveScaling(Unit minion)
        {
            if (!rules.EnableAdvancedEconomy)
            {
                return;
            }
            int upgradeSteps = (int)(ElapsedSeconds / 90f);
            if (upgradeSteps <= 0)
            {
                return;
            }
            if (minion.MinionType == MinionType.Melee)
            {
                minion.Stats.MaxHealth += 21f * upgradeSteps;
                minion.Stats.AttackDamage += 1.5f * upgradeSteps;
            }
            else if (minion.MinionType == MinionType.Caster)
            {
                minion.Stats.MaxHealth += 14f * upgradeSteps;
                minion.Stats.AttackDamage += 2.2f * upgradeSteps;
            }
            else if (minion.MinionType == MinionType.Cannon)
            {
                minion.Stats.MaxHealth += 62f * upgradeSteps;
                minion.Stats.AttackDamage += 3.0f * upgradeSteps;
            }
            minion.Health = minion.Stats.MaxHealth;
        }

        // ----- Tactical Ping -----

        private void HandlePingCommand(Unit unit, PlayerCommand command)
        {
            // Anti-spam: 0.75s minimum interval between pings per player
            if (unit.LastPingTick > 0 && Tick - unit.LastPingTick < TicksFor(0.75f))
            {
                return;
            }
            unit.LastPingTick = Tick;
            int pingKind = Math.Max(1, Math.Min(4, command.TargetId));
            Vec2 clamped = ClampToMap(command.Point, 0f);
            int gx = Math.Max(0, Math.Min(9999, (int)Math.Round(clamped.X)));
            int gy = Math.Max(0, Math.Min(9999, (int)Math.Round(clamped.Y + 3000f)));
            int encodedPos = gx * 10000 + gy;
            AddEvent(SimEventKind.Ping, unit.Id, encodedPos, pingKind);
        }
    }
}
