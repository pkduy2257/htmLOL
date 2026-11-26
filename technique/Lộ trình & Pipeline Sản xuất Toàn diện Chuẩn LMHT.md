# LỘ TRÌNH & PIPELINE SẢN XUẤT TOÀN DIỆN CHUẨN LIÊN MINH HUYỀN THOẠI (`v0.5` $\rightarrow$ `v2.0 GOLD MASTER`)

* **Mã tài liệu:** `LOL-MASTER-PIPELINE-V1`
* **Ngày lập:** `26/11/2026`
* **Tài liệu tiền đề liên kết:** `LoL_Visual_UI_UX_Upgrade_Spec.md` *(Phạm vi: `v0.4.2-alpha` $\rightarrow$ `v1.0 RC`)*
* **Nguyên tắc vận hành cốt lõi (Hard-Gate Policy):** Mọi giai đoạn đều bị khóa bởi **Điều kiện Thoát (Exit Criteria)** định lượng rõ ràng. Nếu bất kỳ tiêu chí `P0` (Bắt buộc) nào chưa đạt trạng thái `PASS` qua kiểm thử thực tế, **tuyệt đối không chuyển sang giai đoạn kế tiếp**, quay vòng sửa lỗi cho đến khi thỏa mãn $100\%$.

---

## TỔNG QUAN PIPELINE SẢN XUẤT LIỀN MẠCH (END-TO-END ARCHITECTURE)

```text
[PHASE 0: v0.5 -> v1.0 RC]  Nền tảng Visual, HUD Hextech, Scale 3D, Vật lý 2.5D & 60+ FPS
            │  (GATE 0: FPS >= 60, 0 lỗi UI/White Artifact/River, Physics 2.5D ổn định)
            ▼
[PHASE 1: v1.1]             Core Combat Engine, State Machine, Damage Pipeline & Bộ chiêu Yasuo
            │  (GATE 1: 0 lỗi kẹt trạng thái, 100% combo EQ/EQF/R chuẩn, sai số sát thương = 0)
            ▼
[PHASE 2: v1.2]             Hệ thống Kinh tế, Cửa hàng (Shop), Biến Về & Phòng Tập (Practice Tool)
            │  (GATE 2: Ghép đồ/Undo/Stat Recalc chính xác 100%, toàn bộ nút Phòng Tập thực thi đúng)
            ▼
[PHASE 3: v1.3]             Vòng lặp Trận đấu, Tuyến Công trình, Sương mù Tầm nhìn & Màn hình Phụ
            │  (GATE 3: Phá hủy tuyến tính đến Nexus nổ, Vision/Brush chuẩn, Tab/Ping/Esc hoàn chỉnh)
            ▼
[PHASE 4: v1.4]             Đối thủ Chiến thuật (Bot AI 1v1 Mid) &/hoặc Multiplayer Netcode
            │  (GATE 4: Bot đánh trọn trận 15 phút không kẹt/feed trụ; hoặc Ping/Sync ổn định)
            ▼
[PHASE 5: v1.5]             Âm thanh Không gian (Spatial Audio), VFX Chiều sâu & Game Feel
            │  (GATE 5: 100% hành động có SFX/VFX đồng bộ Camera, Audio Pool không rè/tràn voice)
            ▼
[PHASE 6: v2.0 GOLD]        Stress Test 30 Phút, Chống Memory Leak, Nén Asset & Đóng gói
               (GATE 6: 0 Memory Leak, Load Time chuẩn, Stress Test >= 60 FPS -> PHÁT HÀNH)
```

---

## GIAI ĐOẠN 0 (TIỀN ĐỀ NỐI TIẾP): `v0.5` $\rightarrow$ `v1.0 RC`
### Đóng băng Nền tảng Đồ họa, UI/UX, Scale 3D, Vật lý 2.5D & Hiệu năng

* **Phạm vi:** Thực thi trọn vẹn 5 mốc build (`v0.5`, `v0.6`, `v0.7`, `v0.8`, `v0.9–v1.0 RC`) đã đặc tả chi tiết trong tệp `LoL_Visual_UI_UX_Upgrade_Spec.md`.
* **Cách tiếp cận:** Sửa từ lõi xuống bề mặt (**Hiệu năng & Vật lý trước $\rightarrow$ Lỗi hiển thị thô $\rightarrow$ Scale/Camera $\rightarrow$ HUD $\rightarrow$ Sông & Ánh sáng**). Tuyệt đối không viết thêm tính năng gameplay mới khi FPS vẫn đang ở mức `3 - 4`.

#### Điều kiện Thoát Bắt buộc — `EXIT GATE 0`
- [ ] **Hiệu năng:** Đạt ổn định $\ge 60\text{ FPS}$ (Frame time $\le 16.6\text{ms}$) khi $2$ đợt lính ($12 - 14$ con) giao tranh dưới trụ đang bắn.
- [ ] **Vật lý 2.5D:** Gỡ bỏ $100\%$ `Rigidbody` 3D; mô phỏng $100\%$ trên `(X, Z)` bằng `3-Radius` + `Spatial Hash Grid`; lính sinh đúng $6$ con/$30\text{s}$ và tản hình quạt quanh trụ, không xếp hàng dọc.
- [ ] **Lỗi hiển thị:** `Hit Flash` không biến mô hình thành trắng bệt; vòng tầm trụ ruột trong suốt $100\%$; trụ bắn quả cầu đạn đạo 3D; số sát thương nổi không chồng đè.
- [ ] **Tỷ lệ 3D & Thanh máu:** Yasuo chiếm $7.5\% - 9.0\%$ chiều cao màn hình $16:9$ (cao hơn lính $\approx 1.5\times$); thanh máu bám sát đỉnh đầu ($15\% - 20\%$ chiều cao mô hình), vạch chia chuẩn $100/1000\text{ HP}$.
- [ ] **HUD & Môi trường:** Khung Hextech liền khối; tổng số chấm kỹ năng $\le$ cấp tướng; bảng mở rộng trượt trái (không hiện `EN/5` trên Yasuo); mặt sông trong suốt thấy đáy sỏi đá & `Caustics`; không còn mảng đen kịt `#000000` trên tường đá/bệ trụ.

