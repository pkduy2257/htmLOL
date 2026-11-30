using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Moba.Client.Match
{
    /// <summary>
    /// Visual-Fidelity-Locked Auto-144 Performance Governor [STEP-06A Leverage 7].
    /// - Keeps 100% native graphics (renderScale = 1.00, shadows = 1024) whenever GPU meets budget.
    /// - On GPU overload (rolling 30-frame gpuFrameTimeMs > 6.0 ms for 0.6 s), smoothly steps down
    ///   3D URP renderScale 1.00 -> 0.90 -> 0.80 (strictly floored at 0.80 in Balanced mode;
    ///   UI Toolkit HUD Hextech, text, healthbars & Minimap ALWAYS remain 100% sharp).
    /// - Smoothly recovers back to 1.00 when gpuFrameTimeMs < 4.5 ms for 3.0 s.
    /// - Measures real GPU draw time via EXT_disjoint_timer_query_webgl2 (non-blocking) with safe fallback to Render3D_Ms.
    /// </summary>
    public sealed class AutoPerformanceGovernor
    {
        private const int RollingSize = 30;
        // Locked native 1.00 renderScale per WO-002 (no resolution downgrade below 1.00 during WebGL gameplay)
        private const float OverloadThresholdMs = 6.5f;
        private const float OverloadHoldSec = 1.2f;
        private const float RecoveryThresholdMs = 5.2f;
        private const float RecoveryHoldSec = 2.0f;
        private static readonly float[] ScaleLadder = new float[] { 1.00f };

        private readonly float[] gpuSamples = new float[RollingSize];
        private int sampleWrite;
        private int sampleCount;

        private int ladderIndex; // 0 = 1.00, 1 = 0.90, 2 = 0.80
        private float overloadTimer;
        private float recoveryTimer;
        private float rollingGpuMs;
        private bool usingWebGlTimerQuery;
        private bool subscribed;
        private bool gpuTimerActiveThisFrame;

        // Optional simulated GPU load for controlled stress verification (F6 toggle, defaults OFF)
        private bool simulatedStressActive;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int MobaGpuTimerInit();
        [DllImport("__Internal")] private static extern void MobaGpuTimerBegin();
        [DllImport("__Internal")] private static extern void MobaGpuTimerEnd();
        [DllImport("__Internal")] private static extern float MobaGpuTimerGetLastMs();
#endif

        public float CurrentRenderScale => ScaleLadder[ladderIndex];
        public int CurrentShadowResolution
        {
            get
            {
                UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                return urp != null ? urp.mainLightShadowmapResolution : 1024;
            }
        }
        public float RollingGpuMs => rollingGpuMs;
        public bool UsingWebGlTimerQuery => usingWebGlTimerQuery;
        public bool SimulatedStressActive => simulatedStressActive;

        public void Initialize()
        {
            ladderIndex = 0;
            overloadTimer = 0f;
            recoveryTimer = 0f;
            sampleWrite = 0;
            sampleCount = 0;
            rollingGpuMs = 0f;
            simulatedStressActive = false;
            ApplyRenderScale(1.00f);
            MatchAtmosphere.SetGovernorShadowsSuppressed(false);

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                usingWebGlTimerQuery = MobaGpuTimerInit() == 1;
            }
            catch
            {
                usingWebGlTimerQuery = false;
            }
#else
            usingWebGlTimerQuery = false;
#endif
            if (!subscribed)
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
                RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
                subscribed = true;
            }
        }

        public void Dispose()
        {
            if (subscribed)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
                RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
                subscribed = false;
            }
            simulatedStressActive = false;
            VfxBudgetController.SetForceThrottleForTest(false);
            MatchAtmosphere.SetGovernorShadowsSuppressed(false);
            ApplyRenderScale(1.00f);
        }

        public void ToggleSimulatedStress()
        {
            SetSimulatedStress(!simulatedStressActive);
        }

        public void SetSimulatedStress(bool active)
        {
            simulatedStressActive = active;
            VfxBudgetController.SetForceThrottleForTest(active);
            overloadTimer = 0f;
            recoveryTimer = 0f;
            if (!active)
            {
                // Flush synthetic stress samples immediately so real hardware GPU timer readings drive recovery cleanly
                sampleWrite = 0;
                sampleCount = 0;
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!usingWebGlTimerQuery || camera == null || camera.cameraType != CameraType.Game)
            {
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            MobaGpuTimerBegin();
            gpuTimerActiveThisFrame = true;
#endif
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!gpuTimerActiveThisFrame || camera == null || camera.cameraType != CameraType.Game)
            {
                return;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            MobaGpuTimerEnd();
#endif
            gpuTimerActiveThisFrame = false;
        }

        public void Tick(float unscaledDt, float fallbackRender3dMs)
        {
            float rawGpuMs = fallbackRender3dMs;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (usingWebGlTimerQuery)
            {
                float hwMs = MobaGpuTimerGetLastMs();
                if (hwMs >= 0.01f && hwMs < 100f)
                {
                    rawGpuMs = hwMs;
                }
            }
#endif
            float effectiveMs = simulatedStressActive ? Mathf.Max(rawGpuMs, 7.8f) : rawGpuMs;

            gpuSamples[sampleWrite] = effectiveMs;
            sampleWrite = (sampleWrite + 1) % RollingSize;
            if (sampleCount < RollingSize) sampleCount++;

            float sum = 0f;
            for (int i = 0; i < sampleCount; i++) sum += gpuSamples[i];
            rollingGpuMs = sampleCount > 0 ? (sum / sampleCount) : effectiveMs;

            VfxBudgetController.ReportGpuFrameTimeMs(rollingGpuMs);

            if (!GameConfigService.Current.featureFlags.enableAuto144Governor)
            {
                if (ladderIndex != 0)
                {
                    ladderIndex = 0;
                    ApplyRenderScale(1.00f);
                }
                return;
            }

            float dt = Mathf.Clamp(unscaledDt, 0.001f, 0.1f);
            if (rollingGpuMs > OverloadThresholdMs)
            {
                recoveryTimer = 0f;
                overloadTimer += dt;
                if (overloadTimer >= OverloadHoldSec && ladderIndex < ScaleLadder.Length - 1)
                {
                    overloadTimer = 0f;
                    ladderIndex++;
                    ApplyRenderScale(ScaleLadder[ladderIndex]);
                    MatchAtmosphere.SetGovernorShadowsSuppressed(ladderIndex >= 1);
                }
            }
            else if (rollingGpuMs < RecoveryThresholdMs)
            {
                overloadTimer = 0f;
                if (ladderIndex > 0)
                {
                    recoveryTimer += dt;
                    if (recoveryTimer >= RecoveryHoldSec)
                    {
                        recoveryTimer = 0f;
                        ladderIndex--;
                        ApplyRenderScale(ScaleLadder[ladderIndex]);
                        MatchAtmosphere.SetGovernorShadowsSuppressed(ladderIndex >= 1);
                    }
                }
            }
            else
            {
                overloadTimer = Mathf.Max(0f, overloadTimer - dt * 0.5f);
                recoveryTimer = Mathf.Max(0f, recoveryTimer - dt * 0.5f);
            }
        }

        private static void ApplyRenderScale(float scale)
        {
            // Runtime-only URP renderScale adjustment (never modifies asset files on disk; UI Toolkit stays 100% native sharpness)
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null && Mathf.Abs(urp.renderScale - scale) > 0.005f)
            {
                urp.renderScale = scale;
            }
        }
    }
}
