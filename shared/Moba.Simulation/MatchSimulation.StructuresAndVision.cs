using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Mid-lane structure progression (T1 -> T2 -> T3 -> Inhibitor -> 2 Nexus Turrets -> Nexus),
    /// structure collision resolution, brush stealth / fog-of-war visibility, and Practice Tool sandbox commands.
    /// </summary>
    public sealed partial class MatchSimulation
    {
        public const float BrushRevealOnAttackSeconds = 4.5f;
        public const float WardBrushDetectRadius = 450f;
        public const float DummyRegenDelaySeconds = 3f;
        public const float DummyRegenPerSecond = 2500f;
        public const int PracticeGoldGrant = 1000;
        public const int MaxPracticeDummies = 4;

        public static bool IsStructure(UnitKind kind)
        {
            return kind == UnitKind.Tower || kind == UnitKind.Inhibitor || kind == UnitKind.Nexus;
        }

        private Vec2 ClampToMap(Vec2 point, float radius)
        {
            return MapLayout.Clamp(point, radius, rules.SpawnBaseStructures);
        }

        // ----- Structure Chain & Sequential Invulnerability -----

        private void SpawnLaneStructures(Team team)
        {
            bool blue = team == Team.Blue;
            const float Deg2Rad = (float)(Math.PI / 180.0);

            Unit t1 = CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(1), MapLayout.TowerOf(team));
            t1.StructureTier = 1;
            t1.Facing = blue ? 0.03f : (float)Math.PI + 0.05f;
            InitTurretPlating(t1);

            if (!rules.SpawnBaseStructures)
            {
                return;
            }

            Unit t2 = CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(2), MapLayout.MidTowerT2Of(team));
            t2.StructureTier = 2;
            t2.Facing = blue ? -4f * Deg2Rad : (float)Math.PI;

            Unit t3 = CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(3), MapLayout.MidTowerT3Of(team));
            t3.StructureTier = 3;
            t3.Facing = blue ? 0f : (float)Math.PI;

            Unit inhib = CreateUnit(UnitKind.Inhibitor, team, StatsCatalog.ForInhibitor(), MapLayout.MidInhibitorOf(team));
            inhib.StructureTier = 4;
            inhib.Facing = blue ? 0f : (float)Math.PI;

            // Authentic angled Nexus twin turrets guarding the Nexus symmetrically (matching Riot Map11 +30/+60 & -119/-149 deg)
            Unit nexTop = CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(5), MapLayout.NexusTurretTopOf(team));
            nexTop.StructureTier = 5;
            nexTop.Facing = blue ? 15f * Deg2Rad : ((float)Math.PI - 16f * Deg2Rad);

            Unit nexBot = CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(5), MapLayout.NexusTurretBotOf(team));
            nexBot.StructureTier = 5;
            nexBot.Facing = blue ? -15f * Deg2Rad : ((float)Math.PI + 14f * Deg2Rad);

            Unit nexus = CreateUnit(UnitKind.Nexus, team, StatsCatalog.ForNexus(), MapLayout.NexusOf(team));
            nexus.StructureTier = 6;
            nexus.Facing = blue ? 0f : (float)Math.PI;
        }

        private void RefreshStructureInvulnerability()
        {
            RefreshTeamStructureInvulnerability(Team.Blue);
            RefreshTeamStructureInvulnerability(Team.Red);
        }

        private void RefreshTeamStructureInvulnerability(Team team)
        {
            bool t1Alive = HasLivingStructureTier(team, 1);
            bool t2Alive = HasLivingStructureTier(team, 2);
            bool t3Alive = HasLivingStructureTier(team, 3);
            bool inhibAlive = HasLivingStructureTier(team, 4);
            bool nexusTurretAlive = HasLivingStructureTier(team, 5);

            foreach (Unit unit in units)
            {
                if (unit.Team != team || !IsStructure(unit.Kind))
                {
                    continue;
                }
                switch (unit.StructureTier)
                {
                    case 1:
                        unit.IsInvulnerable = false;
                        break;
                    case 2:
                        unit.IsInvulnerable = t1Alive;
                        break;
                    case 3:
                        unit.IsInvulnerable = t1Alive || t2Alive;
                        break;
                    case 4:
                        unit.IsInvulnerable = t1Alive || t2Alive || t3Alive;
                        break;
                    case 5:
                        unit.IsInvulnerable = t1Alive || t2Alive || t3Alive || inhibAlive;
                        break;
                    case 6:
                        unit.IsInvulnerable = t1Alive || t2Alive || t3Alive || inhibAlive || nexusTurretAlive;
                        break;
                    default:
                        unit.IsInvulnerable = false;
                        break;
                }
            }
        }

        private bool HasLivingStructureTier(Team team, byte tier)
        {
            foreach (Unit unit in units)
            {
                if (unit.Team == team && IsStructure(unit.Kind) && unit.StructureTier == tier && unit.IsAlive)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Returns true when the opposing team's mid Inhibitor exists and is currently destroyed.</summary>
        private bool IsEnemyInhibitorDown(Team team)
        {
            Team enemy = MapLayout.Opponent(team);
            foreach (Unit unit in units)
            {
                if (unit.Team == enemy && unit.Kind == UnitKind.Inhibitor)
                {
                    return !unit.IsAlive;
                }
            }
            return false;
        }

        private void UpdateInhibitor(Unit inhibitor)
        {
            if (inhibitor.IsAlive)
            {
                return;
            }
            inhibitor.RespawnRemaining -= tickSeconds;
            if (inhibitor.RespawnRemaining > 0f)
            {
                return;
            }
            inhibitor.RespawnRemaining = 0f;
            inhibitor.Health = inhibitor.Stats.MaxHealth;
            inhibitor.State = UnitState.Idle;
            AddEvent(SimEventKind.Respawned, inhibitor.Id, 0, 0f);
            RefreshStructureInvulnerability();
        }

        // ----- Structure Collision -----

        public const float StructureCollisionEpsilon = 0.5f;

        private static float GetPathingRadius(Unit unit)
        {
            return unit.Stats.PathingRadius > 0f ? unit.Stats.PathingRadius : unit.Stats.Radius;
        }

        private Vec2 DefaultFallbackOutDir(Unit mover, Unit structure)
        {
            Vec2 fountain = rules.SpawnBaseStructures
                ? MapLayout.BaseFountainOf(mover.Team)
                : MapLayout.FountainOf(mover.Team);
            Vec2 towardFountain = fountain - structure.Position;
            float len = towardFountain.Length();
            if (len > 1e-4f)
            {
                return towardFountain * (1f / len);
            }
            return mover.Team == Team.Blue ? new Vec2(-1f, 0f) : new Vec2(1f, 0f);
        }

        private static float GetStructureCollisionRadius(Unit unit)
        {
            return Math.Max(unit.Stats.Radius, GetPathingRadius(unit));
        }

        /// <summary>
        /// Hard Circle-vs-StaticCircle collision resolution [STEP-02]: pushes a moving unit cleanly outside
        /// rMin + epsilon (max(Gameplay, Pathing) unit + structure + 0.5u, strictly >= R_path_unit + R_path_structure + 0.5u)
        /// of any living structure (Tower, Inhibitor, Nexus) with NaN-safe degenerate fallback toward the unit's own Fountain.
        /// </summary>
        private Vec2 ResolveStructureCollision(Unit mover, Vec2 candidate)
        {
            if (IsStructure(mover.Kind) || mover.Kind == UnitKind.Ward || mover.Kind == UnitKind.Shadow || mover.Kind == UnitKind.WindWall)
            {
                return candidate;
            }

            float moverBodyR = GetStructureCollisionRadius(mover);
            float moverPathR = GetPathingRadius(mover);
            Vec2 resolved = candidate;
            for (int pass = 0; pass < 3; pass++)
            {
                bool adjusted = false;
                foreach (Unit other in units)
                {
                    if (!other.IsAlive || !IsStructure(other.Kind))
                    {
                        continue;
                    }
                    float minDistance = moverBodyR + GetStructureCollisionRadius(other);
                    Vec2 offset = resolved - other.Position;
                    float distSq = offset.X * offset.X + offset.Y * offset.Y;
                    if (distSq < minDistance * minDistance)
                    {
                        Vec2 dir;
                        if (distSq > 1e-8f)
                        {
                            float dist = (float)Math.Sqrt(distSq);
                            dir = new Vec2(offset.X / dist, offset.Y / dist);
                        }
                        else
                        {
                            Vec2 fromPrev = mover.Position - other.Position;
                            float prevLen = fromPrev.Length();
                            dir = prevLen > 1e-4f ? fromPrev * (1f / prevLen) : DefaultFallbackOutDir(mover, other);
                        }
                        resolved = other.Position + dir * (minDistance + StructureCollisionEpsilon);
                        adjusted = true;
                    }
                }
                if (!adjusted)
                {
                    break;
                }
            }
            return ClampToMap(resolved, moverPathR);
        }

        /// <summary>
        /// End-of-tick hard structure collision sweep [STEP-02]: guarantees that every living Champion and Minion
        /// (including units mid-dash or right after dash/separation) satisfies ||P_unit - P_turret|| >= R_path_unit + R_path_turret.
        /// </summary>
        private void EnforceHardStructureCollisions()
        {
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                if (!u.IsAlive)
                {
                    continue;
                }
                if (u.Kind != UnitKind.Champion && u.Kind != UnitKind.Minion)
                {
                    continue;
                }
                Vec2 resolved = ResolveStructureCollision(u, u.Position);
                u.Position = resolved;
            }
        }

        // ----- Brush Stealth & Team Vision (Fog of War) -----

        /// <summary>
        /// Returns true if <paramref name="target"/> is currently visible to <paramref name="viewerTeam"/>.
        /// Units standing inside a river brush are hidden from the opposing team unless an enemy champion/minion
        /// shares the same brush, an enemy ward grants vision nearby, or the target recently attacked/dealt damage.
        /// </summary>
        public bool IsVisibleToTeam(Unit target, Team viewerTeam)
        {
            if (target == null)
            {
                return false;
            }
            if (target.Team == viewerTeam || viewerTeam == Team.Neutral)
            {
                return true;
            }
            if (IsStructure(target.Kind) || target.Kind == UnitKind.Dummy || target.Kind == UnitKind.WindWall)
            {
                return true;
            }
            if (!target.IsAlive)
            {
                return true;
            }

            int brush = MapLayout.BrushIndexAt(target.Position);
            if (brush == 0)
            {
                return true;
            }

            if (target.RevealedUntilTick >= Tick || target.TrueSightUntilTick >= Tick)
            {
                return true;
            }

            foreach (Unit observer in units)
            {
                if (observer.Team != viewerTeam || !observer.IsAlive)
                {
                    continue;
                }
                if (observer.Kind == UnitKind.Champion || observer.Kind == UnitKind.Minion || observer.Kind == UnitKind.Shadow)
                {
                    if (MapLayout.BrushIndexAt(observer.Position) == brush)
                    {
                        return true;
                    }
                }
                else if (observer.Kind == UnitKind.Ward)
                {
                    float detectRadius = observer.IsControlWard ? ItemCatalog.ControlWardRadius : WardBrushDetectRadius;
                    if (MapLayout.BrushIndexAt(observer.Position) == brush
                        || Vec2.Distance(observer.Position, target.Position) <= detectRadius)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Returns true if a world point (e.g. a flying enemy projectile) is visible to <paramref name="viewerTeam"/>
        /// under the same river-brush Fog-of-War rules used for units [STEP-06B].
        /// </summary>
        public bool IsPointVisibleToTeam(Vec2 point, Team viewerTeam)
        {
            if (viewerTeam == Team.Neutral)
            {
                return true;
            }
            int brush = MapLayout.BrushIndexAt(point);
            if (brush == 0)
            {
                return true;
            }
            for (int i = 0; i < units.Count; i++)
            {
                Unit observer = units[i];
                if (observer.Team != viewerTeam || !observer.IsAlive)
                {
                    continue;
                }
                if (observer.Kind == UnitKind.Champion || observer.Kind == UnitKind.Minion || observer.Kind == UnitKind.Shadow)
                {
                    if (MapLayout.BrushIndexAt(observer.Position) == brush)
                    {
                        return true;
                    }
                }
                else if (observer.Kind == UnitKind.Ward)
                {
                    float detectRadius = observer.IsControlWard ? ItemCatalog.ControlWardRadius : WardBrushDetectRadius;
                    if (MapLayout.BrushIndexAt(observer.Position) == brush
                        || Vec2.Distance(observer.Position, point) <= detectRadius)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void RevealAttackerInBrush(Unit attacker)
        {
            if (attacker != null && MapLayout.BrushIndexAt(attacker.Position) > 0)
            {
                attacker.RevealedUntilTick = Tick + TicksFor(BrushRevealOnAttackSeconds);
            }
        }

        // ----- Practice Tool Sandbox & Target Dummy -----

        public Unit SpawnDummy(Team enemyOfTeam, Vec2 position)
        {
            Vec2 clamped = ResolveStructureCollisionForPoint(ClampToMap(position, 65f), 65f);
            // Enforce maximum 4 Target Dummies: relocate oldest dummy if already at limit
            Unit oldest = null;
            int dummyCount = 0;
            foreach (Unit u in units)
            {
                if (u.Kind == UnitKind.Dummy)
                {
                    dummyCount++;
                    if (oldest == null || u.Id < oldest.Id)
                    {
                        oldest = u;
                    }
                }
            }
            if (dummyCount >= MaxPracticeDummies && oldest != null)
            {
                oldest.Position = clamped;
                oldest.Health = oldest.Stats.MaxHealth;
                return oldest;
            }
            Unit dummy = CreateUnit(UnitKind.Dummy, MapLayout.Opponent(enemyOfTeam), StatsCatalog.ForDummy(), clamped);
            return dummy;
        }

        private Vec2 ResolveStructureCollisionForPoint(Vec2 point, float radius)
        {
            Vec2 resolved = point;
            foreach (Unit other in units)
            {
                if (!other.IsAlive || !IsStructure(other.Kind))
                {
                    continue;
                }
                float minDistance = radius + other.Stats.Radius;
                Vec2 offset = resolved - other.Position;
                float dist = offset.Length();
                if (dist < minDistance)
                {
                    Vec2 dir = dist > 0.001f ? offset * (1f / dist) : new Vec2(0f, 1f);
                    resolved = other.Position + dir * minDistance;
                }
            }
            return ClampToMap(resolved, radius);
        }

        private void UpdateDummy(Unit dummy)
        {
            if (!dummy.IsAlive)
            {
                dummy.Health = dummy.Stats.MaxHealth;
                dummy.State = UnitState.Idle;
                return;
            }
            long delayTicks = TicksFor(DummyRegenDelaySeconds);
            if (dummy.Health < dummy.Stats.MaxHealth && Tick - dummy.LastDamagedTick >= delayTicks)
            {
                dummy.Health = Math.Min(dummy.Stats.MaxHealth, dummy.Health + DummyRegenPerSecond * tickSeconds);
            }
        }

        private bool TryApplyPracticeCommand(Unit unit, PlayerCommand command)
        {
            if (command.Kind != CommandKind.PracticeAddGold
                && command.Kind != CommandKind.PracticeLevelUp
                && command.Kind != CommandKind.PracticeToggleZeroCooldowns
                && command.Kind != CommandKind.PracticeSpawnDummy
                && command.Kind != CommandKind.PracticeSpawnWave
                && command.Kind != CommandKind.PracticeToggleAutoRefresh
                && command.Kind != CommandKind.PracticeTeleport
                && command.Kind != CommandKind.PracticeBuffDummies
                && command.Kind != CommandKind.PracticeClearDummies
                && command.Kind != CommandKind.PracticeToggleMinions
                && command.Kind != CommandKind.PracticeFastForward30s
                && command.Kind != CommandKind.PracticeResetMatch)
            {
                return false;
            }

            if (!rules.PracticeMode)
            {
                return true;
            }

            if (command.Kind == CommandKind.PracticeAddGold)
            {
                AddGold(unit, PracticeGoldGrant);
                AddEvent(SimEventKind.GoldGained, unit.Id, 0, PracticeGoldGrant);
            }
            else if (command.Kind == CommandKind.PracticeLevelUp)
            {
                if (unit.Level < LaneEconomy.MaxLevel)
                {
                    float needed = LaneEconomy.ExperienceForNextLevel(unit.Level) - unit.Experience + 1f;
                    AddExperience(unit, Math.Max(1f, needed));
                }
            }
            else if (command.Kind == CommandKind.PracticeToggleZeroCooldowns)
            {
                rules.ZeroCooldowns = !rules.ZeroCooldowns;
                RefreshChampionResources(unit);
            }
            else if (command.Kind == CommandKind.PracticeToggleAutoRefresh)
            {
                rules.PracticeAutoRefresh = !rules.PracticeAutoRefresh;
                RefreshChampionResources(unit);
            }
            else if (command.Kind == CommandKind.PracticeTeleport)
            {
                Vec2 dest = ResolveStructureCollision(unit, ClampToMap(command.Point, unit.Stats.Radius));
                unit.Displacement = null;
                unit.OrderKind = CommandKind.Stop;
                unit.State = UnitState.Idle;
                unit.Position = dest;
                AddEvent(SimEventKind.Flashed, unit.Id, 0, 0f);
            }
            else if (command.Kind == CommandKind.PracticeSpawnDummy)
            {
                Vec2 targetPos = command.Point.Length() > 1f
                    ? command.Point
                    : new Vec2(MapLayout.Length * 0.5f, 0f);
                SpawnDummy(unit.Team, targetPos);
            }
            else if (command.Kind == CommandKind.PracticeBuffDummies)
            {
                foreach (Unit u in units)
                {
                    if (u.Kind == UnitKind.Dummy)
                    {
                        u.Stats.Armor += 10f;
                        u.Stats.MagicResist += 10f;
                    }
                }
            }
            else if (command.Kind == CommandKind.PracticeClearDummies)
            {
                for (int i = units.Count - 1; i >= 0; i--)
                {
                    if (units[i].Kind == UnitKind.Dummy)
                    {
                        removedThisTick.Add(units[i]);
                    }
                }
            }
            else if (command.Kind == CommandKind.PracticeToggleMinions)
            {
                rules.PracticePauseMinions = !rules.PracticePauseMinions;
            }
            else if (command.Kind == CommandKind.PracticeFastForward30s)
            {
                Tick += TicksFor(30f);
                foreach (Unit u in units)
                {
                    if (u.Kind == UnitKind.Champion)
                    {
                        AddGold(u, LaneEconomy.PassiveGoldPerSecond * 30f);
                    }
                }
            }
            else if (command.Kind == CommandKind.PracticeResetMatch)
            {
                ResetPracticeMatchState();
            }
            else if (command.Kind == CommandKind.PracticeSpawnWave)
            {
                bool withCannon = (wavesSpawned + 1) % LaneEconomy.CannonEveryWaves == 0;
                SpawnWave(Team.Blue, withCannon);
                SpawnWave(Team.Red, withCannon);
                wavesSpawned++;
                AddEvent(SimEventKind.WaveSpawned, 0, 0, wavesSpawned);
            }
            return true;
        }

        /// <summary>Resets all minions, dummies, wards, projectiles, structures, champion stats, and match clock to 00:00 cleanly without leaking entities.</summary>
        private void ResetPracticeMatchState()
        {
            Tick = 0;
            wavesSpawned = 0;
            nextWaveAt = LaneEconomy.FirstWaveSeconds;
            firstBloodAwarded = false;
            WinnerTeam = Team.Neutral;
            EndReason = MatchEndReason.None;
            projectiles.Clear();

            for (int i = units.Count - 1; i >= 0; i--)
            {
                Unit u = units[i];
                if (u.Kind == UnitKind.Minion || u.Kind == UnitKind.Dummy || u.Kind == UnitKind.Ward
                    || u.Kind == UnitKind.Shadow || u.Kind == UnitKind.WindWall)
                {
                    unitsById.Remove(u.Id);
                    units.RemoveAt(i);
                }
                else if (IsStructure(u.Kind))
                {
                    u.Health = u.Stats.MaxHealth;
                    u.State = UnitState.Idle;
                    u.RespawnRemaining = 0f;
                    u.TurretBulwarkArmor = 0f;
                    u.TurretBulwarkUntilTick = 0;
                    if (u.Kind == UnitKind.Tower && u.StructureTier == 1)
                    {
                        InitTurretPlating(u);
                    }
                }
                else if (u.Kind == UnitKind.Champion)
                {
                    u.Level = 1;
                    u.Experience = 0f;
                    u.Gold = LaneEconomy.StartingGold;
                    u.GoldEarned = LaneEconomy.StartingGold;
                    u.Kills = 0;
                    u.Deaths = 0;
                    u.CreepScore = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        u.AbilityRanks[s] = 0;
                        u.AbilityCooldowns[s] = 0f;
                        u.RecastUntilTick[s] = 0;
                    }
                    for (int s = 0; s < ItemCatalog.InventorySlots; s++)
                    {
                        u.Inventory[s] = 0;
                        u.InventoryCounts[s] = 0;
                    }
                    u.ShopUndoHistory.Clear();
                    u.SweepLockUntilTick.Clear();
                    u.PassiveLockUntilTick.Clear();
                    u.ActiveSlows.Clear();
                    u.Displacement = null;
                    u.HasBufferedCommand = false;
                    u.WindStacks = 0;
                    u.SweepStacks = 0;
                    u.Flow = 0f;
                    u.Shield = 0f;
                    TeleportChampionToFountain(u);
                    RecalculateStats(u);
                    RefreshChampionResources(u);
                }
            }
            RefreshStructureInvulnerability();
        }

        private void RefreshChampionResources(Unit unit)
        {
            for (int slot = 0; slot < 4; slot++)
            {
                unit.AbilityCooldowns[slot] = 0f;
            }
            unit.FlashCooldown = 0f;
            unit.IgniteCooldown = 0f;
            unit.HealCooldown = 0f;
            unit.WardCharges = LeeSinKit.WardMaxCharges;
            unit.WardRecharge = 0f;
            if (unit.MaxEnergy > 0f)
            {
                unit.Energy = unit.MaxEnergy;
            }
            if (unit.Champion == ChampionId.Yasuo)
            {
                unit.Flow = YasuoKit.MaxFlow;
            }
            unit.Health = unit.Stats.MaxHealth;
        }

        private void ApplyPracticeZeroCooldowns(Unit unit)
        {
            if (!rules.PracticeMode || unit.Kind != UnitKind.Champion || !unit.IsAlive)
            {
                return;
            }
            if (rules.PracticeAutoRefresh)
            {
                unit.Health = unit.Stats.MaxHealth;
                if (unit.MaxEnergy > 0f) unit.Energy = unit.MaxEnergy;
                if (unit.Champion == ChampionId.Yasuo) unit.Flow = YasuoKit.MaxFlow;
            }
            if (!rules.ZeroCooldowns)
            {
                return;
            }
            for (int slot = 0; slot < 4; slot++)
            {
                if (unit.AbilityCooldowns[slot] > 0.35f)
                {
                    unit.AbilityCooldowns[slot] = 0.35f;
                }
            }
            unit.FlashCooldown = 0f;
            unit.IgniteCooldown = 0f;
            unit.HealCooldown = 0f;
            if (unit.MaxEnergy > 0f)
            {
                unit.Energy = unit.MaxEnergy;
            }
        }
    }
}
