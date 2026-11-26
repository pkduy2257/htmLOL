# TECHNICAL DESIGN DOCUMENT (TDD): KIẾN TRÚC HỆ THỐNG BẢNG NGỌC, ĐƯỜNG ỐNG GIAO TRANH & HẠ TẦNG ENGINE MOBA

Tài liệu kỹ thuật đặc tả toàn diện từ tầng **Thiết kế Gameplay & Công thức Toán học** (Bảng ngọc, Kỹ năng, Trang bị, Chỉ số tướng Yasuo – Zed – Lee Sin) đến tầng **Hạ tầng Engine & Sản xuất Hoàn chỉnh** (Dữ liệu khung hình, NavGrid, Sương mù chiến tranh, Object Pooling, Netcode 30Hz và Data Schema).

---

## Phần 1: Cơ chế Chuyên sâu của Các Nhóm Ngọc Đặc thù

### A. Thiên Thạch Bí Ẩn (Arcane Comet) – Vật lý Đường bay & Giảm Hồi chiêu
Khác với Triệu Hồi Aery (sử dụng cơ chế bám đuổi trực tiếp vào tọa độ động của mục tiêu), **Thiên Thạch Bí Ẩn** là một **đạn diện rộng khóa tọa độ mặt đất (Ground-Targeted AoE Projectile)** kết hợp cơ chế giảm hồi chiêu theo phân loại sát thương:

* **Khóa tọa độ tại thời điểm kích hoạt (`OnDealDamage`):**
  * Khi ngọc sẵn sàng và tướng gây sát thương kỹ năng, engine lấy tọa độ không gian hiện tại của mục tiêu tại đúng khung hình đó ($P_{\text{target}}(t_0)$) làm tâm vụ nổ, tuyệt đối không cập nhật theo di chuyển sau đó của mục tiêu.
  * Điểm xuất phát ($P_{\text{start}}$) là vị trí hiện tại của người thi triển (có độ lệch trục thẳng đứng hướng lên trên).
* **Quỹ đạo đường bay (Quadratic Bézier / Parabolic Arc):**
  * Thiên thạch bay theo đường cong Bézier bậc 2 với điểm điều khiển $P_{\text{control}}$ nằm ở trung điểm đoạn thẳng nối $P_{\text{start}}$ và $P_{\text{target}}$, nâng cao theo trục thẳng đứng một khoảng $H$:
    $$B(t) = (1 - t)^2 P_{\text{start}} + 2(1 - t)t P_{\text{control}} + t^2 P_{\text{target}}, \quad t \in [0, 1]$$
  * Thời gian bay $T_{\text{flight}}$ gần như cố định (khoảng $0.75\text{s} - 1.0\text{s}$ sau độ trễ khởi tạo ngắn), khiến vận tốc góc thay đổi theo khoảng cách. Do $P_{\text{target}}$ cố định, mục tiêu có tốc độ di chuyển cao hoặc kỹ năng lướt có thể né khỏi bán kính nổ ($R \approx 200$ đơn vị) nếu không bị khống chế làm chậm.
* **Vòng lặp Giảm hồi chiêu (Cooldown Reduction Hook):**
  * Ngay cả khi đang hồi chiêu, bộ lắng nghe của Thiên Thạch Bí Ẩn vẫn theo dõi sự kiện `OnDealDamage` từ kỹ năng. Mỗi lần gây sát thương hợp lệ, thời gian hồi chiêu còn lại ($CD_{\text{remaining}}$) bị trừ đi một tỷ lệ cố định dựa trên nhãn phân loại sát thương (`DamageTag`):
    * Kỹ năng đơn mục tiêu (`SingleTarget`): giảm $20\%$ $CD_{\text{remaining}}$.
    * Kỹ năng diện rộng (`AoE`): giảm $10\%$ $CD_{\text{remaining}}$.
    * Sát thương theo thời gian (`DoT`): giảm $5\%$ $CD_{\text{remaining}}$.

### B. Triệu Hồi Aery (Summon Aery) – Thực thể Chuyển đổi Vai trò & Hồi chiêu Vật lý
**Triệu Hồi Aery** vận hành như một thực thể đồng hành độc lập có trạng thái, tự động phân giải vai trò dựa trên đối tượng tương tác:

* **Phân giải ngữ cảnh mục tiêu:** Tác động lên kẻ địch kích hoạt trạng thái **Tấn công (Homing Projectile)** bám đuổi liên tục theo khung hình (luôn trúng đích). Tác động lên đồng minh (hồi máu, tạo khiên, buff chỉ số) kích hoạt trạng thái **Hộ mệnh**, bọc một lớp lá chắn hấp thụ sát thương.
* **Vòng lặp Hồi chiêu Vật lý:** Aery không dùng đồng hồ đếm giây cố định. Sau khi chạm mục tiêu, thực thể bay ngược về chủ nhân với gia tốc tăng dần. Ngọc chỉ sẵn sàng khi Aery chạm lại vào vòng tròn va chạm của người chơi, tạo ra kỹ thuật **di chuyển tiến lên đón Aery** để rút ngắn thời gian hồi chiêu ở cự ly gần.

### C. Đá Vạn Năng (Omnistone) & Đạo Chích (Kleptomancy) – Thuật toán Pseudo-Random
Hệ thống loại bỏ hàm ngẫu nhiên thuần túy (Pure RNG) để tránh chuỗi kết quả cực đoan, thay thế bằng thuật toán **Lấy mẫu có trọng số theo ngữ cảnh (Context-Aware Weighted Sampling)** và **Cơ chế chống xui (Entropy / Pity System)**:

#### 1. Đá Vạn Năng (Prototype: Omnistone) – "Smart RNG"
Mỗi khi bốc ngọc mới, hệ thống khởi tạo bảng trọng số $W_i$ cho toàn bộ Ngọc Siêu Cấp hợp lệ, sau đó nhân với các hệ số ngữ cảnh thời gian thực:
* **Bộ lọc điều kiện tiên quyết (Hard Exclusion Filter):**
  * Loại bỏ ngọc vừa sử dụng ở lượt ngay trước đó.
  * Kiểm tra bộ kỹ năng và trang bị: nếu tướng không sở hữu kỹ năng khống chế cứng (`HardCC`), trọng số của *Dư Chấn* bằng $0$; nếu chưa mua giày kích hoạt, trọng số của *Thú Săn Mồi* bằng $0$.
* **Hàm điều chỉnh trọng số theo trạng thái trận đấu (Contextual Multipliers):**
  * *Khoảng cách tới tướng địch:* Nếu có địch trong tầm cận chiến ($\le 500$ đơn vị), nhân trọng số nhóm ngọc giao tranh gần (*Chinh Phục, Quyền Năng Bất Diệt, Mưa Kiếm, Sốc Điện*).
  * *Ngưỡng máu mục tiêu:* Nếu có tướng địch lân cận thấp máu ($HP < 50\%$), tăng đột biến trọng số của *Thu Thập Hắc Ám*.
  * *Ngưỡng máu bản thân:* Nếu người chơi thấp máu, tăng trọng số *Bước Chân Thần Tốc* để hồi phục.
* **Lấy mẫu (Roulette Wheel Selection):** Tổng hợp toàn bộ trọng số $W_{\text{total}} = \sum W_i$ và chọn ngẫu nhiên một điểm trên đoạn $[0, W_{\text{total}}]$.

#### 2. Đạo Chích (Kleptomancy) – Time-Gated Loot Table & Pity Counter
* **Cơ chế nạp đạn (Spellblade Buffer):** Khi thi triển kỹ năng (`OnSpellCast`), ngọc cấp một buff tồn tại $10\text{s}$ với tối đa $2$ cộng dồn. Mỗi đòn đánh thường kế tiếp (`OnBasicAttack`) tiêu thụ $1$ cộng dồn để kích hoạt bảng rơi đồ.
* **Bảng rơi đồ phân tầng theo thời gian (Time-Gated Loot Table):** Các vật phẩm có giá trị kinh tế hoặc sức mạnh đột biến cao (như *Dược Phẩm, Bình Kỹ Năng*) bị khóa ($Weight = 0$) trong $15$ phút đầu trận để giữ cân bằng giai đoạn đi đường.
* **Cơ chế chống xui (Entropy / Bad Luck Protection):** Duy trì biến đếm `DryStreak` (số lần kích hoạt liên tiếp chỉ nhận vàng cơ bản). Mỗi lần trượt, xác suất rơi vật phẩm ở lần kế tiếp được cộng thêm một lượng $\Delta P$, đảm bảo người chơi luôn nhận được phần thưởng lớn sau một ngưỡng số lần kích hoạt nhất định.

