using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Bảng vẽ điểm ảnh bằng mã để dựng sprite pixel art không cần tệp hình ngoài: tô hình chữ nhật, elip, đoạn thẳng,
    /// thêm viền đen một điểm quanh hình, rồi đổi thành texture lọc điểm. Tọa độ y tính từ đáy lên.
    /// </summary>
    public sealed class PixelCanvas
    {
        private readonly int width;
        private readonly int height;
        private Color32[] pixels;

        public PixelCanvas(int width, int height)
        {
            this.width = width;
            this.height = height;
            pixels = new Color32[width * height];
        }

        public int Width
        {
            get { return width; }
        }

        public int Height
        {
            get { return height; }
        }

        public void Set(int x, int y, Color32 color)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return;
            }
            pixels[y * width + x] = color;
        }

        public void Rect(int x, int y, int rectWidth, int rectHeight, Color32 color)
        {
            for (int row = y; row < y + rectHeight; row++)
            {
                for (int column = x; column < x + rectWidth; column++)
                {
                    Set(column, row, color);
                }
            }
        }

        /// <summary>Elip đặc: điểm ảnh có tâm nằm trong elip thì được tô.</summary>
        public void Ellipse(float centerX, float centerY, float radiusX, float radiusY, Color32 color)
        {
            int minX = Mathf.FloorToInt(centerX - radiusX);
            int maxX = Mathf.CeilToInt(centerX + radiusX);
            int minY = Mathf.FloorToInt(centerY - radiusY);
            int maxY = Mathf.CeilToInt(centerY + radiusY);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x + 0.5f - centerX) / radiusX;
                    float dy = (y + 0.5f - centerY) / radiusY;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Set(x, y, color);
                    }
                }
            }
        }

        /// <summary>Viền elip dày thickness điểm ảnh (vòng ngoài trừ vòng trong).</summary>
        public void EllipseOutline(float centerX, float centerY, float radiusX, float radiusY, float thickness, Color32 color)
        {
            int minX = Mathf.FloorToInt(centerX - radiusX);
            int maxX = Mathf.CeilToInt(centerX + radiusX);
            int minY = Mathf.FloorToInt(centerY - radiusY);
            int maxY = Mathf.CeilToInt(centerY + radiusY);
            float innerX = Mathf.Max(0.5f, radiusX - thickness);
            float innerY = Mathf.Max(0.5f, radiusY - thickness);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - centerX;
                    float dy = y + 0.5f - centerY;
                    float outer = (dx / radiusX) * (dx / radiusX) + (dy / radiusY) * (dy / radiusY);
                    float inner = (dx / innerX) * (dx / innerX) + (dy / innerY) * (dy / innerY);
                    if (outer <= 1f && inner > 1f)
                    {
                        Set(x, y, color);
                    }
                }
            }
        }

        /// <summary>Số ngẫu nhiên xác định từ tọa độ: cùng đầu vào luôn ra cùng kết quả, dùng để rải chi tiết nền mà mọi người chơi thấy giống nhau.</summary>
        public static int Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = h ^ (h >> 16);
                return (int)(h & 0x7fffffff);
            }
        }

        /// <summary>
        /// Ma trận Bayer 4x4: trả về true nếu điểm ảnh (x, y) được giữ khi giữ lại tỉ lệ coverage (0 đến 1) số điểm.
        /// Dùng để làm mờ kiểu pixel art (rải điểm) thay cho nửa trong suốt.
        /// </summary>
        public static bool Dither(int x, int y, float coverage)
        {
            int[] bayer = new int[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float threshold = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            return threshold < coverage;
        }

        public void Line(int x0, int y0, int x1, int y1, Color32 color)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int stepX = 1;
            if (x0 > x1)
            {
                stepX = -1;
            }
            int stepY = 1;
            if (y0 > y1)
            {
                stepY = -1;
            }
            int error = dx - dy;
            while (true)
            {
                Set(x0, y0, color);
                if (x0 == x1 && y0 == y1)
                {
                    break;
                }
                int doubled = error * 2;
                if (doubled > -dy)
                {
                    error -= dy;
                    x0 += stepX;
                }
                if (doubled < dx)
                {
                    error += dx;
                    y0 += stepY;
                }
            }
        }

        /// <summary>Viền một điểm ảnh quanh mọi điểm đã tô (giúp nhân vật tách khỏi nền sân).</summary>
        public void Outline(Color32 color)
        {
            Color32[] copy = (Color32[])pixels.Clone();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (copy[y * width + x].a != 0)
                    {
                        continue;
                    }
                    if (IsFilled(copy, x - 1, y) || IsFilled(copy, x + 1, y) || IsFilled(copy, x, y - 1) || IsFilled(copy, x, y + 1))
                    {
                        pixels[y * width + x] = color;
                    }
                }
            }
        }

        public Texture2D ToTexture(string name)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = name;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            // Giữ texture đọc được để các sprite có thể gộp hoặc đọc lại điểm ảnh khi cần.
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>Làm sáng (factor lớn hơn 1) hoặc tối (nhỏ hơn 1) một màu, dùng để tô bóng và điểm sáng.</summary>
        public static Color32 Shade(Color32 color, float factor)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(color.r * factor), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(color.g * factor), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(color.b * factor), 0, 255);
            return new Color32((byte)r, (byte)g, (byte)b, color.a);
        }

        private bool IsFilled(Color32[] source, int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return false;
            }
            return source[y * width + x].a != 0;
        }
    }
}
