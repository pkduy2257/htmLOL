# TECHNICAL DESIGN DOCUMENT (TDD): KIẾN TRÚC HỆ THỐNG BẢNG NGỌC, ĐƯỜNG ỐNG GIAO TRANH & HẠ TẦNG ENGINE MOBA (CẬP NHẬT PATCH 26.23)

Tài liệu kỹ thuật đặc tả toàn diện theo chuẩn **League of Legends Patch 26.23**, loại bỏ hoàn toàn các dữ liệu cũ (như *Đá Vạn Năng*, *Đạo Chích*, *Tăng Tốc Pha*, cơ chế giảm hồi chiêu cũ của *Thiên Thạch Bí Ẩn*) và phân tách rạch ròi từ **Ngọc Siêu Cấp (Keystones)** đến **Ngọc Cao Cấp / Ngọc Phụ (Minor Runes)**, đường ống xử lý giao tranh, thông số bộ kỹ năng của bộ tướng **Yasuo – Zed – Lee Sin** cùng hạ tầng engine thực thi.

---

## Phần 1: Cơ chế Thuật toán & Tương tác Tướng của Ngọc Siêu Cấp (Keystones)

Hệ thống ngọc hiện hành chia làm **5 Hệ (Paths)** với **16 Ngọc Siêu Cấp**. Mọi ngọc đều tuân thủ nguyên tắc **Chống đệ quy (`ProcDamage` Flag)** và quy đổi **Sức Mạnh Thích Ứng (`Adaptive Force`: $1\text{ AF} = 0.6\text{ Bonus AD}$ hoặc $1.0\text{ AP}$)**.

### 1. Hệ Chuẩn Xác (Precision) – Giao tranh Kéo dài & Tối ưu Đòn đánh
* **Sẵn Sàng Tấn Công (`Press the Attack`):**
  * *Thuật toán:* Theo dõi đơn mục tiêu (`LockedTargetId`) trong cửa sổ $4\text{s}$. Đánh trúng cùng mục tiêu $3$ đòn (hoặc kỹ năng mang nhãn `CanApplyOnHit` như Q Yasuo) sẽ kích nổ $40 - 180$ sát thương thích ứng (`ProcDamage`) và mở trạng thái khuếch đại $+8\%$ toàn bộ sát thương của người dùng (trừ Sát thương Chuẩn) cho đến khi rời giao tranh. Nếu đổi mục tiêu trước đòn thứ $3$, bộ đếm đặt lại về $0$.
  * *Tương tác tướng:* Cực mạnh trên các tướng có kỹ năng hủy hoạt ảnh đòn đánh hoặc đòn đánh đa nhịp (Renekton W, Lucian, Shyvana) vì có thể kích nổ chỉ trong $< 0.6\text{s}$.
* **Nhịp Độ Chết Người (`Lethal Tempo`):**
  * *Thuật toán:* Mỗi đòn đánh thường lên tướng địch cấp $1$ tầng (tối đa $6$ tầng, duy trì $6\text{s}$), tăng $5\%$ (cận chiến) / $4\%$ (đánh xa) Tốc độ đánh mỗi tầng. Ở $6$ tầng, bật cờ `UncapAttackSpeed` (vượt trần $2.50$) và chèn hiệu ứng đính kèm (`On-Hit`) gây $9 - 30$ (cận chiến) / $6 - 24$ (đánh xa) sát thương thích ứng, tăng thêm $+1\%$ sát thương cho mỗi $1\%$ tốc độ đánh cộng thêm. Khi hết $6\text{s}$, kích hoạt **Rớt bậc thang (`Step-down Decay`)** trừ $1$ tầng mỗi $0.5\text{s}$.
  * *Tương tác tướng:* Yasuo và Yone nhận lợi ích kép vì tốc độ đánh cộng thêm từ *Nhịp Độ Chết Người* trực tiếp rút ngắn hồi chiêu và thời gian vận chiêu (`CastTime`) của chiêu Q.
* **Bước Chân Thần Tốc (`Fleet Footwork`):**
  * *Thuật toán (Cập nhật Patch 26.16):* Tích lũy thanh năng lượng động học `EnergizedCharge` ($0 \rightarrow 100$) qua di chuyển ($1$ điểm / $24$ đơn vị) và đòn đánh thường ($+6$ điểm). Tại $100$ điểm, đòn đánh kế tiếp hồi $15 - 160$ (cận chiến) / $9 - 96$ (đánh xa) $+ 10\%\text{ Bonus AD} + 5\%\text{ AP}$ máu và tăng $20\%$ (cận chiến) / $15\%$ (đánh xa) tốc độ di chuyển trong $1\text{s}$. Đánh lên lính chỉ còn $15\%$ hiệu quả hồi máu cho mọi tướng.
  * *Tương tác tướng:* Tương tác cộng hưởng với các trang bị tích điện như *Kiếm Điện Voltaic* (tích điện nhanh qua kỹ năng lướt của Yasuo/Akali).
* **Chinh Phục (`Conqueror`):**
  * *Thuật toán:* Tích tối đa $12$ tầng trong $5\text{s}$ ($+2$ tầng cho cận chiến/kỹ năng; $+1$ tầng cho đòn đánh xa; sát thương theo thời gian bị khóa `DoT_ICD = 5s`). Mỗi tầng cấp $1.8 - 4.0$ Sức Mạnh Thích Ứng; tại $12$ tầng, hồi máu bằng $8\%$ (cận chiến) / $5\%$ (đánh xa) sát thương thực tế gây lên tướng (không bị chia $33\%$ với kỹ năng diện rộng).
  * *Tương tác tướng:* Lee Sin và Riven tối ưu hóa nhờ chuỗi dệt kỹ năng xen kẽ đòn đánh thường (`Ability -> AA -> Ability`), lấp đầy $12$ tầng trong $1.5\text{s}$.

### 2. Hệ Áp Đảo (Domination) – Dồn Sát thương & Đột kích
* **Sốc Điện (`Electrocute`):**
  * *Thuật toán:* Hàng đợi cửa sổ trượt $3\text{s}$ lưu trữ `(SourceID, Timestamp)`. Khi ghi nhận đủ $3$ nguồn sát thương độc lập, kích nổ $30 - 220 + 10\%\text{ Bonus AD} + 5\%\text{ AP}$ sát thương thích ứng (`ProcDamage`), hồi chiêu $25 - 20\text{s}$.
  * *Tương tác tướng:* Zed kích hoạt ngay lập tức ở cấp 3 với combo `W -> E -> Q` (đòn đánh và kỹ năng của phân thân được tính chung `SourceID` với kỹ năng gốc của Zed, buộc phải dùng đủ 3 loại hành động).
* **Thu Thập Hắc Ám (`Dark Harvest`):**
  * *Thuật toán:* Lắng nghe `OnPostDamage`; nếu mục tiêu có $\text{HP} < 50\%$, gây $20 - 80 + 10\%\text{ Bonus AD} + 5\%\text{ AP} + 5 \times \text{Số linh hồn}$ sát thương thích ứng, cộng $+1$ linh hồn vĩnh viễn (`PermanentSoulStacks`). Hồi chiêu cơ bản $35\text{s}$, đặt lại về $1\text{s}$ ngay khi tham gia hạ gục (`Takedown Reset`).
  * *Tương tác tướng:* Karthus (chiêu cuối R) và Brand (nội tại thiêu đốt) có thể thu hoạch nhiều linh hồn cùng lúc trong giao tranh tổng nhờ cơ chế reset $1\text{s}$.
* **Mưa Kiếm (`Hail of Blades`):**
  * *Thuật toán (Làm lại từ Patch 26.9 & Cập nhật 26.22):* Cấp $90\%$ (cận chiến) / $60\%$ (đánh xa) tốc độ đánh (vượt trần $2.50$) cho $3$ đòn đánh thường lên tướng địch trong cửa sổ $3\text{s}$, hồi chiêu $10\text{s}$. Mỗi đòn đánh được cường hóa gây thêm **$2 - 20 + 12\%\text{ Bonus AD} + 10\%\text{ AP}$ Sát thương Chuẩn** đính kèm. Các kỹ năng tái tạo đòn đánh (`Auto-Attack Reset`) hoàn lại tối đa $+2$ đòn cường hóa.
  * *Tương tác tướng:* Xin Zhao, Rek'Sai và Kai'Sa tận dụng khả năng hủy hoạt ảnh + sát thương chuẩn đính kèm để sốc chết mục tiêu trước khi đối thủ kịp phản ứng.

