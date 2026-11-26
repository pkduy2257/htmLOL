namespace Moba.Simulation
{
    /// <summary>
    /// Trạng thái chạy của các ngọc trên một tướng: thời điểm hết hồi chiêu, bộ đếm, hiệu ứng đang bật, và hiệu ứng
    /// địch gây lên tướng này (thiêu đốt, đốt cháy, giảm sát thương). Mốc thời gian tính theo nhịp, 0 là chưa dùng.
    /// Chỉ <see cref="MatchSimulation"/> được đổi.
    /// </summary>
    public sealed class RuneState
    {
        // ----- Chuẩn Xác -----
        /// <summary>Số đòn đánh liên tiếp lên cùng một tướng (Sẵn Sàng Tấn Công), nhịp của đòn gần nhất và mục tiêu đang bị làm lộ.</summary>
        public int PressHits { get; set; }

        public long PressLastTick { get; set; }

        public int PressTargetId { get; set; }

        public long PressActiveUntil { get; set; }

        public int LethalStacks { get; set; }

        public long LethalUntil { get; set; }

        public int ConquerorStacks { get; set; }

        public long ConquerorUntil { get; set; }

        public float EnergizedCharge { get; set; }

        public long FleetSpeedUntil { get; set; }

        public Vec2 FleetLastPosition { get; set; }

        public bool HasFleetLastPosition { get; set; }

        public long PresenceCooldownUntil { get; set; }

        // ----- Áp Đảo -----
        public long ElectrocuteCooldownUntil { get; set; }

        public int ElectrocuteHits { get; set; }

        public long ElectrocuteFirstTick { get; set; }

        public long DarkHarvestCooldownUntil { get; set; }

        public int Souls { get; set; }

        public int HailAttacksLeft { get; set; }

        public long HailLastTick { get; set; }

        public long HailCooldownUntil { get; set; }

        public long CheapShotCooldownUntil { get; set; }

        public long TasteCooldownUntil { get; set; }

        public long SuddenImpactCooldownUntil { get; set; }

        public long SuddenImpactActiveUntil { get; set; }

        public int Mementos { get; set; }

        /// <summary>Số tướng địch đã tham gia hạ gục lần đầu (cộng dồn thợ săn).</summary>
        public int BountyStacks { get; set; }

        /// <summary>Mã các tướng địch đã tính cộng dồn thợ săn, để mỗi tướng chỉ tính một lần.</summary>
        public System.Collections.Generic.List<int> BountyVictimIds { get; } = new System.Collections.Generic.List<int>();

        // ----- Pháp Thuật -----
        public long CometCooldownUntil { get; set; }

        public float PhaseDamage { get; set; }

        public long PhaseWindowStart { get; set; }

        public long PhaseCooldownUntil { get; set; }

        public long PhaseActiveUntil { get; set; }

        public float ManaflowGained { get; set; }

        public long ManaflowCooldownUntil { get; set; }

        public long ManaflowNextRegenTick { get; set; }

        public long ScorchCooldownUntil { get; set; }

        // ----- Cảm Hứng -----
        public long FirstStrikeCooldownUntil { get; set; }

        public long FirstStrikeActiveUntil { get; set; }

        /// <summary>Nhịp cuối cùng tướng này gây hoặc chịu sát thương từ tướng địch.</summary>
        public long LastChampionCombatTick { get; set; }

        // ----- Kiên Định -----
        public long GraspCooldownUntil { get; set; }

        public long AftershockCooldownUntil { get; set; }

        public long AftershockActiveUntil { get; set; }

        /// <summary>Đang chờ hết thời gian tăng chống chịu để nổ gây sát thương phép.</summary>
        public bool AftershockExplodePending { get; set; }

        public long ShieldBashUntil { get; set; }

        public float ShieldBashDamage { get; set; }

        public int DemolishHits { get; set; }

        public long DemolishCooldownUntil { get; set; }

        public long SecondWindUntil { get; set; }

        public float SecondWindHealPerSecond { get; set; }

        public int BonePlatingHitsLeft { get; set; }

        public long BonePlatingUntil { get; set; }

        public long BonePlatingCooldownUntil { get; set; }

        public int MinionsAbsorbed { get; set; }

        public bool OvergrowthBonusGranted { get; set; }

        public long UnflinchingUntil { get; set; }

        /// <summary>Máu tối đa cộng thêm vĩnh viễn (Quyền Năng Bất Diệt, Lan Tràn).</summary>
        public float BonusHealth { get; set; }

        // ----- Hiệu ứng địch gây lên tướng này -----
        public long DeathfireStartTick { get; set; }

        public long DeathfireUntilTick { get; set; }

        public float DeathfirePerSecond { get; set; }

        public int DeathfireSourceId { get; set; }

        public long ScorchBurnAtTick { get; set; }

        public float ScorchBurnDamage { get; set; }

        public int ScorchSourceId { get; set; }

        // ----- Chỉ số tính lại mỗi nhịp từ ngọc -----
        public float Armor { get; set; }

        public float MagicResist { get; set; }

        public float MoveSpeedFlat { get; set; }

        public float MoveSpeedRatio { get; set; }

        public float AttackSpeedBase { get; set; }

        public float AdaptiveAttackDamage { get; set; }

        public float AbilityHaste { get; set; }

        public float UltimateHaste { get; set; }

        public float SlowResist { get; set; }
    }
}
