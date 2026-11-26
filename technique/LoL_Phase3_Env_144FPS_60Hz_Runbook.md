# ĐẶC TẢ & CHỈ THỊ AGENT GIAI ĐOẠN 3: MÔI TRƯỜNG, KHÓA CỨNG 144 FPS COMBAT THỰC CHIẾN, SERVER 60 HZ & CHỊU TẢI 5VS5 ONLINE (`V3.0-SCALE-RUNBOOK`)

* **Mã tài liệu:** `LOL-PHASE3-AGENT-RUNBOOK-V3.0`
* **Ngày chốt:** `26/11/2026`
* **Điều kiện tiên quyết:** Chỉ kích hoạt tệp này **SAU KHI** `STEP-04` (`fix/step-04-hud` — Đại tu HUD Hextech) đã được nghiệm thu `FULL PASS` và merge sạch vào nhánh `main` (gắn tag `v0.3-hud-hextech`).
* **Linh hoạt thứ tự thực thi:** Mặc định đi theo chuỗi `STEP-05` $\rightarrow$ `STEP-06A` $\rightarrow$ `STEP-06B` $\rightarrow$ `STEP-07`. Nếu ưu tiên kiểm chứng hiệu năng thực chiến trước, có thể kích hoạt **`STEP-06A`** $\rightarrow$ **`STEP-06B`** $\rightarrow$ **`STEP-07` ngay sau `STEP-04`**, rồi quay lại chốt `STEP-05` sau cùng.
* **Mục tiêu cốt lõi của Giai đoạn 3 (`V3.0`):**
  1. **`STEP-05` (`ENV-POLISH`):** Tinh chỉnh sắc độ rêu trầm + độ cong cụm lá bụi cỏ ven sông trên-trái và làm mềm đường ranh giới cửa sông (giữ trần bụi cỏ $\le 20,000$ đỉnh, tuyệt đối không bật `DepthTexture`).
  2. **`STEP-06A` (`PERF-144FPS-COMBAT`):** Triển khai **8 đòn bẩy kiến trúc dựng hình, Skinning/Rig, PSO Warmup, VFX Overdraw Budgeter và UI Transform 0-GC** kèm **Khóa Bảo toàn Đồ họa (`Visual Fidelity Lock`)**, đạt trung bình $\ge 144\text{ FPS}$ trên màn hình $144\text{ Hz}+$ và giữ **sàn cứng `1% Low FPS`** $\ge 100\text{ FPS}$ (tuyệt đối không tụt dưới $60\text{ FPS}$) trong **Phòng Tập, Đấu Máy và Solo 1vs1**, đồng thời mở rộng sẵn nền tảng FCT `96` slots & VFX Budgeter cho combat đông người.
  3. **`STEP-06B` (`NET-60HZ-LOWLATENCY`):** Nâng nhịp mô phỏng & máy chủ `.NET 10` lên $60\text{ Hz}$ ($16.67\text{ ms/tick}$), tắt Nagle (`NoDelay = true`), áp dụng **Delta Binary Compression + Fog-of-War Visibility Culling** (`ArrayPool<byte>` 0-GC), **Input Coalescing + Server Input Buffer (`100–120 ms`)**, bộ đệm nội suy thích ứng $35\text{--}50\text{ ms}$ và **Local Instant Feedback (`< 7 ms`)**, kiểm chứng cả trên mạng giả lập có RTT/Jitter thật.
  4. **`STEP-07` (`SCALE-5V5-STRESS`):** Nâng cấp lưới va chạm/tìm mục tiêu trên `Moba.Simulation` sang **Spatial Hash Grid** (xóa $O(N^2)$ khi $> 40$ đơn vị), chạy bài kiểm tải thực chiến **Combat Tổng 5vs5** (`1` tab WebGL 3D + `9` Headless Node.js WebSocket Bots xả combo + `18–24` lính + Trụ) và **Multi-Match Server Stress** (`20–50` phòng chạy song song ở $60\text{ Hz}$) để định lượng chính xác trần CCU và đảm bảo giữ vững sàn hiệu năng cao khi đông người chơi.

---

## PHẦN 0: LUẬT CHỐNG CHẠY GỘP, KHÓA BẢO TOÀN ĐỒ HỌA & CHỐNG "144 FPS ẢO" (`[AGENT-BOOT]`)

> **CHỈ THỊ BẮT BUỘC — ĐỌC KỸ TRƯỚC KHI CHẠY BẤT KỲ LỆNH NÀO:**
>
> 1. **TUYỆT ĐỐI KHÔNG GỘP TASK:** Chỉ thực thi **duy nhất $1$ nhiệm vụ** (`STEP-05`, `STEP-06A`, `STEP-06B`, hoặc `STEP-07`) mà người dùng vừa chỉ định. Xong `PHASE A (AUDIT ONLY)` bắt buộc xuất báo cáo ra đúng tệp `artifacts/review/<TASK_ID>/audit_phase_a.md` rồi **DỪNG LẠI CHỜ `APPROVE`**.
> 2. **$1$ Task = $1$ Nhánh Git Độc Lập:** Tách nhánh mới từ `main` (`fix/step-05-env`, `perf/step-06a-144fps`, `net/step-06b-60hz`, `perf/step-07-scale5v5`). Không tự merge vào `main`, không chạy `git push`.
> 3. **KHÓA BẢO TOÀN CHẤT LƯỢNG ĐỒ HỌA (`VISUAL FIDELITY LOCK`):**
>    * **CẤM tối ưu kiểu cắt gọt làm xấu game:** Không giảm độ phân giải gốc của texture tướng/HUD/Minimap, không tắt bóng đổ trên máy đủ tải, không làm mất hình dáng hay chỉ báo đọc chiêu định hướng của kỹ năng.
>    * **Giữ nguyên $100\%$ chất lượng thị giác của Tướng:** Tướng (`Yasuo`, `Lee Sin`, `Zed`) giữ $4$ bones cho khớp chính & cập nhật hoạt ảnh mượt ở $144+\text{ Hz}$; chỉ tinh giản xương vi mô vô hình ở khoảng cách camera $22.5\text{ m}$ (xương ngón tay/xương mặt) và gộp submesh về $1$ Material/Tướng để giảm tải CPU Skinning mà không thay đổi hình ảnh nhìn thấy.
>    * Bộ điều tốc `Auto-144 Governor` mặc định giữ cứng **`renderScale = 1.00`** và bóng **`1024`** khi GPU đủ tải; chỉ hạ bậc êm tối đa về sàn **`0.80`** (chế độ Cân Bằng mặc định) khi GPU yếu thiếu băng thông trong combat dày, và **toàn bộ HUD Hextech, chữ, thanh máu, Minimap bắt buộc giữ độ nét $100\%$ ở mọi bậc**.
> 4. **LUẬT CHỐNG "144 FPS ẢO" & ĐO ĐÚNG PHẦN CỨNG ONLINE:**
>    * **CẤM** chỉ đo FPS khi đứng yên ở Bệ Đá Cổ hoặc đánh Hình Nộm Tập Luyện một mình.
>    * Khi kiểm thử đa người chơi trên $1$ máy dev (`Solo 1vs1` ở `STEP-06A/6B` và `5vs5` ở `STEP-07`), **CHỈ mở duy nhất $1$ tab WebGL 3D đầy đủ** làm Client 1 để không chia đôi GPU; toàn bộ các tướng còn lại (`1` đối thủ cho 1vs1 hoặc `9` tướng cho 5vs5) bắt buộc chạy bằng **Headless Node.js WebSocket Bots** nối thật vào `Moba.Server`, gửi lệnh di chuyển lạng lách và xả combo liên tục ($5\text{--}8$ lệnh/giây mỗi bot).
>    * Bắt buộc chạy Playwright ở chế độ **mở khóa VSync (`--disable-gpu-vsync --disable-frame-rate-limit`)** kết hợp đo GPU Timer bằng `EXT_disjoint_timer_query_webgl2` để đo đúng `Avg FPS`, `P95 FrameTime`, `1% Low FPS` và `0.1% Low FPS`.
> 5. **Bảo Toàn Thành Quả Các Giai Đoạn Trước:** Không làm gãy logic `STEP-02` (Hồi sinh Bệ Đá Cổ, chống xuyên Trụ, AI Lính), tỷ lệ `STEP-03` (`ScreenH` $\in [8.2\%, 9.2\%]$, `LÊN CẤP!` $1$ lớp, FCT 0-GC) và giao diện HUD Hextech `STEP-04`.
> 6. **Gói Bàn Giao Kiểm Duyệt (`Review Evidence Packet`):** Kết thúc `PHASE B`, tắt sạch server bằng `scripts/dev.ps1 down` (xác nhận cổng `5080`/`8080` trống) và xuất đầy đủ `report.md` (có nguyên văn `git status --short` & `git diff --stat main`), `telemetry.json`, `console.log` cùng các ảnh chụp `1920x1080` vào `artifacts/review/<TASK_ID>/`.

