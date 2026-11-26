namespace Moba.Simulation
{
    /// <summary>
    /// Một lệnh của người chơi: đi, đánh, dừng, về nhà, dùng kỹ năng, nâng kỹ năng, phép bổ trợ, cắm mắt.
    /// </summary>
    public sealed class PlayerCommand
    {
        public CommandKind Kind { get; set; }

        /// <summary>Điểm nhắm: điểm đến khi đi, hướng hoặc điểm rơi của kỹ năng, chỗ cắm mắt.</summary>
        public Vec2 Point { get; set; }

        /// <summary>Mã đơn vị mục tiêu: đánh, kỹ năng chọn mục tiêu, Thiêu Đốt.</summary>
        public int TargetId { get; set; }

        /// <summary>Ô kỹ năng với lệnh Ability và LevelUpAbility.</summary>
        public AbilitySlot Slot { get; set; }
    }
}
