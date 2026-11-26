namespace Moba.Simulation
{
    /// <summary>
    /// Đạn bay theo đường thẳng của kỹ năng nhắm hướng. Trúng đơn vị đối phương đầu tiên trên đường đi thì dừng
    /// (lính chắn được), bay hết tầm thì biến mất.
    /// </summary>
    public sealed class Projectile
    {
        public int Id { get; set; }

        public int OwnerId { get; set; }

        public Team Team { get; set; }

        public AbilitySlot Slot { get; set; }

        public Vec2 Position { get; set; }

        /// <summary>Hướng bay, độ dài 1.</summary>
        public Vec2 Direction { get; set; }

        public float Speed { get; set; }

        public float RangeRemaining { get; set; }

        /// <summary>Nửa bề ngang của đạn; trúng khi khoảng cách tới tâm đơn vị nhỏ hơn bán kính đơn vị cộng giá trị này.</summary>
        public float HalfWidth { get; set; }

        /// <summary>Loại đạn: quyết định cách xử lý khi trúng và hình vẽ phía client.</summary>
        public ProjectileKind Kind { get; set; } = ProjectileKind.SonicWave;

        /// <summary>Đạn xuyên: trúng ai cũng bay tiếp tới hết tầm (lốc xoáy của Yasuo, phi tiêu của Zed).</summary>
        public bool Pierce { get; set; }

        /// <summary>Sát thương gốc đã tính lúc bắn (đạn xuyên dùng giá trị này khi trúng).</summary>
        public float Damage { get; set; }

        /// <summary>Mã lần ném: các phi tiêu của Zed và phân thân trong cùng một lần Q chung một mã.</summary>
        public int CastId { get; set; }

        /// <summary>Các đơn vị đạn này đã trúng, để không trúng hai lần.</summary>
        public System.Collections.Generic.List<int> HitIds { get; } = new System.Collections.Generic.List<int>();
    }

    /// <summary>Loại đạn bay. Số được gửi qua mạng, chỉ thêm mới.</summary>
    public enum ProjectileKind : byte
    {
        /// <summary>Sóng âm của Q Lee Sin: dừng ở đơn vị đầu tiên.</summary>
        SonicWave = 1,

        /// <summary>Lốc xoáy của Q lần ba của Yasuo: xuyên, gây sát thương và hất tung.</summary>
        Tornado = 2,

        /// <summary>Phi tiêu của Zed và phân thân: xuyên, kẻ địch đầu tiên chịu trọn sát thương.</summary>
        Shuriken = 3
    }
}
