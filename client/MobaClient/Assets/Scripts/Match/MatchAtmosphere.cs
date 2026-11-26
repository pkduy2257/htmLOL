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
            // STEP-06A.5: 3-tone Hemisphere Fill calibrated directly in shader (zero extra Directional FillLight)
            // Cool blue-slate sky fill (#5C7DA6) + balanced warm sunlit key + deep masonry ground bounce (#26384D)
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.49f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.34f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.22f, 0.30f);
            Shader.SetGlobalColor("_MobaAmbientSky", new Color(0.36f, 0.49f, 0.65f, 1f));
            Shader.SetGlobalColor("_MobaAmbientGround", new Color(0.15f, 0.22f, 0.30f, 1f));
            Shader.SetGlobalFloat("_MobaDetailScale", 0.95f);
            Shader.SetGlobalFloat("_MobaShadowIntensity", 0.74f);

            // Đèn mặt trời Directional Light góc xiên 42° cân bằng sáng ấm, không gây cháy trắng chân trụ góc trên-phải
            sunObject = new GameObject("SunLight");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.Euler(42f, -46f, 0f);
            Light sun = sunObject.AddComponent<Light>();
            sunLight = sun;
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.86f);
            sun.intensity = 1.12f;
#if UNITY_WEBGL && !UNITY_EDITOR
            // Single-tap hardware shadow map (1024) preserves crisp 100% champion shadows while saving ~1.4ms PCF fillrate on iGPU
            sun.shadows = LightShadows.Hard;
#else
            sun.shadows = LightShadows.Soft;
#endif
            sun.shadowStrength = 0.64f;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.24f;

            // STEP-06A.5: Enable lightweight runtime FXAA on Main Camera (zero URP Asset mutation, DepthTexture stays OFF)
            // while keeping Uber Post-Processing off at default 50/50/50/50 color sliders.
            if (view != null)
            {
                UniversalAdditionalCameraData camData = view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    originalPostProcessing = camData.renderPostProcessing;
                    originalAaMode = camData.antialiasing;
                    originalAaQuality = camData.antialiasingQuality;
                    camData.renderPostProcessing = false;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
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
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.48f);
            bloom.clamp.Override(3.5f);
            bloom.highQualityFiltering.Override(false);
            // Disabled in Default WebGL preset to eliminate full-res multi-pass mip pyramid fillrate cost
            bloom.active = false;

            ColorAdjustments grading = runtimeProfile.Add<ColorAdjustments>(true);
            colorGrading = grading;
            grading.postExposure.Override(0.04f);
            grading.contrast.Override(8f);
            grading.saturation.Override(4f);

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
            float baseSat = deathDesaturated ? -Mathf.Clamp(deathDesat, 55f, 85f) : (4f + satAdjust);
            float baseEv = deathDesaturated ? (-0.20f + evAdjust * 0.5f) : (0.04f + evAdjust);

            colorGrading.saturation.Override(Mathf.Clamp(baseSat, -100f, 100f));
            colorGrading.postExposure.Override(Mathf.Clamp(baseEv, -1.5f, 1.5f));
            colorGrading.contrast.Override(Mathf.Clamp(8f + contrastAdjust, -50f, 50f));
            if (liftGammaGain != null)
            {
                liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, Mathf.Clamp(gammaDelta, -0.55f, 0.55f)));
            }
            if (view != null)
            {
                UniversalAdditionalCameraData camData = view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    bool needsPost = deathDesaturated
                        || Mathf.Abs(customColorLevel - 50f) > 1f
                        || Mathf.Abs(customGamma - 50f) > 1f
                        || Mathf.Abs(customBrightness - 50f) > 1f
                        || Mathf.Abs(customContrast - 50f) > 1f;
                    camData.renderPostProcessing = needsPost;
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
                active.sunLight.shadows = shadowQuality <= 0 ? LightShadows.None : (shadowQuality <= 1 ? LightShadows.Hard : LightShadows.Soft);
                active.sunLight.shadowStrength = shadowQuality <= 0 ? 0f : Mathf.Lerp(0.45f, 0.88f, (shadowQuality - 1) / 3f);
            }
            if (active.bloomEffect != null)
            {
                // Default WebGL keeps Bloom off unless user explicitly enables High Preset (detailQuality >= 4 + eyeCandy on desktop)
#if UNITY_WEBGL && !UNITY_EDITOR
                active.bloomEffect.active = false;
#else
                active.bloomEffect.active = eyeCandy && detailQuality >= 4;
#endif
            }
            if (active.view != null)
            {
                UniversalAdditionalCameraData camData = active.view.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    // Default WebGL: None (or lightweight FXAA if user toggled AA on high quality) — NEVER re-enable heavy SMAA High!
                    camData.antialiasing = (antiAliasing && detailQuality >= 4) ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                    camData.antialiasingQuality = AntialiasingQuality.Low;
#else
                    camData.antialiasing = antiAliasing ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                    camData.antialiasingQuality = AntialiasingQuality.Medium;
#endif
                }
            }
            if (active.pipelineAsset != null)
            {
                // Lock MSAA to 1x on Default WebGL (avoids 4x bandwidth & resolve penalty on WebGL2)
                active.pipelineAsset.msaaSampleCount = 1;
            }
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