---

## GIAI ĐOẠN 1: `v1.1` — CORE COMBAT ENGINE & BỘ KỸ NĂNG YASUO CHUẨN 100%

### 1.1. Cách tiếp cận Kỹ thuật (Architecture & Approach)
* **Vòng lặp Mô phỏng Cố định (`Fixed Tick Simulation`):** Toàn bộ logic chiến đấu, hồi chiêu, thời gian tồn tại buff và kiểm tra va chạm đạn đạo chạy trên bước thời gian cố định $30\text{Hz}$ ($\Delta t = 33.33\text{ms}$), tách biệt hoàn toàn với tốc độ khung hình Render (`60/144Hz`) để đảm bảo tính nhất quán trên mọi cấu hình máy.
* **Bộ đệm Đầu vào (`Input Buffering`):** Lưu giữ lệnh kỹ năng/đánh thường bấm sớm trong cửa sổ $150\text{ms} - 200\text{ms}$ trước khi kết thúc hoạt ảnh hiện tại để combo mượt tay, không bị "nuốt phím".
* **Kiến trúc Trạng thái (`Finite State Machine`):** Mỗi đơn vị chỉ ở $1$ trạng thái hành động chính tại một thời điểm (`Idle`, `Moving`, `AttackWindup`, `AttackBackswing`, `Casting`, `Dashing`, `Channeling`, `Dead`), có bảng ma trận quyền ưu tiên ngắt trạng thái (`Interrupt Matrix`).

### 1.2. Triển khai Chi tiết Từng Ngóc Ngách

#### A. Chu kỳ Đòn đánh thường (`Auto-Attack Lifecycle` & `Orb-Walking`)
1. **Pha 1 – `Windup` (Vung vũ khí):** Thời gian vung tính theo tỷ lệ chuẩn của tướng:
   $$T_{\text{windup}} = \frac{T_{\text{base\_windup}}}{1 + \text{BonusAS} \times \text{WindupMod}}$$
   Nếu người chơi ra lệnh di chuyển trong pha này, đòn đánh bị **hủy hoàn toàn** (không gây sát thương, không tốn cooldown đánh).
2. **Pha 2 – `Release` (Điểm tung đòn):** Ngay tại khung hình kết thúc `Windup`, hệ thống thực thi gây sát thương (cận chiến) hoặc sinh đạn đạo đuổi mục tiêu (đánh xa), đồng thời kích hoạt bộ đếm hồi đòn đánh $T_{\text{attack}} = 1 / \text{CurrentAS}$.
3. **Pha 3 – `Backswing` (Thu vũ khí):** Cho phép người chơi **hủy động tác thừa ngay lập tức** bằng lệnh di chuyển hoặc tung kỹ năng (`Animation Canceling / Orb-walking`) mà không làm mất đòn đánh vừa tung ra.

#### B. Đường ống Tính Sát thương Chuẩn LMHT (`Damage Calculation Pipeline`)
Mọi nguồn sát thương đều đi qua $1$ hàm duy nhất theo đúng thứ tự $6$ bước:
1. **Sát thương Gốc (`Raw Damage`):** $\text{Base} + \text{AD/AP Scaling}$.
2. **Chí mạng (`Critical Strike`):** Nếu là đòn đánh/Q Yasuo chí mạng, nhân với hệ số $\text{CritMultiplier}$ (chuẩn $1.75\times$; với nội tại Yasuo giảm $10\%$ sát thương chí mạng theo quy chuẩn tướng).
3. **Xuyên Giáp / Kháng Phép (`Penetration Order`):** Áp dụng đúng thứ tự LMHT: *Giảm chỉ số thẳng $\rightarrow$ Giảm phần trăm $\rightarrow$ Xuyên phần trăm (ví dụ buff $+50\%$ xuyên giáp cộng thêm từ R Yasuo) $\rightarrow$ Sát lực / Xuyên thẳng*.
4. **Giảm trừ Phòng thủ (`Mitigation`):** Với $R_{\text{eff}}$ là Giáp hoặc Kháng phép hiệu dụng sau xuyên (không áp dụng cho Sát thương Chuẩn):
   $$\text{Multiplier} = \begin{cases} \frac{100}{100 + R_{\text{eff}}} & \text{nếu } R_{\text{eff}} \ge 0 \\ 2 - \frac{100}{100 - R_{\text{eff}}} & \text{nếu } R_{\text{eff}} < 0 \end{cases}$$
5. **Hấp thụ Lá chắn (`Shield Absorption Order`):** Trừ vào lá chắn theo thứ tự: *Lá chắn theo hệ sát thương (Phép/Vật lý) $\rightarrow$ Lá chắn thường sắp hết hạn nhất $\rightarrow$ Lá chắn thường còn lại*. Phần dư mới trừ vào Máu thực (`CurrentHP`).
6. **Kích hoạt Hậu sát thương (`On-Hit / On-Damage Hooks`):** Tính Hút máu (`Life Steal`), Kích hoạt lá chắn nội tại *Quyết Tâm*, cập nhật `Damage Trail`, `Hit Flash` và `Floating Combat Text`.

