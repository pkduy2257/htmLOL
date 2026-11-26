using System.Collections.Generic;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Bảng điểm tổng quan hiện khi giữ phím Tab, bố cục theo bảng điểm của client gốc: thanh đồng hồ trận ở trên, cửa sổ viền vàng có hai cột
    /// (phe xanh trái, phe đỏ phải), mỗi cột mở đầu bằng số trụ đã hạ và số lần hạ gục của cả phe. Mỗi tướng một hàng gồm: hai phép bổ trợ
    /// xếp dọc, ngọc chủ đạo và hệ phụ xếp dọc, chân dung có huy hiệu cấp, số lính, hạ gục/chết/hỗ trợ (hỗ trợ luôn 0 vì trận 1v1), sáu ô đồ
    /// cùng ô mắt, và vàng. Ngọc của cả hai bên lấy từ tin vào trận (<see cref="MatchLoadout"/>).
    /// </summary>
    public sealed class Scoreboard
    {
        private static readonly Color BlueColor = new Color(0.4f, 0.7f, 1f);
        private static readonly Color RedColor = new Color(1f, 0.45f, 0.4f);

        private readonly VisualElement blueColumn;
        private readonly VisualElement redColumn;
        private readonly Label clock;
        private readonly Dictionary<int, MatchLoadout> loadouts = new Dictionary<int, MatchLoadout>();

        public Scoreboard()
        {
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.top = 44;
            Root.style.left = 70;
            Root.style.right = 70;
            Root.style.display = DisplayStyle.None;
            Root.pickingMode = PickingMode.Ignore;

            // Thanh đồng hồ ở giữa phía trên cửa sổ, như thanh thời gian trên đầu bảng điểm gốc.
            VisualElement timeBar = new VisualElement();
            timeBar.AddToClassList("hud-frame");
            timeBar.style.alignSelf = Align.Center;
            timeBar.style.paddingTop = 2;
            timeBar.style.paddingBottom = 2;
            timeBar.style.paddingLeft = 22;
            timeBar.style.paddingRight = 22;
            timeBar.pickingMode = PickingMode.Ignore;
            clock = UiFactory.Label("00:00", "shop-title");
            clock.pickingMode = PickingMode.Ignore;
            timeBar.Add(clock);
            Root.Add(timeBar);

            VisualElement window = new VisualElement();
            window.AddToClassList("hud-frame");
            window.style.marginTop = 4;
            window.style.paddingLeft = 12;
            window.style.paddingRight = 12;
            window.style.paddingTop = 8;
            window.style.paddingBottom = 10;
            window.pickingMode = PickingMode.Ignore;

            Label title = UiFactory.Label("BẢNG ĐIỂM", "shop-title");
            title.pickingMode = PickingMode.Ignore;
            window.Add(title);

            VisualElement columns = new VisualElement();
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.marginTop = 6;
            columns.pickingMode = PickingMode.Ignore;
            blueColumn = BuildColumn();
            redColumn = BuildColumn();
            redColumn.style.marginRight = 0;
            columns.Add(blueColumn);
            columns.Add(redColumn);
            window.Add(columns);
            Root.Add(window);
        }

        public VisualElement Root { get; }

        /// <summary>Ghi nhớ ngọc của mọi tướng (từ tin vào trận); gọi khi trận bắt đầu.</summary>
        public void SetLoadouts(List<MatchLoadout> entries)
        {
            loadouts.Clear();
            foreach (MatchLoadout entry in entries)
            {
                loadouts[entry.UnitId] = entry;
            }
        }

        public void SetVisible(bool visible)
        {
            if (visible)
            {
                Root.style.display = DisplayStyle.Flex;
            }
            else
            {
                Root.style.display = DisplayStyle.None;
            }
        }

        public void Show(MatchSnapshotMessage snapshot)
        {
            int minutes = (int)(snapshot.ElapsedSeconds / 60f);
            int seconds = (int)snapshot.ElapsedSeconds % 60;
            clock.text = minutes.ToString("00") + ":" + seconds.ToString("00");

            blueColumn.Clear();
            redColumn.Clear();

            Dictionary<int, UnitSnapshot> unitsById = new Dictionary<int, UnitSnapshot>();
            int blueTowers = 0;
            int redTowers = 0;
            foreach (UnitSnapshot unit in snapshot.Units)
            {
                unitsById[unit.Id] = unit;
                if (unit.Kind == (byte)UnitKind.Tower)
                {
                    if (unit.Team == (byte)Team.Red)
                    {
                        redTowers++;
                    }
                    else
                    {
                        blueTowers++;
                    }
                }
            }

            int blueKills = 0;
            int redKills = 0;
            List<ChampionStatsSnapshot> blueRows = new List<ChampionStatsSnapshot>();
            List<ChampionStatsSnapshot> redRows = new List<ChampionStatsSnapshot>();
            foreach (ChampionStatsSnapshot champion in snapshot.Champions)
            {
                UnitSnapshot unit;
                if (!unitsById.TryGetValue(champion.UnitId, out unit))
                {
                    continue;
                }
                if (unit.Team == (byte)Team.Red)
                {
                    redKills += champion.Kills;
                    redRows.Add(champion);
                }
                else
                {
                    blueKills += champion.Kills;
                    blueRows.Add(champion);
                }
            }

            // Số trụ đã hạ của một phe là số trụ đối phương không còn trong gói trạng thái (mỗi phe có một trụ).
            blueColumn.Add(BuildHeader("PHE XANH", BlueColor, 1 - redTowers, blueKills));
            redColumn.Add(BuildHeader("PHE ĐỎ", RedColor, 1 - blueTowers, redKills));
            foreach (ChampionStatsSnapshot champion in blueRows)
            {
                blueColumn.Add(BuildRow(unitsById[champion.UnitId], champion));
            }
            foreach (ChampionStatsSnapshot champion in redRows)
            {
                redColumn.Add(BuildRow(unitsById[champion.UnitId], champion));
            }
        }

        /// <summary>UI Toolkit không có thuộc tính margin gộp: bỏ lề bốn phía của một nhãn.</summary>
        private static void NoMargin(VisualElement element)
        {
            element.style.marginLeft = 0;
            element.style.marginRight = 0;
            element.style.marginTop = 0;
            element.style.marginBottom = 0;
        }

        private static VisualElement BuildColumn()
        {
            VisualElement column = new VisualElement();
            column.style.flexGrow = 1;
            column.style.flexBasis = 0;
            column.style.marginRight = 12;
            column.pickingMode = PickingMode.Ignore;
            return column;
        }

        /// <summary>Đầu cột: tên phe, số trụ đã hạ (biểu tượng trụ) và số hạ gục (biểu tượng kiếm) của cả phe.</summary>
        private static VisualElement BuildHeader(string text, Color color, int towers, int kills)
        {
            VisualElement header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 3;
            header.pickingMode = PickingMode.Ignore;

            Label name = UiFactory.Label(text, "shop-section-title");
            name.style.color = color;
            NoMargin(name);
            name.style.flexGrow = 1;
            name.pickingMode = PickingMode.Ignore;
            header.Add(name);

            header.Add(BuildCounter(PixelIcons.Tower(), Mathf.Max(0, towers).ToString()));
            header.Add(BuildCounter(PixelIcons.Sword(), kills.ToString()));
            return header;
        }

        private static VisualElement BuildCounter(Texture2D icon, string value)
        {
            VisualElement counter = new VisualElement();
            counter.style.flexDirection = FlexDirection.Row;
            counter.style.alignItems = Align.Center;
            counter.style.marginLeft = 14;
            counter.pickingMode = PickingMode.Ignore;
            counter.Add(PixelIcons.Box(icon, 16f));
            Label label = UiFactory.Label(value, "hud-gold-text");
            label.style.color = new Color(0.94f, 0.9f, 0.78f);
            label.pickingMode = PickingMode.Ignore;
            counter.Add(label);
            return counter;
        }

        /// <summary>Một hàng người chơi: phép, ngọc, chân dung và cấp, lính, hạ gục/chết/hỗ trợ, đồ, vàng.</summary>
        private VisualElement BuildRow(UnitSnapshot unit, ChampionStatsSnapshot champion)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingTop = 4;
            row.style.paddingBottom = 4;
            row.style.paddingLeft = 6;
            row.style.paddingRight = 6;
            row.style.marginBottom = 4;
            row.style.backgroundColor = new Color(0.04f, 0.07f, 0.1f, 1f);
            row.pickingMode = PickingMode.Ignore;

            // Hai phép bổ trợ xếp dọc (ô D trên, ô F dưới) theo phép người chơi đã chọn, mỗi biểu tượng 20 điểm ảnh.
            VisualElement spells = new VisualElement();
            spells.style.marginRight = 4;
            spells.pickingMode = PickingMode.Ignore;
            SummonerSpell spellD = SummonerSpell.Flash;
            SummonerSpell spellF = SummonerSpell.Ignite;
            if (champion != null && SummonerKit.IsValidPair((SummonerSpell)champion.SpellD, (SummonerSpell)champion.SpellF))
            {
                spellD = (SummonerSpell)champion.SpellD;
                spellF = (SummonerSpell)champion.SpellF;
            }
            spells.Add(PixelIcons.Box(PixelIcons.Summoner(spellD), 20f));
            spells.Add(PixelIcons.Box(PixelIcons.Summoner(spellF), 20f));
            row.Add(spells);

            // Ngọc chủ đạo trên, hệ phụ dưới; chưa lưu trang ngọc thì hai ô trống.
            VisualElement runes = new VisualElement();
            runes.style.marginRight = 6;
            runes.pickingMode = PickingMode.Ignore;
            MatchLoadout loadout;
            Texture2D keystone = null;
            Texture2D secondary = null;
            Color secondaryColor = Color.white;
            if (loadouts.TryGetValue(unit.Id, out loadout) && loadout.Keystone != 0)
            {
                keystone = PixelIcons.Rune(loadout.Keystone);
                secondary = PixelIcons.Tree(loadout.SecondaryTree);
                secondaryColor = RunePanel.TreeColor(loadout.SecondaryTree);
            }
            runes.Add(PixelIcons.Box(keystone, 20f));
            VisualElement secondaryBox = PixelIcons.Box(secondary, 20f);
            secondaryBox.style.unityBackgroundImageTintColor = secondaryColor;
            runes.Add(secondaryBox);
            row.Add(runes);

            VisualElement portraitHolder = new VisualElement();
            portraitHolder.style.marginRight = 8;
            portraitHolder.pickingMode = PickingMode.Ignore;
            portraitHolder.Add(PixelIcons.Box(PixelIcons.Portrait((ChampionId)unit.Variant), 48f));
            Label level = UiFactory.Label(champion.Level.ToString(), "hud-level-badge");
            level.style.bottom = 0;
            level.style.left = -2;
            level.style.height = 16;
            level.style.minWidth = 18;
            level.style.fontSize = 11;
            level.pickingMode = PickingMode.Ignore;
            portraitHolder.Add(level);
            row.Add(portraitHolder);

            // Tên người chơi, rồi số lính (vàng) và hạ gục/chết/hỗ trợ (trắng) thành hai cột số như bảng điểm gốc.
            Label name = UiFactory.Label(unit.OwnerName, "hud-tooltip-title");
            name.enableRichText = false;
            name.style.width = 112;
            name.style.flexShrink = 0;
            name.style.whiteSpace = WhiteSpace.Normal;
            name.pickingMode = PickingMode.Ignore;
            row.Add(name);

            Label creep = UiFactory.Label(champion.CreepScore.ToString(), "hud-gold-text");
            NoMargin(creep);
            creep.style.minWidth = 44;
            creep.style.fontSize = 18;
            creep.pickingMode = PickingMode.Ignore;
            row.Add(creep);

            Label score = UiFactory.Label(champion.Kills + "/" + champion.Deaths + "/0", "hud-gold-text");
            NoMargin(score);
            score.style.minWidth = 70;
            score.style.fontSize = 18;
            score.style.color = new Color(0.94f, 0.9f, 0.78f);
            score.pickingMode = PickingMode.Ignore;
            row.Add(score);

            VisualElement items = new VisualElement();
            items.style.flexDirection = FlexDirection.Row;
            items.style.flexGrow = 1;
            items.pickingMode = PickingMode.Ignore;
            for (int index = 0; index < ItemCatalog.InventorySlots; index++)
            {
                VisualElement slot = new VisualElement();
                slot.AddToClassList("hud-tile");
                slot.style.width = 32;
                slot.style.height = 32;
                slot.style.marginRight = 2;
                slot.pickingMode = PickingMode.Ignore;
                ItemDefinition item = ItemCatalog.Find(champion.Inventory[index]);
                if (item != null)
                {
                    VisualElement icon = PixelIcons.Box(PixelIcons.Item(item.Id), 32f);
                    slot.Add(icon);
                }
                items.Add(slot);
            }
            row.Add(items);

            VisualElement coin = PixelIcons.Box(PixelIcons.Coin(), 16f);
            row.Add(coin);
            Label gold = UiFactory.Label(champion.Gold.ToString(), "hud-gold-text");
            gold.style.minWidth = 44;
            gold.pickingMode = PickingMode.Ignore;
            row.Add(gold);
            return row;
        }
    }
}
