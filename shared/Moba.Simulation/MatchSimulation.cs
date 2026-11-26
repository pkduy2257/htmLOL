using System;
using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Luật chơi của một trận, chạy theo nhịp cố định. Server là nơi duy nhất chạy bản quyết định.
    /// Mỗi nhịp: ra đợt lính đúng giờ, cộng vàng theo thời gian, áp lệnh người chơi, cập nhật từng đơn vị
    /// (tướng theo lệnh, lính và trụ tự chọn mục tiêu), dọn đơn vị đã chết, rồi kiểm tra điều kiện thắng.
    /// </summary>
    public sealed partial class MatchSimulation
    {
        /// <summary>Lính tự tìm mục tiêu trong bán kính này; trụ dùng AttackRange riêng.</summary>
        public const float AcquisitionRange = 700f;

        /// <summary>Extended structure acquisition range so lane minions always lock onto offset lane turrets (Y = +/-352u) before entering turret fire range.</summary>
        public const float StructureAcquisitionRange = 1050f;

        /// <summary>Lính bỏ mục tiêu khi mục tiêu chạy xa hơn khoảng này.</summary>
        public const float LeashRange = 900f;

        /// <summary>Tầm lan truyền Kêu gọi trợ giúp (Call for Help) chuẩn LMHT: 1000 đơn vị quanh tướng bị tấn công.</summary>
        public const float CallForHelpRange = 1000f;

        public const float CallForHelpSeconds = 2.5f;

        /// <summary>Mốc thời gian bắt đầu kích hoạt cơ chế đẩy đường tự động (Minion Pushing Buff): 03:30 (210 giây).</summary>
        public const float MinionPushingBuffStartSeconds = 210f;

        /// <summary>Mỗi phát trụ bắn liên tiếp vào cùng một tướng tăng thêm 40% sát thương, tối đa 3 lần.</summary>
        public const float TowerRampPerHit = 0.4f;
        public const int TowerRampMaxHits = 3;

        private readonly List<Unit> units = new List<Unit>();
        private readonly Dictionary<int, Unit> unitsById = new Dictionary<int, Unit>();
        private readonly List<SimEvent> events = new List<SimEvent>();
        private readonly List<KeyValuePair<int, PlayerCommand>> pendingCommands = new List<KeyValuePair<int, PlayerCommand>>();
        private readonly List<Unit> removedThisTick = new List<Unit>();
        private readonly MatchRules rules;
        private readonly float tickSeconds;
        private int nextUnitId = 1;
        private int wavesSpawned;
        private float nextWaveAt = LaneEconomy.FirstWaveSeconds;

        public MatchSimulation(MatchRules rules)
        {
            this.rules = rules;
            tickSeconds = 1f / SimulationSettings.TicksPerSecond;
            if (rules.SpawnTowers)
            {
                SpawnLaneStructures(Team.Blue);
                SpawnLaneStructures(Team.Red);
                RefreshStructureInvulnerability();
            }
        }

        public long Tick { get; private set; }

        public float ElapsedSeconds
        {
            get { return Tick * tickSeconds; }
        }

        public IReadOnlyList<Unit> Units
        {
            get { return units; }
        }

        /// <summary>Sự kiện của nhịp vừa chạy; xóa ở đầu mỗi nhịp.</summary>
        public IReadOnlyList<SimEvent> Events
        {
            get { return events; }
        }

        public bool IsFinished
        {
            get { return WinnerTeam != Team.Neutral; }
        }

        public Team WinnerTeam { get; private set; }

        public MatchEndReason EndReason { get; private set; }

        public Unit AddChampion(Team team, ChampionId champion)
        {
            int slotIndex = CountTeamChampions(team);
            Vec2 spawnPos = ChampionSpawnPosition(team, slotIndex);
            Unit unit = CreateUnit(UnitKind.Champion, team, StatsCatalog.ForChampion(champion, 1), spawnPos);
            unit.SpawnSlotIndex = slotIndex;
            unit.Champion = champion;
            unit.Gold = LaneEconomy.StartingGold;
            if (champion != ChampionId.Yasuo)
            {
                // Yasuo không có năng lượng (dùng thanh Nhịp); Lee Sin và Zed có 200 năng lượng.
                unit.MaxEnergy = LeeSinKit.MaxEnergy;
                unit.Energy = LeeSinKit.MaxEnergy;
            }
            unit.WardCharges = LeeSinKit.WardMaxCharges;
            return unit;
        }

        private int CountTeamChampions(Team team)
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].Kind == UnitKind.Champion && units[i].Team == team) count++;
            }
            return count;
        }

        private Vec2 ChampionSpawnPosition(Team team, int slotIndex)
        {
            return rules.SpawnBaseStructures
                ? MapLayout.BaseFountainSpawnSlot(team, slotIndex)
                : MapLayout.FountainOf(team);
        }

        private bool IsUnitInOwnFountain(Unit unit)
        {
            return rules.SpawnBaseStructures
                ? MapLayout.IsInOwnBaseFountain(unit.Team, unit.Position)
                : MapLayout.IsInOwnFountain(unit.Team, unit.Position);
        }

        public Unit Find(int unitId)
        {
            Unit unit;
            if (unitsById.TryGetValue(unitId, out unit))
            {
                return unit;
            }
            return null;
        }

        /// <summary>
        /// Xếp lệnh của người chơi vào hàng chờ; áp dụng ở đầu nhịp kế tiếp theo thứ tự đến.
        /// </summary>
        public void Enqueue(int unitId, PlayerCommand command)
        {
            pendingCommands.Add(new KeyValuePair<int, PlayerCommand>(unitId, command));
        }

        /// <summary>
        /// Kết thúc trận từ bên ngoài luật chơi (đầu hàng, bỏ trận).
        /// </summary>
        public void ForceEnd(Team winner, MatchEndReason reason)
        {
            if (IsFinished)
            {
                return;
            }
            WinnerTeam = winner;
            EndReason = reason;
        }

        public void Step()
        {
            events.Clear();
            if (IsFinished)
            {
                return;
            }
            Tick++;

            SpawnWaveIfDue();
            GrantPassiveGold();

            foreach (KeyValuePair<int, PlayerCommand> pending in pendingCommands)
            {
                Unit unit = Find(pending.Key);
                if (unit != null && unit.Kind == UnitKind.Champion)
                {
                    ApplyCommand(unit, pending.Value);
                }
            }
            pendingCommands.Clear();

            // Phase 1 Input Buffering (180ms window): flush buffered Ability/Flash inputs as soon as unit becomes actionable
            foreach (Unit champ in units)
            {
                if (champ.Kind == UnitKind.Champion && champ.HasBufferedCommand)
                {
                    FlushBufferedCommand(champ);
                }
            }

            UpdateProjectiles();

            // Duyệt trên bản sao vì đơn vị có thể chết giữa chừng; đơn vị chết được dọn sau vòng lặp.
            List<Unit> snapshot = new List<Unit>(units);
            foreach (Unit unit in snapshot)
            {
                if (!unit.IsAlive && unit.Kind != UnitKind.Champion && unit.Kind != UnitKind.Inhibitor)
                {
                    continue;
                }

                UpdateStatuses(unit);

                // Đang bị dời chỗ (lướt, bị đẩy, bị hất tung) thì không làm gì khác trong nhịp này.
                if (unit.IsDisplaced)
                {
                    TickAttackCooldown(unit);
                    UpdateDisplacement(unit);
                    continue;
                }

                if (unit.Kind == UnitKind.Champion)
                {
                    UpdateChampion(unit);
                }
                else if (unit.Kind == UnitKind.Minion)
                {
                    UpdateMinion(unit);
                }
                else if (unit.Kind == UnitKind.Tower)
                {
                    UpdateTower(unit);
                }
                else if (unit.Kind == UnitKind.Inhibitor)
                {
                    UpdateInhibitor(unit);
                }
                else if (unit.Kind == UnitKind.Nexus)
                {
                    // Nexus is a passive objective structure.
                }
                else if (unit.Kind == UnitKind.Dummy)
                {
                    UpdateDummy(unit);
                }
                else if (unit.Kind == UnitKind.Shadow)
                {
                    UpdateShadow(unit);
                }
                else
                {
                    // Mắt và Tường Gió: tồn tại một lúc rồi biến mất.
                    UpdateWard(unit);
                }
            }

            // RVO-style Minion Separation Steering: smoothly separates overlapping minions using PathingRadius so meshes never clip
            ResolveUnitSeparation();

            // Hard Turret/Structure Collision Invariant [STEP-02]: enforce Circle-vs-StaticCircle push-out on all living moving units
            // (including active dashes) at the end of every 30Hz simulation tick so no unit ever penetrates a turret body.
            EnforceHardStructureCollisions();

            foreach (Unit removed in removedThisTick)
            {
                units.Remove(removed);
                unitsById.Remove(removed.Id);
            }
            removedThisTick.Clear();

            CheckCreepScoreWin();
        }

        // ----- Tạo đơn vị -----

        private Unit CreateUnit(UnitKind kind, Team team, UnitStats stats, Vec2 position)
        {
            Unit unit = new Unit();
            unit.Id = nextUnitId;
            nextUnitId++;
            unit.Kind = kind;
            unit.Team = team;
            unit.Stats = stats;
            unit.Position = position;
            unit.Facing = FacingTowardsEnemy(team);
            unit.Health = stats.MaxHealth;
            unit.State = UnitState.Idle;
            units.Add(unit);
            unitsById[unit.Id] = unit;
            return unit;
        }

        private void AddTower(Team team)
        {
            CreateUnit(UnitKind.Tower, team, StatsCatalog.ForTower(), MapLayout.TowerOf(team));
        }

        private void SpawnWaveIfDue()
        {
            if (!rules.SpawnMinions || rules.PracticePauseMinions)
            {
                return;
            }

            if (ElapsedSeconds < nextWaveAt)
            {
                return;
            }

            int cannonPeriod = LaneEconomy.CannonPeriodAt(ElapsedSeconds);
            bool withCannon = cannonPeriod <= 1 || ((wavesSpawned + 1) % cannonPeriod == 0);
            SpawnWave(Team.Blue, withCannon);
            SpawnWave(Team.Red, withCannon);
            wavesSpawned++;
            nextWaveAt += LaneEconomy.WaveIntervalAt(ElapsedSeconds);
            AddEvent(SimEventKind.WaveSpawned, 0, 0, wavesSpawned);
        }

        private void SpawnWave(Team team, bool withCannon)
        {
            Vec2 spawn = MapLayout.MinionSpawnOf(team);
            float back = -1f;
            if (team == Team.Red)
            {
                back = 1f;
            }

            // Cận chiến đi trước, xe pháo/siêu cấp ở giữa, đánh xa đi sau; xếp ba hàng ngang để không chồng lên nhau.
            float[] lanes = new float[] { -90f, 0f, 90f };
            bool spawnSuper = IsEnemyInhibitorDown(team);
            if (spawnSuper)
            {
                SpawnMinion(team, MinionType.Super, new Vec2(spawn.X - back * 120f, 0f));
            }
            foreach (float y in lanes)
            {
                SpawnMinion(team, MinionType.Melee, new Vec2(spawn.X, y));
            }
            if (withCannon && !spawnSuper)
            {
                SpawnMinion(team, MinionType.Cannon, new Vec2(spawn.X + back * 150f, 0f));
            }
            foreach (float y in lanes)
            {
                SpawnMinion(team, MinionType.Caster, new Vec2(spawn.X + back * 300f, y));
            }
        }

        private void SpawnMinion(Team team, MinionType type, Vec2 position)
        {
            Unit minion = CreateUnit(UnitKind.Minion, team, StatsCatalog.ForMinion(type), position);
            minion.MinionType = type;
            ApplyMinionWaveScaling(minion);
        }

        private void GrantPassiveGold()
        {
            if (ElapsedSeconds < LaneEconomy.FirstWaveSeconds)
            {
                return;
            }
            float amount = LaneEconomy.PassiveGoldPerSecond * tickSeconds;
            foreach (Unit unit in units)
            {
                if (unit.Kind == UnitKind.Champion)
                {
                    AddGold(unit, amount);
                }
            }
        }

        // ----- Tướng -----

        private void ApplyCommand(Unit unit, PlayerCommand command)
        {
            if (TryApplyPracticeCommand(unit, command))
            {
                return;
            }

            if (command.Kind == CommandKind.Ping)
            {
                HandlePingCommand(unit, command);
                return;
            }
            if (command.Kind == CommandKind.UndoShop)
            {
                UndoShop(unit);
                return;
            }

            // Nâng kỹ năng được làm cả khi đang chết hoặc đang bị hất tung.
            if (command.Kind == CommandKind.LevelUpAbility)
            {
                LevelUpAbility(unit, command.Slot);
                return;
            }

            // Mua bán làm được cả khi đang chờ hồi sinh; kiểm tra vị trí nằm trong BuyItem và SellItem.
            if (command.Kind == CommandKind.BuyItem)
            {
                BuyItem(unit, (byte)command.TargetId);
                return;
            }
            if (command.Kind == CommandKind.SellItem)
            {
                SellItem(unit, command.TargetId);
                return;
            }
            if (command.Kind == CommandKind.UseItem)
            {
                UseItem(unit, command.TargetId, command.Point);
                return;
            }

            if (!unit.IsAlive)
            {
                return;
            }
            if (unit.IsDisplaced && !CanCommandWhileDisplaced(unit, command))
            {
                // STEP-06B Server Input Buffer (120ms = ~7 ticks @ 60Hz): store early Ability/Flash/Summoner/Attack inputs
                if (command.Kind == CommandKind.Ability
                    || command.Kind == CommandKind.Flash
                    || command.Kind == CommandKind.Ignite
                    || command.Kind == CommandKind.Heal
                    || command.Kind == CommandKind.Attack)
                {
                    BufferCommand(unit, command);
                }
                return;
            }

            if (command.Kind == CommandKind.Ability)
            {
                int slotIdx = (int)command.Slot;
                if (slotIdx >= 0 && slotIdx < 4 && unit.AbilityRanks[slotIdx] > 0
                    && unit.AbilityCooldowns[slotIdx] > 0f && unit.AbilityCooldowns[slotIdx] <= SimulationSettings.InputBufferSeconds + 0.005f)
                {
                    BufferCommand(unit, command);
                    return;
                }
                unit.HasBufferedCommand = false;
                CancelRecall(unit);
                TryCastAbility(unit, command);
                return;
            }
            if (command.Kind == CommandKind.Flash)
            {
                if (HasSpell(unit, SummonerSpell.Flash))
                {
                    if (unit.FlashCooldown > 0f && unit.FlashCooldown <= SimulationSettings.InputBufferSeconds + 0.005f)
                    {
                        BufferCommand(unit, command);
                        return;
                    }
                    unit.HasBufferedCommand = false;
                    CancelRecall(unit);
                    CastFlash(unit, command.Point);
                }
                return;
            }
            if (command.Kind == CommandKind.Ignite)
            {
                if (HasSpell(unit, SummonerSpell.Ignite))
                {
                    if (unit.IgniteCooldown > 0f && unit.IgniteCooldown <= SimulationSettings.InputBufferSeconds + 0.005f)
                    {
                        BufferCommand(unit, command);
                        return;
                    }
                    unit.HasBufferedCommand = false;
                    CastIgnite(unit, command.TargetId);
                }
                return;
            }
            if (command.Kind == CommandKind.Heal)
            {
                if (HasSpell(unit, SummonerSpell.Heal))
                {
                    if (unit.HealCooldown > 0f && unit.HealCooldown <= SimulationSettings.InputBufferSeconds + 0.005f)
                    {
                        BufferCommand(unit, command);
                        return;
                    }
                    unit.HasBufferedCommand = false;
                    CastHeal(unit);
                }
                return;
            }
            if (command.Kind == CommandKind.PlaceWard)
            {
                PlaceWard(unit, command.Point);
                return;
            }

            if (command.Kind == CommandKind.Recall)
            {
                if (unit.State != UnitState.Recalling)
                {
                    unit.OrderKind = CommandKind.Stop;
                    unit.WindupRemaining = 0f;
                    unit.State = UnitState.Recalling;
                    unit.RecallRemaining = MatchRules.RecallDuration;
                    AddEvent(SimEventKind.RecallStarted, unit.Id, 0, 0f);
                }
                return;
            }

            CancelRecall(unit);

            if (command.Kind == CommandKind.Move)
            {
                unit.OrderKind = CommandKind.Move;
                unit.OrderPoint = ClampToMap(command.Point, unit.Stats.Radius);
                unit.WindupRemaining = 0f;
            }
            else if (command.Kind == CommandKind.Attack)
            {
                Unit target = Find(command.TargetId);
                if (!IsValidEnemy(unit, target))
                {
                    return;
                }
                if (unit.OrderKind != CommandKind.Attack || unit.OrderTargetId != target.Id)
                {
                    unit.WindupRemaining = 0f;
                }
                unit.OrderKind = CommandKind.Attack;
                unit.OrderTargetId = target.Id;
            }
            else if (command.Kind == CommandKind.Stop)
            {
                unit.OrderKind = CommandKind.Stop;
                unit.WindupRemaining = 0f;
                unit.State = UnitState.Idle;
            }
        }

        private void UpdateChampion(Unit unit)
        {
            TickAttackCooldown(unit);
            ApplyPracticeZeroCooldowns(unit);

            if (!unit.IsAlive)
            {
                UpdateDead(unit);
                return;
            }

            HealInFountain(unit);
            RefillPotionsInFountain(unit);
            UpdateNaturalHealthRegen(unit);

            if (unit.State == UnitState.Recalling)
            {
                UpdateRecall(unit);
                return;
            }

            if (unit.OrderKind == CommandKind.Move)
            {
                MoveTowards(unit, unit.OrderPoint);
                if (Vec2.Distance(unit.Position, unit.OrderPoint) < 1f)
                {
                    unit.OrderKind = CommandKind.Stop;
                    unit.State = UnitState.Idle;
                }
                return;
            }

            if (unit.OrderKind == CommandKind.Attack)
            {
                UpdateAttack(unit, true);
                return;
            }

            unit.State = UnitState.Idle;
        }

        // ----- Lính -----

        private void UpdateMinion(Unit minion)
        {
            TickAttackCooldown(minion);
            if (!minion.IsAlive)
            {
                return;
            }

            Unit target = ChooseMinionTarget(minion);
            if (target != null)
            {
                if (minion.OrderTargetId != target.Id)
                {
                    minion.WindupRemaining = 0f;
                }
                minion.OrderKind = CommandKind.Attack;
                minion.OrderTargetId = target.Id;
                UpdateAttack(minion, true);
                return;
            }

            minion.OrderKind = CommandKind.Move;
            minion.WindupRemaining = 0f;
            Team enemyTeam = MapLayout.Opponent(minion.Team);
            Vec2 enemyBase = rules.SpawnBaseStructures ? MapLayout.NexusOf(enemyTeam) : MapLayout.FountainOf(enemyTeam);
            MoveTowards(minion, new Vec2(enemyBase.X, minion.Position.Y));
        }

        /// <summary>
        /// Cây ưu tiên 6 bậc chuẩn LMHT cho lính (kiểm tra sau mỗi nhịp đánh, khóa mục tiêu cùng bậc tới khi chết/ra tầm/vào bụi):
        /// 1. Tướng địch đang tấn công tướng đồng minh (Call for Help 1000u - chỉ từ đòn đánh thường & point-and-click)
        /// 2. Lính địch đang tấn công tướng đồng minh
        /// 3. Lính địch đang tấn công lính đồng minh
        /// 4. Trụ địch đang tấn công lính đồng minh
        /// 5. Lính địch gần nhất (sau đó là công trình gần nhất)
        /// 6. Tướng địch gần nhất
        /// </summary>
        private Unit ChooseMinionTarget(Unit minion)
        {
            // Bậc 1: Tướng địch vừa tấn công tướng đồng minh (Call for Help)
            Unit forced = ValidForcedTarget(minion, CallForHelpRange);
            if (forced != null)
            {
                return forced;
            }

            // Quy tắc khóa mục tiêu: giữ nguyên mục tiêu đang đánh nếu vẫn sống, trong tầm đuổi và còn tầm nhìn (chưa vào bụi)
            if (minion.OrderKind == CommandKind.Attack)
            {
                Unit current = Find(minion.OrderTargetId);
                if (IsValidEnemy(minion, current) && Vec2.Distance(minion.Position, current.Position) <= LeashRange)
                {
                    return current;
                }
            }

            // Bậc 2: Lính địch đang tấn công tướng đồng minh
            Unit minionHittingAllyChamp = ClosestEnemyAttackingKind(minion, UnitKind.Minion, UnitKind.Champion, AcquisitionRange);
            if (minionHittingAllyChamp != null)
            {
                return minionHittingAllyChamp;
            }

            // Bậc 3: Lính địch đang tấn công lính đồng minh
            Unit minionHittingAllyMinion = ClosestEnemyAttackingKind(minion, UnitKind.Minion, UnitKind.Minion, AcquisitionRange);
            if (minionHittingAllyMinion != null)
            {
                return minionHittingAllyMinion;
            }

            // Bậc 4: Trụ địch đang tấn công lính đồng minh
            Unit towerHittingAllyMinion = ClosestEnemyAttackingKind(minion, UnitKind.Tower, UnitKind.Minion, StructureAcquisitionRange);
            if (towerHittingAllyMinion != null)
            {
                return towerHittingAllyMinion;
            }

            // Bậc 5: Lính địch gần nhất, rồi công trình đối phương (dùng StructureAcquisitionRange để luôn nhận diện Trụ lệch trục Y = +/-352u)
            Unit closestMinion = ClosestEnemy(minion, UnitKind.Minion, AcquisitionRange);
            if (closestMinion != null)
            {
                return closestMinion;
            }
            Unit tower = ClosestEnemy(minion, UnitKind.Tower, StructureAcquisitionRange);
            if (tower != null)
            {
                return tower;
            }
            Unit inhibitor = ClosestEnemy(minion, UnitKind.Inhibitor, StructureAcquisitionRange);
            if (inhibitor != null)
            {
                return inhibitor;
            }
            Unit nexus = ClosestEnemy(minion, UnitKind.Nexus, StructureAcquisitionRange);
            if (nexus != null)
            {
                return nexus;
            }
            // Bậc 6: Tướng địch gần nhất
            return ClosestEnemy(minion, UnitKind.Champion, AcquisitionRange);
        }

        private Unit ClosestEnemyAttackingKind(Unit self, UnitKind attackerKind, UnitKind victimKind, float range)
        {
            Unit best = null;
            float bestDist = float.MaxValue;
            long recentWindow = TicksFor(2.0f);
            foreach (Unit candidate in units)
            {
                if (candidate.Kind != attackerKind || !IsValidEnemy(self, candidate))
                {
                    continue;
                }
                if (candidate.LastAttackedTargetId == 0 || Tick - candidate.LastAttackedTick > recentWindow)
                {
                    continue;
                }
                Unit victim = Find(candidate.LastAttackedTargetId);
                if (victim == null || !victim.IsAlive || victim.Team != self.Team || victim.Kind != victimKind)
                {
                    continue;
                }
                float d = Vec2.Distance(self.Position, candidate.Position);
                if (d <= range && d < bestDist)
                {
                    best = candidate;
                    bestDist = d;
                }
            }
            return best;
        }

        // ----- Trụ -----

        private void UpdateTower(Unit tower)
        {
            TickAttackCooldown(tower);
            if (!tower.IsAlive)
            {
                return;
            }

            Unit target = ChooseTowerTarget(tower);
            if (target == null)
            {
                tower.OrderKind = CommandKind.Stop;
                tower.WindupRemaining = 0f;
                tower.State = UnitState.Idle;
                return;
            }

            if (tower.OrderTargetId != target.Id)
            {
                tower.WindupRemaining = 0f;
            }
            tower.OrderKind = CommandKind.Attack;
            tower.OrderTargetId = target.Id;
            UpdateAttack(tower, false);
        }

        /// <summary>
        /// Trụ giữ mục tiêu đang bắn khi còn trong tầm; đổi sang tướng gây sự nếu có gọi trợ giúp;
        /// không có mục tiêu thì ưu tiên lính gần nhất trước tướng.
        /// </summary>
        private Unit ChooseTowerTarget(Unit tower)
        {
            Unit forced = ValidForcedTarget(tower, tower.Stats.AttackRange + tower.Stats.Radius);
            if (forced != null && IsInAttackRange(tower, forced))
            {
                return forced;
            }

            Unit current = Find(tower.OrderTargetId);
            if (tower.OrderKind == CommandKind.Attack && IsValidEnemy(tower, current) && IsInAttackRange(tower, current))
            {
                return current;
            }

            Unit minion = ClosestEnemyInAttackRange(tower, UnitKind.Minion);
            if (minion != null)
            {
                return minion;
            }
            return ClosestEnemyInAttackRange(tower, UnitKind.Champion);
        }

        // ----- Đánh thường dùng chung -----

        private void UpdateAttack(Unit unit, bool canMove)
        {
            Unit target = Find(unit.OrderTargetId);
            if (!IsValidEnemy(unit, target))
            {
                unit.OrderKind = CommandKind.Stop;
                unit.WindupRemaining = 0f;
                unit.State = UnitState.Idle;
                return;
            }

            if (unit.IsWindingUp)
            {
                unit.Facing = (target.Position - unit.Position).Angle();
                unit.WindupRemaining -= tickSeconds;
                if (unit.WindupRemaining <= 0f)
                {
                    unit.WindupRemaining = 0f;
                    LandAttack(unit, target);
                }
                return;
            }

            // Minion vs Turret [STEP-02]: minions never stop at turret outer range; they march inside turret range until
            // ||P_minion - P_turret|| <= R_attack_minion + R_gameplay_turret.
            bool inRange = (unit.Kind == UnitKind.Minion && target.Kind == UnitKind.Tower)
                ? Vec2.Distance(unit.Position, target.Position) <= unit.Stats.AttackRange + target.Stats.Radius
                : IsInAttackRange(unit, target);

            if (!inRange)
            {
                if (canMove)
                {
                    Vec2 dest = (unit.Kind == UnitKind.Minion && target.Kind == UnitKind.Tower)
                        ? MinionTowerFanPosition(unit, target)
                        : target.Position;
                    MoveTowards(unit, dest);
                }
                else
                {
                    unit.State = UnitState.Idle;
                }
                return;
            }

            unit.State = UnitState.Attacking;
            unit.Facing = (target.Position - unit.Position).Angle();
            if (unit.AttackCooldown > 0f)
            {
                return;
            }

            float attackInterval = 1f / EffectiveAttackSpeed(unit);
            unit.WindupRemaining = attackInterval * unit.Stats.AttackWindupFraction;
            unit.WindupTargetId = target.Id;
            unit.AttackCooldown = attackInterval;
            AddEvent(SimEventKind.AttackStarted, unit.Id, target.Id, 0f);
        }

        private void LandAttack(Unit attacker, Unit target)
        {
            if (!target.IsAlive || IsAttackBlockedByWindWall(attacker, target))
            {
                return;
            }

            float baseRaw = attacker.Stats.AttackDamage + attacker.Rune.AdaptiveAttackDamage;
            bool isCrit = false;
            if (attacker.Kind == UnitKind.Champion && target.Kind != UnitKind.Ward && !IsStructure(target.Kind))
            {
                isCrit = RollCriticalStrike(attacker);
                if (isCrit)
                {
                    baseRaw = baseRaw * attacker.Stats.CritDamageMultiplier;
                }
            }

            float onHitBonus = attacker.ItemOnHitDamage + ConsumeSpellbladeBonusDamage(attacker);
            if (attacker.ItemPercentCurrentHpOnHit > 0f && target.Kind != UnitKind.Ward && !IsStructure(target.Kind))
            {
                float borkDmg = target.Health * attacker.ItemPercentCurrentHpOnHit;
                if (target.Kind == UnitKind.Minion)
                {
                    borkDmg = Math.Min(60f, borkDmg);
                }
                onHitBonus += borkDmg;
            }

            float rawDamage = baseRaw + onHitBonus;
            if (attacker.Kind == UnitKind.Tower && target.Kind == UnitKind.Champion)
            {
                rawDamage = rawDamage * TowerRampMultiplier(attacker, target);
            }

            float damage = ApplyDamage(attacker, target, rawDamage, DamageType.Physical, isCrit, triggersMinionAggro: true);
            AddEvent(SimEventKind.AttackLanded, attacker.Id, target.Id, damage);
            if (isCrit)
            {
                AddEvent(SimEventKind.CriticalStrike, attacker.Id, target.Id, damage);
            }
            ConsumeFlurry(attacker);
            if (attacker.ItemOnHitHeal > 0f && target.Kind != UnitKind.Ward)
            {
                Heal(attacker, attacker.ItemOnHitHeal);
            }
            if (attacker.Kind == UnitKind.Champion)
            {
                ApplyCleaveSplash(attacker, target);
                TrackEclipseProc(attacker, target);
            }

            if (attacker.Champion == ChampionId.Zed && attacker.Kind == UnitKind.Champion)
            {
                ZedContemptForTheWeak(attacker, target);
            }

            // Ngọc kích hoạt trước khi xử lý chết: ngọc có thể kết liễu mục tiêu (Kill tự gọi trong sát thương ngọc).
            if (attacker.Kind == UnitKind.Champion && target.IsAlive)
            {
                RuneOnAnyAttackHit(attacker, target);
                if (target.Kind == UnitKind.Champion || target.Kind == UnitKind.Dummy)
                {
                    RuneOnChampionHit(attacker, target, false, false, damage);
                }
                else if (target.Kind == UnitKind.Tower)
                {
                    RuneOnTowerAttack(attacker, target);
                }
            }

            if (target.Health <= 0f && target.IsAlive)
            {
                Kill(target, attacker);
            }
        }

        /// <summary>
        /// Gây sát thương sau khi trừ giáp hoặc kháng phép và khiên; người đánh đang hút máu thì hồi máu theo sát thương vật lý.
        /// Mắt chỉ mất 1 máu mỗi lần trúng. Trả về lượng máu mục tiêu thực mất (chưa xử lý chết).
        /// </summary>
        private float ApplyDamage(Unit source, Unit target, float rawDamage, DamageType type, bool isCrit = false, bool triggersMinionAggro = false)
        {
            if (target.IsInvulnerable)
            {
                return 0f;
            }
            RevealAttackerInBrush(source);
            if (source != null)
            {
                source.LastAttackedTargetId = target.Id;
                source.LastAttackedTick = Tick;
            }

            // Authentic League Minion Pushing Buff (active from 03:30 when one team leads in average champion level)
            if (source != null && source.Kind == UnitKind.Minion && target.Kind == UnitKind.Minion && ElapsedSeconds >= MinionPushingBuffStartSeconds)
            {
                float atkBonus, atkFlatRed;
                ComputeMinionPushingBuff(source.Team, target.Team, out atkBonus, out atkFlatRed);
                if (atkBonus > 0f)
                {
                    rawDamage *= (1f + atkBonus);
                }
                float defBonus, defFlatRed;
                ComputeMinionPushingBuff(target.Team, source.Team, out defBonus, out defFlatRed);
                if (defFlatRed > 0f)
                {
                    rawDamage = Math.Max(1f, rawDamage - defFlatRed);
                }
            }

            float damage;
            if (target.Kind == UnitKind.Ward)
            {
                damage = 1f;
            }
            else if (type == DamageType.Physical)
            {
                damage = PhysicalDamage(rawDamage, EffectiveArmorAgainst(source, target, isCrit));
            }
            else if (type == DamageType.Magic)
            {
                float mr = target.Stats.MagicResist + target.Rune.MagicResist;
                if (target.Kind == UnitKind.Tower && target.TurretBulwarkUntilTick >= Tick)
                {
                    mr += target.TurretBulwarkArmor;
                }
                damage = PhysicalDamage(rawDamage, mr);
            }
            else
            {
                damage = rawDamage;
            }
            damage = ApplyTowerBackdoorProtection(target, damage);
            damage = RuneIncomingDamage(source, target, damage);
            ClearShopUndo(source);
            ClearShopUndo(target);

            // Nội tại của Yasuo: chịu sát thương từ tướng địch lúc đầy Nhịp thì nhận lá chắn trước khi tính sát thương.
            if (target.Champion == ChampionId.Yasuo && target.Kind == UnitKind.Champion && source.Kind == UnitKind.Champion)
            {
                YasuoWandererShield(target);
            }

            if (target.Shield > 0f)
            {
                float absorbed = Math.Min(target.Shield, damage);
                target.Shield -= absorbed;
                damage -= absorbed;
            }

            // Patch 26.23 Death Mark stores Pre-Mitigation raw damage (never double-mitigated by Armor)
            if (target.DeathMarkUntilTick >= Tick && source.Id == target.DeathMarkSourceId)
            {
                target.DeathMarkDamage += rawDamage;
            }

            target.LastDamagedTick = Tick;
            target.Health -= damage;
            if (target.Kind == UnitKind.Dummy && target.Health < 1f)
            {
                target.Health = 1f;
            }
            // Authentic League Recall Shield rule: damage 100% absorbed by shields (0 real HP lost) NEVER cancels Recall!
            if (damage > 0.001f)
            {
                CancelRecall(target);
            }
            TryTriggerLifeline(target);
            CheckTurretPlateDestroyed(source, target);
            RuneAfterDamageTaken(source, target);

            float lifesteal = source.ItemLifesteal;
            if (source.LifestealRatio > 0f && source.LifestealUntilTick >= Tick)
            {
                lifesteal += source.LifestealRatio;
            }
            if (type == DamageType.Physical && lifesteal > 0f && target.Kind != UnitKind.Ward)
            {
                Heal(source, damage * lifesteal);
            }
            if (source.ItemOmnivamp > 0f && target.Kind != UnitKind.Ward)
            {
                Heal(source, damage * source.ItemOmnivamp);
            }

            if (source.Kind == UnitKind.Champion && target.Kind == UnitKind.Champion)
            {
                if (type == DamageType.Physical)
                {
                    ApplyItemDebuffs(source, target);
                }
                CallForHelp(target.Team, source, target, triggersMinionAggro);
            }
            return damage;
        }

        /// <summary>
        /// Computes League's automatic Minion Pushing Buff (active after 03:30):
        /// BonusDamage% = (5% + 5% * towerDiff) * clamp(levelDiff, 0, 3)  [max 60%]
        /// FlatDamageReduction = 1 + (towerDiff * clamp(levelDiff, 0, 3))
        /// </summary>
        public void ComputeMinionPushingBuff(Team team, Team opponent, out float bonusDamageRatio, out float flatDamageReduction)
        {
            bonusDamageRatio = 0f;
            flatDamageReduction = 0f;
            float teamAvg = AverageChampionLevel(team);
            float oppAvg = AverageChampionLevel(opponent);
            float levelDiff = Math.Min(3f, teamAvg - oppAvg);
            if (levelDiff <= 0f)
            {
                return;
            }
            int towerDiff = Math.Max(0, StandingLaneTowerCount(team) - StandingLaneTowerCount(opponent));
            bonusDamageRatio = Math.Min(0.60f, (0.05f + 0.05f * towerDiff) * levelDiff);
            flatDamageReduction = 1f + towerDiff * levelDiff;
        }

        private float AverageChampionLevel(Team team)
        {
            int count = 0;
            int sum = 0;
            foreach (Unit u in units)
            {
                if (u.Kind == UnitKind.Champion && u.Team == team)
                {
                    sum += u.Level;
                    count++;
                }
            }
            return count > 0 ? (float)sum / count : 1f;
        }

        private int StandingLaneTowerCount(Team team)
        {
            int count = 0;
            foreach (Unit u in units)
            {
                if (u.Kind == UnitKind.Tower && u.Team == team && u.IsAlive && u.StructureTier <= 3)
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Giáp thật của mục tiêu: tướng bị Xẻ thì giáp giảm theo số tầng còn hiệu lực. Chỉ giảm giáp dương.
        /// </summary>
        private float EffectiveArmor(Unit target)
        {
            float armor = target.Stats.Armor + target.Rune.Armor;
            if (target.ArmorShredStacks > 0 && target.ArmorShredUntilTick >= Tick && armor > 0f)
            {
                armor = armor * (1f - target.ArmorShredPerStack * target.ArmorShredStacks);
            }
            return armor;
        }

        /// <summary>
        /// Tướng đánh trúng tướng bằng sát thương vật lý: gây Vết thương sâu (giảm hồi máu) và Xẻ giáp nếu đang giữ món tương ứng.
        /// Chỉ tác dụng lên tướng, lính không bị.
        /// </summary>
        private void ApplyItemDebuffs(Unit source, Unit target)
        {
            if (source.ItemGrievousRatio > 0f)
            {
                target.GrievousRatio = source.ItemGrievousRatio;
                target.GrievousUntilTick = Tick + TicksFor(source.ItemGrievousSeconds);
            }
            if (source.ItemArmorShredPerStack > 0f)
            {
                int stacks = 1;
                if (target.ArmorShredStacks > 0 && target.ArmorShredUntilTick >= Tick)
                {
                    stacks = Math.Min(source.ItemArmorShredMaxStacks, target.ArmorShredStacks + 1);
                }
                target.ArmorShredStacks = stacks;
                target.ArmorShredPerStack = source.ItemArmorShredPerStack;
                target.ArmorShredUntilTick = Tick + TicksFor(source.ItemArmorShredSeconds);
            }
        }

        private float TowerRampMultiplier(Unit tower, Unit target)
        {
            if (tower.ConsecutiveTargetId == target.Id)
            {
                tower.ConsecutiveHits = Math.Min(tower.ConsecutiveHits + 1, TowerRampMaxHits);
            }
            else
            {
                tower.ConsecutiveTargetId = target.Id;
                tower.ConsecutiveHits = 0;
            }
            return 1f + TowerRampPerHit * tower.ConsecutiveHits;
        }

        /// <summary>
        /// Tướng đánh tướng: trụ luôn bảo vệ tướng đồng minh trước mọi sát thương trong tầm trụ;
        /// lính trong bán kính 1000u chỉ quay sang đánh tướng gây sự nếu đó là đòn đánh thường hoặc kỹ năng chọn mục tiêu (point-and-click),
        /// không bị kích hoạt bởi kỹ năng định hướng (Skillshots) hay diện rộng (AoE) — chuẩn LMHT gốc.
        /// </summary>
        private void CallForHelp(Team victimTeam, Unit aggressor, Unit victim, bool alertMinions)
        {
            long until = Tick + (long)(CallForHelpSeconds * SimulationSettings.TicksPerSecond);
            foreach (Unit ally in units)
            {
                if (ally.Team != victimTeam || !ally.IsAlive)
                {
                    continue;
                }

                bool helps = false;
                if (alertMinions && ally.Kind == UnitKind.Minion && Vec2.Distance(ally.Position, victim.Position) <= CallForHelpRange)
                {
                    helps = true;
                }
                else if (ally.Kind == UnitKind.Tower && IsInAttackRange(ally, aggressor))
                {
                    helps = true;
                }

                if (helps)
                {
                    ally.ForcedTargetId = aggressor.Id;
                    ally.ForcedTargetUntilTick = until;
                }
            }
        }

        /// <summary>
        /// Giảm sát thương vật lý theo giáp: 100 giáp giảm một nửa.
        /// </summary>
        public static float PhysicalDamage(float rawDamage, float armor)
        {
            if (armor >= 0f)
            {
                return rawDamage * 100f / (100f + armor);
            }
            return rawDamage * (2f - 100f / (100f - armor));
        }

        // ----- Chết và phần thưởng -----

        private void Kill(Unit victim, Unit killer)
        {
            if (victim.Kind == UnitKind.Champion && TryTriggerGuardianAngel(victim))
            {
                return;
            }
            victim.Health = 0f;
            victim.State = UnitState.Dead;
            victim.OrderKind = CommandKind.Stop;
            victim.WindupRemaining = 0f;
            victim.RecallRemaining = 0f;
            victim.Displacement = null;
            victim.Shield = 0f;
            victim.BurnUntilTick = 0;
            victim.SlowEndTick = 0;
            victim.ActiveSlows.Clear();
            AddEvent(SimEventKind.Died, victim.Id, killer.Id, 0f);
            RuneOnUnitKilled(killer, victim);

            if (victim.Kind == UnitKind.Ward)
            {
                removedThisTick.Add(victim);
                return;
            }

            if (victim.Kind == UnitKind.Champion)
            {
                victim.Deaths++;
                victim.RespawnRemaining = LaneEconomy.RespawnSeconds(victim.Level);
                if (killer.Kind == UnitKind.Champion)
                {
                    killer.Kills++;
                    RuneOnTakedown(killer, victim);
                    int killGold = ComputeChampionKillBounty(victim, killer);
                    AddGold(killer, killGold);
                    AddEvent(SimEventKind.GoldGained, killer.Id, victim.Id, killGold);
                    AddExperience(killer, LaneEconomy.ChampionKillExperience);
                    if (rules.FirstBloodWins)
                    {
                        Finish(killer.Team, MatchEndReason.FirstBlood);
                    }
                }
                return;
            }

            if (victim.Kind == UnitKind.Inhibitor)
            {
                victim.RespawnRemaining = LaneEconomy.InhibitorRespawnSeconds;
                if (killer.Kind == UnitKind.Champion)
                {
                    AddGold(killer, LaneEconomy.InhibitorKillGold);
                    AddEvent(SimEventKind.GoldGained, killer.Id, victim.Id, LaneEconomy.InhibitorKillGold);
                }
                RefreshStructureInvulnerability();
                return;
            }

            removedThisTick.Add(victim);

            if (victim.Kind == UnitKind.Minion)
            {
                if (killer.Kind == UnitKind.Champion)
                {
                    killer.CreepScore++;
                    int gold = LaneEconomy.MinionGold(victim.MinionType);
                    gold += MinionKillItemGold(killer);
                    AddGold(killer, gold);
                    AddEvent(SimEventKind.GoldGained, killer.Id, victim.Id, gold);
                }
                RuneOnMinionDeath(victim);
                ShareMinionExperience(victim);
                return;
            }

            if (victim.Kind == UnitKind.Tower)
            {
                if (killer.Kind == UnitKind.Champion)
                {
                    AddGold(killer, LaneEconomy.TowerKillGold);
                    AddEvent(SimEventKind.GoldGained, killer.Id, victim.Id, LaneEconomy.TowerKillGold);
                }
                RefreshStructureInvulnerability();
                if (rules.FirstTowerWins)
                {
                    Finish(MapLayout.Opponent(victim.Team), MatchEndReason.FirstTower);
                }
                return;
            }

            if (victim.Kind == UnitKind.Nexus)
            {
                Finish(MapLayout.Opponent(victim.Team), MatchEndReason.NexusDestroyed);
            }
        }

        /// <summary>
        /// Vàng thưởng thêm khi tự tay hạ lính nhờ món như Cull: mỗi lính một ít, đủ số lính tối đa thì nhận thêm một khoản lớn.
        /// Hết số lính thì không còn thưởng.
        /// </summary>
        private static int MinionKillItemGold(Unit killer)
        {
            if (killer.ItemMinionKillGold <= 0 || killer.MinionKillGoldCount >= killer.ItemMinionKillGoldLimit)
            {
                return 0;
            }
            killer.MinionKillGoldCount++;
            int bonus = killer.ItemMinionKillGold;
            if (killer.MinionKillGoldCount >= killer.ItemMinionKillGoldLimit)
            {
                bonus += killer.ItemMinionKillGoldBonus;
            }
            return bonus;
        }

        /// <summary>
        /// Lính chết thì tướng phe kia đứng gần nhận kinh nghiệm, kể cả khi không phải người ăn lính.
        /// </summary>
        private void ShareMinionExperience(Unit minion)
        {
            float experience = LaneEconomy.MinionExperience(minion.MinionType);
            foreach (Unit unit in units)
            {
                if (unit.Kind == UnitKind.Champion && unit.Team != minion.Team && unit.IsAlive
                    && Vec2.Distance(unit.Position, minion.Position) <= LaneEconomy.ExperienceShareRadius)
                {
                    AddExperience(unit, experience);
                }
            }
        }

        private void AddExperience(Unit champion, float amount)
        {
            champion.Experience += amount;
            int newLevel = LaneEconomy.LevelForExperience(champion.Experience);
            while (champion.Level < newLevel && champion.Level < LaneEconomy.MaxLevel)
            {
                // Lên cấp: RecalculateStats cộng phần máu tối đa tăng thêm vào máu hiện tại.
                champion.Level++;
                RecalculateStats(champion);
                AddEvent(SimEventKind.LevelUp, champion.Id, 0, champion.Level);
            }
        }

        private static void AddGold(Unit champion, float amount)
        {
            champion.Gold += amount;
            champion.GoldEarned += amount;
        }

        private void CheckCreepScoreWin()
        {
            if (IsFinished || !rules.CreepScore100Wins)
            {
                return;
            }
            foreach (Unit unit in units)
            {
                if (unit.Kind == UnitKind.Champion && unit.CreepScore >= MatchRules.CreepScoreToWin)
                {
                    Finish(unit.Team, MatchEndReason.CreepScore100);
                    return;
                }
            }
        }

        private void Finish(Team winner, MatchEndReason reason)
        {
            if (IsFinished)
            {
                return;
            }
            WinnerTeam = winner;
            EndReason = reason;
        }

        // ----- Hồi sinh, về nhà, bệ đá -----

        private void TeleportChampionToFountain(Unit unit)
        {
            unit.Position = ChampionSpawnPosition(unit.Team, unit.SpawnSlotIndex);
            unit.Facing = FacingTowardsEnemy(unit.Team);
            unit.Displacement = null;
            unit.HasBufferedCommand = false;
            unit.OrderKind = CommandKind.Stop;
            unit.OrderTargetId = 0;
            unit.State = UnitState.Idle;
            unit.AttackCooldown = 0f;
        }

        private void UpdateDead(Unit unit)
        {
            unit.RespawnRemaining -= tickSeconds;
            if (unit.RespawnRemaining > 0f)
            {
                return;
            }

            unit.RespawnRemaining = 0f;
            unit.Health = unit.Stats.MaxHealth;
            if (unit.Champion == ChampionId.Yasuo)
            {
                unit.Flow = YasuoKit.MaxFlow;
            }
            else if (unit.MaxEnergy > 0f)
            {
                unit.Energy = unit.MaxEnergy;
            }
            TeleportChampionToFountain(unit);
            AddEvent(SimEventKind.Respawned, unit.Id, 0, 0f);
        }

        private void UpdateRecall(Unit unit)
        {
            unit.RecallRemaining -= tickSeconds;
            if (unit.RecallRemaining > 0f)
            {
                return;
            }

            unit.RecallRemaining = 0f;
            TeleportChampionToFountain(unit);
            AddEvent(SimEventKind.RecallCompleted, unit.Id, 0, 0f);
        }

        private void CancelRecall(Unit unit)
        {
            if (unit.State != UnitState.Recalling)
            {
                return;
            }
            unit.State = UnitState.Idle;
            unit.RecallRemaining = 0f;
            AddEvent(SimEventKind.RecallCancelled, unit.Id, 0, 0f);
        }

        private void HealInFountain(Unit unit)
        {
            if (unit.Health >= unit.Stats.MaxHealth || !IsUnitInOwnFountain(unit))
            {
                return;
            }
            float heal = unit.Stats.MaxHealth * MapLayout.FountainHealPercentPerSecond * tickSeconds;
            unit.Health = Math.Min(unit.Stats.MaxHealth, unit.Health + heal);
        }

        // ----- Tiện ích -----

        private void BufferCommand(Unit unit, PlayerCommand command)
        {
            unit.HasBufferedCommand = true;
            unit.BufferedCommand = command;
            unit.BufferedCommandUntilTick = Tick + TicksFor(SimulationSettings.InputBufferSeconds);
        }

        private void FlushBufferedCommand(Unit unit)
        {
            if (!unit.IsAlive || Tick > unit.BufferedCommandUntilTick)
            {
                unit.HasBufferedCommand = false;
                return;
            }
            PlayerCommand buffered = unit.BufferedCommand;
            if (unit.IsDisplaced && !CanCommandWhileDisplaced(unit, buffered))
            {
                return;
            }
            if (buffered.Kind == CommandKind.Ability)
            {
                int slotIdx = (int)buffered.Slot;
                if (slotIdx >= 0 && slotIdx < 4 && unit.AbilityCooldowns[slotIdx] > 0f)
                {
                    return;
                }
                unit.HasBufferedCommand = false;
                CancelRecall(unit);
                TryCastAbility(unit, buffered);
            }
            else if (buffered.Kind == CommandKind.Flash)
            {
                if (unit.FlashCooldown > 0f)
                {
                    return;
                }
                unit.HasBufferedCommand = false;
                CancelRecall(unit);
                CastFlash(unit, buffered.Point);
            }
            else if (buffered.Kind == CommandKind.Ignite)
            {
                if (unit.IgniteCooldown > 0f)
                {
                    return;
                }
                unit.HasBufferedCommand = false;
                CastIgnite(unit, buffered.TargetId);
            }
            else if (buffered.Kind == CommandKind.Heal)
            {
                if (unit.HealCooldown > 0f)
                {
                    return;
                }
                unit.HasBufferedCommand = false;
                CastHeal(unit);
            }
            else if (buffered.Kind == CommandKind.Attack)
            {
                unit.HasBufferedCommand = false;
                CancelRecall(unit);
                unit.OrderKind = CommandKind.Attack;
                unit.OrderTargetId = buffered.TargetId;
            }
        }

        private void TickAttackCooldown(Unit unit)
        {
            if (unit.AttackCooldown > 0f)
            {
                unit.AttackCooldown = Math.Max(0f, unit.AttackCooldown - tickSeconds);
            }
        }

        /// <summary>
        /// Radial Fan-Out AI [STEP-02]: distributes attacking minions across a lane-facing fan arc toward open corridor space
        /// (preventing wall-clamping near offset Y = +/-352u turrets) with tight inner ring for melee/super minions and outer
        /// ring well inside turret range for cannons/casters so 100% of minions march in and attack the turret simultaneously.
        /// </summary>
        private Vec2 MinionTowerFanPosition(Unit minion, Unit tower)
        {
            Vec2 ownBase = rules.SpawnBaseStructures ? MapLayout.NexusOf(minion.Team) : MapLayout.FountainOf(minion.Team);
            Vec2 toLane = (ownBase - tower.Position).Normalized();
            if (toLane.Length() < 0.5f)
            {
                toLane = minion.Team == Team.Blue ? new Vec2(-1f, 0f) : new Vec2(1f, 0f);
            }
            float baseAngle = toLane.Angle();

            // Deterministic fan slot across 7 evenly spaced angles biased toward open mid-lane center (never into +/-500 side wall)
            int slotIndex = (minion.Id * 3 + (int)minion.MinionType) % 7; // 0..6
            float slotT = slotIndex / 6f; // 0..1
            float spreadDeg;
            if (Math.Abs(tower.Position.Y) > 10f)
            {
                // Offset lane turret (Red T1 at Y=-352 -> baseAngle~180 deg; Blue T1 at Y=+352 -> baseAngle~0 deg):
                // subtracting angle in [-10 deg, +74 deg] swings cleanly into the wide lane interior!
                spreadDeg = -(-10f + slotT * 84f);
            }
            else
            {
                spreadDeg = -56f + slotT * 112f;
            }
            float angle = baseAngle + spreadDeg * (float)(Math.PI / 180.0);

            float towerBodyR = GetStructureCollisionRadius(tower);
            float minionBodyR = GetStructureCollisionRadius(minion);
            float minionPathR = GetPathingRadius(minion);
            float maxAttackDist = minion.Stats.AttackRange + tower.Stats.Radius - 12f;
            float minSafeDist = towerBodyR + minionBodyR + 8f;

            float targetDistFromCenter;
            if (minion.MinionType == MinionType.Caster)
            {
                targetDistFromCenter = Math.Min(maxAttackDist, tower.Stats.Radius + 420f);
            }
            else if (minion.MinionType == MinionType.Cannon)
            {
                targetDistFromCenter = Math.Min(maxAttackDist, tower.Stats.Radius + 220f);
            }
            else
            {
                targetDistFromCenter = Math.Min(maxAttackDist, minSafeDist + 32f);
            }
            targetDistFromCenter = Math.Max(minSafeDist, targetDistFromCenter);

            Vec2 slotPos = tower.Position + new Vec2((float)Math.Cos(angle) * targetDistFromCenter, (float)Math.Sin(angle) * targetDistFromCenter);
            return ResolveStructureCollision(minion, ClampToMap(slotPos, minionPathR));
        }

        // Reusable 200x200 Spatial Hash Grid for O(N) 2.5D Soft Separation (zero per-tick Dictionary realloc)
        private const float SpatialGridCellSize = 200f;
        private readonly Dictionary<long, List<int>> spatialGrid = new Dictionary<long, List<int>>(64);
        private readonly List<List<int>> spatialBucketPool = new List<List<int>>(64);

        private void MoveTowards(Unit unit, Vec2 destination)
        {
            float itemSpeedRatio = unit.Stats.MoveSpeedPercent;
            if (unit.YoumuuBuffUntilTick >= Tick)
            {
                itemSpeedRatio += ItemCatalog.YoumuuActiveSpeedRatio;
            }
            // Authentic League MS formula: (Base + Flat) * (1 + Additive%) * Multiplicative(Slow) -> Soft Caps (415: 80%, 490: 50%)
            float rawSpeed = (unit.Stats.MoveSpeed + unit.Rune.MoveSpeedFlat) * (1f + unit.Rune.MoveSpeedRatio + itemSpeedRatio + CurrentHaste(unit)) * (1f - CurrentSlow(unit));
            float speed = StatsCatalog.ApplyMoveSpeedSoftCaps(rawSpeed);
            float pathRadius = unit.Stats.PathingRadius > 0f ? unit.Stats.PathingRadius : unit.Stats.Radius;
            Vec2 next = MapLayout.CornerSlide(unit.Position, destination, speed * tickSeconds, pathRadius, rules.SpawnBaseStructures);
            next = ResolveStructureCollision(unit, next);
            Vec2 delta = next - unit.Position;
            if (delta.Length() > 0.001f)
            {
                unit.Facing = delta.Angle();
            }
            unit.Position = next;
            unit.State = UnitState.Moving;
        }

        /// <summary>
        /// O(N) 2.5D Spatial Hash Grid (200x200u cells, 9-neighbor query) Soft Separation using PathingRadius
        /// and League mass-priority hierarchy: Structures (immovable) > Attacking Champion > Moving Champion >
        /// Attacking Minion > Moving Minion so minion waves fan out cleanly without clumping or minion-blocking.
        /// </summary>
        private void ResolveUnitSeparation()
        {
            const float MaxPushPerTick = 16f;
            int count = units.Count;
            if (count < 2)
            {
                return;
            }

            // Recycle pooled bucket lists (zero GC allocations per tick)
            int usedBuckets = 0;
            spatialGrid.Clear();
            for (int i = 0; i < count; i++)
            {
                Unit u = units[i];
                if (!u.IsAlive || u.IsDisplaced) continue;
                if (u.Kind != UnitKind.Minion && u.Kind != UnitKind.Champion) continue;

                int cx = (int)Math.Floor(u.Position.X / SpatialGridCellSize);
                int cy = (int)Math.Floor(u.Position.Y / SpatialGridCellSize);
                long key = (((long)cx) << 32) ^ (uint)cy;
                List<int> bucket;
                if (!spatialGrid.TryGetValue(key, out bucket))
                {
                    if (usedBuckets < spatialBucketPool.Count)
                    {
                        bucket = spatialBucketPool[usedBuckets];
                        bucket.Clear();
                    }
                    else
                    {
                        bucket = new List<int>(8);
                        spatialBucketPool.Add(bucket);
                    }
                    usedBuckets++;
                    spatialGrid[key] = bucket;
                }
                bucket.Add(i);
            }

            for (int i = 0; i < count; i++)
            {
                Unit a = units[i];
                if (!a.IsAlive || a.IsDisplaced) continue;
                if (a.Kind != UnitKind.Minion && a.Kind != UnitKind.Champion) continue;

                float ra = a.Stats.PathingRadius > 0f ? a.Stats.PathingRadius : a.Stats.Radius;
                float yieldA = SeparationYieldWeight(a);
                int cx = (int)Math.Floor(a.Position.X / SpatialGridCellSize);
                int cy = (int)Math.Floor(a.Position.Y / SpatialGridCellSize);

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        long key = (((long)(cx + dx)) << 32) ^ (uint)(cy + dy);
                        List<int> bucket;
                        if (!spatialGrid.TryGetValue(key, out bucket)) continue;

                        for (int bi = 0; bi < bucket.Count; bi++)
                        {
                            int j = bucket[bi];
                            if (j <= i) continue;
                            Unit b = units[j];
                            if (!b.IsAlive || b.IsDisplaced) continue;
                            // Champions only push minions (let champions smoothly brush past minions without hard-blocking)
                            if (a.Kind == UnitKind.Champion && b.Kind == UnitKind.Champion) continue;

                            float rb = b.Stats.PathingRadius > 0f ? b.Stats.PathingRadius : b.Stats.Radius;
                            float minDist = (ra + rb) * (a.Kind == UnitKind.Minion && b.Kind == UnitKind.Minion ? 1.15f : 1.0f);
                            Vec2 diff = b.Position - a.Position;
                            float distSq = diff.X * diff.X + diff.Y * diff.Y;
                            if (distSq >= minDist * minDist) continue;

                            Vec2 dir;
                            float dist;
                            if (distSq < 0.0001f)
                            {
                                float angle = ((a.Id * 37 + b.Id * 17) % 360) * (float)(Math.PI / 180.0);
                                dir = new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle));
                                dist = 0f;
                            }
                            else
                            {
                                dist = (float)Math.Sqrt(distSq);
                                dir = new Vec2(diff.X / dist, diff.Y / dist);
                            }

                            float yieldB = SeparationYieldWeight(b);
                            float totalYield = yieldA + yieldB;
                            if (totalYield <= 0.0001f) continue;

                            float overlap = Math.Min(MaxPushPerTick, (minDist - dist) * 0.55f);
                            float pushA = overlap * (yieldA / totalYield);
                            float pushB = overlap * (yieldB / totalYield);
                            if (pushA > 0.001f)
                            {
                                a.Position = ResolveStructureCollision(a, ClampToMap(a.Position - dir * pushA, ra));
                            }
                            if (pushB > 0.001f)
                            {
                                b.Position = ResolveStructureCollision(b, ClampToMap(b.Position + dir * pushB, rb));
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Priority mass hierarchy for Soft Separation: lower yield = heavier / higher priority.
        /// Attacking Champion (0.05) > Moving Champion (0.15) > Attacking Minion (0.45) > Moving Minion (1.0).
        /// </summary>
        private static float SeparationYieldWeight(Unit unit)
        {
            if (unit.Kind == UnitKind.Champion)
            {
                return unit.State == UnitState.Attacking ? 0.05f : 0.15f;
            }
            if (unit.Kind == UnitKind.Minion)
            {
                return unit.State == UnitState.Attacking ? 0.45f : 1.0f;
            }
            return 0f;
        }

        /// <summary>Ground-targeted AoE hit check (Center-to-Center): target's center must lie inside aoeRadius.</summary>
        public static bool IsHitCenterToCenter(Vec2 center, float aoeRadius, Unit target)
        {
            return target != null && Vec2.Distance(center, target.Position) <= aoeRadius;
        }

        /// <summary>Auto-attack & targeted ability hit check (Edge-to-Edge using Gameplay Radius).</summary>
        public static bool IsHitEdgeToEdge(Unit a, Unit b, float range)
        {
            return a != null && b != null && EdgeDistance(a, b) <= range;
        }

        /// <summary>Kẻ địch còn sống và chọn được làm mục tiêu: phân thân và Tường Gió không bao giờ bị chọn, công trình đang miễn nhiễm và đơn vị ẩn trong bụi cũng không chọn được.</summary>
        private bool IsValidEnemy(Unit self, Unit other)
        {
            if (other == null || !other.IsAlive || other.Team == self.Team)
            {
                return false;
            }
            if (other.Kind == UnitKind.Shadow || other.Kind == UnitKind.WindWall)
            {
                return false;
            }
            if (other.IsInvulnerable)
            {
                return false;
            }
            if (other.UntargetableUntilTick >= Tick)
            {
                return false;
            }
            return IsVisibleToTeam(other, self.Team);
        }

        private static float EdgeDistance(Unit a, Unit b)
        {
            return Vec2.Distance(a.Position, b.Position) - a.Stats.Radius - b.Stats.Radius;
        }

        private static bool IsInAttackRange(Unit attacker, Unit target)
        {
            return EdgeDistance(attacker, target) <= attacker.Stats.AttackRange;
        }

        private Unit ValidForcedTarget(Unit unit, float range)
        {
            if (unit.ForcedTargetId == 0 || unit.ForcedTargetUntilTick < Tick)
            {
                return null;
            }
            Unit forced = Find(unit.ForcedTargetId);
            if (IsValidEnemy(unit, forced) && Vec2.Distance(unit.Position, forced.Position) <= range)
            {
                return forced;
            }
            return null;
        }

        private Unit ClosestEnemy(Unit self, UnitKind kind, float range)
        {
            Unit best = null;
            float bestDistance = range;
            foreach (Unit other in units)
            {
                if (other.Kind != kind || !IsValidEnemy(self, other))
                {
                    continue;
                }
                float distance = Vec2.Distance(self.Position, other.Position);
                if (distance <= bestDistance)
                {
                    best = other;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private Unit ClosestEnemyInAttackRange(Unit self, UnitKind kind)
        {
            Unit best = null;
            float bestDistance = float.MaxValue;
            foreach (Unit other in units)
            {
                if (other.Kind != kind || !IsValidEnemy(self, other) || !IsInAttackRange(self, other))
                {
                    continue;
                }
                float distance = Vec2.Distance(self.Position, other.Position);
                if (distance < bestDistance)
                {
                    best = other;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private void AddEvent(SimEventKind kind, int sourceId, int targetId, float amount)
        {
            SimEvent simEvent = new SimEvent();
            simEvent.Kind = kind;
            simEvent.SourceId = sourceId;
            simEvent.TargetId = targetId;
            simEvent.Amount = amount;
            events.Add(simEvent);
        }

        private static float FacingTowardsEnemy(Team team)
        {
            if (team == Team.Red)
            {
                return (float)Math.PI;
            }
            return 0f;
        }
    }
}