#### C. Chi tiết Nghiệp vụ Bộ Kỹ năng Yasuo (Edge-Case Complete)
* **Nội tại — *Đạo của Lãng Khách*:**
  * *Ý Chí:* Tích $100\%$ thanh *Nhịp (`Flow`)* dựa trên quãng đường di chuyển thực tế trên mặt phẳng `(X, Z)` (không tích khi đứng yên). Khi đầy $100\%$ và nhận sát thương từ **Tướng địch hoặc Quái rừng** (không kích hoạt bởi đòn đánh của lính hoặc trụ? *Lưu ý chuẩn LMHT:* Đòn đánh lính/trụ vẫn kích hoạt phá lá chắn nếu gây sát thương lên Yasuo; đòn đánh gây sát thương sẽ lập tức dựng lá chắn hấp thụ **chính đòn đánh đó** trong $1.0\text{s}$ rồi rút sạch thanh Nhịp về $0\%$).
  * *Ý Định:* Nhân đôi tỉ lệ chí mạng từ trang bị (vượt quá $100\%$ quy đổi sang SMCK cộng thêm).
* **Chiêu Q — *Bão Kiếm* (`Q1 / Q2 / Q3`):**
  * Hồi chiêu gốc $4.0\text{s}$ và thời gian vận (`Cast Time`) $0.35\text{s}$ giảm tuyến tính theo Tốc độ đánh cộng thêm (tối đa giảm $67\%$ chạm sàn $1.33\text{s}$ và $0.133\text{s}$).
  * Trúng ít nhất $1$ mục tiêu tích $1$ cộng dồn *Tụ Bão* tồn tại $6.0\text{s}$; đủ $2$ cộng dồn chuyển thành **Q3 (Lốc Xoáy)** phóng đạn đạo đi xuyên lính, hất tung (`Airborne`) $0.9\text{s}$. Áp dụng hiệu ứng đòn đánh (`On-Hit`) lên mục tiêu đầu tiên trúng phải và có thể chí mạng.
* **Chiêu W — *Tường Gió*:**
  * Triển khai một đoạn thẳng chắn 2D di chuyển tiến về phía trước một đoạn ngắn rồi đứng yên $4.0\text{s}$.
  * Mọi đối tượng mang cờ `IsProjectile = true` của phe địch cắt ngang đoạn thẳng này (kiểm tra bằng giao cắt 2 đoạn thẳng 2D) bị **hủy tức thì** kèm hiệu ứng tan biến. **Miễn trừ tuyệt đối:** Đạn của Trụ phòng thủ và kỹ năng không phải đạn đạo (tia sét, vùng nổ dưới đất) đi xuyên bình thường.
* **Chiêu E — *Quét Kiếm*:**
  * Lướt một khoảng cố định ($475\text{ Units}$) xuyên qua mục tiêu địch, tốc độ lướt tỉ lệ thuận với Tốc độ di chuyển hiện tại.
  * Gắn **Vòng hồi chiêu nội tại trên mục tiêu** ($10/9/8/7/6\text{s}$ theo cấp chiêu E) — không thể lướt lại mục tiêu đang có vòng.
  * **Combo `E + Q` (Bắt buộc):** Nếu bấm `Q` trong $0.5\text{s}$ cuối của cú lướt `E`, kỹ năng Q được đưa vào hàng đợi và kích hoạt dạng **chém vòng tròn ($R = 215\text{ Units}$)** quanh Yasuo ngay khi kết thúc lướt (nếu đang là Q3 sẽ hất tung toàn bộ địch trong vòng). Hỗ trợ **`E + Q + Flash`:** Nếu dùng Tốc Biến ngay khung hình cuối cú lướt, tâm vòng chém Q dịch chuyển theo tọa độ mới sau Flash.
* **Chiêu R — *Trăn Trối*:**
  * Chỉ sáng biểu tượng và cho phép kích hoạt khi tồn tại ít nhất $1$ **Tướng địch** mang trạng thái `Airborne` trong bán kính $1400\text{ Units}$.
  * Tự động chọn mục tiêu bị hất tung gần con trỏ chuột nhất; dịch chuyển Yasuo ra phía sau mục tiêu (ưu tiên chọn góc **ngoài tầm bắn trụ địch** nếu có thể); giữ tất cả tướng địch bị hất tung trong bán kính $400\text{ Units}$ quanh mục tiêu trên không thêm $1.0\text{s}$; hồi đầy $100\%$ thanh Nhịp ngay lập tức và cấp buff $+50\%$ Xuyên giáp cộng thêm cho đòn chí mạng trong $15\text{s}$.

#### D. Hệ thống Khống chế (`CC & Status Effect Manager`)
* Phân tách rõ nhóm CC chịu ảnh hưởng của Kháng hiệu ứng (`Tenacity` — Choáng, Trói, Làm chậm, Câm lặng) và nhóm **miễn nhiễm Kháng hiệu ứng** (`Airborne / Knockup`, `Suppression`).
* Tự động đồng bộ nhãn CC lớn nhất đang tồn tại lên `CC Progress Bar` trên đầu nhân vật.

### 1.3. Điều kiện Thoát Bắt buộc — `EXIT GATE 1`
- [ ] **Orb-walking:** Hủy `Windup` thành công không gây sát thương; hủy `Backswing` bằng lệnh di chuyển cắt gọn hoạt ảnh thừa $100\%$ mượt mà.
- [ ] **Sai số Toán học:** Kiểm thử tự động (Unit Test) $10$ kịch bản sát thương (thường, chí mạng, có giáp, có xuyên giáp R, có lá chắn) đạt sai số $= 0$ (hoặc làm tròn chuẩn $\pm 0.5\text{ HP}$).
- [ ] **Combo Yasuo:** Thực hiện thành công liên tiếp $10/10$ lần các chuỗi: `Q1 → Q2 → Q3`, `E + Q`, `E + Q3 + R`, `E + Q + Flash` mà không bị kẹt trạng thái (`Stuck State`) hay kẹt vào tường.
- [ ] **Tường Gió:** Chặn $100\%$ đạn lính đánh xa địch; để lọt $100\%$ đạn trụ địch.
- [ ] **Ổn định Khung hình:** Không tụt dưới `60 FPS` khi spam combo `E + Q3` vào giữa $12$ con lính.

