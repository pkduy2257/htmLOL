# ĐẶC TẢ NÂNG CẤP ĐỒ HỌA, GIAO DIỆN (UI/UX) & NGHIỆP VỤ HIỂN THỊ CHUẨN LIÊN MINH HUYỀN THOẠI (100% CHUẨN GAME GỐC)

Tài liệu đặc tả chi tiết từng vị trí neo (`Anchor`), cấu trúc phân lớp (`Z-Order`), bảng màu, trạng thái động, lỗi kết xuất đồ họa và quy tắc nghiệp vụ của *Liên Minh Huyền Thoại (Summoner's Rift)* bản gốc, giúp loại bỏ hoàn toàn sự nhầm lẫn ngữ cảnh trong quá trình triển khai.

---

## Đánh giá Hiện trạng Bản dựng & Các Lỗi Nghiêm trọng Cần Xử lý Ngay

Qua đối chiếu trực tiếp từ toàn bộ ảnh chụp màn hình bản dựng (góc nhìn xa, góc nhìn cận cảnh giao tranh lính, góc nhìn cạnh trụ và hình nộm phòng tập), có các nhóm sai lệch bắt buộc phải khắc phục:

1. **Lỗi Kết xuất Alpha Decal (Khối vuông đen):** Quanh chân trụ đường giữa và dọc chân vách đá xuất hiện các mảng hình chữ nhật/hình vuông màu đen kịt chứa đốm sáng xanh — đây là lỗi không bật kênh trong suốt (`Alpha Cutout / Transparency`) cho các decal hoa cỏ, rêu bám mặt đất.
2. **Sai lệch Thanh máu & Tài nguyên trên đầu:** Ở cấp $6$, thanh Nhịp (`Flow`) dưới chân thanh máu Yasuo bị biến mất hoàn toàn; thanh máu trụ bị đặt tọa độ quá thấp (đè ngang đầu nhân vật); thanh máu lính đánh xa bay lệch cao lên góc trên-trái và quá mờ (đặc biệt thanh máu lính đỏ gần như tàng hình).
3. **Sai lệch Hình nộm Mục tiêu (`Target Dummy`) & Đạn lính:** Hình nộm Teemo lúc không hiện thanh máu, lúc hiện thanh vàng trơn không vạch chia và thiếu hoàn toàn bảng thống kê DPS/Tổng sát thương. Đạn bắn của lính đánh xa đang là các chấm tròn trắng mờ vô định thay vì tia phép xanh/đỏ có đuôi sáng.
4. **Sai lệch Nghiệp vụ HUD & Khung đồng đội:** Góc phải trên bản đồ nhỏ đang hiển thị thừa chân dung của chính Yasuo; số điểm tích trữ (`2`) của Mắt Vật Tổ đang đặt sai ở góc trên-phải; dư thừa một nút biểu tượng túi đồ màu xanh nằm bên phải thanh Vàng; thiếu khung thông tin mục tiêu góc trên-trái.
5. **Lỗi Va chạm Lính & Bóng đổ gắt:** Các lính đánh xa cùng phe bị đâm xuyên chồng lấn vào nhau (`Mesh Clipping`); bóng đổ xuống mặt đất quá đen và sắc cạnh thay vì bóng mềm ngả xanh lam lạnh; cây cối ven tường còn dạng khối đa giác thô (`Low-Poly`) thiếu họa tiết vẽ tay.

---

## Phần 1: Hệ thống Thanh Máu & Tài nguyên Trên Đầu (`Overhead Healthbar`)

### 1. Thanh Máu & Tài nguyên Tướng (Cấu trúc Khối Thống nhất)
Toàn bộ cụm thanh máu trên đầu tướng là **một khối chữ nhật liền mạch duy nhất** có viền đen bao ngoài dày $1 - 2\text{px}$, tuyệt đối không tách rời các thành phần:
* **Ô Cấp độ (`Level Badge` – Bên trái khối):** Hình lục giác bo góc nền xanh đen đậm, viền kim loại vàng đồng, chữ số cấp độ màu trắng in đậm căn giữa.
  * *Quy chuẩn 100%:* Ô cấp độ trên đầu nhân vật **KHÔNG có vòng tròn kinh nghiệm (`XP Ring`)** bao quanh (vòng XP màu tím chỉ tồn tại duy nhất ở Ảnh đại diện trên HUD phía dưới). Ô này chỉ lóe sáng vàng trong $0.5\text{s}$ tại khoảnh khắc lên cấp.
* **Thanh Máu (`Health Bar` – Nửa trên bên phải, chiếm $75\%$ chiều cao):**
  * *Màu mặc định (Colorblind OFF):* Bản thân = Xanh lá tươi (`#2ECC40`), Đồng minh = Xanh lá, Kẻ địch = Đỏ (`#D92B2B`).
  * *Chế độ Mù màu (Colorblind ON – chuẩn thi đấu):* Bản thân = Vàng kim (`#E6C229`), Đồng minh = Xanh lam (`#2F80ED`), Kẻ địch = Đỏ (`#D92B2B`).
  * *Vạch chia máu (`Health Ticks` – Bắt buộc ở cả 2 chế độ):* Vạch dọc màu đen mảnh ($1\text{px}$) tại mỗi mốc **$100$ máu** và vạch đen đậm ($2 - 3\text{px}$) tại mỗi mốc **$1000$ máu**. Khi máu tối đa vượt ngưỡng $3000 - 4000$, các vạch $100$ máu tự động mờ dần để tránh làm đen đặc thanh máu.
* **Thanh Tài nguyên (`Resource Bar` – Nửa dưới bên phải, chiếm $25\%$ chiều cao):**
  * Bắt buộc gắn liền **ngay bên dưới thanh máu** (khắc phục lỗi mất thanh Nhịp ở cấp $6$ và lỗi thanh Nhịp nổi tách rời phía trên ở cấp $2$).
  * *Màu chuẩn:* Năng lượng (`Mana`) = Xanh dương (`#2980B9`); Nội năng (`Energy` – Zed, Lee Sin) = Vàng tươi (`#F1C40F`); **Nhịp (`Flow` – Yasuo)** = Trắng sáng khi đang tích ($0\% - 99\%$) và chuyển sang **Cam/Vàng rực phát sáng** khi đạt $100\%$.

### 2. Nghiệp vụ Động & Thứ tự Đè lớp (`Z-Order`)
* **Thanh trượt mất máu (`Damage Trail`):** Khi chịu sát thương, máu thực tế tụt ngay lập tức; một dải màu trắng sáng (hoặc đỏ cam nếu trúng sát thương dồn lớn) giữ nguyên vị trí cũ trong $0.15\text{s}$ rồi trượt mượt về mốc máu mới trong $0.35\text{s}$.
* **Cơ chế Co giãn Lá chắn (`Dynamic Shield Scaling`):** Lá chắn nối tiếp vào mép phải phần máu hiện tại. Nếu $\text{Máu hiện tại} + \text{Lá chắn} > \text{Máu tối đa}$, toàn bộ phần máu và các vạch chia $100/1000$ tự động co tỷ lệ lại để nhường chỗ cho lá chắn nằm gọn trong chiều dài cố định, tuyệt đối không làm tràn khung.
  * *Phân màu:* Lá chắn thường (nội tại Yasuo, W Lee Sin) = Trắng đục; Lá chắn phép = Tím sáng; Lá chắn vật lý = Cam đất; Máu xám = Xám tro bán trong suốt.
* **Thanh Khống chế & Miễn nhiễm (`CC & Invulnerability Bar`):** Khi chịu khống chế cứng, tên người chơi phía trên thanh máu ẩn đi, thay bằng tên hiệu ứng in hoa (`CHOÁNG`, `HẤT TUNG`, `TRÓI`, `CÂM LẶNG`) kèm thanh tiến trình trắng rút dần từ phải sang trái. Khi *Không thể cản phá*, viền thanh máu phát sáng trắng; khi *Bất tử*, viền sáng vàng kim; khi *Không thể chỉ định*, toàn bộ thanh giảm độ đục còn $40\%$.
* **Thứ tự Ưu tiên hiển thị (`Z-Order`):** Luôn nổi trên mọi vật thể 3D và hiệu ứng kỹ năng theo thứ tự từ trên xuống: **Bản thân $\rightarrow$ Tướng địch $\rightarrow$ Tướng đồng minh $\rightarrow$ Quái khủng (Baron/Rồng) $\rightarrow$ Trụ/Nhà lính $\rightarrow$ Hình nộm $\rightarrow$ Lính & Quái thường**.

### 3. Chuẩn hóa Thanh Máu Lính, Trụ & Hình nộm Phòng Tập (`Target Dummy`)
* **Thanh máu Lính (`Minion Healthbar`):**
  * Căn chỉnh lại điểm neo (`Overhead Anchor`) nằm chính giữa ngay phía trên đầu từng lính (sửa lỗi bay quá cao và lệch sang trái như ở ảnh chụp).
  * Tăng độ dày thanh lên $4 - 5\text{px}$ có viền đen $1\text{px}$ rõ nét; màu xanh lam tươi (`#2F80ED`) cho lính đồng minh và đỏ rực (`#D92B2B`) cho lính địch (khắc phục lỗi thanh máu lính đỏ quá mờ gần như tiệp vào nền đất).
* **Thanh máu Trụ Phòng Thủ (`Turret Healthbar`):**
  * Đẩy tọa độ điểm neo lên **phía trên đỉnh viên pha lê năng lượng** của trụ (sửa lỗi thanh máu trụ bị đặt quá thấp, đè vào đầu Yasuo khi đứng sát chân trụ).
  * Hiển thị thanh máu cỡ lớn chia làm **$5$ phân đoạn đều nhau** bằng vạch trắng/vàng đậm đại diện cho $5$ lớp giáp trụ (`Turret Plates` — biến mất sau phút $14$), kèm biểu tượng chiếc khiên bảo vệ ở đầu thanh.
* **Thanh máu & Bảng Thông số Hình nộm (`Practice Target Dummy`):**
  * Luôn hiển thị thanh máu cố định trên đầu hình nộm Teemo (không bị biến mất hoặc hiển thị thanh vàng trơn không vạch chia): sử dụng thanh máu chuẩn của kẻ địch (màu đỏ có vạch chia $100/1000$ máu) kèm ô cấp độ/biểu tượng hình nộm.
  * **Nghiệp vụ Bảng Thông số Sát thương (Bắt buộc trong Phòng Tập):** Ngay phía dưới thanh máu (hoặc ngay cạnh thân hình nộm) hiển thị cụm $3$ dòng số liệu màu trắng/vàng có viền đen cập nhật theo thời gian thực khi bị tấn công: `DPS` (Sát thương/giây), `Tổng` (Tổng sát thương trong chuỗi giao tranh) và `Cuối` (Sát thương của đòn đánh gần nhất); tự động đặt lại sau $5\text{s}$ không chịu sát thương và tự hồi đầy máu về $100\%$.

---

## Phần 2: Giao diện HUD Trung tâm Phía dưới (`Bottom Center HUD`)

Toàn bộ cụm HUD trung tâm phóng to thêm $10\% - 15\%$ theo tỷ lệ màn hình $16:9$, sử dụng tài nguyên vector/PNG độ phân giải cao cho các đường viền kim loại Hextech vàng đồng, chia cố định thành **4 khối liền mạch từ trái sang phải**:

### Khối 1: Bảng Chỉ số Chiến đấu (`Stats Panel` – Cực trái)
Gắn liền vào mép trái khung ảnh đại diện, bố cục **2 cột × 4 hàng** giãn khoảng cách thoáng, căn lề thẳng hàng, dùng font *Spiegel* hoặc *Beaufort for LOL*:

| Hàng | Cột Trái (Tấn công / Vật lý) | Cột Phải (Phép / Phòng thủ / Đa dụng) |
| :--- | :--- | :--- |
| **Hàng 1** | **SMCK (`AD`)** – Rìu cam | **SMPT (`AP`)** – Cầu phép tím/xanh |
| **Hàng 2** | **Giáp (`Armor`)** – Khiên vàng | **Kháng Phép (`MR`)** – Vòng tròn xanh lơ |
| **Hàng 3** | **Tốc độ đánh (`AS`)** – Song kiếm vàng | **Điểm hồi kỹ năng (`AH`)** – Đồng hồ cát xanh |
| **Hàng 4** | **Tỉ lệ Chí mạng (`Crit`)** – Tia lửa đỏ | **Tốc độ di chuyển (`MS`)** – Giày trắng/vàng |

* *Bảng mở rộng (`C`):* Nhấn giữ phím `C` hoặc bấm nút mũ giáp bên trái avatar để bật bảng phụ hiển thị $8$ chỉ số nâng cao (Hồi máu, Hồi tài nguyên, Sát lực/Xuyên giáp, Xuyên kháng phép, Hút máu, Hút máu toàn phần, Tầm đánh, Kháng hiệu ứng).

### Khối 2: Khung Ảnh đại diện (`Champion Portrait`)
* **Chân dung tròn & Vòng Kinh nghiệm (`XP Ring`):** Chân dung đặt trong khung Hextech vàng đồng; vòng cung **màu tím phát sáng** dày và sắc nét chạy bao quanh mép ngoài khung avatar để hiển thị tiến trình kinh nghiệm.
* **Ô Cấp độ:** Hình tròn nhỏ nền đen viền vàng đồng căn chuẩn chính xác tại góc **dưới-bên phải** khung ảnh đại diện (không bị xô lệch hay đè vào mặt tướng).
* **Hai nút bật/tắt phụ:** Đặt gọn tại góc **dưới-bên trái** khung ảnh đại diện (nút mũ giáp mở Bảng chỉ số và nút viên ngọc mở Bảng thông số Ngọc đang dùng), hiển thị rõ nét không bị cắt xén hay chìm vào viền.

### Khối 3: Cụm Kỹ năng, Bùa lợi & Thanh Máu/Tài nguyên (Trung tâm)
* **Hàng trên cùng (Phía trên khung kỹ năng):**
  * *Thanh Bùa lợi (`Buff Bar`):* Căn trái ngay phía trên biểu tượng Nội tại / Q. Kích thước ô chuẩn $24 \times 24\text{px}$, viền đen mảnh (bỏ viền xanh dày), có lớp quét đồng hồ đếm ngược (`Radial Sweep`) và số tầng ở góc dưới-phải. Bất lợi (`Debuffs`) tách riêng sang bên phải với viền đỏ mảnh.
  * *Mũi tên Nâng cấp Kỹ năng (`Level-Up Buttons`):* Chỉ hiển thị khi có điểm kỹ năng chưa cộng (chiêu R chỉ hiện mũi tên nâng cấp tại các mốc cấp $6, 11, 16$). Thiết kế mũi tên vàng sắc cạnh căn chính giữa từng ô Q, W, E, R, phát sáng nhấp nháy nhẹ.
* **Hàng giữa (Từ trái sang phải):**
  1. **Nội tại (`Passive`):** Ô vuông nhỏ hơn Q/W/E/R đặt ở mép trái ngoài cùng.
  2. **4 Kỹ năng chính (`Q`, `W`, `E`, `R`):** $4$ ô vuông bằng nhau. Phím tắt nằm trong ô vuông nhỏ tối bán trong suốt sát góc **dưới-bên trái**; chi phí tài nguyên (nếu có) nằm ở góc **trên-bên phải**.
  3. **Chấm Cấp độ Kỹ năng (`Skill Rank Pips`):** Nằm ngay sát mép dưới mỗi ô kỹ năng ($5$ chấm cho Q, W, E và $3$ chấm cho R). Các bậc đã học phát sáng **màu vàng cam rực** rõ nét, các bậc chưa học có nền tối rỗng.
  4. **2 Phép Bổ Trợ (`D`, `F`):** $2$ ô vuông nhỏ đặt sát bên phải chiêu R, phím tắt đặt gọn ở góc dưới-bên trái.
* **6 Trạng thái Nghiệp vụ Bắt buộc của Ô Kỹ năng:**
  1. *Sẵn sàng:* Đầy đủ màu sắc, viền kim loại chuẩn.
  2. *Đang hồi chiêu:* Phủ màn tối xanh xám quét ngược chiều kim đồng hồ từ vị trí $12$ giờ; số giây in đậm căn giữa (chuyển sang $1$ chữ số thập phân dạng `0.8` khi dưới $1.0\text{s}$).
  3. *Không đủ tài nguyên / điều kiện:* Phủ màu xanh dương đậm (thiếu Mana) hoặc làm xám tối (như R Yasuo khi không có mục tiêu bị hất tung).
  4. *Bị khóa do Khống chế (`CC Locked`):* Phủ tối kèm dấu gạch chéo đỏ mảnh.
  5. *Cửa sổ Tái kích hoạt (`Recast / Active`):* Đường viền ánh sáng vàng rực chạy xoay quanh mép ô (ví dụ: cửa sổ giữ lốc Q3 Yasuo hoặc Q2/W2/E2 Lee Sin).
  6. *Chưa học:* Chuyển tông trắng đen và giảm độ sáng $60\%$.
* **Hàng dưới cùng (Thanh Máu & Tài nguyên HUD):**
  * *Thanh Máu:* Xanh lá có chuyển sắc dọc (`Gradient`) và vân chìm; chữ số `Máu hiện tại / Máu tối đa` căn giữa màu trắng in đậm; chỉ số hồi máu/giây (`+2.0`) căn lề phải.
  * *Thanh Tài nguyên:* Nằm ngay sát dưới thanh máu, cùng chiều rộng; với Yasuo hiển thị `100 / 100` (hoặc `Nhịp 100%` bằng font chuẩn) kèm vệt sáng chạy dọc thanh khi đầy.

### Khối 4: Túi đồ, Phụ kiện, Biến Về & Vàng (`Inventory Block` – Cực phải)
* **Lưới 6 ô Trang bị chính ($2$ hàng $\times$ $3$ cột):** Hàng trên phím `1, 2, 3`; hàng dưới phím `5, 6, 7`. Chữ số phím tắt nhỏ gọn, màu trắng nhạt, ép sát vào góc **trên-bên trái** từng ô.
* **Cột Phụ kiện & Biến Về (Tách nhẹ sang phải lưới 6 ô trang bị):**
  * *Ô trên – Phụ kiện (Mắt vật tổ – phím `4`):* Tách biệt rõ khỏi ô số `3`. Chữ phím tắt `4` đặt ở góc **trên-bên trái**; **số điểm tích trữ (`1` hoặc `2`) bắt buộc đặt ở góc dưới-bên phải** (sửa lỗi số `2` đang nằm ở góc trên-phải trong ảnh chụp).
  * *Ô dưới – Nút Biến Về (phím `B`):* Nút tròn/bo góc độc lập viền vàng đồng, phát sáng xanh khi đang vận Biến Về.
* **Thanh Vàng (`Gold Bar` – Sửa lỗi dư nút Cửa hàng):**
  * Thanh Vàng nằm ngang kéo dài phía dưới toàn bộ cụm Túi đồ + Biến Về, có biểu tượng đồng xu ánh kim và chữ số màu vàng sáng.
  * **Xóa bỏ hoàn toàn nút biểu tượng túi đồ màu xanh dư thừa** đang nằm bên phải thanh Vàng trong bản dựng hiện tại — trong LMHT bản gốc, chính thanh Vàng đóng vai trò là nút mở Cửa hàng (`P`) khi nhấp chuột trái.

---

## Phần 3: Khung Đồng minh, Bản đồ nhỏ (`Minimap`) & Các Góc Màn hình

### 1. Khung Đội hình Đồng minh (`Team Frames` – Phía trên Minimap)
* **Quy tắc Sửa lỗi Bắt buộc:** Khu vực phía trên Minimap **CHỈ hiển thị tối đa $4$ đồng minh khác**, **TUYỆT ĐỐI KHÔNG hiển thị ảnh đại diện của bản thân người chơi** (xóa bỏ chân dung Yasuo đang xuất hiện thừa ở góc phải phía trên Minimap trong toàn bộ các ảnh chụp).
* **Thành phần mỗi ô đồng minh:** Chân dung tròn, cấp độ, thanh máu xanh lá mỏng, thanh tài nguyên xanh dương mỏng phía dưới và **chấm tròn trạng thái Chiêu cuối** ở góc trên-phải (xanh lục phát sáng = sẵn sàng, xám tối có vòng quét = đang hồi chiêu). Khi tử vong, ảnh chuyển xám đen và hiện số giây đếm ngược màu đỏ.

### 2. Bản đồ nhỏ (`Minimap` – Góc dưới bên phải)
* **Khung Góc nhìn Camera (`Camera Frustum`):** Bắt buộc vẽ dạng **hình thang cân mở rộng về phía trên** (đúng phép chiếu phối cảnh 3D của camera xuống mặt đất), đường viền trắng mảnh mờ — không dùng hình chữ nhật góc vuông.
* **Hệ thống Biểu tượng Chuẩn:**
  * *Tướng:* Vòng tròn chân dung sắc nét, viền mảnh (Bản thân = viền trắng ngoài cùng; Đồng minh = xanh; Kẻ địch = đỏ), vừa khít chiều rộng lòng đường.
  * *Trụ & Nhà lính:* Trụ dùng biểu tượng hình tháp/khiên kèm **vòng tròn tiến trình máu** màu xanh/đỏ co rút theo máu còn lại; Nhà lính dùng hình thoi; Lính dùng chấm tròn nhỏ sắc nét.
  * *Bãi quái rừng & Hình nộm:* Bãi nhỏ (Cóc, Sói, Chim, Người Đá, Cua) = chấm tròn vàng cam khi còn sống; Bãi lớn (Bùa Xanh, Bùa Đỏ, Rồng, Baron/Sâu) = biểu tượng đặc trưng, chuyển thành đồng hồ cát xám (trước $60\text{s}$) và vàng sáng (trước $10\text{s}$) khi sắp hồi sinh. Xóa bỏ chấm vàng lớn bất thường xuất hiện giữa đường trên minimap (hoặc đổi thành biểu tượng nhỏ chuẩn của Hình nộm).
* **Tương tác Chuột trên Minimap:** Nhấn/kéo chuột trái để di chuyển tức thời khung hình thang camera; nhấp chuột phải để ra lệnh di chuyển kèm vẽ **đường dẫn mảnh màu trắng mờ** nối từ tướng tới điểm đích; phát hiệu ứng vòng gợn sóng (`Ping Ripples`) khi có tín hiệu Ping.
* **Nút Tiện ích:** $2$ nút vuông nhỏ (Khóa/Mở Camera – hình máy quay; Cài đặt – hình bánh răng) đặt sát mép dưới-trái khung minimap.

### 3. Góc trên Phải (Tỉ số/FPS) & Góc trên Trái (Mục tiêu/Phòng Tập)
* **Thanh Tỉ số (Góc trên-phải):** Đặt trên dải nền bán trong suốt màu xanh đen đậm (`rgba(10, 20, 30, 0.78)`) viền mảnh, tăng độ sắc nét cho các biểu tượng phụ (song kiếm, lính, đồng hồ) cạnh các con số `0 vs 0 | 0/0/0 | 0 | 00:52`.
* **Hiển thị FPS / Ping:** Nằm ngay dưới góc phải thanh tỉ số, áp dụng đổ bóng chữ (`Drop Shadow`) đen đậm $2\text{px}$ và dùng **chữ số dạng bảng (`Tabular Numerals` / Monospace)** để các con số không bị giật dịch chuyển sang trái/phải khi thay đổi từng khung hình.
* **Khung Thông tin Mục tiêu (`Target Info Frame` – Góc trên-trái):** Chỉ xuất hiện khi nhấp chuột trái vào bất kỳ đơn vị nào (tướng, trụ, lính, mắt xanh, hình nộm, quái), đặt cố định ở góc trên cùng bên trái (tách biệt phía trên nút `PHÒNG TẬP`). Hiển thị ảnh đại diện, cấp độ, thanh máu/tài nguyên kèm con số chính xác, $8$ chỉ số cơ bản, $6$ ô trang bị và hàng bùa lợi/thời gian tồn tại của mắt.
* **Nút Bảng Phòng Tập (`Practice Tool` – Cạnh giữa-trái):** Thu hẹp khoảng cách chữ `PHÒNG TẬP`, chỉnh lại `Padding`, nâng cấp viền sang ánh kim Hextech kèm nút mũi tên kép (`>>` / `<<`) đóng mở.

---

## Phần 4: Khắc phục Lỗi Kết xuất 3D, Đạn đạo Lính, Va chạm & Môi trường

### 1. Sửa Lỗi Kết xuất Kỹ thuật (Phát hiện từ Ảnh Cận cảnh)
* **Sửa Lỗi Khối Vuông Đen Alpha (`Alpha Cutout Bug`):** Kiểm tra lại toàn bộ vật liệu (`Material / Shader`) của các decal hoa cỏ, rêu phong quanh chân trụ và chân vách đá; bật chế độ `Alpha Clipping / Transparent Blending` để loại bỏ hoàn toàn các tấm hình vuông đen kịt có đốm xanh đang nổi cộm trên mặt đất.
* **Làm lại Đạn đạo Lính Đánh xa (`Caster Minion Projectiles`):** Loại bỏ hoàn toàn các chấm tròn trắng mờ không có hình khối đang bay giữa các đợt lính. Thay thế bằng tia năng lượng phép có lõi sáng và vệt đuôi (`Trail Renderer`): **màu xanh lam phát sáng (`#38BDF8`)** cho lính phe Xanh và **màu đỏ cam rực (`#EF4444`)** cho lính phe Đỏ, kèm hiệu ứng tia lửa vỡ nhỏ khi chạm mục tiêu.
* **Sửa Lỗi Chồng lấn Mô hình Lính (`Minion Mesh Clipping`):** Tăng độ ưu tiên của thuật toán tránh va chạm cục bộ (`RVO / Separation Steering`) theo đúng `Pathing Radius` cho lính cùng phe để các lính đánh xa và lính cận chiến tự động dàn hàng ngang khi giao tranh, tuyệt đối không đâm xuyên lồng vào nhau.
* **Chỉnh lại Vị trí Pha lê Trụ & Cây cối Ven đường:**
  * Nâng viên pha lê năng lượng màu xanh lam lên **lơ lửng rõ ràng phía trên đỉnh bệ trụ** (không để cắm chìm/lấn vào phần mũ trụ như ảnh cận cảnh), thêm vầng hào quang xanh và tia sáng mảnh nối xuống lõi trụ, kèm vòng tròn ranh giới tầm bắn mờ dưới đất (trong Phòng Tập) và tia laser đỏ khi khóa mục tiêu.
  * Nâng cấp mô hình cây cối dọc vách đá từ dạng khối đa giác phẳng (`Low-Poly Faceted`) sang tán lá bo mềm có họa tiết vẽ tay (`Hand-Painted Stylized Texture`) đồng nhất với phong cách nghệ thuật Summoner's Rift.

### 2. Địa hình, Mắt Xanh, Bụi cỏ & Mặt nước Sông
* **Xóa Cụm Cỏ Thừa & Nâng cấp Mắt Xanh:** Xóa bỏ hoàn toàn cụm cỏ nhỏ tách rời nằm dưới chân con mắt xanh ở cửa sông đường giữa (khu vực này chỉ có duy nhất một bụi cỏ dài dọc bờ sông); thêm vòng tròn tầm nhìn mờ bán kính $900$ đơn vị và các hạt sáng xanh bay lên từ đỉnh mắt.
* **Tương tác Bụi cỏ (`Interactive Brush Shader`):** Gắn chuyển động đung đưa theo gió (`Vertex Sway`) và hiệu ứng rẽ cỏ khi nhân vật bước ngang qua. Khi tướng tiến vào bụi cỏ, mô hình nhân vật chuyển sang trạng thái **bán trong suốt** kèm viền sáng mờ báo hiệu đang ẩn nấp.
* **Mặt nước Sông (`River Water Shader`):** Xóa đường cắt cứng giữa cỏ và nước bằng lớp bờ đá cuội/đất ẩm có bọt sóng mờ. Loại bỏ hoàn toàn các đốm bầu dục trắng tĩnh; chuyển sang tông **xanh rêu / xanh xám trầm**, làm trong suốt vùng nước nông sát bờ để lộ sỏi đá và vân khúc xạ (`Caustics`) dưới đáy cùng hai lớp bản đồ pháp tuyến (`Dual Scrolling Normal Maps`) trôi chậm ngược chiều nhau.
* **Hòa trộn Địa hình & Đuốc Động:** Dùng `Splatmap Blending` làm mềm biên giữa đất nện đường giữa và thảm cỏ hai bên; tăng độ nổi khối (`Normal Map`) và rêu phong cho hoa văn đá tâm đường giữa. Gắn nguồn sáng điểm (`Point Light`) màu cam ấm nhấp nháy nhẹ tại các chậu đuốc đá ven sông.

---

## Phần 5: Hệ thống Ánh sáng, Bóng đổ Mềm, Phân cấp Thị giác & Hậu kỳ

* **Sửa Lỗi Bóng đổ Quá đen (`Harsh Shadow Fix`):** Thay thế bóng đổ đen kịt, viền sắc gắt dưới chân Yasuo, lính, trụ và hình nộm bằng **bóng đổ mềm (`Soft PCF Shadows`)** có độ mờ tự nhiên và ngả tông **xanh lam lạnh** đặc trưng của Summoner's Rift; kết hợp thêm một lớp bóng đổ tiếp xúc (`Contact Shadow`) hình elip dịu ngay sát lòng bàn chân để mô hình bám chắc xuống nền đất.
* **Phân cấp Giá trị Thị giác $4$ Tầng (`Riot Value Hierarchy`):**
  1. *Nền bản đồ:* Hạ độ bão hòa (`Saturation`) nền cỏ xuống $10\% - 15\%$ (tổng thể duy trì $20\% - 35\%$), độ tương phản mềm để làm phông nền sạch.
  2. *Cấu trúc tường đá, cây cối, công trình:* Độ tương phản trung bình, tăng cường `Ambient Occlusion` đậm ở chân vách đá, bậc thang bờ sông và chân trụ.
  3. *Lính, Quái rừng, Mắt:* Độ bão hòa cao hơn nền đất, thêm độ bóng kim loại nhẹ (`Specular Highlight`) trên giáp vai lính cận chiến và quả cầu phép phát sáng ở đầu trượng lính đánh xa.
  4. *Tướng & Hiệu ứng Kỹ năng:* Độ tương phản và độ sáng cao nhất; bổ sung đổ bóng vẽ tay (`Baked Cavity/AO`) và viền sáng nhẹ (`Rim Light`) tách mô hình Yasuo khỏi nền đất, bật `Bloom` riêng cho kỹ năng và chí mạng.
* **Sương mù Chiến tranh & Khử Răng cưa:** Làm mềm biên chuyển tiếp Sương mù Chiến tranh (`Soft Feathered Edge`, giảm $45\%$ độ sáng và phủ sắc xanh lam lạnh `Navy Tint`), phủ lớp sương mù xanh trầm cực mỏng dưới lòng sông trũng và bật khử răng cưa `MSAA 4x` hoặc `TAA`.

---

## Phần 6: Nghiệp vụ Tương tác Thế giới 3D, Camera & Âm thanh Không gian

### 1. Phản hồi Đặc thù Tướng, Chỉ báo Kỹ năng & Sát thương Nổi
* **Vòng Đếm Hồi chiêu Mục tiêu Chiêu E Yasuo (`On-Target Cooldown Ring`):** Ngay khi lướt qua một đơn vị bằng *Quét Kiếm*, bắt buộc vẽ một **vòng tròn phát sáng màu xanh dương mảnh** nằm phẳng sát mặt đất quanh chân mục tiêu đó, rút ngắn dần theo chiều kim đồng hồ tương ứng hồi chiêu nội tại ($10/9/8/7/6\text{s}$).
* **Dấu hiệu Lốc Xoáy Q3 & Trạng thái Nhịp:** Lưỡi kiếm phát sáng nhẹ ở $1$ tầng Q; khi đủ $2$ tầng (Q3 sẵn sàng), kích hoạt dải gió xoáy trắng xanh quay liên tục quanh thân và dưới chân Yasuo trong $6\text{s}$ kèm tiếng gió rít; thêm vệt sáng xanh lướt qua giáp khi thanh *Nhịp* đạt $100\%$.
* **Tooltip & Chỉ báo Kỹ năng (`Cast Indicators`):** Di chuột lên ô kỹ năng ở HUD sẽ hiện bảng chú giải nền xanh đen viền vàng đồng kèm chiếu vòng/đường tầm chiêu màu xanh lam mờ xuống mặt đất (mã màu công thức: Cam = `AD`, Xanh ngọc = `AP`, Xanh lá = `HP`, Vàng đất = `Armor`, Tím = `MR`). Hỗ trợ đầy đủ $3$ chế độ dùng chiêu (Dùng nhanh, Dùng thường chuột phải hủy, Dùng nhanh có chỉ báo).
* **Chớp Trúng đòn (`Hit Flash`) & Số Sát thương Nổi (`Floating Combat Text`):** Mục tiêu trúng đòn lóe sáng viền trắng/vàng trong $0.08\text{s}$. Số sát thương bay lên theo quỹ đạo parabol ngắn phân màu tuyệt đối: Vật lý thường = Đỏ cam; **Vật lý Chí mạng** = Cam rực cỡ lớn kèm biểu tượng tia lửa; Phép = Tím xanh; Sát thương Chuẩn = Trắng sáng; Hồi máu = Xanh lá sáng; Vàng hạ gục lính = Vàng kim (`+14g / +21g`).

### 2. Con trỏ Hextech, Camera Chuẩn & Âm thanh Không gian
* **Hệ thống Con trỏ & Viền sáng Mục tiêu:**
  * Con trỏ găng tay bọc thép Hextech vàng đồng (mặc định), đổi sang thanh kiếm đỏ (trỏ vào địch), hồng tâm đỏ (lệnh `Attack Move`), và mũi tên cuộn màn hình (chạm $4$ cạnh).
  * Viền sáng ngoại vi (`Fresnel Rim Outline`) khi di chuột qua thực thể: Đỏ rực (địch), Xanh ngọc (đồng minh), Vàng nhạt (vật thể tương tác).
  * Chỉ báo điểm nhấp chuột $4$ mũi tên hội tụ trên mặt đất: Xanh lục (di chuyển thường), Đỏ cam (tấn công di chuyển).
* **Camera Chuẩn Cạnh tranh:** Góc chiếu phối cảnh cố định (`Pitch ~56°`, `FOV ~40° - 45°`), khóa trần phóng xa (`Zoom Out`) ở độ cao chuẩn, chỉ cho phép phóng to (`Zoom In`). Nhấn giữ `Space` trượt camera về tâm tướng kèm chiếu **luồng sáng cột màu vàng nhạt và mũi tên chỉ xuống trên đầu nhân vật**.
* **Âm thanh Không gian Theo Camera (`Camera-Centric Spatial Audio`):** Tính toán suy giảm âm lượng và phân kênh trái/phải theo **tọa độ tâm Camera đang quan sát** (không theo tọa độ tướng). Tách biệt rõ âm sắc: đòn đánh thường (kim loại gọn), chí mạng (sắc bén, vang dày), đánh vào lá chắn (trầm đục), tiếng bíp đỏ khi bị trụ khóa mục tiêu, và tiếng đồng xu rơi khi kết liễu lính.