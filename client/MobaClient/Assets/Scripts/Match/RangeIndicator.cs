using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// 3D ground Spell Hover Range Indicator matching League of Legends' Hextech cyan targeting circle
    /// and directional skillshot arrow when hovering over Q / W / E / R / D / F / Ward tiles on the HUD.
    /// </summary>
    public sealed class RangeIndicator : MonoBehaviour
    {
        private GameObject circleObj;
        private GameObject arrowObj;
        private Mesh circleMesh;
        private Mesh arrowMesh;
        private Texture2D circleTex;
        private Texture2D arrowTex;
        private Material circleMat;
        private Material arrowMat;

        private const int CircleGrid = 14;
        private const int ArrowGridX = 4;
        private const int ArrowGridZ = 14;

        private Vector3[] circleBaseVerts;
        private Vector3[] circleLiveVerts;
        private Vector3[] arrowBaseVerts;
        private Vector3[] arrowLiveVerts;

        private bool active;
        private bool isSkillshot;
        private float rangeMeters;
        private float widthMeters;

        public static RangeIndicator Create(Transform parent)
        {
            GameObject root = new GameObject("RangeIndicator");
            root.transform.SetParent(parent, false);
            RangeIndicator indicator = root.AddComponent<RangeIndicator>();
            indicator.Build();
            indicator.Hide();
            return indicator;
        }

        private void Build()
        {
            circleTex = BuildRangeCircleTexture(512);
            circleMat = new Material(PixelQuads.SpriteMaterial);
            circleMat.SetTexture("_MainTex", circleTex);

            circleMesh = BuildSubdividedDecalMesh("RangeCircleDecal", CircleGrid, CircleGrid, true, out circleBaseVerts);
            circleLiveVerts = new Vector3[circleBaseVerts.Length];
            circleObj = new GameObject("Circle");
            circleObj.transform.SetParent(transform, false);
            circleObj.AddComponent<MeshFilter>().sharedMesh = circleMesh;
            MeshRenderer cmr = circleObj.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = circleMat;
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;

            arrowTex = BuildSkillshotArrowTexture(256, 512);
            arrowMat = new Material(PixelQuads.SpriteMaterial);
            arrowMat.SetTexture("_MainTex", arrowTex);

            arrowMesh = BuildSubdividedDecalMesh("SkillshotArrowDecal", ArrowGridX, ArrowGridZ, false, out arrowBaseVerts);
            arrowLiveVerts = new Vector3[arrowBaseVerts.Length];
            arrowObj = new GameObject("Arrow");
            arrowObj.transform.SetParent(transform, false);
            arrowObj.AddComponent<MeshFilter>().sharedMesh = arrowMesh;
            MeshRenderer amr = arrowObj.AddComponent<MeshRenderer>();
            amr.sharedMaterial = arrowMat;
            amr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            amr.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (circleMesh != null) Destroy(circleMesh);
            if (arrowMesh != null) Destroy(arrowMesh);
            if (circleTex != null) Destroy(circleTex);
            if (arrowTex != null) Destroy(arrowTex);
            if (circleMat != null) Destroy(circleMat);
            if (arrowMat != null) Destroy(arrowMat);
        }

        public void Show(float simRange, bool skillshot, float simWidth)
        {
            if (simRange <= 10f)
            {
                Hide();
                return;
            }
            active = true;
            isSkillshot = skillshot;
            rangeMeters = WorldScale.ToMeters(simRange);
            widthMeters = Mathf.Max(1.2f, WorldScale.ToMeters(simWidth * 2f));

            circleObj.SetActive(true);
            circleObj.transform.localScale = Vector3.one;
            arrowObj.SetActive(isSkillshot);
            if (isSkillshot)
            {
                arrowObj.transform.localScale = Vector3.one;
            }
        }

        public void Hide()
        {
            active = false;
            if (circleObj != null) circleObj.SetActive(false);
            if (arrowObj != null) arrowObj.SetActive(false);
        }

        /// <summary>
        /// Projects every vertex of the targeting circle & directional skillshot decal directly onto the
        /// baked Map11 Terrain Heightmap so range indicators bend seamlessly over base stairs, slopes & riverbanks!
        /// </summary>
        public void UpdatePose(Vector3 casterPos, Vector3 aimDirection)
        {
            if (!active)
            {
                return;
            }
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;

            // Project targeting circle decal onto 3D Map11 terrain heightmap (including base stairs & slopes)
            float diameter = rangeMeters * 2f;
            for (int i = 0; i < circleBaseVerts.Length; i++)
            {
                Vector3 bv = circleBaseVerts[i];
                float wx = casterPos.x + bv.x * diameter;
                float wz = casterPos.z + bv.z * diameter;
                float wy = MidLaneProps3D.SampleGroundY(wx, wz) + 0.095f;
                circleLiveVerts[i] = new Vector3(wx, wy, wz);
            }
            circleMesh.vertices = circleLiveVerts;
            circleMesh.RecalculateBounds();

            if (isSkillshot && arrowObj != null)
            {
                Vector3 flatDir = new Vector3(aimDirection.x, 0f, aimDirection.z);
                Vector3 forward = flatDir.sqrMagnitude > 0.0001f ? flatDir.normalized : Vector3.forward;
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);

                for (int i = 0; i < arrowBaseVerts.Length; i++)
                {
                    Vector3 bv = arrowBaseVerts[i];
                    float localX = bv.x * widthMeters;
                    float localZ = bv.z * rangeMeters;
                    float wx = casterPos.x + right.x * localX + forward.x * localZ;
                    float wz = casterPos.z + right.z * localX + forward.z * localZ;
                    float wy = MidLaneProps3D.SampleGroundY(wx, wz) + 0.115f;
                    arrowLiveVerts[i] = new Vector3(wx, wy, wz);
                }
                arrowMesh.vertices = arrowLiveVerts;
                arrowMesh.RecalculateBounds();
            }
        }

        private static Mesh BuildSubdividedDecalMesh(string name, int segX, int segZ, bool centered, out Vector3[] baseVerts)
        {
            int vxCount = segX + 1;
            int vzCount = segZ + 1;
            baseVerts = new Vector3[vxCount * vzCount];
            Vector2[] uvs = new Vector2[vxCount * vzCount];
            int[] tris = new int[segX * segZ * 6];

            int vi = 0;
            for (int z = 0; z < vzCount; z++)
            {
                float v = z / (float)segZ;
                float lz = centered ? (v - 0.5f) : v;
                for (int x = 0; x < vxCount; x++)
                {
                    float u = x / (float)segX;
                    float lx = u - 0.5f;
                    baseVerts[vi] = new Vector3(lx, 0f, lz);
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * vxCount + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + vxCount;
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            Mesh m = new Mesh();
            m.name = name;
            m.MarkDynamic();
            m.vertices = (Vector3[])baseVerts.Clone();
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D BuildRangeCircleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.mipMapBias = -0.20f;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[size * size];
            float half = size * 0.5f;
            float aa = 2.5f / half;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) continue;

                    // Smooth anti-aliased outer boundary + crisp Hextech cyan double rim + soft inner gradient
                    float outerClip = 1f - Mathf.SmoothStep(1f - aa * 2.2f, 1f, r);
                    float outerRim = Mathf.Exp(-Mathf.Pow((r - 0.968f) / 0.018f, 2f));
                    float innerRim = Mathf.Exp(-Mathf.Pow((r - 0.916f) / 0.012f, 2f)) * 0.36f;
                    float fill = Mathf.Lerp(0.025f, 0.15f, r * r);
                    float a = Mathf.Clamp01((fill + outerRim * 0.92f + innerRim) * outerClip);

                    Color baseCyan = new Color(0.14f, 0.78f, 0.98f, 1f);
                    Color rimWhite = new Color(0.80f, 0.97f, 1f, 1f);
                    Color c = Color.Lerp(baseCyan, rimWhite, Mathf.Clamp01(outerRim));
                    c.a = a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D BuildSkillshotArrowTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.mipMapBias = -0.20f;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[width * height];

            float aaU = 3.0f / width;
            float aaV = 3.0f / height;
            // Exact outward normal of the angled arrowhead slope for perpendicular SDF anti-aliasing
            const float headBaseV = 0.80f;
            const float shaftHalfU = 0.56f;
            const float headHalfU = 0.92f;
            const float headTipV = 0.985f;
            float slopeDu = headHalfU;
            float slopeDv = headTipV - headBaseV;
            float slopeLen = Mathf.Sqrt(slopeDu * slopeDu + slopeDv * slopeDv);

            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height; // 0 = base at caster, 1 = arrow tip
                for (int x = 0; x < width; x++)
                {
                    float u = ((x + 0.5f) / width) * 2f - 1f; // -1..1
                    float au = Mathf.Abs(u);

                    // Signed inward distance (>0 inside, <0 outside) for shaft and triangular head
                    float shaftInU = shaftHalfU - au;
                    float shaftInV = headBaseV + 0.015f - v;
                    float shaftDist = Mathf.Min(shaftInU, shaftInV);

                    // Exact perpendicular signed distance inside line connecting (headHalfU, headBaseV) -> (0, headTipV)
                    float headInSlope = ((0f - au) * slopeDv - (headTipV - v) * (0f - slopeDu)) / slopeLen;
                    float headInBase = v - headBaseV;
                    float headDist = Mathf.Min(headInSlope, headInBase);

                    float signedDist = Mathf.Max(shaftDist, headDist);
                    float aa = Mathf.Max(aaU, aaV);
                    float mask = Mathf.SmoothStep(-aa, aa, signedDist);
                    if (mask <= 0.002f) continue;

                    float border = Mathf.Exp(-Mathf.Pow(Mathf.Max(0f, signedDist) / 0.075f, 2f));
                    float centerLine = Mathf.Exp(-Mathf.Pow(au / 0.055f, 2f)) * 0.16f;
                    float tipGlow = Mathf.SmoothStep(0.75f, 0.96f, v) * 0.32f;
                    float baseFade = Mathf.SmoothStep(0.0f, 0.10f, v);
                    float alpha = Mathf.Clamp01((0.18f + border * 0.68f + tipGlow + centerLine) * baseFade * mask);

                    Color c = Color.Lerp(new Color(0.16f, 0.78f, 0.98f), new Color(0.84f, 0.98f, 1f), Mathf.Clamp01(border + centerLine));
                    c.a = alpha;
                    px[y * width + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
