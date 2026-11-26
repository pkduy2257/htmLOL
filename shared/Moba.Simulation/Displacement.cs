namespace Moba.Simulation
{
    /// <summary>
    /// Đơn vị đang bị dời chỗ: lướt theo kỹ năng của chính mình, bị đẩy lùi hoặc bị hất tung tại chỗ.
    /// Trong lúc này đơn vị không đi, không đánh, không dùng kỹ năng được.
    /// </summary>
    public sealed class Displacement
    {
        public Vec2 From { get; set; }

        public Vec2 To { get; set; }

        /// <summary>Thời gian dời chỗ theo thời gian cố định (đẩy lùi, hất tung). 0 nếu lướt theo tốc độ.</summary>
        public float Duration { get; set; }

        /// <summary>Tốc độ lướt khi lướt tới một đơn vị (Duration bằng 0).</summary>
        public float Speed { get; set; }

        public float Elapsed { get; set; }

        /// <summary>Bị hất tung hoặc đẩy lùi (khác với tự lướt).</summary>
        public bool Airborne { get; set; }

        /// <summary>Lướt tới một đơn vị: điểm đến bám theo đơn vị đó trong lúc lướt.</summary>
        public int FollowTargetId { get; set; }

        /// <summary>Việc làm khi tới nơi: gây sát thương lần hai của Q, nhận khiên của W.</summary>
        public DisplacementPurpose Purpose { get; set; }

        /// <summary>Đơn vị gây ra cú đẩy (để tính sát thương va chạm của chiêu cuối).</summary>
        public int SourceId { get; set; }

        /// <summary>Các đơn vị đã bị va trúng trong cú đẩy này, để không va trúng hai lần.</summary>
        public System.Collections.Generic.List<int> AlreadyHit { get; } = new System.Collections.Generic.List<int>();
    }

    public enum DisplacementPurpose : byte
    {
        None = 0,
        ResonateStrike = 1,
        GuardianDash = 2,
        Kicked = 3,

        /// <summary>Quét Kiếm của Yasuo: lướt một quãng cố định; trong lúc lướt vẫn dùng Q được (Q thành hình tròn).</summary>
        SweepingBlade = 4
    }
}
