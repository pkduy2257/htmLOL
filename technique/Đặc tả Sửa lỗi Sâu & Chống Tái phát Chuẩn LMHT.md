# ĐẶC TẢ KỸ THUẬT CHUYÊN SÂU & CHỐNG TÁI PHÁT CHUẨN LMHT (TỐI ƯU CHO DEV + AI AGENT — ZERO-BREAKAGE EDITION)

* **Mã tài liệu:** `LOL-AGENT-SPEC-V2.1-SAFE`
* **Ngày cập nhật:** `26/11/2026`
* **Phiên bản áp dụng:** Khắc phục toàn bộ lỗi tồn đọng từ `v0.4.2-alpha` $\rightarrow$ khóa nền tảng `v1.0 RC`
* **Đối tượng sử dụng:** Lập trình viên (Dev) phối hợp trực tiếp với **AI Coding Agents** (Cursor, Windsurf, Copilot, Claude Code...)
* **Mục tiêu cốt lõi:** Xóa bỏ hoàn toàn khoảng cách diễn giải bằng văn xuôi cảm tính và **triệt tiêu rủi ro AI Agent làm gãy cấu hình hệ thống hiện tại**. Mọi thay đổi đều được bọc trong **Feature Flags**, **Khóa Phạm Vi File (`Scope Lock`)**, **Kiểm Toán Trước Khi Sửa (`Audit Before Edit`)**, **Cơ Chế Fallback** và **Kiểm Thử Khói 30 Giây (`Smoke Test`)**.

---

## PHẦN 0: GIAO THỨC VẬN HÀNH & 5 LỚP KHÓA AN TOÀN BẮT BUỘC (`AGENT SAFETY DIRECTIVES`)

Mọi Dev và AI Coding Agent khi thực thi tài liệu này bắt buộc tuân thủ **2 tầng bảo vệ**: *4 Luật Chống Phá Hệ Thống* và *5 Lớp Khóa Kỹ Thuật*.

### 0.1. Bốn Luật Chống Phá Hệ Thống (`Non-Destructive Guardrails`)
1. **Non-Destructive First (Không phá hủy giao diện cũ):** Tuyệt đối **KHÔNG** xóa, đổi tên hoặc thay đổi chữ ký hàm của bất kỳ `public method`, `event`, `prefab node name` hay biến cấu hình nào đang tồn tại nếu chưa chạy tìm kiếm toàn dự án (`grep / Find References`) để xác minh $0$ nơi phụ thuộc.
2. **Additive Hierarchy Only (Mở rộng an toàn, không bẻ gãy đường dẫn cây):** Khi sửa Scale, gắn socket hoặc thêm shader, ưu tiên giữ nguyên đường dẫn `Transform` mà `Animator`, `Raycast` và `VFX` cũ đang trỏ tới. Nếu bắt buộc bọc thêm node trung gian (`Visual_Container`), phải cập nhật đồng bộ $100\%$ tham chiếu liên quan trong cùng một bước và có công tắc dự phòng.
3. **Config Fallback Mandatory (Khởi động an toàn 100%):** Mọi thông số đọc từ `GameVisualConfig.json` phải có bộ giá trị mặc định an toàn (`Default Fallback`) khớp với hệ thống hiện tại. Nếu tệp JSON bị thiếu, lỗi cú pháp hoặc thiếu key, game **tuyệt đối không crash** mà tự quay về giá trị mặc định kèm cảnh báo vàng trên Console.
4. **Hard Stop on Regression (Dừng khẩn cấp khi lỗi dây chuyền):** Nếu sau khi sửa một Ticket mà Console phát sinh lỗi mới (`NullReference`, `Shader Error`, `NaN`), mất Raycast click chuột di chuyển, hoặc nhân vật đứng hình `T-pose` $\rightarrow$ **DỪNG NGAY LẬP TỨC, rollback nhánh hiện tại và báo cáo nguyên nhân gốc**, tuyệt đối không viết code vá chằng chịt đè lên lỗi.

### 0.2. Năm Lớp Khóa Kỹ Thuật (`5-Layer Breakage Prevention`)
1. **Lớp 1 — Feature Flags (`Instant Kill-Switch`):** Mọi nâng cấp có nguy cơ ảnh hưởng đến Render, Vật lý hoặc Scale đều phải đặt sau một cờ `boolean` trong khối `"featureFlags"` của `GameVisualConfig.json`. Khi phát hiện sự cố, chỉ cần đổi cờ `true` $\rightarrow$ `false` để khôi phục hành vi cũ trong $1$ giây.
2. **Lớp 2 — Scope Lock (`ALLOWED_SCOPE` vs `FROZEN_SCOPE`):** Mỗi Ticket định nghĩa rõ vùng được phép sửa và vùng bị đóng băng. AI Agent bị cấm tuyệt đối "tiện tay dọn dẹp / refactor" các file thuộc `FROZEN_SCOPE` (Core Game Loop, Input Listener gốc, Save/Load Loader, Practice Tool Events đang chạy ổn).
3. **Lớp 3 — Quy tắc `Audit Before Edit` (Bắt buộc duyệt kế hoạch trước khi ghi file):** Trước khi sửa dòng code đầu tiên của bất kỳ Ticket nào, AI Agent phải chạy tìm kiếm tham chiếu và trả ra **Báo cáo Tiền Kiểm Toán** gồm 4 ý:
   * Danh sách file dự kiến sửa (đối chiếu khớp `ALLOWED_SCOPE`).
   * Danh sách các script/Animator/Raycast đang tham chiếu tới đối tượng sắp sửa.
   * Rủi ro đụng độ có thể xảy ra và phương án bảo toàn.
   * Chờ Dev xác nhận (`APPROVE`) rồi mới được thực thi ghi file.
4. **Lớp 4 — Adapter & Co-existence Pattern (Chuyển đổi không đứt gãy):** Khi thay thế hệ thống cũ (ví dụ: đọc cấu hình cũ $\rightarrow$ `GameVisualConfig.json`, hoặc `Rigidbody` $\rightarrow$ Vật lý 2.5D), giữ nguyên lớp tương thích (`Adapter`) song song với luồng mới cho đến khi vượt qua toàn bộ `EXIT GATE` và `Smoke Test`, tuyệt đối không xóa thẳng code cũ trong cùng một PR.
5. **Lớp 5 — Cách Ly Nhánh & Smoke Test 30 Giây (`1 Ticket = 1 Branch`):** Mỗi Ticket chạy trên $1$ nhánh Git riêng biệt (`fix/PERF-01`, `fix/GAMEPLAY-01`...). Chỉ được gộp nhánh sau khi vượt qua đồng thời cả **`EXIT GATE` của Ticket** lẫn **bộ `30s Smoke Test` cốt lõi** ở Phần 4.

### 0.3. Ràng buộc Chung về Dữ Liệu & Hiệu Năng
* **Single Source of Truth (`Zero Magic Numbers`):** Không hardcode các hệ số Scale, tọa độ hồi sinh, chiều sâu sông, số vạch máu rải rác trong code; đọc tập trung qua `GameConfigService` (nạp `GameVisualConfig.json` + Fallback).
* **Render Isolation:** Mọi xử lý `Post-Processing / Color Grading / Gamma / Contrast` chỉ chạy trên `Main World Camera`, tuyệt đối cách ly khỏi `UI Overlay Camera`.
* **No Fake Fixes (`Anti-Cheat Rule`):** Cấm giảm số lượng lính về `0`, hạ độ phân giải xuống dưới $720\text{p}$ hoặc ẩn đối tượng để gian lận chỉ số `FPS`.

---

## PHẦN 1: CẤU HÌNH NGUỒN DUY NHẤT KÈM FEATURE FLAGS (`GameVisualConfig.json`)

Nạp tệp cấu hình này thông qua một lớp `GameConfigService` theo mô hình **Merge + Fallback** (giữ nguyên toàn bộ thiết lập hiện tại của game nếu một trường JSON chưa có hoặc cờ `featureFlags` tương ứng đang đặt là `false`).

