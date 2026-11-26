namespace Moba.Simulation
{
    /// <summary>
    /// Chọn phép bổ trợ cho hai ô D và F, kiểm tra tướng có đang mang phép đó không, và luật của Hồi Máu
    /// (Tốc Biến và Thiêu Đốt nằm ở <c>MatchSimulation.Abilities.cs</c> từ bản đầu).
    /// </summary>
    public sealed partial class MatchSimulation
    {
        /// <summary>
        /// Đặt phép bổ trợ cho hai ô D và F của một tướng, gọi trước khi trận chạy. Cặp không hợp lệ (trùng nhau hoặc có phép lạ) thì bỏ qua, tướng giữ cặp hiện có.
        /// </summary>
        public void SetSummonerSpells(Unit unit, SummonerSpell spellD, SummonerSpell spellF)
        {
            if (!SummonerKit.IsValidPair(spellD, spellF))
            {
                return;
            }
            unit.SpellD = spellD;
            unit.SpellF = spellF;
        }

        /// <summary>Tướng có đang mang phép này ở ô D hoặc F không.</summary>
        private static bool HasSpell(Unit unit, SummonerSpell spell)
        {
            return unit.SpellD == spell || unit.SpellF == spell;
        }

        /// <summary>
        /// Hồi Máu: hồi máu cho người dùng và cho một đồng minh là tướng trong tầm (người đang mất máu nhiều nhất), cả hai được tăng tốc chạy trong thời gian ngắn.
        /// Hồi chiêu kéo dài nên không dùng được lúc đang hồi. Đơn vị vừa nhận Hồi Máu trong 35 giây chỉ được nửa lượng máu. Trận 1 đấu 1 không có đồng minh nên chỉ hồi cho chính mình.
        /// </summary>
        private void CastHeal(Unit unit)
        {
            if (unit.HealCooldown > 0f)
            {
                return;
            }
            Unit ally = FindMostWoundedAllyChampion(unit, SummonerKit.HealRange);
            float amount = SummonerKit.HealAmount(unit.Level);
            float selfAmount = ReceiveSummonerHeal(unit, amount);
            int allyId = 0;
            if (ally != null)
            {
                ReceiveSummonerHeal(ally, amount);
                allyId = ally.Id;
            }
            unit.HealCooldown = SummonerCooldown(unit, SummonerKit.HealCooldown);
            AddEvent(SimEventKind.Healed, unit.Id, allyId, selfAmount);
        }

        /// <summary>Một đơn vị nhận Hồi Máu: giảm nửa nếu vừa nhận gần đây, hồi máu (có tính Vết thương sâu), tăng tốc chạy và ghi lại lần nhận. Trả về lượng máu trước khi giảm vì Vết thương sâu.</summary>
        private float ReceiveSummonerHeal(Unit target, float amount)
        {
            float scaled = amount;
            if (target.HealRecentUntilTick >= Tick)
            {
                scaled = amount * 0.5f;
            }
            Heal(target, scaled);
            target.HealRecentUntilTick = Tick + TicksFor(SummonerKit.HealRecentSeconds);
            target.HasteRatio = SummonerKit.HealHasteRatio;
            target.HasteUntilTick = Tick + TicksFor(SummonerKit.HealHasteSeconds);
            return scaled;
        }

        /// <summary>Đồng minh là tướng, còn sống, trong tầm và mất nhiều máu nhất (tính theo lượng máu đã mất); không có thì null. Không bao gồm chính người dùng, phân thân hay Tường Gió.</summary>
        private Unit FindMostWoundedAllyChampion(Unit unit, float range)
        {
            Unit best = null;
            float bestMissing = -1f;
            foreach (Unit other in units)
            {
                if (other == unit || other.Kind != UnitKind.Champion || other.Team != unit.Team || !other.IsAlive)
                {
                    continue;
                }
                if (Vec2.Distance(unit.Position, other.Position) > range)
                {
                    continue;
                }
                float missing = other.Stats.MaxHealth - other.Health;
                if (missing > bestMissing)
                {
                    bestMissing = missing;
                    best = other;
                }
            }
            return best;
        }

        /// <summary>Tỉ lệ tăng tốc chạy đang có (0 nếu đã hết hạn), cộng vào các tỉ lệ tốc chạy khác.</summary>
        private float CurrentHaste(Unit unit)
        {
            if (unit.HasteUntilTick < Tick)
            {
                return 0f;
            }
            return unit.HasteRatio;
        }
    }
}