### D. Đòn Phủ Đầu (First Strike) & Sách Phép (Unsealed Spellbook) – Kiểm soát Cửa sổ & Bộ nhớ Kép
* **Đòn Phủ Đầu (Cửa sổ Quyền chủ động):** Khi sẵn sàng, nếu người chơi gây sát thương lên tướng địch trước (hoặc trong vòng $0.25\text{s}$ kể từ khi va chạm), hệ thống cấp vàng khởi điểm và mở ra **Cửa sổ Kích hoạt $3\text{s}$**. Toàn bộ sát thương gây ra trong $3\text{s}$ này (sau khi đã trừ Giáp/Kháng Phép của mục tiêu) được nhân thêm tỷ lệ phần trăm dưới dạng **Sát thương Chuẩn**, tích lũy vào bộ nhớ tạm và quy đổi thành vàng khi hết giờ ($100\%$ cho cận chiến, $70\%$ cho đánh xa). Nếu bị địch đánh trước, ngọc lập tức hồi chiêu toàn phần.
* **Sách Phép (Bộ nhớ Hồi chiêu Kép):** Khi đổi một Phép Bổ Trợ gốc sang phép tạm thời, phép gốc bị đẩy xuống lớp nền và tiếp tục chạy đồng hồ hồi chiêu ngầm. Ngay sau khi phép tạm thời được dùng, phép gốc lập tức quay lại với đúng lượng hồi chiêu còn lại. Hệ thống duy trì hàng đợi lịch sử cấm chọn lại một phép tạm thời cho đến khi đã hoán đổi qua ít nhất $3$ phép khác nhau, đồng thời giảm vĩnh viễn thời gian hồi chiêu của Sách Phép sau mỗi lần dùng phép mới.

### E. Chinh Phục (Conqueror) – Tích Tầng Bất Đối Xứng & Hồi Phục Hậu Giảm Trừ
**Chinh Phục** vận hành theo mô hình **Asymmetric Stack Accumulator** (tích tầng bất đối xứng theo tầm đánh và loại hành động), chuyển hóa dần từ cộng dồn chỉ số thô sang cơ chế hồi phục ở ngưỡng tối đa:

* **Quy tắc phân bổ cộng dồn bất đối xứng:** Thanh trạng thái có giới hạn tối đa $12$ tầng (`MaxStacks = 12`). Đòn đánh cận chiến (`Melee BasicAttack`), kỹ năng gây sát thương (`ChampionAbility`) và trang bị kích hoạt (`ItemActive`) cấp $2$ tầng, trong khi đòn đánh xa (`Ranged BasicAttack`) chỉ cấp $1$ tầng.
* **Bộ lọc tần suất & chống lạm dụng (`Per-Cast & DoT Throttling`):**
  * Một lần thi triển kỹ năng chỉ được phép cộng tối đa $1$ lần duy nhất bất kể trúng nhiều mục tiêu (trừ các kỹ năng có cơ chế tách gói sát thương độc lập).
  * Các nguồn sát thương duy trì theo thời gian (`DamageOverTime`) hoặc vùng ảnh hưởng liên tục bị khóa bởi đồng hồ hồi chiêu nội tại $5\text{s}$ (`DoT_ICD = 5.0s`) cho mỗi lần nhận cộng dồn, ngăn việc lấp đầy $12$ tầng chỉ sau $1 - 2$ giây.
* **Cơ chế kích hoạt ngưỡng tối đa (`Max-Stack Omnivamp Hook`):**
  * Từ tầng $1$ đến $11$, mỗi tầng cộng thẳng điểm **Sức Mạnh Thích Ứng (Adaptive Force)** tăng tiến theo cấp độ tướng.
  * Khi đạt đủ $12$ tầng, hệ thống mở khóa trạng thái `Fully Stacked`: gắn một bộ lắng nghe vào Giai đoạn 5 (Post-Mitigation) của đường ống giao tranh, hồi máu cho người chơi bằng $8\%$ (cận chiến) hoặc $5\%$ (đánh xa) lượng sát thương thực tế gây lên tướng địch. Khác với Hút máu toàn phần thông thường, nguồn hồi phục này không bị chia $33\%$ khi dùng kỹ năng diện rộng.
* **Chế độ rớt tầng (`Instant Wipe`):** Duy trì bộ đếm $5\text{s}$ (`StackDuration = 5.0s`), tự động làm mới mỗi khi gây sát thương lên tướng địch. Khi đồng hồ về $0$, biến `StackCount` lập tức đặt về $0$.

### F. Sẵn Sàng Tấn Công (Press the Attack) – Khóa Mục Tiêu & Khuếch Đại Toàn Cục
**Sẵn Sàng Tấn Công** là một **bộ theo dõi trạng thái đơn mục tiêu (Single-Target State Tracker)** kết hợp cơ chế khuếch đại sát thương toàn cục:

* **Cơ chế khóa mục tiêu duy nhất (`Target Lock & Reset`):** Hệ thống lưu giữ định danh của mục tiêu vừa chịu đòn đánh thường đầu tiên (`LockedTargetId`) cùng một bộ đếm thời gian duy trì $4\text{s}$. Nếu người chơi chuyển hướng đánh thường sang một mục tiêu khác khi chưa đủ $3$ đòn, biến đếm cộng dồn lập tức bị đặt lại về $0$ và chuyển sang khóa mục tiêu mới.
* **Kích hoạt bùng nổ và Khuếch đại Toàn cục (`Exposed State`):** Khi đạt đủ $3$ đòn đánh thường (hoặc kỹ năng mang nhãn `CanApplyOnHit` như Q của Ezreal, W của Renekton) lên cùng một mục tiêu, hệ thống thực hiện hai tác vụ đồng thời:
  * Xuất ra một gói sát thương thích ứng bùng nổ ngay lập tức (gắn cờ `ProcDamage`).
  * Áp đặt trạng thái **Tổn Thương (`Exposed`)** lên mục tiêu trong $6\text{s}$, làm tăng $8\%$ (hoặc theo thông số bản cập nhật) toàn bộ sát thương mục tiêu đó phải nhận từ **mọi nguồn** (bao gồm người kích hoạt, đồng đội, lính, trụ, ngoại trừ sát thương chuẩn). Trong suốt thời gian mục tiêu đang chịu trạng thái này, người chơi không thể tích lại cộng dồn mới.

### G. Nhịp Độ Chết Người (Lethal Tempo) & Mưa Kiếm (Hail of Blades) – Phá Vỡ Giới Hạn Tốc Độ Đánh
Hai viên ngọc này can thiệp trực tiếp vào **biến số trần tốc độ đánh (`AttackSpeedCap = 2.5`)** của engine game nhưng theo hai cơ chế quản lý trạng thái trái ngược nhau:

