namespace Moba.Simulation
{
    /// <summary>Active ability behavior triggered when using an item slot (keys 1-3, 5-7).</summary>
    public enum ItemActiveKind : byte
    {
        None = 0,
        HealthPotion = 1,
        RefillablePotion = 2,
        ControlWard = 3,
        YoumuuSpeed = 4
    }

    /// <summary>
    /// Một trang bị trong cửa hàng: giá, công thức ghép, chỉ số cộng thêm và các hiệu ứng riêng.
    /// Số liệu lấy theo dữ liệu công khai của Riot (Data Dragon 16.22.1) và LoL Wiki.
    /// </summary>
    public sealed class ItemDefinition
    {
        private static readonly byte[] NoComponents = new byte[0];

        public byte Id { get; set; }

        /// <summary>Tên hiển thị tiếng Việt.</summary>
        public string Name { get; set; }

        /// <summary>Mô tả ngắn hiệu ứng riêng (nội tại / kích hoạt) hiện trong cửa hàng; trống nếu món chỉ cộng chỉ số.</summary>
        public string Description { get; set; } = string.Empty;

        public ItemCategory Category { get; set; } = ItemCategory.Basic;

        /// <summary>Tổng giá của món, đã gồm giá các linh kiện (đây cũng là cơ sở tính giá bán lại).</summary>
        public int Cost { get; set; }

        /// <summary>Các linh kiện cần để ghép, mỗi phần tử một cái (trùng mã thì cần nhiều cái). Rỗng là món cơ bản.</summary>
        public byte[] Components { get; set; } = NoComponents;

        public float AttackDamage { get; set; }

        /// <summary>Bonus AD granted as a percentage of champion Base Attack Damage (e.g., Sterak's Gage 0.45).</summary>
        public float BaseAdPercentBonus { get; set; }

        public float Health { get; set; }

        public float Armor { get; set; }

        public float MagicResist { get; set; }

        /// <summary>Tốc độ đánh cộng thêm theo tỉ lệ, ví dụ 0.15 là thêm 15%.</summary>
        public float AttackSpeedRatio { get; set; }

        public float MoveSpeed { get; set; }

        /// <summary>Percent movement speed bonus (e.g., 0.04 for +4%).</summary>
        public float MoveSpeedPercent { get; set; }

        /// <summary>Critical strike chance (0..1, e.g. 0.25 for +25%).</summary>
        public float CritChance { get; set; }

        /// <summary>Bonus critical strike damage multiplier (e.g., 0.40 for Infinity Edge).</summary>
        public float CritDamageBonus { get; set; }

        /// <summary>Flat armor penetration (Lethality).</summary>
        public float Lethality { get; set; }

        /// <summary>Percent armor penetration (0..1, e.g., 0.30 for 30%).</summary>
        public float ArmorPenetrationPercent { get; set; }

        /// <summary>Hút máu từ đòn đánh thường, ví dụ 0.1 là 10%.</summary>
        public float Lifesteal { get; set; }

        /// <summary>Hút máu toàn phần: hồi máu theo mọi sát thương gây ra, kể cả kỹ năng, ví dụ 0.025 là 2,5%.</summary>
        public float Omnivamp { get; set; }

        /// <summary>Điểm tăng tốc kỹ năng: hồi chiêu giảm còn 100 / (100 + điểm).</summary>
        public float AbilityHaste { get; set; }

        /// <summary>Mỗi đòn đánh thường trúng thì hồi chừng này máu (Thu hoạch của Cull).</summary>
        public float OnHitHeal { get; set; }

        /// <summary>Mỗi đòn đánh thường trúng thì cộng thêm sát thương vật lý chừng này (Đâm của Cung cong).</summary>
        public float OnHitDamage { get; set; }

        /// <summary>On-hit bonus physical damage equal to target's current health ratio (e.g., Blade of the Ruined King 0.08).</summary>
        public float PercentCurrentHpOnHit { get; set; }

        /// <summary>Unique Passive Spellblade: bonus physical damage ratio of Base AD on next basic attack after casting an ability.</summary>
        public float SpellbladeBaseAdRatio { get; set; }

        /// <summary>Unique Passive Cleave: basic attacks splash this ratio of Total AD to nearby enemies.</summary>
        public float CleaveRatio { get; set; }

        /// <summary>Unique Passive Lifeline: flat shield base value when falling below 30% HP (Immortal Shieldbow).</summary>
        public float LifelineShieldBase { get; set; }

        /// <summary>Unique Passive Lifeline: shield scaling with bonus HP when falling below 30% HP (Sterak's Gage).</summary>
        public float LifelineShieldBonusHpRatio { get; set; }

        /// <summary>Unique Passive Eclipse: hitting an enemy champion with 2 separate attacks/abilities within 2s deals 6% max HP + shield.</summary>
        public bool HasEclipsePassive { get; set; }

        /// <summary>Unique Passive Serylda's Bitter Cold: abilities slow enemies below 50% HP by 30% for 1s.</summary>
        public bool HasSeryldaSlow { get; set; }

        /// <summary>Unique Passive Guardian Angel: revive with 50% base health upon lethal damage (300s cooldown).</summary>
        public bool HasGuardianAngel { get; set; }

        /// <summary>Unique Passive Annul (Edge of Night): periodic spell shield blocking the next enemy ability (40s cooldown).</summary>
        public bool HasSpellShield { get; set; }

        /// <summary>Vàng thưởng thêm cho mỗi lính tự mình hạ (Cull); 0 là không có.</summary>
        public int MinionKillGold { get; set; }

        /// <summary>Số lính tối đa được thưởng thêm; đủ số này thì nhận một lần <see cref="MinionKillGoldBonus"/>.</summary>
        public int MinionKillGoldLimit { get; set; }

        public int MinionKillGoldBonus { get; set; }

        /// <summary>Gây sát thương vật lý lên tướng thì làm giảm hồi máu của tướng đó theo tỉ lệ này (Vết thương sâu).</summary>
        public float GrievousRatio { get; set; }

        public float GrievousSeconds { get; set; }

        /// <summary>Gây sát thương vật lý lên tướng thì giảm giáp mục tiêu theo tỉ lệ này mỗi tầng (Xẻ của Black Cleaver).</summary>
        public float ArmorShredPerStack { get; set; }

        public int ArmorShredMaxStacks { get; set; }

        public float ArmorShredSeconds { get; set; }

        public bool IsConsumable { get; set; }

        /// <summary>Active behavior triggered when activating the item slot.</summary>
        public ItemActiveKind ActiveKind { get; set; } = ItemActiveKind.None;

        /// <summary>Cooldown in seconds for active items (e.g., 45s for Youmuu's Ghostblade).</summary>
        public float ActiveCooldownSeconds { get; set; }

        /// <summary>Số cái tối đa xếp chồng trong một ô (đồ tiêu thụ hoặc bình thuốc tái sử dụng).</summary>
        public int MaxStack { get; set; } = 1;

        public bool IsBoots
        {
            get { return Category == ItemCategory.Boots || Id == ItemCatalog.BasicBootsId; }
        }

        /// <summary>
        /// Phần vàng phải trả thêm khi đã có đủ mọi linh kiện: giá món trừ giá các linh kiện.
        /// </summary>
        public int RecipeCost
        {
            get
            {
                int cost = Cost;
                foreach (byte componentId in Components)
                {
                    ItemDefinition component = ItemCatalog.Find(componentId);
                    if (component != null)
                    {
                        cost -= component.Cost;
                    }
                }
                return cost;
            }
        }
    }
}
