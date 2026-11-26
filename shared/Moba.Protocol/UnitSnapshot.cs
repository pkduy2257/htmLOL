namespace Moba.Protocol
{
    /// <summary>
    /// Trạng thái một đơn vị trong một nhịp. Các trường kiểu byte là giá trị enum của Moba.Simulation,
    /// để thư viện gói tin không phụ thuộc thư viện luật chơi.
    /// </summary>
    public sealed class UnitSnapshot
    {
        public int Id { get; set; }

        /// <summary>UnitKind: 1 tướng, 2 lính, 3 trụ.</summary>
        public byte Kind { get; set; }

        public byte Team { get; set; }

        /// <summary>ChampionId với tướng, MinionType với lính, 0 với trụ.</summary>
        public byte Variant { get; set; }

        public string OwnerName { get; set; }

        public float X { get; set; }

        public float Y { get; set; }

        public float Facing { get; set; }

        public float Radius { get; set; }

        public float Health { get; set; }

        public float MaxHealth { get; set; }

        public byte State { get; set; }

        /// <summary>Thời gian còn lại của việc đang làm: hồi sinh khi chết, kênh về nhà khi đang về.</summary>
        public float TimerRemaining { get; set; }

        /// <summary>Bit trạng thái: 1 bị hất tung, 2 bị làm chậm, 4 có khiên, 8 bị thiêu đốt, 16 mang dấu Q.</summary>
        public byte StatusFlags { get; set; }

        public float Shield { get; set; }

        public void Write(PacketWriter writer)
        {
            writer.WriteInt32(Id);
            writer.WriteByte(Kind);
            writer.WriteByte(Team);
            writer.WriteByte(Variant);
            writer.WriteString(OwnerName);
            writer.WriteFloat(X);
            writer.WriteFloat(Y);
            writer.WriteFloat(Facing);
            writer.WriteFloat(Radius);
            writer.WriteFloat(Health);
            writer.WriteFloat(MaxHealth);
            writer.WriteByte(State);
            writer.WriteFloat(TimerRemaining);
            writer.WriteByte(StatusFlags);
            writer.WriteFloat(Shield);
        }

        public static UnitSnapshot Read(PacketReader reader)
        {
            UnitSnapshot unit = new UnitSnapshot();
            unit.Id = reader.ReadInt32();
            unit.Kind = reader.ReadByte();
            unit.Team = reader.ReadByte();
            unit.Variant = reader.ReadByte();
            unit.OwnerName = reader.ReadString();
            unit.X = reader.ReadFloat();
            unit.Y = reader.ReadFloat();
            unit.Facing = reader.ReadFloat();
            unit.Radius = reader.ReadFloat();
            unit.Health = reader.ReadFloat();
            unit.MaxHealth = reader.ReadFloat();
            unit.State = reader.ReadByte();
            unit.TimerRemaining = reader.ReadFloat();
            unit.StatusFlags = reader.ReadByte();
            unit.Shield = reader.ReadFloat();
            return unit;
        }
    }
}