* **Nhịp Độ Chết Người (Tích lũy & Rớt bậc thang):** Mỗi đòn đánh thường trúng tướng địch cấp $1$ tầng cộng dồn (tối đa $6$ tầng), tăng tốc độ đánh theo từng tầng và tự động mở khóa giới hạn tốc độ đánh $2.5$ khi đạt tối đa. Khác với cơ chế xóa sạch của *Chinh Phục*, khi hết $6\text{s}$ không giao tranh, hệ thống kích hoạt chế độ **rớt từng tầng theo chu kỳ (`Step-down Decay`)**, trừ $1$ tầng sau mỗi $0.5\text{s}$, giúp người chơi dễ dàng đánh tiếp để giữ lại phần lớn tốc độ đánh đã tích lũy.
* **Mưa Kiếm (Nạp đạn Bùng nổ & Bộ lọc Hủy hoạt ảnh):** Cung cấp tốc độ đánh khổng lồ và phá trần $2.5$ ngay từ đòn đánh đầu tiên lên tướng địch cho **$3$ đòn đánh kế tiếp**. Điểm đặc biệt về mặt kỹ thuật của *Mưa Kiếm* là **bộ lọc loại trừ đòn đánh hủy hoạt ảnh (`Attack Reset Exclusion`)**: nếu người chơi sử dụng kỹ năng tái tạo đòn đánh thường (như Q của Jax, W của Darius, E của Leona), đòn đánh tăng cường đó được gắn nhãn miễn trừ, không tiêu thụ vào $3$ lượt đòn của *Mưa Kiếm*, cho phép người chơi tung ra thực tế $4$ đòn đánh siêu tốc liên tiếp. Ngọc chỉ bắt đầu hồi chiêu sau khi người chơi rời khỏi giao tranh với tướng trong $8\text{s}$.

---

## Phần 2: Kiến trúc Hệ thống Bảng ngọc (Software Architecture)

Để vận hành hàng chục viên ngọc với các điều kiện kích hoạt phức tạp mà không tạo ra mã nguồn rối rắm, kiến trúc hệ thống tách biệt hoàn toàn **Dữ liệu tĩnh**, **Trạng thái thực thi**, **Luồng sự kiện**, và **Bộ tính chỉ số** (tương ứng giữa mô hình `ScriptableObject` của Unity và `Gameplay Ability System - GAS` của Unreal Engine):

* **Cấu hình Hướng Dữ liệu (`Data-Driven Configuration`):** Toàn bộ thông số thiết kế (thời gian hồi, sát thương cơ bản, tỷ lệ cộng thêm, ràng buộc nhánh ngọc) được lưu trữ độc lập dưới dạng tệp cấu hình chỉ đọc, cho phép cân bằng thông số trực tiếp mà không sửa đổi logic lõi.
* **Mô hình Flyweight & Factory (`RuneDefinition` vs. `RuneRuntimeInstance`):** Hệ thống chỉ nạp duy nhất **1 bản sao dữ liệu gốc** dùng chung cho toàn bộ trận đấu (Flyweight). Khi vào trận, bộ khởi tạo (Factory) sinh ra các bản thể thực thi riêng biệt gắn vào từng tướng để lưu trữ biến trạng thái cá nhân như thời gian hồi chiêu nội tại (`ICD`) và số tầng cộng dồn (`StackCount`).
* **Trạm Trung chuyển Sự kiện & Chuỗi Trách nhiệm (`Observer / Event Bus`):** Thay vì kiểm tra thủ công từng viên ngọc, mọi hành động chiến đấu phát ra tín hiệu theo trình tự ưu tiên nghiêm ngặt: `OnPreAttack` $\rightarrow$ `OnDealDamage` $\rightarrow$ `OnPostDamage`. Chỉ những viên ngọc đang được trang bị mới đăng ký lắng nghe các sự kiện tương ứng.
* **Cờ Nhãn Bitmask & Chống Đệ quy (`DamageContext` Flags):** Mỗi gói sát thương mang tập hợp cờ nhận diện cực nhẹ. Sát thương sinh ra từ ngọc luôn bị gắn cờ `ProcDamage`, quy định cứng không được phép kích hoạt thêm bất kỳ ngọc nào khác để triệt tiêu vòng lặp vô hạn.
* **Bộ Điều phối Chỉ số Hai Lượt quét (`Two-Pass Stat Mediator`):** Giải quyết xung đột khi tính toán *Sức Mạnh Thích Ứng (Adaptive Force)* bằng quy trình 2 bước: Lượt 1 thu thập toàn bộ chỉ số gốc, cộng thẳng và phần trăm từ trang bị/kỹ năng; Lượt 2 mới so sánh tổng **SMCK cộng thêm** và **Sức mạnh Phép thuật** để quy đổi toàn bộ điểm *Sức Mạnh Thích Ứng* theo tỷ lệ chuẩn ($0.6$ SMCK hoặc $1.0$ AP).

---

## Phần 3: Đường ống Kết nối Kỹ năng, Trang bị và Bảng ngọc (Unified Combat Pipeline)

Kỹ năng, Trang bị và Bảng ngọc không hoạt động độc lập mà liên kết chặt chẽ thông qua một **Gói Dữ liệu Giao tranh Thống nhất (`Unified Payload`)** đi qua **5 giai đoạn xử lý tuần tự** mỗi khi có va chạm xảy ra:

### 1. Hệ thống Nhãn Phân loại Đa tầng (`Hierarchical Tagging`)
Mọi hành động từ Kỹ năng, Trang bị hay Ngọc đều được gắn 3 nhóm nhãn trước khi đi vào đường ống:
* **Nguồn gốc (`Source Origin`):** Phân biệt `ChampionAbility`, `BasicAttack`, `ItemPassive`, `RuneProc`, hay `Pet`.
* **Cơ chế hành vi (`Delivery Mechanism`):** Phân loại `SingleTarget`, `AreaOfEffect`, `DamageOverTime` (quyết định tỷ lệ giảm hồi chiêu của *Thiên Thạch Bí Ẩn* hay hiệu quả *Hút máu toàn phần*).
* **Quyền kích hoạt (`Trigger Permissions`):** Gồm `CanApplyOnHit` (kích hoạt hiệu ứng đòn đánh) và `CanApplySpellEffects` (kích hoạt hiệu ứng kỹ năng). Các kỹ năng lai (như Q của Ezreal, Q của Yasuo) được gán đồng thời cả hai nhãn này, tạo cầu nối cho một chiêu thức kích hoạt cùng lúc cả *Kiếm Phép* của trang bị lẫn *Quyền Năng Bất Diệt* của bảng ngọc.

### 2. Luồng Xử lý 5 Giai đoạn (`The 5-Stage Pipeline`)
* **Giai đoạn 1 – Khởi tạo & Nạp hiệu ứng (`Pre-Cast`):** Khi bấm nút dùng chiêu, hệ thống nạp trạng thái cho các trang bị nhóm *Kiếm Phép (Spellblade)*, tích cộng dồn *Nước Mắt Nữ Thần* và kích hoạt các ngọc phản ứng với hành động tung chiêu (*Dải Băng Năng Lượng*).
* **Giai đoạn 2 – Tính Sát thương Thô & Khuếch đại (`Pre-Mitigation`):** Lấy chỉ số đã hợp nhất từ *Two-Pass Stat Mediator* để tính sát thương gốc của kỹ năng. Sau đó nhân theo cấp số nhân với các nguồn khuếch đại sát thương từ ngọc (*Nhát Chém Ân Huệ, Đốn Hạ, Chốt Chặn Cuối Cùng*) và nội tại trang bị (*Quyền Trượng Ác Thần*).
* **Giai đoạn 3 – Chuyển giao Hiệu ứng Đính kèm (`On-Hit & Spell Effects Bridge`):** Nếu gói dữ liệu có nhãn `CanApplyOnHit`, hệ thống quét toàn bộ hiệu ứng đòn đánh từ Kỹ năng (nội tại tướng), Trang bị (*Gươm Suy Vong, Nanh Nashor*) và Ngọc (*Bước Chân Thần Tốc*). Tại bước này, trang bị khuếch đại tần suất như *Cuồng Đao Guinsoo* có thể phát ra tín hiệu **Đánh bóng ma (`Phantom Hit`)** mang nhãn chỉ kích hoạt lại toàn bộ chuỗi hiệu ứng đính kèm này.
* **Giai đoạn 4 – Giảm trừ Chống chịu & Hấp thụ (`Mitigation & Shielding`):** Sát thương đi qua 4 bước xuyên/giảm Giáp và Kháng Phép, sau đó trừ vào lá chắn của mục tiêu theo thứ tự ưu tiên: lá chắn kháng đúng loại sát thương trước (như *Chùy Gai Malmortius*), sau đó đến lá chắn thường có thời hạn ngắn nhất.
* **Giai đoạn 5 – Hậu Xử lý, Hồi phục & Phản chiếu (`Post-Mitigation & Sustain`):** Dựa trên lượng máu thực tế mục tiêu vừa mất, hệ thống tính toán hồi phục từ *Hút máu* (trên đòn đánh) và *Hút máu toàn phần* (giảm còn $33\%$ với sát thương diện rộng). Đồng thời, con số sát thương thực tế này được chuyển tiếp cho các cơ chế hậu va chạm như *Đòn Phủ Đầu* (để tính sát thương chuẩn cộng thêm và quy đổi vàng) và *Sốc Điện / Tăng Tốc Pha* (để ghi nhận đủ 3 nguồn sát thương độc lập).

