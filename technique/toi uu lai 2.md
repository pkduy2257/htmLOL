# ĐẶC TẢ KỸ THUẬT, CHỈ THỊ AGENT & QUY CHUẨN BÀN GIAO KIỂM DUYỆT (`V2.2-AGENT-RUNBOOK-VERIFIED`)

* **Mã tài liệu:** `LOL-PERF-AGENT-RUNBOOK-V2.2`
* **Ngày cập nhật:** `26/11/2026`
* **Tài liệu liên kết:** `LoL_DeepFix_And_Regression_Prevention_Spec.md` (`STEP-01 / PERF-02`)
* **Mục đích:** Tài liệu nguồn duy nhất vừa đặc tả thông số kỹ thuật, vừa nhúng **Chỉ thị Thực thi (`[AGENT DIRECTIVE]`)**, **Quy chuẩn Gói Bàn giao Kiểm duyệt (`REVIEW EVIDENCE PACKET`)** và **Nhật ký Nghiệm thu + Ticket `FIX-01`** để AI Coding Agent vận hành có kiểm soát, không phá hệ thống.
* **Mốc hiện tại:** `WAVE-ALL-VERIFY` đạt **`[VERDICT: CONDITIONAL PASS]`** (`60.0 FPS` khóa cứng ở $1920 \times 1080$ trên Intel UHD Graphics; `CPU_LogicMs: 0.61 ms`, `Render3D_Ms: 1.63 ms`, `UI_2D_Ms: 0.28 ms`) $\rightarrow$ Chờ duyệt thị giác $4$ ảnh PNG + hoàn tất **`FIX-01`** (Git Baseline Commit, đồng bộ `PC_RPAsset`, nghiệm thu thực tế Release Brotli `.br` trên `wwwroot`) để chốt **`FULL PASS`** và chuyển sang `STEP-02` (Logic Hồi sinh / Chống xuyên Trụ / AI Lính).

---

## PHẦN 0: GIAO THỨC KHỞI ĐỘNG & LUẬT BẮT BUỘC CHO AI AGENT (`[AGENT-BOOT]`)

### 0.1. Bản đồ Kiến trúc Dự án (Đã cập nhật sau `WAVE 1A` $\rightarrow$ `1D`)

