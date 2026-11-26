# DEV LOG & ĐẶC TẢ NÂNG CẤP ĐỒ HỌA, UI/UX, VẬT LÝ 2.5D CHUẨN LIÊN MINH HUYỀN THOẠI

* **Mã tài liệu:** `LOL-SPEC-DEVLOG-V2`
* **Ngày cập nhật:** `26/11/2026`
* **Phiên bản hiện tại (Current Build):** `v0.4.2-alpha`
* **Mục tiêu đích:** Đạt độ tương đồng $100\%$ về UI/UX, tỷ lệ 3D, vật lý MOBA 2.5D và phong cách đồ họa vẽ tay của *Liên Minh Huyền Thoại (Summoner's Rift)* ở mức khung hình ổn định `60+ FPS`.

---

## PHẦN A: NHẬT KÝ PHÁT TRIỂN (DEV LOG HISTORY)

### `[Build v0.1 – v0.3]` — Khởi tạo Bản dựng & Chẩn đoán Ban đầu *(Đã qua)*
* **Hiện trạng gốc:** Thanh máu vàng trơn không vạch chia, thanh Nhịp nằm tách rời phía trên thanh máu, khung camera minimap hình chữ nhật, lặp ảnh đại diện Yasuo phía trên minimap, thanh máu trụ gắn chết ở góc trên-phải màn hình, khung `Target Info` quá khổ và hiển thị chữ thô `AD 0 AR 50 MR 50`, mặt sông có các đốm trắng bầu dục tĩnh.

### `[Build v0.4.2-alpha | 26/11/2026]` — Bản dựng Hiện tại *(Mốc đánh giá hiện hành)*
* **Đã khắc phục thành công:**
  * Chuyển thanh máu Yasuo sang xanh lá, chia vạch theo mốc $100\text{ HP}$ và ghép liền thanh Nhịp (`Flow`) xuống bên dưới.
  * Đổi khung camera trên Minimap sang hình thang cân đúng góc chiếu phối cảnh 3D và xóa ảnh đại diện Yasuo thừa phía trên Minimap.
  * Đưa thanh máu $5$ vạch giáp trụ về không gian 3D trên đỉnh trụ.
  * Thu gọn khung `Target Info` góc trên-trái và thay dòng chữ thô bằng bộ icon chỉ số chuẩn (`AD`, `AP`, `Giáp`, `Kháng phép`, `AS`, `MS`).
  * Bổ sung vòng tròn xanh đếm hồi chiêu chiêu E dưới chân Hình nộm, đồng hồ hồi chiêu thập phân (`0.5`) trên ô Q và đẩy phím tắt về góc dưới-trái.
* **Lỗi còn tồn đọng & Lỗi mới phát sinh cần khoanh vùng xử lý:**
  1. **Hiệu năng & Vật lý:** `FPS` kẹt ở mức `3 - 4` (`Ping: 706 - 1290 ms`); lính ùn tắc thành hàng dài ($12 - 15$ con) và đứng chững ngoài mép trụ; chưa tách rõ hệ thống vật lý 2.5D.
  2. **Lỗi "Trắng Trắng" (`White Artifacts`):** `Hit Flash` biến toàn bộ mô hình Hình nộm/Lính đỏ thành khối trắng tinh phẳng lì; đạn lính đánh xa trắng mờ thiếu màu phe; vòng chọn/vòng mặt đất nét quá dày.
  3. **Vòng Tầm Trụ & Sát Thương Nổi:** Vòng tầm trụ tô đỏ đặc cả mặt đất làm chìm lính và kỹ năng bên trong; số sát thương nổi (`48`, `61`, `64`) bị dính chùm chồng đè lên nhau.
  4. **HUD chưa chuẩn LMHT:** Khung viền Hextech phẳng rời rạc; sáng tới $9$ chấm kỹ năng khi tướng mới ở cấp $6 - 7$ và thiếu mũi tên nâng chiêu cuối `R`; bảng chỉ số mở rộng chưa khóa trượt trái và hiển thị nhầm `EN/5` cho Yasuo.
  5. **Mặt Sông & Ánh sáng Môi trường:** Mặt sông bị tối đen thành mảng bóng đặc không thấy đáy; tường đá, chân cây và bệ trụ còn mảng đen kịt `#000000`; cây thông/đá vẫn lộ mặt tam giác low-poly.
  6. **Tỷ lệ 3D (`World Scale`) & Thanh máu:** Yasuo đứng sát lính vẫn có chiều cao gần ngang bằng lính; thanh máu trôi quá cao so với đỉnh đầu nhân vật.

---

## PHẦN B: KHOANH VÙNG & LỘ TRÌNH FIX CHI TIẾT THEO GIAI ĐOẠN (UPCOMING MILESTONES)

---

### GIAI ĐOẠN 1: `[Build v0.5 | Ngày 27/11 – 29/11/2026]`
### Khoanh vùng: Cấp cứu Hiệu năng (`FPS 3–4 → 60+`) & Hệ thống Vật lý 2.5D Chuẩn MOBA

> **Mục tiêu:** Đưa tốc độ khung hình lên ổn định `60+ FPS` và chuẩn hóa hoàn toàn cơ chế di chuyển, va chạm, tản đội hình lính trước khi tinh chỉnh đồ họa nâng cao.

#### 1.1. Tối ưu Hóa Kết xuất & Khắc phục Nghẽn Cổ chai GPU/CPU
* **Thực trạng hiện tại:** Màn hình tụt còn `FPS: 3 - 4`, độ trễ khung hình `706 - 1290 ms` khi có $12 - 15$ con lính xuất hiện cùng lúc do toàn bộ lính bật bóng đổ 3D thời gian thực, dùng va chạm vật lý 3D nặng và vẽ lại toàn bộ Canvas UI mỗi khung hình.
* **Cách fix chi tiết:**
  1. **Hệ thống Đổ bóng Lai (`Hybrid Shadows`):** Chuyển đèn chính sang `Mixed Lighting`, nướng sẵn (`Bake Lightmap`) toàn bộ bóng đổ của cây cối, vách đá và trụ vào bản đồ ánh sáng tĩnh. Tắt thuộc tính `Cast Shadows` 3D trên toàn bộ `SkinnedMeshRenderer` của đàn lính; thay thế bằng một **tấm bóng tròn mờ (`Blob Shadow Quad / Planar Decal`)** gắn sát dưới chân từng con lính (giảm $> 75\%$ tải GPU).
  2. **Phân tách Canvas UI (`Static vs. Dynamic Canvas`):** Chia HUD thành $2$ Canvas độc lập: `StaticHUDCanvas` (khung Hextech, nền túi đồ — không bao giờ vẽ lại) và `DynamicHUDCanvas` (thanh máu, vàng, đếm ngược hồi chiêu — chỉ cập nhật khi sự kiện `OnValueChanged` kích hoạt).
  3. **Gộp Lệnh Vẽ & Tái sử dụng Bộ nhớ:** Bật `GPU Instancing` cho vật liệu lính cận chiến, lính đánh xa và đạn đạo; tiền cấp phát `Object Pool` cho toàn bộ lính, đạn đạo, hạt VFX và số sát thương nổi để loại bỏ giật khung hình do `Garbage Collection`.

#### 1.2. Định nghĩa & Triển khai Hệ thống Vật lý 2.5D Không Rigidbody
* **Thực trạng hiện tại:** Hệ thống vật lý chưa phân định rõ mặt phẳng gameplay và không gian 3D; lính bị ùn tắc thành hàng dài ($12 - 15$ con), đâm xuyên áo choàng nhau và đứng khựng thành hàng dọc ở mép tầm trụ.
* **Cách fix chi tiết:**
  1. **Tách biệt Mặt phẳng 2D `(X, Z)` và Độ cao Hiển thị `Y`:** Gỡ bỏ hoàn toàn `Rigidbody`, trọng lực 3D và `MeshCollider` trên Tướng, Lính, Quái và Đạn đạo. Mọi phép tính di chuyển, hitbox kỹ năng và tầm đánh thực hiện $100\%$ bằng hình học phẳng 2D trên `(X, Z)`. Trục `Y` (bậc thang bờ sông, quỹ đạo hất tung `Airborne`) chỉ dùng để hiển thị mô hình 3D, không ảnh hưởng tới va chạm hitbox.
  2. **Mô hình $3$ Bán kính Độc lập (`3-Radius Model`):** Gán cho mỗi thực thể $3$ vòng tròn đồng tâm trên `(X, Z)`:
     * `GameplayRadius` (Hitbox kỹ năng & tính tầm đánh từ mép tới mép $d_{\text{edge}} = \|\vec{P}_A - \vec{P}_B\| - R_A - R_B$): Tướng chuẩn = $65\text{ Units}$; Lính thường = $48\text{ Units}$; Xe pháo = $65\text{ Units}$; Trụ = $88.4\text{ Units}$.
     * `PathingRadius` (Va chạm di chuyển): Nhỏ hơn `GameplayRadius` (Tướng $\approx 35\text{ Units}$, Lính $\approx 32\text{ Units}$) để giảm kẹt lính (`Minion Block`).
     * `SelectionRadius` (Chọn chuột `Raycast`): Lớn hơn `GameplayRadius` khoảng $15\% - 20\%$ để dễ bấm trúng khi giao tranh nhanh.
  3. **Lưới Không gian (`Spatial Hash Grid`) & Đẩy mềm (`Soft Separation`):** Chia bản đồ thành các ô lưới $200 \times 200\text{ Units}$, chỉ kiểm tra va chạm với $9$ ô lân cận (độ phức tạp $O(N)$). Khi $d < R_{\text{path}, A} + R_{\text{path}, B}$, áp dụng lực đẩy mềm theo phân cấp khối lượng ưu tiên: Trụ (bất động) $>$ Tướng đứng đánh $>$ Lính đứng đánh $>$ Lính đang di chuyển.
  4. **Chuẩn hóa Đợt Lính & Tản Đội hình Hình quạt (`Radial Fan-Out`):** Giới hạn sinh lính chuẩn mỗi $30\text{s}$ gồm $3$ cận chiến + $3$ đánh xa (thêm $1$ xe pháo mỗi đợt thứ $3$). Khi lính tiến vào tầm trụ/đợt lính địch, phân bổ từng con vào các góc $\theta_k$ quanh mục tiêu (bán kính $175\text{ Units}$ cho cận chiến, $450\text{ Units}$ cho đánh xa) kết hợp né va chạm cục bộ `RVO` để tản đều và tấn công đồng loạt.
  5. **Va chạm Đạn đạo Liên tục & Luật Tường (`Swept-Collision` & `50% Wall-Snap`):** Kiểm tra giao cắt đoạn thẳng quét từ $P(t - \Delta t)$ đến $P(t)$ ở tốc độ $30\text{Hz}$ để đạn bay nhanh (Q3 Yasuo, đạn trụ $1200\text{ Units/s}$) không xuyên mục tiêu. Khi đi chéo vào tường `NavGrid` ($50 \times 50\text{ Units}$), chiếu vận tốc lên tiếp tuyến tường để trượt mượt (`Corner-Slide`); khi lướt/Tốc Biến vào tường, vượt quá $50\%$ độ dày tường sẽ đẩy sang bên kia, dưới $50\%$ chặn tại mép trước.

---

### GIAI ĐOẠN 2: `[Build v0.6 | Ngày 30/11 – 02/12/2026]`
### Khoanh vùng: Sửa Lỗi "Trắng Trắng" (`White Artifacts`), Cơ chế Trụ, Đạn đạo & Sát thương Nổi

> **Mục tiêu:** Loại bỏ hoàn toàn các lỗi hiển thị thô vừa phát sinh ở `Build v0.4.2`, làm sạch phản hồi chiến đấu.

#### 2.1. Khắc phục Triệt để Nhóm Lỗi "Trắng Trắng" (`White Artifacts`)
* **Thực trạng hiện tại:**
  * Khi Hình nộm và lính đỏ trúng đòn, toàn bộ mô hình 3D biến thành khối trắng tinh phẳng lì (`Pure White Cutout`), mất hết đổ bóng và chi tiết giáp.
  * Đạn của lính đánh xa hiển thị thành chấm tròn trắng mờ không rõ phe.
  * Vòng tròn trắng 2D trên mặt đất gần lính xe pháo và vòng chọn màu vàng dưới chân Yasuo có nét quá dày và cứng.
* **Cách fix chi tiết:**
  1. **Sửa Shader `Hit Flash`:** Không ghi đè kênh `Albedo` bằng `#FFFFFF`. Chuyển sang công thức cộng sáng viền có kiểm soát trong $0.06\text{s} - 0.08\text{s}$:
     $$C_{\text{final}} = C_{\text{lit}} + C_{\text{flash}} \times \left(0.25 + 0.35 \times I_{\text{rim}}\right)$$
     với $C_{\text{flash}}$ là trắng ấm (`#FFF6E0`), giúp mô hình lóe sáng nhẹ $25\% - 30\%$ nhưng giữ nguyên $100\%$ chi tiết giáp và hình khối 3D.
  2. **Nâng cấp Đạn Lính Đánh xa:** Thay chấm trắng mờ bằng tia năng lượng có lõi sáng nhỏ bên trong kèm hào quang và vệt đuôi (`Trail Renderer`) phân màu phe rõ rệt: Xanh lam (`#38BDF8`) cho đội Xanh, Đỏ cam (`#EF4444`) cho đội Đỏ.
  3. **Làm mềm Vòng Mặt đất:** Đổi sang Shader vòng chiếu có nét mảnh $2 - 3\text{px}$, làm mềm biên (`Soft Alpha Feathering`) và hòa quyện tự nhiên xuống nền đất.

#### 2.2. Sửa Vòng Tầm Trụ Tô Đỏ Đặc, Đạn đạo Trụ & Trạng thái Hư hại 3D
* **Thực trạng hiện tại:** Vòng tầm bắn trụ địch phủ một lớp màng đỏ đặc che mờ lính và hiệu ứng bên trong; trụ bắn tia laser thẳng vào lính; thân trụ 3D vẫn nguyên vẹn khi đã vỡ giáp trụ.
* **Cách fix chi tiết:**
  1. **Vòng Tầm Bắn Trụ Ruột Trong Suốt $100\%$:** Đặt độ đục phần bên trong vòng tròn về `Alpha = 0.0`. Chỉ vẽ đường viền ngoài mảnh ($4 - 6\text{ Units}$) kèm dải chuyển mờ cực mảnh bám sát mép trong (rộng $35 - 50\text{ Units}$, mờ nhanh từ `Alpha = 0.22` về `0.0`). Đổi màu theo trạng thái Aggro: Xanh ngọc (`#7CE8FF` – an toàn có lính), Vàng cam (`#FFB84D` – cảnh báo), Đỏ rực (`#FF3B30` – bị khóa mục tiêu).
  2. **Quả cầu Đạn đạo Trụ (`Homing Orb Projectile`):** Trụ phóng ra quả cầu năng lượng 3D bay vận tốc $1200\text{ Units/s}$ có đuôi sáng và nổ hạt khi va chạm. Tia ngắm đỏ mảnh mờ (`Alpha = 0.35`, rộng $2\text{px}$) kèm tiếng bíp cảnh báo **chỉ hiển thị khi trụ khóa vào tướng địch**, không vẽ khi bắn lính.
  3. **Trạng thái Hư hại Trụ 3D:** Chia trụ thành $3$ mốc trực quan: $100\%$ nguyên vẹn $\rightarrow \le 66\%$ nứt đá và bốc khói mỏng $\rightarrow \le 33\%$ vỡ mảng đá, khói đậm và tia lửa điện; mỗi lần vỡ $1$ lớp giáp trụ phát hiệu ứng mảnh đá văng ra và chớp sáng vàng.

#### 2.3. Chống Chồng Đè Số Sát Thương Nổi (`Floating Combat Text`)
* **Thực trạng hiện tại:** Các số sát thương (`48`, `61`, `64`) nảy lên cùng một tọa độ nên dính chùm chồng đè khó đọc và viền đen quá dày.
* **Cách fix chi tiết:** Thêm độ lệch ngẫu nhiên trục ngang (`Random X Offset` $\pm 25\text{px}$) kết hợp gia tốc nảy parabol tỏa nhẹ sang hai bên; giảm viền đen xuống $1\text{px}$ mềm và phân màu chuẩn: Vật lý thường (`#FF6B35`), **Chí mạng** (cỡ $1.35\times$, cam rực kèm icon tia lửa), Phép (`#9B72FF`), Chuẩn (`#FFFFFF`), Hồi máu (`#2ECC40`), Vàng last-hit (`#FFD700`, `+14g / +21g` kèm hiệu ứng tan biến lính và tiếng đồng xu).

---

### GIAI ĐOẠN 3: `[Build v0.7 | Ngày 03/12 – 05/12/2026]`
### Khoanh vùng: Khóa Tỷ lệ Không gian 3D (`World Scale`), Camera & Độ cao Thanh Máu

> **Mục tiêu:** Căn chỉnh đúng tỷ lệ thị giác giữa Tướng – Lính – Trụ – Bản đồ để nhìn tổng quan khớp nguyên bản Summoner's Rift.

#### 3.1. Chuẩn hóa Bảng Tỷ lệ 3D (`Master Scale Reference`)
* **Thực trạng hiện tại:** Yasuo quá nhỏ khi đứng cạnh lính (chiều cao gần ngang lính cận chiến/đánh xa); bệ đá chân trụ quá rộng chiếm nhiều lòng đường; bệ chậu đuốc ven tường quá to so với nhân vật.
* **Cách fix chi tiết:** Quy đổi toàn bộ thực thể theo hệ `Game Units` ($100\text{ Units} = 1.0\text{ m}$):

| Đối tượng | `Gameplay Radius` | Chiều cao chuẩn (`Visual Height`) | Tỷ lệ so với Tướng | Hành động Fix cụ thể |
| :--- | :--- | :--- | :--- | :--- |
| **Tướng chuẩn** *(Yasuo)* | $65\text{ Units}$ | $180 - 195\text{ Units}$ | $1.00\times$ *(Mốc chuẩn)* | **Phóng to lên $1.25\times - 1.35\times$** (chiếm $7.5\% - 9.0\%$ chiều cao màn hình $16:9$) |
| **Lính Cận chiến / Đánh xa** | $48\text{ Units}$ | $105 - 120\text{ Units}$ | $0.60\times - 0.65\times$ | Đảm bảo đỉnh đầu lính chỉ cao ngang **ngực Yasuo** |
| **Lính Xe Pháo** | $65\text{ Units}$ | $135 - 150\text{ Units}$ | $0.75\times - 0.80\times$ | Thấp hơn vai Yasuo khoảng $20\%$ |
| **Hình nộm Tập luyện** | $65\text{ Units}$ | $180 - 190\text{ Units}$ | $1.00\times$ | Đồng bộ bằng đúng $1.00\times$ tướng |
| **Trụ Phòng Thủ** | $88.4\text{ Units}$ | $460 - 520\text{ Units}$ | $2.50\times - 2.80\times$ | Thu gọn đường kính bệ tiếp đất về $\approx 180 - 200\text{ Units}$ ($20\% - 25\%$ lòng đường) |
| **Mắt Xanh / Bụi cỏ** | $35\text{ Units}$ / — | $90 - 115\text{ Units}$ | $0.50\times - 0.65\times$ | Mắt cao ngang gối/hông; bụi cỏ che ngang thắt lưng–ngực |

* **Hiệu chuẩn Camera & Đạo cụ:** Lòng đường giữa rộng $900 - 1000\text{ Units}$; thu nhỏ bệ chậu đuốc xuống $0.75\times - 0.8\times$. Khóa Camera chuẩn `Pitch` $\approx 56^\circ$, `FOV` $\approx 40^\circ - 45^\circ$, bao quát mặt đất ngang $2400 - 2550\text{ Units}$ và dọc $1350 - 1450\text{ Units}$. Nhấn giữ `Space` trượt camera về tâm tướng kèm luồng sáng cột vàng nhạt trên đầu.

#### 3.2. Độ cao Neo Thanh Máu, Đồng bộ Bước chân & Bóng Xuyên Vật cản
* **Thực trạng hiện tại:** Thanh máu Yasuo trôi quá cao so với đỉnh đầu nhân vật; khi tướng đi sau thân trụ dễ bị che khuất hoàn toàn; bước chân chưa khóa chặt theo tốc độ di chuyển.
* **Cách fix chi tiết:**
  1. **Neo Thanh Máu (`Healthbar Y-Offset`):** Gắn thanh máu vào xương đỉnh đầu (`Overhead_Socket`), giữ khoảng hở từ đỉnh đầu mô hình đến mép dưới thanh máu đúng $15\% - 20\%$ chiều cao mô hình ($\approx 30 - 38\text{ Units}$).
  2. **Chống Trượt chân (`Foot Sliding Fix`):** Khóa $\text{AnimSpeed} = \text{CurrentMS} / 345$ (với Yasuo), thêm nội suy góc xoay mượt (`Turn Interpolation` $0.08\text{s} - 0.12\text{s}$) và pha trộn (`Cross-fade` $0.1\text{s}$) giữa `Idle` $\leftrightarrow$ `Run` $\leftrightarrow$ `Attack`.
  3. **Bóng Xuyên Vật cản (`Occlusion Silhouette`):** Thêm render pass phụ dùng `ZTest Greater` để vẽ bóng mờ xanh lam đậm khi tướng bị thân trụ hoặc vách đá che khuất.

---

### GIAI ĐOẠN 4: `[Build v0.8 | Ngày 06/12 – 09/12/2026]`
### Khoanh vùng: Chuẩn hóa Toàn diện HUD Hextech & Nghiệp vụ UI Động

> **Mục tiêu:** Đưa toàn bộ giao diện HUD, thanh máu động và Minimap đạt độ chính xác $100\%$ về thẩm mỹ Hextech lẫn logic trò chơi.

#### 4.1. Khung Viền Hextech Liền Khối & Sửa Lỗi Logic HUD
* **Thực trạng hiện tại:** Khung HUD vẫn là các hình chữ nhật phẳng ghép rời rạc; tướng cấp $6 - 7$ nhưng sáng tới $9$ chấm kỹ năng (`Q` 3, `W` 2, `E` 3, `R` 1) và không có mũi tên vàng nâng chiêu cuối `R`; bảng chỉ số mở rộng chưa khóa trượt ngang sang trái và ghi nhầm `EN/5` trên Yasuo.
* **Cách fix chi tiết:**
  1. **Khung Hextech Liền mạch:** Phóng to cụm HUD thêm $10\% - 15\%$ theo tỷ lệ $16:9$, dùng asset độ phân giải cao với đường viền vàng đồng Hextech nổi khối ánh kim uốn cong ôm tròn Ảnh đại diện và nối vát $45^\circ$ liền mạch sang Bảng chỉ số và Cụm kỹ năng (nền trong `#091428`).
  2. **Bất biến Toán học Cấp độ Kỹ năng:** Khóa điều kiện hiển thị chấm sáng (`Skill Rank Pips`):
     $$\sum_{k \in \{Q, W, E, R\}} \text{Rank}(k) \le \text{ChampionLevel}$$
     Tại mốc cấp $6, 11, 16$, nếu `R` chưa đạt cấp tối đa cho phép, bắt buộc bật mũi tên vàng Hextech sắc cạnh phía trên ô `R`.
  3. **Bảng Chỉ số Mở rộng (`C`):** Đặt `Anchor/Pivot` tại `(1, 0)` gắn khít mép trái `(0, 0)` của Bảng chính để trượt ngang sang **bên trái** (cùng chiều cao, không nổi lên vùng chơi). Kiểm tra `Champion.ResourceType`: `Mana` $\rightarrow$ `MP/5`; `Energy` $\rightarrow$ `EN/5`; `Flow/Fury/None` (Yasuo) $\rightarrow$ ẩn nhãn hoặc hiện `-`.
  4. **Hoàn thiện Ô Kỹ năng, Bùa lợi & Túi đồ:**
     * Phím tắt (`Q, W, E, R, D, F`): Ô $14 \times 14\text{px}$ nền `rgba(10, 14, 20, 0.85)`, ép sát góc **dưới-trái** từng icon; đủ $6$ trạng thái động (Sẵn sàng, Hồi chiêu quét tròn, Thiếu tài nguyên/Chưa đủ điều kiện, Bị khống chế gạch chéo đỏ, Viền vàng chạy khi chờ tái kích hoạt Q3, Chưa học tối $60\%$).
     * Ô Bùa lợi (`Buff Bar`): Chuẩn $24 \times 24\text{px}$, viền đen mảnh (bỏ viền xanh dày), tách bất lợi sang phải với viền đỏ mảnh; thêm thanh vận Biến Về (`B` – $8.0\text{s}$) ngay phía trên.
     * Túi đồ: Tách riêng ô Phụ kiện (`4`) có số tích trữ ở góc **dưới-phải** và nút Biến Về (`B`) dạng tròn viền vàng đồng; bỏ nút túi đồ thừa màu xanh, nhấp trực tiếp vào Thanh Vàng để mở Cửa hàng (`P`).

#### 4.2. Nghiệp vụ Động Thanh Máu & Đồng bộ Minimap / Thông báo
* **Thực trạng hiện tại:** Thanh máu thiếu cơ chế trượt mất máu và co giãn lá chắn; Minimap chưa tách rõ vùng sáng/tối Sương mù Chiến tranh; biểu ngữ phá giáp trụ từng đặt sai sang góc phải.
* **Cách fix chi tiết:**
  1. **Công thức Vạch chia Máu & Cơ chế Động:** Tính chính xác tọa độ vạch chia $N_{\text{ticks}} = \lfloor \text{MaxHP} / 100 \rfloor$, $\Delta x = W_{\text{bar}} / (\text{MaxHP} / 100)$ (vạch $100\text{ HP}$ dày $1\text{px}$, vạch $1000\text{ HP}$ dày $2.5\text{px}$). Bổ sung thanh trượt mất máu (`Damage Trail`: giữ $0.15\text{s}$, trượt $0.35\text{s}$), co giãn lá chắn không tràn khung khi $\text{HP} + \text{Shield} > \text{MaxHP}$, thanh khống chế `CC Bar` và thứ tự `Z-Order` chuẩn.
  2. **Đồng bộ Minimap & Giao diện phụ:** Liên kết lưới tầm nhìn (`Vision Grid`) lên Minimap (vùng khuất tầm nhìn phủ tối xanh lam `Alpha ≈ 0.55` mềm biên); thu nhỏ chấm lính trên minimap về $3 - 4\text{px}$. Đưa Biểu ngữ sự kiện (`Phá vỡ Lớp Giáp Trụ!`) ra **chính giữa phía trên màn hình** (`Top-Center`, `Y = -75px`) dạng ruy-băng Hextech bán trong suốt; hoàn thiện Khung Chat góc dưới-trái, Vòng Ping $8$ hướng (`Alt/G`) và Bảng điểm `Tab` đối xứng $5\text{v}5$.

---

### GIAI ĐOẠN 5: `[Build v0.9 → v1.0 RC | Ngày 10/12 – 14/12/2026]`
### Khoanh vùng: Sửa Mặt Sông Tối Đen, Khử Mảng Đen Môi trường & Đồ họa Vẽ tay

> **Mục tiêu:** Đạt chất lượng nghệ thuật *Hand-Painted Stylized* của Summoner's Rift: sông trong suốt thấy đáy, không còn bóng đen kịt, bề mặt cây/đá mềm mượt và nhân vật tách khối rõ nét.

#### 5.1. Sửa Triệt để Lỗi Mặt Sông Tối Đen (`Transparent Riverbed & Depth-Fade Water`)
* **Thực trạng hiện tại:** Khu vực sông ở góc trên-trái là một mảng tối đen/xanh đen đặc (`#050A0E`) như hố bóng tối, hoàn toàn không có độ trong suốt và không nhìn thấy đáy sông.
* **Cách fix chi tiết:** Triển khai kiến trúc **Sông 3 Lớp Bắt buộc**:
  1. **Lớp 1 – Lưới Đáy Sông Thực (`Underwater Riverbed Mesh`):** Dựng lòng sông trũng sâu $-40$ đến $-120\text{ Units}$ dưới mặt nước, phủ họa tiết sỏi đá, cát bùn và rêu vẽ tay có độ sáng trung tính (không để bóng đổ nuốt đen đáy).
  2. **Lớp 2 – Vân Khúc xạ Ánh sáng (`Animated Caustics`):** Chiếu họa tiết lưới sáng màu xanh ngọc nhạt (`#6EC6CA`, `Alpha = 15% - 25%`) trôi chậm lên đáy sông ở vùng nước nông.
  3. **Lớp 3 – Shader Nước Trong suốt Theo Độ sâu (`Depth-Fade Water Shader`):** Dùng chế độ `Transparent`, đọc $d = \text{SceneDepth} - \text{WaterSurfaceDepth}$:
     * *Vùng nông sát bờ ($d < 40\text{ Units}$):* `Alpha = 0.15 - 0.35`, nhìn xuyên rõ sỏi đá đáy và bờ đất ẩm.
     * *Vùng lòng sông ($d \ge 80\text{ Units}$):* Chuyển mượt sang **xanh rêu / xanh ngọc trầm (`#1D424B` – `#285761`)**, `Alpha = 0.70 - 0.82` (tuyệt đối không dùng đen/xanh đen kịt).
     * Chạy $2$ lớp `Normal Map` trôi ngược chiều tạo sóng dịu kèm dải bọt sóng mờ (`Shoreline Foam`) tại mép bờ.

#### 5.2. Khử Mảng Đen Kịt, Xóa Low-Poly, Làm Mềm Môi trường & Đèn Viền Tướng
* **Thực trạng hiện tại:** Mép tường đá, chân cây và bệ tròn đen dưới chân trụ còn nhiều mảng đen tuyền `#000000`; tán cây thông và vách đá lộ mặt tam giác góc cạnh; có đường kẻ mảnh cắt lưới trên mặt đường; mô hình Yasuo hơi chìm vào nền cỏ.
* **Cách fix chi tiết:**
  1. **Khử Mảng Đen Tuyền (`Pitch-Black Shadow Fix`):** Nâng mức sáng tối thiểu của toàn bộ vùng bóng tối trên tường đá, vách rừng và chân cây lên tông **xanh lam trầm (`#182538` – `#22354D`)** bằng `Hemisphere Ambient Fill Light`. Hạ độ bão hòa (`Saturation`) của nền cỏ xuống $10\% - 15\%$ theo thang phân cấp thị giác $4$ tầng của Riot.
  2. **Chất liệu Vẽ tay & Xóa Lỗi Lưới:** Bật `Smooth Shading` (góc $\ge 60^\circ$) + họa tiết vẽ tay cho toàn bộ cây thông/vách đá; bật `Alpha Cutout` cho decal rêu/cỏ; bật `Clamp` + `Edge Padding` $4\text{px}$ để xóa đường cắt lưới `Terrain Chunk Seam`; thay đĩa đen dưới chân trụ bằng lưới chuyển tiếp `Terrain Blending Skirt` hòa mượt xuống mặt đất; xóa cụm cỏ thừa dưới chân mắt xanh ở cửa sông.
  3. **Đèn Viền Nhân vật (`Fresnel Rim Light`) & Hậu kỳ Tinh gọn:** Tích hợp đèn viền xanh lam nhạt (`#7CC8FF`) vào Shader tướng:
     $$I_{\text{rim}} = \left(1.0 - \max(0, \vec{N} \cdot \vec{V})\right)^{3.5} \times C_{\text{rim}}$$
     Bổ sung `Point Light` cam ấm nhấp nháy nhẹ kèm tàn lửa tại các chậu đuốc ven sông; dùng `Selective Bloom` (chỉ áp dụng cho `Emissive > 1.0`), `ACES Filmic Tone Mapping` và `MSAA 4x / SMAA` để giữ cạnh sắc nét.

---

## PHẦN C: BẢNG NGHIỆM THU TỪNG GIAI ĐOẠN (`QA GATE CHECKLIST`)

| Mốc Build | Hạng mục Kiểm tra | Tiêu chuẩn Đạt (`PASS`) | Điều kiện Loại bỏ (`FAIL`) |
| :--- | :--- | :--- | :--- |
| **`v0.5`** | **Hiệu năng & Vật lý 2.5D** | Đạt `60+ FPS` khi $2$ đợt lính giao tranh dưới trụ; không dùng `Rigidbody` 3D; lính sinh $6$ con/$30\text{s}$ và tản hình quạt đều quanh trụ. | `FPS < 30` (`FPS 3 - 4`); lính xếp hàng dọc đứng chờ hoặc đâm xuyên nhau. |
| **`v0.6`** | **Lỗi Trắng Bệt, Trụ & FCT** | Hit Flash chỉ cộng sáng viền $25\% - 30\%$; đạn lính rõ màu phe; ruột vòng tầm trụ trong suốt $100\%$; trụ bắn cầu 3D và nứt/bốc khói khi mất máu; số sát thương tách rời. | Mô hình biến trắng bệt; vòng trụ tô đỏ đặc; trụ bắn tia laser vào lính; số sát thương dính chùm. |
| **`v0.7`** | **Scale 3D & Độ cao Thanh máu** | Yasuo chiếm $7.5\% - 9.0\%$ chiều cao màn hình (cao hơn lính $1.5\times$); thanh máu bám sát đỉnh đầu ($15\% - 20\%$ chiều cao); không trượt chân; có bóng xuyên trụ. | Tướng nhỏ ngang lính; thanh máu trôi quá cao; bệ trụ quá to; nhân vật biến mất sau trụ. |
| **`v0.8`** | **HUD Hextech & Minimap** | Viền Hextech uốn cong liền khối; số chấm sáng $\le$ cấp tướng; có mũi tên `R` ở cấp $6$; bảng mở rộng trượt **trái** (ẩn `EN/5` trên Yasuo); Minimap đồng bộ Sương mù sáng/tối. | Khung hộp rời rạc; sáng $9$ chấm ở cấp $6 - 7$; bảng mở rộng nổi trên HUD; hiện `EN/5` cho Yasuo. |
| **`v1.0`** | **Sông Trong suốt & Đồ họa** | Sông nhìn rõ đáy sỏi đá & `Caustics` ở bờ nông, lòng sông xanh rêu trầm; không còn mảng đen `#000000` trên tường đá/bệ trụ; cây/đá mượt (`Smooth Shading`); Yasuo nổi rõ nhờ `Rim Light`. | Sông tối đen như mảng bóng; còn mảng đen kịt trên tường đá/bệ trụ; tán cây lộ mặt tam giác cứng. |