### 3. Quy tắc Phân giải Xung đột & Chuyển hóa Chéo
* **Tách gói kích nổ dấu ấn:** Khi đòn đánh thường kích nổ dấu ấn kỹ năng trên mục tiêu (như nội tại *Lux, Vayne, Leona*), hệ thống tách thành 2 gói sát thương độc lập trong cùng một khung hình (`BasicAttack` và `ChampionAbility`), cho phép một pha đánh thường kích nổ nội tại được tính là **2 nguồn sát thương riêng biệt** để kích hoạt nhanh *Sốc Điện*.
* **Chuyển hóa chỉ số một chiều:** Các hiệu ứng chuyển đổi chỉ số chéo giữa kỹ năng và trang bị (như *Ryze* chuyển Năng lượng thành AP, *Vladimir* chuyển Máu thành AP, *Quyền Trượng Đại Thiên Sứ* chuyển Năng lượng thành AP) chỉ đọc dữ liệu từ tầng cơ bản và trang bị tĩnh, khóa chiều tính toán ngược để ngăn chặn vòng lặp cộng hưởng vô tận.
* **Ưu tiên hiệu ứng làm chậm:** Khi kỹ năng, trang bị (*Trượng Pha Lê Rylai*) và ngọc (*Nâng Cấp Băng Giá*) cùng gây làm chậm lên một mục tiêu, hệ thống không cộng dồn mà chỉ áp dụng duy nhất nguồn có tỷ lệ làm chậm cao nhất tại mỗi khung hình.

### 4. Phân cấp Miễn nhiễm & Kháng Hiệu ứng (`CC Resolution Hierarchy`)
* **Tầng 1 (Miễn nhiễm tuyệt đối):** Kiểm tra trạng thái **Không Thể Cản Phá (`Unstoppable`)** hoặc **Miễn Nhiễm Khống Chế (`CC Immunity`)** từ kỹ năng/trang bị (*Áo Choàng Bóng Tối, Dây Chuyền Chữ Thập*) để vô hiệu hóa hoàn toàn hiệu ứng ngay từ đầu.
* **Tầng 2 (Kháng hiệu ứng Tenacity):** Áp dụng hệ số **Kháng Hiệu Ứng (`Tenacity`)** từ ngọc (*Huyền Thoại: Kháng Hiệu Ứng*) và trang bị (*Giày Thủy Ngân, Móng Vuốt Sterak*), rút ngắn thời gian hiệu lực nhưng khóa cứng mức tối thiểu không bao giờ thấp hơn $0.3\text{s}$, đồng thời bỏ qua các hiệu ứng **Hất tung (`Airborne`)** và **Áp chế (`Suppression`)**.
* **Tầng 3 (Phân tách quyền giải trừ):** Phép bổ trợ *Thanh Tẩy (Cleanse)* chỉ xóa bỏ các khống chế thông thường và phép bổ trợ (*Thiêu Đốt, Kiệt Sức*), trong khi trang bị kích hoạt (*Khăn Giải Thuật / Đao Thủy Ngân*) xóa bỏ được cả *Áp chế* (ngoại trừ các hiệu ứng hất tung vật lý trên trục tọa độ).

---

## Phần 4: Thông số Tỷ lệ & Thuật toán Chuyên sâu Bộ Kỹ năng (Yasuo – Zed – Lee Sin)

### Nền tảng Toán học Chung của Engine
Mọi vị tướng vận hành trên hai công thức tăng trưởng chỉ số chuẩn theo cấp độ $L$ (với $g$ là hệ số tăng trưởng mỗi cấp; ở cấp 18, tổng hệ số nhân đạt chính xác $17.0$):
* **Công thức đường cong cho 7 chỉ số cơ bản** (Máu, Hồi máu, Tài nguyên, Hồi tài nguyên, SMCK, Giáp, Kháng phép):
  $$\text{Chỉ số (cấp } L\text{)} = \text{Gốc} + g \times (L - 1) \times \left[0.7025 + 0.0175 \times (L - 1)\right]$$
* **Công thức tuyến tính cho Tốc độ đánh (`Attack Speed`):**
  $$\text{Tốc độ đánh (cấp } L\text{)} = \text{AS}_{\text{gốc}} + \text{AS}_{\text{ratio}} \times \left[\text{AS\%}_{\text{cấp}} \times (L - 1) \times \left(0.7025 + 0.0175 \times (L - 1)\right)\right]$$

### A. Yasuo – Kẻ Bất Dung Thứ
* **Chỉ số Cơ bản & Tăng trưởng (Cấp 1 $\rightarrow$ Cấp 18):**
  * Tài nguyên: Nhịp (`Flow`) tối đa $100$ (cố định) | Tốc độ di chuyển: $345$ | Tầm đánh: $175$ | Bán kính va chạm (`Gameplay Radius`): $65$ đơn vị.
  * Máu (`HP`): $590$ (gốc) + $110$ ($g$) $\rightarrow$ $2,460$ ở cấp 18 | Hồi máu mỗi 5s (`HP5`): $6.5$ + $0.9$ $\rightarrow$ $21.8$ ở cấp 18.
  * Sức mạnh Công kích (`AD`): $60$ + $3.0$ $\rightarrow$ $111$ ở cấp 18 | Giáp (`Armor`): $32$ + $4.6$ $\rightarrow$ $110.2$ ở cấp 18 | Kháng Phép (`MR`): $32$ + $2.05$ $\rightarrow$ $66.85$ ở cấp 18.
  * Tốc độ đánh (`AS`): $\text{AS}_{\text{gốc}} = 0.697$ | $\text{AS}_{\text{ratio}} = 0.67$ | Tăng trưởng: $+3.5\%$ mỗi cấp ($+59.5\%$ ở cấp 18).
* **Nội tại – Đạo Của Lãng Khách (`Way of the Wanderer`):**
  * *Ý Chí:* Nhân đôi toàn bộ tỉ lệ chí mạng nhận được từ trang bị/ngọc, nhưng mọi đòn đánh chí mạng bị nhân hệ số phạt $\times 0.9$ (gây $180\%$ sát thương vật lý thay vì $200\%$). Thuật toán kiểm tra ngưỡng trần $100\%$ chí mạng ở lượt quét chỉ số thứ hai: cứ mỗi $1\%$ tỉ lệ chí mạng dư thừa sẽ chuyển hóa một chiều thành $0.5$ SMCK cộng thêm.
  * *Quyết Tâm:* Đo quãng đường di chuyển thực tế trên trục 2D mỗi khung hình (tích lũy nhanh hơn khi dùng *Quét Kiếm*). Khi đạt $100$ điểm và chịu sát thương từ tướng hoặc quái, tiêu thụ toàn bộ $100$ điểm và tạo lớp lá chắn tăng phi tuyến tính theo cấp độ (từ $125$ ở cấp 1 lên $600$ ở cấp 18) trong $1\text{s}$.
