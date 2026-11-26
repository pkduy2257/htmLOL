# ĐẶC TẢ & CHỈ THỊ AGENT GIAI ĐOẠN 2: KHÓA GIT/GITHUB, SỬA LOGIC & TỶ LỆ (`V1.0-PHASE2-RUNBOOK`)

* **Mã tài liệu:** `LOL-PHASE2-AGENT-RUNBOOK-V1.0`
* **Ngày tạo:** `26/11/2026`
* **Mốc nền đã đạt (`FULL PASS`):** Toàn bộ chuỗi hiệu năng `WAVE 1A` $\rightarrow$ `1D` + `FIX-01` đã hoàn tất (`60.0 FPS` @ $1920 \times 1080$ trên Intel UHD Graphics D3D11; `CPU_LogicMs: 0.65 ms`, `Render3D_Ms: 1.78 ms`, `UI_2D_Ms: 0.28 ms`; Release Brotli `.wasm.br` hoạt động chuẩn trên `Moba.Server`; `205/205` Simulation + `67/67` Server + `2/2` Unity EditMode `PASS`).
* **Mục tiêu tệp này:** Điều phối AI Coding Agent thực hiện tuần tự **3 nhiệm vụ khóa cứng**:
  1. **`TASK-00`:** Kiểm toán file nặng & secrets $\rightarrow$ tạo Commit mốc cục bộ (`v0.1-perf-60fps`) $\rightarrow$ tạo & đẩy lên **Private GitHub Repo**.
  2. **`STEP-02` (`LOGIC-01`):** Khóa tọa độ hồi sinh Bệ Đá Cổ `(121, 11)`, đẩy cứng chống xuyên thân Trụ, sửa AI lính xếp hàng ngoài tầm trụ.
  3. **`STEP-03` (`SCALE-02`):** Hiệu chuẩn `Hero ScaleY` & `Cam Dist` để kéo `ScreenH` từ `10.5%` về vùng chuẩn `[8.2%, 9.2%]`, sửa chữ `LÊN CẤP!` bị vẽ đè $2$ lớp, tách chùm số sát thương nổi (`FCT`) và tắt vòng vàng dưới chân Yasuo.

---

## PHẦN 0: LUẬT CHỐNG CHẠY GỘP & KHÓA AN TOÀN (`[AGENT-BOOT]`)

> **CHỈ THỊ BẮT BUỘC — ĐỌC KỸ TRƯỚC KHI CHẠY BẤT KỲ LỆNH NÀO:**
> 1. **TUYỆT ĐỐI KHÔNG TỰ Ý GỘP TASK:** Chỉ thực thi **duy nhất 1 nhiệm vụ** (`TASK-00`, `STEP-02`, hoặc `STEP-03`) mà người dùng vừa ra lệnh. Xong `PHASE A (AUDIT ONLY)` bắt buộc **DỪNG LẠI CHỜ `APPROVE`**. Không được tự nhảy sang bước kế tiếp.
> 2. **1 Task = 1 Nhánh Git (từ `STEP-02` trở đi):** Sau khi `TASK-00` hoàn tất commit mốc trên `main`, mọi task kế tiếp bắt buộc tách nhánh riêng (`fix/step-02-logic`, `fix/step-03-scale`) để `git diff --stat` luôn minh bạch và rollback trong $1$ giây.
> 3. **Khóa Trần Hiệu năng (`60 FPS Guardrail`):** Mọi thay đổi ở `STEP-02` và `STEP-03` tuyệt đối không được phá vỡ thành quả hiệu năng Wave 1. Cổng bắt buộc: `FPS` $\ge 60$ (`FrameTime` $\le 16.8\text{ ms}$), `Render3D_Ms` $\le 3.0\text{ ms}$, `UI_2D_Ms` $\le 1.5\text{ ms}$, `0` lỗi Console/Exception.
> 4. **Bảo toàn Kiến trúc Server-Authoritative & `TestBridge`:** Toàn bộ logic vị trí, hồi sinh, va chạm Trụ và AI lính của `STEP-02` phải xử lý tại lõi `shared/Moba.Simulation` (kèm unit test xUnit), không vá kiểu đánh lừa hiển thị chỉ trên Client. Không làm gãy `TestBridge` và `Playwright E2E`.
> 5. **Gói Bàn giao Kiểm duyệt (`Review Evidence Packet`):** Kết thúc `PHASE B` của mỗi nhiệm vụ, bắt buộc xuất đầy đủ báo cáo + số đo + ảnh PNG vào `artifacts/review/<TASK_ID>/`.

