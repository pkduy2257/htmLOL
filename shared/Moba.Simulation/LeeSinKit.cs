namespace Moba.Simulation
{
    /// <summary>
    /// Số liệu bộ chiêu của Lee Sin trong dự án. Cơ chế giống tướng gốc (năng lượng, chiêu bấm hai lần,
    /// lướt tới mắt, đá lùi), còn con số là của dự án và sẽ cân bằng lại khi chơi thử.
    /// Bậc kỹ năng tính từ 1; mảng có 5 phần tử cho Q, W, E và 3 phần tử cho R.
    /// </summary>
    public static class LeeSinKit
    {
        public const float MaxEnergy = 200f;
        public const float EnergyRegenPerSecond = 10f;

        /// <summary>Thời gian được bấm lần hai sau khi dùng lần một.</summary>
        public const float RecastWindowSeconds = 3f;

        /// <summary>Nội tại Loạn Đả (Patch 26.21): 2 đòn đánh đầu nhận +40% AS, hồi 20/25/30 (đòn 1) và 10/12.5/15 (đòn 2) nội năng ở cấp 1/7/13.</summary>
        public const int FlurryAttacks = 2;
        public const float FlurryAttackSpeedBonus = 0.4f;
        public const float FlurryEnergyPerHit = 20f;
        public const float FlurryDurationSeconds = 3f;

        public static float FlurryEnergyRestore(int level, bool isFirstHit)
        {
            float baseRestore = level >= 13 ? 30f : (level >= 7 ? 25f : 20f);
            return isFirstHit ? baseRestore : baseRestore * 0.5f;
        }

        // ----- Q: đạn sóng âm, trúng thì đánh dấu; lần hai lướt tới mục tiêu bị đánh dấu -----
        public static readonly float[] QCooldown = new float[] { 10f, 9f, 8f, 7f, 6f };
        public static readonly float[] QDamage = new float[] { 55f, 80f, 105f, 130f, 155f };
        public const float QBonusAdRatio = 1.15f;
        public const float QEnergyCost = 50f;
        public const float Q2EnergyCost = 25f;
        public const float QRange = 1200f;
        public const float QSpeed = 1800f;
        public const float QHalfWidth = 60f;
        public const float QMarkSeconds = 3f;
        public const float Q2MaxRange = 1300f;
        public const float Q2DashSpeed = 1350f;

        /// <summary>Lần hai cộng thêm phần trăm máu đã mất của mục tiêu.</summary>
        public const float Q2MissingHealthRatio = 0.08f;

        // ----- W: Hộ Thể / Kiên Định (Patch 26.21) -----
        public const float WCooldown = 8f;
        public const float WAllyChampionCooldownRefundRatio = 0.5f;
        public static readonly float[] WShield = new float[] { 50f, 100f, 150f, 200f, 250f };
        public const float WShieldSeconds = 2f;
        public const float WEnergyCost = 50f;
        public const float W2EnergyCost = 25f;
        public const float WRange = 700f;
        public const float WDashSpeed = 1350f;
        public static readonly float[] W2Lifesteal = new float[] { 0.10f, 0.14f, 0.18f, 0.22f, 0.26f };
        public const float W2Seconds = 4f;

        // ----- E: Địa Chấn / Dư Chấn (Patch 26.21) -----
        public static readonly float[] ECooldown = new float[] { 8f, 8f, 8f, 8f, 8f };
        public static readonly float[] EDamage = new float[] { 35f, 60f, 85f, 110f, 135f };
        public const float EBonusAdRatio = 1.0f;
        public const float EEnergyCost = 50f;
        public const float E2EnergyCost = 25f;
        public const float ERadius = 450f;
        public const float E2Radius = 850f;
        public static readonly float[] E2Slow = new float[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f };
        public const float E2SlowSeconds = 4f;

        // ----- R: Nộ Long Cước (Patch 26.21: 150 / 350 / 550 + 200% Bonus AD) -----
        public static readonly float[] RCooldown = new float[] { 110f, 85f, 60f };
        public static readonly float[] RDamage = new float[] { 150f, 350f, 550f };
        public const float RBonusAdRatio = 2.0f;
        public const float RRange = 375f;
        public const float RKnockbackDistance = 800f;
        public const float RKnockbackSeconds = 0.25f;
        public const float RCollisionKnockupSeconds = 1f;
        /// <summary>Bonus physical damage to collided enemies equal to 12/15/18% of the kicked champion's bonus HP (official LoL).</summary>
        public static readonly float[] RCollisionBonusHpRatio = new float[] { 0.12f, 0.15f, 0.18f };

        // ----- Phép bổ trợ và mắt -----
        public const float FlashDistance = 400f;
        public const float FlashCooldown = 300f;
        public const float IgniteRange = 600f;
        public const float IgniteCooldown = 180f;
        public const float IgniteDuration = 5f;
        public const float WardRange = 600f;
        public const int WardMaxCharges = 2;
        public const float WardRechargeSeconds = 60f;
        public const float WardLifetimeSeconds = 90f;
        public const float WardRadius = 30f;

        /// <summary>
        /// Tổng sát thương chuẩn của Thiêu Đốt, tăng theo cấp người dùng: 70 ở cấp 1 đến 410 ở cấp 18 như game gốc.
        /// </summary>
        public static float IgniteTotalDamage(int level)
        {
            return 50f + 20f * level;
        }

        /// <summary>
        /// Bậc tối đa của ô kỹ năng ở một cấp: Q, W, E tối đa 5 và không vượt nửa cấp làm tròn lên;
        /// R mở ở cấp 6, 11, 16.
        /// </summary>
        public static int MaxRankAt(AbilitySlot slot, int level)
        {
            if (slot == AbilitySlot.R)
            {
                if (level >= 16)
                {
                    return 3;
                }
                if (level >= 11)
                {
                    return 2;
                }
                if (level >= 6)
                {
                    return 1;
                }
                return 0;
            }
            int cap = (level + 1) / 2;
            if (cap > 5)
            {
                cap = 5;
            }
            return cap;
        }
    }
}
