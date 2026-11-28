using System.Collections.Generic;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Mặt đất và công trình Summoner's Rift 3D hoàn chỉnh:
    /// Nền địa hình mở rộng liền mạch hòa vào sương mù khí quyển,
    /// nhà chính Nexus và nhà lính Inhibitor 3D của cả 2 phe Xanh / Đỏ với hiệu ứng chuyển động và pha lê ma thuật,
    /// bệ hồi máu có vòng xoáy năng lượng và hiệu ứng ánh sáng.
    /// </summary>
    public sealed class PixelMap : MonoBehaviour
    {
        /// <summary>Kích thước tranh mặt đất (điểm ảnh), khớp ground_mid.json do bake-midlane.py xuất ra.</summary>
        public const float MapWidthPixels = 3218f;
        public const float MapHeightPixels = 2369f;
        public const float PixelsPerMeterAcross = 20f;

        /// <summary>Số điểm ảnh mỗi mét theo chiều sâu: 20 nhân sin của góc nghiêng camera.</summary>
        public static readonly float PixelsPerMeterDeep = PixelView.PixelsPerMeter * PixelView.SinPitch;

        /// <summary>Điểm ảnh của gốc hành lang (luật chơi 0, 0) trên tranh, khớp với tools/art/bake-midlane.py.</summary>
        public const float LaneOriginPixelX = 590.71f;
        public const float LaneOriginPixelY = 2028.8f;

        private readonly List<Object> created = new List<Object>();

        /// <summary>Điểm ảnh ngang của tranh sang tọa độ X của thế giới (mét).</summary>
        public static float PixelToWorldX(float pixelX)
        {
            return pixelX / PixelsPerMeterAcross;
        }

        /// <summary>Điểm ảnh dọc của tranh (tính từ trên xuống) sang tọa độ Z của thế giới (mét): đáy tranh là Z bằng 0.</summary>
        public static float PixelToWorldZ(float pixelY)
        {
            return (MapHeightPixels - pixelY) / PixelsPerMeterDeep;
        }

        public static PixelMap Build(Transform parent, Color blueTeam, Color redTeam)
        {
            GameObject root = new GameObject("PixelMap");
            root.transform.SetParent(parent, false);
            PixelMap map = root.AddComponent<PixelMap>();
            map.BuildTerrainSkirt();
            // Load the ENTIRE authentic 3D Summoner's Rift Map11 (all 3 lanes, jungle, river, bases & 3D swaying bushes m115).
            // No flat 2D ground backdrop, no artificial river plane, and no fake mid-lane brush tufts!
            MidLaneProps3D.Build(map.transform);
            map.BuildStructures();
            map.BuildMidLaneBraziers();
            map.BuildBaseGateBarriers();
            map.AddFountainEffects(MapLayout.FountainOf(Team.Blue), blueTeam);
            map.AddFountainEffects(MapLayout.FountainOf(Team.Red), redTeam);
            return map;
        }

        private void OnDestroy()
        {
            foreach (Object item in created)
            {
                if (item != null)
                {
                    Destroy(item);
                }
            }
        }

        /// <summary>
        /// Nền đất bao quanh rộng lớn để mặt sân trải dài tự nhiên vào sương mù khí quyển, xóa bỏ hoàn toàn góc cạnh viền đen.
        /// </summary>
        private void BuildTerrainSkirt()
        {
            float minX = -120f;
            float maxX = MapWidthPixels / PixelsPerMeterAcross + 120f;
            float minZ = -100f;
            float maxZ = MapHeightPixels / PixelsPerMeterDeep + 120f;

            Mesh mesh = new Mesh();
            mesh.name = "TerrainSkirt";
            mesh.vertices = new Vector3[]
            {
                new Vector3(minX, -8.5f, minZ),
                new Vector3(maxX, -8.5f, minZ),
                new Vector3(maxX, -8.5f, maxZ),
                new Vector3(minX, -8.5f, maxZ)
            };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(10f, 0f),
                new Vector2(10f, 10f),
                new Vector2(0f, 10f)
            };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            created.Add(mesh);

            GameObject skirt = new GameObject("TerrainSkirt");
            skirt.transform.SetParent(transform, false);
            skirt.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = skirt.AddComponent<MeshRenderer>();
            Material material = new Material(ToonMaterials.ToonEnv);
            material.SetColor("_BaseColor", new Color(13f / 255f, 22f / 255f, 26f / 255f, 1f));
            material.enableInstancing = true;
            created.Add(material);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Trải tranh mặt đất lên tấm phẳng: góc trái dưới của tranh ở gốc thế giới, cạnh trên của tranh hướng về phía xa (Z dương).</summary>
        private void BuildGround()
        {
            Texture2D art = PixelArt.Get("ground_mid");
            if (art == null)
            {
                Debug.LogWarning("Thiếu tranh mặt đất Resources/PixelArt/ground_mid.");
                return;
            }
            art.filterMode = FilterMode.Trilinear;
            art.anisoLevel = 16;
            art.mipMapBias = -0.10f;

            float width = MapWidthPixels / PixelsPerMeterAcross;
            float depth = MapHeightPixels / PixelsPerMeterDeep;
            Mesh mesh = new Mesh();
            mesh.name = "PixelGround";
            // Place 2D baked surround plane below the deepest 3D river bed (-1.27m) so the authentic 3D river
            // bed & banks are never clipped or shadowed into black bands by the flat 2D backdrop.
            mesh.vertices = new Vector3[]
            {
                new Vector3(0f, -1.45f, 0f), new Vector3(width, -1.45f, 0f), new Vector3(width, -1.45f, depth), new Vector3(0f, -1.45f, depth)
            };
            mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            created.Add(mesh);

            GameObject ground = new GameObject("Ground");
            ground.transform.SetParent(transform, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = ground.AddComponent<MeshRenderer>();
            Material material = new Material(PixelQuads.GroundMaterial);
            material.SetTexture("_MainTex", art);
            created.Add(material);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        /// <summary>
        /// Places a shimmering translucent 3D river surface at y = -0.52m spanning the Mid-lane river valley.
        /// Because Mid Lane sits at y = -0.01m while the river bed dips to y = -1.27m, the water naturally
        /// hugs both recessed river channels beneath the bridges and stone banks like official Summoner's Rift.
        /// </summary>
        private void BuildRiverWater()
        {
            Shader waterShader = Resources.Load<Shader>("Shaders/MobaRiverWater");
            if (waterShader == null)
            {
                waterShader = Shader.Find("Moba/RiverWater");
            }
            if (waterShader == null)
            {
                return;
            }
            const float waterY = -0.45f;
            float halfLength = 26f;  // along Mid axis (centered at Mid 7200)
            float halfSpan = 56f;    // across river axis (Top-left to Bot-right)

            Vector3 p00 = WorldScale.ToWorld(MapLayout.Length * 0.5f - halfLength * WorldScale.UnitsPerMeter, -halfSpan * WorldScale.UnitsPerMeter);
            Vector3 p10 = WorldScale.ToWorld(MapLayout.Length * 0.5f + halfLength * WorldScale.UnitsPerMeter, -halfSpan * WorldScale.UnitsPerMeter);
            Vector3 p11 = WorldScale.ToWorld(MapLayout.Length * 0.5f + halfLength * WorldScale.UnitsPerMeter, halfSpan * WorldScale.UnitsPerMeter);
            Vector3 p01 = WorldScale.ToWorld(MapLayout.Length * 0.5f - halfLength * WorldScale.UnitsPerMeter, halfSpan * WorldScale.UnitsPerMeter);
            p00.y = p10.y = p11.y = p01.y = waterY;

            Mesh mesh = new Mesh();
            mesh.name = "MidRiverWater";
            mesh.vertices = new Vector3[] { p00, p10, p11, p01 };
            mesh.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            created.Add(mesh);

            GameObject waterObj = new GameObject("MidRiverWater");
            waterObj.transform.SetParent(transform, false);
            waterObj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = waterObj.AddComponent<MeshRenderer>();
            Material mat = new Material(waterShader);
            created.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Official Map 11 Riot coordinates of Mid Lane center (matching build_clean_map_45.py)
        private const float RiotMidCenterX = 7400.72f;
        private const float RiotMidCenterZ = 7453.62f;
        private const float InvSqrt2 = 0.70710678f;

        /// <summary>
        /// Converts official Riot Summoner's Rift (Map 11) coordinates into Unity world coordinates
        /// aligned 1:1 along the true 45-degree Mid Lane axis so lanes pass straight through both base gates.
        /// </summary>
        public static Vector3 RiotToWorld(float riotX, float riotZ)
        {
            float rx = riotX - RiotMidCenterX;
            float rz = riotZ - RiotMidCenterZ;
            float alongUnits = (rx + rz) * InvSqrt2 + MapLayout.Length * 0.5f;
            float sideUnits = (-rx + rz) * InvSqrt2;
            return WorldScale.ToWorld(alongUnits, sideUnits);
        }

        private void SpawnFixedStructure(string holderName, string modelName, float riotX, float riotZ, float facingRadians)
        {
            GameObject holder = new GameObject(holderName);
            holder.transform.SetParent(transform, false);
            Vector3 pos = RiotToWorld(riotX, riotZ);
            pos.y = MidLaneProps3D.SampleGroundY(pos.x, pos.z);
            holder.transform.position = pos;
            holder.transform.rotation = WorldScale.ToRotation(facingRadians);
            LolModel model = LolModel.Create(holder.transform, modelName);
            if (model != null)
            {
                bool isRed = modelName.EndsWith("red");
                if (modelName.Contains("inhibitor_"))
                {
                    holder.transform.localScale = Vector3.one;
                    AddCrystalGlow(holder.transform, isRed, 2.2f, 6.4f, 2.1f);
                    ContactShadowBatcher.Register(holder.transform, 2.95f, 2.55f, 1.6f, 0.78f);
                }
                else if (modelName.Contains("turret_"))
                {
                    holder.transform.localScale = Vector3.one;
                    AddCrystalGlow(holder.transform, isRed, 4.2f, 5.2f, 1.4f);
                    ContactShadowBatcher.Register(holder.transform, 2.65f, 2.15f, 2.6f, 0.82f);
                }
                model.Play("idle", false);
            }
        }

        private static void AddCrystalGlow(Transform parent, bool isRed, float height, float range, float intensity)
        {
            // STEP-06A: Skip 16 offscreen decorative side-lane point lights to eliminate URP _ADDITIONAL_LIGHTS per-pixel overhead.
        }

        /// <summary>
        /// Places smooth arched Hextech energy barriers across the 4 official Blue & Red base wall gates (matching Image #3).
        /// </summary>
        private void BuildBaseGateBarriers()
        {
            Color blueGate = new Color(0.24f, 0.78f, 1.0f);
            Color redGate = new Color(1.0f, 0.24f, 0.22f);
            // Exact Map11 wall gate gaps measured between the stone gate brazier pillars, bowing slightly outward
            SpawnGateBarrier("BlueGate_Top", new Vector3(31.05f, 1.0f, 45.02f), new Vector3(36.44f, 1.0f, 44.40f), blueGate, 1f);
            SpawnGateBarrier("BlueGate_Bot", new Vector3(53.78f, 1.0f, 27.31f), new Vector3(55.04f, 1.0f, 21.92f), blueGate, 1f);
            SpawnGateBarrier("RedGate_Top", new Vector3(106.12f, 1.0f, 120.89f), new Vector3(107.32f, 1.0f, 115.49f), redGate, -1f);
            SpawnGateBarrier("RedGate_Bot", new Vector3(124.72f, 1.0f, 98.98f), new Vector3(130.17f, 1.0f, 97.74f), redGate, -1f);
        }

        private void SpawnGateBarrier(string name, Vector3 a, Vector3 b, Color color, float bowSign)
        {
            Vector3 mid = (a + b) * 0.5f;
            mid.y = MidLaneProps3D.SampleGroundY(mid.x, mid.z) + 0.08f;
            Vector3 diff = b - a;
            diff.y = 0f;
            float span = Mathf.Max(2f, diff.magnitude * 0.82f);
            Vector3 axis = diff.normalized;
            Vector3 outward = new Vector3(-axis.z, 0f, axis.x) * bowSign;

            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = mid;

            // Curved 8-segment translucent energy curtain matching Image #3's gentle outward arc
            const int segs = 8;
            const float h = 1.45f;
            const float bow = 0.65f;
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            int[] tris = new int[segs * 12];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float t = (u - 0.5f) * span;
                float curve = Mathf.Sin(u * Mathf.PI) * bow;
                Vector3 p = axis * t + outward * curve;
                verts[i * 2] = p;
                verts[i * 2 + 1] = p + Vector3.up * h;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;
                // Double-sided quad strip
                tris[ti++] = v0; tris[ti++] = v2; tris[ti++] = v3;
                tris[ti++] = v0; tris[ti++] = v3; tris[ti++] = v1;
                tris[ti++] = v0; tris[ti++] = v3; tris[ti++] = v2;
                tris[ti++] = v0; tris[ti++] = v1; tris[ti++] = v3;
            }

            Mesh mesh = new Mesh();
            mesh.name = name + "_Mesh";
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            created.Add(mesh);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(PixelQuads.AdditiveMaterial);
            mat.SetTexture("_MainTex", PixelFxSheets.BaseGateEnergy(color));
            mat.SetColor("_Tint", color);
            mat.SetFloat("_TintAmount", 0.35f);
            created.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>
        /// Spawns the 16 decorative outer-lane structures (Top & Bot T1/T2/T3 + Inhibitors) locked to their exact
        /// Summoner's Rift sockets. All 14 Mid-lane structures (T1, T2, T3, Inhibitor, 2 Nexus Turrets, Nexus for both teams)
        /// are spawned dynamically from server snapshots by MatchView with live health bars, invulnerability shields, and destruction states.
        /// </summary>
        private void BuildStructures()
        {
            // --- Blue Team (Order) Side Lanes (exact Riot Map11 coordinates + Season 2026 Demacia/Petricite models) ---
            SpawnFixedStructure("Inhibitor_Blue_Top", "sr_inhibitor_blue", 1169.28f, 3573.22f, Mathf.PI * 0.25f);
            SpawnFixedStructure("Inhibitor_Blue_Bot", "sr_inhibitor_blue", 3454.88f, 1241.76f, -Mathf.PI * 0.25f);

            SpawnFixedStructure("Turret_Blue_TopT3", "sr_turret_blue", 1169f, 4287f, Mathf.PI * 0.25f);
            SpawnFixedStructure("Turret_Blue_TopT2", "sr_turret_blue", 1512f, 6699f, Mathf.PI * 0.25f);
            SpawnFixedStructure("Turret_Blue_TopT1", "sr_turret_blue", 981f, 10441f, Mathf.PI * 0.25f);

            SpawnFixedStructure("Turret_Blue_BotT3", "sr_turret_blue", 4281f, 1253f, -Mathf.PI * 0.25f);
            SpawnFixedStructure("Turret_Blue_BotT2", "sr_turret_blue", 6919f, 1483f, -Mathf.PI * 0.25f);
            SpawnFixedStructure("Turret_Blue_BotT1", "sr_turret_blue", 10504f, 1029f, -Mathf.PI * 0.25f);

            // --- Red Team (Chaos) Side Lanes (exact Riot Map11 coordinates + Season 2026 models) ---
            SpawnFixedStructure("Inhibitor_Red_Top", "sr_inhibitor_red", 11261f, 13676f, Mathf.PI * 0.75f);
            SpawnFixedStructure("Inhibitor_Red_Bot", "sr_inhibitor_red", 13598.14f, 11316.13f, -Mathf.PI * 0.75f);

            SpawnFixedStructure("Turret_Red_TopT3", "sr_turret_red", 10481f, 13650f, Mathf.PI * 0.75f);
            SpawnFixedStructure("Turret_Red_TopT2", "sr_turret_red", 7943f, 13411f, Mathf.PI * 0.75f);
            SpawnFixedStructure("Turret_Red_TopT1", "sr_turret_red", 4318f, 13875f, Mathf.PI * 0.75f);

            SpawnFixedStructure("Turret_Red_BotT3", "sr_turret_red", 13624f, 10572f, -Mathf.PI * 0.75f);
            SpawnFixedStructure("Turret_Red_BotT2", "sr_turret_red", 13327f, 8226f, -Mathf.PI * 0.75f);
            SpawnFixedStructure("Turret_Red_BotT1", "sr_turret_red", 13866f, 4505f, -Mathf.PI * 0.75f);
        }

        /// <summary>
        /// Builds the two interactive 3D mid-lane river brush patches matching MapLayout.BrushIndexAt coordinates.
        /// Champions stepping inside these foliage clusters gain stealth from enemy vision.
        /// </summary>
        private void BuildRiverBrushes()
        {
            BuildBrushPatch("RiverBrush_Top", MapLayout.RiverBrushCenter(1), 17);
            BuildBrushPatch("RiverBrush_Bot", MapLayout.RiverBrushCenter(2), 31);
        }

        private void BuildBrushPatch(string name, Vec2 center, int seed)
        {
            GameObject patch = new GameObject(name);
            patch.transform.SetParent(transform, false);

            // Load authentic hand-painted Summoner's Rift foliage extracted from Map11 (4x_base_south_foliage).
            Texture2D leafTex = LolModel.LoadTexture("sr_bush_foliage");
            if (leafTex == null)
            {
                leafTex = BuildBrushLeafTexture();
                created.Add(leafTex);
            }

            Material leafMat = new Material(PixelQuads.SpriteMaterial);
            leafMat.SetTexture("_MainTex", leafTex);
            leafMat.SetColor("_Tint", new Color(0.32f, 0.44f, 0.18f, 1f));
            leafMat.SetFloat("_TintAmount", 0.30f);
            leafMat.SetFloat("_Dither", 0.04f);
            created.Add(leafMat);

            Mesh tuftMesh = BuildGrassTuftMesh();
            created.Add(tuftMesh);

            // Soft ground contact shadow beneath the brush cluster hugging the natural grassy river bank.
            float bankBias = Mathf.Sign(center.Y) * 82f;
            Vector3 patchCenter = WorldScale.ToWorld(center.X, center.Y + bankBias);
            Texture2D[] shadowFrames = PixelFxSheets.Shadow(34);
            EffectSprite.Spawn(patch.transform, shadowFrames, patchCenter + new Vector3(0f, 0.02f, 0f),
                1f, -1f, true, true, true);

            System.Random rng = new System.Random(seed);
            int count = 16;
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / (count - 1) * 2f - 1f;
                float along = center.X + u * (MapLayout.BrushHalfLengthX - 14f) + (float)(rng.NextDouble() * 2.0 - 1.0) * 16f;
                float curve = (1f - u * u) * 20f * Mathf.Sign(center.Y);
                float side = center.Y + bankBias + curve + (float)(rng.NextDouble() * 2.0 - 1.0) * 38f;
                Vector3 pos = WorldScale.ToWorld(along, side);

                GameObject tuft = new GameObject("Tuft_" + i);
                tuft.transform.SetParent(patch.transform, false);
                tuft.transform.position = pos + new Vector3(0f, 0.01f, 0f);
                float baseYaw = (float)(rng.NextDouble() * 360.0);
                tuft.transform.rotation = Quaternion.Euler(0f, baseYaw, 0f);
                float edgeTaper = 1f - 0.28f * u * u;
                float sx = (0.85f + (float)rng.NextDouble() * 0.42f) * edgeTaper;
                float sy = (0.72f + (float)rng.NextDouble() * 0.34f) * edgeTaper;
                tuft.transform.localScale = new Vector3(sx, sy, sx);

                tuft.AddComponent<MeshFilter>().sharedMesh = tuftMesh;
                MeshRenderer mr = tuft.AddComponent<MeshRenderer>();
                mr.sharedMaterial = leafMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                BrushSway sway = tuft.AddComponent<BrushSway>();
                sway.Init(baseYaw, (float)(rng.NextDouble() * Mathf.PI * 2.0), 1.4f + (float)rng.NextDouble() * 0.5f);
            }
        }

        /// <summary>
        /// Places warm flickering flame glows on the two iconic Summoner's Rift mid-lane stone braziers
        /// matching the official ability preview lighting.
        /// </summary>
        private void BuildMidLaneBraziers()
        {
            Vector3[] bowls = new Vector3[]
            {
                // All 54 authentic Summoner's Rift Map11 stone braziers measured directly from base_srx_v17.mapgeo & clean45.obj
                new Vector3(78.63f, 2.02f, 80.82f),   // 0: MidTop stone brazier
                new Vector3(81.77f, 1.80f, 61.37f),   // 1: MidBot stone brazier
                // Blue Base wall & outer approach braziers (matching Image #3)
                new Vector3(25.21f, 3.58f, 45.66f),   // 2: BlueWall_T1
                new Vector3(36.44f, 3.36f, 44.40f),   // 3: BlueWall_T2 (Top gate right)
                new Vector3(41.37f, 3.58f, 41.96f),   // 4: BlueWall_T3 (Mid left)
                new Vector3(51.31f, 3.58f, 32.43f),   // 5: BlueWall_B1 (Mid right)
                new Vector3(53.78f, 3.36f, 27.31f),   // 6: BlueWall_B2 (Bot gate top)
                new Vector3(55.04f, 3.36f, 21.92f),   // 7: BlueWall_B3 (Bot gate bottom)
                new Vector3(55.26f, 3.58f, 16.19f),   // 8: BlueWall_B4
                new Vector3(12.76f, 2.00f, 46.65f),   // 9: BlueOuter_TopL
                new Vector3(48.04f, 2.11f, 48.78f),   // 10: BlueOuter_JglT
                new Vector3(56.74f, 2.04f, 39.87f),   // 11: BlueOuter_JglB
                // Red Base wall & outer approach braziers
                new Vector3(105.59f, 2.80f, 126.93f), // 12: RedWall_T1
                new Vector3(106.12f, 2.77f, 120.89f), // 13: RedWall_T2
                new Vector3(107.32f, 2.85f, 115.49f), // 14: RedWall_T3
                new Vector3(109.67f, 2.80f, 110.06f), // 15: RedWall_T4
                new Vector3(119.12f, 2.80f, 101.13f), // 16: RedWall_B1
                new Vector3(124.72f, 2.85f, 98.98f),  // 17: RedWall_B2
                new Vector3(130.17f, 2.77f, 97.74f),  // 18: RedWall_B3
                new Vector3(136.08f, 2.80f, 97.27f),  // 19: RedWall_B4
                new Vector3(104.98f, 1.98f, 103.30f), // 20: RedOuter_JglT
                new Vector3(113.54f, 1.92f, 94.11f),  // 21: RedOuter_JglB
                // Top, Bot & Jungle stone braziers across the full Summoner's Rift map
                new Vector3(104.22f, 1.99f, 15.76f),
                new Vector3(24.77f, 2.00f, 63.02f),
                new Vector3(20.88f, 2.40f, 136.92f),
                new Vector3(72.26f, 2.12f, 55.67f),
                new Vector3(136.27f, 1.96f, 88.88f),
                new Vector3(80.11f, 1.47f, 79.20f),
                new Vector3(148.56f, 2.00f, 88.55f),
                new Vector3(82.98f, 1.99f, 15.30f),
                new Vector3(135.63f, 2.45f, 42.03f),
                new Vector3(136.36f, 2.02f, 76.81f),
                new Vector3(24.61f, 2.00f, 87.95f),
                new Vector3(12.38f, 2.00f, 81.71f),
                new Vector3(90.03f, 2.00f, 88.49f),
                new Vector3(110.82f, 1.99f, 15.71f),
                new Vector3(71.68f, 1.99f, 15.02f),
                new Vector3(25.07f, 2.02f, 53.72f),
                new Vector3(12.89f, 2.45f, 54.28f),
                new Vector3(67.57f, 1.99f, 51.45f),
                new Vector3(12.78f, 2.00f, 62.67f),
                new Vector3(63.96f, 1.96f, 15.43f),
                new Vector3(12.38f, 2.00f, 87.05f),
                new Vector3(64.78f, 2.00f, 68.99f),
                new Vector3(89.01f, 1.79f, 3.25f),
                new Vector3(12.94f, 2.37f, 129.86f),
                new Vector3(149.07f, 1.97f, 53.44f),
                new Vector3(91.82f, 2.08f, 15.05f),
                new Vector3(149.43f, 1.98f, 59.05f),
                new Vector3(137.98f, 1.12f, 6.65f),
                new Vector3(13.72f, 2.11f, 110.83f),
                new Vector3(25.40f, 2.00f, 101.61f),
                new Vector3(93.75f, 1.16f, 70.32f),
                new Vector3(99.02f, 2.66f, 126.55f),
                new Vector3(145.90f, 1.18f, 15.44f)
            };
            // STEP-06D: Authentic Riot Map11 Sru_braziers_fire_temp VFX (zero procedural pixel flame!)
            // Distance-culled BrazierVfxNode keeps all 54 authentic braziers active when within camera range.
            for (int i = 0; i < bowls.Length; i++)
            {
                GameObject brazier = new GameObject("MidBrazier_" + i);
                brazier.transform.SetParent(transform, false);
                brazier.transform.position = bowls[i];
                BrazierVfxNode node = brazier.AddComponent<BrazierVfxNode>();
                node.Init(bowls[i]);
            }
        }

        private sealed class BrazierVfxNode : MonoBehaviour
        {
            private Vector3 worldPos;
            private RiotVfxHandle handle;
            private float nextCheckTime;
            private const float ActiveRadiusSq = 44f * 44f;

            public void Init(Vector3 pos)
            {
                worldPos = pos;
                nextCheckTime = Random.Range(0f, 0.25f);
            }

            private void Update()
            {
                if (Time.time < nextCheckTime) return;
                nextCheckTime = Time.time + 0.30f;

                Camera cam = Camera.main;
                bool inRange = false;
                if (cam != null)
                {
                    Vector3 cp = cam.transform.position;
                    float dx = worldPos.x - cp.x;
                    float dz = worldPos.z - (cp.z + 12f);
                    inRange = (dx * dx + dz * dz) <= ActiveRadiusSq;
                }

                if (inRange)
                {
                    if (handle == null || !handle.IsAlive)
                    {
                        handle = RiotVfxPlayer.Play(
                            "sru_brazier_fire",
                            worldPos,
                            Quaternion.identity,
                            null,
                            1.0f,
                            -1f);
                    }
                }
                else if (handle != null)
                {
                    RiotVfxPlayer.Stop(handle, true);
                    handle = null;
                }
            }

            private void OnDestroy()
            {
                if (handle != null)
                {
                    RiotVfxPlayer.Stop(handle, true);
                    handle = null;
                }
            }
        }

        private sealed class BrushSway : MonoBehaviour
        {
            private float baseYaw;
            private float phase;
            private float speed;

            public void Init(float yaw, float startPhase, float swaySpeed)
            {
                baseYaw = yaw;
                phase = startPhase;
                speed = swaySpeed;
            }

            private void Update()
            {
                float angle = Mathf.Sin(Time.time * speed + phase) * 3.2f;
                transform.localRotation = Quaternion.Euler(angle * 0.65f, baseYaw, angle);
            }
        }

        private static Texture2D BuildBrushLeafTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    // 5 overlapping tall curved grass blades with warm-green tips and deep-forest base.
                    float alpha = 0f;
                    float[] centers = new float[] { 0.18f, 0.34f, 0.50f, 0.66f, 0.82f };
                    float[] heights = new float[] { 0.72f, 0.90f, 0.98f, 0.86f, 0.70f };
                    float[] leans = new float[] { -0.09f, -0.04f, 0.01f, 0.05f, 0.09f };
                    for (int b = 0; b < centers.Length; b++)
                    {
                        if (v > heights[b]) continue;
                        float hRatio = v / heights[b];
                        float cx = centers[b] + leans[b] * hRatio * hRatio;
                        float halfW = Mathf.Lerp(0.11f, 0.012f, hRatio * hRatio);
                        float dist = Mathf.Abs(u - cx);
                        if (dist < halfW)
                        {
                            float edge = Mathf.Clamp01((halfW - dist) / 0.025f);
                            alpha = Mathf.Max(alpha, edge);
                        }
                    }

                    // Natural Summoner's Rift dark-emerald to sunlit olive gradient.
                    Color baseCol = new Color(0.08f, 0.21f, 0.09f, 1f);
                    Color midCol = new Color(0.15f, 0.36f, 0.14f, 1f);
                    Color tipCol = new Color(0.28f, 0.50f, 0.19f, 1f);
                    Color col = v < 0.5f ? Color.Lerp(baseCol, midCol, v * 2f) : Color.Lerp(midCol, tipCol, (v - 0.5f) * 2f);
                    col.a = alpha;
                    pixels[y * size + x] = col;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Mesh BuildGrassTuftMesh()
        {
            // Three crossed textured quads forming a lush, soft, rounded Summoner's Rift brush clump.
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            float[] angles = new float[] { 0f, 60f, 120f };
            float halfW = 0.72f;
            float height = 0.88f;

            for (int b = 0; b < angles.Length; b++)
            {
                float rad = angles[b] * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * halfW;
                int baseIdx = verts.Count;

                verts.Add(-right);
                verts.Add(right);
                verts.Add(right + Vector3.up * height);
                verts.Add(-right + Vector3.up * height);

                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 1f));

                // Double-sided quad
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
            }

            Mesh mesh = new Mesh();
            mesh.name = "BrushTuftMesh";
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Hiệu ứng nền luôn chạy ở một bệ hồi máu: vòng xoáy màu phe quay quanh mép bệ và vài đốm lấp lánh nhấp nháy ở giữa.
        /// </summary>
        private void AddFountainEffects(Vec2 center, Color team)
        {
            // STEP-06A: Fountain lighting is driven by directional/hemisphere shading without extra URP point lights.
        }
    }
}
