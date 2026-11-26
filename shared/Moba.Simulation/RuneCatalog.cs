using System.Collections.Generic;

namespace Moba.Simulation
{
    /// <summary>
    /// Bảng ngọc của năm hệ: Chuẩn Xác, Áp Đảo, Pháp Thuật, Kiên Định, Cảm Hứng. Mỗi hệ có 4 hàng:
    /// hàng 1 là ngọc chủ đạo, hàng 2 đến 4 là ngọc thường. Dữ liệu lấy từ Data Dragon 16.22.1; con số trong mô tả theo
    /// bản đó. Mã ngọc chỉ thêm mới, không đổi số cũ. Đánh dấu <see cref="RuneDefinition.HasEffect"/> cho ngọc đã có hiệu ứng.
    /// </summary>
    public static class RuneCatalog
    {
        public const int Precision = 8000;
        public const int Domination = 8100;
        public const int Inspiration = 8300;
        public const int Resolve = 8400;
        public const int Sorcery = 8200;

        // ----- Chuẩn Xác -----
        public const int PressTheAttack = 8005;
        public const int LethalTempo = 8008;
        public const int FleetFootwork = 8021;
        public const int Conqueror = 8010;
        public const int AbsorbLife = 9101;
        public const int Triumph = 9111;
        public const int PresenceOfMind = 8009;
        public const int LegendAlacrity = 9104;
        public const int LegendHaste = 9105;
        public const int LegendBloodline = 9103;
        public const int CoupDeGrace = 8014;
        public const int CutDown = 8017;
        public const int LastStand = 8299;

        // ----- Áp Đảo -----
        public const int Electrocute = 8112;
        public const int DarkHarvest = 8128;
        public const int HailOfBlades = 9923;
        public const int CheapShot = 8126;
        public const int TasteOfBlood = 8139;
        public const int SuddenImpact = 8143;
        public const int SixthSense = 8137;
        public const int GrislyMementos = 8140;
        public const int DeepWard = 8141;
        public const int TreasureHunter = 8135;
        public const int RelentlessHunter = 8105;
        public const int UltimateHunter = 8106;

        // ----- Cảm Hứng -----
        public const int GlacialAugment = 8351;
        public const int UnsealedSpellbook = 8360;
        public const int FirstStrike = 8369;
        public const int HextechFlashtraption = 8306;
        public const int MagicalFootwear = 8304;
        public const int CashBack = 8321;
        public const int PerfectTiming = 8313;
        public const int TimeWarpTonic = 8352;
        public const int BiscuitDelivery = 8345;
        public const int CosmicInsight = 8347;
        public const int ApproachVelocity = 8410;
        public const int JackOfAllTrades = 8316;

        // ----- Kiên Định -----
        public const int GraspOfTheUndying = 8437;
        public const int Aftershock = 8439;
        public const int Guardian = 8465;
        public const int Demolish = 8446;
        public const int FontOfLife = 8463;
        public const int ShieldBash = 8401;
        public const int Conditioning = 8429;
        public const int SecondWind = 8444;
        public const int BonePlating = 8473;
        public const int Overgrowth = 8451;
        public const int Revitalize = 8453;
        public const int Unflinching = 8242;

        // ----- Pháp Thuật -----
        public const int SummonAery = 8214;
        public const int ArcaneComet = 8229;
        public const int PhaseRush = 8230;
        public const int DeathfireTouch = 8992;
        public const int NullifyingOrb = 8224;
        public const int ManaflowBand = 8226;
        public const int NimbusCloak = 8275;
        public const int Transcendence = 8210;
        public const int Celerity = 8234;
        public const int AbsoluteFocus = 8233;
        public const int Scorch = 8237;
        public const int Waterwalking = 8232;
        public const int GatheringStorm = 8236;

        private static readonly int[] treeIds = new int[] { Precision, Domination, Sorcery, Resolve, Inspiration };

        private static readonly List<RuneDefinition> runes = BuildRunes();

        public static IReadOnlyList<RuneDefinition> All
        {
            get { return runes; }
        }

        /// <summary>Các hệ theo thứ tự hiển thị của game gốc: Chuẩn Xác, Áp Đảo, Pháp Thuật, Kiên Định, Cảm Hứng.</summary>
        public static IReadOnlyList<int> Trees
        {
            get { return treeIds; }
        }