---

## GIAI ĐOẠN 2: `v1.2` — KINH TẾ, CỬA HÀNG (`SHOP`), BIẾN VỀ & PHÒNG TẬP

### 2.1. Cách tiếp cận Kỹ thuật
* **Cơ sở dữ liệu Trang bị (`Data-Driven Item Registry`):** Lưu toàn bộ định nghĩa trang bị dưới dạng JSON/Config (`id`, `name`, `cost`, `recipeIds[]`, `stats{}`, `uniquePassives[]`, `iconPath`) để dễ mở rộng mà không sửa code lõi.
* **Mẫu Thiết kế `Command Pattern` cho Hoàn tác (`Undo`):** Mọi giao dịch Mua/Bán trong một lần đứng ở Bệ Đá Cổ được đẩy vào một `TransactionStack`. Ngay khi tướng rời vùng Bệ Đá Cổ, gây sát thương, nhận sát thương hoặc kích hoạt trang bị, xóa sạch `TransactionStack` (vô hiệu hóa nút `Undo` chuẩn LMHT).
* **Tái tính toán Chỉ số tập trung (`Dirty-Flag Stat Pipeline`):** Khi mua/bán đồ, lên cấp hoặc nhận/mất buff, bật cờ `IsStatsDirty = true` để tính lại toàn bộ chỉ số $1$ lần duy nhất trong tick đó và bắn sự kiện cập nhật HUD `Stats Panel` + hồi chiêu Q/E.

### 2.2. Triển khai Chi tiết Từng Ngóc Ngách

#### A. Kinh tế Vàng & Kinh nghiệm (`Gold & XP System`)
* **Vàng tự động:** Bắt đầu từ mốc `01:50`, cộng đều $20.4\text{ vàng} / 10\text{s}$.
* **Vàng & XP Hạ gục Lính:**
  * Lính cận chiến: $+21\text{g}$ (last-hit), $+60.45\text{ XP}$ (trong tầm $1400\text{ Units}$).
  * Lính đánh xa: $+14\text{g}$, $+29.76\text{ XP}$.
  * Lính xe pháo: $+60\text{g}$ (tăng dần theo thời gian trận), $+93\text{ XP}$.
* **Lớp Giáp Trụ (`Turret Plates`):** Mỗi khi phá $1$ trong $5$ vạch giáp trụ trước phút `14:00`, cộng $+125\text{g}$ (chia đều cho tướng đồng minh trong bán kính $1200\text{ Units}$), kích hoạt Biểu ngữ giữa màn hình và tăng tạm thời chỉ số phòng thủ trụ (`Bulwark`). Sau `14:00`, giáp trụ biến mất.

#### B. Cửa hàng Trang bị (`Item Shop UI & Logic` — Phím `P`)
* **Danh mục Chuẩn Khởi đầu (Tối thiểu 20–25 trang bị cốt lõi cho Yasuo & Mid Lane):** Gồm đồ khởi đầu (*Kiếm Doran*, *Bình Máu*), mảnh ghép (*Kiếm Dài*, *Dao Găm*, *Áo Choàng Tím*, *Gươm Vô Danh*, *Cuốc Chim*, *Kiếm B.F*), giày (*Giày Thường*, *Giày Cuồng Nộ*, *Giày Thép Gai*) và trang bị lớn (*Vô Cực Kiếm*, *Nỏ Tử Thủ*, *Gươm Suy Vong*, *Huyết Kiếm*, *Móc Diệt Thủy Quái*).
* **Thuật toán Cây Ghép Đồ Đệ quy (`Recursive Recipe Cost`):** Khi xem một trang bị lớn, hệ thống tự động quét $6$ ô túi đồ hiện tại, trừ chính xác giá của các mảnh đã sở hữu để hiển thị **Giá ghép thực tế**; khi bấm mua, tự động thay thế các mảnh nguyên liệu bằng trang bị hoàn chỉnh.
* **Giới hạn Vùng Mua & Bán:** Chỉ cho phép Mua/Bán/Undo khi đứng trong vùng `FountainZone` của Bệ Đá Cổ; bán lại nhận $70\%$ giá gốc (hoặc $40\%$ với đồ khởi đầu/tiêu thụ). Tự động kích hoạt nội tại duy nhất (`Unique Passive`) không cộng dồn khi mua 2 món trùng tên.

#### C. Cơ chế Biến Về (`Recall` — Phím `B`) & Hồi phục Bệ Đá Cổ
* Vận sức trong $8.0\text{s}$, hiển thị thanh tiến trình màu xanh lam phía trên cụm kỹ năng và vòng tròn ma pháp dưới chân Yasuo.
* **Quy tắc Ngắt Chuẩn LMHT:** Tự động hủy nếu người chơi di chuyển, tung chiêu hoặc **nhận sát thương trừ vào Máu thực** *(Lưu ý chuẩn 100%: Nếu sát thương bị hấp thụ hoàn toàn bởi Lá chắn nội tại Yasuo và không chạm vào máu thực, Biến Về KHÔNG bị ngắt)*.
* Khi đứng trên Bệ Đá Cổ, hồi nhanh $10.4\%$ Máu tối đa mỗi giây.

