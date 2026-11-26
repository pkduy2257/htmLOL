using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Mounts the authentic full-map Summoner's Rift River Water surface (Baron -> Mid -> Dragon) using
    /// Riot's native Map11 water textures (Base_WaterTextureAdd, SRU_River_WaterCaustics_01,
    /// SRU_River_Ripples_01, SRU_River_LongWhiteWavyFoam_01) plus understated damp cliff-foot moss & ferns
    /// strictly hugging authentic jungle walls & riverbanks.
    ///
    /// Strictly ZERO fake mid-lane brush tufts on the road and ZERO distracting white dots/shafts:
    /// Summoner's Rift Mid Lane keeps ONLY Riot's two authentic long river brushes (m115) flanking the river!
    /// </summary>
    public static class RiftEcology3D
    {
        public struct SourceChunk
        {
            public byte Flags;
            public Mesh Mesh;
        }

        private const float DefaultWaterSurfaceY = -0.72f;
        private const float InvSqrt2 = 0.70710678f;

        private static Mesh cachedRiverMesh;
        private static Mesh cachedEcologyMesh;
        private static Mesh cachedChunkyBrushMesh;
        private static Mesh cachedBrushBaseMesh;

        private static Shader cachedRiverShader;
        private static Shader cachedFoliageShader;
        private static Shader cachedBushShader;

        private static Texture2D texWaterAdd;
        private static Texture2D texCaustics;
        private static Texture2D texRipples;
        private static Texture2D texFoam;

        private static float GetWaterSurfaceY()
        {
            if (GameConfigService.Current.featureFlags.useShallowRiverShader)
            {
                return GameConfigService.Current.shallowRiver.waterPlaneElevationY;
            }
            return DefaultWaterSurfaceY;
        }

        public static void Build(Transform parent, List<SourceChunk> sourceChunks, Material sharedBushMaterial)
        {
            if (parent == null || sourceChunks == null || sourceChunks.Count == 0)
            {
                return;
            }

            EnsureMeshesBuilt(sourceChunks);

            GameObject ecoRoot = new GameObject("SummonersRift_Ecology3D");
            ecoRoot.transform.SetParent(parent, false);

            // 1. Full-map authentic Riot Shallow River Water surface (strictly clipped to recessed riverbed, Ignore Raycast layer)
            if (cachedRiverMesh != null && cachedRiverMesh.vertexCount > 0)
            {
                if (cachedRiverShader == null)
                {
                    cachedRiverShader = Resources.Load<Shader>("Shaders/MobaRiftRiver");
                    if (cachedRiverShader == null) cachedRiverShader = Shader.Find("Moba/RiftRiver");
                }
                if (cachedRiverShader != null)
                {
                    EnsureWaterTexturesLoaded();
                    GameObject riverObj = new GameObject("FullMapRiverWater");
                    riverObj.layer = 2; // Ignore Raycast so click-to-move always hits riverbed ground cleanly
                    riverObj.transform.SetParent(ecoRoot.transform, false);
                    riverObj.AddComponent<MeshFilter>().sharedMesh = cachedRiverMesh;
                    MeshRenderer mr = riverObj.AddComponent<MeshRenderer>();
                    Material waterMat = new Material(cachedRiverShader);
                    if (texWaterAdd != null) waterMat.SetTexture("_WaterTex", texWaterAdd);
                    if (texCaustics != null) waterMat.SetTexture("_CausticsTex", texCaustics);
                    if (texRipples != null) waterMat.SetTexture("_RippleTex", texRipples);
                    if (texFoam != null) waterMat.SetTexture("_FoamTex", texFoam);
                    var rCfg = GameConfigService.Current.shallowRiver;
                    Color shallowCol = GameConfigService.ParseHex(rCfg.shallowColorHex, new Color(0.227f, 0.431f, 0.451f, 1f));
                    shallowCol.a = rCfg.shallowAlpha;
                    Color deepCol = GameConfigService.ParseHex(rCfg.deepCenterColorHex, new Color(0.133f, 0.314f, 0.333f, 1f));
                    deepCol.a = rCfg.centerMaxAlpha;
                    waterMat.SetColor("_ShallowColor", shallowCol);
                    waterMat.SetColor("_DeepColor", deepCol);
                    mr.sharedMaterial = waterMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
            }

            // 2. Hand-Painted Chunky Stylized River & Jungle Brushes [ENV-02] + [STEP-05] muted moss palette
            if (GameConfigService.Current.featureFlags.useChunkyStylizedBrush)
            {
                var bCfg = GameConfigService.Current.stylizedBrush;
                Color rootCol = GameConfigService.ParseHex(bCfg.baseColorHex, new Color(0.110f, 0.192f, 0.129f, 1f));
                Color midCol = GameConfigService.ParseHex(bCfg.midColorHex, new Color(0.196f, 0.306f, 0.169f, 1f));
                Color tipCol = GameConfigService.ParseHex(bCfg.tipColorHex, new Color(0.306f, 0.420f, 0.220f, 1f));

                if (cachedBrushBaseMesh != null && cachedBrushBaseMesh.vertexCount > 0)
                {
                    GameObject baseObj = new GameObject("StylizedBrushBaseDecals");
                    baseObj.layer = 2;
                    baseObj.transform.SetParent(ecoRoot.transform, false);
                    baseObj.AddComponent<MeshFilter>().sharedMesh = cachedBrushBaseMesh;
                    MeshRenderer bmr = baseObj.AddComponent<MeshRenderer>();
                    Material baseMat = new Material(ToonMaterials.ToonEnv);
                    Color baseCol = new Color(rootCol.r * 0.68f, rootCol.g * 0.68f, rootCol.b * 0.68f, 1f);
                    baseMat.SetColor("_BaseColor", baseCol);
                    baseMat.SetColor("_ShadeColor", baseCol * 0.85f);
                    baseMat.SetFloat("_ShadowDepth", 0.35f);
                    baseMat.SetFloat("_DetailBump", 0.05f);
                    baseMat.SetFloat("_RimStrength", 0f);
                    baseMat.SetFloat("_SpecularStrength", 0f);
                    baseMat.enableInstancing = true;
                    bmr.sharedMaterial = baseMat;
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                    bmr.receiveShadows = false;
                }

                if (cachedChunkyBrushMesh != null && cachedChunkyBrushMesh.vertexCount > 0)
                {
                    if (cachedBushShader == null)
                    {
                        cachedBushShader = Resources.Load<Shader>("Shaders/MobaRiftBush");
                        if (cachedBushShader == null) cachedBushShader = Shader.Find("Moba/RiftBush");
                    }
                    if (cachedBushShader != null)
                    {
                        GameObject brushObj = new GameObject("StylizedChunkyBrushes");
                        brushObj.layer = 2;
                        brushObj.transform.SetParent(ecoRoot.transform, false);
                        brushObj.AddComponent<MeshFilter>().sharedMesh = cachedChunkyBrushMesh;
                        MeshRenderer mr = brushObj.AddComponent<MeshRenderer>();
                        Material brushMat = new Material(cachedBushShader);
                        brushMat.SetFloat("_OpaqueMode", 1.0f);
                        brushMat.SetColor("_RootColor", rootCol);
                        brushMat.SetColor("_MidColor", midCol);
                        brushMat.SetColor("_TipColor", tipCol);
                        brushMat.enableInstancing = true;
                        mr.sharedMaterial = brushMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            // 3. Subtle damp jungle cliff-base weeds, 3D stone moss cushions & riverbank reeds
            // (strictly kept off Mid/Top/Bot roads & paved plazas — zero scattered tufts on lanes!)
            if (cachedEcologyMesh != null && cachedEcologyMesh.vertexCount > 0)
            {
                if (cachedFoliageShader == null)
                {
                    cachedFoliageShader = Resources.Load<Shader>("Shaders/MobaRiftFoliage");
                    if (cachedFoliageShader == null) cachedFoliageShader = Shader.Find("Moba/RiftFoliage");
                }
                if (cachedFoliageShader != null)
                {
                    GameObject ecoObj = new GameObject("FullMapWildVegetation");
                    ecoObj.layer = 2;
                    ecoObj.transform.SetParent(ecoRoot.transform, false);
                    ecoObj.AddComponent<MeshFilter>().sharedMesh = cachedEcologyMesh;
                    MeshRenderer mr = ecoObj.AddComponent<MeshRenderer>();
                    Material ecoMat = new Material(cachedFoliageShader);
                    ecoMat.enableInstancing = true;
                    mr.sharedMaterial = ecoMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        private static void EnsureWaterTexturesLoaded()
        {
            if (texWaterAdd == null) texWaterAdd = LoadWaterTex("river_water_add");
            if (texCaustics == null) texCaustics = LoadWaterTex("river_caustics");
            if (texRipples == null) texRipples = LoadWaterTex("river_ripples");
            if (texFoam == null) texFoam = LoadWaterTex("river_foam");
        }

        private static Texture2D LoadWaterTex(string name)
        {
            TextAsset asset = Resources.Load<TextAsset>("Map3D/Water/" + name);
            if (asset == null || asset.bytes == null || asset.bytes.Length == 0)
            {
                return null;
            }
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.name = "SR_" + name;
            if (!ImageConversion.LoadImage(tex, asset.bytes, false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply(true, true);
            return tex;
        }

        private static void EnsureMeshesBuilt(List<SourceChunk> sourceChunks)
        {
            if (cachedRiverMesh == null)
            {
                cachedRiverMesh = BuildFullMapRiverMesh(sourceChunks);
            }
            if (cachedChunkyBrushMesh == null)
            {
                BuildStylizedChunkyBrushes(sourceChunks, out cachedChunkyBrushMesh, out cachedBrushBaseMesh);
            }
            if (cachedEcologyMesh == null)
            {
                cachedEcologyMesh = BuildFullMapWildEcologyMesh(sourceChunks);
            }
        }

        /// <summary>
        /// Projects recessed Map11 riverbed triangles cleanly clipped against the shallow water elevation
        /// (WaterSurfaceY = -0.72m), rejecting steep cliff faces so water NEVER pierces rock walls or
        /// creates harsh straight cuts against Mid Lane banks. Depth is encoded smoothly in vertex color.r (0 at shore).
        /// </summary>
        private static Mesh BuildFullMapRiverMesh(List<SourceChunk> sourceChunks)
        {
            float waterY = GetWaterSurfaceY();
            float maxDepth = Mathf.Max(0.20f, GameConfigService.Current.shallowRiver.maxWaterDepthMeters);

            List<Vector3> verts = new List<Vector3>(8192);
            List<Vector3> norms = new List<Vector3>(8192);
            List<Color> cols = new List<Color>(8192);
            List<int> tris = new List<int>(16384);

            for (int c = 0; c < sourceChunks.Count; c++)
            {
                SourceChunk chunk = sourceChunks[c];
                if ((chunk.Flags & 1) == 0 || chunk.Mesh == null)
                {
                    continue;
                }

                Vector3[] srcVerts = chunk.Mesh.vertices;
                int[] srcTris = chunk.Mesh.triangles;

                for (int t = 0; t + 2 < srcTris.Length; t += 3)
                {
                    Vector3 a = srcVerts[srcTris[t]];
                    Vector3 b = srcVerts[srcTris[t + 1]];
                    Vector3 d = srcVerts[srcTris[t + 2]];

                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, d.y));
                    if (minY >= waterY - 0.01f || minY < -3.8f)
                    {
                        continue;
                    }

                    // Reject steep cliff walls so water never slices through rock faces
                    Vector3 cross = Vector3.Cross(b - a, d - a);
                    float len = cross.magnitude;
                    if (len < 1e-5f || Mathf.Abs(cross.y) / len < 0.48f)
                    {
                        continue;
                    }

                    Vector3 center = (a + b + d) * (1f / 3f);
                    if (!IsInRiverChannelEnvelope(center.x, center.z))
                    {
                        continue;
                    }

                    ClipAndEmitWaterTriangle(verts, norms, cols, tris, a, b, d, waterY, maxDepth);
                }
            }

            ApplyRiverOpenEdgeFeathering(verts, cols, tris, maxDepth);

            Mesh mesh = new Mesh();
            mesh.name = "SR_FullMapShallowRiverWater";
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private readonly struct RiverEdgeKey : IEquatable<RiverEdgeKey>
        {
            public readonly long A;
            public readonly long B;

            public RiverEdgeKey(long k0, long k1)
            {
                if (k0 <= k1) { A = k0; B = k1; }
                else { A = k1; B = k0; }
            }

            public bool Equals(RiverEdgeKey other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is RiverEdgeKey other && Equals(other);
            public override int GetHashCode() => unchecked((A.GetHashCode() * 397) ^ B.GetHashCode());
        }

        private static long QuantizeRiverPos(float x, float z)
        {
            int ix = Mathf.RoundToInt(x * 50f); // 0.02m quantization welds shared clipped triangle seams
            int iz = Mathf.RoundToInt(z * 50f);
            return ((long)ix << 32) | (uint)iz;
        }

        private static float SmoothStep01(float edge0, float edge1, float value)
        {
            if (Mathf.Abs(edge1 - edge0) < 1e-5f) return value >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((value - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float EvaluateRiverEnvelopeFade(float wx, float wz)
        {
            float riverBandOffset = Mathf.Abs(((wx - 80.45f) + (wz - 71.43f)) * InvSqrt2);
            float bandFade = SmoothStep01(23.5f, 18.5f, riverBandOffset);
            float xFade = SmoothStep01(25f, 29f, wx) * SmoothStep01(135f, 131f, wx);
            float zFade = SmoothStep01(13f, 17f, wz) * SmoothStep01(125f, 121f, wz);
            return bandFade * xFade * zFade;
        }

        /// <summary>
        /// Zero-DepthTexture Topological Open-Edge Feathering [STEP-05]:
        /// Detects all open polygon boundary edges (cliff rejections, channel envelope cuts, shallow shores)
        /// and encodes smooth boundary softness in vertex color.g. Preserves a 0.15f safety floor for deep
        /// narrow channel vertices (depth >= 0.25m) inside the envelope so narrow necks never tear open.
        /// </summary>
        private static void ApplyRiverOpenEdgeFeathering(List<Vector3> verts, List<Color> cols, List<int> tris, float maxDepth)
        {
            int triCount = tris.Count;
            if (triCount < 3 || verts.Count == 0)
            {
                return;
            }

            long[] posKeys = new long[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                posKeys[i] = QuantizeRiverPos(v.x, v.z);
            }

            Dictionary<RiverEdgeKey, int> edgeCounts = new Dictionary<RiverEdgeKey, int>(triCount);
            for (int t = 0; t + 2 < triCount; t += 3)
            {
                long k0 = posKeys[tris[t]];
                long k1 = posKeys[tris[t + 1]];
                long k2 = posKeys[tris[t + 2]];

                IncrementEdge(edgeCounts, new RiverEdgeKey(k0, k1));
                IncrementEdge(edgeCounts, new RiverEdgeKey(k1, k2));
                IncrementEdge(edgeCounts, new RiverEdgeKey(k2, k0));
            }

            HashSet<long> boundaryKeys = new HashSet<long>();
            foreach (var kvp in edgeCounts)
            {
                if (kvp.Value == 1)
                {
                    boundaryKeys.Add(kvp.Key.A);
                    boundaryKeys.Add(kvp.Key.B);
                }
            }

            HashSet<long> nearBoundaryKeys = new HashSet<long>();
            for (int t = 0; t + 2 < triCount; t += 3)
            {
                long k0 = posKeys[tris[t]];
                long k1 = posKeys[tris[t + 1]];
                long k2 = posKeys[tris[t + 2]];
                if (boundaryKeys.Contains(k0) || boundaryKeys.Contains(k1) || boundaryKeys.Contains(k2))
                {
                    if (!boundaryKeys.Contains(k0)) nearBoundaryKeys.Add(k0);
                    if (!boundaryKeys.Contains(k1)) nearBoundaryKeys.Add(k1);
                    if (!boundaryKeys.Contains(k2)) nearBoundaryKeys.Add(k2);
                }
            }

            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                Color col = cols[i];
                float envFade = EvaluateRiverEnvelopeFade(v.x, v.z);
                long key = posKeys[i];

                float topoSoft;
                if (boundaryKeys.Contains(key))
                {
                    float depthMeters = col.r * maxDepth;
                    // Safety floor for deep narrow channel necks (depth >= 0.25m) while fading banks & mouth edges cleanly to 0
                    topoSoft = (depthMeters >= 0.25f && envFade >= 0.35f) ? (0.15f * envFade) : 0.0f;
                }
                else if (nearBoundaryKeys.Contains(key))
                {
                    topoSoft = 0.55f * envFade;
                }
                else
                {
                    topoSoft = envFade;
                }

                cols[i] = new Color(col.r, Mathf.Clamp01(topoSoft), 0f, 1f);
            }
        }

        private static void IncrementEdge(Dictionary<RiverEdgeKey, int> counts, RiverEdgeKey key)
        {
            if (key.A == key.B) return;
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
        }

        private static void ClipAndEmitWaterTriangle(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, float waterY, float maxDepth)
        {
            bool aIn = a.y <= waterY;
            bool bIn = b.y <= waterY;
            bool cIn = c.y <= waterY;
            int insideCount = (aIn ? 1 : 0) + (bIn ? 1 : 0) + (cIn ? 1 : 0);
            if (insideCount == 0) return;

            if (insideCount == 3)
            {
                EmitFlatWaterTri(verts, norms, cols, tris, a, b, c, waterY, maxDepth);
                return;
            }

            if (insideCount == 1)
            {
                Vector3 pIn = aIn ? a : (bIn ? b : c);
                Vector3 pOut1 = aIn ? b : (bIn ? c : a);
                Vector3 pOut2 = aIn ? c : (bIn ? a : b);
                Vector3 i1 = IntersectWaterPlane(pIn, pOut1, waterY);
                Vector3 i2 = IntersectWaterPlane(pIn, pOut2, waterY);
                EmitFlatWaterTri(verts, norms, cols, tris, pIn, i1, i2, waterY, maxDepth);
                return;
            }

            // insideCount == 2
            Vector3 outP = !aIn ? a : (!bIn ? b : c);
            Vector3 in1 = !aIn ? b : (!bIn ? c : a);
            Vector3 in2 = !aIn ? c : (!bIn ? a : b);
            Vector3 e1 = IntersectWaterPlane(in1, outP, waterY);
            Vector3 e2 = IntersectWaterPlane(in2, outP, waterY);
            EmitFlatWaterTri(verts, norms, cols, tris, in1, in2, e2, waterY, maxDepth);
            EmitFlatWaterTri(verts, norms, cols, tris, in1, e2, e1, waterY, maxDepth);
        }

        private static Vector3 IntersectWaterPlane(Vector3 inside, Vector3 outside, float waterY)
        {
            float denom = outside.y - inside.y;
            float t = Mathf.Abs(denom) > 1e-5f ? Mathf.Clamp01((waterY - inside.y) / denom) : 0f;
            Vector3 p = Vector3.Lerp(inside, outside, t);
            p.y = waterY;
            return p;
        }

        private static void EmitFlatWaterTri(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, float waterY, float maxDepth)
        {
            Vector3 wa = new Vector3(a.x, waterY, a.z);
            Vector3 wb = new Vector3(b.x, waterY, b.z);
            Vector3 wc = new Vector3(c.x, waterY, c.z);
            Vector3 cross = Vector3.Cross(wb - wa, wc - wa);
            if (cross.sqrMagnitude < 1e-6f) return;

            int baseIdx = verts.Count;
            verts.Add(wa);
            verts.Add(wb);
            verts.Add(wc);
            norms.Add(Vector3.up);
            norms.Add(Vector3.up);
            norms.Add(Vector3.up);

            float da = Mathf.Clamp01((waterY - a.y) / maxDepth);
            float db = Mathf.Clamp01((waterY - b.y) / maxDepth);
            float dc = Mathf.Clamp01((waterY - c.y) / maxDepth);
            cols.Add(new Color(da, 1f, 0f, 1f));
            cols.Add(new Color(db, 1f, 0f, 1f));
            cols.Add(new Color(dc, 1f, 0f, 1f));

            if (cross.y >= 0f)
            {
                tris.Add(baseIdx);
                tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 2);
            }
            else
            {
                tris.Add(baseIdx);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 1);
            }
        }

        /// <summary>
        /// Builds authentic Summoner's Rift Hand-Painted Chunky Brush clumps [ENV-02] + [WAVE-1C] WebGL vertex budget:
        /// 0.62m spatial spacing, 4 wide curved opaque blades x 5 vertices (20 verts/clump), hard capped at <= 20,000 verts
        /// prioritizing Mid Lane & River brushes first, plus #1B3322 base decals sealing 100% of ground gaps.
        /// </summary>
        private static void BuildStylizedChunkyBrushes(List<SourceChunk> sourceChunks, out Mesh foliageMesh, out Mesh baseDecalMesh)
        {
            const int MaxBrushVertices = 20000;
            const int BladesPerClump = 4;
            const int VertsPerClump = BladesPerClump * 5;

            var bCfg = GameConfigService.Current.stylizedBrush;
            float cellSpacing = Mathf.Max(0.62f, bCfg.clumpSpacingMaxMeters);

            List<Vector3> verts = new List<Vector3>(MaxBrushVertices);
            List<Vector3> norms = new List<Vector3>(MaxBrushVertices);
            List<Vector2> uvs = new List<Vector2>(MaxBrushVertices);
            List<int> tris = new List<int>(MaxBrushVertices * 2);

            List<Vector3> baseVerts = new List<Vector3>(8192);
            List<Vector3> baseNorms = new List<Vector3>(8192);
            List<Vector2> baseUvs = new List<Vector2>(8192);
            List<int> baseTris = new List<int>(16384);

            HashSet<long> occupiedCells = new HashSet<long>();
            List<Vector3> candidateCells = new List<Vector3>(1500);

            for (int c = 0; c < sourceChunks.Count; c++)
            {
                SourceChunk chunk = sourceChunks[c];
                if ((chunk.Flags & 2) == 0 || chunk.Mesh == null)
                {
                    continue;
                }
                Vector3[] srcVerts = chunk.Mesh.vertices;
                for (int i = 0; i < srcVerts.Length; i++)
                {
                    Vector3 p = srcVerts[i];
                    long key = CellKey(p.x, p.z, cellSpacing);
                    if (!occupiedCells.Add(key)) continue;
                    candidateCells.Add(p);
                }
            }

            // Prioritize Mid-lane & River brush clumps first so core combat visibility never hits the vertex budget cap.
            Vector2 midCenter = new Vector2(80.45f, 71.43f);
            candidateCells.Sort((a, b) =>
            {
                float da = (a.x - midCenter.x) * (a.x - midCenter.x) + (a.z - midCenter.y) * (a.z - midCenter.y);
                float db = (b.x - midCenter.x) * (b.x - midCenter.x) + (b.z - midCenter.y) * (b.z - midCenter.y);
                return da.CompareTo(db);
            });

            System.Random rng = new System.Random(26112026);
            for (int i = 0; i < candidateCells.Count; i++)
            {
                if (verts.Count + VertsPerClump > MaxBrushVertices)
                {
                    break;
                }

                Vector3 p = candidateCells[i];

                // Detect outer brush rim clumps via 8-neighbor occupancy so edges taper & splay organically
                // without altering simulation VisionBrushPolygon boundaries or increasing vertex count.
                int cellIx = Mathf.FloorToInt(p.x / cellSpacing);
                int cellIz = Mathf.FloorToInt(p.z / cellSpacing);
                int neighborCount = 0;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        long nKey = ((long)(cellIx + dx) << 32) | (uint)(cellIz + dz);
                        if (occupiedCells.Contains(nKey)) neighborCount++;
                    }
                }
                float edgeFactor = Mathf.Clamp01((6f - neighborCount) / 4f);

                // Organic edge jitter breaks rigid CellKey grid alignment at 56 deg camera pitch
                float jitterX = ((float)rng.NextDouble() - 0.5f) * 0.40f;
                float jitterZ = ((float)rng.NextDouble() - 0.5f) * 0.40f;
                float px = p.x + jitterX;
                float pz = p.z + jitterZ;

                float groundY = MidLaneProps3D.SampleGroundY(px, pz);
                if (groundY < -2.2f) groundY = p.y;
                Vector3 root = new Vector3(px, groundY - 0.03f, pz);

                // 1. Grounded dark moss base cushion sealing 100% of gaps beneath the bush canopy
                float baseRadius = cellSpacing * Mathf.Lerp(0.92f, 0.78f, edgeFactor);
                AddBrushBaseDisc(baseVerts, baseNorms, baseUvs, baseTris, new Vector3(px, groundY + 0.025f, pz), baseRadius);

                // 2. Lush 4-blade broad-leaf curved clump (strictly 5 verts/blade -> 20 verts/clump, <= 20,000 total)
                float baseYaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                float heightScale = Mathf.Lerp(1.00f, 0.80f, edgeFactor);
                float leanScale = Mathf.Lerp(1.00f, 1.24f, edgeFactor);
                for (int b = 0; b < BladesPerClump; b++)
                {
                    float yaw = baseYaw + b * (Mathf.PI * 2f / BladesPerClump) + ((float)rng.NextDouble() - 0.5f) * 0.58f;
                    float rad = (float)rng.NextDouble() * (cellSpacing * 0.36f);
                    Vector3 bPos = root + new Vector3(Mathf.Cos(yaw) * rad, 0f, Mathf.Sin(yaw) * rad);
                    float h = Mathf.Lerp(bCfg.brushHeightMinMeters, bCfg.brushHeightMaxMeters, (float)rng.NextDouble()) * heightScale;
                    float halfW = Mathf.Lerp(bCfg.bladeWidthMinMeters, bCfg.bladeWidthMaxMeters, (float)rng.NextDouble()) * 0.66f;
                    float lean = (0.36f + (float)rng.NextDouble() * 0.28f) * leanScale;
                    float tipTwist = ((float)rng.NextDouble() - 0.5f) * 0.10f;
                    AddStylizedBroadBlade(verts, norms, uvs, tris, bPos, yaw, h, halfW, lean, tipTwist);
                }
            }

            foliageMesh = new Mesh();
            foliageMesh.name = "SR_StylizedChunkyBrushes";
            foliageMesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            foliageMesh.SetVertices(verts);
            foliageMesh.SetNormals(norms);
            foliageMesh.SetUVs(0, uvs);
            foliageMesh.SetTriangles(tris, 0);
            foliageMesh.RecalculateBounds();
            foliageMesh.UploadMeshData(true);

            baseDecalMesh = new Mesh();
            baseDecalMesh.name = "SR_StylizedBrushBaseDecals";
            baseDecalMesh.indexFormat = baseVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            baseDecalMesh.SetVertices(baseVerts);
            baseDecalMesh.SetNormals(baseNorms);
            baseDecalMesh.SetUVs(0, baseUvs);
            baseDecalMesh.SetTriangles(baseTris, 0);
            baseDecalMesh.RecalculateBounds();
            baseDecalMesh.UploadMeshData(true);
        }

        private static void AddBrushBaseDisc(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 center, float radius)
        {
            const int segs = 6;
            int centerIdx = verts.Count;
            verts.Add(center + Vector3.up * 0.02f);
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                verts.Add(center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segs; i++)
            {
                int curr = centerIdx + 1 + i;
                int next = centerIdx + 1 + ((i + 1) % segs);
                tris.Add(centerIdx);
                tris.Add(next);
                tris.Add(curr);
            }
        }

        private static void AddStylizedBroadBlade(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 basePos, float yaw, float height, float halfWidth, float lean, float tipTwist)
        {
            Vector3 leanDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 side = new Vector3(-leanDir.z, 0f, leanDir.x);

            // Compact 5-vertex curved hand-painted leaf with soft tip droop (3 tris/blade, strictly <= 20,000 verts total)
            int idx = verts.Count;
            float tipDroop = Mathf.Clamp(lean * 0.22f, 0.08f, 0.16f);
            Vector3 p0L = basePos - side * (halfWidth * 0.90f);
            Vector3 p0R = basePos + side * (halfWidth * 0.90f);
            Vector3 p1L = basePos - side * (halfWidth * 1.04f) + Vector3.up * (height * 0.54f) + leanDir * (lean * 0.50f);
            Vector3 p1R = basePos + side * (halfWidth * 1.04f) + Vector3.up * (height * 0.54f) + leanDir * (lean * 0.50f);
            Vector3 pTip = basePos + Vector3.up * (height - tipDroop) + leanDir * lean + side * tipTwist;

            verts.Add(p0L); verts.Add(p0R);
            verts.Add(p1L); verts.Add(p1R);
            verts.Add(pTip);

            Vector3 nBase = (Vector3.up * 0.72f + leanDir * 0.28f).normalized;
            Vector3 nMid = (Vector3.up * 0.86f + leanDir * 0.22f).normalized;
            Vector3 nTip = (Vector3.up * 0.92f + leanDir * 0.14f).normalized;
            norms.Add(nBase); norms.Add(nBase);
            norms.Add(nMid); norms.Add(nMid);
            norms.Add(nTip);

            uvs.Add(new Vector2(0f, 0.00f)); uvs.Add(new Vector2(1f, 0.00f));
            uvs.Add(new Vector2(0f, 0.54f)); uvs.Add(new Vector2(1f, 0.54f));
            uvs.Add(new Vector2(0.5f, 1.00f));

            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
            tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
        }

        private static bool IsInRiverChannelEnvelope(float wx, float wz)
        {
            if (wx < 25f || wx > 135f || wz < 13f || wz > 125f)
            {
                return false;
            }
            float riverBandOffset = Mathf.Abs(((wx - 80.45f) + (wz - 71.43f)) * InvSqrt2);
            return riverBandOffset <= 23.5f;
        }

        /// <summary>
        /// Places subtle damp stone-wall moss pillows & tight cliff-base weeds directly against real Map11
        /// jungle stone walls and recessed riverbanks — strictly excluded from ALL lane roads & walkways
        /// so no artificial grass tufts ever appear on the lane!
        /// </summary>
        private static Mesh BuildFullMapWildEcologyMesh(List<SourceChunk> sourceChunks)
        {
            const int MaxWildVertices = 16000;
            List<Vector3> verts = new List<Vector3>(MaxWildVertices);
            List<Vector3> norms = new List<Vector3>(MaxWildVertices);
            List<Vector2> uvs = new List<Vector2>(MaxWildVertices);
            List<Color> cols = new List<Color>(MaxWildVertices);
            List<int> tris = new List<int>(MaxWildVertices * 2);

            HashSet<long> wallCells = new HashSet<long>();
            HashSet<long> bankCells = new HashSet<long>();
            System.Random rng = new System.Random(11052026);

            for (int c = 0; c < sourceChunks.Count && verts.Count < MaxWildVertices - 64; c++)
            {
                SourceChunk chunk = sourceChunks[c];
                if (chunk.Mesh == null || (chunk.Flags & 2) != 0)
                {
                    continue;
                }

                bool isGround = (chunk.Flags & 1) != 0;
                Vector3[] vArr = chunk.Mesh.vertices;
                Vector3[] nArr = chunk.Mesh.normals;
                if (nArr == null || nArr.Length != vArr.Length)
                {
                    continue;
                }

                int step = isGround ? 4 : 3;
                for (int i = 0; i < vArr.Length && verts.Count < MaxWildVertices - 64; i += step)
                {
                    Vector3 p = vArr[i];
                    Vector3 n = nArr[i];
                    if (p.x < 12f || p.x > 149f || p.z < 4f || p.z > 139f)
                    {
                        continue;
                    }

                    if (!isGround)
                    {
                        // Tightly hug real cliff/stone wall feet ONLY (0.06..0.28m from actual wall face, well clear of lanes)
                        if (p.y >= -0.25f && p.y <= 0.55f && Mathf.Abs(n.y) < 0.50f)
                        {
                            Vector2 outDir = new Vector2(n.x, n.z);
                            if (outDir.sqrMagnitude < 0.12f) continue;
                            outDir.Normalize();

                            float offset = 0.06f + (float)rng.NextDouble() * 0.22f;
                            float wx = p.x + outDir.x * offset;
                            float wz = p.z + outDir.y * offset;
                            if (IsWalkableLaneArea(wx, wz)) continue;

                            long key = CellKey(wx, wz, 2.25f);
                            if (!wallCells.Add(key)) continue;

                            float wy = Mathf.Min(p.y, MidLaneProps3D.SampleGroundY(wx, wz));
                            if (wy < -0.20f || (IsInRiverChannelEnvelope(wx, wz) && p.y < -0.15f)) continue;

                            Vector3 root = new Vector3(wx, wy - 0.02f, wz);
                            double roll = rng.NextDouble();

                            // Tight dark forest moss pillow & low wall-hugging weeds (no bright dots, no tufts on roads)
                            AddMossCushion(verts, norms, uvs, cols, tris, new Vector3(p.x + outDir.x * 0.05f, wy + 0.015f, p.z + outDir.y * 0.05f), rng);
                            if (roll < 0.48)
                            {
                                AddWildWeedClump(verts, norms, uvs, cols, tris, root, rng, 0.56f + (float)rng.NextDouble() * 0.30f);
                            }
                        }
                    }
                    else
                    {
                        // Understated riverbank sedge hugging recessed water margins away from Mid road
                        if (p.y >= -0.60f && p.y <= -0.12f && n.y > 0.58f && IsInRiverChannelEnvelope(p.x, p.z))
                        {
                            if (IsWalkableLaneArea(p.x, p.z)) continue;

                            long key = CellKey(p.x, p.z, 2.8f);
                            if (!bankCells.Add(key)) continue;

                            Vector3 root = new Vector3(p.x, p.y - 0.03f, p.z);
                            AddRiverReedClump(verts, norms, uvs, cols, tris, root, rng);
                        }
                    }
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "SR_FullMapWildEcology";
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>
        /// Keeps ALL lane corridors (full Mid Lane width +/- 7.2m, Top/Bot lanes, and both Base plazas)
        /// 100% clean of wild grass tufts so only Riot's authentic long river brushes flank the river.
        /// </summary>
        private static bool IsWalkableLaneArea(float wx, float wz)
        {
            Vector3 origin = WorldScale.LaneOrigin;
            float dx = wx - origin.x;
            float dz = wz - origin.z;
            float along = (dx + dz) * InvSqrt2;
            float midSide = Mathf.Abs((-dx + dz) * InvSqrt2);

            if (midSide < 7.2f && along > 24f && along < 120f)
            {
                return true;
            }
            if (along < 28f || along > 116f)
            {
                return true;
            }
            if (wx < 22.5f && wz > 44f && wz < 132f) return true;
            if (wz > 123.5f && wx > 20f && wx < 110f) return true;
            if (wz < 17.0f && wx > 48f && wx < 140f) return true;
            if (wx > 133.5f && wz > 18f && wz < 104f) return true;

            return false;
        }

        private static long CellKey(float x, float z, float cellSize)
        {
            int ix = Mathf.FloorToInt(x / cellSize);
            int iz = Mathf.FloorToInt(z / cellSize);
            return ((long)ix << 32) | (uint)iz;
        }

        private static void AddWildWeedClump(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 center, System.Random rng, float scale)
        {
            int blades = 4;
            Color rootCol = new Color(0.06f, 0.14f, 0.08f, 1f);
            Color midCol = new Color(0.11f, 0.22f, 0.10f, 1f);
            Color tipCol = new Color(0.18f, 0.30f, 0.12f, 1f);

            for (int i = 0; i < blades; i++)
            {
                float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                float rOff = (float)rng.NextDouble() * 0.22f * scale;
                Vector3 basePos = center + new Vector3(Mathf.Cos(yaw) * rOff, 0f, Mathf.Sin(yaw) * rOff);
                float h = (0.18f + (float)rng.NextDouble() * 0.24f) * scale;
                float w = (0.024f + (float)rng.NextDouble() * 0.016f) * scale;
                float lean = (0.10f + (float)rng.NextDouble() * 0.16f) * scale;
                AddTaperedBlade(verts, norms, uvs, cols, tris, basePos, yaw, h, w, lean, rootCol, midCol, tipCol);
            }
        }

        private static void AddMossCushion(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 center, System.Random rng)
        {
            const int segs = 6;
            float rx = 0.24f + (float)rng.NextDouble() * 0.22f;
            float rz = 0.20f + (float)rng.NextDouble() * 0.20f;
            float h = 0.05f + (float)rng.NextDouble() * 0.04f;

            Color edgeCol = new Color(0.06f, 0.15f, 0.08f, 1f);
            Color topCol = new Color(0.14f, 0.26f, 0.11f, 1f);

            int topIdx = verts.Count;
            verts.Add(center + Vector3.up * h);
            norms.Add(Vector3.up);
            uvs.Add(new Vector2(0.5f, 0.10f));
            cols.Add(topCol);

            for (int i = 0; i < segs; i++)
            {
                float a = i * (Mathf.PI * 2f / segs);
                float jitter = 0.85f + (float)rng.NextDouble() * 0.28f;
                Vector3 rim = center + new Vector3(Mathf.Cos(a) * rx * jitter, -0.02f, Mathf.Sin(a) * rz * jitter);
                verts.Add(rim);
                norms.Add((new Vector3(Mathf.Cos(a), 0.7f, Mathf.Sin(a))).normalized);
                uvs.Add(new Vector2(0.5f, 0.0f));
                cols.Add(edgeCol);
            }

            for (int i = 0; i < segs; i++)
            {
                int curr = topIdx + 1 + i;
                int next = topIdx + 1 + ((i + 1) % segs);
                tris.Add(topIdx);
                tris.Add(next);
                tris.Add(curr);
            }
        }

        private static void AddRiverReedClump(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 center, System.Random rng)
        {
            int blades = 4;
            Color rootCol = new Color(0.06f, 0.16f, 0.14f, 1f);
            Color midCol = new Color(0.12f, 0.27f, 0.16f, 1f);
            Color tipCol = new Color(0.22f, 0.36f, 0.18f, 1f);

            for (int i = 0; i < blades; i++)
            {
                float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
                float rOff = (float)rng.NextDouble() * 0.24f;
                Vector3 basePos = center + new Vector3(Mathf.Cos(yaw) * rOff, 0f, Mathf.Sin(yaw) * rOff);
                float h = 0.44f + (float)rng.NextDouble() * 0.36f;
                float w = 0.032f + (float)rng.NextDouble() * 0.018f;
                float lean = 0.12f + (float)rng.NextDouble() * 0.18f;
                AddTaperedBlade(verts, norms, uvs, cols, tris, basePos, yaw, h, w, lean, rootCol, midCol, tipCol);
            }
        }

        private static void AddTaperedBlade(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<Color> cols, List<int> tris,
            Vector3 basePos, float yaw, float height, float halfWidth, float lean,
            Color rootCol, Color midCol, Color tipCol)
        {
            Vector3 leanDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 side = new Vector3(-leanDir.z, 0f, leanDir.x);

            int idx = verts.Count;
            Vector3 p0L = basePos - side * halfWidth;
            Vector3 p0R = basePos + side * halfWidth;
            Vector3 p1L = basePos - side * (halfWidth * 0.58f) + Vector3.up * (height * 0.55f) + leanDir * (lean * 0.38f);
            Vector3 p1R = basePos + side * (halfWidth * 0.58f) + Vector3.up * (height * 0.55f) + leanDir * (lean * 0.38f);
            Vector3 pTip = basePos + Vector3.up * height + leanDir * lean;

            verts.Add(p0L); verts.Add(p0R);
            verts.Add(p1L); verts.Add(p1R);
            verts.Add(pTip);

            Vector3 n = (Vector3.up * 0.82f + leanDir * 0.57f).normalized;
            for (int k = 0; k < 5; k++) norms.Add(n);

            uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 0.55f)); uvs.Add(new Vector2(1f, 0.55f));
            uvs.Add(new Vector2(0.5f, 1f));

            cols.Add(rootCol); cols.Add(rootCol);
            cols.Add(midCol); cols.Add(midCol);
            cols.Add(tipCol);

            tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
            tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
        }
    }
}