        public static string TreeName(int treeId)
        {
            if (treeId == Precision)
            {
                return "Chuẩn Xác";
            }
            if (treeId == Domination)
            {
                return "Áp Đảo";
            }
            if (treeId == Sorcery)
            {
                return "Pháp Thuật";
            }
            if (treeId == Inspiration)
            {
                return "Cảm Hứng";
            }
            if (treeId == Resolve)
            {
                return "Kiên Định";
            }
            return string.Empty;
        }

        public static bool IsTree(int treeId)
        {
            foreach (int id in treeIds)
            {
                if (id == treeId)
                {
                    return true;
                }
            }
            return false;
        }

        public static RuneDefinition Find(int runeId)
        {
            foreach (RuneDefinition rune in runes)
            {
                if (rune.Id == runeId)
                {
                    return rune;
                }
            }
            return null;
        }

        /// <summary>Các ngọc của một hệ ở một hàng, theo thứ tự hiển thị.</summary>
        public static List<RuneDefinition> RowOf(int treeId, int row)
        {
            List<RuneDefinition> result = new List<RuneDefinition>();
            foreach (RuneDefinition rune in runes)
            {
                if (rune.TreeId == treeId && rune.Row == row)
                {
                    result.Add(rune);
                }
            }
            return result;
        }

        /// <summary>
        /// Kiểm tra một trang ngọc có hợp lệ không; trả về null nếu hợp lệ, ngược lại là lý do bằng tiếng Việt.
        /// Hệ chính cần đủ bốn ngọc, mỗi hàng một ngọc; hệ phụ cần hai ngọc ở hai hàng khác nhau trong hàng 2 đến 4;
        /// hai hệ phải khác nhau; ba mảnh ngọc bổ trợ mỗi hàng một mảnh hợp lệ (hoặc 0 là chưa chọn).
        /// </summary>
        public static string Validate(RunePage page)
        {
            if (page == null || page.Runes == null || page.Runes.Length != RunePage.RuneCount)
            {
                return "Trang ngọc cần đúng 6 ngọc.";
            }
            if (!IsTree(page.PrimaryTree) || !IsTree(page.SecondaryTree))
            {
                return "Hệ ngọc không hợp lệ.";
            }
            if (page.PrimaryTree == page.SecondaryTree)
            {
                return "Hệ chính và hệ phụ phải khác nhau.";
            }

            for (int index = 0; index < 4; index++)
            {
                RuneDefinition rune = Find(page.Runes[index]);
                if (rune == null || rune.TreeId != page.PrimaryTree || rune.Row != index + 1)
                {
                    return "Ngọc hệ chính ở hàng " + (index + 1) + " không hợp lệ.";
                }
            }

            RuneDefinition first = Find(page.Runes[4]);
            RuneDefinition second = Find(page.Runes[5]);
            if (first == null || second == null)
            {
                return "Ngọc hệ phụ không hợp lệ.";
            }
            if (first.TreeId != page.SecondaryTree || second.TreeId != page.SecondaryTree)
            {
                return "Ngọc hệ phụ phải thuộc hệ phụ đã chọn.";
            }
            if (first.Row < 2 || second.Row < 2)
            {
                return "Hệ phụ không chọn được ngọc chủ đạo.";
            }
            if (first.Row == second.Row)
            {
                return "Hai ngọc hệ phụ phải ở hai hàng khác nhau.";
            }

            if (page.Shards == null || page.Shards.Length != RunePage.ShardCount)
            {
                return "Trang ngọc cần đúng 3 mảnh ngọc bổ trợ.";
            }
            for (int row = 0; row < RunePage.ShardCount; row++)
            {
                if (!RuneShards.IsValid(row, page.Shards[row]))
                {
                    return "Mảnh ngọc ở hàng " + (row + 1) + " không hợp lệ.";
                }
            }
            return null;
        }

        /// <summary>Trang ngọc mặc định của một hệ chính: ngọc đầu tiên ở mỗi hàng, hệ phụ lấy hệ kế tiếp trong danh sách.</summary>
        public static RunePage DefaultPage(int primaryTree)
        {
            int secondary = Resolve;
            if (primaryTree == Resolve)
            {
                secondary = Domination;
            }
            RunePage page = new RunePage();
            page.PrimaryTree = primaryTree;
            page.SecondaryTree = secondary;
            for (int row = 1; row <= 4; row++)
            {
                page.Runes[row - 1] = RowOf(primaryTree, row)[0].Id;
            }
            page.Runes[4] = RowOf(secondary, 2)[0].Id;
            page.Runes[5] = RowOf(secondary, 3)[0].Id;
            for (int shardRow = 0; shardRow < RunePage.ShardCount; shardRow++)
            {
                page.Shards[shardRow] = RuneShards.DefaultOf(shardRow);
            }
            return page;
        }