* **Chiêu Q – Bão Kiếm (`Steel Tempest`):**
  * Gây sát thương vật lý cơ bản ($20 / 45 / 70 / 95 / 120$) cộng $105\%$ tổng SMCK; có thể chí mạng ($180\%$) và mang đồng thời nhãn `CanApplyOnHit` lẫn `CanApplySpellEffects` lên mục tiêu đầu tiên trúng phải.
  * *Thuật toán Tỷ lệ nghịch Tốc độ đánh & Khóa Hoạt ảnh:* Hồi chiêu cơ bản $4\text{s}$ và thời gian thi triển (`CastTime`) $0.4\text{s}$. Cứ mỗi $1.67\%$ tốc độ đánh cộng thêm, hồi chiêu giảm $1\%$ và `CastTime` giảm $0.5\%$. Đạt ngưỡng khóa cứng tối thiểu là $1.33\text{s}$ hồi chiêu và $0.133\text{s}$ `CastTime` tại mốc $111.11\%$ tốc độ đánh cộng thêm (miễn nhiễm với Ability Haste).
  * *Thuật toán Biến đổi Hình học E-Q & Xóa trễ:* Bấm Q trong lúc lướt chiêu E chuyển hitbox đường thẳng thành hình tròn bán kính $215$ đơn vị tại điểm kết thúc cú lướt. Nếu hồi chiêu còn lại của Q $\le 0.5\text{s}$ tại thời điểm bấm E, hệ thống tự động xóa bỏ $0.5\text{s}$ đó.
* **Chiêu W – Tường Gió (`Wind Wall`):**
  * Tạo bức tường tồn tại $3.75\text{s}$ (bề rộng $300 / 350 / 400 / 450 / 500$ đơn vị), quét va chạm giao cắt từng khung hình để hủy kích hoạt mọi thực thể mang nhãn đạn đạo (`Projectile`) của kẻ địch.
* **Chiêu E – Quét Kiếm (`Sweeping Blade`):**
  * Gây sát thương phép cơ bản ($60 / 70 / 80 / 90 / 100$) cộng $20\%$ SMCK cộng thêm và $60\%$ AP; tăng $25\%$ sát thương cơ bản mỗi lần lướt (tối đa cộng dồn $2$ lần = $150\%$); hồi chiêu nội tại trên từng mục tiêu ($10 / 9 / 8 / 7 / 6\text{s}$).
  * *Thuật toán Vector Khoảng cách Cố định & Vượt địa hình:* Vẽ vector xuất phát từ tâm Yasuo xuyên qua tâm mục tiêu với độ dài cố định $475$ đơn vị. Nếu điểm đáp rơi vào ô tường trên `NavGrid` nhưng khoảng cách tới mép bên kia tường ngắn hơn một nửa độ dày tường, hệ thống đẩy điểm đáp sang bên kia tường.
* **Chiêu R – Trăn Trối (`Last Breath`):**
  * Giữ mục tiêu trên không thêm $1\text{s}$, gây sát thương vật lý cơ bản ($200 / 350 / 500$) cộng $150\%$ SMCK cộng thêm, nạp đầy $100\%$ *Nhịp* và cấp $60\%$ Xuyên Giáp Cộng Thêm (`Bonus Armor Penetration`) cho các đòn đánh chí mạng trong $15\text{s}$.
  * *Thuật toán Gom Nhóm & Định vị Tránh Trụ:* Lấy mục tiêu bị gắn nhãn `Airborne` gần con trỏ chuột nhất trong bán kính $1400$ đơn vị làm tâm chính, gom toàn bộ tướng địch đang bị `Airborne` trong bán kính $400$ đơn vị quanh tâm chính. Nếu phát hiện **Trụ địch** trong tầm bắn quanh mục tiêu, hệ thống đặt tọa độ đáp đất của Yasuo ở phía đối diện với trụ.

### B. Zed – Chúa Tể Bóng Tối
* **Chỉ số Cơ bản & Tăng trưởng (Cấp 1 $\rightarrow$ Cấp 18):**
  * Tài nguyên: Nội năng (`Energy`) cố định $200$ (hồi $50$ mỗi 5s) | Tốc độ di chuyển: $345$ | Tầm đánh: $125$ | Bán kính va chạm (`Gameplay Radius`): $65$ đơn vị.
  * Máu (`HP`): $654$ + $99$ $\rightarrow$ $2,337$ ở cấp 18 | Hồi máu mỗi 5s (`HP5`): $7.0$ + $0.65$ $\rightarrow$ $18.05$ ở cấp 18.
  * Sức mạnh Công kích (`AD`): $63$ + $3.4$ $\rightarrow$ $120.8$ ở cấp 18 | Giáp (`Armor`): $32$ + $4.7$ $\rightarrow$ $111.9$ ở cấp 18 | Kháng Phép (`MR`): $29$ + $2.05$ $\rightarrow$ $63.85$ ở cấp 18.
  * Tốc độ đánh (`AS`): $\text{AS}_{\text{gốc}} = 0.651$ | $\text{AS}_{\text{ratio}} = 0.651$ | Tăng trưởng: $+3.3\%$ mỗi cấp ($+56.1\%$ ở cấp 18).
* **Nội tại – Khinh Thường Kẻ Yếu (`Contempt for the Weak`):**
  * Đòn đánh thường lên mục tiêu dưới $50\%$ máu tối đa gây thêm sát thương phép bằng $6\% / 8\% / 10\%$ máu tối đa của mục tiêu (theo mốc cấp độ $1 / 7 / 17$), áp đặt hồi chiêu nội tại $10\text{s}$ lên từng tướng mục tiêu riêng biệt.
* **Chiêu Q – Phi Tiêu Sắc Lẻm (`Razor Shuriken`):**
  * Gây sát thương vật lý cơ bản ($80 / 115 / 150 / 185 / 220$) cộng $110\%$ SMCK cộng thêm lên mục tiêu đầu tiên; mục tiêu đứng sau nhận $60\%$ sát thương.
  * *Thuật toán Hội tụ Phân thân & Chống Phạt Giảm Sát thương:* Mỗi phân thân tự tính vector hướng từ vị trí của chính nó tới tọa độ con trỏ chuột ($P_{\text{Cursor}}$) của người chơi. Các phi tiêu phụ trúng thêm vào cùng một mục tiêu được miễn trừ hình phạt xuyên mục tiêu ($60\%$) và nhận hệ số nhân cố định $75\%$ sát thương đầy đủ, đồng thời kích hoạt hàm hoàn trả nội năng.
* **Chiêu W – Phân Thân Bóng Tối (`Living Shadow`):**
  * Phóng phân thân đứng yên trong $5.25\text{s}$, tái kích hoạt hoán đổi vị trí trong bán kính $1950$ đơn vị. Hoạt động như **thực thể phản chiếu đầu vào (`Input-Mirrored Proxy`)**, sao chép lệnh Q và E.
  * *Thuật toán Hoàn trả Nội năng & Giảm Hồi chiêu:* Gán cờ `CastInstanceId` cho mỗi lần tung chiêu; nếu mục tiêu trúng kỹ năng từ cả Zed thật và phân thân trong cùng một `CastInstanceId`, hoàn trả $30 / 35 / 40 / 45 / 50$ Nội năng. Mỗi tướng địch trúng chiêu E do **Zed thật** tung ra sẽ giảm thẳng $3\text{s}$ hồi chiêu của *Phân Thân Bóng Tối*.
* **Chiêu E – Đường Kiếm Bóng Tối (`Shadow Slash`):**
  * Gây sát thương vật lý cơ bản ($65 / 90 / 115 / 140 / 165$) cộng $65\%$ SMCK cộng thêm xung quanh Zed và phân thân. Khóa tối đa $1$ lần nhận sát thương cho mỗi lần bấm nút, nhưng nếu mục tiêu nằm trong vùng giao thoa của từ $2$ vòng E trở lên, hiệu ứng làm chậm ($20\% / 25\% / 30\% / 35\% / 40\%$) được nhân hệ số $\times 1.5$ trong $1.5\text{s}$.
