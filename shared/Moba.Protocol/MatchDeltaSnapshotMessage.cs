using System;
using System.Collections.Generic;
using System.IO;

namespace Moba.Protocol
{
    /// <summary>
    /// Per-unit delta record encoded inside <see cref="MatchDeltaSnapshotMessage"/> [STEP-06B].
    /// </summary>
    public sealed class UnitDeltaSnapshot
    {
        public const byte MaskPosition = 1 << 0;
        public const byte MaskFacing = 1 << 1;
        public const byte MaskHealth = 1 << 2;
        public const byte MaskMaxHealth = 1 << 3;
        public const byte MaskStateFlags = 1 << 4;
        public const byte MaskTimer = 1 << 5;
        public const byte MaskShield = 1 << 6;

        public int Id { get; set; }
        public byte Mask { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Facing { get; set; }
        public float Health { get; set; }
        public float MaxHealth { get; set; }
        public byte State { get; set; }
        public byte StatusFlags { get; set; }
        public float TimerRemaining { get; set; }
        public float Shield { get; set; }
    }

    /// <summary>
    /// 60 Hz Delta Binary Snapshot (<see cref="MessageType.MatchDeltaSnapshot"/> = 11) [STEP-06B]:
    /// - Encodes only spawned, removed (died/entered Fog of War), and changed units relative to BaseTick.
    /// - Uses 16-bit quantization via <see cref="SnapshotQuantizer"/> (0.5u position, ~0.0001 rad facing, compact HP/Shield).
    /// - Carries ServerTickQuarterMs (0.25 ms resolution) so clients display real ServerTickMs telemetry on F3.
    /// </summary>
    public sealed class MatchDeltaSnapshotMessage
    {
        public long Tick { get; set; }
        public long BaseTick { get; set; }
        public long ServerTimeMs { get; set; }
        public float ElapsedSeconds { get; set; }
        public float ServerTickMs { get; set; }

        public List<int> RemovedUnitIds { get; set; } = new List<int>();
        public List<UnitSnapshot> SpawnedUnits { get; set; } = new List<UnitSnapshot>();
        public List<UnitDeltaSnapshot> UpdatedUnits { get; set; } = new List<UnitDeltaSnapshot>();
        public List<ChampionStatsSnapshot> ChangedChampions { get; set; } = new List<ChampionStatsSnapshot>();
        public List<ProjectileSnapshot> Projectiles { get; set; } = new List<ProjectileSnapshot>();
        public List<EventSnapshot> Events { get; set; } = new List<EventSnapshot>();

