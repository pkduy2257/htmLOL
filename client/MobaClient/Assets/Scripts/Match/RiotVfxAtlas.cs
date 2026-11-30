using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Preset identifiers for zero-GC, SRP-Batcher-friendly authentic Riot 3D VFX materials [STEP-06C-FINAL].
    /// Every preset shares ONE shader (Moba/VfxStylized) and ONE 2048x2048 authentic Riot texture atlas
    /// loaded from Resources/VFX/riot_vfx_atlas_a.bytes + riot_vfx_manifest.json (0 procedural champion textures).
    /// </summary>
    public enum RiotVfxPreset
    {
        // Yasuo
        YasuoSlash = 0,
        YasuoSlash2 = 1,
        YasuoCritSlash = 2,
        YasuoThrustSpear = 3,
        YasuoTornadoOuter = 4,
        YasuoTornadoInner = 5,
        YasuoTornadoDustTrail = 6,
        YasuoWindWallCurtain = 7,
        YasuoWindWallCurtain2 = 8,
        YasuoWindWallBaseCurve = 9,
        YasuoWindWallGroundShadow = 10,
        YasuoEqRing360 = 11,
        YasuoGroundWindRing = 12,
        YasuoQ3AuraRibbon = 13,
        YasuoRSlash = 14,
        YasuoRGroundCrack = 15,

        // Lee Sin (ASU)
        LeeSinSonicCore = 16,
        LeeSinSonicTail = 17,
        LeeSinSonicGroundRing = 18,
        LeeSinSpiritCrest = 19,
        LeeSinQ2Dash = 20,
        LeeSinShieldDome = 21,
        LeeSinW2FootRing = 22,
        LeeSinTempestCracks = 23,
        LeeSinTempestDragonGlow = 24,
        LeeSinTempestDustWave = 25,
        LeeSinCrippleBeam = 26,
        LeeSinCrippleRing = 27,
        LeeSinKickArc = 28,
        LeeSinKickStarburst = 29,
        LeeSinKickShockCone = 30,

        // Zed
        ZedShurikenBlade = 31,
        ZedShurikenTrail = 32,
        ZedShadowSmoke = 33,
        ZedShadowBodyWisp = 34,
        ZedShadowFootRing = 35,
        ZedSlash360 = 36,
        ZedDeathMarkX = 37,
        ZedDeathMarkExecute = 38,
        ZedDetonationBurst = 39,
        ZedAASlash = 40,

        // Summoners, Turret, Minions & Shared
        SummonerFlash = 41,
        SummonerIgnite = 42,
        SummonerHeal = 43,
        SummonerRecall = 44,
        TurretShot = 45,
        TurretImpact = 46,
        MinionRangedBolt = 47,
        MinionSiegeShot = 48
    }

    public enum RiotVfxMeshKind
    {
        CurvedWindWall = 0,
        WindWallBaseCurve = 1,
        TornadoOuterFunnel = 2,
        TornadoInnerCore = 3,
        CrescentSlash = 4,
        Ring360Slash = 5,
        SpearThrustCone = 6,
        GroundDecalDisc = 7,
        EnergyShieldDome = 8,
        Shuriken3Blade = 9,
        DeathMarkX = 10,
        WindAuraRibbon = 11,
        GroundDustStrip = 12,
        ShadowBodyWisp = 13,
        StarburstCross = 14,
        TrailRibbon = 15,
        CameraQuad = 16,
        KatanaBladeSori = 17
    }

    /// <summary>
    /// Authentic Riot VFX Atlas & 3D Mesh Loader [STEP-06C-FINAL]:
    /// - Loads packed 2048x2048 authentic Riot texture atlas from Resources/VFX/riot_vfx_atlas_a.bytes
    ///   using LoadImage + Apply(true, true) (makeNoLongerReadable: true -> 0 CPU RAM waste).
    /// - Parses Resources/VFX/riot_vfx_manifest.json for exact UV rects, Flipbook texDiv (cols, rows),
    ///   BlendMode (AlphaBlend vs Additive) and ColorMode (Full-Color vs 3-Stop Ramp).
    /// - Loads normalized +Y-up Riot .scb/.sco 3D meshes from Resources/VFX/riot_vfx_meshes.bytes.
    /// - Shares strictly 1 Shader (Moba/VfxStylized) & 1 Atlas texture -> locked SetPass <= 26 & 144+ FPS.
    /// </summary>
    public static class RiotVfxAtlas
    {
        private struct ManifestEntry
        {
            public int AtlasIndex;
            public Vector4 UvRect;
            public int Cols;
            public int Rows;
            public bool IsAdditive;
            public bool IsFullColor;
        }

        private static Texture2D atlasTextureA;
        private static Texture2D atlasTextureB;
        private static Shader vfxShader;
        private static bool manifestLoaded;
        private static Vector4 noiseUvRect = new Vector4(0.124f, 0.124f, 0.002f, 0.873f);
        private static readonly Dictionary<string, ManifestEntry> manifestEntries = new Dictionary<string, ManifestEntry>(96);
        private static readonly Dictionary<string, Mesh> riotMeshes = new Dictionary<string, Mesh>(12);
        private static bool riotMeshesLoaded;

        private static readonly Dictionary<RiotVfxPreset, Material> presetMaterials = new Dictionary<RiotVfxPreset, Material>(56);
        private static readonly Dictionary<RiotVfxMeshKind, Mesh> cachedMeshes = new Dictionary<RiotVfxMeshKind, Mesh>(20);

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int MidColorId = Shader.PropertyToID("_MidColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int FresnelColorId = Shader.PropertyToID("_FresnelColor");
        private static readonly int TileRectId = Shader.PropertyToID("_TileRect");
        private static readonly int ScrollParamsId = Shader.PropertyToID("_ScrollParams");
        private static readonly int FlipbookParamsId = Shader.PropertyToID("_FlipbookParams");
        private static readonly int NoiseRectId = Shader.PropertyToID("_NoiseRect");
        private static readonly int NoiseScrollId = Shader.PropertyToID("_NoiseScroll");
        private static readonly int DistortStrengthId = Shader.PropertyToID("_DistortStrength");
        private static readonly int ErosionId = Shader.PropertyToID("_Erosion");
        private static readonly int ErosionSoftnessId = Shader.PropertyToID("_ErosionSoftness");
        private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
        private static readonly int FresnelPowerId = Shader.PropertyToID("_FresnelPower");
        private static readonly int FresnelStrengthId = Shader.PropertyToID("_FresnelStrength");
        private static readonly int CenterAlphaScaleId = Shader.PropertyToID("_CenterAlphaScale");
        private static readonly int ColorModeId = Shader.PropertyToID("_ColorMode");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int UseScrollWrapId = Shader.PropertyToID("_UseScrollWrap");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int CullModeId = Shader.PropertyToID("_CullMode");

        public static int LoadedManifestEntryCount
        {
            get
            {
                EnsureManifestLoaded();
                return manifestEntries.Count;
            }
        }

        public static int LoadedRiotMeshCount
        {
            get
            {
                EnsureRiotMeshesLoaded();
                return riotMeshes.Count;
            }
        }

        public static Texture2D AtlasTexture
        {
            get
            {
                if (atlasTextureA == null)
                {
                    atlasTextureA = LoadAtlasAsset("VFX/riot_vfx_atlas_a", "RiotVfxAtlas2048_A");
                }
                return atlasTextureA;
            }
        }

        private static Texture2D GetAtlasTexture(int atlasIndex)
        {
            if (atlasIndex == 1)
            {
                if (atlasTextureB == null)
                {
                    atlasTextureB = LoadAtlasAsset("VFX/riot_vfx_atlas_b", "RiotVfxAtlas2048_B");
                }
                if (atlasTextureB != null)
                {
                    return atlasTextureB;
                }
            }
            return AtlasTexture;
        }

        public static Shader VfxShader
        {
            get
            {
                if (vfxShader == null)
                {
                    vfxShader = Resources.Load<Shader>("Shaders/MobaVfxStylized");
                    if (vfxShader == null)
                    {
                        vfxShader = Shader.Find("Moba/VfxStylized");
                    }
                }
                return vfxShader;
            }
        }

        private static Texture2D LoadAtlasAsset(string resourcePath, string debugName)
        {
            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null || asset.bytes == null || asset.bytes.Length == 0)
            {
                Debug.LogError("[RiotVfxAtlas] Missing authentic Riot VFX atlas at Resources/" + resourcePath);
                Texture2D fallback = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                fallback.Apply(false, true);
                return fallback;
            }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.name = debugName;
            tex.LoadImage(asset.bytes, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            // Strictly release CPU-side texture memory after GPU upload (makeNoLongerReadable: true)
            tex.Apply(true, true);
            return tex;
        }

        private static void EnsureManifestLoaded()
        {
            if (manifestLoaded) return;
            manifestLoaded = true;
            manifestEntries.Clear();

            TextAsset asset = Resources.Load<TextAsset>("VFX/riot_vfx_manifest");
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogError("[RiotVfxAtlas] Missing Resources/VFX/riot_vfx_manifest.json");
                return;
            }

            string json = asset.text;
            System.Text.RegularExpressions.Match noiseMatch = Regex.Match(json, @"""noiseUvRect""\s*:\s*\[\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*\]");
            if (noiseMatch.Success)
            {
                noiseUvRect = new Vector4(
                    ParseFloat(noiseMatch.Groups[1].Value, 0.124f),
                    ParseFloat(noiseMatch.Groups[2].Value, 0.124f),
                    ParseFloat(noiseMatch.Groups[3].Value, 0.002f),
                    ParseFloat(noiseMatch.Groups[4].Value, 0.873f));
            }

            Regex entryRx = new Regex(
                @"""([a-zA-Z0-9_]+)""\s*:\s*\{\s*""atlasIndex""\s*:\s*(\d+)\s*,\s*""uvRect""\s*:\s*\[\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*,\s*([0-9.\-]+)\s*\][^}]*""texDiv""\s*:\s*\[\s*(\d+)\s*,\s*(\d+)\s*\][^}]*""blendMode""\s*:\s*""([A-Za-z]+)""[^}]*""isFullColor""\s*:\s*(true|false)",
                RegexOptions.Singleline);
            MatchCollection matches = entryRx.Matches(json);
            for (int i = 0; i < matches.Count; i++)
            {
                System.Text.RegularExpressions.Match m = matches[i];
                string id = m.Groups[1].Value;
                ManifestEntry e = new ManifestEntry
                {
                    AtlasIndex = ParseInt(m.Groups[2].Value, 0),
                    UvRect = new Vector4(
                        ParseFloat(m.Groups[3].Value, 0.125f),
                        ParseFloat(m.Groups[4].Value, 0.125f),
                        ParseFloat(m.Groups[5].Value, 0f),
                        ParseFloat(m.Groups[6].Value, 0f)),
                    Cols = Mathf.Max(1, ParseInt(m.Groups[7].Value, 1)),
                    Rows = Mathf.Max(1, ParseInt(m.Groups[8].Value, 1)),
                    IsAdditive = string.Equals(m.Groups[9].Value, "Additive", StringComparison.OrdinalIgnoreCase),
                    IsFullColor = string.Equals(m.Groups[10].Value, "true", StringComparison.OrdinalIgnoreCase)
                };
                manifestEntries[id] = e;
            }
        }

        private static void EnsureRiotMeshesLoaded()
        {
            if (riotMeshesLoaded) return;
            riotMeshesLoaded = true;
            riotMeshes.Clear();

            TextAsset asset = Resources.Load<TextAsset>("VFX/riot_vfx_meshes");
            if (asset == null || asset.bytes == null || asset.bytes.Length < 8)
            {
                return;
            }

            try
            {
                using (MemoryStream ms = new MemoryStream(asset.bytes))
                using (BinaryReader br = new BinaryReader(ms, Encoding.UTF8))
                {
                    byte[] magic = br.ReadBytes(4);
                    if (magic.Length != 4 || magic[0] != 'R' || magic[1] != 'V' || magic[2] != 'M' || magic[3] != '1')
                    {
                        return;
                    }
                    int count = (int)br.ReadUInt32();
                    for (int m = 0; m < count; m++)
                    {
                        int nameLen = br.ReadUInt16();
                        string meshId = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                        int vCount = (int)br.ReadUInt32();
                        int iCount = (int)br.ReadUInt32();
                        Vector3[] verts = new Vector3[vCount];
                        Vector2[] uvs = new Vector2[vCount];
                        Color[] cols = new Color[vCount];
                        for (int v = 0; v < vCount; v++)
                        {
                            float x = br.ReadSingle();
                            float y = br.ReadSingle();
                            float z = br.ReadSingle();
                            float u = br.ReadSingle();
                            float vv = br.ReadSingle();
                            verts[v] = new Vector3(x, y, z);
                            uvs[v] = new Vector2(u, vv);
                            cols[v] = Color.white;
                        }
                        int[] tris = new int[iCount];
                        for (int ii = 0; ii < iCount; ii++)
                        {
                            tris[ii] = br.ReadUInt16();
                        }
                        if (meshId == "yasuo_q1_spear_cone")
                        {
                            BendKatanaSori(verts);
                        }
                        Mesh mesh = new Mesh { name = "RiotScb_" + meshId };
                        mesh.vertices = verts;
                        mesh.uv = uvs;
                        mesh.colors = cols;
                        mesh.triangles = tris;
                        mesh.RecalculateNormals();
                        mesh.RecalculateBounds();
                        mesh.UploadMeshData(false);
                        riotMeshes[meshId] = mesh;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[RiotVfxAtlas] Failed reading riot_vfx_meshes.bytes: " + ex.Message);
            }
        }

        private static float ParseFloat(string s, float def)
        {
            float v;
            return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static int ParseInt(string s, int def)
        {
            int v;
            return int.TryParse(s, out v) ? v : def;
        }

        public static Shader VfxShaderPublic => VfxShader;
        public static Vector4 NoiseUvRectPublic { get { EnsureManifestLoaded(); return noiseUvRect; } }
        public static Texture2D GetAtlasTexturePublic(int atlasIndex) => GetAtlasTexture(atlasIndex);

        public static bool TryGetManifestEntry(
            string slotId,
            out Vector4 uvRect,
            out int atlasIndex,
            out int cols,
            out int rows,
            out bool isAdditive)
        {
            EnsureManifestLoaded();
            ManifestEntry e;
            if (!string.IsNullOrEmpty(slotId) && manifestEntries.TryGetValue(slotId, out e))
            {
                uvRect = e.UvRect;
                atlasIndex = e.AtlasIndex;
                cols = e.Cols;
                rows = e.Rows;
                isAdditive = e.IsAdditive;
                return true;
            }
            uvRect = new Vector4(0.125f, 0.125f, 0f, 0f);
            atlasIndex = 0;
            cols = 1;
            rows = 1;
            isAdditive = false;
            return false;
        }

        public static Mesh GetAuthenticMesh(string meshId)
        {
            EnsureRiotMeshesLoaded();
            if (string.Equals(meshId, "zed_e_ring360", StringComparison.OrdinalIgnoreCase))
            {
                return GetMesh(RiotVfxMeshKind.Ring360Slash);
            }
            if (string.Equals(meshId, "yasuo_q1_spear_cone", StringComparison.OrdinalIgnoreCase))
            {
                return GetMesh(RiotVfxMeshKind.SpearThrustCone);
            }
            if (string.Equals(meshId, "yasuo_q1_blade_sori", StringComparison.OrdinalIgnoreCase))
            {
                return GetMesh(RiotVfxMeshKind.KatanaBladeSori);
            }
            Mesh m;
            if (!string.IsNullOrEmpty(meshId) && riotMeshes.TryGetValue(meshId, out m) && m != null)
            {
                return m;
            }
            return null;
        }

        public static Material GetMaterial(RiotVfxPreset preset)
        {
            Material mat;
            if (presetMaterials.TryGetValue(preset, out mat) && mat != null)
            {
                return mat;
            }
            mat = CreatePresetMaterial(preset);
            presetMaterials[preset] = mat;
            return mat;
        }

        /// <summary>
        /// Độ cong sori của katana: mũi kiếm cong nhẹ về một bên theo đường parabol dọc theo chiều dài thân (đầu gốc đứng yên, mũi lệch tối đa
        /// khoảng 9% chiều dài). Trục dài là trục có độ trải lớn nhất; trục lệch là trục ngang còn lại.
        /// </summary>
        private static void BendKatanaSori(Vector3[] verts)
        {
            if (verts == null || verts.Length == 0)
            {
                return;
            }
            Vector3 min = verts[0];
            Vector3 max = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }
            Vector3 extent = max - min;
            int lengthAxis = 2;
            int bendAxis = 0;
            if (extent.x > extent.z)
            {
                lengthAxis = 0;
                bendAxis = 2;
            }
            float length = Mathf.Max(extent[lengthAxis], 0.0001f);
            for (int i = 0; i < verts.Length; i++)
            {
                float t = Mathf.Clamp01((verts[i][lengthAxis] - min[lengthAxis]) / length);
                Vector3 v = verts[i];
                v[bendAxis] += 0.09f * length * t * t;
                verts[i] = v;
            }
        }

        public static Mesh GetMesh(RiotVfxMeshKind kind)
        {
            Mesh mesh;
            if (cachedMeshes.TryGetValue(kind, out mesh) && mesh != null)
            {
                return mesh;
            }
            mesh = BuildOrLoadMesh(kind);
            cachedMeshes[kind] = mesh;
            return mesh;
        }

        /// <summary>Returns representative AlphaBlend & SoftAdditive materials for 1-frame PSO Warmup.</summary>
        public static void CollectWarmupMaterials(List<Material> target)
        {
            if (target == null) return;
            EnsureManifestLoaded();
            EnsureRiotMeshesLoaded();
            Material alphaMat = GetMaterial(RiotVfxPreset.YasuoWindWallCurtain);
            Material addMat = GetMaterial(RiotVfxPreset.LeeSinKickStarburst);
            if (alphaMat != null) target.Add(alphaMat);
            if (addMat != null) target.Add(addMat);
            RiotVfxPlayer.CollectWarmupMaterials(target);
        }

        private static void BindSlot(Material mat, string slotId, bool forceFullColor, bool? forceAdditive = null, float flipFps = 14f)
        {
            EnsureManifestLoaded();
            ManifestEntry e;
            if (!manifestEntries.TryGetValue(slotId, out e))
            {
                Debug.LogWarning("[RiotVfxAtlas] Manifest slot not found: " + slotId);
                return;
            }
            mat.SetTexture(BaseMapId, GetAtlasTexture(e.AtlasIndex));
            mat.SetVector(TileRectId, e.UvRect);
            mat.SetVector(NoiseRectId, noiseUvRect);
            bool additive = forceAdditive.HasValue ? forceAdditive.Value : e.IsAdditive;
            mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendId, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat(ColorModeId, (forceFullColor || e.IsFullColor) ? 1f : 0f);
            bool isFlip = e.Cols > 1 || e.Rows > 1;
            mat.SetVector(FlipbookParamsId, new Vector4(e.Cols, e.Rows, flipFps, isFlip ? 1f : 0f));
        }

        private static void SetRamp(Material m, Color shadow, Color mid, Color core, Color fresnel)
        {
            m.SetColor(ShadowColorId, shadow);
            m.SetColor(MidColorId, mid);
            m.SetColor(CoreColorId, core);
            m.SetColor(FresnelColorId, fresnel);
        }

        private static Material CreatePresetMaterial(RiotVfxPreset preset)
        {
            Shader sh = VfxShader;
            if (sh == null)
            {
                return PixelQuads.SpriteMaterial;
            }
            EnsureManifestLoaded();

            Material mat = new Material(sh);
            mat.name = "RiotVfx_" + preset;
            mat.SetTexture(BaseMapId, AtlasTexture);
            mat.SetVector(NoiseRectId, noiseUvRect);
            mat.SetVector(NoiseScrollId, new Vector4(1.1f, 1.1f, 0.22f, -0.52f));
            mat.SetVector(ScrollParamsId, new Vector4(1f, 1f, 0f, 0f));
            mat.SetVector(FlipbookParamsId, new Vector4(1f, 1f, 12f, 0f));
            mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat(CullModeId, (float)CullMode.Off);
            mat.SetFloat(UseScrollWrapId, 0f);
            mat.SetFloat(DistortStrengthId, 0.014f);
            mat.SetFloat(ErosionId, 0.05f);
            mat.SetFloat(ErosionSoftnessId, 0.14f);
            mat.SetFloat(NoiseStrengthId, 0.12f);
            mat.SetFloat(FresnelPowerId, 2.8f);
            mat.SetFloat(FresnelStrengthId, 0.18f);
            mat.SetFloat(CenterAlphaScaleId, 1.0f);
            mat.SetFloat(ColorModeId, 0f);
            mat.SetFloat(AlphaId, 0.90f);
            mat.SetFloat(IntensityId, 1.08f);

            switch (preset)
            {
                // ================= YASUO =================
                case RiotVfxPreset.YasuoSlash:
                    BindSlot(mat, "yasuo_aa_slash_1", false, true);
                    SetRamp(mat, new Color(0.24f, 0.36f, 0.44f, 1f), new Color(0.74f, 0.88f, 0.94f, 1f), new Color(0.96f, 0.99f, 1f, 1f), new Color(0.78f, 0.92f, 0.98f, 1f));
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.12f);
                    break;

                case RiotVfxPreset.YasuoSlash2:
                    BindSlot(mat, "yasuo_aa_slash_2", false, false);
                    SetRamp(mat, new Color(0.18f, 0.28f, 0.36f, 1f), new Color(0.68f, 0.84f, 0.92f, 1f), new Color(0.96f, 0.99f, 1f, 1f), new Color(0.74f, 0.90f, 0.96f, 1f));
                    mat.SetFloat(AlphaId, 0.90f);
                    break;

                case RiotVfxPreset.YasuoCritSlash:
                    BindSlot(mat, "yasuo_crit_flare", false, true);
                    SetRamp(mat, new Color(0.30f, 0.50f, 0.62f, 1f), new Color(0.72f, 0.92f, 1.00f, 1f), new Color(1f, 1f, 1f, 1f), new Color(0.84f, 0.96f, 1f, 1f));
                    mat.SetFloat(AlphaId, 0.82f);
                    mat.SetFloat(IntensityId, 1.24f);
                    break;

                case RiotVfxPreset.YasuoThrustSpear:
                    BindSlot(mat, "yasuo_q1_thrust", false, true);
                    SetRamp(mat, new Color(0.26f, 0.40f, 0.48f, 1f), new Color(0.76f, 0.90f, 0.96f, 1f), new Color(0.98f, 1f, 1f, 1f), new Color(0.78f, 0.92f, 0.98f, 1f));
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.15f);
                    break;

                case RiotVfxPreset.YasuoTornadoOuter:
                    // Authentic Yasuo_base_Q_tonado_wind_cas.tex wrapped around upright +Y funnel!
                    BindSlot(mat, "yasuo_q3_tornado_body", false, false);
                    SetRamp(mat,
                        new Color(0.26f, 0.34f, 0.38f, 1f),
                        new Color(0.72f, 0.85f, 0.89f, 1f), // calm desaturated silver-jade mist
                        new Color(0.95f, 0.98f, 1.00f, 1f),
                        new Color(0.78f, 0.91f, 0.95f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.4f, 1.0f, 1.2f, -1.5f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.035f);
                    mat.SetFloat(ErosionId, 0.06f);
                    mat.SetFloat(ErosionSoftnessId, 0.20f);
                    mat.SetFloat(FresnelPowerId, 2.2f);
                    mat.SetFloat(FresnelStrengthId, 0.48f);
                    mat.SetFloat(AlphaId, 0.86f);
                    mat.SetFloat(IntensityId, 1.08f);
                    break;

                case RiotVfxPreset.YasuoTornadoInner:
                    BindSlot(mat, "yasuo_q3_tornado_swirl", false, false);
                    SetRamp(mat,
                        new Color(0.32f, 0.40f, 0.44f, 1f),
                        new Color(0.78f, 0.89f, 0.93f, 1f),
                        new Color(0.96f, 0.99f, 1.00f, 1f),
                        new Color(0.84f, 0.94f, 0.98f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.2f, 1.0f, -1.4f, -1.9f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.03f);
                    mat.SetFloat(AlphaId, 0.72f);
                    break;

                case RiotVfxPreset.YasuoTornadoDustTrail:
                    // Authentic Yasuo_Q_smoke.tex (2x2 Flipbook!) earthy grey dust swirling under Q3
                    BindSlot(mat, "yasuo_q3_dust", false, false, 10f);
                    SetRamp(mat,
                        new Color(0.14f, 0.12f, 0.11f, 1f),
                        new Color(0.36f, 0.33f, 0.29f, 1f),
                        new Color(0.58f, 0.54f, 0.48f, 1f),
                        new Color(0.38f, 0.35f, 0.30f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.025f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.24f);
                    mat.SetFloat(FresnelStrengthId, 0.0f);
                    mat.SetFloat(AlphaId, 0.72f);
                    mat.SetFloat(IntensityId, 0.94f);
                    break;

                case RiotVfxPreset.YasuoWindWallCurtain:
                    // Authentic Yasuo_W_windwall_main.tex rising vertically on upright +Y wall!
                    BindSlot(mat, "yasuo_w_wall_veil", false, false);
                    SetRamp(mat,
                        new Color(0.42f, 0.54f, 0.60f, 1f),
                        new Color(0.82f, 0.90f, 0.94f, 1f),
                        new Color(0.97f, 0.99f, 1.00f, 1f),
                        new Color(0.76f, 0.91f, 0.95f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.4f, 1.0f, 0.16f, -0.95f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.025f);
                    mat.SetFloat(ErosionId, 0.06f);
                    mat.SetFloat(ErosionSoftnessId, 0.22f);
                    mat.SetFloat(FresnelPowerId, 2.4f);
                    mat.SetFloat(FresnelStrengthId, 0.38f);
                    mat.SetFloat(AlphaId, 0.76f);
                    mat.SetFloat(IntensityId, 1.06f);
                    break;

                case RiotVfxPreset.YasuoWindWallCurtain2:
                    BindSlot(mat, "yasuo_w_wall_veil_2", false, true);
                    SetRamp(mat,
                        new Color(0.34f, 0.60f, 0.68f, 1f),
                        new Color(0.74f, 0.89f, 0.94f, 1f),
                        new Color(0.96f, 0.99f, 1.00f, 1f),
                        new Color(0.70f, 0.92f, 0.96f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.8f, 1.0f, -0.22f, -1.25f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.028f);
                    mat.SetFloat(AlphaId, 0.44f);
                    mat.SetFloat(IntensityId, 1.05f);
                    break;

                case RiotVfxPreset.YasuoWindWallBaseCurve:
                    // Authentic Yasuo_base_W_windwall_indicator.tex glowing pale-jade base curve (#6ECBD8)
                    BindSlot(mat, "yasuo_w_wall_base", true, true);
                    SetRamp(mat, new Color(0.22f, 0.64f, 0.72f, 1f), new Color(0.43f, 0.80f, 0.85f, 1f), new Color(0.84f, 0.97f, 1.00f, 1f), new Color(0.43f, 0.80f, 0.85f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.94f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.YasuoWindWallGroundShadow:
                    BindSlot(mat, "yasuo_w_wall_ground", true, false);
                    SetRamp(mat, new Color(0.16f, 0.14f, 0.12f, 1f), new Color(0.32f, 0.28f, 0.24f, 1f), new Color(0.70f, 0.66f, 0.60f, 1f), Color.black);
                    mat.SetFloat(DistortStrengthId, 0.005f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.68f);
                    mat.SetFloat(IntensityId, 0.92f);
                    break;

                case RiotVfxPreset.YasuoEqRing360:
                    // Authentic Yasuo_wind_blow_01.tex wrapped cleanly around 360 strip ring
                    BindSlot(mat, "yasuo_eq_ring", false, false);
                    SetRamp(mat,
                        new Color(0.14f, 0.20f, 0.24f, 1f),
                        new Color(0.70f, 0.86f, 0.92f, 1f),
                        new Color(0.97f, 0.99f, 1.00f, 1f),
                        new Color(0.80f, 0.94f, 0.98f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(2.0f, 1.0f, 1.4f, 0f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.012f);
                    mat.SetFloat(ErosionId, 0.10f);
                    mat.SetFloat(ErosionSoftnessId, 0.14f);
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.14f);
                    break;

                case RiotVfxPreset.YasuoGroundWindRing:
                    // Authentic Yasuo_base_E_timer_ring.tex crisp silver-jade E cooldown arc
                    BindSlot(mat, "yasuo_e_cooldown_ring", false, true);
                    SetRamp(mat, new Color(0.28f, 0.56f, 0.66f, 1f), new Color(0.70f, 0.90f, 0.96f, 1f), new Color(0.95f, 0.99f, 1f, 1f), new Color(0.75f, 0.94f, 0.98f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.14f);
                    break;

                case RiotVfxPreset.YasuoQ3AuraRibbon:
                    BindSlot(mat, "yasuo_eq_ring", false, true);
                    SetRamp(mat, new Color(0.32f, 0.66f, 0.78f, 1f), new Color(0.76f, 0.94f, 0.99f, 1f), new Color(0.95f, 0.99f, 1f, 1f), new Color(0.78f, 0.94f, 0.99f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.0f, 1.0f, 0.95f, 0f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(AlphaId, 0.48f);
                    mat.SetFloat(IntensityId, 1.12f);
                    break;

                case RiotVfxPreset.YasuoRSlash:
                    BindSlot(mat, "yasuo_r_slash", false, true);
                    SetRamp(mat, new Color(0.24f, 0.44f, 0.54f, 1f), new Color(0.74f, 0.92f, 0.98f, 1f), new Color(1f, 1f, 1f, 1f), new Color(0.84f, 0.96f, 1f, 1f));
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.YasuoRGroundCrack:
                    BindSlot(mat, "yasuo_r_ground_crack", false, false);
                    SetRamp(mat, new Color(0.14f, 0.11f, 0.09f, 1f), new Color(0.32f, 0.26f, 0.20f, 1f), new Color(0.68f, 0.78f, 0.84f, 1f), Color.black);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.84f);
                    break;

                // ================= LEE SIN (ASU) =================
                case RiotVfxPreset.LeeSinSonicCore:
                    // Authentic Base_Leesin_Q_Mis_Orb_02.tex tinted strictly crisp Lee Sin jade-cyan (#5AE0D2 -> #E8FFFF, never yellow!)
                    BindSlot(mat, "leesin_q1_orb", false, true);
                    SetRamp(mat,
                        new Color(0.06f, 0.46f, 0.56f, 1f),
                        new Color(0.28f, 0.88f, 0.86f, 1f), // #47E0DB crisp jade
                        new Color(0.88f, 1.00f, 1.00f, 1f),
                        new Color(0.35f, 0.94f, 0.90f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.008f);
                    mat.SetFloat(FresnelStrengthId, 0.25f);
                    mat.SetFloat(AlphaId, 0.94f);
                    mat.SetFloat(IntensityId, 1.16f);
                    break;

                case RiotVfxPreset.LeeSinSonicTail:
                    // Authentic Base_Leesin_Q_Mis_Trail.tex smooth jade-cyan energy ribbon
                    BindSlot(mat, "leesin_q1_trail", false, true);
                    SetRamp(mat,
                        new Color(0.06f, 0.42f, 0.54f, 1f),
                        new Color(0.26f, 0.86f, 0.84f, 1f),
                        new Color(0.84f, 1.00f, 0.98f, 1f),
                        new Color(0.35f, 0.92f, 0.90f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.0f, 1.0f, -1.8f, 0f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.012f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.14f);
                    break;

                case RiotVfxPreset.LeeSinSonicGroundRing:
                    // Authentic LeeSin_Base_Q_Ring_02.tex thin precision jade ground ring (never thick white!)
                    BindSlot(mat, "leesin_q1_ring", false, false);
                    SetRamp(mat,
                        new Color(0.08f, 0.48f, 0.52f, 1f),
                        new Color(0.32f, 0.88f, 0.82f, 1f),
                        new Color(0.82f, 0.98f, 0.96f, 1f),
                        new Color(0.35f, 0.92f, 0.88f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(ErosionId, 0.16f);
                    mat.SetFloat(ErosionSoftnessId, 0.14f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.84f);
                    mat.SetFloat(IntensityId, 1.10f);
                    break;

                case RiotVfxPreset.LeeSinSpiritCrest:
                    // Authentic base_leesin_q_mark_01.tex crisp compact jade spirit eye mark (AlphaBlend + vivid jade ramp!)
                    BindSlot(mat, "leesin_q1_mark", false, false);
                    SetRamp(mat,
                        new Color(0.06f, 0.44f, 0.48f, 1f),
                        new Color(0.26f, 0.88f, 0.82f, 1f),
                        new Color(0.82f, 1.00f, 0.96f, 1f),
                        new Color(0.40f, 0.95f, 0.90f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.003f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.10f);
                    mat.SetFloat(FresnelStrengthId, 0.08f);
                    mat.SetFloat(AlphaId, 0.96f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.LeeSinQ2Dash:
                    BindSlot(mat, "leesin_q2_dash", false, true);
                    SetRamp(mat, new Color(0.16f, 0.58f, 0.64f, 1f), new Color(0.42f, 0.90f, 0.88f, 1f), new Color(0.96f, 1f, 0.98f, 1f), new Color(0.50f, 0.95f, 0.92f, 1f));
                    mat.SetFloat(AlphaId, 0.82f);
                    break;

                case RiotVfxPreset.LeeSinShieldDome:
                    // Authentic LeeSin_Base_W_Shield_1.tex: glass-clear center (CenterAlphaScale=0.06 -> 100% Lee Sin visible!)
                    // + crisp thin jade Fresnel rim (#5AE0D2) + delicate warm gold energy sheen!
                    BindSlot(mat, "leesin_w1_shield", false, false);
                    SetRamp(mat,
                        new Color(0.16f, 0.66f, 0.64f, 1f),
                        new Color(0.35f, 0.88f, 0.82f, 1f), // #5AE0D2
                        new Color(1.00f, 0.92f, 0.66f, 1f),
                        new Color(0.35f, 0.88f, 0.82f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.0f, 1.0f, 0.25f, -0.15f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.012f);
                    mat.SetFloat(ErosionId, 0.04f);
                    mat.SetFloat(ErosionSoftnessId, 0.16f);
                    mat.SetFloat(FresnelPowerId, 3.8f);
                    mat.SetFloat(FresnelStrengthId, 1.65f);
                    mat.SetFloat(CenterAlphaScaleId, 0.06f);
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.15f);
                    break;

                case RiotVfxPreset.LeeSinW2FootRing:
                    BindSlot(mat, "leesin_w2_ring", false, true);
                    SetRamp(mat, new Color(0.58f, 0.28f, 0.06f, 1f), new Color(1.00f, 0.62f, 0.18f, 1f), new Color(1.00f, 0.92f, 0.62f, 1f), new Color(1f, 0.72f, 0.28f, 1f));
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.88f);
                    break;

                case RiotVfxPreset.LeeSinTempestCracks:
                    // Authentic Base_Leesin_E_MagicDragon_Highlights.tex: true Lee Sin ASU polygonal dragon-fissure ground cracks!
                    // Blends cleanly into Map11 earth (zero solid brown disc, zero black spiderweb!)
                    BindSlot(mat, "leesin_e1_dragon_glow", false, false);
                    SetRamp(mat,
                        new Color(0.16f, 0.11f, 0.08f, 1f), // natural dark rift soil rim
                        new Color(0.96f, 0.54f, 0.14f, 1f), // glowing molten amber fissure (#F58A24)
                        new Color(1.00f, 0.88f, 0.52f, 1f), // crisp golden inner crack (#FFE085)
                        new Color(0.96f, 0.58f, 0.18f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(ErosionId, 0.04f);
                    mat.SetFloat(ErosionSoftnessId, 0.12f);
                    mat.SetFloat(NoiseStrengthId, 0.06f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.95f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.LeeSinTempestDragonGlow:
                    // Subtle warm shockring accent expanding around Lee Sin E1 ground cracks
                    BindSlot(mat, "leesin_e1_shockring", false, true);
                    SetRamp(mat,
                        new Color(0.55f, 0.24f, 0.04f, 1f),
                        new Color(1.00f, 0.62f, 0.17f, 1f),
                        new Color(1.00f, 0.90f, 0.58f, 1f),
                        new Color(1.00f, 0.72f, 0.25f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.008f);
                    mat.SetFloat(ErosionId, 0.14f);
                    mat.SetFloat(ErosionSoftnessId, 0.16f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.56f);
                    mat.SetFloat(IntensityId, 1.06f);
                    break;

                case RiotVfxPreset.LeeSinTempestDustWave:
                    // Authentic Sion_Skin05_Sl_Dust_01.tex (2x2 Flipbook!) earthy ground dust shockwave
                    BindSlot(mat, "leesin_e1_dust", false, false, 10f);
                    SetRamp(mat,
                        new Color(0.24f, 0.19f, 0.14f, 1f),
                        new Color(0.54f, 0.45f, 0.34f, 1f),
                        new Color(0.76f, 0.67f, 0.54f, 1f),
                        new Color(0.54f, 0.45f, 0.34f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.02f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.24f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.62f);
                    mat.SetFloat(IntensityId, 0.96f);
                    break;

                case RiotVfxPreset.LeeSinCrippleBeam:
                    BindSlot(mat, "leesin_e2_cripple", false, true);
                    SetRamp(mat, new Color(0.60f, 0.28f, 0.06f, 1f), new Color(1.00f, 0.62f, 0.18f, 1f), new Color(1.00f, 0.92f, 0.62f, 1f), new Color(1f, 0.76f, 0.34f, 1f));
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.16f);
                    break;

                case RiotVfxPreset.LeeSinCrippleRing:
                    BindSlot(mat, "leesin_w2_ring", false, true);
                    SetRamp(mat, new Color(0.55f, 0.25f, 0.06f, 1f), new Color(1.00f, 0.60f, 0.18f, 1f), new Color(1.00f, 0.88f, 0.54f, 1f), new Color(1f, 0.70f, 0.25f, 1f));
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.86f);
                    break;

                case RiotVfxPreset.LeeSinKickArc:
                    // Authentic Leesin_Base_R_Kick_Trail.tex fiery martial kick ribbon
                    BindSlot(mat, "leesin_r_kick_arc", true, true);
                    SetRamp(mat, new Color(0.75f, 0.26f, 0.04f, 1f), new Color(1.00f, 0.56f, 0.14f, 1f), new Color(1.00f, 0.88f, 0.52f, 1f), new Color(1.00f, 0.64f, 0.20f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.015f);
                    mat.SetFloat(AlphaId, 0.92f);
                    mat.SetFloat(IntensityId, 1.24f);
                    break;

                case RiotVfxPreset.LeeSinKickStarburst:
                    // Authentic LeeSin_Base_E_Impact_Flash.tex crisp golden-orange impact flash
                    BindSlot(mat, "leesin_r_impact", true, true);
                    SetRamp(mat, new Color(0.88f, 0.36f, 0.06f, 1f), new Color(1.00f, 0.58f, 0.14f, 1f), new Color(1.00f, 0.90f, 0.52f, 1f), new Color(1.00f, 0.78f, 0.32f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.008f);
                    mat.SetFloat(FresnelStrengthId, 0.15f);
                    mat.SetFloat(AlphaId, 0.95f);
                    mat.SetFloat(IntensityId, 1.28f);
                    break;

                case RiotVfxPreset.LeeSinKickShockCone:
                    // Authentic Leesin_Base_R_Hit_Bolts.tex (4x1 Flipbook!) knockback bolts
                    BindSlot(mat, "leesin_r_bolts", true, true, 16f);
                    SetRamp(mat, new Color(0.70f, 0.30f, 0.06f, 1f), new Color(1.00f, 0.62f, 0.18f, 1f), new Color(1.00f, 0.92f, 0.62f, 1f), new Color(1.00f, 0.74f, 0.30f, 1f));
                    mat.SetFloat(AlphaId, 0.84f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                // ================= ZED =================
                case RiotVfxPreset.ZedShurikenBlade:
                    // Authentic zed_shuriken_tx.tex mapped onto Riot's authentic Zed_Shuriken.scb 3D mesh!
                    BindSlot(mat, "zed_q_shuriken", true, false);
                    SetRamp(mat, new Color(0.08f, 0.06f, 0.10f, 1f), new Color(0.88f, 0.22f, 0.28f, 1f), new Color(1.00f, 0.92f, 0.92f, 1f), new Color(1.00f, 0.30f, 0.38f, 1f));
                    mat.SetFloat(DistortStrengthId, 0f);
                    mat.SetFloat(ErosionId, 0.02f);
                    mat.SetFloat(ErosionSoftnessId, 0.05f);
                    mat.SetFloat(NoiseStrengthId, 0f);
                    mat.SetFloat(FresnelPowerId, 2.5f);
                    mat.SetFloat(FresnelStrengthId, 0.45f);
                    mat.SetFloat(AlphaId, 1.0f);
                    mat.SetFloat(IntensityId, 1.22f);
                    break;

                case RiotVfxPreset.ZedShurikenTrail:
                    // Authentic darksov_forcetrail.tex sleek flowing crimson-black energy ribbon (no hard triangle!)
                    BindSlot(mat, "zed_q_trail", false, false);
                    SetRamp(mat,
                        new Color(0.05f, 0.03f, 0.07f, 1f),
                        new Color(0.76f, 0.09f, 0.18f, 1f),
                        new Color(1.00f, 0.36f, 0.42f, 1f),
                        new Color(0.88f, 0.14f, 0.24f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(1.0f, 1.0f, -1.6f, 0f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.014f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.18f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.16f);
                    break;

                case RiotVfxPreset.ZedShadowSmoke:
                case RiotVfxPreset.ZedShadowBodyWisp:
                    // Authentic zed_shadowwisps.tex (4x4 Flipbook!) rising ink-black shadow smoke
                    BindSlot(mat, "zed_w_shadow_smoke", false, false, 14f);
                    SetRamp(mat,
                        new Color(0.03f, 0.02f, 0.05f, 1f),
                        new Color(0.14f, 0.07f, 0.18f, 1f),
                        new Color(0.55f, 0.12f, 0.22f, 1f),
                        new Color(0.32f, 0.08f, 0.18f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.022f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.22f);
                    mat.SetFloat(FresnelStrengthId, 0.15f);
                    mat.SetFloat(AlphaId, 0.80f);
                    mat.SetFloat(IntensityId, 0.98f);
                    break;

                case RiotVfxPreset.ZedShadowFootRing:
                    // Authentic LeeSin_Base_Q_Ring_02 / zed_w_groundshadow crisp thin crimson foot ring
                    BindSlot(mat, "leesin_q1_ring", false, false);
                    SetRamp(mat,
                        new Color(0.08f, 0.02f, 0.04f, 1f),
                        new Color(0.72f, 0.08f, 0.16f, 1f),
                        new Color(1.00f, 0.34f, 0.42f, 1f),
                        new Color(0.90f, 0.16f, 0.24f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.14f);
                    break;

                case RiotVfxPreset.ZedSlash360:
                    // Authentic zed_e_slash.tex wrapped seamlessly around ultra-thin 360 blade ring!
                    BindSlot(mat, "zed_e_slash", true, false);
                    SetRamp(mat,
                        new Color(0.05f, 0.03f, 0.07f, 1f),
                        new Color(0.78f, 0.10f, 0.18f, 1f),
                        new Color(1.00f, 0.88f, 0.90f, 1f),
                        new Color(1.00f, 0.28f, 0.36f, 1f));
                    mat.SetVector(ScrollParamsId, new Vector4(2.0f, 1.0f, -1.6f, 0f));
                    mat.SetFloat(UseScrollWrapId, 1f);
                    mat.SetFloat(DistortStrengthId, 0.010f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.12f);
                    mat.SetFloat(AlphaId, 0.92f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.ZedDeathMarkX:
                case RiotVfxPreset.ZedDeathMarkExecute:
                    // Authentic Zed_Base_R_PreImpactMarker.tex crossed +45/-45 deg on DeathMarkX mesh -> crisp crimson X!
                    BindSlot(mat, "zed_r_mark_x", false, false);
                    SetRamp(mat,
                        new Color(0.38f, 0.02f, 0.06f, 1f),
                        new Color(0.94f, 0.12f, 0.20f, 1f),
                        new Color(1.00f, 0.68f, 0.72f, 1f),
                        new Color(1.00f, 0.22f, 0.30f, 1f));
                    mat.SetFloat(DistortStrengthId, 0.004f);
                    mat.SetFloat(ErosionId, 0.08f);
                    mat.SetFloat(ErosionSoftnessId, 0.10f);
                    mat.SetFloat(FresnelStrengthId, 0.15f);
                    mat.SetFloat(AlphaId, 0.96f);
                    mat.SetFloat(IntensityId, preset == RiotVfxPreset.ZedDeathMarkExecute ? 1.32f : 1.20f);
                    break;

                case RiotVfxPreset.ZedDetonationBurst:
                    BindSlot(mat, "zed_r_detonation", false, true);
                    SetRamp(mat, new Color(0.36f, 0.03f, 0.08f, 1f), new Color(0.92f, 0.14f, 0.22f, 1f), new Color(1.00f, 0.86f, 0.88f, 1f), new Color(1f, 0.28f, 0.36f, 1f));
                    mat.SetFloat(AlphaId, 0.94f);
                    mat.SetFloat(IntensityId, 1.30f);
                    break;

                case RiotVfxPreset.ZedAASlash:
                    BindSlot(mat, "zed_aa_slash", false, true);
                    SetRamp(mat, new Color(0.14f, 0.04f, 0.08f, 1f), new Color(0.84f, 0.14f, 0.22f, 1f), new Color(1.00f, 0.78f, 0.82f, 1f), new Color(0.95f, 0.22f, 0.30f, 1f));
                    mat.SetFloat(AlphaId, 0.86f);
                    mat.SetFloat(IntensityId, 1.15f);
                    break;

                // ================= SUMMONERS, TURRET & MINIONS =================
                case RiotVfxPreset.SummonerFlash:
                    BindSlot(mat, "summoner_flash", false, true);
                    SetRamp(mat, new Color(0.85f, 0.62f, 0.12f, 1f), new Color(1.00f, 0.88f, 0.36f, 1f), new Color(1.00f, 0.99f, 0.86f, 1f), new Color(1f, 0.92f, 0.50f, 1f));
                    mat.SetFloat(AlphaId, 0.94f);
                    mat.SetFloat(IntensityId, 1.26f);
                    break;

                case RiotVfxPreset.SummonerIgnite:
                    // Authentic Firealpha.tex (4x4 Flipbook!) flickering ignite flames
                    BindSlot(mat, "summoner_ignite", true, true, 16f);
                    SetRamp(mat, new Color(0.80f, 0.18f, 0.02f, 1f), new Color(1.00f, 0.50f, 0.08f, 1f), new Color(1.00f, 0.90f, 0.45f, 1f), new Color(1f, 0.62f, 0.14f, 1f));
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.22f);
                    break;

                case RiotVfxPreset.SummonerHeal:
                    BindSlot(mat, "summoner_heal", false, true);
                    SetRamp(mat, new Color(0.12f, 0.62f, 0.28f, 1f), new Color(0.32f, 0.95f, 0.48f, 1f), new Color(0.86f, 1.00f, 0.88f, 1f), new Color(0.45f, 0.98f, 0.58f, 1f));
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.SummonerRecall:
                    BindSlot(mat, "summoner_recall", false, true);
                    SetRamp(mat, new Color(0.10f, 0.42f, 0.88f, 1f), new Color(0.32f, 0.78f, 1.00f, 1f), new Color(0.86f, 0.96f, 1.00f, 1f), new Color(0.45f, 0.86f, 1.00f, 1f));
                    mat.SetFloat(FresnelStrengthId, 0f);
                    mat.SetFloat(AlphaId, 0.88f);
                    mat.SetFloat(IntensityId, 1.16f);
                    break;

                case RiotVfxPreset.TurretShot:
                    BindSlot(mat, "turret_shot", true, true);
                    SetRamp(mat, new Color(0.25f, 0.58f, 1.00f, 1f), new Color(0.55f, 0.85f, 1.00f, 1f), new Color(1.00f, 0.98f, 0.92f, 1f), new Color(0.65f, 0.90f, 1.00f, 1f));
                    mat.SetFloat(AlphaId, 0.94f);
                    mat.SetFloat(IntensityId, 1.24f);
                    break;

                case RiotVfxPreset.TurretImpact:
                    BindSlot(mat, "turret_impact", false, true);
                    SetRamp(mat, new Color(0.85f, 0.34f, 0.12f, 1f), new Color(1.00f, 0.66f, 0.24f, 1f), new Color(1.00f, 0.94f, 0.72f, 1f), new Color(1f, 0.78f, 0.40f, 1f));
                    mat.SetFloat(AlphaId, 0.92f);
                    mat.SetFloat(IntensityId, 1.22f);
                    break;

                case RiotVfxPreset.MinionRangedBolt:
                    BindSlot(mat, "minion_ranged_bolt", true, true);
                    SetRamp(mat, new Color(0.24f, 0.55f, 0.95f, 1f), new Color(0.55f, 0.85f, 1.00f, 1f), new Color(0.95f, 0.98f, 1.00f, 1f), new Color(0.60f, 0.88f, 1f, 1f));
                    mat.SetFloat(AlphaId, 0.90f);
                    mat.SetFloat(IntensityId, 1.18f);
                    break;

                case RiotVfxPreset.MinionSiegeShot:
                    BindSlot(mat, "minion_siege_shot", true, true, 16f);
                    SetRamp(mat, new Color(0.82f, 0.32f, 0.08f, 1f), new Color(1.00f, 0.64f, 0.22f, 1f), new Color(1.00f, 0.92f, 0.68f, 1f), new Color(1f, 0.74f, 0.32f, 1f));
                    mat.SetFloat(AlphaId, 0.92f);
                    mat.SetFloat(IntensityId, 1.20f);
                    break;
            }

            return mat;
        }

        // =========================================================================
        // 2. STATICALLY CACHED 3D VFX MESHES (AUTHENTIC RIOT .SCB + UPRIGHT +Y PROFILES)
        // =========================================================================

        private static Mesh BuildOrLoadMesh(RiotVfxMeshKind kind)
        {
            EnsureRiotMeshesLoaded();
            Mesh riotMesh;
            switch (kind)
            {
                case RiotVfxMeshKind.Shuriken3Blade:
                    // Use Riot's authentic Zed_Shuriken.scb 3D mesh (492 tris, UV-mapped to zed_shuriken_tx.tex)!
                    if (riotMeshes.TryGetValue("zed_shuriken", out riotMesh) && riotMesh != null)
                    {
                        return riotMesh;
                    }
                    return BuildShurikenFallbackMesh();

                case RiotVfxMeshKind.CurvedWindWall: return BuildCurvedWindWallMesh();
                case RiotVfxMeshKind.WindWallBaseCurve: return BuildWindWallBaseCurveMesh();
                // Tall slender upright +Y Yasuo Q3 tornado funnel (height 4.0m, base r=0.32m, top r=0.92m)
                case RiotVfxMeshKind.TornadoOuterFunnel: return BuildTornadoFunnelMesh(16, 5, 0.32f, 0.92f, 4.00f, 0.16f, 1.0f);
                case RiotVfxMeshKind.TornadoInnerCore: return BuildTornadoFunnelMesh(12, 4, 0.16f, 0.52f, 3.70f, 0.10f, -1.0f);
                case RiotVfxMeshKind.CrescentSlash: return BuildCrescentSlashMesh(18, 0.58f, 1.0f, 165f);
                // Strip-UV 360 ring so authentic Riot strip slash textures (zed_e_slash, Yasuo_wind_blow_01) wrap razor-cleanly!
                case RiotVfxMeshKind.Ring360Slash: return BuildRing360StripMesh(32, 0.52f, 1.0f, 0.10f);
                case RiotVfxMeshKind.SpearThrustCone: return BuildSpearThrustConeMesh(10, 1.0f, 0.22f);
                case RiotVfxMeshKind.KatanaBladeSori: return BuildKatanaBladeSoriMesh();
                case RiotVfxMeshKind.GroundDecalDisc: return BuildGroundDiscMesh(20);
                case RiotVfxMeshKind.EnergyShieldDome: return BuildDomeMesh(16, 8);
                case RiotVfxMeshKind.DeathMarkX: return BuildDeathMarkXMesh();
                case RiotVfxMeshKind.WindAuraRibbon: return BuildWindAuraRibbonMesh();
                case RiotVfxMeshKind.GroundDustStrip: return BuildGroundDustStripMesh();
                case RiotVfxMeshKind.ShadowBodyWisp: return BuildShadowBodyWispMesh();
                case RiotVfxMeshKind.StarburstCross: return BuildDeathMarkXMesh();
                case RiotVfxMeshKind.TrailRibbon: return BuildTrailRibbonMesh();
                case RiotVfxMeshKind.CameraQuad: return BuildCameraQuadMesh();
                default: return BuildGroundDiscMesh(16);
            }
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Upright +Y Curved Wind Wall vertical misty veil: width X [-1..+1], arched +Z, vertical height Y [0..1].</summary>
        private static Mesh BuildCurvedWindWallMesh()
        {
            const int segs = 18;
            const int rows = 4;
            int vCount = (segs + 1) * (rows + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[segs * rows * 6];

            float[] yFrac = { 0.00f, 0.14f, 0.52f, 0.84f, 1.00f };
            float[] yAlpha = { 0.12f, 0.95f, 1.00f, 0.62f, 0.00f };

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float s = u * 2f - 1f;
                float arch = (1f - s * s) * 0.28f;
                float heightProfile = 0.84f + 0.16f * Mathf.Cos(s * Mathf.PI * 0.5f);
                float endFade = SmoothStep(1.0f, 0.72f, Mathf.Abs(s));

                for (int r = 0; r <= rows; r++)
                {
                    int idx = i * (rows + 1) + r;
                    float y = yFrac[r] * heightProfile;
                    verts[idx] = new Vector3(s, y, arch);
                    uvs[idx] = new Vector2(u, yFrac[r]);
                    cols[idx] = new Color(1f, 1f, 1f, endFade * yAlpha[r]);
                }
            }

            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                for (int r = 0; r < rows; r++)
                {
                    int a = i * (rows + 1) + r;
                    int b = (i + 1) * (rows + 1) + r;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "VfxCurvedWindWall" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildWindWallBaseCurveMesh()
        {
            const int segs = 18;
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            Color[] cols = new Color[(segs + 1) * 2];
            int[] tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float s = u * 2f - 1f;
                float arch = (1f - s * s) * 0.28f;
                float endFade = SmoothStep(1.0f, 0.80f, Mathf.Abs(s));

                verts[i * 2 + 0] = new Vector3(s, 0.06f, arch - 0.10f);
                verts[i * 2 + 1] = new Vector3(s, 0.06f, arch + 0.10f);
                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                cols[i * 2 + 0] = new Color(1f, 1f, 1f, endFade);
                cols[i * 2 + 1] = new Color(1f, 1f, 1f, endFade);

                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }

            Mesh mesh = new Mesh { name = "VfxWindWallBaseCurve" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Strictly upright +Y tall slender tornado funnel (bottom grounded at Y=0.05, rises vertically along +Y).</summary>
        private static Mesh BuildTornadoFunnelMesh(int radialSegs, int heightSegs, float baseR, float topR, float height, float swayAmp, float twistDir)
        {
            int vCount = (radialSegs + 1) * (heightSegs + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[radialSegs * heightSegs * 6];

            for (int h = 0; h <= heightSegs; h++)
            {
                float vf = h / (float)heightSegs;
                float radius = Mathf.Lerp(baseR, topR, Mathf.Pow(vf, 1.15f));
                float y = 0.05f + vf * height;
                float twist = vf * 1.35f * twistDir;
                float swayX = Mathf.Sin(vf * Mathf.PI * 1.1f) * swayAmp * twistDir;
                float swayZ = Mathf.Sin(vf * Mathf.PI * 2.0f) * swayAmp * 0.4f;
                float alpha = vf < 0.14f ? Mathf.Lerp(0.18f, 0.96f, vf / 0.14f)
                    : (vf > 0.72f ? Mathf.Lerp(0.96f, 0.02f, (vf - 0.72f) / 0.28f) : 0.96f);

                for (int i = 0; i <= radialSegs; i++)
                {
                    float uf = i / (float)radialSegs;
                    float ang = uf * Mathf.PI * 2f + twist;
                    int idx = h * (radialSegs + 1) + i;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radius + swayX, y, Mathf.Sin(ang) * radius + swayZ);
                    uvs[idx] = new Vector2(uf, vf);
                    cols[idx] = new Color(1f, 1f, 1f, alpha);
                }
            }

            int ti = 0;
            for (int h = 0; h < heightSegs; h++)
            {
                for (int i = 0; i < radialSegs; i++)
                {
                    int a = h * (radialSegs + 1) + i;
                    int b = (h + 1) * (radialSegs + 1) + i;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = twistDir > 0 ? "VfxTornadoOuter" : "VfxTornadoInner" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCrescentSlashMesh(int segs, float innerR, float outerR, float sweepDeg)
        {
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            Color[] cols = new Color[(segs + 1) * 2];
            int[] tris = new int[segs * 6];
            float halfRad = sweepDeg * 0.5f * Mathf.Deg2Rad;

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = Mathf.Lerp(-halfRad, halfRad, u);
                float sinA = Mathf.Sin(a);
                float cosA = Mathf.Cos(a);
                float bulge = Mathf.Sin(u * Mathf.PI);
                float rIn = Mathf.Lerp(outerR * 0.94f, innerR, bulge);
                float rOut = outerR * (0.94f + 0.08f * bulge);

                verts[i * 2 + 0] = new Vector3(sinA * rIn, -0.02f * bulge, cosA * rIn);
                verts[i * 2 + 1] = new Vector3(sinA * rOut, 0.05f * bulge, cosA * rOut);
                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                float tipAlpha = Mathf.Pow(bulge, 0.85f);
                cols[i * 2 + 0] = new Color(1f, 1f, 1f, tipAlpha * 0.35f);
                cols[i * 2 + 1] = new Color(1f, 1f, 1f, tipAlpha);
            }

            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t + 0] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                tris[t + 3] = b + 1; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
            }

            Mesh mesh = new Mesh { name = "VfxCrescentSlash" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Dual-tier 360-degree 3D razor slash ring (U wraps circumference 0..3, V runs inner->outer) for Zed E Shadow Slash.</summary>
        private static Mesh BuildRing360StripMesh(int segs, float innerR, float outerR, float outerLift)
        {
            // Tier 0: primary wide 360 horizontal razor disc; Tier 1: elevated counter-angled slash ribbon for 3D depth
            int vertsPerTier = (segs + 1) * 2;
            int trisPerTier = segs * 6;
            Vector3[] verts = new Vector3[vertsPerTier * 2];
            Vector2[] uvs = new Vector2[vertsPerTier * 2];
            Color[] cols = new Color[vertsPerTier * 2];
            int[] tris = new int[trisPerTier * 2];

            float inner0 = Mathf.Min(innerR, 0.36f);
            float lift0 = Mathf.Max(outerLift, 0.22f);
            for (int tier = 0; tier < 2; tier++)
            {
                int vOff = tier * vertsPerTier;
                int tOff = tier * trisPerTier;
                float rIn = tier == 0 ? inner0 : inner0 + 0.14f;
                float rOut = tier == 0 ? outerR : outerR * 0.94f;
                float yIn = tier == 0 ? 0.0f : 0.22f;
                float yOut = tier == 0 ? lift0 : 0.44f;
                float uvRepeat = tier == 0 ? 3.0f : 2.0f;

                for (int i = 0; i <= segs; i++)
                {
                    float f = i / (float)segs;
                    float a = f * Mathf.PI * 2f;
                    float c = Mathf.Cos(a);
                    float s = Mathf.Sin(a);
                    float wave = tier == 1 ? Mathf.Sin(a * 2f) * 0.12f : 0f;
                    verts[vOff + i * 2 + 0] = new Vector3(c * rIn, yIn + wave * 0.5f, s * rIn);
                    verts[vOff + i * 2 + 1] = new Vector3(c * rOut, yOut + wave, s * rOut);
                    uvs[vOff + i * 2 + 0] = new Vector2(f * uvRepeat, 0.10f);
                    uvs[vOff + i * 2 + 1] = new Vector2(f * uvRepeat, 0.90f);
                    cols[vOff + i * 2 + 0] = new Color(1f, 1f, 1f, 0.55f);
                    cols[vOff + i * 2 + 1] = new Color(1f, 1f, 1f, 1.0f);
                }

                for (int i = 0; i < segs; i++)
                {
                    int b = vOff + i * 2;
                    int t = tOff + i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }

            Mesh mesh = new Mesh { name = "VfxRing360Strip" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Lưỡi katana dẹt dài 1 đơn vị dọc +Z, rộng ±1 theo X, có sori: thân cong ngang về một phía và mũi hếch lên.
        /// Dựng thành mesh thật để lớp lưỡi chính đang hiển thị (không phải nón mũi thương) mang độ cong mà quad phẳng không thể có.
        /// UV theo quy ước nón mũi thương: u chạy dọc lưỡi, v chạy ngang lưỡi.
        /// </summary>
        private static Mesh BuildKatanaBladeSoriMesh()
        {
            const int segs = 16;
            Vector3[] verts = new Vector3[(segs + 1) * 3];
            Vector2[] uvs = new Vector2[(segs + 1) * 3];
            Color[] cols = new Color[(segs + 1) * 3];
            int[] tris = new int[segs * 12];

            for (int s = 0; s <= segs; s++)
            {
                float t = s / (float)segs;
                // Chuôi hẹp, thân giữa dày nhất quanh t = 0.45, rồi thuôn nhọn về mũi
                float halfWidth;
                if (t < 0.45f)
                {
                    halfWidth = Mathf.Lerp(0.18f, 1.0f, Mathf.SmoothStep(0f, 1f, t / 0.45f));
                }
                else
                {
                    halfWidth = Mathf.Pow(Mathf.Clamp01(1f - (t - 0.45f) / 0.55f), 0.8f);
                }
                // Sori: mũi hếch lên theo Y và quét ngang theo X; cong dần về phía mũi (t^2, t^3)
                float sweepX = 0.42f * t * t * t;
                float riseY = 0.35f * t * t;
                float ridgeY = riseY + 0.08f * halfWidth;
                float alpha = t < 0.1f ? Mathf.Lerp(0.3f, 1.0f, t / 0.1f) : Mathf.Lerp(1.0f, 0.85f, Mathf.Clamp01((t - 0.7f) / 0.3f));

                int i0 = s * 3;
                verts[i0 + 0] = new Vector3(sweepX - halfWidth, riseY, t);
                verts[i0 + 1] = new Vector3(sweepX, ridgeY, t);
                verts[i0 + 2] = new Vector3(sweepX + halfWidth, riseY, t);
                uvs[i0 + 0] = new Vector2(t, 0.02f);
                uvs[i0 + 1] = new Vector2(t, 0.5f);
                uvs[i0 + 2] = new Vector2(t, 0.98f);
                Color c = new Color(1f, 1f, 1f, alpha);
                cols[i0 + 0] = c;
                cols[i0 + 1] = c;
                cols[i0 + 2] = c;
            }

            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int a = s * 3;
                int b = (s + 1) * 3;
                tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = a + 2;
                tris[ti++] = a + 2; tris[ti++] = b + 1; tris[ti++] = b + 2;
            }

            Mesh mesh = new Mesh { name = "VfxKatanaBladeSori" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSpearThrustConeMesh(int radialSegs, float length, float maxRadius)
        {
            // Layered 3D Katana Wind-Blade (slender hilt, dense powerful mid-blade, gently upturned curved katana tip / sori)
            // Ensures authentic katana silhouette from isometric top-down camera without looking like a straight stick or cone.
            const int zRings = 4;
            float[] zPos = { 0f, length * 0.16f, length * 0.44f, length * 0.76f, length };
            float rMax = Mathf.Max(maxRadius, 0.28f);
            float[] rads = { rMax * 0.16f, rMax * 0.68f, rMax * 1.02f, rMax * 0.48f, 0.008f };
            float[] alphas = { 0.16f, 0.94f, 1.0f, 0.94f, 0.84f };
            // Authentic subtle katana sori curvature (upturned + slight lateral sweep readable from isometric view)
            float[] xCurve = { 0f, -0.02f, -0.01f, 0.045f, 0.115f };
            float[] yCurve = { 0f, 0.01f, 0.03f, 0.075f, 0.14f };

            int bodyVerts = (radialSegs + 1) * (zRings + 1);
            int bodyTris = radialSegs * zRings * 6;
            // Two crossed razor katana blade fins along +Z (horizontal + vertical)
            int finVerts = 2 * 2 * (zRings + 1);
            int finTris = 2 * zRings * 6;

            Vector3[] verts = new Vector3[bodyVerts + finVerts];
            Vector2[] uvs = new Vector2[bodyVerts + finVerts];
            Color[] cols = new Color[bodyVerts + finVerts];
            int[] tris = new int[bodyTris + finTris];

            for (int r = 0; r <= zRings; r++)
            {
                float vf = r / (float)zRings;
                for (int i = 0; i <= radialSegs; i++)
                {
                    float uf = i / (float)radialSegs;
                    float ang = uf * Mathf.PI * 2f;
                    int idx = r * (radialSegs + 1) + i;
                    float twist = vf * 1.05f;
                    verts[idx] = new Vector3(
                        xCurve[r] + Mathf.Cos(ang + twist) * rads[r],
                        yCurve[r] + Mathf.Sin(ang + twist) * rads[r],
                        zPos[r]);
                    uvs[idx] = new Vector2(vf, uf);
                    cols[idx] = new Color(1f, 1f, 1f, alphas[r]);
                }
            }

            int ti = 0;
            for (int r = 0; r < zRings; r++)
            {
                for (int i = 0; i < radialSegs; i++)
                {
                    int a = r * (radialSegs + 1) + i;
                    int b = (r + 1) * (radialSegs + 1) + i;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            // Cross-blade katana fins following the same sori curve (horizontal fin widened for isometric readability)
            float[] finHalfW = { rMax * 0.34f, rMax * 1.28f, rMax * 1.72f, rMax * 0.82f, 0.015f };
            for (int fin = 0; fin < 2; fin++)
            {
                int vBase = bodyVerts + fin * 2 * (zRings + 1);
                for (int r = 0; r <= zRings; r++)
                {
                    float vf = r / (float)zRings;
                    float hw = finHalfW[r] * (fin == 0 ? 1.0f : 0.68f);
                    Vector3 center = new Vector3(xCurve[r], yCurve[r], zPos[r]);
                    Vector3 pL = fin == 0 ? center + new Vector3(-hw, 0f, 0f) : center + new Vector3(0f, -hw, 0f);
                    Vector3 pR = fin == 0 ? center + new Vector3(hw, 0f, 0f) : center + new Vector3(0f, hw, 0f);
                    verts[vBase + r * 2 + 0] = pL;
                    verts[vBase + r * 2 + 1] = pR;
                    uvs[vBase + r * 2 + 0] = new Vector2(vf, 0.02f);
                    uvs[vBase + r * 2 + 1] = new Vector2(vf, 0.98f);
                    cols[vBase + r * 2 + 0] = new Color(1f, 1f, 1f, alphas[r]);
                    cols[vBase + r * 2 + 1] = new Color(1f, 1f, 1f, alphas[r]);
                }
                for (int r = 0; r < zRings; r++)
                {
                    int a = vBase + r * 2;
                    int b = vBase + (r + 1) * 2;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "VfxSpearThrustCone" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Smooth 2-plane crossed energy trail ribbon along +Z [0..1] (replaces stiff triangular cones for Zed Q & Lee Sin Q1).</summary>
        private static Mesh BuildTrailRibbonMesh()
        {
            const int segs = 6;
            int vPerPlane = (segs + 1) * 2;
            Vector3[] verts = new Vector3[vPerPlane * 2];
            Vector2[] uvs = new Vector2[vPerPlane * 2];
            Color[] cols = new Color[vPerPlane * 2];
            int[] tris = new int[segs * 6 * 2];

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs; // 0 = projectile head, 1 = faded tail end
                float w = Mathf.Lerp(0.50f, 0.14f, t);
                float a = Mathf.Lerp(0.95f, 0.0f, Mathf.Pow(t, 0.85f));
                if (i == 0) a = 0.72f;

                // Horizontal XZ ribbon (best for top-down MOBA camera!)
                int h0 = i * 2;
                verts[h0 + 0] = new Vector3(-w, 0f, t);
                verts[h0 + 1] = new Vector3(w, 0f, t);
                uvs[h0 + 0] = new Vector2(t, 0f);
                uvs[h0 + 1] = new Vector2(t, 1f);
                cols[h0 + 0] = new Color(1f, 1f, 1f, a);
                cols[h0 + 1] = new Color(1f, 1f, 1f, a);

                // Vertical YZ ribbon for 3D depth
                int v0 = vPerPlane + i * 2;
                verts[v0 + 0] = new Vector3(0f, -w * 0.7f, t);
                verts[v0 + 1] = new Vector3(0f, w * 0.7f, t);
                uvs[v0 + 0] = new Vector2(t, 0f);
                uvs[v0 + 1] = new Vector2(t, 1f);
                cols[v0 + 0] = new Color(1f, 1f, 1f, a * 0.7f);
                cols[v0 + 1] = new Color(1f, 1f, 1f, a * 0.7f);
            }

            int ti = 0;
            for (int p = 0; p < 2; p++)
            {
                int off = p * vPerPlane;
                for (int i = 0; i < segs; i++)
                {
                    int b = off + i * 2;
                    tris[ti++] = b; tris[ti++] = b + 2; tris[ti++] = b + 1;
                    tris[ti++] = b + 1; tris[ti++] = b + 2; tris[ti++] = b + 3;
                }
            }

            Mesh mesh = new Mesh { name = "VfxTrailRibbon" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildCameraQuadMesh()
        {
            Vector3[] verts =
            {
                new Vector3(-0.75f, -0.75f, 0f), new Vector3(0.75f, -0.75f, 0f),
                new Vector3(0.75f,  0.75f, 0f),  new Vector3(-0.75f, 0.75f, 0f)
            };
            Vector2[] uvs =
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            Color[] cols = { Color.white, Color.white, Color.white, Color.white };
            int[] tris = { 0, 2, 1, 0, 3, 2 };
            Mesh mesh = new Mesh { name = "VfxCameraQuad" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildGroundDiscMesh(int segs)
        {
            Vector3[] verts = new Vector3[segs + 1];
            Vector2[] uvs = new Vector2[segs + 1];
            Color[] cols = new Color[segs + 1];
            int[] tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            cols[0] = Color.white;

            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i + 1] = new Vector3(c, 0f, s);
                uvs[i + 1] = new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f);
                cols[i + 1] = Color.white;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = ((i + 1) % segs) + 1;
                tris[i * 3 + 2] = i + 1;
            }

            Mesh mesh = new Mesh { name = "VfxGroundDisc" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDomeMesh(int lonSegs, int latSegs)
        {
            int vCount = (lonSegs + 1) * (latSegs + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[lonSegs * latSegs * 6];

            for (int lat = 0; lat <= latSegs; lat++)
            {
                float v = lat / (float)latSegs;
                float phi = (v - 0.5f) * Mathf.PI;
                float y = Mathf.Sin(phi);
                float ringR = Mathf.Cos(phi);
                for (int lon = 0; lon <= lonSegs; lon++)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    int idx = lat * (lonSegs + 1) + lon;
                    verts[idx] = new Vector3(Mathf.Cos(theta) * ringR, y, Mathf.Sin(theta) * ringR);
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = Color.white;
                }
            }

            int ti = 0;
            for (int lat = 0; lat < latSegs; lat++)
            {
                for (int lon = 0; lon < lonSegs; lon++)
                {
                    int a = lat * (lonSegs + 1) + lon;
                    int b = (lat + 1) * (lonSegs + 1) + lon;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "VfxShieldDome" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildShurikenFallbackMesh()
        {
            return BuildGroundDiscMesh(6);
        }

        /// <summary>Crossed +45/-45 deg billboard-friendly X mesh so Riot's vertical Zed_Base_R_PreImpactMarker forms a crisp crimson X in 1 draw call!</summary>
        private static Mesh BuildDeathMarkXMesh()
        {
            float c = 0.70710678f;
            float s = 0.70710678f;
            float hw = 0.42f;
            float hh = 0.92f;
            Vector3[] baseQuad =
            {
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f),
                new Vector3(hw,   hh, 0f), new Vector3(-hw, hh, 0f)
            };
            Vector3[] verts = new Vector3[8];
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = baseQuad[i];
                // Arm 1: +45 deg around Z
                verts[i] = new Vector3(p.x * c - p.y * s, p.x * s + p.y * c, -0.01f);
                // Arm 2: -45 deg around Z
                verts[4 + i] = new Vector3(p.x * c + p.y * s, -p.x * s + p.y * c, 0.01f);
            }
            Vector2[] uvs =
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            Color[] cols = new Color[8];
            for (int i = 0; i < 8; i++) cols[i] = Color.white;
            int[] tris = { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };

            Mesh mesh = new Mesh { name = "VfxDeathMarkX" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildWindAuraRibbonMesh()
        {
            // 3 staggered helical pale-cyan wind ribbons wrapping Yasuo's torso (never wrapping the sword)
            const int segs = 18;
            const int strands = 3;
            Vector3[] verts = new Vector3[strands * (segs + 1) * 2];
            Vector2[] uvs = new Vector2[verts.Length];
            Color[] cols = new Color[verts.Length];
            int[] tris = new int[strands * segs * 6];

            float[] rStarts = { 0.84f, 0.73f, 0.62f };
            float[] yStarts = { 0.16f, 0.44f, 0.72f };
            float ribbonHalfH = 0.17f;

            int ti = 0;
            for (int st = 0; st < strands; st++)
            {
                int vBase = st * (segs + 1) * 2;
                float phase = st * (Mathf.PI * 2f / strands);
                float rStart = rStarts[st];
                float yStart = yStarts[st];

                for (int i = 0; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float a = phase + t * Mathf.PI * 2.1f;
                    float r = rStart + Mathf.Sin(t * Mathf.PI) * 0.13f;
                    float y = yStart + t * 1.12f;
                    float fade = Mathf.Sin(t * Mathf.PI);

                    int idx = vBase + i * 2;
                    verts[idx + 0] = new Vector3(Mathf.Cos(a) * r, y - ribbonHalfH * fade, Mathf.Sin(a) * r);
                    verts[idx + 1] = new Vector3(Mathf.Cos(a) * r, y + ribbonHalfH * fade, Mathf.Sin(a) * r);
                    uvs[idx + 0] = new Vector2(t, 0f);
                    uvs[idx + 1] = new Vector2(t, 1f);
                    cols[idx + 0] = new Color(1f, 1f, 1f, fade);
                    cols[idx + 1] = new Color(1f, 1f, 1f, fade);

                    if (i < segs)
                    {
                        tris[ti++] = idx; tris[ti++] = idx + 2; tris[ti++] = idx + 1;
                        tris[ti++] = idx + 1; tris[ti++] = idx + 2; tris[ti++] = idx + 3;
                    }
                }
            }

            Mesh mesh = new Mesh { name = "VfxWindAuraRibbon" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildGroundDustStripMesh()
        {
            const int segs = 16;
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            Color[] cols = new Color[(segs + 1) * 2];
            int[] tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float s = u * 2f - 1f;
                float arch = (1f - s * s) * 0.28f;
                float endFade = SmoothStep(1.0f, 0.70f, Mathf.Abs(s));

                verts[i * 2 + 0] = new Vector3(s, 0.04f, arch - 0.26f);
                verts[i * 2 + 1] = new Vector3(s, 0.04f, arch + 0.26f);
                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                cols[i * 2 + 0] = new Color(1f, 1f, 1f, endFade * 0.80f);
                cols[i * 2 + 1] = new Color(1f, 1f, 1f, endFade * 0.80f);

                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }

            Mesh mesh = new Mesh { name = "VfxGroundDustStrip" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildShadowBodyWispMesh()
        {
            const int segs = 12;
            const int rows = 2;
            int vCount = (segs + 1) * (rows + 1);
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            Color[] cols = new Color[vCount];
            int[] tris = new int[segs * rows * 6];

            float[] ys = { 0.30f, 1.35f, 2.50f };
            float[] rs = { 0.56f, 0.64f, 0.36f };
            float[] alphas = { 0.12f, 0.92f, 0.00f };

            for (int r = 0; r <= rows; r++)
            {
                float vf = r / (float)rows;
                for (int i = 0; i <= segs; i++)
                {
                    float uf = i / (float)segs;
                    float a = uf * Mathf.PI * 2f;
                    int idx = r * (segs + 1) + i;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rs[r], ys[r], Mathf.Sin(a) * rs[r]);
                    uvs[idx] = new Vector2(uf, vf);
                    cols[idx] = new Color(1f, 1f, 1f, alphas[r]);
                }
            }

            int ti = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int a = r * (segs + 1) + i;
                    int b = (r + 1) * (segs + 1) + i;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = a + 1;
                    tris[ti++] = a + 1; tris[ti++] = b; tris[ti++] = b + 1;
                }
            }

            Mesh mesh = new Mesh { name = "VfxShadowBodyWisp" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Zero-GC Pooled 3D Stylized VFX Instance [STEP-06C-FINAL].
    /// Uses statically cached meshes & SharedMaterials from RiotVfxAtlas (0 runtime Instantiate/Material churn).
    /// </summary>
    public sealed class StylizedVfxInstance : MonoBehaviour
    {
        private const int PoolMaxCapacity = 128;
        private static readonly Stack<StylizedVfxInstance> pool = new Stack<StylizedVfxInstance>(PoolMaxCapacity);

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;

        private bool inUse;
        private bool stopped;
        private VfxPriority priority = VfxPriority.GameplayCritical;
        private float life;
        private float age;
        private Transform follow;
        private Vector3 followOffset;
        private bool followRotation;
        private Vector3 velocity;
        private Vector3 spinDegPerSec;
        private Vector3 startScale = Vector3.one;
        private Vector3 endScale = Vector3.one;
        private float fadeOutStart = 0.72f;
        private bool pulseScale;
        private float pulseAmp;
        private float pulseFreq;
        private bool billboardToCamera;
        private bool velocityAlignedBillboard;
        private static Camera cachedMainCam;

        public static void PreWarmPool(Transform parent, int count = 56)
        {
            if (parent == null) return;
            _ = RiotVfxAtlas.AtlasTexture;
            int target = Mathf.Clamp(count, 0, PoolMaxCapacity);
            while (pool.Count < target)
            {
                StylizedVfxInstance slot = CreateSlot(parent);
                slot.gameObject.SetActive(false);
                pool.Push(slot);
            }
        }

        public static void ClearPool()
        {
            pool.Clear();
        }

        private static StylizedVfxInstance CreateSlot(Transform parent)
        {
            GameObject go = new GameObject("StylizedVfx3D");
            go.transform.SetParent(parent, false);
            StylizedVfxInstance inst = go.AddComponent<StylizedVfxInstance>();
            inst.meshFilter = go.AddComponent<MeshFilter>();
            inst.meshRenderer = go.AddComponent<MeshRenderer>();
            inst.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            inst.meshRenderer.receiveShadows = false;
            return inst;
        }

        public static StylizedVfxInstance Spawn(
            Transform parent,
            RiotVfxMeshKind meshKind,
            RiotVfxPreset preset,
            Vector3 position,
            Quaternion rotation,
            Vector3 scale,
            float durationSeconds,
            VfxPriority priority = VfxPriority.GameplayCritical)
        {
            if (parent == null || !VfxBudgetController.CanSpawn(priority))
            {
                return null;
            }

            StylizedVfxInstance inst = null;
            while (pool.Count > 0 && inst == null)
            {
                StylizedVfxInstance candidate = pool.Pop();
                if (candidate != null && candidate.gameObject != null)
                {
                    inst = candidate;
                }
            }
            if (inst == null)
            {
                inst = CreateSlot(parent);
            }
            else if (inst.transform.parent != parent)
            {
                inst.transform.SetParent(parent, false);
            }

            inst.ResetState();
            inst.inUse = true;
            inst.priority = priority;
            inst.life = durationSeconds;
            inst.startScale = scale;
            inst.endScale = scale;
            inst.meshFilter.sharedMesh = RiotVfxAtlas.GetMesh(meshKind);
            inst.meshRenderer.sharedMaterial = RiotVfxAtlas.GetMaterial(preset);
            inst.transform.SetPositionAndRotation(position, rotation);
            inst.transform.localScale = scale;
            inst.gameObject.SetActive(true);
            VfxBudgetController.NotifySpawned(priority);
            return inst;
        }

        private void ResetState()
        {
            stopped = false;
            life = 0.5f;
            age = 0f;
            follow = null;
            followOffset = Vector3.zero;
            followRotation = false;
            velocity = Vector3.zero;
            spinDegPerSec = Vector3.zero;
            startScale = Vector3.one;
            endScale = Vector3.one;
            fadeOutStart = 0.72f;
            pulseScale = false;
            pulseAmp = 0f;
            pulseFreq = 0f;
            billboardToCamera = false;
            velocityAlignedBillboard = false;
        }

        public StylizedVfxInstance WithScaleLerp(Vector3 fromScale, Vector3 toScale, float shrinkOutStart = 0.74f)
        {
            startScale = fromScale;
            endScale = toScale;
            fadeOutStart = Mathf.Clamp(shrinkOutStart, 0.35f, 0.99f);
            transform.localScale = fromScale;
            return this;
        }

        public StylizedVfxInstance WithSpin(Vector3 degreesPerSecond)
        {
            spinDegPerSec = degreesPerSecond;
            return this;
        }

        public StylizedVfxInstance WithVelocity(Vector3 worldVel)
        {
            velocity = worldVel;
            return this;
        }

        public StylizedVfxInstance WithFollow(Transform target, Vector3 worldOffset, bool matchRotation = false)
        {
            follow = target;
            followOffset = worldOffset;
            followRotation = matchRotation;
            return this;
        }

        public StylizedVfxInstance WithPulse(float amplitude, float frequencyHz)
        {
            pulseScale = true;
            pulseAmp = amplitude;
            pulseFreq = frequencyHz;
            return this;
        }

        public StylizedVfxInstance WithBillboard()
        {
            billboardToCamera = true;
            velocityAlignedBillboard = false;
            return this;
        }

        public StylizedVfxInstance WithVelocityAlignedBillboard()
        {
            velocityAlignedBillboard = true;
            billboardToCamera = false;
            return this;
        }

        public void SetPreset(RiotVfxPreset preset)
        {
            if (meshRenderer != null)
            {
                meshRenderer.sharedMaterial = RiotVfxAtlas.GetMaterial(preset);
            }
        }

        public void Place(Vector3 worldPos)
        {
            transform.position = worldPos;
        }

        public void PlaceAndOrient(Vector3 worldPos, Quaternion rot)
        {
            transform.SetPositionAndRotation(worldPos, rot);
        }

        public void Stop()
        {
            stopped = true;
        }

        private void Release()
        {
            if (!inUse) return;
            inUse = false;
            VfxBudgetController.NotifyReleased(priority);
            if (pool.Count < PoolMaxCapacity)
            {
                follow = null;
                gameObject.SetActive(false);
                pool.Push(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (inUse)
            {
                inUse = false;
                VfxBudgetController.NotifyReleased(priority);
            }
        }

        private void LateUpdate()
        {
            if (!inUse) return;
            float dt = Time.deltaTime;
            age += dt;
            if (stopped || (life >= 0f && age >= life))
            {
                Release();
                return;
            }

            if (follow != null)
            {
                if (!follow.gameObject.activeInHierarchy)
                {
                    Release();
                    return;
                }
                transform.position = follow.position + followOffset;
                if (followRotation)
                {
                    transform.rotation = follow.rotation;
                }
            }
            else if (velocity.sqrMagnitude > 0.0001f)
            {
                transform.position += velocity * dt;
            }

            if (velocityAlignedBillboard && velocity.sqrMagnitude > 0.0001f)
            {
                if (cachedMainCam == null || !cachedMainCam.isActiveAndEnabled) cachedMainCam = Camera.main;
                Vector3 dir = velocity.normalized;
                Vector3 toCam = cachedMainCam != null ? (cachedMainCam.transform.position - transform.position) : Vector3.up;
                Vector3 side = Vector3.Cross(dir, toCam);
                if (side.sqrMagnitude > 0.0001f)
                {
                    Vector3 face = Vector3.Cross(side.normalized, dir);
                    transform.rotation = Quaternion.LookRotation(face, dir);
                }
                else
                {
                    transform.rotation = Quaternion.LookRotation(Vector3.forward, dir);
                }
            }
            else if (billboardToCamera)
            {
                if (cachedMainCam == null || !cachedMainCam.isActiveAndEnabled) cachedMainCam = Camera.main;
                if (cachedMainCam != null)
                {
                    transform.rotation = cachedMainCam.transform.rotation;
                }
            }
            else if (spinDegPerSec.sqrMagnitude > 0.0001f)
            {
                transform.Rotate(spinDegPerSec * dt, Space.Self);
            }

            if (life > 0f)
            {
                float t = Mathf.Clamp01(age / life);
                Vector3 s = Vector3.Lerp(startScale, endScale, t);
                if (t > fadeOutStart)
                {
                    float tail = 1f - (t - fadeOutStart) / Mathf.Max(0.01f, 1f - fadeOutStart);
                    float tailScale = Mathf.Lerp(0.14f, 1f, tail * tail);
                    s *= tailScale;
                }
                transform.localScale = s;
            }
            else if (pulseScale)
            {
                float p = 1f + Mathf.Sin(age * pulseFreq * Mathf.PI * 2f) * pulseAmp;
                transform.localScale = startScale * p;
            }
        }
    }
}
