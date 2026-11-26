using System.Collections.Generic;

namespace Moba.Protocol
{
    /// <summary>
    /// Server gửi khi trận bắt đầu và mỗi lần người chơi kết nối lại giữa trận.
    /// </summary>
    public sealed class MatchStartedMessage
    {
        /// <summary>Số tướng tối đa trong một trận (khớp <see cref="MatchSnapshotMessage.MaxChampions"/>).</summary>
        public const int MaxLoadouts = MatchSnapshotMessage.MaxChampions;

        public string MatchId { get; set; }

        /// <summary>Mã đơn vị tướng của chính người nhận.</summary>
        public int MyUnitId { get; set; }

        /// <summary>Phe của người nhận (1 Xanh, 2 Đỏ).</summary>
        public byte MyTeam { get; set; }

        public bool FirstBloodWins { get; set; }

        public bool CreepScore100Wins { get; set; }

        public bool FirstTowerWins { get; set; }

        public bool IsPracticeMode { get; set; }

        public bool IsBotMatch { get; set; }

        /// <summary>Ngọc của mọi tướng trong trận, để bảng điểm hiện cả hai bên.</summary>
        public List<MatchLoadout> Loadouts { get; set; } = new List<MatchLoadout>();

        public byte[] ToBytes()
        {
            PacketWriter writer = new PacketWriter();
            writer.WriteMessageType(MessageType.MatchStarted);
            writer.WriteString(MatchId);
            writer.WriteInt32(MyUnitId);
            writer.WriteByte(MyTeam);
            writer.WriteBool(FirstBloodWins);
            writer.WriteBool(CreepScore100Wins);
            writer.WriteBool(FirstTowerWins);
            writer.WriteBool(IsPracticeMode);
            writer.WriteBool(IsBotMatch);
            writer.WriteByte((byte)Loadouts.Count);
            foreach (MatchLoadout loadout in Loadouts)
            {
                loadout.Write(writer);
            }
            return writer.ToArray();
        }

        public static MatchStartedMessage ReadBody(PacketReader reader)
        {
            MatchStartedMessage message = new MatchStartedMessage();
            message.MatchId = reader.ReadString();
            message.MyUnitId = reader.ReadInt32();
            message.MyTeam = reader.ReadByte();
            message.FirstBloodWins = reader.ReadBool();
            message.CreepScore100Wins = reader.ReadBool();
            message.FirstTowerWins = reader.ReadBool();
            message.IsPracticeMode = reader.ReadBool();
            message.IsBotMatch = reader.ReadBool();
            int count = reader.ReadByte();
            if (count > MaxLoadouts)
            {
                throw new System.IO.InvalidDataException("Số bộ ngọc trong tin vào trận vượt giới hạn.");
            }
            for (int index = 0; index < count; index++)
            {
                message.Loadouts.Add(MatchLoadout.Read(reader));
            }
            return message;
        }
    }
}
