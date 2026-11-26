# ĐẶC TẢ KỸ THUẬT TỐI ƯU HIỆU NĂNG UNITY 6 WEBGL, URP 17.3.0, UI TOOLKIT & ASP.NET CORE .NET 10 (`V1.1-READY`)

* **Mã tài liệu:** `LOL-PERF-UNITY6-WEBGL-V1.1`
* **Ngày cập nhật:** `26/11/2026`
* **Trạng thái Pipeline:** `F3 Profiler V2` đã được `APPROVE` để thu số đo nền (`Baseline`) $\rightarrow$ Sẵn sàng thực thi tuần tự **`WAVE 1A` $\rightarrow$ `WAVE 1B` $\rightarrow$ `WAVE 1C` $\rightarrow$ `WAVE 1D`**.
* **Tài liệu liên kết:** `LoL_DeepFix_And_Regression_Prevention_Spec.md` (`STEP-01 / PERF-02`)
* **Stack áp dụng:** Unity 6 (`6000.3.26f1`) + URP `17.3.0` + Custom HLSL (`MobaToon`, `MobaRiftRiver`, `MobaRiftBush`, `MobaRiftFoliage`) + Unity UI Toolkit (`Painter2D`) + ASP.NET Core `.NET 10` (`server/Moba.Server/`) + `scripts/dev.ps1` + Playwright E2E (`TestBridge`).

---

## PHẦN 0: KHÓA AN TOÀN HỆ THỐNG & QUY TẮC THỰC THI CHO AI AGENT (`HARD GUARDRAILS`)

Mọi đợt tối ưu (`WAVE 1A` $\rightarrow$ `1D`) bắt buộc tuân thủ **5 luật khóa cứng** sau để tránh phá hỏng tài nguyên Unity 6, gãy pipeline test tự động hoặc làm chậm vòng lặp dev:

1. **Cấm đoán/sửa thủ công hàng loạt file YAML `.asset` của Unity 6:** File `PC_RPAsset.asset`, `Mobile_RPAsset.asset`, `PC_Renderer.asset` chứa GUID và cấu trúc tuần tự hóa chặt của URP 17.3.0. AI Agent chỉ được phép sửa đúng các trường số nguyên/boolean đã xác minh tên field, **hoặc tốt nhất viết một Editor Utility Script** (ví dụ `Tools/Moba/ApplyWebGLPerformancePreset`) dùng API `SerializedObject` của Unity để ghi cấu hình chuẩn xác, sau đó kiểm chứng không lỗi deserialization bằng Unity EditMode Test.
2. **Kiểm tra nguồn ghi đè thời gian chạy (`Runtime Override Audit`):** Luôn xác minh `QualitySettings` đang gán `RenderPipelineAsset` nào cho target WebGL, đồng thời khóa các dòng ghi đè trong `MatchAtmosphere.cs#L135-L150` để C# không âm thầm bật lại `SSAO`, `SMAA High` hay `HDR Bloom` lúc vào trận.
3. **Bảo toàn hợp đồng `TestBridge` & `Playwright E2E`:** Khi tái cấu trúc `Minimap.cs` và HUD UI Toolkit, **tuyệt đối giữ nguyên** mọi `VisualElement.name`, USS selector class, sự kiện kéo/click Minimap và mọi hook truy vấn mà `TestBridge` đang gọi.
4. **Thứ tự giải phóng bộ nhớ lưới (`Combine` trước, `UploadMeshData` sau):** Chỉ được gọi `mesh.UploadMeshData(markNoLongerReadable: true)` **sau khi** mọi thao tác `Mesh.CombineMeshes` hoặc `StaticBatchingUtility.Combine` đã hoàn tất (gọi trước sẽ gây lỗi không đọc được buffer đỉnh).
5. **Tách biệt hồ sơ build `Dev` vs `Release`:** Không ép nén Brotli (`.br`) vào luồng lặp dev/test hàng ngày trong `scripts/dev.ps1` vì nén Brotli làm tăng thời gian build lên $3\times - 5\times$. Chỉ bật Brotli cho profile `Release/Production`.

