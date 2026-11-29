using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Loads the ENTIRE authentic 3D Summoner's Rift Map11 (Top, Mid, Bot, River, Jungle, Baron,
    /// Dragon, Blue & Red Bases + Riot's authentic 3D swaying river/jungle bushes m115) from
    /// Resources/Map3D/sr_full_map11.bytes (GZip-compressed SR3G spatial chunks) paired with all
    /// 114 native full-resolution Riot textures in Resources/Map3D/Tex/*.bytes.
    ///
    /// Each region/material is mounted as an independent MeshRenderer so Unity frustum-culls
    /// offscreen lanes/jungle automatically while allowing full free-camera exploration of the whole map.
    /// </summary>
    public static class MidLaneProps3D
    {
        private sealed class CachedChunk
        {
            public string Name;
            public string MatName;
            public byte Flags; // bit0 = isGround (no shadow cast), bit1 = isBush (RiftBush shader, no shadow cast)
            public bool HasVertexColors;
            public Mesh Mesh;
        }

        private sealed class CachedBatch
        {
            public string Name;
            public Material Material;
            public Mesh Mesh;
            public ShadowCastingMode ShadowMode;
        }

        private static List<CachedChunk> cachedChunks;
        private static List<CachedBatch> cachedBatches;
        private static bool cachedBatchChunkyBrush;
        private static bool cachedBatchHybridShadows;
        private static bool chunksUploadedToGpu;
        private static readonly Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, bool> textureHasAlpha = new Dictionary<string, bool>();
        private static Shader cachedBushShader;
        private static Shader cachedMapShader;
        private static Shader cachedMapCutoutShader;

        private const float InvSqrt2 = 0.70710678f;
        private const float BatchCellSize = 32f;

        // Baked 2D Terrain Heightmap directly rasterized from authentic 3D Map11 ground triangles
        // (exactly mirrors League's 2D NavGrid + Heightmap fake-Z architecture so feet & decals hug every stair, slope & riverbank)
        private const int HeightmapRes = 256;
        private const float HmMinX = 10f;
        private const float HmMaxX = 152f;
        private const float HmMinZ = 0f;
        private const float HmMaxZ = 142f;
        private const float HmMissing = -999f;
        private static float[] bakedHeightmap;

        /// <summary>
        /// Returns the authentic 3D Summoner's Rift walkable ground elevation (in Unity meters)
        /// sampled via bilinear interpolation from the baked Map11 Heightmap, falling back to
        /// analytic terrace elevation before mesh data is loaded.
        /// </summary>
        public static float SampleGroundY(float worldX, float worldZ)
        {
            if (bakedHeightmap != null)
            {
                float u = (worldX - HmMinX) / (HmMaxX - HmMinX) * (HeightmapRes - 1);
                float v = (worldZ - HmMinZ) / (HmMaxZ - HmMinZ) * (HeightmapRes - 1);
                if (u >= 0f && u <= HeightmapRes - 1 && v >= 0f && v <= HeightmapRes - 1)
                {
                    int x0 = Mathf.FloorToInt(u);
                    int z0 = Mathf.FloorToInt(v);
                    int x1 = Mathf.Min(HeightmapRes - 1, x0 + 1);
                    int z1 = Mathf.Min(HeightmapRes - 1, z0 + 1);
                    float tx = u - x0;
                    float tz = v - z0;

                    float h00 = bakedHeightmap[z0 * HeightmapRes + x0];
                    float h10 = bakedHeightmap[z0 * HeightmapRes + x1];
                    float h01 = bakedHeightmap[z1 * HeightmapRes + x0];
                    float h11 = bakedHeightmap[z1 * HeightmapRes + x1];

                    if (h00 > HmMissing + 1f && h10 > HmMissing + 1f && h01 > HmMissing + 1f && h11 > HmMissing + 1f)
                    {
                        float h0 = Mathf.Lerp(h00, h10, tx);
                        float h1 = Mathf.Lerp(h01, h11, tx);
                        return Mathf.Lerp(h0, h1, tz);
                    }
                    // Single-sample fallback near sharp cliff seams
                    float best = Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11));
                    if (best > HmMissing + 1f)
                    {
                        return best;
                    }
                }
            }

            return SampleFallbackTerraceY(worldX, worldZ);
        }

        private static float SampleFallbackTerraceY(float worldX, float worldZ)
        {
            Vector3 origin = WorldScale.LaneOrigin;
            float dx = worldX - origin.x;
            float dz = worldZ - origin.z;
            float along = (dx + dz) * InvSqrt2;
            float side = Mathf.Abs((-dx + dz) * InvSqrt2);

            float terraceY = -0.02f;
            if (along <= 32.0f)
            {
                terraceY = 0.44f;
            }
            else if (along < 39.5f)
            {
                float t = (along - 32.0f) / 7.5f;
                terraceY = Mathf.Lerp(0.44f, -0.02f, t * t * (3f - 2f * t));
            }
            else if (along > 108.5f && along < 118.0f)
            {
                float t = (along - 108.5f) / 9.5f;
                terraceY = Mathf.Lerp(-0.02f, 0.43f, t * t * (3f - 2f * t));
            }
            else if (along >= 118.0f)
            {
                terraceY = 0.43f;
            }

            if (side > 28.0f)
            {
                float edgeFade = Mathf.Clamp01(1f - (side - 28.0f) / 8.0f);
                terraceY *= edgeFade;
            }
            return terraceY;
        }

        private static void BuildTerrainHeightmap(List<CachedChunk> chunks)
        {
            float[] grid = new float[HeightmapRes * HeightmapRes];
            for (int i = 0; i < grid.Length; i++)
            {
                grid[i] = HmMissing;
            }

            float invSpanX = (HeightmapRes - 1) / (HmMaxX - HmMinX);
            float invSpanZ = (HeightmapRes - 1) / (HmMaxZ - HmMinZ);
            float cellStepX = (HmMaxX - HmMinX) / (HeightmapRes - 1);
            float cellStepZ = (HmMaxZ - HmMinZ) / (HeightmapRes - 1);

            for (int c = 0; c < chunks.Count; c++)
            {
                CachedChunk chunk = chunks[c];
                bool isGround = (chunk.Flags & 1) != 0;
                bool isBush = (chunk.Flags & 2) != 0;
                if (isBush || chunk.Mesh == null)
                {
                    continue;
                }

                Vector3[] verts = chunk.Mesh.vertices;
                int[] tris = chunk.Mesh.triangles;

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector3 a = verts[tris[t]];
                    Vector3 b = verts[tris[t + 1]];
                    Vector3 d = verts[tris[t + 2]];

                    // Rasterize all walkable ground tiles plus flat horizontal stone stairs/bridges (y <= 0.65m)
                    float triMaxY = Mathf.Max(a.y, Mathf.Max(b.y, d.y));
                    float triMinY = Mathf.Min(a.y, Mathf.Min(b.y, d.y));
                    if (triMaxY < -2.6f) continue;
                    if (!isGround && (triMaxY > 0.65f || triMinY < -0.20f)) continue;

                    Vector3 triNorm = Vector3.Cross(b - a, d - a);
                    if (triNorm.sqrMagnitude < 1e-8f) continue;
                    triNorm.Normalize();
                    float minUp = isGround ? 0.36f : 0.78f;
                    if (Mathf.Abs(triNorm.y) < minUp) continue;

                    float minX = Mathf.Min(a.x, Mathf.Min(b.x, d.x));
                    float maxX = Mathf.Max(a.x, Mathf.Max(b.x, d.x));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, d.z));
                    float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, d.z));

                    int gx0 = Mathf.Clamp(Mathf.FloorToInt((minX - HmMinX) * invSpanX), 0, HeightmapRes - 1);
                    int gx1 = Mathf.Clamp(Mathf.CeilToInt((maxX - HmMinX) * invSpanX), 0, HeightmapRes - 1);
                    int gz0 = Mathf.Clamp(Mathf.FloorToInt((minZ - HmMinZ) * invSpanZ), 0, HeightmapRes - 1);
                    int gz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - HmMinZ) * invSpanZ), 0, HeightmapRes - 1);

                    float denom = (b.z - d.z) * (a.x - d.x) + (d.x - b.x) * (a.z - d.z);
                    if (Mathf.Abs(denom) < 1e-6f) continue;
                    float invDenom = 1f / denom;

                    for (int gz = gz0; gz <= gz1; gz++)
                    {
                        float pz = HmMinZ + gz * cellStepZ;
                        int row = gz * HeightmapRes;
                        for (int gx = gx0; gx <= gx1; gx++)
                        {
                            float px = HmMinX + gx * cellStepX;
                            float w1 = ((b.z - d.z) * (px - d.x) + (d.x - b.x) * (pz - d.z)) * invDenom;
                            float w2 = ((d.z - a.z) * (px - d.x) + (a.x - d.x) * (pz - d.z)) * invDenom;
                            float w3 = 1f - w1 - w2;
                            if (w1 >= -0.02f && w2 >= -0.02f && w3 >= -0.02f)
                            {
                                float py = w1 * a.y + w2 * b.y + w3 * d.y;
                                if (py > grid[row + gx])
                                {
                                    grid[row + gx] = py;
                                }
                            }
                        }
                    }
                }
            }

            // Fill any tiny seam gaps between spatial chunks with 2-pass neighbor averaging
            float[] scratch = new float[grid.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                Array.Copy(grid, scratch, grid.Length);
                for (int z = 1; z < HeightmapRes - 1; z++)
                {
                    int row = z * HeightmapRes;
                    for (int x = 1; x < HeightmapRes - 1; x++)
                    {
                        if (grid[row + x] > HmMissing + 1f) continue;
                        float sum = 0f;
                        int cnt = 0;
                        float n1 = grid[row + x - 1]; if (n1 > HmMissing + 1f) { sum += n1; cnt++; }
                        float n2 = grid[row + x + 1]; if (n2 > HmMissing + 1f) { sum += n2; cnt++; }
                        float n3 = grid[row - HeightmapRes + x]; if (n3 > HmMissing + 1f) { sum += n3; cnt++; }
                        float n4 = grid[row + HeightmapRes + x]; if (n4 > HmMissing + 1f) { sum += n4; cnt++; }
                        if (cnt > 0) scratch[row + x] = sum / cnt;
                    }
                }
                Array.Copy(scratch, grid, grid.Length);
            }

            bakedHeightmap = grid;
        }

        public static GameObject Build(Transform parent)
        {
            if (!EnsureLoaded())
            {
                return null;
            }

            GameObject root = new GameObject("SummonersRift_FullMap11");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            if (cachedBushShader == null)
            {
                cachedBushShader = Resources.Load<Shader>("Shaders/MobaRiftBush");
                if (cachedBushShader == null)
                {
                    cachedBushShader = Shader.Find("Moba/RiftBush");
                }
            }
            if (cachedMapShader == null)
            {
                cachedMapShader = Resources.Load<Shader>("Shaders/MobaRiotMap");
                if (cachedMapShader == null)
                {
                    cachedMapShader = Shader.Find("Moba/RiotMap");
                }
            }
            if (cachedMapCutoutShader == null)
            {
                cachedMapCutoutShader = Resources.Load<Shader>("Shaders/MobaRiotMapCutout");
                if (cachedMapCutoutShader == null)
                {
                    cachedMapCutoutShader = Shader.Find("Moba/RiotMapCutout");
                }
            }

            Dictionary<string, Material> matPool = new Dictionary<string, Material>();
            Material sharedBushMaterial = null;
            // Cool slate-blue shadows for crisp architectural readability without pitch-black muddiness
            Color riftGroundShade = new Color(0.28f, 0.39f, 0.54f, 1f);
            Color riftPropShade = new Color(0.24f, 0.34f, 0.49f, 1f);
            List<RiftEcology3D.SourceChunk> ecoSources = new List<RiftEcology3D.SourceChunk>(cachedChunks.Count);

            bool useChunkyBrush = GameConfigService.Current.featureFlags.useChunkyStylizedBrush;
            bool useHybridShadows = GameConfigService.Current.featureFlags.useHybridBlobShadows;

            for (int i = 0; i < cachedChunks.Count; i++)
            {
                CachedChunk chunk = cachedChunks[i];
                ecoSources.Add(new RiftEcology3D.SourceChunk { Flags = chunk.Flags, Mesh = chunk.Mesh });
            }

            if (!useChunkyBrush && sharedBushMaterial == null && cachedBushShader != null)
            {
                sharedBushMaterial = new Material(cachedBushShader);
                Texture2D bushTex = LoadMaterialTexture("m115");
                if (bushTex != null) sharedBushMaterial.SetTexture("_BaseMap", bushTex);
            }

            // RULE #4: Build RiftEcology3D FIRST while cachedChunks are still CPU-readable (builds & caches river, chunky brushes & wild foliage).
            RiftEcology3D.Build(root.transform, ecoSources, sharedBushMaterial);

            // WAVE 1C: Combine spatially adjacent same-material Map11 chunks into static batches using 1-Pass Moba/ToonEnv.
            // Cached across matches so subsequent Build() calls never touch non-readable GPU-uploaded source meshes.
            bool rebuildBatches = cachedBatches == null
                || (!chunksUploadedToGpu && (cachedBatchChunkyBrush != useChunkyBrush || cachedBatchHybridShadows != useHybridShadows));
            if (rebuildBatches)
            {
                Dictionary<string, List<CachedChunk>> batchGroups = new Dictionary<string, List<CachedChunk>>();
                Dictionary<string, Material> batchMaterials = new Dictionary<string, Material>();
                Dictionary<string, ShadowCastingMode> batchShadows = new Dictionary<string, ShadowCastingMode>();

                for (int i = 0; i < cachedChunks.Count; i++)
                {
                    CachedChunk chunk = cachedChunks[i];
                    bool isGround = (chunk.Flags & 1) != 0;
                    bool isBush = (chunk.Flags & 2) != 0;

                    if (isBush && useChunkyBrush)
                    {
                        continue;
                    }

                    string poolKey = chunk.MatName + "|" + (chunk.Flags & 7);
                    Material mat;
                    Texture2D loadedTex = LoadMaterialTexture(chunk.MatName);
                    bool hasAlpha = (chunk.Flags & 4) != 0
                        || (textureHasAlpha.TryGetValue(chunk.MatName, out bool alphaFlag) && alphaFlag);
                    if (!matPool.TryGetValue(poolKey, out mat))
                    {
                        if (isBush && cachedBushShader != null)
                        {
                            mat = new Material(cachedBushShader);
                            if (loadedTex != null) mat.SetTexture("_BaseMap", loadedTex);
                            mat.SetFloat("_OpaqueMode", 0.0f);
                            mat.SetColor("_BaseColor", new Color(0.76f, 0.86f, 0.64f, 1f));
                            mat.SetFloat("_Cutoff", 0.24f);
                        }
                        else if (cachedMapShader != null)
                        {
                            // STEP-06D + STAGE4: Use Early-Z pure opaque Moba/RiotMap for opaque ground/architecture,
                            // and Moba/RiotMapCutout only for real alpha-cutout decals/foliage.
                            Shader chosenMapShader = (hasAlpha && cachedMapCutoutShader != null) ? cachedMapCutoutShader : cachedMapShader;
                            mat = new Material(chosenMapShader);
                            if (loadedTex != null) mat.SetTexture("_BaseMap", loadedTex);
                            if (hasAlpha)
                            {
                                mat.EnableKeyword("_ALPHATEST_ON");
                                mat.renderQueue = (int)RenderQueue.AlphaTest;
                            }
                            mat.SetColor("_BaseColor", Color.white);
                            mat.SetColor("_ShadeColor", isGround ? riftGroundShade : riftPropShade);
                            mat.SetFloat("_Cutoff", hasAlpha ? 0.45f : 0.0f);
                            mat.SetFloat("_ShadowDepth", isGround ? 0.44f : 0.50f);
                            mat.SetFloat("_RiverBedEnhance", isGround ? 1.0f : 0.0f);
                            mat.SetFloat("_VertexColorWeight", chunk.HasVertexColors ? (isGround ? 0.85f : 0.82f) : 0.0f);
                            mat.enableInstancing = true;
                        }
                        else
                        {
                            mat = new Material(ToonMaterials.ToonEnv);
                            if (loadedTex != null) mat.SetTexture("_BaseMap", loadedTex);
                            if (hasAlpha)
                            {
                                mat.EnableKeyword("_ALPHATEST_ON");
                                mat.renderQueue = (int)RenderQueue.AlphaTest;
                            }
                            mat.SetColor("_BaseColor", Color.white);
                            mat.SetColor("_ShadeColor", isGround ? riftGroundShade : riftPropShade);
                            mat.SetFloat("_Cutoff", hasAlpha ? 0.48f : (isGround ? 0.01f : 0.42f));
                            mat.SetFloat("_ShadowDepth", isGround ? 0.50f : 0.54f);
                            mat.SetFloat("_RimStrength", 0.0f);
                            mat.SetFloat("_SpecularStrength", 0.0f);
                            mat.SetFloat("_RiverBedEnhance", isGround ? 1.0f : 0.0f);
                            mat.enableInstancing = true;
                        }
                        matPool[poolKey] = mat;
                    }

                    bool isFlatAlphaDecal = hasAlpha && (isGround || chunk.MatName == "m046" || chunk.MatName == "m047" || chunk.MatName == "m008" || chunk.MatName == "m009");
                    ShadowCastingMode shadowMode = (useHybridShadows || isGround || isBush || isFlatAlphaDecal) ? ShadowCastingMode.Off : ShadowCastingMode.On;

                    Vector3 center = chunk.Mesh != null ? chunk.Mesh.bounds.center : Vector3.zero;
                    int cellX = Mathf.FloorToInt(center.x / BatchCellSize);
                    int cellZ = Mathf.FloorToInt(center.z / BatchCellSize);
                    string batchKey = poolKey + "|" + cellX + "|" + cellZ + "|" + (shadowMode == ShadowCastingMode.On ? "1" : "0");

                    List<CachedChunk> group;
                    if (!batchGroups.TryGetValue(batchKey, out group))
                    {
                        group = new List<CachedChunk>(4);
                        batchGroups[batchKey] = group;
                        batchMaterials[batchKey] = mat;
                        batchShadows[batchKey] = shadowMode;
                    }
                    group.Add(chunk);
                }

                List<CachedBatch> builtBatches = new List<CachedBatch>(batchGroups.Count);
                foreach (KeyValuePair<string, List<CachedChunk>> kvp in batchGroups)
                {
                    List<CachedChunk> group = kvp.Value;
                    Material mat = batchMaterials[kvp.Key];
                    ShadowCastingMode shadowMode = batchShadows[kvp.Key];

                    if (group.Count == 1)
                    {
                        builtBatches.Add(new CachedBatch
                        {
                            Name = group[0].Name,
                            Material = mat,
                            Mesh = group[0].Mesh,
                            ShadowMode = shadowMode
                        });
                    }
                    else
                    {
                        CombineInstance[] combines = new CombineInstance[group.Count];
                        int totalVerts = 0;
                        for (int k = 0; k < group.Count; k++)
                        {
                            combines[k].mesh = group[k].Mesh;
                            combines[k].transform = Matrix4x4.identity;
                            if (group[k].Mesh != null) totalVerts += group[k].Mesh.vertexCount;
                        }
                        Mesh combinedMesh = new Mesh();
                        combinedMesh.name = "SR_Batch_" + group[0].MatName + "_" + group.Count;
                        combinedMesh.indexFormat = totalVerts > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                        combinedMesh.CombineMeshes(combines, true, false);
                        combinedMesh.RecalculateBounds();
                        combinedMesh.UploadMeshData(true);

                        builtBatches.Add(new CachedBatch
                        {
                            Name = combinedMesh.name,
                            Material = mat,
                            Mesh = combinedMesh,
                            ShadowMode = shadowMode
                        });
                    }
                }

                cachedBatches = builtBatches;
                cachedBatchChunkyBrush = useChunkyBrush;
                cachedBatchHybridShadows = useHybridShadows;

                // RULE #4: Free CPU-side vertex buffers on WebGL WASM Heap ONLY AFTER Heightmap, RiftEcology3D & CombineMeshes complete.
                if (!chunksUploadedToGpu)
                {
                    for (int i = 0; i < cachedChunks.Count; i++)
                    {
                        if (cachedChunks[i].Mesh != null && cachedChunks[i].Mesh.isReadable)
                        {
                            cachedChunks[i].Mesh.UploadMeshData(true);
                        }
                    }
                    chunksUploadedToGpu = true;
                }
            }

            for (int i = 0; i < cachedBatches.Count; i++)
            {
                CachedBatch batch = cachedBatches[i];
                GameObject go = new GameObject(batch.Name);
                go.transform.SetParent(root.transform, false);
                go.isStatic = true;
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = batch.Mesh;

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = batch.Material;
                mr.shadowCastingMode = batch.ShadowMode;
                mr.receiveShadows = true;
            }

            return root;
        }

        private static bool EnsureLoaded()
        {
            if (cachedChunks != null && cachedChunks.Count > 0)
            {
                return true;
            }

            bool wantAtlas = GameConfigService.Current.featureFlags.useMap11TextureAtlas;
            TextAsset asset = wantAtlas ? Resources.Load<TextAsset>("Map3D/sr_full_map11_atlas") : null;
            if (asset == null || asset.bytes == null || asset.bytes.Length < 12)
            {
                asset = Resources.Load<TextAsset>("Map3D/sr_full_map11");
            }
            if (asset == null || asset.bytes == null || asset.bytes.Length < 12)
            {
                Debug.LogWarning("MidLaneProps3D: Missing Resources/Map3D/sr_full_map11.bytes");
                return false;
            }

            using (MemoryStream compressed = new MemoryStream(asset.bytes))
            using (GZipStream gzip = new GZipStream(compressed, CompressionMode.Decompress))
            using (MemoryStream raw = new MemoryStream())
            {
                gzip.CopyTo(raw);
                raw.Position = 0;

                using (BinaryReader br = new BinaryReader(raw))
                {
                    byte[] magic = br.ReadBytes(4);
                    bool isSr3g = magic.Length == 4 && magic[0] == 'S' && magic[1] == 'R' && magic[2] == '3' && magic[3] == 'G';
                    bool isSr3c = magic.Length == 4 && magic[0] == 'S' && magic[1] == 'R' && magic[2] == '3' && magic[3] == 'C';
                    if (!isSr3g && !isSr3c)
                    {
                        Debug.LogWarning("MidLaneProps3D: Invalid SR3G/SR3C header");
                        return false;
                    }

                    int chunkCount = (int)br.ReadUInt32();
                    List<CachedChunk> chunks = new List<CachedChunk>(chunkCount);
                    const float InvNorm = 1f / 32767f;

                    for (int c = 0; c < chunkCount; c++)
                    {
                        int nameLen = br.ReadUInt16();
                        string chunkName = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                        int matLen = br.ReadUInt16();
                        string matName = Encoding.UTF8.GetString(br.ReadBytes(matLen));
                        byte flags = br.ReadByte();
                        int vertCount = (int)br.ReadUInt32();
                        int indexCount = (int)br.ReadUInt32();

                        Vector3[] vertices = new Vector3[vertCount];
                        Vector3[] normals = new Vector3[vertCount];
                        Vector2[] uvs = new Vector2[vertCount];
                        Color32[] colors = isSr3c ? new Color32[vertCount] : null;
                        for (int i = 0; i < vertCount; i++)
                        {
                            float px = br.ReadSingle();
                            float py = br.ReadSingle();
                            float pz = br.ReadSingle();
                            float nx = br.ReadInt16() * InvNorm;
                            float ny = br.ReadInt16() * InvNorm;
                            float nz = br.ReadInt16() * InvNorm;
                            float u = br.ReadSingle();
                            float v = br.ReadSingle();
                            vertices[i] = new Vector3(px, py, pz);
                            normals[i] = new Vector3(nx, ny, nz);
                            uvs[i] = new Vector2(u, v);
                            if (isSr3c)
                            {
                                byte cr = br.ReadByte();
                                byte cg = br.ReadByte();
                                byte cb = br.ReadByte();
                                byte ca = br.ReadByte();
                                colors[i] = new Color32(cr, cg, cb, ca);
                            }
                        }

                        int[] indices = new int[indexCount];
                        for (int k = 0; k < indexCount; k++)
                        {
                            indices[k] = (int)br.ReadUInt32();
                        }

                        // Apply >=60-degree Smooth Normals on non-ground 3D props (pine trees, cliffs, stonework)
                        // to eliminate harsh origami/flat-shaded polygon facets while preserving sharp architectural edges.
                        if ((flags & 1) == 0 && (flags & 2) == 0 && vertCount > 3 && vertCount <= 48000)
                        {
                            SmoothChunkNormals(vertices, normals, 60f);
                        }

                        Mesh mesh = new Mesh();
                        mesh.name = "SR_" + chunkName;
                        mesh.indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                        mesh.vertices = vertices;
                        mesh.normals = normals;
                        mesh.uv = uvs;
                        if (isSr3c)
                        {
                            mesh.colors32 = colors;
                        }
                        mesh.SetTriangles(indices, 0, true);
                        mesh.RecalculateBounds();

                        chunks.Add(new CachedChunk
                        {
                            Name = chunkName,
                            MatName = matName,
                            Flags = flags,
                            HasVertexColors = isSr3c,
                            Mesh = mesh
                        });
                    }

                    cachedChunks = chunks;
                    BuildTerrainHeightmap(chunks);
                    return chunks.Count > 0;
                }
            }
        }

        /// <summary>
        /// Blends coincident vertex normals within the angle threshold (default 60 deg) so pine trees,
        /// boulders, and rock walls shade with smooth hand-painted curvature instead of flat faceted polygons.
        /// </summary>
        private static void SmoothChunkNormals(Vector3[] vertices, Vector3[] normals, float angleThresholdDeg)
        {
            float cosThreshold = Mathf.Cos(angleThresholdDeg * Mathf.Deg2Rad);
            Dictionary<long, List<int>> buckets = new Dictionary<long, List<int>>(vertices.Length / 2);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 p = vertices[i];
                long qx = (long)Mathf.RoundToInt(p.x * 200f) + 524288L;
                long qy = (long)Mathf.RoundToInt(p.y * 200f) + 524288L;
                long qz = (long)Mathf.RoundToInt(p.z * 200f) + 524288L;
                long key = (qx << 40) ^ (qy << 20) ^ qz;
                List<int> list;
                if (!buckets.TryGetValue(key, out list))
                {
                    list = new List<int>(4);
                    buckets[key] = list;
                }
                list.Add(i);
            }

            Vector3[] smoothed = new Vector3[normals.Length];
            Array.Copy(normals, smoothed, normals.Length);
            foreach (List<int> group in buckets.Values)
            {
                int count = group.Count;
                if (count < 2) continue;
                for (int a = 0; a < count; a++)
                {
                    int idxA = group[a];
                    Vector3 nA = normals[idxA];
                    Vector3 sum = nA;
                    for (int b = 0; b < count; b++)
                    {
                        if (a == b) continue;
                        Vector3 nB = normals[group[b]];
                        if (Vector3.Dot(nA, nB) >= cosThreshold)
                        {
                            sum += nB;
                        }
                    }
                    smoothed[idxA] = sum.sqrMagnitude > 1e-6f ? sum.normalized : nA;
                }
            }
            Array.Copy(smoothed, normals, normals.Length);
        }

        private static Texture2D LoadMaterialTexture(string matName)
        {
            if (string.IsNullOrEmpty(matName))
            {
                return null;
            }
            Texture2D cached;
            if (textureCache.TryGetValue(matName, out cached))
            {
                return cached;
            }

            bool isAtlas = matName.StartsWith("atlas_", StringComparison.Ordinal);
            TextAsset asset = Resources.Load<TextAsset>(isAtlas ? ("Map3D/Atlas/" + matName) : ("Map3D/Tex/" + matName));
            if (asset == null || asset.bytes == null || asset.bytes.Length == 0)
            {
                textureCache[matName] = null;
                return null;
            }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.name = "SR_" + matName;
            if (!ImageConversion.LoadImage(tex, asset.bytes, false))
            {
                UnityEngine.Object.Destroy(tex);
                textureCache[matName] = null;
                return null;
            }
            if (isAtlas)
            {
                // Atlas alpha mode is pre-baked into name/flags so we NEVER pull 64MB back to CPU with GetPixels32!
                textureHasAlpha[matName] = matName.IndexOf("_alpha_", StringComparison.Ordinal) >= 0;
                tex.wrapMode = TextureWrapMode.Clamp;
            }
            else
            {
                // Detect whether this texture carries real transparency (alpha decals / foliage atlases) before uploading non-readable
                Color32[] pixels = tex.GetPixels32();
                bool foundTransparent = false;
                int step = Mathf.Max(1, pixels.Length / 2048);
                for (int p = 0; p < pixels.Length; p += step)
                {
                    if (pixels[p].a < 180)
                    {
                        foundTransparent = true;
                        break;
                    }
                }
                textureHasAlpha[matName] = foundTransparent;
                // Native Riot Map11 UVs tile seamlessly beyond [0, 1]
                tex.wrapMode = TextureWrapMode.Repeat;
            }
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.mipMapBias = -0.35f;
            // Free CPU-side pixel buffer immediately (makeNoLongerReadable: true) to save WASM Heap RAM!
            tex.Apply(true, true);
            textureCache[matName] = tex;
            return tex;
        }
    }
}
