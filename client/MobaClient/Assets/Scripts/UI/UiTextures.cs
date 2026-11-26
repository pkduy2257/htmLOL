using UnityEngine;

namespace Moba.Client.UI
{
    /// <summary>
    /// Ảnh nền tạo bằng code cho giao diện ngoài trận, không cần tệp ảnh: quầng sáng xanh lam ở phía trên giữa
    /// tối dần ra các mép, thêm nhiễu rất nhẹ để chuyển màu không bị vằn. Tạo một lần rồi dùng chung.
    /// </summary>
    public static class UiTextures
    {
        private const int Size = 256;

        private static Texture2D screenBackground;

        public static Texture2D ScreenBackground
        {
            get
            {
                if (screenBackground == null)
                {
                    screenBackground = BuildScreenBackground();
                }
                return screenBackground;
            }
        }

        private static Texture2D BuildScreenBackground()
        {
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.name = "ScreenBackground";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color edge = new Color(0.004f, 0.03f, 0.065f);
            Color glow = new Color(0.06f, 0.15f, 0.24f);
            Color warm = new Color(0.16f, 0.12f, 0.06f);
            System.Random random = new System.Random(7);
            Color[] pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)(Size - 1);
                    float v = y / (float)(Size - 1);
                    // Ảnh của UI Toolkit có gốc ở dưới: v gần 1 là phía trên màn hình.
                    float dx = (u - 0.5f) * 1.4f;
                    float dy = v - 1.05f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float light = Mathf.Clamp01(1f - distance / 1.1f);
                    light = light * light;
                    Color color = Color.Lerp(edge, glow, light);
                    float bottom = Mathf.Clamp01(1f - v * 2.2f);
                    color = Color.Lerp(color, warm, bottom * 0.25f);
                    float grain = ((float)random.NextDouble() - 0.5f) * 0.012f;
                    pixels[y * Size + x] = new Color(color.r + grain, color.g + grain, color.b + grain, 1f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
