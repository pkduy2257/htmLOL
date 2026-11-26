using System;

namespace Moba.Simulation
{
    /// <summary>
    /// Hằng số và tên gọi của các phép bổ trợ. Tốc Biến và Thiêu Đốt giữ hằng số trong <see cref="LeeSinKit"/> từ bản đầu; Hồi Máu ở đây
    /// theo Data Dragon 16.22.1 (SummonerHeal): hồi 90 máu ở cấp 1, thêm 15 mỗi cấp tới 345 ở cấp 18, tăng 30% tốc chạy trong 1 giây
    /// cho người dùng và đồng minh được hồi, hồi chiêu 240 giây, tầm 875, hồi máu giảm một nửa với đơn vị vừa nhận Hồi Máu trong 35 giây.
    /// </summary>
    public static class SummonerKit
    {
        public const float HealCooldown = 240f;
        public const float HealRange = 875f;
        public const float HealBase = 90f;
        public const float HealPerLevel = 15f;
        public const float HealHasteRatio = 0.3f;
        public const float HealHasteSeconds = 1f;
        public const float HealRecentSeconds = 35f;

        /// <summary>Lượng máu Hồi Máu trả cho một đơn vị ở cấp của người dùng (kẹp trong 1 đến 18), chưa tính giảm một nửa và Vết thương sâu.</summary>
        public static float HealAmount(int level)
        {
            int clamped = Math.Max(1, Math.Min(18, level));
            return HealBase + HealPerLevel * (clamped - 1);
        }

        /// <summary>Tên hiển thị tiếng Việt của phép.</summary>
        public static string DisplayName(SummonerSpell spell)
        {
            if (spell == SummonerSpell.Flash)
            {
                return "Tốc Biến";
            }
            if (spell == SummonerSpell.Ignite)
            {
                return "Thiêu Đốt";
            }
            if (spell == SummonerSpell.Heal)
            {
                return "Hồi Máu";
            }
            return "Chưa chọn";
        }

        /// <summary>Tên phép trong API phòng chờ: FLASH, IGNITE, HEAL.</summary>
        public static string ToApiName(SummonerSpell spell)
        {
            if (spell == SummonerSpell.Flash)
            {
                return "FLASH";
            }
            if (spell == SummonerSpell.Ignite)
            {
                return "IGNITE";
            }
            if (spell == SummonerSpell.Heal)
            {
                return "HEAL";
            }
            return "NONE";
        }

        /// <summary>Đổi tên API về phép; tên lạ trả <see cref="SummonerSpell.None"/>.</summary>
        public static SummonerSpell FromApiName(string name)
        {
            if (name == "FLASH")
            {
                return SummonerSpell.Flash;
            }
            if (name == "IGNITE")
            {
                return SummonerSpell.Ignite;
            }
            if (name == "HEAL")
            {
                return SummonerSpell.Heal;
            }
            return SummonerSpell.None;
        }

        /// <summary>Hai phép có hợp lệ làm cặp D và F không: cả hai đều là phép thật và khác nhau.</summary>
        public static bool IsValidPair(SummonerSpell spellD, SummonerSpell spellF)
        {
            if (spellD == SummonerSpell.None || spellF == SummonerSpell.None)
            {
                return false;
            }
            return spellD != spellF;
        }
    }
}
