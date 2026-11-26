namespace Moba.Simulation
{
    /// <summary>
    /// Lệnh người chơi gửi cho tướng của mình. Server kiểm tra rồi mới áp dụng; client không tự đổi trạng thái.
    /// </summary>
    public enum CommandKind : byte
    {
        Move = 1,
        Attack = 2,
        Stop = 3,
        Recall = 4,

        /// <summary>Dùng kỹ năng ở ô Slot, nhắm vào Point hoặc TargetId tùy kỹ năng.</summary>
        Ability = 5,

        /// <summary>Cộng một điểm kỹ năng vào ô Slot.</summary>
        LevelUpAbility = 6,

        /// <summary>Tốc Biến tới Point (tối đa 400 đơn vị).</summary>
        Flash = 7,

        /// <summary>Thiêu Đốt tướng đối phương TargetId.</summary>
        Ignite = 8,

        /// <summary>Cắm mắt tại Point.</summary>
        PlaceWard = 9,

        /// <summary>Mua món có mã TargetId (chỉ ở bệ đá hoặc khi chờ hồi sinh).</summary>
        BuyItem = 10,

        /// <summary>Bán món ở ô TargetId (0-5) của túi đồ.</summary>
        SellItem = 11,

        /// <summary>Dùng món ở ô TargetId (0-5), hiện chỉ có bình máu.</summary>
        UseItem = 12,

        /// <summary>Hồi Máu: hồi cho mình và đồng minh là tướng trong tầm (nếu có).</summary>
        Heal = 13,

        /// <summary>Practice Tool: add +1000 gold to the player's champion.</summary>
        PracticeAddGold = 14,

        /// <summary>Practice Tool: immediately grant +1 champion level.</summary>
        PracticeLevelUp = 15,

        /// <summary>Practice Tool: toggle zero-cooldown mode and refresh all cooldowns/health/energy.</summary>
        PracticeToggleZeroCooldowns = 16,

        /// <summary>Practice Tool: spawn or relocate a target dummy at the aimed point.</summary>
        PracticeSpawnDummy = 17,

        /// <summary>Practice Tool: immediately spawn a fresh minion wave for both teams.</summary>
        PracticeSpawnWave = 18,

        /// <summary>Undo the most recent shop purchase or sale made while at the fountain.</summary>
        UndoShop = 19,

        /// <summary>Send a tactical map ping at Point (TargetId = PingKind: 1 OnMyWay, 2 Danger, 3 Assist, 4 Missing).</summary>
        Ping = 20,

        /// <summary>Practice Tool: toggle continuous auto-refresh of HP, Energy, and Yasuo Flow.</summary>
        PracticeToggleAutoRefresh = 21,

        /// <summary>Practice Tool: teleport champion immediately to the aimed ground Point (Shift+S).</summary>
        PracticeTeleport = 22,

        /// <summary>Practice Tool: add +10 Armor and +10 Magic Resist to all active Target Dummies.</summary>
        PracticeBuffDummies = 23,

        /// <summary>Practice Tool: remove all active Target Dummies.</summary>
        PracticeClearDummies = 24,

        /// <summary>Practice Tool: toggle automatic minion wave spawning on/off.</summary>
        PracticeToggleMinions = 25,

        /// <summary>Practice Tool: fast-forward match clock, passive gold, and waves by +30 seconds.</summary>
        PracticeFastForward30s = 26,

        /// <summary>Practice Tool: fully reset structures, minions, gold, level, and clock back to 00:00.</summary>
        PracticeResetMatch = 27
    }
}
