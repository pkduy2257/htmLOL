using System;
using System.Collections.Generic;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Cửa hàng mở bằng phím P hoặc nút trên HUD, bố cục theo cửa hàng của client gốc: cửa sổ viền vàng phủ giữa màn hình (khung điều khiển
    /// vẫn thấy ở đáy), bên trái các nhóm đồ (khởi đầu, linh kiện, trung cấp, giày, hoàn chỉnh, tiêu hao) mỗi món một thẻ có biểu tượng pixel,
    /// tên và giá thật sau khi trừ linh kiện đang có; bên phải chi tiết món đang chọn (chỉ số, hiệu ứng, công thức ghép, ghép thành món nào)
    /// cùng nút MUA; dưới cùng là túi đồ 6 ô có nút bán và số vàng. Bấm một thẻ để chọn, bấm đúp để mua nhanh. Chỉ mua bán được khi đứng ở
    /// bệ đá phe mình hoặc đang chờ hồi sinh (server kiểm tra lại; giao diện chỉ làm mờ thẻ và nêu lý do ở nút MUA).
    /// </summary>
    public sealed class ShopPanel
    {
        private static readonly ItemCategory[] SectionOrder = new ItemCategory[]
        {
            ItemCategory.Starter,
            ItemCategory.Basic,
            ItemCategory.Epic,
            ItemCategory.Boots,
            ItemCategory.Legendary,
            ItemCategory.Consumable
        };

        private readonly Dictionary<byte, VisualElement> cards = new Dictionary<byte, VisualElement>();
        private readonly Dictionary<byte, Label> priceLabels = new Dictionary<byte, Label>();
        private readonly Dictionary<ItemCategory, VisualElement> sectionHeaders = new Dictionary<ItemCategory, VisualElement>();
        private readonly Dictionary<ItemCategory, VisualElement> sectionWraps = new Dictionary<ItemCategory, VisualElement>();
        private readonly Dictionary<string, Button> filterButtons = new Dictionary<string, Button>();
        private readonly VisualElement recommendedSection;
        private readonly Label recommendedHeading;
        private readonly VisualElement recommendedWrap;
        private readonly TextField searchField;
        private ChampionId activeChampion = ChampionId.None;
        private string searchQuery = string.Empty;
        private readonly VisualElement[] slotIcons = new VisualElement[ItemCatalog.InventorySlots];
        private readonly Label[] slotCounts = new Label[ItemCatalog.InventorySlots];
        private readonly Button[] sellButtons = new Button[ItemCatalog.InventorySlots];
        private readonly int[] counts = new int[ItemCatalog.InventorySlots];
        private readonly Label goldLabel;
        private readonly Label statusLabel;
        private readonly Button undoButton;
        private readonly VisualElement detail;
        private readonly VisualElement detailIcon;
        private readonly Label detailName;
        private readonly Label detailCost;
        private readonly Label detailStats;
        private readonly Label detailBody;
        private readonly VisualElement recipeBlock;
        private readonly VisualElement recipeRow;
        private readonly Label recipeNote;
        private readonly VisualElement buildsIntoBlock;
        private readonly VisualElement buildsIntoRow;
        private readonly Label detailNote;
        private readonly Button buyButton;
        private ChampionStatsSnapshot lastMe;
        private byte selectedItemId;
        private string activeFilter = "all";

        public ShopPanel()
        {
            Root = new VisualElement();
            Root.AddToClassList("shop-window");
            Root.style.display = DisplayStyle.None;

            VisualElement header = UiFactory.Row();
            Label title = UiFactory.Label("CỬA HÀNG TRANG BỊ (48 MÓN)", "shop-title");
            title.AddToClassList("grow");
            header.Add(title);
            statusLabel = UiFactory.Label(string.Empty, "muted");
            statusLabel.style.marginRight = 12;
            header.Add(statusLabel);
            header.Add(UiFactory.Button("Đóng (P)", Toggle));
            Root.Add(header);

            // Dải lọc nhanh theo chỉ số + Ô tìm kiếm nhanh chuẩn LMHT
            VisualElement filterBar = UiFactory.Row();
            filterBar.style.flexWrap = Wrap.Wrap;
            filterBar.style.alignItems = Align.Center;
            filterBar.style.marginBottom = 6;
            searchField = new TextField();
            searchField.AddToClassList("shop-search");
            searchField.value = string.Empty;
            searchField.RegisterValueChangedCallback(evt =>
            {
                searchQuery = (evt.newValue ?? string.Empty).Trim().ToLowerInvariant();
                ApplyFilter(activeFilter);
            });
            Label searchHint = UiFactory.Label("Tìm:", "muted");
            searchHint.style.fontSize = 11;
            searchHint.style.marginRight = 4;
            filterBar.Add(searchHint);
            filterBar.Add(searchField);
            string[,] filters = new string[,]
            {
                { "all", "Tất cả" },
                { "ad", "Công kích" },
                { "crit", "Chí mạng" },
                { "lethality", "Sát lực / Xuyên giáp" },
                { "as", "Tốc đánh" },
                { "def", "Phòng thủ" },
                { "boots", "Giày" },
                { "consumable", "Tiêu thụ" }
            };
            for (int f = 0; f < filters.GetLength(0); f++)
            {
                string key = filters[f, 0];
                string label = filters[f, 1];
                Button btn = UiFactory.Button(label, () => ApplyFilter(key));
                btn.AddToClassList("shop-filter-btn");
                btn.style.marginRight = 4;
                btn.style.marginBottom = 2;
                btn.style.paddingLeft = 8;
                btn.style.paddingRight = 8;
                btn.style.paddingTop = 3;
                btn.style.paddingBottom = 3;
                btn.style.fontSize = 11;
                filterButtons[key] = btn;
                filterBar.Add(btn);
            }
            Root.Add(filterBar);

            VisualElement body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.minHeight = 0;

            ScrollView list = UiFactory.Scroll();
            list.style.flexGrow = 1;
            list.style.flexShrink = 1;

            // Khu Gợi ý Lên Đồ theo từng tướng (Recommended Build chuẩn LMHT)
            recommendedSection = new VisualElement();
            recommendedHeading = UiFactory.Label("GỢI Ý LÊN ĐỒ", "shop-section-title");
            recommendedHeading.style.color = new Color(0.18f, 0.86f, 0.80f);
            recommendedSection.Add(recommendedHeading);
            recommendedWrap = new VisualElement();
            recommendedWrap.style.flexDirection = FlexDirection.Row;
            recommendedWrap.style.flexWrap = Wrap.Wrap;
            recommendedSection.Add(recommendedWrap);
            list.Add(recommendedSection);

            foreach (ItemCategory category in SectionOrder)
            {
                BuildSection(list, category);
            }
            body.Add(list);

            detail = new VisualElement();
            detail.AddToClassList("shop-detail");
            VisualElement detailHeader = new VisualElement();
            detailHeader.style.flexDirection = FlexDirection.Row;
            detailHeader.style.alignItems = Align.Center;
            detailIcon = PixelIcons.Box(null, 48f);
            detailIcon.style.marginRight = 10;
            detailHeader.Add(detailIcon);
            VisualElement names = new VisualElement();
            names.style.flexGrow = 1;
            names.style.flexShrink = 1;
            detailName = UiFactory.Label(string.Empty, "hud-tooltip-title");
            names.Add(detailName);
            detailCost = UiFactory.Label(string.Empty, "hud-gold-text");
            detailCost.style.marginLeft = 0;
            names.Add(detailCost);
            detailHeader.Add(names);
            detail.Add(detailHeader);

            detailStats = UiFactory.Label(string.Empty, "shop-stats");
            detail.Add(detailStats);
            detailBody = UiFactory.Label(string.Empty, "hud-tooltip-body");
            detail.Add(detailBody);

            recipeBlock = new VisualElement();
            recipeBlock.Add(UiFactory.Label("Ghép từ", "shop-section-title"));
            recipeRow = new VisualElement();
            recipeRow.style.flexDirection = FlexDirection.Row;
            recipeRow.style.flexWrap = Wrap.Wrap;
            recipeBlock.Add(recipeRow);
            recipeNote = UiFactory.Label(string.Empty, "muted");
            recipeNote.style.fontSize = 11;
            recipeBlock.Add(recipeNote);
            detail.Add(recipeBlock);

            buildsIntoBlock = new VisualElement();
            buildsIntoBlock.Add(UiFactory.Label("Ghép thành", "shop-section-title"));
            buildsIntoRow = new VisualElement();
            buildsIntoRow.style.flexDirection = FlexDirection.Row;
            buildsIntoRow.style.flexWrap = Wrap.Wrap;
            buildsIntoBlock.Add(buildsIntoRow);
            detail.Add(buildsIntoBlock);

            VisualElement spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            detail.Add(spacer);
            detailNote = UiFactory.Label(string.Empty, "error-text");
            detailNote.style.fontSize = 12;
            detail.Add(detailNote);
            buyButton = UiFactory.PrimaryButton("MUA", RaiseBuySelected);
            buyButton.style.marginRight = 0;
            detail.Add(buyButton);
            body.Add(detail);
            Root.Add(body);

            // Túi đồ: sáu ô có biểu tượng, số lượng và nút bán, kèm số vàng.
            VisualElement bag = new VisualElement();
            bag.AddToClassList("shop-bag");
            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                bag.Add(BuildSlot(index));
            }
            VisualElement bagSpacer = new VisualElement();
            bagSpacer.style.flexGrow = 1;
            bag.Add(bagSpacer);
            undoButton = UiFactory.Button("Hoàn tác (Undo)", RaiseUndo);
            undoButton.style.marginRight = 10;
            undoButton.SetEnabled(false);
            bag.Add(undoButton);
            VisualElement coin = PixelIcons.Box(PixelIcons.Coin(), 16f);
            bag.Add(coin);
            goldLabel = UiFactory.Label("0", "hud-gold-text");
            bag.Add(goldLabel);
            Root.Add(bag);

            ApplyFilter("all");
            SelectItem(ItemCatalog.All[0].Id);
        }

        public VisualElement Root { get; }

        public bool IsOpen
        {
            get { return Root.style.display == DisplayStyle.Flex; }
        }

        public event Action<byte> BuyRequested;
        public event Action<int> SellRequested;
        public event Action UndoRequested;

        public void Toggle()
        {
            if (IsOpen)
            {
                Root.style.display = DisplayStyle.None;
            }
            else
            {
                Root.style.display = DisplayStyle.Flex;
            }
        }

        public void SetChampion(ChampionId champion)
        {
            if (champion == activeChampion || champion == ChampionId.None)
            {
                return;
            }
            activeChampion = champion;
            recommendedWrap.Clear();
            byte[] recs;
            if (champion == ChampionId.Yasuo)
            {
                recommendedHeading.text = "★ GỢI Ý CHO YASUO (100% CHÍ MẠNG)";
                recs = new byte[] { 8, 32, 45, 46, 47, 37, 39 };
            }
            else if (champion == ChampionId.Zed)
            {
                recommendedHeading.text = "★ GỢI Ý CHO ZED (SÁT THỦ SÁT LỰC)";
                recs = new byte[] { 2, 34, 52, 51, 53, 56, 39 };
            }
            else
            {
                recommendedHeading.text = "★ GỢI Ý CHO LEE SIN (ĐẤU SĨ)";
                recs = new byte[] { 8, 33, 49, 36, 54, 55, 39 };
            }

            foreach (byte id in recs)
            {
                ItemDefinition item = ItemCatalog.Find(id);
                if (item == null) continue;
                recommendedWrap.Add(BuildMiniRecommendedCard(item));
            }
        }

        private VisualElement BuildMiniRecommendedCard(ItemDefinition item)
        {
            VisualElement card = new VisualElement();
            card.AddToClassList("shop-card");
            card.AddToClassList("shop-card--recommended");
            VisualElement icon = PixelIcons.Box(PixelIcons.Item(item.Id), 32f);
            card.Add(icon);
            Label name = UiFactory.Label(item.Name, "shop-card-name");
            name.pickingMode = PickingMode.Ignore;
            card.Add(name);
            Label price = UiFactory.Label(item.Cost.ToString(), "shop-card-price");
            price.pickingMode = PickingMode.Ignore;
            card.Add(price);
            byte itemId = item.Id;
            card.RegisterCallback<ClickEvent>(evt =>
            {
                SelectItem(itemId);
                if (evt.clickCount >= 2)
                {
                    RaiseBuy(itemId);
                }
            });
            return card;
        }

        public void Show(ChampionStatsSnapshot me)
        {
            lastMe = me;
            goldLabel.text = me.Gold.ToString();
            undoButton.SetEnabled(me.CanUndo && me.CanShop);
            if (me.CanShop)
            {
                statusLabel.text = "Đang ở chỗ mua được";
            }
            else
            {
                statusLabel.text = "Về bệ đá để mua bán";
            }

            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                counts[index] = me.InventoryCounts[index];
            }

            foreach (ItemDefinition item in ItemCatalog.All)
            {
                RefreshCard(item, me);
            }

            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                ItemDefinition item = ItemCatalog.Find(me.Inventory[index]);
                if (item == null)
                {
                    PixelIcons.Apply(slotIcons[index], null);
                    slotCounts[index].text = string.Empty;
                    sellButtons[index].SetEnabled(false);
                    continue;
                }
                PixelIcons.Apply(slotIcons[index], PixelIcons.Item(item.Id));
                if (me.InventoryCounts[index] > 1)
                {
                    slotCounts[index].text = me.InventoryCounts[index].ToString();
                }
                else
                {
                    slotCounts[index].text = string.Empty;
                }
                sellButtons[index].SetEnabled(me.CanShop);
            }

            RefreshDetail();
        }

        /// <summary>Phím dùng đồ của từng ô: 1, 2, 3, 5, 6, 7 (phím 4 dành cho cắm mắt).</summary>
        public static string SlotKey(int index)
        {
            string[] keys = new string[] { "1", "2", "3", "5", "6", "7" };
            return keys[index];
        }

        /// <summary>Nội dung hộp mô tả của một món (dùng cho ô đồ trên HUD): tên, giá, chỉ số, hiệu ứng riêng và công thức ghép.</summary>
        public static TooltipContent Tooltip(ItemDefinition item)
        {
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Item(item.Id);
            content.Title = item.Name;
            content.Cost = item.Cost + " vàng";
            content.Body = DescribeItem(item);
            return content;
        }

        // ----- Dựng giao diện -----

        private void BuildSection(ScrollView list, ItemCategory category)
        {
            Label heading = UiFactory.Label(CategoryName(category), "shop-section-title");
            list.Add(heading);
            VisualElement wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.flexWrap = Wrap.Wrap;
            foreach (ItemDefinition item in ItemCatalog.All)
            {
                if (item.Category == category)
                {
                    wrap.Add(BuildCard(item));
                }
            }
            list.Add(wrap);
            sectionHeaders[category] = heading;
            sectionWraps[category] = wrap;
        }

        public void ApplyFilter(string filter)
        {
            activeFilter = filter;
            foreach (KeyValuePair<string, Button> pair in filterButtons)
            {
                pair.Value.EnableInClassList("primary", pair.Key == filter);
            }
            recommendedSection.style.display = (filter == "all" && string.IsNullOrEmpty(searchQuery)) ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (ItemCategory category in SectionOrder)
            {
                int visibleInSection = 0;
                foreach (ItemDefinition item in ItemCatalog.All)
                {
                    if (item.Category != category)
                    {
                        continue;
                    }
                    bool match = MatchesFilter(item, filter) && MatchesSearch(item, searchQuery);
                    VisualElement card;
                    if (cards.TryGetValue(item.Id, out card))
                    {
                        card.style.display = match ? DisplayStyle.Flex : DisplayStyle.None;
                    }
                    if (match)
                    {
                        visibleInSection++;
                    }
                }
                DisplayStyle secDisp = visibleInSection > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (sectionHeaders.ContainsKey(category)) sectionHeaders[category].style.display = secDisp;
                if (sectionWraps.ContainsKey(category)) sectionWraps[category].style.display = secDisp;
            }
        }

        private static bool MatchesSearch(ItemDefinition item, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            return item.Name.ToLowerInvariant().Contains(query)
                || item.Description.ToLowerInvariant().Contains(query);
        }

        private static bool MatchesFilter(ItemDefinition item, string filter)
        {
            if (string.IsNullOrEmpty(filter) || filter == "all") return true;
            if (filter == "ad") return item.AttackDamage > 0f || item.BaseAdPercentBonus > 0f;
            if (filter == "crit") return item.CritChance > 0f || item.CritDamageBonus > 0f;
            if (filter == "lethality") return item.Lethality > 0f || item.ArmorPenetrationPercent > 0f || item.ArmorShredPerStack > 0f;
            if (filter == "as") return item.AttackSpeedRatio > 0f;
            if (filter == "def") return item.Health > 0f || item.Armor > 0f || item.MagicResist > 0f || item.LifelineShieldBase > 0f || item.LifelineShieldBonusHpRatio > 0f;
            if (filter == "boots") return item.IsBoots;
            if (filter == "consumable") return item.IsConsumable;
            return true;
        }

        private VisualElement BuildCard(ItemDefinition item)
        {
            VisualElement card = new VisualElement();
            card.AddToClassList("shop-card");
            if (item.Category == ItemCategory.Legendary) card.AddToClassList("shop-card--legendary");
            else if (item.Category == ItemCategory.Epic) card.AddToClassList("shop-card--epic");
            else if (item.Category == ItemCategory.Consumable) card.AddToClassList("shop-card--consumable");

            VisualElement icon = PixelIcons.Box(PixelIcons.Item(item.Id), 32f);
            card.Add(icon);
            Label name = UiFactory.Label(item.Name, "shop-card-name");
            name.pickingMode = PickingMode.Ignore;
            card.Add(name);
            Label price = UiFactory.Label(item.Cost.ToString(), "shop-card-price");
            price.pickingMode = PickingMode.Ignore;
            card.Add(price);
            priceLabels[item.Id] = price;

            byte itemId = item.Id;
            card.RegisterCallback<ClickEvent>(evt =>
            {
                SelectItem(itemId);
                if (evt.clickCount >= 2)
                {
                    RaiseBuy(itemId);
                }
            });
            cards[item.Id] = card;
            return card;
        }

        private VisualElement BuildSlot(int index)
        {
            VisualElement column = new VisualElement();
            column.style.alignItems = Align.Center;
            column.style.marginRight = 8;

            VisualElement slot = new VisualElement();
            slot.AddToClassList("hud-tile");
            slot.style.width = 32;
            slot.style.height = 32;
            VisualElement icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.position = Position.Absolute;
            icon.style.left = 0;
            icon.style.right = 0;
            icon.style.top = 0;
            icon.style.bottom = 0;
            slot.Add(icon);
            slotIcons[index] = icon;
            Label count = UiFactory.Label(string.Empty, "hud-key");
            count.pickingMode = PickingMode.Ignore;
            slotCounts[index] = count;
            slot.Add(count);
            column.Add(slot);

            int captured = index;
            Button sell = UiFactory.Button("Bán", () => RaiseSell(captured));
            sell.AddToClassList("hud-shop-button");
            sell.style.marginTop = 2;
            sellButtons[index] = sell;
            column.Add(sell);
            return column;
        }

        // ----- Chọn món và chi tiết -----

        private void SelectItem(byte itemId)
        {
            VisualElement previous;
            if (cards.TryGetValue(selectedItemId, out previous))
            {
                previous.RemoveFromClassList("shop-card--selected");
            }
            selectedItemId = itemId;
            VisualElement current;
            if (cards.TryGetValue(selectedItemId, out current))
            {
                current.AddToClassList("shop-card--selected");
            }
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            ItemDefinition item = ItemCatalog.Find(selectedItemId);
            if (item == null)
            {
                return;
            }
            PixelIcons.Apply(detailIcon, PixelIcons.Item(item.Id));
            detailName.text = item.Name;
            detailStats.text = string.Join("\n", StatLines(item));
            detailBody.text = item.Description;
            if (item.Description.Length == 0)
            {
                detailBody.style.display = DisplayStyle.None;
            }
            else
            {
                detailBody.style.display = DisplayStyle.Flex;
            }

            FillItemRow(recipeRow, item.Components);
            if (item.Components.Length > 0)
            {
                recipeBlock.style.display = DisplayStyle.Flex;
                recipeNote.text = "Công thức " + item.RecipeCost + " vàng";
            }
            else
            {
                recipeBlock.style.display = DisplayStyle.None;
            }

            List<byte> parents = new List<byte>();
            foreach (ItemDefinition other in ItemCatalog.All)
            {
                foreach (byte componentId in other.Components)
                {
                    if (componentId == item.Id && !parents.Contains(other.Id))
                    {
                        parents.Add(other.Id);
                    }
                }
            }
            FillItemRow(buildsIntoRow, parents.ToArray());
            if (parents.Count > 0)
            {
                buildsIntoBlock.style.display = DisplayStyle.Flex;
            }
            else
            {
                buildsIntoBlock.style.display = DisplayStyle.None;
            }

            if (lastMe == null)
            {
                detailCost.text = item.Cost + " vàng";
                buyButton.text = "MUA";
                buyButton.SetEnabled(false);
                detailNote.text = string.Empty;
                return;
            }
            PurchasePlan plan = ItemCatalog.PlanPurchase(lastMe.Inventory, counts, item);
            detailCost.text = PriceText(item, plan);
            string reason = BlockReason(item, lastMe, plan);
            detailNote.text = reason;
            buyButton.text = "MUA · " + plan.Cost;
            buyButton.SetEnabled(reason.Length == 0);
        }

        /// <summary>Một hàng biểu tượng nhỏ kèm tên cho danh sách linh kiện hoặc món ghép được; bấm vào để chuyển sang món đó.</summary>
        private void FillItemRow(VisualElement row, byte[] itemIds)
        {
            row.Clear();
            foreach (byte id in itemIds)
            {
                ItemDefinition item = ItemCatalog.Find(id);
                if (item == null)
                {
                    continue;
                }
                VisualElement entry = new VisualElement();
                entry.style.alignItems = Align.Center;
                entry.style.width = 56;
                entry.style.marginRight = 4;
                entry.style.marginBottom = 4;
                VisualElement box = PixelIcons.Box(PixelIcons.Item(id), 32f);
                bool owned = HasItemInInventory(id);
                if (owned)
                {
                    box.style.borderTopWidth = 2;
                    box.style.borderBottomWidth = 2;
                    box.style.borderLeftWidth = 2;
                    box.style.borderRightWidth = 2;
                    box.style.borderTopColor = new Color(0.24f, 0.88f, 0.44f);
                    box.style.borderBottomColor = new Color(0.24f, 0.88f, 0.44f);
                    box.style.borderLeftColor = new Color(0.24f, 0.88f, 0.44f);
                    box.style.borderRightColor = new Color(0.24f, 0.88f, 0.44f);
                }
                entry.Add(box);
                Label name = UiFactory.Label(owned ? "✓ " + item.Name : item.Name, "shop-card-name");
                if (owned) name.style.color = new Color(0.45f, 0.95f, 0.58f);
                name.pickingMode = PickingMode.Ignore;
                name.style.height = StyleKeyword.Auto;
                entry.Add(name);
                byte captured = id;
                entry.RegisterCallback<ClickEvent>(evt => SelectItem(captured));
                row.Add(entry);
            }
        }

        private bool HasItemInInventory(byte itemId)
        {
            if (lastMe == null) return false;
            for (int i = 0; i < ItemCatalog.InventorySlots; i++)
            {
                if (lastMe.Inventory[i] == itemId) return true;
            }
            return false;
        }

        // ----- Giá, điều kiện mua -----

        /// <summary>
        /// Giá hiện trên mỗi thẻ là giá thật sau khi trừ linh kiện đang có trong túi, đúng như server sẽ tính.
        /// </summary>
        private void RefreshCard(ItemDefinition item, ChampionStatsSnapshot me)
        {
            PurchasePlan plan = ItemCatalog.PlanPurchase(me.Inventory, counts, item);
            priceLabels[item.Id].text = plan.Cost.ToString();
            bool blocked = BlockReason(item, me, plan).Length > 0;
            cards[item.Id].EnableInClassList("shop-card--blocked", blocked);
        }

        private static string PriceText(ItemDefinition item, PurchasePlan plan)
        {
            string text = plan.Cost + " vàng";
            if (plan.Cost < item.Cost)
            {
                text = text + " (giá gốc " + item.Cost + ")";
            }
            return text;
        }

        /// <summary>Lý do chưa mua được món này; chuỗi rỗng là mua được.</summary>
        private string BlockReason(ItemDefinition item, ChampionStatsSnapshot me, PurchasePlan plan)
        {
            if (!me.CanShop)
            {
                return "Về bệ đá hoặc chờ hồi sinh để mua bán.";
            }
            if (me.Gold < plan.Cost)
            {
                return "Chưa đủ vàng, còn thiếu " + (plan.Cost - me.Gold) + ".";
            }
            if (!ItemCatalog.BootsRuleAllows(me.Inventory, item, plan))
            {
                return "Chỉ được mang một đôi giày.";
            }
            if (!HasRoom(me, item, plan))
            {
                return "Túi đồ đã đầy.";
            }
            return string.Empty;
        }

        /// <summary>
        /// Còn chỗ để nhận món: ghép đồ trả lại ô của linh kiện; bình máu xếp chồng vào ô đang có nếu chưa đầy.
        /// </summary>
        private bool HasRoom(ChampionStatsSnapshot me, ItemDefinition item, PurchasePlan plan)
        {
            if (plan.ConsumedSlots.Count > 0)
            {
                return true;
            }
            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                if (me.Inventory[index] == 0)
                {
                    return true;
                }
                if (item.IsConsumable && me.Inventory[index] == item.Id && me.InventoryCounts[index] < item.MaxStack)
                {
                    return true;
                }
            }
            return false;
        }

        private static string CategoryName(ItemCategory category)
        {
            if (category == ItemCategory.Starter)
            {
                return "KHỞI ĐẦU";
            }
            if (category == ItemCategory.Basic)
            {
                return "LINH KIỆN";
            }
            if (category == ItemCategory.Epic)
            {
                return "TRUNG CẤP";
            }
            if (category == ItemCategory.Boots)
            {
                return "GIÀY";
            }
            if (category == ItemCategory.Legendary)
            {
                return "HOÀN CHỈNH";
            }
            return "TIÊU HAO";
        }

        // ----- Mô tả món -----

        /// <summary>
        /// Chỉ số, hiệu ứng riêng và công thức ghép của một món, mỗi ý một dòng. Không đổi theo túi đồ nên dựng khi cần.
        /// </summary>
        private static string DescribeItem(ItemDefinition item)
        {
            List<string> lines = new List<string>(StatLines(item));
            if (item.Description.Length > 0)
            {
                lines.Add(item.Description);
            }
            if (item.Components.Length > 0)
            {
                List<string> names = new List<string>();
                foreach (byte componentId in item.Components)
                {
                    ItemDefinition component = ItemCatalog.Find(componentId);
                    names.Add(component.Name);
                }
                lines.Add("Ghép từ: " + string.Join(" + ", names) + " (công thức " + item.RecipeCost + " vàng)");
            }
            return string.Join("\n", lines);
        }

        private static List<string> StatLines(ItemDefinition item)
        {
            List<string> parts = new List<string>();
            if (item.Id == ItemCatalog.HealthPotionId)
            {
                parts.Add("Hồi " + ItemCatalog.PotionHeal + " máu trong " + ItemCatalog.PotionDuration + " giây");
            }
            else if (item.Id == ItemCatalog.RefillablePotionId)
            {
                parts.Add("2 bình · Hồi " + ItemCatalog.RefillablePotionHeal + " máu / " + ItemCatalog.RefillablePotionDuration + " giây (tự nạp tại bệ đá)");
            }
            else if (item.Id == ItemCatalog.ControlWardId)
            {
                parts.Add("4 máu · Soi tàng hình & phát hiện mắt địch (tầm 900)");
            }
            if (item.AttackDamage > 0f)
            {
                parts.Add("+" + item.AttackDamage + " Sức mạnh công kích");
            }
            if (item.BaseAdPercentBonus > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.BaseAdPercentBonus * 100f) + "% AD cơ bản");
            }
            if (item.CritChance > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.CritChance * 100f) + "% Tỉ lệ chí mạng");
            }
            if (item.CritDamageBonus > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.CritDamageBonus * 100f) + "% Sát thương chí mạng");
            }
            if (item.Lethality > 0f)
            {
                parts.Add("+" + item.Lethality + " Sát lực");
            }
            if (item.ArmorPenetrationPercent > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.ArmorPenetrationPercent * 100f) + "% Xuyên giáp");
            }
            if (item.Health > 0f)
            {
                parts.Add("+" + item.Health + " Máu");
            }
            if (item.Armor > 0f)
            {
                parts.Add("+" + item.Armor + " Giáp");
            }
            if (item.MagicResist > 0f)
            {
                parts.Add("+" + item.MagicResist + " Kháng phép");
            }
            if (item.AttackSpeedRatio > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.AttackSpeedRatio * 100f) + "% Tốc độ đánh");
            }
            if (item.MoveSpeed > 0f)
            {
                parts.Add("+" + item.MoveSpeed + " Tốc độ di chuyển");
            }
            if (item.MoveSpeedPercent > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.MoveSpeedPercent * 100f) + "% Tốc độ di chuyển");
            }
            if (item.AbilityHaste > 0f)
            {
                parts.Add("+" + item.AbilityHaste + " Điểm hồi kỹ năng");
            }
            if (item.Lifesteal > 0f)
            {
                parts.Add("+" + Mathf.RoundToInt(item.Lifesteal * 100f) + "% Hút máu");
            }
            if (item.Omnivamp > 0f)
            {
                parts.Add("+" + (item.Omnivamp * 100f).ToString("0.#") + "% Hút máu toàn phần");
            }
            return parts;
        }

        // ----- Sự kiện -----

        private void RaiseBuySelected()
        {
            RaiseBuy(selectedItemId);
        }

        private void RaiseBuy(byte itemId)
        {
            if (BuyRequested != null)
            {
                BuyRequested(itemId);
            }
        }

        private void RaiseSell(int slot)
        {
            if (SellRequested != null)
            {
                SellRequested(slot);
            }
        }

        private void RaiseUndo()
        {
            if (UndoRequested != null)
            {
                UndoRequested();
            }
        }
    }
}