#### D. Kích hoạt Toàn bộ Bảng Phòng Tập (`Practice Tool Controls`)
Nối sự kiện thực thi thật cho toàn bộ bảng công cụ cạnh trái (`PHÒNG TẬP`):
1. `Tự động hồi chiêu` (Toggle: mọi kỹ năng & phép bổ trợ đặt CD về $0.5\text{s}$).
2. `Tự động hồi Máu/Nhịp` (Toggle).
3. `Cộng +1000 Vàng` & `Tăng +1 Cấp độ` (tối đa cấp $18$).
4. `Dịch chuyển tới vị trí con trỏ` (`Shift + S`).
5. `Triệu hồi Hình nộm Địch` (tối đa $4$ con, kèm nút `Cộng +10 Giáp/Kháng phép` và `Xóa toàn bộ Hình nộm`).
6. `Bật/Tắt Sinh Lính`, `Tua nhanh +30 giây`, `Đặt lại Trận đấu` (reset toàn bộ trụ, lính, vàng, cấp độ về `00:00`).

### 2.3. Điều kiện Thoát Bắt buộc — `EXIT GATE 2`
- [ ] **Cửa hàng & Ghép đồ:** Mua mảnh $\rightarrow$ Ghép đồ lớn trừ đúng giá tiền; mua *Vô Cực Kiếm* + *Áo Choàng Tím* đẩy Tỉ lệ chí mạng Yasuo lên đúng $100\%$ trên `Stats Panel`; mua *Giày Cuồng Nộ* làm giảm hồi chiêu Q hiển thị trên Tooltip ngay lập tức.
- [ ] **Quy tắc Undo:** Nút `Undo` hoàn trả $100\%$ tiền và khôi phục nguyên trạng túi đồ khi ở trong Bệ Đá Cổ; tự động khóa mờ ngay lập tức khi bước ra khỏi Bệ Đá Cổ hoặc nhận/gây sát thương.
- [ ] **Biến Về:** Vận đủ $8.0\text{s}$ đưa tướng về chính xác tâm Bệ Đá Cổ; nhận sát thương xuyên qua lá chắn sẽ hủy ngay lập tức; sát thương bị lá chắn hấp thụ $100\%$ không hủy Biến Về.
- [ ] **Phòng Tập:** $100\%$ các nút trong bảng Phòng Tập thực thi chính xác không phát sinh lỗi `NullReference` khi bấm liên tục hoặc Reset trận.

---

## GIAI ĐOẠN 3: `v1.3` — VÒNG LẶP TRẬN ĐẤU, CÔNG TRÌNH, TẦM NHÌN & MÀN HÌNH PHỤ

### 3.1. Cách tiếp cận Kỹ thuật
* **Hệ thống Sự kiện Trung tâm (`Global Event Bus`):** Các sự kiện lớn (`OnUnitKilled`, `OnTurretDestroyed`, `OnInhibitorDestroyed`, `OnGameEnded`) được phát tán qua Event Bus để đồng bộ hóa đồng thời *Kill Feed*, *Biểu ngữ giữa màn hình*, *Minimap*, *Bảng điểm `Tab`* và *Âm thanh thông báo*.
* **Lưới Tầm nhìn Hai Chiều (`2D Raycast / Shadowcasting Vision Grid`):** Tính toán tầm nhìn theo từng ô lưới `NavGrid` kết hợp danh sách tường và bụi cỏ, cập nhật ở tần suất $10\text{Hz} - 15\text{Hz}$ rồi làm mượt (`Temporal Smoothing + Gaussian Blur`) để vẽ Sương mù Chiến tranh cả trên nền 3D lẫn Minimap.

### 3.2. Triển khai Chi tiết Từng Ngóc Ngách

#### A. Tuyến Phá hủy Công trình & Điều kiện Kết thúc Trận
1. **Đồ thị Phụ thuộc Công trình (`Structure Dependency Graph`):**
   * Trụ 2 đường giữa bị khóa `Invulnerable` cho tới khi Trụ 1 bị phá.
   * Trụ 3 (Trụ Nhà Lính) bị khóa cho tới khi Trụ 2 bị phá.
   * **Nhà Lính (`Inhibitor`)** chỉ nhận sát thương khi Trụ 3 bị phá. Khi Nhà Lính bị phá: sinh thêm **$1$ Lính Siêu Cấp (`Super Minion`)** mỗi đợt trong đường đó, đồng thời bắt đầu đếm ngược **$5\text{ phút}$ (`300s`)** để tự động hồi sinh.
   * **2 Trụ Nhà Chính (`Nexus Turrets`)** mở khóa khi có ít nhất $1$ Nhà Lính bị phá; **Nhà Chính (`Nexus`)** chỉ nhận sát thương khi cả $2$ Trụ Nhà Chính đều sập.
2. **Trình tự Kết thúc Trận (`Endgame Sequence`):** Khi Máu `Nexus` về `0`, khóa toàn bộ điều khiển của người chơi, tự động lia mượt Camera về tâm `Nexus`, kích hoạt hoạt ảnh nổ vỡ + sóng xung kích, làm mờ nhẹ màn hình và hiển thị biểu ngữ **`CHIẾN THẮNG` / `THẤT BẠI`** kèm nút `Tiếp tục` (Chơi lại / Về sảnh).

#### B. Hệ thống Tầm nhìn, Bụi cỏ & Mắt Xanh (`Vision & Fog of War`)
* **Bán kính Tầm nhìn Chuẩn:** Tướng = $1350\text{ Units}$; Lính = $1200\text{ Units}$; Trụ = $1095\text{ Units}$; Mắt Xanh = $900\text{ Units}$.
* **Quy tắc Bụi cỏ (`Brush Rules`):**
  * Đơn vị đứng bên ngoài không thể nhìn thấy đơn vị bên trong bụi cỏ (trừ khi có đồng minh hoặc Mắt Xanh đặt bên trong bụi cỏ đó).
  * Đơn vị đứng bên trong bụi cỏ nhìn thấy rõ bên ngoài; mô hình tự chuyển sang bán trong suốt (`Alpha = 0.55`) để báo hiệu đang ẩn nấp.
  * **Lộ diện khi tấn công:** Nếu đơn vị trong bụi cỏ tung đòn đánh thường lên kẻ địch ngoài bụi, toàn bộ bụi cỏ tạm thời bị lộ diện trong $4.5\text{s}$.