---

## PHẦN 1: `WAVE 1A` — XỬ LÝ NGHI PHẠM #1 (`index.html`, PLAYWRIGHT GPU, URP 17.3.0 & `MatchAtmosphere.cs`)

* **Điểm nghẽn đã kiểm toán:** `PC_RPAsset.asset#L22-L69`, `Mobile_RPAsset.asset#L22-L69`, `PC_Renderer.asset#L61-L86`, `MatchAtmosphere.cs#L135-L150`, `index.html#L29-L37`.
* **Nguyên nhân gốc:** Chạy đồng thời `ShadowMap 4096×4096 × 4 Cascades` (`Soft Shadow Quality 3`), `DepthPrepass`, `OpaqueCopy`, `Full-Res SSAO (Downsample: 0)`, `MSAA 4×`, `SMAA High`, `HDR Bloom/ColorGrading` và không khóa `devicePixelRatio`. Chuỗi pass này đốt `600–1000 ms/frame` ngay cả khi đứng một mình tại Bệ Đá Cổ.

### 1.1. Pre-flight GPU Check & Khóa `devicePixelRatio` tại `index.html#L29-L37`

```javascript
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
  dataUrl: buildUrls.dataUrl,           // Hỗ trợ tự chọn .br (Release) hoặc .gz / raw (Dev)
  frameworkUrl: buildUrls.frameworkUrl,
  codeUrl: buildUrls.codeUrl,
  streamingAssetsUrl: 'StreamingAssets',
  // Khóa trần DPR tại 1.25 (hạ 1.0 nếu rơi về Software Renderer)
  devicePixelRatio: gpuCheck.isSoftware ? 1.0 : Math.min(window.devicePixelRatio || 1, 1.25),
  webglContextAttributes: {
    powerPreference: 'high-performance',
    antialias: false,
    preserveDrawingBuffer: false
  }
};
```

* **Cờ khởi chạy GPU phần cứng bắt buộc cho Playwright (`playwright-core`):**

```javascript
const browser = await chromium.launch({
  headless: false,
  args: [
    '--ignore-gpu-blocklist',
    '--use-gl=angle',
    '--use-angle=d3d11', // Windows; macOS dùng 'metal', Linux dùng 'vulkan'
    '--enable-webgl'
  ]
});
```

### 1.2. Ma trận Cấu hình URP 17.3.0 (`Default WebGL` vs `High Preset`)

| Tham số URP 17.3.0 / Runtime | Hiện tại (Gây nghẽn) | `Default WebGL` *(Mặc định)* | `High` *(Tùy chọn Cài đặt)* | File chịu tác động |
| :--- | :--- | :--- | :--- | :--- |
| **Main Light Shadow Resolution** | `4096` | **`1024`** | `2048` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Shadow Cascades** | `4 Cascades` | **`1 Cascade`** | `2 Cascades` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Soft Shadows Quality** | `Quality 3 (High)` | **`Quality 1 (Low)`** | `Quality 2 (Medium)` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Depth Texture (`DepthPrepass`)** | `Enabled` | **`Disabled`** | `Disabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Opaque Texture (`OpaqueCopy`)** | `Enabled` | **`Disabled`** | `Disabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **SSAO Renderer Feature** | `Enabled (Downsample: 0)` | **`Disabled`** | `Enabled (Downsample: 1, Low)` | `PC_Renderer.asset#L61-L86` |
| **HDR (`Supports HDR`)** | `Enabled` | **`Disabled`** | `Enabled` | `PC_RPAsset` / `Mobile_RPAsset` |
| **MSAA (`Anti Aliasing`)** | `4x` | **`Disabled (1x)`** | `2x` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Camera Post Anti-Aliasing** | `SMAA High` | **`None`** | `FXAA` | `MatchAtmosphere.cs#L135-L150` |
| **Color Grading Mode & LUT** | `HDR / LUT 32` | **`LDR / LUT 16`** *(chuẩn LUT $16^3$)* | `HDR / LUT 32` | `PC_RPAsset` / `Mobile_RPAsset` |
| **Bloom (`Global Volume`)** | `Enabled (Full-Res)` | **`Disabled`** | `Enabled (HQ Filtering: Off)` | `MatchAtmosphere.cs#L135-L150` |
| **SRP Batcher** | Chưa kiểm chuẩn | **`Enabled`** | `Enabled` | `PC_RPAsset` / `Mobile_RPAsset` |