---

## PHẦN 1: `TASK-00` — KIỂM TOÁN FILE NẶNG, TẠO COMMIT MỐC & PRIVATE GITHUB REPO

### 1.1. Mục tiêu
Đóng gói trạng thái `60 FPS` hiện tại thành commit mốc chuẩn trên nhánh `main` (gắn tag `v0.1-perf-60fps`) và đẩy lên một kho **GitHub Private** để quản lý nhánh/diff an toàn cho các bước sửa Gameplay và đại tu HUD kế tiếp, đồng thời chặn tuyệt đối lỗi file $\ge 100\text{ MB}$ và rò rỉ thông tin nhạy cảm.

### 1.2. `[AGENT DIRECTIVE — TASK-00]`

* **`ALLOWED_FILES`:** `.gitignore` (chỉ bổ sung quy tắc bỏ qua file nặng/tham khảo, **CẤM xóa file thật trên ổ đĩa**).
* **`FROZEN_FILES`:** Toàn bộ mã nguồn C#, Shader, Unity Scene/Asset, `scripts/dev.ps1`, `server/Moba.Server/`.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY, CHƯA COMMIT / CHƯA TẠO REPO)`
1. Quét toàn bộ workspace (bỏ qua các mục đã nằm trong `.gitignore`) để liệt kê:
   * Mọi tệp có dung lượng $> 50\text{ MB}$ (đánh dấu cảnh báo đỏ các tệp $\ge 95\text{ MB}$ vì GitHub chặn tệp $\ge 100\text{ MB}$).
   * Tổng dung lượng của các thư mục tài nguyên gốc (`SummonersRift/`, `game model/`, `game sound/`, `video vfx/`) và phân loại rõ: thư mục nào **chỉ là nguồn tham khảo** (nên thêm vào `.gitignore`) vs thư mục nào **bắt buộc có trong repo** để Unity/Server build và chạy được game.
2. Quét rò rỉ bí mật trong `server/Moba.Server/` (`appsettings*.json`, `Program.cs`, biến môi trường): xác minh không có mật khẩu SQL Server thật, JWT production key hay API key nhạy cảm nào sắp bị commit.
3. Kiểm tra môi trường Git & GitHub CLI trên máy:
   * Chạy `git config user.name`, `git config user.email`.
   * Chạy `gh --version` và `gh auth status` để biết máy đã đăng nhập GitHub CLI sẵn chưa.