---

## PHẦN 1: `STEP-05` (`ENV-POLISH`) — TINH CHỈNH BỤI CỎ VEN SÔNG & MÉP CỬA SÔNG

### 1.1. Thực trạng & Yêu cầu Kỹ thuật

1. **Bụi cỏ ven sông trên-trái (`RiftEcology3D.cs` / shader bụi cỏ):**
   * *Thực trạng:* Cụm bụi cỏ ven sông góc trên-trái vẫn hơi sáng sắc xanh neon và dáng lá còn thẳng/cứng so với tông vẽ tay Summoner's Rift.
   * *Yêu cầu:* Hạ sắc độ sang tông **xanh rêu trầm** hòa với mặt cỏ Map11 (chân lá tối tạo chiều sâu, ngọn lá sáng nhẹ), thêm độ uốn cong tự nhiên cho đầu cụm lá bằng vertex offset nhẹ (không tăng số lượng đỉnh vượt trần $20,000$ đỉnh đã khóa ở `WAVE 1C`).
2. **Đường ranh giới cửa sông góc trên-trái:**
   * *Thực trạng:* Vẫn còn vệt cắt khá gắt giữa mép nước sông cạn và bờ đất phía trên-trái (do `DepthTexture` đã tắt vĩnh viễn để giữ hiệu năng).
   * *Yêu cầu:* Làm mềm biên chuyển tiếp bằng **vertex alpha / khoảng cách hình học tới đường bờ (shoreline SDF / UV feathering)** ngay trong mesh nước sông hoặc shader nước không dùng `DepthTexture`, tạo viền mờ dần mượt mà mà chi phí GPU gần bằng $0$.

### 1.2. `[AGENT DIRECTIVE — STEP-05]`

* **Nhánh Git bắt buộc:** Tách `fix/step-05-env` từ `main`.
* **`ALLOWED_FILES`:** `RiftEcology3D.cs`, `MidLaneProps3D.cs` (chỉ phần nước sông / bụi cỏ nếu liên quan), shader bụi cỏ & nước sông tương ứng trong `client/MobaClient/Assets/Shaders/`, `GameVisualConfig.json`.
* **`FROZEN_FILES`:** `shared/Moba.Simulation/`, `shared/Moba.Protocol/`, `server/Moba.Server/`, URP Assets (`PC_RPAsset`, `Mobile_RPAsset`, `PC_Renderer` — **TUYỆT ĐỐI KHÔNG BẬT `m_RequireDepthTexture`**), `Minimap.cs`, HUD (`AbilityBar.cs`, `MatchHud.cs`, `Moba.uss`), `TestBridge.cs`.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Đọc `RiftEcology3D.cs` và các shader bụi cỏ / sông cạn hiện tại; báo cáo chính xác số đỉnh hiện tại của bụi cỏ và cách nước sông đang hòa trộn bờ.
2. Đề xuất thông số màu rêu trầm (chân lá / ngọn lá), công thức cong lá và cách làm mềm mép cửa sông $0$-`DepthTexture`.
3. Xuất báo cáo vào **`artifacts/review/STEP-05-ENV/audit_phase_a.md`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Triển khai thay đổi trên nhánh `fix/step-05-env`.
2. Chạy `dotnet test Moba.sln -c Release`, `scripts/dev.ps1 unity-test`, build WebGL (`-Profile Dev`) và Playwright GPU (`1920x1080`).
3. Xuất gói bằng chứng vào **`artifacts/review/STEP-05-ENV/`**: `report.md`, `telemetry.json`, `console.log`, và $2$ ảnh `01_river_brush_before_after_f3.png`, `02_mid_combat_env_f3.png`.

* **`EXIT GATE [STEP-05]`:**
  * [ ] Bụi cỏ chuyển sang rêu trầm cong tự nhiên, tổng số đỉnh bụi cỏ $\le 20,000$; mép cửa sông góc trên-trái mềm mượt, không còn vệt cắt gắt.
  * [ ] `DepthTexture` vẫn `OFF`; `FPS` $\ge 60$ (hoặc giữ nguyên trần $144\text{ FPS}$ nếu chạy sau `STEP-06A`), `Render3D_Ms` $\le 2.5\text{ ms}$, `DrawCalls` không tăng; $0$ lỗi Console.

---

## PHẦN 2: `STEP-06A` (`PERF-144FPS-COMBAT`) — KIẾN TRÚC KHÓA CỨNG 144 FPS CHO PHÒNG TẬP, ĐẤU MÁY & SOLO 1VS1 (0% DOWNGRADE ĐỒ HỌA)

### 2.1. Triết lý & Ngân sách Khung hình

Ở mốc $144\text{ FPS}$, tổng ngân sách mỗi khung hình chỉ còn:
$$\Delta t_{\text{budget}} = \frac{1000\text{ ms}}{144} \approx 6.94\text{ ms}$$

Để đạt **hiệu năng thật** trên cả **Phòng Tập, Đấu Máy và Solo 1vs1** (đồng thời đặt nền móng chịu tải cho combat đông $3\text{vs}3 / 5\text{vs}5$ ở `STEP-07`) mà **không làm xấu game**, toàn bộ **8 đòn bẩy kiến trúc** sau phải được triển khai đồng bộ:

### 2.2. 8 Đòn Bẩy Kiến Trúc Thực Chiến Bắt Buộc Triển Khai