```json
{
  "version": "1.0.1-rc-safe-config",
  "featureFlags": {
    "enableF3F4DebugOverlay": true,
    "useHybridBlobShadows": false,
    "useStaticDynamicUiCanvasSplit": false,
    "useFountainSpawnOverride": false,
    "useSafeVisualContainerScale": false,
    "useShallowRiverShader": false,
    "useChunkyStylizedBrush": false,
    "useCameraStackColorGrading": false,
    "useStrictTurretTierPlates": false,
    "use25DPhysicsSimulation": false
  },
  "unitsConvention": {
    "unitsPerMeter": 100.0,
    "mapSizeUnits": 14800.0,
    "midLaneWidthUnits": 950.0
  },
  "performanceBudget": {
    "targetFpsMin": 60,
    "maxFrameTimeMs": 16.6,
    "maxDrawCalls": 150,
    "minionCastRealTimeShadows": false,
    "simulationTickRateHz": 30
  },
  "worldScaleAndCamera": {
    "yasuoVisualHeightUnits": 190.0,
    "yasuoVisualScaleMultiplier": 1.35,
    "yasuoScreenHeightRatioRange": [0.08, 0.09],
    "minionVisualHeightUnits": 115.0,
    "minionToChampionHeightRatio": 0.62,
    "turretTotalHeightUnits": 490.0,
    "turretBaseDiameterUnits": 200.0,
    "torchPedestalScaleMultiplier": 0.75,
    "midLaneStoneUvTilingMultiplier": 1.30,
    "healthbarHeadOffsetRatio": 0.18,
    "showIdleYellowFootRing": false,
    "cameraPitchDeg": 56.0,
    "cameraFovDeg": 42.0,
    "cameraGroundSpanXUnits": 2480.0,
    "cameraGroundSpanZUnits": 1400.0
  },
  "fountainAndDeath": {
    "blueFountainCenter": { "x": 400.0, "y": 0.0, "z": 400.0 },
    "redFountainCenter": { "x": 14400.0, "y": 0.0, "z": 14400.0 },
    "spawnSlotArcRadiusUnits": 140.0,
    "fountainAuraRadiusUnits": 850.0,
    "fountainHealPercentPerSec": 0.104,
    "fountainHealTickSec": 0.25,
    "clearTargetFrameOnDeath": true,
    "showFloatingRespawnTextAboveHud": false,
    "deathDesaturationAmount": 0.65
  },
  "shallowRiver": {
    "midLaneElevationY": 0.0,
    "riverShoreElevationY": -35.0,
    "riverCenterBedElevationY": -65.0,
    "waterPlaneElevationY": -42.0,
    "maxWaterDepthUnits": 23.0,
    "shorelineDepthFadeDistanceUnits": 45.0,
    "shallowColorHex": "#3A6E73",
    "deepCenterColorHex": "#225055",
    "shallowAlpha": 0.22,
    "centerMaxAlpha": 0.55,
    "causticsColorHex": "#7BD3D8",
    "causticsAlpha": 0.18,
    "normalRippleStrength": 0.18,
    "wetShorelineWidthUnits": 45.0,
    "wetShorelineAlbedoDarken": 0.28,
    "wetShorelineSmoothness": 0.50
  },
  "stylizedBrush": {
    "bladeWidthRangeUnits": [14.0, 22.0],
    "brushHeightRangeUnits": [95.0, 115.0],
    "clumpSpacingMaxUnits": 45.0,
    "baseColorHex": "#1B3322",
    "midColorHex": "#395E2C",
    "tipColorHex": "#729B41",
    "windCyclePeriodSec": 4.0,
    "windMaxDisplacementUnits": 5.0,
    "championBendRadiusUnits": 80.0,
    "stealthedChampionAlpha": 0.55
  },
  "colorGradingAndCustomSettings": {
    "defaultShadowFloorHex": "#1D2D44",
    "defaultDirectionalLightHex": "#FFF3DC",
    "defaultDirectionalIntensity": 1.15,
    "grassDesaturationPercent": 12.0,
    "uiCameraExcludedFromPostProcessing": true,
    "customDefaults": {
      "colorLevel": 50,
      "gamma": 50,
      "brightness": 50,
      "contrast": 50,
      "colorblindMode": false
    }
  },
  "turretAndUiRules": {
    "turretTiersWithPlates": ["Tier1_Outer"],
    "turretPlatesExpireMinute": 14,
    "turretPlateCount": 5,
    "turretRangeInteriorAlpha": 0.0,
    "turretRangeBorderWidthUnits": 5.0,
    "turretRangeInnerFadeWidthUnits": 40.0,
    "healthTickStepHp": 100,
    "healthMajorTickStepHp": 1000,
    "hitFlashDurationSec": 0.07,
    "hitFlashAdditiveBase": 0.25,
    "hitFlashAdditiveRim": 0.35
  },
  "physics25D": {
    "spatialHashCellSizeUnits": 200.0,
    "navGridCellSizeUnits": 50.0,
    "wallSnapThresholdRatio": 0.50,
    "radii": {
      "champion": { "gameplay": 65.0, "pathing": 35.0, "selection": 78.0 },
      "minion": { "gameplay": 48.0, "pathing": 32.0, "selection": 58.0 },
      "siegeMinion": { "gameplay": 65.0, "pathing": 40.0, "selection": 76.0 },
      "turret": { "gameplay": 88.4, "pathing": 88.4, "selection": 105.0 }
    }
  }
}
```

> **Quy tắc bật Flag từng bước:** Bắt đầu với tất cả cờ tính năng là `false` (trừ `enableF3F4DebugOverlay: true`). Khi hoàn thành và kiểm thử Ticket nào, chỉ bật duy nhất cờ của Ticket đó sang `true`. Nếu gặp lỗi bất thường, gạt về `false` để kiểm chứng ngay nguyên nhân.

---

## PHẦN 2: HỆ THỐNG CHẨN ĐOÁN TRỰC QUAN TRONG GAME (`F3 / F4 TELEMETRY HARNESS`)

Bắt buộc triển khai công cụ quan sát này **đầu tiên** (chỉ đọc dữ liệu — *Read-Only*, tuyệt đối không can thiệp vào vòng lặp gameplay hay chỉnh sửa trạng thái nhân vật):

* **Phím `F3` — Bảng Telemetry Hiệu năng & Trạng thái Sống (Góc trên-trái, thuộc lớp UI trên cùng):**
  * **Hiệu năng:** `FPS`, `Frame Time (ms)`, `CPU ms`, `GPU ms`, `Draw Calls`, `Active Shadow Casters` (đổi chữ đỏ nếu `FPS < 60` hoặc `Shadow Casters > 5`).
  * **Scale & Camera:** `Yasuo World Scale`, `Screen Height %` (tự tính tỷ lệ chiếu bounding box lên viewport $16:9$ — xanh lá khi nằm trong $[8.0\%, 9.0\%]$), `Camera Pitch / FOV / Distance / GroundSpan (X, Z)`.
  * **Hồi sinh & Vùng:** `Pos (X, Y, Z)`, `InFountainZone (bool)`, `LastRespawnCoord`, `RaycastHitValid (bool)` (xác nhận tia chuột click mặt đất luôn hoạt động).
  * **Toàn vẹn UI & Cờ:** `ChampLevel`, `SumSkillPips` (báo đỏ ngay nếu `SumSkillPips > ChampLevel`), `StaticCanvasRebuilds`, `DynamicCanvasRebuilds`, danh sách `Active Feature Flags`.
* **Phím `F4` — Lớp Vẽ Hình học Không gian (`World Gizmos`):**
  * Vẽ $3$ vòng tròn đồng tâm trên mặt phẳng `(X, Z)` quanh tướng và lính: Xanh lá (`GameplayRadius`), Vàng (`PathingRadius`), Xanh dương (`SelectionRadius`).
  * Vẽ vòng tròn vùng `FountainAuraZone` ($R = 850\text{ Units}$) và $5$ chấm `SpawnSlot` trên Bệ Đá Cổ.
  * Vẽ đường cắt mặt nước (`WaterPlane_Y = -42`) so với đường giữa (`Y = 0`) và đa giác `VisionBrushPolygon` của bụi cỏ.

