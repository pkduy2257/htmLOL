using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Hiệu ứng của ngọc bổ trợ. Mỗi nhịp tính lại chỉ số từ ngọc (<see cref="UpdateRunes"/>); các ngọc kích hoạt khi gây hoặc
    /// chịu sát thương đi qua vài điểm móc: tướng đánh trúng tướng (<see cref="RuneOnChampionHit"/>), nhận sát thương
    /// (<see cref="RuneIncomingDamage"/>), hạ gục, lính chết, bất động, lướt, nhận lá chắn. Sát thương do ngọc gây ra không
    /// kích hoạt lại ngọc khác (tránh dây chuyền). Con số theo Data Dragon 16.22.1; chỗ game gốc ghi "theo cấp" thì nội suy
    /// tuyến tính từ cấp 1 tới cấp 18. Sức mạnh thích ứng của Lee Sin luôn là sát thương vật lý (không có sức mạnh phép thuật).
    /// </summary>
    public sealed partial class MatchSimulation
    {
        /// <summary>Hai đòn cách nhau quá thời gian này thì coi là hết giao tranh với tướng (game gốc không công bố, dự án chọn 5 giây).</summary>
        public const float ChampionCombatSeconds = 5f;

        /// <summary>Bán kính nổ của Dư Chấn và bán kính tính lính chết của Lan Tràn (game gốc không công bố, dự án chọn theo tầm chia kinh nghiệm).</summary>
        public const float AftershockRadius = 350f;

        /// <summary>
        /// Trang bị trang ngọc cho tướng. Trang không hợp lệ thì bỏ qua (không mang ngọc nào); server kiểm tra trước nên không xảy ra.
        /// </summary>
        public void ApplyRunePage(Unit unit, RunePage page)
        {
            for (int index = 0; index < RunePage.RuneCount; index++)
            {
                unit.RuneIds[index] = 0;
            }
            for (int index = 0; index < RunePage.ShardCount; index++)
            {
                unit.ShardIds[index] = 0;
            }
            if (RuneCatalog.Validate(page) != null)
            {
                return;
            }
            for (int index = 0; index < RunePage.RuneCount; index++)
            {
                unit.RuneIds[index] = page.Runes[index];
            }
            for (int index = 0; index < RunePage.ShardCount; index++)
            {
                unit.ShardIds[index] = page.Shards[index];
            }
            RecalculateStats(unit);
        }

        public static bool HasRune(Unit unit, int runeId)
        {
            for (int index = 0; index < RunePage.RuneCount; index++)
            {
                if (unit.RuneIds[index] == runeId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Số hàng mảnh ngọc của tướng đang mang mảnh này (Sức Mạnh Thích Ứng ở hai hàng thì cộng dồn hai lần).</summary>
        public static int ShardCountOf(Unit unit, int shardId)
        {
            int count = 0;
            for (int index = 0; index < RunePage.ShardCount; index++)
            {
                if (unit.ShardIds[index] == shardId)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>Nội suy tuyến tính theo cấp: cấp 1 cho minValue, cấp 18 cho maxValue.</summary>
        private static float RuneScale(float minValue, float maxValue, int level)
        {
            float progress = (float)(Math.Max(1, Math.Min(LaneEconomy.MaxLevel, level)) - 1) / (LaneEconomy.MaxLevel - 1);
            return minValue + (maxValue - minValue) * progress;
        }

        /// <summary>SMCK cộng thêm dùng cho hệ số của ngọc: từ trang bị cộng với phần thích ứng từ ngọc.</summary>
        private static float RuneBonusAd(Unit unit)
        {
            return unit.Stats.BonusAttackDamage + unit.Rune.AdaptiveAttackDamage;
        }

        private void RuneEvent(Unit owner, Unit target, int runeId)
        {
            int targetId = 0;
            if (target != null)
            {
                targetId = target.Id;
            }
            AddEvent(SimEventKind.RuneTriggered, owner.Id, targetId, runeId);
        }

        /// <summary>
        /// Gây sát thương do ngọc: không kích hoạt thêm ngọc nào. Hạ gục được mục tiêu thì tính hạ gục cho chủ ngọc.
        /// </summary>
        private float RuneDamage(Unit owner, Unit target, float raw, DamageType type, int runeId)
        {
            if (!target.IsAlive || raw <= 0f)
            {
                return 0f;
            }
            float damage = ApplyDamage(owner, target, raw, type);
            RuneEvent(owner, target, runeId);
            if (damage >= 1f)
            {
                if (type == DamageType.Magic)
                {
                    AddEvent(SimEventKind.MagicDamageHit, owner.Id, target.Id, damage);
                }
                else if (type == DamageType.True)
                {
                    AddEvent(SimEventKind.TrueDamageHit, owner.Id, target.Id, damage);
                }
                else
                {
                    AddEvent(SimEventKind.AbilityHit, owner.Id, target.Id, damage);
                }
            }
            if (target.Health <= 0f && target.IsAlive)
            {
                Kill(target, owner);
            }
            return damage;
        }

        // ----- Mỗi nhịp -----

        /// <summary>
        /// Tính lại chỉ số từ ngọc và chạy các hiệu ứng theo thời gian (hồi máu dần, thiêu đốt, đốt cháy, nổ Dư Chấn, hồi năng lượng).
        /// </summary>
        private void UpdateRunes(Unit unit)
        {
            RuneState rune = unit.Rune;
            long now = Tick;
            rune.Armor = 0f;
            rune.MagicResist = 0f;
            rune.MoveSpeedFlat = 0f;
            rune.MoveSpeedRatio = 0f;
            rune.AttackSpeedBase = 0f;
            rune.AdaptiveAttackDamage = 0f;
            rune.AbilityHaste = 0f;
            rune.UltimateHaste = 0f;
            rune.SlowResist = 0f;

            UpdateIncomingRuneEffects(unit);
            if (!unit.IsAlive)
            {
                return;
            }

            UnitStats baseStats = StatsCatalog.ForChampion(unit.Champion, unit.Level);
            bool inCombat = rune.LastChampionCombatTick > 0 && now - rune.LastChampionCombatTick <= TicksFor(ChampionCombatSeconds);
            float minutes = ElapsedSeconds / 60f;

            if (HasRune(unit, RuneCatalog.Conditioning) && minutes >= 12f)
            {
                rune.Armor += 8f + (unit.Stats.Armor + 8f) * 0.03f;
                rune.MagicResist += 8f + (unit.Stats.MagicResist + 8f) * 0.03f;
            }

            if (HasRune(unit, RuneCatalog.Unflinching))
            {
                if (unit.IsAirborne || CurrentSlow(unit) > 0.01f)
                {
                    rune.UnflinchingUntil = now + TicksFor(2f);
                }
                if (now <= rune.UnflinchingUntil)
                {
                    float bonusResist = RuneScale(6f, 12f, unit.Level);
                    rune.Armor += bonusResist;
                    rune.MagicResist += bonusResist;
                }
            }

            if (HasRune(unit, RuneCatalog.Aftershock))
            {
                UpdateAftershock(unit, baseStats);
            }

            if (HasRune(unit, RuneCatalog.AbsoluteFocus) && unit.Health > unit.Stats.MaxHealth * 0.7f)
            {
                rune.AdaptiveAttackDamage += RuneScale(1.8f, 18f, unit.Level);
            }
            if (HasRune(unit, RuneCatalog.GatheringStorm))
            {
                rune.AdaptiveAttackDamage += GatheringStormDamage(minutes);
            }
            if (HasRune(unit, RuneCatalog.Waterwalking) && MapLayout.IsInRiver(unit.Position))
            {
                rune.MoveSpeedFlat += 10f;
                rune.AdaptiveAttackDamage += RuneScale(13f, 30f, unit.Level);
            }

            if (HasRune(unit, RuneCatalog.Celerity))
            {
                rune.MoveSpeedFlat += Math.Max(0f, unit.Stats.MoveSpeed - baseStats.MoveSpeed) * 0.07f;
                rune.MoveSpeedRatio += 0.01f;
            }
            if (HasRune(unit, RuneCatalog.PhaseRush) && now <= rune.PhaseActiveUntil)
            {
                // Patch 26.23 Stormraider's Surge: +40% Move Speed & 50% Slow Resist for 3s
                rune.MoveSpeedRatio += 0.40f;
                rune.SlowResist = 0.5f;
            }
            if (HasRune(unit, RuneCatalog.FleetFootwork))
            {
                if (now <= rune.FleetSpeedUntil)
                {
                    rune.MoveSpeedRatio += 0.20f;
                }
                if (rune.HasFleetLastPosition)
                {
                    float moved = Vec2.Distance(unit.Position, rune.FleetLastPosition);
                    if (moved > 0.1f && moved < 300f)
                    {
                        // Energized charges ~100 stacks per ~2400u moved (plus +6 per basic attack)
                        rune.EnergizedCharge = Math.Min(100f, rune.EnergizedCharge + moved / 24f);
                    }
                }
                rune.FleetLastPosition = unit.Position;
                rune.HasFleetLastPosition = true;
            }
            if (HasRune(unit, RuneCatalog.RelentlessHunter) && !inCombat)
            {
                rune.MoveSpeedFlat += 8f * rune.BountyStacks;
            }

            if (HasRune(unit, RuneCatalog.HailOfBlades) && rune.HailAttacksLeft > 0)
            {
                if (now - rune.HailLastTick > TicksFor(3f))
                {
                    rune.HailAttacksLeft = 0;
                    rune.HailCooldownUntil = now + TicksFor(10f);
                }
                else
                {
                    rune.AttackSpeedBase += baseStats.AttackSpeed * 0.9f;
                }
            }

            // Chuẩn Xác: Nhịp Độ Chết Người rớt từng tầng theo chu kỳ (Interval Decay: mất 1 tầng mỗi 0.5s khi hết hạn);
            // Chinh Phục mất toàn bộ cùng lúc khi hết hạn (All-at-once Expiration) — đúng chuẩn cơ chế LMHT gốc!
            if (HasRune(unit, RuneCatalog.LethalTempo))
            {
                if (rune.LethalStacks > 0 && now > rune.LethalUntil)
                {
                    long decayInterval = Math.Max(1L, TicksFor(0.5f));
                    if (unit.LethalNextDecayTick == 0 || now >= unit.LethalNextDecayTick)
                    {
                        rune.LethalStacks--;
                        unit.LethalNextDecayTick = rune.LethalStacks > 0 ? now + decayInterval : 0;
                    }
                }
                else
                {
                    unit.LethalNextDecayTick = 0;
                }
                // Patch 26.23 Lethal Tempo: +5% AS per stack (melee), up to 6 stacks (+30%) + uncapped AS > 2.5
                rune.AttackSpeedBase += rune.LethalStacks * 0.05f * baseStats.AttackSpeed;
            }
            if (HasRune(unit, RuneCatalog.Conqueror))
            {
                if (now > rune.ConquerorUntil)
                {
                    rune.ConquerorStacks = 0;
                }
                rune.AdaptiveAttackDamage += rune.ConquerorStacks * RuneScale(1.8f, 4f, unit.Level);
            }

            // Mảnh ngọc bổ trợ (Patch 26.23): +9 SMCK thích ứng, +10% tốc đánh, +8 hồi kỹ năng, +2.5% tốc chạy, +15% kháng hiệu ứng & làm chậm.
            rune.AdaptiveAttackDamage += 9f * ShardCountOf(unit, RuneShards.AdaptiveForce);
            rune.AttackSpeedBase += 0.10f * baseStats.AttackSpeed * ShardCountOf(unit, RuneShards.AttackSpeed);
            rune.AbilityHaste += 8f * ShardCountOf(unit, RuneShards.AbilityHaste);
            rune.MoveSpeedRatio += 0.025f * ShardCountOf(unit, RuneShards.MoveSpeed);

            if (HasRune(unit, RuneCatalog.Transcendence))
            {
                if (unit.Level >= 5)
                {
                    rune.AbilityHaste += 5f;
                }
                if (unit.Level >= 8)
                {
                    rune.AbilityHaste += 5f;
                }
            }
            if (HasRune(unit, RuneCatalog.UltimateHunter))
            {
                rune.UltimateHaste += 6f + 5f * rune.BountyStacks;
            }

            if (HasRune(unit, RuneCatalog.ManaflowBand) && rune.ManaflowGained >= 250f && now >= rune.ManaflowNextRegenTick)
            {
                unit.Energy = Math.Min(unit.MaxEnergy, unit.Energy + (unit.MaxEnergy - unit.Energy) * 0.01f);
                rune.ManaflowNextRegenTick = now + TicksFor(5f);
            }

            // Kháng làm chậm & kháng hiệu ứng của mảnh ngọc (15%, Patch 26.23) nhân chéo với Xung Kích Bão Tố.
            float shardSlowResist = 0.15f * ShardCountOf(unit, RuneShards.Tenacity);
            if (shardSlowResist > 0f)
            {
                rune.SlowResist = 1f - (1f - rune.SlowResist) * (1f - shardSlowResist);
            }

            if (now < rune.SecondWindUntil)
            {
                Heal(unit, rune.SecondWindHealPerSecond * tickSeconds);
            }
        }

        private static float GatheringStormDamage(float minutes)
        {
            float[] thresholds = new float[] { 10f, 20f, 30f, 40f, 50f, 60f };
            float[] values = new float[] { 5f, 14f, 29f, 48f, 72f, 101f };
            float result = 0f;
            for (int index = 0; index < thresholds.Length; index++)
            {
                if (minutes >= thresholds[index])
                {
                    result = values[index];
                }
            }
            return result;
        }

        /// <summary>Dư Chấn đang bật thì tăng giáp và kháng phép; hết thời gian thì nổ gây sát thương phép ra xung quanh.</summary>
        private void UpdateAftershock(Unit unit, UnitStats baseStats)
        {
            RuneState rune = unit.Rune;
            if (Tick <= rune.AftershockActiveUntil)
            {
                float cap = RuneScale(80f, 150f, unit.Level);
                float bonusArmor = Math.Max(0f, unit.Stats.Armor - baseStats.Armor);
                float bonusResist = Math.Max(0f, unit.Stats.MagicResist - baseStats.MagicResist);
                rune.Armor += Math.Min(35f + 0.80f * bonusArmor, cap);
                rune.MagicResist += Math.Min(35f + 0.80f * bonusResist, cap);
                return;
            }
            if (!rune.AftershockExplodePending)
            {
                return;
            }
            rune.AftershockExplodePending = false;
            float bonusHealth = Math.Max(0f, unit.Stats.MaxHealth - baseStats.MaxHealth);
            float raw = RuneScale(25f, 120f, unit.Level) + 0.08f * bonusHealth;
            List<Unit> targets = new List<Unit>(units);
            foreach (Unit target in targets)
            {
                if (!IsValidEnemy(unit, target) || (target.Kind != UnitKind.Champion && target.Kind != UnitKind.Minion))
                {
                    continue;
                }
                if (Vec2.Distance(unit.Position, target.Position) <= AftershockRadius + target.Stats.Radius)
                {
                    RuneDamage(unit, target, raw, DamageType.Magic, RuneCatalog.Aftershock);
                }
            }
        }

        /// <summary>Hiệu ứng địch gây lên tướng này theo thời gian: Lửa Tử Thần thiêu đốt và Thiêu Rụi nổ sau 1 giây.</summary>
        private void UpdateIncomingRuneEffects(Unit unit)
        {
            RuneState rune = unit.Rune;
            if (!unit.IsAlive)
            {
                return;
            }

            if (Tick < rune.DeathfireUntilTick)
            {
                Unit source = Find(rune.DeathfireSourceId);
                if (source != null)
                {
                    float perSecond = rune.DeathfirePerSecond;
                    if (Tick - rune.DeathfireStartTick >= TicksFor(3f))
                    {
                        perSecond = perSecond * 1.75f;
                    }
                    ApplyDamage(source, unit, perSecond * tickSeconds, DamageType.Magic);
                    if (unit.Health <= 0f && unit.IsAlive)
                    {
                        Kill(unit, source);
                        return;
                    }
                }
            }

            if (rune.ScorchBurnAtTick > 0 && Tick >= rune.ScorchBurnAtTick)
            {
                rune.ScorchBurnAtTick = 0;
                Unit source = Find(rune.ScorchSourceId);
                if (source != null)
                {
                    RuneDamage(source, unit, rune.ScorchBurnDamage, DamageType.Magic, RuneCatalog.Scorch);
                }
            }
        }

        // ----- Điểm móc: tướng đánh trúng tướng -----

        /// <summary>
        /// Tướng đánh trúng tướng bằng đòn đánh thường hoặc kỹ năng. dealt là sát thương thật đã gây ra.
        /// isArea cho biết kỹ năng trúng diện rộng (Lửa Tử Thần cháy ngắn hơn).
        /// </summary>
        private void RuneOnChampionHit(Unit source, Unit target, bool isAbility, bool isArea, float dealt)
        {
            RuneState rune = source.Rune;
            long now = Tick;
            bool entering = rune.LastChampionCombatTick == 0 || now - rune.LastChampionCombatTick > TicksFor(ChampionCombatSeconds);
            rune.LastChampionCombatTick = now;
            target.Rune.LastChampionCombatTick = now;

            float bonusAd = RuneBonusAd(source);
            int level = source.Level;

            // Chuẩn Xác: Chinh Phục cộng 2 dồn mỗi lần gây sát thương lên tướng (đủ 12 dồn thì hồi 8% sát thương gây ra),
            // Hiện Diện Trí Tuệ hồi 6 nội năng (hồi chiêu 8 giây), Sẵn Sàng Tấn Công giữ trạng thái làm lộ khi còn giao tranh.
            if (HasRune(source, RuneCatalog.Conqueror) && dealt > 0f)
            {
                rune.ConquerorStacks = Math.Min(12, rune.ConquerorStacks + 2);
                rune.ConquerorUntil = now + TicksFor(5f);
                if (rune.ConquerorStacks >= 12)
                {
                    Heal(source, dealt * 0.08f);
                }
            }
            if (HasRune(source, RuneCatalog.PresenceOfMind) && dealt > 0f && now >= rune.PresenceCooldownUntil)
            {
                rune.PresenceCooldownUntil = now + TicksFor(8f);
                source.Energy = Math.Min(source.MaxEnergy, source.Energy + 6f);
            }
            if (HasRune(source, RuneCatalog.PressTheAttack) && rune.PressTargetId == target.Id && now <= rune.PressActiveUntil)
            {
                rune.PressActiveUntil = now + TicksFor(ChampionCombatSeconds);
            }

            if (HasRune(source, RuneCatalog.FirstStrike))
            {
                if (entering && now >= rune.FirstStrikeCooldownUntil)
                {
                    rune.FirstStrikeActiveUntil = now + TicksFor(3f);
                    rune.FirstStrikeCooldownUntil = now + TicksFor(RuneScale(25f, 15f, level));
                    AddGold(source, 10f);
                    RuneEvent(source, target, RuneCatalog.FirstStrike);
                }
                if (now <= rune.FirstStrikeActiveUntil && dealt > 0f)
                {
                    float extra = dealt * 0.07f;
                    RuneDamage(source, target, extra, DamageType.True, RuneCatalog.FirstStrike);
                    AddGold(source, extra * 0.5f);
                    if (!target.IsAlive)
                    {
                        return;
                    }
                }
            }

            if (HasRune(source, RuneCatalog.CheapShot) && now >= rune.CheapShotCooldownUntil && (target.IsAirborne || CurrentSlow(target) > 0.01f))
            {
                rune.CheapShotCooldownUntil = now + TicksFor(4f);
                RuneDamage(source, target, RuneScale(10f, 45f, level), DamageType.True, RuneCatalog.CheapShot);
                if (!target.IsAlive)
                {
                    return;
                }
            }

            if (HasRune(source, RuneCatalog.SuddenImpact) && now <= rune.SuddenImpactActiveUntil && now >= rune.SuddenImpactCooldownUntil)
            {
                rune.SuddenImpactCooldownUntil = now + TicksFor(10f);
                RuneDamage(source, target, RuneScale(20f, 80f, level), DamageType.True, RuneCatalog.SuddenImpact);
                if (!target.IsAlive)
                {
                    return;
                }
            }

            if (HasRune(source, RuneCatalog.Electrocute))
            {
                if (rune.ElectrocuteHits == 0 || now - rune.ElectrocuteFirstTick > TicksFor(3f))
                {
                    rune.ElectrocuteHits = 0;
                    rune.ElectrocuteFirstTick = now;
                }
                rune.ElectrocuteHits++;
                if (rune.ElectrocuteHits >= 3 && now >= rune.ElectrocuteCooldownUntil)
                {
                    rune.ElectrocuteHits = 0;
                    rune.ElectrocuteCooldownUntil = now + TicksFor(20f);
                    RuneDamage(source, target, RuneScale(70f, 240f, level) + 0.1f * bonusAd, DamageType.Physical, RuneCatalog.Electrocute);
                    if (!target.IsAlive)
                    {
                        return;
                    }
                }
            }

            if (HasRune(source, RuneCatalog.DarkHarvest) && now >= rune.DarkHarvestCooldownUntil && target.Health < target.Stats.MaxHealth * 0.5f)
            {
                rune.DarkHarvestCooldownUntil = now + TicksFor(35f);
                RuneDamage(source, target, 30f + 11f * rune.Souls + 0.1f * bonusAd, DamageType.Physical, RuneCatalog.DarkHarvest);
                if (!target.IsAlive)
                {
                    return;
                }
            }

            if (HasRune(source, RuneCatalog.TasteOfBlood) && now >= rune.TasteCooldownUntil)
            {
                rune.TasteCooldownUntil = now + TicksFor(20f);
                Heal(source, RuneScale(16f, 40f, level) + 0.15f * bonusAd);
                RuneEvent(source, target, RuneCatalog.TasteOfBlood);
            }

            if (isAbility)
            {
                if (!RuneOnAbilityHit(source, target, isArea, dealt))
                {
                    return;
                }
            }
            else if (!RuneOnAttackHit(source, target))
            {
                return;
            }

            if (HasRune(source, RuneCatalog.PhaseRush) && now >= rune.PhaseCooldownUntil)
            {
                if (now - rune.PhaseWindowStart > TicksFor(3f))
                {
                    rune.PhaseWindowStart = now;
                    rune.PhaseDamage = 0f;
                }
                rune.PhaseDamage += dealt;
                if (rune.PhaseDamage >= target.Stats.MaxHealth * 0.25f)
                {
                    rune.PhaseDamage = 0f;
                    rune.PhaseActiveUntil = now + TicksFor(3f);
                    rune.PhaseCooldownUntil = now + TicksFor(RuneScale(20f, 10f, level));
                    RuneEvent(source, null, RuneCatalog.PhaseRush);
                }
            }
        }

        /// <summary>Phần chỉ kích hoạt khi dùng kỹ năng. Trả về false nếu mục tiêu đã chết.</summary>
        private bool RuneOnAbilityHit(Unit source, Unit target, bool isArea, float dealt)
        {
            RuneState rune = source.Rune;
            long now = Tick;
            float bonusAd = RuneBonusAd(source);
            int level = source.Level;

            if (HasRune(source, RuneCatalog.ArcaneComet) && now >= rune.CometCooldownUntil)
            {
                rune.CometCooldownUntil = now + TicksFor(RuneScale(20f, 8f, level));
                float distance = Vec2.Distance(source.Position, target.Position);
                float amplify = 1f + Math.Min(distance, 750f) / 750f;
                RuneDamage(source, target, (RuneScale(15f, 100f, level) + 0.1f * bonusAd) * amplify, DamageType.Physical, RuneCatalog.ArcaneComet);
                if (!target.IsAlive)
                {
                    return false;
                }
            }

            if (HasRune(source, RuneCatalog.DeathfireTouch))
            {
                float seconds = 4f;
                if (isArea)
                {
                    seconds = 2f;
                }
                RuneState victim = target.Rune;
                if (Tick >= victim.DeathfireUntilTick)
                {
                    victim.DeathfireStartTick = now;
                }
                victim.DeathfireUntilTick = now + TicksFor(seconds);
                victim.DeathfirePerSecond = RuneScale(4f, 12f, level) + 0.07f * bonusAd;
                victim.DeathfireSourceId = source.Id;
            }

            if (HasRune(source, RuneCatalog.Scorch) && now >= rune.ScorchCooldownUntil)
            {
                rune.ScorchCooldownUntil = now + TicksFor(10f);
                target.Rune.ScorchBurnAtTick = now + TicksFor(1f);
                target.Rune.ScorchBurnDamage = RuneScale(20f, 40f, level);
                target.Rune.ScorchSourceId = source.Id;
            }

            if (HasRune(source, RuneCatalog.ManaflowBand) && now >= rune.ManaflowCooldownUntil && rune.ManaflowGained < 250f)
            {
                rune.ManaflowCooldownUntil = now + TicksFor(15f);
                rune.ManaflowGained += 25f;
                source.MaxEnergy += 25f;
                source.Energy += 25f;
                if (rune.ManaflowGained >= 250f)
                {
                    rune.ManaflowNextRegenTick = now + TicksFor(5f);
                }
                RuneEvent(source, null, RuneCatalog.ManaflowBand);
            }
            return true;
        }

        /// <summary>Phần chỉ kích hoạt khi đánh thường. Trả về false nếu mục tiêu đã chết.</summary>
        private bool RuneOnAttackHit(Unit source, Unit target)
        {
            RuneState rune = source.Rune;
            long now = Tick;
            float bonusAd = RuneBonusAd(source);

            if (HasRune(source, RuneCatalog.LethalTempo))
            {
                if (now > rune.LethalUntil)
                {
                    rune.LethalStacks = 0;
                }
                rune.LethalStacks = Math.Min(6, rune.LethalStacks + 1);
                rune.LethalUntil = now + TicksFor(6f);
                if (rune.LethalStacks >= 6)
                {
                    // Đủ 6 dồn: đòn đánh gây thêm 9 - 30 sát thương, tăng 1% với mỗi 1% tốc độ đánh cộng thêm.
                    UnitStats baseStats = StatsCatalog.ForChampion(source.Champion, source.Level);
                    float bonusPercent = Math.Max(0f, (EffectiveAttackSpeed(source) / baseStats.AttackSpeed - 1f) * 100f);
                    float extra = RuneScale(9f, 30f, source.Level) * (1f + bonusPercent / 100f);
                    RuneDamage(source, target, extra, DamageType.Physical, RuneCatalog.LethalTempo);
                    if (!target.IsAlive)
                    {
                        return false;
                    }
                }
            }

            if (HasRune(source, RuneCatalog.PressTheAttack))
            {
                // Ba đòn đánh liên tiếp lên cùng một tướng (cách nhau không quá 4 giây, game gốc không công bố, dự án chọn 4 giây).
                if (rune.PressTargetId != target.Id || now - rune.PressLastTick > TicksFor(4f))
                {
                    rune.PressTargetId = target.Id;
                    rune.PressHits = 0;
                }
                rune.PressHits++;
                rune.PressLastTick = now;
                if (rune.PressHits >= 3 && now > rune.PressActiveUntil)
                {
                    rune.PressHits = 0;
                    rune.PressActiveUntil = now + TicksFor(ChampionCombatSeconds);
                    RuneDamage(source, target, RuneScale(40f, 180f, source.Level), DamageType.Physical, RuneCatalog.PressTheAttack);
                    if (!target.IsAlive)
                    {
                        return false;
                    }
                }
            }

            if (HasRune(source, RuneCatalog.HailOfBlades))
            {
                if (rune.HailAttacksLeft == 0 && now >= rune.HailCooldownUntil)
                {
                    rune.HailAttacksLeft = 3;
                }
                if (rune.HailAttacksLeft > 0)
                {
                    rune.HailLastTick = now;
                    rune.HailAttacksLeft--;
                    if (rune.HailAttacksLeft == 0)
                    {
                        rune.HailCooldownUntil = now + TicksFor(10f);
                    }
                    RuneDamage(source, target, RuneScale(2f, 20f, source.Level) + 0.12f * bonusAd, DamageType.True, RuneCatalog.HailOfBlades);
                    if (!target.IsAlive)
                    {
                        return false;
                    }
                }
            }

            if (HasRune(source, RuneCatalog.GraspOfTheUndying) && now >= rune.GraspCooldownUntil)
            {
                rune.GraspCooldownUntil = now + TicksFor(4f);
                RuneDamage(source, target, source.Stats.MaxHealth * 0.035f, DamageType.Magic, RuneCatalog.GraspOfTheUndying);
                Heal(source, source.Stats.MaxHealth * 0.013f);
                rune.BonusHealth += 5f;
                RecalculateStats(source);
                if (!target.IsAlive)
                {
                    return false;
                }
            }

            if (HasRune(source, RuneCatalog.ShieldBash) && now <= rune.ShieldBashUntil && rune.ShieldBashDamage > 0f)
            {
                float damage = rune.ShieldBashDamage;
                rune.ShieldBashDamage = 0f;
                rune.ShieldBashUntil = 0;
                RuneDamage(source, target, damage, DamageType.Physical, RuneCatalog.ShieldBash);
                if (!target.IsAlive)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Bước Chân Thần Tốc (Patch 26.23): tích điện theo đòn đánh, đủ 100 điểm hồi máu (15% trên lính) + 20% tốc chạy trong 1s.</summary>
        private void RuneOnAnyAttackHit(Unit source, Unit target)
        {
            if (source.Kind != UnitKind.Champion || !HasRune(source, RuneCatalog.FleetFootwork) || IsStructure(target.Kind) || target.Kind == UnitKind.Ward)
            {
                return;
            }
            RuneState rune = source.Rune;
            rune.EnergizedCharge = Math.Min(100f, rune.EnergizedCharge + 6f);
            if (rune.EnergizedCharge < 100f)
            {
                return;
            }
            rune.EnergizedCharge = 0f;
            float baseHeal = RuneScale(15f, 160f, source.Level) + 0.10f * RuneBonusAd(source);
            float healAmount = target.Kind == UnitKind.Minion ? baseHeal * 0.15f : baseHeal;
            Heal(source, healAmount);
            rune.FleetSpeedUntil = Tick + TicksFor(1f);
            RuneEvent(source, target, RuneCatalog.FleetFootwork);
        }

        /// <summary>Tướng đánh trúng trụ: đòn thứ ba gây thêm sát thương của Tàn Phá Hủy Diệt (Patch 26.23: 100 + 35% MaxHP).</summary>
        private void RuneOnTowerAttack(Unit attacker, Unit tower)
        {
            RuneState rune = attacker.Rune;
            if (!HasRune(attacker, RuneCatalog.Demolish) || Tick < rune.DemolishCooldownUntil)
            {
                return;
            }
            rune.DemolishHits++;
            if (rune.DemolishHits < 3)
            {
                return;
            }
            rune.DemolishHits = 0;
            rune.DemolishCooldownUntil = Tick + TicksFor(30f);
            RuneDamage(attacker, tower, 100f + 0.35f * attacker.Stats.MaxHealth, DamageType.Physical, RuneCatalog.Demolish);
        }

        // ----- Điểm móc: chịu sát thương -----

        /// <summary>
        /// Giáp Cốt giảm sát thương tướng địch gây lên mình. Đòn đầu tiên chỉ kích hoạt, ba đòn kế tiếp trong 1.5 giây bị giảm.
        /// </summary>
        private float RuneIncomingDamage(Unit source, Unit target, float damage)
        {
            if (target.Kind == UnitKind.Champion && source.Kind == UnitKind.Champion)
            {
                damage = damage * RuneDamageMultiplier(source, target);
            }
            if (target.Kind != UnitKind.Champion || source.Kind != UnitKind.Champion || !HasRune(target, RuneCatalog.BonePlating))
            {
                return damage;
            }
            RuneState rune = target.Rune;
            if (rune.BonePlatingHitsLeft > 0 && Tick <= rune.BonePlatingUntil)
            {
                rune.BonePlatingHitsLeft--;
                RuneEvent(target, source, RuneCatalog.BonePlating);
                return Math.Max(0f, damage - RuneScale(30f, 60f, target.Level));
            }
            if (Tick >= rune.BonePlatingCooldownUntil)
            {
                rune.BonePlatingHitsLeft = 3;
                rune.BonePlatingUntil = Tick + TicksFor(1.5f);
                rune.BonePlatingCooldownUntil = Tick + TicksFor(55f);
            }
            return damage;
        }

        /// <summary>
        /// Hệ số sát thương tướng gây lên tướng theo ngọc Chuẩn Xác của người gây: Nhát Chém Ân Huệ (+8% khi mục tiêu dưới 40% máu),
        /// Đốn Hạ (+8% khi mục tiêu trên 60% máu), Chốt Chặn Cuối Cùng (+5% tới +11% khi mình dưới 60% máu, tối đa ở 30% máu),
        /// Sẵn Sàng Tấn Công (+8% lên mục tiêu đang bị làm lộ).
        /// </summary>
        private float RuneDamageMultiplier(Unit source, Unit target)
        {
            float multiplier = 1f;
            if (HasRune(source, RuneCatalog.CoupDeGrace) && target.Health < target.Stats.MaxHealth * 0.4f)
            {
                multiplier = multiplier * 1.08f;
            }
            if (HasRune(source, RuneCatalog.CutDown) && target.Health > target.Stats.MaxHealth * 0.5f)
            {
                multiplier = multiplier * 1.08f;
            }
            if (HasRune(source, RuneCatalog.LastStand) && source.Health < source.Stats.MaxHealth * 0.6f)
            {
                float missingRatio = 1f - source.Health / source.Stats.MaxHealth;
                float progress = Math.Max(0f, Math.Min(1f, (missingRatio - 0.4f) / 0.3f));
                multiplier = multiplier * (1f + 0.05f + 0.06f * progress);
            }
            if (HasRune(source, RuneCatalog.PressTheAttack) && source.Rune.PressTargetId == target.Id && Tick <= source.Rune.PressActiveUntil)
            {
                multiplier = multiplier * 1.08f;
            }
            return multiplier;
        }

        /// <summary>Sau khi chịu sát thương từ tướng địch: Ngọn Gió Thứ Hai hồi dần và ghi nhận giao tranh.</summary>
        private void RuneAfterDamageTaken(Unit source, Unit target)
        {
            if (target.Kind != UnitKind.Champion || source.Kind != UnitKind.Champion)
            {
                return;
            }
            target.Rune.LastChampionCombatTick = Tick;
            if (HasRune(target, RuneCatalog.SecondWind))
            {
                float missing = Math.Max(0f, target.Stats.MaxHealth - target.Health);
                target.Rune.SecondWindHealPerSecond = (3f + missing * 0.04f) / 10f;
                target.Rune.SecondWindUntil = Tick + TicksFor(10f);
            }
        }

        // ----- Điểm móc: sự kiện khác -----

        /// <summary>Lướt hoặc Tốc Biến: Tác Động Bất Chợt bật trong 4 giây.</summary>
        private void RuneOnDash(Unit unit)
        {
            if (unit.Kind == UnitKind.Champion && HasRune(unit, RuneCatalog.SuddenImpact))
            {
                unit.Rune.SuddenImpactActiveUntil = Tick + TicksFor(4f);
            }
        }

        /// <summary>Bất động một tướng địch: Dư Chấn bật chống chịu rồi sẽ nổ.</summary>
        private void RuneOnImmobilize(Unit source, Unit target)
        {
            if (source.Kind != UnitKind.Champion || target.Kind != UnitKind.Champion || !HasRune(source, RuneCatalog.Aftershock))
            {
                return;
            }
            RuneState rune = source.Rune;
            if (Tick < rune.AftershockCooldownUntil)
            {
                return;
            }
            rune.AftershockCooldownUntil = Tick + TicksFor(20f);
            rune.AftershockActiveUntil = Tick + TicksFor(2.5f);
            rune.AftershockExplodePending = true;
            RuneEvent(source, target, RuneCatalog.Aftershock);
        }

        /// <summary>
        /// Nhận lá chắn: Tiếp Sức làm mạnh thêm, Nện Khiên chuẩn bị đòn đánh kế tiếp. Trả về lượng lá chắn sau khi tăng.
        /// </summary>
        private float RuneOnShield(Unit unit, float amount, long until)
        {
            if (HasRune(unit, RuneCatalog.Revitalize))
            {
                amount = amount * RevitalizeFactor(unit);
            }
            if (HasRune(unit, RuneCatalog.ShieldBash))
            {
                float bonusHealth = Math.Max(0f, unit.Stats.MaxHealth - StatsCatalog.ForChampion(unit.Champion, unit.Level).MaxHealth);
                unit.Rune.ShieldBashDamage = RuneScale(5f, 30f, unit.Level) + 0.025f * bonusHealth + 0.15f * amount;
                unit.Rune.ShieldBashUntil = until + TicksFor(2f);
            }
            return amount;
        }

        /// <summary>Hệ số hồi máu và lá chắn của Tiếp Sức: +5%, thêm +10% khi mục tiêu dưới 40% máu.</summary>
        private static float RevitalizeFactor(Unit unit)
        {
            float factor = 1.05f;
            if (unit.Health < unit.Stats.MaxHealth * 0.4f)
            {
                factor = factor * 1.1f;
            }
            return factor;
        }

        /// <summary>
        /// Hạ gục tướng địch: Thu Thập Hắc Ám thu hồn, cộng dồn thợ săn, ký ức, giảm hồi chiêu của Thăng Tiến Sức Mạnh và Bậc Thầy Nguyên Tố.
        /// </summary>
        private void RuneOnTakedown(Unit killer, Unit victim)
        {
            RuneState rune = killer.Rune;
            if (HasRune(killer, RuneCatalog.Triumph))
            {
                // Đắc Thắng: hồi 5% máu đã mất và 2.5% máu tối đa, thêm 20 vàng.
                float missing = Math.Max(0f, killer.Stats.MaxHealth - killer.Health);
                Heal(killer, missing * 0.05f + killer.Stats.MaxHealth * 0.025f);
                AddGold(killer, 20f);
                RuneEvent(killer, victim, RuneCatalog.Triumph);
            }
            if (HasRune(killer, RuneCatalog.PresenceOfMind))
            {
                killer.Energy = Math.Min(killer.MaxEnergy, killer.Energy + killer.MaxEnergy * 0.15f);
            }
            if (HasRune(killer, RuneCatalog.DarkHarvest))
            {
                rune.Souls++;
                rune.DarkHarvestCooldownUntil = Tick + TicksFor(1f);
            }
            if (HasRune(killer, RuneCatalog.Transcendence) && killer.Level >= 11)
            {
                for (int slot = 0; slot < 3; slot++)
                {
                    killer.AbilityCooldowns[slot] = killer.AbilityCooldowns[slot] * 0.8f;
                }
            }
            if (HasRune(killer, RuneCatalog.NullifyingOrb))
            {
                killer.AbilityCooldowns[(int)AbilitySlot.R] = killer.AbilityCooldowns[(int)AbilitySlot.R] * 0.93f;
            }
            if (HasRune(killer, RuneCatalog.GrislyMementos))
            {
                rune.Mementos = Math.Min(18, rune.Mementos + 1);
            }

            bool hunting = HasRune(killer, RuneCatalog.TreasureHunter) || HasRune(killer, RuneCatalog.RelentlessHunter)
                || HasRune(killer, RuneCatalog.UltimateHunter);
            if (hunting && !rune.BountyVictimIds.Contains(victim.Id))
            {
                rune.BountyVictimIds.Add(victim.Id);
                if (HasRune(killer, RuneCatalog.TreasureHunter))
                {
                    AddGold(killer, Math.Min(130f, 50f + 20f * rune.BountyStacks));
                }
                rune.BountyStacks++;
            }
        }

        /// <summary>Hấp Thụ Sinh Mệnh (Patch 26.23): tiêu diệt bất kỳ đơn vị nào hồi 1 - 23 máu theo cấp độ.</summary>
        private void RuneOnUnitKilled(Unit killer, Unit victim)
        {
            if (killer == null || killer.Kind != UnitKind.Champion || !killer.IsAlive)
            {
                return;
            }
            if (HasRune(killer, RuneCatalog.AbsorbLife) && (victim.Kind == UnitKind.Minion || victim.Kind == UnitKind.Champion))
            {
                Heal(killer, RuneScale(1f, 23f, killer.Level));
                RuneEvent(killer, victim, RuneCatalog.AbsorbLife);
            }
        }

        /// <summary>Lính địch chết: Lan Tràn hút tinh hoa cho tướng phe kia đứng gần.</summary>
        private void RuneOnMinionDeath(Unit minion)
        {
            foreach (Unit champion in units)
            {
                if (champion.Kind != UnitKind.Champion || champion.Team == minion.Team || !champion.IsAlive || !HasRune(champion, RuneCatalog.Overgrowth))
                {
                    continue;
                }
                if (Vec2.Distance(champion.Position, minion.Position) > LaneEconomy.ExperienceShareRadius)
                {
                    continue;
                }
                RuneState rune = champion.Rune;
                rune.MinionsAbsorbed++;
                bool changed = false;
                if (rune.MinionsAbsorbed % 8 == 0)
                {
                    rune.BonusHealth += 3f;
                    changed = true;
                }
                if (rune.MinionsAbsorbed >= 120 && !rune.OvergrowthBonusGranted)
                {
                    rune.OvergrowthBonusGranted = true;
                    changed = true;
                }
                if (changed)
                {
                    RecalculateStats(champion);
                }
            }
        }
    }
}