4. Xuất **Báo cáo Kiểm toán `TASK-00`** (danh sách file nặng, đề xuất cập nhật `.gitignore`, kết quả quét secrets, trạng thái `gh auth`, và tên đề xuất cho repo Private) rồi **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION (CHỈ CHẠY SAU KHI CÓ APPROVE)`
1. Cập nhật `.gitignore` đúng theo danh sách đã duyệt (tuyệt đối không xóa file tài nguyên gốc trên đĩa).
2. Kiểm tra lại `git status --short` và xác nhận $0$ tệp $\ge 95\text{ MB}$ nằm trong danh sách chuẩn bị stage.
3. Tạo commit mốc cục bộ trên nhánh `main` và gắn tag:
   ```powershell
   git branch -M main
   git add .
   git commit -m "chore(perf): baseline Unity 6 WebGL 60 FPS (Wave 1A-1D + FIX-01 Brotli)"
   git tag -a v0.1-perf-60fps -m "Baseline Unity 6 WebGL 60 FPS + Release Brotli verified"
   ```
4. Tạo & đẩy lên **Private GitHub Repo**:
   * **Nếu `gh auth status` đã đăng nhập:** Chạy lệnh tạo repo **BẮT BUỘC `--private`**:
     ```powershell
     gh repo create moba-web-unity6 --private --source=. --remote=origin --push
     git push origin --tags
     ```
   * **Nếu chưa đăng nhập `gh`:** Dừng ở bước commit + tag cục bộ, ghi rõ hướng dẫn $3$ lệnh `git remote add origin ...` để người dùng tự đẩy sau khi tạo repo Private trên web GitHub.
5. Xuất bằng chứng vào `artifacts/review/TASK-00-GIT/report.md` gồm: `git log -n 1 --stat`, `git tag -l`, `git remote -v` và xác nhận `Visibility: PRIVATE` (nếu đã tạo trên GitHub).

* **`FORBIDDEN ACTIONS`:**
  * **TUYỆT ĐỐI CẤM** tạo repo công khai (`--public`).
  * Không dùng `git push --force`.
  * Không xóa các tệp `.zip` hay thư mục asset gốc trên ổ đĩa.

* **`EXIT GATE [TASK-00]`:**
  * [ ] `git status` sạch (`working tree clean`), có commit mốc trên `main` và tag `v0.1-perf-60fps`.
  * [ ] $0$ tệp $\ge 95\text{ MB}$ trong lịch sử commit; $0$ secret production bị lộ.
  * [ ] Đã đẩy thành công lên GitHub **Private** repo (hoặc đã bàn giao sẵn nhánh cục bộ sạch nếu máy chưa đăng nhập `gh`).

---

## PHẦN 2: `STEP-02` (`LOGIC-01`) — KHÓA TỌA ĐỘ HỒI SINH, CHỐNG XUYÊN TRỤ & AI LÍNH

### 2.1. Thực trạng & Yêu cầu Kỹ thuật Chi tiết

1. **Khóa Hệ quy chiếu Hồi sinh Bệ Đá Cổ (`Blue Fountain`):**
   * *Thực trạng:* Đầu trận Yasuo đứng đúng tâm Bệ Đá Cổ ở `(121, 2, 11)` (`InFountain: True`), nhưng sau khi chết $1$ mạng, tọa độ `LastRespawn` bị lệch sang hệ quy chiếu khác.
   * *Yêu cầu:* Đồng bộ duy nhất $1$ nguồn tọa độ chuẩn `(121.0, 11.0)` (tương ứng `(121, 2, 11)` trên 3D) cho cả $3$ sự kiện: **`MatchStart`**, **`Respawn`** (sau khi hết thời gian đếm ngược tử vong) và **`RecallComplete`** (Biến Về hoàn tất). Xác minh `InFountain == true` ngay tại khung hình hồi sinh.

2. **Đẩy Tách Cứng Chống Xuyên Thân Trụ (`Hard Turret Collision`):**
   * *Thực trạng:* Tướng (Yasuo) có thể đi bộ hoặc lướt chiêu E lọt vào bên trong mô hình 3D thân Trụ; lính địch chồng lấn vào tâm chân Trụ.
   * *Yêu cầu:* Ở cuối mỗi tick mô phỏng ($30\text{ Hz}$) trong `Moba.Simulation` cho **mọi đơn vị di chuyển** (Tướng và Lính — bao gồm cả trong và ngay sau khi kết thúc lướt chiêu E), thực thi phép chiếu đẩy tách cứng `Circle-vs-StaticCircle` với mọi Trụ còn sống:
     $$\vec{d} = \vec{P}_{\text{unit}} - \vec{P}_{\text{turret}}, \quad r_{\min} = R_{\text{path, unit}} + R_{\text{path, turret}}$$
     Nếu $\|\vec{d}\| < r_{\min}$, cưỡng bức đẩy đơn vị ra sát mép ngoài:
     $$\vec{P}_{\text{unit}} \leftarrow \vec{P}_{\text{turret}} + \frac{\vec{d}}{\|\vec{d}\|} \cdot (r_{\min} + \epsilon), \quad \epsilon = 0.5\text{ Units}$$
     *(Xử lý trường hợp suy biến $\|\vec{d}\| < 10^{-4}$ bằng vector hướng lùi mặc định về phía Bệ Đá Cổ của đơn vị để tránh `NaN`).*
   * Đồng thời hiển thị vòng đẩy cứng `Turret.PathingRadius` (màu đỏ cam) khi bật phím **`F4`** để kiểm chứng trực quan.

3. **Sửa Lỗi Lính Xếp Hàng Cong Dọc Mép Ngoài Tầm Bắn Trụ Địch (`MinionAI`):**
   * *Thực trạng:* Khi không có lính địch cản đường, đàn lính xanh dừng lại xếp thành vòng cung dọc mép ngoài vòng tầm Trụ địch thay vì tiến thẳng vào đánh Trụ.
   * *Yêu cầu:* Sửa điều kiện chuyển trạng thái tiếp cận Trụ địch trong `MinionAI`: lính **không được dừng tại `TurretAttackRange`**, chỉ dừng khi khoảng cách tới tâm Trụ thỏa đúng tầm đánh của chính con lính đó:
     $$\|\vec{P}_{\text{minion}} - \vec{P}_{\text{turret}}\| \le R_{\text{attack, minion}} + R_{\text{gameplay, turret}}$$
     Kết hợp phân bổ góc tiếp cận hình quạt đều $\theta_k$ quanh Trụ (lính cận chiến áp sát vòng trong, lính đánh xa dàn cung vòng ngoài) để $100\%$ lính tràn vào tấn công Trụ đồng loạt.

### 2.2. `[AGENT DIRECTIVE — STEP-02]`

* **Nhánh Git bắt buộc:** Tạo nhánh `fix/step-02-logic` từ `main` trước khi sửa file.
* **`ALLOWED_FILES`:**
  * Các file xử lý Spawn/Respawn/Recall, va chạm Trụ (`Turret`), Lướt chiêu E (`Yasuo`) và `MinionAI` trong `shared/Moba.Simulation/`.
  * `tests/Moba.Simulation.Tests/` (bổ sung unit test mới cho cả $3$ lỗi trên).
  * `client/MobaClient/Assets/Scripts/Match/DebugTelemetryHarness.cs` (chỉ bổ sung vẽ vòng `F4 Turret.PathingRadius` và xác minh hiển thị `LastRespawn`).
* **`FROZEN_FILES`:** URP Assets, `WebGLPerfPreset.cs`, `Minimap.cs`, các file `.shader`, `MidLaneProps3D.cs`, `RiftEcology3D.cs`, `server/Moba.Server/Program.cs`, HUD UXML/USS.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Truy vết chính xác vị trí tính tọa độ `MatchStart`, `Respawn`, `RecallComplete` và nơi ghi `LastRespawn` lên `F3 Telemetry`.
2. Đọc mã nguồn xử lý va chạm đơn vị – Trụ và chuyển động lướt chiêu E trong `Moba.Simulation`; kiểm tra xem việc thêm đẩy tách cứng có ảnh hưởng đến tầm đánh thường hay kỹ năng lên Trụ không.
3. Đọc `MinionAI` để chỉ ra chính xác dòng điều kiện đang làm lính dừng sớm ở mép vòng tầm Trụ địch.
4. Xuất **Báo cáo Kiểm toán `STEP-02`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Triển khai $3$ bản sửa lỗi trong `Moba.Simulation` + vòng `F4` trên Client.
2. Viết ít nhất $3$ unit test mới trong `Moba.Simulation.Tests`:
   * `Respawn_And_Recall_AlwaysLandAtBlueFountainExactCoordinates`
   * `UnitMovement_And_YasuoDash_NeverPenetrateTurretPathingRadius`
   * `Minions_EnterTurretRange_AndStopAtMinionAttackRange`
3. Chạy trọn bộ kiểm thử: `dotnet test Moba.sln -c Release` (`208+/208+` Simulation + `67/67` Server), `scripts/dev.ps1 unity-test`, build WebGL (`-Profile Dev`) và chạy Playwright E2E GPU phần cứng (`1920x1080`).
4. Xuất Gói Bàn giao vào **`artifacts/review/STEP-02-LOGIC/`**:
   * `report.md` (có nguyên văn `git diff --stat` so với `main`, kết quả test, bảng Before/After).
   * `telemetry.json` & `console.log` (xác nhận `FPS` $\ge 60$, `0` lỗi Console).
   * $3$ ảnh `PNG` ($1920 \times 1080$):
     * `01_respawn_fountain_f3.png`: Sau khi cho Yasuo tử vong dưới trụ địch và hồi sinh — `F3` hiện `LastRespawn` khớp `(121, 11)` và `InFountain: True`.
     * `02_turret_collision_f4.png`: Mở `F4` thấy vòng đỏ cam quanh Trụ, Yasuo nhấp chuột/lướt E sát thân Trụ nhưng trượt mượt mép ngoài, không xuyên thân Trụ.
     * `03_minions_attack_turret_f4.png`: Mở `F4` thấy đàn lính xanh chủ động tiến sâu vào trong vòng tầm Trụ đỏ và đồng loạt tấn công Trụ.

* **`EXIT GATE [STEP-02]`:**
  * [ ] `F3` báo `LastRespawn` khớp `(121, 11)` và `InFountain: True` sau khi hồi sinh.
  * [ ] Không thể đi bộ hoặc lướt E xuyên vào thân Trụ; không phát sinh `NaN`.
  * [ ] $100\%$ lính tràn vào bên trong tầm Trụ địch và đánh Trụ đồng loạt.
  * [ ] Toàn bộ xUnit + Unity EditMode + Playwright `PASS`; **`FPS` $\ge 60$** (không tụt hiệu năng so với mốc `v0.1-perf-60fps`).

---

## PHẦN 3: `STEP-03` (`SCALE-02`) — HIỆU CHUẨN `ScreenH` & DỌN CHỮ ĐÈ / SỐ SÁT THƯƠNG

### 3.1. Thực trạng & Yêu cầu Kỹ thuật Chi tiết

Từ ảnh `F3 Profiler V2` tại mốc `v0.1-perf-60fps`, thông số hiện tại là:
`Hero ScaleY: 1.35 | ScreenH: 10.5% (Target 8.0-9.5%) | Cam: Pitch 56° FOV 42° Dist 20.4m`.

1. **Đưa `ScreenH` về đúng vùng chuẩn LMHT (`[8.2%, 9.2%]`):**
   * Hạ `yasuoVisualScaleMultiplier` từ `1.35` về **`1.20`** và kéo `Camera Distance` từ `20.4m` ra **`22.5m`** (giữ nguyên `Pitch` $56^\circ$, `FOV` $42^\circ$).
   * Căn lại `Overhead_UI_Socket` để thanh máu vẫn bám sát đỉnh đầu Yasuo (`healthbarHeadOffsetRatio = 0.16`), và giữ Yasuo cao hơn lính $\approx 1.5\times$.
2. **Sửa chữ `LÊN CẤP!` bị vẽ đè $2$ lớp lệch nhau:**
   * Truy vết nguồn sinh chữ `LÊN CẤP!` (loại bỏ lệnh gọi trùng lặp giữa UI Toolkit và World Text hoặc bóng đổ lệch offset); chỉ hiển thị duy nhất $1$ lớp sắc nét màu vàng kem `#F0E6D2` viền tối mảnh $1\text{px}$, bay thẳng lên và mờ dần trong $1.2\text{s}$.
