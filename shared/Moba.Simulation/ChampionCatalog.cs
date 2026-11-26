namespace Moba.Simulation
{
    /// <summary>
    /// Danh sách tướng và tướng nào đã chơi được: Lee Sin, Yasuo và Zed có bộ chiêu gốc của game; Shen, Akali, Kennen
    /// hiện ở màn chọn tướng và bị khóa cho tới khi có bộ chiêu gốc của từng tướng.
    /// </summary>
    public static class ChampionCatalog
    {
        public static bool IsPlayable(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin || champion == ChampionId.Yasuo || champion == ChampionId.Zed)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Tên dạng UPPER_SNAKE_CASE dùng trong API và giao diện.
        /// </summary>
        public static string ToApiName(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin)
            {
                return "LEE_SIN";
            }
            if (champion == ChampionId.Yasuo)
            {
                return "YASUO";
            }
            if (champion == ChampionId.Zed)
            {
                return "ZED";
            }
            if (champion == ChampionId.Shen)
            {
                return "SHEN";
            }
            if (champion == ChampionId.Akali)
            {
                return "AKALI";
            }
            if (champion == ChampionId.Kennen)
            {
                return "KENNEN";
            }
            return "NONE";
        }

        /// <summary>
        /// Đổi tên API thành mã tướng. Tên không khớp trả về None.
        /// </summary>
        public static ChampionId FromApiName(string name)
        {
            if (name == "LEE_SIN")
            {
                return ChampionId.LeeSin;
            }
            if (name == "YASUO")
            {
                return ChampionId.Yasuo;
            }
            if (name == "ZED")
            {
                return ChampionId.Zed;
            }
            if (name == "SHEN")
            {
                return ChampionId.Shen;
            }
            if (name == "AKALI")
            {
                return ChampionId.Akali;
            }
            if (name == "KENNEN")
            {
                return ChampionId.Kennen;
            }
            return ChampionId.None;
        }
    }
}