---

## PHẦN 3: DANH SÁCH TICKET NGUYÊN TỬ CHUYÊN SÂU (CÓ KHÓA AN TOÀN & SCOPE CONTRACT)

### TICKET `[PERF-01]` — CẤP CỨU HIỆU NĂNG TỪ `3 FPS` LÊN `60+ FPS`
* **Mức ưu tiên:** `P0 (BLOCKER — Bắt buộc PASS trước mọi Ticket khác)`
* **Feature Flags điều khiển:** `useHybridBlobShadows`, `useStaticDynamicUiCanvasSplit`
* **Phụ trách:** Graphics / Engine Optimization Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit (Bắt buộc kiểm tra trước):**
  * Chạy Profiler ghi nhận chính xác `CPU ms` vs `GPU ms` trong $5$ giây đứng yên và $5$ giây giao tranh lính để khoanh đúng điểm nghẽn (không đoán mò).
  * Liệt kê toàn bộ script đang truy vấn `Canvas` hoặc `UI element` theo đường dẫn cha-con (`parent/child`) trước khi tách sang `StaticHUDCanvas` và `DynamicHUDCanvas` để tránh gãy reference UI.
* **`ALLOWED_SCOPE`:** Cấu hình đèn/shadow của môi trường & lính, prefab `BlobShadowQuad`, cấu trúc phân lớp UI Canvas, `ObjectPool` cho lính/đạn/FCT, vật liệu `GPU Instancing`, tối ưu tần suất vẽ Minimap.
* **`FROZEN_SCOPE` (Cấm sửa):** Công thức sát thương, logic kỹ năng Yasuo, bảng nút Phòng Tập, Input chuột/phím, hệ thống lưu cài đặt.
* **Rollback Strategy:** Gạt `useHybridBlobShadows = false` và `useStaticDynamicUiCanvasSplit = false` để quay về pipeline cũ ngay lập tức nếu UI bị sai thứ tự đè lớp.

#### 2. Phân tích Nguyên nhân Gốc (Deep Root-Cause Analysis)
Khung hình kẹt ở `FPS: 3` (`Frame Time: 1193–1775 ms`) kể cả khi ít lính đến từ tổ hợp $4$ nguyên nhân: (1) Bùng nổ `Real-time Shadow Map Passes` trên toàn bộ lính/cây/trụ/đá; (2) Vẽ lại toàn bộ Canvas HUD trên CPU mỗi khung hình (`Canvas Rebuild Thrashing`); (3) Các hàm cấp phát `Mesh/Material/Texture` hoặc vòng lặp $O(N^2)$ / Camera phụ Minimap độ phân giải cao chạy mỗi frame; (4) Không bật `GPU Instancing`.

#### 3. Hợp đồng Kỹ thuật & Triển khai
1. **Diệt điểm nghẽn CPU/Allocation:** Loại bỏ toàn bộ lệnh khởi tạo tài nguyên (`new Mesh / new Material / drawImage`) và `FindObjects` bên trong vòng lặp `Update()`.
2. **Hệ thống Đổ bóng Lai (`Hybrid Shadows`):**
   * Nướng bóng tĩnh của cây, tường đá, trụ vào `Baked Lightmap`.
   * Đặt `castShadows = false` trên $100\%$ mô hình Lính, Quái, Mắt và Trụ; gắn $1$ `BlobShadowQuad` ($2$ tam giác, `GPU Instanced`, đặt tại $Y = \text{TerrainY} + 2\text{ Units}$) dưới chân từng đơn vị.
   * Giữ bóng đổ động phạm vi hẹp quanh Camera (bản đồ bóng $1024 \times 1024$) chỉ cho Tướng.
3. **Phân tách Cứng UI Canvas (`Event-Driven UI`):**
   * `StaticHUDCanvas`: Khung Hextech, ảnh đại diện, nền túi đồ, nền minimap — `RebuildCount = 0` trong trận.
   * `DynamicHUDCanvas`: Thanh máu, thanh Nhịp, số vàng, đồng hồ hồi chiêu — chỉ cập nhật khi sự kiện `OnValueChanged` kích hoạt (cập nhật text thời gian theo từng giây nguyên `floor(sec)`, không tạo chuỗi mới mỗi frame).
   * Minimap: Dùng ảnh nền 2D tĩnh + vẽ icon 2D + mặt nạ Sương mù $128 \times 128$ cập nhật ở $10\text{Hz}$ (không dùng Camera 3D phụ render lại thế giới mỗi frame).
4. **GPU Instancing & Object Pooling:** Bật `GPU Instancing` cho vật liệu Lính/Bụi cỏ/Đạn; tiền cấp phát `Object Pool` cho lính, đạn, VFX, số sát thương nổi.

#### 4. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [PERF-01]`)
* **DO NOT:** Không xóa bớt lính, không hạ độ phân giải dưới $720\text{p}$, không tắt bóng dưới chân tướng.
* [ ] Bật `F3` khi có $\ge 14$ con lính giao tranh dưới trụ đang bắn: `FPS >= 60`, `Frame Time <= 16.6 ms`.
* [ ] `Active Real-time Shadow Casters <= 2`; `Total Draw Calls <= 150`; `StaticCanvasRebuilds == 0` sau $5$ giây vào trận.
* [ ] Vượt qua $100\%$ **`30s Smoke Test`** (Phần 4).

---

### TICKET `[GAMEPLAY-01]` — HỒI SINH BỆ ĐÁ CỔ (`FOUNTAIN`) & DỌN SẠCH TRẠNG THÁI TỬ VONG
* **Mức ưu tiên:** `P0`
* **Feature Flag điều khiển:** `useFountainSpawnOverride`
* **Phụ trách:** Gameplay & UI Logic Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit:**
  * Tìm toàn bộ nơi gọi `Respawn()`, `Teleport()`, `RecallComplete()` và nơi đang đọc tọa độ `SpawnPoint` (kiểm tra xem hệ thống sinh lính hay camera mở đầu có dùng chung biến `SpawnPoint` của tướng không — nếu dùng chung **bắt buộc tách thành biến riêng `ChampionFountainSpawn`**, không sửa đè `MinionSpawnPoint`).
  * Kiểm tra sự kiện `OnDeath` xem hệ thống Phòng Tập (`Đặt lại trận đấu`, `Tự hồi máu`) có lắng nghe không để tránh xung đột.
* **`ALLOWED_SCOPE`:** `FountainSpawnSystem`, `FountainAuraZone`, hàm xử lý `OnChampionDeath / OnChampionRevive`, UI tử vong trên Portrait/HUD, lệnh gọi `ClearTarget()`.
* **`FROZEN_SCOPE` (Cấm sửa):** Tọa độ sinh lính (`MinionSpawner`), logic đánh thường/kỹ năng, bảng nút Phòng Tập, Shader môi trường.
* **Rollback Strategy:** Đặt `useFountainSpawnOverride = false` để hoàn nguyên tọa độ hồi sinh cũ nếu phát hiện kẹt tướng vào tường Bệ Đá Cổ.

#### 2. Phân tích Nguyên nhân Gốc
Yasuo hiện hồi sinh giữa sân Nhà Chính vì đang dùng nhầm tọa độ tâm Nhà Chính (`NexusPos`) thay vì Bệ Đá Cổ phía sau Nhà Chính; hàm `OnChampionDeath` chưa giải phóng chỉ số hồi máu (`+2.0`), chưa reset màu thanh `Nhịp`, chưa đóng `Target Info Frame` và vẫn render chuỗi chữ vàng tự chế phía trên thanh bùa lợi.