#### Đòn bẩy 1 — Gộp Texture Atlas Ngoại Tuyến & Gom Mesh Theo Vùng Cho Map11 (`DrawCalls < 70`)
* *Vấn đề gốc:* Map11 hiện tách thành $\approx 113$ material riêng lẻ, đẩy giao tranh lên $179\text{--}357\text{ DrawCalls}$. Ở $144\text{ FPS}$, trình duyệt phải bơm hơn $50,000$ lệnh vẽ WebGL 2/giây qua ANGLE.
* *Giải pháp bắt buộc ($0\%$ giảm độ nét):*
  * Viết công cụ ngoại tuyến trong `tools/` đóng gói các texture tĩnh của Map11 thành $4\text{--}8$ **Texture Atlas** ($2048 \times 2048$ hoặc $4096 \times 4096$, giữ nguyên mật độ điểm ảnh, padding $4\text{--}8\text{ px}$ chống chảy màu mipmap), remap UV từng sub-mesh và xuất lại gói `sr_full_map11.bytes` (kèm fallback an toàn).
  * Gom nhóm các mesh tĩnh dùng chung Atlas theo lưới không gian (Spatial Chunk $\approx 48\text{ m} \times 48\text{ m}$) để giữ nguyên hiệu quả Frustum Culling mà kéo tổng `DrawCalls` lúc giao tranh xuống $< 70$.

#### Đòn bẩy 2 — Triệt Tiêu `MaterialPropertyBlock` (MPB) Trên Lính & Đạo Cụ (`SetPassCalls < 25`)
* *Vấn đề gốc:* `LolModel.cs` và `ToonMaterials.cs` dùng `MaterialPropertyBlock` cho tint đội/hit-flash/outline khiến URP đẩy đơn vị ra khỏi SRP Batcher (`73–95 SetPassCalls`).
* *Giải pháp bắt buộc ($0\%$ giảm đồ họa):*
  * Xóa MPB động trên lính (`Minion`) và đạo cụ tĩnh; thay bằng bộ **Material tĩnh dùng chung (`SharedMaterial` cache)** (Lính Xanh thường / Hit-Flash, Lính Đỏ thường / Hit-Flash, Tướng thường / Hit-Flash) và đổi trực tiếp `renderer.sharedMaterial` khi trúng đòn.
  * Đảm bảo shader `MobaToonEnv` và shader nhân vật có đủ `CBUFFER_START(UnityPerMaterial)` chuẩn để ăn $100\%$ **SRP Batcher**, kéo `SetPassCalls` trong combat xuống $< 25$.

#### Đòn bẩy 3 — Tối Ưu CPU Skinning WASM Cho Lính & Chuẩn Hóa Rig/Submesh Tướng (1 DrawCall/Tướng)
* *Vấn đề gốc:* Trên WebAssembly đơn luồng ở $144\text{ Hz}$, tính xương (`SkinnedMeshRenderer`) cho $2\text{--}10$ tướng + $12\text{--}24$ lính là nút thắt CPU lớn nhất. Các file `leesin.fbx` ($32.58\text{ MB}$), `yasuo.fbx` ($30.25\text{ MB}$), `zed.fbx` ($19.00\text{ MB}$) cần được kiểm toán kỹ số submesh và xương hoạt động runtime.
* *Giải pháp bắt buộc (không làm thay đổi ngoại hình ở camera $22.5\text{ m}$):*
  * **Tướng (`Yasuo`, `Lee Sin`, `Zed`):** Giữ $100\%$ `SkinQuality.Bone4` cho khớp chính, hoạt ảnh đầy đủ $144+\text{ Hz}$ và $100\%$ độ phân giải texture; kiểm toán và tối ưu runtime/importer (Unity `Optimize Game Objects`, bỏ xương thừa ngón tay/khuôn mặt nếu không có track animation, gộp submesh dùng chung vật liệu để tiến tới **$\le 1\text{--}2$ DrawCall/tướng** và mục tiêu $\le 45$ xương hoạt động, $4,000\text{--}6,000$ tam giác).
  * **Lính (`Minion`):** Đặt `quality = SkinQuality.Bone2` (`TwoBones`) và `updateWhenOffscreen = false`; giữ bước cập nhật hoạt ảnh `Animator` của lính ở mức $60\text{ Hz}$ (mượt tuyệt đối ở camera $22.5\text{ m}$), đồng thời vẫn giữ nội suy vị trí & góc xoay `Transform` ở $144+\text{ Hz}$.

#### Đòn bẩy 4 — Xóa Đứng Hình Shader (`Off-screen 1-frame PSO Warmup`), Mở Rộng FCT Pool `96` Slots + Cộng Gộp Sát Thương & `NumberStringCache` 0-GC
* *Vấn đề gốc:* Trên WebGL 2 (ANGLE D3D11), lần đầu một tổ hợp shader + VFX xuất hiện sẽ khóa main thread $50\text{--}200\text{ ms}$ (đánh sập `0.1% Low FPS`). Ngoài ra, bể FCT `32` slots hiện tại dễ đầy khi nhiều tướng và lính gây sát thương đồng thời.
* *Giải pháp bắt buộc:*
  * **Off-screen 1-frame Pre-render Warmup (`ShaderWarmupController.cs`):** Ngay lúc tải trận, render ẩn $1$ frame chứa đủ $3$ tướng, lính, trụ và mọi biến thể VFX kỹ năng (`Q/W/E/R`, lốc xoáy, Tường Gió, phân thân, dấu ấn, đạn trụ, hiệu ứng trúng đòn) để ANGLE hoàn tất biên dịch PSO $100\%$ trước khi bắt đầu trận.
  * **Mở rộng FCT Pool (`32` $\rightarrow$ `96` slots tĩnh 0-GC) + Damage Aggregation:** Tái sử dụng hoàn toàn Object Pool `STEP-03`, nâng sức chứa lên `96` slots và cộng gộp các đòn sát thương nhỏ liên tiếp cùng nguồn/mục tiêu trong cửa sổ $0.15\text{ s}$ để combat đông không bị rối chữ hay rớt slot.
  * **Pre-Warm Pool VFX/Đạn & `NumberStringCache.cs`:** Cache sẵn chuỗi số nguyên `0..9999` + cooldown `0.1..99.9`, triệt tiêu $100\%$ `ToString()` nóng trong vòng lặp combat (`MatchHud`, `AbilityBar`, `UnitView`).

#### Đòn bẩy 5 — Chuyển UI Động Sang `style.translate` (Bỏ Yoga Layout $144\text{ Hz}$) & Xóa `.Every(16)`
* *Vấn đề gốc:* Di chuyển $20+$ thanh máu trên đầu và chữ nổi FCT bằng `style.left / style.top` ép UI Toolkit chạy lại bộ tính bố cục Yoga ở $144\text{ Hz}$; lịch `.Every(16)` ($\approx 60\text{ Hz}$) làm FCT giật nhẹ trên màn $144\text{ Hz}$.
* *Giải pháp bắt buộc ($0\%$ giảm độ nét, tăng độ mượt):*
  * Chuyển toàn bộ phần tử UI di chuyển mỗi khung hình (thanh máu trên đầu đơn vị, FCT) sang **`style.translate = new Translate(...)`** (chỉ chạy transform trên GPU, bỏ qua Yoga Layout).
  * Xóa `.Every(16)` trong `MatchHud.cs`: cập nhật FCT trực tiếp trong `Update()` theo `Time.unscaledDeltaTime`.

