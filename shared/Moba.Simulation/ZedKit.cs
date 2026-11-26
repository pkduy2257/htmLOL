namespace Moba.Simulation
{
    /// <summary>
    /// Số liệu bộ chiêu của Zed theo bản 26.22 (Data Dragon 16.22.1, trang tướng chính thức): năng lượng 200, hồi 10 mỗi giây; Phi Tiêu
    /// Sắc Lẻm ném ba phía cùng lúc khi có phân thân; Phân Thân Bóng Tối đặt và đổi chỗ; Đường Kiếm Bóng Tối quét quanh người và phân thân;
    /// Dấu Ấn Tử Thần lướt tới tướng địch, khắc dấu 3 giây rồi nổ. Chỗ game gốc không công bố con số (sát thương nền của dấu nổ, tốc độ làm chậm)
    /// thì dùng số của dự án và ghi ở từng hằng số. Bậc kỹ năng tính từ 1; mảng có 5 phần tử cho Q, W, E và 3 phần tử cho R.
    /// </summary>
    public static class ZedKit
    {
        public const float MaxEnergy = 200f;
        public const float EnergyRegenPerSecond = 10f;

        // ----- Nội tại: Khinh Thường Kẻ Yếu -----

        /// <summary>Đòn đánh thường lên tướng dưới nửa máu gây thêm sát thương phép bằng phần trăm máu tối đa của mục tiêu: 6% (cấp 1), 8% (cấp 7), 10% (cấp 17).</summary>
        public const float PassiveHealthThreshold = 0.5f;
        public const float PassiveCooldownSeconds = 10f;

        public static float PassiveRatio(int level)
        {
            if (level >= 17)
            {
                return 0.10f;
            }
            if (level >= 7)
            {
                return 0.08f;
            }
            return 0.06f;
        }

        // ----- Q: Phi Tiêu Sắc Lẻm (Patch 26.23) -----
        public static readonly float[] QCost = new float[] { 75f, 70f, 65f, 60f, 55f };
        public const float QCooldown = 6f;
        public static readonly float[] QDamage = new float[] { 80f, 115f, 150f, 185f, 220f };
        public const float QBonusAdRatio = 1.10f;
        public const float QRange = 925f;
        public const float QSpeed = 1700f;
        public const float QHalfWidth = 50f;

        /// <summary>Kẻ địch thứ hai trở đi mà cùng một phi tiêu bay xuyên qua chịu 60% sát thương.</summary>
        public const float QPassthroughRatio = 0.6f;

        /// <summary>Phi tiêu phụ (từ phân thân/Zed) trúng cùng mục tiêu đã trúng Q trong cùng lần tung miễn phạt xuyên và gây 75% sát thương đầy đủ (Patch 26.23).</summary>
        public const float QSubsequentSameTargetRatio = 0.75f;

        // ----- W: Phân Thân Bóng Tối -----
        public static readonly float[] WCost = new float[] { 40f, 35f, 30f, 25f, 20f };
        public static readonly float[] WCooldown = new float[] { 20f, 19f, 18f, 17f, 16f };
        public const float WRange = 650f;
        public const float WSwapMaxRange = 1950f;
        public const float WShadowSeconds = 5.25f;

        /// <summary>Nội tại của W: cùng một chiêu trúng một kẻ địch bằng hai phi tiêu hoặc hai nhát quét thì hồi năng lượng này.</summary>
        public static readonly float[] WEnergyRestore = new float[] { 30f, 35f, 40f, 45f, 50f };

        // ----- E: Đường Kiếm Bóng Tối (Patch 26.23) -----
        public const float ECost = 40f;
        public static readonly float[] ECooldown = new float[] { 5f, 4.5f, 4f, 3.5f, 3f };
        public static readonly float[] EDamage = new float[] { 65f, 90f, 115f, 140f, 165f };
        public const float EBonusAdRatio = 0.65f;
        public const float ERadius = 290f;

        /// <summary>Làm chậm của nhát quét phân thân: một nhát 20-40%, giao thoa >=2 vòng nhân 1.5x (30-60%) trong 1.5s.</summary>
        public static readonly float[] ESlow = new float[] { 0.2f, 0.25f, 0.3f, 0.35f, 0.4f };
        public const float ESlowStackMultiplier = 1.5f;
        public const float ESlowSeconds = 1.5f;

        /// <summary>Mỗi tướng địch trúng nhát quét của chính Zed giảm hồi chiêu W đi 3 giây (Patch 26.23).</summary>
        public const float EWCooldownReduction = 3f;

        // ----- R: Dấu Ấn Tử Thần (Patch 26.23) -----
        public static readonly float[] RCooldown = new float[] { 120f, 110f, 100f };
        public const float RRange = 625f;
        public const float RMarkSeconds = 3f;
        public const float RShadowSeconds = 6f;

        /// <summary>Thời gian biến mất không thể bị chọn làm mục tiêu (0.75s) và độ trễ trước khi bấm R2 đổi chỗ.</summary>
        public const float RUntargetableSeconds = 0.75f;
        public const float RSwapDelaySeconds = 0.5f;

        /// <summary>Khi dấu nổ: 100% tổng AD + 25/40/55% tổng sát thương thô (Pre-Mitigation) đã gây trong 3s (Patch 26.23).</summary>
        public const float RPopAdRatio = 1.0f;
        public static readonly float[] RDamageAmp = new float[] { 0.25f, 0.40f, 0.55f };
    }
}