### 3. Hệ Pháp Thuật (Sorcery) – Cấu rỉa, Thiêu đốt & Cơ động (Cập nhật Lớn Mùa 2026)
* **Thiên Thạch Bí Ẩn (`Arcane Comet`):**
  * *Thuật toán (Làm lại từ Patch 26.9 – Loại bỏ hoàn toàn cơ chế giảm hồi chiêu cũ):* Khi kỹ năng gây sát thương trúng tướng, phóng thiên thạch bay theo quỹ đạo Bézier bậc 2:
    $$B(t) = (1 - t)^2 P_{\text{start}} + 2(1 - t)t P_{\text{control}} + t^2 P_{\text{target}}, \quad t \in [0, 1]$$
    tới tọa độ cố định $P_{\text{target}}(t_0)$ (chạm đất sau $0.825\text{s}$). Gây $15 - 100 + 10\%\text{ Bonus AD} + 5\%\text{ AP}$ sát thương thích ứng, **khuếch đại tuyến tính theo khoảng cách bay lên tới $+100\%$ sát thương (gấp đôi) tại tầm xa $\ge 750$ đơn vị**. Hồi chiêu $20 - 8\text{s}$.
  * *Tương tác tướng:* Tối ưu hóa cho các pháp sư pháo binh tầm xa (Xerath, Lux, Vel'Koz) thay vì các tướng sát thương duy trì tầm gần.
* **Lửa Tử Thần (`Deathfire Touch` – Thay thế vai trò cấu rỉa liên tục từ Patch 26.9):**
  * *Thuật toán:* Không có thời gian hồi chiêu (`No Cooldown`). Mọi kỹ năng gây sát thương áp đặt hiệu ứng thiêu đốt gây $4 - 12 + 7\%\text{ Bonus AD} + 2.5\%\text{ AP}$ sát thương thích ứng mỗi giây. Thời gian đốt phụ thuộc nhãn hành vi: $4\text{s}$ cho `SingleTarget`, $2\text{s}$ cho `AoE`, và $1\text{s}$ cho `DoT/Pet`. Nếu duy trì đốt liên tục trên mục tiêu quá $3\text{s}$, sát thương thiêu đốt tăng thêm **$+75\%$**.
  * *Tương tác tướng:* Brand, Malzahar, Cassiopeia và Rumble duy trì trạng thái đốt liên tục $>3\text{s}$ để kích hoạt ngưỡng khuếch đại $+75\%$.
* **Xung Kích Bão Tố (`Stormraider's Surge` – Thay thế hoàn toàn *Tăng Tốc Pha / Phase Rush* đã bị xóa):**
  * *Thuật toán:* Khi gây lượng sát thương thực tế bằng tối thiểu **$25\%$ Máu tối đa** của một tướng địch trong cửa sổ $3\text{s}$, lập tức nhận $40\%$ (cận chiến) / $30\%$ (đánh xa) Tốc độ di chuyển và $50\%$ Kháng làm chậm trong $3\text{s}$ (hồi chiêu $20 - 10\text{s}$).
  * *Tương tác tướng:* Vladimir, Ryze và Taliyah dùng các combo dồn máu theo phần trăm để bứt tốc truy đuổi hoặc thoát giao tranh, khắc phục điểm yếu lạm dụng chuỗi 3 đòn đánh cấp 1 của *Tăng Tốc Pha* cũ.
* **Triệu Hồi Aery (`Summon Aery`):**
  * *Thuật toán:* Thực thể vật lý chuyển đổi vai trò tấn công (gây $10 - 50 + 15\%\text{ Bonus AD} + 10\%\text{ AP}$ sát thương thích ứng) hoặc hộ mệnh (tạo lá chắn $30 - 100 + 35\%\text{ Bonus AD} + 22.5\%\text{ AP}$). Hồi chiêu phụ thuộc hoàn toàn vào quãng đường bay ngược về chạm Collider chủ nhân.
  * *Tương tác tướng:* Orianna, Lulu và Karma kết hợp chiêu tạo khiên/buff để kích hoạt Aery liên tục 2–3 lần trong một pha giao tranh ngắn.

### 4. Hệ Kiên Định (Resolve) – Chống chịu & Kiểm soát
* **Quyền Năng Bất Diệt (`Grasp of the Undying`):**
  * *Thuật toán (Thông số Patch 26.23):* Tích $4\text{s}$ giao tranh (tụt $1\text{s/s}$ sau $2\text{s}$ rời giao tranh). Đòn đánh kế tiếp lên tướng địch gây sát thương phép bằng **$3.5\%$ Máu tối đa**, hồi **$1.3\%$ Máu tối đa** và tăng vĩnh viễn **$+5$ Máu tối đa** (giảm còn $40\%$ hiệu quả với tướng đánh xa).
  * *Tương tác tướng:* K'Sante, Camille và Shen tận dụng các pha trao đổi ngắn 4s để tích trữ máu vĩnh viễn và tăng tiến sát thương kỹ năng theo Max HP.
* **Dư Chấn (`Aftershock`):**
  * *Thuật toán:* Lắng nghe `OnApplyCrowdControl` (chỉ nhãn `HardCC`). Khóa $+35 + 80\%$ Giáp và Kháng Phép cộng thêm trong $2.5\text{s}$ (giới hạn tối đa $80 - 150$), sau đó phát nổ gây $25 - 120 + 8\%$ Máu cộng thêm sát thương phép diện rộng (hồi chiêu $20\text{s}$).
  * *Tương tác tướng:* Leona, Nautilus và Galio hóa giải sát thương dồn ngay khoảnh khắc lao vào mở giao tranh.
* **Hộ Vệ (`Guardian`):**
  * *Thuật toán:* Tạo vùng liên kết bán kính $350$ đơn vị quanh bản thân và đồng minh được nhắm mục tiêu kỹ năng. Nếu một trong hai chịu sát thương vượt ngưỡng ($90 - 250$ theo cấp) hoặc sát thương chí tử, bọc lá chắn $45 - 120 + 12.5\%\text{ AP} + 8\%$ Máu cộng thêm cho cả hai trong $1.5\text{s}$ (hồi chiêu $90 - 40\text{s}$).

### 5. Hệ Cảm Hứng (Inspiration) – Phá vỡ Quy tắc & Kinh tế
* **Nâng Cấp Băng Giá (`Glacial Augment`):**
  * *Thuật toán:* Khi khống chế cứng (`HardCC`) tướng địch, bắn $3$ tia băng lan tỏa tới các tướng địch lân cận, tạo vùng băng làm chậm $20\% + 4\%\text{/}100\text{ AP} + 3\%\text{/}100\text{ Bonus AD} + 9\%\text{/}10\%\text{ Heal \& Shield Power}$ và giảm $15\%$ sát thương kẻ địch gây lên đồng minh (trừ bản thân) trong $3\text{s}$ (hồi chiêu $25\text{s}$).
* **Sách Phép (`Unsealed Spellbook`):**
  * *Thuật toán:* Bộ nhớ hồi chiêu kép ngoài giao tranh; hoán đổi Phép Bổ Trợ sang phép tạm thời trong khi phép gốc vẫn hồi chiêu ngầm. Mỗi lần đổi sang một phép chưa từng dùng trước đó sẽ giảm vĩnh viễn $25\text{s}$ thời gian hồi chiêu của *Sách Phép* (từ $300\text{s}$ xuống tối thiểu $150\text{s}$).
* **Đòn Phủ Đầu (`First Strike`):**
  * *Thuật toán:* Tấn công tướng địch trước mở cửa sổ $3\text{s}$, khuếch đại $+7\%$ sát thương gây ra dưới dạng Sát thương Chuẩn và thưởng $+10$ vàng cơ bản cộng thêm $50\%$ (cận chiến) / $35\%$ (đánh xa) lượng sát thương cộng thêm đó thành vàng (hồi chiêu $25 - 15\text{s}$).

---

## Phần 2: Cơ chế Tương tác Chỉ số & Scale theo Tướng của Ngọc Phụ (Minor Runes) & Mảnh Chỉ Số

Các viên Ngọc Cao Cấp (Hàng 1, 2, 3 của mỗi hệ) không chỉ cộng chỉ số tĩnh mà hoạt động như các **bộ khuếch đại hàm mũ (Multiplicative Scalers)** gắn trực tiếp vào bộ chỉ số đặc thù của từng lớp tướng.

### 1. Hệ Chuẩn Xác (Precision Minor Runes)
* **Hàng 1 (Quản lý Tài nguyên & Sinh tồn):**
  * *Hấp Thụ Sinh Mệnh (`Absorb Life`):* Tiêu diệt bất kỳ đơn vị nào hồi $1 - 23$ máu (tăng phi tuyến theo cấp độ). Scale mạnh cho các tướng đi đường yếu đầu trận cần trụ đường trước cấu rỉa (Yasuo, Yone, Smolder).
  * *Đắc Thắng (`Triumph`):* Tham gia hạ gục hồi $5\%$ máu đã mất $+ 2.5\%$ máu tối đa và thưởng $+20$ vàng. Scale trực tiếp với các đấu sĩ/đỡ đòn xây dựng lượng **Máu tối đa lớn** (Aatrox, Darius, Lee Sin).
  * *Hiện Diện Trí Tuệ (`Presence of Mind`):* Gây sát thương lên tướng địch hồi $6 - 50$ năng lượng (hoặc $6$ nội năng); tham gia hạ gục hồi $15\%$ tài nguyên tối đa. Scale đặc thù cho các tướng dùng **Nội năng** (Zed, Akali, Lee Sin) hoặc pháp sư đốt năng lượng liên tục (Cassiopeia).
* **Hàng 2 (Huyền Thoại – Tích lũy Vĩnh viễn qua Hạ gục/Farm):**
  * *Huyền Thoại: Tốc Độ Đánh (`Legend: Alacrity`):* $+3\%$ tốc độ đánh cơ bản $+ 1.5\%$ mỗi cộng dồn (tối đa $10$ tầng = **$+18\%$ Tốc độ đánh**). Scale trực tiếp vào công thức giảm hồi chiêu Q của Yasuo/Yone.
  * *Huyền Thoại: Gia Tốc (`Legend: Haste`):* $+1.5$ Điểm hồi kỹ năng cơ bản (`Basic Ability Haste`) mỗi tầng (tối đa $10$ tầng = **$+15$ Basic Haste**). Scale cực mạnh cho các tướng phụ thuộc vào kỹ năng cơ bản có hồi chiêu thấp (Riven, Lee Sin, Zed, Ezreal).
  * *Huyền Thoại: Huyết Kế (`Legend: Bloodline`):* $+0.35\%$ Hút máu mỗi tầng (tối đa $15$ tầng = **$+5.25\%$ Hút máu**), và khi đạt tối đa tầng sẽ cộng vĩnh viễn **$+85$ Máu tối đa**. Scale với tổng SMCK và đòn đánh chí mạng của Xạ thủ.
* **Hàng 3 (Khuếch đại Sát thương Theo Ngưỡng Máu – Giai đoạn 2 Pipeline):**
  * *Nhát Chém Ân Huệ (`Coup de Grace`):* Tăng $+8\%$ sát thương (trừ Sát thương Chuẩn) lên tướng dưới $40\%$ máu tối đa. Cộng hưởng với chiêu R của Zed và Q2 của Lee Sin.
  * *Đốn Hạ (`Cut Down`):* Tăng $+8\%$ sát thương (trừ Sát thương Chuẩn) lên tướng đang có trên **$50\%$ Máu tối đa**. Là công cụ mở giao tranh lý tưởng cho các pháp sư cấu rỉa (Orianna, Taliyah) và sát thủ mở đầu combo.
  * *Chốt Chặn Cuối Cùng (`Last Stand`):* Tăng $5\% - 11\%$ sát thương khi bản thân dưới $60\%$ máu (đạt tối đa $11\%$ ở mức $\le 30\%$ máu). Scale hoàn hảo với các tướng có cơ chế tạo khiên ảo lúc thấp máu (Yasuo nội tại, Olaf, Tryndamere).

### 2. Hệ Áp Đảo (Domination Minor Runes)
* **Hàng 1 (Tận dụng Khoảng trống & Lướt):**
  * *Phát Bắn Đơn Giản (`Cheap Shot`):* Gây thêm $10 - 45$ **Sát thương Chuẩn** (`ProcDamage`, CD $4\text{s}$) lên mục tiêu đang bị hạn chế di chuyển/hành động.
  * *Vị Máu (`Taste of Blood`):* Hồi $16 - 40 + 15\%\text{ Bonus AD} + 8\%\text{ AP}$ máu khi gây sát thương lên tướng (CD $20\text{s}$).
  * *Tác Động Bất Chợt (`Sudden Impact`):* Sau khi dùng kỹ năng lướt/dịch chuyển (`Dash/Blink/Teleport`) hoặc thoát tàng hình, đòn đánh/kỹ năng kế tiếp gây thêm **$20 - 80$ Sát thương Chuẩn** (CD $10\text{s}$). Scale tuyến tính theo cấp độ cho Zed (W/R), Lee Sin (Q2/W1), Yasuo (E) và Akali.
* **Hàng 2 (Kiểm soát Tầm nhìn & Kinh tế Trang bị):**
  * *Giác Quan Thứ Sáu (`Sixth Sense`):* Tự động phát hiện mắt ẩn của địch trong bán kính $900$ đơn vị (CD $250\text{s}$, ở cấp 11 làm lộ diện mắt trong $10\text{s}$).
  * *Kỷ Vật Kinh Hoàng (`Grisly Mementos`):* Mỗi tham gia hạ gục cấp $+6$ Điểm hồi Phụ kiện (`Trinket Haste`, tối đa $18$ tầng = $+108$ Haste, giảm $\sim 52\%$ hồi chiêu Máy Quét/Mắt).
  * *Mắt Thăm Dò (`Deep Ward`):* Mắt cắm trong rừng địch (và sông từ cấp 9) nhận $+1$ máu và kéo dài thời gian tồn tại thêm $30 - 45\text{s}$ (hoặc $45 - 150\text{s}$ với mắt trang bị Hỗ trợ).
* **Hàng 3 (Thợ Săn – Tích lũy 5 Mạng Hạ Gục Độc Nhất):**
  * *Thợ Săn Kho Báu (`Treasure Hunter`):* Nhận $50 + 20 \times \text{Số tầng}$ vàng cho mỗi tướng địch hạ gục lần đầu (tổng cộng **$450$ vàng** khi đủ 5 mạng).
  * *Thợ Săn Tàn Nhẫn (`Relentless Hunter`):* $+5 + 8 \times \text{Số tầng}$ Tốc độ di chuyển ngoài giao tranh (tối đa **$+45$ MS**).
  * *Thợ Săn Tối Thượng (`Ultimate Hunter`):* $+6 + 5 \times \text{Số tầng}$ Điểm hồi Chiêu cuối (`Ultimate Haste`, tối đa **$+31$ Ultimate Haste**). Scale mạnh cho các tướng phụ thuộc vào chiêu cuối như Zed, Nocturne, Karthus.

### 3. Hệ Pháp Thuật (Sorcery Minor Runes)
* **Hàng 1 (Năng lượng & Cường hóa Chiêu cuối):**
  * *Pháp Sư Tối Thượng (`Axiom Arcanist`):* Tăng **$+12\%$ sát thương** ($+8\%$ nếu là kỹ năng diện rộng), hồi máu và lá chắn của **Chiêu cuối (`Ultimate`)**; tham gia hạ gục giảm $7\%$ thời gian hồi chiêu còn lại của Chiêu cuối. Scale trực tiếp vào sát thương dồn chiêu R của Zed, Annie, Taliyah.
  * *Dải Băng Năng Lượng (`Manaflow Band`):* Trúng chiêu lên tướng tăng $+25$ Năng lượng tối đa (tối đa $+250$ Mana), sau đó hồi $1\%$ năng lượng đã mất mỗi $5\text{s}$. Scale trực tiếp thành sát thương cho Ryze và trang bị *Quyền Trượng Thiên Thần*.
  * *Áo Choàng Mây (`Nimbus Cloak`):* Dùng Phép Bổ Trợ tăng $14\% - 40\%$ Tốc độ di chuyển (tùy theo hồi chiêu phép) và đi xuyên vật thể trong $2\text{s}$.
* **Hàng 2 (Chỉ số Thích ứng & Hồi chiêu):**
  * *Thăng Tiến Sức Mạnh (`Transcendence`):* $+5$ Ability Haste ở cấp 5, $+5$ ở cấp 8; ở cấp 11, tham gia hạ gục giảm $20\%$ thời gian hồi chiêu còn lại của kỹ năng cơ bản.
  * *Mau Lẹ (`Celerity`):* Mọi hiệu ứng tăng tốc chạy nhận thêm $+7\%$ hiệu lực và cộng thẳng $+1\%$ Tốc độ di chuyển. Scale cộng hưởng với *Xung Kích Bão Tố* và nội tại Hecarim.
  * *Tập Trung Tuyệt Đối (`Absolute Focus`):* Khi trên $70\%$ máu, nhận $+1.8 - 18$ SMCK cộng thêm hoặc $+3 - 30$ AP (theo cấp độ).
* **Hàng 3 (Cấu rỉa Đầu trận vs. Tăng tiến Vô hạn):**
  * *Thiêu Rụi (`Scorch`):* Kỹ năng trúng tướng gây thêm $20 - 40$ sát thương phép sau $1\text{s}$ (CD $10\text{s}$).
  * *Thủy Thượng Phiêu (`Waterwalking`):* Khi ở dưới sông, nhận $+10$ Tốc độ di chuyển và $+13 - 30$ Sức Mạnh Thích Ứng (theo cấp độ).
  * *Cuồng Phong Tích Tụ (`Gathering Storm`):* Cứ mỗi $10$ phút trận đấu, cộng dồn cấp số nhân Sức Mạnh Thích Ứng ($+4.8 / +14.4 / +28.8 / +48$ Bonus AD hoặc $+8 / +24 / +48 / +80$ AP tại các mốc $10 / 20 / 30 / 40$ phút). Scale vô hạn về cuối trận.

### 4. Hệ Kiên Định (Resolve Minor Runes)
* **Hàng 1 (Công trình & Lá chắn):**
  * *Tàn Phá (`Demolish`):* Đòn đánh thứ $3$ lên trụ (sau khi nạp $3\text{s}$ gần trụ) gây thêm $100 + 35\%$ Máu tối đa sát thương vật lý.
  * *Suối Nguồn Sinh Mệnh (`Font of Life`):* Hạn chế di chuyển tướng địch giúp bản thân và đồng minh lân cận hồi $10 - 50$ máu (giảm còn $70\%$ với đánh xa, CD $20\text{s}$).
  * *Nện Khiên (`Shield Bash`):* Khi nhận lá chắn, đòn đánh kế tiếp gây thêm $1 - 10 + 2.5\%$ Máu cộng thêm $+ 15\%$ giá trị lá chắn hiện tại dưới dạng sát thương thích ứng. Scale cực mạnh cho Yasuo (nội tại *Quyết Tâm*), Camille và Shen.
* **Hàng 2 (Chống chịu Theo Thời gian & Hồi phục):**
  * *Kiểm Soát Điều Kiện (`Conditioning`):* Sau phút thứ $12$, nhận $+8$ Giáp, $+8$ Kháng Phép và tăng tổng Giáp/Kháng Phép thêm **$+3\%$**. Scale theo phần trăm chống chịu cho các tướng đỡ đòn thuần túy.
  * *Ngọn Gió Thứ Hai (`Second Wind`):* Sau khi chịu sát thương từ tướng địch, hồi $3 + 4\%$ Máu đã mất trong $10\text{s}$. Scale theo lượng máu đã mất, khắc chế cấu rỉa đầu trận.
  * *Giáp Cốt (`Bone Plating`):* Chặn $30 - 60$ sát thương từ $3$ đòn đánh/kỹ năng kế tiếp của kẻ địch trong $1.5\text{s}$ (CD $55\text{s}$).
* **Hàng 3 (Tăng tiến Máu & Kháng Hiệu ứng):**
  * *Lan Tràn (`Overgrowth`):* Mỗi $8$ quái/lính chết gần bên cấp $+3$ Máu tối đa vĩnh viễn; đạt $120$ lính tăng thêm **$+3.5\%$ Máu tối đa**.
  * *Tiếp Sức (`Revitalize`):* Tăng $+5\%$ hiệu lực hồi máu và tạo lá chắn; tăng lên **$+15\%$** khi mục tiêu dưới $40\%$ máu. Scale cho Lee Sin (W1/W2), Lulu, Soraka.
  * *Kiên Cường (`Unflinching`):* Nhận $+6 - 12$ Giáp và Kháng Phép (theo cấp độ) khi bị khống chế và trong $2\text{s}$ sau đó.

### 5. Hệ Cảm Hứng (Inspiration Minor Runes)
* **Hàng 1 (Tối ưu Kinh tế Vàng):**
  * *Bước Chân Màu Nhiệm (`Magical Footwear`):* Tặng giày miễn phí ở phút $12$ (rút ngắn $45\text{s}$ mỗi tham gia hạ gục) kèm $+10$ Tốc độ di chuyển cộng thêm.
  * *Hoàn Tiền (`Cash Back`):* Hoàn lại **$7.5\%$ giá trị vàng** mỗi khi mua hoàn chỉnh một Trang bị Huyền Thoại (`Legendary Item`). Scale theo tổng tài sản trang bị về cuối trận (giúp các carry như Riven, Zed, Xạ thủ sớm chạm ngưỡng 3–4 món).
  * *Tốc Biến Ma Thuật (`Hextech Flashtraption`):* Thay thế Tốc Biến bằng *Hexflash* khi đang hồi chiêu.
* **Hàng 2 (Vật phẩm Tiêu thụ):**
  * *Thần Dược Ba Ngôi (`Triple Tonic`):* Cấp $3$ bình thuốc tại các mốc cấp $3$ (Dược phẩm Tham Lam: $+40$ vàng + sát thương chuẩn lên lính), cấp $6$ (Dược phẩm Sức Mạnh: $+20$ Adaptive Force trong $60\text{s}$), và cấp $9$ (**Dược phẩm Kỹ Năng: cộng vĩnh viễn $+1$ điểm nâng cấp kỹ năng**).
  * *Thuốc Thời Gian (`Time Warp Tonic`):* Hồi ngay $40\%$ lượng máu của Bình Máu/Bánh Quy khi sử dụng.
  * *Giao Hàng Bánh Quy (`Biscuit Delivery`):* Cấp $3$ bánh quy (phút $2, 4, 6$); mỗi bánh hồi $12\%$ máu đã mất và tăng vĩnh viễn $+30$ Máu tối đa.
* **Hàng 3 (Đa dụng & Đa chỉ số):**
  * *Thấu Thị Vũ Trụ (`Cosmic Insight`):* $+18$ Điểm hồi Phép Bổ Trợ và $+10$ Điểm hồi Trang bị. Scale cực mạnh cho người đi rừng (hồi *Trừng Phạt* nhanh hơn) và Lee Sin (hồi *Tốc Biến* cho combo Insec).
  * *Vận Tốc Tiếp Cận (`Approach Velocity`):* $+7.5\%$ Tốc độ di chuyển hướng về tướng địch bị hạn chế di chuyển (tăng lên **$+15\%$** nếu chính bản thân gây ra khống chế đó).
  * *Đa Tài (`Jack of All Trades`):* Mỗi loại chỉ số khác nhau nhận được từ trang bị cấp $1$ tầng *Jack* ($+1$ Ability Haste mỗi tầng); đạt mốc $5$ tầng nhận $+10$ Adaptive Force, đạt mốc $10$ tầng nhận **$+25$ Adaptive Force**. Scale theo độ đa dạng chỉ số của bộ trang bị.

### 6. Bảng Mảnh Chỉ Số (Stat Shards – Patch 26.23)
Ba hàng mảnh chỉ số tách biệt khỏi cây ngọc, cho phép tinh chỉnh thông số đầu trận:
* **Hàng 1 (Tấn công):** $+9$ Sức Mạnh Thích Ứng | $+10\%$ Tốc độ đánh | $+8$ Điểm hồi kỹ năng.
* **Hàng 2 (Linh hoạt):** $+9$ Sức Mạnh Thích Ứng | $+2.5\%$ Tốc độ di chuyển | $+10 - 180$ Máu (theo cấp độ).
* **Hàng 3 (Phòng thủ):** $+65$ Máu cơ bản | $+15\%$ Kháng hiệu ứng & Kháng làm chậm | $+10 - 180$ Máu (theo cấp độ).

---

## Phần 3: Kiến trúc Hệ thống Bảng ngọc & Đường ống Giao tranh (Unified Combat Pipeline)

Để vận hành toàn bộ hệ thống ngọc trên mà không tạo ra mã nguồn rối rắm, kiến trúc engine tách biệt hoàn toàn **Dữ liệu tĩnh**, **Trạng thái thực thi**, **Luồng sự kiện**, và **Bộ tính chỉ số**:

### 1. Kiến trúc Phần mềm & Đồng bộ Server-Authoritative
* **Mô hình Flyweight & Factory (`RuneDefinition` vs. `RuneRuntimeInstance`):** Nạp $1$ bản sao cấu hình chỉ đọc dùng chung cho toàn trận (`Flyweight`). Khi vào trận, Server xác thực mã băm Bitmask cây ngọc ($4$ viên nhánh chính + $2$ viên nhánh phụ khác hàng + $3$ mảnh chỉ số) và khởi tạo `RuneRuntimeInstance` riêng cho từng tướng.
* **Bộ Điều phối Chỉ số Hai Lượt quét (`Two-Pass Stat Mediator`):**
  * *Lượt 1:* Thu thập toàn bộ chỉ số gốc, chỉ số tích lũy vĩnh viễn (*Quyền Năng Bất Diệt*, *Lan Tràn*, *Huyền Thoại*), cộng thẳng và phần trăm từ trang bị/kỹ năng.
  * *Lượt 2:* So sánh tổng **Bonus AD** và **AP** (loại trừ các hệ số nhân phần trăm như *Mũ Phù Thủy Rabadon* để tránh lặp vô hạn) để quy đổi toàn bộ điểm *Adaptive Force* theo tỷ lệ $0.6\text{ Bonus AD}$ hoặc $1.0\text{ AP}$.
* **Phân giải Tầm đánh Động (`Dynamic Form Resolution`):** Với tướng chuyển dạng (Jayce, Nidalee, Elise, Gnar), trạng thái `Melee/Ranged` được đóng dấu trực tiếp vào gói `DamageContext` tại khung hình phát sinh hành động (`OnProjectileLaunch`), đảm bảo tính nhất quán khi đạn đang bay.
* **Dọn dẹp Vòng đời (`OnDeath State Cleanup`):** Xóa sạch tầng tạm thời (*Chinh Phục*, *Bước Chân Thần Tốc*, *Sốc Điện*) khi tướng chết, nhưng bảo toàn tuyệt đối các biến vĩnh viễn (`PermanentBonusHP`, `PermanentSoulStacks`, `LegendStacks`, `JackStacks`).

### 2. Luồng Xử lý Giao tranh 5 Giai đoạn (`The 5-Stage Pipeline`)
Mọi va chạm đều đóng gói thành `UnifiedPayload` mang 3 nhóm nhãn (`SourceOrigin`, `DeliveryMechanism`, `TriggerPermissions`) và đi qua $5$ bước tuần tự:
1. **Giai đoạn 1 (`Pre-Cast`):** Nạp trạng thái *Kiếm Phép (Spellblade)*, tích *Nước Mắt*, kích hoạt *Dải Băng Năng Lượng* và *Áo Choàng Mây*.
2. **Giai đoạn 2 (`Pre-Mitigation`):** Tính sát thương thô từ *Two-Pass Stat Mediator*, sau đó nhân cấp số nhân với các ngọc khuếch đại (*Sẵn Sàng Tấn Công* $+8\%$, *Nhát Chém Ân Huệ* $+8\%$, *Đốn Hạ* $+8\%$, *Chốt Chặn Cuối Cùng* $5\% - 11\%$, *Pháp Sư Tối Thượng* $+12\%$).
3. **Giai đoạn 3 (`On-Hit & Spell Effects Bridge`):** Nếu gói dữ liệu có nhãn `CanApplyOnHit`, kích hoạt hiệu ứng đòn đánh từ Kỹ năng, Trang bị (*Gươm Suy Vong*, *Kiếm Điện Voltaic*) và Ngọc (*Bước Chân Thần Tốc*, *Nhịp Độ Chết Người* tối đa tầng, *Mưa Kiếm* sát thương chuẩn, *Nện Khiên*).
4. **Giai đoạn 4 (`Mitigation & Shielding`):** Sát thương đi qua $4$ bước xuyên/giảm Giáp và Kháng Phép (bao gồm chỉ số cộng thêm từ *Dư Chấn* / *Kiên Cường*), sau đó trừ vào lá chắn theo thứ tự ưu tiên: lá chắn kháng đúng loại sát thương trước $\rightarrow$ lá chắn thường có thời hạn ngắn nhất (*Hộ Vệ*, nội tại Yasuo).
5. **Giai đoạn 5 (`Post-Mitigation & Sustain`):** Dựa trên lượng máu thực tế mục tiêu vừa mất, tính hồi phục từ Hút máu và *Chinh Phục* ($8\% / 5\%$ không bị chia $33\%$ AoE); đồng thời kích hoạt *Đòn Phủ Đầu* (tính Sát thương Chuẩn $+7\%$ và quy đổi vàng), *Thu Thập Hắc Ám* (kiểm tra $\text{HP} < 50\%$), *Lửa Tử Thần* (áp đặt đốt theo nhãn hành vi), *Xung Kích Bão Tố* (kiểm tra ngưỡng $25\%$ Max HP), và *Sốc Điện* (ghi nhận `Unique SourceID`).

---

## Phần 4: Cập nhật Thông số Bộ Kỹ năng Mới Nhất (Patch 26.23) – Yasuo, Zed & Lee Sin

Các thông số dưới đây đã được cập nhật theo các đợt điều chỉnh cân bằng gần nhất (bao gồm **Patch 26.21** và **Patch 26.22**):

### A. Yasuo – Kẻ Bất Dung Thứ
* **Chỉ số cơ bản:** Máu $590 + 110\text{/cấp}$ | SMCK $60 + 3.0\text{/cấp}$ | Giáp $32 + 4.6\text{/cấp}$ | Kháng Phép $32 + 2.05\text{/cấp}$ | $\text{AS}_{\text{gốc}} = 0.697$ ($\text{AS}_{\text{ratio}} = 0.67$, $+3.5\%\text{/cấp}$) | Tốc độ di chuyển $345$ | Tầm đánh $175$.
* **Nội tại – Đạo Của Lãng Khách:** Nhân đôi tỉ lệ chí mạng, sát thương chí mạng chịu hệ số $\times 0.9$ ($180\%$ sát thương vật lý); tỉ lệ chí mạng vượt $100\%$ chuyển hóa thành $0.5\text{ Bonus AD}$ mỗi $1\%$ dư. Lá chắn *Quyết Tâm* đạt $125 - 600$ (theo cấp độ) trong $1\text{s}$ khi đủ $100$ Nhịp.
* **Chiêu Q – Bão Kiếm (Cập nhật Patch 26.22):** Gây $20 / 45 / 70 / 95 / 120$ **$(+100\%\text{ tổng SMCK})$** sát thương vật lý (giảm từ $105\%$ xuống $100\%$ ở bản 26.22 nhằm tiết chế sát thương dồn của lối lên đồ chí mạng). Hồi chiêu cơ bản $4\text{s}$ và `CastTime` $0.4\text{s}$, giảm tối đa xuống ngưỡng khóa cứng $1.33\text{s}$ và $0.133\text{s}$ tại mốc $+111.11\%$ tốc độ đánh cộng thêm.
* **Chiêu W – Tường Gió:** Tồn tại $3.75\text{s}$ (bề rộng $300 - 500$ đơn vị), hủy kích hoạt toàn bộ thực thể mang nhãn `Projectile` của địch.
* **Chiêu E – Quét Kiếm:** Gây $60 / 70 / 80 / 90 / 100 + 20\%\text{ Bonus AD} + 60\%\text{ AP}$ sát thương phép (tăng tối đa $+50\%$ sau $2$ lần lướt), quãng đường lướt cố định $475$ đơn vị.
* **Chiêu R – Trăn Trối:** Giữ mục tiêu trên không thêm $1\text{s}$, gây $200 / 350 / 500 + 150\%\text{ Bonus AD}$ sát thương vật lý, nạp đầy $100$ Nhịp và cấp $60\%$ Xuyên Giáp Cộng Thêm cho đòn chí mạng trong $15\text{s}$.

### B. Zed – Chúa Tể Bóng Tối
* **Chỉ số cơ bản:** Máu $654 + 99\text{/cấp}$ | SMCK $63 + 3.4\text{/cấp}$ | Giáp $32 + 4.7\text{/cấp}$ | Kháng Phép $29 + 2.05\text{/cấp}$ | $\text{AS}_{\text{gốc}} = 0.651$ ($+3.3\%\text{/cấp}$) | Nội năng $200$ | Tốc độ di chuyển $345$.
* **Nội tại – Khinh Thường Kẻ Yếu:** Đòn đánh thường lên mục tiêu dưới $50\%$ máu tối đa gây thêm $6\% / 8\% / 10\%$ máu tối đa thành sát thương phép (cấp $1 / 7 / 17$, ICD $10\text{s}$ trên từng mục tiêu).
* **Chiêu Q – Phi Tiêu Sắc Lẻm:** Gây $80 / 115 / 150 / 185 / 220 + 110\%\text{ Bonus AD}$ sát thương vật lý lên mục tiêu đầu tiên ($60\%$ cho mục tiêu sau); phi tiêu phụ từ phân thân trúng cùng mục tiêu gây $75\%$ sát thương đầy đủ.
* **Chiêu W – Phân Thân Bóng Tối:** Phân thân tồn tại $5.25\text{s}$ (tầm hoán đổi $1950$ đơn vị). Trúng cùng chiêu thức từ cả Zed và phân thân hoàn trả $30 / 35 / 40 / 45 / 50$ Nội năng; mỗi tướng địch trúng chiêu E của Zed thật giảm $3\text{s}$ hồi chiêu W.
* **Chiêu E – Đường Kiếm Bóng Tối:** Gây $65 / 90 / 115 / 140 / 165 + 65\%\text{ Bonus AD}$ sát thương vật lý; vùng giao thoa từ $2$ vòng E làm chậm $30\% - 60\%$ ($\times 1.5$ hệ số gốc) trong $1.5\text{s}$.
* **Chiêu R – Dấu Ấn Tử Thần:** Biến mất $0.75\text{s}$, áp đặt dấu ấn $3\text{s}$ và phát nổ gây $100\%\text{ tổng SMCK} + 25\% / 40\% / 55\%$ tổng sát thương thô (`Pre-Mitigation`) Zed gây ra trong $3\text{s}$.

### C. Lee Sin – Thầy Tu Mù
* **Chỉ số cơ bản:** Máu $645 + 108\text{/cấp}$ | SMCK $66 + 3.7\text{/cấp}$ | Giáp $36 + 4.9\text{/cấp}$ | Kháng Phép $32 + 2.05\text{/cấp}$ | $\text{AS}_{\text{gốc}} = 0.651$ ($+3.0\%\text{/cấp}$) | Nội năng $200$ | Tốc độ di chuyển $345$.
* **Nội tại – Loạn Đả:** $2$ đòn đánh thường trong $3\text{s}$ sau khi dùng chiêu nhận $+40\%$ tốc độ đánh, hồi $20 / 25 / 30$ (đòn 1) và $10 / 12.5 / 15$ (đòn 2) Nội năng tại cấp $1 / 7 / 13$.
* **Chiêu Q – Sóng Âm / Vô Ảnh Cước:** *Sóng Âm* gây $55 / 80 / 105 / 130 / 155 + 115\%\text{ Bonus AD}$ sát thương vật lý, lộ diện chuẩn $3\text{s}$. *Vô Ảnh Cước* gây $55 / 80 / 105 / 130 / 155 + 115\%\text{ Bonus AD}$ đến tối đa $110 / 160 / 210 / 260 / 310 + 230\%\text{ Bonus AD}$ sát thương vật lý (đạt ngưỡng tối đa khi mục tiêu còn $\le 30\%$ máu).
* **Chiêu W – Hộ Thể / Kiên Định (Cập nhật Patch 26.21):** Hồi chiêu *Hộ Thể* tăng lên **$8\text{s}$** (từ $7\text{s}$); lướt tới đồng minh (giảm $50\%$ CD và tạo lá chắn $50 / 100 / 150 / 200 / 250 + 80\%\text{ AP}$ trong $2\text{s}$ nếu là tướng). *Kiên Định* cấp $10\% - 26\%$ Hút máu & Hút phép trong $4\text{s}$.
* **Chiêu E – Địa Chấn / Dư Chấn (Cập nhật Patch 26.21):** *Địa Chấn* gây $35 / 60 / 85 / 110 / 135 + 100\%\text{ Bonus AD}$ sát thương phép (sửa lỗi không còn giữ hiệu ứng lộ diện nếu kẻ địch kích hoạt tàng hình sau khi đã trúng chiêu). *Dư Chấn* làm chậm $20\% - 80\%$ giảm dần trong $4\text{s}$.
* **Chiêu R – Nộ Long Cước (Cập nhật Patch 26.21):** Đá văng mục tiêu chính $800$ đơn vị trong $0.25\text{s}$, gây **$150 / 350 / 550 + 200\%\text{ Bonus AD}$** sát thương vật lý (giảm từ $175 / 400 / 625$ ở bản 26.21). Kẻ địch va phải trên đường bay bị hất tung $1\text{s}$ và chịu $150 / 350 / 550 + 200\%\text{ Bonus AD} + 12\% / 15\% / 18\%$ Máu cộng thêm của mục tiêu bị đá thành sát thương vật lý.

---

## Phần 5: Dữ liệu Không gian, Khung hình Hoạt ảnh & Hạ tầng Engine (`Spatial, Frame Data & Engine Architecture`)

### 1. Thông số Hình học & Vận tốc Đạn đạo (Cập nhật Patch 26.23)
Mọi đạn đạo và vùng va chạm đều được định nghĩa trên mặt phẳng 2D (`X, Z`) với tọa độ chuẩn hóa tính bằng đơn vị khoảng cách của engine (`Game Units`):

* **Yasuo:**
  * *Bão Kiếm (Q1/Q2 – Đâm thẳng):* Tầm xa $450$ đơn vị, chiều rộng hình chữ nhật $80$ đơn vị, kích hoạt tức thì sau `CastTime` ($0.4\text{s}$ giảm tối đa xuống $0.133\text{s}$).
  * *Bão Kiếm (Q3 – Lốc xoáy):* Tầm xa $1150$ đơn vị, chiều rộng $180$ đơn vị (bán kính va chạm $90$ đơn vị), vận tốc bay $1200$ đơn vị/giây, tích hợp cơ chế nở đầu mút (`Lollipopping`) bán kính $100$ đơn vị ở điểm cuối tầm bay.
  * *Vòng xoáy E-Q:* Hình tròn bán kính $215$ đơn vị gắn tại tâm kết thúc cú lướt $475$ đơn vị.
  * *Tường Gió (W):* Tốc độ trôi $200$ đơn vị/giây trong $0.75\text{s}$ đầu tiên (dịch chuyển $150$ đơn vị về phía trước), sau đó đứng yên trong $3.0\text{s}$ còn lại; độ dày va chạm đường thẳng là $50$ đơn vị, hủy kích hoạt mọi thực thể mang nhãn `Projectile` của kẻ địch.
* **Zed:**
  * *Phi Tiêu Sắc Lẻm (Q):* Tầm xa $925$ đơn vị, chiều rộng $100$ đơn vị (bán kính $50$ đơn vị), vận tốc bay $1700$ đơn vị/giây.
  * *Phân Thân Bóng Tối (W):* Tầm thi triển tối đa $650$ đơn vị, vận tốc bay của bóng tới vị trí chỉ định là $2500$ đơn vị/giây (mất tối đa $0.26\text{s}$ để bóng tới nơi; mọi lệnh Q/E bấm trước khi bóng dừng lại đều được đưa vào bộ đệm hàng đợi và thực thi ngay tại khung hình bóng chạm điểm đích).
  * *Đường Kiếm Bóng Tối (E):* Vòng tròn bán kính $290$ đơn vị quanh tâm của Zed và từng phân thân.
* **Lee Sin:**
  * *Sóng Âm (Q1):* Tầm xa $1200$ đơn vị, chiều rộng $120$ đơn vị (bán kính $60$ đơn vị), vận tốc bay $1800$ đơn vị/giây, bán kính nở đầu mút (`Lollipopping`) $75$ đơn vị.
  * *Vô Ảnh Cước (Q2):* Phạm vi kích hoạt tối đa $1300$ đơn vị quanh mục tiêu bị đánh dấu; vận tốc lướt bám đuổi động $1350$ đơn vị/giây (không có `Unstoppable`, bị hủy nếu trúng Hất tung/Đẩy lùi).
  * *Hộ Thể (W1):* Phạm vi chọn mục tiêu đồng minh $700$ đơn vị; vận tốc lướt $1350$ đơn vị/giây.
  * *Địa Chấn (E1):* Vòng tròn bán kính $450$ đơn vị quanh tâm Lee Sin; phạm vi kích hoạt *Dư Chấn (E2)* là $850$ đơn vị.
  * *Nộ Long Cước (R):* Tầm chọn mục tiêu $375$ đơn vị; quãng đường đẩy lùi $800$ đơn vị trong $0.25\text{s}$ (vận tốc bay của mục tiêu bị đá là $3200$ đơn vị/giây), bán kính quét va chạm dây chuyền (`Swept-Volume Collision`) của mục tiêu bị đá là $150$ đơn vị.

### 2. Dữ liệu Khung hình Đòn đánh (`Attack Frame Data`) & Quy tắc Hủy Hoạt ảnh
Một chu kỳ đòn đánh thường có tổng thời gian là $T_{\text{attack}} = \frac{1}{\text{Tốc độ đánh hiện tại}}$, chia làm 2 giai đoạn nghiêm ngặt:
* **Giai đoạn Vung tay (`Attack Windup`):** Khoảng thời gian từ lúc bắt đầu hoạt ảnh cho tới khung hình phát ra sát thương (hoặc phóng đạn): Yasuo có tỷ lệ `Windup` cơ bản là $21.67\%$, Zed là $18.75\%$, Lee Sin là $19.51\%$ (rút ngắn tỷ lệ thuận theo tốc độ đánh cộng thêm). Ra lệnh di chuyển trước khi kết thúc `Windup` sẽ hủy đòn đánh hoàn toàn.
* **Giai đoạn Thu tay (`Attack Backswing`):** Phần hoạt ảnh dư thừa sau khi sát thương đã được tính. Người chơi có thể ra lệnh di chuyển hoặc dùng kỹ năng ngay lập tức để cắt bỏ toàn bộ phần thời gian này (`Orb-walking / Kiting`).
* **Tương tác Tốc Biến (`Flash Buffering`):**
  * *Nhóm Khóa Tọa độ Gốc (`Origin-Locked`):* Ví dụ chiêu R của Zed — khóa Tốc Biến trong suốt $0.75\text{s}$ vận chiêu.
  * *Nhóm Cập nhật Tọa độ Đích (`Destination-Dynamic`):* Ví dụ chiêu R của Lee Sin (Insec) và Q3 của Yasuo (Beyblade) — cho phép bấm Tốc Biến trong lúc đang vận chiêu để tính lại vector đẩy lùi hoặc dịch chuyển tâm vòng xoáy tại đúng khung hình kết thúc `CastTime`.

### 3. Điều hướng Địa hình (`NavGrid`), Sương mù Chiến tranh & Netcode 30Hz
* **Lưới điều hướng & Vượt địa hình:** Bản đồ chia thành lưới ô vuông $50 \times 50$ đơn vị (`Walkable`, `Wall`, `Brush`, `Water`), tìm đường bằng `A* + String Pulling` kết hợp tránh va chạm động `RVO`. Khi kỹ năng lướt (như E của Yasuo hoặc W1 của Lee Sin) có điểm đích nằm trong ô `Wall`, thuật toán **Đẩy Mép Tường (`Wall-Snap`)** bắn tia quét dọc vector lướt: nếu điểm đích vượt quá $50\%$ độ dày bức tường, nhân vật được đẩy sang bên kia tường.
* **Sương mù Chiến tranh (`2D Shadowcasting`):** Lưới tầm nhìn hai lớp (Đội Xanh / Đội Đỏ) với bán kính chuẩn $1200$ đơn vị ($900$ đơn vị cho mắt cắm). Tia quét $360^\circ$ bị cắt đứt khi gặp ô `Wall` hoặc ranh giới `Brush` từ bên ngoài. Mục tiêu bước vào vùng khuất tầm nhìn khi đang vận chiêu sẽ hủy kỹ năng chọn mục tiêu, trừ khi kỹ năng gắn cờ **Lộ diện chuẩn (`True Sight`)** như Q1 của Lee Sin (lưu ý: theo bản cập nhật 26.21, E1 của Lee Sin không còn duy trì lộ diện nếu mục tiêu kích hoạt tàng hình sau khi trúng chiêu).
* **Đồng bộ Mạng Thẩm quyền (`30Hz Server Tickrate`):** Toàn bộ logic mô phỏng chạy độc quyền trên máy chủ ở tần số $30\text{Hz}$ ($0.0333\text{s/tick}$) bằng kiến trúc `Object Pooling` tiền cấp phát và vòng đời thực thể độc lập (`Detached Summon Ownership` cho bóng Zed/lốc Yasuo). Máy khách sử dụng `Client-Side Prediction` cho bản thân và `Entity Interpolation` trễ $2$ ticks ($66\text{ms}$) cho $9$ người chơi còn lại; va chạm đạn đạo kiểm tra tại khung hình máy chủ hiện tại (`No-Rewind Hitbox Validation`).

---

## Phần 6: Bảng Ma trận Thông số Kỹ thuật Ngọc Siêu Cấp (Chuẩn Patch 26.23)

| Hệ Ngọc | Ngọc Siêu Cấp (Keystone) | Event Hook (Điểm neo sự kiện) | Timer / Cooldown (Cơ chế thời gian) | Decay Mode / State Reset (Chế độ rớt tầng) | Pipeline Stage & Tác động (Đường ống xử lý) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **Chuẩn Xác** | **Sẵn Sàng Tấn Công**<br>*(Press the Attack)* | `OnBasicAttack` / `CanApplyOnHit` (Cùng `LockedTargetID`) | Cửa sổ giữa các đòn đánh `4s`; khuếch đại duy trì tới khi thoát giao tranh. | **Instant Reset:** Đặt lại `HitCount = 0` nếu đổi mục tiêu trước đòn thứ `3`. | **Giai đoạn 3** (nổ ST thích ứng `ProcDamage`) & **Giai đoạn 2** (`+8%` sát thương trừ ST Chuẩn). |
| **Chuẩn Xác** | **Nhịp Độ Chết Người**<br>*(Lethal Tempo)* | `OnBasicAttack`<br>(Trúng tướng địch) | `StackDuration = 6s` (tối đa `6` tầng); vòng lặp rớt tầng `0.5s/tầng`. | **Step-Down Decay:** Khi hết `6s`, trừ dần `1` tầng mỗi `0.5s`. | **Lượt 1 Stat Mediator** (bật cờ `UncapAttackSpeed > 2.5`) & **Giai đoạn 3** (On-Hit theo `%AS`). |
| **Chuẩn Xác** | **Bước Chân Thần Tốc**<br>*(Fleet Footwork)* | `OnTick` (Displacement) + `OnBasicAttack` | Thanh năng lượng động học `EnergizedCharge` (`0 -> 100`). | **Full Discharge:** Giải phóng `100` điểm về `0` ngay tại đòn đánh kích hoạt. | **Giai đoạn 3 (On-Hit Bridge):** Hồi máu + tăng tốc chạy (chỉ còn `15%` hiệu lực lên lính). |
| **Chuẩn Xác** | **Chinh Phục**<br>*(Conqueror)* | `OnDealDamage`<br>(`Melee/Spell`: +2, `Ranged`: +1) | `StackDuration = 5s` (tối đa `12` tầng); `DoT_ICD = 5s`. | **Instant Wipe:** Biến `StackCount` lập tức đặt về `0` khi hết `5s`. | **Lượt 1 Stat Mediator** (cộng AF) & **Giai đoạn 5** (hồi máu `8%/5%` sát thương thực tế ở `12` tầng). |
| **Áp Đảo** | **Sốc Điện**<br>*(Electrocute)* | `OnDealDamage`<br>(Unique `SourceID`) | Cửa sổ trượt `3s`; CD `25s – 20s`. | **Sliding Window Expiry:** Loại bỏ `SourceID` quá hạn khỏi hàng đợi `3` nguồn. | **Giai đoạn 5 (Post-Mitigation):** Kích nổ ST thích ứng (`ProcDamage`). |
| **Áp Đảo** | **Thu Thập Hắc Ám**<br>*(Dark Harvest)* | `OnPostDamage` (`HP < 50%`) & `OnChampionTakedown` | CD cơ bản `35s`; đặt lại về `1s` khi tham gia hạ gục. | **Takedown Reset + Permanent Stack:** Cộng vĩnh viễn `PermanentSoulStacks`. | **Giai đoạn 5 (Post-Mitigation):** Nổ ST thích ứng (`ProcDamage`) và sinh thực thể linh hồn. |
| **Áp Đảo** | **Mưa Kiếm**<br>*(Hail of Blades)* | `OnBasicAttack` (Trúng tướng) & `OnAutoAttackReset` | Bộ đếm `3` đòn (cửa sổ `3s`); CD `10s` chỉ chạy khi thoát giao tranh. | **Ammo Depletion + Reset:** Hoàn tối đa `+2` đòn khi dùng kỹ năng hủy hoạt ảnh. | **Lượt 1 Stat Mediator** (`UncapAttackSpeed`) & **Giai đoạn 3** (gây thêm **ST Chuẩn** On-Hit). |
| **Pháp Thuật** | **Thiên Thạch Bí Ẩn**<br>*(Arcane Comet)* | `OnPostDamage`<br>(Nhãn `Spell`) | CD cố định (`20s – 8s`); thời gian bay Bézier `0.825s` *(đã bỏ cơ chế giảm CD)*. | **Instant Reset:** Khóa tọa độ mặt đất $P_{\text{target}}(t_0)$ ngay khi phóng. | **Giai đoạn 3 / 5:** Phóng đạn AoE (`ProcDamage`), tăng tới `+100%` sát thương tại tầm `≥ 750`. |
| **Pháp Thuật** | **Lửa Tử Thần**<br>*(Deathfire Touch)* | `OnPostDamage`<br>(Nhãn `Spell`) | Không có CD; đốt `4s` (SingleTarget), `2s` (AoE), `1s` (DoT/Pet). | **Continuous Refresh:** Đốt liên tục trên cùng mục tiêu `> 3s` tăng `+75%` sát thương đốt. | **Giai đoạn 5 (Post-Mitigation):** Áp đặt Debuff sát thương thích ứng theo giây (`ProcDamage`). |
| **Pháp Thuật** | **Xung Kích Bão Tố**<br>*(Stormraider's Surge)* | `OnPostDamage`<br>(Tích lũy sát thương thực tế) | Cửa sổ `3s` để đạt ngưỡng `≥ 25% MaxHP` mục tiêu; CD `20s – 10s`. | **Threshold Trigger:** Bùng nổ `40%/30%` Tốc chạy & `50%` Kháng làm chậm trong `3s`. | **Giai đoạn 5 (Post-Mitigation):** Đọc lượng máu thực tế mục tiêu mất để kích hoạt buff cơ động. |
| **Pháp Thuật** | **Triệu Hồi Aery**<br>*(Summon Aery)* | `OnDealDamage` hoặc `OnApplyBuffShield` | **Physical Return Loop:** Kết thúc CD khi Aery chạm lại Collider chủ nhân. | **State Toggle:** Chuyển đổi Tấn công (địch) $\leftrightarrow$ Hộ mệnh (đồng minh). | **Giai đoạn 3 / 4:** Gây sát thương bám đuổi (`ProcDamage`) hoặc bọc lá chắn hấp thụ. |
| **Kiên Định** | **Quyền Năng Bất Diệt**<br>*(Grasp of the Undying)* | `OnDealDamage` / `OnTakeDamage` $\rightarrow$ `OnBasicAttack` | `CombatCharge = 4s` (trễ `2s` ngoài giao tranh); `ReadyState = 6s`. | **Linear Drain:** Tụt ngược `-1s/s` sau `2s` ngắt hoàn toàn tương tác chiến đấu. | **Giai đoạn 3** (`3.5% MaxHP` ST phép) & **Lượt 1 Stat Mediator** (ghi `+5` `PermanentBonusHP`). |
| **Kiên Định** | **Dư Chấn**<br>*(Aftershock)* | `DebuffManager.OnApplyCrowdControl` (Chỉ `HardCC`) | Tăng chống chịu `2.5s`, phát nổ ở giây `2.5`; CD `20s`. | **Instant Wipe:** Xóa chỉ số Giáp/KP cộng thêm ngay khi phát nổ xung diện rộng. | **Giai đoạn 4 (Mitigation):** Khóa `+35 + 80%` Giáp/KP cộng thêm tức thời. |
| **Kiên Định** | **Hộ Vệ**<br>*(Guardian)* | `OnTakeDamage` (Trong vùng liên kết `350` đơn vị) | Duy trì vùng bảo vệ `3s`; lá chắn tồn tại `1.5s`; CD `90s – 40s`. | **Threshold Trigger:** Kích hoạt khi chịu sát thương vượt ngưỡng (`90–250`) hoặc chí tử. | **Giai đoạn 4 (Shielding):** Chèn lớp lá chắn kép cho bản thân và đồng minh được bảo vệ. |
| **Cảm Hứng** | **Nâng Cấp Băng Giá**<br>*(Glacial Augment)* | `DebuffManager.OnApplyCrowdControl` (Chỉ `HardCC`) | Vùng băng tồn tại `3s` + thời gian hiệu lực khống chế gốc; CD `25s`. | **Instant Wipe:** Xóa vùng làm chậm và hiệu ứng giảm `15%` sát thương địch khi hết giờ. | **Giai đoạn 4 / 5:** Bắn `3` tia băng lan tỏa và áp đặt debuff giảm sát thương lên đồng minh. |
| **Cảm Hứng** | **Sách Phép / Đòn Phủ Đầu**<br>*(Spellbook / First Strike)* | `OnSwapCommand` / `OnPreCombat` (`0.25s`) | Sách Phép giảm `25s` CD mỗi phép mới; Đòn Phủ Đầu mở cửa sổ `3s` (CD `25–15s`). | **History Queue / Instant Wipe:** Đòn Phủ Đầu kết toán vàng (`50%/35%`) khi hết `3s`. | **Ngoài đường ống** (Sách Phép) & **Giai đoạn 5** (Đòn Phủ Đầu xuất `+7%` ST Chuẩn & Vàng). |

---

## Phần 7: Cấu trúc Schema JSON & Triển khai Code Mẫu (Chuẩn Patch 26.23)

### 1. Schema JSON Cấu hình Trang Bảng Ngọc & Dữ liệu Tướng (Patch 26.23)
Dữ liệu tĩnh tách biệt hoàn toàn khỏi logic thực thi, cho phép cân bằng thông số trực tiếp qua tệp cấu hình:

```json
{
  "patchVersion": "26.23",
  "runePageConfig": {
    "presetId": "zed_domination_sorcery_26_23",
    "checksumBitmask": "0x9C4E12B7",
    "primaryPath": {
      "pathId": "DOMINATION",
      "keystoneId": "KEYSTONE_ELECTROCUTE",
      "slots": [
        { "tier": 1, "runeId": "RUNE_SUDDEN_IMPACT" },
        { "tier": 2, "runeId": "RUNE_GRISLY_MEMENTOS" },
        { "tier": 3, "runeId": "RUNE_ULTIMATE_HUNTER" }
      ]
    },
    "secondaryPath": {
      "pathId": "SORCERY",
      "slots": [
        { "tier": 1, "runeId": "RUNE_AXIOM_ARCANIST" },
        { "tier": 2, "runeId": "RUNE_TRANSCENDENCE" }
      ]
    },
    "statShards": [
      { "row": 1, "shardId": "SHARD_ADAPTIVE_FORCE_9" },
      { "row": 2, "shardId": "SHARD_ADAPTIVE_FORCE_9" },
      { "row": 3, "shardId": "SHARD_HP_SCALING_180" }
    ]
  },
  "championAbilityOverrides": {
    "Yasuo_Q": { "baseDamage": [20, 45, 70, 95, 120], "totalAdRatio": 1.00, "baseCooldown": 4.0, "minCooldownCap": 1.33 },
    "LeeSin_W1": { "baseCooldown": 8.0, "allyChampionRefundRatio": 0.50, "shieldBase": [50, 100, 150, 200, 250], "apRatio": 0.80 },
    "LeeSin_R": { "baseDamage": [150, 350, 550], "bonusAdRatio": 2.00, "collisionTargetBonusHpRatio": [0.12, 0.15, 0.18] }
  }
}
```

### 2. Triển khai C# Runtime cho Hai Ngọc Mới Mùa 2026 (`Lửa Tử Thần` & `Xung Kích Bão Tố`)
Mã nguồn minh họa cách gắn kết các ngọc mới vào **Giai đoạn 5 (`OnPostDamage`)** của `CombatEventBus` và tuân thủ cờ chống đệ quy `ProcDamage`:

```csharp
// 1. Lửa Tử Thần (Deathfire Touch - Patch 26.23)
public class DeathfireTouchInstance : RuneRuntimeInstance
{
    private readonly Dictionary<int, float> _continuousBurnTimers = new();

    protected override void HandlePostDamage(DamageContext ctx)
    {
        // Chống đệ quy và chỉ kích hoạt bởi kỹ năng (Spell) lên tướng địch
        if (ctx.IsProc || (ctx.Flags & DamageFlags.Spell) == 0 || !ctx.Target.IsChampion) return;

        // Xác định thời gian đốt theo DeliveryMechanism
        float burnDuration = 4.0f; // SingleTarget
        if ((ctx.Flags & DamageFlags.AoE) != 0) burnDuration = 2.0f;
        else if ((ctx.Flags & DamageFlags.DoT) != 0 || (ctx.Flags & DamageFlags.Pet) != 0) burnDuration = 1.0f;

        int targetId = ctx.Target.EntityId;
        _continuousBurnTimers.TryAdd(targetId, 0f);

        // Nếu đốt liên tục trên 3s, khuếch đại +75% sát thương đốt
        float multiplier = _continuousBurnTimers[targetId] >= 3.0f ? 1.75f : 1.0f;
        float dps = (Owner.Stats.GetLevelScaledValue(4f, 12f) + 
                     Owner.Stats.BonusAD * 0.07f + 
                     Owner.Stats.AP * 0.025f) * multiplier;

        ctx.Target.DebuffManager.ApplyOrRefreshBurn(
            source: Owner,
            burnId: "DFT_BURN",
            damagePerSecond: dps,
            duration: burnDuration,
            flags: DamageFlags.ProcDamage | DamageFlags.DoT,
            onTickCallback: (dt) => _continuousBurnTimers[targetId] += dt,
            onExpireCallback: () => _continuousBurnTimers.Remove(targetId)
        );
    }
}

// 2. Xung Kích Bão Tố (Stormraider's Surge - Thay thế Phase Rush)
public class StormraidersSurgeInstance : RuneRuntimeInstance
{
    private struct DamageRecord { public float Timestamp; public float PostMitigationDamage; }
    private readonly Dictionary<int, Queue<DamageRecord>> _targetDamageWindows = new();

    protected override void HandlePostDamage(DamageContext ctx)
    {
        if (!IsReady || !ctx.Target.IsChampion || ctx.PostMitigationDamage <= 0f) return;

        int targetId = ctx.Target.EntityId;
        if (!_targetDamageWindows.ContainsKey(targetId))
            _targetDamageWindows[targetId] = new Queue<DamageRecord>();

        var queue = _targetDamageWindows[targetId];
        float now = GameTime.Now;
        queue.Enqueue(new DamageRecord { Timestamp = now, PostMitigationDamage = ctx.PostMitigationDamage });

        // Loại bỏ các gói sát thương nằm ngoài cửa sổ trượt 3.0s
        while (queue.Count > 0 && now - queue.Peek().Timestamp > 3.0f)
            queue.Dequeue();

        float totalDamageInWindow = queue.Sum(r => r.PostMitigationDamage);
        float threshold = ctx.Target.Stats.MaxHP * 0.25f;

        if (totalDamageInWindow >= threshold)
        {
            float msBonus = Owner.IsRanged ? 0.30f : 0.40f;
            Owner.BuffManager.ApplyBuff("STORMRAIDER_SURGE", moveSpeedPercent: msBonus, slowResist: 0.50f, duration: 3.0f);
            
            _targetDamageWindows.Clear();
            CooldownTimer = Owner.Stats.GetLevelScaledValue(20f, 10f);
        }
    }
}
```