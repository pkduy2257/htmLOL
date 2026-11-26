using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Phần cửa hàng của luật chơi: mua, bán trang bị, dùng bình máu, tính lại chỉ số tướng từ cấp và trang bị.
    /// Chỉ mua bán được khi đứng trong bệ đá của phe mình hoặc khi đang chờ hồi sinh.
    /// </summary>
    public sealed partial class MatchSimulation
    {
        public static bool CanShop(Unit unit)
        {
            if (!unit.IsAlive)
            {
                return true;
            }
            return MapLayout.IsInOwnFountain(unit.Team, unit.Position)
                || MapLayout.IsInOwnBaseFountain(unit.Team, unit.Position);
        }

        /// <summary>
        /// Mua một món theo luật ghép đồ của game gốc: linh kiện đang có trong túi tự động bị lấy đi và trừ vào giá,
        /// nên chỉ trả phần còn thiếu. Cần đứng ở chỗ mua được, đủ vàng và còn ô trống (ghép đồ thì ô của linh kiện được trả lại).
        /// Bình máu xếp chồng vào ô đang có nếu chưa đầy. Giày chỉ được giữ một đôi, muốn đổi đôi khác phải nâng cấp từ đôi đang có.
        /// </summary>
        private void BuyItem(Unit unit, byte itemId)
        {
            ItemDefinition item = ItemCatalog.Find(itemId);
            if (item == null || !CanShop(unit))
            {
                return;
            }

            PurchasePlan plan = ItemCatalog.PlanPurchase(unit.Inventory, unit.InventoryCounts, item);
            if (unit.Gold < plan.Cost || !ItemCatalog.BootsRuleAllows(unit.Inventory, item, plan))
            {
                return;
            }

            int slot = -1;
            if (item.IsConsumable)
            {
                for (int index = 0; index < ItemCatalog.InventorySlots; index++)
                {
                    if (unit.Inventory[index] == item.Id && unit.InventoryCounts[index] < item.MaxStack)
                    {
                        slot = index;
                        break;
                    }
                }
            }
            if (item.Id == ItemCatalog.RefillablePotionId)
            {
                // Cannot buy a second Refillable Potion if already holding one
                for (int index = 0; index < ItemCatalog.InventorySlots; index++)
                {
                    if (unit.Inventory[index] == ItemCatalog.RefillablePotionId)
                    {
                        return;
                    }
                }
            }
            if (slot < 0)
            {
                if (plan.ConsumedSlots.Count == 0 && FirstEmptySlot(unit) < 0)
                {
                    return;
                }
            }

            PushShopUndoSnapshot(unit);

            if (slot < 0)
            {
                foreach (int consumedSlot in plan.ConsumedSlots)
                {
                    RemoveOneFromSlot(unit, consumedSlot);
                }
                slot = FirstEmptySlot(unit);
            }

            unit.Gold -= plan.Cost;
            if (item.Category == ItemCategory.Legendary && HasRune(unit, RuneCatalog.CashBack))
            {
                // Hoàn Tiền: nhận lại 7.5% giá trang bị huyền thoại.
                unit.Gold += item.Cost * 0.075f;
            }
            unit.Inventory[slot] = item.Id;
            if (item.Id == ItemCatalog.RefillablePotionId)
            {
                unit.InventoryCounts[slot] = ItemCatalog.RefillableMaxCharges;
            }
            else
            {
                unit.InventoryCounts[slot]++;
            }
            RecalculateStats(unit);
        }

        /// <summary>
        /// Bán món ở ô đã chọn, nhận lại 70% giá (bình máu bán từng cái).
        /// </summary>
        private void SellItem(Unit unit, int slot)
        {
            if (slot < 0 || slot >= ItemCatalog.InventorySlots || unit.Inventory[slot] == 0 || !CanShop(unit))
            {
                return;
            }
            ItemDefinition item = ItemCatalog.Find(unit.Inventory[slot]);
            PushShopUndoSnapshot(unit);
            unit.Gold += (float)Math.Floor(item.Cost * ItemCatalog.SellRatio);
            if (item.Id == ItemCatalog.RefillablePotionId)
            {
                unit.InventoryCounts[slot] = 0;
                unit.Inventory[slot] = 0;
            }
            else
            {
                RemoveOneFromSlot(unit, slot);
            }
            RecalculateStats(unit);
        }

        /// <summary>
        /// Dùng đồ kích hoạt / tiêu thụ ở ô đã chọn (Bình Máu, Thuốc Tái Sử Dụng, Mắt Kiểm Soát, Kiếm Ma Youmuu).
        /// </summary>
        private void UseItem(Unit unit, int slot, Vec2 aimPoint)
        {
            if (slot < 0 || slot >= ItemCatalog.InventorySlots || !unit.IsAlive)
            {
                return;
            }
            ItemDefinition item = ItemCatalog.Find(unit.Inventory[slot]);
            if (item == null || item.ActiveKind == ItemActiveKind.None)
            {
                return;
            }

            if (item.ActiveKind == ItemActiveKind.HealthPotion)
            {
                float instant = 0f;
                if (HasRune(unit, RuneCatalog.TimeWarpTonic))
                {
                    // Thuốc Thời Gian: hồi ngay 40%, phần còn lại hồi dần.
                    instant = ItemCatalog.PotionHeal * 0.4f;
                    Heal(unit, instant);
                }
                unit.PotionHealPerSecond = (ItemCatalog.PotionHeal - instant) / ItemCatalog.PotionDuration;
                unit.PotionUntilTick = Tick + TicksFor(ItemCatalog.PotionDuration);
                RemoveOneFromSlot(unit, slot);
                return;
            }

            if (item.ActiveKind == ItemActiveKind.RefillablePotion)
            {
                if (unit.InventoryCounts[slot] <= 0)
                {
                    return;
                }
                float instant = 0f;
                if (HasRune(unit, RuneCatalog.TimeWarpTonic))
                {
                    instant = ItemCatalog.RefillablePotionHeal * 0.4f;
                    Heal(unit, instant);
                }
                unit.PotionHealPerSecond = (ItemCatalog.RefillablePotionHeal - instant) / ItemCatalog.RefillablePotionDuration;
                unit.PotionUntilTick = Tick + TicksFor(ItemCatalog.RefillablePotionDuration);
                // Keep item in inventory at 0 charges so returning to fountain refills it to 2
                unit.InventoryCounts[slot]--;
                AddEvent(SimEventKind.ItemTriggered, unit.Id, item.Id, ItemCatalog.RefillablePotionHeal);
                return;
            }

            if (item.ActiveKind == ItemActiveKind.ControlWard)
            {
                PlaceControlWard(unit, aimPoint);
                RemoveOneFromSlot(unit, slot);
                return;
            }

            if (item.ActiveKind == ItemActiveKind.YoumuuSpeed)
            {
                if (unit.YoumuuCooldownUntilTick > Tick)
                {
                    return;
                }
                unit.YoumuuCooldownUntilTick = Tick + TicksFor(item.ActiveCooldownSeconds);
                unit.YoumuuBuffUntilTick = Tick + TicksFor(ItemCatalog.YoumuuActiveSeconds);
                AddEvent(SimEventKind.ItemTriggered, unit.Id, item.Id, ItemCatalog.YoumuuActiveSeconds);
            }
        }

        private static int FirstEmptySlot(Unit unit)
        {
            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                if (unit.Inventory[index] == 0)
                {
                    return index;
                }
            }
            return -1;
        }

        private static void RemoveOneFromSlot(Unit unit, int slot)
        {
            unit.InventoryCounts[slot]--;
            if (unit.InventoryCounts[slot] <= 0)
            {
                unit.InventoryCounts[slot] = 0;
                unit.Inventory[slot] = 0;
            }
        }

        /// <summary>
        /// Chỉ số tướng = chỉ số gốc theo cấp + tổng chỉ số trang bị. Máu tối đa đổi bao nhiêu thì máu hiện tại đổi bấy nhiêu
        /// (bán đồ máu không làm chết, tối thiểu còn 1 máu).
        /// </summary>
        public void RecalculateStats(Unit unit)
        {
            UnitStats before = unit.Stats;
            UnitStats stats = StatsCatalog.ForChampion(unit.Champion, unit.Level);
            float attackSpeedRatio = 0f;
            float moveSpeedPercent = 0f;
            float critChance = 0f;
            float critDamageBonus = 0f;
            float lethality = 0f;
            float armorPenPercent = 0f;
            float baseAdPercentBonus = 0f;
            float lifesteal = 0f;
            float omnivamp = 0f;
            float abilityHaste = 0f;
            float onHitHeal = 0f;
            float onHitDamage = 0f;
            float percentCurrentHpOnHit = 0f;
            float spellbladeRatio = 0f;
            float cleaveRatio = 0f;
            float lifelineBase = 0f;
            float lifelineBonusHpRatio = 0f;
            bool hasEclipse = false;
            bool hasSeryldaSlow = false;
            bool hasGuardianAngel = false;
            bool hasSpellShield = false;
            int minionKillGold = 0;
            int minionKillGoldLimit = 0;
            int minionKillGoldBonus = 0;
            float grievousRatio = 0f;
            float grievousSeconds = 0f;
            float shredPerStack = 0f;
            int shredMaxStacks = 0;
            float shredSeconds = 0f;

            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                ItemDefinition item = ItemCatalog.Find(unit.Inventory[index]);
                if (item == null || item.IsConsumable)
                {
                    continue;
                }
                stats.AttackDamage += item.AttackDamage;
                stats.BonusAttackDamage += item.AttackDamage;
                stats.MaxHealth += item.Health;
                stats.Armor += item.Armor;
                stats.MagicResist += item.MagicResist;
                stats.MoveSpeed += item.MoveSpeed;
                moveSpeedPercent += item.MoveSpeedPercent;
                attackSpeedRatio += item.AttackSpeedRatio;
                critChance += item.CritChance;
                if (item.CritDamageBonus > critDamageBonus)
                {
                    critDamageBonus = item.CritDamageBonus;
                }
                lethality += item.Lethality;
                if (item.ArmorPenetrationPercent > 0f)
                {
                    // Multiplicative stacking for % penetration: 1 - (1 - p1)*(1 - p2)
                    armorPenPercent = StatsCatalog.StackMultiplicative(armorPenPercent, item.ArmorPenetrationPercent);
                }
                if (item.BaseAdPercentBonus > baseAdPercentBonus)
                {
                    baseAdPercentBonus = item.BaseAdPercentBonus;
                }
                lifesteal += item.Lifesteal;
                omnivamp += item.Omnivamp;
                abilityHaste += item.AbilityHaste;
                onHitHeal += item.OnHitHeal;
                onHitDamage += item.OnHitDamage;
                if (item.PercentCurrentHpOnHit > percentCurrentHpOnHit)
                {
                    percentCurrentHpOnHit = item.PercentCurrentHpOnHit;
                }
                if (item.SpellbladeBaseAdRatio > spellbladeRatio)
                {
                    spellbladeRatio = item.SpellbladeBaseAdRatio;
                }
                if (item.CleaveRatio > cleaveRatio)
                {
                    cleaveRatio = item.CleaveRatio;
                }
                if (item.LifelineShieldBonusHpRatio > lifelineBonusHpRatio)
                {
                    lifelineBonusHpRatio = item.LifelineShieldBonusHpRatio;
                }
                if (item.LifelineShieldBase > lifelineBase)
                {
                    lifelineBase = item.LifelineShieldBase;
                }
                if (item.HasEclipsePassive) hasEclipse = true;
                if (item.HasSeryldaSlow) hasSeryldaSlow = true;
                if (item.HasGuardianAngel) hasGuardianAngel = true;
                if (item.HasSpellShield) hasSpellShield = true;

                // Hiệu ứng không cộng dồn giữa các món: giữ món mạnh nhất.
                if (item.MinionKillGold > minionKillGold)
                {
                    minionKillGold = item.MinionKillGold;
                    minionKillGoldLimit = item.MinionKillGoldLimit;
                    minionKillGoldBonus = item.MinionKillGoldBonus;
                }
                if (item.GrievousRatio > grievousRatio)
                {
                    grievousRatio = item.GrievousRatio;
                    grievousSeconds = item.GrievousSeconds;
                }
                if (item.ArmorShredPerStack > shredPerStack)
                {
                    shredPerStack = item.ArmorShredPerStack;
                    shredMaxStacks = item.ArmorShredMaxStacks;
                    shredSeconds = item.ArmorShredSeconds;
                }
            }

            if (baseAdPercentBonus > 0f)
            {
                float sterakBonus = stats.BaseAttackDamage * baseAdPercentBonus;
                stats.AttackDamage += sterakBonus;
                stats.BonusAttackDamage += sterakBonus;
            }

            if (unit.Champion == ChampionId.Yasuo)
            {
                // Yasuo Patch 26.22: bonus attack speed scales with AS_ratio = 0.67
                stats.AttackSpeed = stats.AttackSpeed + YasuoKit.AttackSpeedRatio * attackSpeedRatio;
            }
            else
            {
                stats.AttackSpeed = stats.AttackSpeed * (1f + attackSpeedRatio);
            }
            stats.MoveSpeedPercent = moveSpeedPercent;
            stats.Lethality = lethality;
            stats.ArmorPenetrationPercent = armorPenPercent;

            // Yasuo Passive "Intent" (Patch 26.22): doubles crit chance; excess crit > 100% converts into +0.5 Bonus AD per 1% excess.
            if (unit.Champion == ChampionId.Yasuo)
            {
                float doubledCrit = critChance * 2f;
                stats.CritChance = Math.Min(1f, doubledCrit);
                if (doubledCrit > 1f)
                {
                    float excessPercent = (doubledCrit - 1f) * 100f;
                    float convertedAd = excessPercent * YasuoKit.ExcessCritToBonusAdPerPercent;
                    stats.AttackDamage += convertedAd;
                    stats.BonusAttackDamage += convertedAd;
                }
                stats.CritDamageMultiplier = (BaseCritMultiplier + critDamageBonus) * YasuoCritDamageScale;
            }
            else
            {
                stats.CritChance = Math.Min(1f, critChance);
                stats.CritDamageMultiplier = BaseCritMultiplier + critDamageBonus;
            }

            // Mảnh ngọc bổ trợ: Máu +65 và Máu Theo Cấp (10 - 180) cộng vào máu tối đa.
            stats.MaxHealth += 65f * ShardCountOf(unit, RuneShards.Health);
            stats.MaxHealth += RuneShards.HealthScalingAt(unit.Level) * ShardCountOf(unit, RuneShards.HealthScaling);

            // Máu cộng thêm vĩnh viễn từ ngọc (Quyền Năng Bất Diệt, Lan Tràn) tính sau trang bị.
            stats.MaxHealth += unit.Rune.BonusHealth;
            if (unit.Rune.OvergrowthBonusGranted)
            {
                stats.MaxHealth = stats.MaxHealth * 1.035f;
            }

            unit.Stats = stats;
            unit.ItemLifesteal = lifesteal;
            unit.ItemOmnivamp = omnivamp;
            unit.ItemAbilityHaste = abilityHaste;
            unit.ItemOnHitHeal = onHitHeal;
            unit.ItemOnHitDamage = onHitDamage;
            unit.ItemPercentCurrentHpOnHit = percentCurrentHpOnHit;
            unit.ItemSpellbladeRatio = spellbladeRatio;
            unit.ItemCleaveRatio = cleaveRatio;
            unit.ItemLifelineBase = lifelineBase;
            unit.ItemLifelineBonusHpRatio = lifelineBonusHpRatio;
            unit.ItemHasEclipse = hasEclipse;
            unit.ItemHasSeryldaSlow = hasSeryldaSlow;
            unit.ItemHasGuardianAngel = hasGuardianAngel;
            unit.ItemHasSpellShield = hasSpellShield;
            unit.ItemMinionKillGold = minionKillGold;
            unit.ItemMinionKillGoldLimit = minionKillGoldLimit;
            unit.ItemMinionKillGoldBonus = minionKillGoldBonus;
            unit.ItemGrievousRatio = grievousRatio;
            unit.ItemGrievousSeconds = grievousSeconds;
            unit.ItemArmorShredPerStack = shredPerStack;
            unit.ItemArmorShredMaxStacks = shredMaxStacks;
            unit.ItemArmorShredSeconds = shredSeconds;
            if (minionKillGold == 0)
            {
                // Bán món cho thưởng lính thì tiến độ đếm lính bắt đầu lại từ đầu.
                unit.MinionKillGoldCount = 0;
            }
            if (before != null && unit.IsAlive)
            {
                unit.Health = Math.Max(1f, Math.Min(stats.MaxHealth, unit.Health + stats.MaxHealth - before.MaxHealth));
            }
        }

        private void UpdatePotion(Unit unit)
        {
            if (!unit.IsAlive || unit.PotionUntilTick <= Tick)
            {
                return;
            }
            Heal(unit, unit.PotionHealPerSecond * tickSeconds);
        }

        /// <summary>
        /// Hồi máu có tính hiệu ứng giảm hồi máu đang chịu (Vết thương sâu). Hút máu, bình máu và Thu hoạch đều đi qua đây;
        /// bệ đá hồi máu riêng nên không bị giảm.
        /// </summary>
        private void Heal(Unit unit, float amount)
        {
            if (amount <= 0f || !unit.IsAlive)
            {
                return;
            }
            float scale = 1f;
            if (unit.GrievousUntilTick >= Tick)
            {
                scale = 1f - unit.GrievousRatio;
            }
            if (HasRune(unit, RuneCatalog.Revitalize))
            {
                scale = scale * RevitalizeFactor(unit);
            }
            float before = unit.Health;
            unit.Health = Math.Min(unit.Stats.MaxHealth, unit.Health + amount * scale);
            float gained = unit.Health - before;
            if (unit.Kind == UnitKind.Champion && gained >= 12f)
            {
                AddEvent(SimEventKind.HealApplied, unit.Id, unit.Id, gained);
            }
        }
    }
}
