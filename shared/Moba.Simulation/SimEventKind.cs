namespace Moba.Simulation
{
    /// <summary>
    /// Sự kiện xảy ra trong một nhịp, gửi xuống client để chạy hoạt ảnh, hiệu ứng và hiện số sát thương.
    /// </summary>
    public enum SimEventKind : byte
    {
        AttackStarted = 1,
        AttackLanded = 2,
        Died = 3,
        Respawned = 4,
        RecallStarted = 5,
        RecallCancelled = 6,
        RecallCompleted = 7,

        /// <summary>Tướng lên cấp; Amount là cấp mới.</summary>
        LevelUp = 8,

        /// <summary>Tướng nhận vàng từ hạ gục; Amount là số vàng.</summary>
        GoldGained = 9,

        /// <summary>Một đợt lính mới vừa ra.</summary>
        WaveSpawned = 10,

        /// <summary>Tướng dùng kỹ năng; Amount là ô kỹ năng (0-3), cộng 10 nếu là lần bấm thứ hai.</summary>
        AbilityCast = 11,

        /// <summary>Kỹ năng gây sát thương; Amount là lượng sát thương sau giảm.</summary>
        AbilityHit = 12,

        /// <summary>Đơn vị bị hất tung hoặc đẩy lùi.</summary>
        Airborne = 13,

        /// <summary>Đơn vị nhận khiên; Amount là độ dày khiên.</summary>
        Shielded = 14,

        /// <summary>Tướng Tốc Biến.</summary>
        Flashed = 15,

        /// <summary>Tướng bị Thiêu Đốt.</summary>
        Ignited = 16,

        /// <summary>Có mắt mới được cắm.</summary>
        WardPlaced = 17,

        /// <summary>Một ngọc bổ trợ phát huy tác dụng; Amount là mã ngọc, SourceId là chủ ngọc, TargetId là nạn nhân (0 nếu không có).</summary>
        RuneTriggered = 18,

        /// <summary>Tường Gió chặn một đạn hoặc một đòn đánh xa: SourceId là tường, TargetId là chủ đạn, Amount là ô kỹ năng của đạn (0 nếu là đòn đánh thường).</summary>
        Blocked = 19,

        /// <summary>Dấu Ấn Tử Thần khắc lên mục tiêu: SourceId là Zed, TargetId là nạn nhân, Amount là số giây của dấu.</summary>
        Marked = 20,

        /// <summary>Dấu Ấn Tử Thần phát nổ: SourceId là nạn nhân, TargetId là Zed, Amount là sát thương.</summary>
        MarkDetonated = 21,

        /// <summary>Phép Hồi Máu: SourceId là người dùng, TargetId là đồng minh được hồi (0 nếu không có), Amount là lượng máu hồi cho người dùng.</summary>
        Healed = 22,

        /// <summary>Hồi cộng dồn của Yasuo thay đổi hoặc lá chắn Nhịp kích hoạt; SourceId là Yasuo, Amount là độ dày lá chắn.</summary>
        FlowShield = 23,

        /// <summary>A basic attack or Yasuo Q landed as a Critical Strike; SourceId=attacker, TargetId=victim, Amount=damage.</summary>
        CriticalStrike = 24,

        /// <summary>An item unique passive or active triggered (TargetId = ItemId, SourceId = owner, Amount = shield/damage/duration).</summary>
        ItemTriggered = 25,

        /// <summary>A turret plate was destroyed; SourceId=killer, TargetId=tower, Amount=gold rewarded (125g).</summary>
        TurretPlateDestroyed = 26,

        /// <summary>Tactical ping placed on map; SourceId=sender, TargetId=encoded grid position (X*10000 + (Y+3000)), Amount=ping kind (1..4).</summary>
        Ping = 27,

        /// <summary>Guardian Angel revival triggered; SourceId=champion, Amount=restored health.</summary>
        GuardianAngelRevive = 28,

        /// <summary>Champion innate passive hit triggered (e.g. Zed Contempt for the Weak); SourceId=caster, TargetId=victim, Amount=damage.</summary>
        PassiveProc = 29,

        /// <summary>Magic damage dealt (displays authentic League purple-blue Magic Floating Combat Text).</summary>
        MagicDamageHit = 30,

        /// <summary>True damage dealt (displays authentic League crisp white True Damage Floating Combat Text).</summary>
        TrueDamageHit = 31,

        /// <summary>Notable heal applied from runes/lifesteal/items (displays authentic League green +HP Floating Combat Text).</summary>
        HealApplied = 32
    }
}