3. **Tách chùm Số Sát Thương Nổi (`Floating Combat Text — FCT`):**
   * Áp dụng tỏa ngang ngẫu nhiên $\Delta X \in [-35\text{ px}, +35\text{ px}]$ và độ lệch dọc theo hàng đợi (`Vertical Stagger` $= +18\text{ px}$ khi có nhiều số bật ra trên cùng $1$ mục tiêu trong cửa sổ $0.2\text{s}$) để các con số sát thương liên hoàn không dính chùm vào nhau.
4. **Tắt Vòng tròn Vàng dưới chân Yasuo ở trạng thái thường:**
   * Đặt mặc định `showIdleYellowFootRing = false` khi đứng yên/di chuyển bình thường (chỉ hiển thị vòng định vị khi người chơi nhấn giữ phím `Space` căn Camera về tướng).

### 3.2. `[AGENT DIRECTIVE — STEP-03]`

* **Nhánh Git bắt buộc:** Sau khi `STEP-02` được duyệt và merge về `main`, tạo nhánh mới `fix/step-03-scale` từ `main`.
* **`ALLOWED_FILES`:**
  * Cấu hình/script điều chỉnh `Hero ScaleY`, `Camera Distance`, `Overhead_UI_Socket` và vòng định vị chân tướng (`Space`).
  * Hệ thống hiển thị chữ `LÊN CẤP!` và `FloatingCombatTextSpawner`.