#### 3. Hợp đồng Kỹ thuật & Triển khai
1. **Tọa độ Bệ Đá Cổ Độc lập (`FountainSpawnSystem`):**
   * Đọc `blueFountainCenter (400, 0, 400)` và `redFountainCenter (14400, 0, 14400)` từ `GameVisualConfig.json` (tọa độ chính giữa vòng bậc thềm đá sau Nhà Chính).
   * Sinh $5$ điểm `SpawnSlot[i]` ($i \in \{0..4\}$) trên cung tròn bán kính $R = 140\text{ Units}$:
     $$\vec{P}_{\text{slot}, i} = \vec{P}_{\text{center}} + R \cdot \left(\cos\theta_i, 0, \sin\theta_i\right)$$
   * Hợp nhất $3$ sự kiện (`MatchStart`, `RecallComplete`, `RespawnTimerZero`) gọi vào `TeleportChampionToFountain(champ)`: đặt vị trí `SpawnSlot`, xóa `MoveQueue`, xóa vận tốc lướt, hồi đầy `HP`/`Flow`, trượt Camera về tâm Bệ Đá Cổ nếu đang bật khóa Camera.
2. **Vùng Hào quang Bệ Đá Cổ (`FountainAuraZone`):** Trong bán kính $850\text{ Units}$ tính theo 2D `(X, Z)`, hồi $2.6\%$ `MaxHP` mỗi $0.25\text{s}$ ($10.4\%/\text{s}$), mở cờ `CanAccessShop = true`; bước ra ngoài lập tức đặt `CanAccessShop = false` và xóa `ShopUndoStack`.
3. **Dọn sạch UI khi Tử vong (`OnChampionDeath`):**
   * Xóa hoàn toàn nhãn chữ vàng `Hồi sinh sau X giây` phía trên thanh bùa lợi.
   * Ảnh đại diện HUD chuyển trắng-đen, chỉ hiện số giây đếm ngược màu đỏ `#FF3B30` căn giữa tâm ảnh đại diện; màn hình 3D áp bộ lọc `Death Desaturation` $65\%$ trên `World Camera`.
   * Thanh máu HUD hiện `0 / MaxHP`, **ẩn chuỗi `+2.0`**, thanh Nhịp chuyển xám tối `#3A3F47`; gọi `TargetSelectionManager.ClearTarget()` đóng khung `Hình Nộm Tập Luyện`; làm tối các ô `Q, W, E, R, D, F`.

#### 4. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [GAMEPLAY-01]`)
* **DO NOT:** Không sửa tọa độ `MinionSpawner`; không ước lượng Bệ Đá Cổ bằng `NexusPos + offset` thủ công.
* [ ] Bật `F4`: thấy rõ vòng tròn `FountainAuraZone` ($R = 850$) và $5$ chấm `SpawnSlot` nằm gọn sau Nhà Chính góc dưới-trái.
* [ ] Yasuo chết dưới trụ địch: khung `Hình Nộm` tự tắt, `+2.0` biến mất, không có chữ vàng trên HUD; khi sống lại hoặc Biến Về, Yasuo nằm đúng tâm Bệ Đá Cổ sau Nhà Chính và `F3` báo `InFountainZone: true`.
* [ ] Đợt lính vẫn sinh và đi đường giữa bình thường; vượt qua **`30s Smoke Test`**.

---

### TICKET `[SCALE-01]` — KHÓA CỨNG TỶ LỆ 3D (`WORLD SCALE`), CAMERA & ĐỘ CAO THANH MÁU
* **Mức ưu tiên:** `P0`
* **Feature Flag điều khiển:** `useSafeVisualContainerScale`
* **Phụ trách:** Gameplay / 3D Technical Artist Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit (Điểm nguy hiểm cao — Bắt buộc kiểm tra kỹ):**
  * Quét toàn bộ mã nguồn tìm các lệnh tra cứu đường dẫn con của Yasuo và Lính (`FindChild`, `getObjectByName`, `GetComponentInChildren`), vị trí gắn `Animator`, vị trí gắn kiếm/VFX và điểm neo thanh máu.
  * Kiểm tra xem `Animation Clip` có chứa track ghi đè `scale` lên root mesh hay không. Nếu không cần chèn node mới (ví dụ đã có sẵn container riêng cho visual), ưu tiên gán scale vào node đó; nếu chèn mới `Visual_Container`, phải cập nhật đồng bộ $100\%$ đường dẫn tham chiếu để **không làm gãy Animation (`T-pose`) hay mất Raycast chọn mục tiêu**.
* **`ALLOWED_SCOPE`:** Prefab cấu trúc hiển thị của Tướng/Lính/Trụ/Đuốc, `UV Tiling` vật liệu đường giữa, điểm neo `Overhead_UI_Socket`, tham số `CameraDistance / Pitch / FOV`, tắt vòng vàng chân Yasuo.
* **`FROZEN_SCOPE` (Cấm sửa):** Bán kính va chạm logic (`GameplayRadius`, `PathingRadius`), tốc độ di chuyển/tầm đánh logic, cơ chế điều khiển Camera cuộn cạnh màn hình.
* **Rollback Strategy:** Đặt `useSafeVisualContainerScale = false` để giữ scale gốc `1.0` nếu phát hiện lệch vị trí VFX kiếm hoặc lỗi Animator.

#### 2. Phân tích Nguyên nhân Gốc
Scale Yasuo bị lặp lỗi do: (1) `Animator` ghi đè `localScale` về `(1, 1, 1)` ở khung hình đầu tiên; (2) `UV Tiling` đá lát đường quá to + khoảng cách Camera xa làm tướng bị chìm; (3) Y-Offset thanh máu đang hardcode hằng số thế giới cố định quá cao.

#### 3. Hợp đồng Kỹ thuật & Triển khai
1. **Cấu trúc Phân cấp Chống Ghi đè (Tương thích ngược):**
   ```text
   Unit_Root                [Transform Scale = (1, 1, 1) — Giữ nguyên Logic, Physics, Raycast Collider]
    ├── Visual_Container    [Chỉ áp dụng Scale từ GameVisualConfig.json — KHÔNG GẮN ANIMATOR]
    │    └── Mesh_Rig       [Chứa Animator, SkinnedMeshRenderer & VFX gắn xương]
    └── Overhead_UI_Socket  [Y = VisualHeightUnits * 1.18 — Gắn Thanh Máu World-Space]
   ```
   Thêm `PostSpawnAssert`: Sau $0.2\text{s}$ vào trận, nếu `Visual_Container.lossyScale.y` lệch quá $0.01$ so với config, log cảnh báo đỏ trên `F3`.
2. **Hiệu chuẩn Đồng bộ Tỷ lệ:**
   * **Yasuo:** `yasuoVisualScaleMultiplier = 1.35` (tinh chỉnh trong $[1.30, 1.40]$ để chiều cao trên màn hình $16:9$ đạt đúng $8.0\% - 9.0\%$ chiều cao viewport).
   * **Lính:** Chiều cao tổng $110 - 120\text{ Units}$ ($\approx 60\% - 65\%$ chiều cao Yasuo — đỉnh mũ lính chạm ngang ngực Yasuo).
   * **Trụ & Bệ trụ:** Đường kính bệ tiếp đất $200\text{ Units}$ ($20\% - 25\%$ lòng đường $950\text{ Units}$); chiều cao trụ $470 - 510\text{ Units}$ ($\approx 2.5\times - 2.7\times$ Yasuo).
   * **Đá lát đường & Chậu đuốc:** `UV Tiling` đá tăng lên $1.30\times$; chậu đuốc thu về $0.75\times$.
   * **Camera:** `Pitch` $= 56^\circ$, `FOV` $= 42^\circ$, `CameraDistance` sao cho mặt đất hiển thị rộng $2400 - 2550\text{ Units}$ (thấy trọn khoảng giữa hai bụi cỏ sông đường giữa).
3. **Neo Thanh Máu & Xóa Vòng Vàng Thừa:**
   * $Y_{\text{socket}} = H_{\text{visual\_model}} \times 1.18$ (khoảng hở từ đỉnh tóc đến thanh máu chỉ $15\% - 20\%$ chiều cao tướng).
   * Tắt vòng tròn vàng dày dưới chân Yasuo ở trạng thái bình thường (`showIdleYellowFootRing = false`).

