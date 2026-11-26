namespace Moba.Protocol
{
    /// <summary>
    /// Chỉ số của một tướng trong nhịp: kinh tế (cấp, kinh nghiệm, vàng, lính, hạ gục, chết)
    /// và kỹ năng (năng lượng, bậc và hồi chiêu từng ô, lần bấm hai đang chờ, phép bổ trợ, mắt).
    /// </summary>
    public sealed class ChampionStatsSnapshot
    {
        public int UnitId { get; set; }

        public byte Level { get; set; }

        public float Experience { get; set; }

        /// <summary>Tổng kinh nghiệm cần để lên cấp kế tiếp.</summary>
        public float ExperienceForNextLevel { get; set; }

        public int Gold { get; set; }

        public int CreepScore { get; set; }

        public int Kills { get; set; }

        public int Deaths { get; set; }

        public float Energy { get; set; }

        public float MaxEnergy { get; set; }

        /// <summary>Bậc của Q, W, E, R.</summary>
        public byte[] AbilityRanks { get; set; } = new byte[4];

        /// <summary>Giây hồi chiêu còn lại của Q, W, E, R.</summary>
        public float[] AbilityCooldowns { get; set; } = new float[4];

        /// <summary>Bit i bật khi ô i đang chờ lần bấm thứ hai.</summary>
        public byte RecastMask { get; set; }

        public byte UnspentSkillPoints { get; set; }

        public float FlashCooldown { get; set; }

        public float IgniteCooldown { get; set; }

        public byte WardCharges { get; set; }

        /// <summary>Mã món ở 6 ô túi đồ (0 là trống).</summary>
        public byte[] Inventory { get; set; } = new byte[6];

        /// <summary>Số cái trong từng ô (bình máu xếp chồng).</summary>
        public byte[] InventoryCounts { get; set; } = new byte[6];

        /// <summary>Đang đứng ở chỗ mua bán được (bệ đá phe mình hoặc đang chờ hồi sinh).</summary>
        public bool CanShop { get; set; }

        /// <summary>Thanh Nhịp của Yasuo (0 tới 100); các tướng khác luôn 0.</summary>
        public float Flow { get; set; }

        /// <summary>Số tầng Tụ Bão của Q và số tầng sát thương của E của Yasuo (0 tới 2).</summary>
        public byte WindStacks { get; set; }

        public byte SweepStacks { get; set; }

        /// <summary>Phép bổ trợ ở ô D và ô F (giá trị <c>SummonerSpell</c>: 1 Tốc Biến, 2 Thiêu Đốt, 3 Hồi Máu) và hồi chiêu Hồi Máu.</summary>
        public byte SpellD { get; set; }

        public byte SpellF { get; set; }

        public float HealCooldown { get; set; }

        /// <summary>True when at least one shop buy/sell transaction can be undone at fountain.</summary>
        public bool CanUndo { get; set; }

        /// <summary>Effective critical strike chance in whole percent (0-100, includes Yasuo 2x passive).</summary>
        public byte CritChancePercent { get; set; }

        /// <summary>Total flat Lethality from equipped items.</summary>
        public byte Lethality { get; set; }

        /// <summary>Remaining cooldown in seconds for Youmuu's Ghostblade active (0 if ready).</summary>
        public float YoumuuCooldown { get; set; }

        public void Write(PacketWriter writer)
        {
            writer.WriteInt32(UnitId);
            writer.WriteByte(Level);
            writer.WriteFloat(Experience);
            writer.WriteFloat(ExperienceForNextLevel);
            writer.WriteInt32(Gold);
            writer.WriteInt32(CreepScore);
            writer.WriteInt32(Kills);
            writer.WriteInt32(Deaths);
            writer.WriteFloat(Energy);
            writer.WriteFloat(MaxEnergy);
            for (int index = 0; index < 4; index++)
            {
                writer.WriteByte(AbilityRanks[index]);
                writer.WriteFloat(AbilityCooldowns[index]);
            }
            writer.WriteByte(RecastMask);
            writer.WriteByte(UnspentSkillPoints);
            writer.WriteFloat(FlashCooldown);
            writer.WriteFloat(IgniteCooldown);
            writer.WriteByte(WardCharges);
            for (int index = 0; index < 6; index++)
            {
                writer.WriteByte(Inventory[index]);
                writer.WriteByte(InventoryCounts[index]);
            }
            writer.WriteBool(CanShop);
            writer.WriteFloat(Flow);
            writer.WriteByte(WindStacks);
            writer.WriteByte(SweepStacks);
            writer.WriteByte(SpellD);
            writer.WriteByte(SpellF);
            writer.WriteFloat(HealCooldown);
            writer.WriteBool(CanUndo);
            writer.WriteByte(CritChancePercent);
            writer.WriteByte(Lethality);
            writer.WriteFloat(YoumuuCooldown);
        }

        public static ChampionStatsSnapshot Read(PacketReader reader)
        {
            ChampionStatsSnapshot stats = new ChampionStatsSnapshot();
            stats.UnitId = reader.ReadInt32();
            stats.Level = reader.ReadByte();
            stats.Experience = reader.ReadFloat();
            stats.ExperienceForNextLevel = reader.ReadFloat();
            stats.Gold = reader.ReadInt32();
            stats.CreepScore = reader.ReadInt32();
            stats.Kills = reader.ReadInt32();
            stats.Deaths = reader.ReadInt32();
            stats.Energy = reader.ReadFloat();
            stats.MaxEnergy = reader.ReadFloat();
            for (int index = 0; index < 4; index++)
            {
                stats.AbilityRanks[index] = reader.ReadByte();
                stats.AbilityCooldowns[index] = reader.ReadFloat();
            }
            stats.RecastMask = reader.ReadByte();
            stats.UnspentSkillPoints = reader.ReadByte();
            stats.FlashCooldown = reader.ReadFloat();
            stats.IgniteCooldown = reader.ReadFloat();
            stats.WardCharges = reader.ReadByte();
            for (int index = 0; index < 6; index++)
            {
                stats.Inventory[index] = reader.ReadByte();
                stats.InventoryCounts[index] = reader.ReadByte();
            }
            stats.CanShop = reader.ReadBool();
            stats.Flow = reader.ReadFloat();
            stats.WindStacks = reader.ReadByte();
            stats.SweepStacks = reader.ReadByte();
            stats.SpellD = reader.ReadByte();
            stats.SpellF = reader.ReadByte();
            stats.HealCooldown = reader.ReadFloat();
            stats.CanUndo = reader.ReadBool();
            stats.CritChancePercent = reader.ReadByte();
            stats.Lethality = reader.ReadByte();
            stats.YoumuuCooldown = reader.ReadFloat();
            return stats;
        }
    }
}