* **Chiêu R – Dấu Ấn Tử Thần (`Death Mark`):**
  * Biến mất khỏi bản đồ (`Untargetable`) trong $0.75\text{s}$, để lại phân thân tại điểm xuất phát (tồn tại $6\text{s}$, không giới hạn tầm hoán đổi) và áp đặt dấu ấn trong $3\text{s}$. Khi phát nổ, gây sát thương vật lý bằng $100\%$ tổng SMCK của Zed cộng thêm $25\% / 40\% / 55\%$ tổng sát thương vật lý và sát thương phép Zed đã gây ra trong suốt $3\text{s}$.
  * *Thuật toán Hộp Đen Sát thương Thô & Cảnh báo Tử vong:* Móc nối vào **Giai đoạn 2 (Pre-Mitigation — trước khi trừ Giáp/Kháng phép)** để cộng dồn `RecordedDamage`, ngăn chặn lỗi trừ Giáp 2 lần khi vụ nổ kích hoạt. Ở mỗi khung hình, engine mô phỏng giả lập sát thương vụ nổ qua Giáp và lá chắn hiện tại của mục tiêu; nếu đủ kết liễu, hệ thống kích hoạt biểu tượng **phi tiêu xoay trên đầu mục tiêu**.

### C. Lee Sin – Thầy Tu Mù
* **Chỉ số Cơ bản & Tăng trưởng (Cấp 1 $\rightarrow$ Cấp 18):**
  * Tài nguyên: Nội năng (`Energy`) cố định $200$ (hồi $50$ mỗi 5s) | Tốc độ di chuyển: $345$ | Tầm đánh: $125$ | Bán kính va chạm (`Gameplay Radius`): $65$ đơn vị.
  * Máu (`HP`): $645$ + $108$ $\rightarrow$ $2,481$ ở cấp 18 | Hồi máu mỗi 5s (`HP5`): $7.5$ + $0.7$ $\rightarrow$ $19.4$ ở cấp 18.
  * Sức mạnh Công kích (`AD`): $66$ + $3.7$ $\rightarrow$ $128.9$ ở cấp 18 | Giáp (`Armor`): $36$ + $4.9$ $\rightarrow$ $119.3$ ở cấp 18 | Kháng Phép (`MR`): $32$ + $2.05$ $\rightarrow$ $66.85$ ở cấp 18.
  * Tốc độ đánh (`AS`): $\text{AS}_{\text{gốc}} = 0.651$ | $\text{AS}_{\text{ratio}} = 0.651$ | Tăng trưởng: $+3.0\%$ mỗi cấp ($+51.0\%$ ở cấp 18).
* **Nội tại – Loạn Đả (`Flurry`):**
  * Sau mỗi lần kích hoạt kỹ năng, $2$ đòn đánh thường kế tiếp trong $3\text{s}$ nhận thêm $40\%$ tốc độ đánh; đòn đầu tiên hồi $20 / 25 / 30$ Nội năng, đòn thứ hai hồi $10 / 12.5 / 15$ Nội năng (theo mốc cấp độ $1 / 7 / 13$).
* **Chiêu Q – Sóng Âm / Vô Ảnh Cước (`Sonic Wave / Resonating Strike`):**
  * *Lần 1 (`Sóng Âm`):* Gây sát thương vật lý cơ bản ($55 / 80 / 105 / 130 / 155$) cộng $115\%$ SMCK cộng thêm, làm lộ diện chuẩn (`True Sight`) mục tiêu trong $3\text{s}$.
  * *Lần 2 (`Vô Ảnh Cước`):* Lao tới mục tiêu bị đánh dấu, gây sát thương vật lý tối thiểu ($55 / 80 / 105 / 130 / 155$ + $115\%$ SMCK cộng thêm), nội suy tuyến tính theo phần trăm máu đã mất lên tới tối đa $200\%$ (gấp đôi sát thương: $110 / 160 / 210 / 260 / 310 + 230\%$ SMCK cộng thêm) khi mục tiêu còn từ $30\%$ máu tối đa trở xuống.
  * *Thuật toán Bám đuổi Động & Hủy Quỹ đạo:* Cú lướt cập nhật lại vector hướng theo tọa độ mới của mục tiêu ở từng khung hình với vận tốc $1350$ đơn vị/giây (bám theo Tốc Biến). Không có trạng thái *Không thể cản phá (`Unstoppable`)*: nếu va chạm với hiệu ứng Hất tung hoặc Đẩy lùi giữa đường, cú lướt và gói sát thương bị hủy bỏ ngay lập tức.
* **Chiêu W – Hộ Thể / Kiên Định (`Safeguard / Iron Will`):**
  * *Lần 1 (`Hộ Thể`):* Lướt tới mục tiêu đồng minh. Nếu mục tiêu mang nhãn `Champion`, cả hai nhận lớp lá chắn ($50 / 100 / 150 / 200 / 250$ + $80\%$ AP) trong $2\text{s}$ và giảm $50\%$ thời gian hồi chiêu của *Hộ Thể*.
  * *Lần 2 (`Kiên Định`):* Nhận $10\% / 14\% / 18\% / 22\% / 26\%$ Hút máu và Hút phép (`Life Steal & Spell Vamp`) trong $4\text{s}$, áp dụng cho mọi nguồn sát thương (bao gồm cả *Trừng Phạt*).
* **Chiêu E – Địa Chấn / Dư Chấn (`Tempest / Cripple`):**
  * *Lần 1 (`Địa Chấn`):* Đập xuống đất gây **sát thương phép** cơ bản ($35 / 60 / 85 / 110 / 135$) cộng $100\%$ SMCK cộng thêm, làm lộ diện chuẩn (`True Sight`) kẻ địch trong $4\text{s}$.
  * *Lần 2 (`Dư Chấn`):* Làm chậm kẻ địch bị đánh dấu đi $20\% / 35\% / 50\% / 65\% / 80\%$, giảm dần tuyến tính về $0$ trong $4\text{s}$.
* **Chiêu R – Nộ Long Cước (`Dragon's Rage`):**
  * Trói chân mục tiêu chính trong thời gian vận chiêu rồi đá văng lùi lại, gây sát thương vật lý cơ bản ($175 / 400 / 625$) cộng $200\%$ SMCK cộng thêm. Các tướng địch khác bị va phải trên đường bay bị hất tung trong $1\text{s}$ và chịu sát thương vật lý bằng sát thương gốc của chiêu cuối cộng thêm $12\% / 15\% / 18\%$ máu cộng thêm (`Bonus Health`) của mục tiêu bị đá ban đầu.
  * *Thuật toán Vật lý Đạn đạo Động & Quét Va chạm Dây chuyền (`Swept-Volume Collision`):* Đẩy lùi mục tiêu chính dọc theo vector từ tâm Lee Sin qua tâm mục tiêu với quãng đường $800$ đơn vị trong $0.25\text{s}$ (vận tốc $3200$ đơn vị/giây), biến mục tiêu chính thành một **vùng va chạm di động (`Moving Collision Volume`)** quét giao cắt hình tròn ở từng khung hình và gắn cờ miễn nhiễm lặp lại cho các nạn nhân dây chuyền.

---

## Phần 5: Dữ liệu Không gian, Đạn đạo & Khung hình Hoạt ảnh (`Spatial, Projectile & Frame Data`)

### 1. Thông số Hình học & Vận tốc Đạn đạo Chi tiết
Mọi đạn đạo và vùng va chạm đều được định nghĩa trên mặt phẳng 2D (`X, Z`) với tọa độ chuẩn hóa tính bằng đơn vị khoảng cách của engine (`Game Units`):

* **Yasuo:**
  * *Bão Kiếm (Q1/Q2 – Đâm thẳng):* Tầm xa $450$ đơn vị, chiều rộng hình chữ nhật $80$ đơn vị, kích hoạt tức thì sau `CastTime` (không có vận tốc bay đạn đạo).
  * *Bão Kiếm (Q3 – Lốc xoáy):* Tầm xa $1150$ đơn vị, chiều rộng $180$ đơn vị (bán kính va chạm $90$ đơn vị), vận tốc bay $1200$ đơn vị/giây, có cơ chế nở đầu mút (`Lollipopping`) bán kính $100$ đơn vị ở điểm cuối tầm bay.
  * *Vòng xoáy E-Q:* Hình tròn bán kính $215$ đơn vị gắn tại tâm kết thúc cú lướt.
  * *Tường Gió (W):* Tốc độ trôi $200$ đơn vị/giây trong $0.75\text{s}$ đầu tiên (dịch chuyển $150$ đơn vị về phía trước), sau đó đứng yên trong $3.0\text{s}$ còn lại; độ dày va chạm đường thẳng là $50$ đơn vị.