### 1.3. Ánh xạ 5 Thanh trượt Cài đặt Màu Custom LMHT vào URP Volume

UI Toolkit render độc lập sau tầng Post-Processing 3D nên chỉnh màu trên `Global Volume` không ảnh hưởng HUD Hextech:

```csharp
public void ApplyCustomColorSettings(float colorLevel, float gamma, float brightness, float contrast)
{
    _colorAdjustments.saturation.value = colorLevel - 50f;              // [0..100] -> [-50..+50]
    _colorAdjustments.postExposure.value = (brightness - 50f) / 50f;    // [0..100] -> [-1.0..+1.0] EV
    _colorAdjustments.contrast.value = (contrast - 50f) * 0.6f;         // [0..100] -> [-30..+30]
    _liftGammaGain.gamma.value = new Vector4(1f, 1f, 1f, (gamma - 50f) / 100f);
}
```

---

## PHẦN 2: `WAVE 1B` — XỬ LÝ NGHI PHẠM #3 (`Minimap.cs`, `Painter2D` & `UpdateChampionPortraits()`)

* **Điểm nghẽn đã kiểm toán:** `MatchView.cs#L2995` $\rightarrow$ `Minimap.cs#L199-L200` $\rightarrow$ `Minimap.cs#L381-L600`.
* **Nguyên nhân gốc:** Gọi `canvas.MarkDirtyRepaint()` mỗi khung hình ép UI Toolkit tái sinh lưới vector `Painter2D` cho `324` ô Fog of War + toàn bộ icon đơn vị; đồng thời `UpdateChampionPortraits()` ghi đè `left/top/border/backgroundImage` mỗi frame gây **Yoga Layout Thrashing**.

### 2.1. Quy tắc Bắt buộc Chuyển đổi Không Gây Regression

1. **Xóa sạch `Painter2D` cho Fog of War & chấm đơn vị:**
   * Tạo **`_worldFogR8`** (`TextureFormat.R8`, $128 \times 128$, $16\text{ KB}$) cấp cho 3D World Shader.
   * Tạo **`_uiFogRgba`** (`TextureFormat.RGBA32`, $128 \times 128$, $64\text{ KB}$) ghi `Color32(6, 12, 24, fogAlpha)` cho lớp `minimap-fog` trên UI Toolkit. *(Không gắn trực tiếp `R8` vào `VisualElement` để tránh bẫy màu đỏ đặc trên WebGL 2).*
   * Giới hạn tần suất tính lại và upload Fog of War ở **`12 Hz`** (tốn $< 0.1\text{ ms}$).
2. **Dứt điểm Layout Thrashing trong `UpdateChampionPortraits()`:**
   * **Cấm ghi `style.left` / `style.top` mỗi frame.** Đặt cố định `left: 0; top: 0;` trong USS, sau đó chỉ cập nhật vị trí qua `style.translate = new Translate(x, y, 0f)` (GPU-composited, không kích hoạt layout pass).
   * **Dirty-Check bắt buộc:** Lưu cache `(lastX, lastY, lastSprite, lastBorderColor, lastIsVisible)` trên từng struct trạng thái chân dung. Chỉ gọi `style.translate` khi $|\Delta x| + |\Delta y| \ge 0.25\text{ px}$; chỉ gán lại `backgroundImage` hoặc `borderColor` khi thực sự đổi trạng thái (sống $\leftrightarrow$ chết / đổi tướng).
3. **Khóa Hợp đồng `TestBridge` / `Playwright`:**
   * Giữ nguyên 100% tên `VisualElement.name`, USS class gốc của container Minimap, khung viewport Camera và sự kiện `PointerDown / PointerMove` dùng để click/kéo lia Camera.