* **Hồi sinh Tướng (`Death & Respawn`):** Khi tướng tử vong, chuyển màn hình sang bộ lọc trắng đen nhẹ (`Desaturation`), hiện bảng đếm ngược hồi sinh trên khung chân dung và cạnh trái, tự động hồi sinh tại Bệ Đá Cổ khi hết giờ.

#### C. Hệ thống Màn hình Phụ Chuẩn LMHT
* **Bảng điểm (`Scoreboard` — Nhấn giữ `Tab`):** Khung Hextech tối bán trong suốt chính giữa màn hình, chia đối xứng $2$ đội (Xanh trái – Đỏ phải), hiển thị: Chân dung + Cấp độ, Phép bổ trợ, K/D/A, Chỉ số lính (`CS`), $6$ ô Trang bị + Phụ kiện, và tổng Vàng/Trụ/Rồng/Baron của 2 đội.
* **Vòng Ping Thông minh (`Smart Ping Wheel` — Giữ `Alt` hoặc `G` + Kéo chuột):** $4$ hướng cơ bản (*Nguy hiểm*, *Đang tới*, *Mất tích*, *Hỗ trợ*) kèm biểu tượng 3D trên mặt đất, gợn sóng màu trên Minimap, âm thanh đặc trưng và bộ giới hạn chống spam (tối đa $6$ ping liên tiếp trước khi khóa $5\text{s}$).
* **Khung Chat (`Enter`) & Nhật ký Hạ gục (`Kill Feed`):** Khung chat góc dưới-trái tự mờ sau $8\text{s}$ không có tin mới; Kill Feed trượt từ cạnh phải khi có hạ gục/phá trụ.
* **Menu Cài đặt (`Esc`):** Cho phép đổi chế độ dùng chiêu (*Dùng nhanh*, *Dùng nhanh có chỉ báo*, *Dùng thường*), đổi phím tắt, bật/tắt Khóa Camera (`Y`), chỉnh âm lượng SFX/Music/Voice và bật/tắt `Colorblind Mode`.

### 3.3. Điều kiện Thoát Bắt buộc — `EXIT GATE 3`
- [ ] **Tuyến Công trình:** Thử tấn công Trụ 2 khi Trụ 1 còn sống bị chặn $100\%$ (`Miễn nhiễm`); đẩy trọn tuyến Trụ 1 $\rightarrow$ Trụ 2 $\rightarrow$ Trụ 3 $\rightarrow$ Nhà Lính (sinh Lính Siêu Cấp) $\rightarrow$ 2 Trụ Nhà Chính $\rightarrow$ Nổ `Nexus` hiển thị màn hình `CHIẾN THẮNG` mượt mà.
- [ ] **Tầm nhìn & Bụi cỏ:** Lính/Địch đứng ngoài bụi không nhìn thấy/không khóa mục tiêu Yasuo đứng trong bụi; cắm Mắt Xanh vào bụi lập tức soi sáng; đánh từ trong bụi làm lộ diện đúng quy tắc.
- [ ] **Màn hình phụ:** Nhấn giữ `Tab` mở/đóng tức thì không tụt FPS; Ping $4$ hướng đồng bộ chính xác trên mặt đất và Minimap; đổi giữa *Quick Cast* và *Normal Cast* trong menu `Esc` có hiệu lực ngay lập tức.

---

## GIAI ĐOẠN 4: `v1.4` — ĐỐI THỦ CHIẾN THUẬT (`BOT AI`) &/HOẶC KIẾN TRÚC MẠNG (`MULTIPLAYER`)

*Tùy định hướng sản phẩm để thực thi **Nhánh A trước** (bắt buộc để có trải nghiệm chơi trọn vẹn độc lập), sau đó mở rộng sang **Nhánh B** nếu hỗ trợ chơi mạng.*

### 4.1. Nhánh A — Hệ thống Bot AI Đi đường Giữa (Utility AI / Behavior Tree)
* **Cách tiếp cận:** Thay vì lập trình `if-else` cứng nhắc, sử dụng **Utility AI** chấm điểm trọng số cho $5$ nhóm hành vi mỗi $200\text{ms}$ ($5\text{Hz}$) để Bot phản ứng tự nhiên như người chơi thật:
  1. **Sinh tồn & Tránh Trụ (Ưu tiên cao nhất):** Lập tức lùi ra khỏi tầm trụ địch nếu không có lính đồng minh tank trụ; nhận diện vector đạn đạo lốc `Q3` của Yasuo và bước vuông góc để né.
  2. **Last-Hit Lính:** Quét danh sách lính địch trong tầm, dự đoán lượng máu mất từ đạn lính đồng minh đang bay để tung đòn kết liễu khi $\text{HP}_{\text{minion}} \le \text{Bot\_AD}$.
  3. **Giữ Khoảng cách & Cấu rỉa (`Spacing & Trading`):** Duy trì khoảng cách ở mép tầm đánh/tầm kỹ năng; tung chiêu cấu rỉa khi người chơi bước lên ăn lính xe pháo.
  4. **Quản lý Tài nguyên & Biến Về:** Khi máu dưới $25\%$ hoặc tích đủ vàng mua trang bị lớn, lùi về sau trụ an toàn, vận `Biến Về (B)` và tự động mua đồ theo danh sách đề xuất (`Build Path`).
  5. **Phản ứng Giao tranh (`All-in`):** Tính toán tổng sát thương dồn (`Lethal Check`) để quyết định lao lên kết liễu bằng Thiêu Đốt hoặc lùi phòng thủ.

