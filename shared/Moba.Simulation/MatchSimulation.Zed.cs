using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Phần luật chơi của Zed: nội tại Khinh Thường Kẻ Yếu, Phi Tiêu Sắc Lẻm (Zed và các phân thân cùng ném), Phân Thân Bóng Tối (đặt rồi đổi chỗ),
    /// Đường Kiếm Bóng Tối (Zed và các phân thân cùng quét) và Dấu Ấn Tử Thần (lướt tới tướng địch, khắc dấu, nổ sau 3 giây).
    /// Phân thân là đơn vị <see cref="UnitKind.Shadow"/> không bị chọn làm mục tiêu. Mã sự kiện của W và R lần hai (đổi chỗ) là ô cộng 10.
    /// </summary>
    public sealed partial class MatchSimulation
    {
        private int nextCastId = 1;

        private void CastZedAbility(Unit unit, PlayerCommand command)
        {
            if (command.Slot == AbilitySlot.Q)
            {
                CastRazorShuriken(unit, command.Point);
            }
            else if (command.Slot == AbilitySlot.W)
            {
                CastLivingShadow(unit, command.Point);
            }
            else if (command.Slot == AbilitySlot.E)
            {
                CastShadowSlash(unit);
            }
            else
            {
                CastDeathMark(unit, command.TargetId);
            }
        }

        /// <summary>Zed và các phân thân còn sống của Zed: nơi các chiêu Q và E được tung ra.</summary>
        private List<Unit> ZedSources(Unit zed)
        {
            List<Unit> sources = new List<Unit>();
            sources.Add(zed);
            Unit shadowW = Find(zed.ShadowWId);
            if (shadowW != null && shadowW.IsAlive)
            {
                sources.Add(shadowW);
            }
            Unit shadowR = Find(zed.ShadowRId);
            if (shadowR != null && shadowR.IsAlive)
            {
                sources.Add(shadowR);
            }
            return sources;
        }

        private Unit CreateShadow(Unit zed, Vec2 position, int kind, float seconds)
        {
            UnitStats stats = new UnitStats();
            stats.MaxHealth = 1f;
            stats.Radius = zed.Stats.Radius;
            Unit shadow = CreateUnit(UnitKind.Shadow, zed.Team, stats, position);
            shadow.Champion = ChampionId.Zed;
            shadow.OwnerId = zed.Id;
            shadow.ShadowKind = kind;
            shadow.Facing = zed.Facing;
            shadow.LifetimeRemaining = seconds;
            return shadow;
        }

        /// <summary>Phân thân hết hạn hoặc chủ chết thì tan; trả mã phân thân về 0 cho chủ.</summary>
        private void UpdateShadow(Unit shadow)
        {
            shadow.LifetimeRemaining -= tickSeconds;
            Unit owner = Find(shadow.OwnerId);
            if (shadow.LifetimeRemaining > 0f && owner != null && owner.IsAlive)
            {
                return;
            }
            if (owner != null)
            {
                if (owner.ShadowWId == shadow.Id)
                {
                    owner.ShadowWId = 0;
                    owner.RecastUntilTick[(int)AbilitySlot.W] = 0;
                }
                if (owner.ShadowRId == shadow.Id)
                {
                    owner.ShadowRId = 0;
                    owner.RecastUntilTick[(int)AbilitySlot.R] = 0;
                }
            }
            shadow.State = UnitState.Dead;
            removedThisTick.Add(shadow);
        }

        // ----- Q: Phi Tiêu Sắc Lẻm -----

        private void CastRazorShuriken(Unit unit, Vec2 aim)
        {
            int rank = unit.AbilityRanks[(int)AbilitySlot.Q];
            float cost = ZedKit.QCost[rank - 1];
            if (!CanPay(unit, AbilitySlot.Q, cost))
            {
                return;
            }
            BeginCastBasic(unit, AbilitySlot.Q, cost, ZedKit.QCooldown, (float)(int)AbilitySlot.Q);
            unit.Facing = AimDirection(unit, aim).Angle();

            int castId = nextCastId;
            nextCastId++;
            unit.LastCastId = castId;
            unit.LastCastHitIds.Clear();
            unit.LastCastRefunded = false;

            float damage = ZedKit.QDamage[rank - 1] + ZedKit.QBonusAdRatio * unit.Stats.BonusAttackDamage;
            foreach (Unit source in ZedSources(unit))
            {
                Projectile shuriken = new Projectile();
                shuriken.Id = nextProjectileId;
                nextProjectileId++;
                shuriken.OwnerId = unit.Id;
                shuriken.Team = unit.Team;
                shuriken.Slot = AbilitySlot.Q;
                shuriken.Kind = ProjectileKind.Shuriken;
                shuriken.Pierce = true;
                shuriken.Position = source.Position;
                shuriken.Direction = AimDirection(source, aim);
                shuriken.Speed = ZedKit.QSpeed;
                shuriken.RangeRemaining = ZedKit.QRange;
                shuriken.HalfWidth = ZedKit.QHalfWidth;
                shuriken.Damage = damage;
                shuriken.CastId = castId;
                projectiles.Add(shuriken);
                if (source != unit)
                {
                    source.Facing = shuriken.Direction.Angle();
                }
            }
        }

        // ----- W: Phân Thân Bóng Tối -----

        private void CastLivingShadow(Unit unit, Vec2 aim)
        {
            if (unit.RecastUntilTick[(int)AbilitySlot.W] >= Tick)
            {
                SwapWithShadow(unit, AbilitySlot.W);
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.W];
            float cost = ZedKit.WCost[rank - 1];
            if (!CanPay(unit, AbilitySlot.W, cost))
            {
                return;
            }
            Vec2 direction = AimDirection(unit, aim);
            float reach = Math.Min(ZedKit.WRange, Vec2.Distance(unit.Position, aim));
            if (reach < 100f)
            {
                reach = 100f;
            }
            BeginCastBasic(unit, AbilitySlot.W, cost, ZedKit.WCooldown[rank - 1], (float)(int)AbilitySlot.W);
            unit.Facing = direction.Angle();

            Vec2 destination = ClampToMap(unit.Position + direction * reach, unit.Stats.Radius);
            Unit shadow = CreateShadow(unit, destination, 1, ZedKit.WShadowSeconds);
            unit.ShadowWId = shadow.Id;
            unit.RecastUntilTick[(int)AbilitySlot.W] = Tick + TicksFor(ZedKit.WShadowSeconds);
        }

        /// <summary>Đổi chỗ với phân thân của ô W hoặc R: W2 giới hạn tầm 1950 đơn vị, R2 khóa 0.5 giây đầu rồi đổi chỗ toàn bản đồ.</summary>
        private void SwapWithShadow(Unit unit, AbilitySlot slot)
        {
            int shadowId = unit.ShadowWId;
            if (slot == AbilitySlot.R)
            {
                shadowId = unit.ShadowRId;
                if (Tick < unit.RSwapReadyAtTick)
                {
                    return;
                }
            }
            Unit shadow = Find(shadowId);
            if (shadow == null || !shadow.IsAlive)
            {
                unit.RecastUntilTick[(int)slot] = 0;
                return;
            }
            if (slot == AbilitySlot.W && Vec2.Distance(unit.Position, shadow.Position) > ZedKit.WSwapMaxRange)
            {
                return;
            }
            unit.RecastUntilTick[(int)slot] = 0;
            BeginCastBasic(unit, slot, 0f, 0f, (float)(int)slot + 10f);
            CancelRecall(unit);
            Vec2 previous = unit.Position;
            unit.Position = ResolveStructureCollision(unit, ClampToMap(shadow.Position, unit.Stats.Radius));
            shadow.Position = previous;
            unit.Facing = shadow.Facing;
            unit.Displacement = null;
        }

        // ----- E: Đường Kiếm Bóng Tối -----

        private void CastShadowSlash(Unit unit)
        {
            if (!CanPay(unit, AbilitySlot.E, ZedKit.ECost))
            {
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.E];
            BeginCastBasic(unit, AbilitySlot.E, ZedKit.ECost, ZedKit.ECooldown[rank - 1], (float)(int)AbilitySlot.E);

            float damage = ZedKit.EDamage[rank - 1] + ZedKit.EBonusAdRatio * unit.Stats.BonusAttackDamage;
            Dictionary<int, int> slashCount = new Dictionary<int, int>();
            List<int> hitByShadow = new List<int>();
            List<Unit> hitList = new List<Unit>();
            foreach (Unit source in ZedSources(unit))
            {
                List<Unit> candidates = new List<Unit>(units);
                foreach (Unit target in candidates)
                {
                    if (!IsHittableByAbility(unit, target))
                    {
                        continue;
                    }
                    if (Vec2.Distance(source.Position, target.Position) > ZedKit.ERadius + target.Stats.Radius)
                    {
                        continue;
                    }
                    int count;
                    slashCount.TryGetValue(target.Id, out count);
                    slashCount[target.Id] = count + 1;
                    if (count == 0)
                    {
                        hitList.Add(target);
                    }
                    if (source != unit && !hitByShadow.Contains(target.Id))
                    {
                        hitByShadow.Add(target.Id);
                    }
                    // Mỗi tướng địch trúng nhát quét của chính Zed giảm hồi chiêu W.
                    if (source == unit && count == 0 && target.Kind == UnitKind.Champion)
                    {
                        unit.AbilityCooldowns[(int)AbilitySlot.W] = Math.Max(0f, unit.AbilityCooldowns[(int)AbilitySlot.W] - ZedKit.EWCooldownReduction);
                    }
                }
            }

            foreach (Unit target in hitList)
            {
                bool landed = HitWithAbility(unit, target, damage, DamageType.Physical, true);
                if (!landed || !target.IsAlive || !hitByShadow.Contains(target.Id))
                {
                    continue;
                }
                float slow = ZedKit.ESlow[rank - 1];
                if (slashCount[target.Id] > 1)
                {
                    // Overlapping >= 2 Shadow Slash rings amplify slow by 1.5x (30%-60% for 1.5s, Patch 26.23)
                    slow = Math.Min(0.85f, slow * ZedKit.ESlowStackMultiplier);
                }
                ApplySlow(target, slow, ZedKit.ESlowSeconds, decaying: false);
            }

            // Nội tại của W: cùng một chiêu trúng một kẻ địch bằng hai nhát quét thì hồi năng lượng.
            foreach (KeyValuePair<int, int> entry in slashCount)
            {
                if (entry.Value >= 2)
                {
                    RefundWEnergy(unit);
                    break;
                }
            }
        }

        private void RefundWEnergy(Unit zed)
        {
            int rank = zed.AbilityRanks[(int)AbilitySlot.W];
            if (rank <= 0)
            {
                return;
            }
            zed.Energy = Math.Min(zed.MaxEnergy, zed.Energy + ZedKit.WEnergyRestore[rank - 1]);
        }

        // ----- R: Dấu Ấn Tử Thần -----

        private void CastDeathMark(Unit unit, int targetId)
        {
            if (unit.RecastUntilTick[(int)AbilitySlot.R] >= Tick)
            {
                SwapWithShadow(unit, AbilitySlot.R);
                return;
            }
            if (!CanPay(unit, AbilitySlot.R, 0f))
            {
                return;
            }
            Unit target = Find(targetId);
            if (!IsValidEnemy(unit, target) || target.Kind != UnitKind.Champion || EdgeDistance(unit, target) > ZedKit.RRange)
            {
                return;
            }

            int rank = unit.AbilityRanks[(int)AbilitySlot.R];
            BeginCastBasic(unit, AbilitySlot.R, 0f, ZedKit.RCooldown[rank - 1], (float)(int)AbilitySlot.R, target.Id);

            Unit shadow = CreateShadow(unit, unit.Position, 2, ZedKit.RShadowSeconds);
            unit.ShadowRId = shadow.Id;
            unit.RecastUntilTick[(int)AbilitySlot.R] = Tick + TicksFor(ZedKit.RShadowSeconds);
            unit.RSwapReadyAtTick = Tick + TicksFor(ZedKit.RSwapDelaySeconds);

            // Lướt tức thời ra sau lưng mục tiêu, không bị chọn làm mục tiêu trong một lúc ngắn.
            Vec2 direction = AimDirection(unit, target.Position);
            float gap = unit.Stats.Radius + target.Stats.Radius + 10f;
            unit.Position = ResolveStructureCollision(unit, ClampToMap(target.Position + direction * gap, unit.Stats.Radius));
            unit.Facing = (target.Position - unit.Position).Angle();
            unit.UntargetableUntilTick = Tick + TicksFor(ZedKit.RUntargetableSeconds);
            CancelRecall(unit);
            unit.Displacement = null;

            if (!TryConsumeSpellShield(unit, target))
            {
                target.DeathMarkUntilTick = Tick + TicksFor(ZedKit.RMarkSeconds);
                target.DeathMarkSourceId = unit.Id;
                target.DeathMarkDamage = 0f;
                AddEvent(SimEventKind.Marked, unit.Id, target.Id, ZedKit.RMarkSeconds);
            }
        }

        /// <summary>Dấu hết hạn: gây sát thương vật lý nền cộng phần trăm sát thương Zed đã gây lên mục tiêu trong lúc có dấu.</summary>
        private void DetonateDeathMark(Unit target)
        {
            Unit zed = Find(target.DeathMarkSourceId);
            float accumulated = target.DeathMarkDamage;
            target.DeathMarkUntilTick = 0;
            target.DeathMarkSourceId = 0;
            target.DeathMarkDamage = 0f;
            if (zed == null || !target.IsAlive)
            {
                return;
            }

            int rank = Math.Max(1, zed.AbilityRanks[(int)AbilitySlot.R]);
            // Patch 26.23: Death Mark stores Pre-Mitigation raw damage and detonates as Physical damage (mitigated once by Armor)
            float rawPop = ZedKit.RPopAdRatio * zed.Stats.AttackDamage + accumulated * ZedKit.RDamageAmp[rank - 1];
            float dealt = ApplyDamage(zed, target, rawPop, DamageType.Physical);
            AddEvent(SimEventKind.MarkDetonated, target.Id, zed.Id, dealt);
            if (target.Health <= 0f && target.IsAlive)
            {
                Kill(target, zed);
            }
        }

        // ----- Nội tại và va chạm của phi tiêu -----

        /// <summary>
        /// Đòn đánh thường của Zed lên tướng địch dưới nửa máu gây thêm sát thương phép theo phần trăm máu tối đa, mỗi tướng địch một lần mỗi 10 giây.
        /// </summary>
        private void ZedContemptForTheWeak(Unit zed, Unit target)
        {
            if (target.Kind != UnitKind.Champion || !target.IsAlive || target.Health >= target.Stats.MaxHealth * ZedKit.PassiveHealthThreshold)
            {
                return;
            }
            long lockedUntil;
            if (zed.PassiveLockUntilTick.TryGetValue(target.Id, out lockedUntil) && lockedUntil >= Tick)
            {
                return;
            }
            zed.PassiveLockUntilTick[target.Id] = Tick + TicksFor(ZedKit.PassiveCooldownSeconds);
            float passiveDmg = ApplyDamage(zed, target, target.Stats.MaxHealth * ZedKit.PassiveRatio(zed.Level), DamageType.Magic);
            if (passiveDmg > 0f)
            {
                AddEvent(SimEventKind.PassiveProc, zed.Id, target.Id, passiveDmg);
            }
        }

        /// <summary>
        /// Phi tiêu trúng (Patch 26.23):
        /// - Phi tiêu đầu tiên: 100% sát thương lên mục tiêu đầu, 60% cho mục tiêu xuyên qua.
        /// - Phi tiêu phụ từ phân thân/Zed trúng CÙNG mục tiêu đã trúng Q trong cùng lần tung:
        ///   miễn phạt xuyên mục tiêu và gây đúng 75% sát thương đầy đủ, đồng thời hoàn trả nội năng nội tại W.
        /// </summary>
        private void ResolveShurikenHit(Projectile projectile, Unit owner, Unit target)
        {
            bool alreadyHitSameCast = owner.LastCastId == projectile.CastId && owner.LastCastHitIds.Contains(target.Id);
            float damage = projectile.Damage;
            if (alreadyHitSameCast)
            {
                damage = projectile.Damage * ZedKit.QSubsequentSameTargetRatio;
            }
            else if (projectile.HitIds.Count > 1)
            {
                damage = damage * ZedKit.QPassthroughRatio;
            }
            HitWithAbility(owner, target, damage, DamageType.Physical);

            if (owner.LastCastId == projectile.CastId)
            {
                if (alreadyHitSameCast && !owner.LastCastRefunded)
                {
                    owner.LastCastRefunded = true;
                    RefundWEnergy(owner);
                }
                owner.LastCastHitIds.Add(target.Id);
            }
        }
    }
}