### 2.2. Code Mẫu `0-GC` cho Fog Texture & Champion Portrait Dirty-Check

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

    // Mẫu Dirty-Check cho UpdateChampionPortraits() (triệt tiêu Layout Thrashing)
    public static void UpdatePortraitZeroThrash(ref PortraitCache cache, float x, float y, bool visible, Color borderColor, Texture2D portraitTex)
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

---

## PHẦN 3: `WAVE 1C` — XỬ LÝ NGHI PHẠM #2 (4 CUSTOM SHADERS, `114` MATERIALS & `233,246` ĐỈNH BỤI CỎ)

* **Điểm nghẽn đã kiểm toán:** `MidLaneProps3D.cs#L265-L330` (`161+` `MeshRenderer`, `114` material/texture), `RiftEcology3D.cs#L315-L380` (`StylizedChunkyBrushes` = `233,246` đỉnh), `MobaToon.shader` (`ddx/ddy` micro-relief + moss procedural trên từng pixel của `352,056` tam giác), `MobaRiftRiver.shader`.

### 3.1. Giải quyết Dứt điểm 4 Điểm nghẽn Hình học & Shader

1. **Chuẩn hóa `SRP Batcher: compatible` cho cả 4 Custom HLSL Shaders (`MobaToon`, `MobaRiftRiver`, `MobaRiftBush`, `MobaRiftFoliage`):**
   * Đặt duy nhất $1$ khối `CBUFFER_START(UnityPerMaterial) ... CBUFFER_END` trong `HLSLINCLUDE` dùng chung cho mọi Pass (`UniversalForward`, `ShadowCaster`).
   * Đưa $100\%$ biến scalar/vector (kể cả `_BaseMap_ST`) vào `UnityPerMaterial`; cấm đưa `TEXTURE2D`/`SAMPLER` vào `CBUFFER`; cấm dùng `MaterialPropertyBlock` trên các vật thể muốn ăn SRP Batcher.
2. **Tách nhánh Fragment nặng (`ddx/ddy` + Procedural Moss) trong `MobaToon.shader`:**
   * Tính `ddx/ddy` micro-relief và rêu procedural trên từng điểm ảnh của toàn bộ nền đất (`352,056` tam giác) làm nghẽn Fillrate WebGL 2 ngay cả khi đã bật SRP Batcher.
   * Thêm keyword cục bộ `#pragma shader_feature_local _MOBA_MICRO_RELIEF` (mặc định **`OFF`** cho toàn bộ vật liệu môi trường/địa hình ở preset `Default WebGL`; giữ **`ON`** tùy chọn cho preset `High`). Giữ nguyên độ sáng vẽ tay và `Rim Light` trên Tướng/Trụ.
3. **Bỏ `Depth/Opaque Texture` trong `MobaRiftRiver.shader`:**
   * Thay bằng `Vertex Color Alpha (IN.color.a)` nướng sẵn độ sâu (`0` tại mép bờ $\rightarrow$ `1` giữa lòng sông) để đạt hiệu ứng sông cạn trong suốt với `0` pass `CopyDepth` / `CopyColor`.
4. **Chiến lược 2 Tầng cho `114 Materials` (`MidLaneProps3D.cs#L265-L330`):**
   * *Lưu ý quan trọng:* `StaticBatchingUtility.Combine` **chỉ gộp Draw Calls giữa các mesh dùng chung cùng $1$ Material** — gọi nó lên `114` material riêng biệt sẽ không giảm đáng kể số Draw Calls.
   * **Tầng 1 (Triển khai ngay, $0$ rủi ro hỏng Art):** Đưa toàn bộ vật liệu đạo cụ về chung shader `MobaToon` (`SRP Batcher: compatible`, tắt `_MOBA_MICRO_RELIEF`), tắt `ShadowCastingMode` trên mọi đạo cụ nhỏ, và gọi `StaticBatchingUtility.Combine` để gộp phần mesh trùng material (ví dụ `161` $\rightarrow$ `114` nhóm).
   * **Tầng 2 (Rút gọn Draw Calls xuống sâu nếu `DrawCalls > 150`):** Dùng công cụ Python/Blender trong `tools/` gom các texture đạo cụ tĩnh có kích thước nhỏ vào **Texture Atlas** (hoặc `Texture2DArray`) để hạ từ `114` material xuống $\le 20 - 25$ material, sau đó chạy `Mesh.CombineMeshes` theo từng material atlas.
