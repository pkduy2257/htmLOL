using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Thân sprite pixel art của một đơn vị: một tấm phẳng luôn quay mặt về camera, đứng trên mặt đất (gốc ở giữa đáy),
    /// đổi khung hình bằng <see cref="SetFrame"/> hoặc đặt thẳng một texture bằng <see cref="SetTexture"/> (tờ khung nhiều hướng). Dùng shader Moba/Sprite
    /// (cắt theo độ trong suốt, ghi độ sâu) nên sprite che nhau và bị địa hình che đúng chỗ. Vị trí bám lưới điểm ảnh của màn hình.
    /// Lóe trắng khi trúng đòn dùng chung <see cref="ToonMaterials.SetFlash"/>.
    /// Tranh kết xuất 3D (Blender) có phần nền dưới chân (đế trụ, mũi giày hướng về camera) nằm dưới điểm chân, nên mỗi sprite có một "pivot":
    /// số điểm ảnh từ hàng đáy khung lên tới điểm chân; tấm được hạ xuống đúng chừng đó để điểm chân khớp vị trí đơn vị.
    /// </summary>
    public sealed class PixelBody : MonoBehaviour
    {
        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int TintAmountId = Shader.PropertyToID("_TintAmount");

        private Texture2D[] frames;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private Texture2D currentTexture;
        private int current = -1;

        /// <summary>Chiều cao sprite tính từ điểm chân lên đỉnh khung, bằng mét (đỉnh đầu), dùng đặt thanh máu và hiệu ứng.</summary>
        public float HeightMeters { get; private set; }

        /// <summary>Quãng từ hàng đáy khung lên điểm chân, bằng mét (0 với tranh cũ có chân ở hàng đáy).</summary>
        public float PivotMeters { get; private set; }

        /// <summary>Khung hình đang hiện, dùng làm ảnh dư khi lướt.</summary>
        public Texture2D CurrentFrame
        {
            get
            {
                if (currentTexture != null)
                {
                    return currentTexture;
                }
                return frames[Mathf.Max(0, current)];
            }
        }

        public static PixelBody Create(Transform parent, string name, Texture2D[] frames)
        {
            return Create(parent, name, frames, 0);
        }

        public static PixelBody Create(Transform parent, string name, Texture2D[] frames, int pivotPixels)
        {
            GameObject target = new GameObject(name);
            target.transform.SetParent(parent, false);
            PixelBody body = target.AddComponent<PixelBody>();
            body.frames = frames;

            MeshFilter filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = PixelQuads.Bottom;
            body.meshRenderer = target.AddComponent<MeshRenderer>();
            body.meshRenderer.sharedMaterial = PixelQuads.SpriteMaterial;
            body.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            body.meshRenderer.receiveShadows = false;

            Texture2D first = frames[0];
            float width = first.width / PixelView.PixelsPerMeter;
            float fullHeight = first.height / PixelView.PixelsPerMeter;
            body.PivotMeters = pivotPixels / PixelView.PixelsPerMeter;
            body.HeightMeters = fullHeight - body.PivotMeters;
            target.transform.localScale = new Vector3(width, fullHeight, 1f);

            body.block = new MaterialPropertyBlock();
            body.SetFrame(0);
            return body;
        }

        /// <summary>Nhuộm cả thân một màu (amount từ 0 tới 1): phân thân của Zed là bóng tím đen.</summary>
        public void SetTint(Color color, float amount)
        {
            meshRenderer.GetPropertyBlock(block);
            block.SetColor(TintId, color);
            block.SetFloat(TintAmountId, amount);
            meshRenderer.SetPropertyBlock(block);
        }

        public void SetFrame(int index)
        {
            int clamped = Mathf.Clamp(index, 0, frames.Length - 1);
            if (clamped == current)
            {
                return;
            }
            current = clamped;
            ApplyTexture(frames[clamped]);
        }

        /// <summary>Đặt thẳng một texture (cùng cỡ với khung đầu): dùng cho tờ khung nhiều hướng của tướng.</summary>
        public void SetTexture(Texture2D texture)
        {
            current = -2;
            ApplyTexture(texture);
        }

        private void ApplyTexture(Texture2D texture)
        {
            if (texture == currentTexture)
            {
                return;
            }
            currentTexture = texture;
            meshRenderer.GetPropertyBlock(block);
            block.SetTexture(MainTextureId, texture);
            meshRenderer.SetPropertyBlock(block);
        }

        /// <summary>Đặt sprite đứng ở chân đơn vị (hạ xuống đúng pivot), bám lưới điểm ảnh và nhấc lên 3 cm để không chìm dưới tranh nền.</summary>
        private void LateUpdate()
        {
            Vector3 anchor = transform.parent.position + new Vector3(0f, 0.03f, 0f) - PixelView.Up * PivotMeters;
            transform.position = PixelView.Snap(anchor);
            transform.rotation = PixelView.CameraRotation;
        }
    }
}
