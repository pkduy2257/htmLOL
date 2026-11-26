using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Danh sách trang bị: 29 món gồm bình máu, đồ khởi đầu, linh kiện, món trung cấp, giày và vài món hoàn chỉnh.
    /// Giá, công thức và chỉ số lấy từ dữ liệu công khai của Riot (Data Dragon 16.22.1). Hiệu ứng riêng chỉ làm khi game gốc
    /// công bố đủ con số: Thu hoạch và vàng của Cull, Vết thương sâu, Đâm, Xẻ giáp, hút máu toàn phần, tăng tốc kỹ năng.
    /// Chưa làm vì không có con số công khai: Cuồng nộ của Phage, Chém quét của Tiamat, nội tại của giày và Kiếm khát máu.
    /// Mã món chỉ thêm mới, không đổi số cũ vì được gửi qua mạng; mã 9 đến 15 của bản đầu đã bỏ và không dùng lại.
    /// </summary>
    public static class ItemCatalog
    {
        public const byte HealthPotionId = 1;
        public const byte BasicBootsId = 6;
        public const byte RefillablePotionId = 38;
        public const byte ControlWardId = 39;

        /// <summary>Bán lại được 70% giá mua.</summary>
        public const float SellRatio = 0.7f;

        public const int InventorySlots = 6;

        /// <summary>Bình máu hồi tổng cộng chừng này máu trong <see cref="PotionDuration"/> giây.</summary>
        public const float PotionHeal = 120f;
        public const float PotionDuration = 15f;

        /// <summary>Thuốc Tái Sử Dụng: 2 bình, mỗi bình hồi 100 máu trong 12 giây, tự nạp đầy tại bệ đá.</summary>
        public const float RefillablePotionHeal = 100f;
        public const float RefillablePotionDuration = 12f;
        public const int RefillableMaxCharges = 2;

        /// <summary>Mắt Kiểm Soát: 4 máu, phát hiện tàng hình & mắt địch trong bán kính 900.</summary>
        public const float ControlWardHealth = 4f;
        public const float ControlWardRadius = 900f;

        /// <summary>Thông số nội tại/kích hoạt chuẩn LMHT.</summary>
        public const float SpellbladeCooldownSeconds = 1.5f;
        public const float SpellbladeWindowSeconds = 10f;
        public const float CleaveRadius = 350f;
        public const float LifelineCooldownSeconds = 90f;
        public const float LifelineThresholdRatio = 0.30f;
        public const float EclipseCooldownSeconds = 6f;
        public const float EclipseWindowSeconds = 2f;
        public const float EclipseMaxHpDamageRatio = 0.06f;
        public const float YoumuuActiveSpeedRatio = 0.20f;
        public const float YoumuuActiveSeconds = 6f;
        public const float GuardianAngelCooldownSeconds = 300f;
        public const float GuardianAngelStasisSeconds = 2.5f;
        public const float SpellShieldCooldownSeconds = 40f;

        private static readonly List<ItemDefinition> items = BuildItems();

        public static IReadOnlyList<ItemDefinition> All
        {
            get { return items; }
        }

        public static ItemDefinition Find(byte id)
        {
            foreach (ItemDefinition item in items)
            {
                if (item.Id == id)
                {
                    return item;
                }
            }
            return null;
        }

        /// <summary>
        /// Tính một lần mua theo luật ghép đồ của game gốc: mỗi linh kiện đang có trong túi được tự động lấy đi và trừ vào giá;
        /// linh kiện nào chưa có mà tự nó ghép được thì lấy tiếp các linh kiện con của nó.
        /// </summary>
        public static PurchasePlan PlanPurchase(byte[] inventory, int[] counts, ItemDefinition item)
        {
            int[] taken = new int[InventorySlots];
            int consumedValue = 0;
            foreach (byte componentId in item.Components)
            {
                consumedValue += TakeComponent(inventory, counts, taken, componentId);
            }

            PurchasePlan plan = new PurchasePlan();
            plan.Cost = item.Cost - consumedValue;
            for (int slot = 0; slot < InventorySlots; slot++)
            {
                for (int count = 0; count < taken[slot]; count++)
                {
                    plan.ConsumedSlots.Add(slot);
                }
            }
            return plan;
        }

        /// <summary>
        /// Đã có một đôi giày trong túi mà không phải thứ bị lấy làm linh kiện của lần mua này thì không được mua thêm giày.
        /// </summary>
        public static bool BootsRuleAllows(byte[] inventory, ItemDefinition item, PurchasePlan plan)
        {
            if (!item.IsBoots)
            {
                return true;
            }
            for (int slot = 0; slot < InventorySlots; slot++)
            {
                ItemDefinition owned = Find(inventory[slot]);
                if (owned != null && owned.IsBoots && !plan.ConsumedSlots.Contains(slot))
                {
                    return false;
                }
            }
            return true;
        }

        private static int TakeComponent(byte[] inventory, int[] counts, int[] taken, byte componentId)
        {
            ItemDefinition component = Find(componentId);
            for (int slot = 0; slot < InventorySlots; slot++)
            {
                if (inventory[slot] == componentId && counts[slot] - taken[slot] > 0)
                {
                    taken[slot]++;
                    return component.Cost;
                }
            }

            int value = 0;
            foreach (byte subId in component.Components)
            {
                value += TakeComponent(inventory, counts, taken, subId);
            }
            return value;
        }

        private static List<ItemDefinition> BuildItems()
        {
            List<ItemDefinition> list = new List<ItemDefinition>();

            // ----- Đồ dùng một lần và đồ khởi đầu -----
            list.Add(new ItemDefinition
            {
                Id = HealthPotionId, Name = "Bình Máu", Category = ItemCategory.Consumable, Cost = 50,
                IsConsumable = true, ActiveKind = ItemActiveKind.HealthPotion, MaxStack = 5,
                Description = "Tiêu thụ: Hồi 120 máu trong 15 giây."
            });
            list.Add(new ItemDefinition
            {
                Id = RefillablePotionId, Name = "Thuốc Tái Sử Dụng", Category = ItemCategory.Consumable, Cost = 150,
                IsConsumable = true, ActiveKind = ItemActiveKind.RefillablePotion, MaxStack = RefillableMaxCharges,
                Description = "Kích hoạt: Giữ tối đa 2 bình, mỗi bình hồi 100 máu trong 12 giây. Tự nạp đầy khi về bệ đá."
            });
            list.Add(new ItemDefinition
            {
                Id = ControlWardId, Name = "Mắt Kiểm Soát", Category = ItemCategory.Consumable, Cost = 75,
                IsConsumable = true, ActiveKind = ItemActiveKind.ControlWard, MaxStack = 2,
                Description = "Kích hoạt: Cắm Mắt Kiểm Soát (4 máu) soi tàng hình bụi cỏ và phát hiện mắt địch trong tầm 900. Tối đa 1 cái trên sân."
            });
            list.Add(new ItemDefinition
            {
                Id = 8, Name = "Kiếm Doran", Category = ItemCategory.Starter, Cost = 450,
                AttackDamage = 10f, Health = 80f, Omnivamp = 0.025f
            });
            list.Add(new ItemDefinition
            {
                Id = 23, Name = "Lưỡi Hái", Category = ItemCategory.Starter, Cost = 450,
                AttackDamage = 7f, OnHitHeal = 3f,
                MinionKillGold = 1, MinionKillGoldLimit = 100, MinionKillGoldBonus = 350,
                Description = "Thu hoạch: mỗi đòn đánh thường hồi 3 máu. Tự tay hạ lính được thêm 1 vàng, tối đa 100 lính; đủ 100 lính nhận thêm 350 vàng."
            });

            // ----- Linh kiện cơ bản -----
            list.Add(new ItemDefinition { Id = 2, Name = "Kiếm Dài", Cost = 350, AttackDamage = 10f });
            list.Add(new ItemDefinition { Id = 3, Name = "Giáp Lụa", Cost = 300, Armor = 15f });
            list.Add(new ItemDefinition { Id = 4, Name = "Hồng Ngọc", Cost = 400, Health = 150f });
            list.Add(new ItemDefinition { Id = 5, Name = "Dao Găm", Cost = 250, AttackSpeedRatio = 0.10f });
            list.Add(new ItemDefinition { Id = BasicBootsId, Name = "Giày", Category = ItemCategory.Boots, Cost = 300, MoveSpeed = 25f });
            list.Add(new ItemDefinition { Id = 7, Name = "Áo Vải", Cost = 400, MagicResist = 20f });
            list.Add(new ItemDefinition { Id = 16, Name = "Cuốc Chim", Cost = 875, AttackDamage = 25f });
            list.Add(new ItemDefinition { Id = 17, Name = "Kiếm B.F.", Cost = 1300, AttackDamage = 40f });
            list.Add(new ItemDefinition { Id = 18, Name = "Bụi Lấp Lánh", Cost = 250, AbilityHaste = 5f });

            // ----- Món trung cấp -----
            list.Add(new ItemDefinition
            {
                Id = 19, Name = "Giáp Lưới", Category = ItemCategory.Epic, Cost = 800, Armor = 40f,
                Components = new byte[] { 3 }
            });
            list.Add(new ItemDefinition
            {
                Id = 20, Name = "Áo Choàng Bạc", Category = ItemCategory.Epic, Cost = 850, MagicResist = 45f,
                Components = new byte[] { 7 }
            });
            list.Add(new ItemDefinition
            {
                Id = 21, Name = "Đai Khổng Lồ", Category = ItemCategory.Epic, Cost = 900, Health = 350f,
                Components = new byte[] { 4 }
            });
            list.Add(new ItemDefinition
            {
                Id = 22, Name = "Huyết Trượng", Category = ItemCategory.Epic, Cost = 900, AttackDamage = 15f, Lifesteal = 0.07f,
                Components = new byte[] { 2 }
            });
            list.Add(new ItemDefinition
            {
                Id = 24, Name = "Hỏa Ngọc", Category = ItemCategory.Epic, Cost = 800, Health = 200f, AbilityHaste = 10f,
                Components = new byte[] { 4, 18 }
            });
            list.Add(new ItemDefinition
            {
                Id = 25, Name = "Búa Chiến Caulfield", Category = ItemCategory.Epic, Cost = 1050, AttackDamage = 20f, AbilityHaste = 10f,
                Components = new byte[] { 2, 2, 18 }
            });
            list.Add(new ItemDefinition
            {
                Id = 26, Name = "Búa Gỗ", Category = ItemCategory.Epic, Cost = 1100, AttackDamage = 15f, Health = 200f,
                Components = new byte[] { 4, 2 }
            });
            list.Add(new ItemDefinition
            {
                Id = 27, Name = "Rìu Tiamat", Category = ItemCategory.Epic, Cost = 1200, AttackDamage = 25f,
                CleaveRatio = 0.30f,
                Components = new byte[] { 2, 2 },
                Description = "Đánh Lan (Cleave): Đòn đánh thường gây thêm 30% tổng AD sát thương vật lý lan ra kẻ địch xung quanh."
            });
            list.Add(new ItemDefinition
            {
                Id = 28, Name = "Gươm Đồ Tể", Category = ItemCategory.Epic, Cost = 800, AttackDamage = 15f,
                GrievousRatio = 0.4f, GrievousSeconds = 3f,
                Components = new byte[] { 2 },
                Description = "Vết thương sâu: sát thương vật lý lên tướng làm giảm 40% hồi máu của mục tiêu trong 3 giây."
            });
            list.Add(new ItemDefinition
            {
                Id = 29, Name = "Cung Gỗ", Category = ItemCategory.Epic, Cost = 700, AttackSpeedRatio = 0.15f, OnHitDamage = 15f,
                Components = new byte[] { 5 },
                Description = "Đâm: mỗi đòn đánh thường gây thêm 15 sát thương vật lý."
            });
            list.Add(new ItemDefinition
            {
                Id = 30, Name = "Rìu Nhanh Nhẹn", Category = ItemCategory.Epic, Cost = 1200, AttackDamage = 20f, AttackSpeedRatio = 0.20f,
                Components = new byte[] { 2, 5, 2 }
            });

            // ----- Giày -----
            list.Add(new ItemDefinition
            {
                Id = 32, Name = "Giày Cuồng Nộ", Category = ItemCategory.Boots, Cost = 1100, MoveSpeed = 45f, AttackSpeedRatio = 0.30f,
                Components = new byte[] { BasicBootsId, 5, 5 }
            });
            list.Add(new ItemDefinition
            {
                Id = 33, Name = "Giày Thép Gai", Category = ItemCategory.Boots, Cost = 1200, MoveSpeed = 45f, Armor = 25f,
                Components = new byte[] { BasicBootsId, 3 }
            });
            list.Add(new ItemDefinition
            {
                Id = 34, Name = "Giày Thủy Ngân", Category = ItemCategory.Boots, Cost = 1250, MoveSpeed = 45f, MagicResist = 20f,
                Components = new byte[] { BasicBootsId, 7 }
            });
            list.Add(new ItemDefinition
            {
                Id = 35, Name = "Giày Bạc", Category = ItemCategory.Boots, Cost = 1000, MoveSpeed = 55f,
                Components = new byte[] { BasicBootsId }
            });

            // ----- Món hoàn chỉnh -----
            list.Add(new ItemDefinition
            {
                Id = 36, Name = "Rìu Đen", Category = ItemCategory.Legendary, Cost = 3000,
                AttackDamage = 45f, Health = 400f, AbilityHaste = 20f,
                ArmorShredPerStack = 0.06f, ArmorShredMaxStacks = 5, ArmorShredSeconds = 6f,
                Components = new byte[] { 26, 24, 16 },
                Description = "Xẻ: sát thương vật lý lên tướng giảm 6% giáp mục tiêu trong 6 giây, cộng dồn tối đa 5 lần."
            });
            list.Add(new ItemDefinition
            {
                Id = 37, Name = "Huyết Kiếm", Category = ItemCategory.Legendary, Cost = 3400,
                AttackDamage = 80f, Lifesteal = 0.15f,
                Components = new byte[] { 17, 16, 22 }
            });

            // ----- Linh kiện Chí mạng / Sát lực / Kiếm Phép / Xuyên giáp -----
            list.Add(new ItemDefinition
            {
                Id = 40, Name = "Áo Choàng Tím", Category = ItemCategory.Basic, Cost = 600,
                CritChance = 0.15f
            });
            list.Add(new ItemDefinition
            {
                Id = 41, Name = "Dao Hung Tàn", Category = ItemCategory.Epic, Cost = 1000,
                AttackDamage = 20f, Lethality = 10f,
                Components = new byte[] { 2, 2 },
                Description = "Xuyên giáp cố định (Sát lực): giảm trực tiếp giáp mục tiêu khi gây sát thương vật lý."
            });
            list.Add(new ItemDefinition
            {
                Id = 42, Name = "Thủy Kiếm", Category = ItemCategory.Epic, Cost = 900,
                AbilityHaste = 10f, SpellbladeBaseAdRatio = 1.0f,
                Components = new byte[] { 18 },
                Description = "Kiếm Phép (Spellblade): Sau khi tung kỹ năng, đòn đánh kế tiếp trong 10 giây gây thêm 100% AD cơ bản sát thương vật lý (hồi 1.5s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 43, Name = "Song Kiếm", Category = ItemCategory.Epic, Cost = 1200,
                AttackSpeedRatio = 0.15f, CritChance = 0.15f, MoveSpeedPercent = 0.04f,
                Components = new byte[] { 5, 40 }
            });
            list.Add(new ItemDefinition
            {
                Id = 44, Name = "Cung Xanh", Category = ItemCategory.Epic, Cost = 1450,
                AttackDamage = 20f, ArmorPenetrationPercent = 0.18f,
                Components = new byte[] { 2, 2 }
            });

            // ----- Trang bị Huyền Thoại mở rộng (Chí mạng, Đấu sĩ, Sát thủ) -----
            list.Add(new ItemDefinition
            {
                Id = 45, Name = "Vô Cực Kiếm", Category = ItemCategory.Legendary, Cost = 3400,
                AttackDamage = 70f, CritChance = 0.25f, CritDamageBonus = 0.40f,
                Components = new byte[] { 17, 16, 40 },
                Description = "Vô Cực: Tăng thêm +40% sát thương đòn đánh Chí mạng (từ 175% lên 215%)."
            });
            list.Add(new ItemDefinition
            {
                Id = 46, Name = "Ma Vũ Song Kiếm", Category = ItemCategory.Legendary, Cost = 2650,
                AttackSpeedRatio = 0.60f, CritChance = 0.25f, MoveSpeedPercent = 0.08f,
                Components = new byte[] { 43, 5, 5 },
                Description = "Bước Chân Bóng Ma: Tăng tốc độ đánh vượt trội và +8% tốc độ di chuyển."
            });
            list.Add(new ItemDefinition
            {
                Id = 47, Name = "Nỏ Tử Thủ", Category = ItemCategory.Legendary, Cost = 3000,
                AttackDamage = 55f, CritChance = 0.25f,
                LifelineShieldBase = 320f,
                Components = new byte[] { 16, 40, 2 },
                Description = "Bảo Hiểm Ma Pháp (Lifeline): Khi chịu sát thương khiến máu tụt dưới 30%, nhận lá chắn 320-530 theo cấp trong 3 giây (hồi 90s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 48, Name = "Gươm Của Vua Vô Danh", Category = ItemCategory.Legendary, Cost = 3200,
                AttackDamage = 40f, AttackSpeedRatio = 0.25f, Lifesteal = 0.10f,
                PercentCurrentHpOnHit = 0.08f,
                Components = new byte[] { 22, 29, 16 },
                Description = "Lưỡi Gươm Suy Vong: Đòn đánh thường gây thêm sát thương vật lý bằng 8% máu hiện tại của mục tiêu."
            });
            list.Add(new ItemDefinition
            {
                Id = 49, Name = "Tam Hợp Kiếm", Category = ItemCategory.Legendary, Cost = 3333,
                AttackDamage = 36f, AttackSpeedRatio = 0.30f, Health = 333f, AbilityHaste = 15f,
                SpellbladeBaseAdRatio = 2.0f,
                Components = new byte[] { 42, 26, 30 },
                Description = "Kiếm Phép (Spellblade): Sau khi tung kỹ năng, đòn đánh kế tiếp gây thêm 200% AD cơ bản sát thương vật lý (hồi 1.5s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 50, Name = "Rìu Mãng Xà", Category = ItemCategory.Legendary, Cost = 3300,
                AttackDamage = 65f, AbilityHaste = 15f, Lifesteal = 0.12f,
                CleaveRatio = 0.40f,
                Components = new byte[] { 27, 22, 25 },
                Description = "Đánh Lan (Cleave): Đòn đánh thường chém lan 40% tổng AD sát thương vật lý ra kẻ địch xung quanh."
            });
            list.Add(new ItemDefinition
            {
                Id = 51, Name = "Kiếm Ma Youmuu", Category = ItemCategory.Legendary, Cost = 2800,
                AttackDamage = 55f, Lethality = 18f, MoveSpeedPercent = 0.04f,
                ActiveKind = ItemActiveKind.YoumuuSpeed, ActiveCooldownSeconds = 45f,
                Components = new byte[] { 41, 16 },
                Description = "Kích hoạt — Bước Chân Bóng Ma: Tăng +20% tốc độ di chuyển trong 6 giây (hồi 45s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 52, Name = "Nguyệt Đao", Category = ItemCategory.Legendary, Cost = 2900,
                AttackDamage = 60f, AbilityHaste = 15f,
                HasEclipsePassive = true,
                Components = new byte[] { 16, 25 },
                Description = "Ánh Trăng Đêm: Gây 2 đòn đánh/kỹ năng riêng biệt lên tướng địch trong 2s sẽ gây thêm 6% máu tối đa và nhận lá chắn 160 + 40% AD cộng thêm (hồi 6s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 53, Name = "Thương Phục Hận Serylda", Category = ItemCategory.Legendary, Cost = 3000,
                AttackDamage = 45f, AbilityHaste = 15f, ArmorPenetrationPercent = 0.30f,
                HasSeryldaSlow = true,
                Components = new byte[] { 25, 44 },
                Description = "Lạnh Thấu Xương: Kỹ năng trúng kẻ địch dưới 50% máu sẽ làm chậm 30% trong 1 giây."
            });
            list.Add(new ItemDefinition
            {
                Id = 54, Name = "Móng Vuốt Sterak", Category = ItemCategory.Legendary, Cost = 3200,
                Health = 400f, BaseAdPercentBonus = 0.45f,
                LifelineShieldBonusHpRatio = 0.60f,
                Components = new byte[] { 16, 26, 4 },
                Description = "Cánh Tay Khổng Lồ: Cộng thêm 45% AD cơ bản. Bảo Hiểm Ma Pháp: Máu tụt dưới 30% tự tạo khiên 60% máu cộng thêm trong 4s (hồi 90s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 55, Name = "Giáp Thiên Thần", Category = ItemCategory.Legendary, Cost = 3200,
                AttackDamage = 55f, Armor = 45f,
                HasGuardianAngel = true,
                Components = new byte[] { 17, 19 },
                Description = "Tái Sinh: Khi chịu sát thương chí tử, lập tức hồi sinh tại chỗ với 50% máu cơ bản và bất tử trong 2.5s (hồi 300s)."
            });
            list.Add(new ItemDefinition
            {
                Id = 56, Name = "Áo Choàng Bóng Tối", Category = ItemCategory.Legendary, Cost = 3000,
                AttackDamage = 50f, Health = 250f, Lethality = 15f,
                HasSpellShield = true,
                Components = new byte[] { 41, 21 },
                Description = "Hóa Giải: Nhận Khiên Phép chặn hoàn toàn kỹ năng địch tiếp theo đánh trúng bạn (hồi 40s)."
            });

            // Mã tăng dần để cửa hàng liệt kê ổn định trong mỗi nhóm.
            list.Sort(CompareById);
            return list;
        }

        private static int CompareById(ItemDefinition left, ItemDefinition right)
        {
            return left.Id.CompareTo(right.Id);
        }
    }
}
