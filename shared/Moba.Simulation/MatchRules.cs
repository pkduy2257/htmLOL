namespace Moba.Simulation
{
    /// <summary>
    /// Luật của một trận: điều kiện thắng do chủ phòng chọn và các tùy chọn để test tách riêng từng phần.
    /// </summary>
    public sealed class MatchRules
    {
        public const float RecallDuration = 8f;
        public const int CreepScoreToWin = 100;

        public bool FirstBloodWins { get; set; } = true;

        public bool CreepScore100Wins { get; set; } = true;

        public bool FirstTowerWins { get; set; } = true;

        /// <summary>Tắt để test chỉ có tướng, không bị lính chen vào.</summary>
        public bool SpawnMinions { get; set; } = true;

        /// <summary>Tắt để test chỉ có tướng, không bị trụ bắn.</summary>
        public bool SpawnTowers { get; set; } = true;

        /// <summary>
        /// When true, spawns the full 7-structure mid lane progression per team
        /// (T1 -> T2 -> T3 -> Inhibitor -> 2 Nexus Turrets -> Nexus) with sequential invulnerability.
        /// Defaults to false so legacy 1-tower unit tests remain unaffected.
        /// </summary>
        public bool SpawnBaseStructures { get; set; } = false;

        /// <summary>Enables Practice Tool sandbox commands (gold, level up, zero cooldowns, target dummies).</summary>
        public bool PracticeMode { get; set; } = false;

        /// <summary>Runtime toggle for zero-cooldown mode inside Practice Tool.</summary>
        public bool ZeroCooldowns { get; set; } = false;

        /// <summary>Runtime toggle for continuous HP/Energy/Flow auto-refresh inside Practice Tool.</summary>
        public bool PracticeAutoRefresh { get; set; } = false;

        /// <summary>Runtime toggle to pause/resume automatic minion wave spawning inside Practice Tool.</summary>
        public bool PracticePauseMinions { get; set; } = false;

        /// <summary>
        /// When true, enables LoL advanced lane economy: T1 Turret Plating (5 plates, 125g each, first 14 min) + Backdoor Armor,
        /// First Blood (+100g) & Shutdown Bounties, natural champion HP5 regeneration, and minion wave scaling.
        /// Defaults to false so legacy deterministic unit tests remain unaffected.
        /// </summary>
        public bool EnableAdvancedEconomy { get; set; } = false;
    }
}
