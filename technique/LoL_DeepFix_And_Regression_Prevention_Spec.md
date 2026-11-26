# ĐẶC TẢ KỸ THUẬT CHUYÊN SÂU & CHỐNG TÁI PHÁT CHUẨN LMHT (DEV + AI AGENT — ZERO-BREAKAGE V2.2)

* **Mã tài liệu:** `LOL-AGENT-SPEC-V2.2-SAFE`
* **Ngày cập nhật:** `26/11/2026`
* **Mốc bản dựng đối chiếu:** Sau đợt kiểm thử `F3/F4` đầu tiên (`FPS: 3–4`, `ShadowCasters: 1`, `ScreenH: 10.5%–10.7%`, `LastRespawn` lệch tọa độ, HUD còn dạng hộp phẳng, bụi cỏ/sông chưa đạt)
* **Đối tượng sử dụng:** Lập trình viên (Dev) phối hợp trực tiếp với **AI Coding Agents** (Cursor, Windsurf, Copilot, Claude Code...)
* **Mục tiêu cốt lõi:** Xử lý dứt điểm toàn bộ lỗi tồn đọng theo **trình tự khóa cứng 6 bước (`STEP-01` $\rightarrow$ `STEP-06`)**, không nhảy cóc, không làm gãy cấu hình hiện tại và đạt độ tương đồng thị giác tiệm cận tuyệt đối với *Liên Minh Huyền Thoại (Summoner's Rift)*.

---

## PHẦN 0: GIAO THỨC VẬN HÀNH & 5 LỚP KHÓA AN TOÀN (`AGENT SAFETY DIRECTIVES`)

Mọi Dev và AI Coding Agent khi thực thi tài liệu này bắt buộc tuân thủ tuyệt đối **4 Luật Chống Phá Hệ Thống** và **5 Lớp Khóa Kỹ Thuật**.

### 0.1. Bốn Luật Chống Phá Hệ Thống (`Non-Destructive Guardrails`)

1. **Non-Destructive First:** Không xóa, đổi tên hoặc thay đổi chữ ký hàm của bất kỳ `public method`, `event`, `prefab node name` hay biến cấu hình nào đang tồn tại nếu chưa chạy tìm kiếm toàn dự án (`grep / Find References`) để xác minh $0$ nơi phụ thuộc.
2. **Additive Hierarchy Only:** Giữ nguyên đường dẫn `Transform` mà `Animator`, `Raycast` và `VFX` cũ đang trỏ tới. Mọi mở rộng mới phải giữ tương thích ngược $100\%$.
3. **Config Fallback Mandatory:** Mọi giá trị đọc từ `GameVisualConfig.json` bắt buộc có bộ mặc định an toàn (`Default Fallback`). Thiếu file JSON hoặc thiếu key tuyệt đối không được gây crash.
4. **Hard Stop on Regression:** Nếu phát sinh lỗi Console mới (`NullReference`, `Shader Error`, `NaN`), mất Raycast chuột di chuyển, hoặc nhân vật đứng hình `T-pose` $\rightarrow$ **DỪNG NGAY LẬP TỨC, rollback nhánh và báo cáo nguyên nhân gốc**, không viết code vá đè.

### 0.2. Năm Lớp Khóa Kỹ Thuật (`5-Layer Breakage Prevention`)

1. **Feature Flags (`Instant Kill-Switch`):** Mọi bước sửa đều gắn sau một cờ `boolean` trong `GameVisualConfig.json`. Gặp sự cố chỉ cần gạt cờ `true` $\rightarrow$ `false` để khôi phục trong $1$ giây.
2. **Scope Lock (`ALLOWED_SCOPE` vs `FROZEN_SCOPE`):** Cấm AI Agent tự ý refactor các file nằm trong `FROZEN_SCOPE` (vòng lặp cốt lõi, Input gốc, callback của Phòng Tập đã chạy ổn).
3. **Audit Before Edit:** Trước khi ghi file ở bất kỳ Bước nào, AI Agent phải kiểm toán tham chiếu và gửi kế hoạch gồm $4$ mục (*File dự kiến sửa*, *Các nơi đang tham chiếu*, *Rủi ro đụng độ*, *Phương án bảo toàn*) để Dev duyệt (`APPROVE`) trước khi sửa code.
4. **Adapter & Co-existence Pattern:** Không xóa code cũ trong cùng PR với luồng mới; chạy song song có cờ điều khiển cho đến khi vượt qua toàn bộ `EXIT GATE`.
5. **1 Step = 1 Branch + `30s Smoke Test`:** Mỗi Bước làm trên $1$ nhánh Git riêng (`fix/STEP-01-perf`, `fix/STEP-02-logic`...). Chỉ merge khi đạt $100\%$ `EXIT GATE` của Bước đó **và** trọn bộ `30s Smoke Test` ở Phần 4.

---

## PHẦN 1: CẤU HÌNH NGUỒN DUY NHẤT ĐÃ HIỆU CHUẨN (`GameVisualConfig.json` v1.0.2)

Các tham số dưới đây đã được cập nhật theo đúng hệ tọa độ và số đo thực tế từ bảng `F3 Telemetry` trên bản dựng hiện tại (Bệ Đá Cổ tại `(121, 2, 11)`, đường giữa tại `(881, 2, 791)`, bảng màu HUD Hextech và màu bụi cỏ trầm).

```json
{
  "version": "1.0.2-calibrated-safe",
  "featureFlags": {
    "enableF3F4TelemetryV2": true,
    "enableF5HudReferenceOverlay": false,
    "useStep1PerfOptimization": false,
    "useStep2ExactFountainAndTurretCollision": false,
    "useStep3ScaleAndTextPolish": false,
    "useStep4HextechHudOverhaul": false,
    "useStep5MutedBrushAndShallowRiver": false,
    "useStep6WorldOnlyColorGrading": false
  },
  "performanceBudget": {
    "targetFpsMin": 60,
    "maxFrameTimeMs": 16.6,
    "maxDrawCalls": 150,
    "maxRealtimeShadowCasters": 2,
    "minimapAndFowUpdateHz": 12
  },
  "fountainAndCollision": {
    "blueFountainExactPos": { "x": 121.0, "y": 2.0, "z": 11.0 },
    "fountainAuraRadiusUnits": 140.0,
    "fountainHealPercentPerSec": 0.104,
    "hardTurretCollisionEnabled": true,
    "turretPathingPushEpsilon": 0.5,
    "minionStopAtAttackRangeNotTurretRange": true
  },
  "worldScaleAndCamera": {
    "yasuoVisualScaleMultiplier": 1.20,
    "yasuoTargetScreenHeightRange": [0.082, 0.092],
    "cameraPitchDeg": 56.0,
    "cameraFovDeg": 42.0,
    "cameraDistanceMeters": 22.5,
    "healthbarHeadOffsetRatio": 0.16,
    "showIdleYellowFootRing": false,
    "fctRandomSpreadXPx": 35.0,
    "fctVerticalStaggerPx": 18.0
  },
  "hextechHudStandard": {
    "useNineSliceSpriteFrames": true,
    "backplateFillHex": "#091428",
    "metalBorderTopHex": "#C89B3C",
    "metalBorderMidHex": "#785A28",
    "metalBorderDarkHex": "#463714",
    "hpBarTopHex": "#1B9E3E",
    "hpBarBottomHex": "#0F6B28",
    "yasuoFlowChargingHex": "#C8CCD0",
    "yasuoFlowFullHex": "#FFFFFF",
    "xpArcColorHex": "#9B4DFF",
    "goldBarTopHex": "#1E2328",
    "goldBarBottomHex": "#0E1318",
    "goldTextHex": "#F0E6D2",
    "useIconsOnExtendedStatsPanel": true,
    "removeBuffBarContainerBox": true,
    "removeHotkeyBlackBoxes": true,
    "hudOverlayReferenceOpacity": 0.35
  },
  "environmentPolish": {
    "brushBaseHex": "#2B4A26",
    "brushTipHex": "#4D6F34",
    "brushTiltDegRange": [25.0, 45.0],
    "brushOrganicEdgeJitter": 0.35,
    "riverWaterAlphaShallow": 0.25,
    "riverWaterAlphaCenter": 0.40,
    "riverDepthFadeDistance": 45.0,
    "riverWaterColorHex": "#2C585C",
    "pineAndRockSmoothShadingAngleDeg": 60.0,
    "turretBaseShadowFloorHex": "#1D2D44"
  },
  "colorGradingAndCustomSettings": {
    "shadowFloorHex": "#1D2D44",
    "directionalLightHex": "#FFF3DC",
    "uiCameraExcludedFromPostProcessing": true,
    "customDefaults": {
      "colorLevel": 50,
      "gamma": 50,
      "brightness": 50,
      "contrast": 50,
      "colorblindMode": false
    }
  }
}
```

---

## PHẦN 2: NÂNG CẤP CÔNG CỤ CHẨN ĐOÁN (`F3 PROFILER V2`, `F4 GIZMOS`, `F5 HUD OVERLAY`)

Nâng cấp ngay bảng chẩn đoán hiện có trước khi sửa Bước 1 để đo chính xác nguyên nhân gây `1000ms/frame` và kiểm chuẩn từng pixel của HUD:

* **Phím `F3` — Profiler V2 (Read-Only, bắt buộc bổ sung $5$ dòng đo sâu):**
  * `Renderer / GPU`: In tên trình điều khiển đồ họa thực tế (báo đỏ ngay nếu hiện `SwiftShader`, `LLVMpipe`, hoặc `Microsoft Basic Render` — dấu hiệu rơi về CPU Software Rendering).
  * `Frame Breakdown`: `TotalMs` = `CPU_LogicMs` + `Render3D_Ms` + `UI_2D_Ms` + `FowMinimap_Ms` (chỉ mặt chính xác phân hệ đang đốt $1000\text{ms}$).
  * `Geometry Budget`: `DrawCalls` | `Triangles` | `ShadowCasters` | `InstancedBatches`.
  * `Scale & World`: `Hero ScaleY`, `ScreenH %`, `Cam Dist`, `Pos (X,Y,Z)`, `InFountain`, `LastRespawn`, `RaycastHitValid`.
  * `UI Integrity`: `ChampLevel`, `SumSkillPips`, `StaticCanvasRebuilds`, `DynamicCanvasRebuilds`, `ActiveFlags`.
* **Phím `F4` — World Gizmos:** Giữ nguyên $3$ vòng bán kính, thêm hiển thị đường vòng đẩy cứng `Turret.PathingRadius` màu đỏ cam để kiểm tra lỗi xuyên trụ.
* **Phím `F5` — `HUD 35% Reference Overlay` (Mới, phục vụ Bước 4):** Hiển thị ảnh chụp chuẩn cụm HUD Yasuo $1920 \times 1080$ của *Liên Minh Huyền Thoại* bản gốc đè lên màn hình với `Opacity = 0.35`, `Ignore Raycast`, giúp Dev và AI Agent căn lại từng khối HUD với sai số $\le \pm 2\text{px}$.

---

## PHẦN 3: TRÌNH TỰ THỰC THI KHÓA CỨNG 6 BƯỚC (`STRICT SEQUENTIAL PIPELINE`)

> **Quy tắc sắt:** Hoàn thành và vượt qua $100\%$ `EXIT GATE` của Bước hiện tại mới được mở khóa Bước kế tiếp.

---

### BƯỚC 1 (`[STEP-01 | PERF-02]`): CHẨN ĐOÁN & DỨT ĐIỂM `FPS: 3–4` (`606–1187 ms/frame`)

* **Mức ưu tiên:** `P0 (BLOCKER)`
* **Feature Flag:** `useStep1PerfOptimization`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Bật `F3 Profiler V2` ở $2$ cảnh: (A) Đứng một mình ở Bệ Đá Cổ; (B) $14$ lính giao tranh dưới trụ. Ghi rõ $4$ con số `Renderer`, `CPU_LogicMs`, `Render3D_Ms`, `UI_2D_Ms`, `DrawCalls` trước khi đụng vào code.
* **`ALLOWED_SCOPE`:** `F3 Profiler V2`, cấu hình WebGL/Engine Hardware Acceleration, `GPU Instancing` cho bụi cỏ/lính, chu kỳ cập nhật `Minimap/Fog of War`, tách `StaticHUDCanvas` / `DynamicHUDCanvas`, `ObjectPool`, loại bỏ cấp phát tài nguyên trong vòng lặp `Update()`.
* **`FROZEN_SCOPE`:** Gameplay logic, tọa độ hồi sinh, công thức sát thương, nút Phòng Tập, bố cục HUD.

#### 2. Phân tích Thực trạng & Nguyên nhân Gốc
Ở bản dựng vừa test, `ShadowCasters` đã hạ xuống còn `1` nhưng `Frame Time` vẫn kẹt ở mức `606ms – 1187ms` (`FPS: 3–4`) kể cả khi đứng yên một mình tại Bệ Đá Cổ. Điều này chứng minh **bóng đổ 3D không phải thủ phạm chính**. Thủ phạm nằm ở $1$ trong $4$ điểm nghẽn sau:
1. **Rơi về CPU Software Rendering:** Trình duyệt/Engine không bật tăng tốc GPU phần cứng (`SwiftShader` / `antialias` hoặc shader lỗi buộc fallback CPU).
2. **Bùng nổ `DrawCalls` hoặc `Triangles`:** Hàng trăm lá cỏ rời rạc ở bụi sông hoặc từng phiến đá/cây thông chưa gộp batch (`Static Batching / InstancedMesh`).
3. **Vẽ lại toàn bộ `Fog of War` / `Minimap` / `Canvas 2D` mỗi frame trên CPU:** Vòng lặp đọc-ghi pixel `ImageData` hoặc re-render toàn màn hình trên CPU mỗi khung hình.
4. **Rò rỉ cấp phát trong `Update()`:** Tạo mới `Geometry`, `Material`, `Texture` hoặc `DOM/Canvas` lặp lại mỗi khung hình gây kẹt `Garbage Collection`.

#### 3. Hướng dẫn Xử lý Chi tiết theo Kết quả Đo
1. Nếu `Renderer` là CPU/SwiftShader $\rightarrow$ bật cờ tăng tốc phần cứng (`powerPreference: "high-performance"`), kiểm tra cảnh báo WebGL context loss và giảm số `RenderTarget` nặng.
2. Nếu `Render3D_Ms` cao hoặc `DrawCalls > 150` $\rightarrow$ gộp toàn bộ bụi cỏ thành $1$ `InstancedMesh`, gộp địa hình/cây/tường tĩnh thành `Static Batch`, giới hạn `DevicePixelRatio <= 1.5` ở màn hình HiDPI.
3. Nếu `FowMinimap_Ms` hoặc `UI_2D_Ms` cao $\rightarrow$ giới hạn tần suất cập nhật `Fog of War` và `Minimap` xuống $10 - 12\text{ Hz}$ trên bề mặt nhỏ $256 \times 256$; tách cứng `StaticHUDCanvas` (vẽ $1$ lần duy nhất) khỏi `DynamicHUDCanvas` (chỉ vẽ lại khi `HP / Gold / CD` đổi giá trị).
4. Xóa $100\%$ lệnh tạo đối tượng mới trong vòng lặp `Update / Render`.

#### 4. Điều kiện Thoát (`EXIT GATE [STEP-01]`)
* [ ] `F3 Profiler V2` báo `Renderer` là GPU phần cứng (không phải Software Renderer).
* [ ] `FPS >= 60`, `FrameTime <= 16.6 ms` trong cảnh $\ge 14$ lính giao tranh dưới trụ đang bắn.
* [ ] `DrawCalls <= 150`; `StaticCanvasRebuilds == 0` sau $5$ giây; vượt qua **`30s Smoke Test`**.

---

### BƯỚC 2 (`[STEP-02 | LOGIC-01]`): KHÓA TỌA ĐỘ HỒI SINH, CHỐNG XUYÊN TRỤ & SỬA AI LÍNH XẾP HÀNG

* **Mức ưu tiên:** `P0`
* **Feature Flag:** `useStep2ExactFountainAndTurretCollision`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Truy vết nơi ghi giá trị `LastRespawn: (7151, -140)` để xem hàm nào đang nhân hệ số chuyển đổi tọa độ sai; kiểm tra toàn bộ script lắng nghe va chạm trụ để chắc chắn việc bật đẩy cứng không chặn đòn đánh thường hay kỹ năng E của Yasuo.
* **`ALLOWED_SCOPE`:** `FountainSpawnSystem`, hàm đẩy tách cứng `ResolveTurretCollision()`, điều kiện dừng di chuyển của `MinionAI` khi tiếp cận trụ địch.
* **`FROZEN_SCOPE`:** Tọa độ `MinionSpawner`, HUD, Shader môi trường, Scale.

#### 2. Phân tích Thực trạng & Cách Fix Chi tiết
1. **Lệch Hệ quy chiếu Hồi sinh Bệ Đá Cổ:**
   * *Thực trạng:* Đầu trận Yasuo đứng đúng tâm Bệ Đá Cổ ở `Pos: (121, 2, 11)` (`InFountain: True`), nhưng sau khi chết $1$ mạng, `F3` ghi `LastRespawn: (7151, -140)` do hàm hồi sinh đang đọc nhầm hệ tọa độ lý thuyết khác với trục tọa độ thực của bản đồ.
   * *Cách fix:* Đồng bộ tuyệt đối $1$ hệ tọa độ duy nhất; đọc trực tiếp `blueFountainExactPos (121, 2, 11)` từ `GameVisualConfig.json` cho cả $3$ sự kiện (`MatchStart`, `Respawn`, `RecallComplete`), đồng thời căn lại `fountainAuraRadiusUnits` đúng tỷ lệ bản đồ thực tế ($140\text{ Units}$).
2. **Lỗi Xuyên Thân Trụ (`Turret Clipping`):**
   * *Thực trạng:* Yasuo đi lọt thẳng vào bên trong mô hình 3D của Trụ Xanh; lính đỏ chồng lấn vào vòng chân Trụ Đỏ.
   * *Cách fix:* Ở cuối mỗi tick cập nhật vị trí của **mọi đơn vị di chuyển** (Tướng và Lính), chạy phép chiếu đẩy tách cứng `Circle-vs-StaticCircle` với mọi Trụ còn sống:
     $$
     \vec{d} = \vec{P}_{\text{unit}} - \vec{P}_{\text{turret}}, \quad r_{\min} = R_{\text{path, unit}} + R_{\text{path, turret}}
     $$
     Nếu $\|\vec{d}\| < r_{\min}$, lập tức cưỡng bức:
     $$
     \vec{P}_{\text{unit}} \leftarrow \vec{P}_{\text{turret}} + \frac{\vec{d}}{\|\vec{d}\|} \cdot (r_{\min} + \epsilon)
     $$
     (áp dụng cả sau mỗi bước lướt chiêu E để không bao giờ kẹt bên trong thân trụ).
3. **Lỗi $7$ Lính Xanh Xếp Hàng Cong Dọc Mép Vòng Tầm Trụ Địch:**
   * *Thực trạng:* Đàn lính xanh dừng lại thành một vòng cung bám sát mép ngoài vòng tầm trụ địch thay vì tiến vào tấn công trụ.
   * *Cách fix:* Sửa điều kiện chuyển trạng thái `MoveToTurret` $\rightarrow$ `AttackTurret`: lính **không được dừng tại `TurretRange`**, chỉ dừng khi khoảng cách tới tâm trụ thỏa:
     $$
     \|\vec{P}_{\text{minion}} - \vec{P}_{\text{turret}}\| \le R_{\text{attack, minion}} + R_{\text{gameplay, turret}}
     $$
     Kết hợp phân bổ khe góc hình quạt $\theta_k$ (cận chiến áp sát vòng trong, đánh xa dàn cung vòng ngoài) để $100\%$ lính chủ động tràn vào đánh trụ đồng loạt.

#### 3. Điều kiện Thoát (`EXIT GATE [STEP-02]`)
* [ ] Cho Yasuo chết dưới trụ địch: khi hồi sinh, `F3` hiển thị `LastRespawn` khớp `(121, 11)` và `InFountain: True`.
* [ ] Cố tình nhấp chuột đi xuyên qua Trụ Xanh hoặc lướt E sát trụ: Yasuo trượt mượt quanh mép vòng đỏ cam (`F4`), không bao giờ lọt vào thân trụ.
* [ ] Đợt lính xanh tiến thẳng vào bên trong vòng tầm trụ địch, tản hình quạt đều và đồng loạt tấn công trụ; vượt qua **`30s Smoke Test`**.

---

### BƯỚC 3 (`[STEP-03 | SCALE-02]`): TINH CHỈNH SCALE `ScreenH` & DỌN CHỮ ĐÈ / SỐ SÁT THƯƠNG

* **Mức ưu tiên:** `P1`
* **Feature Flag:** `useStep3ScaleAndTextPolish`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Kiểm tra lại nguồn sinh chữ **`LÊN CẤP!`** xem có đang bị gọi $2$ lần (ví dụ $1$ lần từ Canvas 2D, $1$ lần từ World Text) hay vẽ bóng đổ sai offset không.
* **`ALLOWED_SCOPE`:** Hệ số `yasuoVisualScaleMultiplier` / `cameraDistanceMeters`, `Overhead_UI_Socket`, nhãn `LÊN CẤP!`, `FloatingCombatTextSpawner`, tắt vòng vàng chân Yasuo.
* **`FROZEN_SCOPE`:** Hitbox logic, HUD, Shader môi trường.

#### 2. Thực trạng & Cách Fix Chi tiết
1. **Tinh chỉnh `ScreenH` từ `10.5%–10.7%` về chuẩn `8.2%–9.2%`:**
   * Giảm `yasuoVisualScaleMultiplier` từ `1.35` về **`1.20`** và kéo nhẹ `Camera Distance` từ `20.4m` ra **`22.5m`** (giữ nguyên `Pitch 56°`, `FOV 42°`). Tỷ lệ mới vừa đưa Yasuo về đúng $8.5\% - 9.0\%$ chiều cao màn hình $16:9$, vừa mở thoáng tầm nhìn đường giữa giống hệt LMHT gốc.
2. **Dọn $3$ lỗi hiển thị đè còn sót:**
   * **Chữ `LÊN CẤP!` bị vẽ đè $2$ lớp lệch nhau:** Xóa lệnh gọi trùng lặp; chỉ render $1$ dòng duy nhất màu vàng đồng `#F0E6D2` viền tối mảnh $1\text{px}$ bay thẳng lên và mờ dần trong $1.2\text{s}$.
   * **Số Sát Thương Nổi (`48`, `8`, `68`, `87`, `15`) dính chùm:** Tăng độ tỏa ngang ngẫu nhiên lên `Random X = [-35px, +35px]`, thêm độ lệch dọc theo hàng đợi (`Vertical Stagger = +18px` nếu trong $0.2\text{s}$ đã có số khác bật ra trên cùng mục tiêu) để mọi con số tách rời hoàn toàn.
   * **Vòng tròn vàng dưới chân Yasuo:** Tắt triệt để (`showIdleYellowFootRing = false`) ở trạng thái đứng/di chuyển thường (chỉ hiển thị vòng định vị khi nhấn giữ phím `Space` căn camera).

#### 3. Điều kiện Thoát (`EXIT GATE [STEP-03]`)
* [ ] `F3` báo `ScreenH` màu xanh lá nằm trong `[8.2%, 9.2%]`; Yasuo vẫn cao hơn lính $\approx 1.5\times$ và thanh máu bám sát đỉnh đầu.
* [ ] Bấm `+1 Cấp` trên Phòng Tập: chữ `LÊN CẤP!` hiện đúng $1$ lớp sắc nét không bóng lệch; đánh liên hoàn vào lính & Hình nộm các con số sát thương tách bạch rõ ràng; vượt qua **`30s Smoke Test`**.

---

### BƯỚC 4 (`[STEP-04 | HUD-OVERHAUL]`): ĐẠI TU TỔNG QUAN HUD HEXTECH CHUẨN LMHT

* **Mức ưu tiên:** `P0 (Trọng tâm thị giác)`
* **Feature Flags:** `useStep4HextechHudOverhaul`, `enableF5HudReferenceOverlay`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Liệt kê toàn bộ sự kiện `OnClick / Hover / Tooltip` đang gắn trên các ô chiêu `Q/W/E/R/D/F`, $6$ ô túi đồ, nút `Shop` (Thanh Vàng), nút mở Bảng chỉ số (`C`) và Minimap. Khi thay lớp đồ họa khung Hextech mới, **bắt buộc giữ nguyên $100\%$ sự kiện tương tác và vị trí hit-area**, tuyệt đối không để lớp sprite viền đè lên chặn chuột (`raycastTarget = false` cho mọi lớp khung trang trí).
* **`ALLOWED_SCOPE`:** Bộ Sprite/SVG khung Hextech $3$ lớp, màu thanh Máu & thanh Nhịp Yasuo, vòng chân dung & cung tròn XP, hốc chìm ô chiêu & nút nâng cấp, $8$ icon cho Bảng chỉ số mở rộng, thanh Bùa lợi, túi đồ & thanh Vàng, thanh điểm góc trên-phải, chế độ `F5 Reference Overlay`.
* **`FROZEN_SCOPE`:** Logic tính sát thương/hồi chiêu, công thức `SumSkillPips`, logic bảng Phòng Tập, Camera 3D.

#### 2. Chẩn đoán $7$ Sai Lệch Cốt Lõi Khiến HUD Hiện Tại Chưa Giống LMHT
HUD hiện tại vẫn mang cảm giác "bản dựng thử nghiệm" vì đang vẽ bằng **các hộp chữ nhật màu phẳng + viền kẻ $1\text{px}$ rời rạc** thay vì một khối kim loại đồng chạm khắc liền mạch, đồng thời sai màu ở $3$ khu vực nổi bật nhất (Thanh Nhịp màu cam, Thanh Vàng nền xanh ngọc sáng, Thanh Máu xanh neon).

| # | Khu vực HUD | Sai lệch Hiện tại | Quy chuẩn Nguyên bản LMHT Bắt buộc Áp dụng |
| :--- | :--- | :--- | :--- |
| **1** | **Khung viền & Chất liệu Tổng thể** | $4$ hộp chữ nhật góc vuông $90^\circ$, viền vàng phẳng đều, rời rạc kiểu khung CSS/HTML. | Dựng lại bằng **kiến trúc Sprite 3 Lớp liền khối**: `Lớp 1 Backplate (#091428 có Inner Shadow)` $\rightarrow$ `Lớp 2 Nội dung động` $\rightarrow$ `Lớp 3 Khung kim loại đồng Hextech` có góc vát $45^\circ$ (`Bevel`) và chuyển sắc ánh kim (`#C89B3C` $\rightarrow$ `#785A28` $\rightarrow$ `#463714`, `raycastTarget = false`). |
| **2** | **Thanh Máu & Thanh Nhịp (`Flow`)** | Thanh máu xanh lá neon chói; thanh Nhịp Yasuo tô **màu cam** (màu Nộ của Renekton/Tryndamere). | Thanh máu chuyển sang **xanh ngọc lục bảo trầm (`#1B9E3E` $\rightarrow$ `#0F6B28`)**, bề mặt lì sắc nét. **Thanh Nhịp Yasuo bắt buộc là màu trắng bạc** (`#C8CCD0` khi đang tích $0-99$, `#FFFFFF` sáng nhẹ khi đầy `100/100`), đồng bộ trên cả HUD dưới lẫn thanh máu trên đầu tướng. |
| **3** | **Vòng Chân dung & Cung XP** | Ô cấp độ `6` góc dưới-phải quá nhỏ và sát mép; thiếu rõ nét dải XP tím ôm cong. | Vòng khung đồng dày có độ nổi 3D ôm đè nhẹ sang mép trái bảng kỹ năng; **thanh XP là cung tròn màu tím (`#9B4DFF`)** bám dọc mép phải vòng chân dung; ô cấp độ tròn viền đồng rộng $22\text{px}$ rõ nét; $2$ nút bật Chỉ số/Ngọc gắn gọn dọc mép trái vòng tròn. |
| **4** | **Ô Kỹ năng & Nút Nâng cấp (`^`)** | Nút `^` là hộp vuông đen viền xanh chuối rời rạc trên nóc; phím tắt bị nhốt trong hộp đen dày. | Mỗi icon chiêu nằm trong **hốc chìm** ($1\text{px}$ bóng tối bên trong + $1\text{px}$ viền đồng ngoài). Nút nâng cấp là **khung đồng vàng hình mũi tên gắn liền khối** với mép trên ô chiêu. Bỏ hộp vuông đen dày sau chữ `Q, W, E, R`, giữ chữ vàng kem `#F0E6D2` có viền bóng mềm $1\text{px}$ góc dưới-trái. |
| **5** | **Bảng Mở rộng (`C`) & Bùa lợi** | Bảng mở rộng vẫn là hộp đen viết chữ thô (`HP/5`, `SL`, `HM`, `TẦM`, `X.ÁP`); thanh Bùa lợi có khung hộp và viền xanh dương dày. | Xóa $100\%$ chữ viết tắt trên bảng `C`, thay bằng **$8$ biểu tượng icon màu $16 \times 16\text{px}$** bố cục $2 \times 4$ đồng bộ tuyệt đối với bảng chính. Thanh Bùa lợi xóa sạch khung nền và viền xanh dày; để từng icon bùa nổi độc lập với viền đồng mảnh $1\text{px}$ phía trên cụm chiêu. |
| **6** | **Túi đồ $6$ ô & Nút Vàng (`Shop`)** | Ô trống đen đặc kèm hộp vuông trắng chói quanh số `1–7`; thanh Vàng nền **xanh ngọc sáng bóng**. | Ô trống dùng họa tiết hốc kim loại chìm tối màu, số `1–7` màu xám đồng dịu không khung vuông. Thanh Vàng/Cửa hàng đổi sang **nền kim loại đen–đồng tối (`#1E2328` $\rightarrow$ `#0E1318`)**, viền vàng cổ, icon đồng xu vàng và số màu vàng kem `#F0E6D2`. |
| **7** | **Thanh Điểm Góc Trên-Phải** | Khung xám đục hơi rời rạc. | Nền xanh đen `#091428` (`Alpha = 0.78`) sát mép trên-phải, đường viền đáy đồng mảnh $1\text{px}$, dòng `FPS / ms` căn phải bên dưới bằng chữ xám dịu. |

#### 3. Phương pháp Kiểm chuẩn Tuyệt đối (`35% Reference Overlay`)
* Bật cờ `enableF5HudReferenceOverlay = true` và nhấn `F5` để chồng ảnh cụm HUD Yasuo $1920 \times 1080$ của LMHT gốc ở `Opacity = 0.35`.
* Căn chỉnh lại tọa độ và kích thước từng cụm (Bảng chỉ số, Vòng chân dung, Cụm kỹ năng, Thanh máu/Nhịp, Túi đồ, Thanh vàng) sao cho khớp hình bóng ảnh gốc với sai số không quá $\pm 2\text{px}$.

#### 4. Điều kiện Thoát (`EXIT GATE [STEP-04]`)
* [ ] Bật `F5 Reference Overlay`: tỷ lệ và vị trí toàn bộ cụm HUD khớp ảnh LMHT gốc trong phạm vi $\pm 2\text{px}$.
* [ ] Thanh Nhịp Yasuo là màu **trắng bạc** (cả trên HUD lẫn trên đầu tướng); thanh Vàng là nền **kim loại đen–đồng tối**; thanh Máu là **xanh lục bảo trầm**.
* [ ] Bảng mở rộng (`C`) hiển thị đủ $8$ icon màu $16 \times 16\text{px}$ (không còn chữ `HP/5`, `SL`, `HM`, `TẦM`); thanh Bùa lợi không còn viền xanh dương dày; click mọi nút trên HUD hoạt động bình thường; `StaticCanvasRebuilds == 0`; vượt qua **`30s Smoke Test`**.

---

### BƯỚC 5 (`[STEP-05 | ENV-POLISH]`): SỬA BỤI CỎ, SÔNG CẠN & CHẤT LIỆU ĐÁ / CÂY / CHÂN TRỤ

* **Mức ưu tiên:** `P1`
* **Feature Flag:** `useStep5MutedBrushAndShallowRiver`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Giữ nguyên $100\%$ đa giác logic tầm nhìn `VisionBrushPolygon` và lớp `Ignore Raycast` trên mặt nước sông để không làm hỏng click chuột lội sông.
* **`ALLOWED_SCOPE`:** Mesh & Shader bụi cỏ, cao độ & Shader sông cạn + dải bờ ẩm cửa sông, nhóm làm mượt pháp tuyến (`Smooth Normals`) trên cây thông & vách đá, vòng hòa trộn chân đế trụ (`Terrain Blending Skirt`).
* **`FROZEN_SCOPE`:** HUD, Logic di chuyển/tầm nhìn, NavGrid.

#### 2. Phân tích Thực trạng & Cách Fix Chi tiết
1. **Bụi cỏ hết chói, hết nhọn và hết xếp hàng đều:**
   * *Thực trạng:* Bụi cỏ mới có màu xanh vàng chói lạc tông với nền cỏ, lá nhọn hoắt và dựng song song đều tăm tắp thành khối chữ nhật rất giả.
   * *Cách fix:* Hạ bảng màu về **xanh rêu trầm tiệp nền cỏ (`#2B4A26` gốc $\rightarrow$ `#4D6F34` ngọn)**; đổi lá nhọn sang cụm bản rộng cong mềm có góc nghiêng ngẫu nhiên $25^\circ - 45^\circ$ xoay quanh trục $Y$; thêm độ nhiễu hữu cơ (`Organic Edge Jitter = 0.35`) dọc mép bụi để phá bỏ hình chữ nhật thẳng tắp; gộp $100\%$ bụi cỏ vào $1$ `InstancedMesh` ($\le 2$ Draw Calls).
2. **Sông Cạn Lộ Sỏi Đá & Xóa Đường Cắt Thẳng Cửa Sông:**
   * *Thực trạng:* Mặt sông vẫn là tấm màu xanh lục đục cắt thẳng sắc cạnh vào thảm cỏ và vách đá.
   * *Cách fix:* Hạ `WaterPlane Y` xuống sát lòng trũng (nước chỉ ngập ngang mắt cá chân Yasuo); giảm `Alpha` về **`0.25`** ở ven bờ và tối đa **`0.40`** ở tâm dòng để nhìn xuyên rõ sỏi đá & vân sáng `Caustics` dưới đáy; áp dụng `Depth Fade` (`45 Units`) tại đường tiếp xúc để mép nước tan mượt hoàn toàn (`Alpha → 0`) vào dải bờ đất ẩm (`Albedo` tối hơn $28\%$) và bậc đá thoai thoải từ đường giữa.
3. **Làm mượt Cây thông / Vách đá & Khử Quầng Đen Chân Trụ:**
   * *Thực trạng:* Tán cây thông và vách đá góc dưới-phải vẫn lộ mặt tam giác phẳng sắc cạnh (`Flat Shading`); chân đế trụ vẫn là đĩa tròn tối đen kịt.
   * *Cách fix:* Tính lại pháp tuyến mượt (`Smooth Normals` góc $\ge 60^\circ$) cho toàn bộ tán thông và vách đá; thay đĩa tròn đen đặc dưới chân trụ bằng `Terrain Blending Skirt` hòa mượt `Alpha Gradient` xuống mặt đường với màu bóng tối tối thiểu `#1D2D44` (không đen thuần `#000000`).

#### 3. Điều kiện Thoát (`EXIT GATE [STEP-05]`)
* [ ] Bụi cỏ có màu rêu trầm hòa hợp với nền cỏ, cụm lá cong tự nhiên không xếp hàng thẳng tắp, không nhấp nháy răng cưa.
* [ ] Mặt sông nhìn xuyên thấy sỏi đá đáy sông, không còn đường cắt thẳng vào cỏ hay vách đá, lội qua sông click chuột mượt mà.
* [ ] Tán cây thông và vách đá trơn mượt không lộ mặt tam giác; quầng đen kịt dưới chân trụ biến mất; `FPS >= 60`; vượt qua **`30s Smoke Test`**.

---

### BƯỚC 6 (`[STEP-06 | COLOR-CUSTOM]`): CÂN CHỈNH MÀU TỔNG THỂ & BẢNG CÀI ĐẶT MÀU CUSTOM

* **Mức ưu tiên:** `P2`
* **Feature Flag:** `useStep6WorldOnlyColorGrading`

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa
* **Audit Before Edit:** Xác minh **`Main World Camera` giữ nguyên thẻ `MainCamera`** phục vụ toàn bộ phép chiếu `ScreenToWorldPoint` của chuột và thanh máu World-Space; `UI Overlay Camera` đặt `PostProcessing = OFF`. Ghi khóa màu vào `UserSettings` theo chế độ **Append-Only** không xóa cài đặt cũ.
* **`ALLOWED_SCOPE`:** `Post-Processing Volume` trên `Main World Camera`, bảng $5$ tùy chỉnh màu trong `ESC → Hình ảnh`, bộ chuyển màu `Colorblind Mode`.
* **`FROZEN_SCOPE`:** Bảng màu HUD ở Bước 4, Raycast chuột, Logic chiến đấu.

#### 2. Triển khai Chi tiết
1. **Color Grading Mặc định Chuẩn Summoner's Rift:** Áp dụng `3D LUT` nhẹ / `ACES Filmic Tone Mapping` chỉ trên `Main World Camera`, giữ ánh sáng ban ngày ấm trong trẻo (`#FFF3DC`) và bóng đổ xanh lam mát (`#1D2D44`), `Selective Bloom` chỉ chạy cho `Emissive > 1.0`.
2. **Bảng Tùy chỉnh Màu Custom (`ESC → Hình ảnh → Mức độ màu`):**
   * **Mức độ màu** ($v \in [0, 100]$, mặc định `50`): $\text{Saturation} = (v - 50) \times 1.0\%$
   * **Gamma** ($v \in [0, 100]$, mặc định `50`): $\gamma = 1.0 + \frac{v - 50}{50.0} \times 0.45$
   * **Độ sáng** ($v \in [0, 100]$, mặc định `50`): $\text{PostExposureEV} = \frac{v - 50}{50.0} \times 0.85$
   * **Độ tương phản** ($v \in [0, 100]$, mặc định `50`): $\text{Contrast} = (v - 50) \times 0.6$
   * **Chế độ Mù màu (`Colorblind Mode`):** Đổi thanh máu bản thân sang vàng kim (`#E6C229`), đồng minh sang xanh dương (`#2F80ED`), địch giữ đỏ (`#D92B2B`).

#### 3. Điều kiện Thoát (`EXIT GATE [STEP-06]`)
* [ ] Kéo cả $4$ thanh trượt và bật/tắt `Colorblind Mode`: màu bản đồ 3D thay đổi tức thì theo thời gian thực, **màu sắc & độ sắc nét của cụm HUD Hextech giữ nguyên $100\%$**.
* [ ] Lưu và nạp lại đúng giá trị sau khi mở lại game; `F3` báo `RaycastHitValid: true`; `FPS >= 60`; vượt qua **`30s Smoke Test`**.

---

## PHẦN 4: QUY TRÌNH GIAO VIỆC CHO AI AGENT & BỘ `30s SMOKE TEST`

### 4.1. Hai Câu Lệnh Chuẩn Cho Từng Bước (`Audit First → Execute Second`)

1. **Lệnh Tiền Kiểm Toán (Chưa cho ghi file):**
   > *"Đọc `LoL_DeepFix_And_Regression_Prevention_Spec.md` (Phần 0 và `BƯỚC X`) cùng `GameVisualConfig.json`. Thực hiện duy nhất bước `Audit Before Edit`: liệt kê file dự kiến sửa, các nơi đang tham chiếu, rủi ro đụng độ với `FROZEN_SCOPE` và cách bọc `Feature Flag` + `Fallback`. CHƯA sửa code cho đến khi tôi duyệt."*
2. **Lệnh Thực Thi (Sau khi Dev duyệt):**
   > *"Đã duyệt kế hoạch kiểm toán. Thực thi duy nhất `BƯỚC X` theo đúng phạm vi đã thống nhất, tuân thủ tuyệt đối 4 Luật Chống Phá Hệ Thống. Xong bước nào bật đúng Feature Flag của bước đó để nghiệm thu `EXIT GATE` và `30s Smoke Test`."*

### 4.2. Bộ Kiểm Thử Khói 30 Giây Bắt Buộc (`Mandatory 30s Smoke Test`)

Mọi Bước đều **KHÔNG ĐƯỢC MERGE** nếu trượt bất kỳ dòng nào dưới đây:

* [ ] **S1 — Boot & Fallback:** Vào trận $0$ lỗi đỏ Console; đổi tên tạm `GameVisualConfig.json` game vẫn chạy bằng Fallback.
* [ ] **S2 — Raycast & Di chuyển:** Click chuột phải di chuyển mượt trên đường giữa, xuống sông và trong Bệ Đá Cổ; `F3` báo `RaycastHitValid: true`.
* [ ] **S3 — Chiến đấu & Hoạt ảnh:** Click Hình nộm hiện `Target Info`; đánh thường, Q1/Q2/Q3, E chạy mượt hoạt ảnh (không `T-pose`).
* [ ] **S4 — Phòng Tập:** $3$ tab `Tướng | Nộm/Lính | Trận` mở gọn, bấm `+1000 Vàng`, `+1 Cấp`, `Đặt Hình Nộm` hoạt động bình thường.
* [ ] **S5 — Minimap & Camera:** Kéo Minimap lia được Camera; giữ `Space` đưa Camera về tâm Yasuo.
* [ ] **S6 — Không Tụt Hiệu Năng:** Sau khi xong `BƯỚC 1`, `FPS` ở mọi bước sau luôn duy trì $\ge 60$.

---

## PHẦN 5: BẢNG NGHIỆM THU TRÌNH TỰ 6 BƯỚC (`ZERO-REGRESSION QA MATRIX V2.2`)

| Bước | Mã Hạng mục | Feature Flag | Bằng chứng Đo trên `F3/F4/F5` | Tiêu chuẩn Thoát (`PASS` mới đi tiếp) |
| :--- | :--- | :--- | :--- | :--- |
| **1** | **`[STEP-01 \| PERF-02]`** | `useStep1PerfOptimization` | `Renderer`, `CPU/Render/UI Ms`, `DrawCalls`, `FPS` | GPU phần cứng; `FPS >= 60`; `Frame <= 16.6ms`; `DrawCalls <= 150` + Pass `S1–S6` |
| **2** | **`[STEP-02 \| LOGIC-01]`** | `useStep2ExactFountainAndTurretCollision` | `LastRespawn`, `InFountain`, `F4 Turret Ring` | Hồi sinh đúng `(121, 11)`; không xuyên thân trụ; lính tràn vào đánh trụ đều + Pass `S1–S6` |
| **3** | **`[STEP-03 \| SCALE-02]`** | `useStep3ScaleAndTextPolish` | `ScreenH %`, `Cam Dist`, chữ `LÊN CẤP!`, FCT | `ScreenH` trong `[8.2%, 9.2%]`; chữ 1 lớp sắc nét; số sát thương tách rời + Pass `S1–S6` |
| **4** | **`[STEP-04 \| HUD-OVERHAUL]`** | `useStep4HextechHudOverhaul` | `F5 35% Overlay`, màu Thanh Nhịp/Vàng/Máu, Bảng `C` | Khớp overlay $\pm 2\text{px}$; Nhịp **trắng bạc**; Vàng **kim loại tối**; bảng `C` đủ $8$ icon + Pass `S1–S6` |
| **5** | **`[STEP-05 \| ENV-POLISH]`** | `useStep5MutedBrushAndShallowRiver` | Bụi cỏ rêu trầm, Sông cạn lộ sỏi, Cây/Đá/Trụ | Cỏ mềm trầm không xếp hàng; sông trong suốt mờ mép; cây mượt, hết đĩa đen chân trụ + Pass `S1–S6` |
| **6** | **`[STEP-06 \| COLOR-CUSTOM]`** | `useStep6WorldOnlyColorGrading` | $5$ thanh trượt `ESC`, so sánh HUD trước/sau kéo | World 3D đổi màu tức thì, **HUD giữ nguyên $100\%$**; lưu cấu hình tốt + Pass `S1–S6` |