5. **Khóa Trần Đỉnh Bụi Cỏ (`RiftEcology3D.cs#L315-L380`) & Giải phóng RAM `SR3G`:**
   * Giảm lưới `StylizedChunkyBrushes` từ **`233,246` đỉnh xuống trần cứng $\le 18,000 - 25,000$ đỉnh** (giảm $\approx 90\%$ tải Vertex) bằng cách hạ số phân đoạn trên mỗi lá và dùng cụm lá bản rộng ít đỉnh hơn (`low-poly smooth-normal clumps`), gom thành $1 - 4$ mesh tĩnh theo vùng, tắt `castShadows` & `receiveShadows`.
   * Sau khi hoàn tất mọi thao tác dựng lưới và `Combine` cho bản đồ `sr_full_map11.bytes` (`SR3G`) và đạo cụ, gọi **`mesh.UploadMeshData(markNoLongerReadable: true)`** để giải phóng bản sao đỉnh trên WASM Heap.
   * Gán `anim.cullingType = AnimationCullingType.BasedOnRenderers;` cho toàn bộ lính dùng `Legacy Animation`.

### 3.2. Mẫu HLSL Chuẩn URP 17 cho `MobaRiftRiver` (0-Depth-Pass, `SRP Batcher: compatible`)

```hlsl
Shader "Moba/MobaRiftRiver"
{
    Properties
    {
        _BaseMap ("Caustics / Ripple Map", 2D) = "white" {}
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.34, 0.35, 0.25)
        _DeepColor ("Deep Color", Color) = (0.07, 0.20, 0.24, 0.45)
        _ScrollSpeed ("Scroll Speed (XY Layer1, ZW Layer2)", Vector) = (0.03, 0.02, -0.02, 0.015)
        _CausticsStrength ("Caustics Strength", Range(0, 0.5)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _ShallowColor;
            half4 _DeepColor;
            float4 _ScrollSpeed;
            half _CausticsStrength;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // color.a: 0 tại mép bờ, 1 ở lòng sông
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv1         : TEXCOORD0;
                float2 uv2         : TEXCOORD1;
                half   depthMask   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                float2 baseUV = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.uv1 = baseUV + _Time.y * _ScrollSpeed.xy;
                OUT.uv2 = baseUV * 1.35 + _Time.y * _ScrollSpeed.zw;
                OUT.depthMask = IN.color.a;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half c1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv1).r;
                half c2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv2).r;
                half caustics = (c1 * c2) * _CausticsStrength;

                half4 waterCol = lerp(_ShallowColor, _DeepColor, IN.depthMask);
                waterCol.rgb += caustics * IN.depthMask;
                waterCol.a *= smoothstep(0.0, 0.25, IN.depthMask);
                return waterCol;
            }
            ENDHLSL
        }
    }
}
```

---

## PHẦN 4: `WAVE 1D` — TÁCH HỒ SƠ BUILD `DEV` vs `RELEASE` (`scripts/dev.ps1`) & BROTLI TRÊN `.NET 10`

### 4.1. Phân tách 2 Hồ sơ Build để Không Làm Chậm Vòng Lặp Dev

| Hồ sơ Build (`scripts/dev.ps1`) | Unity WebGL Compression | Name Files As Hashes | Decompression Fallback | Mục đích |
| :--- | :--- | :--- | :--- | :--- |
| **`-Profile Dev`** *(Mặc định chạy cục bộ)* | `Disabled` hoặc `Gzip` | `Disabled` | `Disabled` | Build nhanh ($3\times - 5\times$ nhanh hơn Brotli), phục vụ code + test Playwright hàng ngày. |
| **`-Profile Release`** *(Phát hành / Staging)* | **`Brotli` (`.br`)** | **`Enabled`** | **`Disabled`** | Giảm $15\% - 25\%$ dung lượng tải `.wasm`/`.data`, bật cache bất biến $1$ năm. |

