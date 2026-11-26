using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Moba.Client.App;
using Moba.Client.UI;
using Moba.Protocol;
using Moba.Simulation;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Moba.Client.Match
{
    /// <summary>
    /// Read-Only F3 Profiler V2 Telemetry Overlay & F4 World Gizmo Harness (ZERO gameplay mutation, ZERO CreatePrimitive calls).
    /// Press F3 to inspect GPU Renderer, CanvasRes/DPR/MSAA/Cams/GraphicsAPI, 10-frame rolling CPU_LogicMs / Render3D_Ms / UI_2D_Ms,
    /// DrawCalls | Tris | Programs (ProfilerRecorder with 1Hz zero-GC GetIndexCount fallback), Yasuo World Scale & ScreenH %,
    /// Fountain zone, RaycastHitValid, SkillPip invariants, and active Feature Flags.
    /// Press F4 to render 3-Radius concentric ground rings (Gameplay/Pathing/Selection), FountainAuraZone + 5 SpawnSlots,
    /// and VisionBrushPolygons in 3D space.
    /// </summary>
    public sealed class DebugTelemetryHarness
    {
        private const int RollingWindow = 10;
        private const int FrameHistorySize = 1024;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void MobaReportPerf(string json);
#endif

        private readonly VisualElement hudRootRef;
        private readonly VisualElement overlayRoot;
        private readonly VisualElement f5OverlayRoot;
        private readonly Label gpuLine;
        private readonly Label canvasLine;
        private readonly Label perfLine;
        private readonly Label timingLine;
        private readonly Label geomLine;
        private readonly Label govLine;
        private readonly Label netLine;
        private readonly Label scaleLine;
        private readonly Label posLine;
        private readonly Label uiLine;
        private readonly Label flagsLine;

        // STEP-06B 60 Hz Network Telemetry state
        private float netSnapshotHz;
        private long netPingMs = -1;
        private float netJitterMs;
        private float netInterpDelayMs = 40f;
        private float netBandwidthKBps;
        private float netServerTickMs;
        private float netClickFeedbackMs = 1.2f;
        private int netDeltaPackets;
        private int netKeyframePackets;

        private readonly AutoPerformanceGovernor governor = new AutoPerformanceGovernor();
        private readonly float[] frameDtMsHistory = new float[FrameHistorySize];
        private readonly float[] sortedFrameScratch = new float[FrameHistorySize];
        private int frameHistWrite;
        private int frameHistCount;
        private float nextPerfExport;

        private readonly Transform gizmoRoot;
        private readonly Material lineMat;
        private readonly List<LineRenderer> ringPool = new List<LineRenderer>();
        private int activeRingCount;

        private bool f3Visible;
        private bool f4Visible;
        private bool f5Visible;
        private float nextOverlayUpdate;

        // 10-frame rolling average buffers (zero GC)
        private readonly float[] cpuLogicSamples = new float[RollingWindow];
        private readonly float[] render3dSamples = new float[RollingWindow];
        private readonly float[] ui2dSamples = new float[RollingWindow];
        private int sampleWriteIndex;
        private int sampleCount;

        // Render3D camera pass timing via RenderPipelineManager (active ONLY while F3 is visible)
        private readonly Stopwatch renderCameraSw = new Stopwatch();
        private double render3dAccumulatedMs;
        private int lastRenderFrame = -1;
        private float lastFrameRender3dMs;
        private bool subscribedRenderCallbacks;

        // Unity.Profiling.ProfilerRecorder (active ONLY while F3 is visible)
        private ProfilerRecorder drawCallsRecorder;
        private ProfilerRecorder trianglesRecorder;
        private ProfilerRecorder setPassRecorder;
        private bool recordersActive;

        // Authoritative respawn/recall position tracker read directly from latest MatchSnapshotMessage (zero interpolation lag)
        private bool prevStateTracked;
        private bool prevAlive;
        private bool prevRecalling;
        private bool hasAuthoritativeRespawn;
        private Vector3 lastAuthRespawnWorld;

        // 1Hz Fallback scene scanner (strictly zero-GC: reuses collections and uses Mesh.GetIndexCount(subMesh) / 3)
        private float nextSceneScan;
        private int cachedShadowCasters;
        private int cachedFallbackDrawCalls;
        private long cachedFallbackTris;
        private int cachedFallbackPrograms;
        private int cachedFallbackMaterials;
        private readonly List<Material> scratchMaterials = new List<Material>(8);
        private readonly HashSet<Shader> scratchShaders = new HashSet<Shader>();
        private readonly HashSet<Material> scratchUniqueMats = new HashSet<Material>();

        public DebugTelemetryHarness(VisualElement hudRoot, Transform worldRoot)
        {
            hudRootRef = hudRoot;

            overlayRoot = new VisualElement();
            overlayRoot.pickingMode = PickingMode.Ignore;
            overlayRoot.style.position = Position.Absolute;
            overlayRoot.style.left = 232;
            overlayRoot.style.top = 6;
            overlayRoot.style.paddingLeft = 8;
            overlayRoot.style.paddingRight = 8;
            overlayRoot.style.paddingTop = 6;
            overlayRoot.style.paddingBottom = 6;
            overlayRoot.style.backgroundColor = new Color(0.02f, 0.04f, 0.08f, 0.90f);
            overlayRoot.style.borderTopWidth = 1;
            overlayRoot.style.borderBottomWidth = 1;
            overlayRoot.style.borderLeftWidth = 1;
            overlayRoot.style.borderRightWidth = 1;
            Color gold = new Color(0.78f, 0.64f, 0.32f, 0.92f);
            overlayRoot.style.borderTopColor = gold;
            overlayRoot.style.borderBottomColor = gold;
            overlayRoot.style.borderLeftColor = gold;
            overlayRoot.style.borderRightColor = gold;
            overlayRoot.style.display = DisplayStyle.None;

            Label title = MakeLine("F3 PROFILER V2 TELEMETRY (READ-ONLY)", new Color(0.95f, 0.82f, 0.42f));
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            overlayRoot.Add(title);

            gpuLine = MakeLine("", Color.white);
            canvasLine = MakeLine("", Color.white);
            perfLine = MakeLine("", Color.white);
            timingLine = MakeLine("", Color.white);
            geomLine = MakeLine("", Color.white);
            govLine = MakeLine("", new Color(0.62f, 0.94f, 0.96f));
            netLine = MakeLine("", new Color(0.76f, 0.95f, 0.62f));
            scaleLine = MakeLine("", Color.white);
            posLine = MakeLine("", Color.white);
            uiLine = MakeLine("", Color.white);
            flagsLine = MakeLine("", new Color(0.72f, 0.84f, 0.94f));

            overlayRoot.Add(gpuLine);
            overlayRoot.Add(canvasLine);
            overlayRoot.Add(perfLine);
            overlayRoot.Add(timingLine);
            overlayRoot.Add(geomLine);
            overlayRoot.Add(govLine);
            overlayRoot.Add(netLine);
            overlayRoot.Add(scaleLine);
            overlayRoot.Add(posLine);
            overlayRoot.Add(uiLine);
            overlayRoot.Add(flagsLine);

            if (hudRoot != null)
            {
                hudRoot.Add(overlayRoot);

                // F5 35% HUD Reference Alignment Overlay (defaults OFF, pickingMode = Ignore, zero GPU/CPU cost until toggled)
                f5OverlayRoot = new VisualElement();
                f5OverlayRoot.pickingMode = PickingMode.Ignore;
                f5OverlayRoot.style.position = Position.Absolute;
                f5OverlayRoot.style.left = 0;
                f5OverlayRoot.style.right = 0;
                f5OverlayRoot.style.top = 0;
                f5OverlayRoot.style.bottom = 0;
                f5OverlayRoot.style.opacity = 0.35f;
                f5OverlayRoot.style.display = DisplayStyle.None;
                hudRoot.Add(f5OverlayRoot);
            }

            GameObject go = new GameObject("F4_WorldGizmos");
            if (worldRoot != null)
            {
                go.transform.SetParent(worldRoot, false);
            }
            gizmoRoot = go.transform;
            gizmoRoot.gameObject.SetActive(false);
            lineMat = new Material(Shader.Find("Sprites/Default"));

            governor.Initialize();
            // Always observe camera 3D render duration lightly so Auto-144 Governor stays accurate even when F3 is closed
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            subscribedRenderCallbacks = true;
        }

        public bool IsF3Visible => f3Visible;
        public bool IsF4Visible => f4Visible;
        public bool IsF5Visible => f5Visible;
        public AutoPerformanceGovernor Governor => governor;

        public void ToggleF3() => SetF3Visible(!f3Visible);
        public void ToggleF4() => SetF4Visible(!f4Visible);
        public void ToggleF5() => SetF5Visible(!f5Visible);
        public void ToggleGovernorStress() => governor.ToggleSimulatedStress();

        public void SetF5Visible(bool visible)
        {
            if (!GameConfigService.Current.featureFlags.enableF5HudReferenceOverlay) visible = false;
            if (f5Visible == visible)
            {
                return;
            }
            f5Visible = visible;
            if (f5OverlayRoot == null)
            {
                return;
            }
            if (visible)
            {
                Texture2D refTex = HextechHudArt.F5ReferenceOverlay();
                if (refTex != null)
                {
                    f5OverlayRoot.style.backgroundImage = new StyleBackground(refTex);
                    f5OverlayRoot.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                }
                f5OverlayRoot.style.display = DisplayStyle.Flex;
            }
            else
            {
                f5OverlayRoot.style.display = DisplayStyle.None;
            }
        }

        public void SetF3Visible(bool visible)
        {
            if (!GameConfigService.Current.featureFlags.enableF3F4DebugOverlay) visible = false;
            if (f3Visible == visible)
            {
                return;
            }
            f3Visible = visible;
            overlayRoot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            nextOverlayUpdate = 0f;
            if (visible)
            {
                StartProfilers();
            }
            else
            {
                StopProfilers();
            }
        }

        public void SetF4Visible(bool visible)
        {
            if (!GameConfigService.Current.featureFlags.enableF3F4DebugOverlay) visible = false;
            f4Visible = visible;
            if (gizmoRoot != null)
            {
                gizmoRoot.gameObject.SetActive(visible);
            }
        }

        public void SetNetworkTelemetry(
            float snapshotHz,
            long pingMs,
            float jitterMs,
            float interpDelayMs,
            float bandwidthKBps,
            float serverTickMs,
            float clickFeedbackMs,
            int deltaPackets,
            int keyframePackets)
        {
            netSnapshotHz = snapshotHz;
            netPingMs = pingMs;
            netJitterMs = jitterMs;
            netInterpDelayMs = interpDelayMs;
            netBandwidthKBps = bandwidthKBps;
            netServerTickMs = serverTickMs;
            netClickFeedbackMs = clickFeedbackMs;
            netDeltaPackets = deltaPackets;
            netKeyframePackets = keyframePackets;
        }

        public void Update(
            Camera cam,
            MatchSnapshotMessage latest,
            int myUnitId,
            byte myTeam,
            UnitView myView,
            Dictionary<int, UnitView> allViews,
            ChampionStatsSnapshot myStats,
            int smoothedFps,
            bool raycastHitValid,
            Vector2 lastRespawnSim,
            float cpuLogicMs = 0f,
            float ui2dMs = 0f)
        {
            if (!GameConfigService.Current.featureFlags.enableF3F4DebugOverlay)
            {
                return;
            }

            TrackAuthoritativeRespawn(latest, myUnitId, myTeam);

            float frameDtMs = Mathf.Clamp(Time.unscaledDeltaTime * 1000f, 0.25f, 250f);
            frameDtMsHistory[frameHistWrite] = frameDtMs;
            frameHistWrite = (frameHistWrite + 1) % FrameHistorySize;
            if (frameHistCount < FrameHistorySize) frameHistCount++;

            governor.Tick(Time.unscaledDeltaTime, lastFrameRender3dMs);
            RecordFrameSample(cpuLogicMs, lastFrameRender3dMs, ui2dMs);

            float now = Time.unscaledTime;
            if (f3Visible && now >= nextOverlayUpdate)
            {
                nextOverlayUpdate = now + 0.15f;
                UpdateF3Text(cam, latest, myUnitId, myTeam, myView, myStats, smoothedFps, raycastHitValid, lastRespawnSim, now);
            }

            if ((f3Visible || AppConfig.TestHooksEnabled()) && now >= nextPerfExport)
            {
                nextPerfExport = now + 0.25f;
                ExportPerfTelemetry(smoothedFps, now);
            }

            if (f4Visible && latest != null && gizmoRoot != null)
            {
                UpdateF4Gizmos(latest, allViews, (Team)myTeam);
            }
        }

        private void StartProfilers()
        {
            sampleWriteIndex = 0;
            sampleCount = 0;
            render3dAccumulatedMs = 0.0;
            lastFrameRender3dMs = 0f;
            lastRenderFrame = -1;
            nextSceneScan = 0f;

            if (!subscribedRenderCallbacks)
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
                RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
                subscribedRenderCallbacks = true;
            }

            if (!recordersActive)
            {
                try
                {
                    drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
                    trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
                    setPassRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
                    recordersActive = true;
                }
                catch
                {
                    recordersActive = false;
                }
            }
        }

        private void StopProfilers()
        {
            if (recordersActive)
            {
                if (drawCallsRecorder.Valid) drawCallsRecorder.Dispose();
                if (trianglesRecorder.Valid) trianglesRecorder.Dispose();
                if (setPassRecorder.Valid) setPassRecorder.Dispose();
                recordersActive = false;
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game) return;
            int frame = Time.frameCount;
            if (frame != lastRenderFrame)
            {
                lastFrameRender3dMs = (float)render3dAccumulatedMs;
                render3dAccumulatedMs = 0.0;
                lastRenderFrame = frame;
            }
            renderCameraSw.Restart();
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game) return;
            renderCameraSw.Stop();
            render3dAccumulatedMs += renderCameraSw.Elapsed.TotalMilliseconds;
            lastFrameRender3dMs = (float)render3dAccumulatedMs;
        }

        private void ComputeFramePercentiles(out float avgFps, out float p95Ms, out float onePctLowFps, out float pointOnePctLowFps)
        {
            int n = frameHistCount;
            if (n <= 0)
            {
                avgFps = 60f;
                p95Ms = 16.6f;
                onePctLowFps = 60f;
                pointOnePctLowFps = 60f;
                return;
            }
            float sum = 0f;
            for (int i = 0; i < n; i++)
            {
                float v = frameDtMsHistory[i];
                sortedFrameScratch[i] = v;
                sum += v;
            }
            Array.Sort(sortedFrameScratch, 0, n);
            float avgMs = sum / n;
            avgFps = 1000f / Mathf.Max(0.25f, avgMs);
            int idx95 = Mathf.Clamp((int)(n * 0.95f), 0, n - 1);
            int idx99 = Mathf.Clamp((int)(n * 0.99f), 0, n - 1);
            int idx999 = Mathf.Clamp((int)(n * 0.999f), 0, n - 1);
            p95Ms = sortedFrameScratch[idx95];
            onePctLowFps = 1000f / Mathf.Max(0.25f, sortedFrameScratch[idx99]);
            pointOnePctLowFps = 1000f / Mathf.Max(0.25f, sortedFrameScratch[idx999]);
        }

        private void ExportPerfTelemetry(int smoothedFps, float now)
        {
            if (!recordersActive && AppConfig.TestHooksEnabled())
            {
                StartProfilers();
            }
            if (now >= nextSceneScan)
            {
                nextSceneScan = now + 1.0f;
                ScanSceneGeometry1Hz();
            }
            ComputeFramePercentiles(out float avgFps, out float p95Ms, out float onePctLow, out float pointOnePctLow);
            long dc = (recordersActive && drawCallsRecorder.Valid) ? drawCallsRecorder.LastValue : cachedFallbackDrawCalls;
            long tris = (recordersActive && trianglesRecorder.Valid) ? trianglesRecorder.LastValue : cachedFallbackTris;
            long setPass = (recordersActive && setPassRecorder.Valid) ? setPassRecorder.LastValue : cachedFallbackMaterials;
            float avgCpu = AverageOf(cpuLogicSamples);
            float avgR3d = AverageOf(render3dSamples);
            float avgUi = AverageOf(ui2dSamples);
            float gpuMs = governor.RollingGpuMs;

#if UNITY_WEBGL && !UNITY_EDITOR
            string json = string.Format(
                CultureInfo.InvariantCulture,
                "{{\"fps\":{0},\"avgFps\":{1:0.0},\"p95FrameMs\":{2:0.00},\"onePctLowFps\":{3:0.0},\"pointOnePctLowFps\":{4:0.0},\"gpuMs\":{5:0.00},\"render3dMs\":{6:0.00},\"ui2dMs\":{7:0.00},\"cpuLogicMs\":{8:0.00},\"drawCalls\":{9},\"drawCalls3d\":{10},\"setPass\":{11},\"tris\":{12},\"govScale\":{13:0.00},\"govShadowRes\":{14},\"vfxActive\":{15},\"vfxCritical\":{16},\"vfxCosmetic\":{17},\"vfxCap\":{18},\"vfxThrottled\":{19},\"vfxCulled\":{20},\"usingWebGlTimerQuery\":{21},\"stressActive\":{22},\"netHz\":{23:0.0},\"pingMs\":{24},\"jitterMs\":{25:0.00},\"interpDelayMs\":{26:0.0},\"bandwidthKBps\":{27:0.00},\"serverTickMs\":{28:0.00},\"clickFeedbackMs\":{29:0.00},\"deltaPackets\":{30},\"keyframePackets\":{31}}}",
                smoothedFps, avgFps, p95Ms, onePctLow, pointOnePctLow, gpuMs, avgR3d, avgUi, avgCpu,
                dc, cachedFallbackDrawCalls, setPass, tris, governor.CurrentRenderScale, governor.CurrentShadowResolution,
                VfxBudgetController.ActiveTotal, VfxBudgetController.ActiveCritical, VfxBudgetController.ActiveCosmetic,
                VfxBudgetController.CosmeticCap, VfxBudgetController.IsCosmeticThrottled ? "true" : "false",
                VfxBudgetController.TotalCulledCosmetic,
                governor.UsingWebGlTimerQuery ? "true" : "false",
                governor.SimulatedStressActive ? "true" : "false",
                netSnapshotHz, netPingMs, netJitterMs, netInterpDelayMs, netBandwidthKBps, netServerTickMs, netClickFeedbackMs,
                netDeltaPackets, netKeyframePackets);
            MobaReportPerf(json);
#endif
        }

        private void RecordFrameSample(float cpuLogicMs, float render3dMs, float ui2dMs)
        {
            cpuLogicSamples[sampleWriteIndex] = cpuLogicMs;
            render3dSamples[sampleWriteIndex] = render3dMs;
            ui2dSamples[sampleWriteIndex] = ui2dMs;
            sampleWriteIndex = (sampleWriteIndex + 1) % RollingWindow;
            if (sampleCount < RollingWindow) sampleCount++;
        }

        private float AverageOf(float[] samples)
        {
            if (sampleCount <= 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < sampleCount; i++) sum += samples[i];
            return sum / sampleCount;
        }

        private void ScanSceneGeometry1Hz()
        {
            int casters = 0;
            int visibleRenderers = 0;
            long totalTris = 0;
            scratchShaders.Clear();
            scratchUniqueMats.Clear();

            MeshRenderer[] mrs = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                if (mr.shadowCastingMode != ShadowCastingMode.Off) casters++;
                if (!mr.isVisible) continue;
                visibleRenderers++;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Mesh mesh = mf.sharedMesh;
                    int subCount = mesh.subMeshCount;
                    for (int s = 0; s < subCount; s++)
                    {
                        totalTris += mesh.GetIndexCount(s) / 3u;
                    }
                }
                AccumulateMaterials(mr);
            }

            SkinnedMeshRenderer[] smrs = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null || !smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                if (smr.shadowCastingMode != ShadowCastingMode.Off) casters++;
                if (!smr.isVisible) continue;
                visibleRenderers++;

                Mesh mesh = smr.sharedMesh;
                if (mesh != null)
                {
                    int subCount = mesh.subMeshCount;
                    for (int s = 0; s < subCount; s++)
                    {
                        totalTris += mesh.GetIndexCount(s) / 3u;
                    }
                }
                AccumulateMaterials(smr);
            }

            cachedShadowCasters = casters;
            cachedFallbackDrawCalls = visibleRenderers;
            cachedFallbackTris = totalTris;
            cachedFallbackPrograms = scratchShaders.Count;
            cachedFallbackMaterials = scratchUniqueMats.Count;
        }

        private void AccumulateMaterials(Renderer renderer)
        {
            scratchMaterials.Clear();
            renderer.GetSharedMaterials(scratchMaterials);
            for (int i = 0; i < scratchMaterials.Count; i++)
            {
                Material mat = scratchMaterials[i];
                if (mat == null) continue;
                scratchUniqueMats.Add(mat);
                if (mat.shader != null)
                {
                    scratchShaders.Add(mat.shader);
                }
            }
        }

        private void UpdateF3Text(
            Camera cam,
            MatchSnapshotMessage latest,
            int myUnitId,
            byte myTeam,
            UnitView myView,
            ChampionStatsSnapshot myStats,
            int smoothedFps,
            bool raycastHitValid,
            Vector2 lastRespawnSim,
            float now)
        {
            if (now >= nextSceneScan)
            {
                nextSceneScan = now + 1.0f;
                ScanSceneGeometry1Hz();
            }

            // 1. GPU Renderer (red alert on CPU Software Renderer such as SwiftShader / LLVMpipe / Basic Render)
            string gpuName = SystemInfo.graphicsDeviceName ?? "Unknown GPU";
            string gpuLower = gpuName.ToLowerInvariant();
            bool isSoftwareGpu = gpuLower.Contains("swiftshader")
                || gpuLower.Contains("llvmpipe")
                || gpuLower.Contains("basic render")
                || gpuLower.Contains("software")
                || gpuLower.Contains("warp");
            gpuLine.text = isSoftwareGpu
                ? $"GPU: {gpuName} [CPU SOFTWARE RENDERER!]"
                : $"GPU: {gpuName}";
            gpuLine.style.color = isSoftwareGpu
                ? new Color(1f, 0.28f, 0.24f)
                : new Color(0.55f, 0.96f, 0.72f);

            // 2. CanvasRes + DPR + MSAA + Cams + GraphicsAPI
            float dpr = 1f;
            if (hudRootRef != null && hudRootRef.panel != null && hudRootRef.panel.visualTree != null)
            {
                float panelW = hudRootRef.panel.visualTree.layout.width;
                if (panelW > 1f)
                {
                    dpr = Screen.width / panelW;
                }
            }
            else if (Screen.dpi > 1f)
            {
                dpr = Screen.dpi / 96f;
            }
            int qMsaa = QualitySettings.antiAliasing;
            int urpMsaa = 0;
            UniversalRenderPipelineAsset urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urpAsset != null)
            {
                urpMsaa = urpAsset.msaaSampleCount;
            }
            canvasLine.text = $"CanvasRes: {Screen.width}x{Screen.height} | DPR: {dpr:0.00} | MSAA: {qMsaa}x (URP:{urpMsaa}x) | Cams: {Camera.allCamerasCount} | API: {SystemInfo.graphicsDeviceType}";
            canvasLine.style.color = new Color(0.84f, 0.92f, 1.0f);

            // 3. FPS & Frame Time + ShadowCasters
            float frameMs = Time.unscaledDeltaTime * 1000f;
            perfLine.text = $"FPS: {smoothedFps} | Frame: {frameMs:0.0}ms | ShadowCasters: {cachedShadowCasters}";
            perfLine.style.color = (smoothedFps < 60 || cachedShadowCasters > 5)
                ? new Color(1f, 0.56f, 0.34f)
                : new Color(0.45f, 0.96f, 0.58f);

            // 4. 10-Frame Rolling Breakdown: CPU_LogicMs | Render3D_Ms | UI_2D_Ms
            float avgCpu = AverageOf(cpuLogicSamples);
            float avgRender3d = AverageOf(render3dSamples);
            float avgUi2d = AverageOf(ui2dSamples);
            timingLine.text = $"CPU_LogicMs: {avgCpu:0.00} | Render3D_Ms: {avgRender3d:0.00} | UI_2D_Ms: {avgUi2d:0.00} (avg 10f)";
            timingLine.style.color = (avgCpu + avgRender3d + avgUi2d) > 16.6f
                ? new Color(1f, 0.78f, 0.36f)
                : new Color(0.55f, 0.96f, 0.65f);

            // 5. DrawCalls | Tris | Programs (ProfilerRecorder primary; 1Hz GetIndexCount fallback when recorder returns 0)
            long dc = (recordersActive && drawCallsRecorder.Valid) ? drawCallsRecorder.LastValue : 0;
            long tris = (recordersActive && trianglesRecorder.Valid) ? trianglesRecorder.LastValue : 0;
            long setPass = (recordersActive && setPassRecorder.Valid) ? setPassRecorder.LastValue : 0;
            bool usedFallback = (dc <= 0 && tris <= 0);
            if (usedFallback)
            {
                dc = cachedFallbackDrawCalls;
                tris = cachedFallbackTris;
            }
            string progText = usedFallback
                ? $"{cachedFallbackPrograms} shd / {cachedFallbackMaterials} mat [1Hz est]"
                : $"{setPass} setPass ({cachedFallbackPrograms} shd)";
            geomLine.text = $"DrawCalls: {dc} | Tris: {tris:N0} | Programs: {progText}";
            geomLine.style.color = (dc > 70 || (!usedFallback && setPass > 25)) ? new Color(1f, 0.68f, 0.34f) : new Color(0.68f, 0.95f, 0.78f);

            // 5b. Auto-144 Governor & VFX Budgeter + GPU Timer telemetry [STEP-06A]
            string gpuSrc = governor.UsingWebGlTimerQuery ? "Q" : "R3D";
            string stressTag = governor.SimulatedStressActive ? " [STRESS]" : "";
            string vfxThrottleTag = VfxBudgetController.IsCosmeticThrottled ? " (50%)" : "";
            govLine.text = $"Gov: Scale={governor.CurrentRenderScale:0.00} | Shd={governor.CurrentShadowResolution} | Vfx={VfxBudgetController.ActiveCosmetic}/{VfxBudgetController.CosmeticCap}{vfxThrottleTag} | GPU={governor.RollingGpuMs:0.00}ms [{gpuSrc}]{stressTag}";
            govLine.style.color = governor.CurrentRenderScale < 0.99f
                ? new Color(1f, 0.84f, 0.36f)
                : new Color(0.62f, 0.94f, 0.96f);

            // 5c. 60 Hz Network, Delta Binary & Adaptive Interpolation telemetry [STEP-06B]
            string pingStr = netPingMs >= 0 ? $"{netPingMs}ms" : "--";
            netLine.text = string.Format(
                CultureInfo.InvariantCulture,
                "Net: {0}Hz ({1:0}rx) | Ping={2} (Jit={3:0.0}ms) | Interp={4:0.0}ms | {5:0.0}KB/s | Srv={6:0.00}ms | Click={7:0.0}ms",
                SimulationSettings.TicksPerSecond, netSnapshotHz, pingStr, netJitterMs,
                netInterpDelayMs, netBandwidthKBps, netServerTickMs, netClickFeedbackMs);
            netLine.style.color = (netServerTickMs > 2.0f || netClickFeedbackMs > 7.0f)
                ? new Color(1f, 0.78f, 0.36f)
                : new Color(0.72f, 0.96f, 0.64f);

            // 6. Scale & Camera
            float screenHeightPct = 0f;
            float worldScaleY = 1f;
            float camFov = cam != null ? cam.fieldOfView : 42f;
            if (myView != null && cam != null)
            {
                worldScaleY = myView.VisualScaleY;
                screenHeightPct = MeasureScreenHeightPercent(cam, myView);
            }
            var cfgScale = GameConfigService.Current.worldScaleAndCamera;
            scaleLine.text = $"Hero ScaleY: {worldScaleY:0.00} | ScreenH: {screenHeightPct:0.0}% (Target 8.0-9.5%) | Cam: Pitch {PixelView.PitchDegrees:0}° FOV {camFov:0}° Dist {PixelView.ActivePerspectiveDistance:0.0}m";
            bool scaleOk = screenHeightPct >= cfgScale.yasuoScreenHeightMin * 100f && screenHeightPct <= cfgScale.yasuoScreenHeightMax * 100f;
            scaleLine.style.color = scaleOk ? new Color(0.45f, 0.96f, 0.58f) : new Color(1f, 0.84f, 0.36f);

            // 7. Position, Fountain & Raycast (authoritative snapshot position with InvariantCulture decimal formatting)
            Vector3 wp = myView != null ? myView.transform.position : Vector3.zero;
            Vector2 simP = WorldScale.ToSimulation(wp);
            if (latest != null)
            {
                for (int i = 0; i < latest.Units.Count; i++)
                {
                    UnitSnapshot u = latest.Units[i];
                    if (u.Id == myUnitId)
                    {
                        simP = new Vector2(u.X, u.Y);
                        Vector3 authW = WorldScale.ToWorld(u.X, u.Y);
                        authW.y = MidLaneProps3D.SampleGroundY(authW.x, authW.z);
                        wp = authW;
                        break;
                    }
                }
            }
            bool inFountain = MapLayout.IsInOwnBaseFountain((Team)myTeam, new Vec2(simP.x, simP.y))
                || MapLayout.IsInOwnFountain((Team)myTeam, new Vec2(simP.x, simP.y));
            Vector3 respawnW = hasAuthoritativeRespawn
                ? lastAuthRespawnWorld
                : (lastRespawnSim != Vector2.zero ? WorldScale.ToWorld(lastRespawnSim.x, lastRespawnSim.y) : Vector3.zero);
            posLine.text = string.Format(
                CultureInfo.InvariantCulture,
                "Pos: ({0:F1}, {1:F2}, {2:F1}) | InFountain: {3} | RaycastHitValid: {4} | LastRespawn: ({5:F1}, {6:F1})",
                wp.x, wp.y, wp.z, inFountain, raycastHitValid, respawnW.x, respawnW.z);
            posLine.style.color = raycastHitValid ? Color.white : new Color(1f, 0.32f, 0.28f);

            // 8. UI Integrity & Flags
            int champLv = myStats != null ? myStats.Level : 1;
            int sumPips = 0;
            if (myStats != null && myStats.AbilityRanks != null)
            {
                for (int i = 0; i < myStats.AbilityRanks.Length; i++) sumPips += myStats.AbilityRanks[i];
            }
            uiLine.text = $"ChampLevel: {champLv} | SumSkillPips: {sumPips} | ConfigLoaded: {GameConfigService.LoadedFromDisk}";
            uiLine.style.color = sumPips > champLv ? new Color(1f, 0.25f, 0.25f) : new Color(0.75f, 0.94f, 0.80f);

            var f = GameConfigService.Current.featureFlags;
            flagsLine.text = $"Flags: Shadows={B(f.useHybridBlobShadows)} Fntn={B(f.useFountainSpawnOverride)} Scale={B(f.useSafeVisualContainerScale)} River={B(f.useShallowRiverShader)} Brush={B(f.useChunkyStylizedBrush)} Plates={B(f.useStrictTurretTierPlates)}";
        }

        private void TrackAuthoritativeRespawn(MatchSnapshotMessage latest, int myUnitId, byte myTeam)
        {
            if (latest == null || myUnitId <= 0)
            {
                return;
            }
            for (int i = 0; i < latest.Units.Count; i++)
            {
                UnitSnapshot u = latest.Units[i];
                if (u.Id != myUnitId) continue;

                bool aliveNow = u.State != (byte)UnitState.Dead;
                bool recallingNow = u.State == (byte)UnitState.Recalling;
                if (prevStateTracked)
                {
                    if (!prevAlive && aliveNow)
                    {
                        lastAuthRespawnWorld = WorldScale.ToWorld(u.X, u.Y);
                        hasAuthoritativeRespawn = true;
                    }
                    else if (prevRecalling && !recallingNow && aliveNow)
                    {
                        Vec2 pos = new Vec2(u.X, u.Y);
                        if (MapLayout.IsInOwnBaseFountain((Team)myTeam, pos) || MapLayout.IsInOwnFountain((Team)myTeam, pos))
                        {
                            lastAuthRespawnWorld = WorldScale.ToWorld(u.X, u.Y);
                            hasAuthoritativeRespawn = true;
                        }
                    }
                }
                prevStateTracked = true;
                prevAlive = aliveNow;
                prevRecalling = recallingNow;
                break;
            }
        }

        private static string B(bool v) => v ? "ON" : "OFF";

        private static float MeasureScreenHeightPercent(Camera cam, UnitView view)
        {
            if (cam == null || view == null) return 0f;
            Vector3 feet = view.transform.position;
            Vector3 head = feet + Vector3.up * view.HeadHeight;
            Vector3 vpFeet = cam.WorldToViewportPoint(feet);
            Vector3 vpHead = cam.WorldToViewportPoint(head);
            return Mathf.Abs(vpHead.y - vpFeet.y) * 100f;
        }

        private void UpdateF4Gizmos(MatchSnapshotMessage latest, Dictionary<int, UnitView> allViews, Team myTeam)
        {
            activeRingCount = 0;

            // 1. 3-Radius concentric circles (Green=Gameplay, Yellow=Pathing, Blue=Selection) on Champions, Minions, Towers
            foreach (UnitSnapshot u in latest.Units)
            {
                if (u.State == (byte)UnitState.Dead) continue;
                UnitKind kind = (UnitKind)u.Kind;
                if (kind != UnitKind.Champion && kind != UnitKind.Minion && kind != UnitKind.Tower && kind != UnitKind.Dummy) continue;
                UnitView v;
                if (!allViews.TryGetValue(u.Id, out v) || v == null) continue;

                Vector3 pos = v.transform.position;
                float gpR = WorldScale.ToMeters(u.Radius);
                float pathR = kind == UnitKind.Champion ? 0.35f : (kind == UnitKind.Minion ? 0.32f : gpR);
                float selR = kind == UnitKind.Champion ? 0.78f : (kind == UnitKind.Tower ? 1.05f : 0.58f);

                DrawCircle(pos, gpR, new Color(0.20f, 0.95f, 0.35f, 0.85f), 24);
                if (kind == UnitKind.Tower)
                {
                    // Hard Turret PathingRadius collision ring [STEP-02] in vivid orange-red so penetration checks are immediately visible
                    DrawCircle(pos, pathR, new Color(1.0f, 0.32f, 0.08f, 0.96f), 32);
                }
                else
                {
                    DrawCircle(pos, pathR, new Color(1.0f, 0.85f, 0.20f, 0.85f), 20);
                }
                DrawCircle(pos, selR, new Color(0.25f, 0.72f, 1.0f, 0.75f), 24);
            }

            // 2. FountainAuraZone (R = 850u = 8.5m) + 5 SpawnSlots on Blue & Red Fountains
            DrawFountainGizmos(Team.Blue, new Color(0.22f, 0.85f, 1.0f, 0.85f));
            DrawFountainGizmos(Team.Red, new Color(1.0f, 0.34f, 0.28f, 0.85f));

            // 3. Mid-lane river VisionBrushPolygons (Top & Bottom river brushes)
            DrawBrushPolygon(1, new Color(0.45f, 1.0f, 0.35f, 0.90f));
            DrawBrushPolygon(2, new Color(0.45f, 1.0f, 0.35f, 0.90f));

            for (int i = activeRingCount; i < ringPool.Count; i++)
            {
                ringPool[i].enabled = false;
            }
        }

        private void DrawFountainGizmos(Team team, Color col)
        {
            Vec2 fSim = MapLayout.BaseFountainOf(team);
            Vector3 center = WorldScale.ToWorld(fSim.X, fSim.Y);
            center.y = MidLaneProps3D.SampleGroundY(center.x, center.z);
            DrawCircle(center, WorldScale.ToMeters(MapLayout.BaseFountainRadius), col, 40);
            for (int i = 0; i < 5; i++)
            {
                Vec2 slotSim = MapLayout.BaseFountainSpawnSlot(team, i);
                Vector3 sp = WorldScale.ToWorld(slotSim.X, slotSim.Y);
                sp.y = MidLaneProps3D.SampleGroundY(sp.x, sp.z);
                DrawCircle(sp, 0.32f, Color.white, 12);
            }
        }

        private void DrawBrushPolygon(int brushIndex, Color col)
        {
            float cx = MapLayout.Length * 0.5f;
            float hx = MapLayout.BrushHalfLengthX;
            float yMin = brushIndex == 1 ? MapLayout.BrushMinAbsY : -MapLayout.HalfWidth;
            float yMax = brushIndex == 1 ? MapLayout.HalfWidth : -MapLayout.BrushMinAbsY;

            LineRenderer lr = RentLine(col, 0.06f);
            lr.loop = true;
            lr.positionCount = 4;
            Vector3[] pts = new Vector3[4]
            {
                GroundWorld(cx - hx, yMin),
                GroundWorld(cx + hx, yMin),
                GroundWorld(cx + hx, yMax),
                GroundWorld(cx - hx, yMax)
            };
            lr.SetPositions(pts);
        }

        private static Vector3 GroundWorld(float simX, float simY)
        {
            Vector3 w = WorldScale.ToWorld(simX, simY);
            w.y = MidLaneProps3D.SampleGroundY(w.x, w.z) + 0.12f;
            return w;
        }

        private void DrawCircle(Vector3 center, float radius, Color color, int segments)
        {
            LineRenderer lr = RentLine(color, 0.045f);
            lr.loop = true;
            lr.positionCount = segments;
            float y = center.y + 0.09f;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, y, center.z + Mathf.Sin(a) * radius));
            }
        }

        private LineRenderer RentLine(Color color, float width)
        {
            LineRenderer lr;
            if (activeRingCount < ringPool.Count)
            {
                lr = ringPool[activeRingCount];
            }
            else
            {
                GameObject obj = new GameObject("Gizmo_" + activeRingCount);
                obj.transform.SetParent(gizmoRoot, false);
                lr = obj.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = lineMat;
                ringPool.Add(lr);
            }
            activeRingCount++;
            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;
            return lr;
        }

        private static Label MakeLine(string text, Color color)
        {
            Label lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = 10;
            lbl.style.color = color;
            lbl.style.marginBottom = 2;
            lbl.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 0f, color = Color.black };
            return lbl;
        }

        public void Dispose()
        {
            if (subscribedRenderCallbacks)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
                RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
                subscribedRenderCallbacks = false;
            }
            governor.Dispose();
            StopProfilers();
            if (overlayRoot != null)
            {
                overlayRoot.RemoveFromHierarchy();
            }
            if (gizmoRoot != null)
            {
                UnityEngine.Object.Destroy(gizmoRoot.gameObject);
            }
            if (lineMat != null)
            {
                UnityEngine.Object.Destroy(lineMat);
            }
        }
    }
}
