using System;
using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Đường nạp riêng cho sprite-sheet pixel-art tải từ VfxSmith (Resources/VfxSmithTest). Khác đường Riot: lọc Point, Clamp,
    /// không mipmap để cạnh pixel giữ sắc nét tuyệt đối; số khung, fps, lặp và pivot đọc từ JSON kèm theo thay vì ép cứng.
    /// Công tắc F8 (Enabled) chọn giữa VFX Riot 3D hiện tại và bản pixel-art thử nghiệm.
    /// </summary>
    public static class VfxSmithSheetLoader
    {
        public const string SwordSlash = "sword-slash-v1-9fb00ab9";
        public const string Tornado = "tornado-v1-4fb9ee4f";
        public const string LevelUp = "level-up-v1-b6f6c03f";
        public const string HealthBarHit = "health-bar-hit-v1-acab39c7";

        /// <summary>Bật thì các điểm móc dùng asset VfxSmith thay cho VFX Riot; tắt thì pipeline Riot chạy nguyên trạng.</summary>
        public static bool Enabled;

        public sealed class Sheet
        {
            public Texture2D[] Frames;
            public float FramesPerSecond;
            public bool Loop;
            public float Duration;
            public int FrameWidth;
            public int FrameHeight;
            public int PivotX;
            public int PivotY;
        }

        [Serializable]
        private sealed class RectData
        {
            public int x;
            public int y;
            public int w;
            public int h;
        }

        [Serializable]
        private sealed class FrameData
        {
            public RectData frame;
        }

        [Serializable]
        private sealed class PixelFxData
        {
            public float fps;
            public bool loop;
            public int frames;
            public int[] frameSize;
            public int[] pivot;
        }

        [Serializable]
        private sealed class MetaData
        {
            public PixelFxData pixelfx;
        }

        [Serializable]
        private sealed class SheetData
        {
            public FrameData[] frames;
            public MetaData meta;
        }

        private static readonly Dictionary<string, Sheet> cache = new Dictionary<string, Sheet>();

        public static bool Toggle()
        {
            Enabled = !Enabled;
            return Enabled;
        }

        /// <summary>Nạp và cắt sheet theo tên gốc (không đuôi); trả về null nếu thiếu tệp hoặc JSON hỏng.</summary>
        public static Sheet Load(string name)
        {
            Sheet cached;
            if (cache.TryGetValue(name, out cached))
            {
                return cached;
            }
            Sheet sheet = Build(name);
            cache[name] = sheet;
            return sheet;
        }

        private static Sheet Build(string name)
        {
            TextAsset json = Resources.Load<TextAsset>("VfxSmithTest/" + name);
            TextAsset png = Resources.Load<TextAsset>("VfxSmithTest/" + name + ".png");
            if (json == null || png == null)
            {
                Debug.LogWarning("[VfxSmith] Thiếu tệp cho " + name + " (json=" + (json != null) + ", png=" + (png != null) + ")");
                return null;
            }
            SheetData data = JsonUtility.FromJson<SheetData>(json.text);
            if (data == null || data.frames == null || data.frames.Length == 0 || data.meta == null || data.meta.pixelfx == null)
            {
                Debug.LogWarning("[VfxSmith] JSON không đọc được cho " + name);
                return null;
            }
            // Đọc được (readable) để cắt từng khung bằng GetPixels32.
            Texture2D atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(atlas, png.bytes, false))
            {
                Debug.LogWarning("[VfxSmith] PNG không giải mã được cho " + name);
                UnityEngine.Object.Destroy(atlas);
                return null;
            }

            PixelFxData fx = data.meta.pixelfx;
            Color32[] all = atlas.GetPixels32();
            Texture2D[] frames = new Texture2D[data.frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                RectData r = data.frames[i].frame;
                // JSON đo y từ mép trên, Unity đo từ mép dưới nên phải lật.
                int unityY = atlas.height - r.y - r.h;
                Texture2D tex = new Texture2D(r.w, r.h, TextureFormat.RGBA32, false);
                tex.SetPixels32(GetBlock(all, atlas.width, r.x, unityY, r.w, r.h));
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.name = name + "_" + i;
                tex.Apply(false, true);
                frames[i] = tex;
            }
            UnityEngine.Object.Destroy(atlas);

            Sheet sheet = new Sheet();
            sheet.Frames = frames;
            sheet.FramesPerSecond = fx.fps > 0f ? fx.fps : 30f;
            sheet.Loop = fx.loop;
            sheet.Duration = frames.Length / sheet.FramesPerSecond;
            sheet.FrameWidth = frames[0].width;
            sheet.FrameHeight = frames[0].height;
            if (fx.pivot != null && fx.pivot.Length >= 2)
            {
                sheet.PivotX = fx.pivot[0];
                sheet.PivotY = fx.pivot[1];
            }
            else
            {
                sheet.PivotX = sheet.FrameWidth / 2;
                sheet.PivotY = sheet.FrameHeight / 2;
            }
            return sheet;
        }

        /// <summary>Cắt một khung từ mảng điểm ảnh của cả sheet (mỗi lần gọi xong cả hàng nên không phải đọc lại texture).</summary>
        private static Color32[] GetBlock(Color32[] all, int atlasWidth, int x, int y, int w, int h)
        {
            Color32[] block = new Color32[w * h];
            for (int row = 0; row < h; row++)
            {
                Array.Copy(all, (y + row) * atlasWidth + x, block, row * w, w);
            }
            return block;
        }

        /// <summary>
        /// Độ dịch từ điểm neo tới tâm quad để pivot của sheet trùng điểm neo, quay theo góc roll quanh trục nhìn của camera
        /// (dùng lại khi sprite bám theo vật thể).
        /// </summary>
        public static Vector3 PivotShift(Sheet sheet, float scale)
        {
            return PivotShift(sheet, scale, 0f);
        }

        public static Vector3 PivotShift(Sheet sheet, float scale, float rollDegrees)
        {
            float shiftX = (sheet.FrameWidth * 0.5f - sheet.PivotX) / PixelView.PixelsPerMeter * scale;
            float shiftY = (sheet.FrameHeight * 0.5f - sheet.PivotY) / PixelView.PixelsPerMeter * scale;
            float rad = rollDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector3 xAxis = PixelView.Right * cos + PixelView.Up * sin;
            Vector3 yAxis = PixelView.Right * -sin + PixelView.Up * cos;
            return xAxis * shiftX + yAxis * shiftY;
        }

        /// <summary>
        /// Góc roll (độ, ngược chiều kim đồng hồ trên màn hình) để sheet quay mặt theo một hướng trên mặt đất. Trục dọc màn hình bị camera
        /// nghiêng nén theo sin của góc nghiêng nên thành phần xa-gần phải nhân SinPitch.
        /// </summary>
        public static float RollForGroundDirection(Vector3 groundDirection)
        {
            float screenRight = groundDirection.x;
            float screenUp = groundDirection.z * PixelView.SinPitch;
            if (Mathf.Abs(screenRight) < 0.0001f && Mathf.Abs(screenUp) < 0.0001f)
            {
                return 0f;
            }
            return Mathf.Atan2(screenUp, screenRight) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Phát sheet tại điểm neo (pivot trong JSON đặt đúng vào anchor). Ô tranh vẽ lệch tâm nên dịch quad theo pivot, tính theo
        /// hệ camera để đúng góc nghiêng top-down.
        /// </summary>
        public static EffectSprite Play(Transform parent, string name, Vector3 anchor, float scale, bool loop, VfxPriority priority)
        {
            Sheet sheet = Load(name);
            if (sheet == null)
            {
                return null;
            }
            Vector3 center = anchor + PivotShift(sheet, scale);
            bool repeat = loop || sheet.Loop;
            float life = repeat ? -1f : sheet.Duration;
            EffectSprite sprite = EffectSprite.Spawn(parent, sheet.Frames, center, sheet.FramesPerSecond, life, repeat, false, true, priority);
            if (sprite != null && !Mathf.Approximately(scale, 1f))
            {
                sprite.Scaled(sheet.FrameWidth / PixelView.PixelsPerMeter * scale, sheet.FrameHeight / PixelView.PixelsPerMeter * scale);
            }
            return sprite;
        }

        /// <summary>
        /// Phát sheet có hướng: quay theo roll, dịch về phía camera để quad không chìm vào model (ZTest vẫn bật), tô màu tùy chọn
        /// (tintAmount 0 thì giữ màu gốc của sheet).
        /// </summary>
        public static EffectSprite PlayOriented(
            Transform parent, string name, Vector3 anchor, float scale, float rollDegrees, float towardCameraMeters,
            Color tint, float tintAmount, VfxPriority priority)
        {
            Sheet sheet = Load(name);
            if (sheet == null)
            {
                return null;
            }
            Vector3 center = anchor + PivotShift(sheet, scale, rollDegrees) - PixelView.Forward * towardCameraMeters;
            EffectSprite sprite = EffectSprite.Spawn(parent, sheet.Frames, center, sheet.FramesPerSecond, sheet.Duration, false, false, true, priority);
            if (sprite == null)
            {
                Debug.LogWarning("[VfxSmith] EffectSprite.Spawn trả về null cho " + name);
                return null;
            }
            sprite.Scaled(sheet.FrameWidth / PixelView.PixelsPerMeter * scale, sheet.FrameHeight / PixelView.PixelsPerMeter * scale);
            sprite.SetRoll(rollDegrees);
            if (tintAmount > 0f)
            {
                sprite.Tinted(tint, tintAmount);
            }
            return sprite;
        }
    }
}
