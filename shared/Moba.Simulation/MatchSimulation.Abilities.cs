using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Phần kỹ năng của luật chơi: năng lượng, hồi chiêu, bốn chiêu của Lee Sin, đạn bay, lướt và đẩy lùi,
    /// trạng thái (khiên, hút máu, làm chậm, thiêu đốt), mắt, Tốc Biến và Thiêu Đốt.
    /// </summary>
    public sealed partial class MatchSimulation
    {
        private readonly List<Projectile> projectiles = new List<Projectile>();
        private int nextProjectileId = 1;

        public IReadOnlyList<Projectile> Projectiles
        {
            get { return projectiles; }
        }

        private long TicksFor(float seconds)
        {
            return (long)Math.Round(seconds * SimulationSettings.TicksPerSecond);
        }

        // ----- Nâng kỹ năng -----

        /// <summary>
        /// Cộng một điểm vào ô kỹ năng nếu còn điểm (mỗi cấp một điểm) và chưa chạm bậc tối đa của cấp hiện tại.
        /// </summary>
        private void LevelUpAbility(Unit unit, AbilitySlot slot)
        {
            int spent = 0;
            foreach (int rank in unit.AbilityRanks)
            {
                spent += rank;
            }
            if (spent >= unit.Level)
            {
                return;
            }
            int index = (int)slot;
            if (unit.AbilityRanks[index] >= LeeSinKit.MaxRankAt(slot, unit.Level))
            {
                return;
            }
            unit.AbilityRanks[index]++;
        }

        public static int UnspentSkillPoints(Unit unit)
        {
            int spent = 0;
            foreach (int rank in unit.AbilityRanks)
            {
                spent += rank;
            }
            return unit.Level - spent;
        }

        // ----- Dùng kỹ năng -----

        private void TryCastAbility(Unit unit, PlayerCommand command)
        {
            int index = (int)command.Slot;
            if (index < 0 || index > 3 || unit.AbilityRanks[index] == 0)
            {
                return;
            }

            if (unit.Champion == ChampionId.Yasuo)
            {
                CastYasuoAbility(unit, command);
                return;
            }
            if (unit.Champion == ChampionId.Zed)
            {
                CastZedAbility(unit, command);
                return;
            }

            bool recast = unit.RecastUntilTick[index] >= Tick;
            if (command.Slot == AbilitySlot.Q)
            {
                if (recast)
                {
                    CastResonateStrike(unit);
                }
                else
                {
                    CastSonicWave(unit, command.Point);
                }
            }
            else if (command.Slot == AbilitySlot.W)
            {
                if (recast)
                {
                    CastIronWill(unit);
                }
                else
                {
                    CastSafeguard(unit, command.TargetId);
                }
            }
            else if (command.Slot == AbilitySlot.E)
            {
                if (recast)
                {
                    CastCripple(unit);
                }
                else
                {
                    CastTempest(unit);
                }
            }
            else
            {
                CastDragonsRage(unit, command.TargetId);
            }
        }

        private bool CanPay(Unit unit, AbilitySlot slot, float cost)
        {
            if (unit.AbilityCooldowns[(int)slot] > 0f || unit.Energy < cost)
            {
                return false;
            }
            return true;
        }

        private void BeginCast(Unit unit, AbilitySlot slot, float cost, float cooldown, bool isRecast)
        {
            unit.Energy -= cost;
            if (!isRecast)
            {
                unit.AbilityCooldowns[(int)slot] = cooldown;
            }
            unit.WindupRemaining = 0f;
            unit.FlurryStacks = LeeSinKit.FlurryAttacks;
            unit.FlurryUntilTick = Tick + TicksFor(LeeSinKit.FlurryDurationSeconds);
            TriggerSpellbladeOnCast(unit);
            float amount = (float)(int)slot;
            if (isRecast)
            {
                amount += 10f;
            }
            AddEvent(SimEventKind.AbilityCast, unit.Id, 0, amount);
        }

        /// <summary>Q lần một: bắn đạn theo hướng chuột, trúng đơn vị đối phương đầu tiên thì gây sát thương và đánh dấu.</summary>
        private void CastSonicWave(Unit unit, Vec2 aim)
        {
            if (!CanPay(unit, AbilitySlot.Q, LeeSinKit.QEnergyCost))
            {
                return;
            }
            Vec2 direction = (aim - unit.Position).Normalized();
            if (direction.Length() < 0.5f)
            {
                direction = new Vec2((float)Math.Cos(unit.Facing), (float)Math.Sin(unit.Facing));
            }

            int rank = unit.AbilityRanks[(int)AbilitySlot.Q];
            BeginCast(unit, AbilitySlot.Q, LeeSinKit.QEnergyCost, LeeSinKit.QCooldown[rank - 1], false);
            unit.Facing = direction.Angle();

            Projectile projectile = new Projectile();
            projectile.Id = nextProjectileId;
            nextProjectileId++;
            projectile.OwnerId = unit.Id;
            projectile.Team = unit.Team;
            projectile.Slot = AbilitySlot.Q;
            projectile.Position = unit.Position;
            projectile.Direction = direction;
            projectile.Speed = LeeSinKit.QSpeed;
            projectile.RangeRemaining = LeeSinKit.QRange;
            projectile.HalfWidth = LeeSinKit.QHalfWidth;
            projectiles.Add(projectile);
        }

        /// <summary>Q lần hai: lướt tới đơn vị đang bị đánh dấu (trong tầm tối đa 1300 đơn vị chuẩn LMHT), tới nơi gây sát thương cộng theo máu đã mất.</summary>
        private void CastResonateStrike(Unit unit)
        {
            Unit target = Find(unit.ResonateTargetId);
            if (target == null || !target.IsAlive || target.ResonateMarkUntilTick < Tick || unit.Energy < LeeSinKit.Q2EnergyCost)
            {
                return;
            }
            if (Vec2.Distance(unit.Position, target.Position) > LeeSinKit.Q2MaxRange + target.Stats.Radius)
            {
                return;
            }

            BeginCast(unit, AbilitySlot.Q, LeeSinKit.Q2EnergyCost, 0f, true);
            unit.RecastUntilTick[(int)AbilitySlot.Q] = 0;

            Displacement dash = new Displacement();
            dash.From = unit.Position;
            dash.To = target.Position;
            dash.Speed = LeeSinKit.Q2DashSpeed;
            dash.FollowTargetId = target.Id;
            dash.Purpose = DisplacementPurpose.ResonateStrike;
            StartDisplacement(unit, dash);
        }

        /// <summary>W lần một (Patch 26.21): lướt tới đồng minh/mắt và nhận khiên; giảm 50% hồi chiêu khi tự dùng hoặc lướt tới Tướng đồng minh.</summary>
        private void CastSafeguard(Unit unit, int targetId)
        {
            if (!CanPay(unit, AbilitySlot.W, LeeSinKit.WEnergyCost))
            {
                return;
            }

            Unit target = Find(targetId);
            bool validTarget = target != null && target != unit && target.IsAlive && target.Team == unit.Team
                && !IsStructure(target.Kind)
                && Vec2.Distance(unit.Position, target.Position) <= LeeSinKit.WRange + target.Stats.Radius;
            bool refundHalfCooldown = !validTarget || target.Kind == UnitKind.Champion;
            float wCooldown = refundHalfCooldown
                ? LeeSinKit.WCooldown * (1f - LeeSinKit.WAllyChampionCooldownRefundRatio)
                : LeeSinKit.WCooldown;

            BeginCast(unit, AbilitySlot.W, LeeSinKit.WEnergyCost, wCooldown, false);
            unit.RecastUntilTick[(int)AbilitySlot.W] = Tick + TicksFor(LeeSinKit.RecastWindowSeconds);

            if (!validTarget)
            {
                GrantSafeguardShield(unit, null);
                return;
            }

            Displacement dash = new Displacement();
            dash.From = unit.Position;
            dash.To = target.Position;
            dash.Speed = LeeSinKit.WDashSpeed;
            dash.FollowTargetId = target.Id;
            dash.Purpose = DisplacementPurpose.GuardianDash;
            StartDisplacement(unit, dash);
        }

        private void GrantSafeguardShield(Unit caster, Unit ally)
        {
            int rank = caster.AbilityRanks[(int)AbilitySlot.W];
            float amount = LeeSinKit.WShield[rank - 1];
            long until = Tick + TicksFor(LeeSinKit.WShieldSeconds);
            GiveShield(caster, amount, until);
            if (ally != null && ally.Kind == UnitKind.Champion)
            {
                GiveShield(ally, amount, until);
            }
        }

        private void GiveShield(Unit unit, float amount, long until)
        {
            amount = RuneOnShield(unit, amount, until);
            unit.Shield = Math.Max(unit.Shield, amount);
            unit.ShieldUntilTick = until;
            AddEvent(SimEventKind.Shielded, unit.Id, 0, amount);
        }

        /// <summary>W lần hai: hút máu từ sát thương vật lý trong 4 giây.</summary>
        private void CastIronWill(Unit unit)
        {
            if (unit.Energy < LeeSinKit.W2EnergyCost)
            {
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.W];
            BeginCast(unit, AbilitySlot.W, LeeSinKit.W2EnergyCost, 0f, true);
            unit.RecastUntilTick[(int)AbilitySlot.W] = 0;
            unit.LifestealRatio = LeeSinKit.W2Lifesteal[rank - 1];
            unit.LifestealUntilTick = Tick + TicksFor(LeeSinKit.W2Seconds);
        }

        /// <summary>E lần một: sát thương phép quanh mình, đánh dấu ai trúng; có trúng mới được bấm lần hai.</summary>
        private void CastTempest(Unit unit)
        {
            if (!CanPay(unit, AbilitySlot.E, LeeSinKit.EEnergyCost))
            {
                return;
            }

            int rank = unit.AbilityRanks[(int)AbilitySlot.E];
            BeginCast(unit, AbilitySlot.E, LeeSinKit.EEnergyCost, LeeSinKit.ECooldown[rank - 1], false);
            float raw = LeeSinKit.EDamage[rank - 1] + LeeSinKit.EBonusAdRatio * unit.Stats.BonusAttackDamage;

            bool hitAny = false;
            List<Unit> targets = new List<Unit>(units);
            foreach (Unit target in targets)
            {
                if (!IsValidEnemy(unit, target) || (target.Kind != UnitKind.Champion && target.Kind != UnitKind.Minion && target.Kind != UnitKind.Dummy))
                {
                    continue;
                }
                if (Vec2.Distance(unit.Position, target.Position) > LeeSinKit.ERadius + target.Stats.Radius)
                {
                    continue;
                }
                if (HitWithAbility(unit, target, raw, DamageType.Magic, true))
                {
                    hitAny = true;
                    target.TempestMarkUntilTick = Tick + TicksFor(LeeSinKit.RecastWindowSeconds);
                    target.TrueSightUntilTick = Math.Max(target.TrueSightUntilTick, Tick + TicksFor(4f));
                }
            }

            if (hitAny)
            {
                unit.RecastUntilTick[(int)AbilitySlot.E] = Tick + TicksFor(LeeSinKit.RecastWindowSeconds);
            }
        }

        /// <summary>E lần hai: làm chậm giảm dần những đối phương còn mang dấu ở gần.</summary>
        private void CastCripple(Unit unit)
        {
            if (unit.Energy < LeeSinKit.E2EnergyCost)
            {
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.E];
            BeginCast(unit, AbilitySlot.E, LeeSinKit.E2EnergyCost, 0f, true);
            unit.RecastUntilTick[(int)AbilitySlot.E] = 0;

            foreach (Unit target in units)
            {
                if (!IsValidEnemy(unit, target) || target.TempestMarkUntilTick < Tick)
                {
                    continue;
                }
                if (Vec2.Distance(unit.Position, target.Position) > LeeSinKit.E2Radius + target.Stats.Radius)
                {
                    continue;
                }
                target.TempestMarkUntilTick = 0;
                if (TryConsumeSpellShield(unit, target))
                {
                    continue;
                }
                ApplySlow(target, LeeSinKit.E2Slow[rank - 1], LeeSinKit.E2SlowSeconds, decaying: true);
            }
        }

        /// <summary>R: đá tướng đối phương ở sát bên bay ngược ra xa; trên đường bay va ai thì người đó cũng bị hất tung và mất máu.</summary>
        private void CastDragonsRage(Unit unit, int targetId)
        {
            int rank = unit.AbilityRanks[(int)AbilitySlot.R];
            if (!CanPay(unit, AbilitySlot.R, 0f))
            {
                return;
            }

            Unit target = Find(targetId);
            if (!IsValidEnemy(unit, target) || target.Kind != UnitKind.Champion)
            {
                return;
            }
            if (EdgeDistance(unit, target) > LeeSinKit.RRange)
            {
                return;
            }

            BeginCast(unit, AbilitySlot.R, 0f, LeeSinKit.RCooldown[rank - 1], false);
            unit.Facing = (target.Position - unit.Position).Angle();
            float raw = RDamage(unit);
            if (HasRune(unit, RuneCatalog.NullifyingOrb))
            {
                raw = raw * 1.12f;
            }
            if (!HitWithAbility(unit, target, raw, DamageType.Physical, isArea: false, isCrit: false, triggersMinionAggro: true) || !target.IsAlive)
            {
                return;
            }

            Vec2 direction = (target.Position - unit.Position).Normalized();
            if (direction.Length() < 0.5f)
            {
                direction = new Vec2((float)Math.Cos(unit.Facing), (float)Math.Sin(unit.Facing));
            }
            Displacement kick = new Displacement();
            kick.From = target.Position;
            kick.To = ClampToMap(target.Position + direction * LeeSinKit.RKnockbackDistance, target.Stats.Radius);
            kick.Duration = LeeSinKit.RKnockbackSeconds;
            kick.Airborne = true;
            kick.Purpose = DisplacementPurpose.Kicked;
            kick.SourceId = unit.Id;
            StartDisplacement(target, kick);
            AddEvent(SimEventKind.Airborne, target.Id, unit.Id, LeeSinKit.RKnockbackSeconds);
            RuneOnImmobilize(unit, target);
        }

        private float RDamage(Unit caster)
        {
            int rank = caster.AbilityRanks[(int)AbilitySlot.R];
            return LeeSinKit.RDamage[rank - 1] + LeeSinKit.RBonusAdRatio * caster.Stats.BonusAttackDamage;
        }

        /// <summary>Applies ability damage after checking Edge of Night Spell Shield. Returns false if blocked by Spell Shield.</summary>
        private bool HitWithAbility(Unit source, Unit target, float raw, DamageType type, bool isArea = false, bool isCrit = false, bool triggersMinionAggro = false)
        {
            if (TryConsumeSpellShield(source, target))
            {
                return false;
            }
            float damage = ApplyDamage(source, target, raw, type, isCrit, triggersMinionAggro);
            AddEvent(SimEventKind.AbilityHit, source.Id, target.Id, damage);
            if (damage >= 1f)
            {
                if (type == DamageType.Magic)
                {
                    AddEvent(SimEventKind.MagicDamageHit, source.Id, target.Id, damage);
                }
                else if (type == DamageType.True)
                {
                    AddEvent(SimEventKind.TrueDamageHit, source.Id, target.Id, damage);
                }
            }
            if (source.Kind == UnitKind.Champion && target.IsAlive)
            {
                ApplySeryldaSlowIfEligible(source, target);
                TrackEclipseProc(source, target);
            }
            if (source.Kind == UnitKind.Champion && (target.Kind == UnitKind.Champion || target.Kind == UnitKind.Dummy) && target.IsAlive)
            {
                RuneOnChampionHit(source, target, true, isArea, damage);
            }
            if (target.Health <= 0f && target.IsAlive)
            {
                Kill(target, source);
            }
            return true;
        }

        // ----- Phép bổ trợ và mắt -----

        private void CastFlash(Unit unit, Vec2 point)
        {
            if (unit.FlashCooldown > 0f)
            {
                return;
            }
            Vec2 offset = point - unit.Position;
            if (offset.Length() > LeeSinKit.FlashDistance)
            {
                offset = offset.Normalized() * LeeSinKit.FlashDistance;
            }
            // Flash cleanly cancels self-dashes (Lee Sin Q2/W-Flash, Yasuo E-Flash Beyblade) without interrupting airborne CC
            if (unit.Displacement != null && !unit.Displacement.Airborne)
            {
                unit.Displacement = null;
                unit.State = UnitState.Idle;
            }
            unit.Position = ResolveStructureCollision(unit, ClampToMap(unit.Position + offset, unit.Stats.Radius));
            if (offset.Length() > 0.001f)
            {
                unit.Facing = offset.Angle();
            }
            unit.WindupRemaining = 0f;
            unit.FlashCooldown = SummonerCooldown(unit, LeeSinKit.FlashCooldown);
            RuneOnDash(unit);
            AddEvent(SimEventKind.Flashed, unit.Id, 0, 0f);
            RelocateYasuoEQAfterFlash(unit);
        }

        private void CastIgnite(Unit unit, int targetId)
        {
            if (unit.IgniteCooldown > 0f)
            {
                return;
            }
            Unit target = Find(targetId);
            if (!IsValidEnemy(unit, target) || target.Kind != UnitKind.Champion)
            {
                return;
            }
            if (Vec2.Distance(unit.Position, target.Position) > LeeSinKit.IgniteRange + target.Stats.Radius)
            {
                return;
            }
            target.BurnDamagePerSecond = LeeSinKit.IgniteTotalDamage(unit.Level) / LeeSinKit.IgniteDuration;
            target.BurnUntilTick = Tick + TicksFor(LeeSinKit.IgniteDuration);
            target.BurnSourceId = unit.Id;
            unit.IgniteCooldown = SummonerCooldown(unit, LeeSinKit.IgniteCooldown);
            AddEvent(SimEventKind.Ignited, target.Id, unit.Id, 0f);
        }

        private void PlaceWard(Unit unit, Vec2 point)
        {
            if (unit.WardCharges <= 0)
            {
                return;
            }
            Vec2 offset = point - unit.Position;
            if (offset.Length() > LeeSinKit.WardRange)
            {
                offset = offset.Normalized() * LeeSinKit.WardRange;
            }

            UnitStats stats = new UnitStats();
            stats.MaxHealth = 3f;
            stats.Radius = LeeSinKit.WardRadius;
            Unit ward = CreateUnit(UnitKind.Ward, unit.Team, stats, ClampToMap(unit.Position + offset, stats.Radius));
            ward.OwnerId = unit.Id;
            ward.LifetimeRemaining = LeeSinKit.WardLifetimeSeconds;

            unit.WardCharges--;
            if (unit.WardRecharge <= 0f)
            {
                unit.WardRecharge = LeeSinKit.WardRechargeSeconds;
            }
            AddEvent(SimEventKind.WardPlaced, ward.Id, unit.Id, 0f);
        }

        private void UpdateWard(Unit ward)
        {
            if (ward.Kind == UnitKind.WindWall && ward.WindWallElapsed < YasuoKit.WTravelSeconds)
            {
                Vec2 prevPos = ward.Position;
                if (ward.WindWallElapsed < 0f)
                {
                    ward.WindWallElapsed = 0f;
                }
                else
                {
                    ward.WindWallElapsed = Math.Min(YasuoKit.WTravelSeconds, ward.WindWallElapsed + tickSeconds);
                    float t = ward.WindWallElapsed / YasuoKit.WTravelSeconds;
                    // Smooth ease-out push from Yasuo's front (60u) out to full wall distance (400u)
                    float ease = 1f - (1f - t) * (1f - t);
                    ward.Position = ward.WindWallStart + (ward.WindWallEnd - ward.WindWallStart) * ease;
                }
                // Sweep-block any enemy projectile caught between prevPos and ward.Position to prevent tunneling.
                Vec2 sweep = ward.Position - prevPos;
                float sweepLen = sweep.Length();
                if (sweepLen > 0.5f && projectiles.Count > 0)
                {
                    Vec2 forward = sweep * (1f / sweepLen);
                    Vec2 axis = new Vec2(-forward.Y, forward.X);
                    for (int i = projectiles.Count - 1; i >= 0; i--)
                    {
                        Projectile p = projectiles[i];
                        if (p.Team == ward.Team)
                        {
                            continue;
                        }
                        Vec2 rel = p.Position - prevPos;
                        float along = rel.X * forward.X + rel.Y * forward.Y;
                        float lateral = Math.Abs(rel.X * axis.X + rel.Y * axis.Y);
                        if (along >= -p.HalfWidth && along <= sweepLen + p.HalfWidth
                            && lateral <= ward.Stats.Radius + p.HalfWidth * 0.5f)
                        {
                            AddEvent(SimEventKind.Blocked, ward.Id, p.OwnerId, 0f);
                            projectiles.RemoveAt(i);
                        }
                    }
                }
            }
            ward.LifetimeRemaining -= tickSeconds;
            if (ward.LifetimeRemaining <= 0f)
            {
                ward.State = UnitState.Dead;
                removedThisTick.Add(ward);
            }
        }

        // ----- Trạng thái mỗi nhịp -----

        /// <summary>
        /// Hồi năng lượng, giảm hồi chiêu, hết hạn khiên, hút máu, nội tại, lần bấm hai; nạp lại mắt; thiêu đốt.
        /// </summary>
        private void UpdateStatuses(Unit unit)
        {
            if (unit.DeathMarkUntilTick != 0 && unit.DeathMarkUntilTick < Tick)
            {
                DetonateDeathMark(unit);
            }

            if (unit.Kind == UnitKind.Champion)
            {
                if (unit.IsAlive)
                {
                    unit.Energy = Math.Min(unit.MaxEnergy, unit.Energy + LeeSinKit.EnergyRegenPerSecond * tickSeconds);
                    if (unit.Champion == ChampionId.Yasuo)
                    {
                        UpdateYasuoPassive(unit);
                    }
                }
                UpdateRunes(unit);

                // Tăng tốc kỹ năng chuẩn LMHT: tối đa 500 AH (= 83.3% CDR, hồi chiêu trôi nhanh tối đa 6x).
                float baseAh = Math.Min(StatsCatalog.MaxAbilityHaste, Math.Max(0f, unit.ItemAbilityHaste + unit.Rune.AbilityHaste));
                float cooldownRate = 1f + baseAh / 100f;
                for (int index = 0; index < 4; index++)
                {
                    float rate = cooldownRate;
                    if (index == (int)AbilitySlot.R)
                    {
                        float ultAh = Math.Min(StatsCatalog.MaxAbilityHaste, baseAh + Math.Max(0f, unit.Rune.UltimateHaste));
                        rate = 1f + ultAh / 100f;
                    }
                    if (unit.AbilityCooldowns[index] > 0f)
                    {
                        unit.AbilityCooldowns[index] = Math.Max(0f, unit.AbilityCooldowns[index] - tickSeconds * rate);
                    }
                    if (unit.RecastUntilTick[index] != 0 && unit.RecastUntilTick[index] < Tick)
                    {
                        unit.RecastUntilTick[index] = 0;
                    }
                }
                unit.FlashCooldown = Math.Max(0f, unit.FlashCooldown - tickSeconds);
                unit.IgniteCooldown = Math.Max(0f, unit.IgniteCooldown - tickSeconds);
                unit.HealCooldown = Math.Max(0f, unit.HealCooldown - tickSeconds);
                RechargeWards(unit);
                UpdatePotion(unit);
                if (unit.FlurryUntilTick < Tick)
                {
                    unit.FlurryStacks = 0;
                }
            }

            if (unit.Shield > 0f && unit.ShieldUntilTick < Tick)
            {
                unit.Shield = 0f;
            }
            if (unit.LifestealUntilTick < Tick)
            {
                unit.LifestealRatio = 0f;
            }

            if (unit.IsAlive && unit.BurnUntilTick > Tick && unit.BurnDamagePerSecond > 0f)
            {
                Unit source = Find(unit.BurnSourceId);
                float damage = unit.BurnDamagePerSecond * tickSeconds;
                if ((unit.BurnUntilTick - Tick) % SimulationSettings.TicksPerSecond == 0)
                {
                    AddEvent(SimEventKind.TrueDamageHit, unit.BurnSourceId, unit.Id, unit.BurnDamagePerSecond);
                }
                if (unit.Shield > 0f)
                {
                    float absorbed = Math.Min(unit.Shield, damage);
                    unit.Shield -= absorbed;
                    damage -= absorbed;
                }
                unit.Health -= damage;
                if (unit.Health <= 0f && source != null)
                {
                    Kill(unit, source);
                }
            }
        }

        private void RechargeWards(Unit unit)
        {
            if (unit.WardCharges >= LeeSinKit.WardMaxCharges)
            {
                unit.WardRecharge = 0f;
                return;
            }
            // Ký Ức Kinh Hoàng: mỗi ký ức cho 6 điểm hồi phụ kiện, mắt nạp nhanh hơn.
            unit.WardRecharge -= tickSeconds * (1f + 0.06f * unit.Rune.Mementos);
            if (unit.WardRecharge <= 0f)
            {
                unit.WardCharges++;
                if (unit.WardCharges < LeeSinKit.WardMaxCharges)
                {
                    unit.WardRecharge = LeeSinKit.WardRechargeSeconds;
                }
                else
                {
                    unit.WardRecharge = 0f;
                }
            }
        }

        /// <summary>
        /// Registers a slow effect on the unit (with Tenacity floor >= 0.3s).
        /// Authentic League rule: slows NEVER stack — only the single strongest active slow applies at any tick.
        /// </summary>
        private void ApplySlow(Unit target, float strength, float seconds, bool decaying)
        {
            if (target == null || !target.IsAlive || strength <= 0f || seconds <= 0f)
            {
                return;
            }
            float adjustedSeconds = StatsCatalog.ApplyTenacity(seconds, target.Stats.Tenacity);
            long endTick = Tick + TicksFor(adjustedSeconds);
            target.ActiveSlows.Add(new SlowEffect
            {
                Strength = Math.Min(0.95f, strength),
                StartTick = Tick,
                EndTick = endTick,
                Decaying = decaying
            });
            // Keep legacy fields synchronized with the longest active slow for HUD/status flags
            if (endTick > target.SlowEndTick)
            {
                target.SlowStrength = Math.Max(target.SlowStrength, strength);
                target.SlowStartTick = Tick;
                target.SlowEndTick = endTick;
            }
        }

        private float CurrentSlow(Unit unit)
        {
            float strongest = 0f;
            for (int i = unit.ActiveSlows.Count - 1; i >= 0; i--)
            {
                SlowEffect slow = unit.ActiveSlows[i];
                if (slow.EndTick < Tick || slow.EndTick <= slow.StartTick)
                {
                    unit.ActiveSlows.RemoveAt(i);
                    continue;
                }
                float current = slow.Strength;
                if (slow.Decaying)
                {
                    float progress = (float)(Tick - slow.StartTick) / (slow.EndTick - slow.StartTick);
                    current *= (1f - progress);
                }
                if (current > strongest)
                {
                    strongest = current;
                }
            }
            // Fallback for any direct legacy slow writes in tests
            if (strongest <= 0f && unit.SlowEndTick >= Tick && unit.SlowEndTick > unit.SlowStartTick)
            {
                float progress = (float)(Tick - unit.SlowStartTick) / (unit.SlowEndTick - unit.SlowStartTick);
                strongest = unit.SlowStrength * (1f - progress);
            }
            return strongest * (1f - unit.Rune.SlowResist);
        }

        private float EffectiveAttackSpeed(Unit unit)
        {
            float speed = unit.Stats.AttackSpeed + unit.Rune.AttackSpeedBase;
            if (unit.FlurryStacks > 0 && unit.FlurryUntilTick >= Tick)
            {
                speed = speed * (1f + LeeSinKit.FlurryAttackSpeedBonus);
            }
            // Patch 26.23: standard attack speed cap is 2.50, uncapped (up to 10.0) when Lethal Tempo or Hail of Blades is active
            bool uncapped = (HasRune(unit, RuneCatalog.LethalTempo) && unit.Rune.LethalStacks > 0)
                || (HasRune(unit, RuneCatalog.HailOfBlades) && unit.Rune.HailAttacksLeft > 0);
            float cap = uncapped ? 10.0f : 2.5f;
            return Math.Min(cap, speed);
        }

        /// <summary>
        /// Hồi chiêu phép bổ trợ sau khi tính điểm hồi phép bổ trợ của Thấu Thị Vũ Trụ (+18).
        /// </summary>
        private static float SummonerCooldown(Unit unit, float baseCooldown)
        {
            if (HasRune(unit, RuneCatalog.CosmicInsight))
            {
                return baseCooldown * 100f / 118f;
            }
            return baseCooldown;
        }

        /// <summary>Nội tại Loạn Đả (Patch 26.21): đòn 1 hồi 20/25/30, đòn 2 hồi 10/12.5/15 nội năng tại cấp 1/7/13.</summary>
        private void ConsumeFlurry(Unit attacker)
        {
            if (attacker.Kind != UnitKind.Champion || attacker.FlurryStacks <= 0 || attacker.FlurryUntilTick < Tick)
            {
                return;
            }
            bool isFirstHit = attacker.FlurryStacks >= LeeSinKit.FlurryAttacks;
            attacker.FlurryStacks--;
            float restore = LeeSinKit.FlurryEnergyRestore(attacker.Level, isFirstHit);
            attacker.Energy = Math.Min(attacker.MaxEnergy, attacker.Energy + restore);
        }

        // ----- Lướt, đẩy lùi, hất tung -----

        private void StartDisplacement(Unit unit, Displacement displacement)
        {
            if (displacement.Purpose == DisplacementPurpose.ResonateStrike || displacement.Purpose == DisplacementPurpose.GuardianDash
                || displacement.Purpose == DisplacementPurpose.SweepingBlade)
            {
                RuneOnDash(unit);
            }
            CancelRecall(unit);
            unit.WindupRemaining = 0f;
            unit.OrderKind = CommandKind.Stop;
            unit.State = UnitState.Moving;
            unit.Displacement = displacement;
        }

        /// <summary>
        /// Authentic League of Legends dash/airborne command rules:
        /// - Heal works at any time (even while airborne).
        /// - Airborne / knockback hard-CC locks all abilities, Flash, Ignite, and Ward placement.
        /// - During self-dashes (Lee Sin Q2/W, Yasuo E), champions can weave classic combos:
        ///   Flash (cancel dash / Beyblade), Ignite, Ward-Hop (PlaceWard + W to cancel Lee Sin Q2),
        ///   Yasuo E->Q (circular slash), Yasuo E->W (Wind Wall mid-dash), Yasuo E->R, Lee Sin Q2->W/E/R.
        /// </summary>
        private static bool CanCommandWhileDisplaced(Unit unit, PlayerCommand command)
        {
            if (command.Kind == CommandKind.Heal)
            {
                return true;
            }
            if (unit.Displacement == null || unit.Displacement.Airborne)
            {
                return false;
            }
            if (command.Kind == CommandKind.Flash || command.Kind == CommandKind.Ignite || command.Kind == CommandKind.PlaceWard)
            {
                return true;
            }
            if (command.Kind != CommandKind.Ability)
            {
                return false;
            }
            if (unit.Champion == ChampionId.Yasuo && unit.Displacement.Purpose == DisplacementPurpose.SweepingBlade)
            {
                return command.Slot == AbilitySlot.Q || command.Slot == AbilitySlot.W || command.Slot == AbilitySlot.R;
            }
            if (unit.Champion == ChampionId.LeeSin
                && (unit.Displacement.Purpose == DisplacementPurpose.ResonateStrike || unit.Displacement.Purpose == DisplacementPurpose.GuardianDash))
            {
                return command.Slot == AbilitySlot.W || command.Slot == AbilitySlot.E || command.Slot == AbilitySlot.R;
            }
            return false;
        }

        private void UpdateDisplacement(Unit unit)
        {
            Displacement move = unit.Displacement;
            move.Elapsed += tickSeconds;

            bool arrived;
            if (move.Duration > 0f)
            {
                float t = Math.Min(1f, move.Elapsed / move.Duration);
                unit.Position = move.From + (move.To - move.From) * t;
                arrived = t >= 1f;
            }
            else
            {
                Unit target = Find(move.FollowTargetId);
                if (target == null || !target.IsAlive)
                {
                    unit.Displacement = null;
                    unit.State = UnitState.Idle;
                    return;
                }
                Vec2 delta = target.Position - unit.Position;
                float contact = unit.Stats.Radius + target.Stats.Radius;
                float distance = delta.Length();
                if (distance > 0.001f)
                {
                    unit.Facing = delta.Angle();
                }
                float step = move.Speed * tickSeconds;
                if (distance - contact <= step)
                {
                    unit.Position = target.Position - delta.Normalized() * Math.Min(contact, distance);
                    arrived = true;
                }
                else
                {
                    unit.Position = unit.Position + delta.Normalized() * step;
                    arrived = false;
                }
            }

            if (move.Purpose == DisplacementPurpose.Kicked)
            {
                CheckKickCollisions(unit, move);
            }

            // Hard Turret Collision during every active dash tick [STEP-02]: prevents champions/units from clipping inside turret geometry mid-dash.
            unit.Position = ResolveStructureCollision(unit, unit.Position);

            if (!arrived)
            {
                return;
            }

            unit.Displacement = null;
            unit.Position = ResolveStructureCollision(unit, ClampToMap(unit.Position, GetPathingRadius(unit)));
            unit.State = UnitState.Idle;
            FinishDisplacement(unit, move);
        }

        private void FinishDisplacement(Unit unit, Displacement move)
        {
            Unit target = Find(move.FollowTargetId);
            if (move.Purpose == DisplacementPurpose.ResonateStrike && IsValidEnemy(unit, target) && target.UntargetableUntilTick < Tick)
            {
                int rank = unit.AbilityRanks[(int)AbilitySlot.Q];
                // Patch 26.21/26.23 Resonating Strike: base (55..155 + 115% Bonus AD) scales linearly up to 200% at <= 30% target HP
                float baseDmg = LeeSinKit.QDamage[rank - 1] + LeeSinKit.QBonusAdRatio * unit.Stats.BonusAttackDamage;
                float missingFraction = target.Stats.MaxHealth > 0f
                    ? Math.Max(0f, Math.Min(1f, (1f - target.Health / target.Stats.MaxHealth) / 0.70f))
                    : 0f;
                float raw = baseDmg * (1f + missingFraction);
                target.ResonateMarkUntilTick = 0;
                HitWithAbility(unit, target, raw, DamageType.Physical, isArea: false, isCrit: false, triggersMinionAggro: true);
            }
            else if (move.Purpose == DisplacementPurpose.GuardianDash)
            {
                Unit ally = null;
                if (target != null && target.Team == unit.Team && target.IsAlive)
                {
                    ally = target;
                }
                GrantSafeguardShield(unit, ally);
            }
        }

        /// <summary>
        /// Tướng bị đá bay va vào đồng đội của chính nó trên đường bay: người bị va mất máu như cú đá và bị hất tung tại chỗ.
        /// </summary>
        private void CheckKickCollisions(Unit kicked, Displacement move)
        {
            Unit kicker = Find(move.SourceId);
            if (kicker == null)
            {
                return;
            }
            int rank = Math.Max(1, kicker.AbilityRanks[(int)AbilitySlot.R]);
            float baseTargetHp = kicked.Kind == UnitKind.Champion
                ? StatsCatalog.ForChampion(kicked.Champion, kicked.Level).MaxHealth
                : kicked.Stats.MaxHealth;
            float kickedBonusHp = Math.Max(0f, kicked.Stats.MaxHealth - baseTargetHp);
            float raw = RDamage(kicker) + LeeSinKit.RCollisionBonusHpRatio[rank - 1] * kickedBonusHp;

            List<Unit> candidates = new List<Unit>(units);
            foreach (Unit other in candidates)
            {
                if (other == kicked || other.Team != kicked.Team || !other.IsAlive || move.AlreadyHit.Contains(other.Id))
                {
                    continue;
                }
                if (other.Kind != UnitKind.Champion && other.Kind != UnitKind.Minion)
                {
                    continue;
                }
                if (Vec2.Distance(kicked.Position, other.Position) > kicked.Stats.Radius + other.Stats.Radius)
                {
                    continue;
                }

                move.AlreadyHit.Add(other.Id);
                float collisionRaw = raw;
                if (HasRune(kicker, RuneCatalog.NullifyingOrb))
                {
                    collisionRaw = raw * 1.08f;
                }
                HitWithAbility(kicker, other, collisionRaw, DamageType.Physical, true);
                if (other.IsAlive)
                {
                    Displacement knockup = new Displacement();
                    knockup.From = other.Position;
                    knockup.To = other.Position;
                    knockup.Duration = LeeSinKit.RCollisionKnockupSeconds;
                    knockup.Airborne = true;
                    StartDisplacement(other, knockup);
                    AddEvent(SimEventKind.Airborne, other.Id, kicker.Id, LeeSinKit.RCollisionKnockupSeconds);
                    RuneOnImmobilize(kicker, other);
                }
            }
        }

        // ----- Đạn bay -----

        /// <summary>
        /// Đạn bay một đoạn mỗi nhịp. Đạn thường (sóng âm) dừng ở đơn vị đối phương đầu tiên trên đoạn đó; đạn xuyên (lốc xoáy, phi tiêu) trúng
        /// mọi đơn vị trên đường rồi bay tiếp tới hết tầm. Tường Gió của phe địch chặn đạn tại chỗ cắt ngang: chỉ những đơn vị nằm trước tường mới bị trúng.
        /// </summary>
        private void UpdateProjectiles()
        {
            List<Projectile> finished = new List<Projectile>();
            foreach (Projectile projectile in projectiles)
            {
                float step = Math.Min(projectile.Speed * tickSeconds, projectile.RangeRemaining);
                Vec2 start = projectile.Position;
                Vec2 end = start + projectile.Direction * step;

                float blockedAt;
                Unit wall = FindWindWallBlock(projectile.Team, start, projectile.Direction, step + projectile.HalfWidth, out blockedAt, projectile.HalfWidth);
                float reach = step;
                if (wall != null)
                {
                    reach = Math.Min(step, blockedAt);
                }

                if (projectile.Pierce)
                {
                    List<Unit> hits = new List<Unit>();
                    List<float> alongs = new List<float>();
                    CollectProjectileHits(projectile, start, reach, wall != null ? blockedAt : float.MaxValue, hits, alongs);
                    for (int index = 0; index < hits.Count; index++)
                    {
                        projectile.HitIds.Add(hits[index].Id);
                        ResolveProjectileHit(projectile, hits[index]);
                    }
                    if (wall != null)
                    {
                        AddEvent(SimEventKind.Blocked, wall.Id, projectile.OwnerId, (float)(int)projectile.Slot);
                        finished.Add(projectile);
                        continue;
                    }
                    projectile.Position = end;
                    projectile.RangeRemaining -= step;
                    if (projectile.RangeRemaining <= 0.001f)
                    {
                        finished.Add(projectile);
                    }
                    continue;
                }

                Unit hit = null;
                float bestAlong = float.MaxValue;
                foreach (Unit unit in units)
                {
                    if (!IsProjectileTarget(projectile, unit))
                    {
                        continue;
                    }
                    float along;
                    float distance = DistanceToSegment(unit.Position, start, projectile.Direction, reach, out along, out float rawProj);
                    if (rawProj < -unit.Stats.Radius * 0.5f)
                    {
                        continue;
                    }
                    if (wall != null && rawProj > blockedAt)
                    {
                        continue;
                    }
                    if (distance <= unit.Stats.Radius + projectile.HalfWidth && along < bestAlong)
                    {
                        if (wall == null && rawProj > step)
                        {
                            float dummyBlock;
                            if (FindWindWallBlock(projectile.Team, start, projectile.Direction, rawProj, out dummyBlock, projectile.HalfWidth) != null)
                            {
                                continue;
                            }
                        }
                        hit = unit;
                        bestAlong = along;
                    }
                }

                if (hit != null)
                {
                    projectile.Position = start + projectile.Direction * bestAlong;
                    ResolveProjectileHit(projectile, hit);
                    finished.Add(projectile);
                    continue;
                }
                if (wall != null)
                {
                    AddEvent(SimEventKind.Blocked, wall.Id, projectile.OwnerId, (float)(int)projectile.Slot);
                    finished.Add(projectile);
                    continue;
                }

                projectile.Position = end;
                projectile.RangeRemaining -= step;
                if (projectile.RangeRemaining <= 0.001f)
                {
                    // Authentic League "Lollipopping" end-of-range circular check for linear skillshots:
                    // slightly expands detection radius at the very tip of maximum range to reward max-range aim.
                    float lollipopRadius = projectile.HalfWidth * 1.45f;
                    Unit lollipopHit = null;
                    float lollipopBest = float.MaxValue;
                    foreach (Unit candidate in units)
                    {
                        if (!IsProjectileTarget(projectile, candidate))
                        {
                            continue;
                        }
                        float d = Vec2.Distance(end, candidate.Position);
                        if (d <= candidate.Stats.Radius + lollipopRadius && d < lollipopBest)
                        {
                            lollipopHit = candidate;
                            lollipopBest = d;
                        }
                    }
                    if (lollipopHit != null)
                    {
                        ResolveProjectileHit(projectile, lollipopHit);
                    }
                    finished.Add(projectile);
                }
            }

            foreach (Projectile projectile in finished)
            {
                projectiles.Remove(projectile);
            }
        }

        /// <summary>Đơn vị có thể bị đạn này trúng: tướng hoặc lính của phe địch còn sống, chọn được, chưa bị đạn này trúng.</summary>
        private bool IsProjectileTarget(Projectile projectile, Unit unit)
        {
            if (unit.Team == projectile.Team || !unit.IsAlive || unit.UntargetableUntilTick >= Tick)
            {
                return false;
            }
            if (unit.Kind != UnitKind.Champion && unit.Kind != UnitKind.Minion && unit.Kind != UnitKind.Dummy)
            {
                return false;
            }
            return !projectile.HitIds.Contains(unit.Id);
        }

        /// <summary>Mọi đơn vị đạn xuyên trúng trên đoạn (start, hướng của đạn, dài reach), xếp theo thứ tự từ gần tới xa.</summary>
        private void CollectProjectileHits(Projectile projectile, Vec2 start, float reach, float maxWallAlong, List<Unit> hits, List<float> alongs)
        {
            foreach (Unit unit in units)
            {
                if (!IsProjectileTarget(projectile, unit))
                {
                    continue;
                }
                float along;
                float distance = DistanceToSegment(unit.Position, start, projectile.Direction, reach, out along, out float rawProj);
                if (rawProj < -unit.Stats.Radius * 0.5f || rawProj > maxWallAlong || distance > unit.Stats.Radius + projectile.HalfWidth)
                {
                    continue;
                }
                if (maxWallAlong == float.MaxValue && rawProj > reach)
                {
                    float dummyBlock;
                    if (FindWindWallBlock(projectile.Team, start, projectile.Direction, rawProj, out dummyBlock, projectile.HalfWidth) != null)
                    {
                        continue;
                    }
                }
                int position = hits.Count;
                while (position > 0 && alongs[position - 1] > along)
                {
                    position--;
                }
                hits.Insert(position, unit);
                alongs.Insert(position, along);
            }
        }

        private void ResolveProjectileHit(Projectile projectile, Unit target)
        {
            Unit owner = Find(projectile.OwnerId);
            if (owner == null)
            {
                return;
            }

            if (projectile.Kind == ProjectileKind.Tornado)
            {
                bool landed = HitWithAbility(owner, target, projectile.Damage, DamageType.Physical);
                if (landed && target.IsAlive)
                {
                    KnockUp(owner, target, YasuoKit.QKnockupSeconds);
                }
                return;
            }
            if (projectile.Kind == ProjectileKind.Shuriken)
            {
                ResolveShurikenHit(projectile, owner, target);
                return;
            }

            int rank = owner.AbilityRanks[(int)AbilitySlot.Q];
            float raw = LeeSinKit.QDamage[rank - 1] + LeeSinKit.QBonusAdRatio * owner.Stats.BonusAttackDamage;
            if (HitWithAbility(owner, target, raw, DamageType.Physical))
            {
                target.ResonateMarkUntilTick = Tick + TicksFor(LeeSinKit.QMarkSeconds);
                target.TrueSightUntilTick = Math.Max(target.TrueSightUntilTick, Tick + TicksFor(LeeSinKit.QMarkSeconds));
                owner.ResonateTargetId = target.Id;
                owner.RecastUntilTick[(int)AbilitySlot.Q] = Tick + TicksFor(LeeSinKit.RecastWindowSeconds);
            }
        }

        /// <summary>
        /// Khoảng cách từ một điểm tới đoạn thẳng xuất phát từ start theo hướng direction (độ dài 1), dài length.
        /// along là vị trí điểm gần nhất tính dọc theo đoạn.
        /// </summary>
        private static float DistanceToSegment(Vec2 point, Vec2 start, Vec2 direction, float length, out float along)
        {
            return DistanceToSegment(point, start, direction, length, out along, out _);
        }

        private static float DistanceToSegment(Vec2 point, Vec2 start, Vec2 direction, float length, out float along, out float rawProjection)
        {
            Vec2 offset = point - start;
            rawProjection = offset.X * direction.X + offset.Y * direction.Y;
            along = Math.Max(0f, Math.Min(length, rawProjection));
            Vec2 closest = start + direction * along;
            return Vec2.Distance(point, closest);
        }
    }
}
