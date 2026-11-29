using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Moba.Client.Match
{
    /// <summary>
    /// Không khí và ánh sáng của Summoner's Rift 3D:
    /// Nguồn sáng mặt trời Directional Light góc cao tạo bóng đổ mềm, ánh sáng phản xạ môi trường URP,
    /// sương mù khí quyển Atmospheric Fog màu lam lục đậm đặc trưng của Liên Minh Huyền Thoại
    /// để chân trời và vùng ngoài tầm nhìn mờ dần tự nhiên, đồ họa 3D sắc nét 100%.
    /// </summary>
    public sealed class MatchAtmosphere : MonoBehaviour
    {
        /// <summary>Màu xanh lam ngọc thẫm đặc trưng của sương mù khí quyển Summoner's Rift.</summary>
        public static readonly Color SummonerRiftAtmosphereColor = new Color(13f / 255f, 24f / 255f, 28f / 255f);

        /// <summary>
        /// Authentic Riot Map11 MapSunProperties sunDirection decoded directly from
        /// data/maps/mapgeometry/map11/base_srx.materials.bin (MapContainer -> MapSunProperties #169a2f9c):
        /// sunDirection = (-0.25, 0.75, -0.05), lightMapColorScale = 0.60, fogColor = (0.447, 0.737, 0.780).
        /// </summary>
        public static readonly Vector3 Map11SunDirectionToLight = new Vector3(-0.25f, 0.75f, -0.05f).normalized;
        public static readonly Vector2 Map11ShadowOffsetPerMeterXZ = new Vector2(0.25f / 0.75f, 0.05f / 0.75f);
        public const float Map11LightmapColorScale = 0.60f;

        private Camera view;
        private CameraClearFlags clearFlags;
        private Color background;
        private bool fog;
        private FogMode originalFogMode;
        private Color originalFogColor;
        private float originalFogStart;
        private float originalFogEnd;
        private AmbientMode originalAmbientMode;
        private Color originalAmbientSky;
        private Color originalAmbientEquator;
        private Color originalAmbientGround;

        private static MatchAtmosphere active;
        private Light sunLight;
        private LightShadows preferredSunShadows = LightShadows.Soft;
        private bool governorShadowsSuppressed;
        private Bloom bloomEffect;
        private ColorAdjustments colorGrading;
        private LiftGammaGain liftGammaGain;
        private bool deathDesaturated;
        private float customColorLevel = 50f;
        private float customGamma = 50f;
        private float customBrightness = 50f;
        private float customContrast = 50f;
        private GameObject sunObject;
        private GameObject fillObject;
        private GameObject postVolumeObject;
        private VolumeProfile runtimeProfile;
        private bool originalPostProcessing;
        private AntialiasingMode originalAaMode;
        private AntialiasingQuality originalAaQuality;

        private UniversalRenderPipelineAsset pipelineAsset;
        private float renderScale;
        private int originalMsaa;
        private UpscalingFilterSelection upscalingFilter;
        private int lastScreenHeight = -1;

        public static MatchAtmosphere Apply(GameObject worldRoot, Camera camera)
        {
            MatchAtmosphere atmosphere = worldRoot.AddComponent<MatchAtmosphere>();
            atmosphere.Setup(camera);
            return atmosphere;
        }

        private void Setup(Camera camera)
        {
            view = camera;
            if (view != null)
            {
                clearFlags = view.clearFlags;
                background = view.backgroundColor;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = SummonerRiftAtmosphereColor;
            }

            // Lưu và bật sương mù khí quyển chuẩn Summoner's Rift
            fog = RenderSettings.fog;
            originalFogMode = RenderSettings.fogMode;
            originalFogColor = RenderSettings.fogColor;
            originalFogStart = RenderSettings.fogStartDistance;
            originalFogEnd = RenderSettings.fogEndDistance;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 46f;
            RenderSettings.fogEndDistance = 128f;
            RenderSettings.fogColor = SummonerRiftAtmosphereColor;

            // Thiết lập ánh sáng môi trường 3 bậc (giàu sắc rừng cổ thụ lam ngọc dịu mắt, giảm nhiễu tương phản gắt)
            originalAmbientMode = RenderSettings.ambientMode;
            originalAmbientSky = RenderSettings.ambientSkyColor;
            originalAmbientEquator = RenderSettings.ambientEquatorColor;
            originalAmbientGround = RenderSettings.ambientGroundColor;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            // STEP-06D: Authentic Map11 MapSunProperties lighting (decoded from base_srx.materials.bin):
            // sunDirection = (-0.25, 0.75, -0.05), skyLightScale = 1.0, lightMapColorScale = 0.60,
            // fogColor = (0.447, 0.737, 0.780), fogAlternateColor = (0.302, 0.427, 0.369)
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.55f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.39f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.24f, 0.32f);
            Shader.SetGlobalColor("_MobaAmbientSky", new Color(0.44f, 0.55f, 0.68f, 1f));
            Shader.SetGlobalColor("_MobaAmbientGround", new Color(0.17f, 0.24f, 0.32f, 1f));
            Shader.SetGlobalVector("_MobaMap11SunDir", new Vector4(Map11SunDirectionToLight.x, Map11SunDirectionToLight.y, Map11SunDirectionToLight.z, 0f));
            Shader.SetGlobalFloat("_MobaMap11LightmapScale", Map11LightmapColorScale);
            Shader.SetGlobalColor("_MobaMap11FogColor", new Color(0.447f, 0.737f, 0.780f, 1f));
            Shader.SetGlobalColor("_MobaMap11FogAltColor", new Color(0.302f, 0.427f, 0.369f, 1f));
            Shader.SetGlobalFloat("_MobaDetailScale", 1.0f);
            Shader.SetGlobalFloat("_MobaShadowIntensity", 0.72f);

            // Directional sun light aligned directly to Map11 MapSunProperties sunDirection (-0.25, 0.75, -0.05)
            sunObject = new GameObject("SunLight");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.LookRotation(-Map11SunDirectionToLight, Vector3.up);
            Light sun = sunObject.AddComponent<Light>();
            sunLight = sun;
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.intensity = 1.12f;
            preferredSunShadows = LightShadows.Soft;
            governorShadowsSuppressed = false;
            sun.shadows = preferredSunShadows;
            sun.shadowStrength = 0.64f;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.24f;

            // STEP-06D Full Graphics Unlocked: Enable URP Post-Processing (HDR Bloom + ACES Tonemapping + Color Grading)
            // + FXAA on Main World Camera (UI Toolkit HUD remains 100% isolated & razor-sharp).
            if (view != null)
            {
                UniversalAdditionalCameraData camData = view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    originalPostProcessing = camData.renderPostProcessing;
                    originalAaMode = camData.antialiasing;
                    originalAaQuality = camData.antialiasingQuality;
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.None;
                    camData.antialiasingQuality = AntialiasingQuality.Low;
                }
            }
            SetupPostProcessing();

            pipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipelineAsset != null)
            {
                renderScale = pipelineAsset.renderScale;
                originalMsaa = pipelineAsset.msaaSampleCount;
                upscalingFilter = pipelineAsset.upscalingFilter;
                pipelineAsset.msaaSampleCount = 1;
                pipelineAsset.upscalingFilter = UpscalingFilterSelection.Linear;
            }
            UpdateRenderScale();
        }

        private void SetupPostProcessing()
        {
            postVolumeObject = new GameObject("LeaguePostVolume");
            postVolumeObject.transform.SetParent(transform, false);
            Volume volume = postVolumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

            Tonemapping tonemapping = runtimeProfile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            Bloom bloom = runtimeProfile.Add<Bloom>(true);
            bloomEffect = bloom;
            bloom.threshold.Override(1.04f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.56f);
            bloom.clamp.Override(4.5f);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(1);
            bloom.highQualityFiltering.Override(false);
            // STEP-06D Full Graphics Unlocked: HDR Bloom active for glowing Q1 core, Yasuo electric steel, Zed R X, and brazier fires
            bloom.active = true;

            ColorAdjustments grading = runtimeProfile.Add<ColorAdjustments>(true);
            colorGrading = grading;
            grading.postExposure.Override(0.04f);
            grading.contrast.Override(9f);
            grading.saturation.Override(6f);

            LiftGammaGain lgg = runtimeProfile.Add<LiftGammaGain>(true);
            liftGammaGain = lgg;
            lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f));

            // Sculpted Summoner's Rift tonal depth: lifted cool blue-slate shadows (zero #000000 crush!), rich midtones, warm sunlit highlights
            ShadowsMidtonesHighlights smh = runtimeProfile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.95f, 1.00f, 1.08f, 0.02f));
            smh.midtones.Override(new Vector4(1.00f, 1.00f, 0.99f, 0.0f));
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.94f, 0.01f));
            smh.shadowsStart.Override(0.0f);
            smh.shadowsEnd.Override(0.36f);
            smh.highlightsStart.Override(0.58f);
            smh.highlightsEnd.Override(1.0f);

            Vignette vignette = runtimeProfile.Add<Vignette>(true);
            vignette.intensity.Override(0.11f);
            vignette.smoothness.Override(0.52f);

            volume.sharedProfile = runtimeProfile;
            active = this;
            RefreshColorGrading();
        }

        /// <summary>
        /// Toggles authentic League Death Grayscale Desaturation while the local player is awaiting respawn.
        /// Applied strictly to Main World Camera (UI Toolkit HUD remains 100% isolated & vivid).
        /// </summary>
        public static void SetDeathDesaturation(bool dead)
        {
            if (active == null || active.colorGrading == null || active.deathDesaturated == dead)
            {
                return;
            }
            active.deathDesaturated = dead;
            active.RefreshColorGrading();
        }

        /// <summary>
        /// Applies authentic League ESC -> Video custom color sliders (0..100, default 50) strictly to World Camera:
        /// ColorLevel -> Saturation, Gamma -> LiftGammaGain, Brightness -> PostExposure EV, Contrast -> Contrast.
        /// </summary>
        public static void ApplyCustomColorSettings(float colorLevel, float gamma, float brightness, float contrast)
        {
            if (active == null)
            {
                return;
            }
            active.customColorLevel = Mathf.Clamp(colorLevel, 0f, 100f);
            active.customGamma = Mathf.Clamp(gamma, 0f, 100f);
            active.customBrightness = Mathf.Clamp(brightness, 0f, 100f);
            active.customContrast = Mathf.Clamp(contrast, 0f, 100f);
            active.RefreshColorGrading();
        }

        private void RefreshColorGrading()
        {
            if (colorGrading == null)
            {
                return;
            }
            float satAdjust = (customColorLevel - 50f) * 1.0f;
            float evAdjust = ((customBrightness - 50f) / 50f) * 0.85f;
            float contrastAdjust = (customContrast - 50f) * 0.6f;
            float gammaDelta = ((customGamma - 50f) / 50f) * 0.45f;

            float deathDesat = GameConfigService.Current.fountainAndDeath.deathDesaturationAmount * 100f;
            float baseSat = deathDesaturated ? -Mathf.Clamp(deathDesat, 55f, 85f) : (6f + satAdjust);
            float baseEv = deathDesaturated ? (-0.20f + evAdjust * 0.5f) : (0.04f + evAdjust);

            colorGrading.saturation.Override(Mathf.Clamp(baseSat, -100f, 100f));
            colorGrading.postExposure.Override(Mathf.Clamp(baseEv, -1.5f, 1.5f));
            colorGrading.contrast.Override(Mathf.Clamp(9f + contrastAdjust, -50f, 50f));
            if (liftGammaGain != null)
            {
                liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, Mathf.Clamp(gammaDelta, -0.55f, 0.55f)));
            }
            if (view != null)
            {
                UniversalAdditionalCameraData camData = view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    // STEP-06D: Always keep URP Post-Processing (HDR Bloom + ACES Tonemapping + Color Grading) active
                    camData.renderPostProcessing = true;
                }
            }
        }

        /// <summary>
        /// Applies live graphics settings from the authentic League Options Menu (Video tab).
        /// shadowQuality: 0=Off, 1=Low, 2=Medium, 3=High, 4=Very High (4K Soft Max Setting).
        /// detailQuality: 0..4 (scales micro-relief normal & texture crispness).
        /// </summary>
        public static void ApplyGraphicsOptions(int shadowQuality, int detailQuality, bool antiAliasing, bool eyeCandy)
        {
            float detailScale = detailQuality <= 0 ? 0.25f : (detailQuality == 1 ? 0.50f : (detailQuality == 2 ? 0.75f : (detailQuality == 3 ? 0.95f : 1.15f)));
            float shadowIntensity = shadowQuality <= 0 ? 0.0f : (shadowQuality == 1 ? 0.45f : (shadowQuality == 2 ? 0.70f : (shadowQuality == 3 ? 0.88f : 1.05f)));
            Shader.SetGlobalFloat("_MobaDetailScale", detailScale);
            Shader.SetGlobalFloat("_MobaShadowIntensity", shadowIntensity);

            if (active == null)
            {
                return;
            }
            if (active.sunLight != null)
            {
                active.preferredSunShadows = shadowQuality <= 0 ? LightShadows.None : (shadowQuality <= 1 ? LightShadows.Hard : LightShadows.Soft);
                active.sunLight.shadows = active.governorShadowsSuppressed ? LightShadows.None : active.preferredSunShadows;
                active.sunLight.shadowStrength = shadowQuality <= 0 ? 0f : Mathf.Lerp(0.45f, 0.88f, (shadowQuality - 1) / 3f);
            }
            if (active.bloomEffect != null)
            {
                active.bloomEffect.active = eyeCandy;
            }
            if (active.view != null)
            {
                UniversalAdditionalCameraData camData = active.view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = antiAliasing ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                    camData.antialiasingQuality = AntialiasingQuality.Low;
                }
            }
            if (active.pipelineAsset != null)
            {
                // Lock MSAA to 1x on Default WebGL (avoids 4x bandwidth & resolve penalty on WebGL2)
                active.pipelineAsset.msaaSampleCount = 1;
            }
        }

        /// <summary>
        /// Runtime-only Main Light ShadowMap suppression invoked by AutoPerformanceGovernor during iGPU overload
        /// so 3D renderScale stays crisp (>= 0.90) while ContactShadowBatcher (1-DC) &amp; Map11 Vertex AO preserve grounded shadows.
        /// </summary>
        public static void SetGovernorShadowsSuppressed(bool suppressed)
        {
            if (active == null || active.sunLight == null || active.governorShadowsSuppressed == suppressed)
            {
                return;
            }
            active.governorShadowsSuppressed = suppressed;
            active.sunLight.shadows = suppressed ? LightShadows.None : active.preferredSunShadows;
        }

        private void Update()
        {
            if (Screen.height != lastScreenHeight)
            {
                UpdateRenderScale();
            }
        }

        /// <summary>
        /// Giữ độ phân giải sắc nét 100% ở độ phân giải thực của màn hình để đồ họa 3D hiển thị chi tiết, mượt mà chuẩn LMHT.
        /// </summary>
        private void UpdateRenderScale()
        {
            lastScreenHeight = Screen.height;
            if (pipelineAsset == null || Screen.height <= 0)
            {
                return;
            }
            pipelineAsset.renderScale = 1.0f;
        }

        private void OnDestroy()
        {
            if (active == this)
            {
                active = null;
            }
            if (view != null)
            {
                view.clearFlags = clearFlags;
                view.backgroundColor = background;
            }

            RenderSettings.fog = fog;
            RenderSettings.fogMode = originalFogMode;
            RenderSettings.fogColor = originalFogColor;
            RenderSettings.fogStartDistance = originalFogStart;
            RenderSettings.fogEndDistance = originalFogEnd;

            RenderSettings.ambientMode = originalAmbientMode;
            RenderSettings.ambientSkyColor = originalAmbientSky;
            RenderSettings.ambientEquatorColor = originalAmbientEquator;
            RenderSettings.ambientGroundColor = originalAmbientGround;

            if (sunObject != null)
            {
                Destroy(sunObject);
            }
            if (fillObject != null)
            {
                Destroy(fillObject);
            }
            if (postVolumeObject != null)
            {
                Destroy(postVolumeObject);
            }
            if (runtimeProfile != null)
            {
                Destroy(runtimeProfile);
            }
            if (view != null)
            {
                UniversalAdditionalCameraData camData = view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = originalPostProcessing;
                    camData.antialiasing = originalAaMode;
                    camData.antialiasingQuality = originalAaQuality;
                }
            }

            if (pipelineAsset != null)
            {
                pipelineAsset.renderScale = renderScale;
                pipelineAsset.msaaSampleCount = originalMsaa;
                pipelineAsset.upscalingFilter = upscalingFilter;
            }
        }
    }
}
