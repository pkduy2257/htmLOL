using System;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Single Source of Truth loader for Resources/Config/GameVisualConfig.json with guaranteed
    /// non-destructive Default Fallback (if JSON is missing or malformed, logs a warning and returns safe defaults).
    /// </summary>
    public static class GameConfigService
    {
        [Serializable]
        public sealed class FeatureFlagsData
        {
            public bool enableF3F4DebugOverlay = true;
            public bool useHybridBlobShadows = true;
            public bool useStaticDynamicUiCanvasSplit = true;
            public bool useFountainSpawnOverride = true;
            public bool useSafeVisualContainerScale = true;
            public bool useShallowRiverShader = true;
            public bool useChunkyStylizedBrush = true;
            public bool useCameraStackColorGrading = true;
            public bool useStrictTurretTierPlates = true;
            public bool use25DPhysicsSimulation = true;
            public bool useStep4HextechHudOverhaul = true;
            public bool enableF5HudReferenceOverlay = true;
            public bool useStep5MutedBrushAndShallowRiver = true;
            public bool useMap11TextureAtlas = true;
            public bool enableAuto144Governor = true;
            public bool enableShaderPsoWarmup = true;
            public bool enableVfxOverdrawBudgeter = true;
        }

        [Serializable]
        public sealed class WorldScaleAndCameraData
        {
            public float yasuoVisualHeightUnits = 270.0f;
            public float yasuoVisualScaleMultiplier = 1.20f;
            public float yasuoScreenHeightMin = 0.08f;
            public float yasuoScreenHeightMax = 0.095f;
            public float minionVisualHeightUnits = 150.0f;
            public float cannonMinionVisualHeightUnits = 182.0f;
            public float dummyVisualHeightUnits = 255.0f;
            public float minionToChampionHeightRatio = 0.62f;
            public float turretTotalHeightUnits = 490.0f;
            public float turretBaseDiameterUnits = 200.0f;
            public float healthbarHeadOffsetRatio = 0.16f;
            public bool showIdleYellowFootRing = false;
            public float cameraPitchDeg = 56.0f;
            public float cameraFovDeg = 42.0f;
            public float cameraDistanceMeters = 22.5f;
            public float cameraGroundSpanXUnits = 2480.0f;
            public float cameraGroundSpanZUnits = 1400.0f;
        }

        [Serializable]
        public sealed class FountainAndDeathData
        {
            public float blueFountainRiotX = 400.0f;
            public float blueFountainRiotZ = 400.0f;
            public float redFountainRiotX = 14400.0f;
            public float redFountainRiotZ = 14400.0f;
            public float spawnSlotArcRadiusUnits = 140.0f;
            public float fountainAuraRadiusUnits = 850.0f;
            public float fountainHealPercentPerSec = 0.104f;
            public float fountainHealTickSec = 0.25f;
            public bool clearTargetFrameOnDeath = true;
            public bool showFloatingRespawnTextAboveHud = false;
            public float deathDesaturationAmount = 0.65f;
        }

        [Serializable]
        public sealed class ShallowRiverData
        {
            public float midLaneElevationY = 0.0f;
            public float riverShoreElevationY = -0.35f;
            public float riverCenterBedElevationY = -1.05f;
            public float waterPlaneElevationY = -0.72f;
            public float maxWaterDepthMeters = 0.48f;
            public float shorelineDepthFadeMeters = 0.55f;
            public string shallowColorHex = "#3A6E73";
            public string deepCenterColorHex = "#225055";
            public float shallowAlpha = 0.16f;
            public float centerMaxAlpha = 0.50f;
            public string causticsColorHex = "#7BD3D8";
            public float causticsAlpha = 0.18f;
            public float normalRippleStrength = 0.18f;
            public float wetShorelineAlbedoDarken = 0.28f;
            public float wetShorelineSmoothness = 0.50f;
        }

        [Serializable]
        public sealed class StylizedBrushData
        {
            public float bladeWidthMinMeters = 0.15f;
            public float bladeWidthMaxMeters = 0.23f;
            public float brushHeightMinMeters = 0.95f;
            public float brushHeightMaxMeters = 1.15f;
            public float clumpSpacingMaxMeters = 0.44f;
            public string baseColorHex = "#1C3121";
            public string midColorHex = "#324E2B";
            public string tipColorHex = "#4E6B38";
            public float windCyclePeriodSec = 4.0f;
            public float windMaxDisplacementMeters = 0.05f;
            public float championBendRadiusMeters = 1.45f;
            public float stealthedChampionAlpha = 0.55f;
        }

        [Serializable]
        public sealed class ColorGradingData
        {
            public string defaultShadowFloorHex = "#1D2D44";
            public string defaultDirectionalLightHex = "#FFF3DC";
            public float defaultDirectionalIntensity = 1.15f;
            public float grassDesaturationPercent = 12.0f;
            public bool uiCameraExcludedFromPostProcessing = true;
            public float defaultColorLevel = 50.0f;
            public float defaultGamma = 50.0f;
            public float defaultBrightness = 50.0f;
            public float defaultContrast = 50.0f;
            public bool defaultColorblindMode = false;
        }

        [Serializable]
        public sealed class TurretAndUiData
        {
            public int turretPlatesExpireMinute = 14;
            public int turretPlateCount = 5;
            public float turretRangeInteriorAlpha = 0.0f;
            public float turretRangeBorderWidthMeters = 0.05f;
            public float turretRangeInnerFadeWidthMeters = 0.40f;
            public int healthTickStepHp = 100;
            public int healthMajorTickStepHp = 1000;
            public float hitFlashDurationSec = 0.07f;
            public float hitFlashChampionAmount = 0.72f;
            public float hitFlashMinionAmount = 0.30f;
        }

        [Serializable]
        public sealed class GameVisualConfig
        {
            public string version = "1.0.1-rc-fallback";
            public FeatureFlagsData featureFlags = new FeatureFlagsData();
            public WorldScaleAndCameraData worldScaleAndCamera = new WorldScaleAndCameraData();
            public FountainAndDeathData fountainAndDeath = new FountainAndDeathData();
            public ShallowRiverData shallowRiver = new ShallowRiverData();
            public StylizedBrushData stylizedBrush = new StylizedBrushData();
            public ColorGradingData colorGradingAndCustomSettings = new ColorGradingData();
            public TurretAndUiData turretAndUiRules = new TurretAndUiData();
        }

        private static GameVisualConfig cached;
        private static bool loadedFromDisk;

        public static GameVisualConfig Current
        {
            get
            {
                if (cached == null)
                {
                    Reload();
                }
                return cached;
            }
        }

        public static bool LoadedFromDisk
        {
            get
            {
                if (cached == null) Reload();
                return loadedFromDisk;
            }
        }

        public static void Reload()
        {
            GameVisualConfig fallback = new GameVisualConfig();
            loadedFromDisk = false;
            try
            {
                TextAsset asset = Resources.Load<TextAsset>("Config/GameVisualConfig");
                if (asset == null || string.IsNullOrWhiteSpace(asset.text))
                {
                    Debug.LogWarning("[GameConfigService] Resources/Config/GameVisualConfig.json missing; using safe defaults.");
                    cached = fallback;
                    return;
                }
                JsonUtility.FromJsonOverwrite(asset.text, fallback);
                EnsureNestedDefaults(fallback);
                cached = fallback;
                loadedFromDisk = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GameConfigService] Failed to parse GameVisualConfig.json; using safe defaults. " + ex.Message);
                cached = new GameVisualConfig();
            }
        }

        private static void EnsureNestedDefaults(GameVisualConfig cfg)
        {
            if (cfg.featureFlags == null) cfg.featureFlags = new FeatureFlagsData();
            if (cfg.worldScaleAndCamera == null) cfg.worldScaleAndCamera = new WorldScaleAndCameraData();
            if (cfg.fountainAndDeath == null) cfg.fountainAndDeath = new FountainAndDeathData();
            if (cfg.shallowRiver == null) cfg.shallowRiver = new ShallowRiverData();
            if (cfg.stylizedBrush == null) cfg.stylizedBrush = new StylizedBrushData();
            if (cfg.colorGradingAndCustomSettings == null) cfg.colorGradingAndCustomSettings = new ColorGradingData();
            if (cfg.turretAndUiRules == null) cfg.turretAndUiRules = new TurretAndUiData();
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return fallback;
        }
    }
}
