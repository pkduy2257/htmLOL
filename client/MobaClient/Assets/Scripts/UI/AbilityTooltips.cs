using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.UI
{
    /// <summary>
    /// Nội dung hộp mô tả của chiêu thức, phép bổ trợ và mắt trên thanh kỹ năng. Mọi con số lấy thẳng từ <see cref="LeeSinKit"/>, <see cref="YasuoKit"/>
    /// và <see cref="ZedKit"/> theo bậc chiêu hiện tại (bậc 0 thì hiện số của bậc 1), nên khớp với cách mô phỏng tính. Tên chiêu là tên gốc của tướng.
    /// </summary>
    public static class AbilityTooltips
    {
        public static TooltipContent Passive(ChampionId champion)
        {
            if (champion == ChampionId.Yasuo)
            {
                TooltipContent yasuo = new TooltipContent();
                yasuo.Icon = PixelIcons.Passive(champion);
                yasuo.Title = "Đạo Của Lãng Khách (nội tại)";
                yasuo.Body = "Đi bao nhiêu thì tích Nhịp bấy nhiêu (đầy sau " + Number(YasuoKit.FlowDistanceForFull) + " đơn vị đường đi). Nhịp đầy thì lần chịu sát thương "
                    + "kế tiếp từ tướng địch kích hoạt lá chắn " + Number(YasuoKit.FlowShield(1)) + " (cấp 1) tới " + Number(YasuoKit.FlowShield(18))
                    + " (cấp 18) trong " + Number(YasuoKit.FlowShieldSeconds) + " giây, rồi Nhịp về 0.";
                return yasuo;
            }
            if (champion == ChampionId.Zed)
            {
                TooltipContent zed = new TooltipContent();
                zed.Icon = PixelIcons.Passive(champion);
                zed.Title = "Khinh Thường Kẻ Yếu (nội tại)";
                zed.Body = "Đòn đánh thường lên tướng địch dưới " + Percent(ZedKit.PassiveHealthThreshold) + " máu gây thêm sát thương phép bằng "
                    + Percent(ZedKit.PassiveRatio(1)) + " máu tối đa của họ (" + Percent(ZedKit.PassiveRatio(7)) + " ở cấp 7, "
                    + Percent(ZedKit.PassiveRatio(17)) + " ở cấp 17), mỗi tướng địch một lần mỗi " + Number(ZedKit.PassiveCooldownSeconds) + " giây.";
                return zed;
            }
            if (champion != ChampionId.LeeSin)
            {
                return null;
            }
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Passive(champion);
            content.Title = "Loạn Đả (nội tại)";
            content.Body = "Sau khi dùng chiêu thức, " + LeeSinKit.FlurryAttacks + " đòn đánh thường kế tiếp trong "
                + Number(LeeSinKit.FlurryDurationSeconds) + " giây tăng " + Percent(LeeSinKit.FlurryAttackSpeedBonus)
                + " tốc độ đánh và hồi " + Number(LeeSinKit.FlurryEnergyPerHit) + " nội năng mỗi đòn.";
            return content;
        }

        public static TooltipContent Ability(ChampionId champion, AbilitySlot slot, int rank)
        {
            if (champion == ChampionId.Yasuo)
            {
                return YasuoAbility(slot, rank);
            }
            if (champion == ChampionId.Zed)
            {
                return ZedAbility(slot, rank);
            }
            if (champion != ChampionId.LeeSin)
            {
                return null;
            }
            int index = Mathf.Max(1, rank) - 1;
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Ability(champion, slot);

            if (slot == AbilitySlot.Q)
            {
                content.Title = "Sóng Âm / Vô Ảnh Cước [Q]";
                content.Cost = Number(LeeSinKit.QEnergyCost) + " nội năng (lần hai " + Number(LeeSinKit.Q2EnergyCost) + ")";
                content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.QCooldown[index]) + " giây";
                content.Body = "Phóng sóng âm tầm " + Number(LeeSinKit.QRange) + ", trúng mục tiêu đầu tiên gây "
                    + Number(LeeSinKit.QDamage[index]) + " (+" + Percent(LeeSinKit.QBonusAdRatio) + " sát thương công cộng thêm) sát thương vật lý và đánh dấu mục tiêu "
                    + Number(LeeSinKit.QMarkSeconds) + " giây.\nBấm lại trong " + Number(LeeSinKit.RecastWindowSeconds)
                    + " giây để lao tới mục tiêu bị đánh dấu, gây lại số sát thương trên và thêm " + Percent(LeeSinKit.Q2MissingHealthRatio)
                    + " máu đã mất của mục tiêu.";
            }
            else if (slot == AbilitySlot.W)
            {
                content.Title = "Hộ Thể / Kiên Định [W]";
                content.Cost = Number(LeeSinKit.WEnergyCost) + " nội năng (lần hai " + Number(LeeSinKit.W2EnergyCost) + ")";
                content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.WCooldown) + " giây";
                content.Body = "Lướt tới đồng minh hoặc mắt trong tầm " + Number(LeeSinKit.WRange) + " (hoặc tự dùng) để nhận khiên "
                    + Number(LeeSinKit.WShield[index]) + " trong " + Number(LeeSinKit.WShieldSeconds) + " giây.\nBấm lại trong "
                    + Number(LeeSinKit.RecastWindowSeconds) + " giây để hút máu " + Percent(LeeSinKit.W2Lifesteal[index]) + " trong "
                    + Number(LeeSinKit.W2Seconds) + " giây.";
            }
            else if (slot == AbilitySlot.E)
            {
                content.Title = "Địa Chấn / Dư Chấn [E]";
                content.Cost = Number(LeeSinKit.EEnergyCost) + " nội năng (lần hai " + Number(LeeSinKit.E2EnergyCost) + ")";
                content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.ECooldown[index]) + " giây";
                content.Body = "Dậm đất gây " + Number(LeeSinKit.EDamage[index]) + " (+" + Percent(LeeSinKit.EBonusAdRatio)
                    + " sát thương công cộng thêm) sát thương phép lên kẻ địch trong bán kính " + Number(LeeSinKit.ERadius)
                    + " và đánh dấu họ.\nBấm lại trong " + Number(LeeSinKit.RecastWindowSeconds) + " giây để làm chậm kẻ bị đánh dấu trong bán kính "
                    + Number(LeeSinKit.E2Radius) + " đi " + Percent(LeeSinKit.E2Slow[index]) + " trong " + Number(LeeSinKit.E2SlowSeconds)
                    + " giây, giảm dần.";
            }
            else
            {
                content.Title = "Nộ Long Cước [R]";
                content.Cost = "Không tốn năng lượng";
                content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.RCooldown[index]) + " giây";
                content.Body = "Đá tướng địch ở sát bên bay ngược ra xa " + Number(LeeSinKit.RKnockbackDistance) + ", gây "
                    + Number(LeeSinKit.RDamage[index]) + " (+" + Percent(LeeSinKit.RBonusAdRatio)
                    + " sát thương công cộng thêm) sát thương vật lý.\nAi bị va trúng trên đường bay cũng chịu sát thương và bị hất tung "
                    + Number(LeeSinKit.RCollisionKnockupSeconds) + " giây.";
            }
            return content;
        }

        private static TooltipContent YasuoAbility(AbilitySlot slot, int rank)
        {
            int index = Mathf.Max(1, rank) - 1;
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Ability(ChampionId.Yasuo, slot);
            if (slot == AbilitySlot.Q)
            {
                content.Title = "Bão Kiếm [Q]";
                content.Cost = "Không tốn tài nguyên";
                content.Cooldown = "Hồi chiêu " + Number(YasuoKit.QCooldown) + " giây, giảm theo tốc độ đánh (tối thiểu " + Number(YasuoKit.QMinCooldown) + ")";
                content.Body = "Đâm thẳng tầm " + Number(YasuoKit.QRange) + ", gây " + Number(YasuoKit.QDamage[index]) + " (+" + Percent(YasuoKit.QAdRatio)
                    + " tổng sát thương công) sát thương vật lý lên mọi kẻ địch trên đường đâm; trúng thì được một tầng Tụ Bão trong " + Number(YasuoKit.QStackSeconds)
                    + " giây.\nĐủ " + YasuoKit.QMaxStacks + " tầng thì lần Q kế tiếp bắn lốc xoáy tầm " + Number(YasuoKit.QTornadoRange) + " hất tung "
                    + Number(YasuoKit.QKnockupSeconds) + " giây.\nDùng lúc đang lướt bằng E thì quét hình tròn bán kính " + Number(YasuoKit.QCircleRadius) + ".";
            }
            else if (slot == AbilitySlot.W)
            {
                content.Title = "Tường Gió [W]";
                content.Cost = "Không tốn tài nguyên";
                content.Cooldown = "Hồi chiêu " + Number(YasuoKit.WCooldown[index]) + " giây";
                content.Body = "Dựng tường gió rộng " + Number(YasuoKit.WWidth[index]) + " cách " + Number(YasuoKit.WDistance) + " đơn vị theo hướng chỉ, chặn mọi đạn của kẻ địch trong "
                    + Number(YasuoKit.WSeconds) + " giây.";
            }
            else if (slot == AbilitySlot.E)
            {
                content.Title = "Quét Kiếm [E]";
                content.Cost = "Không tốn tài nguyên";
                content.Cooldown = "Hồi chiêu " + Number(YasuoKit.ECooldown[index]) + " giây; mỗi kẻ địch " + Number(YasuoKit.EPerTargetSeconds[index]) + " giây một lần";
                content.Body = "Lướt xuyên một kẻ địch trong tầm " + Number(YasuoKit.ERange) + ", gây " + Number(YasuoKit.EDamage[index]) + " (+" + Percent(YasuoKit.EBonusAdRatio)
                    + " sát thương công cộng thêm) sát thương phép. Mỗi lần lướt cộng " + Percent(YasuoKit.EBonusPerStack) + " sát thương cho lần sau trong "
                    + Number(YasuoKit.EStackSeconds) + " giây, tối đa " + YasuoKit.EMaxStacks + " tầng.";
            }
            else
            {
                content.Title = "Trăng Trối [R]";
                content.Cost = "Không tốn tài nguyên";
                content.Cooldown = "Hồi chiêu " + Number(YasuoKit.RCooldown[index]) + " giây";
                content.Body = "Dịch chuyển tới tướng địch đang bị hất tung trong tầm " + Number(YasuoKit.RRange) + ", gây " + Number(YasuoKit.RDamage[index]) + " (+"
                    + Percent(YasuoKit.RBonusAdRatio) + " sát thương công cộng thêm) sát thương vật lý và giữ mọi kẻ địch đang bị hất tung quanh đó trên không thêm "
                    + Number(YasuoKit.RHoldSeconds) + " giây. Nhịp đầy ngay nhưng mất hết tầng Tụ Bão.";
            }
            return content;
        }

        private static TooltipContent ZedAbility(AbilitySlot slot, int rank)
        {
            int index = Mathf.Max(1, rank) - 1;
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Ability(ChampionId.Zed, slot);
            if (slot == AbilitySlot.Q)
            {
                content.Title = "Phi Tiêu Sắc Lẻm [Q]";
                content.Cost = Number(ZedKit.QCost[index]) + " năng lượng";
                content.Cooldown = "Hồi chiêu " + Number(ZedKit.QCooldown) + " giây";
                content.Body = "Zed và các phân thân cùng ném phi tiêu tầm " + Number(ZedKit.QRange) + ", mỗi phi tiêu gây " + Number(ZedKit.QDamage[index]) + " (+"
                    + Percent(ZedKit.QBonusAdRatio) + " sát thương công cộng thêm) sát thương vật lý lên kẻ địch đầu tiên và " + Percent(ZedKit.QPassthroughRatio)
                    + " lên mỗi kẻ bị xuyên qua.";
            }
            else if (slot == AbilitySlot.W)
            {
                content.Title = "Phân Thân Bóng Tối [W]";
                content.Cost = Number(ZedKit.WCost[index]) + " năng lượng";
                content.Cooldown = "Hồi chiêu " + Number(ZedKit.WCooldown[index]) + " giây";
                content.Body = "Phân thân lướt tới tầm " + Number(ZedKit.WRange) + " rồi đứng yên " + Number(ZedKit.WShadowSeconds) + " giây, bắt chước Q và E của Zed.\nBấm lại để đổi chỗ với phân thân.\n"
                    + "Cùng một chiêu trúng một kẻ bằng hai nhát thì hồi " + Number(ZedKit.WEnergyRestore[index]) + " năng lượng.";
            }
            else if (slot == AbilitySlot.E)
            {
                content.Title = "Đường Kiếm Bóng Tối [E]";
                content.Cost = Number(ZedKit.ECost) + " năng lượng";
                content.Cooldown = "Hồi chiêu " + Number(ZedKit.ECooldown[index]) + " giây";
                content.Body = "Zed và các phân thân cùng quét quanh mình bán kính " + Number(ZedKit.ERadius) + ", gây " + Number(ZedKit.EDamage[index]) + " (+"
                    + Percent(ZedKit.EBonusAdRatio) + " sát thương công cộng thêm) sát thương vật lý (mỗi kẻ một lần). Kẻ trúng nhát của phân thân bị làm chậm "
                    + Percent(ZedKit.ESlow[index]) + " trong " + Number(ZedKit.ESlowSeconds) + " giây. Mỗi tướng địch trúng nhát của chính Zed giảm hồi chiêu W "
                    + Number(ZedKit.EWCooldownReduction) + " giây.";
            }
            else
            {
                content.Title = "Dấu Ấn Tử Thần [R]";
                content.Cost = "Không tốn tài nguyên";
                content.Cooldown = "Hồi chiêu " + Number(ZedKit.RCooldown[index]) + " giây";
                content.Body = "Lướt tới tướng địch trong tầm " + Number(ZedKit.RRange) + " (không bị chọn làm mục tiêu trong lúc lướt), để lại phân thân " + Number(ZedKit.RShadowSeconds)
                    + " giây và khắc dấu " + Number(ZedKit.RMarkSeconds) + " giây. Dấu nổ gây " + Percent(ZedKit.RPopAdRatio) + " tổng sát thương công cộng với "
                    + Percent(ZedKit.RDamageAmp[index]) + " sát thương Zed đã gây lên mục tiêu trong lúc có dấu.\nBấm lại để đổi chỗ với phân thân.";
            }
            return content;
        }

        /// <summary>Hộp mô tả của một phép bổ trợ ở ô phím key (D hoặc F); level là cấp của tướng.</summary>
        public static TooltipContent Summoner(SummonerSpell spell, string key, int level)
        {
            if (spell == SummonerSpell.Heal)
            {
                return Heal(level, key);
            }
            if (spell == SummonerSpell.Ignite)
            {
                return Ignite(level, key);
            }
            return Flash(key);
        }

        public static TooltipContent Flash(string key)
        {
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Flash();
            content.Title = "Tốc Biến [" + key + "]";
            content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.FlashCooldown) + " giây";
            content.Body = "Dịch chuyển tức thời " + Number(LeeSinKit.FlashDistance) + " đơn vị về phía con trỏ chuột.";
            return content;
        }

        public static TooltipContent Heal(int level, string key)
        {
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Heal();
            content.Title = "Hồi Máu [" + key + "]";
            content.Cooldown = "Hồi chiêu " + Number(SummonerKit.HealCooldown) + " giây";
            content.Body = "Hồi " + Number(SummonerKit.HealAmount(Mathf.Max(1, level))) + " máu (90 ở cấp 1, thêm 15 mỗi cấp, tối đa 345) và tăng "
                + Percent(SummonerKit.HealHasteRatio) + " tốc chạy trong " + Number(SummonerKit.HealHasteSeconds) + " giây cho mình và đồng minh là tướng trong tầm "
                + Number(SummonerKit.HealRange) + ". Người vừa nhận Hồi Máu trong " + Number(SummonerKit.HealRecentSeconds) + " giây chỉ được hồi một nửa.";
            return content;
        }

        public static TooltipContent Ignite(int level, string key)
        {
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Ignite();
            content.Title = "Thiêu Đốt [" + key + "]";
            content.Cooldown = "Hồi chiêu " + Number(LeeSinKit.IgniteCooldown) + " giây";
            content.Body = "Thiêu cháy tướng địch trong tầm " + Number(LeeSinKit.IgniteRange) + ", gây tổng cộng "
                + Number(LeeSinKit.IgniteTotalDamage(Mathf.Max(1, level))) + " sát thương chuẩn trong " + Number(LeeSinKit.IgniteDuration) + " giây.";
            return content;
        }

        public static TooltipContent Ward()
        {
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Ward();
            content.Title = "Mắt cảnh báo [4]";
            content.Cooldown = "Hồi lại 1 mắt sau " + Number(LeeSinKit.WardRechargeSeconds) + " giây";
            content.Body = "Cắm mắt tại điểm chỉ trong tầm " + Number(LeeSinKit.WardRange) + ", tồn tại " + Number(LeeSinKit.WardLifetimeSeconds)
                + " giây; giữ tối đa " + LeeSinKit.WardMaxCharges + " mắt.";
            return content;
        }

        private static string Number(float value)
        {
            return value.ToString("0.#");
        }

        /// <summary>Tỉ lệ 0,4 thành "40%"; 0,095 thành "9.5%".</summary>
        private static string Percent(float ratio)
        {
            return (ratio * 100f).ToString("0.#") + "%";
        }
    }
}
