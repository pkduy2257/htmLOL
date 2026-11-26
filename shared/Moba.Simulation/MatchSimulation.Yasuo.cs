using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Phần luật chơi của Yasuo: nội tại Đạo Của Lãng Khách (thanh Nhịp và lá chắn), Bão Kiếm (đâm thẳng, cộng dồn Tụ Bão, lốc xoáy hất tung,
    /// quét tròn khi đang lướt), Tường Gió (chặn đạn), Quét Kiếm (lướt xuyên mục tiêu) và Trăng Trối (dịch chuyển tới tướng đang bị hất tung).
    /// Mã sự kiện <see cref="SimEventKind.AbilityCast"/> của Q là 0 (đâm), 10 (lốc xoáy), 20 (quét tròn), 30 (quét tròn kèm hất tung).
    /// </summary>
    public sealed partial class MatchSimulation
    {
        private void CastYasuoAbility(Unit unit, PlayerCommand command)
        {
            if (command.Slot == AbilitySlot.Q)
            {
                CastSteelTempest(unit, command.Point);
            }
            else if (command.Slot == AbilitySlot.W)
            {
                CastWindWall(unit, command.Point);
            }
            else if (command.Slot == AbilitySlot.E)
            {
                CastSweepingBlade(unit, command.TargetId);
            }
            else
            {
                CastLastBreath(unit, command.TargetId);
            }
        }

        /// <summary>Cập nhật mỗi nhịp của Yasuo: lấp đầy thanh Nhịp theo quãng đường đi, hết hạn các tầng cộng dồn.</summary>
        private void UpdateYasuoPassive(Unit unit)
        {
            if (unit.HasLastPosition)
            {
                float moved = Vec2.Distance(unit.Position, unit.LastPosition);
                // Quãng dịch chuyển tức thời (về nhà, Trăng Trối) không được tính vào thanh Nhịp.
                if (moved < 300f)
                {
                    unit.Flow = Math.Min(YasuoKit.MaxFlow, unit.Flow + moved * YasuoKit.MaxFlow / YasuoKit.FlowDistanceForFull);
                }
            }
            unit.LastPosition = unit.Position;
            unit.HasLastPosition = true;

            if (unit.WindStacks > 0 && unit.WindStacksUntilTick < Tick)
            {
                unit.WindStacks = 0;
            }
            if (unit.SweepStacks > 0 && unit.SweepStacksUntilTick < Tick)
            {
                unit.SweepStacks = 0;
            }
        }

        /// <summary>Chịu sát thương từ tướng địch lúc đầy Nhịp thì nhận lá chắn rồi thanh Nhịp về 0.</summary>
        private void YasuoWandererShield(Unit yasuo)
        {
            if (yasuo.Flow < YasuoKit.MaxFlow)
            {
                return;
            }
            yasuo.Flow = 0f;
            GiveShield(yasuo, YasuoKit.FlowShield(yasuo.Level), Tick + TicksFor(YasuoKit.FlowShieldSeconds));
            AddEvent(SimEventKind.FlowShield, yasuo.Id, 0, yasuo.Shield);
        }

        private static Vec2 AimDirection(Unit unit, Vec2 aim)
        {
            Vec2 direction = (aim - unit.Position).Normalized();
            if (direction.Length() < 0.5f)
            {
                direction = new Vec2((float)Math.Cos(unit.Facing), (float)Math.Sin(unit.Facing));
            }
            return direction;
        }

        /// <summary>Mở đầu lần dùng chiêu của tướng không dùng nội tại Lee Sin: trừ năng lượng, đặt hồi chiêu, hủy động tác đánh, báo sự kiện.</summary>
        private void BeginCastBasic(Unit unit, AbilitySlot slot, float cost, float cooldown, float code, int targetId = 0)
        {
            unit.Energy -= cost;
            if (cooldown > 0f)
            {
                unit.AbilityCooldowns[(int)slot] = cooldown;
            }
            unit.WindupRemaining = 0f;
            TriggerSpellbladeOnCast(unit);
            AddEvent(SimEventKind.AbilityCast, unit.Id, targetId, code);
        }

        // ----- Q: Bão Kiếm -----

        private void CastSteelTempest(Unit unit, Vec2 aim)
        {
            bool dashing = unit.Displacement != null && unit.Displacement.Purpose == DisplacementPurpose.SweepingBlade;
            // Authentic LoL E-Q Reset: casting Q mid-E dash resets remaining Q cooldown if <= 0.5s
            if (dashing && unit.AbilityRanks[(int)AbilitySlot.Q] > 0 && unit.AbilityCooldowns[(int)AbilitySlot.Q] <= 0.5f)
            {
                unit.AbilityCooldowns[(int)AbilitySlot.Q] = 0f;
            }
            if (!CanPay(unit, AbilitySlot.Q, 0f))
            {
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.Q];
            Vec2 direction = AimDirection(unit, aim);
            bool tornado = unit.WindStacks >= YasuoKit.QMaxStacks && unit.WindStacksUntilTick >= Tick;

            float baseSpeed = StatsCatalog.ForChampion(unit.Champion, unit.Level).AttackSpeed;
            float cooldown = YasuoKit.QCooldownFor(baseSpeed, EffectiveAttackSpeed(unit));
            int variant = 0;
            if (tornado)
            {
                variant = 1;
            }
            if (dashing)
            {
                variant += 2;
            }
            BeginCastBasic(unit, AbilitySlot.Q, 0f, cooldown, (float)(int)AbilitySlot.Q + 10f * variant);
            unit.Facing = direction.Angle();

            float damage = YasuoKit.QDamage[rank - 1] + YasuoKit.QAdRatio * unit.Stats.AttackDamage;
            bool qCrit = RollCriticalStrike(unit);
            if (qCrit)
            {
                // Yasuo Q can critically strike for bonus crit damage (LoL rule: base + AD ratio scales with crit)
                damage = YasuoKit.QDamage[rank - 1] + (YasuoKit.QAdRatio * unit.Stats.AttackDamage * unit.Stats.CritDamageMultiplier);
            }
            if (dashing)
            {
                SteelTempestCircle(unit, damage, tornado, qCrit);
            }
            else if (tornado)
            {
                Projectile whirlwind = new Projectile();
                whirlwind.Id = nextProjectileId;
                nextProjectileId++;
                whirlwind.OwnerId = unit.Id;
                whirlwind.Team = unit.Team;
                whirlwind.Slot = AbilitySlot.Q;
                whirlwind.Kind = ProjectileKind.Tornado;
                whirlwind.Pierce = true;
                whirlwind.Position = unit.Position;
                whirlwind.Direction = direction;
                whirlwind.Speed = YasuoKit.QTornadoSpeed;
                whirlwind.RangeRemaining = YasuoKit.QTornadoRange;
                whirlwind.HalfWidth = YasuoKit.QTornadoHalfWidth;
                whirlwind.Damage = damage;
                projectiles.Add(whirlwind);
                unit.WindStacks = 0;
            }
            else
            {
                SteelTempestThrust(unit, direction, damage, qCrit);
            }
        }

        private void SteelTempestThrust(Unit unit, Vec2 direction, float damage, bool isCrit)
        {
            bool hitAny = false;
            bool appliedOnHit = false;
            List<Unit> targets = new List<Unit>(units);
            foreach (Unit target in targets)
            {
                if (!IsHittableByAbility(unit, target))
                {
                    continue;
                }
                float along;
                float distance = DistanceToSegment(target.Position, unit.Position, direction, YasuoKit.QRange, out along);
                if (distance > target.Stats.Radius + YasuoKit.QHalfWidth)
                {
                    continue;
                }
                hitAny = true;
                bool landed = HitWithAbility(unit, target, damage, DamageType.Physical, false, isCrit);
                if (landed && isCrit)
                {
                    AddEvent(SimEventKind.CriticalStrike, unit.Id, target.Id, damage);
                }
                // Authentic LoL Steel Tempest (CanApplyOnHit): first enemy hit triggers On-Hit runes (PTA, Lethal Tempo, Fleet, Grasp, HoB)
                if (landed && !appliedOnHit && target.IsAlive)
                {
                    appliedOnHit = true;
                    RuneOnAnyAttackHit(unit, target);
                    if (target.Kind == UnitKind.Champion || target.Kind == UnitKind.Dummy)
                    {
                        RuneOnAttackHit(unit, target);
                    }
                }
            }
            if (hitAny)
            {
                AddWindStack(unit);
            }
        }

        private void SteelTempestCircle(Unit unit, float damage, bool knockUp, bool isCrit)
        {
            unit.LastEQTick = Tick;
            unit.LastEQDamage = damage;
            unit.LastEQTornado = knockUp;
            unit.LastEQCrit = isCrit;
            unit.LastEQHitIds.Clear();

            bool hitAny = ExecuteSteelTempestCircleSweep(unit, damage, knockUp, isCrit, unit.LastEQHitIds);
            if (knockUp)
            {
                unit.WindStacks = 0;
            }
            else if (hitAny)
            {
                AddWindStack(unit);
            }
        }

        /// <summary>
        /// Authentic Yasuo E+Q+Flash (Beyblade): if Yasuo Flashes within 0.16s (5 ticks) of an E-Q circular slash,
        /// relocates the slash vortex to the post-Flash position and hits/knocks up any enemies at the destination!
        /// </summary>
        private void RelocateYasuoEQAfterFlash(Unit unit)
        {
            if (unit.Champion != ChampionId.Yasuo || unit.LastEQTick <= 0 || Tick - unit.LastEQTick > 5)
            {
                return;
            }
            unit.LastEQTick = 0;
            bool hitAny = ExecuteSteelTempestCircleSweep(unit, unit.LastEQDamage, unit.LastEQTornado, unit.LastEQCrit, unit.LastEQHitIds);
            if (hitAny && !unit.LastEQTornado && unit.WindStacks < YasuoKit.QMaxStacks)
            {
                AddWindStack(unit);
            }
            AddEvent(SimEventKind.AbilityCast, unit.Id, 0, (float)(int)AbilitySlot.Q + (unit.LastEQTornado ? 30f : 20f));
        }

        private bool ExecuteSteelTempestCircleSweep(Unit unit, float damage, bool knockUp, bool isCrit, HashSet<int> alreadyHit)
        {
            bool hitAny = false;
            bool appliedOnHit = alreadyHit.Count > 0;
            List<Unit> targets = new List<Unit>(units);
            foreach (Unit target in targets)
            {
                if (alreadyHit.Contains(target.Id) || !IsHittableByAbility(unit, target))
                {
                    continue;
                }
                if (Vec2.Distance(unit.Position, target.Position) > YasuoKit.QCircleRadius + target.Stats.Radius)
                {
                    continue;
                }
                alreadyHit.Add(target.Id);
                hitAny = true;
                bool landed = HitWithAbility(unit, target, damage, DamageType.Physical, true, isCrit);
                if (landed && isCrit)
                {
                    AddEvent(SimEventKind.CriticalStrike, unit.Id, target.Id, damage);
                }
                if (landed && !appliedOnHit && target.IsAlive)
                {
                    appliedOnHit = true;
                    RuneOnAnyAttackHit(unit, target);
                    if (target.Kind == UnitKind.Champion || target.Kind == UnitKind.Dummy)
                    {
                        RuneOnAttackHit(unit, target);
                    }
                }
                if (landed && knockUp && target.IsAlive)
                {
                    KnockUp(unit, target, YasuoKit.QKnockupSeconds);
                }
            }
            return hitAny;
        }

        private void AddWindStack(Unit unit)
        {
            unit.WindStacks = Math.Min(YasuoKit.QMaxStacks, unit.WindStacks + 1);
            unit.WindStacksUntilTick = Tick + TicksFor(YasuoKit.QStackSeconds);
        }

        /// <summary>Tướng, lính hoặc hình nộm của phe địch còn sống và chọn được làm mục tiêu: dùng cho các chiêu quét vùng.</summary>
        private bool IsHittableByAbility(Unit source, Unit target)
        {
            if (!IsValidEnemy(source, target))
            {
                return false;
            }
            return target.Kind == UnitKind.Champion || target.Kind == UnitKind.Minion || target.Kind == UnitKind.Dummy;
        }

        /// <summary>Hất tung tại chỗ trong số giây cho trước: không đi, không đánh, không dùng chiêu được (trừ kẻ đang được giữ trên không).</summary>
        private void KnockUp(Unit source, Unit target, float seconds)
        {
            Displacement knockup = new Displacement();
            knockup.From = target.Position;
            knockup.To = target.Position;
            knockup.Duration = seconds;
            knockup.Airborne = true;
            knockup.SourceId = source.Id;
            StartDisplacement(target, knockup);
            AddEvent(SimEventKind.Airborne, target.Id, source.Id, seconds);
            RuneOnImmobilize(source, target);
        }

        // ----- W: Tường Gió -----

        private void CastWindWall(Unit unit, Vec2 aim)
        {
            if (!CanPay(unit, AbilitySlot.W, 0f))
            {
                return;
            }
            int rank = unit.AbilityRanks[(int)AbilitySlot.W];
            Vec2 direction = AimDirection(unit, aim);
            BeginCastBasic(unit, AbilitySlot.W, 0f, YasuoKit.WCooldown[rank - 1], (float)(int)AbilitySlot.W);
            unit.Facing = direction.Angle();

            UnitStats stats = new UnitStats();
            stats.MaxHealth = 1f;
            stats.Radius = YasuoKit.WWidth[rank - 1] * 0.5f;
            Vec2 startPos = unit.Position + direction * YasuoKit.WStartDistance;
            Vec2 endPos = unit.Position + direction * YasuoKit.WDistance;
            Unit wall = CreateUnit(UnitKind.WindWall, unit.Team, stats, startPos);
            wall.Facing = direction.Angle();
            wall.OwnerId = unit.Id;
            wall.LifetimeRemaining = YasuoKit.WSeconds;
            wall.WindWallStart = startPos;
            wall.WindWallEnd = endPos;
            // Keep wall at startPos on its spawn tick before sliding out over WTravelSeconds
            wall.WindWallElapsed = -tickSeconds;
        }

        /// <summary>
        /// Tường Gió gần nhất của phe địch mà đoạn bay (start, hướng direction, dài length) cắt ngang; along là khoảng cách từ start tới điểm cắt.
        /// Đoạn tường vuông góc với hướng tung chiêu, mở rộng theo nửa bề rộng đường đạn để không bị lọt mép.
        /// </summary>
        private Unit FindWindWallBlock(Team shooterTeam, Vec2 start, Vec2 direction, float length, out float along, float projectileHalfWidth = 0f)
        {
            Unit nearest = null;
            along = 0f;
            float bestAlong = float.MaxValue;
            foreach (Unit wall in units)
            {
                if (wall.Kind != UnitKind.WindWall || !wall.IsAlive || wall.Team == shooterTeam)
                {
                    continue;
                }
                Vec2 axis = new Vec2(-(float)Math.Sin(wall.Facing), (float)Math.Cos(wall.Facing));
                float halfSpan = wall.Stats.Radius + projectileHalfWidth * 0.5f;
                Vec2 a = wall.Position - axis * halfSpan;
                Vec2 b = wall.Position + axis * halfSpan;
                float hit;
                if (SegmentsCross(start, direction * length, a, b - a, out hit) && hit * length < bestAlong)
                {
                    bestAlong = hit * length;
                    nearest = wall;
                }
            }
            if (nearest != null)
            {
                along = bestAlong;
            }
            return nearest;
        }

        /// <summary>Hai đoạn thẳng (p + r, q + s) có cắt nhau không; t là tỉ lệ dọc theo đoạn thứ nhất (0 tới 1).</summary>
        private static bool SegmentsCross(Vec2 p, Vec2 r, Vec2 q, Vec2 s, out float t)
        {
            t = 0f;
            float denominator = r.X * s.Y - r.Y * s.X;
            if (Math.Abs(denominator) < 0.00001f)
            {
                return false;
            }
            Vec2 offset = q - p;
            t = (offset.X * s.Y - offset.Y * s.X) / denominator;
            float u = (offset.X * r.Y - offset.Y * r.X) / denominator;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        /// <summary>Đòn đánh xa (lính phép, xe pháo, tướng tầm xa) bị Tường Gió của phe đối diện chặn: không gây sát thương. Trụ bắn không bị chặn.</summary>
        private bool IsAttackBlockedByWindWall(Unit attacker, Unit target)
        {
            if (attacker.Kind == UnitKind.Tower || attacker.Stats.AttackRange < 300f)
            {
                return false;
            }
            Vec2 offset = target.Position - attacker.Position;
            float length = offset.Length();
            if (length < 1f)
            {
                return false;
            }
            float along;
            Unit wall = FindWindWallBlock(attacker.Team, attacker.Position, offset.Normalized(), length, out along);
            if (wall == null)
            {
                return false;
            }
            AddEvent(SimEventKind.Blocked, wall.Id, attacker.Id, 0f);
            return true;
        }

        // ----- E: Quét Kiếm -----

        private void CastSweepingBlade(Unit unit, int targetId)
        {
            if (!CanPay(unit, AbilitySlot.E, 0f))
            {
                return;
            }
            Unit target = Find(targetId);
            if (!IsHittableByAbility(unit, target) || Vec2.Distance(unit.Position, target.Position) > YasuoKit.ERange + target.Stats.Radius)
            {
                return;
            }
            long lockedUntil;
            if (unit.SweepLockUntilTick.TryGetValue(target.Id, out lockedUntil) && lockedUntil >= Tick)
            {
                return;
            }

            int rank = unit.AbilityRanks[(int)AbilitySlot.E];
            BeginCastBasic(unit, AbilitySlot.E, 0f, YasuoKit.ECooldown[rank - 1], (float)(int)AbilitySlot.E, target.Id);
            unit.SweepLockUntilTick[target.Id] = Tick + TicksFor(YasuoKit.EPerTargetSeconds[rank - 1]);

            float stackBonus = 1f;
            if (unit.SweepStacks > 0 && unit.SweepStacksUntilTick >= Tick)
            {
                stackBonus = 1f + YasuoKit.EBonusPerStack * unit.SweepStacks;
            }
            float raw = (YasuoKit.EDamage[rank - 1] + YasuoKit.EBonusAdRatio * unit.Stats.BonusAttackDamage) * stackBonus;
            Vec2 direction = AimDirection(unit, target.Position);
            unit.Facing = direction.Angle();
            HitWithAbility(unit, target, raw, DamageType.Magic);
            unit.SweepStacks = Math.Min(YasuoKit.EMaxStacks, unit.SweepStacks + 1);
            unit.SweepStacksUntilTick = Tick + TicksFor(YasuoKit.EStackSeconds);

            Displacement dash = new Displacement();
            dash.From = unit.Position;
            dash.To = ResolveStructureCollision(unit, ClampToMap(unit.Position + direction * YasuoKit.EDashDistance, GetPathingRadius(unit)));
            dash.Duration = YasuoKit.EDashSeconds;
            dash.Purpose = DisplacementPurpose.SweepingBlade;
            dash.SourceId = unit.Id;
            StartDisplacement(unit, dash);
        }

        // ----- R: Trăng Trối -----

        private void CastLastBreath(Unit unit, int targetId)
        {
            if (!CanPay(unit, AbilitySlot.R, 0f))
            {
                return;
            }
            Unit target = Find(targetId);
            if (!IsValidEnemy(unit, target) || target.Kind != UnitKind.Champion || !target.IsAirborne)
            {
                return;
            }
            if (Vec2.Distance(unit.Position, target.Position) > YasuoKit.RRange)
            {
                return;
            }

            int rank = unit.AbilityRanks[(int)AbilitySlot.R];
            BeginCastBasic(unit, AbilitySlot.R, 0f, YasuoKit.RCooldown[rank - 1], (float)(int)AbilitySlot.R, target.Id);

            // Blink beside target while attempting to stay outside enemy Turret range (authentic LoL Last Breath turret avoidance)
            Vec2 direction = AimDirection(unit, target.Position);
            float gap = unit.Stats.Radius + target.Stats.Radius + 10f;
            Vec2 candidateA = ResolveStructureCollision(unit, ClampToMap(target.Position - direction * gap, unit.Stats.Radius));
            Vec2 chosenPos = candidateA;
            foreach (Unit tower in units)
            {
                if (tower.Kind != UnitKind.Tower || !tower.IsAlive || tower.Team == unit.Team)
                {
                    continue;
                }
                if (Vec2.Distance(candidateA, tower.Position) <= tower.Stats.AttackRange)
                {
                    // Place Yasuo on the side of target furthest from the enemy turret
                    Vec2 awayFromTower = (target.Position - tower.Position).Normalized();
                    if (awayFromTower.Length() > 0.5f)
                    {
                        Vec2 safeSpot = ResolveStructureCollision(unit, ClampToMap(target.Position + awayFromTower * gap, unit.Stats.Radius));
                        if (Vec2.Distance(safeSpot, tower.Position) > Vec2.Distance(candidateA, tower.Position))
                        {
                            chosenPos = safeSpot;
                        }
                    }
                    break;
                }
            }
            unit.Position = chosenPos;
            unit.Facing = (target.Position - unit.Position).Angle();
            CancelRecall(unit);
            unit.Displacement = null;
            unit.State = UnitState.Idle;

            float raw = YasuoKit.RDamage[rank - 1] + YasuoKit.RBonusAdRatio * unit.Stats.BonusAttackDamage;
            // Giữ mọi kẻ địch đang bị hất tung quanh mục tiêu tại chỗ (đóng băng quỹ đạo bị đẩy như Lee Sin R) và gây sát thương Trăng Trối lên tất cả.
            List<Unit> around = new List<Unit>(units);
            foreach (Unit other in around)
            {
                if (!IsHittableByAbility(unit, other) || !other.IsAirborne)
                {
                    continue;
                }
                if (other != target && Vec2.Distance(target.Position, other.Position) > YasuoKit.RHoldRadius)
                {
                    continue;
                }
                other.Displacement.From = other.Position;
                other.Displacement.To = other.Position;
                other.Displacement.Purpose = DisplacementPurpose.None;
                other.Displacement.Duration += YasuoKit.RHoldSeconds;
                HitWithAbility(unit, other, raw, DamageType.Physical, true);
            }

            unit.LastBreathArmorPenUntilTick = Tick + TicksFor(YasuoKit.RBonusArmorPenSeconds);
            unit.Flow = YasuoKit.MaxFlow;
            unit.WindStacks = 0;
        }
    }
}