#### Đòn bẩy 6 — Bộ Quản Lý Overdraw & Trần Hạt VFX (`VfxBudgetController.cs`)
* *Vấn đề gốc:* Khi nhiều chiêu thức trong suốt nổ chồng lên nhau trong combat, **alpha overdraw** (vẽ chồng $6\text{--}10$ lớp hạt lên cùng một vùng pixel) sẽ kéo `GPU_Ms` vọt lên gấp $3\text{--}4\times$ trên iGPU.
* *Giải pháp bắt buộc (bảo toàn $100\%$ độ rõ gameplay):*
  * Xây dựng `VfxBudgetController.cs` (0-GC) phân loại VFX thành $2$ tầng ưu tiên:
    * **Tầng 1 — Bắt buộc (`Gameplay-Critical`):** Tường Gió, lốc xoáy, vùng đánh dấu, đường đạn định hướng, bóng phân thân, tia bắn Trụ $\rightarrow$ **KHÔNG BAO GIỜ bị cắt hoặc ẩn**.
    * **Tầng 2 — Trang trí phụ (`Cosmetic Secondary`):** Tia lửa bay phụ, khói bụi nền, hạt vỡ đất sau va chạm $\rightarrow$ giới hạn trần hạt động (`250` hạt trên iGPU / `600` hạt trên GPU rời) và tự giảm tỷ lệ sinh hạt phụ xuống $50\%$ khi `gpuFrameTimeMs > 4.5 ms` trong combat dày.

#### Đòn bẩy 7 — Bộ Điều Tốc Bảo Toàn Đồ Họa `Auto-144 Governor` (`AutoPerformanceGovernor.cs`)
* *Nguyên tắc bất biến:* **Trên máy đủ tải đạt mục tiêu, `Auto-144 Governor` giữ nguyên $100\%$ đồ họa gốc (`renderScale = 1.00`, bóng `1024`) — tuyệt đối không can thiệp!**
* *Giải pháp bắt buộc:*
  * Theo dõi trung bình trượt $30$ frame của `gpuFrameTimeMs` (ưu tiên `EXT_disjoint_timer_query_webgl2`, fallback `frameTimeMs`).
  * Nếu `gpuFrameTimeMs > 6.0 ms` liên tục $0.6\text{ s}$: hạ êm `URP renderScale` 3D theo bậc **`1.00` $\rightarrow$ `0.90` $\rightarrow$ `0.80`** (khóa cứng sàn bảo toàn đồ họa **`0.80`** ở chế độ Cân Bằng; chỉ mở sàn `0.70` + Blob Shadow cho lính nếu máy quá yếu rơi dưới $60\text{ FPS}$ hoặc người chơi tự chọn *"Ưu tiên FPS tối đa"*).
  * **Toàn bộ UI Toolkit HUD Hextech, thanh máu, chữ và Minimap giữ độ nét $100\%$ ở mọi bậc.**
  * Khi `gpuFrameTimeMs < 4.5 ms` liên tục $3.0\text{ s}$: tự nâng mượt từng bậc về `1.00`.
  * Hiển thị `Gov: Scale=1.00 | Shd=1024 | Vfx=... | GPU=...ms` trên bảng `F3 Profiler V2`.

#### Đòn bẩy 8 — Mở Khóa Clock WebGL & Nội Suy $144+\text{ Hz}$ Độc Lập Nhịp Mạng
* Khóa `Application.targetFrameRate = -1` và `QualitySettings.vSyncCount = 0` trên build WebGL để trình duyệt cấp toàn bộ tần số quét màn hình ($144\text{ Hz}$, $165\text{ Hz}$, $240\text{ Hz}$).
* Toàn bộ nội suy vị trí/xoay trong `UnitView.cs` và bám Camera trong `MatchView.cs` chạy trong `Update()` / `LateUpdate()` theo `Time.deltaTime` / `Time.unscaledDeltaTime`.

### 2.3. Kịch Bản Kiểm Chứng Combat Thực Chiến (`STEP-06A` — Playwright Unthrottled)

Khởi chạy Chromium với `--disable-gpu-vsync --disable-frame-rate-limit` (GPU phần cứng Intel UHD Graphics D3D11, `1920x1080`), đo liên tục tối thiểu $10\text{ giây}$ mỗi kịch bản:
1. **Phòng Tập (`01_practice_144fps_unthrottled.png`):** Yasuo + $2$ đàn lính + Hình Nộm Tập Luyện + combo `AA + Q + W + E`.
2. **Đấu Máy Thực Chiến (`02_botmatch_combat_144fps.png`):** Phòng **Đấu Máy (Bot Match)** thật, giao tranh Đường Giữa cùng $2$ đàn lính + Trụ bắn + $2$ tướng xả full combo (`Q + W + E + R`).
3. **Solo 1vs1 Thực Chiến Chuẩn Phần Cứng (`03_solo_1v1_combat_144fps.png`):**
   * **Client 1:** $1$ tab WebGL 3D đầy đủ (`1920x1080`, $100\%$ GPU).
   * **Client 2:** **Headless Node.js WebSocket Bot** nối thật vào `Moba.Server`, điều khiển tướng đối thủ (`Zed` hoặc `Lee Sin`) lạng lách và xả combo liên tục ($5\text{--}8$ lệnh/giây) giữa đàn lính & Trụ.
4. **Kiểm chứng `Auto-144 Governor` & `VfxBudgetController` (`04_governor_stress_test.png`):** Xác nhận trạng thái thường giữ `Gov Scale == 1.00`, khi ép tải hạ mượt tối đa về `0.80` bảo vệ sàn FPS mà HUD/Minimap giữ nét $100\%$ rồi tự phục hồi `1.00`.

### 2.4. `[AGENT DIRECTIVE — STEP-06A]`

* **Nhánh Git bắt buộc:** Tách `perf/step-06a-144fps` từ `main`.
* **`ALLOWED_FILES`:** Công cụ đóng gói Atlas trong `tools/` + `client/MobaClient/Assets/Resources/Map3D/`; Headless WebSocket Bot trong `tools/smoke/`; `LolModel.cs`, `ToonMaterials.cs`, `MidLaneProps3D.cs`, `UnitView.cs`, `MatchView.cs`, `MatchHud.cs` (mở rộng FCT Pool `96` slots + `style.translate` + `Update()`, giữ nguyên 0-GC), `AbilityBar.cs`, `DebugTelemetryHarness.cs`, `AutoPerformanceGovernor.cs` *(mới)*, `VfxBudgetController.cs` *(mới)*, `NumberStringCache.cs` *(mới)*, `ShaderWarmupController.cs` *(mới)*, `GameVisualConfig.json`, `GameConfigService.cs`, shader nhân vật/Map11 (`UnityPerMaterial` CBUFFER), và tối ưu Rig/Import cho `yasuo/leesin/zed`.
* **`FROZEN_FILES`:** `shared/Moba.Simulation/`, `shared/Moba.Protocol/`, `server/Moba.Server/`, `Minimap.cs`, layout/màu HUD Hextech (`Moba.uss` của `STEP-04`), không bật `DepthTexture`.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Kiểm toán `113` material Map11 và thiết kế Atlas + Spatial Chunking (`DrawCalls < 70`, $0\%$ giảm mật độ texel).
2. Liệt kê $100\%$ vị trí dùng `MaterialPropertyBlock` và kế hoạch SharedMaterial cache ăn $100\%$ SRP Batcher (`SetPass < 25`).
3. Kiểm toán số xương, submesh và tam giác runtime của `yasuo.fbx`, `leesin.fbx`, `zed.fbx` và lính; lập kế hoạch tối ưu Skinning không đổi ngoại hình.
4. Liệt kê toàn bộ nguồn VFX của $3$ tướng cho **Off-screen 1-frame PSO Warmup** và phân tầng `Gameplay-Critical` vs `Cosmetic Secondary` cho `VfxBudgetController.cs`.
5. Kiểm toán UI động dùng `style.left/top` và thiết kế mở rộng FCT Pool `32` $\rightarrow$ `96` slots + Damage Aggregation (`0.15s`).
6. Thiết kế `AutoPerformanceGovernor.cs` (`Visual Fidelity Lock`, sàn `0.80`) và **Headless Node.js WebSocket Bot** (tái sử dụng cho cả Solo 1vs1 ở `STEP-06A/6B` và 5vs5 ở `STEP-07`).
7. Xuất báo cáo vào **`artifacts/review/STEP-06A-144FPS/audit_phase_a.md`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Triển khai đủ $8$ đòn bẩy trên nhánh `perf/step-06a-144fps`.
2. Chạy `dotnet test Moba.sln -c Release`, `scripts/dev.ps1 unity-test`, build WebGL (`-Profile Dev`), và đủ $4$ kịch bản Playwright Unthrottled.
3. Xuất trọn bộ bằng chứng vào **`artifacts/review/STEP-06A-144FPS/`**: `report.md`, `telemetry.json`, `console.log`, và $4$ ảnh PNG `1920x1080`.