* **`FROZEN_FILES`:** Toàn bộ `shared/Moba.Simulation/`, `Moba.Server`, hitbox vật lý (tuyệt đối không đổi bán kính hitbox khi đổi Visual Scale), URP Assets, `Minimap.cs`, các file `.shader`.

#### `PHASE A — MANDATORY AUDIT (READ-ONLY)`
1. Xác định chính xác nơi đọc `Hero ScaleY = 1.35`, `Camera Distance = 20.4m` và xác nhận việc đổi Visual Scale không làm thay đổi hitbox hay khoảng cách Raycast.
2. Truy vết $100\%$ nơi gọi hiển thị chữ `LÊN CẤP!` để chỉ ra nguyên nhân vẽ đè $2$ lớp.
3. Kiểm tra cơ chế sinh số sát thương nổi (`FCT`) hiện tại (có dùng Object Pool để đảm bảo $0$ GC không) và nơi vẽ vòng vàng dưới chân Yasuo.
4. Xuất **Báo cáo Kiểm toán `STEP-03`** và **DỪNG LẠI CHỜ `APPROVE`**.

#### `PHASE B — EXECUTION & REVIEW DELIVERABLES (SAU KHI CÓ APPROVE)`
1. Áp dụng đầy đủ $4$ hạng mục trên (giữ cơ chế Object Pool cho FCT để `UI_2D_Ms` $\le 1.5\text{ ms}$).
2. Chạy đầy đủ test tự động + Playwright E2E (`1920x1080`, GPU phần cứng).
3. Xuất Gói Bàn giao vào **`artifacts/review/STEP-03-SCALE/`**:
   * `report.md` (kèm nguyên văn `git diff --stat`), `telemetry.json`, `console.log`.
   * $3$ ảnh `PNG` ($1920 \times 1080$):
     * `01_scale_midlane_f3.png`: Yasuo đứng đường giữa cạnh lính, mở `F3` thấy `ScreenH` nằm trong `[8.2%, 9.2%]` (màu xanh lá), `Cam Dist: 22.5m`, không còn vòng vàng dưới chân khi không giữ `Space`.
     * `02_levelup_text_clean.png`: Chụp đúng khoảnh khắc bấm `+1 Cấp` trên Phòng Tập — chữ `LÊN CẤP!` sắc nét đúng $1$ lớp.
     * `03_fct_combat_spread.png`: Đánh liên hoàn (`AA + Q + E`) vào Hình Nộm & lính — các con số sát thương tách rời rõ ràng không đè chùm.

