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
        private readonly List<Material> transientWarmupMats = new List<Material>(8);

        private static readonly string[] VfxModeWarmupKeywords = new string[]
        {
            null,                    // Default
            "_MODE_MASK_EROSION",    // Mask + smoothstep erosion + V-edge fade
            "_MODE_DISTORTION_ONLY", // Pure OpaqueTexture refraction
            "_MODE_DARK_INK"         // Pure ink-black Zed shadow smoke
        };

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
            if (riverShd != null)
            {
                Material rm = new Material(riverShd);
                transientWarmupMats.Add(rm);
                mats.Add(rm);
            }
            Shader bushShd = Resources.Load<Shader>("Shaders/MobaRiftBush");
            if (bushShd != null)
            {
                Material bm = new Material(bushShd);
                transientWarmupMats.Add(bm);
                mats.Add(bm);
            }
            RiotVfxAtlas.CollectWarmupMaterials(mats);

            // Warm up all 4 static keyword variants of MobaVfxStylized.shader (Default, _MODE_MASK_EROSION, _MODE_DISTORTION_ONLY, _MODE_DARK_INK)
            Shader vfxShd = RiotVfxAtlas.VfxShaderPublic != null
                ? RiotVfxAtlas.VfxShaderPublic
                : Resources.Load<Shader>("Shaders/MobaVfxStylized");
            if (vfxShd != null)
            {
                Texture2D atlasTex = RiotVfxAtlas.GetAtlasTexturePublic(0);
                for (int k = 0; k < VfxModeWarmupKeywords.Length; k++)
                {
                    string kw = VfxModeWarmupKeywords[k];
                    Material vm = new Material(vfxShd);
                    vm.name = "Warmup_MobaVfxStylized_" + (string.IsNullOrEmpty(kw) ? "Default" : kw);
                    if (atlasTex != null) vm.SetTexture("_BaseMap", atlasTex);
                    vm.SetFloat("_Alpha", 0.5f);
                    vm.SetFloat("_SoftParticleFade", 1.25f);
                    vm.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    vm.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    vm.SetFloat("_CullMode", (float)CullMode.Off);
                    if (!string.IsNullOrEmpty(kw))
                    {
                        vm.EnableKeyword(kw);
                        if (kw == "_MODE_DISTORTION_ONLY")
                        {
                            vm.SetFloat("_RefractionStrength", 0.02f);
                        }
                        else if (kw == "_MODE_MASK_EROSION")
                        {
                            vm.SetFloat("_Erosion", 0.2f);
                            vm.SetFloat("_ErosionSoftness", 0.2f);
                            vm.SetFloat("_VFadeEdge", 0.2f);
                        }
                    }
                    transientWarmupMats.Add(vm);
                    mats.Add(vm);
                }
            }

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
                for (int i = 0; i < transientWarmupMats.Count; i++)
                {
                    if (transientWarmupMats[i] != null)
                    {
                        Destroy(transientWarmupMats[i]);
                    }
                }
                transientWarmupMats.Clear();
                Destroy(gameObject);
            }
        }
    }
}