        private static void Add(List<RuneDefinition> list, int id, string name, int treeId, int row, bool hasEffect, string description)
        {
            RuneDefinition rune = new RuneDefinition();
            rune.Id = id;
            rune.Name = name;
            rune.TreeId = treeId;
            rune.Row = row;
            rune.HasEffect = hasEffect;
            rune.Description = description;
            list.Add(rune);
        }

        private static List<RuneDefinition> BuildRunes()
        {
            List<RuneDefinition> list = new List<RuneDefinition>();

            // ----- Chuẩn Xác -----
            Add(list, PressTheAttack, "Sẵn Sàng Tấn Công", Precision, 1, true,
                "Đánh trúng tướng địch 3 đòn liên tiếp gây thêm 40 - 180 sát thương thích ứng (theo cấp) và khuếch đại sát thương bạn gây ra thêm 8% đến khi rời khỏi giao tranh với tướng.");
            Add(list, LethalTempo, "Nhịp Độ Chết Người", Precision, 1, true,
                "Tấn công tướng địch cho 5% (cận chiến) Tốc Độ Đánh trong 6 giây, tối đa 6 cộng dồn (phá trần 2.5 tốc đánh). Đủ cộng dồn: đòn đánh gây thêm 9 - 30 sát thương thích ứng, tăng thêm 1% với mỗi 1% Tốc Độ Đánh cộng thêm.");
            Add(list, FleetFootwork, "Bước Chân Thần Tốc", Precision, 1, true,
                "Di chuyển và tấn công tích điện tới 100 cộng dồn: đòn đánh kế tiếp hồi 15 - 160 (+0.1 SMCK cộng thêm) máu (còn 15% trên lính) và +20% tốc độ di chuyển trong 1 giây.");
            Add(list, Conqueror, "Chinh Phục", Precision, 1, true,
                "Đòn đánh hoặc kỹ năng gây sát thương lên tướng cho 2 cộng dồn trong 5 giây (tối đa 12), mỗi cộng dồn +1.8 - 4 sức mạnh thích ứng. Đủ cộng dồn hồi 8% sát thương gây ra lên tướng.");
            Add(list, AbsorbLife, "Hấp Thụ Sinh Mệnh", Precision, 2, true,
                "Tiêu diệt bất kỳ đơn vị nào (lính, tướng) hồi lại 1 - 23 máu theo cấp độ.");
            Add(list, Triumph, "Đắc Thắng", Precision, 2, true,
                "Tham gia hạ gục hồi lại 5% máu đã mất, 2.5% máu tối đa và cho thêm 20 vàng.");
            Add(list, PresenceOfMind, "Hiện Diện Trí Tuệ", Precision, 2, true,
                "Gây sát thương lên tướng địch hồi 6 nội năng (hồi chiêu 8 giây). Tham gia hạ gục hồi 15% nội năng tối đa.");
            Add(list, LegendAlacrity, "Huyền Thoại: Tốc Độ Đánh", Precision, 3, false,
                "+3% tốc độ đánh, thêm 1.5% với mỗi cộng dồn Huyền Thoại (tối đa 10). Chưa làm: game gốc không công bố điểm tiến trình mỗi lần hạ gục tướng, quái và lính.");
            Add(list, LegendHaste, "Huyền Thoại: Gia Tốc", Precision, 3, false,
                "+1.5 điểm hồi kỹ năng cơ bản với mỗi cộng dồn Huyền Thoại (tối đa 10). Chưa làm: game gốc không công bố điểm tiến trình mỗi lần hạ gục tướng, quái và lính.");
            Add(list, LegendBloodline, "Huyền Thoại: Hút Máu", Precision, 3, false,
                "+0.45% hút máu với mỗi cộng dồn Huyền Thoại (tối đa 15), đủ cộng dồn nhận thêm 85 máu tối đa. Chưa làm: game gốc không công bố điểm tiến trình mỗi lần hạ gục tướng, quái và lính.");
            Add(list, CoupDeGrace, "Nhát Chém Ân Huệ", Precision, 4, true,
                "Gây thêm 8% sát thương lên tướng có ít hơn 40% máu.");
            Add(list, CutDown, "Đốn Hạ", Precision, 4, true,
                "Gây thêm 8% sát thương lên tướng có nhiều hơn 50% máu.");
            Add(list, LastStand, "Chốt Chặn Cuối Cùng", Precision, 4, true,
                "Gây thêm 5% - 11% sát thương lên tướng khi bạn còn dưới 60% máu; đạt tối đa khi còn 30% máu.");

            // ----- Áp Đảo -----
            Add(list, Electrocute, "Sốc Điện", Domination, 1, true,
                "3 đòn đánh hoặc kỹ năng riêng biệt trúng tướng trong 3 giây gây thêm 70 - 240 sát thương thích ứng (+0.1 SMCK cộng thêm). Hồi chiêu 20 giây.");
            Add(list, DarkHarvest, "Thu Thập Hắc Ám", Domination, 1, true,
                "Gây sát thương lên tướng dưới 50% máu: 30 (+11 mỗi linh hồn, +0.1 SMCK cộng thêm) sát thương thích ứng và thu hồn. Hồi chiêu 35 giây, về 1 giây khi hạ gục.");
            Add(list, HailOfBlades, "Mưa Kiếm", Domination, 1, true,
                "3 đòn đánh đầu lên tướng: +90% tốc độ đánh (60% nếu đánh xa) và 2 - 20 sát thương chuẩn (+0.12 SMCK cộng thêm). Hồi chiêu 10 giây.");
            Add(list, CheapShot, "Phát Bắn Đơn Giản", Domination, 2, true,
                "Gây sát thương lên tướng bị hạn chế di chuyển hoặc hành động: thêm 10 - 45 sát thương chuẩn. Hồi chiêu 4 giây.");
            Add(list, TasteOfBlood, "Vị Máu", Domination, 2, true,
                "Gây sát thương tướng địch hồi 16 - 40 (+0.1 SMCK cộng thêm) máu. Hồi chiêu 20 giây.");
            Add(list, SuddenImpact, "Tác Động Bất Chợt", Domination, 2, true,
                "Sau khi lướt, nhảy, dịch chuyển, 4 giây sau đòn đánh và kỹ năng gây thêm 20 - 80 sát thương chuẩn lên tướng. Hồi chiêu 10 giây.");
            Add(list, SixthSense, "Giác Quan Thứ Sáu", Domination, 3, false,
                "Tự cảm nhận mắt địch ở gần. Cần mắt trong rừng, chưa có ở chế độ này.");
            Add(list, GrislyMementos, "Ký Ức Kinh Hoàng", Domination, 3, true,
                "Mỗi lần tham gia hạ gục tướng thu 1 ký ức (tối đa 18); mỗi ký ức cho 6 điểm hồi phụ kiện (mắt nạp nhanh hơn).");
            Add(list, DeepWard, "Cắm Mắt Sâu", Domination, 3, false,
                "Mắt cắm sâu trong rừng địch bền hơn. Cần rừng, chưa có ở chế độ này.");
            Add(list, TreasureHunter, "Thợ Săn Kho Báu", Domination, 4, true,
                "Mỗi lần hạ gục một tướng địch lần đầu: thêm 50 vàng, tăng 20 vàng mỗi cộng dồn (tối đa 130).");
            Add(list, RelentlessHunter, "Thợ Săn Tàn Nhẫn", Domination, 4, true,
                "Mỗi cộng dồn thợ săn (hạ gục tướng địch lần đầu) cho 8 tốc độ di chuyển ngoài giao tranh.");
            Add(list, UltimateHunter, "Thợ Săn Tối Thượng", Domination, 4, true,
                "Chiêu cuối +6 điểm hồi kỹ năng, thêm 5 điểm cho mỗi cộng dồn thợ săn.");

            // ----- Pháp Thuật -----
            Add(list, SummonAery, "Triệu Hồi Aery", Sorcery, 1, false,
                "Aery gây 10 - 50 sát thương hoặc che chắn đồng minh. Chưa làm: game gốc không công bố thời gian Aery quay về.");
            Add(list, ArcaneComet, "Thiên Thạch Bí Ẩn", Sorcery, 1, true,
                "Kỹ năng trúng tướng thả thiên thạch: 15 - 100 sát thương thích ứng (+0.1 SMCK cộng thêm), tăng tới gấp đôi ở xa 750. Hồi chiêu 20 - 8 giây.");
            Add(list, PhaseRush, "Xung Kích Bão Tố", Sorcery, 1, true,
                "Gây sát thương bằng 25% máu tối đa của một tướng trong 3 giây: +40% tốc độ di chuyển và 50% kháng làm chậm trong 3 giây. Hồi chiêu 20 - 10 giây.");
            Add(list, DeathfireTouch, "Lửa Tử Thần", Sorcery, 1, true,
                "Kỹ năng trúng tướng thiêu đốt 3 - 12 (+7% SMCK cộng thêm) sát thương phép mỗi giây, tăng 75% sau 3 giây. Một mục tiêu 4 giây, diện rộng 2 giây.");
            Add(list, NullifyingOrb, "Bậc Thầy Nguyên Tố", Sorcery, 2, true,
                "Chiêu cuối mạnh thêm 12% (diện rộng 8%). Tham gia hạ gục tướng giảm 7% hồi chiêu hiện tại của chiêu cuối.");
            Add(list, ManaflowBand, "Dải Băng Năng Lượng", Sorcery, 2, true,
                "Kỹ năng trúng tướng tăng vĩnh viễn 25 năng lượng (tối đa 250); đủ 250 thì hồi 1% năng lượng đã mất mỗi 5 giây. Hồi chiêu 15 giây.");
            Add(list, NimbusCloak, "Áo Choàng Mây", Sorcery, 2, false,
                "Tăng tốc di chuyển sau khi dùng phép bổ trợ. Chưa làm: game gốc không công bố bảng tốc độ theo hồi chiêu.");
            Add(list, Transcendence, "Thăng Tiến Sức Mạnh", Sorcery, 3, true,
                "Cấp 5 và cấp 8: +5 điểm hồi kỹ năng. Cấp 11: tham gia hạ gục giảm 20% hồi chiêu còn lại của kỹ năng cơ bản.");
            Add(list, Celerity, "Mau Lẹ", Sorcery, 3, true,
                "Tốc độ di chuyển cộng thêm hiệu quả hơn 7% và nhận thêm 1% tốc độ di chuyển.");
            Add(list, AbsoluteFocus, "Tập Trung Tuyệt Đối", Sorcery, 3, true,
                "Khi trên 70% máu: tới 18 SMCK thích ứng (1.8 ở cấp 1).");
            Add(list, Scorch, "Thiêu Rụi", Sorcery, 4, true,
                "Kỹ năng trúng đích kế tiếp đốt tướng địch: 20 - 40 sát thương phép sau 1 giây. Hồi chiêu 10 giây.");
            Add(list, Waterwalking, "Thủy Thượng Phiêu", Sorcery, 4, true,
                "Đứng trên sông: +10 tốc độ di chuyển và 13 - 30 SMCK thích ứng.");
            Add(list, GatheringStorm, "Cuồng Phong Tích Tụ", Sorcery, 4, true,
                "Cứ mỗi 10 phút thêm SMCK thích ứng: 5, 14, 29, 48, 72, 101 ở phút 10, 20, 30, 40, 50, 60.");

            // ----- Cảm Hứng -----
            Add(list, GlacialAugment, "Nâng Cấp Băng Giá", Inspiration, 1, false,
                "Bất động tướng địch tạo vệt băng làm chậm. Chưa làm: cần vùng làm chậm giữa nhiều tướng.");
            Add(list, UnsealedSpellbook, "Sách Phép", Inspiration, 1, false,
                "Đổi phép bổ trợ khi ngoài giao tranh. Chưa làm: trận chỉ có Tốc Biến và Thiêu Đốt.");
            Add(list, FirstStrike, "Đòn Phủ Đầu", Inspiration, 1, true,
                "Khởi đầu giao tranh với tướng: +10 vàng, gây thêm 7% sát thương trong 3 giây và nhận vàng bằng 50% (35% nếu đánh xa) phần thêm. Hồi chiêu 25 - 15 giây.");
            Add(list, HextechFlashtraption, "Tốc Biến Ma Thuật", Inspiration, 2, false,
                "Khi Tốc Biến hồi chiêu dùng Tốc Biến Ma Thuật. Chưa làm.");
            Add(list, MagicalFootwear, "Bước Chân Màu Nhiệm", Inspiration, 2, false,
                "Giày miễn phí ở phút 12. Chưa làm.");
            Add(list, CashBack, "Hoàn Tiền", Inspiration, 2, true,
                "Nhận lại 7.5% vàng khi mua trang bị huyền thoại.");
            Add(list, PerfectTiming, "Thuốc Thần Nhân Ba", Inspiration, 3, false,
                "Thuốc thần ở cấp 3, 6, 9. Chưa làm: game gốc không công bố đủ số liệu.");
            Add(list, TimeWarpTonic, "Thuốc Thời Gian", Inspiration, 3, true,
                "Dùng bình máu hồi ngay 40% lượng hồi, phần còn lại hồi dần.");
            Add(list, BiscuitDelivery, "Giao Hàng Bánh Quy", Inspiration, 3, false,
                "Bánh quy miễn phí mỗi 2 phút đến phút 6. Chưa làm.");
            Add(list, CosmicInsight, "Thấu Thị Vũ Trụ", Inspiration, 4, true,
                "+18 điểm hồi phép bổ trợ (Tốc Biến, Thiêu Đốt hồi chiêu nhanh hơn).");
            Add(list, ApproachVelocity, "Vận Tốc Tiếp Cận", Inspiration, 4, false,
                "Tăng tốc về phía tướng địch bị hạn chế di chuyển. Chưa làm.");
            Add(list, JackOfAllTrades, "Nhạc Nào Cũng Nhảy", Inspiration, 4, false,
                "Cộng dồn theo chỉ số khác nhau của trang bị. Chưa làm: game gốc không công bố danh sách chỉ số tính.");

            // ----- Kiên Định -----
            Add(list, GraspOfTheUndying, "Quyền Năng Bất Diệt", Resolve, 1, true,
                "Mỗi 4 giây, đòn đánh lên tướng gây 3.5% máu tối đa sát thương phép, hồi 1.3% máu tối đa và tăng vĩnh viễn 5 máu.");
            Add(list, Aftershock, "Dư Chấn", Resolve, 1, true,
                "Sau khi bất động tướng địch: +45 giáp và kháng phép (+75% phần cộng thêm) 2.5 giây, rồi nổ 25 - 120 (+8% máu cộng thêm) sát thương phép. Hồi chiêu 20 giây.");
            Add(list, Guardian, "Hộ Vệ", Resolve, 1, false,
                "Hộ vệ đồng minh. Cần đồng đội, chưa có ở chế độ 1v1.");
            Add(list, Demolish, "Tàn Phá Hủy Diệt", Resolve, 2, true,
                "Đòn đánh thứ ba lên trụ gây thêm 85 (+28% máu tối đa) sát thương vật lý (cận chiến). Hồi chiêu 30 giây.");
            Add(list, FontOfLife, "Suối Nguồn Sinh Mệnh", Resolve, 2, false,
                "Hạn chế di chuyển địch hồi máu đồng minh. Chưa làm: game gốc không công bố lượng hồi.");
            Add(list, ShieldBash, "Nện Khiên", Resolve, 2, true,
                "Khi nhận lá chắn, đòn đánh kế tiếp lên tướng gây thêm 5 - 30 (+2.5% máu cộng thêm, +15% lá chắn) sát thương thích ứng.");
            Add(list, Conditioning, "Kiểm Soát Điều Kiện", Resolve, 3, true,
                "Sau 12 phút: +8 giáp, +8 kháng phép và tăng 3% giáp, kháng phép.");
            Add(list, SecondWind, "Ngọn Gió Thứ Hai", Resolve, 3, true,
                "Sau khi chịu sát thương từ tướng địch, hồi 4% máu đã mất trong 10 giây.");
            Add(list, BonePlating, "Giáp Cốt", Resolve, 3, true,
                "Sau khi chịu sát thương từ tướng địch, 3 đòn kế tiếp của kẻ đó gây ít đi 30 - 60 sát thương trong 1.5 giây. Hồi chiêu 55 giây.");
            Add(list, Overgrowth, "Lan Tràn", Resolve, 4, true,
                "Mỗi 8 lính địch chết gần bạn tăng vĩnh viễn 3 máu; đủ 120 lính được thêm 3.5% máu tối đa.");
            Add(list, Revitalize, "Tiếp Sức", Resolve, 4, true,
                "+5% hiệu lực hồi máu và lá chắn; mạnh thêm 10% lên mục tiêu dưới 40% máu.");
            Add(list, Unflinching, "Kiên Cường", Resolve, 4, true,
                "+10 giáp và kháng phép khi bị khống chế và 2 giây sau đó.");

            return list;
        }
    }
}
