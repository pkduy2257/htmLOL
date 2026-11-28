using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Unified 1-DrawCall (0-GC) Dynamic Batcher for grounded Contact Blob Shadows [STEP-06D].
    /// Renders soft elliptical contact shadows for 100% of Champions, Minions, Training Dummies,
    /// Turrets, Inhibitors, Nexus & Shadows offset strictly along Riot Map11 MapSunProperties
    /// sunDirection (-0.25, 0.75, -0.05).
    /// </summary>
    public sealed class ContactShadowBatcher : MonoBehaviour
    {
        public sealed class ShadowEntry
        {
            public Transform Target;
            public float RadiusX;
            public float RadiusZ;
            public float HeightOffsetMeters;
            public float Opacity;
            public float AirLift;
            public bool Visible;
        }

        private const int MaxShadows = 192;
        private static ContactShadowBatcher instance;

        private readonly List<ShadowEntry> entries = new List<ShadowEntry>(64);
        private Mesh mesh;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;

        private readonly Vector3[] verts = new Vector3[MaxShadows * 4];
        private readonly Vector2[] uvs = new Vector2[MaxShadows * 4];
        private readonly Color32[] cols = new Color32[MaxShadows * 4];
        private readonly int[] tris = new int[MaxShadows * 6];
        private bool meshInitialized;

        public static ContactShadowBatcher Ensure(Transform parent)
        {
            if (instance != null)
            {
                return instance;
            }
            GameObject go = new GameObject("ContactShadowBatcher");
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            instance = go.AddComponent<ContactShadowBatcher>();
            return instance;
        }

        public static ShadowEntry Register(Transform target, float radiusX, float radiusZ, float heightForSunOffset, float opacity = 0.78f)
        {
            if (target == null) return null;
            Transform parent = EffectsLayer.Current != null ? EffectsLayer.Current.transform.parent : null;
            ContactShadowBatcher batcher = Ensure(parent);
            ShadowEntry entry = new ShadowEntry
            {
                Target = target,
                RadiusX = Mathf.Max(0.25f, radiusX),
                RadiusZ = Mathf.Max(0.25f, radiusZ),
                HeightOffsetMeters = Mathf.Max(0f, heightForSunOffset),
                Opacity = Mathf.Clamp01(opacity),
                AirLift = 0f,
                Visible = true
            };
            batcher.entries.Add(entry);
            return entry;
        }

        public static void Unregister(ShadowEntry entry)
        {
            if (entry == null || instance == null) return;
            instance.entries.Remove(entry);
        }

        private void Awake()
        {
            instance = this;
            mesh = new Mesh { name = "ContactShadowBatch_1DC" };
            mesh.MarkDynamic();
            meshFilter = gameObject.AddComponent<MeshFilter>();
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshFilter.sharedMesh = mesh;
            meshRenderer.sharedMaterial = ToonMaterials.ContactShadowMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            for (int i = 0; i < MaxShadows; i++)
            {
                int v = i * 4;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);

                int t = i * 6;
                tris[t + 0] = v + 0;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v + 0;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors32 = cols;
            mesh.SetTriangles(tris, 0, false);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = new Bounds(new Vector3(74f, 0f, 74f), new Vector3(220f, 40f, 220f));
            meshInitialized = true;
        }

        private void OnDestroy()
        {
            entries.Clear();
            if (mesh != null)
            {
                Destroy(mesh);
                mesh = null;
            }
            if (instance == this)
            {
                instance = null;
            }
        }

        private void LateUpdate()
        {
            if (!meshInitialized) return;

            // Prune destroyed targets cleanly without allocations
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].Target == null)
                {
                    entries.RemoveAt(i);
                }
            }

            Vector2 sunShift = MatchAtmosphere.Map11ShadowOffsetPerMeterXZ;
            // Align shadow ellipse stretch along Map11 sun projection direction
            Vector2 sunDir2 = sunShift.sqrMagnitude > 1e-5f ? sunShift.normalized : new Vector2(0.98f, 0.20f);
            Vector2 sunPerp2 = new Vector2(-sunDir2.y, sunDir2.x);

            int quadCount = 0;
            for (int i = 0; i < entries.Count && quadCount < MaxShadows; i++)
            {
                ShadowEntry e = entries[i];
                if (!e.Visible || !e.Target.gameObject.activeInHierarchy) continue;

                Vector3 pos = e.Target.position;
                float lift = Mathf.Max(0f, e.AirLift);
                float liftScale = Mathf.Clamp(1f - lift * 0.14f, 0.55f, 1.0f);
                float liftAlpha = Mathf.Clamp01(e.Opacity * (1f - lift * 0.22f));
                if (liftAlpha < 0.02f) continue;

                float groundY = MidLaneProps3D.SampleGroundY(pos.x, pos.z) + 0.032f;
                float shiftMag = e.HeightOffsetMeters * 0.42f + lift * 0.35f;
                float cx = pos.x + sunShift.x * shiftMag;
                float cz = pos.z + sunShift.y * shiftMag;

                float rx = e.RadiusX * liftScale;
                float rz = e.RadiusZ * liftScale;

                Vector3 axisA = new Vector3(sunDir2.x * rx, 0f, sunDir2.y * rx);
                Vector3 axisB = new Vector3(sunPerp2.x * rz, 0f, sunPerp2.y * rz);
                Vector3 center = new Vector3(cx, groundY, cz);

                int v = quadCount * 4;
                verts[v + 0] = center - axisA - axisB;
                verts[v + 1] = center + axisA - axisB;
                verts[v + 2] = center + axisA + axisB;
                verts[v + 3] = center - axisA + axisB;

                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(liftAlpha * 255f), 0, 255);
                Color32 c = new Color32(255, 255, 255, a);
                cols[v + 0] = c;
                cols[v + 1] = c;
                cols[v + 2] = c;
                cols[v + 3] = c;
                quadCount++;
            }

            if (quadCount == 0)
            {
                meshRenderer.enabled = false;
                return;
            }

            meshRenderer.enabled = true;
            mesh.SetVertices(verts, 0, MaxShadows * 4, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetColors(cols, 0, MaxShadows * 4, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, quadCount * 6), MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
