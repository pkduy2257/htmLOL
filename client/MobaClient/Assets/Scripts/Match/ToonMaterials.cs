using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Shared SRP-Batcher-compatible material cache for ToonEnv/Toon/Glow [STEP-06A Leverage 2].
    /// Eliminates MaterialPropertyBlock overrides on minions, rings, and low-poly props so URP batches
    /// everything inside SRP Batcher (< 25 SetPassCalls during heavy combat).
    /// </summary>
    public static class ToonMaterials
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int VertexColorWeightId = Shader.PropertyToID("_VertexColorWeight");
        private static readonly int EmissionId = Shader.PropertyToID("_Emission");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        private static Material toon;
        private static Material toonEnv;
        private static Material riotCharacter;
        private static Material glow;
        private static Material contactShadowMat;
        private static Texture2D contactShadowTex;
        private static Mesh contactShadowMesh;

        private struct VariantKey : System.IEquatable<VariantKey>
        {
            public bool IsGlow;
            public bool UseVertexColors;
            public uint ColorRgba;
            public int EmissionBucket;
            public int FlashBucket;

            public bool Equals(VariantKey other)
            {
                return IsGlow == other.IsGlow
                    && UseVertexColors == other.UseVertexColors
                    && ColorRgba == other.ColorRgba
                    && EmissionBucket == other.EmissionBucket
                    && FlashBucket == other.FlashBucket;
            }

            public override bool Equals(object obj) => obj is VariantKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)ColorRgba;
                    h = (h * 397) ^ (IsGlow ? 1 : 0);
                    h = (h * 397) ^ (UseVertexColors ? 2 : 0);
                    h = (h * 397) ^ EmissionBucket;
                    h = (h * 397) ^ (FlashBucket << 8);
                    return h;
                }
            }
        }

        private sealed class RendererMeta
        {
            public bool IsGlow;
            public bool UseVertexColors;
            public Color Color;
            public float Emission;
            public float Flash;
        }

        private static readonly Dictionary<VariantKey, Material> variantCache = new Dictionary<VariantKey, Material>(64);
        private static readonly Dictionary<int, RendererMeta> rendererState = new Dictionary<int, RendererMeta>(128);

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
                        toonEnv.enableInstancing = true;
                    }
                    else
                    {
                        toonEnv = Toon;
                    }
                }
                return toonEnv;
            }
        }

        /// <summary>
        /// Authentic League Matte Hand-Painted Character/Unit/Structure shader [STEP-06D]:
        /// Specular = 0, Smoothness = 0, zero white Fresnel washout, supports Brush Conceal & X-Ray.
        /// </summary>
        public static Material RiotCharacter
        {
            get
            {
                if (riotCharacter == null)
                {
                    Shader shader = Resources.Load<Shader>("Shaders/MobaRiotCharacter");
                    if (shader == null) shader = Shader.Find("Moba/RiotCharacter");
                    if (shader != null && shader.isSupported)
                    {
                        riotCharacter = new Material(shader);
                        riotCharacter.name = "MobaRiotCharacter";
                        riotCharacter.enableInstancing = true;
                    }
                    else
                    {
                        riotCharacter = Toon;
                    }
                }
                return riotCharacter;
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
        /// Single shared soft blob contact-shadow material for all Minions, Dummies, Champions & Wards [STEP-06A.5].
        /// Strictly 1 SharedMaterial (0-MPB, 100% SRP Batcher compatible, 0 extra ShadowCasters).
        /// </summary>
        public static Material ContactShadowMaterial
        {
            get
            {
                if (contactShadowMat == null)
                {
                    if (contactShadowTex == null)
                    {
                        const int size = 64;
                        contactShadowTex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                        contactShadowTex.name = "MobaContactBlobShadow";
                        Color32[] pixels = new Color32[size * size];
                        float half = (size - 1) * 0.5f;
                        for (int y = 0; y < size; y++)
                        {
                            float dy = (y - half) / half;
                            for (int x = 0; x < size; x++)
                            {
                                float dx = (x - half) / half;
                                float r2 = dx * dx + dy * dy;
                                float falloff = r2 >= 1f ? 0f : Mathf.Exp(-3.15f * r2) * (1f - r2 * r2);
                                // Crisp grounded Summoner's Rift contact shadow matching official LookDev (#0B121D)
                                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 188f), 0, 255);
                                pixels[y * size + x] = new Color32(11, 18, 29, alpha);
                            }
                        }
                        contactShadowTex.SetPixels32(pixels);
                        contactShadowTex.filterMode = FilterMode.Bilinear;
                        contactShadowTex.wrapMode = TextureWrapMode.Clamp;
                        contactShadowTex.Apply(true, true);
                    }
                    contactShadowMat = new Material(PixelQuads.SpriteMaterial);
                    contactShadowMat.name = "MobaContactBlobShadow_Shared";
                    contactShadowMat.SetTexture("_MainTex", contactShadowTex);
                    contactShadowMat.SetColor("_Tint", Color.white);
                    contactShadowMat.SetFloat("_TintAmount", 0f);
                    contactShadowMat.SetFloat("_Dither", 0f);
                    contactShadowMat.enableInstancing = true;
                }
                return contactShadowMat;
            }
        }

        /// <summary>Unit horizontal XZ quad shared by every grounded Blob Contact Shadow.</summary>
        public static Mesh ContactShadowMesh
        {
            get
            {
                if (contactShadowMesh == null)
                {
                    Mesh mesh = new Mesh();
                    mesh.name = "MobaContactShadowQuad";
                    mesh.vertices = new Vector3[]
                    {
                        new Vector3(-0.5f, 0f, -0.5f),
                        new Vector3( 0.5f, 0f, -0.5f),
                        new Vector3( 0.5f, 0f,  0.5f),
                        new Vector3(-0.5f, 0f,  0.5f)
                    };
                    mesh.uv = new Vector2[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(1f, 1f),
                        new Vector2(0f, 1f)
                    };
                    mesh.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                    mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
                    mesh.RecalculateBounds();
                    mesh.UploadMeshData(true);
                    contactShadowMesh = mesh;
                }
                return contactShadowMesh;
            }
        }

        /// <summary>Gắn SharedMaterial ToonEnv theo màu/emission (0-MPB, 100% SRP Batcher).</summary>
        public static void Paint(Renderer target, Color color, float emission, bool useVertexColors)
        {
            if (target == null) return;
            RendererMeta meta = GetOrCreateMeta(target);
            meta.IsGlow = false;
            meta.Color = color;
            meta.Emission = emission;
            meta.UseVertexColors = useVertexColors;
            ApplySharedMaterial(target, meta);
        }

        /// <summary>Gắn SharedMaterial Glow theo màu (0-MPB, 100% SRP Batcher).</summary>
        public static void PaintGlow(Renderer target, Color color)
        {
            if (target == null) return;
            target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            target.receiveShadows = false;
            RendererMeta meta = GetOrCreateMeta(target);
            meta.IsGlow = true;
            meta.Color = color;
            meta.Emission = 0f;
            meta.UseVertexColors = false;
            ApplySharedMaterial(target, meta);
        }

        /// <summary>Đổi màu chính bằng SharedMaterial cache, không dùng MaterialPropertyBlock.</summary>
        public static void SetColor(Renderer target, Color color)
        {
            if (target == null) return;
            RendererMeta meta = GetOrCreateMeta(target);
            meta.Color = color;
            ApplySharedMaterial(target, meta);
        }

        /// <summary>Độ lóe trắng bằng SharedMaterial cache (0-MPB, 100% SRP Batcher).</summary>
        public static void SetFlash(Renderer target, float amount)
        {
            if (target == null) return;
            RendererMeta meta = GetOrCreateMeta(target);
            meta.Flash = amount;
            ApplySharedMaterial(target, meta);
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

        private static RendererMeta GetOrCreateMeta(Renderer target)
        {
            int id = target.GetInstanceID();
            RendererMeta meta;
            if (!rendererState.TryGetValue(id, out meta))
            {
                if (rendererState.Count > 512)
                {
                    rendererState.Clear();
                }
                meta = new RendererMeta { Color = Color.white };
                rendererState[id] = meta;
            }
            return meta;
        }

        private static uint QuantizeColor(Color c)
        {
            // Quantize to 6-bit per channel so minor color jitter maps cleanly onto shared SRP-batched materials
            uint r = (uint)Mathf.Clamp(Mathf.RoundToInt(c.r * 31f), 0, 31);
            uint g = (uint)Mathf.Clamp(Mathf.RoundToInt(c.g * 31f), 0, 31);
            uint b = (uint)Mathf.Clamp(Mathf.RoundToInt(c.b * 31f), 0, 31);
            uint a = (uint)Mathf.Clamp(Mathf.RoundToInt(c.a * 15f), 0, 15);
            return (r << 15) | (g << 10) | (b << 5) | a;
        }

        private static void ApplySharedMaterial(Renderer target, RendererMeta meta)
        {
            VariantKey key = new VariantKey
            {
                IsGlow = meta.IsGlow,
                UseVertexColors = meta.UseVertexColors,
                ColorRgba = QuantizeColor(meta.Color),
                EmissionBucket = Mathf.Clamp(Mathf.RoundToInt(meta.Emission * 10f), 0, 20),
                FlashBucket = Mathf.Clamp(Mathf.RoundToInt(meta.Flash * 4f), 0, 4)
            };

            Material mat;
            if (!variantCache.TryGetValue(key, out mat) || mat == null)
            {
                Material template = meta.IsGlow ? Glow : ToonEnv;
                mat = new Material(template);
                mat.name = (meta.IsGlow ? "MobaGlow_S_" : "MobaToonEnv_S_") + key.ColorRgba.ToString("X");
                mat.SetColor(BaseColorId, meta.Color);
                if (!meta.IsGlow)
                {
                    mat.SetFloat(EmissionId, key.EmissionBucket * 0.1f);
                    mat.SetFloat(VertexColorWeightId, meta.UseVertexColors ? 1f : 0f);
                    mat.SetFloat(FlashId, key.FlashBucket * 0.25f);
                }
                mat.enableInstancing = true;
                variantCache[key] = mat;
            }

            if (target.sharedMaterial != mat)
            {
                target.sharedMaterial = mat;
            }
            if (target.HasPropertyBlock())
            {
                target.SetPropertyBlock(null);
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
            material.enableInstancing = true;
            return material;
        }
    }
}