### 4.2. Nhánh B — Kiến trúc Chơi mạng (`Authoritative Multiplayer Netcode` — Tùy chọn Mở rộng)
* **Cách tiếp cận:** Tách biệt hoàn toàn `Core Simulation` (chạy trên Server ở $30\text{Hz}$) và `Presentation Layer` (Render/Audio trên Client):
  * **Client-Side Prediction & Server Reconciliation:** Client dự đoán bước di chuyển ngay khi nhấp chuột phải để không cảm thấy trễ, sau đó đối chiếu và sửa lệch mượt theo gói tin xác thực từ Server.
  * **Entity Interpolation:** Đệm trạng thái của các đơn vị khác trễ $66\text{ms} - 100\text{ms}$ để nội suy chuyển động mượt mà dù mạng chập chờn.
  * **Delta Compression:** Chỉ gửi những thuộc tính thay đổi (vị trí, máu, trạng thái chiêu) thay vì toàn bộ trạng thái thế giới mỗi tick.

### 4.3. Điều kiện Thoát Bắt buộc — `EXIT GATE 4`
- [ ] **Nhánh A (Bot AI):** Cho Bot đấu 1v1 với người chơi trong $15$ phút liên tục: Bot tự ăn được tối thiểu $40\%$ số lính, **không bao giờ tự lao vào chết dưới trụ khi không có lính**, biết né lốc Q3, biết Biến Về khi thấp máu và mua đủ ít nhất $1$ trang bị lớn.
- [ ] **Nhánh B (Nếu triển khai Multiplayer):** $2$ Client kết nối vào cùng phòng đấu, mô phỏng độ trễ mạng giả lập (`Simulated Latency = 80ms`, `Packet Loss = 2%`) vẫn di chuyển, tung combo `E + Q3 + R` và đồng bộ máu/vàng chính xác $100\%$ không bị giật lùi (`Rubber-banding`).

---

## GIAI ĐOẠN 5: `v1.5` — ÂM THANH KHÔNG GIAN (`SPATIAL AUDIO`), VFX CHIỀU SÂU & GAME FEEL

### 5.1. Cách tiếp cận Kỹ thuật
* **Camera-Centric Audio Spatialization:** Đặt `AudioListener` bám theo **tọa độ tâm Camera chiếu xuống mặt đất** (không gắn trên mô hình tướng). Mọi SFX chiến đấu tính suy giảm âm lượng theo khoảng cách tới tâm Camera và phân kênh Trái/Phải (`Stereo Panning`) để người chơi lia camera tới đâu nghe rõ giao tranh tại đó.
* **Audio Pooling & Dynamic Mixing:** Giới hạn số lượng kênh âm thanh đồng thời (tối đa $32$ voices) với độ ưu tiên: *Âm thanh kỹ năng/cảnh báo trụ của bản thân $>$ Giao tranh tướng $>$ Lính & Môi trường*, áp dụng `Sidechain Ducking` hạ nhẹ nhạc nền khi có giọng thông báo (`Announcer VO`).
* **VFX 3 Nhịp (`Anticipation → Impact → Dissipation`):** Mọi hiệu ứng hình ảnh của Yasuo và môi trường đều dùng `Alpha Erosion` (hòa tan theo nhiễu vẽ tay) và `Selective Bloom` (chỉ phát sáng ở kênh `Emissive > 1.0`).

### 5.2. Triển khai Chi tiết Từng Ngóc Ngách
* **Bộ SFX Phân tầng Chiến đấu:**
  * Đòn đánh thường (tiếng chém kim loại gọn) $\neq$ Đòn Chí mạng (âm sắc sắc bén, vang cao hơn) $\neq$ Đánh vào Lá chắn (âm trầm đục).
  * Bộ âm thanh Yasuo: Tiếng rút kiếm Q1/Q2, tiếng gió tụ quanh người khi giữ Q3, tiếng lốc xoáy bay, tiếng dựng Tường Gió + tiếng cản đạn, tiếng lướt gió E, tiếng khóa và chém liên hoàn R.
  * Tín hiệu phản hồi kinh tế & cảnh báo: Tiếng đồng xu rơi lanh canh khi last-hit lính, tiếng bíp đỏ sắc nhọn khi bị trụ địch khóa mục tiêu, tiếng vỡ đá khi phá lớp giáp trụ, giọng thông báo (`Chiến công đầu`, `Chấm dứt`, `Trụ địch đã bị phá hủy`).
* **Hoàn thiện VFX Chiêu thức Yasuo:**
  * Đường kiếm dùng `3D Curved Slash Mesh` chạy `UV Scrolling` nét cọ xanh trắng + tia gió.
  * Lốc xoáy Q3 gồm lõi xoắn trụ 3D xoay ngược chiều + vệt bụi mặt đất cuốn theo (`Ground Dust Trail`).
  * Tường Gió có vách năng lượng nhiễu khúc xạ nhẹ và dải bụi cát thổi dọc chân tường.

### 5.3. Điều kiện Thoát Bắt buộc — `EXIT GATE 5`
- [ ] **Định vị Camera:** Lia camera sang đường khác cách Yasuo $3000\text{ Units}$, âm thanh chém kiếm tại vị trí Yasuo tự động tắt hẳn; lia lại gần lính đang đánh nhau nghe rõ tiếng đạn lính phân biệt rõ bên trái/phải tai nghe.
- [ ] **Không Rè/Tràn Kênh:** Test $20$ con lính + $2$ tướng tung kỹ năng liên tục không gây méo tiếng (`Audio Clipping`), không mất tiếng cảnh báo trụ khóa mục tiêu.
- [ ] **Độ Rõ Giao tranh (Visual Clarity):** Khi bật đồng thời Tường Gió, Lốc Q3 và Chiêu cuối R giữa đàn lính, vẫn nhìn rõ $100\%$ thanh máu tướng, vòng hồi chiêu E và con trỏ chuột (không bị `Bloom` làm lóa trắng màn hình).

