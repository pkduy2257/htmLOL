using Moba.Protocol;
using Moba.Server.History;
using Moba.Server.Realtime;
using Moba.Server.Rooms;
using Moba.Simulation;

namespace Moba.Server.Matches;

/// <summary>
/// Giữ các trận đang chạy. Mở trận khi phòng hết đếm ngược, nhận lệnh của người chơi, chạy một nhịp cho mọi trận
/// và gửi trạng thái xuống client. Trận kết thúc thì báo kết quả và trả phòng về trạng thái chờ đấu lại.
/// </summary>
public sealed class MatchService(
    ConnectionHub hub,
    RoomService roomService,
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider time,
    ILogger<MatchService> logger)
{
    public const int DefaultDisconnectGraceSeconds = 60;

    /// <summary>
    /// Rớt mạng giữa trận được giữ chỗ chừng này giây; quá hạn mà chưa kết nối lại thì xử thua.
    /// Đọc từ Match:DisconnectGraceSeconds để test đặt ngắn lại.
    /// </summary>
    private readonly TimeSpan disconnectGrace = TimeSpan.FromSeconds(
        configuration.GetValue("Match:DisconnectGraceSeconds", DefaultDisconnectGraceSeconds));

    private readonly object gate = new object();
    private readonly Dictionary<Guid, MatchSession> sessionsByUser = new Dictionary<Guid, MatchSession>();
    private readonly List<MatchSession> sessions = new List<MatchSession>();

    public int RunningCount
    {
        get
        {
            lock (gate)
            {
                return sessions.Count;
            }
        }
    }

    public MatchSession Start(MatchStartRequest request)
    {
        MatchRules rules = new MatchRules
        {
            FirstBloodWins = request.WinConditions.FirstBlood,
            CreepScore100Wins = request.WinConditions.CreepScore100,
            FirstTowerWins = request.WinConditions.FirstTower,
            SpawnBaseStructures = true,
            EnableAdvancedEconomy = true,
            PracticeMode = request.IsPracticeMode
        };
        MatchSession session = new MatchSession
        {
            RoomCode = request.RoomCode,
            Rules = rules,
            IsBotMatch = request.IsBotMatch,
            IsPracticeMode = request.IsPracticeMode,
            Simulation = new MatchSimulation(rules),
            StartedAt = time.GetUtcNow()
        };

        foreach (MatchStartPlayer player in request.Players)
        {
            Unit unit = session.Simulation.AddChampion(player.Team, player.Champion);
            session.Simulation.SetSummonerSpells(unit, player.SpellD, player.SpellF);
            if (player.Runes != null)
            {
                session.Simulation.ApplyRunePage(unit, player.Runes);
            }
            MatchParticipant participant = new MatchParticipant
            {
                UserId = player.UserId,
                UserName = player.UserName,
                UnitId = unit.Id,
                Team = player.Team
            };
            if (player.Runes != null)
            {
                participant.PrimaryTree = player.Runes.PrimaryTree;
                participant.SecondaryTree = player.Runes.SecondaryTree;
                participant.Keystone = player.Runes.Runes[0];
            }
            if (player.IsBot)
            {
                session.Bots.Add(new BotController(unit.Id));
            }
            else
            {
                session.ParticipantsByUser[player.UserId] = participant;
            }
            session.ParticipantsByUnit[unit.Id] = participant;
        }

        if (request.IsPracticeMode)
        {
            session.Simulation.SpawnDummy(Team.Blue, new Vec2(MapLayout.Length * 0.5f, 0f));
        }

        lock (gate)
        {
            sessions.Add(session);
            foreach (Guid userId in session.ParticipantsByUser.Keys)
            {
                sessionsByUser[userId] = session;
            }
        }

        foreach (MatchParticipant participant in session.ParticipantsByUser.Values)
        {
            hub.SendTo(new List<Guid> { participant.UserId }, BuildStartedMessage(session, participant));
        }
        logger.LogInformation("Mở trận {MatchId} cho phòng {RoomCode}.", session.MatchId, session.RoomCode);
        return session;
    }

    /// <summary>
    /// Gửi lại thông tin trận cho người chơi vừa kết nối lại giữa trận. Không ở trận nào thì không làm gì.
    /// </summary>
    public void ResendStarted(Guid userId)
    {
        MatchSession? session = FindByUser(userId);
        if (session == null)
        {
            return;
        }
        MatchParticipant participant = session.ParticipantsByUser[userId];
        hub.SendTo(new List<Guid> { userId }, BuildStartedMessage(session, participant));
    }

    /// <summary>
    /// Nhận lệnh của người chơi. Lệnh sai loại, tọa độ ngoài phạm vi hợp lý, hoặc người không ở trận nào thì bỏ qua.
    /// </summary>
    public void Enqueue(Guid userId, CommandMessage message)
    {
        MatchSession? session = FindByUser(userId);
        if (session == null)
        {
            return;
        }
        if (!Enum.IsDefined(typeof(CommandKind), message.Kind))
        {
            return;
        }
        if (Math.Abs(message.X) > MapLayout.Length * 2 || Math.Abs(message.Y) > MapLayout.Length * 2)
        {
            return;
        }

        if (message.Slot > (byte)AbilitySlot.R)
        {
            return;
        }

        PlayerCommand command = new PlayerCommand
        {
            Kind = (CommandKind)message.Kind,
            Point = new Vec2(message.X, message.Y),
            TargetId = message.TargetId,
            Slot = (AbilitySlot)message.Slot
        };
        MatchParticipant participant = session.ParticipantsByUser[userId];
        lock (session.Gate)
        {
            session.Simulation.Enqueue(participant.UnitId, command);
        }
    }

    /// <summary>
    /// Người chơi rời trận (bấm rời phòng giữa trận): xử thua và kết thúc trận ngay.
    /// </summary>
    public void Surrender(Guid userId)
    {
        MatchSession? session = FindByUser(userId);
        if (session == null)
        {
            return;
        }

        MatchParticipant participant = session.ParticipantsByUser[userId];
        Team winner = Team.Blue;
        if (participant.Team == Team.Blue)
        {
            winner = Team.Red;
        }
        lock (session.Gate)
        {
            session.Simulation.ForceEnd(winner, MatchEndReason.Surrender);
        }
        Finish(session);
    }

    /// <summary>
    /// Người chơi mất kết nối WebSocket: nếu đang trong trận thì bắt đầu đếm thời gian giữ chỗ.
    /// </summary>
    public void MarkDisconnected(Guid userId)
    {
        MatchSession? session = FindByUser(userId);
        if (session == null)
        {
            return;
        }
        lock (session.Gate)
        {
            session.ParticipantsByUser[userId].DisconnectedAt = time.GetUtcNow();
        }
        logger.LogInformation("{UserId} rớt mạng giữa trận {MatchId}, giữ chỗ {Seconds} giây.", userId, session.MatchId, disconnectGrace.TotalSeconds);
    }

    private const int KeyframeIntervalTicks = 120; // 2.0 s @ 60 Hz
    private readonly List<MatchSession> stepSessionsScratch = new List<MatchSession>(16);
    private float lastServerTickMs;

    public float LastServerTickMs => Volatile.Read(ref lastServerTickMs);

    public void ReportServerTickMs(float ms)
    {
        Volatile.Write(ref lastServerTickMs, ms);
    }

    /// <summary>
    /// Người chơi kết nối lại: bỏ đếm giờ, ép phát ngay Keyframe (MatchSnapshot = 8) khớp baseline và gửi lại thông tin trận.
    /// </summary>
    public void MarkConnected(Guid userId)
    {
        MatchSession? session = FindByUser(userId);
        if (session == null)
        {
            return;
        }
        lock (session.Gate)
        {
            MatchParticipant participant = session.ParticipantsByUser[userId];
            participant.DisconnectedAt = null;
            if (participant.Team == Team.Red)
            {
                session.RedForceKeyframe = true;
            }
            else
            {
                session.BlueForceKeyframe = true;
            }
        }
        ResendStarted(userId);
    }

    /// <summary>
    /// Ai rớt mạng quá thời gian giữ chỗ thì thua; người còn lại thắng.
    /// </summary>
    private void ForfeitAbandoned(MatchSession session)
    {
        DateTimeOffset now = time.GetUtcNow();
        foreach (MatchParticipant participant in session.ParticipantsByUser.Values)
        {
            if (participant.DisconnectedAt != null && now - participant.DisconnectedAt.Value >= disconnectGrace)
            {
                session.Simulation.ForceEnd(MapLayout.Opponent(participant.Team), MatchEndReason.Disconnect);
                return;
            }
        }
    }

    /// <summary>
    /// Chạy một nhịp 60 Hz cho mọi trận, đóng gói Keyframe/Delta Binary (ArrayPool&lt;byte&gt; 0-GC + Fog Culling),
    /// phát tới từng phe và đóng các trận vừa kết thúc [STEP-06B].
    /// </summary>
    public void StepAll()
    {
        stepSessionsScratch.Clear();
        lock (gate)
        {
            for (int i = 0; i < sessions.Count; i++)
            {
                stepSessionsScratch.Add(sessions[i]);
            }
        }

        float serverTickMs = LastServerTickMs;
        for (int s = 0; s < stepSessionsScratch.Count; s++)
        {
            MatchSession session = stepSessionsScratch[s];
            PooledPacketBuffer? bluePacket = null;
            PooledPacketBuffer? redPacket = null;
            List<Guid> blueUsers = session.BlueUsersScratch;
            List<Guid> redUsers = session.RedUsersScratch;
            blueUsers.Clear();
            redUsers.Clear();
            bool finished;
            lock (session.Gate)
            {
                ForfeitAbandoned(session);
                for (int b = 0; b < session.Bots.Count; b++)
                {
                    session.Bots[b].Think(session.Simulation);
                }
                session.Simulation.Step();

                foreach (MatchParticipant participant in session.ParticipantsByUser.Values)
                {
                    if (participant.Team == Team.Red)
                    {
                        redUsers.Add(participant.UserId);
                    }
                    else
                    {
                        blueUsers.Add(participant.UserId);
                    }
                }
                if (blueUsers.Count > 0)
                {
                    bluePacket = BuildTeamPacket(session, Team.Blue, serverTickMs);
                }
                if (redUsers.Count > 0)
                {
                    redPacket = BuildTeamPacket(session, Team.Red, serverTickMs);
                }
                finished = session.Simulation.IsFinished;
            }

            if (bluePacket != null)
            {
                hub.SendPooledTo(blueUsers, bluePacket);
            }
            if (redPacket != null)
            {
                hub.SendPooledTo(redUsers, redPacket);
            }
            if (finished)
            {
                Finish(session);
            }
        }
    }

    private PooledPacketBuffer BuildTeamPacket(MatchSession session, Team viewerTeam, float serverTickMs)
    {
        MatchSnapshotMessage current = BuildSnapshot(session, viewerTeam);
        bool isRed = viewerTeam == Team.Red;
        MatchSnapshotMessage? baseline = isRed ? session.RedBaseline : session.BlueBaseline;
        bool forceKeyframe = isRed ? session.RedForceKeyframe : session.BlueForceKeyframe;
        int ticksSinceKey = isRed ? session.RedTicksSinceKeyframe : session.BlueTicksSinceKeyframe;

        bool sendKeyframe = forceKeyframe || baseline == null || ticksSinceKey >= KeyframeIntervalTicks;
        using PacketWriter writer = new PacketWriter(sendKeyframe ? 2048 : 512, pooled: true);
        if (sendKeyframe)
        {
            current.WriteBody(writer);
            if (isRed)
            {
                session.RedBaseline = current;
                session.RedForceKeyframe = false;
                session.RedTicksSinceKeyframe = 0;
            }
            else
            {
                session.BlueBaseline = current;
                session.BlueForceKeyframe = false;
                session.BlueTicksSinceKeyframe = 0;
            }
        }
        else
        {
            MatchDeltaSnapshotMessage delta = MatchDeltaSnapshotMessage.BuildFromBaseline(baseline!, current, serverTickMs);
            delta.WriteBody(writer);
            if (isRed)
            {
                session.RedBaseline = current;
                session.RedTicksSinceKeyframe = ticksSinceKey + 1;
            }
            else
            {
                session.BlueBaseline = current;
                session.BlueTicksSinceKeyframe = ticksSinceKey + 1;
            }
        }

        writer.DetachPooledBuffer(out byte[] rented, out int length);
        return new PooledPacketBuffer(rented, length);
    }

    public MatchSession? FindByUser(Guid userId)
    {
        lock (gate)
        {
            MatchSession? session;
            if (sessionsByUser.TryGetValue(userId, out session))
            {
                return session;
            }
            return null;
        }
    }

    private void Finish(MatchSession session)
    {
        lock (gate)
        {
            if (!sessions.Remove(session))
            {
                return;
            }
            foreach (Guid userId in session.ParticipantsByUser.Keys)
            {
                sessionsByUser.Remove(userId);
            }
        }

        MatchEndedMessage ended;
        MatchOutcome outcome;
        lock (session.Gate)
        {
            ended = new MatchEndedMessage
            {
                WinnerTeam = (byte)session.Simulation.WinnerTeam,
                Reason = (byte)session.Simulation.EndReason
            };
            outcome = BuildOutcome(session);
        }
        hub.SendTo(session.UserIds(), ended.ToBytes());
        roomService.FinishMatch(session.RoomCode);
        if (!session.IsBotMatch && !session.IsPracticeMode)
        {
            _ = SaveOutcomeAsync(outcome);
        }
        logger.LogInformation("Kết thúc trận {MatchId}: phe {Winner} thắng ({Reason}).",
            session.MatchId, (Team)ended.WinnerTeam, (MatchEndReason)ended.Reason);
    }

    private static ChampionStatsSnapshot BuildChampionStats(Unit unit, long tick)
    {
        ChampionStatsSnapshot stats = new ChampionStatsSnapshot
        {
            UnitId = unit.Id,
            Level = (byte)unit.Level,
            Experience = unit.Experience,
            ExperienceForNextLevel = LaneEconomy.ExperienceForNextLevel(unit.Level),
            Gold = (int)unit.Gold,
            CreepScore = unit.CreepScore,
            Kills = unit.Kills,
            Deaths = unit.Deaths,
            Energy = unit.Energy,
            MaxEnergy = unit.MaxEnergy,
            UnspentSkillPoints = (byte)Math.Max(0, MatchSimulation.UnspentSkillPoints(unit)),
            FlashCooldown = unit.FlashCooldown,
            IgniteCooldown = unit.IgniteCooldown,
            HealCooldown = unit.HealCooldown,
            SpellD = (byte)unit.SpellD,
            SpellF = (byte)unit.SpellF,
            WardCharges = (byte)unit.WardCharges,
            CanShop = MatchSimulation.CanShop(unit),
            Flow = unit.Flow,
            CanUndo = unit.ShopUndoHistory.Count > 0 && MatchSimulation.CanShop(unit),
            CritChancePercent = (byte)Math.Clamp((int)Math.Round(unit.Stats.CritChance * 100f), 0, 100),
            Lethality = (byte)Math.Clamp((int)Math.Round(unit.Stats.Lethality), 0, 255),
            YoumuuCooldown = unit.YoumuuCooldownUntilTick > tick
                ? (unit.YoumuuCooldownUntilTick - tick) / (float)SimulationSettings.TicksPerSecond
                : 0f
        };
        if (unit.WindStacksUntilTick >= tick)
        {
            stats.WindStacks = (byte)unit.WindStacks;
        }
        if (unit.SweepStacksUntilTick >= tick)
        {
            stats.SweepStacks = (byte)unit.SweepStacks;
        }
        for (int index = 0; index < ItemCatalog.InventorySlots; index++)
        {
            stats.Inventory[index] = unit.Inventory[index];
            stats.InventoryCounts[index] = (byte)unit.InventoryCounts[index];
        }

        byte recastMask = 0;
        for (int index = 0; index < 4; index++)
        {
            stats.AbilityRanks[index] = (byte)unit.AbilityRanks[index];
            stats.AbilityCooldowns[index] = unit.AbilityCooldowns[index];
            if (unit.RecastUntilTick[index] >= tick)
            {
                recastMask = (byte)(recastMask | (1 << index));
            }
        }
        stats.RecastMask = recastMask;
        return stats;
    }

    private static byte StatusFlagsOf(Unit unit, long tick)
    {
        int flags = 0;
        if (unit.IsAirborne)
        {
            flags = flags | 1;
        }
        if (unit.SlowEndTick >= tick)
        {
            flags = flags | 2;
        }
        if (unit.Shield > 0f)
        {
            flags = flags | 4;
        }
        if (unit.BurnUntilTick > tick)
        {
            flags = flags | 8;
        }
        if (unit.ResonateMarkUntilTick >= tick)
        {
            flags = flags | 16;
        }
        if (unit.DeathMarkUntilTick >= tick)
        {
            flags = flags | 32;
        }
        if (unit.UntargetableUntilTick >= tick)
        {
            flags = flags | 64;
        }
        if (MatchSimulation.IsStructure(unit.Kind) && unit.IsInvulnerable)
        {
            flags = flags | 128;
        }
        else if ((unit.Kind == UnitKind.Champion || unit.Kind == UnitKind.Minion) && MapLayout.BrushIndexAt(unit.Position) > 0)
        {
            flags = flags | 128;
        }
        return (byte)flags;
    }

    private MatchOutcome BuildOutcome(MatchSession session)
    {
        MatchOutcome outcome = new MatchOutcome
        {
            MatchId = session.MatchId,
            RoomCode = session.RoomCode,
            StartedAt = session.StartedAt,
            EndedAt = time.GetUtcNow(),
            WinnerTeam = TeamName(session.Simulation.WinnerTeam),
            EndReason = ReasonName(session.Simulation.EndReason)
        };

        foreach (MatchParticipant participant in session.ParticipantsByUser.Values)
        {
            Unit? unit = session.Simulation.Find(participant.UnitId);
            ParticipantOutcome result = new ParticipantOutcome
            {
                UserId = participant.UserId,
                UserName = participant.UserName,
                Team = TeamName(participant.Team)
            };
            if (unit != null)
            {
                result.Champion = ChampionCatalog.ToApiName(unit.Champion);
                result.Kills = unit.Kills;
                result.Deaths = unit.Deaths;
                result.CreepScore = unit.CreepScore;
                result.GoldEarned = (int)unit.GoldEarned;
                result.Level = unit.Level;
            }
            outcome.Participants.Add(result);
        }
        return outcome;
    }

    /// <summary>
    /// Lưu lịch sử chạy nền: lỗi database không được làm hỏng việc trả phòng cho người chơi.
    /// </summary>
    private async Task SaveOutcomeAsync(MatchOutcome outcome)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            MatchHistoryService history = scope.ServiceProvider.GetRequiredService<MatchHistoryService>();
            await history.SaveAsync(outcome, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Không lưu được lịch sử trận {MatchId}.", outcome.MatchId);
        }
    }

    private static string TeamName(Team team)
    {
        if (team == Team.Blue)
        {
            return "BLUE";
        }
        if (team == Team.Red)
        {
            return "RED";
        }
        return "NONE";
    }

    private static string ReasonName(MatchEndReason reason)
    {
        if (reason == MatchEndReason.FirstBlood)
        {
            return "FIRST_BLOOD";
        }
        if (reason == MatchEndReason.CreepScore100)
        {
            return "CREEP_SCORE_100";
        }
        if (reason == MatchEndReason.FirstTower)
        {
            return "FIRST_TOWER";
        }
        if (reason == MatchEndReason.NexusDestroyed)
        {
            return "NEXUS_DESTROYED";
        }
        if (reason == MatchEndReason.Surrender)
        {
            return "SURRENDER";
        }
        return "DISCONNECT";
    }

    private MatchSnapshotMessage BuildSnapshot(MatchSession session, Team viewerTeam)
    {
        MatchSnapshotMessage message = new MatchSnapshotMessage
        {
            Tick = session.Simulation.Tick,
            ServerTimeMs = time.GetUtcNow().ToUnixTimeMilliseconds(),
            ElapsedSeconds = session.Simulation.ElapsedSeconds
        };

        foreach (Unit unit in session.Simulation.Units)
        {
            if (unit.Kind == UnitKind.Champion)
            {
                message.Champions.Add(BuildChampionStats(unit, session.Simulation.Tick));
            }

            if (!session.Simulation.IsVisibleToTeam(unit, viewerTeam))
            {
                continue;
            }

            string ownerName = string.Empty;
            if (session.ParticipantsByUnit.TryGetValue(unit.Id, out MatchParticipant? owner))
            {
                ownerName = owner.UserName;
            }

            float timer = 0f;
            if (unit.State == UnitState.Dead)
            {
                timer = unit.RespawnRemaining;
            }
            else if (unit.State == UnitState.Recalling)
            {
                timer = unit.RecallRemaining;
            }

            byte variant = (byte)unit.MinionType;
            if (unit.Kind == UnitKind.Champion || unit.Kind == UnitKind.Shadow)
            {
                variant = (byte)unit.Champion;
            }
            else if (unit.Kind == UnitKind.Tower)
            {
                variant = unit.StructureTier;
            }
            else if (unit.Kind == UnitKind.Ward)
            {
                variant = unit.IsControlWard ? (byte)2 : (byte)1;
            }

            message.Units.Add(new UnitSnapshot
            {
                Id = unit.Id,
                Kind = (byte)unit.Kind,
                Team = (byte)unit.Team,
                Variant = variant,
                OwnerName = ownerName,
                X = unit.Position.X,
                Y = unit.Position.Y,
                Facing = unit.Facing,
                Radius = unit.Stats.Radius,
                Health = unit.Health,
                MaxHealth = unit.Stats.MaxHealth,
                State = (byte)unit.State,
                TimerRemaining = timer,
                StatusFlags = StatusFlagsOf(unit, session.Simulation.Tick),
                Shield = unit.Shield
            });
        }

        // STEP-06B Fog-of-War Culling for Projectiles: hide enemy projectiles flying inside unseen brushes
        foreach (Projectile projectile in session.Simulation.Projectiles)
        {
            if (projectile.Team != viewerTeam && !session.Simulation.IsPointVisibleToTeam(projectile.Position, viewerTeam))
            {
                continue;
            }
            message.Projectiles.Add(new ProjectileSnapshot
            {
                Id = projectile.Id,
                Team = (byte)projectile.Team,
                Slot = (byte)projectile.Slot,
                Kind = (byte)projectile.Kind,
                X = projectile.Position.X,
                Y = projectile.Position.Y,
                DirectionX = projectile.Direction.X,
                DirectionY = projectile.Direction.Y
            });
        }

        // STEP-06B Fog-of-War Culling for Events: keep global kills/level-ups and events involving visible or allied units
        foreach (SimEvent simEvent in session.Simulation.Events)
        {
            bool isGlobal = simEvent.Kind == SimEventKind.Died || simEvent.Kind == SimEventKind.LevelUp;
            if (!isGlobal)
            {
                Unit? src = simEvent.SourceId > 0 ? session.Simulation.Find(simEvent.SourceId) : null;
                Unit? dst = simEvent.TargetId > 0 ? session.Simulation.Find(simEvent.TargetId) : null;
                bool srcVis = src != null && session.Simulation.IsVisibleToTeam(src, viewerTeam);
                bool dstVis = dst != null && session.Simulation.IsVisibleToTeam(dst, viewerTeam);
                if (src != null && !srcVis && !dstVis)
                {
                    continue;
                }
            }
            message.Events.Add(new EventSnapshot
            {
                Kind = (byte)simEvent.Kind,
                SourceId = simEvent.SourceId,
                TargetId = simEvent.TargetId,
                Amount = simEvent.Amount
            });
        }
        return message;
    }

    private static byte[] BuildStartedMessage(MatchSession session, MatchParticipant participant)
    {
        MatchStartedMessage message = new MatchStartedMessage
        {
            MatchId = session.MatchId.ToString(),
            MyUnitId = participant.UnitId,
            MyTeam = (byte)participant.Team,
            FirstBloodWins = session.Rules.FirstBloodWins,
            CreepScore100Wins = session.Rules.CreepScore100Wins,
            FirstTowerWins = session.Rules.FirstTowerWins,
            IsPracticeMode = session.IsPracticeMode,
            IsBotMatch = session.IsBotMatch
        };
        // Ngọc của mọi tướng gửi cho cả hai bên: bảng điểm giữ Tab hiện ngọc đối thủ như game gốc.
        foreach (MatchParticipant other in session.ParticipantsByUnit.Values)
        {
            message.Loadouts.Add(new MatchLoadout
            {
                UnitId = other.UnitId,
                PrimaryTree = other.PrimaryTree,
                SecondaryTree = other.SecondaryTree,
                Keystone = other.Keystone
            });
        }
        return message.ToBytes();
    }
}
