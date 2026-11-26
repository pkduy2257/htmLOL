namespace Moba.Simulation
{
    /// <summary>
    /// Chỉ số chiến đấu của một đơn vị (tướng, lính, trụ). Tướng được tính lại mỗi lần lên cấp và khi thay đổi trang bị.
    /// </summary>
    public sealed class UnitStats
    {
        public float MaxHealth { get; set; }

        public float AttackDamage { get; set; }

        /// <summary>Base Attack Damage from champion level before items (used for Spellblade and Sterak's Gage).</summary>
        public float BaseAttackDamage { get; set; }

        public float Armor { get; set; }

        /// <summary>Kháng phép: giảm sát thương phép như giáp giảm sát thương vật lý.</summary>
        public float MagicResist { get; set; }

        /// <summary>Sức mạnh công kích cộng thêm ngoài chỉ số gốc theo cấp (từ trang bị); các chiêu tính theo phần này.</summary>
        public float BonusAttackDamage { get; set; }

        /// <summary>Đơn vị khoảng cách mỗi giây; 0 với trụ.</summary>
        public float MoveSpeed { get; set; }

        /// <summary>Percent bonus movement speed from items (e.g., Zeal, Phantom Dancer, Youmuu's).</summary>
        public float MoveSpeedPercent { get; set; }

        /// <summary>Tầm đánh tính từ mép thân hai bên.</summary>
        public float AttackRange { get; set; }

        /// <summary>Số đòn đánh mỗi giây.</summary>
        public float AttackSpeed { get; set; }

        /// <summary>Phần thời gian của một đòn đánh dành cho động tác vung tay trước khi gây sát thương.</summary>
        public float AttackWindupFraction { get; set; }

        /// <summary>Bán kính thân (Gameplay Radius - dùng cho hitbox kỹ năng và khoảng cách Edge-to-Edge).</summary>
        public float Radius { get; set; }

        /// <summary>Bán kính di chuyển / va chạm vật lý (Pathing Radius - nhỏ hơn Gameplay Radius để đi qua khe hẹp và tránh kẹt lính).</summary>
        public float PathingRadius { get; set; }

        /// <summary>Bán kính chọn mục tiêu chuột phải (Selection Radius - lớn hơn Gameplay Radius để dễ click mục tiêu di động).</summary>
        public float SelectionRadius { get; set; }

        /// <summary>Critical strike chance (0..1; Yasuo doubles crit chance from items via Intent passive).</summary>
        public float CritChance { get; set; }

        /// <summary>Critical strike damage multiplier (base 1.75; Infinity Edge adds +0.40; Yasuo passive applies 0.90x).</summary>
        public float CritDamageMultiplier { get; set; } = 1.75f;

        /// <summary>Flat armor penetration (Lethality).</summary>
        public float Lethality { get; set; }

        /// <summary>Percent armor penetration (0..1, multiplicatively stacked across sources).</summary>
        public float ArmorPenetrationPercent { get; set; }

        /// <summary>Percent magic penetration (0..1, multiplicatively stacked across sources).</summary>
        public float MagicPenetrationPercent { get; set; }

        /// <summary>Crowd control reduction (0..1, multiplicative within groups; minimum CC duration 0.3s).</summary>
        public float Tenacity { get; set; }

        /// <summary>Natural health regeneration per second (HP5 / 5).</summary>
        public float HealthRegenPerSecond { get; set; }
    }
}
