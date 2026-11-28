using System.Collections.Generic;
using Moba.Client.Match;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Biểu tượng của chiêu thức, phép bổ trợ, đồ, ngọc, hệ ngọc, mảnh ngọc và chân dung tướng, có hai bộ. Mặc định là ảnh gốc của Riot
    /// (Data Dragon 16.22.1, Resources/Icons): giống hệt game gốc, lọc mượt. Thêm ?icons=pixel vào địa chỉ trang để dùng bộ pixel 16 x 16
    /// (Resources/PixelArt/icon_*, dựng bằng tools/art/build-icons.py: thu nhỏ bằng trung bình diện tích, còn vài màu, viền đen một điểm ảnh,
    /// giống mẫu pixel người dùng gửi; riêng Tốc Biến và Thiêu Đốt là hai biểu tượng pixel do người dùng gửi, dùng nguyên).
    /// Mã đồ của trận ánh xạ sang mã đồ của Riot ở bảng bên dưới. Không có tranh thì các hàm trả về null để nơi gọi giữ chữ viết tắt dự phòng.
    /// Mũi tên nâng chiêu, đồng vàng, trụ và kiếm là các hình nhỏ vẽ bằng mã.
    /// </summary>
    public static class PixelIcons
    {
        private static readonly Dictionary<byte, int> itemRiotIds = BuildItemRiotIds();
        private static readonly Dictionary<string, Texture2D> glyphs = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> originals = new Dictionary<string, Texture2D>();

        /// <summary>true: ảnh gốc của Riot (mặc định); false: bộ pixel. Đặt một lần lúc mở trang theo tham số ?icons=.</summary>
        public static bool UseOriginal = true;

        // ----- Tra tranh -----

        public static Texture2D Item(byte itemId)
        {
            int riotId;
            if (!itemRiotIds.TryGetValue(itemId, out riotId))
            {
                return null;
            }
            return Pick("item_" + riotId);
        }

        /// <summary>Biểu tượng bẫy mắt (đồ phụ ô 4), cùng loại với đồ.</summary>
        public static Texture2D Ward()
        {
            return Pick("item_3340");
        }

        public static Texture2D Ability(ChampionId champion, AbilitySlot slot)
        {
            return Ability(champion, slot, 0);
        }

        /// <summary>
        /// Authentic Riot multi-state ability icons loaded from Resources/UI/RiotIcons (Apply(true, true), 0 CPU RAM).
        /// stateVariant = 1 activates Q3 (Yasuo), Q2/W2/E2 (Lee Sin ASU), W2/R2 (Zed).
        /// </summary>
        public static Texture2D Ability(ChampionId champion, AbilitySlot slot, int stateVariant)
        {
            bool recast = stateVariant >= 1;
            if (champion == ChampionId.Yasuo)
            {
                if (slot == AbilitySlot.Q) return RiotMultiState(recast ? "yasuo_q3" : "yasuo_q1", "spell_YasuoQ1Wrapper");
                if (slot == AbilitySlot.W) return RiotMultiState("yasuo_w", "spell_YasuoW");
                if (slot == AbilitySlot.E) return RiotMultiState("yasuo_e", "spell_YasuoE");
                return RiotMultiState("yasuo_r", "spell_YasuoR");
            }
            if (champion == ChampionId.Zed)
            {
                if (slot == AbilitySlot.Q) return RiotMultiState("zed_q", "spell_ZedQ");
                if (slot == AbilitySlot.W) return RiotMultiState(recast ? "zed_w2" : "zed_w1", "spell_ZedW");
                if (slot == AbilitySlot.E) return RiotMultiState("zed_e", "spell_ZedE");
                return RiotMultiState(recast ? "zed_r2" : "zed_r1", "spell_ZedR");
            }
            if (champion != ChampionId.LeeSin)
            {
                return null;
            }
            if (slot == AbilitySlot.Q) return RiotMultiState(recast ? "leesin_q2" : "leesin_q1", "spell_LeeSinQOne");
            if (slot == AbilitySlot.W) return RiotMultiState(recast ? "leesin_w2" : "leesin_w1", "spell_LeeSinWOne");
            if (slot == AbilitySlot.E) return RiotMultiState(recast ? "leesin_e2" : "leesin_e1", "spell_LeeSinEOne");
            return RiotMultiState("leesin_r", "spell_LeeSinR");
        }

        public static Texture2D Passive(ChampionId champion)
        {
            if (champion == ChampionId.Yasuo) return RiotMultiState("yasuo_p", "passive_Yasuo");
            if (champion == ChampionId.Zed) return RiotMultiState("zed_p", "passive_Zed");
            if (champion != ChampionId.LeeSin) return null;
            return RiotMultiState("leesin_p", "passive_LeeSin");
        }

        public static Texture2D Flash()
        {
            return RiotMultiState("summoner_flash", "spell_SummonerFlash");
        }

        public static Texture2D Ignite()
        {
            return RiotMultiState("summoner_ignite", "spell_SummonerDot");
        }

        public static Texture2D Heal()
        {
            return RiotMultiState("summoner_heal", "spell_SummonerHeal");
        }

        public static Texture2D Recall()
        {
            return RiotMultiState("summoner_recall", "spell_SummonerFlash");
        }

        /// <summary>Biểu tượng của một phép bổ trợ theo mã; mã lạ trả null.</summary>
        public static Texture2D Summoner(SummonerSpell spell)
        {
            if (spell == SummonerSpell.Flash)
            {
                return Flash();
            }
            if (spell == SummonerSpell.Ignite)
            {
                return Ignite();
            }
            if (spell == SummonerSpell.Heal)
            {
                return Heal();
            }
            return null;
        }

        /// <summary>
        /// Chân dung tướng: ảnh vuông gốc của Riot (mặc định) hoặc chân dung pixel từ ảnh người dùng gửi; null nếu chưa có.
        /// </summary>
        public static Texture2D Portrait(ChampionId champion)
        {
            string key = PortraitKey(champion);
            if (key.Length == 0)
            {
                return null;
            }
            if (UseOriginal)
            {
                Texture2D original = Original("champion_" + PortraitOriginalName(champion));
                if (original != null)
                {
                    return original;
                }
            }
            return PixelArt.Get("portrait_" + key);
        }

        public static Texture2D Rune(int runeId)
        {
            return Pick("rune_" + runeId);
        }

        public static Texture2D Tree(int treeId)
        {
            return Pick("tree_" + treeId);
        }

        public static Texture2D Shard(int shardId)
        {
            return Pick("shard_" + shardId);
        }

        /// <summary>Tên tệp chân dung pixel (portrait_xxx) của tướng; rỗng nếu chưa có tướng đó.</summary>
        private static string PortraitKey(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin)
            {
                return "leesin";
            }
            if (champion == ChampionId.Yasuo)
            {
                return "yasuo";
            }
            if (champion == ChampionId.Zed)
            {
                return "zed";
            }
            if (champion == ChampionId.Shen)
            {
                return "shen";
            }
            if (champion == ChampionId.Akali)
            {
                return "akali";
            }
            if (champion == ChampionId.Kennen)
            {
                return "kennen";
            }
            return string.Empty;
        }

        /// <summary>Tên ảnh vuông gốc của Riot (Data Dragon) của tướng.</summary>
        private static string PortraitOriginalName(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin)
            {
                return "LeeSin";
            }
            return champion.ToString();
        }

        /// <summary>
        /// Chọn bộ tranh theo <see cref="UseOriginal"/>: ảnh gốc Resources/Icons/xxx, hoặc bản pixel Resources/PixelArt/icon_xxx. Thiếu một bộ
        /// thì lấy bộ còn lại để biểu tượng không bị trống.
        /// </summary>
        private static Texture2D Pick(string name)
        {
            if (UseOriginal)
            {
                Texture2D original = Original(name);
                if (original != null)
                {
                    return original;
                }
                return PixelArt.Get("icon_" + name);
            }
            Texture2D pixel = PixelArt.Get("icon_" + name);
            if (pixel != null)
            {
                return pixel;
            }
            return Original(name);
        }

        /// <summary>Loads an authentic 64x64 Riot multi-state icon from Resources/UI/RiotIcons with Apply(true, true) (0 CPU RAM).</summary>
        private static Texture2D RiotMultiState(string riotIconId, string fallbackLegacyName)
        {
            if (UseOriginal)
            {
                string cacheKey = "rioticon_" + riotIconId;
                Texture2D texture;
                if (originals.TryGetValue(cacheKey, out texture) && texture != null)
                {
                    return texture;
                }
                TextAsset asset = Resources.Load<TextAsset>("UI/RiotIcons/" + riotIconId);
                if (asset != null && asset.bytes != null && asset.bytes.Length > 0)
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    texture.name = riotIconId;
                    if (ImageConversion.LoadImage(texture, asset.bytes, false))
                    {
                        texture.filterMode = FilterMode.Trilinear;
                        texture.wrapMode = TextureWrapMode.Clamp;
                        texture.Apply(true, true);
                        originals[cacheKey] = texture;
                        return texture;
                    }
                    Object.Destroy(texture);
                }
            }
            return Pick(fallbackLegacyName);
        }

        /// <summary>Nạp ảnh gốc của Riot từ Resources/Icons (PNG đuôi .bytes), lọc tam tuyến tính có mip để thu nhỏ không bị răng cưa.</summary>
        private static Texture2D Original(string name)
        {
            Texture2D texture;
            if (originals.TryGetValue(name, out texture) && texture != null)
            {
                return texture;
            }
            TextAsset asset = Resources.Load<TextAsset>("Icons/" + name);
            if (asset == null)
            {
                return null;
            }
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            texture.name = name;
            if (!ImageConversion.LoadImage(texture, asset.bytes, false))
            {
                Object.Destroy(texture);
                return null;
            }
            texture.filterMode = FilterMode.Trilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply(true, true);
            originals[name] = texture;
            return texture;
        }

        // ----- Gắn vào phần tử -----

        /// <summary>
        /// Đặt tranh làm nền, kéo kín khung (bội số nguyên của 16 điểm ảnh thì từng điểm ảnh gốc vuông vắn). Truyền null thì xóa nền.
        /// </summary>
        public static void Apply(VisualElement element, Texture2D texture)
        {
            if (texture == null)
            {
                element.style.backgroundImage = StyleKeyword.None;
                return;
            }
            element.style.backgroundImage = new StyleBackground(texture);
            element.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
        }

        /// <summary>Một ô vuông cạnh size có sẵn tranh (hoặc trống nếu texture null); phần tử không bắt chuột.</summary>
        public static VisualElement Box(Texture2D texture, float size)
        {
            VisualElement box = new VisualElement();
            box.pickingMode = PickingMode.Ignore;
            box.style.width = size;
            box.style.height = size;
            box.style.flexShrink = 0;
            Apply(box, texture);
            return box;
        }

        // ----- Hình nhỏ vẽ bằng mã -----

        /// <summary>Mũi tên chữ V hướng lên 12 x 6 điểm ảnh, màu trắng; nhuộm bằng unityBackgroundImageTintColor. Dùng cho nút nâng chiêu.</summary>
        public static Texture2D Chevron()
        {
            string[] rows = new string[]
            {
                ".....##.....",
                "....####....",
                "...##..##...",
                "..##....##..",
                ".##......##.",
                "##........##"
            };
            return Glyph("chevron", rows, new Color[] { Color.white });
        }

        /// <summary>Trụ 9 x 10 (viền xám đậm, thân đá sáng, răng cưa ở đỉnh): biểu tượng số trụ đã hạ ở đầu cột bảng điểm.</summary>
        public static Texture2D Tower()
        {
            string[] rows = new string[]
            {
                "1.1.1.1.1",
                "111111111",
                ".1222221.",
                ".1222221.",
                ".1222221.",
                ".1222221.",
                ".1222221.",
                "112222211",
                "122222221",
                "111111111"
            };
            Color[] palette = new Color[] { new Color(0.2f, 0.22f, 0.28f), new Color(0.82f, 0.86f, 0.94f) };
            return Glyph("tower", rows, palette);
        }

        /// <summary>Kiếm 9 x 11 (viền xám đậm, lưỡi bạc, cán và chắn tay): biểu tượng số lần hạ gục ở đầu cột bảng điểm.</summary>
        public static Texture2D Sword()
        {
            string[] rows = new string[]
            {
                "....1....",
                "...121...",
                "...121...",
                "...121...",
                "...121...",
                "...121...",
                "..11111..",
                ".1333331.",
                "..11211..",
                "...121...",
                "...111..."
            };
            Color[] palette = new Color[] { new Color(0.2f, 0.22f, 0.28f), new Color(0.88f, 0.92f, 0.98f), new Color(0.96f, 0.78f, 0.28f) };
            return Glyph("sword", rows, palette);
        }

        /// <summary>Đồng vàng 8 x 8: viền vàng đậm, ruột vàng, một điểm sáng.</summary>
        public static Texture2D Coin()
        {
            string[] rows = new string[]
            {
                "..1111..",
                ".122221.",
                "12322221",
                "12222221",
                "12222221",
                "12222221",
                ".122221.",
                "..1111.."
            };
            Color[] palette = new Color[]
            {
                new Color(0.55f, 0.36f, 0.04f),
                new Color(0.96f, 0.76f, 0.16f),
                new Color(1f, 0.93f, 0.62f)
            };
            return Glyph("coin", rows, palette);
        }

        /// <summary>
        /// Dựng hình từ dãy chuỗi: '.' là trong suốt, chữ số 1, 2, 3 là màu thứ nhất, hai, ba của bảng màu. Lọc điểm, tạo một lần rồi dùng chung.
        /// </summary>
        private static Texture2D Glyph(string key, string[] rows, Color[] palette)
        {
            Texture2D texture;
            if (glyphs.TryGetValue(key, out texture) && texture != null)
            {
                return texture;
            }

            int height = rows.Length;
            int width = rows[0].Length;
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "glyph_" + key;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < height; y++)
            {
                string row = rows[y];
                for (int x = 0; x < width; x++)
                {
                    char symbol = row[x];
                    Color color = new Color(0f, 0f, 0f, 0f);
                    if (symbol == '#')
                    {
                        color = palette[0];
                    }
                    else if (symbol >= '1' && symbol <= '9')
                    {
                        color = palette[symbol - '1'];
                    }
                    // Ảnh của Unity có gốc ở dưới: hàng đầu của chuỗi là hàng trên cùng.
                    texture.SetPixel(x, height - 1 - y, color);
                }
            }
            texture.Apply(false, true);
            glyphs[key] = texture;
            return texture;
        }

        /// <summary>
        /// Mã đồ trong trận (ItemCatalog) sang mã đồ của Riot; giá và chỉ số của các món này khớp bản gốc nên dùng đúng biểu tượng của món đó.
        /// </summary>
        private static Dictionary<byte, int> BuildItemRiotIds()
        {
            Dictionary<byte, int> ids = new Dictionary<byte, int>();
            ids.Add(ItemCatalog.HealthPotionId, 2003);
            ids.Add(2, 1036);
            ids.Add(3, 1029);
            ids.Add(4, 1028);
            ids.Add(5, 1042);
            ids.Add(ItemCatalog.BasicBootsId, 1001);
            ids.Add(7, 1033);
            ids.Add(8, 1055);
            ids.Add(16, 1037);
            ids.Add(17, 1038);
            ids.Add(18, 2022);
            ids.Add(19, 1031);
            ids.Add(20, 1057);
            ids.Add(21, 1011);
            ids.Add(22, 1053);
            ids.Add(23, 1083);
            ids.Add(24, 3067);
            ids.Add(25, 3133);
            ids.Add(26, 3044);
            ids.Add(27, 3077);
            ids.Add(28, 3123);
            ids.Add(29, 1043);
            ids.Add(30, 3051);
            ids.Add(32, 3006);
            ids.Add(33, 3047);
            ids.Add(34, 3111);
            ids.Add(35, 3009);
            ids.Add(36, 3071);
            ids.Add(37, 3072);
            ids.Add(ItemCatalog.RefillablePotionId, 2031);
            ids.Add(ItemCatalog.ControlWardId, 2055);
            ids.Add(40, 1018);
            ids.Add(41, 3134);
            ids.Add(42, 3057);
            ids.Add(43, 3086);
            ids.Add(44, 3035);
            ids.Add(45, 3031);
            ids.Add(46, 3046);
            ids.Add(47, 6673);
            ids.Add(48, 3153);
            ids.Add(49, 3078);
            ids.Add(50, 3074);
            ids.Add(51, 3142);
            ids.Add(52, 6692);
            ids.Add(53, 6694);
            ids.Add(54, 3053);
            ids.Add(55, 3026);
            ids.Add(56, 3814);
            return ids;
        }
    }
}
