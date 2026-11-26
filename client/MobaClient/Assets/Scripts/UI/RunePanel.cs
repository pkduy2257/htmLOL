using System;
using System.Collections.Generic;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Bảng ngọc bổ trợ ở phòng chọn tướng, bố cục theo màn chỉnh ngọc của client gốc: cột hệ chính có biểu tượng, tên và khẩu hiệu hệ,
    /// đường dọc nối các hàng; ngọc chủ đạo to và phát sáng, ngọc đang chọn hiện tên và mô tả ngay dưới hàng; cột hệ phụ ba hàng
    /// biểu tượng; rê chuột vào ngọc nào thì hiện hộp mô tả nổi phía trên ngọc đó. Đổi hệ chính thì bỏ các ngọc đã chọn; chọn ngọc
    /// thứ ba của hệ phụ thì ngọc chọn sớm nhất bị thay. Năm hệ như game gốc (Chuẩn Xác, Áp Đảo, Pháp Thuật, Kiên Định, Cảm Hứng) và
    /// ba hàng mảnh ngọc bổ trợ ở cuối cột hệ phụ. Chỉ lưu được khi đủ 6 ngọc.
    /// Biểu tượng ngọc, hệ ngọc và mảnh ngọc là tranh pixel 16 x 16 dựng từ ảnh công khai của Riot (xem <see cref="PixelIcons"/>), phóng theo
    /// bội số nguyên; thiếu tranh thì dùng vòng tròn màu hệ với chữ viết tắt. Cửa sổ chừa mép trên dưới màn hình, phần thân cuộn được còn
    /// nút Lưu luôn thấy ở chân cửa sổ.
    /// </summary>
    public sealed class RunePanel
    {
        private const float TooltipWidth = 320f;

        private readonly VisualElement primaryColumn;
        private readonly VisualElement secondaryColumn;
        private readonly VisualElement tooltip;
        private readonly Label tooltipTitle;
        private readonly Label tooltipBody;
        private readonly Label tooltipNote;
        private readonly Label status;
        private readonly Button save;
        private readonly int[] primaryPicks = new int[4];
        private readonly List<int> secondaryPicks = new List<int>();
        private readonly int[] shardPicks = new int[RunePage.ShardCount];
        private int primaryTree;
        private int secondaryTree;
        private RunePage savedPage;

        public RunePanel()
        {
            Root = UiFactory.Panel();
            Root.style.display = DisplayStyle.None;
            // Cửa sổ nổi phủ lên phòng chờ, nền tối ngả tím như màn chỉnh ngọc của client gốc.
            Root.style.position = Position.Absolute;
            Root.style.left = 30;
            Root.style.right = 30;
            Root.style.top = 14;
            Root.style.bottom = 14;
            // Khung pixel art cắt chín mảnh (đồng ấm, đinh tán ở góc) cùng ngôn ngữ với nền làn đường; nội dung lùi vào quá mép khung 24 điểm ảnh.
            PixelFrames.ApplyFrame(Root, PixelFrames.Window(), 12);
            Root.style.paddingLeft = 30;
            Root.style.paddingRight = 30;
            Root.style.paddingTop = 26;
            Root.style.paddingBottom = 26;

            VisualElement header = UiFactory.Row();
            Label title = UiFactory.Label("NGỌC BỔ TRỢ", "subtitle");
            title.AddToClassList("grow");
            header.Add(title);
            status = UiFactory.Label(string.Empty, "muted");
            status.style.marginRight = 12;
            header.Add(status);
            header.Add(FrameButton("Đóng", Toggle, false));
            Root.Add(header);

            VisualElement body = UiFactory.Row();
            body.style.alignItems = Align.FlexStart;
            primaryColumn = BuildColumn();
            primaryColumn.style.flexGrow = 1.25f;
            secondaryColumn = BuildColumn();
            secondaryColumn.style.flexGrow = 1f;
            body.Add(primaryColumn);
            body.Add(secondaryColumn);
            ScrollView scroll = UiFactory.Scroll();
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.Add(body);
            Root.Add(scroll);

            VisualElement footer = UiFactory.Row();
            save = FrameButton("Lưu trang ngọc", RaiseSave, true);
            footer.Add(save);
            footer.Add(FrameButton("Trang mặc định", ResetToDefault, false));
            Root.Add(footer);

            // Hộp mô tả nổi: thêm sau cùng để nằm trên mọi phần tử khác của bảng.
            tooltip = new VisualElement();
            tooltip.pickingMode = PickingMode.Ignore;
            tooltip.style.position = Position.Absolute;
            tooltip.style.width = TooltipWidth;
            tooltip.style.display = DisplayStyle.None;
            PixelFrames.ApplyFrame(tooltip, PixelFrames.TooltipBox(), 8);
            tooltip.style.paddingLeft = 20;
            tooltip.style.paddingRight = 20;
            tooltip.style.paddingTop = 18;
            tooltip.style.paddingBottom = 20;
            tooltipTitle = UiFactory.Label(string.Empty, "subtitle");
            tooltipTitle.pickingMode = PickingMode.Ignore;
            tooltipBody = UiFactory.Label(string.Empty, null);
            tooltipBody.pickingMode = PickingMode.Ignore;
            tooltipBody.style.whiteSpace = WhiteSpace.Normal;
            tooltipBody.style.color = new Color(0.78f, 0.77f, 0.8f);
            tooltipNote = UiFactory.Label(string.Empty, "error-text");
            tooltipNote.pickingMode = PickingMode.Ignore;
            tooltipNote.style.whiteSpace = WhiteSpace.Normal;
            tooltip.Add(tooltipTitle);
            tooltip.Add(tooltipBody);
            tooltip.Add(tooltipNote);
            Root.Add(tooltip);

            LoadPage(RuneCatalog.DefaultPage(RuneCatalog.Domination));
            status.text = string.Empty;
        }

        public VisualElement Root { get; }

        /// <summary>Trang ngọc đã lưu lên server (null nếu chưa lưu); phòng chọn tướng và HUD dùng để hiện ngọc chủ đạo.</summary>
        public RunePage SavedPage
        {
            get { return savedPage; }
        }

        public event Action<RunePage> SaveRequested;

        public bool IsOpen
        {
            get { return Root.style.display == DisplayStyle.Flex; }
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Root.style.display = DisplayStyle.None;
                tooltip.style.display = DisplayStyle.None;
            }
            else
            {
                Root.style.display = DisplayStyle.Flex;
            }
        }

        /// <summary>Server đã nhận trang ngọc này; ghi nhớ để phòng chọn tướng và HUD hiện ngọc chủ đạo.</summary>
        public void MarkSaved(RunePage page)
        {
            // Nạp lại trang vừa lưu để bảng luôn khớp trang đang có hiệu lực, kể cả khi trang được lưu từ nơi khác (kiểm thử ngầm).
            LoadPage(page);
            savedPage = page;
            status.text = "Đã lưu trang ngọc";
        }

        /// <summary>Trang ngọc đang chọn; null nếu chưa đủ 6 ngọc.</summary>
        public RunePage CurrentPage()
        {
            if (!IsComplete())
            {
                return null;
            }
            RunePage page = new RunePage();
            page.PrimaryTree = primaryTree;
            page.SecondaryTree = secondaryTree;
            for (int index = 0; index < 4; index++)
            {
                page.Runes[index] = primaryPicks[index];
            }
            page.Runes[4] = secondaryPicks[0];
            page.Runes[5] = secondaryPicks[1];
            for (int row = 0; row < RunePage.ShardCount; row++)
            {
                page.Shards[row] = shardPicks[row];
            }
            return page;
        }

        // ----- Trạng thái -----

        private bool IsComplete()
        {
            for (int index = 0; index < 4; index++)
            {
                if (primaryPicks[index] == 0)
                {
                    return false;
                }
            }
            return secondaryPicks.Count == 2;
        }

        private void LoadPage(RunePage page)
        {
            primaryTree = page.PrimaryTree;
            secondaryTree = page.SecondaryTree;
            for (int index = 0; index < 4; index++)
            {
                primaryPicks[index] = page.Runes[index];
            }
            secondaryPicks.Clear();
            secondaryPicks.Add(page.Runes[4]);
            secondaryPicks.Add(page.Runes[5]);
            for (int row = 0; row < RunePage.ShardCount; row++)
            {
                shardPicks[row] = page.Shards[row];
                if (shardPicks[row] == 0)
                {
                    shardPicks[row] = RuneShards.DefaultOf(row);
                }
            }
            status.text = "Chưa lưu";
            Rebuild();
        }

        private void ResetToDefault()
        {
            LoadPage(RuneCatalog.DefaultPage(primaryTree));
        }

        private void ChoosePrimaryTree(int tree)
        {
            if (tree == primaryTree)
            {
                return;
            }
            if (tree == secondaryTree)
            {
                // Hai hệ không được trùng: hệ phụ nhường chỗ cho hệ cũ của hệ chính.
                secondaryTree = primaryTree;
                secondaryPicks.Clear();
            }
            primaryTree = tree;
            for (int index = 0; index < 4; index++)
            {
                primaryPicks[index] = 0;
            }
            status.text = "Chưa lưu";
            Rebuild();
        }

        private void ChooseSecondaryTree(int tree)
        {
            if (tree == primaryTree || tree == secondaryTree)
            {
                return;
            }
            secondaryTree = tree;
            secondaryPicks.Clear();
            status.text = "Chưa lưu";
            Rebuild();
        }

        private void ChoosePrimaryRune(RuneDefinition rune)
        {
            primaryPicks[rune.Row - 1] = rune.Id;
            status.text = "Chưa lưu";
            Rebuild();
        }

        private void ChooseSecondaryRune(RuneDefinition rune)
        {
            // Mỗi hàng chỉ một ngọc: chọn lại ở hàng đã có thì thay; chọn hàng thứ ba thì bỏ ngọc chọn sớm nhất.
            for (int index = 0; index < secondaryPicks.Count; index++)
            {
                RuneDefinition existing = RuneCatalog.Find(secondaryPicks[index]);
                if (existing != null && existing.Row == rune.Row)
                {
                    secondaryPicks[index] = rune.Id;
                    status.text = "Chưa lưu";
                    Rebuild();
                    return;
                }
            }
            if (secondaryPicks.Count >= 2)
            {
                secondaryPicks.RemoveAt(0);
            }
            secondaryPicks.Add(rune.Id);
            status.text = "Chưa lưu";
            Rebuild();
        }

        // ----- Dựng giao diện -----

        private void Rebuild()
        {
            // Phần tử đang trỏ sắp bị xóa nên sự kiện rời chuột sẽ không tới: tự ẩn hộp mô tả.
            tooltip.style.display = DisplayStyle.None;
            primaryColumn.Clear();
            secondaryColumn.Clear();

            primaryColumn.Add(BuildTreeTabs(primaryTree, -1, ChoosePrimaryTree));
            primaryColumn.Add(BuildTreeHeader(primaryTree));
            for (int row = 1; row <= 4; row++)
            {
                int picked = primaryPicks[row - 1];
                primaryColumn.Add(BuildRow(primaryTree, row, picked, true, ChoosePrimaryRune));
            }

            secondaryColumn.Add(BuildTreeTabs(secondaryTree, primaryTree, ChooseSecondaryTree));
            secondaryColumn.Add(BuildTreeHeader(secondaryTree));
            for (int row = 2; row <= 4; row++)
            {
                secondaryColumn.Add(BuildRow(secondaryTree, row, SecondaryPickInRow(row), false, ChooseSecondaryRune));
            }
            secondaryColumn.Add(BuildShardRows());

            save.SetEnabled(IsComplete());
        }

        private void ChooseShard(int row, int shardId)
        {
            shardPicks[row] = shardId;
            status.text = "Chưa lưu";
            Rebuild();
        }

        /// <summary>
        /// Ba hàng mảnh chỉ số (tấn công, linh hoạt, phòng thủ) ở cuối cột hệ phụ, dựng giống bảng ngọc của game gốc: đường dọc bên trái nối
        /// ba nút trắng (mỗi hàng một nút), mỗi hàng ba biểu tượng tròn trải đều bề ngang. Mảnh đang chọn có viền xanh lam và biểu tượng
        /// sáng đúng màu của nó, mảnh còn lại tối mờ. Rê chuột hiện mô tả.
        /// </summary>
        private VisualElement BuildShardRows()
        {
            VisualElement block = new VisualElement();
            block.style.marginTop = 10;
            Label title = UiFactory.Label("MẢNH CHỈ SỐ", "muted");
            title.style.fontSize = 11;
            title.style.letterSpacing = 2;
            title.style.marginBottom = 2;
            block.Add(title);
            for (int row = 0; row < RunePage.ShardCount; row++)
            {
                int shardRow = row;
                VisualElement line = new VisualElement();
                line.style.flexDirection = FlexDirection.Row;
                line.style.height = ShardRowHeight;

                // Đường ray: một nút trắng giữa hàng, đoạn nối chỉ chạy giữa các nút (hàng đầu không có đoạn phía trên, hàng cuối không có đoạn phía dưới).
                VisualElement rail = new VisualElement();
                rail.style.width = 28;
                rail.style.flexShrink = 0;
                rail.style.alignItems = Align.Center;
                rail.style.justifyContent = Justify.Center;
                VisualElement stem = new VisualElement();
                stem.style.position = Position.Absolute;
                stem.style.left = 13;
                stem.style.width = 2;
                stem.style.top = 0;
                stem.style.bottom = 0;
                if (row == 0)
                {
                    stem.style.top = ShardRowHeight * 0.5f;
                }
                if (row == RunePage.ShardCount - 1)
                {
                    stem.style.bottom = ShardRowHeight * 0.5f;
                }
                stem.style.backgroundColor = new Color(0.82f, 0.84f, 0.92f, 0.7f);
                rail.Add(stem);
                VisualElement node = new VisualElement();
                node.style.width = 15;
                node.style.height = 15;
                node.style.backgroundImage = new StyleBackground(PixelFrames.Diamond(5, true, new Color(0.9f, 0.92f, 1f)));
                rail.Add(node);
                line.Add(rail);

                VisualElement icons = new VisualElement();
                icons.style.flexDirection = FlexDirection.Row;
                icons.style.flexGrow = 1;
                icons.style.alignItems = Align.Center;
                icons.style.justifyContent = Justify.SpaceAround;
                int[] options = RuneShards.Options(row);
                foreach (int option in options)
                {
                    int shardId = option;
                    icons.Add(BuildShardIcon(shardId, shardPicks[row] == shardId, () => ChooseShard(shardRow, shardId)));
                }
                line.Add(icons);
                block.Add(line);
            }
            return block;
        }

        /// <summary>Chiều cao một hàng mảnh chỉ số.</summary>
        private const float ShardRowHeight = 54f;

        /// <summary>Viền xanh lam của mảnh đang chọn, như bảng ngọc của game gốc.</summary>
        private static readonly Color ShardRingColor = new Color(0.25f, 0.46f, 0.98f);

        /// <summary>
        /// Một mảnh chỉ số: vòng tròn tối chứa biểu tượng trắng nhuộm màu riêng của mảnh. Đang chọn thì viền xanh lam dày và biểu tượng sáng
        /// rõ; chưa chọn thì viền mờ, biểu tượng nhạt và sáng lên khi rê chuột.
        /// </summary>
        private VisualElement BuildShardIcon(int shardId, bool picked, Action onClick)
        {
            Color tint = ShardColor(shardId);
            Color dimmed = new Color(tint.r, tint.g, tint.b, 0.32f);
            Color hovered = new Color(tint.r, tint.g, tint.b, 0.7f);

            VisualElement circle = new VisualElement();
            circle.style.width = 42;
            circle.style.height = 42;
            circle.style.alignItems = Align.Center;
            circle.style.justifyContent = Justify.Center;
            circle.style.borderTopLeftRadius = 21;
            circle.style.borderTopRightRadius = 21;
            circle.style.borderBottomLeftRadius = 21;
            circle.style.borderBottomRightRadius = 21;
            VisualElement glyph = PixelIcons.Box(PixelIcons.Shard(shardId), 24f);
            if (picked)
            {
                circle.style.backgroundColor = new Color(0.05f, 0.07f, 0.16f, 1f);
                circle.style.backgroundImage = new StyleBackground(PixelFrames.Ring(14, PixelFrames.RingStyle.Tinted, ShardRingColor));
                glyph.style.unityBackgroundImageTintColor = tint;
            }
            else
            {
                circle.style.backgroundColor = new Color(0.07f, 0.07f, 0.12f, 1f);
                circle.style.backgroundImage = new StyleBackground(PixelFrames.Ring(14, PixelFrames.RingStyle.Dim, Color.white));
                glyph.style.unityBackgroundImageTintColor = dimmed;
            }
            circle.Add(glyph);

            circle.RegisterCallback<ClickEvent>(evt => onClick());
            circle.RegisterCallback<PointerEnterEvent>(evt =>
            {
                if (!picked)
                {
                    glyph.style.unityBackgroundImageTintColor = hovered;
                }
                ShowTextTooltip(RuneShards.Name(shardId).ToUpperInvariant(), RuneShards.Description(shardId), string.Empty, circle);
            });
            circle.RegisterCallback<PointerLeaveEvent>(evt =>
            {
                if (!picked)
                {
                    glyph.style.unityBackgroundImageTintColor = dimmed;
                }
                tooltip.style.display = DisplayStyle.None;
            });
            return circle;
        }

        /// <summary>Màu biểu tượng của từng mảnh: thích ứng tím, tốc đánh vàng, hồi chiêu xanh lam, tốc chạy trắng xanh, máu xanh lá, kháng chậm cam.</summary>
        private static Color ShardColor(int shardId)
        {
            if (shardId == RuneShards.AdaptiveForce)
            {
                return new Color(0.74f, 0.45f, 1f);
            }
            if (shardId == RuneShards.AttackSpeed)
            {
                return new Color(1f, 0.8f, 0.3f);
            }
            if (shardId == RuneShards.AbilityHaste)
            {
                return new Color(0.5f, 0.8f, 1f);
            }
            if (shardId == RuneShards.MoveSpeed)
            {
                return new Color(0.85f, 0.92f, 1f);
            }
            if (shardId == RuneShards.Tenacity)
            {
                return new Color(0.95f, 0.58f, 0.38f);
            }
            return new Color(0.4f, 0.92f, 0.55f);
        }

        private int SecondaryPickInRow(int row)
        {
            foreach (int id in secondaryPicks)
            {
                RuneDefinition rune = RuneCatalog.Find(id);
                if (rune != null && rune.Row == row)
                {
                    return id;
                }
            }
            return 0;
        }

        /// <summary>Hàng các vòng tròn nhỏ để đổi hệ; hệ đang chọn có viền sáng, hệ đã là hệ chính của cột kia bị mờ.</summary>
        private VisualElement BuildTreeTabs(int selectedTree, int disabledTree, Action<int> onChoose)
        {
            VisualElement tabs = UiFactory.Row();
            tabs.style.marginBottom = 6;
            foreach (int tree in RuneCatalog.Trees)
            {
                int treeId = tree;
                Button tab = new Button(() => onChoose(treeId));
                Color treeColor = TreeColor(tree);
                Texture2D treeArt = PixelIcons.Tree(tree);
                if (treeArt != null)
                {
                    // Biểu tượng hệ pixel màu trắng, nhuộm màu hệ; nút phình ra vừa ô 32 điểm ảnh.
                    tab.text = string.Empty;
                    VisualElement glyph = PixelIcons.Box(treeArt, 32f);
                    glyph.style.unityBackgroundImageTintColor = treeColor;
                    tab.Add(glyph);
                    tab.style.alignItems = Align.Center;
                    tab.style.justifyContent = Justify.Center;
                }
                else
                {
                    tab.text = TreeInitials(tree);
                }
                tab.style.width = 42;
                tab.style.height = 42;
                tab.style.marginRight = 6;
                tab.style.paddingLeft = 0;
                tab.style.paddingRight = 0;
                tab.style.paddingTop = 0;
                tab.style.paddingBottom = 0;
                tab.style.borderTopLeftRadius = 21;
                tab.style.borderTopRightRadius = 21;
                tab.style.borderBottomLeftRadius = 21;
                tab.style.borderBottomRightRadius = 21;
                tab.style.fontSize = 12;
                tab.style.unityFontStyleAndWeight = FontStyle.Bold;
                tab.style.color = treeColor;
                if (tree == selectedTree)
                {
                    tab.style.backgroundColor = new Color(treeColor.r * 0.3f, treeColor.g * 0.3f, treeColor.b * 0.3f, 1f);
                    SetBorder(tab, 0f, Color.clear);
                    tab.style.backgroundImage = new StyleBackground(PixelFrames.Ring(14, PixelFrames.RingStyle.Tinted, treeColor));
                }
                else
                {
                    tab.style.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f);
                    SetBorder(tab, 0f, Color.clear);
                    tab.style.backgroundImage = new StyleBackground(PixelFrames.Ring(14, PixelFrames.RingStyle.Dim, Color.white));
                }
                if (tree == disabledTree)
                {
                    tab.SetEnabled(false);
                }
                tabs.Add(tab);
            }
            return tabs;
        }

        /// <summary>Biểu tượng tròn lớn của hệ cùng tên (màu hệ, chữ hoa) và hai dòng khẩu hiệu.</summary>
        private VisualElement BuildTreeHeader(int tree)
        {
            Color treeColor = TreeColor(tree);
            VisualElement header = UiFactory.Row();
            header.style.marginBottom = 4;

            VisualElement emblem = new VisualElement();
            emblem.pickingMode = PickingMode.Ignore;
            emblem.style.width = 56;
            emblem.style.height = 56;
            emblem.style.flexShrink = 0;
            emblem.style.borderTopLeftRadius = 28;
            emblem.style.borderTopRightRadius = 28;
            emblem.style.borderBottomLeftRadius = 28;
            emblem.style.borderBottomRightRadius = 28;
            emblem.style.alignItems = Align.Center;
            emblem.style.justifyContent = Justify.Center;
            emblem.style.backgroundColor = new Color(treeColor.r * 0.22f, treeColor.g * 0.22f, treeColor.b * 0.22f, 1f);
            emblem.style.marginRight = 12;
            emblem.style.backgroundImage = new StyleBackground(PixelFrames.Ring(19, PixelFrames.RingStyle.Tinted, treeColor));
            Texture2D treeArt = PixelIcons.Tree(tree);
            if (treeArt != null)
            {
                VisualElement glyph = PixelIcons.Box(treeArt, 48f);
                glyph.style.unityBackgroundImageTintColor = treeColor;
                emblem.Add(glyph);
            }
            else
            {
                Label initials = UiFactory.Label(TreeInitials(tree), null);
                initials.pickingMode = PickingMode.Ignore;
                initials.style.fontSize = 18;
                initials.style.unityFontStyleAndWeight = FontStyle.Bold;
                initials.style.color = treeColor;
                emblem.Add(initials);
            }
            header.Add(emblem);

            VisualElement text = new VisualElement();
            Label name = UiFactory.Label(RuneCatalog.TreeName(tree).ToUpperInvariant(), null);
            name.style.color = treeColor;
            name.style.fontSize = 19;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            text.Add(name);
            Label tagline = UiFactory.Label(TreeTagline(tree), "muted");
            tagline.style.whiteSpace = WhiteSpace.Normal;
            tagline.style.fontSize = 13;
            text.Add(tagline);
            header.Add(text);
            return header;
        }

        /// <summary>
        /// Một hàng ngọc: nút tròn (đường dọc nối các hàng ở bên trái), các biểu tượng lựa chọn, rồi tên và mô tả ngọc đang chọn.
        /// Hàng chủ đạo có biểu tượng to hơn và nhãn "NGỌC SIÊU CẤP".
        /// </summary>
        private VisualElement BuildRow(int tree, int row, int pickedId, bool primary, Action<RuneDefinition> onChoose)
        {
            Color treeColor = TreeColor(tree);
            bool keystone = row == 1;
            RuneDefinition picked = RuneCatalog.Find(pickedId);

            VisualElement line = new VisualElement();
            line.style.flexDirection = FlexDirection.Row;
            line.style.marginTop = 2;

            // Đường dọc nối các hàng, nút tròn đầy khi hàng đã có ngọc.
            VisualElement rail = new VisualElement();
            rail.style.width = 28;
            rail.style.flexShrink = 0;
            rail.style.alignItems = Align.Center;
            VisualElement node = new VisualElement();
            node.style.width = 15;
            node.style.height = 15;
            node.style.marginTop = 13;
            node.style.backgroundImage = new StyleBackground(PixelFrames.Diamond(5, picked != null, treeColor));
            rail.Add(node);
            VisualElement stem = new VisualElement();
            stem.style.width = 2;
            stem.style.flexGrow = 1;
            stem.style.backgroundColor = new Color(treeColor.r, treeColor.g, treeColor.b, 0.55f);
            rail.Add(stem);
            line.Add(rail);

            VisualElement content = new VisualElement();
            content.style.flexGrow = 1;
            content.style.paddingBottom = 6;
            if (keystone)
            {
                Label label = UiFactory.Label("NGỌC SIÊU CẤP", "muted");
                label.style.fontSize = 11;
                label.style.letterSpacing = 2;
                content.Add(label);
            }

            VisualElement icons = UiFactory.Row();
            icons.style.marginBottom = 2;
            foreach (RuneDefinition rune in RuneCatalog.RowOf(tree, row))
            {
                RuneDefinition shown = rune;
                bool isPicked = rune.Id == pickedId;
                // Cạnh là bội số nguyên của 16 điểm ảnh gốc: ngọc thường x3, ngọc siêu cấp x4.
                float size = 48f;
                if (keystone)
                {
                    size = 64f;
                }
                icons.Add(BuildRuneIcon(shown, isPicked, size, () => onChoose(shown)));
            }
            content.Add(icons);

            if (primary || picked != null)
            {
                if (picked != null)
                {
                    Label name = UiFactory.Label(picked.Name.ToUpperInvariant(), null);
                    name.style.color = treeColor;
                    name.style.fontSize = 14;
                    name.style.unityFontStyleAndWeight = FontStyle.Bold;
                    content.Add(name);
                    Label description = UiFactory.Label(picked.Description, null);
                    description.style.whiteSpace = WhiteSpace.Normal;
                    description.style.fontSize = 12;
                    description.style.color = new Color(0.72f, 0.72f, 0.76f);
                    content.Add(description);
                }
                else
                {
                    Label hint = UiFactory.Label("Chọn một ngọc", "muted");
                    hint.style.fontSize = 12;
                    content.Add(hint);
                }
            }
            line.Add(content);
            return line;
        }

        /// <summary>
        /// Biểu tượng một ngọc: vòng tròn chữ viết tắt; ngọc đang chọn có quầng sáng màu hệ và viền vàng, ngọc chưa chọn mờ đi.
        /// Rê chuột hiện hộp mô tả nổi phía trên biểu tượng.
        /// </summary>
        private VisualElement BuildRuneIcon(RuneDefinition rune, bool picked, float size, Action onClick)
        {
            Color treeColor = TreeColor(rune.TreeId);
            // Vòng bậc thang rộng nguyên số ô 3 điểm ảnh, chừa chỗ ba ô dày cho vòng quanh biểu tượng.
            int haloBlocks = Mathf.CeilToInt((size + 12f) / PixelFrames.Block);
            float halo = haloBlocks * PixelFrames.Block;

            VisualElement holder = new VisualElement();
            holder.style.width = halo;
            holder.style.height = halo;
            holder.style.alignItems = Align.Center;
            holder.style.justifyContent = Justify.Center;
            holder.style.marginRight = 2;
            holder.style.borderTopLeftRadius = halo * 0.5f;
            holder.style.borderTopRightRadius = halo * 0.5f;
            holder.style.borderBottomLeftRadius = halo * 0.5f;
            holder.style.borderBottomRightRadius = halo * 0.5f;
            if (picked)
            {
                holder.style.backgroundColor = new Color(treeColor.r, treeColor.g, treeColor.b, 0.28f);
            }

            Button button = new Button(onClick);
            button.text = Initials(rune.Name);
            button.style.width = size;
            button.style.height = size;
            button.style.marginLeft = 0;
            button.style.marginRight = 0;
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            button.style.borderTopLeftRadius = size * 0.5f;
            button.style.borderTopRightRadius = size * 0.5f;
            button.style.borderBottomLeftRadius = size * 0.5f;
            button.style.borderBottomRightRadius = size * 0.5f;
            button.style.fontSize = size > 60f ? 18 : 14;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;

            if (picked)
            {
                button.style.backgroundColor = new Color(treeColor.r * 0.5f, treeColor.g * 0.5f, treeColor.b * 0.5f, 1f);
                button.style.color = Color.white;
                SetBorder(button, 3f, new Color(0.88f, 0.74f, 0.36f));
                button.style.opacity = 1f;
            }
            else
            {
                button.style.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 0.95f);
                button.style.color = new Color(treeColor.r, treeColor.g, treeColor.b, 0.85f);
                SetBorder(button, 2f, new Color(0.24f, 0.24f, 0.3f));
                button.style.opacity = 0.65f;
            }

            Texture2D art = PixelIcons.Rune(rune.Id);
            if (art != null)
            {
                // Tranh pixel thay cho vòng chữ: bỏ nền và viền của nút để từng điểm ảnh gốc vuông vắn; ngọc đang chọn có vòng vàng ở quầng sáng.
                button.text = string.Empty;
                PixelIcons.Apply(button, art);
                button.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
                SetBorder(button, 0f, Color.clear);
                if (picked)
                {
                    button.style.unityBackgroundImageTintColor = Color.white;
                    holder.style.backgroundImage = new StyleBackground(PixelFrames.Ring(haloBlocks, PixelFrames.RingStyle.Gold, Color.white));
                }
                else
                {
                    button.style.unityBackgroundImageTintColor = new Color(0.62f, 0.62f, 0.68f);
                    holder.style.backgroundImage = new StyleBackground(PixelFrames.Ring(haloBlocks, PixelFrames.RingStyle.Dim, Color.white));
                }
            }

            button.RegisterCallback<PointerEnterEvent>(evt => ShowTooltip(rune, button));
            button.RegisterCallback<PointerLeaveEvent>(evt => tooltip.style.display = DisplayStyle.None);
            holder.Add(button);
            return holder;
        }

        /// <summary>Hộp mô tả nổi của một ngọc, đặt phía trên ngọc đang trỏ.</summary>
        private void ShowTooltip(RuneDefinition rune, VisualElement anchor)
        {
            string note = string.Empty;
            if (!rune.HasEffect)
            {
                note = "Chưa có hiệu ứng trong trận ở bản này.";
            }
            ShowTextTooltip(rune.Name.ToUpperInvariant(), rune.Description, note, anchor);
        }

        /// <summary>Hộp mô tả nổi đặt phía trên phần tử đang trỏ, kẹp trong khung bảng; dùng chung cho ngọc và mảnh ngọc.</summary>
        private void ShowTextTooltip(string title, string description, string note, VisualElement anchor)
        {
            tooltipTitle.text = title;
            tooltipBody.text = description;
            tooltipNote.text = note;

            Rect bounds = anchor.worldBound;
            Vector2 local = Root.WorldToLocal(new Vector2(bounds.x, bounds.y));
            float left = Mathf.Max(8f, local.x - 40f);
            float rootWidth = Root.resolvedStyle.width;
            if (rootWidth > TooltipWidth + 16f)
            {
                left = Mathf.Min(left, rootWidth - TooltipWidth - 8f);
            }
            tooltip.style.left = left;
            tooltip.style.top = Mathf.Max(8f, local.y - 128f);
            tooltip.style.display = DisplayStyle.Flex;
            tooltip.BringToFront();
        }

        private void RaiseSave()
        {
            RunePage page = CurrentPage();
            if (page != null && SaveRequested != null)
            {
                SaveRequested(page);
            }
        }

        // ----- Tiện ích -----

        /// <summary>
        /// Nút pixel art: khung cắt chín mảnh nền tối (sáng ấm khi rê chuột), chữ kem đậm; nút chính nền đồng sáng, chữ tối. Cạnh khung dày 12 điểm ảnh nên đệm trong đủ rộng.
        /// </summary>
        private static Button FrameButton(string text, Action onClick, bool primary)
        {
            Button button = new Button(onClick);
            button.text = text;
            Texture2D normal = PixelFrames.ButtonBox(false);
            Texture2D hover = PixelFrames.ButtonBox(true);
            Color ink = new Color(0.94f, 0.9f, 0.82f);
            if (primary)
            {
                normal = PixelFrames.PrimaryBox(false);
                hover = PixelFrames.PrimaryBox(true);
                ink = new Color(0.1f, 0.07f, 0.03f);
            }
            PixelFrames.ApplyFrame(button, normal, 6);
            button.style.paddingLeft = 20;
            button.style.paddingRight = 20;
            button.style.paddingTop = 12;
            button.style.paddingBottom = 12;
            button.style.marginLeft = 0;
            button.style.marginRight = 10;
            button.style.marginTop = 0;
            button.style.marginBottom = 0;
            button.style.color = ink;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.RegisterCallback<PointerEnterEvent>(evt => PixelFrames.ApplyFrame(button, hover, 6));
            button.RegisterCallback<PointerLeaveEvent>(evt => PixelFrames.ApplyFrame(button, normal, 6));
            return button;
        }

        private static VisualElement BuildColumn()
        {
            VisualElement column = new VisualElement();
            column.style.flexBasis = 0;
            column.style.flexShrink = 1;
            column.style.marginRight = 24;
            column.style.paddingLeft = 6;
            column.style.paddingRight = 6;
            return column;
        }

        private static string Initials(string name)
        {
            string[] words = name.Split(' ');
            string result = string.Empty;
            foreach (string word in words)
            {
                if (word.Length > 0 && result.Length < 2)
                {
                    result += char.ToUpperInvariant(word[0]);
                }
            }
            return result;
        }

        private static string TreeInitials(int tree)
        {
            return Initials(RuneCatalog.TreeName(tree));
        }

        /// <summary>Khẩu hiệu hai dòng của hệ do dự án viết (riêng khẩu hiệu Áp Đảo lấy theo màn chỉnh ngọc của game gốc).</summary>
        private static string TreeTagline(int tree)
        {
            if (tree == RuneCatalog.Precision)
            {
                return "Trở thành huyền thoại\nĐòn đánh mạnh hơn và sát thương bền bỉ";
            }
            if (tree == RuneCatalog.Domination)
            {
                return "Săn lùng và loại bỏ con mồi\nDồn sát thương và tiếp cận mục tiêu";
            }
            if (tree == RuneCatalog.Sorcery)
            {
                return "Cường hóa kỹ năng\nSức mạnh phép và tốc độ di chuyển";
            }
            if (tree == RuneCatalog.Inspiration)
            {
                return "Công cụ sáng tạo\nPhá luật chơi và hồi chiêu nhanh hơn";
            }
            return "Bền bỉ và lì đòn\nChịu đòn và kiểm soát giao tranh";
        }

        /// <summary>Màu của từng hệ: Chuẩn Xác vàng, Áp Đảo đỏ, Pháp Thuật xanh dương, Cảm Hứng xanh ngọc, Kiên Định xanh lá.</summary>
        public static Color TreeColor(int tree)
        {
            if (tree == RuneCatalog.Precision)
            {
                return new Color(0.96f, 0.78f, 0.34f);
            }
            if (tree == RuneCatalog.Domination)
            {
                return new Color(0.92f, 0.28f, 0.32f);
            }
            if (tree == RuneCatalog.Sorcery)
            {
                return new Color(0.5f, 0.6f, 1f);
            }
            if (tree == RuneCatalog.Inspiration)
            {
                return new Color(0.32f, 0.84f, 0.88f);
            }
            return new Color(0.42f, 0.8f, 0.45f);
        }

        /// <summary>Hai chữ viết tắt của ngọc, dùng chung cho phòng chờ và HUD.</summary>
        public static string RuneInitials(string name)
        {
            return Initials(name);
        }

        private static void SetBorder(VisualElement element, float width, Color color)
        {
            element.style.borderTopWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
        }
    }
}