* **`EXIT GATE [STEP-03]`:**
  * [ ] `F3` báo `ScreenH` $\in [8.2\%, 9.2\%]$; thanh máu bám gọn đỉnh đầu; vòng vàng chân chỉ hiện khi giữ `Space`.
  * [ ] Chữ `LÊN CẤP!` chỉ còn $1$ lớp sắc nét; số sát thương nổi tách rời rõ ràng.
  * [ ] Toàn bộ xUnit + Unity EditMode + Playwright `PASS`; **`FPS` $\ge 60$**, `UI_2D_Ms` $\le 1.5\text{ ms}$, `0` lỗi Console.

---

## PHẦN 4: LỘ TRÌNH TIẾP THEO (GIAI ĐOẠN 3 — CHƯA TRIỂN KHAI TRONG FILE NÀY)

Ngay sau khi hoàn tất và merge `STEP-03` về `main` (gắn tag `v0.2-logic-scale`), dự án sẽ mở Giai đoạn 3 với $3$ bước thẩm mỹ chuẩn Liên Minh Huyền Thoại trên nền `60 FPS` đã khóa vững:
* **`STEP-04` (`HUD-OVERHAUL`):** Đại tu tổng quan HUD Hextech (thanh Nhịp Yasuo trắng bạc, thanh Vàng kim loại đen–đồng tối, khung viền vát $45^\circ$ $3$ lớp, $8$ icon bảng chỉ số mở rộng, và thước đo chồng ảnh `F5 35% Overlay`).
* **`STEP-05` (`ENV-POLISH`):** Hạ sắc xanh sáng bụi cỏ về rêu trầm cong tự nhiên, làm mềm đường ranh giới cửa sông góc trên-trái, làm mượt normal tán thông & vách đá.
* **`STEP-06` (`COLOR-CUSTOM`):** Hoàn thiện bảng $5$ thanh trượt chỉnh màu Custom + Chế độ Mù màu (`Colorblind Mode`) chỉ tác động lên thế giới 3D.