* **`EXIT GATE [STEP-06A]` (BẮT BUỘC ĐẠT 100%):**
  * [ ] **Phòng Tập (Unthrottled):** `Avg FPS` $\ge 180$, `1% Low FPS` $\ge 120$.
  * [ ] **Đấu Máy & Solo 1vs1 Combat Đỉnh Điểm (Unthrottled):** `Avg FPS` $\ge 144$, **`1% Low FPS` $\ge 100$** (sàn cứng `0.1% Low` $\ge 60\text{ FPS}$).
  * [ ] **Ngân sách GPU & Batching:** `DrawCalls < 70`, `SetPassCalls < 25`, `GPU FrameTime` $\le 4.5\text{ ms}$ (avg), `UI_2D_Ms` $\le 0.8\text{ ms}$.
  * [ ] **Visual Fidelity Lock:** Ở tải thường `Gov Scale == 1.00`, Tướng giữ $4$ bones & hoạt ảnh $144+\text{ Hz}$, $0$ lỗi chảy màu UV Atlas, $0$ shader hồng, HUD/Minimap sắc nét $100\%$, FCT Pool `96` slots 0-GC.
  * [ ] **Ổn định:** $0$ lỗi Console, toàn bộ xUnit & Unity EditMode `PASS`.

---

## PHẦN 3: `STEP-06B` (`NET-60HZ-LOWLATENCY`) — SERVER 60 HZ, DELTA BINARY, INPUT BUFFER & GIẢM ĐỘ TRỄ PHẢN HỒI TIỆM CẬN 10 MS

### 3.1. 7 Hạng Mục Nâng Cấp Bắt Buộc ($0\%$ Ảnh Hưởng Đồ Họa, Tăng $3\times$ Sức Chứa Server & Siêu Nhạy Tay Bấm)

1. **Nâng nhịp mô phỏng & Server lên $60\text{ Hz}$ (`TickRate = 60`, `dt = 1 / 60s = 16.667 ms`):** Rà soát $100\%$ hằng số phụ thuộc số tick trong `shared/Moba.Simulation/` và `server/Moba.Server/` để **tốc độ diễn biến game giữ nguyên $1.0\times$ tuyệt đối** (di chuyển, lướt E, cooldown, tốc độ đánh, đạn bay, nhịp ra lính, đếm ngược hồi sinh).
2. **Tắt TCP Nagle (`NoDelay = true`):** Cấu hình `NoDelay = true` trên Kestrel/WebSocket của `Moba.Server` để đẩy gói lệnh và snapshot $60\text{ Hz}$ đi ngay tức thì không bị gom trễ.
3. **Delta Binary Compression + Fog-of-War Visibility Culling (`ArrayPool<byte>` / `Span<byte>` 0-GC):**
   * Chuyển vòng lặp snapshot nóng $60\text{ Hz}$ sang đóng gói **nhị phân Delta** (chỉ gửi thuộc tính/đơn vị thay đổi so với tick trước), lượng tử hóa tọa độ/góc quay bằng `short/int16` thay vì `float32`, **cắt tỉa không gửi đơn vị địch ngoài tầm nhìn (Fog Culling — chống hack map)** và tái sử dụng bộ đệm bằng `ArrayPool<byte>` để đạt **`0-GC` phía server**.
   * Giảm $65\text{--}80\%$ băng thông mạng và giảm mạnh CPU giải mã trên WebGL Client khi bước sang combat đông người.
4. **Chống Nghẽn Spam Thao Tác (`Input Coalescing` + `Server Input Buffer 100–120 ms`):**
   * *Phía Client (`Input Coalescing`):* Khi người chơi spam chuột phải $15\text{--}20$ lần/giây, gộp các lệnh di chuyển trùng trong cùng cửa sổ $16.6\text{ ms}$ thành đúng $1$ lệnh mới nhất; giữ **kênh ưu tiên gửi tức thì** cho phím kỹ năng `Q/W/E/R/D/F` và đánh thường.
   * *Phía Server (`Input Buffer`):* Lưu sẵn lệnh kỹ năng bấm sớm tối đa $100\text{--}120\text{ ms}$ ($6\text{--}7$ tick ở $60\text{ Hz}$) trước khi animation/lockout chiêu trước kết thúc để combo (`E -> Q -> R`) mượt và "dính tay" tuyệt đối.
5. **Bộ Đệm Nội Suy Thích Ứng (`Adaptive Interpolation Buffer` — $35\text{--}50\text{ ms}$):** Thay mức cố định $\approx 100\text{ ms}$ bằng cửa sổ thích ứng theo `jitter` thực đo: mạng ổn định (ping $5\text{--}10\text{ ms}$, jitter $< 3\text{ ms}$) tự kéo về $35\text{--}45\text{ ms}$; khi mạng dao động tự nới mượt lên $60\text{--}90\text{ ms}$ chống giật rồi thu gọn lại.
6. **Phản Hồi Lệnh Bấm Tức Thì Phía Client (`Local Instant Feedback` — `< 7 ms`):** Hiển thị ngay vòng mũi tên click đất, âm thanh lệnh và bắt đầu hướng xoay thân tướng mượt ở khung hình $0$ trong khi giữ $100\%$ quyền quyết định vị trí Server-Authoritative.
7. **Kiểm Chứng Mạng Internet Giả Lập (RTT + Jitter) & Telemetry `F3`:** Hiển thị `Net: 60Hz | Ping=...ms | Interp=...ms | KB/s=... | Click=<7ms` trên `F3` và test thêm kịch bản giả lập **RTT $25\text{ ms}$, Jitter $\pm 5\text{ ms}$** để chứng minh nội suy thích ứng hoạt động mượt ngoài môi trường localhost.

### 3.2. `[AGENT DIRECTIVE — STEP-06B]`

