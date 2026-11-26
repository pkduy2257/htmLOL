using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Số liệu bộ chiêu của Yasuo theo bản 26.22 (Data Dragon 16.22.1, trang tướng chính thức). Cơ chế giống game gốc: Yasuo không có
    /// năng lượng mà có thanh Nhịp; Bão Kiếm đâm thẳng, cộng dồn Tụ Bão rồi bắn lốc xoáy hất tung; Tường Gió chặn đạn; Quét Kiếm lướt xuyên
    /// mục tiêu; Trăng Trối dịch chuyển tới tướng đang bị hất tung. Chỗ game gốc không công bố con số (tốc độ lấp đầy Nhịp, thời gian lướt)
    /// thì dùng số của dự án và ghi rõ ở từng hằng số. Bậc kỹ năng tính từ 1; mảng có 5 phần tử cho Q, W, E và 3 phần tử cho R.
    /// </summary>
    public static class YasuoKit
    {
        // ----- Nội tại: Đạo Của Lãng Khách -----

        /// <summary>Thanh Nhịp đầy ở mức này.</summary>
        public const float MaxFlow = 100f;

        /// <summary>Quãng đường đi (đơn vị) để đầy thanh Nhịp: 2400 đơn vị, chừng 7 giây chạy ở tốc độ gốc (số của dự án).</summary>
        public const float FlowDistanceForFull = 2400f;

        /// <summary>Thời gian lá chắn Nhịp tồn tại sau khi kích hoạt (Patch 26.22: 1.0s).</summary>
        public const float FlowShieldSeconds = 1.0f;

        /// <summary>Tốc độ đánh cộng thêm của Yasuo scale theo AS_ratio = 0.67 (Patch 26.22).</summary>
        public const float AttackSpeedRatio = 0.67f;

        /// <summary>Mỗi 1% tỉ lệ chí mạng vượt 100% chuyển hóa thành +0.5 Bonus AD.</summary>
        public const float ExcessCritToBonusAdPerPercent = 0.5f;

        /// <summary>Lá chắn Quyết Tâm từ 125 ở cấp 1 tới 600 ở cấp 18 (Patch 26.22).</summary>
        public static float FlowShield(int level)
        {
            int clamped = Math.Max(1, Math.Min(18, level));
            return 125f + (600f - 125f) * (clamped - 1) / 17f;
        }

        // ----- Q: Bão Kiếm -----
        public static readonly float[] QDamage = new float[] { 20f, 45f, 70f, 95f, 120f };

        /// <summary>Bản 26.22 đổi hệ số từ 105% xuống 100% tổng sức mạnh công kích.</summary>
        public const float QAdRatio = 1.0f;

        public const float QCooldown = 4f;

        /// <summary>Hồi chiêu Q giảm theo tốc độ đánh cộng thêm nhưng không dưới mức này.</summary>
        public const float QMinCooldown = 1.33f;

        public const float QRange = 475f;
        public const float QHalfWidth = 40f;

        /// <summary>Lốc xoáy của lần Q thứ ba: tầm, tốc độ bay, nửa bề ngang và thời gian hất tung.</summary>
        public const float QTornadoRange = 1000f;
        public const float QTornadoSpeed = 1200f;
        public const float QTornadoHalfWidth = 90f;
        public const float QKnockupSeconds = 0.75f;

        /// <summary>Khi Q lúc đang lướt bằng E thì quét hình tròn bán kính này quanh người.</summary>
        public const float QCircleRadius = 270f;

        public const int QMaxStacks = 2;
        public const float QStackSeconds = 6f;

        // ----- W: Tường Gió -----
        public static readonly float[] WCooldown = new float[] { 25f, 23f, 21f, 19f, 17f };
        public static readonly float[] WWidth = new float[] { 320f, 390f, 460f, 530f, 600f };
        public const float WStartDistance = 60f;
        public const float WDistance = 400f;
        public const float WTravelSeconds = 0.25f;
        public const float WSeconds = 4f;

        // ----- E: Quét Kiếm -----
        public static readonly float[] ECooldown = new float[] { 0.5f, 0.4f, 0.3f, 0.2f, 0.1f };
        public static readonly float[] EPerTargetSeconds = new float[] { 10f, 9f, 8f, 7f, 6f };
        public static readonly float[] EDamage = new float[] { 60f, 70f, 80f, 90f, 100f };
        public const float EBonusAdRatio = 0.2f;
        public const float ERange = 475f;

        /// <summary>Quãng lướt cố định và thời gian lướt (số của dự án: 0,4 giây).</summary>
        public const float EDashDistance = 475f;
        public const float EDashSeconds = 0.4f;

        /// <summary>Mỗi lần lướt cộng 25% sát thương cho lần lướt kế tiếp trong 6 giây, tối đa 2 tầng.</summary>
        public const float EBonusPerStack = 0.25f;
        public const int EMaxStacks = 2;
        public const float EStackSeconds = 6f;

        // ----- R: Trăng Trối -----
        public static readonly float[] RCooldown = new float[] { 70f, 50f, 30f };
        public static readonly float[] RDamage = new float[] { 200f, 350f, 500f };
        public const float RBonusAdRatio = 1.5f;
        public const float RRange = 1400f;

        /// <summary>Kẻ địch đang bị hất tung trong bán kính này quanh mục tiêu bị giữ thêm trên không.</summary>
        public const float RHoldRadius = 400f;
        public const float RHoldSeconds = 1f;

        /// <summary>After Last Breath, Yasuo's critical strikes ignore 60% of targets' bonus armor for 15 seconds (Patch 26.22).</summary>
        public const float RBonusArmorPenRatio = 0.60f;
        public const float RBonusArmorPenSeconds = 15f;

        /// <summary>Hồi chiêu Q: nhân với tỉ lệ tốc độ đánh gốc trên tốc độ đánh hiện tại (đánh nhanh thì Q hồi nhanh).</summary>
        public static float QCooldownFor(float baseAttackSpeed, float currentAttackSpeed)
        {
            if (currentAttackSpeed <= 0.01f)
            {
                return QCooldown;
            }
            float cooldown = QCooldown * baseAttackSpeed / currentAttackSpeed;
            if (cooldown < QMinCooldown)
            {
                return QMinCooldown;
            }
            if (cooldown > QCooldown)
            {
                return QCooldown;
            }
            return cooldown;
        }
    }
}