* **Zed:**
  * *Phi Tiêu Sắc Lẻm (Q):* Tầm xa $925$ đơn vị, chiều rộng $100$ đơn vị (bán kính $50$ đơn vị), vận tốc bay $1700$ đơn vị/giây.
  * *Phân Thân Bóng Tối (W):* Tầm thi triển tối đa $650$ đơn vị, vận tốc bay của bóng tới vị trí chỉ định là $2500$ đơn vị/giây (mất tối đa $0.26\text{s}$ để bóng tới nơi; mọi lệnh Q/E bấm trước khi bóng dừng lại đều được đưa vào hàng đợi và thực thi ngay tại khung hình bóng chạm điểm đích).
  * *Đường Kiếm Bóng Tối (E):* Vòng tròn bán kính $290$ đơn vị quanh tâm của Zed và từng phân thân.
* **Lee Sin:**
  * *Sóng Âm (Q1):* Tầm xa $1200$ đơn vị, chiều rộng $120$ đơn vị (bán kính $60$ đơn vị), vận tốc bay $1800$ đơn vị/giây, bán kính nở đầu mút (`Lollipopping`) $75$ đơn vị.
  * *Vô Ảnh Cước (Q2):* Phạm vi kích hoạt tối đa $1300$ đơn vị quanh mục tiêu bị đánh dấu; vận tốc lướt bám đuổi $1350$ đơn vị/giây.
  * *Hộ Thể (W1):* Phạm vi chọn mục tiêu $700$ đơn vị; vận tốc lướt $1350$ đơn vị/giây.
  * *Địa Chấn (E1):* Vòng tròn bán kính $450$ đơn vị quanh tâm Lee Sin; phạm vi kích hoạt *Dư Chấn (E2)* là $850$ đơn vị.
  * *Nộ Long Cước (R):* Tầm chọn mục tiêu $375$ đơn vị; quãng đường đẩy lùi $800$ đơn vị trong $0.25\text{s}$ (vận tốc bay của mục tiêu bị đá là $3200$ đơn vị/giây), bán kính quét va chạm dây chuyền của mục tiêu bị đá là $150$ đơn vị.

### 2. Dữ liệu Khung hình Đòn đánh (`Attack Frame Data`) & Quy tắc Hủy Hoạt ảnh (`Animation Cancel`)
Một chu kỳ đòn đánh thường có tổng thời gian là $T_{\text{attack}} = \frac{1}{\text{Tốc độ đánh hiện tại}}$, chia làm 2 giai đoạn nghiêm ngặt:
* **Giai đoạn Vung tay (`Attack Windup`):** Khoảng thời gian từ lúc bắt đầu hoạt ảnh cho tới khung hình phát ra sát thương (hoặc phóng đạn): Yasuo có tỷ lệ `Windup` cơ bản là $21.67\%$, Zed là $18.75\%$, Lee Sin là $19.51\%$ (rút ngắn theo tốc độ đánh cộng thêm). Nếu người chơi ra lệnh di chuyển trước khi kết thúc `Windup`, đòn đánh bị hủy bỏ hoàn toàn và không gây sát thương.
* **Giai đoạn Thu tay (`Attack Backswing`):** Phần hoạt ảnh dư thừa sau khi sát thương đã được tính. Người chơi có thể ra lệnh di chuyển hoặc dùng kỹ năng ngay lập tức để cắt bỏ toàn bộ phần thời gian này (`Orb-walking / Kiting`).
* **Ma trận Ưu tiên Hủy Hoạt ảnh Kỹ năng (`Animation Cancel Rules`):**
  * *Tái tạo đòn đánh (`Attack Reset`):* Khi kích hoạt kỹ năng tái tạo đòn đánh, bộ đếm hồi chiêu đòn đánh thường lập tức đặt về $0$.
  * *Tương tác Tốc Biến (`Flash Buffering`):* Các kỹ năng có thời gian vận chiêu (`CastTime`) được phân làm 2 nhóm khi kết hợp với *Tốc Biến*: nhóm **Khóa Tọa độ Gốc (`Origin-Locked` — ví dụ: R của Zed)** khóa Tốc Biến trong suốt thời gian vận chiêu; nhóm **Cập nhật Tọa độ Đích (`Destination-Dynamic` — ví dụ: R của Lee Sin, Q3 của Yasuo)** cho phép bấm Tốc Biến trong lúc đang vận chiêu để tính lại vector đẩy lùi hoặc dịch chuyển tâm vòng xoáy tại khung hình kết thúc `CastTime`.

---

## Phần 6: Điều hướng Địa hình, Va chạm Vật lý & Sương mù Chiến tranh (`NavGrid, Collision & Fog of War`)

### 1. Thuật toán Tìm đường & Tránh Va chạm Cục bộ (`NavGrid & Local Avoidance`)
* **Lưới điều hướng Ô vuông (`2D Navigation Grid`):** Toàn bộ bản đồ được chia thành các ô vuông kích thước $50 \times 50$ đơn vị. Mỗi ô lưu cờ trạng thái: `Walkable` (đi được), `Wall` (tường chặn), `Brush` (bụi cỏ), và `Water` (sông).
* **Tìm đường A* kết hợp Làm mượt Đường đi (`A* + String Pulling / Funnel Algorithm`):** Khi người chơi nhấp chuột di chuyển, thuật toán A* tìm chuỗi ô hợp lệ ngắn nhất, sau đó thuật toán *String Pulling* cắt bỏ các góc zic-zac để nhân vật di chuyển theo đường thẳng tự nhiên nhất.
* **Tránh va chạm động (`RVO - Reciprocal Velocity Obstacles`):** Khi hai đơn vị tiến sát nhau trong phạm vi `Pathing Radius`, hệ thống tự động tính toán vector vận tốc né sang hai bên. Nếu một đơn vị bị bao vây kín bởi lính (`Minion Block`), hệ thống ưu tiên đẩy lính lùi nhẹ sang hai bên sau $0.5\text{s}$ va chạm liên tục để tránh kẹt cứng vĩnh viễn.
* **Thuật toán Đẩy Mép Tường (`Wall-Snap & Corner-Slide`):** Khi một kỹ năng lướt hoặc dịch chuyển có điểm đích nằm bên trong ô `Wall`, engine bắn một tia quét ngược và xuôi dọc theo vector lướt để tìm ô `Walkable` gần nhất: nếu điểm đích vượt quá $50\%$ độ dày bức tường, nhân vật được đẩy sang bên kia tường; nếu chưa tới $50\%$, nhân vật bị chặn lại tại mép tường phía trước.

### 2. Kiến trúc Sương mù Chiến tranh (`Fog of War & Raycasting`)
* **Lưới Tầm nhìn Hai Lớp (`Dual-Layer Vision Grid`):** Bản đồ duy trì hai mảng dữ liệu tầm nhìn độc lập cho Đội Xanh và Đội Đỏ. Mỗi đơn vị đồng minh (tướng, lính, trụ, mắt) đóng vai trò là một nguồn phát sáng (`Vision Emitter`) với bán kính chuẩn $1200$ đơn vị (mắt cắm là $900$ đơn vị).
* **Thuật toán Quét Tia Chặn Tường (`2D Shadowcasting / Raycasting`):** Từ tâm mỗi nguồn phát sáng, engine bắn các tia quét $360^\circ$ ra xung quanh. Khi tia gặp ô `Wall` hoặc ranh giới ô `Brush` (bụi cỏ) mà nguồn phát sáng đang đứng bên ngoài, tia bị cắt đứt—toàn bộ vùng phía sau tường hoặc bên trong bụi cỏ bị đánh dấu là **Khuất tầm nhìn (`Unrevealed`)**.
* **Cơ chế Mất dấu Trong Giao tranh (`Target Loss Resolution`):**
  * Nếu mục tiêu bước vào vùng khuất tầm nhìn khi **đòn đánh thường** đã rời khỏi tay (hoặc đã vượt quá điểm `Windup`), đòn đánh vẫn tiếp tục bay và trúng đích bình thường.
  * Nếu mục tiêu bước vào vùng khuất tầm nhìn khi kỹ năng chọn mục tiêu đang trong thời gian vận chiêu (`CastTime`), kỹ năng lập tức bị hủy bỏ và không tốn năng lượng/hồi chiêu (ngoại trừ các kỹ năng có gắn cờ **Lộ diện chuẩn (`True Sight`)** như Q1 và E1 của Lee Sin).

