using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Tranh pixel art lấy nguyên từ các hình mẫu do người dùng cung cấp: tấm bốn tướng và video hoạt ảnh (tác giả ký "PZ"), các bản
    /// Yasuo, Lee Sin, trụ, sáu loại lính cắt từ bản đồ pixel Summoner's Rift, vệt xoáy và ảnh nền tối cho màn đăng nhập; mặt đất và bản đồ nhỏ
    /// dựng từ ảnh bản đồ gốc (tools/art/bake-midlane.py). Mỗi tranh đã được cắt khỏi nền, dựng lại đúng lưới điểm ảnh gốc và lưu thành PNG đuôi
    /// .bytes trong Resources/PixelArt (chữ ký của tác giả được cắt đi khi dùng trong trận).
    /// Nạp bằng ImageConversion, lọc điểm để giữ nét từng điểm ảnh. Không có tệp thì trả về null để nơi gọi dùng hình tự vẽ dự phòng.
    /// </summary>
    public static class PixelArt
    {
        private const string Folder = "PixelArt/";

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>Tải một tranh theo tên tệp (không đuôi). Trả về null nếu không có hoặc không giải mã được.</summary>
        public static Texture2D Get(string name)
        {
            Texture2D texture;
            if (cache.TryGetValue(name, out texture) && texture != null)
            {
                return texture;
            }

            TextAsset asset = Resources.Load<TextAsset>(Folder + name);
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
            texture.anisoLevel = 8;
            texture.wrapMode = TextureWrapMode.Clamp;
            cache[name] = texture;
            return texture;
        }

        /// <summary>
        /// Một dãy khung đánh số liền nhau (tiền tố + số có đủ chữ số, ví dụ swirl_00 đến swirl_11).
        /// Thiếu bất kỳ khung nào thì trả về null.
        /// </summary>
        public static Texture2D[] Frames(string prefix, int count, int digits)
        {
            Texture2D[] frames = new Texture2D[count];
            string format = new string('0', digits);
            for (int index = 0; index < count; index++)
            {
                frames[index] = Get(prefix + index.ToString(format));
                if (frames[index] == null)
                {
                    return null;
                }
            }
            return frames;
        }
    }
}