#### 4. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [SCALE-01]`)
* **DO NOT:** Không phóng to `Unit_Root` (làm sai hitbox logic); không bóp `FOV` ngoài dải $[40^\circ, 45^\circ]$.
* [ ] `F3` báo `Yasuo Screen Height %` xanh lá trong $[8.0\%, 9.0\%]$ và `Yasuo World Scale` không bị reset sau khi chạy, đánh thường, tung Q/E.
* [ ] Đứng cạnh lính đánh xa: đỉnh đầu lính ngang ngực Yasuo; thanh máu sát đỉnh đầu; không còn vòng vàng dưới chân; hoạt ảnh chạy/chém + VFX kiếm hoạt động bình thường $100\%$.
* [ ] Vượt qua **`30s Smoke Test`**.

---

### TICKET `[ENV-01]` — SÔNG CẠN SUMMONER'S RIFT & CHUYỂN TIẾP CỬA SÔNG $3$ TẦNG CHIỀU SÂU
* **Mức ưu tiên:** `P1`
* **Feature Flag điều khiển:** `useShallowRiverShader`
* **Phụ trách:** Environment & Shader Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit:**
  * Kiểm tra xem `Main World Camera` đã bật `Depth Texture` chưa và chi phí GPU tăng bao nhiêu (đảm bảo không đẩy `Frame Time` vượt $16.6\text{ms}$).
  * Xác minh lớp `Layer / RaycastMask` của `WaterPlane`: bắt buộc đặt `WaterPlane` trên lớp **Ignore Raycast** để click chuột di chuyển xuyên thẳng xuống `Riverbed Ground Collider` (tránh lỗi click xuống sông không đi được hoặc lệch vị trí).
  * Kiểm tra hệ thống `Fog of War` hiện tại xem có chiếu đúng lên lưới đáy sông khi hạ cao độ `Riverbed_Y` xuống $-65\text{ Units}$ không.
* **`ALLOWED_SCOPE`:** Lưới mặt nước sông (`Constrained River Mesh`), địa hình vùng trũng đáy sông & dải bờ ẩm cửa sông, `ShallowWater.shader`, họa tiết `Caustics`.
* **`FROZEN_SCOPE` (Cấm sửa):** `NavGrid` đường đi hợp lệ trên sông (chỉ hạ độ cao hiển thị `Y`, không chặn bước đi của tướng qua sông), vị trí trụ, logic lính, HUD.
* **Rollback Strategy:** Đặt `useShallowRiverShader = false` để chuyển vật liệu mặt nước về fallback shader đơn giản nếu GPU máy yếu gặp lỗi đọc `Depth Buffer`.

#### 2. Phân tích Nguyên nhân Gốc
Mặt nước đặt quá cao và cắt xuyên vách đá góc dưới-phải; shader nước đục phẳng thiếu `Depth Fade`; vùng kết nối đường giữa–sông phẳng lì thiếu bậc dốc, dải đất ẩm và bóng chiều sâu.

#### 3. Hợp đồng Kỹ thuật & Shader Toán học
1. **Hạ Mực nước về Sông Cạn (`Elevation Profile`):**
   * `MidLane_Y = 0.0`, `RiverShore_Y = -35.0`, `RiverCenterBed_Y = -65.0`, `WaterPlane_Y = -42.0` (độ sâu thực tối đa $23.0\text{ Units}$ — ngang mắt cá chân Yasuo).
   * Lưới mặt nước cắt gọt ôm sát lòng kênh sông, **tuyệt đối không xuyên qua vách đá hay thảm cỏ hai bên**.
2. **Chuyển tiếp Cửa sông $3$ Tầng:**
   * *Tầng 1 (Gờ đá & Bậc chuyển cấp):* Phiến đá lát vỡ thoai thoải hạ từ $Y = 0 \rightarrow -35$ kèm `Baked Ambient Occlusion` dọc chân bậc.
   * *Tầng 2 (Dải bờ đất ẩm):* Dải `Splatmap` rộng $45\text{ Units}$ dọc mực nước ($Y \in [-30, -45]$), giảm sáng `Albedo` $28\%$ và `Smoothness = 0.50`.
   * *Tầng 3 (Đáy sông sỏi đá):* Họa tiết sỏi cuội, cát bùn sáng và rêu vẽ tay độ sáng trung tính.