        public static MatchDeltaSnapshotMessage BuildFromBaseline(
            MatchSnapshotMessage baseline,
            MatchSnapshotMessage current,
            float serverTickMs)
        {
            MatchDeltaSnapshotMessage delta = new MatchDeltaSnapshotMessage
            {
                Tick = current.Tick,
                BaseTick = baseline.Tick,
                ServerTimeMs = current.ServerTimeMs,
                ElapsedSeconds = current.ElapsedSeconds,
                ServerTickMs = serverTickMs
            };

            Dictionary<int, UnitSnapshot> baseUnits = new Dictionary<int, UnitSnapshot>(baseline.Units.Count);
            for (int i = 0; i < baseline.Units.Count; i++)
            {
                baseUnits[baseline.Units[i].Id] = baseline.Units[i];
            }

            HashSet<int> presentIds = new HashSet<int>();
            for (int i = 0; i < current.Units.Count; i++)
            {
                UnitSnapshot cur = current.Units[i];
                presentIds.Add(cur.Id);

                UnitSnapshot prev;
                if (!baseUnits.TryGetValue(cur.Id, out prev)
                    || prev.Kind != cur.Kind
                    || prev.Team != cur.Team
                    || prev.Variant != cur.Variant)
                {
                    delta.SpawnedUnits.Add(cur);
                    continue;
                }

                byte mask = 0;
                if (SnapshotQuantizer.QuantizeX(cur.X) != SnapshotQuantizer.QuantizeX(prev.X)
                    || SnapshotQuantizer.QuantizeY(cur.Y) != SnapshotQuantizer.QuantizeY(prev.Y))
                {
                    mask |= UnitDeltaSnapshot.MaskPosition;
                }
                if (SnapshotQuantizer.QuantizeAngle(cur.Facing) != SnapshotQuantizer.QuantizeAngle(prev.Facing))
                {
                    mask |= UnitDeltaSnapshot.MaskFacing;
                }
                if (SnapshotQuantizer.HealthChanged(cur.Health, prev.Health))
                {
                    mask |= UnitDeltaSnapshot.MaskHealth;
                }
                if (SnapshotQuantizer.HealthChanged(cur.MaxHealth, prev.MaxHealth))
                {
                    mask |= UnitDeltaSnapshot.MaskMaxHealth;
                }
                if (cur.State != prev.State || cur.StatusFlags != prev.StatusFlags)
                {
                    mask |= UnitDeltaSnapshot.MaskStateFlags;
                }
                if (SnapshotQuantizer.QuantizeTimer(cur.TimerRemaining) != SnapshotQuantizer.QuantizeTimer(prev.TimerRemaining))
                {
                    mask |= UnitDeltaSnapshot.MaskTimer;
                }
                if (SnapshotQuantizer.HealthChanged(cur.Shield, prev.Shield))
                {
                    mask |= UnitDeltaSnapshot.MaskShield;
                }

                if (mask != 0)
                {
                    delta.UpdatedUnits.Add(new UnitDeltaSnapshot
                    {
                        Id = cur.Id,
                        Mask = mask,
                        X = cur.X,
                        Y = cur.Y,
                        Facing = cur.Facing,
                        Health = cur.Health,
                        MaxHealth = cur.MaxHealth,
                        State = cur.State,
                        StatusFlags = cur.StatusFlags,
                        TimerRemaining = cur.TimerRemaining,
                        Shield = cur.Shield
                    });
                }
            }

            for (int i = 0; i < baseline.Units.Count; i++)
            {
                int id = baseline.Units[i].Id;
                if (!presentIds.Contains(id))
                {
                    delta.RemovedUnitIds.Add(id);
                }
            }

            Dictionary<int, ChampionStatsSnapshot> baseChamps = new Dictionary<int, ChampionStatsSnapshot>(baseline.Champions.Count);
            for (int i = 0; i < baseline.Champions.Count; i++)
            {
                baseChamps[baseline.Champions[i].UnitId] = baseline.Champions[i];
            }
            for (int i = 0; i < current.Champions.Count; i++)
            {
                ChampionStatsSnapshot cur = current.Champions[i];
                ChampionStatsSnapshot prev;
                if (!baseChamps.TryGetValue(cur.UnitId, out prev) || !ChampionStatsEqual(prev, cur))
                {
                    delta.ChangedChampions.Add(cur);
                }
            }

            delta.Projectiles = current.Projectiles;
            delta.Events = current.Events;
            return delta;
        }