* **Client WebGL 3D:** Unity 6 (`6000.3.26f1`), URP `17.3.0`, Custom HLSL Shaders (`MobaToon`, `MobaToonEnv` 1-Pass mới, `MobaRiftRiver`, `MobaRiftBush`, `MobaRiftFoliage`, `MobaGlow`), Editor Preset (`WebGLPerfPreset.cs`), UI Toolkit (`UIElements` + `USS` + `Minimap.cs` Texture2D $12\text{ Hz}$), Legacy Animation (`BasedOnRenderers`), lưới bản đồ nén `SR3G` (`sr_full_map11.bytes`), NativeWebSocket.
* **Lõi Dùng chung (`shared/`):** `Moba.Simulation` (C# thuần, $30\text{ Hz}$ Server-Authoritative, vật lý 2.5D, Spatial Hash Grid $200 \times 200$, 3-Radius), `Moba.Protocol`.
* **Backend (`server/Moba.Server/`):** ASP.NET Core `.NET 10` (`net10.0`), WebSockets $30\text{ ticks/s}$, JWT Bearer, EF Core + SQL Server, StaticFileOptions hỗ trợ `.br` / `.gz` / `.wasm`.
* **Kiểm thử & Công cụ (`tests/`, `scripts/`, `tools/`):** xUnit (`Moba.Simulation.Tests` $205$ tests, `Moba.Server.Tests` $66$ tests), Unity EditMode Tests (`1.6.0`), Playwright E2E (`playwright-core` + `TestBridge`), `scripts/dev.ps1` (`-Profile Dev | Release`), Python/Blender asset tools.

### 0.2. `[AGENT DIRECTIVE — GLOBAL PROTOCOL]`

> **CHỈ THỊ BẮT BUỘC MỌI PHIÊN LÀM VIỆC:**
> 1. **Chế độ 2 Pha cứng (`AUDIT FIRST` $\rightarrow$ `WAIT APPROVE` $\rightarrow$ `EXECUTE`):** Khi được giao bất kỳ `WAVE` hay `FIX` nào, Agent **chỉ chạy `PHASE A (AUDIT)` ở chế độ chỉ đọc (Read-Only)**, in đúng mẫu **Báo cáo Kiểm toán** bên dưới và **DỪNG LẠI CHỜ LỆNH `APPROVE`**. Tuyệt đối không tự ý gộp nhiều Wave hoặc tự ý ghi file ở `PHASE A`.
> 2. **1 Wave/Ticket = 1 Phạm vi Khóa cứng:** Chỉ chỉnh sửa các file trong `ALLOWED_FILES`. Mọi file trong `FROZEN_FILES` là vùng cấm tuyệt đối.
> 3. **Khóa An toàn Git (`Git Diff Mandatory`):** Mọi đợt triển khai kể từ sau `FIX-01` bắt buộc thực hiện trên nền kho Git đã có commit mốc sạch (`.gitignore` chặn `artifacts/` và các file `.zip` dung lượng lớn) để `git diff --stat` luôn phản ánh chính xác $100\%$ phạm vi sửa đổi.
> 4. **Cấm đoán cấu trúc YAML `.asset` của Unity 6:** Không tự tay chỉnh sửa hàng loạt dòng trong `PC_RPAsset.asset`, `Mobile_RPAsset.asset`, `PC_Renderer.asset`. Bắt buộc cập nhật qua `WebGLPerfPreset.cs` (`SerializedObject`) và xác minh lại bằng Unity EditMode Test.
> 5. **Bảo toàn $100\%$ Hợp đồng `TestBridge` & `Playwright E2E`:** Không đổi tên `VisualElement.name`, USS selector, hay các hàm public mà `TestBridge` / `MatchView` đang gọi.
> 6. **Tách biệt Profile `Dev` vs `Release`:** Cấm ép nén Brotli (`.br`) vào vòng lặp dev/test hàng ngày trong `scripts/dev.ps1`.
> 7. **Bắt buộc xuất Gói Bàn giao Kiểm duyệt (`Review Evidence Packet`):** Kết thúc `PHASE B` của mọi Wave/Ticket, Agent **bắt buộc tự động thu thập và ghi đầy đủ bằng chứng vào thư mục `artifacts/review/<WAVE_ID>/`** đúng cấu trúc & định dạng quy định ở **Phần 5**. Thiếu ảnh, thiếu `telemetry.json` hoặc thiếu log test raw được coi là **chưa hoàn thành**.
> 8. **Dừng khẩn cấp (`Hard Stop`):** Nếu xuất hiện lỗi biên dịch, lỗi Console mới, lỗi deserialization `.asset`, mất Raycast chuột, hoặc gãy test tự động $\rightarrow$ **dừng ngay, hoàn tác thay đổi của bước đó và báo cáo nguyên nhân gốc**.

### 0.3. Định dạng Báo cáo Chuẩn (Agent bắt buộc trả đúng mẫu này)

* **Mẫu Báo cáo `PHASE A (AUDIT)`:**
  1. `BASELINE / CONTEXT`: Tóm tắt trạng thái code thực tế đọc được ở các file mục tiêu.
  2. `CHANGE PLAN`: Liệt kê từng file sẽ sửa, hàm/dòng cụ thể sẽ thay đổi và lý do.
  3. `RISK & SAFETY`: Liệt kê toàn bộ tham chiếu liên quan (`TestBridge`, `MatchAtmosphere`, shader phụ thuộc...) và cách giữ tương thích ngược.
  4. `VERIFICATION PLAN`: Danh sách test và chỉ số `F3` sẽ dùng để kiểm chứng.
  5. Kết thúc bằng dòng: **`CHỜ LỆNH APPROVE ĐỂ TRIỂN KHAI PHASE B CỦA [WAVE-XX / FIX-XX].`**

* **Mẫu Báo cáo `PHASE B (EXECUTION)` (Ghi song song ra chat và file `artifacts/review/<WAVE_ID>/report.md`):**
  1. `METADATA & SCOPE PROOF`: Branch/Commit, Profile build, kết quả nguyên văn `git status --short` và `git diff --stat` (chứng minh $100\%$ file sửa nằm trong `ALLOWED_FILES`).
  2. `DIFF SUMMARY`: Tóm tắt thay đổi kỹ thuật theo từng file.
  3. `BEFORE vs. AFTER TELEMETRY`: Bảng đối chiếu trực tiếp chỉ số từ `BASELINE` / mốc trước và `<WAVE_ID>/telemetry.json`.
  4. `RAW TEST RESULTS`: Tổng số pass/fail và trích dẫn log lệnh chạy thật (`dotnet test`, Unity EditMode, Playwright E2E).
  5. `EVIDENCE PACKET INDEX`: Danh sách đường dẫn tới toàn bộ file ảnh, JSON, log đã xuất trong `artifacts/review/<WAVE_ID>/`.
  6. `EXIT GATE STATUS`: Chấm `[PASS] / [FAIL] / [PENDING]` kèm bằng chứng cụ thể cho từng dòng `EXIT GATE`.

---

## PHẦN 1: `WAVE 1A` — XỬ LÝ NGHI PHẠM #1 (GPU PIPELINE, URP 17.3.0, `MatchAtmosphere.cs` & `index.html`)

### 1.1. Chẩn đoán Điểm nghẽn Gốc

* **Vị trí code đã định vị:** `PC_RPAsset.asset#L22-L69`, `Mobile_RPAsset.asset#L22-L69`, `PC_Renderer.asset#L61-L86`, `MatchAtmosphere.cs#L135-L150`, `index.html#L29-L37`.
* **Nguyên nhân gây $600 - 1000\text{ ms/frame}$ ngay cả khi đứng một mình tại Bệ Đá Cổ:** URP chạy đồng thời `ShadowMap` $4096 \times 4096 \times 4$ Cascades (`Soft Shadow Quality 3`), `DepthPrepass`, `OpaqueCopy`, `Full-Res SSAO (Downsample: 0)`, `MSAA 4x`, `SMAA High`, `HDR Bloom/ColorGrading` và không giới hạn `devicePixelRatio` tại `index.html`.

### 1.2. Đặc tả Thông số Chuẩn

#### A. Bảng Cấu hình URP 17.3.0 (`Default WebGL` vs `High Preset`)

| Tham số URP 17.3.0 / Runtime | Trước tối ưu (Nghẽn) | `Default WebGL` *(Mặc định)* | `High` *(Tùy chọn)* | File tác động |
| :--- | :--- | :--- | :--- | :--- |
| **Main Light Shadow Resolution** | `4096` | **`1024`** | `2048` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Shadow Cascades** | `4 Cascades` | **`1 Cascade`** | `2 Cascades` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Soft Shadows Quality** | `Quality 3 (High)` | **`Quality 1 (Low)`** | `Quality 2 (Medium)` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Additional Light Shadows** | `Enabled (1)` | **`Disabled (0)`** *(đồng bộ ở `FIX-01`)* | `Disabled (0)` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Depth Texture (`DepthPrepass`)** | `Enabled` | **`Disabled`** | `Disabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Opaque Texture (`OpaqueCopy`)** | `Enabled` | **`Disabled`** | `Disabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **SSAO Renderer Feature** | `Enabled (Downsample: 0)` | **`Disabled`** | `Enabled (Downsample: 1, Low)` | `PC_Renderer.asset#L61-L86` |
| **HDR (`Supports HDR`)** | `Enabled` | **`Disabled`** | `Enabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **MSAA (`Anti Aliasing`)** | `4x` | **`Disabled (1x)`** | `2x` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Camera Post Anti-Aliasing** | `SMAA High` | **`None`** | `FXAA` | `MatchAtmosphere.cs#L135-L150` |
| **Color Grading Mode & LUT** | `HDR / LUT 32` | **`LDR / LUT 16`** *(LUT $16^3$)* | `HDR / LUT 32` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Bloom (`Global Volume`)** | `Enabled (Full-Res)` | **`Disabled`** | `Enabled (HQ Filtering: Off)` | `MatchAtmosphere.cs#L135-L150` |
| **SRP Batcher** | Chưa kiểm chuẩn | **`Enabled`** | `Enabled` | `PC_RPAsset` / `Mobile_RPAsset` |

#### B. Cấu hình Mẫu `index.html` (Pre-flight GPU Check + Khóa `DPR`) & Playwright GPU

```javascript
// Chèn vào WebGL template index.html trước createUnityInstance
function detectWebGLRenderer() {
  const probe = document.createElement('canvas');
  const gl = probe.getContext('webgl2', { powerPreference: 'high-performance' });
  if (!gl) return { ok: false, renderer: 'NO_WEBGL2', isSoftware: true };

  const ext = gl.getExtension('WEBGL_debug_renderer_info');
  const renderer = ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : 'UNKNOWN';
  const isSoftware = /swiftshader|llvmpipe|basic render|software/i.test(renderer);
  gl.getExtension('WEBGL_lose_context')?.loseContext();
  return { ok: true, renderer, isSoftware };
}

const gpuCheck = detectWebGLRenderer();
window.__MOBA_GPU_INFO__ = gpuCheck;
if (gpuCheck.isSoftware) {
  console.warn('[GPU-PREFLIGHT] Software renderer detected:', gpuCheck.renderer);
}

const config = {
  dataUrl: buildUrls.dataUrl,
  frameworkUrl: buildUrls.frameworkUrl,
  codeUrl: buildUrls.codeUrl,
  streamingAssetsUrl: 'StreamingAssets',
  devicePixelRatio: gpuCheck.isSoftware ? 1.0 : Math.min(window.devicePixelRatio || 1, 1.25),
  webglContextAttributes: {
    powerPreference: 'high-performance',
    antialias: false,
    preserveDrawingBuffer: false
  }
};
```

```javascript
// Cờ khởi chạy GPU phần cứng trong bộ test Playwright (playwright-core)
const browser = await chromium.launch({
  headless: false,
  args: [
    '--ignore-gpu-blocklist',
    '--use-gl=angle',
    '--use-angle=d3d11', // Windows; macOS: 'metal', Linux: 'vulkan'
    '--enable-webgl'
  ]
});
```

#### C. Ánh xạ $5$ Thanh trượt Cài đặt Màu Custom LMHT (Không ảnh hưởng UI Toolkit HUD)

```csharp
public void ApplyCustomColorSettings(float colorLevel, float gamma, float brightness, float contrast)
{
    _colorAdjustments.saturation.value = colorLevel - 50f;              // [0..100] -> [-50..+50]
    _colorAdjustments.postExposure.value = (brightness - 50f) / 50f;    // [0..100] -> [-1.0..+1.0] EV
    _colorAdjustments.contrast.value = (contrast - 50f) * 0.6f;         // [0..100] -> [-30..+30]
    _liftGammaGain.gamma.value = new Vector4(1f, 1f, 1f, (gamma - 50f) / 100f);
}
```

### 1.3. `[AGENT DIRECTIVE — WAVE 1A]` *(Trạng thái: `PASS` — đồng bộ `m_AdditionalLightShadowsSupported = 0` trong `FIX-01`)*

* **`ALLOWED_FILES`:**
  * `client/MobaClient/Assets/WebGLTemplates/Moba/index.html`
  * `client/MobaClient/Assets/Editor/WebGLPerfPreset.cs`
  * `client/MobaClient/Assets/Settings/PC_RPAsset.asset`, `Mobile_RPAsset.asset`, `PC_Renderer.asset` (qua `WebGLPerfPreset.cs`).
  * `client/MobaClient/Assets/Scripts/Match/MatchAtmosphere.cs`
  * Script launch Chromium trong bộ test Playwright.
* **`FROZEN_FILES`:** `Moba.Simulation`, `Moba.Server`, `Minimap.cs`, các file `.shader`, `MidLaneProps3D.cs`, `RiftEcology3D.cs`, HUD UXML/USS.
* **`EXIT GATE [WAVE 1A]`:**
  * [x] `F3 Profiler V2` báo GPU phần cứng thật (`Intel UHD Graphics D3D11`), `MSAA: 0x (URP:1x)`, `Cams: 1`.
  * [x] `Render3D_Ms` tại Bệ Đá Cổ hạ xuống `1.28 ms` (giảm $> 95\%$ so với `BASELINE`).
  * [x] `audit_dump.txt` chứng minh tắt `SSAO`, `DepthTexture`, `OpaqueTexture`, `HDR`, `4K Shadow`, `SMAA High`, `Bloom`.
  * [x] Unity EditMode Tests + Playwright Smoke Test `PASS`, $0$ lỗi Console.

---

## PHẦN 2: `WAVE 1B` — XỬ LÝ NGHI PHẠM #3 (`Minimap.cs`, `Painter2D` $\rightarrow$ `Texture2D` & `UpdateChampionPortraits()`)

### 2.1. Chẩn đoán Điểm nghẽn Gốc

* **Vị trí code đã định vị:** `MatchView.cs#L2995` $\rightarrow$ `Minimap.cs#L199-L200` $\rightarrow$ `Minimap.cs#L381-L600`.
* **Nguyên nhân gây nghẽn CPU WASM (`UI_2D_Ms`):**
  1. Gọi `canvas.MarkDirtyRepaint()` mỗi khung hình ép UI Toolkit chia lưới vector `Painter2D` trên CPU cho $324$ ô Fog of War và toàn bộ icon đơn vị.
  2. `UpdateChampionPortraits()` ghi đè `style.left`, `style.top`, `style.border*`, `style.backgroundImage` mỗi khung hình gây **Yoga Layout Thrashing**.

### 2.2. Đặc tả Kỹ thuật & Code Hợp đồng `0-GC`

* **Cảnh báo bắt buộc về định dạng Texture trên WebGL 2:** `TextureFormat.R8` trên WebGL 2 trả về `(R, 0, 0, 1)`. Nếu gán trực tiếp vào `VisualElement.style.backgroundImage`, lớp Fog sẽ hiện **màu đỏ đặc**. Vì vậy bắt buộc tách $2$ texture:
  * `_worldFogR8` (`TextureFormat.R8`, $128 \times 128$, $16\text{ KB}$) $\rightarrow$ Gửi toàn cục qua `Shader.SetGlobalTexture("_WorldFogTex", _worldFogR8)` cho Shader 3D.
  * `_uiFogRgba` (`TextureFormat.RGBA32`, $128 \times 128$, $64\text{ KB}$) $\rightarrow$ Ghi `Color32(6, 12, 24, fogAlpha)` cho lớp phủ Minimap UI Toolkit.
* **Tần suất cập nhật Fog:** Khóa ở $12\text{ Hz}$ (`1f / 12f` giây/lần), chi phí CPU $< 0.1\text{ ms}$.
* **Chấm lính & Chân dung Tướng:** Đặt cố định `left: 0; top: 0;` trong USS; di chuyển hoàn toàn bằng `style.translate` (GPU-composited) chỉ khi $|\Delta x| + |\Delta y| \ge 0.25\text{ px}$; chỉ gán lại `backgroundImage` và `borderColor` khi thực sự đổi giá trị (`ChampionBadgeCache` Dirty-Check).

```csharp
using System;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class MinimapFogController : IDisposable
{
    private const int GridSize = 128;
    private const float UpdateIntervalSec = 1f / 12f; // 12 Hz

    private readonly Texture2D _worldFogR8;
    private readonly Texture2D _uiFogRgba;
    private readonly byte[] _visionBuffer = new byte[GridSize * GridSize];
    private readonly Color32[] _uiColorBuffer = new Color32[GridSize * GridSize];
    private readonly VisualElement[] _minionDotPool;
    private readonly Vector2[] _minionLastPos;
    private readonly bool[] _minionLastVisible;

    private float _accumulator;
    private static readonly int WorldFogTexId = Shader.PropertyToID("_WorldFogTex");
    private static readonly Color AllyColor = new(0.22f, 0.65f, 1f, 1f);
    private static readonly Color EnemyColor = new(0.95f, 0.28f, 0.25f, 1f);

    public MinimapFogController(VisualElement fogLayer, VisualElement unitsLayer, int maxMinions = 64)
    {
        _worldFogR8 = new Texture2D(GridSize, GridSize, TextureFormat.R8, mipChain: false, linear: true)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Shader.SetGlobalTexture(WorldFogTexId, _worldFogR8);

        _uiFogRgba = new Texture2D(GridSize, GridSize, TextureFormat.RGBA32, mipChain: false, linear: false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        fogLayer.style.backgroundImage = Background.FromTexture2D(_uiFogRgba);

        _minionDotPool = new VisualElement[maxMinions];
        _minionLastPos = new Vector2[maxMinions];
        _minionLastVisible = new bool[maxMinions];

        for (int i = 0; i < maxMinions; i++)
        {
            var dot = new VisualElement();
            dot.AddToClassList("minimap-dot-minion");
            dot.style.left = 0f;
            dot.style.top = 0f;
            dot.style.display = DisplayStyle.None;
            unitsLayer.Add(dot);
            _minionDotPool[i] = dot;
            _minionLastPos[i] = new Vector2(float.NaN, float.NaN);
        }
    }

    public void TickFog(float deltaTime, ReadOnlySpan<VisionSource> sources, float mapWorldSize)
    {
        _accumulator += deltaTime;
        if (_accumulator < UpdateIntervalSec) return;
        _accumulator = 0f;

        Array.Clear(_visionBuffer, 0, _visionBuffer.Length);
        float invWorld = GridSize / mapWorldSize;

        for (int s = 0; s < sources.Length; s++)
        {
            int cx = Mathf.Clamp((int)(sources[s].WorldX * invWorld), 0, GridSize - 1);
            int cy = Mathf.Clamp((int)(sources[s].WorldZ * invWorld), 0, GridSize - 1);
            int r = Mathf.Max(1, (int)(sources[s].VisionRadius * invWorld));
            StampCircle(cx, cy, r);
        }

        for (int i = 0; i < _visionBuffer.Length; i++)
        {
            byte fogAlpha = (byte)(175 - (_visionBuffer[i] * 175 / 255));
            _uiColorBuffer[i] = new Color32(6, 12, 24, fogAlpha);
        }

        _worldFogR8.SetPixelData(_visionBuffer, 0);
        _worldFogR8.Apply(updateMipmaps: false, makeNoLongerReadable: false);

        _uiFogRgba.SetPixelData(_uiColorBuffer, 0);
        _uiFogRgba.Apply(updateMipmaps: false, makeNoLongerReadable: false);
    }

    public void SyncMinionDots(ReadOnlySpan<MinimapUnitData> units, float mapWorldSize, float minimapPx)
    {
        int count = Mathf.Min(units.Length, _minionDotPool.Length);
        float scale = minimapPx / mapWorldSize;

        for (int i = 0; i < count; i++)
        {
            var dot = _minionDotPool[i];
            if (!_minionLastVisible[i])
            {
                dot.style.display = DisplayStyle.Flex;
                _minionLastVisible[i] = true;
            }

            float x = units[i].WorldX * scale - 2.5f;
            float y = minimapPx - (units[i].WorldZ * scale) - 2.5f;
            var prev = _minionLastPos[i];

            if (float.IsNaN(prev.x) || Mathf.Abs(x - prev.x) + Mathf.Abs(y - prev.y) >= 0.25f)
            {
                dot.style.translate = new Translate(x, y, 0f);
                _minionLastPos[i] = new Vector2(x, y);
            }
            dot.style.backgroundColor = units[i].IsAlly ? AllyColor : EnemyColor;
        }

        for (int i = count; i < _minionDotPool.Length; i++)
        {
            if (_minionLastVisible[i])
            {
                _minionDotPool[i].style.display = DisplayStyle.None;
                _minionLastVisible[i] = false;
            }
        }
    }

    public static void UpdatePortraitZeroThrash(
        ref PortraitCache cache, float x, float y, bool visible, Color borderColor, Texture2D portraitTex)
    {
        if (cache.Visible != visible)
        {
            cache.Element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            cache.Visible = visible;
        }
        if (!visible) return;

        if (Mathf.Abs(x - cache.LastX) + Mathf.Abs(y - cache.LastY) >= 0.25f)
        {
            cache.Element.style.translate = new Translate(x, y, 0f);
            cache.LastX = x;
            cache.LastY = y;
        }
        if (cache.LastBorder != borderColor)
        {
            cache.Element.style.borderTopColor = borderColor;
            cache.Element.style.borderBottomColor = borderColor;
            cache.Element.style.borderLeftColor = borderColor;
            cache.Element.style.borderRightColor = borderColor;
            cache.LastBorder = borderColor;
        }
        if (cache.LastTex != portraitTex)
        {
            cache.Element.style.backgroundImage = Background.FromTexture2D(portraitTex);
            cache.LastTex = portraitTex;
        }
    }

    private void StampCircle(int cx, int cy, int r)
    {
        int r2 = r * r;
        int minY = Mathf.Max(0, cy - r), maxY = Mathf.Min(GridSize - 1, cy + r);
        int minX = Mathf.Max(0, cx - r), maxX = Mathf.Min(GridSize - 1, cx + r);

        for (int y = minY; y <= maxY; y++)
        {
            int dy = y - cy;
            int row = y * GridSize;
            for (int x = minX; x <= maxX; x++)
            {
                int dx = x - cx;
                if (dx * dx + dy * dy <= r2)
                    _visionBuffer[row + x] = 255;
            }
        }
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(_worldFogR8);
        UnityEngine.Object.Destroy(_uiFogRgba);
    }
}

public struct PortraitCache
{
    public VisualElement Element;
    public float LastX, LastY;
    public bool Visible;
    public Color LastBorder;
    public Texture2D LastTex;
}
public readonly struct VisionSource { public readonly float WorldX, WorldZ, VisionRadius; }
public readonly struct MinimapUnitData { public readonly float WorldX, WorldZ; public readonly bool IsAlly; }
```

### 2.3. `[AGENT DIRECTIVE — WAVE 1B]` *(Trạng thái: `PASS` về hiệu năng — chờ soi thị giác `04_minimap_smoke.png`)*

* **`ALLOWED_FILES`:** `client/MobaClient/Assets/Scripts/UI/Minimap.cs`, điểm gọi trong `MatchView.cs`, USS/UXML Minimap.
* **`FROZEN_FILES`:** `Moba.Simulation`, `Moba.Protocol`, `TestBridge`, các script 3D, shader, `PC_RPAsset.asset`.
* **`EXIT GATE [WAVE 1B]`:**
  * [x] `F3 Profiler V2` báo `UI_2D_Ms` đạt **`0.28 - 0.42 ms`** ($\le 1.5\text{ ms}$) trong giao tranh Đường Giữa.
  * [x] Đã xóa hoàn toàn vòng lặp `Painter2D` $324$ ô Fog; cập nhật `128x128` $12\text{ Hz}$ (`R8` + `RGBA32`), pool $64$ chấm lính và `ChampionBadgeCache` dirty-check `>= 0.25px`.
  * [ ] *(Chờ Reviewer soi ảnh `04_minimap_smoke.png`)* Xác nhận trực quan lớp Fog màu xanh đen mịn (không đỏ đặc) và chấm lính đúng tọa độ.

---

## PHẦN 3: `WAVE 1C` — XỬ LÝ NGHI PHẠM #2 ($6$ CUSTOM SHADERS, $113$ MATERIALS, $233{,}246$ ĐỈNH BỤI CỎ & `SR3G`)

### 3.1. Chẩn đoán Điểm nghẽn Gốc

* **Vị trí code đã định vị:** `MidLaneProps3D.cs#L265-L330` ($161$ chunk non-bush, $113$ unique materials từ $114$ texture Riot), `RiftEcology3D.cs#L315-L380` (`StylizedChunkyBrushes` dựng từ $233{,}246$ đỉnh), `MobaToon.shader` ($3$ pass + `ddx/ddy` micro-relief + `OrganicField` procedural moss), `MobaRiftRiver.shader`, loader `sr_full_map11.bytes` (`SR3G`).

### 3.2. Đặc tả Kỹ thuật Đã Áp dụng

1. **Chuẩn hóa `SRP Batcher: compatible` cho toàn bộ $6/6$ Custom Shaders (`MobaToon`, `MobaToonEnv`, `MobaRiftRiver`, `MobaRiftBush`, `MobaRiftFoliage`, `MobaGlow`):**
   * Tách `MobaToonEnv.shader` (`Shader "Moba/ToonEnv"` — chỉ $2$ pass `UniversalForward` + `ShadowCaster`, loại bỏ `InkingOutline` & `XRaySilhouette`) dùng cho Map11, Trụ, Nhà Lính, Nhà Chính, Lính, Hình Nộm, Đế bụi cỏ $\rightarrow$ giảm $\approx 66\%$ đỉnh & draw call thừa. Giữ `Moba/Toon` (3-Pass) riêng cho Tướng.
   * Đặt `CBUFFER_START(UnityPerMaterial) ... CBUFFER_END` đồng nhất trong `HLSLINCLUDE` cho tất cả Pass.
2. **Tối ưu Fragment Shader `MobaToon` & `MobaToonEnv`:**
   * Đóng gói `ddx/ddy` micro-relief và `OrganicField` procedural moss sau `#pragma shader_feature_local _MOBA_MICRO_RELIEF` (mặc định **`OFF`** trên WebGL).
3. **Sông cạn `MobaRiftRiver.shader` không dùng Depth/Opaque Texture:**
   * Sử dụng `Vertex Color Alpha (IN.color.a)` với $0$ pass phụ `_CameraDepthTexture` / `_CameraOpaqueTexture`.
4. **Chiến lược $2$ Tầng cho $113$ Materials Map11 (`MidLaneProps3D.cs`):**
   * **Tầng 1 (Đã hoàn tất):** Gán `Moba/ToonEnv`, hạ `anisoLevel` $16 \rightarrow 4$, gộp chunk trùng material theo ô $48\text{m}$ (`161` $\rightarrow$ `156` batch bảo toàn frustum culling), gọi `UploadMeshData(true)` sau khi hoàn tất `BuildTerrainHeightmap`, `RiftEcology3D.Build` và `CombineMeshes`.
   * **Tầng 2 (Chuyển sang `Polish Backlog` ở Phần 7.3):** Offline Texture Atlas cho $113$ texture Riot và loại bỏ hoàn toàn `MaterialPropertyBlock` (`SharedBlock`) trên `LolModel.cs` — chưa cần làm ngay vì `Render3D_Ms` hiện chỉ tốn **`1.63 ms`** ở $1920 \times 1080$.
5. **Trần Đỉnh Bụi Cỏ (`RiftEcology3D.cs`) & Legacy Animation:**
   * Khóa `MaxBrushVertices = 20,000` ($1{,}000$ cụm $\times 4$ lá $\times 5$ đỉnh, ưu tiên Đường Giữa & Sông), `StylizedBrushBaseDecals = 7,000` đỉnh, `FullMapWildEcology <= 16,000` đỉnh; gọi `UploadMeshData(true)` cho cả $4$ mesh sinh ra.
   * Gán `AnimationCullingType.BasedOnRenderers` cho toàn bộ lính trong `LolModel.cs`.

### 3.3. `[AGENT DIRECTIVE — WAVE 1C]` *(Trạng thái: `PASS` về hiệu năng — chờ soi thị giác `03_river_brush_closeup.png`)*

* **`EXIT GATE [WAVE 1C]`:**
  * [x] `audit_dump.txt` chứng minh $6/6$ Custom Shaders đạt `SRP Batcher: compatible`.
  * [x] Tổng đỉnh bụi cỏ hạ từ $233{,}246$ xuống đúng **`20,000`** ($\le 25{,}000$); `Tris` giảm $75.9\% - 79.0\%$; `FPS` khóa cứng **`60.0 FPS`** (`FrameTime: 16.4 - 16.8 ms`) ở $1920 \times 1080$.
  * [x] `UploadMeshData(true)` và `AnimationCullingType.BasedOnRenderers` đã được xác minh chính xác.
  * [ ] *(Chờ Reviewer soi ảnh `03_river_brush_closeup.png`)* Xác nhận trực quan sông cạn mềm bờ, bụi cỏ không thưa rỗng và Yasuo giữ nguyên sắc nét.

---

## PHẦN 4: `WAVE 1D` — TÁCH HỒ SƠ BUILD `DEV` vs `RELEASE` (`scripts/dev.ps1`) & BROTLI TRÊN `.NET 10`

### 4.1. Đặc tả Dual-Profile Build & Static File Hosting

| Hồ sơ (`scripts/dev.ps1`) | Unity WebGL Compression | Name Files As Hashes | Decompression Fallback | Mục đích |
| :--- | :--- | :--- | :--- | :--- |
| **`-Profile Dev`** *(Mặc định cục bộ)* | `Gzip` / `Disabled` (`BuildTimes`) | `Disabled` | `Enabled` *(Dev)* | Build nhanh ($3\times - 5\times$ nhanh hơn Brotli) cho vòng lặp dev + test Playwright hàng ngày. |
| **`-Profile Release`** *(Phát hành)* | **`Brotli` (`.br`)** (`DiskSizeLTO`) | **`Enabled`** | **`Disabled`** | Giảm $15\% - 25\%$ dung lượng tải `.wasm`/`.data`, cache bất biến $1$ năm qua `Moba.Server` `wwwroot`. |

### 4.2. `[AGENT DIRECTIVE — WAVE 1D]` *(Trạng thái: `PENDING RELEASE TEST` — đóng gói nghiệm thu thực tế trong `FIX-01C`)*

* **Hiện trạng đã hoàn thành:** `WebBuild.cs`, `scripts/dev.ps1` (`-Profile Dev | Release`), và `server/Moba.Server/Program.cs` (StaticFileOptions phục vụ `.br`/`.gz`/`.wasm` trước `UseRouting()`, đã pass `66/66` `Moba.Server.Tests`).
* **Còn thiếu để `FULL PASS`:** Chưa chạy build thực tế `-Profile Release` xuất vào `wwwroot` của `Moba.Server` để xác nhận HTTP header `.wasm.br` thực tế (`Content-Encoding: br`, `Content-Type: application/wasm`) và xử lý cảnh báo `The WebRootPath was not found` trong log server. **Xem chi tiết chỉ thị tại Phần 7.2 (`FIX-01C`).**

---

## PHẦN 5: QUY CHUẨN GÓI BÀN GIAO KIỂM DUYỆT & VÒNG LẶP FIX TASK (`REVIEWER EVIDENCE PACKET`)

### 5.1. Cấu trúc Thư mục Bàn giao Bắt buộc

Mọi kết quả nghiệm thu được xuất vào thư mục cục bộ (bắt buộc nằm trong `.gitignore`):

```text
artifacts/review/
├── BASELINE/                  # Số đo gốc (trước tối ưu)
├── WAVE-ALL-VERIFY/           # [ĐÃ XUẤT 26/11/2026] Gói kiểm toán gộp Wave 1A -> 1D (Dev)
├── WAVE-1D-RELEASE/           # [MỤC TIÊU FIX-01] Kiểm chứng bản Release Brotli trên Moba.Server wwwroot
└── <FUTURE_TICKET_ID>/
    ├── report.md              # [BẮT BUỘC] Báo cáo tổng hợp + git status/diff + raw test summary
    ├── telemetry.json         # [BẮT BUỘC] Số đo F3 Profiler V2 trung bình 5s
    ├── console.log            # [BẮT BUỘC] Toàn bộ browser console + server stdout/stderr
    ├── <extra_audit_file>     # audit_dump.txt | network_headers.json
    └── screenshots/ (hoặc gốc thư mục)
        ├── 01_fountain_f3.png
        ├── 02_mid_combat_f3.png
        ├── 03_river_brush_closeup.png
        └── 04_minimap_smoke.png
```

### 5.2. Định dạng Chuẩn & Danh sách Log Vô hại Được Phép Bỏ Qua (`Known Benign WebGL2 Logs`)

* **File `telemetry.json`:** Trung bình $5$ mẫu liên tiếp ($1\text{ mẫu/giây}$) tại độ phân giải cố định (`1920x1080`) trên GPU phần cứng (`isSoftwareRenderer: false`), ghi rõ `GPU`, `CanvasRes`, `BrowserDPR`, `MSAA`, `FPS`, `FrameTimeMs`, `CPU_LogicMs`, `Render3D_Ms`, `UI_2D_Ms`, `DrawCalls`, `SetPassCalls`, `Tris`.
* **Ảnh `PNG` không nén:** Giữ nguyên độ phân giải gốc `1920x1080` không cắt xén/che khuất.
* **Danh sách Log Nội bộ Vô hại trên Unity 6 URP 17 WebGL 2 (KHÔNG tính là lỗi và CẤM Agent tự ý sửa vòng vo):**
  1. `[BROWSER:LOG] ERROR: Shader Hidden/CoreSRP/CoreCopy ... is not supported on this GPU`
  2. `[BROWSER:LOG] ERROR: Shader Hidden/Universal Render Pipeline/StencilDitherMaskSeed ... is not supported on this GPU`
  3. `[BROWSER:LOG] ERROR: Shader Hidden/Universal/HDRDebugView ... is not supported on this GPU`
  4. `[BROWSER:WARNING] WebGL: INVALID_ENUM: getInternalformatParameter: invalid internalformat` (6 dòng khi Chromium/ANGLE khởi tạo WebGL 2).
  5. *(Lưu ý riêng cho `FIX-01`)*: Cảnh báo `WebRootPath was not found` và `Content-Encoding: gzip` chỉ xuất hiện khi chạy tạm qua `python -m http.server` ở bản Dev; bắt buộc biến mất khi kiểm thử bản `Release` trên `Moba.Server`.

### 5.3. Quy trình Phán quyết (`Reviewer Verdict Loop`)

1. **`[VERDICT: PASS]`** $\rightarrow$ Toàn bộ `EXIT GATE` đạt chuẩn; duyệt commit mốc và sang bước kế tiếp.
2. **`[VERDICT: CONDITIONAL PASS]`** $\rightarrow$ Đạt chỉ tiêu cốt lõi nhưng còn điều kiện kiểm chứng phụ hoặc mục `FIX` nhỏ; ghi rõ điều kiện chốt `FULL PASS` và chuyển mục tối ưu không cấp thiết sang `Polish Backlog`.
3. **`[VERDICT: REJECT -> FIX REQUIRED]`** $\rightarrow$ Cấp mã `FIX-XX` phạm vi hẹp; Agent sửa và xuất lại bằng chứng vào `artifacts/review/<ID>-FIX1/`.

---

## PHẦN 6: LỆNH KÍCH HOẠT NGẮN & BẢNG CHỐT NGHIỆM THU TỔNG

### 6.1. Bộ Lệnh Kích hoạt Ngắn Cho AI Agent

* **Lệnh 4A — Kiểm toán `FIX-01` (Git Baseline, đồng bộ `PC_RPAsset` & kế hoạch test Release Brotli — CHƯA SỬA FILE):**
  > `Đọc LoL_Unity6_WebGL_Performance_Spec.md (V2.2 — Phần 0 và Phần 7.2: FIX-01). Thực thi duy nhất PHASE A (AUDIT ONLY) cho FIX-01: kiểm tra .gitignore hiện tại (đảm bảo loại trừ artifacts/ và các file .zip lớn), vị trí thêm m_AdditionalLightShadowsSupported = 0 trong WebGLPerfPreset.cs, và luồng xuất Release Brotli vào wwwroot của Moba.Server. Xuất Báo cáo Kiểm toán theo mẫu 0.3 và dừng lại chờ APPROVE.`

* **Lệnh 4B — Duyệt Thực thi `FIX-01` (chỉ chạy sau khi Reviewer/Dev duyệt Báo cáo Kiểm toán 4A):**
  > `APPROVE FIX-01 — Thực thi PHASE B theo đúng [AGENT DIRECTIVE — FIX-01] ở Phần 7.2. Chạy đầy đủ kiểm thử (205 Simulation + 66 Server + Unity EditMode + Playwright kiểm tra Release Brotli trên Moba.Server) và xuất trọn bộ bằng chứng vào artifacts/review/WAVE-1D-RELEASE/.`

* **Lệnh Mẫu Cho Các Ticket Tương Lai (`Audit First` $\rightarrow$ `Execute`):**
  > `Đọc LoL_DeepFix_And_Regression_Prevention_Spec.md (V2.2-SAFE) và chỉ chạy PHASE A (AUDIT ONLY) cho [BƯỚC X]. Không sửa file cho đến khi có APPROVE.`

### 6.2. Bảng Theo dõi Cổng Thoát Tổng (`MASTER EXIT GATE TRACKER` — Cập nhật `26/11/2026`)

| Mốc / Wave | Mục tiêu chính | Kết quả Thực tế Đã Đo (`1920x1080`, Intel UHD D3D11) | Gói Bằng chứng (`artifacts/review/`) | Trạng thái |
| :--- | :--- | :--- | :--- | :---: |
| **`BASELINE`** | Ghi nhận số đo gốc `F3 Profiler V2` | `3-4 FPS` (`641-1204 ms`), `194-837 DC`, `391k-480k Tris` | Đã ghi nhận đối chiếu trong `report.md` | `[PASS]` |
| **`WAVE 1A`** | Gỡ tải GPU (`URP 17`, `SSAO`, `MatchAtmosphere`, `DPR`) | GPU D3D11 thật; `MSAA 1x`; `Render3D_Ms: 1.28 ms` (Fountain) | `WAVE-ALL-VERIFY/` (`audit_dump.txt`) | `[PASS]` |
| **`WAVE 1B`** | Gỡ tải CPU UI (`Painter2D` $\rightarrow$ `Texture2D`, `PortraitCache`) | `UI_2D_Ms: 0.28 - 0.42 ms` ($\le 1.5\text{ ms}$); $12\text{ Hz}$ `R8`+`RGBA32` | `WAVE-ALL-VERIFY/` *(chờ soi `04_minimap_smoke.png`)* | `[CONDITIONAL PASS]` |
| **`WAVE 1C`** | `SRP Batcher`, `MobaToonEnv`, $113$ Mat, Bụi cỏ, `SR3G` | $6/6$ Shader compatible; Cỏ `20,000` đỉnh; **`60.0 FPS`** (`1.63 ms` Render3D) | `WAVE-ALL-VERIFY/` *(chờ soi `03_river_brush_closeup.png`)* | `[CONDITIONAL PASS]` |
| **`WAVE 1D`** | Dual-Profile `dev.ps1` + ASP.NET Core `.NET 10` Brotli | Code & `66/66` Server tests PASS; chưa test `.br` thật từ `wwwroot` | Chuyển xác minh sang `WAVE-1D-RELEASE/` (`FIX-01C`) | `[PENDING RELEASE]` |
| **`FIX-01`** | Git Baseline + `PC_RPAsset` Sync + Release Brotli E2E | Đóng gói sạch Git diff, tắt `AdditionalLightShadows`, xác nhận `.wasm.br` | `WAVE-1D-RELEASE/` | `[ ]` |

---

## PHẦN 7: NHẬT KÝ KIỂM DUYỆT `WAVE-ALL-VERIFY`, CHỈ THỊ `FIX-01` & `POLISH BACKLOG`

### 7.1. Kết quả Kiểm duyệt `WAVE-ALL-VERIFY` (`26/11/2026 10:50 +07:00`)

* **Phán quyết (`Verdict`):** **`[VERDICT: CONDITIONAL PASS]`** — Hiệu năng & độ ổn định kỹ thuật vượt xa kỳ vọng; còn **2 điều kiện chốt `FULL PASS`**: (1) Reviewer kiểm tra trực quan $4$ ảnh PNG của `WAVE-ALL-VERIFY/` và (2) hoàn tất `FIX-01`.
* **Bảng Đối chiếu Hiệu năng Đạt được (`Intel UHD Graphics D3D11`, `1920x1080`, trung bình $5\text{ giây}$):**

| Mốc đo | FPS | FrameTime | `CPU_LogicMs` | `Render3D_Ms` | `UI_2D_Ms` | DrawCalls | SetPassCalls | Triangles |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Trước tối ưu (`1280x720`)** | `3 - 4` | `641 - 1204 ms` | — | — | — | `194 - 837` | `100 - 259` | `391,702 - 480,196` |
| **Bệ Đá Cổ (`1920x1080`)** | **`60.0`** | **`16.4 ms`** | `0.27 ms` | `1.28 ms` | `0.42 ms` | `118.2` | `35.0` | `82,331` (`-79.0%`) |
| **Đường Giữa Giao Tranh (`1920x1080`)** | **`60.0`** | **`16.8 ms`** | `0.61 ms` | `1.63 ms` | `0.28 ms` | `357.0` (`-57.3%`) | `95.4` (`-63.2%`) | `115,875` (`-75.9%`) |

* **Kiểm chứng Phạm vi & Tự động hóa:** `0` thay đổi ngoài phạm vi trong `Moba.Simulation`, `Moba.Protocol`, `TestBridge.cs`, `MatchView.cs`; đạt `205/205` Simulation xUnit, `66/66` Server xUnit, `2/2` Unity EditMode, `0` Browser Console Error / PageError / Server stderr trong `80.0s` smoke test.
* **Cổng Kiểm chứng Thị giác Đang Chờ (`4 PNG` từ `artifacts/review/WAVE-ALL-VERIFY/`):**
  * [ ] `01_fountain_f3.png`: Khớp thông số `60 FPS`, không vỡ bóng/màu tại Bệ Đá Cổ.
  * [ ] `02_mid_combat_f3.png`: Giao tranh lính mượt, thanh máu rõ, không nhấp nháy/mất model.
  * [ ] `03_river_brush_closeup.png`: Sông cạn không bị mất nước/cắt cứng sau khi bỏ `DepthTexture`; bụi cỏ `20,000` đỉnh vẫn đầy khối, không rỗng/lỗi màu.
  * [ ] `04_minimap_smoke.png`: Lớp `uiFogRgba` trên Minimap hiển thị màu xanh đen bán trong suốt (không đỏ đặc), chấm lính/tướng khớp tọa độ, Phòng Tập hoạt động bình thường.

---

### 7.2. `[AGENT DIRECTIVE — FIX-01: GIT HYGIENE, PC_RPASSET SYNC & RELEASE BROTLI VERIFY]`

Ticket gọn cuối cùng của Giai đoạn Hiệu năng trước khi chuyển sang **`STEP-02` (Logic Hồi sinh / Chống xuyên Trụ / AI Lính)** và **`STEP-04` (Đại tu HUD Hextech)**.

* **Mục tiêu 3 phần rõ ràng:**
  1. **`FIX-01A` — An toàn Git & `.gitignore`:** Đảm bảo `.gitignore` loại trừ `artifacts/`, `Builds/`, `*.zip` (như `SummonersRift.zip`, `for-study-only-summoner-rift-3d-export.zip`), và các thư mục cache tạm của Unity (`Library/`, `Temp/`, `Obj/`). Chuẩn bị trạng thái sạch để Dev tạo commit mốc (`baseline-perf-60fps`) giúp `git diff --stat` hoạt động chuẩn xác từ các bước sau. *(Lưu ý: Agent chỉ cập nhật `.gitignore` và kiểm tra `git status`; KHÔNG tự `git commit` nếu Dev chưa yêu cầu rõ).*
  2. **`FIX-01B` — Đồng bộ `PC_RPAsset.asset`:** Bổ sung `SetInt(so, "m_AdditionalLightShadowsSupported", 0)` trong `WebGLPerfPreset.cs` và chạy áp lại lên `PC_RPAsset.asset` để đồng bộ $100\%$ với `Mobile_RPAsset.asset`.
  3. **`FIX-01C` — Nghiệm thu Thực tế Bản `Release` Brotli trên `Moba.Server`:** Chạy `scripts/dev.ps1 -Profile Release` (đảm bảo xuất kết quả vào thư mục `wwwroot` của `Moba.Server` hoặc bổ sung cờ `-PublishToServer` để hết cảnh báo `WebRootPath was not found`), khởi chạy `Moba.Server` phục vụ trực tiếp WebGL tại cổng server, rồi chạy Playwright xác minh:
     * HTTP Status `200`, `Content-Encoding: br`, `Content-Type: application/wasm` cho `*.wasm.br`, `Cache-Control: public, max-age=31536000, immutable` cho tài nguyên hash và `no-cache` cho `index.html` / `*.loader.js`.
     * Không xảy ra lỗi nén kép (`ERR_CONTENT_DECODING_FAILED`), thời gian warm-reload từ cache $< 2\text{s}$.
     * Đảm bảo hồ sơ mặc định `scripts/dev.ps1` vẫn giữ là `-Profile Dev` (build nhanh cho công việc hằng ngày).

* **`ALLOWED_FILES`:**
  * `.gitignore`
  * `client/MobaClient/Assets/Editor/WebGLPerfPreset.cs`
  * `client/MobaClient/Assets/Settings/PC_RPAsset.asset` (chỉ qua `WebGLPerfPreset.cs`)
  * `scripts/dev.ps1` và `client/MobaClient/Assets/Editor/WebBuild.cs` (nếu cần đồng bộ đường dẫn xuất `wwwroot` cho `-Profile Release`)
  * `server/Moba.Server/Program.cs` (chỉ sửa nếu phát hiện thiếu header thực tế khi test `.br`)
  * `tests/Moba.Server.Tests/` (nếu cần bổ sung test kiểm chứng header `.wasm.br` & `index.html`)
* **`FROZEN_FILES`:** Toàn bộ `Moba.Simulation`, `Moba.Protocol`, `Minimap.cs`, các file `.shader`, `MidLaneProps3D.cs`, `RiftEcology3D.cs`, `MatchAtmosphere.cs`, `LolModel.cs`, `TestBridge.cs`, `MatchView.cs`.
* **`FORBIDDEN ACTIONS`:**
  * Không tự ý triển khai các mục nằm trong `Polish Backlog` (`Texture Atlas` hay xóa `MaterialPropertyBlock`).
  * Không đổi mặc định `scripts/dev.ps1` sang Brotli làm chậm vòng lặp dev.
  * Không tự chạy `git push` hay xóa các file `.zip` tài nguyên gốc của Dev trên ổ đĩa (chỉ ignore trong `.gitignore`).
* **`REVIEW DELIVERABLES (artifacts/review/WAVE-1D-RELEASE/)`:**
  * `report.md` (có `git status --short` sạch sau khi cập nhật `.gitignore`, kết quả `dotnet test` + Unity EditMode + Playwright Release).
  * `network_headers.json` (ghi nhận HTTP headers thực tế từ `Moba.Server` cho `index.html`, `*.loader.js`, `*.framework.js.br`, `*.wasm.br`, `*.data.br`, kèm thời gian cold-load vs warm-reload).
  * `telemetry.json` & `console.log` (xác nhận $0$ lỗi Console, $0$ cảnh báo `WebRootPath was not found`, duy trì `60.0 FPS` trên bản Release Brotli).
  * `02_mid_combat_f3.png` (chụp trên bản Release Brotli phục vụ bởi `Moba.Server`).
* **`EXIT GATE [FIX-01]`:**
  * [ ] `git status --short` không còn liệt kê `artifacts/`, `Builds/` hay các tệp `.zip` lớn.
  * [ ] `PC_RPAsset.asset` có `m_AdditionalLightShadowsSupported = 0`.
  * [ ] `network_headers.json` xác nhận `*.wasm.br` trả `200`, `Content-Encoding: br`, `Content-Type: application/wasm`, `Cache-Control: immutable`; warm-reload $< 2\text{s}$.
  * [ ] `205/205` Simulation + `66+/66+` Server + Unity EditMode + Playwright Release `PASS` $100\%$, `FPS >= 60`.

---

### 7.3. `POLISH BACKLOG` (Tạm Hoãn Có Chủ Đích — Không Thực Hiện Trong Wave 1)

Các hạng mục dưới đây đã được đánh giá định lượng và **chủ động giữ lại cho đợt tối ưu cuối dự án** (vì `Render3D_Ms` hiện tại chỉ tốn **`1.63 ms`** ở $1920 \times 1080$ trên Intel UHD Graphics — còn dư hơn `14 ms/frame`, tối ưu sớm sẽ tăng rủi ro vỡ hình và làm chậm tiến độ sửa Gameplay/HUD):

1. **Offline Texture Atlasing cho $113$ Materials Map11 (`MidLaneProps3D.cs`):** Gộp $114$ texture Riot Map11 về $\le 20 - 25$ atlas để kéo `DrawCalls` Đường Giữa từ `~357` xuống dưới `150`. Chỉ kích hoạt nếu sau này thêm nhiều hiệu ứng VFX/Tướng làm `Render3D_Ms` vượt quá `8.0 ms`.
2. **Loại bỏ hoàn toàn `MaterialPropertyBlock` (`SharedBlock`) trên `LolModel.cs` & `ToonMaterials.cs`:** Thay `SetTint`/`SetFlash`/`SetOutline`/`SetXRay` bằng bộ shared material variant để giảm `SetPassCalls` (`95.4` $\rightarrow$ `< 50`) khi lính nhấp nháy trúng đòn.
3. **Lộ trình Kế tiếp Ngay Sau Khi Chốt `FULL PASS` (4 ảnh PNG + `FIX-01`):**
   * Tạo commit mốc Git an toàn (`baseline-perf-60fps`).
   * Chuyển sang **`LoL_DeepFix_And_Regression_Prevention_Spec.md` (`V2.2-SAFE`)** theo đúng thứ tự: **`STEP-02`** (Khóa tọa độ hồi sinh `(121, 11)`, chống xuyên thân Trụ, sửa AI 7 lính xanh xếp hàng) $\rightarrow$ **`STEP-03`** (Chỉnh `ScreenH` về `8.2%–9.2%`, dọn chữ `LÊN CẤP!` đè & số sát thương) $\rightarrow$ **`STEP-04`** (Đại tu tổng quan HUD Hextech kèm `F5 35% Overlay`) $\rightarrow$ **`STEP-05`** & **`STEP-06`**.