---

## GIAI ĐOẠN 6: `v2.0 GOLD MASTER` — STRESS TEST, PROFILING, NÉN ASSET & ĐÓNG GÓI

### 6.1. Cách tiếp cận Kỹ thuật
* **Kiểm thử Chịu tải Khắc nghiệt (`Automated Stress Testing`):** Không nghiệm thu bằng kịch bản đứng yên ở phút `00:30`; bắt buộc chạy kịch bản nặng nhất để tìm lỗi ẩn về bộ nhớ và GPU.
* **Tối ưu Hóa Chuỗi Tài nguyên (`Asset Compression Pipeline`):** Nén toàn bộ tài nguyên về định dạng phần cứng GPU để rút ngắn thời gian tải trận và giảm dung lượng VRAM.

### 6.2. Triển khai Chi tiết Từng Ngóc Ngách
1. **Kịch bản Stress Test 30 Phút:** Chạy trận đấu liên tục $30$ phút, bật chế độ Phòng Tập spam $3$ đợt lính chồng nhau + $2$ tướng dùng kỹ năng hồi chiêu $0.5\text{s}$ dưới trụ đang bắn; ghi log biểu đồ `FPS`, `1% Low FPS`, `CPU Frame Time`, `GPU Frame Time` và `Draw Calls`.
2. **Kiểm toán Rò rỉ Bộ nhớ (`Memory Leak Audit`):** Chụp `Heap Memory Snapshot` tại mốc `01:00`, `15:00` và `30:00` (cũng như sau $5$ lần bấm `Đặt lại Trận đấu`). Đảm bảo toàn bộ Object Pool, Event Listener và Texture/Mesh tạm được giải phóng sạch sẽ.
3. **Nén Tài nguyên & Khởi tạo (`Asset Pipeline`):**
   * Mô hình 3D: Nén lưới bằng `Draco / Meshopt`, gộp các đạo cụ tĩnh thành `Static Batch` và sinh `LOD0 / LOD1`.
   * Họa tiết (Textures): Chuyển toàn bộ PNG/JPG sang định dạng nén phần cứng (`BC7` trên PC hoặc `KTX2 / Basis Universal` trên WebGL), bắt buộc bật `Mipmaps` + `Anisotropic Filtering 4x`.
   * Âm thanh: Nén sang `Ogg Vorbis / Opus` (nhạc nền dùng chế độ `Streaming`, SFX ngắn dùng `Decompress on Load`).

### 6.3. Điều kiện Thoát Cuối cùng — `FINAL RELEASE GATE (v2.0 GOLD)`
- [ ] **Hiệu năng Stress Test:** Trong kịch bản nặng nhất ($20+$ lính + combo liên tục dưới trụ), giữ vững `Average FPS >= 60`, `1% Low FPS >= 45` và tổng `Draw Calls <= 150`.
- [ ] **Zero Memory Leak:** Biểu đồ RAM/VRAM đi ngang ổn định sau $30$ phút chơi liên tục và sau $5$ chu kỳ `Reset Game` (chênh lệch bộ nhớ giữa phút thứ $5$ và phút thứ $30$ không vượt quá $5\%$).
- [ ] **Zero Critical Bugs:** $0$ lỗi Crash/Freeze, $0$ lỗi Console Exception (`NullReference`, `NaN Position`), $0$ lỗi kẹt nhân vật xuyên tường trong $3$ ván đấu hoàn chỉnh liên tiếp từ `00:00` tới khi nổ `Nexus`.
- [ ] **Trải nghiệm Đóng gói:** Thời gian tải vào trận $< 5\text{ giây}$ (PC) hoặc $< 12\text{ giây}$ (WebGL); bản build chạy độc lập không phụ thuộc môi trường debug.

---

## QUY TRÌNH VẬN HÀNH THỰC CHIẾN MỖI GIAI ĐOẠN (EXECUTION LOOP)

Để đảm bảo không bao giờ lặp lại tình trạng "sửa lỗi này đẻ lỗi khác" như giai đoạn đầu, áp dụng đúng vòng lặp $5$ bước cho mọi mốc build:

1. **Bước 1 — Khóa Phạm vi (`Scope Lock`):** Chỉ triển khai đúng các đầu mục trong giai đoạn hiện tại, không nhảy cóc sang giai đoạn sau.
2. **Bước 2 — Triển khai & Tự kiểm thử (`Implement & Unit Test`):** Code xong phân hệ nào kiểm chứng ngay bằng kịch bản biên (edge-case) của phân hệ đó.
3. **Bước 3 — Kiểm toán Đối chiếu (`Visual & Logic Audit`):** Chụp màn hình/quay video ở đúng các góc nhìn chuẩn (đứng đường giữa, đẩy trụ, mở HUD/Shop, bật FPS/Profiler) đối chiếu trực tiếp với LMHT bản gốc.
4. **Bước 4 — Chấm điểm Cổng Thoát (`Exit Gate Review`):** Rà soát từng ô checkbox trong `EXIT GATE` của giai đoạn. **Nếu còn dù chỉ $1$ ô chưa đạt $\rightarrow$ Quay lại Bước 2, tuyệt đối không dừng lại hay nhảy giai đoạn.**
5. **Bước 5 — Đóng băng & Gắn thẻ (`Freeze & Tag`):** Khi $100\%$ tiêu chí `EXIT GATE` đạt `PASS`, cập nhật `Dev Log`, tạo bản sao lưu / Git Tag (ví dụ `v1.1-combat-verified`) rồi mới mở khóa giai đoạn tiếp theo.