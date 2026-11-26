using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moba.Client.Match
{
    /// <summary>
    /// Off-screen 1-frame WebGL2/ANGLE PSO Pre-Render Warmup [STEP-06A Leverage 4].
    /// Eliminates first-cast 50-200ms shader compilation hitches (0.1% Low FPS drops) by compiling
    /// all core shaders, champion/minion materials, VFX sprite/additive materials, and AdditionalLight
    /// variants in a single hidden frame during match loading.
    /// </summary>
    public sealed class ShaderWarmupController : MonoBehaviour
    {
        private static bool warmedThisSession;
        private int framesRemaining = 2;
        private GameObject stagingRoot;

        public static void RunOnce(Transform parent, Camera mainCamera)
        {
            if (warmedThisSession || !GameConfigService.Current.featureFlags.enableShaderPsoWarmup)
            {
                return;
            }
            warmedThisSession = true;

            GameObject host = new GameObject("ShaderPsoWarmup_1Frame");
            if (parent != null) host.transform.SetParent(parent, false);
            ShaderWarmupController ctrl = host.AddComponent<ShaderWarmupController>();
            ctrl.BuildStagingQuads(mainCamera);
        }

        private void BuildStagingQuads(Camera mainCamera)
        {
            stagingRoot = new GameObject("StagingQuads");
            stagingRoot.transform.SetParent(transform, false);

            // Place tiny microscopic quads inside camera frustum far corner (0.002m scale -> invisible sub-pixel, guaranteed to pass frustum culling & trigger ANGLE PSO compile!)
            Vector3 anchor = mainCamera != null
                ? (mainCamera.transform.position + mainCamera.transform.forward * 6.0f + mainCamera.transform.up * 2.0f)
                : new Vector3(80f, 10f, 70f);

            List<Material> mats = new List<Material>(16)
            {
                ToonMaterials.Toon,
                ToonMaterials.ToonEnv,
                ToonMaterials.Glow,
                PixelQuads.SpriteMaterial,
                PixelQuads.AdditiveMaterial,
                LolModel.GetMaterial("yasuo"),
                LolModel.GetMaterial("leesin"),
                LolModel.GetMaterial("zed"),
                LolModel.GetMaterial("minion_blue_melee"),
                LolModel.GetMaterial("minion_red_melee"),
                LolModel.GetMaterial("turret_blue")
            };

            Shader riverShd = Resources.Load<Shader>("Shaders/MobaRiftRiver");
            if (riverShd != null) mats.Add(new Material(riverShd));
            Shader bushShd = Resources.Load<Shader>("Shaders/MobaRiftBush");
            if (bushShd != null) mats.Add(new Material(bushShd));

            // Add 1 brief dim point light so URP _ADDITIONAL_LIGHTS PSO variants compile up front
            GameObject lightGo = new GameObject("WarmupPointLight");
            lightGo.transform.SetParent(stagingRoot.transform, false);
            lightGo.transform.position = anchor;
            Light pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.intensity = 0.01f;
            pt.range = 4f;
            pt.shadows = LightShadows.None;

            Mesh quad = PixelQuads.Center;
            for (int i = 0; i < mats.Count; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                GameObject q = new GameObject("PSO_" + i);
                q.transform.SetParent(stagingRoot.transform, false);
                q.transform.position = anchor + new Vector3((i - 6) * 0.01f, 0f, 0f);
                q.transform.localScale = new Vector3(0.004f, 0.004f, 0.004f);
                q.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer mr = q.AddComponent<MeshRenderer>();
                mr.sharedMaterial = m;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        private void LateUpdate()
        {
            framesRemaining--;
            if (framesRemaining <= 0)
            {
                if (stagingRoot != null)
                {
                    Destroy(stagingRoot);
                    stagingRoot = null;
                }
                Destroy(gameObject);
            }
        }
    }
}
