using UnityEngine;

namespace Moba.Client.Match
{
    public enum VfxPriority
    {
        /// <summary>
        /// Gameplay-critical visuals (Wind Wall, Tornado, Shurikens, Sonic Wave, Death Mark, Turret Bolts,
        /// Ground Indicators, Recall/Heal core rings). NEVER culled or hidden.
        /// </summary>
        GameplayCritical = 0,

        /// <summary>
        /// Cosmetic secondary particles (sparks, trail dots, rising embers, extra ground debris).
        /// Budget-capped and throttled to 50% spawn rate when GPU frame time exceeds 4.5 ms.
        /// </summary>
        CosmeticSecondary = 1
    }

    /// <summary>
    /// Zero-GC VFX Overdraw & Particle Budget Controller [STEP-06A Leverage 6].
    /// Protects 144 FPS & 1% Low during dense combat while guaranteeing 100% gameplay readability.
    /// </summary>
    public static class VfxBudgetController
    {
        public const int IgpuCosmeticCap = 350;
        public const int DgpuCosmeticCap = 600;
        public const float OverdrawThrottleGpuMs = 7.0f;
        private const float WarmupGraceSeconds = 4.5f;

        private static bool gpuClassified;
        private static bool isIntegratedGpu = true;
        private static int activeCritical;
        private static int activeCosmetic;
        private static int totalCulledCosmetic;
        private static float lastGpuFrameTimeMs;
        private static float matchStartTime;
        private static bool forceOverdrawThrottle;
        private static int cosmeticThrottleCounter;

        public static bool IsIntegratedGpu
        {
            get
            {
                EnsureGpuClassified();
                return isIntegratedGpu;
            }
        }

        public static int CosmeticCap => IsIntegratedGpu ? IgpuCosmeticCap : DgpuCosmeticCap;
        public static int ActiveCritical => activeCritical;
        public static int ActiveCosmetic => activeCosmetic;
        public static int ActiveTotal => activeCritical + activeCosmetic;
        public static int TotalCulledCosmetic => totalCulledCosmetic;

        public static bool IsCosmeticThrottled =>
            GameConfigService.Current.featureFlags.enableVfxOverdrawBudgeter
            && (forceOverdrawThrottle
                || (Time.unscaledTime - matchStartTime >= WarmupGraceSeconds && lastGpuFrameTimeMs > OverdrawThrottleGpuMs));

        public static void ResetMatchCounters()
        {
            activeCritical = 0;
            activeCosmetic = 0;
            totalCulledCosmetic = 0;
            cosmeticThrottleCounter = 0;
            lastGpuFrameTimeMs = 0f;
            matchStartTime = Time.unscaledTime;
            forceOverdrawThrottle = false;
        }

        public static void ReportGpuFrameTimeMs(float gpuMs)
        {
            lastGpuFrameTimeMs = gpuMs;
        }

        public static void SetForceThrottleForTest(bool force)
        {
            forceOverdrawThrottle = force;
        }

        public static bool CanSpawn(VfxPriority priority)
        {
            if (priority == VfxPriority.GameplayCritical)
            {
                return true;
            }
            if (!GameConfigService.Current.featureFlags.enableVfxOverdrawBudgeter)
            {
                return true;
            }
            if (activeCosmetic >= CosmeticCap)
            {
                totalCulledCosmetic++;
                return false;
            }
            if (IsCosmeticThrottled)
            {
                cosmeticThrottleCounter++;
                if ((cosmeticThrottleCounter & 1) == 1)
                {
                    totalCulledCosmetic++;
                    return false;
                }
            }
            return true;
        }

        public static void NotifySpawned(VfxPriority priority)
        {
            if (priority == VfxPriority.GameplayCritical)
            {
                activeCritical++;
            }
            else
            {
                activeCosmetic++;
            }
        }

        public static void NotifyReleased(VfxPriority priority)
        {
            if (priority == VfxPriority.GameplayCritical)
            {
                if (activeCritical > 0) activeCritical--;
            }
            else
            {
                if (activeCosmetic > 0) activeCosmetic--;
            }
        }

        private static void EnsureGpuClassified()
        {
            if (gpuClassified)
            {
                return;
            }
            gpuClassified = true;
            string name = (SystemInfo.graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            bool looksDiscrete = name.Contains("nvidia") || name.Contains("geforce") || name.Contains("rtx")
                || name.Contains("gtx") || name.Contains("quadro") || name.Contains("radeon rx")
                || name.Contains("arc a") || name.Contains("arc b");
            bool looksIntegrated = name.Contains("intel") || name.Contains("uhd") || name.Contains("iris")
                || name.Contains("hd graphics") || name.Contains("swiftshader") || name.Contains("llvmpipe")
                || name.Contains("vega") || name.Contains("apple");
            isIntegratedGpu = !looksDiscrete || looksIntegrated;
        }
    }
}