* **Nhánh Git bắt buộc:** Tách `net/step-06b-60hz` từ `main` (sau khi `STEP-06A` đã merge).
* **`ALLOWED_FILES`:** `shared/Moba.Simulation/`, `shared/Moba.Protocol/`, `server/Moba.Server/`, `client/MobaClient/Assets/Scripts/Match/` (`UnitView.cs`, `MatchView.cs`, `DebugTelemetryHarness.cs`, WebSocket client & Input Coalescing), `tests/Moba.Simulation.Tests/`, `tests/Moba.Server.Tests/`, `tools/smoke/` (cập nhật Headless Bot tương thích gói Delta nhị phân & tùy chọn giả lập RTT/Jitter).
* **`FROZEN_FILES`:** URP Assets, Shaders, Map11 Atlas, `Minimap.cs`, `AutoPerformanceGovernor.cs`, `VfxBudgetController.cs`, HUD Hextech (`AbilityBar.cs`, `Moba.uss`).

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Truy vết $100\%$ vị trí hardcode `30`, `30f`, `33`, `1f / 30f` hoặc đếm tick trong Simulation/Server/Client/Tests.
2. Kiểm toán định dạng gói tin WebSocket hiện tại và thiết kế cấu trúc gói **Delta Binary + Fog Culling** (tính trước dung lượng byte/gói cho 1vs1 và 5vs5, đảm bảo $0$-GC với `ArrayPool<byte>`).
3. Thiết kế `Input Coalescing` (Client), `Server Input Buffer` ($100\text{--}120\text{ ms}$), `Adaptive Interpolation Buffer` ($35\text{--}50\text{ ms}$), `NoDelay = true` và `Local Instant Feedback`.
4. Xuất báo cáo vào **`artifacts/review/STEP-06B-60HZ/audit_phase_a.md`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Triển khai trọn bộ $7$ hạng mục trên nhánh `net/step-06b-60hz`.
2. Chạy toàn bộ xUnit Simulation & Server tests (thêm test bất biến thời gian $60\text{ Hz}$, test Delta Binary + Fog Culling, test Input Buffer), Unity EditMode, và Playwright Unthrottled trên **Đấu Máy**, **Solo 1vs1 (Localhost)** và **Solo 1vs1 (Giả lập mạng Online: RTT $25\text{ ms}$, Jitter $\pm 5\text{ ms}$)**.
3. Xuất trọn bộ bằng chứng vào **`artifacts/review/STEP-06B-60HZ/`**: `report.md`, `telemetry.json`, `console.log`, `01_botmatch_60hz_f3.png`, `02_solo_1v1_60hz_f3.png`, `03_solo_1v1_jitter_sim_f3.png`.

* **`EXIT GATE [STEP-06B]`:**
  * [ ] Server & Simulation ổn định ở **`60 Hz`** (`ServerTickMs` $\le 2.0\text{ ms}$, `NoDelay = true`, `0`-GC Delta Binary + Fog Culling), băng thông giảm $\ge 50\%$ so với full-snapshot, tốc độ game khớp $1.0\times$.
  * [ ] Nội suy thích ứng đạt **`35–50 ms`** ở mạng ổn định (ping $< 10\text{ ms}$), tự giãn mượt không giật hình khi giả lập `RTT 25ms ± 5ms`; Input Coalescing & Input Buffer hoạt động chính xác khi spam combo; Local Instant Feedback $< 7\text{ ms}$.
  * [ ] Giữ vững trần hiệu năng `STEP-06A`: `Avg FPS` $\ge 144$, `1% Low` $\ge 100$ (sàn $\ge 60$) trong cả Đấu Máy và Solo 1vs1; $0$ lỗi Console; $100\%$ tests `PASS`.

---

## PHẦN 4: `STEP-07` (`SCALE-5V5-STRESS`) — TỐI ƯU LƯỚI KHÔNG GIAN SIMULATION & KIỂM TẢI COMBAT TỔNG 5VS5 + ĐA TRẬN ONLINE (CCU)

### 4.1. Mục tiêu & Phạm vi Kỹ thuật

Sau khi `1vs1` đã đạt `144 FPS+` và `60 Hz` ổn định, `STEP-07` tháo bỏ nút thắt thuật toán cuối cùng khi quy mô trận tăng lên **10 tướng + 18–24 lính + 40 chiêu thức cùng lúc** và kiểm chứng sức chứa thật của máy chủ `.NET 10`:

1. **Spatial Hash Grid cho `Moba.Simulation` (Xóa chi phí $O(N^2)$):**
   * Thay vòng lặp duyệt toàn bộ danh sách đơn vị ($O(N^2)$) trong `ResolveUnitSeparation()`, tìm mục tiêu lính/trụ (`ChooseMinionTarget`), kiểm tra va chạm đạn định hướng và tính tầm nhìn (Fog of War) bằng **Spatial Hash Grid** (kích thước ô $\approx 400\text{--}500\text{u}$, mảng tĩnh pre-allocated `0-GC`).
   * Đảm bảo khi trận đấu có $50\text{--}80$ đơn vị sống cùng lúc, thời gian mô phỏng $1$ tick vẫn giữ dưới $0.8\text{ ms}$.
2. **Kịch bản Combat Tổng 5vs5 Thực Chiến (Client 1 WebGL 3D + 9 Headless Bots):**
   * Cho phép phòng tạo đủ $10$ tướng ($5$ Xanh vs $5$ Đỏ gồm hỗn hợp `Yasuo`, `Lee Sin`, `Zed`) hội tụ giao tranh tổng tại Đường Giữa cùng $2$ đợt lính ($18\text{--}24$ lính) và $2$ Trụ T1.
   * **Client 1** là $1$ tab WebGL 3D duy nhất (`1920x1080`, Unthrottled); **9 tướng còn lại** là $9$ Headless Node.js WebSocket Bots kết nối thật tới `Moba.Server`, liên tục di chuyển và xả full combo (`Q + W + E + R` + spam chuột phải) suốt $15\text{ giây}$ combat cao điểm.
3. **Multi-Match Server Stress Benchmark (Đo Trần CCU Thực Tế Trên `.NET 10`):**
   * Viết harness Node.js / .NET benchmark tạo đồng thời **$20\text{--}50$ phòng trận đấu chạy song song ở $60\text{ Hz}$** (mô phỏng $100\text{--}500$ kết nối WebSocket thật đang spam thao tác & combat), đo thực tế: `ServerTickMs` (avg / P99), RAM sử dụng, số lần GC Gen0/Gen1/Gen2, băng thông gửi/nhận (MB/s), và rút ra **bảng công suất CCU tối đa theo số nhân CPU** (ví dụ: `4 vCPU`, `8 vCPU`, `16 vCPU`).

### 4.2. `[AGENT DIRECTIVE — STEP-07]`

