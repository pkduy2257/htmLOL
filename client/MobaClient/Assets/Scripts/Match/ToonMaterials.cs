using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Hai vật liệu dùng chung cho cả trận: Toon cho vật thể (tô màu từng vật bằng MaterialPropertyBlock để không
    /// nhân bản vật liệu) và Glow cho hiệu ứng phát sáng. Shader nằm trong Resources/Shaders nên luôn có trong bản build.
    /// Không tải được shader thì dùng Lit mặc định của URP để vẫn thấy hình.
    /// </summary>
    public static class ToonMaterials
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int VertexColorWeightId = Shader.PropertyToID("_VertexColorWeight");
        private static readonly int EmissionId = Shader.PropertyToID("_Emission");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        private static Material toon;
        private static Material toonEnv;
        private static Material glow;
        private static MaterialPropertyBlock sharedBlock;

        private static MaterialPropertyBlock SharedBlock
        {
            get
            {
                if (sharedBlock == null)
                {
                    sharedBlock = new MaterialPropertyBlock();
                }
                return sharedBlock;
            }
        }

        public static Material Toon
        {
            get
            {
                if (toon == null)
                {
                    toon = CreateMaterial("Shaders/MobaToon", "MobaToon");
                }
                return toon;
            }
        }

        /// <summary>
        /// Lightweight 1-Pass environment/structure/minion shader (skips InkingOutline & XRaySilhouette passes).
        /// </summary>
        public static Material ToonEnv
        {
            get
            {
                if (toonEnv == null)
                {
                    Shader shader = Resources.Load<Shader>("Shaders/MobaToonEnv");
                    if (shader != null && shader.isSupported)
                    {
                        toonEnv = new Material(shader);
                        toonEnv.name = "MobaToonEnv";
                    }
                    else
                    {
                        toonEnv = Toon;
                    }
                }
                return toonEnv;
            }
        }

        public static Material Glow
        {
            get
            {
                if (glow == null)
                {
                    glow = CreateMaterial("Shaders/MobaGlow", "MobaGlow");
                }
                return glow;
            }
        }

        /// <summary>
        /// Gắn vật liệu Toon và màu cho một vật. useVertexColors bật cho lưới low-poly đã tô màu theo đỉnh.
        /// </summary>
        public static void Paint(Renderer target, Color color, float emission, bool useVertexColors)
        {
            target.sharedMaterial = ToonEnv;
            MaterialPropertyBlock block = SharedBlock;
            block.Clear();
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            block.SetFloat(EmissionId, emission);
            block.SetFloat(VertexColorWeightId, useVertexColors ? 1f : 0f);
            target.SetPropertyBlock(block);
        }

        /// <summary>Gắn vật liệu Glow và màu cho một hiệu ứng.</summary>
        public static void PaintGlow(Renderer target, Color color)
        {
            target.sharedMaterial = Glow;
            target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            target.receiveShadows = false;
            SetColor(target, color);
        }

        /// <summary>Đổi màu chính, giữ nguyên các giá trị khác của vật.</summary>
        public static void SetColor(Renderer target, Color color)
        {
            MaterialPropertyBlock block = SharedBlock;
            block.Clear();
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            target.SetPropertyBlock(block);
        }

        /// <summary>Độ lóe trắng: 0 là bình thường, 1 là trắng hẳn.</summary>
        public static void SetFlash(Renderer target, float amount)
        {
            MaterialPropertyBlock block = SharedBlock;
            block.Clear();
            target.GetPropertyBlock(block);
            block.SetFloat(FlashId, amount);
            target.SetPropertyBlock(block);
        }

        /// <summary>Bỏ va chạm của khối cơ bản: trận đấu không dùng vật lý, chọn mục tiêu theo tọa độ của server.</summary>
        public static void RemoveCollider(GameObject target)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }
        }

        private static Material CreateMaterial(string resourcePath, string name)
        {
            Shader shader = Resources.Load<Shader>(resourcePath);
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("Không dùng được shader " + resourcePath + ", tạm dùng Lit của URP.");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            Material material = new Material(shader);
            material.name = name;
            return material;
        }
    }
}