### 4.2. Cấu hình `server/Moba.Server/Program.cs` (`.NET 10`) Phục vụ Cả 2 Hồ sơ

Đặt `UseStaticFiles` **trước** mọi middleware `UseResponseCompression()` (nếu có) để tránh nén kép `.br`/`.gz`, đồng thời bảo toàn tuyệt đối các endpoint WebSockets và JWT Bearer:

```csharp
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".wasm"] = "application/wasm";
contentTypeProvider.Mappings[".br"] = "application/octet-stream";
contentTypeProvider.Mappings[".gz"] = "application/octet-stream";
contentTypeProvider.Mappings[".data"] = "application/octet-stream";
contentTypeProvider.Mappings[".bytes"] = "application/octet-stream";
contentTypeProvider.Mappings[".symbols.json"] = "application/json";

app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypeProvider,
    ServeUnknownFileTypes = false,
    OnPrepareResponse = ctx =>
    {
        var fileName = ctx.File.Name.AsSpan();
        var headers = ctx.Context.Response.Headers;

        if (fileName.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
        {
            headers[HeaderNames.ContentEncoding] = "br";
            headers[HeaderNames.Vary] = "Accept-Encoding";

            if (fileName.EndsWith(".wasm.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/wasm";
            else if (fileName.EndsWith(".js.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/javascript; charset=utf-8";
            else if (fileName.EndsWith(".json.br", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/json; charset=utf-8";
            else
                ctx.Context.Response.ContentType = "application/octet-stream";
        }
        else if (fileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            headers[HeaderNames.ContentEncoding] = "gzip";
            headers[HeaderNames.Vary] = "Accept-Encoding";

            if (fileName.EndsWith(".wasm.gz", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/wasm";
            else if (fileName.EndsWith(".js.gz", StringComparison.OrdinalIgnoreCase))
                ctx.Context.Response.ContentType = "application/javascript; charset=utf-8";
            else
                ctx.Context.Response.ContentType = "application/octet-stream";
        }

        bool isEntryFile = fileName.Equals("index.html", StringComparison.OrdinalIgnoreCase)
                        || fileName.EndsWith(".loader.js", StringComparison.OrdinalIgnoreCase);

        if (isEntryFile)
        {
            headers[HeaderNames.CacheControl] = "no-cache, must-revalidate";
        }
        else if (fileName.EndsWith(".br", StringComparison.OrdinalIgnoreCase)
              || fileName.EndsWith(".bytes", StringComparison.OrdinalIgnoreCase))
        {
            // Release build (Name Files As Hashes = Enabled): cache bất biến 1 năm
            headers[HeaderNames.CacheControl] = "public, max-age=31536000, immutable";
        }
    }
});
```

---

## PHẦN 5: BỘ LỆNH GIAO VIỆC TUẦN TỰ CHO AI AGENT (`WAVE 1A` $\rightarrow$ `WAVE 1D`)

> **Điều kiện tiền đề:** Đã hoàn tất bước `F3 Profiler V2` và lưu lại $1$ ảnh chụp số đo nền (`Baseline`: `GPU`, `CPU_LogicMs`, `Render3D_Ms`, `UI_2D_Ms`, `DrawCalls`, `Tris`).

### Lệnh 1 — `WAVE 1A` (Khóa URP 17, `MatchAtmosphere.cs` & `index.html`)