* **Nhánh Git bắt buộc:** Tách `perf/step-07-scale5v5` từ `main` (sau khi `STEP-06B` đã merge).
* **`ALLOWED_FILES`:** `shared/Moba.Simulation/` (`SpatialHashGrid.cs` *(mới)*, tối ưu truy vấn lân cận không đổi logic gameplay), `server/Moba.Server/` (hỗ trợ benchmark đa phòng / tối ưu hàng đợi gửi WebSocket nếu phát hiện nghẽn), `tools/smoke/` (script `stress_5v5_combat.mjs` và `stress_server_ccu.mjs`), `tests/Moba.Simulation.Tests/` (test đối chiếu Spatial Hash Grid cho kết quả giống hệt $100\%$ thuật toán cũ), và tinh chỉnh nhỏ ngưỡng `VfxBudgetController` / `AutoPerformanceGovernor` nếu combat 5vs5 lộ nút thắt GPU cụ thể.
* **`FROZEN_FILES`:** URP Assets (không bật `DepthTexture`), HUD Hextech (`AbilityBar.cs`, `Moba.uss`), `Minimap.cs`, các quy tắc gameplay `STEP-02` & tỷ lệ `STEP-03`.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Xác định mọi vòng lặp $O(N^2)$ trong `shared/Moba.Simulation/` (tách đơn vị, tìm mục tiêu, va chạm kỹ năng, Fog of War) và thiết kế `SpatialHashGrid.cs` (`0-GC`, kết quả deterministic $100\%$ khớp test cũ).
2. Kiểm tra giới hạn số người chơi tối đa của $1$ phòng trong `Moba.Server` / `MatchSimulation` để đảm bảo hỗ trợ mượt kịch bản $5\text{vs}5$ ($10$ tướng).
3. Thiết kế $2$ kịch bản benchmark: `stress_5v5_combat.mjs` ($1$ WebGL Client + $9$ Headless Bots) và `stress_server_ccu.mjs` (đo trần CCU đa phòng $60\text{ Hz}$).
4. Xuất báo cáo vào **`artifacts/review/STEP-07-SCALE5V5/audit_phase_a.md`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Triển khai `SpatialHashGrid` + kịch bản kiểm tải trên nhánh `perf/step-07-scale5v5`.
2. Chạy toàn bộ xUnit + Unity EditMode (`100% PASS`), chạy **Combat Tổng 5vs5 Unthrottled** ($15\text{ giây}$ cao điểm) và **Multi-Match Server CCU Stress**.
3. Xuất trọn bộ bằng chứng vào **`artifacts/review/STEP-07-SCALE5V5/`**: `report.md` (kèm bảng năng lực chịu tải thực đo theo cấu hình GPU & vCPU), `telemetry.json` (gồm cả số liệu 5vs5 Client và bảng CCU Server), `console.log`, `01_5v5_teamfight_peak_f3.png`, `02_5v5_vfx_budget_check.png`.

* **`EXIT GATE [STEP-07]` (NGƯỠNG CHỊU TẢI THỰC TẾ):**
  * [ ] **Combat Tổng 5vs5 ($10$ tướng + $18\text{--}24$ lính xả chiêu đồng loạt, Unthrottled):**
    * Trên **Intel UHD Graphics (`1920x1080`)**: `Avg FPS` $\ge 90$ (mục tiêu $90\text{--}120+\text{ FPS}$), **`1% Low FPS` $\ge 65\text{ FPS}$** (tuyệt đối không tụt dưới $60\text{ FPS}$, `Gov Scale` tự bảo vệ trong $[0.80, 1.00]$, HUD & chỉ báo chiêu rõ nét $100\%$).
    * Trên **GPU rời tầm trung (hoặc ước lượng theo `GPU FrameTime` $\le 4.5\text{ ms}$)**: đủ quỹ thời gian duy trì **`144+ FPS` xuyên suốt combat 5vs5**.
  * [ ] **Thuật toán & Server 60 Hz:** `SpatialHashGrid` $0$-GC, deterministic $100\%$ (`208+` Simulation tests `PASS`); trong stress đa phòng, `ServerTickMs` P99 $\le 8.0\text{ ms}$ ($< 50\%$ quỹ $16.67\text{ ms}$) và xuất báo cáo định lượng rõ trần CCU thực tế / $4\text{ vCPU}$.
  * [ ] **Ổn định:** $0$ lỗi Console, $0$ rò rỉ bộ nhớ, $0$ mất gói/rớt kết nối trong suốt stress test.

---

## PHẦN 5: BỘ LỆNH COPY-PASTE KÍCH HOẠT TỪNG BƯỚC CHO AI AGENT (`V3.0`)

Lưu tệp này tại `technique/LoL_Phase3_Env_144FPS_60Hz_Runbook.md`. Chỉ dán từng lệnh khi bước trước đã được kiểm duyệt `FULL PASS`:

### Lệnh 1 — Bắt đầu `STEP-05` (`PHASE A: AUDIT ONLY`) — *Bỏ qua nếu muốn đẩy thẳng `STEP-06A` làm trước*
```text
Đọc tệp `technique/LoL_Phase3_Env_144FPS_60Hz_Runbook.md` (Phần 0 và Phần 1: STEP-05).
Thực thi đúng PHASE A (AUDIT ONLY) cho STEP-05 (tinh chỉnh sắc độ rêu trầm & độ cong cụm lá bụi cỏ ven sông trên-trái, làm mềm mép cửa sông 0-DepthTexture).
BẮT BUỘC xuất toàn bộ Báo cáo Kiểm toán thành tệp Markdown tại:
`artifacts/review/STEP-05-ENV/audit_phase_a.md`
Sau khi ghi xong file, báo đường dẫn và DỪNG LẠI CHỜ APPROVE. Tuyệt đối không tách nhánh hay sửa bất kỳ file code/asset nào ở bước này.
```

### Lệnh 2 — Duyệt `STEP-05` (`PHASE B: EXECUTE`)
```text
APPROVE STEP-05 — Commit & merge sạch nhánh trước vào `main` (không `git push`), tách nhánh mới `fix/step-05-env` từ `main` và thực thi PHASE B của STEP-05 theo đúng CHANGE PLAN đã duyệt.
Chạy đủ test tự động + Playwright GPU 1920x1080, tắt sạch server bằng `scripts/dev.ps1 down`, xuất gói bằng chứng vào `artifacts/review/STEP-05-ENV/` rồi DỪNG LẠI. KHÔNG tự merge vào `main` và KHÔNG nhảy sang STEP-06A.
```

### Lệnh 3 — Bắt đầu `STEP-06A` (`PHASE A: AUDIT ONLY` — 8 Đòn Bẩy 144 FPS Combat Thực Chiến, 0% Downgrade Đồ họa)
```text
Đọc tệp `technique/LoL_Phase3_Env_144FPS_60Hz_Runbook.md` (Phần 0 và Phần 2: STEP-06A — Kiến trúc khóa cứng 144 FPS cho Phòng Tập, Đấu Máy & Solo 1vs1 kèm Visual Fidelity Lock).
Thực thi đúng PHASE A (AUDIT ONLY) cho STEP-06A: kiểm toán trọn bộ 8 đòn bẩy (Map11 Texture Atlas + Spatial Chunking < 70 DrawCalls, xóa MPB ăn 100% SRP Batcher < 25 SetPass, tối ưu Skinning cho Lính & chuẩn hóa Rig/Submesh Tướng giữ nguyên 100% 4-bone 144Hz, Off-screen 1-frame PSO Warmup + mở rộng FCT Pool 96 slots & Damage Aggregation + 0-GC NumberStringCache, chuyển UI động sang `style.translate` & bỏ Every(16), VfxBudgetController chống Overdraw giữ 100% chỉ báo chiêu, Auto-144 Governor giữ renderScale=1.00 trên máy đủ tải và sàn bảo toàn 0.80 trên máy yếu, nội suy 144+ Hz) cùng kiến trúc Headless Node.js WebSocket Bot cho bài test Solo 1vs1 (1 tab WebGL 3D duy nhất).
BẮT BUỘC xuất toàn bộ Báo cáo Kiểm toán thành tệp Markdown tại:
`artifacts/review/STEP-06A-144FPS/audit_phase_a.md`
Sau khi ghi xong file, báo đường dẫn và DỪNG LẠI CHỜ APPROVE. Tuyệt đối không tách nhánh hay sửa bất kỳ file code/asset nào ở bước này.
```

