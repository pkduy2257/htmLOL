namespace Moba.Simulation
{
    /// <summary>Individual slow effect entry so multiple slows never stack; only the strongest active slow applies.</summary>
    public struct SlowEffect
    {
        public float Strength;
        public long StartTick;
        public long EndTick;
        public bool Decaying;
    }

    /// <summary>
    /// Một đơn vị trong trận: tướng, lính hoặc trụ. Chỉ <see cref="MatchSimulation"/> được đổi trạng thái của nó.
    /// </summary>
    public sealed class Unit
    {
        public int Id { get; set; }

        public UnitKind Kind { get; set; }

        public Team Team { get; set; }

        public ChampionId Champion { get; set; }

        public MinionType MinionType { get; set; }

        /// <summary>Structure tier in lane progression: 1=T1, 2=T2, 3=T3, 4=Inhibitor, 5=NexusTurret, 6=Nexus.</summary>
        public byte StructureTier { get; set; }

        /// <summary>True when a structure is protected by an outer standing structure in the lane chain.</summary>
        public bool IsInvulnerable { get; set; }

        /// <summary>Tick until which a unit hidden in brush remains revealed (after attacking or casting).</summary>
        public long RevealedUntilTick { get; set; }

        /// <summary>Tick until which True Sight (Lee Sin Q1/E1, Control Ward) reveals this unit even inside brush.</summary>
        public long TrueSightUntilTick { get; set; }

        /// <summary>Remaining turret plates on a Tier 1 tower (starts at 5, expires at 14:00 = 840s).</summary>
        public int TurretPlatesRemaining { get; set; }

        /// <summary>Temporary bonus Armor/MR on a T1 tower from recently broken plates (Bulwark).</summary>
        public float TurretBulwarkArmor { get; set; }

        public long TurretBulwarkUntilTick { get; set; }

        /// <summary>True when this Ward unit is a Control Ward (4 HP, permanent, reveals enemy wards & brush).</summary>
        public bool IsControlWard { get; set; }

        /// <summary>Consecutive kills without dying (for Shutdown Bounty calculation).</summary>
        public int KillStreak { get; set; }

        /// <summary>Consecutive deaths without getting a kill (reduces bounty down to 100g).</summary>
        public int DeathStreak { get; set; }

        /// <summary>Last tick this unit took damage (used for Practice Tool dummy auto-regeneration).</summary>
        public long LastDamagedTick { get; set; }

        public UnitStats Stats { get; set; }

        public Vec2 Position { get; set; }

        /// <summary>Hướng nhìn, radian.</summary>
        public float Facing { get; set; }

        public float Health { get; set; }

        public UnitState State { get; set; }

        // ----- Lệnh đang thực hiện (tướng do người chơi ra lệnh, lính và trụ do luật chơi tự chọn) -----

        public CommandKind OrderKind { get; set; }

        public Vec2 OrderPoint { get; set; }

        public int OrderTargetId { get; set; }

        // ----- Đánh thường -----

        /// <summary>Thời gian còn lại trước khi được bắt đầu đòn đánh kế tiếp.</summary>
        public float AttackCooldown { get; set; }

        /// <summary>Lớn hơn 0 khi đang vung tay; về 0 thì gây sát thương.</summary>
        public float WindupRemaining { get; set; }

        public int WindupTargetId { get; set; }

        /// <summary>
        /// Mục tiêu bị ép đánh vì tướng đối phương vừa đánh tướng phe mình ở gần (luật gọi trợ giúp của lính và trụ).
        /// </summary>
        public int ForcedTargetId { get; set; }

        public long ForcedTargetUntilTick { get; set; }

        /// <summary>Tracks the most recent enemy unit attacked by this unit for 6-tier League Minion Aggro priority.</summary>
        public int LastAttackedTargetId { get; set; }

        public long LastAttackedTick { get; set; }

        /// <summary>Active non-stacking slow entries; at each tick only the single strongest active slow applies.</summary>
        public System.Collections.Generic.List<SlowEffect> ActiveSlows { get; } = new System.Collections.Generic.List<SlowEffect>();

        /// <summary>Interval decay timer tick for Lethal Tempo stacks (drops 1 stack every 0.5s after duration expires).</summary>
        public long LethalNextDecayTick { get; set; }

        /// <summary>Trụ: tướng đang bị bắn liên tiếp và số phát liên tiếp, để sát thương tăng dần.</summary>
        public int ConsecutiveTargetId { get; set; }

        public int ConsecutiveHits { get; set; }

        // ----- Chết, hồi sinh, về nhà -----

        /// <summary>Fixed team spawn slot index (0..4) assigned at match start so MatchStart, Respawn & RecallComplete always share one exact Fountain position.</summary>
        public int SpawnSlotIndex { get; set; }

        public float RespawnRemaining { get; set; }

        public float RecallRemaining { get; set; }

        // ----- Kinh tế của tướng -----

        public int Level { get; set; } = 1;

        public float Experience { get; set; }

        /// <summary>Vàng đang có (số thực để cộng dồn vàng theo thời gian).</summary>
        public float Gold { get; set; }

        /// <summary>Tổng vàng kiếm được cả trận, lưu vào lịch sử.</summary>
        public float GoldEarned { get; set; }

        public int CreepScore { get; set; }

        public int Kills { get; set; }

        public int Deaths { get; set; }

        // ----- Kỹ năng và năng lượng -----

        public float Energy { get; set; }

        public float MaxEnergy { get; set; }

        /// <summary>Bậc của Q, W, E, R (0 là chưa học).</summary>
        public int[] AbilityRanks { get; } = new int[4];

        /// <summary>Giây còn lại trước khi dùng lại được từng ô kỹ năng.</summary>
        public float[] AbilityCooldowns { get; } = new float[4];

        /// <summary>Nhịp cuối còn được bấm lần hai của từng ô kỹ năng; 0 là không có lần hai đang chờ.</summary>
        public long[] RecastUntilTick { get; } = new long[4];

        /// <summary>Đơn vị bị Q lần một đánh dấu (để Q lần hai lướt tới).</summary>
        public int ResonateTargetId { get; set; }

        public int FlurryStacks { get; set; }

        public long FlurryUntilTick { get; set; }

        public float FlashCooldown { get; set; }

        public float IgniteCooldown { get; set; }

        public float HealCooldown { get; set; }

        /// <summary>Phép bổ trợ ở ô D và ô F do người chơi chọn ở phòng chờ; mặc định Tốc Biến và Thiêu Đốt.</summary>
        public SummonerSpell SpellD { get; set; } = SummonerSpell.Flash;

        public SummonerSpell SpellF { get; set; } = SummonerSpell.Ignite;

        /// <summary>Tăng tốc chạy tạm thời (Hồi Máu): tỉ lệ cộng vào tốc chạy và nhịp hết hạn.</summary>
        public float HasteRatio { get; set; }

        public long HasteUntilTick { get; set; }

        /// <summary>Tới nhịp này đơn vị được coi là vừa nhận Hồi Máu, nên lần nhận kế tiếp chỉ được nửa lượng máu.</summary>
        public long HealRecentUntilTick { get; set; }

        // ----- Yasuo -----

        /// <summary>Thanh Nhịp (0 tới <see cref="YasuoKit.MaxFlow"/>): đầy thì lần chịu sát thương kế tiếp từ tướng địch kích hoạt lá chắn.</summary>
        public float Flow { get; set; }

        /// <summary>Vị trí nhịp trước, để tính quãng đường đi mà lấp đầy thanh Nhịp.</summary>
        public Vec2 LastPosition { get; set; }

        public bool HasLastPosition { get; set; }

        /// <summary>Số tầng Tụ Bão của Q (tối đa 2) và nhịp hết hạn.</summary>
        public int WindStacks { get; set; }

        public long WindStacksUntilTick { get; set; }

        /// <summary>Số tầng sát thương cộng thêm của Quét Kiếm (tối đa 2) và nhịp hết hạn.</summary>
        public int SweepStacks { get; set; }

        public long SweepStacksUntilTick { get; set; }

        /// <summary>Quét Kiếm không dùng lại được lên cùng một kẻ địch tới nhịp này (khóa theo mã kẻ địch).</summary>
        public System.Collections.Generic.Dictionary<int, long> SweepLockUntilTick { get; } = new System.Collections.Generic.Dictionary<int, long>();

        /// <summary>Last Breath bonus armor penetration buff expiry tick (50% bonus armor pen on crits for 15s).</summary>
        public long LastBreathArmorPenUntilTick { get; set; }

        /// <summary>Recent Yasuo E+Q circle state allowing instant E+Q+Flash (Beyblade) relocation within a 0.15s window.</summary>
        public long LastEQTick { get; set; }
        public float LastEQDamage { get; set; }
        public bool LastEQTornado { get; set; }
        public bool LastEQCrit { get; set; }
        public System.Collections.Generic.HashSet<int> LastEQHitIds { get; } = new System.Collections.Generic.HashSet<int>();

        /// <summary>180ms Input Buffer (Phase 1 Core Combat): stores early Ability/Flash inputs pressed right before CD/CC ends.</summary>
        public bool HasBufferedCommand { get; set; }
        public PlayerCommand BufferedCommand { get; set; }
        public long BufferedCommandUntilTick { get; set; }

        /// <summary>Wind Wall glide trajectory (spawns close at 60 units and travels smoothly out to 400 units in 0.25s).</summary>
        public Vec2 WindWallStart { get; set; }
        public Vec2 WindWallEnd { get; set; }
        public float WindWallElapsed { get; set; }

        // ----- Zed -----

        /// <summary>Mã phân thân đang có từ W và từ R (0 là không có).</summary>
        public int ShadowWId { get; set; }

        public int ShadowRId { get; set; }

        /// <summary>Earliest tick Zed may recast R2 to swap back to his R shadow (0.5s lock after casting R).</summary>
        public long RSwapReadyAtTick { get; set; }

        /// <summary>Phân thân: 1 là của W, 2 là của R.</summary>
        public int ShadowKind { get; set; }

        /// <summary>Mã lần ném Q gần nhất, các mục tiêu đã trúng và đã hồi năng lượng chưa (nội tại của W).</summary>
        public int LastCastId { get; set; }

        public System.Collections.Generic.List<int> LastCastHitIds { get; } = new System.Collections.Generic.List<int>();

        public bool LastCastRefunded { get; set; }

        /// <summary>Nội tại: không gây thêm sát thương lên cùng một tướng địch tới nhịp này (khóa theo mã tướng địch).</summary>
        public System.Collections.Generic.Dictionary<int, long> PassiveLockUntilTick { get; } = new System.Collections.Generic.Dictionary<int, long>();

        /// <summary>Dấu Ấn Tử Thần trên đơn vị này: nhịp phát nổ, người khắc dấu và tổng sát thương đã chịu từ người đó trong lúc có dấu.</summary>
        public long DeathMarkUntilTick { get; set; }

        public int DeathMarkSourceId { get; set; }

        public float DeathMarkDamage { get; set; }

        /// <summary>Không thể bị chọn làm mục tiêu tới nhịp này (Zed lúc lướt bằng R).</summary>
        public long UntargetableUntilTick { get; set; }

        public int WardCharges { get; set; }

        public float WardRecharge { get; set; }

        /// <summary>Mắt: chủ mắt và thời gian còn lại.</summary>
        public int OwnerId { get; set; }

        public float LifetimeRemaining { get; set; }

        // ----- Túi đồ -----

        /// <summary>Mã món ở từng ô túi đồ (0 là ô trống).</summary>
        public byte[] Inventory { get; } = new byte[ItemCatalog.InventorySlots];

        /// <summary>Số cái trong từng ô (đồ dùng một lần xếp chồng được).</summary>
        public int[] InventoryCounts { get; } = new int[ItemCatalog.InventorySlots];

        /// <summary>Hút máu từ trang bị, cộng với hút máu từ kỹ năng.</summary>
        public float ItemLifesteal { get; set; }

        /// <summary>Hút máu toàn phần từ trang bị: hồi theo mọi sát thương gây ra.</summary>
        public float ItemOmnivamp { get; set; }

        /// <summary>Điểm tăng tốc kỹ năng từ trang bị.</summary>
        public float ItemAbilityHaste { get; set; }

        /// <summary>Máu hồi và sát thương vật lý cộng thêm cho mỗi đòn đánh thường trúng.</summary>
        public float ItemOnHitHeal { get; set; }

        public float ItemOnHitDamage { get; set; }

        /// <summary>Vàng thưởng cho mỗi lính tự hạ khi đang giữ Cull; 0 là không giữ.</summary>
        public int ItemMinionKillGold { get; set; }

        public int ItemMinionKillGoldLimit { get; set; }

        public int ItemMinionKillGoldBonus { get; set; }

        /// <summary>Số lính đã được thưởng thêm vàng; về 0 khi không còn giữ món cho thưởng này.</summary>
        public int MinionKillGoldCount { get; set; }

        /// <summary>Hiệu ứng gây lên tướng đối phương khi đánh trúng: giảm hồi máu và giảm giáp.</summary>
        public float ItemGrievousRatio { get; set; }

        public float ItemGrievousSeconds { get; set; }

        public float ItemArmorShredPerStack { get; set; }

        public int ItemArmorShredMaxStacks { get; set; }

        public float ItemArmorShredSeconds { get; set; }

        public float PotionHealPerSecond { get; set; }

        public long PotionUntilTick { get; set; }

        // ----- Advanced Item Passives, Actives & Shop Undo -----

        public float ItemPercentCurrentHpOnHit { get; set; }

        public float ItemSpellbladeRatio { get; set; }

        public long SpellbladeReadyUntilTick { get; set; }

        public long SpellbladeCooldownUntilTick { get; set; }

        public float ItemCleaveRatio { get; set; }

        public float ItemLifelineBase { get; set; }

        public float ItemLifelineBonusHpRatio { get; set; }

        public long LifelineCooldownUntilTick { get; set; }

        public bool ItemHasEclipse { get; set; }

        public int EclipseStackTargetId { get; set; }

        public int EclipseStacks { get; set; }

        public long EclipseWindowUntilTick { get; set; }

        public long EclipseCooldownUntilTick { get; set; }

        public bool ItemHasSeryldaSlow { get; set; }

        public bool ItemHasGuardianAngel { get; set; }

        public long GuardianAngelCooldownUntilTick { get; set; }

        public bool ItemHasSpellShield { get; set; }

        public long SpellShieldCooldownUntilTick { get; set; }

        public long YoumuuCooldownUntilTick { get; set; }

        public long YoumuuBuffUntilTick { get; set; }

        /// <summary>Active Control Ward UnitId owned by this champion (max 1 on map).</summary>
        public int ActiveControlWardId { get; set; }

        /// <summary>Counter for deterministic critical strike pseudo-random roll.</summary>
        public int CritRollCounter { get; set; }

        /// <summary>Undo history stack for shop transactions performed at fountain.</summary>
        public System.Collections.Generic.List<ShopUndoEntry> ShopUndoHistory { get; } = new System.Collections.Generic.List<ShopUndoEntry>();

        /// <summary>Last tick this champion sent a tactical ping (anti-spam).</summary>
        public long LastPingTick { get; set; }

        // ----- Ngọc bổ trợ -----

        /// <summary>Mã 6 ngọc đang mang (0 là không có); xem <see cref="RunePage"/> về thứ tự.</summary>
        public int[] RuneIds { get; } = new int[RunePage.RuneCount];

        /// <summary>Ba mảnh ngọc bổ trợ đang mang (0 là chưa chọn), xem <see cref="RuneShards"/>.</summary>
        public int[] ShardIds { get; } = new int[RunePage.ShardCount];

        public RuneState Rune { get; } = new RuneState();

        // ----- Trạng thái chịu tác động -----

        public float Shield { get; set; }

        public long ShieldUntilTick { get; set; }

        public float LifestealRatio { get; set; }

        public long LifestealUntilTick { get; set; }

        /// <summary>Phần trăm làm chậm ban đầu; giảm dần về 0 trong thời gian làm chậm.</summary>
        public float SlowStrength { get; set; }

        public long SlowStartTick { get; set; }

        public long SlowEndTick { get; set; }

        /// <summary>Bị dấu của E lần một tới nhịp này (để E lần hai làm chậm).</summary>
        public long TempestMarkUntilTick { get; set; }

        /// <summary>Bị dấu của Q lần một tới nhịp này.</summary>
        public long ResonateMarkUntilTick { get; set; }

        /// <summary>Bị giảm hồi máu (Vết thương sâu) tới nhịp này, theo tỉ lệ này.</summary>
        public float GrievousRatio { get; set; }

        public long GrievousUntilTick { get; set; }

        /// <summary>Số tầng và tỉ lệ giảm giáp mỗi tầng (Xẻ), hết hạn ở nhịp này.</summary>
        public int ArmorShredStacks { get; set; }

        public float ArmorShredPerStack { get; set; }

        public long ArmorShredUntilTick { get; set; }

        public float BurnDamagePerSecond { get; set; }

        public long BurnUntilTick { get; set; }

        public int BurnSourceId { get; set; }

        /// <summary>Đang lướt, bị đẩy lùi hoặc bị hất tung; null khi đứng yên bình thường.</summary>
        public Displacement Displacement { get; set; }

        public bool IsDisplaced
        {
            get { return Displacement != null; }
        }

        public bool IsAirborne
        {
            get { return Displacement != null && Displacement.Airborne; }
        }

        public bool IsAlive
        {
            get { return State != UnitState.Dead; }
        }

        public bool IsWindingUp
        {
            get { return WindupRemaining > 0f; }
        }
    }
}