```text
[WAVE-1A | AUDIT FIRST] Đọc `LoL_Unity6_WebGL_Performance_Spec.md` (V1.1-READY, Phần 0 & Phần 1).
Kiểm toán đúng 5 file: `index.html` (#L29-L37), `PC_RPAsset.asset` (#L22-L69), `Mobile_RPAsset.asset` (#L22-L69), `PC_Renderer.asset` (#L61-L86), và `MatchAtmosphere.cs` (#L135-L150) cùng `QualitySettings` của target WebGL.

Yêu cầu kiểm toán trước khi sửa:
1. Xác nhận WebGL Build hiện đang dùng RPAsset nào.
2. Kiểm tra `MatchAtmosphere.cs` có dòng nào tự bật lại `SSAO`, `SMAA High`, `HDR` hoặc `Bloom` lúc runtime không.
3. Đề xuất cách chỉnh sửa an toàn cho file `.asset` (dùng Editor Script với `SerializedObject` hoặc chỉ sửa trường scalar an toàn, cấm sửa đoán YAML) để đặt preset `Default WebGL`: Shadow 1024 / 1 Cascade / Quality 1, tắt DepthTexture & OpaqueTexture, tắt SSAO, tắt HDR & MSAA 4x & SMAA High, LDR LUT 16, khóa `devicePixelRatio <= 1.25` + GPU Pre-flight Check tại `index.html`.
4. Xác nhận không có shader/script nào bị vỡ khi tắt DepthTexture/OpaqueTexture.
CHỜ DUYỆT trước khi sửa file.
```

### Lệnh 2 — `WAVE 1B` (Dứt điểm `Painter2D` & `UpdateChampionPortraits()` Layout Thrashing)

```text
[WAVE-1B | AUDIT FIRST] Đọc `LoL_Unity6_WebGL_Performance_Spec.md` (V1.1-READY, Phần 0 & Phần 2).
Kiểm toán `Minimap.cs` (#L199-L200, #L381-L600), `MatchView.cs` (#L2995), và các selector liên quan đến `TestBridge` / Playwright E2E.

Lập kế hoạch:
1. Thay `Painter2D` (`canvas.MarkDirtyRepaint()` mỗi frame cho 324 ô Fog + đơn vị) bằng `Texture2D` cập nhật 12 Hz (`R8` cho World, `RGBA32 128x128` cho UI Toolkit để tránh lỗi màu đỏ trên WebGL 2) + Element Pool cho chấm lính.
2. Sửa `UpdateChampionPortraits()` dùng `style.translate` (ngưỡng >= 0.25px) + dirty-check `backgroundImage` và `borderColor`, loại bỏ hoàn toàn ghi `left/top` mỗi frame.
3. Liệt kê toàn bộ `VisualElement.name` / USS class / hook `TestBridge` sẽ được giữ nguyên 100%.
CHỜ DUYỆT trước khi sửa file.
```

### Lệnh 3 — `WAVE 1C` (4 Custom Shaders, `MobaToon` Fragment, `114` Materials & Trần Đỉnh Bụi Cỏ)