### Lệnh 4 — Duyệt `STEP-06A` (`PHASE B: EXECUTE`)
```text
APPROVE STEP-06A — Commit & merge sạch nhánh trước vào `main` (không `git push`), tách nhánh mới `perf/step-06a-144fps` từ `main` và thực thi đầy đủ PHASE B của STEP-06A theo CHANGE PLAN đã duyệt (tuân thủ nghiêm Visual Fidelity Lock).
BẮT BUỘC kiểm chứng bằng Playwright Unthrottled (`--disable-gpu-vsync --disable-frame-rate-limit`) + `EXT_disjoint_timer_query_webgl2` trên đủ 4 kịch bản: Phòng Tập, Đấu Máy (Bot Match combat nặng), Solo 1vs1 (1 tab WebGL 3D + 1 Headless Node.js WebSocket Bot) và kiểm thử Auto-144 Governor + VfxBudgetController.
Tắt sạch server bằng `scripts/dev.ps1 down`, xuất trọn bộ bằng chứng (`report.md`, `telemetry.json`, `console.log`, 4 ảnh PNG 1920x1080) vào `artifacts/review/STEP-06A-144FPS/` rồi DỪNG LẠI. KHÔNG tự merge vào `main` và KHÔNG nhảy sang STEP-06B.
```

### Lệnh 5 — Bắt đầu `STEP-06B` (`PHASE A: AUDIT ONLY` — Server 60 Hz, Delta Binary, Input Buffer & Nội Suy 35–50 ms)
```text
Đọc tệp `technique/LoL_Phase3_Env_144FPS_60Hz_Runbook.md` (Phần 0 và Phần 3: STEP-06B — Server 60 Hz, Delta Binary, Fog Culling, Input Coalescing/Buffer & Giảm độ trễ phản hồi).
Thực thi đúng PHASE A (AUDIT ONLY) cho STEP-06B: truy vết 100% nơi hardcode 30 Hz trong Simulation/Server/Client/Tests, thiết kế gói Delta Binary + Fog-of-War Culling (0-GC `ArrayPool<byte>`), cấu hình `NoDelay = true`, thiết kế `Input Coalescing` + `Server Input Buffer (100-120 ms)` + `Adaptive Interpolation Buffer (35-50 ms)` + `Local Instant Feedback (< 7 ms)` và phương án kiểm chứng mạng Online giả lập (`RTT 25 ms, Jitter ±5 ms`).
BẮT BUỘC xuất toàn bộ Báo cáo Kiểm toán thành tệp Markdown tại:
`artifacts/review/STEP-06B-60HZ/audit_phase_a.md`
Sau khi ghi xong file, báo đường dẫn và DỪNG LẠI CHỜ APPROVE. Tuyệt đối không tách nhánh hay sửa code ở bước này.
```

### Lệnh 6 — Duyệt `STEP-06B` (`PHASE B: EXECUTE`)
```text
APPROVE STEP-06B — Commit & merge sạch nhánh `perf/step-06a-144fps` vào `main` (gắn tag `v0.5-144fps-combat`, không `git push`), tách nhánh mới `net/step-06b-60hz` từ `main` và thực thi PHASE B của STEP-06B theo CHANGE PLAN đã duyệt.
Chạy toàn bộ xUnit Simulation & Server tests, Unity EditMode, và Playwright Unthrottled trên Đấu Máy, Solo 1vs1 (Localhost) và Solo 1vs1 (giả lập mạng Online RTT 25ms ± 5ms) để xác nhận Server 60 Hz ổn định (`ServerTickMs <= 2.0 ms`, `NoDelay = true`, Delta Binary + Fog Culling giảm >= 50% băng thông), nội suy 35-50 ms, Local Instant Feedback < 7 ms và giữ nguyên trần 144 FPS (1% Low >= 100 FPS).
Tắt sạch server bằng `scripts/dev.ps1 down`, xuất trọn bộ bằng chứng vào `artifacts/review/STEP-06B-60HZ/` rồi DỪNG LẠI. KHÔNG tự merge vào `main` và KHÔNG nhảy sang STEP-07.
```

### Lệnh 7 — Bắt đầu `STEP-07` (`PHASE A: AUDIT ONLY` — Spatial Hash Grid, Combat Tổng 5vs5 & Server CCU Stress)
```text
Đọc tệp `technique/LoL_Phase3_Env_144FPS_60Hz_Runbook.md` (Phần 0 và Phần 4: STEP-07 — Tối ưu Lưới Không Gian Simulation & Kiểm Tải Combat Tổng 5vs5 + Đa Trận Online CCU).
Thực thi đúng PHASE A (AUDIT ONLY) cho STEP-07: kiểm toán toàn bộ vòng lặp O(N^2) trong `shared/Moba.Simulation/` để thiết kế `SpatialHashGrid.cs` (0-GC, deterministic 100%), kiểm tra khả năng tạo trận 5vs5 (10 tướng) trên `Moba.Server`, và thiết kế 2 kịch bản stress test (`stress_5v5_combat.mjs`: 1 tab WebGL 3D + 9 Headless Bots xả combo; `stress_server_ccu.mjs`: 20-50 phòng song song ở 60 Hz đo trần CCU thực tế).
BẮT BUỘC xuất toàn bộ Báo cáo Kiểm toán thành tệp Markdown tại:
`artifacts/review/STEP-07-SCALE5V5/audit_phase_a.md`
Sau khi ghi xong file, báo đường dẫn và DỪNG LẠI CHỜ APPROVE. Tuyệt đối không tách nhánh hay sửa code ở bước này.
```

### Lệnh 8 — Duyệt `STEP-07` (`PHASE B: EXECUTE`)
```text
APPROVE STEP-07 — Commit & merge sạch nhánh `net/step-06b-60hz` vào `main` (gắn tag `v0.6-net-60hz`, không `git push`), tách nhánh mới `perf/step-07-scale5v5` từ `main` và thực thi PHASE B của STEP-07 theo CHANGE PLAN đã duyệt.
Chạy đủ xUnit + Unity EditMode (100% PASS), thực thi kịch bản Combat Tổng 5vs5 Unthrottled (1 tab WebGL 3D + 9 Headless Bots + 18-24 lính xả combo 15 giây) và Multi-Match Server CCU Stress (20-50 phòng ở 60 Hz).
Tắt sạch server bằng `scripts/dev.ps1 down`, xuất trọn bộ bằng chứng (`report.md` kèm bảng năng lực chịu tải CCU & GPU thực đo, `telemetry.json`, `console.log`, 2 ảnh PNG 1920x1080) vào `artifacts/review/STEP-07-SCALE5V5/` rồi DỪNG LẠI CHỜ NGHIỆM THU CUỐI CÙNG.
```