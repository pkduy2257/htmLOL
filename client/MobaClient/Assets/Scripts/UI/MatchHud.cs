using System;
using System.Collections.Generic;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Giao diện trong trận phủ lên cảnh 3D: thanh máu nổi trên đầu mỗi tướng, khung điều khiển ở đáy (chân dung, chiêu, đồ), dải điểm góc trên
    /// phải (hạ gục/chết, lính, đồng hồ), bản đồ nhỏ, cửa hàng, bảng điểm và hộp mô tả. Lớp nền trong suốt và không bắt chuột; các khung và nút
    /// có bắt chuột nên cú click chuột phải lên chúng không thành lệnh đi trên bản đồ, như HUD của game gốc.
    /// </summary>
    public sealed class MatchHud
    {
        /// <summary>Các phần của một thanh máu nổi: khung, phần máu, đuôi sát thương, lá chắn, vạch chia, thanh tài nguyên, thanh CC, bảng DPS hình nộm.</summary>
        private sealed class HealthBarParts
        {
            public VisualElement Root;
            public VisualElement Fill;
            public VisualElement TrailFill;
            public VisualElement ShieldFill;
            public VisualElement TickLayer;
            public VisualElement EnergyFill;
            public VisualElement CcContainer;
            public VisualElement CcProgressFill;
            public Label CcLabel;
            public VisualElement LevelBox;
            public VisualElement TurretShieldIcon;
            public VisualElement DummyStatsBox;
            public Label DummyDpsLabel;
            public Label DummyTotalLabel;
            public Label DummyLastLabel;
            public Label LevelLabel;
            public float Width;
            public float Height;
            public int TickedMaxHealth;
            public int LastLevel;
            public float LevelFlashUntil;
            public float CcStartedAt;
            public bool WasCcActive;
            public float DisplayedTrailRatio = 1f;
            public float LastHpRatio = 1f;
            public float TrailHoldUntil;
            public bool IsSelfLayer;
            // Dirty-check caches to eliminate redundant UI Toolkit layout/style writes every frame
            public bool LastVisible = true;
            public int LastLeftPx = int.MinValue;
            public int LastTopPx = int.MinValue;
            public int LastHpPermille = -1;
            public int LastTrailPermille = -1;
            public int LastShieldPermille = -1;
            public int LastEnergyPermille = -1;
            public int LastDummyDpsInt = int.MinValue;
            public int LastDummyTotalInt = int.MinValue;
            public int LastDummyLastInt = int.MinValue;
            public bool LastTurretPlatesVisible = true;
            public bool LastTurretShieldVisible = true;
        }

        /// <summary>100 HP per fine tick, bold tick every 1000 HP matching official League champion health bars.</summary>
        private const float HealthPerTick = 100f;

        private readonly Dictionary<int, HealthBarParts> healthBars = new Dictionary<int, HealthBarParts>();
        private readonly VisualElement barLayer;
        private readonly VisualElement barLayerMinions;
        private readonly VisualElement barLayerStructures;
        private readonly VisualElement barLayerChampions;
        private readonly VisualElement barLayerSelf;
        private readonly Label teamBlueScoreLabel;
        private readonly Label teamRedScoreLabel;
        private readonly Label killsLabel;
        private readonly Label creepLabel;
        private readonly Label clockLabel;
        private readonly Label perfLabel;
        private string playerSummonerName = "Anh Hùng";
        private readonly Label statusLine;
        private readonly Label banner;
        private readonly Label modeLabel;
        private readonly Button leaveButton;
        private readonly VisualElement practicePanel;
        private readonly VisualElement practiceBody;
        private readonly Button practiceCollapseBtn;
        private readonly Button zeroCooldownButton;
        private readonly Button autoRefreshButton;
        private readonly Button minionsPausedButton;
        private readonly VisualElement[] practiceTabPages = new VisualElement[3];
        private readonly Button[] practiceTabBtns = new Button[3];
        private int activePracticeTab;
        private bool zeroCooldownActive;
        private bool autoRefreshActive;
        private bool minionsPausedActive;
        private bool practiceCollapsed;

        // Target Frame (top-left compact 210x68 LoL target inspector with Riot stat icons)
        private readonly VisualElement targetFrame;
        private readonly VisualElement targetIcon;
        private readonly Label targetName;
        private readonly VisualElement targetHpFill;
        private readonly Label targetHpText;
        private readonly Label targetAdVal;
        private readonly Label targetApVal;
        private readonly Label targetArVal;
        private readonly Label targetMrVal;
        private readonly Label targetAsVal;
        private readonly Label targetMsVal;
        private int lastTargetUnitId = -1;
        private int lastTargetHpCeil = -1;
        private int lastTargetMaxHpCeil = -1;

        // Top-Center Event Announcement Banner (Hextech ribbon with circular actor portrait)
        private readonly VisualElement eventBanner;
        private readonly VisualElement eventBannerPortrait;
        private readonly Label eventBannerText;
        private float eventBannerUntil;

        // Colorblind mode flag (OFF: #2ECC40 self green, ON: #E6C229 high-contrast gold)
        public bool ColorblindMode { get; set; }

        // Kill Feed (top-right sliding banners)
        private sealed class KillFeedEntry
        {
            public VisualElement Element;
            public float ExpiresAt;
        }
        private readonly VisualElement killFeedContainer;
        private readonly List<KillFeedEntry> killFeedEntries = new List<KillFeedEntry>();

        public MatchHud()
        {
            Root = new VisualElement();
            Root.style.flexGrow = 1;
            Root.pickingMode = PickingMode.Ignore;

            barLayer = new VisualElement();
            barLayer.style.position = Position.Absolute;
            barLayer.style.left = 0;
            barLayer.style.top = 0;
            barLayer.style.right = 0;
            barLayer.style.bottom = 0;
            barLayer.pickingMode = PickingMode.Ignore;

            // Strict Z-Order sub-layers: Minions < Structures/Dummies < Enemy/Ally Champions < Self Champion
            barLayerMinions = MakeOverlayLayer();
            barLayerStructures = MakeOverlayLayer();
            barLayerChampions = MakeOverlayLayer();
            barLayerSelf = MakeOverlayLayer();
            barLayer.Add(barLayerMinions);
            barLayer.Add(barLayerStructures);
            barLayer.Add(barLayerChampions);
            barLayer.Add(barLayerSelf);
            Root.Add(barLayer);

            banner = UiFactory.Label(string.Empty, "countdown");
            banner.style.position = Position.Absolute;
            banner.style.top = 56;
            banner.style.left = 0;
            banner.style.right = 0;
            banner.pickingMode = PickingMode.Ignore;
            Root.Add(banner);

            // Nhãn chế độ F8 nằm yên, để biết đang xem Riot 3D hay 2.5D pixel-art; rỗng thì ẩn.
            modeLabel = UiFactory.Label(string.Empty, "countdown");
            modeLabel.style.position = Position.Absolute;
            modeLabel.style.top = 8;
            modeLabel.style.left = 0;
            modeLabel.style.right = 0;
            modeLabel.style.fontSize = 13;
            modeLabel.pickingMode = PickingMode.Ignore;
            Root.Add(modeLabel);

            // Top-Center Event Announcement Ribbon (Turret Plate Destroyed, Tower Destroyed, Champion Takedowns)
            eventBanner = new VisualElement();
            eventBanner.AddToClassList("hud-event-banner");
            eventBanner.style.display = DisplayStyle.None;
            eventBanner.pickingMode = PickingMode.Ignore;
            VisualElement eventPortraitWrap = new VisualElement();
            eventPortraitWrap.AddToClassList("hud-event-portrait");
            eventPortraitWrap.pickingMode = PickingMode.Ignore;
            eventBannerPortrait = PixelIcons.Box(null, 28f);
            eventPortraitWrap.Add(eventBannerPortrait);
            eventBanner.Add(eventPortraitWrap);
            eventBannerText = UiFactory.Label(string.Empty, "hud-event-text");
            eventBannerText.pickingMode = PickingMode.Ignore;
            eventBanner.Add(eventBannerText);
            Root.Add(eventBanner);

            // Dòng trạng thái ngay trên khung điều khiển: hồi sinh, về nhà.
            statusLine = UiFactory.Label(string.Empty, "hud-status-line");
            statusLine.pickingMode = PickingMode.Ignore;
            Root.Add(statusLine);

            // Góc trên phải chuẩn 1:1 ảnh LMHT: [Blue vs Red]  [KDA icon 0/0/0]  [CS icon 0]  [Clock icon 00:00]
            // Dòng dưới: FPS: XX   XX ms
            VisualElement topRightWrap = new VisualElement();
            topRightWrap.style.position = Position.Absolute;
            topRightWrap.style.top = 2;
            topRightWrap.style.right = 4;
            topRightWrap.style.flexDirection = FlexDirection.Column;
            topRightWrap.style.alignItems = Align.FlexEnd;
            topRightWrap.pickingMode = PickingMode.Ignore;

            VisualElement topRight = new VisualElement();
            topRight.style.flexDirection = FlexDirection.Row;
            topRight.style.alignItems = Align.Center;
            topRight.pickingMode = PickingMode.Ignore;

            VisualElement scoreBar = new VisualElement();
            scoreBar.AddToClassList("hud-topbar");

            teamBlueScoreLabel = UiFactory.Label("0", "hud-topbar-text");
            teamBlueScoreLabel.style.marginLeft = 0;
            teamBlueScoreLabel.style.color = new Color(0.32f, 0.72f, 0.98f);
            teamBlueScoreLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(teamBlueScoreLabel);

            Label vsLabel = UiFactory.Label(" vs ", "hud-topbar-text");
            vsLabel.style.marginLeft = 0;
            vsLabel.style.fontSize = 10;
            vsLabel.style.color = new Color(0.68f, 0.70f, 0.72f);
            vsLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(vsLabel);

            teamRedScoreLabel = UiFactory.Label("0", "hud-topbar-text");
            teamRedScoreLabel.style.marginLeft = 0;
            teamRedScoreLabel.style.marginRight = 14;
            teamRedScoreLabel.style.color = new Color(0.92f, 0.30f, 0.28f);
            teamRedScoreLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(teamRedScoreLabel);

            VisualElement kdaIcon = new VisualElement();
            kdaIcon.pickingMode = PickingMode.Ignore;
            kdaIcon.style.width = 12;
            kdaIcon.style.height = 12;
            kdaIcon.style.marginRight = 4;
            RiotHudArt.Apply(kdaIcon, "icon_kda_top", ScaleMode.ScaleToFit);
            scoreBar.Add(kdaIcon);

            killsLabel = UiFactory.Label("0/0/0", "hud-topbar-text");
            killsLabel.style.marginLeft = 0;
            killsLabel.style.marginRight = 14;
            killsLabel.style.minWidth = 34;
            killsLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(killsLabel);

            VisualElement csIcon = new VisualElement();
            csIcon.pickingMode = PickingMode.Ignore;
            csIcon.style.width = 12;
            csIcon.style.height = 12;
            csIcon.style.marginRight = 4;
            RiotHudArt.Apply(csIcon, "icon_cs_top", ScaleMode.ScaleToFit);
            scoreBar.Add(csIcon);

            creepLabel = UiFactory.Label("0", "hud-topbar-text");
            creepLabel.style.marginLeft = 0;
            creepLabel.style.marginRight = 14;
            creepLabel.style.minWidth = 20;
            creepLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(creepLabel);

            VisualElement clockIcon = new VisualElement();
            clockIcon.pickingMode = PickingMode.Ignore;
            clockIcon.style.width = 11;
            clockIcon.style.height = 11;
            clockIcon.style.marginRight = 4;
            RiotHudArt.Apply(clockIcon, "icon_clock", ScaleMode.ScaleToFit);
            scoreBar.Add(clockIcon);

            clockLabel = UiFactory.Label("00:00", "hud-topbar-text");
            clockLabel.style.marginLeft = 0;
            clockLabel.style.minWidth = 36;
            clockLabel.style.color = new Color(0.88f, 0.88f, 0.84f);
            clockLabel.pickingMode = PickingMode.Ignore;
            scoreBar.Add(clockLabel);
            topRight.Add(scoreBar);

            leaveButton = UiFactory.Button("X", RaiseLeave);
            leaveButton.AddToClassList("hud-leave-quiet");
            leaveButton.tooltip = "Rời trận";
            // Hidden in-match to match authentic League top-right scorebar (Leave/Surrender lives inside ESC Options Menu)
            leaveButton.style.display = DisplayStyle.None;
            topRight.Add(leaveButton);
            topRightWrap.Add(topRight);

            // Authentic League FPS + Ping readout tucked cleanly under the top-right clock (muted silver-gray)
            perfLabel = new Label("FPS: 60     12 ms");
            perfLabel.pickingMode = PickingMode.Ignore;
            perfLabel.style.fontSize = 10;
            perfLabel.style.color = new Color(0.70f, 0.74f, 0.78f, 0.84f);
            perfLabel.style.marginTop = 2;
            perfLabel.style.marginRight = 10;
            perfLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            perfLabel.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 0f, color = Color.black };
            topRightWrap.Add(perfLabel);
            Root.Add(topRightWrap);

            // Kill Feed trượt bên phải dưới topbar
            killFeedContainer = new VisualElement();
            killFeedContainer.style.position = Position.Absolute;
            killFeedContainer.style.top = 48;
            killFeedContainer.style.right = 10;
            killFeedContainer.style.alignItems = Align.FlexEnd;
            killFeedContainer.pickingMode = PickingMode.Ignore;
            Root.Add(killFeedContainer);

            // Target Frame (compact 210x68 top-left LoL target inspector with authentic Riot stat icons)
            targetFrame = new VisualElement();
            targetFrame.AddToClassList("hud-target-frame");
            targetFrame.style.display = DisplayStyle.None;
            targetFrame.pickingMode = PickingMode.Ignore;
            VisualElement tfIconWrap = new VisualElement();
            tfIconWrap.AddToClassList("hud-target-icon");
            tfIconWrap.pickingMode = PickingMode.Ignore;
            targetIcon = PixelIcons.Box(null, 40f);
            tfIconWrap.Add(targetIcon);
            targetFrame.Add(tfIconWrap);

            VisualElement tfInfo = new VisualElement();
            tfInfo.style.flexGrow = 1;
            tfInfo.pickingMode = PickingMode.Ignore;
            targetName = UiFactory.Label(string.Empty, "hud-target-name");
            targetName.pickingMode = PickingMode.Ignore;
            tfInfo.Add(targetName);
            VisualElement tfBar = new VisualElement();
            tfBar.AddToClassList("hud-bar");
            tfBar.style.height = 12;
            tfBar.pickingMode = PickingMode.Ignore;
            targetHpFill = new VisualElement();
            targetHpFill.AddToClassList("hud-bar-fill");
            targetHpFill.style.backgroundColor = new Color(0.84f, 0.22f, 0.20f);
            targetHpFill.pickingMode = PickingMode.Ignore;
            tfBar.Add(targetHpFill);
            targetHpText = UiFactory.Label(string.Empty, "hud-bar-text");
            targetHpText.style.fontSize = 9;
            targetHpText.pickingMode = PickingMode.Ignore;
            tfBar.Add(targetHpText);
            tfInfo.Add(tfBar);

            // Two crisp icon rows (AD / AP / AR on row 1, MR / AS / MS on row 2) using official Riot stat icons
            VisualElement tfStatsRow1 = new VisualElement();
            tfStatsRow1.AddToClassList("hud-target-stats");
            tfStatsRow1.pickingMode = PickingMode.Ignore;
            tfStatsRow1.Add(BuildTargetStatPair("stat_ad", out targetAdVal));
            tfStatsRow1.Add(BuildTargetStatPair("stat_ap", out targetApVal));
            tfStatsRow1.Add(BuildTargetStatPair("stat_ar", out targetArVal));
            tfInfo.Add(tfStatsRow1);

            VisualElement tfStatsRow2 = new VisualElement();
            tfStatsRow2.AddToClassList("hud-target-stats");
            tfStatsRow2.style.marginTop = 1;
            tfStatsRow2.pickingMode = PickingMode.Ignore;
            tfStatsRow2.Add(BuildTargetStatPair("stat_mr", out targetMrVal));
            tfStatsRow2.Add(BuildTargetStatPair("stat_as", out targetAsVal));
            tfStatsRow2.Add(BuildTargetStatPair("stat_ms", out targetMsVal));
            tfInfo.Add(tfStatsRow2);

            targetFrame.Add(tfInfo);
            Root.Add(targetFrame);

            // Practice Tool sandbox toolbar (collapsible, top-left below volume icon)
            practicePanel = new VisualElement();
            practicePanel.AddToClassList("hud-practice-panel");
            practicePanel.style.display = DisplayStyle.None;

            VisualElement practiceHeader = new VisualElement();
            practiceHeader.style.flexDirection = FlexDirection.Row;
            practiceHeader.style.alignItems = Align.Center;
            practiceHeader.style.justifyContent = Justify.SpaceBetween;
            Label practiceTitle = UiFactory.Label("PHÒNG TẬP", "hud-topbar-text");
            practiceTitle.style.marginLeft = 0;
            practiceTitle.style.fontSize = 11;
            practiceTitle.style.color = new Color(0.95f, 0.82f, 0.42f);
            practiceHeader.Add(practiceTitle);
            practiceCollapseBtn = UiFactory.Button("«", TogglePracticeCollapse);
            practiceCollapseBtn.AddToClassList("hud-collapse-btn");
            practiceCollapseBtn.focusable = false;
            practiceCollapseBtn.style.backgroundColor = new Color(0.05f, 0.10f, 0.16f, 0.96f);
            practiceCollapseBtn.style.color = new Color(0.95f, 0.82f, 0.44f);
            practiceCollapseBtn.style.borderTopWidth = 1;
            practiceCollapseBtn.style.borderBottomWidth = 1;
            practiceCollapseBtn.style.borderLeftWidth = 1;
            practiceCollapseBtn.style.borderRightWidth = 1;
            Color pGold = new Color(0.68f, 0.54f, 0.25f, 0.95f);
            practiceCollapseBtn.style.borderTopColor = pGold;
            practiceCollapseBtn.style.borderBottomColor = pGold;
            practiceCollapseBtn.style.borderLeftColor = pGold;
            practiceCollapseBtn.style.borderRightColor = pGold;
            practiceHeader.Add(practiceCollapseBtn);
            practicePanel.Add(practiceHeader);

            // 3-Tab Hextech Practice Drawer [UI-01]: Tướng / Nộm-Lính / Trận (preserves 100% existing callbacks)
            practiceBody = new VisualElement();
            practiceBody.style.marginTop = 5;

            VisualElement tabRow = new VisualElement();
            tabRow.style.flexDirection = FlexDirection.Row;
            tabRow.style.justifyContent = Justify.SpaceBetween;
            tabRow.style.marginBottom = 5;
            string[] tabTitles = new string[] { "Tướng", "Nộm/Lính", "Trận" };
            for (int t = 0; t < 3; t++)
            {
                int tabIdx = t;
                Button tb = UiFactory.Button(tabTitles[t], () => SelectPracticeTab(tabIdx));
                tb.focusable = false;
                tb.style.flexGrow = 1;
                tb.style.height = 20;
                tb.style.fontSize = 9;
                tb.style.marginLeft = t == 0 ? 0 : 2;
                tb.style.marginRight = 0;
                tb.style.paddingLeft = 2;
                tb.style.paddingRight = 2;
                tb.style.paddingTop = 1;
                tb.style.paddingBottom = 1;
                tb.style.borderTopWidth = 1;
                tb.style.borderBottomWidth = 1;
                tb.style.borderLeftWidth = 1;
                tb.style.borderRightWidth = 1;
                practiceTabBtns[t] = tb;
                tabRow.Add(tb);

                VisualElement page = new VisualElement();
                practiceTabPages[t] = page;
            }
            practiceBody.Add(tabRow);

            // Tab 0: Tướng
            practiceTabPages[0].Add(MakePracticeButton("+1000 Vàng", () => RaisePractice(CommandKind.PracticeAddGold)));
            practiceTabPages[0].Add(MakePracticeButton("+1 Cấp", () => RaisePractice(CommandKind.PracticeLevelUp)));
            zeroCooldownButton = MakePracticeButton("Hồi chiêu 0s: Tắt", ToggleZeroCooldownUi);
            practiceTabPages[0].Add(zeroCooldownButton);
            autoRefreshButton = MakePracticeButton("Tự hồi Máu: Tắt", ToggleAutoRefreshUi);
            practiceTabPages[0].Add(autoRefreshButton);

            // Tab 1: Hình nộm & Lính
            practiceTabPages[1].Add(MakePracticeButton("Đặt Hình Nộm", () => RaisePractice(CommandKind.PracticeSpawnDummy)));
            practiceTabPages[1].Add(MakePracticeButton("+10 Giáp/MR Nộm", () => RaisePractice(CommandKind.PracticeBuffDummies)));
            practiceTabPages[1].Add(MakePracticeButton("Xóa Hình Nộm", () => RaisePractice(CommandKind.PracticeClearDummies)));
            practiceTabPages[1].Add(MakePracticeButton("Gọi Đợt Lính", () => RaisePractice(CommandKind.PracticeSpawnWave)));
            minionsPausedButton = MakePracticeButton("Sinh Lính: Bật", ToggleMinionsPausedUi);
            practiceTabPages[1].Add(minionsPausedButton);

            // Tab 2: Trận đấu
            practiceTabPages[2].Add(MakePracticeButton("Tua +30 giây", () => RaisePractice(CommandKind.PracticeFastForward30s)));
            practiceTabPages[2].Add(MakePracticeButton("Đặt lại Trận đấu", TriggerResetMatchUi));

            for (int t = 0; t < 3; t++)
            {
                practiceBody.Add(practiceTabPages[t]);
            }
            SelectPracticeTab(0);
            practicePanel.Add(practiceBody);
            Root.Add(practicePanel);

            Tooltip = new HudTooltip();

            // Chat tổng góc dưới trái; tự mờ đi khi lâu không có tin.
            Chat = new MatchChat();
            Root.Add(Chat.Root);
            Root.schedule.Execute(Chat.Tick).Every(100);

            Abilities = new AbilityBar(Tooltip);
            Abilities.ShopRequested += ToggleShop;
            Root.Add(Abilities.Root);

            Map = new Minimap();
            Root.Add(Map.Root);

            Shop = new ShopPanel();
            Root.Add(Shop.Root);

            Scores = new Scoreboard();
            Root.Add(Scores.Root);

            Options = new OptionsMenu();
            Options.HudScaleChanged += ApplyHudScale;
            Options.MinimapScaleChanged += ApplyMinimapScale;
            Options.ColorblindModeChanged += on => ColorblindMode = on;
            Options.SurrenderRequested += RaiseSurrender;
            Options.LeaveRequested += RaiseLeave;
            Map.SettingsRequested += Options.Toggle;
            Root.Add(Options.Root);

            floatingLayer = new VisualElement();
            floatingLayer.style.position = Position.Absolute;
            floatingLayer.style.left = 0;
            floatingLayer.style.top = 0;
            floatingLayer.style.right = 0;
            floatingLayer.style.bottom = 0;
            floatingLayer.pickingMode = PickingMode.Ignore;
            Root.Add(floatingLayer);
            // STEP-06A Leverage 5: Removed .Every(16) scheduler; MatchView.Update calls TickDynamicUi(Time.unscaledDeltaTime) at 144+ Hz.

            // Hộp mô tả thêm sau cùng để nằm trên mọi khung khác.
            Root.Add(Tooltip.Root);
        }

        public VisualElement Root { get; }

        public HudTooltip Tooltip { get; }

        public MatchChat Chat { get; }

        public AbilityBar Abilities { get; }

        public Minimap Map { get; }

        public ShopPanel Shop { get; }

        public Scoreboard Scores { get; }

        public OptionsMenu Options { get; }

        public event Action LeaveRequested;
        public event Action<CommandKind> PracticeCommandRequested;

        private void ApplyHudScale(float scale)
        {
            Abilities.Root.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            Abilities.Root.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void ApplyMinimapScale(float scale)
        {
            Map.Root.style.transformOrigin = new TransformOrigin(Length.Percent(100), Length.Percent(100));
            Map.Root.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void RaiseSurrender()
        {
            Announce("Đội bạn đã đồng ý đầu hàng!");
            RaiseLeave();
        }

        public void SetPracticeMode(bool enabled)
        {
            ResetPracticeToggleLabels();
            practiceCollapsed = true;
            practiceBody.style.display = DisplayStyle.None;
            practiceCollapseBtn.text = "»";
            practicePanel.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetPracticeExpanded(bool expanded)
        {
            practiceCollapsed = !expanded;
            practiceBody.style.display = practiceCollapsed ? DisplayStyle.None : DisplayStyle.Flex;
            practiceCollapseBtn.text = practiceCollapsed ? "»" : "«";
        }

        private void ResetPracticeToggleLabels()
        {
            zeroCooldownActive = false;
            autoRefreshActive = false;
            minionsPausedActive = false;
            zeroCooldownButton.text = "Hồi chiêu 0s: Tắt";
            autoRefreshButton.text = "Tự hồi Máu: Tắt";
            minionsPausedButton.text = "Sinh Lính: Bật";
        }

        private void TogglePracticeCollapse()
        {
            practiceCollapsed = !practiceCollapsed;
            practiceBody.style.display = practiceCollapsed ? DisplayStyle.None : DisplayStyle.Flex;
            practiceCollapseBtn.text = practiceCollapsed ? "»" : "«";
        }

        /// <summary>Updates the compact top-left 210x68 Target Frame inspector with authentic Riot stat icons.</summary>
        public void ShowTarget(UnitSnapshot unit, ChampionStatsSnapshot stats)
        {
            if (unit == null || unit.State == (byte)UnitState.Dead)
            {
                if (lastTargetUnitId != -1)
                {
                    targetFrame.style.display = DisplayStyle.None;
                    lastTargetUnitId = -1;
                    lastTargetHpCeil = -1;
                    lastTargetMaxHpCeil = -1;
                }
                return;
            }
            int hpCeil = Mathf.CeilToInt(unit.Health);
            int maxHpCeil = Mathf.CeilToInt(unit.MaxHealth);
            if (unit.Id == lastTargetUnitId && hpCeil == lastTargetHpCeil && maxHpCeil == lastTargetMaxHpCeil)
            {
                return;
            }
            lastTargetUnitId = unit.Id;
            lastTargetHpCeil = hpCeil;
            lastTargetMaxHpCeil = maxHpCeil;

            targetFrame.style.display = DisplayStyle.Flex;
            UnitKind kind = (UnitKind)unit.Kind;
            Texture2D icon = null;
            string displayName = "Mục tiêu";
            float ad = 0f, ap = 0f, ar = 0f, mr = 0f, aspd = 0f, ms = 0f;
            if (kind == UnitKind.Champion)
            {
                ChampionId cid = (ChampionId)unit.Variant;
                icon = PixelIcons.Portrait(cid);
                int lv = stats != null ? stats.Level : 1;
                string cname = cid == ChampionId.Yasuo ? "Yasuo" : (cid == ChampionId.Zed ? "Zed" : "Lee Sin");
                displayName = cname + " (Cấp " + lv + ")";
                UnitStats st = StatsCatalog.ForChampion(cid, lv);
                ad = st.AttackDamage;
                ar = st.Armor;
                mr = st.MagicResist;
                aspd = st.AttackSpeed;
                ms = st.MoveSpeed;
            }
            else if (kind == UnitKind.Tower)
            {
                icon = PixelIcons.Tower();
                displayName = "Trụ Bảo Vệ (Bậc " + Mathf.Max(1, (int)unit.Variant) + ")";
                UnitStats st = StatsCatalog.ForTower(Mathf.Max(1, (int)unit.Variant));
                ad = st.AttackDamage;
                ar = st.Armor;
                mr = st.MagicResist;
                aspd = st.AttackSpeed;
            }
            else if (kind == UnitKind.Inhibitor)
            {
                icon = PixelIcons.Tower();
                displayName = "Nhà Lính";
                ar = 20f; mr = 20f;
            }
            else if (kind == UnitKind.Nexus)
            {
                icon = PixelIcons.Tower();
                displayName = "Nhà Chính Nexus";
            }
            else if (kind == UnitKind.Dummy)
            {
                icon = PixelIcons.Sword();
                displayName = "Hình Nộm Tập Luyện";
                ar = 50f; mr = 50f;
            }
            else if (kind == UnitKind.Minion)
            {
                icon = PixelIcons.Sword();
                MinionType mt = (MinionType)unit.Variant;
                displayName = mt == MinionType.Super ? "Lính Siêu Cấp" : (mt == MinionType.Cannon ? "Lính Xe Pháo" : (mt == MinionType.Caster ? "Lính Đánh Xa" : "Lính Cận Chiến"));
                UnitStats st = StatsCatalog.ForMinion(mt);
                ad = st.AttackDamage; ar = st.Armor; mr = st.MagicResist; aspd = st.AttackSpeed; ms = st.MoveSpeed;
            }

            PixelIcons.Apply(targetIcon, icon);
            targetName.text = displayName;
            float ratio = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 0f;
            targetHpFill.style.width = Length.Percent(ratio * 100f);
            targetHpText.text = hpCeil + " / " + maxHpCeil;
            targetAdVal.text = Mathf.RoundToInt(ad).ToString();
            targetApVal.text = Mathf.RoundToInt(ap).ToString();
            targetArVal.text = Mathf.RoundToInt(ar).ToString();
            targetMrVal.text = Mathf.RoundToInt(mr).ToString();
            targetAsVal.text = aspd > 0.01f ? aspd.ToString("0.00") : "0.00";
            targetMsVal.text = Mathf.RoundToInt(ms).ToString();
        }

        /// <summary>
        /// Displays an authentic top-center Hextech Event Announcement Ribbon (Turret Plate Destroyed,
        /// Turret Destroyed, First Blood / Champion Takedown) with circular actor portrait on the left.
        /// </summary>
        public void ShowEventBanner(string text, ChampionId actorChamp, Color accent, float durationSeconds = 3.6f)
        {
            if (eventBanner == null || string.IsNullOrEmpty(text))
            {
                return;
            }
            Texture2D portraitTex = actorChamp != ChampionId.None ? PixelIcons.Portrait(actorChamp) : PixelIcons.Tower();
            PixelIcons.Apply(eventBannerPortrait, portraitTex);
            eventBannerText.text = text;
            eventBanner.style.borderTopColor = accent;
            eventBanner.style.display = DisplayStyle.Flex;
            eventBanner.style.opacity = 1f;
            eventBannerUntil = Time.unscaledTime + Mathf.Max(1.5f, durationSeconds);
        }

        private static VisualElement BuildTargetStatPair(string iconName, out Label valLabel)
        {
            VisualElement pair = new VisualElement();
            pair.style.flexDirection = FlexDirection.Row;
            pair.style.alignItems = Align.Center;
            pair.style.minWidth = 46;
            pair.pickingMode = PickingMode.Ignore;

            VisualElement icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.width = 10;
            icon.style.height = 10;
            icon.style.marginRight = 3;
            RiotHudArt.Apply(icon, iconName, ScaleMode.ScaleToFit);
            pair.Add(icon);

            valLabel = UiFactory.Label("0", "hud-target-stat-val");
            valLabel.pickingMode = PickingMode.Ignore;
            pair.Add(valLabel);
            return pair;
        }

        /// <summary>Adds a sliding Hextech Kill Feed banner on the top-right (auto expires after 6s).</summary>
        public void PushKillFeed(string text, Color accent)
        {
            VisualElement card = new VisualElement();
            card.AddToClassList("hud-killfeed-item");
            card.style.borderLeftColor = accent;
            card.pickingMode = PickingMode.Ignore;
            Label lbl = UiFactory.Label(text, "hud-killfeed-text");
            lbl.pickingMode = PickingMode.Ignore;
            card.Add(lbl);
            killFeedContainer.Add(card);
            killFeedEntries.Add(new KillFeedEntry { Element = card, ExpiresAt = Time.unscaledTime + 6f });
            while (killFeedEntries.Count > 4)
            {
                killFeedEntries[0].Element.RemoveFromHierarchy();
                killFeedEntries.RemoveAt(0);
            }
        }

        private Button MakePracticeButton(string label, Action onClick)
        {
            Button button = UiFactory.Button(label, onClick);
            button.AddToClassList("hud-small-button");
            button.focusable = false;
            button.style.marginBottom = 4;
            button.style.marginLeft = 0;
            button.style.marginRight = 0;
            return button;
        }

        private void SelectPracticeTab(int index)
        {
            activePracticeTab = Mathf.Clamp(index, 0, 2);
            Color activeBg = new Color(0.14f, 0.22f, 0.30f, 0.98f);
            Color idleBg = new Color(0.03f, 0.06f, 0.10f, 0.94f);
            Color activeBorder = new Color(0.84f, 0.70f, 0.38f, 1f);
            Color idleBorder = new Color(0.32f, 0.26f, 0.14f, 0.9f);
            for (int t = 0; t < 3; t++)
            {
                bool on = t == activePracticeTab;
                if (practiceTabPages[t] != null)
                {
                    practiceTabPages[t].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (practiceTabBtns[t] != null)
                {
                    practiceTabBtns[t].style.backgroundColor = on ? activeBg : idleBg;
                    practiceTabBtns[t].style.color = on ? new Color(0.98f, 0.92f, 0.72f) : new Color(0.68f, 0.64f, 0.54f);
                    Color b = on ? activeBorder : idleBorder;
                    practiceTabBtns[t].style.borderTopColor = b;
                    practiceTabBtns[t].style.borderBottomColor = b;
                    practiceTabBtns[t].style.borderLeftColor = b;
                    practiceTabBtns[t].style.borderRightColor = b;
                }
            }
        }

        private void ToggleZeroCooldownUi()
        {
            zeroCooldownActive = !zeroCooldownActive;
            zeroCooldownButton.text = zeroCooldownActive ? "Hồi chiêu 0s: Bật" : "Hồi chiêu 0s: Tắt";
            RaisePractice(CommandKind.PracticeToggleZeroCooldowns);
        }

        private void ToggleAutoRefreshUi()
        {
            autoRefreshActive = !autoRefreshActive;
            autoRefreshButton.text = autoRefreshActive ? "Tự hồi Máu: Bật" : "Tự hồi Máu: Tắt";
            RaisePractice(CommandKind.PracticeToggleAutoRefresh);
        }

        private void ToggleMinionsPausedUi()
        {
            minionsPausedActive = !minionsPausedActive;
            minionsPausedButton.text = minionsPausedActive ? "Sinh Lính: Tắt" : "Sinh Lính: Bật";
            RaisePractice(CommandKind.PracticeToggleMinions);
        }

        private void TriggerResetMatchUi()
        {
            ResetPracticeToggleLabels();
            RaisePractice(CommandKind.PracticeResetMatch);
        }

        private void RaisePractice(CommandKind kind)
        {
            if (PracticeCommandRequested != null)
            {
                PracticeCommandRequested(kind);
            }
        }

        public void ToggleShop()
        {
            Shop.Toggle();
        }

        // ----- Authentic League Floating Combat Text (Physical / Crit / Magic / True / Heal / Gold / Status / LevelUp) -----

        public enum FloatingTextKind
        {
            Physical,
            Critical,
            Magic,
            True,
            Heal,
            Gold,
            Status,
            LevelUp
        }

        private sealed class FloatingText
        {
            public VisualElement Container;
            public VisualElement Icon;
            public Label TextLabel;
            public FloatingTextKind Kind;
            public string ActiveStyleClass;
            public bool InUse;
            public float Age;
            public float Duration;
            public float StartLeft;
            public float StartTop;
            public float VelX;
            public float VelY;
            public float Gravity;
            public float PeakScale;
            public float EndScale;
            public int TargetUnitId;
            public int AggregatedValue;
            public float LastHitTime;
        }

        private struct TargetBurstState
        {
            public float LastSpawnTime;
            public int QueueIndex;
            public int LastSide;
        }

        private const int FloatingPoolCapacity = 96;
        private const float DamageAggregateWindowSec = 0.15f;
        private const float TargetBurstWindowSec = 0.28f;
        private const float TargetVerticalStaggerPx = 32f;
        private const float MaxHorizontalSpreadPx = 52f;
        private static readonly Color LevelUpCreamColor = new Color(0.941f, 0.902f, 0.824f, 1f); // #F0E6D2

        private readonly VisualElement floatingLayer;
        private readonly List<FloatingText> floatingPool = new List<FloatingText>(FloatingPoolCapacity);
        private readonly List<FloatingText> floating = new List<FloatingText>(FloatingPoolCapacity);
        private readonly Dictionary<int, TargetBurstState> targetBurstStates = new Dictionary<int, TargetBurstState>(16);
        private FloatingText activeLevelUpEntry;
        private int floatingSeed;
        private float lastFloatingTickTime;
        private float announceUntil;
        private float modeLabelUntil;

        /// <summary>Legacy overload mapped to authentic League Status floating text.</summary>
        public void ShowFloatingText(Vector3 worldPosition, Camera camera, string text, Color color)
        {
            ShowCombatText(worldPosition, camera, text, FloatingTextKind.Status, color, 0);
        }

        private void EnsureFloatingPoolInitialized()
        {
            if (floatingPool.Count > 0 || floatingLayer == null)
            {
                return;
            }
            for (int i = 0; i < FloatingPoolCapacity; i++)
            {
                VisualElement row = new VisualElement();
                row.pickingMode = PickingMode.Ignore;
                row.style.position = Position.Absolute;
                row.style.left = 0;
                row.style.top = 0;
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.Center;
                row.style.display = DisplayStyle.None;

                VisualElement icon = new VisualElement();
                icon.pickingMode = PickingMode.Ignore;
                icon.style.marginRight = 3;
                icon.style.display = DisplayStyle.None;
                row.Add(icon);

                Label label = new Label(string.Empty);
                label.pickingMode = PickingMode.Ignore;
                label.AddToClassList("floating-text");
                row.Add(label);

                floatingLayer.Add(row);

                FloatingText slot = new FloatingText
                {
                    Container = row,
                    Icon = icon,
                    TextLabel = label,
                    InUse = false
                };
                floatingPool.Add(slot);
            }
        }

        private FloatingText AcquireFloatingSlot()
        {
            EnsureFloatingPoolInitialized();
            for (int i = 0; i < floatingPool.Count; i++)
            {
                if (!floatingPool[i].InUse)
                {
                    floatingPool[i].InUse = true;
                    floating.Add(floatingPool[i]);
                    return floatingPool[i];
                }
            }
            // Pool saturated: recycle oldest non-LevelUp active entry so zero heap allocation occurs
            for (int i = 0; i < floating.Count; i++)
            {
                if (floating[i] != activeLevelUpEntry)
                {
                    FloatingText recycled = floating[i];
                    floating.RemoveAt(i);
                    floating.Add(recycled);
                    return recycled;
                }
            }
            return floating.Count > 0 ? floating[0] : null;
        }

        private void ReleaseFloatingSlot(FloatingText entry)
        {
            if (entry == null)
            {
                return;
            }
            entry.InUse = false;
            entry.Container.style.display = DisplayStyle.None;
            if (activeLevelUpEntry == entry)
            {
                activeLevelUpEntry = null;
            }
        }

        private static string KindStyleClass(FloatingTextKind kind)
        {
            switch (kind)
            {
                case FloatingTextKind.Physical: return "floating-physical";
                case FloatingTextKind.Critical: return "floating-crit";
                case FloatingTextKind.Magic: return "floating-magic";
                case FloatingTextKind.True: return "floating-true";
                case FloatingTextKind.Heal: return "floating-heal";
                case FloatingTextKind.Gold: return "floating-gold";
                case FloatingTextKind.LevelUp: return "floating-levelup";
                default: return "floating-status";
            }
        }

        private static float NextUnitHash(int seed)
        {
            uint x = (uint)(seed * 747796405 + 2891336453u);
            x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0x00FFFFFFu) / 16777215f;
        }

        /// <summary>
        /// Spawns zero-GC pooled Floating Combat Text with BeaufortforLOL typography, per-target vertical queue
        /// staggering (+18px within 0.20s), random horizontal fan ([-35px, +35px]), and single-layer Level-Up text.
        /// </summary>
        public void ShowCombatText(Vector3 worldPosition, Camera camera, string text, FloatingTextKind kind, Color? colorOverride = null, int targetUnitId = 0)
        {
            if (Root.panel == null || string.IsNullOrEmpty(text))
            {
                return;
            }
            Vector2 panelPosition = RuntimePanelUtils.CameraTransformWorldToPanel(Root.panel, worldPosition, camera);
            floatingSeed++;

            bool isLevelUp = kind == FloatingTextKind.LevelUp || text == "LÊN CẤP!";
            if (isLevelUp)
            {
                kind = FloatingTextKind.LevelUp;
            }

            float nowFct = Time.unscaledTime;
            int parsedDamage = 0;
            bool aggregatable = !isLevelUp
                && targetUnitId > 0
                && (kind == FloatingTextKind.Physical || kind == FloatingTextKind.Magic || kind == FloatingTextKind.True)
                && int.TryParse(text, out parsedDamage)
                && parsedDamage > 0;

            // STEP-06A Leverage 4: Aggregate rapid small hits from same target+kind within 0.15s window (0-GC)
            if (aggregatable)
            {
                for (int i = floating.Count - 1; i >= 0; i--)
                {
                    FloatingText existing = floating[i];
                    if (existing.InUse
                        && existing.TargetUnitId == targetUnitId
                        && existing.Kind == kind
                        && existing.AggregatedValue > 0
                        && (nowFct - existing.LastHitTime) <= DamageAggregateWindowSec)
                    {
                        existing.AggregatedValue += parsedDamage;
                        existing.LastHitTime = nowFct;
                        existing.Age = Mathf.Min(existing.Age, 0.08f);
                        existing.TextLabel.text = NumberStringCache.Int(existing.AggregatedValue);
                        return;
                    }
                }
            }

            // Guarantee strictly ONE crisp layer for "LÊN CẤP!" even on rapid consecutive level-ups
            FloatingText entry;
            if (isLevelUp && activeLevelUpEntry != null && activeLevelUpEntry.InUse)
            {
                entry = activeLevelUpEntry;
            }
            else
            {
                entry = AcquireFloatingSlot();
                if (entry == null)
                {
                    return;
                }
                if (isLevelUp)
                {
                    activeLevelUpEntry = entry;
                }
            }

            entry.Kind = kind;
            entry.Age = 0f;
            entry.TargetUnitId = targetUnitId;
            entry.AggregatedValue = aggregatable ? parsedDamage : 0;
            entry.LastHitTime = nowFct;

            // Configure optional Crit / Gold icon without creating new VisualElements
            if (kind == FloatingTextKind.Critical)
            {
                entry.Icon.style.width = 22;
                entry.Icon.style.height = 22;
                RiotHudArt.Apply(entry.Icon, "fct_crit_icon", ScaleMode.ScaleToFit);
                entry.Icon.style.display = DisplayStyle.Flex;
            }
            else if (kind == FloatingTextKind.Gold)
            {
                entry.Icon.style.width = 16;
                entry.Icon.style.height = 16;
                RiotHudArt.Apply(entry.Icon, "fct_gold_icon", ScaleMode.ScaleToFit);
                entry.Icon.style.display = DisplayStyle.Flex;
            }
            else
            {
                entry.Icon.style.display = DisplayStyle.None;
            }

            string targetClass = KindStyleClass(kind);
            if (entry.ActiveStyleClass != targetClass)
            {
                if (!string.IsNullOrEmpty(entry.ActiveStyleClass))
                {
                    entry.TextLabel.RemoveFromClassList(entry.ActiveStyleClass);
                }
                entry.TextLabel.AddToClassList(targetClass);
                entry.ActiveStyleClass = targetClass;
            }

            entry.TextLabel.text = text;
            if (isLevelUp)
            {
                entry.TextLabel.style.color = colorOverride.HasValue ? colorOverride.Value : LevelUpCreamColor;
            }
            else if (colorOverride.HasValue)
            {
                entry.TextLabel.style.color = colorOverride.Value;
            }
            else
            {
                entry.TextLabel.style.color = StyleKeyword.Null;
            }

            float spreadX = 0f;
            float spreadDir = 1f;
            int queueIdx = 0;

            if (!isLevelUp)
            {
                // Per-target burst queue (0.20s window): vertical stagger +18px upward + random horizontal spread [-35, +35] px
                int targetKey = targetUnitId > 0
                    ? targetUnitId
                    : (((Mathf.RoundToInt(panelPosition.x / 64f) & 0xFFFF) << 16) | (Mathf.RoundToInt(panelPosition.y / 64f) & 0xFFFF));

                TargetBurstState burst;
                if (targetBurstStates.TryGetValue(targetKey, out burst) && (nowFct - burst.LastSpawnTime) <= TargetBurstWindowSec)
                {
                    burst.QueueIndex = Mathf.Min(burst.QueueIndex + 1, 5);
                    burst.LastSide = burst.LastSide >= 0 ? -1 : 1;
                }
                else
                {
                    burst.QueueIndex = 0;
                    burst.LastSide = (floatingSeed & 1) == 0 ? 1 : -1;
                }
                burst.LastSpawnTime = nowFct;
                targetBurstStates[targetKey] = burst;

                queueIdx = burst.QueueIndex;
                spreadDir = burst.LastSide;
                float rnd = NextUnitHash(floatingSeed);
                // Spread into [-35, -12] or [+12, +35] so consecutive numbers on the same target never clump
                float magnitude = 12f + rnd * (MaxHorizontalSpreadPx - 12f);
                spreadX = spreadDir * magnitude;
            }

            float startLeft;
            float startTop;
            bool isDummyTarget = targetUnitId > 0
                && healthBars.TryGetValue(targetUnitId, out HealthBarParts targetHb)
                && targetHb != null
                && targetHb.DummyStatsBox != null;
            if (isLevelUp)
            {
                startLeft = panelPosition.x - 42f;
                startTop = panelPosition.y - 34f;
            }
            else if (isDummyTarget && kind == FloatingTextKind.Status)
            {
                // STEP-06A.5: Keep CC status labels ("HẤT TUNG!") cleanly above the Practice Dummy DPS stats box
                startLeft = panelPosition.x - 42f;
                startTop = panelPosition.y - 96f - queueIdx * TargetVerticalStaggerPx;
            }
            else if (isDummyTarget && (kind == FloatingTextKind.Physical || kind == FloatingTextKind.Magic || kind == FloatingTextKind.True || kind == FloatingTextKind.Critical))
            {
                // Fan floating damage numbers cleanly to the left/right outside the Dummy DPS panel (never overlapping DPS/Tổng/Cuối)
                float sideOffset = spreadDir * Mathf.Max(100f, Mathf.Abs(spreadX) + 64f);
                startLeft = panelPosition.x - (kind == FloatingTextKind.Critical ? 36f : 18f) + sideOffset;
                startTop = panelPosition.y - (kind == FloatingTextKind.Critical ? 48f : 30f) - queueIdx * TargetVerticalStaggerPx;
            }
            else
            {
                startLeft = panelPosition.x - (kind == FloatingTextKind.Critical ? 42f : 22f) + spreadX;
                startTop = panelPosition.y - (kind == FloatingTextKind.Critical ? 52f : 34f) - queueIdx * TargetVerticalStaggerPx;
            }

            entry.StartLeft = startLeft;
            entry.StartTop = startTop;
            entry.Container.style.translate = new Translate(Length.Pixels(startLeft), Length.Pixels(startTop));
            entry.Container.style.opacity = 1f;
            entry.Container.style.scale = new StyleScale(new Scale(Vector3.one));
            entry.Container.style.display = DisplayStyle.Flex;

            if (isLevelUp)
            {
                // Single crisp cream layer rising smoothly straight upward and fading over 1.2s
                entry.Duration = 1.20f;
                entry.VelX = 0f;
                entry.VelY = -44f;
                entry.Gravity = 0f;
                entry.PeakScale = 1.12f;
                entry.EndScale = 1.0f;
            }
            else if (kind == FloatingTextKind.Critical)
            {
                entry.Duration = 1.15f;
                entry.VelX = spreadDir * 44f;
                entry.VelY = -112f;
                entry.Gravity = 155f;
                entry.PeakScale = 1.48f;
                entry.EndScale = 1.05f;
            }
            else if (kind == FloatingTextKind.Gold || kind == FloatingTextKind.Heal)
            {
                entry.Duration = 1.10f;
                entry.VelX = spreadDir * 10f;
                entry.VelY = -46f;
                entry.Gravity = 0f;
                entry.PeakScale = 1.16f;
                entry.EndScale = 1.0f;
            }
            else if (kind == FloatingTextKind.Status)
            {
                entry.Duration = 1.05f;
                entry.VelX = 0f;
                entry.VelY = -48f;
                entry.Gravity = 0f;
                entry.PeakScale = 1.16f;
                entry.EndScale = 1.0f;
            }
            else
            {
                // Physical / Magic / True damage: crisp outward parabolic fan
                entry.Duration = 0.88f;
                entry.VelX = spreadDir * (34f + (queueIdx % 3) * 12f);
                entry.VelY = -88f - (queueIdx % 2) * 14f;
                entry.Gravity = 165f;
                entry.PeakScale = kind == FloatingTextKind.True ? 1.30f : 1.20f;
                entry.EndScale = 0.96f;
            }
        }

        /// <summary>Nhãn chế độ F8 nhỏ gọn ở trên cùng màn hình, tự ẩn sau số giây cho trước (0 trở xuống thì giữ nguyên); rỗng thì ẩn ngay.</summary>
        public void SetModeLabel(string text, float visibleSeconds)
        {
            modeLabel.text = text;
            modeLabelUntil = visibleSeconds > 0f ? Time.unscaledTime + visibleSeconds : 0f;
        }

        /// <summary>
        /// Thông báo lớn giữa màn hình trong 2,5 giây (hạ gục, bị hạ gục).
        /// </summary>
        public void Announce(string text)
        {
            banner.text = text;
            announceUntil = Time.unscaledTime + 2.5f;
        }

        /// <summary>
        /// Updates pooled FCT & timed banners directly from MatchView.Update() at native 144+ Hz
        /// using GPU-only style.translate (zero Yoga layout rebuilds, zero .Every(16) stutter).
        /// </summary>
        public void TickDynamicUi(float unscaledDeltaTime)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(unscaledDeltaTime, 0.001f, 0.05f);
            lastFloatingTickTime = now;

            for (int i = floating.Count - 1; i >= 0; i--)
            {
                FloatingText entry = floating[i];
                entry.Age += dt;
                float t = Mathf.Clamp01(entry.Age / entry.Duration);
                float age = entry.Age;
                float x = entry.StartLeft + entry.VelX * age;
                float y = entry.StartTop + entry.VelY * age + 0.5f * entry.Gravity * age * age;
                entry.Container.style.translate = new Translate(Length.Pixels(x), Length.Pixels(y));

                // League pop-in punch (0 -> 0.12s) then settle cleanly, fade during final 32%
                float scale;
                if (t < 0.12f)
                {
                    scale = Mathf.Lerp(0.82f, entry.PeakScale, t / 0.12f);
                }
                else if (t < 0.28f)
                {
                    scale = Mathf.Lerp(entry.PeakScale, entry.EndScale, (t - 0.12f) / 0.16f);
                }
                else
                {
                    scale = entry.EndScale;
                }
                entry.Container.style.scale = new StyleScale(new Scale(new Vector3(scale, scale, 1f)));
                entry.Container.style.opacity = t < 0.68f ? 1f : Mathf.Clamp01(1f - (t - 0.68f) / 0.32f);
                if (t >= 1f)
                {
                    ReleaseFloatingSlot(entry);
                    floating.RemoveAt(i);
                }
            }

            if (modeLabelUntil > 0f && now > modeLabelUntil)
            {
                modeLabelUntil = 0f;
                modeLabel.text = string.Empty;
            }
            if (announceUntil > 0f && now > announceUntil)
            {
                announceUntil = 0f;
                banner.text = string.Empty;
            }

            if (eventBannerUntil > 0f)
            {
                float remain = eventBannerUntil - now;
                if (remain <= 0f)
                {
                    eventBannerUntil = 0f;
                    eventBanner.style.display = DisplayStyle.None;
                }
                else if (remain < 0.55f)
                {
                    eventBanner.style.opacity = Mathf.Clamp01(remain / 0.55f);
                }
            }
            for (int i = killFeedEntries.Count - 1; i >= 0; i--)
            {
                if (killFeedEntries[i].ExpiresAt <= now)
                {
                    killFeedEntries[i].Element.RemoveFromHierarchy();
                    killFeedEntries.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Con trỏ có đang nằm trên phần giao diện bắt chuột (nút, cửa hàng) không; nếu có thì cú click
        /// không được biến thành lệnh trên bản đồ. Phần trang trí đều đặt PickingMode.Ignore nên không bị tính.
        /// </summary>
        public bool IsPointerOverButton(Vector2 screenPosition)
        {
            if (Options != null && Options.IsOpen)
            {
                return true;
            }
            if (Root.panel == null)
            {
                return false;
            }
            Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            VisualElement picked = Root.panel.Pick(panelPosition);
            if (picked == null)
            {
                return false;
            }
            return picked != Root;
        }

        /// <summary>Dòng trạng thái trên khung điều khiển (hồi sinh sau mấy giây, về nhà sau mấy giây); chuỗi rỗng thì ẩn.</summary>
        public void SetStatusLine(string text)
        {
            statusLine.text = text;
        }

        public void SetBanner(string text)
        {
            banner.text = text;
        }

        public void SetPlayerName(string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                playerSummonerName = name;
            }
        }

        public void ShowPerf(int fps, int pingMs)
        {
            if (perfLabel == null) return;
            string pingStr = pingMs >= 0 ? (pingMs + " ms") : "-- ms";
            perfLabel.text = "FPS: " + NumberStringCache.Int(Mathf.Clamp(fps, 1, 999)) + "     " + pingStr;
        }

        /// <summary>Dải điểm góc trên phải chuẩn LMHT: tỉ số hai đội, K/D/A, lính và đồng hồ trận.</summary>
        public void ShowScore(ChampionStatsSnapshot me, float elapsedSeconds, int blueKills = -1, int redKills = -1)
        {
            int minutes = (int)(elapsedSeconds / 60f);
            int seconds = (int)elapsedSeconds % 60;
            if (teamBlueScoreLabel != null) teamBlueScoreLabel.text = NumberStringCache.Int(blueKills >= 0 ? blueKills : me.Kills);
            if (teamRedScoreLabel != null) teamRedScoreLabel.text = NumberStringCache.Int(redKills >= 0 ? redKills : me.Deaths);
            killsLabel.text = NumberStringCache.Int(me.Kills) + "/" + NumberStringCache.Int(me.Deaths) + "/0";
            creepLabel.text = NumberStringCache.Int(me.CreepScore);
            clockLabel.text = NumberStringCache.TwoDigit(minutes) + ":" + NumberStringCache.TwoDigit(seconds);
        }

        public void RemoveHealthBar(int unitId)
        {
            HealthBarParts parts;
            if (healthBars.TryGetValue(unitId, out parts))
            {
                parts.Root.RemoveFromHierarchy();
                healthBars.Remove(unitId);
            }
        }

        public void ClearHealthBars()
        {
            foreach (HealthBarParts parts in healthBars.Values)
            {
                if (parts != null && parts.Root != null)
                {
                    parts.Root.RemoveFromHierarchy();
                }
            }
            healthBars.Clear();
            SetStatusLine(string.Empty);
            ShowTarget(null, null);
            foreach (KillFeedEntry e in killFeedEntries)
            {
                e.Element.RemoveFromHierarchy();
            }
            killFeedEntries.Clear();
            if (eventBanner != null)
            {
                eventBannerUntil = 0f;
                eventBanner.style.display = DisplayStyle.None;
            }
        }

        /// <summary>
        /// Updates an authentic League overhead healthbar:
        /// - Champions: unified rectangular block with sharp dark border, left level shield badge (NO circular XP ring),
        ///   75% HP bar (green self / blue ally / red enemy) with 100/1000 HP ticks (auto-fading above 3500 HP),
        ///   0.15s hold + 0.35s catch-up white Damage Trail, Dynamic Shield Scaling, 25% Resource bar (Mana/Energy/Flow),
        ///   and top CC status indicator bar.
        /// - Minions: centered 5px crisp bar (#2F80ED Blue / #D92B2B Red).
        /// - Turrets: 5 golden Turret Plate segments + left protection shield badge above crystal peak.
        /// - Practice Dummy: standard enemy red bar with 100/1000 ticks + 3-line real-time DPS / Total / Last panel.
        /// </summary>
        public void SetHealthBar(int unitId, Vector3 worldPosition, Camera camera, float healthRatio, Color color, bool visible,
            UnitKind kind, int level, float maxHealth, float energyRatio,
            float shield = 0f, Color? resourceColor = null, byte statusFlags = 0, bool isSelf = false,
            float dummyDps = -1f, float dummyTotal = 0f, float dummyLast = 0f, bool showTurretShield = false, bool showTurretPlates = true)
        {
            HealthBarParts parts;
            if (!healthBars.TryGetValue(unitId, out parts))
            {
                parts = CreateBar(unitId, color, kind, isSelf);
            }
            else if (kind == UnitKind.Champion && isSelf && !parts.IsSelfLayer)
            {
                parts.IsSelfLayer = true;
                parts.Root.RemoveFromHierarchy();
                barLayerSelf.Add(parts.Root);
            }

            if (visible && camera != null)
            {
                Vector3 vp = camera.WorldToViewportPoint(worldPosition);
                if (vp.z <= 0.1f || vp.x < -0.10f || vp.x > 1.10f || vp.y < -0.10f || vp.y > 1.10f)
                {
                    visible = false;
                }
            }

            if (!visible || Root.panel == null)
            {
                if (parts.LastVisible)
                {
                    parts.LastVisible = false;
                    parts.Root.style.display = DisplayStyle.None;
                }
                return;
            }

            Vector2 panelPosition = RuntimePanelUtils.CameraTransformWorldToPanel(Root.panel, worldPosition, camera);
            if (!parts.LastVisible)
            {
                parts.LastVisible = true;
                parts.Root.style.display = DisplayStyle.Flex;
            }
            int leftPx = Mathf.RoundToInt(panelPosition.x - parts.Width * 0.5f);
            int topPx = Mathf.RoundToInt(panelPosition.y - parts.Height - 6f);
            if (leftPx != parts.LastLeftPx || topPx != parts.LastTopPx)
            {
                parts.LastLeftPx = leftPx;
                parts.LastTopPx = topPx;
                parts.Root.style.translate = new Translate(Length.Pixels(leftPx), Length.Pixels(topPx));
            }

            float clampedHp = Mathf.Clamp01(healthRatio);
            float safeMaxHp = Mathf.Max(1f, maxHealth);
            float currentHp = clampedHp * safeMaxHp;
            float safeShield = Mathf.Max(0f, shield);
            float effectiveTotal = Mathf.Max(safeMaxHp, currentHp + safeShield);
            float hpWidthRatio = Mathf.Clamp01(currentHp / effectiveTotal);
            float shieldWidthRatio = Mathf.Clamp01(safeShield / effectiveTotal);

            // Damage Trail (0.15s hold on damage taken, then 0.35s smooth catch-up)
            float now = Time.unscaledTime;
            if (hpWidthRatio < parts.LastHpRatio - 0.002f)
            {
                if (parts.DisplayedTrailRatio < parts.LastHpRatio)
                {
                    parts.DisplayedTrailRatio = parts.LastHpRatio;
                }
                parts.TrailHoldUntil = now + 0.15f;
            }
            else if (hpWidthRatio > parts.DisplayedTrailRatio)
            {
                parts.DisplayedTrailRatio = hpWidthRatio;
            }
            if (now >= parts.TrailHoldUntil && parts.DisplayedTrailRatio > hpWidthRatio)
            {
                float step = Time.unscaledDeltaTime / 0.35f;
                parts.DisplayedTrailRatio = Mathf.MoveTowards(parts.DisplayedTrailRatio, hpWidthRatio, Mathf.Max(0.01f, step));
            }
            parts.LastHpRatio = hpWidthRatio;

            int hpPermille = Mathf.RoundToInt(hpWidthRatio * 1000f);
            if (hpPermille != parts.LastHpPermille)
            {
                parts.LastHpPermille = hpPermille;
                parts.Fill.style.width = Length.Percent(hpWidthRatio * 100f);
            }
            if (parts.TrailFill != null)
            {
                float trailWidth = Mathf.Max(hpWidthRatio, parts.DisplayedTrailRatio);
                int trailPermille = Mathf.RoundToInt(trailWidth * 1000f);
                if (trailPermille != parts.LastTrailPermille)
                {
                    parts.LastTrailPermille = trailPermille;
                    parts.TrailFill.style.width = Length.Percent(trailWidth * 100f);
                }
            }
            if (parts.ShieldFill != null)
            {
                int shieldPermille = Mathf.RoundToInt(shieldWidthRatio * 1000f);
                if (shieldPermille != parts.LastShieldPermille || hpPermille != parts.LastHpPermille)
                {
                    parts.LastShieldPermille = shieldPermille;
                    if (shieldWidthRatio > 0.001f)
                    {
                        parts.ShieldFill.style.display = DisplayStyle.Flex;
                        parts.ShieldFill.style.left = Length.Percent(hpWidthRatio * 100f);
                        parts.ShieldFill.style.width = Length.Percent(Mathf.Min(1f - hpWidthRatio, shieldWidthRatio) * 100f);
                    }
                    else
                    {
                        parts.ShieldFill.style.display = DisplayStyle.None;
                    }
                }
            }

            if (kind == UnitKind.Champion)
            {
                Color fillCol = isSelf
                    ? (ColorblindMode ? new Color(0.902f, 0.761f, 0.161f) : new Color(0.180f, 0.800f, 0.251f)) // #E6C229 Colorblind ON vs #2ECC40 default green
                    : color;
                parts.Fill.style.backgroundColor = fillCol;
                int safeLvl = Mathf.Max(1, level);
                if (parts.LastLevel != safeLvl)
                {
                    if (parts.LastLevel > 0 && safeLvl > parts.LastLevel)
                    {
                        parts.LevelFlashUntil = now + 0.5f;
                    }
                    parts.LastLevel = safeLvl;
                    parts.LevelLabel.text = safeLvl.ToString();
                }
                if (parts.LevelBox != null)
                {
                    bool flashing = now < parts.LevelFlashUntil;
                    parts.LevelBox.style.backgroundColor = flashing
                        ? new Color(0.72f, 0.54f, 0.14f, 0.98f)
                        : new Color(0.05f, 0.07f, 0.10f, 0.98f);
                }
                // Untargetable state (bit 64): fade overhead healthbar to 40% opacity
                parts.Root.style.opacity = (statusFlags & 64) != 0 ? 0.40f : 1f;
                RefreshTicks(parts, effectiveTotal);

                if (parts.EnergyFill != null)
                {
                    if (energyRatio < 0f)
                    {
                        if (parts.LastEnergyPermille != -2)
                        {
                            parts.LastEnergyPermille = -2;
                            parts.EnergyFill.parent.style.display = DisplayStyle.None;
                        }
                    }
                    else
                    {
                        int enPermille = Mathf.RoundToInt(Mathf.Clamp01(energyRatio) * 1000f);
                        if (parts.LastEnergyPermille == -2)
                        {
                            parts.EnergyFill.parent.style.display = DisplayStyle.Flex;
                        }
                        if (enPermille != parts.LastEnergyPermille)
                        {
                            parts.LastEnergyPermille = enPermille;
                            parts.EnergyFill.style.width = Length.Percent(Mathf.Clamp01(energyRatio) * 100f);
                        }
                        if (resourceColor.HasValue)
                        {
                            parts.EnergyFill.style.backgroundColor = resourceColor.Value;
                        }
                    }
                }

                if (parts.CcContainer != null && parts.CcLabel != null)
                {
                    bool airborne = (statusFlags & 1) != 0;
                    bool slowed = (statusFlags & 2) != 0;
                    bool ccActive = airborne || slowed;
                    if (ccActive)
                    {
                        if (!parts.WasCcActive)
                        {
                            parts.CcStartedAt = now;
                        }
                        parts.CcContainer.style.display = DisplayStyle.Flex;
                        parts.CcLabel.text = airborne ? "HẤT TUNG" : "LÀM CHẬM";
                        parts.CcLabel.style.color = airborne ? new Color(1f, 0.92f, 0.48f) : new Color(0.72f, 0.94f, 1f);
                        if (parts.CcProgressFill != null)
                        {
                            float estDur = airborne ? 1.0f : 1.5f;
                            float remain = Mathf.Clamp01(1f - (now - parts.CcStartedAt) / estDur);
                            parts.CcProgressFill.style.width = Length.Percent(remain * 100f);
                        }
                    }
                    else if (parts.WasCcActive)
                    {
                        parts.CcContainer.style.display = DisplayStyle.None;
                    }
                    parts.WasCcActive = ccActive;
                }
            }
            else if (kind == UnitKind.Dummy)
            {
                parts.Fill.style.backgroundColor = new Color(0.85f, 0.17f, 0.17f); // #D92B2B standard enemy red
                RefreshTicks(parts, effectiveTotal);
                if (parts.DummyStatsBox != null)
                {
                    if (dummyDps >= 0f)
                    {
                        int dpsInt = Mathf.RoundToInt(dummyDps);
                        int totInt = Mathf.RoundToInt(dummyTotal);
                        int lastInt = Mathf.RoundToInt(dummyLast);
                        if (dpsInt != parts.LastDummyDpsInt || totInt != parts.LastDummyTotalInt || lastInt != parts.LastDummyLastInt)
                        {
                            parts.LastDummyDpsInt = dpsInt;
                            parts.LastDummyTotalInt = totInt;
                            parts.LastDummyLastInt = lastInt;
                            parts.DummyStatsBox.style.display = DisplayStyle.Flex;
                            parts.DummyDpsLabel.text = "DPS: " + dpsInt;
                            parts.DummyTotalLabel.text = "Tổng: " + totInt;
                            parts.DummyLastLabel.text = "Cuối: " + lastInt;
                        }
                    }
                    else if (parts.LastDummyDpsInt != -1)
                    {
                        parts.LastDummyDpsInt = -1;
                        parts.DummyStatsBox.style.display = DisplayStyle.None;
                    }
                }
            }
            else
            {
                parts.Fill.style.backgroundColor = color;
                if (kind == UnitKind.Tower)
                {
                    if (parts.TurretShieldIcon != null && parts.LastTurretShieldVisible != showTurretShield)
                    {
                        parts.LastTurretShieldVisible = showTurretShield;
                        parts.TurretShieldIcon.style.display = showTurretShield ? DisplayStyle.Flex : DisplayStyle.None;
                    }
                    if (parts.TickLayer != null && parts.LastTurretPlatesVisible != showTurretPlates)
                    {
                        parts.LastTurretPlatesVisible = showTurretPlates;
                        parts.TickLayer.style.display = showTurretPlates ? DisplayStyle.Flex : DisplayStyle.None;
                    }
                }
            }
        }

        /// <summary>Exact 100/1000 HP healthbar tick dividers (no 25-HP rounding, 2.5px bold 1000-HP marks, 30% alpha above 3500 HP).</summary>
        private static void RefreshTicks(HealthBarParts parts, float maxHealth)
        {
            int exactHp = Mathf.Max(1, Mathf.RoundToInt(maxHealth));
            if (exactHp == parts.TickedMaxHealth)
            {
                return;
            }
            parts.TickedMaxHealth = exactHp;
            parts.TickLayer.Clear();
            int ticks = Mathf.FloorToInt((exactHp - 1f) / HealthPerTick);
            // Above 3500 HP (e.g. 10,000 HP Practice Dummy), render crisp major 1000-HP dividers only (cuts 90 tiny UIElements)
            bool majorOnly = exactHp > 3500;
            for (int index = 1; index <= ticks; index++)
            {
                bool isMajor = (index % 10) == 0;
                if (majorOnly && !isMajor)
                {
                    continue;
                }
                VisualElement tick = new VisualElement();
                tick.pickingMode = PickingMode.Ignore;
                tick.style.position = Position.Absolute;
                tick.style.left = Length.Percent(index * HealthPerTick / exactHp * 100f);
                tick.style.top = 0;
                tick.style.bottom = isMajor ? 0 : 2;
                tick.style.width = isMajor ? 2.5f : 1f;
                tick.style.backgroundColor = new Color(0f, 0f, 0f, isMajor ? 0.96f : 0.72f);
                parts.TickLayer.Add(tick);
            }
        }

        private HealthBarParts CreateBar(int unitId, Color color, UnitKind kind, bool isSelf)
        {
            HealthBarParts parts = new HealthBarParts();
            parts.IsSelfLayer = isSelf;

            if (kind == UnitKind.Champion)
            {
                // Unified League rectangular overhead healthbar:
                // - Left dark shield level badge (NO circular XP ring!)
                // - Right stack: 75% HP bar (Damage Trail + HP Fill + Dynamic Shield + 100/1000 Ticks) + 25% Resource bar
                // - Floating CC bar above when Crowd-Controlled
                parts.Width = 118f;
                parts.Height = 19f;

                VisualElement champRoot = new VisualElement();
                champRoot.pickingMode = PickingMode.Ignore;
                champRoot.style.position = Position.Absolute;
                champRoot.style.left = 0;
                champRoot.style.top = 0;
                champRoot.style.width = parts.Width;
                champRoot.style.height = parts.Height;
                champRoot.style.flexDirection = FlexDirection.Row;
                champRoot.style.alignItems = Align.Stretch;
                champRoot.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 0.96f);
                champRoot.style.borderTopLeftRadius = 2;
                champRoot.style.borderTopRightRadius = 2;
                champRoot.style.borderBottomLeftRadius = 2;
                champRoot.style.borderBottomRightRadius = 2;
                SetBorder(champRoot, 1f, new Color(0.03f, 0.04f, 0.06f, 0.98f));

                // Top CC Status Bar (hidden unless Airborne / Slowed)
                VisualElement ccBox = new VisualElement();
                ccBox.pickingMode = PickingMode.Ignore;
                ccBox.style.position = Position.Absolute;
                ccBox.style.left = 20;
                ccBox.style.right = 0;
                ccBox.style.top = -13;
                ccBox.style.height = 11;
                ccBox.style.backgroundColor = new Color(0.02f, 0.04f, 0.07f, 0.86f);
                ccBox.style.alignItems = Align.Center;
                ccBox.style.justifyContent = Justify.Center;
                ccBox.style.display = DisplayStyle.None;
                Label ccLbl = new Label(string.Empty);
                ccLbl.pickingMode = PickingMode.Ignore;
                ccLbl.style.fontSize = 8;
                ccLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                ccLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                ccLbl.style.marginTop = 0;
                ccLbl.style.marginBottom = 0;
                ccLbl.style.paddingTop = 0;
                ccLbl.style.paddingBottom = 0;
                ccBox.Add(ccLbl);
                VisualElement ccTrack = new VisualElement();
                ccTrack.pickingMode = PickingMode.Ignore;
                ccTrack.style.position = Position.Absolute;
                ccTrack.style.left = 0;
                ccTrack.style.right = 0;
                ccTrack.style.bottom = 0;
                ccTrack.style.height = 2;
                ccTrack.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.90f);
                VisualElement ccFill = new VisualElement();
                ccFill.pickingMode = PickingMode.Ignore;
                ccFill.style.height = Length.Percent(100);
                ccFill.style.width = Length.Percent(100);
                ccFill.style.backgroundColor = Color.white;
                ccTrack.Add(ccFill);
                ccBox.Add(ccTrack);
                champRoot.Add(ccBox);

                // Left Level Shield Badge (sharp dark medallion with crisp gold border, zero XP circle)
                VisualElement lvlBox = new VisualElement();
                lvlBox.pickingMode = PickingMode.Ignore;
                lvlBox.style.width = 20;
                lvlBox.style.height = Length.Percent(100f);
                lvlBox.style.backgroundColor = new Color(0.05f, 0.07f, 0.10f, 0.98f);
                lvlBox.style.borderRightWidth = 1;
                lvlBox.style.borderRightColor = new Color(0.68f, 0.56f, 0.28f);
                lvlBox.style.alignItems = Align.Center;
                lvlBox.style.justifyContent = Justify.Center;
                Label lvlLbl = new Label("1");
                lvlLbl.pickingMode = PickingMode.Ignore;
                lvlLbl.style.fontSize = 10;
                lvlLbl.style.color = new Color(0.96f, 0.93f, 0.84f);
                lvlLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                lvlLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                lvlLbl.style.marginTop = 0;
                lvlLbl.style.marginBottom = 0;
                lvlLbl.style.paddingTop = 0;
                lvlLbl.style.paddingBottom = 0;
                lvlBox.Add(lvlLbl);
                champRoot.Add(lvlBox);

                // Right stack: 75% HP bar (~12px) + 1px divider + 25% Resource bar (4px)
                VisualElement rightBars = new VisualElement();
                rightBars.pickingMode = PickingMode.Ignore;
                rightBars.style.flexGrow = 1;
                rightBars.style.flexDirection = FlexDirection.Column;

                VisualElement hpSlot = new VisualElement();
                hpSlot.pickingMode = PickingMode.Ignore;
                hpSlot.style.flexGrow = 1;
                hpSlot.style.backgroundColor = new Color(0.03f, 0.04f, 0.06f, 0.95f);

                // Damage Trail catch-up bar (behind live HP fill)
                VisualElement trailFill = new VisualElement();
                trailFill.pickingMode = PickingMode.Ignore;
                trailFill.style.position = Position.Absolute;
                trailFill.style.left = 0;
                trailFill.style.top = 0;
                trailFill.style.bottom = 0;
                trailFill.style.width = Length.Percent(100f);
                trailFill.style.backgroundColor = new Color(0.98f, 0.94f, 0.82f, 0.92f);
                hpSlot.Add(trailFill);

                VisualElement hpFill = new VisualElement();
                hpFill.pickingMode = PickingMode.Ignore;
                hpFill.style.position = Position.Absolute;
                hpFill.style.left = 0;
                hpFill.style.top = 0;
                hpFill.style.bottom = 0;
                hpFill.style.backgroundColor = isSelf ? new Color(0.20f, 0.86f, 0.30f) : color;
                VisualElement hpGloss = new VisualElement();
                hpGloss.pickingMode = PickingMode.Ignore;
                hpGloss.style.position = Position.Absolute;
                hpGloss.style.left = 0;
                hpGloss.style.right = 0;
                hpGloss.style.top = 0;
                hpGloss.style.height = 2;
                hpGloss.style.backgroundColor = new Color(1f, 1f, 1f, 0.30f);
                hpFill.Add(hpGloss);
                hpSlot.Add(hpFill);

                // Dynamic Shield Scaling layer (light silver-white segment immediately right of HP)
                VisualElement shieldFill = new VisualElement();
                shieldFill.pickingMode = PickingMode.Ignore;
                shieldFill.style.position = Position.Absolute;
                shieldFill.style.top = 0;
                shieldFill.style.bottom = 0;
                shieldFill.style.backgroundColor = new Color(0.92f, 0.95f, 0.99f, 0.96f);
                shieldFill.style.display = DisplayStyle.None;
                hpSlot.Add(shieldFill);

                VisualElement hpTicks = new VisualElement();
                hpTicks.pickingMode = PickingMode.Ignore;
                hpTicks.style.position = Position.Absolute;
                hpTicks.style.left = 0;
                hpTicks.style.right = 0;
                hpTicks.style.top = 0;
                hpTicks.style.bottom = 0;
                hpSlot.Add(hpTicks);
                rightBars.Add(hpSlot);

                // 25% Resource bar (Mana Blue / Energy Yellow / Yasuo Flow White->Orange)
                VisualElement enSlot = new VisualElement();
                enSlot.pickingMode = PickingMode.Ignore;
                enSlot.style.height = 4;
                enSlot.style.marginTop = 1;
                enSlot.style.backgroundColor = new Color(0.03f, 0.04f, 0.06f, 0.95f);
                VisualElement enFill = new VisualElement();
                enFill.pickingMode = PickingMode.Ignore;
                enFill.style.height = Length.Percent(100);
                enFill.style.backgroundColor = new Color(0.92f, 0.94f, 0.97f);
                enSlot.Add(enFill);
                rightBars.Add(enSlot);

                champRoot.Add(rightBars);

                parts.Root = champRoot;
                parts.Fill = hpFill;
                parts.TrailFill = trailFill;
                parts.ShieldFill = shieldFill;
                parts.TickLayer = hpTicks;
                parts.EnergyFill = enFill;
                parts.CcContainer = ccBox;
                parts.CcProgressFill = ccFill;
                parts.CcLabel = ccLbl;
                parts.LevelBox = lvlBox;
                parts.LevelLabel = lvlLbl;

                (isSelf ? barLayerSelf : barLayerChampions).Add(champRoot);
                healthBars[unitId] = parts;
                return parts;
            }

            float width = 46f;
            float height = 5f;
            if (kind == UnitKind.Tower)
            {
                width = 116f;
                height = 10f;
            }
            else if (kind == UnitKind.Inhibitor)
            {
                width = 116f;
                height = 10f;
            }
            else if (kind == UnitKind.Nexus)
            {
                width = 140f;
                height = 12f;
            }
            else if (kind == UnitKind.Dummy)
            {
                width = 108f;
                height = 11f;
            }
            parts.Width = width;
            parts.Height = height;

            VisualElement root = new VisualElement();
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.width = width;
            root.style.height = height;

            VisualElement frame = new VisualElement();
            frame.pickingMode = PickingMode.Ignore;
            frame.style.position = Position.Absolute;
            frame.style.left = 0;
            frame.style.right = 0;
            frame.style.top = 0;
            frame.style.bottom = 0;
            frame.style.backgroundColor = new Color(0.02f, 0.04f, 0.06f, 0.95f);
            SetBorder(frame, 1f, new Color(0.03f, 0.04f, 0.05f, 0.98f));

            VisualElement trail = new VisualElement();
            trail.pickingMode = PickingMode.Ignore;
            trail.style.position = Position.Absolute;
            trail.style.left = 0;
            trail.style.top = 0;
            trail.style.bottom = 0;
            trail.style.width = Length.Percent(100f);
            trail.style.backgroundColor = new Color(0.98f, 0.93f, 0.80f, 0.85f);
            frame.Add(trail);

            VisualElement fill = new VisualElement();
            fill.pickingMode = PickingMode.Ignore;
            fill.style.position = Position.Absolute;
            fill.style.left = 0;
            fill.style.top = 0;
            fill.style.bottom = 0;
            fill.style.backgroundColor = color;
            VisualElement gloss = new VisualElement();
            gloss.pickingMode = PickingMode.Ignore;
            gloss.style.position = Position.Absolute;
            gloss.style.left = 0;
            gloss.style.right = 0;
            gloss.style.top = 0;
            gloss.style.height = kind == UnitKind.Minion ? 1 : 2;
            gloss.style.backgroundColor = new Color(1f, 1f, 1f, 0.28f);
            fill.Add(gloss);
            frame.Add(fill);

            VisualElement tickLayer = new VisualElement();
            tickLayer.pickingMode = PickingMode.Ignore;
            tickLayer.style.position = Position.Absolute;
            tickLayer.style.left = 0;
            tickLayer.style.right = 0;
            tickLayer.style.top = 0;
            tickLayer.style.bottom = 0;
            frame.Add(tickLayer);
            root.Add(frame);

            parts.Root = root;
            parts.Fill = fill;
            parts.TrailFill = trail;
            parts.TickLayer = tickLayer;

            if (kind == UnitKind.Tower)
            {
                // 4 golden dividers showing 5 authentic Turret Plating segments (20/40/60/80%)
                for (int p = 1; p <= 4; p++)
                {
                    VisualElement plateTick = new VisualElement();
                    plateTick.pickingMode = PickingMode.Ignore;
                    plateTick.style.position = Position.Absolute;
                    plateTick.style.left = Length.Percent(p * 20f);
                    plateTick.style.top = 0;
                    plateTick.style.bottom = 0;
                    plateTick.style.width = 2;
                    plateTick.style.backgroundColor = new Color(0.96f, 0.82f, 0.36f, 0.95f);
                    tickLayer.Add(plateTick);
                }

                // Compact Protection Shield emblem on the left of the Turret Healthbar (pure vector UI — never missing font glyph)
                VisualElement shieldBadge = new VisualElement();
                shieldBadge.pickingMode = PickingMode.Ignore;
                shieldBadge.style.position = Position.Absolute;
                shieldBadge.style.left = -16;
                shieldBadge.style.top = -2;
                shieldBadge.style.width = 14;
                shieldBadge.style.height = 14;
                shieldBadge.style.borderTopLeftRadius = 2;
                shieldBadge.style.borderTopRightRadius = 2;
                shieldBadge.style.borderBottomLeftRadius = 7;
                shieldBadge.style.borderBottomRightRadius = 7;
                shieldBadge.style.backgroundColor = new Color(0.12f, 0.20f, 0.30f, 0.96f);
                SetBorder(shieldBadge, 1.5f, new Color(0.94f, 0.80f, 0.36f));
                shieldBadge.style.alignItems = Align.Center;
                shieldBadge.style.justifyContent = Justify.Center;
                VisualElement shieldCore = new VisualElement();
                shieldCore.pickingMode = PickingMode.Ignore;
                shieldCore.style.width = 6;
                shieldCore.style.height = 6;
                shieldCore.style.borderBottomLeftRadius = 3;
                shieldCore.style.borderBottomRightRadius = 3;
                shieldCore.style.backgroundColor = new Color(0.98f, 0.86f, 0.42f);
                shieldBadge.Add(shieldCore);
                root.Add(shieldBadge);
                parts.TurretShieldIcon = shieldBadge;
            }
            else if (kind == UnitKind.Dummy)
            {
                // Compact 3-line Practice Tool Target Dummy Combat Stats Box (DPS / Tổng / Cuối) directly above bar
                VisualElement statsBox = new VisualElement();
                statsBox.pickingMode = PickingMode.Ignore;
                statsBox.style.position = Position.Absolute;
                statsBox.style.left = 6;
                statsBox.style.right = 6;
                statsBox.style.bottom = height + 3;
                statsBox.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.82f);
                statsBox.style.borderTopLeftRadius = 3;
                statsBox.style.borderTopRightRadius = 3;
                statsBox.style.borderBottomLeftRadius = 3;
                statsBox.style.borderBottomRightRadius = 3;
                statsBox.style.paddingLeft = 5;
                statsBox.style.paddingRight = 5;
                statsBox.style.paddingTop = 2;
                statsBox.style.paddingBottom = 2;
                SetBorder(statsBox, 1f, new Color(0.55f, 0.44f, 0.22f, 0.85f));
                statsBox.style.display = DisplayStyle.None;

                parts.DummyDpsLabel = MakeDummyStatLabel("DPS: 0", new Color(1.0f, 0.84f, 0.36f));
                parts.DummyTotalLabel = MakeDummyStatLabel("Tổng: 0", new Color(0.95f, 0.93f, 0.88f));
                parts.DummyLastLabel = MakeDummyStatLabel("Cuối: 0", new Color(1.0f, 0.54f, 0.32f));
                statsBox.Add(parts.DummyDpsLabel);
                statsBox.Add(parts.DummyTotalLabel);
                statsBox.Add(parts.DummyLastLabel);
                root.Add(statsBox);
                parts.DummyStatsBox = statsBox;
            }

            root.style.left = 0;
            root.style.top = 0;
            VisualElement hostLayer = (kind == UnitKind.Minion || kind == UnitKind.Ward) ? barLayerMinions : barLayerStructures;
            hostLayer.Add(root);
            healthBars[unitId] = parts;
            return parts;
        }

        private static VisualElement MakeOverlayLayer()
        {
            VisualElement layer = new VisualElement();
            layer.style.position = Position.Absolute;
            layer.style.left = 0;
            layer.style.top = 0;
            layer.style.right = 0;
            layer.style.bottom = 0;
            layer.pickingMode = PickingMode.Ignore;
            return layer;
        }

        private static Label MakeDummyStatLabel(string text, Color color)
        {
            Label lbl = new Label(text);
            lbl.pickingMode = PickingMode.Ignore;
            lbl.style.fontSize = 9;
            lbl.style.color = color;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.unityTextAlign = TextAnchor.MiddleLeft;
            lbl.style.marginTop = 0;
            lbl.style.marginBottom = 0;
            lbl.style.paddingTop = 0;
            lbl.style.paddingBottom = 0;
            lbl.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 0f, color = Color.black };
            return lbl;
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

        private void RaiseLeave()
        {
            if (LeaveRequested != null)
            {
                LeaveRequested();
            }
        }
    }
}
