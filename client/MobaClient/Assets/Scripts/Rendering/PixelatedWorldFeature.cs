using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Moba.Client.Rendering
{
    /// <summary>
    /// Lớp pixel 2.5D kiểu Dead Cells cho cả thế giới 3D (tướng và Map11), chỉ chạy khi F8 bật. Camera vẫn giữ kích thước màn hình
    /// nên chuyển đổi tọa độ của HUD và chọn chuột không đổi; HUD là UI Toolkit vẽ sau nên cũng không bị pixel hóa.
    /// Pass chèn sau hậu kỳ: hạ xuống texture độ phân giải thấp (lấy trung bình 4 điểm rồi lượng tử hóa độ sáng), sau đó phóng lên
    /// bằng lấy mẫu Point để cạnh pixel thật sắc.
    /// </summary>
    public sealed class PixelatedWorldFeature : ScriptableRendererFeature
    {
        private const string ShaderName = "Moba/PixelWorld";

        private static readonly int PixelParamsId = Shader.PropertyToID("_PixelParams");

        /// <summary>Cạnh một ô pixel tính theo điểm ảnh màn hình (khoảng 2 đến 3 điểm trên 1080p).</summary>
        [SerializeField] private int pixelSize = 2;

        /// <summary>Số bậc sáng sau lượng tử hóa.</summary>
        [SerializeField] private int levels = 6;

        /// <summary>Mức pha giữa màu lượng tử và màu gốc, để địa hình vẫn đọc được mà vẫn thành mảng khối.</summary>
        [SerializeField, Range(0f, 1f)] private float strength = 0.55f;

        private sealed class PixelPass : ScriptableRenderPass
        {
            public Material Material;
            public int PixelSize = 3;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer || Material == null)
                {
                    return;
                }
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "_MobaPixelLow";
                desc.width = Mathf.Max(1, Mathf.CeilToInt(desc.width / (float)PixelSize));
                desc.height = Mathf.Max(1, Mathf.CeilToInt(desc.height / (float)PixelSize));
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                desc.filterMode = FilterMode.Point;
                desc.depthBufferBits = 0;
                TextureHandle low = renderGraph.CreateTexture(desc);

                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, low, Material, 0), "Moba Pixel Downsample");
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(low, source, Material, 1), "Moba Pixel Upscale");
            }
        }

        private Material material;
        private PixelPass pass;

        /// <summary>Feature đang chạy trong renderer, để MatchView bật hoặc tắt mà không cần tham chiếu scene.</summary>
        public static PixelatedWorldFeature Instance { get; private set; }

        public static bool IsAvailable
        {
            get { return Instance != null; }
        }

        /// <summary>Bật hoặc tắt lớp pixel tức thì; tắt thì pass không còn được thêm vào khung hình nào.</summary>
        public static void SetPixelMode(bool on)
        {
            if (Instance != null)
            {
                Instance.SetActive(on);
            }
        }

        public override void Create()
        {
            Instance = this;
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                material = null;
                return;
            }
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new PixelPass();
            pass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            pass.requiresIntermediateTexture = true;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || pass == null)
            {
                return;
            }
            // Chỉ camera game; camera xem trước hoặc camera Scene không bị pixel hóa.
            if (renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }
            pass.Material = material;
            pass.PixelSize = Mathf.Max(1, pixelSize);
            material.SetVector(PixelParamsId, new Vector4(Mathf.Max(2, levels), strength, pass.PixelSize, 0f));
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            if (Instance == this)
            {
                Instance = null;
            }
            CoreUtils.Destroy(material);
            material = null;
        }
    }
}
