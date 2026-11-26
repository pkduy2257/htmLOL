using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Authentic League of Legends stat formulas & unit tables:
    /// - Curved Champion Stat Growth formula for 7 base stats: Base + g * (L - 1) * (0.7025 + 0.0175 * (L - 1))
    /// - Linear Attack Speed growth: BaseAS * (1 + AS% * (L - 1))
    /// - 3 distinct hitbox radii per unit: Gameplay Radius, Pathing Radius, Selection Radius
    /// - 90-second Minion Stat Upgrade cycles with 0 base Armor / Magic Resist on Melee/Caster/Cannon minions
    /// - Authentic Movement Speed Soft Caps (415 -> 80%, 490 -> 50%), Multiplicative % Pen & Tenacity, 500 AH Cap
    /// </summary>
    public static class StatsCatalog
    {
        public const float MaxAbilityHaste = 500f;
        public const float MoveSpeedSoftCap1 = 415f;
        public const float MoveSpeedSoftCap2 = 490f;
        public const float MinCrowdControlSeconds = 0.3f;

        /// <summary>
        /// Authentic League of Legends Curved Growth Multiplier:
        /// (L - 1) * (0.7025 + 0.0175 * (L - 1)).
        /// Grants 72% of g from level 1->2 and scales up to 128% of g from level 17->18 (exact 17*g at level 18).
        /// </summary>
        public static float CurvedGrowthMultiplier(int level)
        {
            int g = Math.Max(0, level - 1);
            return g * (0.7025f + 0.0175f * g);
        }

        /// <summary>
        /// Applies League's two Movement Speed soft caps:
        /// - 415..490: excess over 415 is multiplied by 80%
        /// - > 490: excess over 490 is multiplied by 50%
        /// </summary>
        public static float ApplyMoveSpeedSoftCaps(float rawMoveSpeed)
        {
            if (rawMoveSpeed <= MoveSpeedSoftCap1)
            {
                return Math.Max(0f, rawMoveSpeed);
            }
            if (rawMoveSpeed <= MoveSpeedSoftCap2)
            {
                return MoveSpeedSoftCap1 + (rawMoveSpeed - MoveSpeedSoftCap1) * 0.80f;
            }
            return MoveSpeedSoftCap1 + (MoveSpeedSoftCap2 - MoveSpeedSoftCap1) * 0.80f + (rawMoveSpeed - MoveSpeedSoftCap2) * 0.50f;
        }

        /// <summary>Applies League Ability Haste cooldown reduction (capped at 500 AH = 83.3% CDR).</summary>
        public static float ApplyAbilityHaste(float baseCooldown, float totalAbilityHaste)
        {
            float capped = Math.Max(0f, Math.Min(MaxAbilityHaste, totalAbilityHaste));
            return baseCooldown * 100f / (100f + capped);
        }

        /// <summary>Multiplicatively stacks two percent penetration or same-group tenacity sources: 1 - (1 - a)*(1 - b).</summary>
        public static float StackMultiplicative(float current, float additional)
        {
            float a = Math.Max(0f, Math.Min(1f, current));
            float b = Math.Max(0f, Math.Min(1f, additional));
            return 1f - (1f - a) * (1f - b);
        }

        /// <summary>Reduces a CC duration by Tenacity, respecting League's 0.3s minimum duration floor.</summary>
        public static float ApplyTenacity(float baseDurationSeconds, float tenacity)
        {
            if (baseDurationSeconds <= 0f)
            {
                return 0f;
            }
            float clamped = Math.Max(0f, Math.Min(0.95f, tenacity));
            float reduced = baseDurationSeconds * (1f - clamped);
            return Math.Max(Math.Min(baseDurationSeconds, MinCrowdControlSeconds), reduced);
        }

        public static UnitStats ForChampion(ChampionId champion, int level)
        {
            int linearLevels = Math.Max(0, level - 1);
            float curve = CurvedGrowthMultiplier(level);
            UnitStats stats = new UnitStats();
            stats.MoveSpeed = 345f;
            stats.AttackWindupFraction = 0.225f;
            stats.Radius = 65f;
            stats.PathingRadius = 35f;
            stats.SelectionRadius = 120f;

            if (champion == ChampionId.Yasuo)
            {
                stats.MaxHealth = 590f + 110f * curve;
                stats.AttackDamage = 60f + 3.0f * curve;
                stats.BaseAttackDamage = stats.AttackDamage;
                stats.Armor = 32f + 4.6f * curve;
                stats.MagicResist = 32f + 2.05f * curve;
                stats.AttackRange = 175f;
                stats.AttackSpeed = 0.697f + 0.67f * (0.035f * linearLevels);
                stats.AttackWindupFraction = 0.2167f;
                stats.HealthRegenPerSecond = (6.5f + 0.9f * curve) / 5f;
                return stats;
            }
            if (champion == ChampionId.Zed)
            {
                stats.MaxHealth = 654f + 99f * curve;
                stats.AttackDamage = 63f + 3.4f * curve;
                stats.BaseAttackDamage = stats.AttackDamage;
                stats.Armor = 32f + 4.7f * curve;
                stats.MagicResist = 29f + 2.05f * curve;
                stats.AttackRange = 125f;
                stats.AttackSpeed = 0.651f * (1f + 0.033f * linearLevels);
                stats.AttackWindupFraction = 0.1875f;
                stats.HealthRegenPerSecond = (7.0f + 0.65f * curve) / 5f;
                return stats;
            }
            stats.MaxHealth = 645f + 108f * curve;
            stats.AttackDamage = 66f + 3.7f * curve;
            stats.BaseAttackDamage = stats.AttackDamage;
            stats.Armor = 36f + 4.9f * curve;
            stats.MagicResist = 32f + 2.05f * curve;
            stats.AttackRange = 125f;
            stats.AttackSpeed = 0.651f * (1f + 0.03f * linearLevels);
            stats.AttackWindupFraction = 0.1951f;
            stats.HealthRegenPerSecond = (7.5f + 0.7f * curve) / 5f;
            return stats;
        }

        public static UnitStats ForMinion(MinionType type)
        {
            return ForMinion(type, 0f);
        }

        /// <summary>
        /// Minion stats scaled by League's 90-second upgrade cycles (HP, AD, MoveSpeed up to 425).
        /// Melee, Caster, and Cannon minions have 0 base Armor and 0 base Magic Resist for consistent champion damage.
        /// </summary>
        public static UnitStats ForMinion(MinionType type, float elapsedSeconds)
        {
            int cycles = Math.Max(0, (int)(elapsedSeconds / 90f));
            float bonusMs = elapsedSeconds >= 600f ? Math.Min(100f, (int)((elapsedSeconds - 600f) / 300f) * 25f) : 0f;

            UnitStats stats = new UnitStats();
            stats.MoveSpeed = 325f + bonusMs;
            stats.AttackWindupFraction = 0.25f;
            if (type == MinionType.Caster)
            {
                stats.MaxHealth = 296f + Math.Min(cycles, 25) * 14f;
                stats.AttackDamage = 23f + Math.Min(cycles, 25) * 1.5f;
                stats.Armor = 0f;
                stats.MagicResist = 0f;
                stats.AttackRange = 550f;
                stats.AttackSpeed = 0.667f;
                stats.Radius = 48f;
                stats.PathingRadius = 32f;
                stats.SelectionRadius = 75f;
            }
            else if (type == MinionType.Super)
            {
                stats.MaxHealth = 1600f + cycles * 100f;
                stats.AttackDamage = 190f + cycles * 5f;
                stats.Armor = 100f;
                stats.MagicResist = -30f;
                stats.AttackRange = 170f;
                stats.AttackSpeed = 0.85f;
                stats.Radius = 75f;
                stats.PathingRadius = 50f;
                stats.SelectionRadius = 110f;
            }
            else if (type == MinionType.Cannon)
            {
                stats.MaxHealth = 912f + cycles * 50f;
                stats.AttackDamage = 41f + cycles * 1.8f;
                stats.Armor = 0f;
                stats.MagicResist = 0f;
                stats.AttackRange = 300f;
                stats.AttackSpeed = 1f;
                stats.Radius = 65f;
                stats.PathingRadius = 40f;
                stats.SelectionRadius = 92f;
            }
            else
            {
                stats.MaxHealth = 477f + Math.Min(cycles, 25) * 22f;
                stats.AttackDamage = 12f + Math.Min(cycles, 25) * 1.2f;
                stats.Armor = 0f;
                stats.MagicResist = 0f;
                stats.AttackRange = 110f;
                stats.AttackSpeed = 1.25f;
                stats.Radius = 48f;
                stats.PathingRadius = 32f;
                stats.SelectionRadius = 75f;
            }
            return stats;
        }

        public static UnitStats ForTower()
        {
            return ForTower(1);
        }

        public static UnitStats ForTower(int tier)
        {
            UnitStats stats = new UnitStats();
            stats.MoveSpeed = 0f;
            stats.AttackRange = 775f;
            stats.AttackSpeed = 0.833f;
            stats.AttackWindupFraction = 0.15f;
            stats.Radius = 88.4f;
            stats.PathingRadius = 88.4f;
            stats.SelectionRadius = 135f;

            if (tier == 2)
            {
                stats.MaxHealth = 3600f;
                stats.AttackDamage = 175f;
                stats.Armor = 55f;
                stats.MagicResist = 55f;
            }
            else if (tier == 3)
            {
                stats.MaxHealth = 3800f;
                stats.AttackDamage = 185f;
                stats.Armor = 70f;
                stats.MagicResist = 70f;
            }
            else if (tier >= 5)
            {
                stats.MaxHealth = 3000f;
                stats.AttackDamage = 185f;
                stats.Armor = 70f;
                stats.MagicResist = 70f;
            }
            else
            {
                stats.MaxHealth = 3000f;
                stats.AttackDamage = 152f;
                stats.Armor = 40f;
                stats.MagicResist = 40f;
            }
            return stats;
        }

        public static UnitStats ForInhibitor()
        {
            UnitStats stats = new UnitStats();
            stats.MaxHealth = 4000f;
            stats.AttackDamage = 0f;
            stats.Armor = 20f;
            stats.MagicResist = 20f;
            stats.MoveSpeed = 0f;
            stats.AttackRange = 0f;
            stats.AttackSpeed = 0f;
            stats.Radius = 200f;
            stats.PathingRadius = 200f;
            stats.SelectionRadius = 225f;
            return stats;
        }

        public static UnitStats ForNexus()
        {
            UnitStats stats = new UnitStats();
            stats.MaxHealth = 5500f;
            stats.AttackDamage = 0f;
            stats.Armor = 0f;
            stats.MagicResist = 0f;
            stats.MoveSpeed = 0f;
            stats.AttackRange = 0f;
            stats.AttackSpeed = 0f;
            stats.Radius = 285f;
            stats.PathingRadius = 285f;
            stats.SelectionRadius = 310f;
            return stats;
        }

        public static UnitStats ForDummy()
        {
            UnitStats stats = new UnitStats();
            stats.MaxHealth = 10000f;
            stats.AttackDamage = 0f;
            stats.Armor = 50f;
            stats.MagicResist = 50f;
            stats.MoveSpeed = 0f;
            stats.AttackRange = 0f;
            stats.AttackSpeed = 0f;
            stats.Radius = 65f;
            stats.PathingRadius = 45f;
            stats.SelectionRadius = 120f;
            return stats;
        }
    }
}
