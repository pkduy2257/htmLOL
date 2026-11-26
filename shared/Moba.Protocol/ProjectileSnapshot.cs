namespace Moba.Protocol
{
    /// <summary>
    /// Đạn đang bay trong nhịp: vị trí, hướng và ô kỹ năng đã bắn ra nó.
    /// </summary>
    public sealed class ProjectileSnapshot
    {
        public int Id { get; set; }

        public byte Team { get; set; }

        public byte Slot { get; set; }

        /// <summary>Loại đạn (<c>ProjectileKind</c>): sóng âm, lốc xoáy, phi tiêu; để client chọn hình vẽ.</summary>
        public byte Kind { get; set; }

        public float X { get; set; }

        public float Y { get; set; }

        public float DirectionX { get; set; }

        public float DirectionY { get; set; }

        public void Write(PacketWriter writer)
        {
            writer.WriteInt32(Id);
            writer.WriteByte(Team);
            writer.WriteByte(Slot);
            writer.WriteByte(Kind);
            writer.WriteFloat(X);
            writer.WriteFloat(Y);
            writer.WriteFloat(DirectionX);
            writer.WriteFloat(DirectionY);
        }

        public static ProjectileSnapshot Read(PacketReader reader)
        {
            ProjectileSnapshot projectile = new ProjectileSnapshot();
            projectile.Id = reader.ReadInt32();
            projectile.Team = reader.ReadByte();
            projectile.Slot = reader.ReadByte();
            projectile.Kind = reader.ReadByte();
            projectile.X = reader.ReadFloat();
            projectile.Y = reader.ReadFloat();
            projectile.DirectionX = reader.ReadFloat();
            projectile.DirectionY = reader.ReadFloat();
            return projectile;
        }
    }
}