```text
[WAVE-1C | AUDIT FIRST] Đọc `LoL_Unity6_WebGL_Performance_Spec.md` (V1.1-READY, Phần 0 & Phần 3).
Kiểm toán `MobaToon.shader`, `MobaRiftRiver.shader`, `MobaRiftBush.shader`, `MobaRiftFoliage.shader`, `RiftEcology3D.cs` (#L315-L380), `MidLaneProps3D.cs` (#L265-L330) và loader `sr_full_map11.bytes` (`SR3G`).

Lập kế hoạch:
1. Chuẩn hóa `CBUFFER_START(UnityPerMaterial)` để cả 4 shader đạt `SRP Batcher: compatible`.
2. Tách nhánh `#pragma shader_feature_local _MOBA_MICRO_RELIEF` (mặc định OFF trên WebGL Default) để tắt tính `ddx/ddy` micro-relief + moss procedural per-pixel trên nền đất & vật thể tĩnh; bỏ đọc Depth/Opaque Texture trong `MobaRiftRiver` sang Vertex Alpha.
3. Hạ đỉnh `StylizedChunkyBrushes` trong `RiftEcology3D.cs` từ 233,246 xuống <= 25,000 đỉnh (mục tiêu <= 18,000), tắt shadow trên bụi cỏ & đạo cụ nhỏ.
4. Xử lý `MidLaneProps3D.cs` (`161+` renderer / `114` material): áp dụng Tầng 1 (chung shader SRP-compatible + combine nhóm trùng material) và báo cáo số material còn lại nếu cần gom Texture Atlas ở Tầng 2.
5. Gọi `mesh.UploadMeshData(true)` CHỈ SAU KHI hoàn tất mọi bước Combine; bật `AnimationCullingType.BasedOnRenderers` cho lính.
CHỜ DUYỆT trước khi sửa file.
```

### Lệnh 4 — `WAVE 1D` (`scripts/dev.ps1` Dual-Profile & ASP.NET Core `.NET 10` Brotli)

```text
[WAVE-1D | AUDIT FIRST] Đọc `LoL_Unity6_WebGL_Performance_Spec.md` (V1.1-READY, Phần 0 & Phần 4).
Kiểm toán `scripts/dev.ps1` và `server/Moba.Server/Program.cs`.
Lập kế hoạch:
1. Tách profile `-Profile Dev` (nén Disabled/Gzip để build nhanh) và `-Profile Release` (nén Brotli `.br` + `Name Files As Hashes = Enabled` + `Decompression Fallback = Disabled`) trong `scripts/dev.ps1`.
2. Cấu hình `Program.cs` phục vụ chuẩn `.br`, `.gz` và file không nén với đúng `Content-Encoding`, `Content-Type: application/wasm` và `Cache-Control` phân tầng, đặt `UseStaticFiles` trước mọi middleware nén để tránh nén kép và không ảnh hưởng WebSockets / JWT.
CHỜ DUYỆT trước khi sửa file.
```

---

## PHẦN 6: CỔNG NGHIỆM THU BẮT BUỘC (`HARD EXIT GATES` + AUTOMATED TEST SUITE)

Mọi đợt triển khai (`WAVE 1A` $\rightarrow$ `1D`) **bắt buộc vượt qua cả Tiêu chí Hiệu năng lẫn Bộ Kiểm thử Tự động** trước khi merge:

| Đợt | Chỉ số Hiệu năng (`PASS`) | Cổng Kiểm thử Tự động Bắt buộc | Điều kiện Từ chối (`FAIL`) |
| :--- | :--- | :--- | :--- |
| **`WAVE 1A`** | `GPU` không báo `SwiftShader`; `Render3D_Ms` giảm $\ge 50\%$ so với Baseline; `0` Pass `SSAO` / `CopyDepth` / `CopyColor` / `4K Shadow`. | Unity EditMode Tests `PASS`; Playwright E2E + `30s Smoke Test` `PASS`. | Hỏng serialization `.asset`; `MatchAtmosphere.cs` bật ngược lại `SSAO`/`SMAA`. |
| **`WAVE 1B`** | `UI_2D_Ms` $\le 1.5\text{ ms}$ khi $14$ lính giao tranh; `0` lệnh `Painter2D` chạy mỗi frame; `0` layout rebuild từ `UpdateChampionPortraits()`. | Unity EditMode Tests `PASS`; Playwright E2E (`TestBridge` Minimap/Camera) `PASS`. | Fog of War hiện màu đỏ; gãy selector `TestBridge` hoặc kẹt kéo Minimap. |
| **`WAVE 1C`** | Cả $4$ shader hiện `SRP Batcher: compatible`; tổng đỉnh bụi cỏ $\le 25,000$; **`FPS >= 60`** (`FrameTime <= 16.6 ms`) tại đường giữa có lính & trụ. | `205` `Moba.Simulation.Tests` + `66` `Moba.Server.Tests` + Unity EditMode + Playwright `PASS`. | `FPS < 60`; gọi `UploadMeshData(true)` trước `Combine`; đen vật liệu hoặc mất Raycast. |
| **`WAVE 1D`** | Build `Dev` không bị chậm do Brotli; Build `Release` trả `.wasm.br` `Status 200`, `Content-Encoding: br`, `Content-Type: application/wasm`; tải lại lần $2$ $< 2\text{s}$. | `66` `Moba.Server.Tests` + Playwright E2E trên cả `Dev` và `Release` `PASS`. | Nén kép lỗi giải nén trên trình duyệt; hỏng kết nối WebSockets hoặc JWT. |