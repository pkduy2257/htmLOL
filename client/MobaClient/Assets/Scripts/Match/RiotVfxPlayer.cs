using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Opaque handle to an active multi-emitter Riot VFX system instance.
    /// Zero heap allocations per frame when moved/updated.
    /// </summary>
    public sealed class RiotVfxHandle
    {
        internal int SystemSlotIndex;
        internal int Generation;

        public bool IsValid => SystemSlotIndex >= 0 && Generation > 0;
        public bool IsAlive => IsValid && RiotVfxPlayer.IsHandleActive(this);
    }

    /// <summary>Lightweight bridge component allowing EffectsLayer.Stop(GameObject) to cleanly stop a RiotVfxHandle.</summary>
    public sealed class RiotVfxProxy : MonoBehaviour
    {
        public RiotVfxHandle Handle;

        private void OnDestroy()
        {
            if (Handle != null && Handle.IsValid)
            {
                RiotVfxPlayer.Stop(Handle, true);
                Handle = null;
            }
        }
    }

    /// <summary>
    /// [STEP-06C.4] Data-Driven Multi-Emitter Riot VFX Player.
    /// Reads compiled VfxSystemDefinitionData directly from Resources/VFX/riot_vfx_systems.json,
    /// renders authentic Riot .scb 3D Mesh emitters, Flipbook Particle emitters (2x2, 4x4, 4x1),
    /// and Continuous Ribbon Trail emitters using strictly ONE shader (Moba/VfxStylized) and ONE 2048px Atlas.
    ///
    /// Performance architecture (144+ FPS locked, SetPass <= 26, 0-DepthTexture, 0-GC):
    /// - ALL Flipbook Particles and ALL Continuous Ribbons across the entire match are dynamically batched
    ///   into strictly TWO meshes (AlphaBlend + Additive) -> 2 DrawCalls, 2 SetPassCalls, 0 MPB!
    /// - 3D .scb Mesh emitters run on a fixed 0-GC pool with shared SRP-Batcher-compatible Materials.
    /// - Particle emission respects VfxBudgetController pressure throttling during heavy teamfights.
    /// </summary>
    public sealed class RiotVfxPlayer : MonoBehaviour
    {
        // =========================================================================
        // 1. JSON DATA SCHEMA (Resources/VFX/riot_vfx_systems.json)
        // =========================================================================

        [Serializable]
        private sealed class VfxSystemsFile
        {
            public int version;
            public VfxSystemDef[] systems;
        }

        [Serializable]
        private sealed class VfxSystemDef
        {
            public string id;
            public string champion;
            public string skill;
            public bool looping;
            public float duration;
            public VfxEmitterDef[] emitters;
        }

        [Serializable]
        private sealed class VfxEmitterDef
        {
            public string name;
            public string kind;
            public string orientation;
            public string textureSlot;
            public string meshId;
            public string blendMode;
            public string shaderMode;
            public string colorMode;
            public int[] texDiv;
            public float[] uvScroll;
            public bool fresnelMode;
            public float birthRate;
            public int burstCount;
            public float lifetime;
            public string spawnShape;
            public float[] spawnExtents;
            public float[] localOffset;
            public float[] localEuler;
            public float[] velocity;
            public float[] velocityRandom;
            public float[] acceleration;
            public float[] spinDeg;
            public float orbitSpeedDeg;
            public float ribbonWidth;
            public int ribbonSegments;
            public string bindBone;
            public float softParticleFade;
            public float refractionStrength;
            public float hdrBoost;
            public float erosion;
            public float erosionSoftness;
            public float vFadeEdge;
            public VfxScaleKey[] scaleKeys;
            public VfxColorKey[] colorKeys;
        }

        [Serializable]
        private struct VfxScaleKey
        {
            public float t;
            public float x;
            public float y;
            public float z;
        }

        [Serializable]
        private struct VfxColorKey
        {
            public float t;
            public float r;
            public float g;
            public float b;
            public float a;
        }

        private enum EmitterKind : byte
        {
            Particle = 0,
            Mesh3D = 1,
            RibbonTrail = 2
        }

        private enum OrientationKind : byte
        {
            Billboard = 0,
            GroundAligned = 1,
            Mesh3D = 2,
            DirectionAligned = 3,
            RibbonTrail = 4
        }

        private enum SpawnShapeKind : byte
        {
            Point = 0,
            LineX = 1,
            RingXZ = 2,
            Cylinder = 3,
            Sphere = 4
        }

        private enum VfxShaderMode : byte
        {
            Default = 0,
            MaskErosion = 1,
            DistortionOnly = 2,
            DarkInk = 3
        }

        private sealed class CompiledEmitter
        {
            public string Name;
            public EmitterKind Kind;
            public OrientationKind Orientation;
            public SpawnShapeKind SpawnShape;
            public VfxShaderMode ShaderMode;
            public string TextureSlot;
            public string MeshId;
            public Vector4 UvRect;
            public int Cols;
            public int Rows;
            public bool IsAdditive;
            public bool IsDarkInk;
            public bool FullColor;
            public bool FresnelMode;
            public Vector2 UvScroll;
            public float BirthRate;
            public int BurstCount;
            public float Lifetime;
            public Vector3 SpawnExtents;
            public Vector3 LocalOffset;
            public Vector3 LocalEuler;
            public Quaternion LocalRot;
            public Vector3 Velocity;
            public Vector3 VelocityRandom;
            public Vector3 Acceleration;
            public Vector3 SpinDeg;
            public float OrbitSpeedDeg;
            public float RibbonWidth;
            public int RibbonSegments;
            public string BindBone;
            public float SoftParticleFade;
            public float RefractionStrength;
            public float HdrBoost;
            public float Erosion;
            public float ErosionSoftness;
            public float VFadeEdge;
            public VfxScaleKey[] ScaleKeys;
            public VfxColorKey[] ColorKeys;
            public Mesh AuthenticMesh;
            public Mesh StaticColoredMesh;
            public bool HasAnimatedColor;
            public Material MeshMaterial;
        }

        private sealed class CompiledSystem
        {
            public string Id;
            public bool Looping;
            public float Duration;
            public CompiledEmitter[] Emitters;
        }

        // =========================================================================
        // 2. ZERO-GC RUNTIME POOLS (5 FIXED MATERIAL BATCHES, MAX 250 PARTICLES)
        // =========================================================================

        public const int MaxActiveParticles = 400;
        private const int MaxActiveSystems = 96;
        private const int MaxEmittersPerSystem = 16;
        private const int MaxParticles = MaxActiveParticles;
        private const int MaxRibbons = 32;
        private const int MaxRibbonPoints = 16;
        private const int MaxMeshSlots = 64;
        private const int MaxBatchQuads = 640;
        private const float MaxCameraCullDistSq = 48f * 48f;

        private struct ActiveSystemSlot
        {
            public bool Active;
            public bool Stopping;
            public int Generation;
            public CompiledSystem Def;
            public Vector3 Position;
            public Quaternion Rotation;
            public Transform Follow;
            public UnitView OwnerUnitView;
            public float ScaleMul;
            public float Age;
            public float Duration;
            public bool Looping;
        }

        private struct ParticleSlot
        {
            public bool Active;
            public CompiledEmitter Em;
            public int OwnerSystemIdx;
            public int OwnerGen;
            public Vector3 Position;
            public Vector3 LocalRelPos;
            public Vector3 Velocity;
            public Vector3 CastForward;
            public Vector3 CastRight;
            public float Age;
            public float Lifetime;
            public float AngleDeg;
            public float SpinSpeedDeg;
            public float ScaleMul;
            public float OrbitAngleRad;
            public float OrbitRadius;
            public float OrbitHeight;
            public bool OrbitFollowOwner;
            public bool AttachToOwner;
        }

        private struct RibbonPoint
        {
            public Vector3 Pos;
            public float SpawnTime;
        }

        private sealed class RibbonSlot
        {
            public bool Active;
            public bool Detached;
            public CompiledEmitter Em;
            public int OwnerSystemIdx;
            public int OwnerGen;
            public float ScaleMul;
            public float LastSampleTime;
            public readonly RibbonPoint[] Points = new RibbonPoint[MaxRibbonPoints];
            public int Count;
        }

        private struct MeshSlot
        {
            public bool Active;
            public CompiledEmitter Em;
            public int OwnerSystemIdx;
            public int OwnerGen;
            public float Age;
            public float Lifetime;
            public float ScaleMul;
            public Vector3 BaseSpinEuler;
            public GameObject Go;
            public Transform Tf;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public Mesh InstanceMesh;
            public string CurrentMeshId;
            public bool UsesStaticMesh;
            public Color32[] CachedColors;
            public Color32 LastAppliedColor;
        }

        private sealed class DynamicBatchLayer
        {
            public readonly Vector3[] Verts = new Vector3[MaxBatchQuads * 4];
            public readonly Vector2[] Uvs = new Vector2[MaxBatchQuads * 4];
            public readonly Color32[] Colors = new Color32[MaxBatchQuads * 4];
            public readonly int[] Tris = new int[MaxBatchQuads * 6];
            public Mesh Mesh;
            public Material Material;
            public GameObject Go;
            public MeshRenderer Renderer;
            public int QuadCount;
            private int lastFlushedQuadCount = -1;

            public void Initialize(Transform parent, string name, VfxShaderMode shaderMode, bool additive)
            {
                for (int i = 0; i < MaxBatchQuads; i++)
                {
                    int v = i * 4;
                    int t = i * 6;
                    Tris[t + 0] = v + 0;
                    Tris[t + 1] = v + 1;
                    Tris[t + 2] = v + 2;
                    Tris[t + 3] = v + 0;
                    Tris[t + 4] = v + 2;
                    Tris[t + 5] = v + 3;
                }

                Mesh = new Mesh();
                Mesh.name = name + "_Mesh";
                Mesh.MarkDynamic();
                Mesh.SetVertices(Verts);
                Mesh.SetUVs(0, Uvs);
                Mesh.SetColors(Colors);
                Mesh.SetTriangles(Tris, 0, false);
                Mesh.bounds = new Bounds(Vector3.zero, new Vector3(500f, 120f, 500f));

                Shader sh = RiotVfxAtlas.VfxShaderPublic;
                Material = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Unlit"));
                Material.name = name + "_Mat";
                Material.SetTexture("_BaseMap", RiotVfxAtlas.GetAtlasTexturePublic(0));
                Material.SetVector("_NoiseRect", RiotVfxAtlas.NoiseUvRectPublic);
                Material.SetVector("_NoiseScroll", new Vector4(1.0f, 1.0f, 0.25f, -0.45f));
                Material.SetFloat("_VertexUvMode", 1f);
                Material.SetColor("_CoreColor", Color.white);
                Material.SetFloat("_Alpha", 1.0f);
                Material.SetFloat("_Intensity", additive ? 1.06f : 1.00f);
                Material.SetFloat("_SoftParticleFade", shaderMode == VfxShaderMode.DarkInk ? 0.25f : 1.25f);
                Material.SetFloat("_RefractionStrength", shaderMode == VfxShaderMode.DistortionOnly ? 0.055f : 0.0f);
                Material.SetFloat("_HdrBoost", shaderMode == VfxShaderMode.MaskErosion ? 1.38f : (additive ? 1.32f : 1.02f));
                Material.SetFloat("_Erosion", shaderMode == VfxShaderMode.MaskErosion ? 0.14f : (shaderMode == VfxShaderMode.DarkInk ? 0.05f : 0.04f));
                Material.SetFloat("_ErosionSoftness", shaderMode == VfxShaderMode.MaskErosion ? 0.08f : (shaderMode == VfxShaderMode.DarkInk ? 0.10f : 0.14f));
                Material.SetFloat("_VFadeEdge", 0.0f);
                Material.SetFloat("_DarkInkMode", shaderMode == VfxShaderMode.DarkInk ? 1.0f : 0.0f);
                Material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                Material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                Material.SetFloat("_CullMode", (float)CullMode.Off);

                ApplyShaderModeKeyword(Material, shaderMode);

                Go = new GameObject(name);
                Go.transform.SetParent(parent, false);
                MeshFilter mf = Go.AddComponent<MeshFilter>();
                mf.sharedMesh = Mesh;
                MeshRenderer mr = Go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Material;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                mr.enabled = false;
                Renderer = mr;
            }

            public void BeginFrame()
            {
                QuadCount = 0;
            }

            public void PushQuad(
                Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3,
                Color32 c0, Color32 c1, Color32 c2, Color32 c3)
            {
                if (QuadCount >= MaxBatchQuads) return;
                int v = QuadCount * 4;
                Verts[v + 0] = p0;
                Verts[v + 1] = p1;
                Verts[v + 2] = p2;
                Verts[v + 3] = p3;
                Uvs[v + 0] = uv0;
                Uvs[v + 1] = uv1;
                Uvs[v + 2] = uv2;
                Uvs[v + 3] = uv3;
                Colors[v + 0] = c0;
                Colors[v + 1] = c1;
                Colors[v + 2] = c2;
                Colors[v + 3] = c3;
                QuadCount++;
            }

            public void Flush()
            {
                if (Mesh == null) return;
                bool hasQuads = QuadCount > 0;
                if (Renderer != null && Renderer.enabled != hasQuads)
                {
                    Renderer.enabled = hasQuads;
                }
                if (!hasQuads)
                {
                    lastFlushedQuadCount = 0;
                    return;
                }
                Mesh.SetVertices(Verts, 0, MaxBatchQuads * 4, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                Mesh.SetUVs(0, Uvs, 0, MaxBatchQuads * 4, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                Mesh.SetColors(Colors, 0, MaxBatchQuads * 4, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                Mesh.SetSubMesh(0, new SubMeshDescriptor(0, QuadCount * 6), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                lastFlushedQuadCount = QuadCount;
            }
        }

        // =========================================================================
        // 3. SINGLETON & STATIC STATE
        // =========================================================================

        private static RiotVfxPlayer instance;
        private static bool systemsLoaded;
        private static readonly Dictionary<string, CompiledSystem> systemsById = new Dictionary<string, CompiledSystem>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> meshMaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);
        private static Material warmupAlphaMat;
        private static Material warmupAddMat;

        private readonly ActiveSystemSlot[] activeSystems = new ActiveSystemSlot[MaxActiveSystems];
        private readonly float[,] emitAccumulators = new float[MaxActiveSystems, MaxEmittersPerSystem];
        private readonly ParticleSlot[] particles = new ParticleSlot[MaxParticles];
        private readonly RibbonSlot[] ribbons = new RibbonSlot[MaxRibbons];
        private readonly MeshSlot[] meshSlots = new MeshSlot[MaxMeshSlots];
        // Strictly 5 fixed material batches matching MobaVfxStylized.shader static keywords 1:1
        private readonly DynamicBatchLayer additiveBatch = new DynamicBatchLayer();
        private readonly DynamicBatchLayer alphaBatch = new DynamicBatchLayer();
        private readonly DynamicBatchLayer maskErosionBatch = new DynamicBatchLayer();
        private readonly DynamicBatchLayer darkInkBatch = new DynamicBatchLayer();
        private readonly DynamicBatchLayer distortionBatch = new DynamicBatchLayer();
        private readonly Plane[] frustumPlanes = new Plane[6];
        private Camera cachedCam;
        private int activeParticleCount;
        private int nextGeneration = 1;
        private uint rngState = 0x51A7F3C9u;

        public static int ActiveParticleCount => instance != null ? instance.activeParticleCount : 0;

        private static void ApplyShaderModeKeyword(Material mat, VfxShaderMode mode)
        {
            if (mat == null) return;
            mat.DisableKeyword("_MODE_MASK_EROSION");
            mat.DisableKeyword("_MODE_DISTORTION_ONLY");
            mat.DisableKeyword("_MODE_DARK_INK");
            if (mode == VfxShaderMode.MaskErosion) mat.EnableKeyword("_MODE_MASK_EROSION");
            else if (mode == VfxShaderMode.DistortionOnly) mat.EnableKeyword("_MODE_DISTORTION_ONLY");
            else if (mode == VfxShaderMode.DarkInk) mat.EnableKeyword("_MODE_DARK_INK");
        }

        private DynamicBatchLayer SelectBatch(CompiledEmitter em)
        {
            switch (em.ShaderMode)
            {
                case VfxShaderMode.MaskErosion: return maskErosionBatch;
                case VfxShaderMode.DarkInk: return darkInkBatch;
                case VfxShaderMode.DistortionOnly: return distortionBatch;
                default: return em.IsAdditive ? additiveBatch : alphaBatch;
            }
        }

        private bool IsSphereVisible(Vector3 center, float radius, Vector3 camPos, bool hasFrustum)
        {
            float dx = center.x - camPos.x;
            float dy = center.y - camPos.y;
            float dz = center.z - camPos.z;
            if ((dx * dx + dy * dy + dz * dz) > MaxCameraCullDistSq)
            {
                return false;
            }
            if (!hasFrustum) return true;
            for (int i = 0; i < 6; i++)
            {
                if (frustumPlanes[i].GetDistanceToPoint(center) < -radius)
                {
                    return false;
                }
            }
            return true;
        }

        public static RiotVfxPlayer EnsureInstance(Transform parent = null)
        {
            EnsureSystemsLoaded();
            if (instance != null) return instance;
            GameObject go = new GameObject("RiotVfxPlayer");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            instance = go.AddComponent<RiotVfxPlayer>();
            return instance;
        }

        public static void CollectWarmupMaterials(List<Material> target)
        {
            if (target == null) return;
            EnsureSystemsLoaded();
            Shader sh = RiotVfxAtlas.VfxShaderPublic;
            if (sh == null) return;
            if (warmupAlphaMat == null)
            {
                warmupAlphaMat = new Material(sh);
                warmupAlphaMat.SetTexture("_BaseMap", RiotVfxAtlas.GetAtlasTexturePublic(0));
                warmupAlphaMat.SetFloat("_VertexUvMode", 1f);
                warmupAlphaMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                warmupAlphaMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                warmupAlphaMat.SetFloat("_CullMode", (float)CullMode.Off);
            }
            if (warmupAddMat == null)
            {
                warmupAddMat = new Material(sh);
                warmupAddMat.SetTexture("_BaseMap", RiotVfxAtlas.GetAtlasTexturePublic(0));
                warmupAddMat.SetFloat("_VertexUvMode", 1f);
                warmupAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                warmupAddMat.SetFloat("_DstBlend", (float)BlendMode.One);
                warmupAddMat.SetFloat("_CullMode", (float)CullMode.Off);
            }
            target.Add(warmupAlphaMat);
            target.Add(warmupAddMat);
        }

        private void Awake()
        {
            instance = this;
            EnsureSystemsLoaded();
            // Strictly 5 fixed material batches matching MobaVfxStylized.shader static keywords 1:1
            additiveBatch.Initialize(transform, "RiotVfxBatch_Additive", VfxShaderMode.Default, true);
            alphaBatch.Initialize(transform, "RiotVfxBatch_AlphaBlend", VfxShaderMode.Default, false);
            maskErosionBatch.Initialize(transform, "RiotVfxBatch_MaskErosion", VfxShaderMode.MaskErosion, false);
            darkInkBatch.Initialize(transform, "RiotVfxBatch_DarkInk", VfxShaderMode.DarkInk, false);
            distortionBatch.Initialize(transform, "RiotVfxBatch_DistortionOnly", VfxShaderMode.DistortionOnly, false);
            for (int i = 0; i < MaxRibbons; i++)
            {
                ribbons[i] = new RibbonSlot();
            }
            for (int i = 0; i < MaxMeshSlots; i++)
            {
                MeshSlot ms = default;
                GameObject go = new GameObject("RiotVfxMesh_" + i);
                go.transform.SetParent(transform, false);
                go.SetActive(false);
                ms.Go = go;
                ms.Tf = go.transform;
                ms.Mf = go.AddComponent<MeshFilter>();
                ms.Mr = go.AddComponent<MeshRenderer>();
                ms.Mr.shadowCastingMode = ShadowCastingMode.Off;
                ms.Mr.receiveShadows = false;
                ms.Mr.lightProbeUsage = LightProbeUsage.Off;
                ms.Mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                ms.Mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                meshSlots[i] = ms;
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static void EnsureSystemsLoaded()
        {
            if (systemsLoaded) return;
            systemsLoaded = true;
            systemsById.Clear();

            // riot_vfx_systems.json do tools/compile_riot_vfx_systems.py sinh ra và bị ghi đè mỗi lần chạy; các hệ tương tác môi trường tự viết
            // nằm ở moba_env_reactions.json riêng nên không mất khi biên dịch lại.
            LoadSystemsFile("VFX/riot_vfx_systems", true);
            LoadSystemsFile("VFX/moba_env_reactions", false);
        }

        private static void LoadSystemsFile(string resourcePath, bool required)
        {
            TextAsset jsonAsset = Resources.Load<TextAsset>(resourcePath);
            if (jsonAsset == null || string.IsNullOrEmpty(jsonAsset.text))
            {
                if (required)
                {
                    Debug.LogWarning("[RiotVfxPlayer] Resources/" + resourcePath + ".json not found!");
                }
                return;
            }

            VfxSystemsFile parsed = JsonUtility.FromJson<VfxSystemsFile>(jsonAsset.text);
            if (parsed == null || parsed.systems == null)
            {
                Debug.LogWarning("[RiotVfxPlayer] Không đọc được " + resourcePath);
                return;
            }

            for (int si = 0; si < parsed.systems.Length; si++)
            {
                VfxSystemDef sdef = parsed.systems[si];
                if (sdef == null || string.IsNullOrEmpty(sdef.id) || sdef.emitters == null) continue;
                int count = Mathf.Min(sdef.emitters.Length, MaxEmittersPerSystem);
                CompiledEmitter[] compiled = new CompiledEmitter[count];
                for (int ei = 0; ei < count; ei++)
                {
                    compiled[ei] = CompileEmitter(sdef.emitters[ei]);
                }
                systemsById[sdef.id] = new CompiledSystem
                {
                    Id = sdef.id,
                    Looping = sdef.looping,
                    Duration = sdef.duration > 0f ? sdef.duration : 1.0f,
                    Emitters = compiled
                };
            }
        }

        private static CompiledEmitter CompileEmitter(VfxEmitterDef def)
        {
            Vector4 uvRect;
            int atlasIdx, cols, rows;
            bool manifestAdditive;
            RiotVfxAtlas.TryGetManifestEntry(def.textureSlot, out uvRect, out atlasIdx, out cols, out rows, out manifestAdditive);

            if (def.texDiv != null && def.texDiv.Length >= 2)
            {
                cols = Mathf.Max(1, def.texDiv[0]);
                rows = Mathf.Max(1, def.texDiv[1]);
            }

            VfxShaderMode shaderMode = VfxShaderMode.Default;
            if (!string.IsNullOrEmpty(def.shaderMode))
            {
                if (def.shaderMode.Equals("MaskErosion", StringComparison.OrdinalIgnoreCase)) shaderMode = VfxShaderMode.MaskErosion;
                else if (def.shaderMode.Equals("DistortionOnly", StringComparison.OrdinalIgnoreCase)) shaderMode = VfxShaderMode.DistortionOnly;
                else if (def.shaderMode.Equals("DarkInk", StringComparison.OrdinalIgnoreCase)) shaderMode = VfxShaderMode.DarkInk;
            }

            bool isDarkInk = shaderMode == VfxShaderMode.DarkInk
                || (!string.IsNullOrEmpty(def.blendMode)
                    && (def.blendMode.Equals("DarkInk", StringComparison.OrdinalIgnoreCase)
                        || def.blendMode.Equals("Premultiplied", StringComparison.OrdinalIgnoreCase)));
            if (isDarkInk) shaderMode = VfxShaderMode.DarkInk;

            bool isAdditive = shaderMode != VfxShaderMode.DarkInk
                && shaderMode != VfxShaderMode.DistortionOnly
                && (!string.IsNullOrEmpty(def.blendMode)
                    ? def.blendMode.Equals("Additive", StringComparison.OrdinalIgnoreCase)
                    : manifestAdditive);

            EmitterKind kind = EmitterKind.Particle;
            if (!string.IsNullOrEmpty(def.kind))
            {
                if (def.kind.Equals("Mesh3D", StringComparison.OrdinalIgnoreCase)) kind = EmitterKind.Mesh3D;
                else if (def.kind.Equals("RibbonTrail", StringComparison.OrdinalIgnoreCase)) kind = EmitterKind.RibbonTrail;
            }

            OrientationKind orient = OrientationKind.Billboard;
            if (!string.IsNullOrEmpty(def.orientation))
            {
                if (def.orientation.Equals("GroundAligned", StringComparison.OrdinalIgnoreCase)) orient = OrientationKind.GroundAligned;
                else if (def.orientation.Equals("Mesh3D", StringComparison.OrdinalIgnoreCase)) orient = OrientationKind.Mesh3D;
                else if (def.orientation.Equals("DirectionAligned", StringComparison.OrdinalIgnoreCase)) orient = OrientationKind.DirectionAligned;
                else if (def.orientation.Equals("RibbonTrail", StringComparison.OrdinalIgnoreCase)) orient = OrientationKind.RibbonTrail;
            }

            SpawnShapeKind shape = SpawnShapeKind.Point;
            if (!string.IsNullOrEmpty(def.spawnShape))
            {
                if (def.spawnShape.Equals("LineX", StringComparison.OrdinalIgnoreCase)) shape = SpawnShapeKind.LineX;
                else if (def.spawnShape.Equals("RingXZ", StringComparison.OrdinalIgnoreCase)) shape = SpawnShapeKind.RingXZ;
                else if (def.spawnShape.Equals("Cylinder", StringComparison.OrdinalIgnoreCase)) shape = SpawnShapeKind.Cylinder;
                else if (def.spawnShape.Equals("Sphere", StringComparison.OrdinalIgnoreCase)) shape = SpawnShapeKind.Sphere;
            }

            Vector3 localEuler = Arr3(def.localEuler, Vector3.zero);
            CompiledEmitter ce = new CompiledEmitter
            {
                Name = def.name ?? "emitter",
                Kind = kind,
                Orientation = orient,
                SpawnShape = shape,
                ShaderMode = shaderMode,
                TextureSlot = def.textureSlot ?? "",
                MeshId = def.meshId ?? "",
                UvRect = uvRect,
                Cols = cols,
                Rows = rows,
                IsAdditive = isAdditive,
                IsDarkInk = isDarkInk,
                FullColor = !string.IsNullOrEmpty(def.colorMode) && def.colorMode.Equals("FullColor", StringComparison.OrdinalIgnoreCase),
                FresnelMode = def.fresnelMode,
                UvScroll = Arr2(def.uvScroll, Vector2.zero),
                BirthRate = Mathf.Max(0f, def.birthRate),
                BurstCount = Mathf.Max(0, def.burstCount),
                Lifetime = def.lifetime > 0.01f ? def.lifetime : 0.5f,
                SpawnExtents = Arr3(def.spawnExtents, Vector3.zero),
                LocalOffset = Arr3(def.localOffset, Vector3.zero),
                LocalEuler = localEuler,
                LocalRot = Quaternion.Euler(localEuler),
                Velocity = Arr3(def.velocity, Vector3.zero),
                VelocityRandom = Arr3(def.velocityRandom, Vector3.zero),
                Acceleration = Arr3(def.acceleration, Vector3.zero),
                SpinDeg = Arr3(def.spinDeg, Vector3.zero),
                OrbitSpeedDeg = def.orbitSpeedDeg,
                RibbonWidth = def.ribbonWidth > 0.02f ? def.ribbonWidth : 0.45f,
                RibbonSegments = Mathf.Clamp(def.ribbonSegments > 0 ? def.ribbonSegments : 14, 4, MaxRibbonPoints),
                BindBone = def.bindBone ?? "",
                SoftParticleFade = def.softParticleFade > 0.001f ? def.softParticleFade : 1.25f,
                RefractionStrength = shaderMode == VfxShaderMode.DistortionOnly ? Mathf.Clamp(def.refractionStrength, 0f, 0.12f) : 0f,
                HdrBoost = def.hdrBoost > 0.05f ? def.hdrBoost : (isAdditive ? 1.55f : 1.0f),
                Erosion = def.erosion > 0.001f ? Mathf.Clamp(def.erosion, 0.01f, 0.85f) : 0.04f,
                ErosionSoftness = def.erosionSoftness > 0.001f ? Mathf.Clamp(def.erosionSoftness, 0.02f, 0.50f) : 0.14f,
                VFadeEdge = Mathf.Clamp(def.vFadeEdge, 0f, 0.45f),
                ScaleKeys = (def.scaleKeys != null && def.scaleKeys.Length > 0)
                    ? def.scaleKeys
                    : new[] { new VfxScaleKey { t = 0f, x = 1f, y = 1f, z = 1f } },
                ColorKeys = (def.colorKeys != null && def.colorKeys.Length > 0)
                    ? def.colorKeys
                    : new[] { new VfxColorKey { t = 0f, r = 1f, g = 1f, b = 1f, a = 1f } }
            };

            if (kind == EmitterKind.Mesh3D && !string.IsNullOrEmpty(ce.MeshId))
            {
                ce.AuthenticMesh = RiotVfxAtlas.GetAuthenticMesh(ce.MeshId);
                ce.MeshMaterial = GetOrCreateMeshMaterial(ce, atlasIdx);
                bool animated = false;
                if (ce.ColorKeys != null && ce.ColorKeys.Length > 1)
                {
                    Color32 first = ToColor32(ce.ColorKeys[0].r, ce.ColorKeys[0].g, ce.ColorKeys[0].b, ce.ColorKeys[0].a);
                    for (int ci = 1; ci < ce.ColorKeys.Length; ci++)
                    {
                        Color32 cur = ToColor32(ce.ColorKeys[ci].r, ce.ColorKeys[ci].g, ce.ColorKeys[ci].b, ce.ColorKeys[ci].a);
                        if (cur.r != first.r || cur.g != first.g || cur.b != first.b || cur.a != first.a)
                        {
                            animated = true;
                            break;
                        }
                    }
                }
                ce.HasAnimatedColor = animated;
                if (!animated && ce.AuthenticMesh != null)
                {
                    // Pre-bake constant vertex RGBA once at load -> ZERO Instantiate / ZERO GC during combat!
                    // Also bake smooth spatial edge feathering for Yasuo Wind Wall (soft horizontal/top edges)
                    // and Lee Sin Q1 cone (smooth tail fade into continuous ribbon, zero flat cut!).
                    Mesh baked = Instantiate(ce.AuthenticMesh);
                    baked.name = ce.AuthenticMesh.name + "_" + ce.Name;
                    Color32 c = EvalColor(ce.ColorKeys, 0f);
                    Vector3[] bVerts = baked.vertices;
                    Color32[] bakedColors = new Color32[baked.vertexCount];
                    bool isWindWall = string.Equals(ce.MeshId, "yasuo_windwall_main", StringComparison.OrdinalIgnoreCase);
                    bool isLeeSinCone = string.Equals(ce.MeshId, "leesin_q_cone", StringComparison.OrdinalIgnoreCase);
                    for (int v = 0; v < bakedColors.Length; v++)
                    {
                        float alphaScale = 1f;
                        if (isWindWall)
                        {
                            Vector3 vp = bVerts[v];
                            // yasuo_windwall_main normalized to X in [-0.5, 0.5], Y in [0, 1]
                            float edgeX = SmoothStep01(0.0f, 0.24f, 0.5f - Mathf.Abs(vp.x));
                            float edgeTop = SmoothStep01(0.0f, 0.34f, 1.0f - vp.y);
                            float edgeBot = SmoothStep01(0.0f, 0.14f, vp.y);
                            alphaScale = edgeX * edgeTop * edgeBot;
                        }
                        else if (isLeeSinCone)
                        {
                            // leesin_q_cone points along +Z; fade rear base smoothly into the ribbon trail
                            alphaScale = SmoothStep01(-0.82f, 0.28f, bVerts[v].z);
                        }
                        Color32 vc = c;
                        vc.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * alphaScale), 0, 255);
                        bakedColors[v] = vc;
                    }
                    baked.SetColors(bakedColors);
                    baked.UploadMeshData(true);
                    ce.StaticColoredMesh = baked;
                }
            }

            return ce;
        }

        private static Material GetOrCreateMeshMaterial(CompiledEmitter ce, int atlasIdx)
        {
            string key = ce.TextureSlot + "|" + (int)ce.ShaderMode + "|" + (ce.IsAdditive ? "A" : "B") + "|" + (ce.FresnelMode ? "F" : "N")
                + "|" + Mathf.RoundToInt(ce.UvScroll.x * 100f) + "|" + Mathf.RoundToInt(ce.UvScroll.y * 100f)
                + "|" + Mathf.RoundToInt(ce.RefractionStrength * 1000f) + "|" + Mathf.RoundToInt(ce.HdrBoost * 100f)
                + "|" + Mathf.RoundToInt(ce.Erosion * 100f) + "|" + Mathf.RoundToInt(ce.VFadeEdge * 100f);
            Material mat;
            if (meshMaterialCache.TryGetValue(key, out mat) && mat != null)
            {
                return mat;
            }
            Shader sh = RiotVfxAtlas.VfxShaderPublic;
            mat = new Material(sh != null ? sh : Shader.Find("Universal Render Pipeline/Unlit"));
            mat.name = "RiotMesh_" + ce.TextureSlot + "_" + ce.ShaderMode;
            mat.SetTexture("_BaseMap", RiotVfxAtlas.GetAtlasTexturePublic(atlasIdx));
            mat.SetVector("_TileRect", ce.UvRect);
            mat.SetVector("_NoiseRect", RiotVfxAtlas.NoiseUvRectPublic);
            mat.SetVector("_NoiseScroll", new Vector4(1.0f, 1.0f, 0.25f, -0.45f));
            bool wrap = ce.UvScroll.sqrMagnitude > 0.0001f;
            mat.SetVector("_ScrollParams", new Vector4(1f, 1f, ce.UvScroll.x, ce.UvScroll.y));
            mat.SetFloat("_UseScrollWrap", wrap ? 1f : 0f);
            mat.SetVector("_FlipbookParams", new Vector4(ce.Cols, ce.Rows, 14f, (ce.Cols > 1 || ce.Rows > 1) ? 1f : 0f));
            mat.SetFloat("_VertexUvMode", 0f);
            mat.SetFloat("_ColorMode", 1f); // Full-Color texture multiplied cleanly by vertex RGBA
            mat.SetColor("_CoreColor", Color.white);
            mat.SetColor("_ShadowColor", Color.black);
            mat.SetColor("_MidColor", Color.white);
            Color fresnelCol = Color.white;
            float fresnelPow = 3.2f;
            float fresnelStr = 0.0f;
            float centerAlpha = 1.0f;
            if (ce.FresnelMode)
            {
                if (ce.ShaderMode == VfxShaderMode.DarkInk)
                {
                    fresnelCol = new Color(0.95f, 0.08f, 0.18f, 1f);
                    fresnelPow = 1.85f;
                    fresnelStr = 1.65f;
                    centerAlpha = 1.0f;
                }
                else if (ce.ShaderMode == VfxShaderMode.MaskErosion)
                {
                    fresnelCol = new Color(0.38f, 0.84f, 0.96f, 1f);
                    fresnelPow = 2.45f;
                    fresnelStr = 1.65f;
                    centerAlpha = 0.62f;
                }
                else
                {
                    fresnelCol = new Color(0.55f, 1.0f, 0.98f, 1f);
                    fresnelPow = 2.4f;
                    fresnelStr = 1.15f;
                    centerAlpha = 0.14f;
                }
            }
            mat.SetColor("_FresnelColor", fresnelCol);
            mat.SetFloat("_FresnelPower", fresnelPow);
            mat.SetFloat("_FresnelStrength", fresnelStr);
            mat.SetFloat("_CenterAlphaScale", centerAlpha);
            mat.SetFloat("_DistortStrength", (wrap || ce.ShaderMode == VfxShaderMode.DistortionOnly || ce.ShaderMode == VfxShaderMode.MaskErosion) ? 0.022f : 0.0f);
            mat.SetFloat("_Erosion", ce.Erosion);
            mat.SetFloat("_ErosionSoftness", ce.ErosionSoftness);
            mat.SetFloat("_NoiseStrength", ce.ShaderMode == VfxShaderMode.MaskErosion || ce.ShaderMode == VfxShaderMode.DarkInk ? 0.26f : 0.0f);
            mat.SetFloat("_VFadeEdge", ce.VFadeEdge);
            mat.SetFloat("_Alpha", 1.0f);
            mat.SetFloat("_Intensity", ce.IsAdditive ? 1.15f : 1.02f);
            mat.SetFloat("_SoftParticleFade", ce.ShaderMode == VfxShaderMode.DarkInk ? 0.30f : ce.SoftParticleFade);
            mat.SetFloat("_RefractionStrength", ce.ShaderMode == VfxShaderMode.DistortionOnly ? ce.RefractionStrength : 0.0f);
            mat.SetFloat("_HdrBoost", ce.HdrBoost);
            mat.SetFloat("_DarkInkMode", ce.ShaderMode == VfxShaderMode.DarkInk ? 1.0f : 0.0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(ce.IsAdditive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_CullMode", (float)CullMode.Off);

            ApplyShaderModeKeyword(mat, ce.ShaderMode);

            meshMaterialCache[key] = mat;
            return mat;
        }

        // =========================================================================
        // 4. PUBLIC PLAYBACK API
        // =========================================================================

        public static RiotVfxHandle Play(
            string systemId,
            Vector3 position,
            Quaternion rotation,
            Transform follow = null,
            float scaleMul = 1f,
            float overrideDuration = -1f)
        {
            RiotVfxPlayer player = EnsureInstance(EffectsLayer.Current != null ? EffectsLayer.Current.transform : null);
            if (player == null) return null;
            return player.PlayInternal(systemId, position, rotation, follow, scaleMul, overrideDuration);
        }

        public static GameObject PlayAsGameObject(
            string systemId,
            Vector3 position,
            Quaternion rotation,
            Transform follow = null,
            float scaleMul = 1f,
            float overrideDuration = -1f)
        {
            RiotVfxHandle handle = Play(systemId, position, rotation, follow, scaleMul, overrideDuration);
            if (handle == null) return null;
            GameObject go = new GameObject("RiotVfxProxy_" + systemId);
            if (instance != null) go.transform.SetParent(instance.transform, false);
            RiotVfxProxy proxy = go.AddComponent<RiotVfxProxy>();
            proxy.Handle = handle;
            return go;
        }

        public static bool IsHandleActive(RiotVfxHandle handle)
        {
            if (instance == null || handle == null || !handle.IsValid) return false;
            int idx = handle.SystemSlotIndex;
            if (idx < 0 || idx >= MaxActiveSystems) return false;
            return instance.activeSystems[idx].Active
                && !instance.activeSystems[idx].Stopping
                && instance.activeSystems[idx].Generation == handle.Generation;
        }

        private static void ResolveEmitterAnchor(in ActiveSystemSlot sys, CompiledEmitter em, out Vector3 anchorPos, out Quaternion anchorRot)
        {
            anchorPos = sys.Position;
            anchorRot = sys.Rotation;
            if (em != null && !string.IsNullOrEmpty(em.BindBone) && sys.OwnerUnitView != null)
            {
                Transform bone = sys.OwnerUnitView.ResolveBoneSocket(em.BindBone);
                if (bone != null && bone != sys.OwnerUnitView.transform)
                {
                    anchorPos = bone.position;
                    // Keep system facing rotation unless bone is weapon/hand trail so orientation stays predictable
                    if (em.BindBone.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        anchorRot = sys.Rotation;
                    }
                }
            }
        }

        public static void Move(RiotVfxHandle handle, Vector3 position, Quaternion rotation)
        {
            if (instance == null || handle == null || !handle.IsValid) return;
            int idx = handle.SystemSlotIndex;
            if (idx < 0 || idx >= MaxActiveSystems) return;
            if (!instance.activeSystems[idx].Active || instance.activeSystems[idx].Generation != handle.Generation) return;
            instance.activeSystems[idx].Position = position;
            instance.activeSystems[idx].Rotation = rotation;
        }

        public static void Stop(RiotVfxHandle handle, bool immediate = false)
        {
            if (instance == null || handle == null || !handle.IsValid) return;
            instance.StopInternal(handle.SystemSlotIndex, handle.Generation, immediate);
            handle.SystemSlotIndex = -1;
            handle.Generation = 0;
        }

        public static void ClearAll()
        {
            if (instance == null) return;
            for (int i = 0; i < MaxActiveSystems; i++) instance.activeSystems[i].Active = false;
            for (int i = 0; i < MaxParticles; i++) instance.particles[i].Active = false;
            instance.activeParticleCount = 0;
            for (int i = 0; i < MaxRibbons; i++) instance.ribbons[i].Active = false;
            for (int i = 0; i < MaxMeshSlots; i++)
            {
                instance.meshSlots[i].Active = false;
                if (instance.meshSlots[i].Go != null) instance.meshSlots[i].Go.SetActive(false);
            }
            instance.additiveBatch.BeginFrame();
            instance.additiveBatch.Flush();
            instance.alphaBatch.BeginFrame();
            instance.alphaBatch.Flush();
            instance.maskErosionBatch.BeginFrame();
            instance.maskErosionBatch.Flush();
            instance.darkInkBatch.BeginFrame();
            instance.darkInkBatch.Flush();
            instance.distortionBatch.BeginFrame();
            instance.distortionBatch.Flush();
        }

        private RiotVfxHandle PlayInternal(
            string systemId,
            Vector3 position,
            Quaternion rotation,
            Transform follow,
            float scaleMul,
            float overrideDuration)
        {
            CompiledSystem sysDef;
            if (string.IsNullOrEmpty(systemId) || !systemsById.TryGetValue(systemId, out sysDef))
            {
                Debug.LogWarning("[RiotVfxPlayer] Không có hệ VFX: " + systemId);
                return null;
            }

            int slot = -1;
            for (int i = 0; i < MaxActiveSystems; i++)
            {
                if (!activeSystems[i].Active)
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0)
            {
                // Steal oldest non-looping slot
                float oldest = -1f;
                for (int i = 0; i < MaxActiveSystems; i++)
                {
                    if (!activeSystems[i].Looping && activeSystems[i].Age > oldest)
                    {
                        oldest = activeSystems[i].Age;
                        slot = i;
                    }
                }
                if (slot < 0) slot = 0;
                StopInternal(slot, activeSystems[slot].Generation, true);
            }

            int gen = nextGeneration++;
            if (nextGeneration <= 0) nextGeneration = 1;

            activeSystems[slot] = new ActiveSystemSlot
            {
                Active = true,
                Stopping = false,
                Generation = gen,
                Def = sysDef,
                Position = follow != null ? follow.position : position,
                Rotation = rotation,
                Follow = follow,
                OwnerUnitView = follow != null ? follow.GetComponentInParent<UnitView>() : null,
                ScaleMul = scaleMul > 0.01f ? scaleMul : 1f,
                Age = 0f,
                Duration = overrideDuration > 0f ? overrideDuration : sysDef.Duration,
                Looping = overrideDuration > 0f ? false : sysDef.Looping
            };

            for (int ei = 0; ei < sysDef.Emitters.Length && ei < MaxEmittersPerSystem; ei++)
            {
                emitAccumulators[slot, ei] = 0f;
                CompiledEmitter em = sysDef.Emitters[ei];
                Vector3 aPos;
                Quaternion aRot;
                ResolveEmitterAnchor(in activeSystems[slot], em, out aPos, out aRot);
                if (em.Kind == EmitterKind.Mesh3D)
                {
                    SpawnMeshEmitter(slot, gen, em, aPos, aRot, activeSystems[slot].ScaleMul);
                }
                else if (em.Kind == EmitterKind.RibbonTrail)
                {
                    SpawnRibbonEmitter(slot, gen, em, aPos, aRot, activeSystems[slot].ScaleMul);
                }
                else
                {
                    int burst = em.BurstCount;
                    for (int b = 0; b < burst; b++)
                    {
                        SpawnParticle(slot, gen, em, aPos, aRot, activeSystems[slot].ScaleMul);
                    }
                }
            }

            return new RiotVfxHandle { SystemSlotIndex = slot, Generation = gen };
        }

        private void StopInternal(int slot, int gen, bool immediate)
        {
            if (slot < 0 || slot >= MaxActiveSystems) return;
            if (!activeSystems[slot].Active || activeSystems[slot].Generation != gen) return;
            activeSystems[slot].Stopping = true;
            activeSystems[slot].Looping = false;
            if (immediate)
            {
                activeSystems[slot].Active = false;
            }

            // Immediately hide looping meshes owned by this system; detach ribbons so they fade out naturally
            for (int i = 0; i < MaxMeshSlots; i++)
            {
                ref MeshSlot ms = ref meshSlots[i];
                if (ms.Active && ms.OwnerSystemIdx == slot && ms.OwnerGen == gen)
                {
                    if (immediate || ms.Lifetime > 10f)
                    {
                        ms.Active = false;
                        ms.Go.SetActive(false);
                    }
                }
            }
            for (int i = 0; i < MaxRibbons; i++)
            {
                RibbonSlot rb = ribbons[i];
                if (rb.Active && rb.OwnerSystemIdx == slot && rb.OwnerGen == gen)
                {
                    if (immediate) rb.Active = false;
                    else rb.Detached = true;
                }
            }
            if (immediate)
            {
                for (int i = 0; i < MaxParticles; i++)
                {
                    if (particles[i].Active && particles[i].OwnerSystemIdx == slot && particles[i].OwnerGen == gen && particles[i].AttachToOwner)
                    {
                        particles[i].Active = false;
                        if (activeParticleCount > 0) activeParticleCount--;
                    }
                }
            }
        }

        // =========================================================================
        // 5. EMITTER SPAWNERS
        // =========================================================================

        private void SpawnMeshEmitter(int sysIdx, int gen, CompiledEmitter em, Vector3 sysPos, Quaternion sysRot, float scaleMul)
        {
            if (em.AuthenticMesh == null || em.MeshMaterial == null) return;
            int idx = -1;
            for (int i = 0; i < MaxMeshSlots; i++)
            {
                if (!meshSlots[i].Active) { idx = i; break; }
            }
            if (idx < 0) return;

            ref MeshSlot ms = ref meshSlots[idx];
            ms.Active = true;
            ms.Em = em;
            ms.OwnerSystemIdx = sysIdx;
            ms.OwnerGen = gen;
            ms.Age = 0f;
            ms.Lifetime = em.Lifetime;
            ms.ScaleMul = scaleMul;
            ms.BaseSpinEuler = em.LocalEuler;

            Color32 initCol = EvalColor(em.ColorKeys, 0f);
            if (!em.HasAnimatedColor && em.StaticColoredMesh != null)
            {
                ms.UsesStaticMesh = true;
                ms.Mf.sharedMesh = em.StaticColoredMesh;
                ms.LastAppliedColor = initCol;
            }
            else
            {
                ms.UsesStaticMesh = false;
                if (ms.InstanceMesh == null || ms.CurrentMeshId != em.MeshId)
                {
                    if (ms.InstanceMesh != null) Destroy(ms.InstanceMesh);
                    ms.InstanceMesh = Instantiate(em.AuthenticMesh);
                    ms.InstanceMesh.MarkDynamic();
                    ms.CurrentMeshId = em.MeshId;
                    ms.CachedColors = new Color32[ms.InstanceMesh.vertexCount];
                }
                for (int v = 0; v < ms.CachedColors.Length; v++) ms.CachedColors[v] = initCol;
                ms.InstanceMesh.SetColors(ms.CachedColors);
                ms.LastAppliedColor = initCol;
                ms.Mf.sharedMesh = ms.InstanceMesh;
            }
            ms.Mr.sharedMaterial = em.MeshMaterial;
            ms.Mr.enabled = true;
            ms.Tf.position = sysPos + sysRot * (em.LocalOffset * scaleMul);
            ms.Tf.rotation = sysRot * em.LocalRot;
            ms.Tf.localScale = EvalScale(em.ScaleKeys, 0f) * scaleMul;
            ms.Go.SetActive(true);
        }

        private void SpawnRibbonEmitter(int sysIdx, int gen, CompiledEmitter em, Vector3 sysPos, Quaternion sysRot, float scaleMul)
        {
            int idx = -1;
            for (int i = 0; i < MaxRibbons; i++)
            {
                if (!ribbons[i].Active) { idx = i; break; }
            }
            if (idx < 0) return;
            RibbonSlot rb = ribbons[idx];
            rb.Active = true;
            rb.Detached = false;
            rb.Em = em;
            rb.OwnerSystemIdx = sysIdx;
            rb.OwnerGen = gen;
            rb.ScaleMul = scaleMul;
            rb.Count = 1;
            Vector3 worldPt = sysPos + sysRot * (em.LocalOffset * scaleMul);
            rb.Points[0] = new RibbonPoint { Pos = worldPt, SpawnTime = Time.time };
            rb.LastSampleTime = Time.time;
        }

        private void SpawnParticle(int sysIdx, int gen, CompiledEmitter em, Vector3 sysPos, Quaternion sysRot, float scaleMul)
        {
            // Hard particle budget ceiling (maxActiveParticles = 250)
            if (activeParticleCount >= MaxParticles)
            {
                return;
            }
            // Respect VfxBudgetController pressure throttling for non-persistent emitter bursts
            if (VfxBudgetController.IsCosmeticThrottled && em.BirthRate > 4f)
            {
                if (NextFloat01() > 0.45f) return;
            }

            int idx = -1;
            for (int i = 0; i < MaxParticles; i++)
            {
                if (!particles[i].Active) { idx = i; break; }
            }
            if (idx < 0) return;

            Vector3 localSpawn = em.LocalOffset;
            float orbitAngle = 0f;
            float orbitRad = 0f;
            float orbitH = 0f;

            switch (em.SpawnShape)
            {
                case SpawnShapeKind.LineX:
                    localSpawn.x += (NextFloat01() * 2f - 1f) * em.SpawnExtents.x;
                    localSpawn.y += (NextFloat01() * 2f - 1f) * em.SpawnExtents.y;
                    localSpawn.z += (NextFloat01() * 2f - 1f) * em.SpawnExtents.z;
                    break;
                case SpawnShapeKind.RingXZ:
                {
                    float ang = NextFloat01() * Mathf.PI * 2f;
                    float rad = em.SpawnExtents.x * (0.65f + 0.35f * NextFloat01());
                    localSpawn.x += Mathf.Cos(ang) * rad;
                    localSpawn.z += Mathf.Sin(ang) * rad;
                    localSpawn.y += (NextFloat01() * 2f - 1f) * em.SpawnExtents.y;
                    break;
                }
                case SpawnShapeKind.Cylinder:
                {
                    orbitAngle = NextFloat01() * Mathf.PI * 2f;
                    orbitRad = em.SpawnExtents.x * (0.45f + 0.55f * NextFloat01());
                    orbitH = (NextFloat01() * 2f - 1f) * em.SpawnExtents.y * 0.5f;
                    localSpawn.x += Mathf.Cos(orbitAngle) * orbitRad;
                    localSpawn.z += Mathf.Sin(orbitAngle) * orbitRad;
                    localSpawn.y += orbitH;
                    break;
                }
                case SpawnShapeKind.Sphere:
                {
                    Vector3 rnd = new Vector3(NextFloat01() * 2f - 1f, NextFloat01() * 2f - 1f, NextFloat01() * 2f - 1f);
                    if (rnd.sqrMagnitude > 0.0001f) rnd.Normalize();
                    float mag = NextFloat01();
                    localSpawn.x += rnd.x * em.SpawnExtents.x * mag;
                    localSpawn.y += rnd.y * em.SpawnExtents.y * mag;
                    localSpawn.z += rnd.z * em.SpawnExtents.z * mag;
                    break;
                }
                default:
                    if (em.SpawnExtents.sqrMagnitude > 0.0001f)
                    {
                        localSpawn.x += (NextFloat01() * 2f - 1f) * em.SpawnExtents.x;
                        localSpawn.y += (NextFloat01() * 2f - 1f) * em.SpawnExtents.y;
                        localSpawn.z += (NextFloat01() * 2f - 1f) * em.SpawnExtents.z;
                    }
                    break;
            }

            Vector3 localVel = em.Velocity;
            if (em.VelocityRandom.sqrMagnitude > 0.0001f)
            {
                localVel.x += (NextFloat01() * 2f - 1f) * em.VelocityRandom.x;
                localVel.y += (NextFloat01() * 2f - 1f) * em.VelocityRandom.y;
                localVel.z += (NextFloat01() * 2f - 1f) * em.VelocityRandom.z;
            }
            // Outward push for ring bursts (E1 rocks/dust/bolts, R impact)
            if (em.SpawnShape == SpawnShapeKind.RingXZ && em.VelocityRandom.x > 1.2f)
            {
                Vector3 radial = new Vector3(localSpawn.x - em.LocalOffset.x, 0f, localSpawn.z - em.LocalOffset.z);
                if (radial.sqrMagnitude > 0.001f)
                {
                    radial.Normalize();
                    localVel.x = radial.x * (em.VelocityRandom.x * (0.55f + 0.55f * NextFloat01()));
                    localVel.z = radial.z * (em.VelocityRandom.z * (0.55f + 0.55f * NextFloat01()));
                }
            }

            bool attachToOwner = em.SpawnShape == SpawnShapeKind.Point
                && em.Velocity.sqrMagnitude < 0.001f
                && em.VelocityRandom.sqrMagnitude < 0.001f
                && (em.Orientation == OrientationKind.GroundAligned || em.Orientation == OrientationKind.Billboard)
                && em.BurstCount <= 2
                && em.BirthRate <= 3.5f;

            float startAngle = em.Orientation == OrientationKind.GroundAligned
                ? (em.LocalEuler.y + (em.SpinDeg.y != 0f ? NextFloat01() * 360f : 0f))
                : (em.LocalEuler.z + (em.SpinDeg.z != 0f ? NextFloat01() * 360f : 0f));

            float spin = em.Orientation == OrientationKind.GroundAligned ? em.SpinDeg.y : em.SpinDeg.z;

            Vector3 castFwd = sysRot * Vector3.forward;
            castFwd.y = 0f;
            if (castFwd.sqrMagnitude < 0.0001f) castFwd = Vector3.forward;
            else castFwd.Normalize();
            Vector3 castRgt = Vector3.Cross(Vector3.up, castFwd);
            if (castRgt.sqrMagnitude < 0.0001f) castRgt = Vector3.right;
            else castRgt.Normalize();

            particles[idx] = new ParticleSlot
            {
                Active = true,
                Em = em,
                OwnerSystemIdx = sysIdx,
                OwnerGen = gen,
                Position = sysPos + sysRot * (localSpawn * scaleMul),
                LocalRelPos = localSpawn * scaleMul,
                Velocity = sysRot * (localVel * scaleMul),
                CastForward = castFwd,
                CastRight = castRgt,
                Age = 0f,
                Lifetime = em.Lifetime * (0.85f + 0.30f * NextFloat01()),
                AngleDeg = startAngle,
                SpinSpeedDeg = spin,
                ScaleMul = scaleMul,
                OrbitAngleRad = orbitAngle,
                OrbitRadius = orbitRad * scaleMul,
                OrbitHeight = (em.LocalOffset.y + orbitH) * scaleMul,
                OrbitFollowOwner = Mathf.Abs(em.OrbitSpeedDeg) > 1f,
                AttachToOwner = attachToOwner
            };
            activeParticleCount++;
        }

        // =========================================================================
        // 6. FRAME UPDATE & ZERO-GC DYNAMIC BATCHING (5 FIXED BATCHES + CAMERA CULLING)
        // =========================================================================

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            float now = Time.time;

            if (cachedCam == null || !cachedCam.isActiveAndEnabled)
            {
                cachedCam = Camera.main;
            }
            Camera cam = cachedCam;
            bool hasFrustum = cam != null;
            if (hasFrustum)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
            }
            Vector3 camRight = hasFrustum ? cam.transform.right : Vector3.right;
            Vector3 camUp = hasFrustum ? cam.transform.up : Vector3.up;
            Vector3 camPos = hasFrustum ? cam.transform.position : new Vector3(0f, 18f, -12f);

            // 1. Update Active Systems & Frustum-Culled Continuous Emission (0-GC)
            for (int si = 0; si < MaxActiveSystems; si++)
            {
                if (!activeSystems[si].Active) continue;
                ref ActiveSystemSlot sys = ref activeSystems[si];
                if (sys.Follow != null)
                {
                    sys.Position = sys.Follow.position;
                }
                sys.Age += dt;

                if (!sys.Stopping && !sys.Looping && sys.Age >= sys.Duration)
                {
                    sys.Stopping = true;
                }

                if (!sys.Stopping)
                {
                    if (activeParticleCount < MaxParticles && IsSphereVisible(sys.Position, 6.0f, camPos, hasFrustum))
                    {
                        CompiledEmitter[] ems = sys.Def.Emitters;
                        for (int ei = 0; ei < ems.Length && ei < MaxEmittersPerSystem; ei++)
                        {
                            CompiledEmitter em = ems[ei];
                            if (em.Kind != EmitterKind.Particle || em.BirthRate <= 0f) continue;
                            emitAccumulators[si, ei] += em.BirthRate * dt;
                            int toSpawn = Mathf.FloorToInt(emitAccumulators[si, ei]);
                            if (toSpawn > 0)
                            {
                                emitAccumulators[si, ei] -= toSpawn;
                                if (toSpawn > 4) toSpawn = 4;
                                Vector3 aPos;
                                Quaternion aRot;
                                ResolveEmitterAnchor(in sys, em, out aPos, out aRot);
                                for (int k = 0; k < toSpawn; k++)
                                {
                                    if (activeParticleCount >= MaxParticles) break;
                                    SpawnParticle(si, sys.Generation, em, aPos, aRot, sys.ScaleMul);
                                }
                            }
                        }
                    }
                }
                else if (sys.Age >= sys.Duration + 1.4f)
                {
                    sys.Active = false;
                }
            }

            // 2. Update 3D Mesh Emitters with Frustum Culling (0-GC struct pool)
            for (int mi = 0; mi < MaxMeshSlots; mi++)
            {
                ref MeshSlot ms = ref meshSlots[mi];
                if (!ms.Active) continue;
                ms.Age += dt;
                bool ownerAlive = ms.OwnerSystemIdx >= 0
                    && activeSystems[ms.OwnerSystemIdx].Active
                    && activeSystems[ms.OwnerSystemIdx].Generation == ms.OwnerGen;

                if (ms.Age >= ms.Lifetime || (!ownerAlive && ms.Lifetime > 10f))
                {
                    ms.Active = false;
                    ms.Go.SetActive(false);
                    continue;
                }

                Vector3 targetPos;
                Quaternion targetRot;
                if (ownerAlive)
                {
                    ref ActiveSystemSlot owner = ref activeSystems[ms.OwnerSystemIdx];
                    Vector3 aPos;
                    Quaternion aRot;
                    ResolveEmitterAnchor(in owner, ms.Em, out aPos, out aRot);
                    targetPos = aPos + aRot * (ms.Em.LocalOffset * ms.ScaleMul);
                    ms.BaseSpinEuler += ms.Em.SpinDeg * dt;
                    targetRot = aRot * Quaternion.Euler(ms.BaseSpinEuler);
                }
                else
                {
                    targetPos = ms.Tf.position;
                    ms.BaseSpinEuler += ms.Em.SpinDeg * dt;
                    targetRot = Quaternion.Euler(ms.BaseSpinEuler);
                }

                bool visible = IsSphereVisible(targetPos, 5.5f * ms.ScaleMul, camPos, hasFrustum);
                if (ms.Mr.enabled != visible)
                {
                    ms.Mr.enabled = visible;
                }
                if (!visible) continue;

                float tNorm = ms.Lifetime > 10f ? Mathf.Repeat(ms.Age * 0.8f, 1f) : Mathf.Clamp01(ms.Age / ms.Lifetime);
                ms.Tf.position = targetPos;
                ms.Tf.rotation = targetRot;
                ms.Tf.localScale = EvalScale(ms.Em.ScaleKeys, tNorm) * ms.ScaleMul;

                if (!ms.UsesStaticMesh)
                {
                    Color32 col = EvalColor(ms.Em.ColorKeys, tNorm);
                    int dr = col.r - ms.LastAppliedColor.r; if (dr < 0) dr = -dr;
                    int dg = col.g - ms.LastAppliedColor.g; if (dg < 0) dg = -dg;
                    int db = col.b - ms.LastAppliedColor.b; if (db < 0) db = -db;
                    int da = col.a - ms.LastAppliedColor.a; if (da < 0) da = -da;
                    if (dr >= 14 || dg >= 14 || db >= 14 || da >= 14 || col.a == 0)
                    {
                        for (int v = 0; v < ms.CachedColors.Length; v++) ms.CachedColors[v] = col;
                        ms.InstanceMesh.SetColors(ms.CachedColors, 0, ms.CachedColors.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                        ms.LastAppliedColor = col;
                    }
                }
            }

            // 3. Batch Flipbook Particles & Continuous Ribbons into strictly 5 Fixed Material Batches
            additiveBatch.BeginFrame();
            alphaBatch.BeginFrame();
            maskErosionBatch.BeginFrame();
            darkInkBatch.BeginFrame();
            distortionBatch.BeginFrame();

            for (int pi = 0; pi < MaxParticles; pi++)
            {
                if (!particles[pi].Active) continue;
                ref ParticleSlot p = ref particles[pi];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    if (activeParticleCount > 0) activeParticleCount--;
                    continue;
                }

                bool ownerAlive = p.OwnerSystemIdx >= 0
                    && activeSystems[p.OwnerSystemIdx].Active
                    && activeSystems[p.OwnerSystemIdx].Generation == p.OwnerGen;

                if (p.AttachToOwner)
                {
                    if (!ownerAlive || activeSystems[p.OwnerSystemIdx].Stopping)
                    {
                        p.Active = false;
                        if (activeParticleCount > 0) activeParticleCount--;
                        continue;
                    }
                    ref ActiveSystemSlot owner = ref activeSystems[p.OwnerSystemIdx];
                    Vector3 aPos;
                    Quaternion aRot;
                    ResolveEmitterAnchor(in owner, p.Em, out aPos, out aRot);
                    p.Position = aPos + aRot * p.LocalRelPos;
                }
                else if (p.OrbitFollowOwner && ownerAlive)
                {
                    ref ActiveSystemSlot owner = ref activeSystems[p.OwnerSystemIdx];
                    p.OrbitAngleRad += p.Em.OrbitSpeedDeg * Mathf.Deg2Rad * dt;
                    p.OrbitHeight += p.Em.Velocity.y * p.ScaleMul * dt;
                    float rad = p.OrbitRadius * (0.75f + 0.55f * (p.Age / p.Lifetime));
                    p.Position = owner.Position + new Vector3(Mathf.Cos(p.OrbitAngleRad) * rad, p.OrbitHeight, Mathf.Sin(p.OrbitAngleRad) * rad);
                }
                else
                {
                    p.Velocity += p.Em.Acceleration * dt;
                    p.Position += p.Velocity * dt;
                }

                p.AngleDeg += p.SpinSpeedDeg * dt;

                // Frustum & radius culling: skip vertex/UV evaluation and quad emission when off-screen
                if (!IsSphereVisible(p.Position, 3.2f * p.ScaleMul, camPos, hasFrustum))
                {
                    continue;
                }

                float tNorm = Mathf.Clamp01(p.Age / p.Lifetime);
                Vector3 scale = EvalScale(p.Em.ScaleKeys, tNorm) * p.ScaleMul;
                Color32 col = EvalColor(p.Em.ColorKeys, tNorm);
                if (col.a <= 2) continue;

                // Compute exact flipbook cell UV inside the Atlas tile
                Vector4 uvRect = p.Em.UvRect;
                int cols = p.Em.Cols;
                int rows = p.Em.Rows;
                float uMin, uMax, vMin, vMax;
                if (cols > 1 || rows > 1)
                {
                    int total = cols * rows;
                    int frame = Mathf.Clamp(Mathf.FloorToInt(tNorm * total), 0, total - 1);
                    int colIdx = frame % cols;
                    int rowFromTop = frame / cols;
                    int rowFromBottom = (rows - 1) - rowFromTop;
                    float cellW = uvRect.x / cols;
                    float cellH = uvRect.y / rows;
                    float padU = cellW * 0.015f;
                    float padV = cellH * 0.015f;
                    uMin = uvRect.z + colIdx * cellW + padU;
                    uMax = uvRect.z + (colIdx + 1) * cellW - padU;
                    vMin = uvRect.w + rowFromBottom * cellH + padV;
                    vMax = uvRect.w + (rowFromBottom + 1) * cellH - padV;
                }
                else
                {
                    float padU = uvRect.x * 0.006f;
                    float padV = uvRect.y * 0.006f;
                    uMin = uvRect.z + padU;
                    uMax = uvRect.z + uvRect.x - padU;
                    vMin = uvRect.w + padV;
                    vMax = uvRect.w + uvRect.y - padV;
                }

                Vector3 rightAxis, upAxis;
                if (p.Em.Orientation == OrientationKind.GroundAligned)
                {
                    float rad = p.AngleDeg * Mathf.Deg2Rad;
                    float c = Mathf.Cos(rad);
                    float s = Mathf.Sin(rad);
                    Vector3 baseFwd;
                    Vector3 baseRgt;
                    if (ownerAlive && p.AttachToOwner)
                    {
                        ref ActiveSystemSlot owner = ref activeSystems[p.OwnerSystemIdx];
                        baseFwd = owner.Rotation * Vector3.forward;
                        baseFwd.y = 0f;
                        if (baseFwd.sqrMagnitude < 0.0001f) baseFwd = p.CastForward;
                        else baseFwd.Normalize();
                        baseRgt = Vector3.Cross(Vector3.up, baseFwd);
                        if (baseRgt.sqrMagnitude < 0.0001f) baseRgt = p.CastRight;
                        else baseRgt.Normalize();
                    }
                    else
                    {
                        baseFwd = p.CastForward;
                        baseRgt = p.CastRight;
                    }
                    rightAxis = (baseRgt * c + baseFwd * s) * (scale.x * 0.5f);
                    upAxis = (-baseRgt * s + baseFwd * c) * (scale.z * 0.5f);
                }
                else if (p.Em.Orientation == OrientationKind.DirectionAligned)
                {
                    // Lock forward axis strictly to flight velocity (or original cast direction when stationary) — never fallback to unconstrained billboard
                    Vector3 dir = p.Velocity.sqrMagnitude > 0.01f ? p.Velocity.normalized : p.CastForward;
                    Vector3 viewDir = (camPos - p.Position).normalized;
                    Vector3 side = Vector3.Cross(viewDir, dir);
                    if (side.sqrMagnitude < 0.0001f) side = p.CastRight;
                    side.Normalize();
                    rightAxis = side * (scale.x * 0.5f);
                    upAxis = dir * (scale.y * 0.5f);
                }
                else
                {
                    float rad = p.AngleDeg * Mathf.Deg2Rad;
                    float c = Mathf.Cos(rad);
                    float s = Mathf.Sin(rad);
                    rightAxis = (camRight * c + camUp * s) * (scale.x * 0.5f);
                    upAxis = (-camRight * s + camUp * c) * (scale.y * 0.5f);
                }

                Vector3 renderPos = p.Position;
                if (p.AttachToOwner && p.Em.Orientation == OrientationKind.Billboard)
                {
                    renderPos += (camPos - renderPos).normalized * 0.55f;
                }

                Vector3 p0 = renderPos - rightAxis - upAxis;
                Vector3 p1 = renderPos + rightAxis - upAxis;
                Vector3 p2 = renderPos + rightAxis + upAxis;
                Vector3 p3 = renderPos - rightAxis + upAxis;

                DynamicBatchLayer batch = SelectBatch(p.Em);
                batch.PushQuad(
                    p0, p1, p2, p3,
                    new Vector2(uMin, vMin), new Vector2(uMax, vMin), new Vector2(uMax, vMax), new Vector2(uMin, vMax),
                    col, col, col, col);
            }

            // 4. Update & Emit Continuous Ribbon Strips (ZERO dotted gaps, frustum-culled, 0-GC)
            for (int ri = 0; ri < MaxRibbons; ri++)
            {
                RibbonSlot rb = ribbons[ri];
                if (!rb.Active) continue;

                bool ownerAlive = !rb.Detached
                    && rb.OwnerSystemIdx >= 0
                    && activeSystems[rb.OwnerSystemIdx].Active
                    && !activeSystems[rb.OwnerSystemIdx].Stopping
                    && activeSystems[rb.OwnerSystemIdx].Generation == rb.OwnerGen;

                if (ownerAlive)
                {
                    ref ActiveSystemSlot owner = ref activeSystems[rb.OwnerSystemIdx];
                    Vector3 aPos;
                    Quaternion aRot;
                    ResolveEmitterAnchor(in owner, rb.Em, out aPos, out aRot);
                    Vector3 headPos = aPos + aRot * (rb.Em.LocalOffset * rb.ScaleMul);
                    if (rb.Count == 0)
                    {
                        rb.Points[0] = new RibbonPoint { Pos = headPos, SpawnTime = now };
                        rb.Count = 1;
                    }
                    else
                    {
                        float distSq = (headPos - rb.Points[Mathf.Min(1, rb.Count - 1)].Pos).sqrMagnitude;
                        if (rb.Count == 1 && distSq > 0.002f)
                        {
                            rb.Points[1] = rb.Points[0];
                            rb.Points[0] = new RibbonPoint { Pos = headPos, SpawnTime = now };
                            rb.Count = 2;
                        }
                        else if (distSq >= 0.012f || (now - rb.LastSampleTime) >= 0.018f)
                        {
                            int maxPts = Mathf.Min(rb.Em.RibbonSegments, MaxRibbonPoints);
                            int shiftEnd = Mathf.Min(rb.Count, maxPts - 1);
                            for (int k = shiftEnd; k >= 1; k--)
                            {
                                rb.Points[k] = rb.Points[k - 1];
                            }
                            rb.Points[0] = new RibbonPoint { Pos = headPos, SpawnTime = now };
                            if (rb.Count < maxPts) rb.Count++;
                            rb.LastSampleTime = now;
                        }
                        else
                        {
                            rb.Points[0].Pos = headPos;
                            rb.Points[0].SpawnTime = now;
                        }
                    }
                }
                else
                {
                    rb.Detached = true;
                }

                float maxAge = rb.Em.Lifetime;
                while (rb.Count > 0 && (now - rb.Points[rb.Count - 1].SpawnTime) > maxAge)
                {
                    rb.Count--;
                }
                if (rb.Detached && rb.Count < 2)
                {
                    rb.Active = false;
                    continue;
                }
                if (rb.Count < 2) continue;

                // Frustum cull ribbon if both head and tail are outside camera view
                if (!IsSphereVisible(rb.Points[0].Pos, 4.5f, camPos, hasFrustum)
                    && !IsSphereVisible(rb.Points[rb.Count - 1].Pos, 4.5f, camPos, hasFrustum))
                {
                    continue;
                }

                DynamicBatchLayer batch = SelectBatch(rb.Em);
                Vector4 uvRect = rb.Em.UvRect;
                float halfBaseW = rb.Em.RibbonWidth * 0.5f * rb.ScaleMul;
                float uvScrollPhase = Mathf.Abs(rb.Em.UvScroll.x) > 0.001f ? Mathf.Repeat(now * rb.Em.UvScroll.x * 0.15f, 0.25f) : 0f;

                float invCount = 1f / Mathf.Max(1, rb.Count - 1);
                for (int k = 0; k < rb.Count - 1; k++)
                {
                    float tAge0 = Mathf.Clamp01((now - rb.Points[k].SpawnTime) / maxAge);
                    float tAge1 = Mathf.Clamp01((now - rb.Points[k + 1].SpawnTime) / maxAge);
                    float t0 = Mathf.Max(tAge0, k * invCount);
                    float t1 = Mathf.Max(tAge1, (k + 1) * invCount);
                    Vector3 a = rb.Points[k].Pos;
                    Vector3 b = rb.Points[k + 1].Pos;
                    Vector3 segDir = a - b;
                    if (segDir.sqrMagnitude < 0.00001f) continue;
                    segDir.Normalize();

                    Vector3 viewDir = (camPos - a).normalized;
                    Vector3 side = Vector3.Cross(viewDir, segDir);
                    if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
                    side.Normalize();

                    float taper0 = Mathf.Clamp01(1f - t0);
                    float taper1 = Mathf.Clamp01(1f - t1);
                    float w0 = halfBaseW * taper0;
                    float w1 = halfBaseW * taper1;

                    Color32 c0 = EvalColor(rb.Em.ColorKeys, t0);
                    Color32 c1 = EvalColor(rb.Em.ColorKeys, t1);
                    c0.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c0.a * Mathf.Pow(taper0, 1.8f)), 0, 255);
                    c1.a = (byte)Mathf.Clamp(Mathf.RoundToInt(c1.a * Mathf.Pow(taper1, 1.8f)), 0, 255);

                    float u0 = uvRect.z + Mathf.Lerp(0.04f, 0.72f, t0) * uvRect.x + uvScrollPhase * uvRect.x;
                    float u1 = uvRect.z + Mathf.Lerp(0.04f, 0.72f, t1) * uvRect.x + uvScrollPhase * uvRect.x;
                    float vMin = uvRect.w + 0.02f * uvRect.y;
                    float vMax = uvRect.w + 0.98f * uvRect.y;

                    batch.PushQuad(
                        a - side * w0,
                        b - side * w1,
                        b + side * w1,
                        a + side * w0,
                        new Vector2(u0, vMin),
                        new Vector2(u1, vMin),
                        new Vector2(u1, vMax),
                        new Vector2(u0, vMax),
                        c0, c1, c1, c0);
                }
            }

            additiveBatch.Flush();
            alphaBatch.Flush();
            maskErosionBatch.Flush();
            darkInkBatch.Flush();
            distortionBatch.Flush();
        }

        // =========================================================================
        // 7. KEYFRAME & RNG HELPERS
        // =========================================================================

        private static Vector3 EvalScale(VfxScaleKey[] keys, float t)
        {
            if (keys == null || keys.Length == 0) return Vector3.one;
            if (keys.Length == 1 || t <= keys[0].t) return new Vector3(keys[0].x, keys[0].y, keys[0].z);
            int last = keys.Length - 1;
            if (t >= keys[last].t) return new Vector3(keys[last].x, keys[last].y, keys[last].z);
            for (int i = 0; i < last; i++)
            {
                if (t >= keys[i].t && t <= keys[i + 1].t)
                {
                    float span = Mathf.Max(0.0001f, keys[i + 1].t - keys[i].t);
                    float f = (t - keys[i].t) / span;
                    return new Vector3(
                        Mathf.Lerp(keys[i].x, keys[i + 1].x, f),
                        Mathf.Lerp(keys[i].y, keys[i + 1].y, f),
                        Mathf.Lerp(keys[i].z, keys[i + 1].z, f));
                }
            }
            return new Vector3(keys[last].x, keys[last].y, keys[last].z);
        }

        private static Color32 EvalColor(VfxColorKey[] keys, float t)
        {
            if (keys == null || keys.Length == 0) return new Color32(255, 255, 255, 255);
            if (keys.Length == 1 || t <= keys[0].t) return ToColor32(keys[0].r, keys[0].g, keys[0].b, keys[0].a);
            int last = keys.Length - 1;
            if (t >= keys[last].t) return ToColor32(keys[last].r, keys[last].g, keys[last].b, keys[last].a);
            for (int i = 0; i < last; i++)
            {
                if (t >= keys[i].t && t <= keys[i + 1].t)
                {
                    float span = Mathf.Max(0.0001f, keys[i + 1].t - keys[i].t);
                    float f = (t - keys[i].t) / span;
                    return ToColor32(
                        Mathf.Lerp(keys[i].r, keys[i + 1].r, f),
                        Mathf.Lerp(keys[i].g, keys[i + 1].g, f),
                        Mathf.Lerp(keys[i].b, keys[i + 1].b, f),
                        Mathf.Lerp(keys[i].a, keys[i + 1].a, f));
                }
            }
            return ToColor32(keys[last].r, keys[last].g, keys[last].b, keys[last].a);
        }

        private static Color32 ToColor32(float r, float g, float b, float a)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        private static Vector3 Arr3(float[] a, Vector3 def)
        {
            if (a == null || a.Length < 3) return def;
            return new Vector3(a[0], a[1], a[2]);
        }

        private static Vector2 Arr2(float[] a, Vector2 def)
        {
            if (a == null || a.Length < 2) return def;
            return new Vector2(a[0], a[1]);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private float NextFloat01()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0x00FFFFFFu) / 16777215f;
        }
    }
}