---

## PHẦN 5: BỘ LỆNH COPY-PASTE KÍCH HOẠT TỪNG BƯỚC CHO AI AGENT

Người dùng gửi kèm tệp này cho AI Agent và lần lượt dán từng lệnh dưới đây (chỉ sang lệnh kế tiếp khi Reviewer đã chốt `PASS` bước trước):

1. **Lệnh 1 — Bắt đầu `TASK-00` (Kiểm toán Git/GitHub — Chưa sửa file/Chưa commit):**
   > `Đọc tệp LoL_Phase2_Git_And_Gameplay_Runbook.md (Phần 0 và Phần 1: TASK-00). Chỉ chạy PHASE A (AUDIT ONLY) cho TASK-00, in Báo cáo Kiểm toán và dừng lại chờ APPROVE. Không tự ý sửa file, không commit, không tạo repo và không nhảy sang STEP-02.`

2. **Lệnh 2 — Duyệt `TASK-00` (Tạo Commit mốc & Private GitHub Repo):**
   > `APPROVE TASK-00 — Thực thi PHASE B của TASK-00: cập nhật .gitignore theo danh sách đã duyệt, tạo commit mốc trên nhánh main, gắn tag v0.1-perf-60fps và đẩy lên Private GitHub repo (nếu gh đã đăng nhập). Xuất báo cáo vào artifacts/review/TASK-00-GIT/report.md rồi DỪNG LẠI.`

3. **Lệnh 3 — Bắt đầu `STEP-02` (Kiểm toán Logic Hồi sinh / Chống xuyên Trụ / AI Lính):**
   > `Đọc Phần 0 và Phần 2 (STEP-02) của LoL_Phase2_Git_And_Gameplay_Runbook.md. Chỉ chạy PHASE A (AUDIT ONLY) cho STEP-02, in Báo cáo Kiểm toán và dừng lại chờ APPROVE. Không sửa file ở bước này.`

4. **Lệnh 4 — Duyệt `STEP-02` (Triển khai & Xuất Bằng chứng):**
   > `APPROVE STEP-02 — Tách nhánh fix/step-02-logic từ main, thực thi PHASE B của STEP-02, bổ sung đủ unit test xUnit, chạy toàn bộ test tự động + Playwright 1920x1080 và xuất trọn bộ bằng chứng vào artifacts/review/STEP-02-LOGIC/. DỪNG LẠI sau khi xuất xong.`

5. **Lệnh 5 — Bắt đầu `STEP-03` (Chỉ chạy sau khi đã duyệt & merge `STEP-02`):**
   > `Đọc Phần 0 và Phần 3 (STEP-03) của LoL_Phase2_Git_And_Gameplay_Runbook.md. Chỉ chạy PHASE A (AUDIT ONLY) cho STEP-03, in Báo cáo Kiểm toán và dừng lại chờ APPROVE.`

6. **Lệnh 6 — Duyệt `STEP-03` (Triển khai & Xuất Bằng chứng):**
   > `APPROVE STEP-03 — Tách nhánh fix/step-03-scale từ main, thực thi PHASE B của STEP-03, chạy toàn bộ test tự động + Playwright 1920x1080 và xuất trọn bộ bằng chứng vào artifacts/review/STEP-03-SCALE/.`