3. **Shader Nước Cạn (`ShallowWater.shader`):**
   $$d_{\text{water}} = \text{LinearEyeDepth}(\text{SceneDepth}) - \text{LinearEyeDepth}(\text{FragmentDepth})$$
   $$\alpha_{\text{edge}} = \text{saturate}\left(\frac{d_{\text{water}}}{45.0}\right), \quad t = \text{saturate}\left(\frac{d_{\text{water}}}{23.0}\right)$$
   $$C_{\text{water}} = \text{lerp}(\text{\#3A6E73}, \text{\#225055}, t), \quad \alpha_{\text{final}} = \alpha_{\text{edge}} \times \text{lerp}(0.22, 0.55, t)$$
   * Chiếu `Caustics` (`#7BD3D8`, `Alpha = 0.18`) trôi chậm lên đáy sông; cộng $2$ lớp `Normal Map` sóng nhẹ (`Strength = 0.18`) cuộn ngược chiều nhau.

#### 4. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [ENV-01]`)
* **DO NOT:** Không trải $1$ tấm plane lớn xuyên qua tường đá; không để mặt nước chặn tia click chuột (`Ignore Raycast` bắt buộc).
* [ ] Mặt nước thấp hơn đường giữa rõ rệt, không cắt xuyên vách đá, mép bờ tan mượt vào dải đất ẩm.
* [ ] Nhìn xuyên rõ sỏi đá và `Caustics` dưới đáy sông; Yasuo click chuột lội qua sông mượt mà, nước ngập ngang mắt cá chân; `FPS >= 60`.

---

### TICKET `[ENV-02]` — LÀM MỊN & TÁI CẤU TRÚC BỤI CỎ (`HAND-PAINTED CHUNKY BRUSH`)
* **Mức ưu tiên:** `P1`
* **Feature Flag điều khiển:** `useChunkyStylizedBrush`
* **Phụ trách:** Environment & Shader Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit:**
  * Tìm và đối chiếu danh sách đa giác `VisionBrushPolygon` đang dùng cho logic ẩn tầm nhìn. Tuyệt đối **không xóa hay dịch chuyển vùng trigger/polygon tầm nhìn cũ**; chỉ thay thế phần lưới hiển thị 3D (`Visual Mesh`) và bổ sung `Brush Base Decal` bám khớp lên vùng hiện có.
  * Xác minh `GPU Instancing` hoạt động với mảng uniform `_ChampionPositions[10]` trên shader mới.
* **`ALLOWED_SCOPE`:** Mesh cụm cỏ bản rộng, `Brush Base Decal`, `StylizedBrush.shader`, truyền tọa độ tướng cho hiệu ứng rẽ cỏ.
* **`FROZEN_SCOPE` (Cấm sửa):** Logic ẩn/hiện tầm nhìn bụi cỏ, `Fog of War`, `NavGrid`.
* **Rollback Strategy:** Đặt `useChunkyStylizedBrush = false` để hiển thị lại prefab bụi cỏ cũ nếu phát hiện lỗi biên dịch shader.

#### 2. Phân tích Nguyên nhân Gốc
Bụi cỏ hiện tại dùng lá sợi mảnh `Alpha Cutout` mật độ thưa, chiều rộng lá nhỏ hơn $1-2\text{px}$ trên màn hình nên bị nhiễu răng cưa nhấp nháy (`Sub-pixel Shimmering`) và hở nền bên dưới.

#### 3. Hợp đồng Kỹ thuật & Triển khai
1. **Lưới Cụm Lá Bản Rộng (`Broad-Blade Opaque Clumps`):** Mỗi cụm gồm $5 - 7$ bản lá rộng $14 - 22\text{ Units}$, cao $95 - 115\text{ Units}$ (ngang thắt lưng–ngực Yasuo), tạo viền cong bằng lưới đặc (`Opaque Geometry`) hoặc bật `Mipmaps + Alpha-to-Coverage` để triệt tiêu gai răng cưa.
2. **Phủ Kín Đáy & Khớp Ranh giới:** Xếp cụm cỏ dày đặc với khoảng cách tâm $\le 45\text{ Units}$ (`GPU Instancing`) + trải `Brush Base Decal` màu `#1B3322` sát mặt đất trùng khớp $100\%$ đa giác tầm nhìn `F4`.
3. **Shader Vẽ Tay (`StylizedBrush.shader`):**
   * Chuyển sắc dọc theo `Vertex Color R` ($h \in [0, 1]$): `#1B3322` (gốc) $\rightarrow$ `#395E2C` (giữa) $\rightarrow$ `#729B41` (ngọn); tắt `Sharp Specular`, dùng `Half-Lambert`.
   * Gió chậm chu kỳ $4.0\text{s}$, biên độ tối đa $5.0\text{ Units}$; nghiêng lá ra xa khi tướng tiến vào bán kính $80\text{ Units}$.

#### 4. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [ENV-02]`)
* **DO NOT:** Không dùng cỏ sợi mảnh tả thực; không làm bụi cỏ cao quá $120\text{ Units}$ (lút đầu Yasuo).
* [ ] Bụi cỏ tạo khối tán vẽ tay dày dặn, mềm mượt, $0$ lỗ hở đáy, $0$ nhấp nháy răng cưa khi lia Camera nhanh.
* [ ] Khớp $100\%$ với đa giác `F4`; chỉ tốn $\le 2$ Draw Calls; `FPS >= 60`.

---

### TICKET `[RENDER-01]` — CHUẨN HÓA MÀU SẮC TỔNG THỂ & BẢNG CÀI ĐẶT MÀU CUSTOM GIỐNG LMHT
* **Mức ưu tiên:** `P1`
* **Feature Flag điều khiển:** `useCameraStackColorGrading`
* **Phụ trách:** Graphics & UI Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit (Điểm nguy hiểm cao — Camera & Raycast):**
  * Liệt kê toàn bộ nơi gọi `Camera.main`, `ScreenToWorldPoint`, `WorldToScreenPoint` (dùng cho di chuyển chuột, chỉ báo chiêu thức và định vị thanh máu World-Space).
  * Khi tách `UI Overlay Camera` khỏi `Main World Camera`, đảm bảo **`Main World Camera` vẫn giữ nguyên thẻ `MainCamera` và toàn bộ phép chiếu chuột/thanh máu tiếp tục gọi đúng Camera này**, tuyệt đối không để `UI Overlay Camera` chiếm quyền `Camera.main`.
  * Kiểm tra hệ thống lưu cài đặt (`UserSettings` / `LocalStorage`) hiện tại để thêm khóa mới theo dạng **Append-Only** (không xóa đè phím tắt hay cài đặt âm thanh cũ của người chơi).
* **`ALLOWED_SCOPE`:** `Hemisphere Ambient Light`, `Directional Light`, `Post-Processing Volume` trên World Camera, cấu hình `UI Overlay Camera`, bảng trượt $5$ thông số màu trong menu `ESC → Hình ảnh`, bộ đổi màu thanh máu `Colorblind Mode`.
* **`FROZEN_SCOPE` (Cấm sửa):** Logic click di chuyển/chọn mục tiêu, vị trí thanh máu World-Space, phím tắt kỹ năng.
* **Rollback Strategy:** Đặt `useCameraStackColorGrading = false` để tắt Post-Processing Volume và khôi phục luồng render 1 Camera cũ.

#### 2. Hợp đồng Kỹ thuật & Công thức Ánh xạ
1. **Bảng màu Mặc định (`Default Summoner's Rift`):**
   * `Hemisphere Ambient Light` (`Sky = #7FA8C9`, `Shadow = #233852`, `Ground = #2B3B2E`) giữ sàn bóng tối $\ge \text{\#1D2D44}$ (triệt tiêu $100\%$ mảng đen `#000000` trên tường đá, gốc cây, bệ trụ).
   * `Directional Light` `#FFF3DC` (`Intensity = 1.15`); hạ `Saturation` thảm cỏ $12\%$; `Smooth Shading` ($\ge 60^\circ$) cho cây/đá; `Fresnel Rim Light` (`#7CC8FF`, lũy thừa $3.5$) trên Shader tướng; `ACES Filmic Tone Mapping` nhẹ + `Selective Bloom` chỉ cho `Emissive > 1.0`.
2. **Cách ly Luồng Kết xuất:** `Main World Camera` chạy Post-Processing; `UI Overlay Camera` đặt `PostProcessing = OFF` để bảo toàn độ sắc nét tuyệt đối của HUD và Menu.
3. **Bảng Tùy chỉnh Màu Custom (`ESC → Hình ảnh → Mức độ màu` — Live Preview + Lưu `UserSettings.json`):**
   * **Mức độ màu** ($v \in [0, 100]$, mặc định `50`): $\text{SaturationAdjust} = (v - 50) \times 1.0\%$
   * **Gamma** ($v \in [0, 100]$, mặc định `50`): $\gamma = 1.0 + \frac{v - 50}{50.0} \times 0.45$
   * **Độ sáng** ($v \in [0, 100]$, mặc định `50`): $\text{PostExposureEV} = \frac{v - 50}{50.0} \times 0.85$
   * **Độ tương phản** ($v \in [0, 100]$, mặc định `50`): $\text{ContrastAdjust} = (v - 50) \times 0.6$
   * **Chế độ Mù màu** (`bool`, mặc định `false`): Đổi thanh máu bản thân sang `#E6C229`, đồng minh sang `#2F80ED`, địch giữ `#D92B2B`.

#### 3. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [RENDER-01]`)
* **DO NOT:** Không giả lập chỉnh màu bằng tấm phủ màu bán trong suốt đè lên màn hình; không làm lệch `ScreenToWorldPoint` của con trỏ chuột.
* [ ] Ở mốc `50/50/50/50`: $0$ điểm đen `#000000` trên tường đá/bệ trụ; cây/đá mượt; Yasuo nổi rõ nhờ đèn viền.
* [ ] Kéo cả $4$ thanh trượt và bật/tắt `Colorblind Mode`: thế giới 3D đổi màu tức thì, **HUD giữ nguyên độ sắc nét**, lưu lại được sau khi khởi động lại game; `F3` báo `RaycastHitValid: true`; `FPS >= 60`.

---

### TICKET `[UI-01]` — CHUẨN HÓA HUD HEXTECH, GIÁP TRỤ NHÀ CHÍNH, PHÒNG TẬP & DỌN VẬT THỂ LẠ
* **Mức ưu tiên:** `P1`
* **Feature Flag điều khiển:** `useStrictTurretTierPlates`
* **Phụ trách:** UI/UX & Gameplay Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit:**
  * Kiểm tra xem các nút chức năng trong bảng `PHÒNG TẬP` (`+1000 Vàng`, `+1 Cấp`, `Đặt Hình Nộm`, `Đặt lại trận đấu`...) đang gọi hàm trực tiếp nào để khi gom lại thành $3$ thẻ vẫn giữ nguyên $100\%$ sự kiện click (`OnClick Bindings`), tuyệt đối không làm chết nút.
  * Truy vết nguồn sinh ra **vòng tròn trắng lạ có 2 chấm sáng** giữa đường (`image_b8c2dc.jpg`) trước khi xóa để chắc chắn không xóa nhầm VFX kỹ năng hợp lệ.
  * Kiểm tra toàn bộ trụ trên bản đồ đã được gán đúng trường `TurretTier` chưa trước khi bật `useStrictTurretTierPlates`.
* **`ALLOWED_SCOPE`:** `TurretHealthbar` theo `TurretTier`, `AbilityBar` (`SkillPips` & mũi tên `R`), thẩm mỹ khung Hextech + `ExtendedStatsPanel`, bố cục $3$ thẻ bảng `PHÒNG TẬP`, `HitFlash` shader, vòng tầm trụ ruột trong suốt, chống chồng đè `Floating Combat Text`, xóa vòng tròn trắng lỗi.
* **`FROZEN_SCOPE` (Cấm sửa):** Logic cộng vàng/cấp/hình nộm bên trong các hàm thực thi của Phòng Tập, hệ thống hồi chiêu kỹ năng cốt lõi, tọa độ hồi sinh.
* **Rollback Strategy:** Đặt `useStrictTurretTierPlates = false` nếu cần so sánh thanh máu trụ; giữ commit tách riêng phần thẩm mỹ HUD để dễ revert cục bộ.

#### 2. Hợp đồng Kỹ thuật & Ràng buộc Nghiệp vụ
1. **Phân cấp Thanh Máu Trụ theo `TurretTier`:**
   $$\text{ShowPlates} = (\text{Tier} == \text{Tier1\_Outer}) \land (\text{GameTimeSec} < 840)$$
   * Chỉ duy nhất Trụ 1 trước phút `14:00` hiện $5$ phân đoạn giáp + icon Khiên; toàn bộ Trụ 2, Trụ Nhà Lính và **2 Trụ Nhà Chính** vẽ thanh máu trơn, $0$ vạch giáp, $0$ khiên.
2. **Khóa Bất biến Chấm Kỹ năng (`SkillPips`) & Mũi tên `R`:**
   * Xóa dữ liệu mẫu cứng (`Mock Data`); khóa assert:
     $$\sum_{k \in \{Q, W, E, R\}} \text{Rank}(k) \le \text{ChampionLevel}$$
   * Bật mũi tên vàng Hextech phía trên ô `R` khi `SkillPoints > 0` và đạt ngưỡng cấp $6 / 11 / 16$.
3. **Thẩm mỹ HUD Hextech & Bảng Chỉ số Mở rộng (`C`):**
   * Bảng `C` trượt ngang sang trái ngang hàng bảng chính, dùng nền `#091428` viền vàng đồng Hextech và **$8$ biểu tượng icon chuẩn $2 \times 4$** (ẩn nhãn hồi tài nguyên `-` cho Yasuo).
   * Khung HUD viền vàng đồng bo cong ôm tròn ảnh đại diện; ô cấp độ tròn không cắt mép; ô bùa lợi $24 \times 24\text{px}$ viền đen mảnh $1\text{px}$.
4. **Cấu trúc lại Bảng Phòng Tập (`3-Tab Drawer`):** Thay ô vuông xanh lỗi bằng nút `<<` / `>>`; gom $11$ nút thành $3$ thẻ (*Tướng*, *Trận đấu*, *Hình nộm & Lính*) giữ nguyên toàn bộ callback đang chạy.
5. **Dọn sạch Lỗi Chiến đấu:**
   * Xóa vòng tròn trắng 2D lỗi giữa đường.
   * `Hit Flash` dùng cộng sáng viền: $C_{\text{final}} = C_{\text{lit}} + \text{\#FFF6E0} \cdot (0.25 + 0.35 \cdot I_{\text{rim}})$ trong $0.07\text{s}$ (không trắng bệt).
   * Vòng tầm trụ ruột trong suốt $100\%$ (`InteriorAlpha = 0.0`), viền $5\text{ Units}$ + dải mờ trong $40\text{ Units}$.
   * Số sát thương nổi tách tọa độ ngang ngẫu nhiên $\pm 25\text{px}$.

#### 3. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [UI-01]`)
* **DO NOT:** Không đổi chữ ký hàm callback của bảng Phòng Tập; không giữ mock data chấm kỹ năng.
* [ ] Hai Trụ Nhà Chính hiện thanh máu trơn, $0$ vạch giáp, $0$ khiên.
* [ ] `F3` ở cấp $6$: `SumSkillPips <= 6`, có mũi tên nâng `R`; bảng `C` hiển thị $8$ icon Hextech; $100\%$ nút trong bảng Phòng Tập 3 thẻ bấm hoạt động bình thường; hết lỗi trắng bệt & vòng tròn trắng lạ.

---

### TICKET `[PHYSICS-01]` — HỆ THỐNG VẬT LÝ MOBA 2.5D & TẢN QUẠT ĐỘI HÌNH LÍNH
* **Mức ưu tiên:** `P1`
* **Feature Flag điều khiển:** `use25DPhysicsSimulation`
* **Phụ trách:** Gameplay Physics & AI Dev + AI Agent

#### 1. Khóa An Toàn & Kiểm Toán Trước Khi Sửa (`Safety Lock`)
* **Audit Before Edit (Điểm nguy hiểm rất cao — Tương tác & Raycast):**
  * Liệt kê $100\%$ hệ thống hiện đang phụ thuộc vào `Collider` 3D (ví dụ: click chuột chọn Hình nộm/Lính/Trụ, phát hiện trúng đòn Q/E, phát hiện đạn lính/trụ va chạm).
  * **Quy tắc chuyển đổi không đứt gãy:** Chỉ tắt `Rigidbody` (mô phỏng lực đẩy vật lý 3D) khi `use25DPhysicsSimulation = true`, **GIỮ NGUYÊN hoặc bọc Adapter cho `SelectionCollider`** (chỉ dùng cho Raycast chuột nếu chưa chuyển Raycast sang `SelectionRadius` 2D) để tuyệt đối không làm mất khả năng click đánh lính/trụ/hình nộm.
* **`ALLOWED_SCOPE`:** `SpatialHashGrid2D`, `UnitRadiiComponent` (`3-Radius`), `SoftSeparationSolver`, `MinionWaveSpawner` ($6$ con/$30\text{s}$), `MinionRadialSlotAssigner` (tản quạt quanh trụ), `SweptCollision2D` cho đạn trụ/Q3.
* **`FROZEN_SCOPE` (Cấm sửa):** Công thức sát thương, HUD, Shader môi trường, tọa độ Bệ Đá Cổ.
* **Rollback Strategy:** Đặt `use25DPhysicsSimulation = false` để kích hoạt lại luồng di chuyển/va chạm cũ nếu lính bị kẹt hoặc mất target.

#### 2. Hợp đồng Kỹ thuật & Toán học
1. **Tách biệt $100\%$ Mặt phẳng 2D `(X, Z)` khỏi Trục `Y`:** Tính tầm đánh từ mép tới mép trên `(X, Z)`:
   $$d_{\text{edge}}(A, B) = \sqrt{(X_A - X_B)^2 + (Z_A - Z_B)^2} - R_{\text{gameplay}, A} - R_{\text{gameplay}, B}$$
   Trục `Y` chỉ lấy từ độ cao mặt đất (bao gồm đáy sông $Y = -42$) và độ cao hất tung `Airborne`.
2. **Lưới Không gian (`Spatial Hash Grid`) & Đẩy Mềm:** Ô lưới $200 \times 200\text{ Units}$ (kiểm tra $9$ ô lân cận, độ phức tạp $O(N)$). Khi $d < R_{\text{path}, A} + R_{\text{path}, B}$, đẩy tách mềm theo trọng số bất động: $\text{Trụ} > \text{Tướng đứng đánh} > \text{Lính đứng đánh} > \text{Lính di chuyển}$.
3. **Đợt Lính Chuẩn & Tản Quạt Quanh Trụ:** Sinh $3$ cận chiến + $3$ đánh xa mỗi $30\text{s}$ (+$1$ xe pháo mỗi đợt thứ $3$). Chia góc $\theta_k$ trống quanh trụ (bán kính $175\text{ Units}$ cận chiến, $450\text{ Units}$ đánh xa) kết hợp né `RVO`.
4. **Va chạm Đạn đạo Liên tục (`Swept-Collision`) & Luật Tường $50\%$:** Kiểm tra giao cắt đoạn $\overline{P(t-\Delta t)P(t)}$ tại $30\text{Hz}$; lướt/Flash vào tường `NavGrid` ($50 \times 50\text{ Units}$) vượt $> 50\%$ độ dày thì đẩy qua bên kia.

#### 3. Ràng buộc `DO NOT` & Điều kiện Thoát (`EXIT GATE [PHYSICS-01]`)
* **DO NOT:** Không xóa `SelectionCollider` trước khi xác minh hệ thống click chuột hoạt động $100\%$ với `SelectionRadius`.
* [ ] Bật `F4`: $3$ vòng `Gameplay / Pathing / Selection` khớp quanh Yasuo, lính và trụ.
* [ ] $2$ đợt lính đẩy vào trụ địch tản hình quạt đều, đồng loạt tấn công, không xếp hàng dọc; click chuột chọn/đánh lính, trụ, hình nộm và tung Q/E trúng $100\%$; `FPS >= 60`.

---

## PHẦN 4: QUY TRÌNH THỰC THI AN TOÀN CHO DEV + AI AGENT & BỘ `30s SMOKE TEST`

### 4.1. Vòng Lặp Giao Việc 5 Bước Bắt Buộc (`Zero-Breakage Execution Loop`)
1. **Bước 1 — Tạo Nhánh Cô Lập (`1 Ticket = 1 Branch`):** Tạo nhánh Git mới từ `main` (ví dụ `git checkout -b fix/PERF-01`). Không bao giờ làm $2$ Ticket cùng lúc trên một nhánh.
2. **Bước 2 — Lệnh Tiền Kiểm Toán (`Audit Prompt` — CHƯA CHO SỬA CODE):**
   > *"Đọc `LoL_DeepFix_And_Regression_Prevention_Spec.md` (Phần 0 và Ticket `[MÃ_TICKET]`) cùng `GameVisualConfig.json`. Thực hiện duy nhất bước `Audit Before Edit`: tìm toàn bộ file và tham chiếu liên quan, kiểm tra rủi ro đụng độ với `FROZEN_SCOPE`, đề xuất danh sách file sẽ sửa và cách bọc `Feature Flag` + `Fallback`. CHƯA ghi sửa file nào cho đến khi tôi duyệt."*
3. **Bước 3 — Thực Thi Có Khóa (`Execute Prompt` — Sau khi Dev duyệt):**
   > *"Kế hoạch kiểm toán đã được duyệt. Thực thi duy nhất Ticket `[MÃ_TICKET]` theo đúng danh sách file đã thống nhất, tuân thủ tuyệt đối 4 Luật Chống Phá Hệ Thống và `DO NOT`. Sau khi xong, bật cờ Feature Flag của riêng Ticket này để kiểm thử."*
4. **Bước 4 — Chạy Kiểm Thử Kép (`EXIT GATE` + `30s Smoke Test`):** Kiểm tra từng checkbox của Ticket trên ảnh chụp bật `F3/F4`, sau đó chạy trọn bộ `30s Smoke Test` bên dưới.
5. **Bước 5 — Đóng Băng hoặc Rollback:** Nếu $100\%$ `PASS` $\rightarrow$ commit & merge (`fix([MÃ_TICKET]): verified exit gate + smoke test`). Nếu trượt bất kỳ mục nào của `Smoke Test` $\rightarrow$ tắt Feature Flag kiểm chứng, dừng lại sửa gốc hoặc rollback nhánh.

### 4.2. Bộ Kiểm Thử Khói 30 Giây Bắt Buộc Sau Mọi Ticket (`Mandatory 30s Smoke Test`)
Mọi Ticket dù nhỏ đến đâu đều **KHÔNG ĐƯỢC MERGE** nếu trượt dù chỉ $1$ dòng trong $6$ kiểm tra nhanh này:
* [ ] **S1 — Boot & Console Clean:** Vào trận không crash; Console có **$0$ lỗi đỏ (`Error / Uncaught Exception`)**; nếu cố tình đổi tên `GameVisualConfig.json` game vẫn khởi động được bằng Fallback.
* [ ] **S2 — Raycast & Di chuyển:** Nhấp chuột phải di chuyển Yasuo ở đường giữa, xuống sông và vào sân Nhà Chính hoạt động chính xác $100\%$, không lệch vị trí con trỏ.
* [ ] **S3 — Tấn công & Kỹ năng:** Click chuột trái vào Hình nộm hiện `Target Info Frame`; đánh thường, Q1/Q2/Q3 và E vào lính/Hình nộm gây sát thương và chạy hoạt ảnh bình thường (không `T-pose`).
* [ ] **S4 — Bảng Phòng Tập:** Mở bảng `PHÒNG TẬP`, bấm `+1000 Vàng`, `+1 Cấp`, `Đặt Hình Nộm` hoạt động bình thường không lỗi Console.
* [ ] **S5 — Minimap & Camera:** Kéo chuột trái trên Minimap lia được Camera; nhấn `Space` đưa Camera về tâm Yasuo.
* [ ] **S6 — Không Tụt Hiệu Năng:** Bật `F3`, `FPS` không thấp hơn mốc trước khi làm Ticket (và luôn $\ge 60$ sau khi xong `PERF-01`).

---

## PHẦN 5: BẢNG NGHIỆM THU TỔNG HỢP CHỐNG TÁI PHÁT (`ZERO-REGRESSION QA MATRIX`)

| Thứ tự | Mã Ticket | Feature Flag Bảo vệ | Chỉ số Bắt buộc đo trên `F3/F4` & Ảnh chụp | Tiêu chuẩn `PASS` (Cổng Thoát + Smoke Test) |
| :--- | :--- | :--- | :--- | :--- |
| **0** | **`[HARNESS]`** | `enableF3F4DebugOverlay` | Bảng `F3`, Gizmo `F4`, `GameConfigService` | Đọc `GameVisualConfig.json` có Fallback; bật/tắt `F3/F4` mượt, $0$ tác động gameplay |
| **1** | **`[PERF-01]`** | `useHybridBlobShadows`, `useStaticDynamicUiCanvasSplit` | `FPS`, `Frame Time`, `Draw Calls`, `Shadow Casters` | `FPS >= 60`, `Frame Time <= 16.6ms`, `Draw Calls <= 150`, `Shadow Casters <= 2` + Pass `S1–S6` |
| **2** | **`[GAMEPLAY-01]`** | `useFountainSpawnOverride` | `InFountainZone`, `LastRespawnCoord`, UI lúc chết | Sống lại & Biến Về đúng tâm **Bệ Đá Cổ sau Nhà Chính**; dọn sạch UI chết; lính sinh bình thường + Pass `S1–S6` |
| **3** | **`[SCALE-01]`** | `useSafeVisualContainerScale` | `Yasuo Screen Height %`, `Overhead_Socket Y` | Yasuo chiếm $8.0\% - 9.0\%$ chiều cao $16:9$ ($1.5\times$ lính); thanh máu sát đầu; không gãy Anim/VFX + Pass `S1–S6` |
| **4** | **`[ENV-01]`** | `useShallowRiverShader` | `WaterPlane_Y = -42`, `Depth Fade`, `RaycastHitValid` | Sông cạn thấp hơn đường giữa, không cắt vách đá, thấy sỏi & `Caustics`, lội sông không mất Raycast + Pass `S1–S6` |
| **5** | **`[ENV-02]`** | `useChunkyStylizedBrush` | `Brush Geometry`, `VisionBrushPolygon` (`F4`) | Cụm lá bản rộng vẽ tay dày đặc, $0$ lỗ hở đáy, $0$ nhiễu răng cưa, khớp vùng tầm nhìn + Pass `S1–S6` |
| **6** | **`[RENDER-01]`** | `useCameraStackColorGrading` | `Shadow Floor`, `ESC Sliders`, `RaycastHitValid` | $0$ mảng đen `#000000`; $5$ tùy chỉnh màu Custom chỉ ảnh hưởng 3D, **không đổi màu HUD**, giữ chuẩn `Camera.main` + Pass `S1–S6` |
| **7** | **`[UI-01]`** | `useStrictTurretTierPlates` | `SumSkillPips`, `TurretTier`, `Hit Flash` | Trụ Nhà Chính $0$ vạch giáp/khiên; `SumSkillPips <= ChampLevel` + mũi tên `R`; bảng `C` dùng $8$ icon Hextech; $100\%$ nút Phòng Tập sống + Pass `S1–S6` |
| **8** | **`[PHYSICS-01]`** | `use25DPhysicsSimulation` | `3-Radius Gizmos` (`F4`), `Minion Fan-Out` | Lính sinh $6$ con/$30\text{s}$ tản quạt đều quanh trụ; không mất Raycast chọn mục tiêu + Pass `S1–S6` |