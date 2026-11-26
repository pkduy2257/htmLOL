using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Khung và vòng pixel art dựng bằng code cho giao diện, cùng ngôn ngữ với nền 2.5D pixel mềm của làn đường: nét 1 điểm ảnh gốc, bo góc bằng cách cắt bậc,
    /// gờ sáng phía trên trái và gờ tối phía dưới phải (ánh sáng đổ từ trên trái như ảnh nền), đinh tán vàng ở bốn góc cửa sổ, màu đồng ấm thay vì vàng chói.
    /// Khung vuông là ảnh cắt chín mảnh phóng bội số nguyên, không làm mịn; vòng tròn vẽ trên lưới ô 3 x 3 điểm ảnh màn hình nên mép tròn thành bậc thang đều.
    /// </summary>
    public static class PixelFrames
    {
        /// <summary>Kiểu viền của vòng tròn.</summary>
        public enum RingStyle
        {
            /// <summary>Vòng đồng sáng của ngọc đang chọn.</summary>
            Gold = 0,

            /// <summary>Vòng xám tím mờ của ngọc chưa chọn.</summary>
            Dim = 1,

            /// <summary>Vòng theo màu truyền vào (màu hệ ngọc).</summary>
            Tinted = 2
        }

        /// <summary>Số điểm ảnh màn hình của một ô lưới trên vòng tròn và hình thoi.</summary>
        public const int Block = 3;

        /// <summary>Số lần phóng của khung cắt chín mảnh.</summary>
        public const float FrameScale = 2f;

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        private static readonly Color32 Outline = new Color32(12, 9, 16, 255);
        private static readonly Color32 BronzeDark = new Color32(70, 54, 34, 255);
        private static readonly Color32 BronzeLight = new Color32(190, 158, 98, 255);
        private static readonly Color32 BronzeShade = new Color32(112, 88, 52, 255);
        private static readonly Color32 Stud = new Color32(236, 206, 134, 255);
        private static readonly Color32 Gap = new Color32(24, 19, 14, 255);
        private static readonly Color32 InnerLine = new Color32(44, 38, 58, 255);

        // ----- Khung vuông cắt chín mảnh -----

        /// <summary>
        /// Gắn khung cắt chín mảnh làm nền cho một phần tử và bỏ nền, viền cũ của nó. slice là bề rộng mép khung tính bằng điểm ảnh của ảnh; ảnh phóng
        /// <see cref="FrameScale"/> lần nên vùng nội dung phải cách mép ít nhất slice x FrameScale điểm ảnh (đặt padding).
        /// </summary>
        public static void ApplyFrame(VisualElement element, Texture2D frame, int slice)
        {
            element.style.backgroundImage = new StyleBackground(frame);
            element.style.unitySliceLeft = slice;
            element.style.unitySliceRight = slice;
            element.style.unitySliceTop = slice;
            element.style.unitySliceBottom = slice;
            element.style.unitySliceScale = FrameScale;
            element.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            element.style.borderTopWidth = 0;
            element.style.borderBottomWidth = 0;
            element.style.borderLeftWidth = 0;
            element.style.borderRightWidth = 0;
            element.style.borderTopLeftRadius = 0;
            element.style.borderTopRightRadius = 0;
            element.style.borderBottomLeftRadius = 0;
            element.style.borderBottomRightRadius = 0;
        }

        /// <summary>Khung cửa sổ 32 x 32: viền nhiều lớp đồng ấm, đinh tán vàng ở góc, nền xanh tím rất tối. Cắt 12 điểm ảnh.</summary>
        public static Texture2D Window()
        {
            return Square("window", 32, new Color32(10, 9, 20, 255), true);
        }

        /// <summary>Khung hộp mô tả 24 x 24 gọn hơn, nền tối hơn, không đinh tán. Cắt 8 điểm ảnh.</summary>
        public static Texture2D TooltipBox()
        {
            return Square("tooltip", 24, new Color32(6, 6, 12, 255), false);
        }

        /// <summary>Nút bấm 16 x 16; hover là bản nền ấm hơn. Cắt 6 điểm ảnh.</summary>
        public static Texture2D ButtonBox(bool hover)
        {
            Color32 fill = new Color32(22, 22, 32, 255);
            if (hover)
            {
                fill = new Color32(52, 44, 30, 255);
            }
            return Square("button" + hover, 16, fill, false);
        }

        /// <summary>Nút hành động chính 16 x 16: nền đồng sáng. Cắt 6 điểm ảnh.</summary>
        public static Texture2D PrimaryBox(bool hover)
        {
            Color32 fill = new Color32(168, 136, 80, 255);
            if (hover)
            {
                fill = new Color32(204, 170, 104, 255);
            }
            return Square("primary" + hover, 16, fill, false);
        }

        private static Texture2D Square(string key, int size, Color32 fill, bool studs)
        {
            Texture2D cached;
            if (cache.TryGetValue(key, out cached))
            {
                return cached;
            }
            Texture2D texture = NewTexture(size, size, key);
            Color32[] pixels = new Color32[size * size];
            for (int row = 0; row < size; row++)
            {
                for (int x = 0; x < size; x++)
                {
                    // row tính từ trên xuống, còn ảnh của UI Toolkit có gốc ở dưới nên lật lại khi ghi.
                    pixels[(size - 1 - row) * size + x] = SquarePixel(x, row, size, fill, studs);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            cache[key] = texture;
            return texture;
        }

        /// <summary>
        /// Điểm ảnh (x, y) của khung vuông, y tính từ trên xuống. Từ ngoài vào: đen (cắt chéo ba điểm ở mỗi góc cho bo bậc), đồng tối, đồng sáng ở cạnh trên và trái hoặc
        /// đồng nhạt ở cạnh dưới và phải, khe tối, vạch tím mờ (cửa sổ) rồi nền. Đinh tán 3 x 3 ở bốn góc nếu cần.
        /// </summary>
        private static Color32 SquarePixel(int x, int y, int size, Color32 fill, bool studs)
        {
            int last = size - 1;
            int nearX = Mathf.Min(x, last - x);
            int nearY = Mathf.Min(y, last - y);
            if (nearX + nearY < 2)
            {
                return Clear;
            }
            int ring = Mathf.Min(nearX, nearY);
            if (ring == 0)
            {
                return Outline;
            }
            if (ring == 1)
            {
                return BronzeDark;
            }
            if (ring == 2)
            {
                bool nearestIsTopOrLeft = (nearY <= nearX && y < size / 2) || (nearX <= nearY && x < size / 2);
                if (nearestIsTopOrLeft)
                {
                    return BronzeLight;
                }
                return BronzeShade;
            }
            if (studs && nearX >= 3 && nearX <= 5 && nearY >= 3 && nearY <= 5)
            {
                if (nearX == 4 && nearY == 4)
                {
                    return Stud;
                }
                return BronzeLight;
            }
            if (ring == 3)
            {
                return Gap;
            }
            if (ring == 4 && studs)
            {
                return InnerLine;
            }
            return fill;
        }

        // ----- Vòng tròn và hình thoi trên lưới ô 3 x 3 -----

        /// <summary>
        /// Vòng tròn bậc thang rộng diameterBlocks ô, mỗi ô <see cref="Block"/> điểm ảnh, dày hai ô: viền đen ngoài và một dải màu (sáng ở nửa trên trái, tối ở nửa dưới phải).
        /// Lòng vòng trong suốt để lộ biểu tượng bên dưới. Không có viền đen trong vì hai lớp viền sát nhau trên lưới thô sẽ thành hoa văn bàn cờ gây nhiễu.
        /// </summary>
        public static Texture2D Ring(int diameterBlocks, RingStyle style, Color tint)
        {
            Color32 packed = tint;
            string key = "ring|" + diameterBlocks + "|" + style + "|" + packed.r + "," + packed.g + "," + packed.b;
            Texture2D cached;
            if (cache.TryGetValue(key, out cached))
            {
                return cached;
            }
            int size = diameterBlocks * Block;
            Texture2D texture = NewTexture(size, size, "Ring");
            Color32[] pixels = new Color32[size * size];
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = Clear;
            }

            Color32 lit = BronzeLight;
            Color32 shade = BronzeShade;
            if (style == RingStyle.Dim)
            {
                lit = new Color32(70, 68, 90, 255);
                shade = new Color32(46, 44, 62, 255);
            }
            else if (style == RingStyle.Tinted)
            {
                lit = new Color32(packed.r, packed.g, packed.b, 255);
                shade = new Color32((byte)(packed.r * 0.6f), (byte)(packed.g * 0.6f), (byte)(packed.b * 0.6f), 255);
            }

            float center = (diameterBlocks - 1) * 0.5f;
            float outer = diameterBlocks * 0.5f;
            for (int by = 0; by < diameterBlocks; by++)
            {
                for (int bx = 0; bx < diameterBlocks; bx++)
                {
                    float dx = bx - center;
                    float dy = by - center;
                    float depth = outer - Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 shown = Clear;
                    if (depth >= 0.35f && depth < 1.35f)
                    {
                        shown = Outline;
                    }
                    else if (depth >= 1.35f && depth < 2.35f)
                    {
                        if (dx + dy < 0f)
                        {
                            shown = lit;
                        }
                        else
                        {
                            shown = shade;
                        }
                    }
                    if (shown.a > 0)
                    {
                        PaintBlock(pixels, size, bx, by, shown);
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            cache[key] = texture;
            return texture;
        }

        /// <summary>Hình thoi nhỏ (nút trên đường nối các hàng ngọc): sizeBlocks ô mỗi chiều, đặc nếu filled, chỉ viền màu nếu không.</summary>
        public static Texture2D Diamond(int sizeBlocks, bool filled, Color tint)
        {
            Color32 packed = tint;
            packed.a = 255;
            string key = "diamond|" + sizeBlocks + "|" + filled + "|" + packed.r + "," + packed.g + "," + packed.b;
            Texture2D cached;
            if (cache.TryGetValue(key, out cached))
            {
                return cached;
            }
            int size = sizeBlocks * Block;
            Texture2D texture = NewTexture(size, size, "Diamond");
            Color32[] pixels = new Color32[size * size];
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = Clear;
            }
            float center = (sizeBlocks - 1) * 0.5f;
            for (int by = 0; by < sizeBlocks; by++)
            {
                for (int bx = 0; bx < sizeBlocks; bx++)
                {
                    float reach = Mathf.Abs(bx - center) + Mathf.Abs(by - center);
                    if (reach > center + 0.01f)
                    {
                        continue;
                    }
                    if (filled || reach > center - 1f)
                    {
                        PaintBlock(pixels, size, bx, by, packed);
                    }
                    else
                    {
                        PaintBlock(pixels, size, bx, by, Outline);
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            cache[key] = texture;
            return texture;
        }

        /// <summary>Tô một ô lưới (blockX, blockY tính từ trên trái) thành Block x Block điểm ảnh; ảnh có gốc ở dưới nên lật hàng.</summary>
        private static void PaintBlock(Color32[] pixels, int size, int blockX, int blockY, Color32 color)
        {
            for (int y = 0; y < Block; y++)
            {
                for (int x = 0; x < Block; x++)
                {
                    int px = blockX * Block + x;
                    int py = size - 1 - (blockY * Block + y);
                    pixels[py * size + px] = color;
                }
            }
        }

        private static Texture2D NewTexture(int width, int height, string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }
    }
}