---

## Phần 7: Vòng đời Thực thể, Quản lý Bộ nhớ & Hiệu năng (`Entity Lifecycle & Memory Management`)

* **Tái sử dụng Đối tượng (`Object Pooling`):** Để duy trì tốc độ khung hình ổn định trên các thiết bị cấu hình thấp, engine nghiêm cấm việc khởi tạo (`Instantiate`) và hủy (`Destroy`) bộ nhớ liên tục trong trận đấu. Toàn bộ lính, đạn đạo (phi tiêu Zed, lốc Yasuo, sóng âm Lee Sin) và hiệu ứng hạt (`VFX`) đều được cấp phát sẵn trong các **Bể chứa Đối tượng (`Object Pools`)** ngay ở màn hình tải trận. Khi đạn đạo trúng đích hoặc hết tầm, nó chỉ bị vô hiệu hóa trạng thái hiển thị (`SetActive = false`), đặt lại toàn bộ biến đếm về $0$ và đưa về hàng đợi tái sử dụng.
* **Quy tắc Sở hữu Độc lập (`Detached Summon Ownership`):** Các thực thể do tướng tạo ra (như Phân Thân Bóng Tối của Zed, Dấu Ấn Tử Thần đang đếm ngược, Tường Gió của Yasuo, hoặc lốc Q3 đang bay) lưu trữ một bản sao tĩnh chỉ số tấn công của chủ nhân tại thời điểm khởi tạo và **tách rời vòng đời khỏi chủ nhân**. Nếu Zed hoặc Yasuo bị hạ gục khi chiêu thức đang tồn tại, phân thân vẫn tiếp tục thực hiện hết thời gian tồn tại và Dấu Ấn Tử Thần vẫn phát nổ bình thường.
* **Hệ thống Dọn dẹp Trạng thái (`Garbage & Buff Cleanup`):** Mọi hiệu ứng bất lợi (`Debuff`), dấu ấn hoặc bộ đếm cộng dồn gắn trên một mục tiêu đều đăng ký vào sự kiện tử vong (`OnDeath`) của mục tiêu đó. Ngay tại khung hình một đơn vị bị hạ gục, hệ thống tự động giải phóng toàn bộ các bộ lắng nghe sự kiện (`Event Listeners`) gắn trên đơn vị đó để ngăn chặn lỗi rò rỉ bộ nhớ (`Memory Leak`) hoặc lỗi tham chiếu rỗng (`Null Reference`).

---

## Phần 8: Kiến trúc Mạng & Cấu trúc Dữ liệu Gốc (`Authoritative Netcode & Database Schema`)

### 1. Kiến trúc Mạng & Đồng bộ Thời gian Thực (`30Hz Server Tickrate`)
* **Tần số Xử lý Máy chủ (`30Hz Server Tickrate`):** Toàn bộ logic mô phỏng trận đấu chạy độc quyền trên máy chủ ở tần số **$30$ khung hình/giây** (mỗi `Server Tick` tương đương chính xác **$0.0333\text{s}$**). Mọi thông số thời gian hồi chiêu, thời gian tồn tại bùa lợi và thời gian vận chiêu đều được quy đổi và làm tròn theo bội số của `Server Tick` để đảm bảo tính tất định (`Determinism`) tuyệt đối giữa mọi người chơi.
* **Mô hình Máy chủ Thẩm quyền & Dự đoán Máy khách (`Server-Authoritative + Client-Side Prediction`):**
  * *Chống gian lận tuyệt đối:* Máy khách (`Client`) không bao giờ tự tính toán sát thương, tỉ lệ chí mạng hay xác suất ngẫu nhiên của bảng ngọc; máy khách chỉ gửi gói tin yêu cầu hành động (`Input Command`: tọa độ nhấp chuột, phím kỹ năng bấm, số thứ tự khung hình).
  * *Dự đoán Di chuyển & Nội suy Thực thể (`Movement Prediction & Entity Interpolation`):* Máy khách cho phép nhân vật di chuyển ngay lập tức trên màn hình cá nhân, sau đó đối chiếu với tọa độ chính thức do máy chủ trả về; nếu có sai lệch, máy khách thực hiện làm mượt vị trí (`Reconciliation`). Đối với vị trí của $9$ người chơi còn lại, máy khách giữ lại bộ đệm trễ khoảng $2$ ticks ($66\text{ms}$) để **nội suy tuyến tính (`Interpolation`)** chuyển động giữa các gói tin.
* **Cơ chế Bù trễ Đạn đạo (`No-Rewind Hitbox Validation`):** Engine MOBA kiểm tra va chạm đạn đạo tại **thời điểm hiện tại của máy chủ (`Current Server Tick`)** thay vì tua ngược thời gian hitbox theo ping người bắn. Do đó, nếu một người chơi bấm Tốc Biến né Q1 Lee Sin và gói tin Tốc Biến tới máy chủ trước khung hình đạn đạo chạm vào hitbox mới, cú né thành công tuyệt đối trên toàn bộ hệ thống.

### 2. Cấu trúc Dữ liệu Gốc & Giao tiếp Phản hồi (`Database Schema & VFX/SFX Hooks`)
* **Cấu trúc Cơ sở Dữ liệu Tĩnh (`Normalized Data Schema`):** Mọi thực thể trong game được lưu trữ dưới dạng các cấu trúc dữ liệu chuẩn hóa tách biệt khỏi mã nguồn:
  * *Cấu trúc Tướng (`ChampionSchema`):* Lưu `ChampionId`, $7$ cặp chỉ số gốc và hệ số tăng trưởng `g`, `AS_Ratio`, `GameplayRadius`, `PathingRadius`, `SelectionRadius`, `WindupPercent`, và `DefaultAdaptiveType`.
  * *Cấu trúc Kỹ năng (`AbilitySchema`):* Lưu `AbilityId`, mảng thông số theo $5$ cấp độ (`BaseDamage[]`, `Cooldown[]`, `Cost[]`), mảng hệ số tỷ lệ (`AD_Ratio`, `BonusAD_Ratio`, `AP_Ratio`, `TargetMaxHP_Ratio`), `CastTime`, `ProjectileSpeed`, `HitboxDimensions`, và cờ Bitmask `DamageTags`.
  * *Cấu trúc Bảng ngọc & Trang bị (`RuneAndItemSchema`):* Lưu `EntityId`, `UniqueGroupId` (khóa mua trùng trang bị), `InternalCooldown`, `MaxStacks`, `DecayMode`, và danh sách các `StatModifiers`.
* **Hệ thống Điểm neo Xương & Kích hoạt Hiệu ứng (`Bone Sockets & Animation Event Hooks`):**
  * Mỗi mô hình nhân vật 3D được gắn sẵn các điểm neo chuẩn hóa trên hệ thống xương (`Skeleton Sockets`): `Root` (dưới chân, gắn vòng aura và bùa lợi), `Chest` (ngực, điểm đích của đạn đạo homing), `L_Hand / R_Hand / Weapon_Tip` (điểm xuất phát của đạn đạo và hiệu ứng vung vũ khí), và `Overhead` (phía trên thanh máu, hiển thị biểu tượng cảnh báo tử vong của Zed hoặc dấu ấn khống chế).
  * Các tệp hoạt ảnh (`Animation Clips`) chứa các mốc sự kiện (`AnimNotifies`) gắn trực tiếp vào từng khung hình cụ thể để phát tín hiệu đồng bộ âm thanh (`SFX`), hiệu ứng hạt (`VFX`) và độ rung màn hình (`Camera Shake`) cho máy khách mà không cần máy chủ phải gửi thêm gói tin điều khiển đồ họa.
