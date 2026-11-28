using System.Collections.Generic;
using System.IO;

namespace Moba.Protocol
{
    /// <summary>
    /// Trạng thái toàn trận ở một nhịp: mọi đơn vị, chỉ số kinh tế của tướng và sự kiện của nhịp.
    /// Trận 1v1 ít đơn vị nên gửi cả trạng thái mỗi nhịp; mất một gói thì gói sau tự bù.
    /// </summary>
    public sealed class MatchSnapshotMessage
    {
        public const int MaxUnits = 200;
        public const int MaxEvents = 400;
        public const int MaxChampions = 10;

        public long Tick { get; set; }

        /// <summary>Giờ server lúc chụp, mili giây kể từ mốc Unix.</summary>
        public long ServerTimeMs { get; set; }

        /// <summary>Thời gian trận đã chạy, giây.</summary>
        public float ElapsedSeconds { get; set; }

        public List<UnitSnapshot> Units { get; set; } = new List<UnitSnapshot>();

        public List<ChampionStatsSnapshot> Champions { get; set; } = new List<ChampionStatsSnapshot>();

        public List<EventSnapshot> Events { get; set; } = new List<EventSnapshot>();

        public List<ProjectileSnapshot> Projectiles { get; set; } = new List<ProjectileSnapshot>();

        public void WriteBody(PacketWriter writer)
        {
            writer.WriteMessageType(MessageType.MatchSnapshot);
            writer.WriteInt64(Tick);
            writer.WriteInt64(ServerTimeMs);
            writer.WriteFloat(ElapsedSeconds);
            writer.WriteUInt16((ushort)Units.Count);
            foreach (UnitSnapshot unit in Units)
            {
                unit.Write(writer);
            }
            writer.WriteUInt16((ushort)Champions.Count);
            foreach (ChampionStatsSnapshot champion in Champions)
            {
                champion.Write(writer);
            }
            writer.WriteUInt16((ushort)Events.Count);
            foreach (EventSnapshot snapshot in Events)
            {
                snapshot.Write(writer);
            }
            writer.WriteUInt16((ushort)Projectiles.Count);
            foreach (ProjectileSnapshot projectile in Projectiles)
            {
                projectile.Write(writer);
            }
        }

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            WriteBody(writer);
            return writer.ToArray();
        }

        public static MatchSnapshotMessage ReadBody(PacketReader reader)
        {
            MatchSnapshotMessage message = new MatchSnapshotMessage();
            message.Tick = reader.ReadInt64();
            message.ServerTimeMs = reader.ReadInt64();
            message.ElapsedSeconds = reader.ReadFloat();

            int unitCount = reader.ReadUInt16();
            if (unitCount > MaxUnits)
            {
                throw new InvalidDataException("Số đơn vị trong gói vượt giới hạn.");
            }
            for (int index = 0; index < unitCount; index++)
            {
                message.Units.Add(UnitSnapshot.Read(reader));
            }

            int championCount = reader.ReadUInt16();
            if (championCount > MaxChampions)
            {
                throw new InvalidDataException("Số tướng trong gói vượt giới hạn.");
            }
            for (int index = 0; index < championCount; index++)
            {
                message.Champions.Add(ChampionStatsSnapshot.Read(reader));
            }

            int eventCount = reader.ReadUInt16();
            if (eventCount > MaxEvents)
            {
                throw new InvalidDataException("Số sự kiện trong gói vượt giới hạn.");
            }
            for (int index = 0; index < eventCount; index++)
            {
                message.Events.Add(EventSnapshot.Read(reader));
            }

            int projectileCount = reader.ReadUInt16();
            if (projectileCount > MaxUnits)
            {
                throw new InvalidDataException("Số đạn trong gói vượt giới hạn.");
            }
            for (int index = 0; index < projectileCount; index++)
            {
                message.Projectiles.Add(ProjectileSnapshot.Read(reader));
            }
            return message;
        }
    }
}