        public void WriteBody(PacketWriter writer)
        {
            writer.WriteMessageType(MessageType.MatchDeltaSnapshot);
            writer.WriteInt64(Tick);
            writer.WriteInt64(BaseTick);
            writer.WriteInt64(ServerTimeMs);
            writer.WriteFloat(ElapsedSeconds);
            int quarterMs = (int)Math.Round(ServerTickMs * 4f);
            if (quarterMs < 0) quarterMs = 0;
            if (quarterMs > 255) quarterMs = 255;
            writer.WriteByte((byte)quarterMs);

            writer.WriteUInt16((ushort)RemovedUnitIds.Count);
            for (int i = 0; i < RemovedUnitIds.Count; i++)
            {
                writer.WriteInt32(RemovedUnitIds[i]);
            }

            writer.WriteUInt16((ushort)SpawnedUnits.Count);
            for (int i = 0; i < SpawnedUnits.Count; i++)
            {
                SpawnedUnits[i].Write(writer);
            }

            writer.WriteUInt16((ushort)UpdatedUnits.Count);
            for (int i = 0; i < UpdatedUnits.Count; i++)
            {
                UnitDeltaSnapshot u = UpdatedUnits[i];
                writer.WriteInt32(u.Id);
                writer.WriteByte(u.Mask);
                if ((u.Mask & UnitDeltaSnapshot.MaskPosition) != 0)
                {
                    writer.WriteInt16(SnapshotQuantizer.QuantizeX(u.X));
                    writer.WriteInt16(SnapshotQuantizer.QuantizeY(u.Y));
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskFacing) != 0)
                {
                    writer.WriteInt16(SnapshotQuantizer.QuantizeAngle(u.Facing));
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskHealth) != 0)
                {
                    SnapshotQuantizer.WriteCompactNonNegFloat(writer, u.Health);
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskMaxHealth) != 0)
                {
                    SnapshotQuantizer.WriteCompactNonNegFloat(writer, u.MaxHealth);
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskStateFlags) != 0)
                {
                    writer.WriteByte(u.State);
                    writer.WriteByte(u.StatusFlags);
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskTimer) != 0)
                {
                    writer.WriteUInt16(SnapshotQuantizer.QuantizeTimer(u.TimerRemaining));
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskShield) != 0)
                {
                    SnapshotQuantizer.WriteCompactNonNegFloat(writer, u.Shield);
                }
            }

            writer.WriteUInt16((ushort)ChangedChampions.Count);
            for (int i = 0; i < ChangedChampions.Count; i++)
            {
                ChangedChampions[i].Write(writer);
            }

            writer.WriteUInt16((ushort)Projectiles.Count);
            for (int i = 0; i < Projectiles.Count; i++)
            {
                ProjectileSnapshot p = Projectiles[i];
                writer.WriteInt32(p.Id);
                writer.WriteByte(p.Team);
                writer.WriteByte(p.Slot);
                writer.WriteByte(p.Kind);
                writer.WriteInt16(SnapshotQuantizer.QuantizeX(p.X));
                writer.WriteInt16(SnapshotQuantizer.QuantizeY(p.Y));
                float dirAngle = (float)Math.Atan2(p.DirectionY, p.DirectionX);
                writer.WriteInt16(SnapshotQuantizer.QuantizeAngle(dirAngle));
            }

            writer.WriteUInt16((ushort)Events.Count);
            for (int i = 0; i < Events.Count; i++)
            {
                Events[i].Write(writer);
            }
        }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter(512, false);
            WriteBody(writer);
            return writer.ToArray();
        }

        public static MatchDeltaSnapshotMessage ReadBody(PacketReader reader)
        {
            MatchDeltaSnapshotMessage msg = new MatchDeltaSnapshotMessage
            {
                Tick = reader.ReadInt64(),
                BaseTick = reader.ReadInt64(),
                ServerTimeMs = reader.ReadInt64(),
                ElapsedSeconds = reader.ReadFloat(),
                ServerTickMs = reader.ReadByte() * 0.25f
            };

            int removedCount = reader.ReadUInt16();
            if (removedCount > MatchSnapshotMessage.MaxUnits)
            {
                throw new InvalidDataException("RemovedUnitIds vượt giới hạn.");
            }
            for (int i = 0; i < removedCount; i++)
            {
                msg.RemovedUnitIds.Add(reader.ReadInt32());
            }

            int spawnedCount = reader.ReadUInt16();
            if (spawnedCount > MatchSnapshotMessage.MaxUnits)
            {
                throw new InvalidDataException("SpawnedUnits vượt giới hạn.");
            }
            for (int i = 0; i < spawnedCount; i++)
            {
                msg.SpawnedUnits.Add(UnitSnapshot.Read(reader));
            }

            int updatedCount = reader.ReadUInt16();
            if (updatedCount > MatchSnapshotMessage.MaxUnits)
            {
                throw new InvalidDataException("UpdatedUnits vượt giới hạn.");
            }
            for (int i = 0; i < updatedCount; i++)
            {
                UnitDeltaSnapshot u = new UnitDeltaSnapshot
                {
                    Id = reader.ReadInt32(),
                    Mask = reader.ReadByte()
                };
                if ((u.Mask & UnitDeltaSnapshot.MaskPosition) != 0)
                {
                    u.X = SnapshotQuantizer.DequantizeX(reader.ReadInt16());
                    u.Y = SnapshotQuantizer.DequantizeY(reader.ReadInt16());
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskFacing) != 0)
                {
                    u.Facing = SnapshotQuantizer.DequantizeAngle(reader.ReadInt16());
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskHealth) != 0)
                {
                    u.Health = SnapshotQuantizer.ReadCompactNonNegFloat(reader);
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskMaxHealth) != 0)
                {
                    u.MaxHealth = SnapshotQuantizer.ReadCompactNonNegFloat(reader);
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskStateFlags) != 0)
                {
                    u.State = reader.ReadByte();
                    u.StatusFlags = reader.ReadByte();
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskTimer) != 0)
                {
                    u.TimerRemaining = SnapshotQuantizer.DequantizeTimer(reader.ReadUInt16());
                }
                if ((u.Mask & UnitDeltaSnapshot.MaskShield) != 0)
                {
                    u.Shield = SnapshotQuantizer.ReadCompactNonNegFloat(reader);
                }
                msg.UpdatedUnits.Add(u);
            }

            int champCount = reader.ReadUInt16();
            if (champCount > MatchSnapshotMessage.MaxChampions)
            {
                throw new InvalidDataException("ChangedChampions vượt giới hạn.");
            }
            for (int i = 0; i < champCount; i++)
            {
                msg.ChangedChampions.Add(ChampionStatsSnapshot.Read(reader));
            }

            int projCount = reader.ReadUInt16();
            if (projCount > MatchSnapshotMessage.MaxUnits)
            {
                throw new InvalidDataException("Projectiles vượt giới hạn.");
            }
            for (int i = 0; i < projCount; i++)
            {
                int id = reader.ReadInt32();
                byte team = reader.ReadByte();
                byte slot = reader.ReadByte();
                byte kind = reader.ReadByte();
                float x = SnapshotQuantizer.DequantizeX(reader.ReadInt16());
                float y = SnapshotQuantizer.DequantizeY(reader.ReadInt16());
                float angle = SnapshotQuantizer.DequantizeAngle(reader.ReadInt16());
                msg.Projectiles.Add(new ProjectileSnapshot
                {
                    Id = id,
                    Team = team,
                    Slot = slot,
                    Kind = kind,
                    X = x,
                    Y = y,
                    DirectionX = (float)Math.Cos(angle),
                    DirectionY = (float)Math.Sin(angle)
                });
            }

            int eventCount = reader.ReadUInt16();
            if (eventCount > MatchSnapshotMessage.MaxEvents)
            {
                throw new InvalidDataException("Events vượt giới hạn.");
            }
            for (int i = 0; i < eventCount; i++)
            {
                msg.Events.Add(EventSnapshot.Read(reader));
            }

            return msg;
        }

        /// <summary>
        /// Reconstructs a full <see cref="MatchSnapshotMessage"/> by applying this delta on top of <paramref name="baseline"/>.
        /// Enforces strict BaseTick matching so out-of-order or stale deltas are safely rejected [STEP-06B].
        /// </summary>
        public bool TryApplyTo(MatchSnapshotMessage baseline, out MatchSnapshotMessage reconstructed)
        {
            if (baseline == null || baseline.Tick != BaseTick)
            {
                reconstructed = null;
                return false;
            }

            MatchSnapshotMessage next = new MatchSnapshotMessage
            {
                Tick = Tick,
                ServerTimeMs = ServerTimeMs,
                ElapsedSeconds = ElapsedSeconds,
                Projectiles = new List<ProjectileSnapshot>(Projectiles),
                Events = new List<EventSnapshot>(Events)
            };

            HashSet<int> removed = RemovedUnitIds.Count > 0 ? new HashSet<int>(RemovedUnitIds) : null;
            Dictionary<int, UnitDeltaSnapshot> updates = UpdatedUnits.Count > 0
                ? new Dictionary<int, UnitDeltaSnapshot>(UpdatedUnits.Count)
                : null;
            if (updates != null)
            {
                for (int i = 0; i < UpdatedUnits.Count; i++)
                {
                    updates[UpdatedUnits[i].Id] = UpdatedUnits[i];
                }
            }

            HashSet<int> spawnedIds = SpawnedUnits.Count > 0 ? new HashSet<int>() : null;
            if (spawnedIds != null)
            {
                for (int i = 0; i < SpawnedUnits.Count; i++)
                {
                    spawnedIds.Add(SpawnedUnits[i].Id);
                }
            }

            for (int i = 0; i < baseline.Units.Count; i++)
            {
                UnitSnapshot b = baseline.Units[i];
                if (removed != null && removed.Contains(b.Id))
                {
                    continue;
                }
                if (spawnedIds != null && spawnedIds.Contains(b.Id))
                {
                    continue;
                }

                UnitDeltaSnapshot d = null;
                if (updates != null)
                {
                    updates.TryGetValue(b.Id, out d);
                }

                if (d == null)
                {
                    next.Units.Add(b);
                }
                else
                {
                    UnitSnapshot cloned = new UnitSnapshot
                    {
                        Id = b.Id,
                        Kind = b.Kind,
                        Team = b.Team,
                        Variant = b.Variant,
                        OwnerName = b.OwnerName,
                        X = (d.Mask & UnitDeltaSnapshot.MaskPosition) != 0 ? d.X : b.X,
                        Y = (d.Mask & UnitDeltaSnapshot.MaskPosition) != 0 ? d.Y : b.Y,
                        Facing = (d.Mask & UnitDeltaSnapshot.MaskFacing) != 0 ? d.Facing : b.Facing,
                        Radius = b.Radius,
                        Health = (d.Mask & UnitDeltaSnapshot.MaskHealth) != 0 ? d.Health : b.Health,
                        MaxHealth = (d.Mask & UnitDeltaSnapshot.MaskMaxHealth) != 0 ? d.MaxHealth : b.MaxHealth,
                        State = (d.Mask & UnitDeltaSnapshot.MaskStateFlags) != 0 ? d.State : b.State,
                        StatusFlags = (d.Mask & UnitDeltaSnapshot.MaskStateFlags) != 0 ? d.StatusFlags : b.StatusFlags,
                        TimerRemaining = (d.Mask & UnitDeltaSnapshot.MaskTimer) != 0 ? d.TimerRemaining : b.TimerRemaining,
                        Shield = (d.Mask & UnitDeltaSnapshot.MaskShield) != 0 ? d.Shield : b.Shield
                    };
                    next.Units.Add(cloned);
                }
            }

            for (int i = 0; i < SpawnedUnits.Count; i++)
            {
                next.Units.Add(SpawnedUnits[i]);
            }

            Dictionary<int, ChampionStatsSnapshot> champOverrides = ChangedChampions.Count > 0
                ? new Dictionary<int, ChampionStatsSnapshot>(ChangedChampions.Count)
                : null;
            if (champOverrides != null)
            {
                for (int i = 0; i < ChangedChampions.Count; i++)
                {
                    champOverrides[ChangedChampions[i].UnitId] = ChangedChampions[i];
                }
            }

            HashSet<int> addedChamps = new HashSet<int>();
            for (int i = 0; i < baseline.Champions.Count; i++)
            {
                ChampionStatsSnapshot prev = baseline.Champions[i];
                ChampionStatsSnapshot updated;
                if (champOverrides != null && champOverrides.TryGetValue(prev.UnitId, out updated))
                {
                    next.Champions.Add(updated);
                }
                else
                {
                    next.Champions.Add(prev);
                }
                addedChamps.Add(prev.UnitId);
            }
            for (int i = 0; i < ChangedChampions.Count; i++)
            {
                if (!addedChamps.Contains(ChangedChampions[i].UnitId))
                {
                    next.Champions.Add(ChangedChampions[i]);
                }
            }

            reconstructed = next;
            return true;
        }

        private static bool ChampionStatsEqual(ChampionStatsSnapshot a, ChampionStatsSnapshot b)
        {
            if (a.Level != b.Level
                || a.Gold != b.Gold
                || a.CreepScore != b.CreepScore
                || a.Kills != b.Kills
                || a.Deaths != b.Deaths
                || a.RecastMask != b.RecastMask
                || a.UnspentSkillPoints != b.UnspentSkillPoints
                || a.WardCharges != b.WardCharges
                || a.CanShop != b.CanShop
                || a.WindStacks != b.WindStacks
                || a.SweepStacks != b.SweepStacks
                || a.SpellD != b.SpellD
                || a.SpellF != b.SpellF
                || a.CanUndo != b.CanUndo
                || a.CritChancePercent != b.CritChancePercent
                || a.Lethality != b.Lethality)
            {
                return false;
            }
            if (Math.Abs(a.Experience - b.Experience) > 0.1f
                || Math.Abs(a.ExperienceForNextLevel - b.ExperienceForNextLevel) > 0.1f
                || Math.Abs(a.Energy - b.Energy) > 0.25f
                || Math.Abs(a.MaxEnergy - b.MaxEnergy) > 0.25f
                || Math.Abs(a.Flow - b.Flow) > 0.5f
                || Math.Abs(a.FlashCooldown - b.FlashCooldown) > 0.05f
                || Math.Abs(a.IgniteCooldown - b.IgniteCooldown) > 0.05f
                || Math.Abs(a.HealCooldown - b.HealCooldown) > 0.05f
                || Math.Abs(a.YoumuuCooldown - b.YoumuuCooldown) > 0.05f)
            {
                return false;
            }
            for (int i = 0; i < 4; i++)
            {
                if (a.AbilityRanks[i] != b.AbilityRanks[i]
                    || Math.Abs(a.AbilityCooldowns[i] - b.AbilityCooldowns[i]) > 0.04f)
                {
                    return false;
                }
            }
            for (int i = 0; i < 6; i++)
            {
                if (a.Inventory[i] != b.Inventory[i] || a.InventoryCounts[i] != b.InventoryCounts[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
