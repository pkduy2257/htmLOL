using System;
using System.Collections.Generic;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Khung điều khiển ở giữa đáy màn hình theo bố cục HUD của client gốc: chân dung tướng có huy hiệu cấp và thanh kinh nghiệm; khung giữa có
    /// nội tại, bốn chiêu Q W E R (biểu tượng pixel, mũi tên nâng chiêu phía trên, chấm bậc phía dưới, lớp phủ hồi chiêu kèm số giây, viền vàng khi
    /// đang chờ bấm lần hai), hai phép bổ trợ D F, thanh máu và thanh năng lượng; khung phải có sáu ô đồ, ô mắt, vàng và nút cửa hàng.
    /// Rê chuột vào ô nào thì hiện hộp mô tả của ô đó. Nâng chiêu bằng mũi tên hoặc Shift + phím, không dùng Ctrl vì Ctrl+W sẽ đóng tab trình duyệt.
    /// Biểu tượng 16 x 16 điểm ảnh được phóng theo bội số nguyên (chiêu x3, phép bổ trợ và đồ x2) để từng điểm ảnh vuông vắn.
    /// </summary>
    public sealed class AbilityBar
    {
        private const float AbilitySize = 38f;
        private const float SmallSize = 25f;
        private const float PortraitSize = 60f;

        private static readonly string[] Keys = new string[] { "Q", "W", "E", "R" };
        private static readonly int[] MaxRanks = new int[] { 5, 5, 5, 3 };
        private static readonly Color HealthColor = new Color(0.106f, 0.620f, 0.243f); // #1B9E3E matte emerald
        private static readonly Color EnergyColor = new Color(0.94f, 0.8f, 0.25f);

        /// <summary>Authentic League Yasuo Flow bar: silver-white (#C8CCD0 charging, #FFFFFF full).</summary>
        private static readonly Color FlowColor = new Color(0.784f, 0.800f, 0.816f);
        private static readonly Color ExperienceColor = new Color(0.608f, 0.302f, 1.0f); // #9B4DFF

        /// <summary>Một ô vuông của HUD: nền, lớp tranh, lớp phủ hồi chiêu và số giây, viền phủ, chữ phím.</summary>
        private sealed class Tile
        {
            public VisualElement Root;
            public VisualElement Icon;
            public VisualElement Frame;
            public VisualElement Cooldown;
            public Label CooldownText;
            public Label KeyLabel;
            public Label Count;
            public Label Fallback;
            public readonly List<VisualElement> Pips = new List<VisualElement>();
            public float LastCooldown;
            public float FullCooldown;
        }

        private readonly HudTooltip tooltip;
        private readonly Tile[] tiles = new Tile[4];
        private readonly VisualElement[] levelUpButtons = new VisualElement[4];
        private readonly Tile passive;
        private readonly Tile spellD;
        private readonly Tile spellF;
        private SummonerSpell shownSpellD = SummonerSpell.Flash;
        private SummonerSpell shownSpellF = SummonerSpell.Ignite;
        private readonly Tile ward;
        private readonly Tile[] itemTiles = new Tile[ItemCatalog.InventorySlots];
        private readonly VisualElement portrait;
        private readonly VisualElement deathPortraitOverlay;
        private readonly Label deathTimerLabel;
        private readonly Label levelBadge;
        private readonly VisualElement experienceFill;
        private readonly VisualElement healthFill;
        private readonly Label healthText;
        private readonly Label healthRegenText;
        private readonly VisualElement energyFill;
        private readonly Label energyText;
        private readonly Label goldText;
        private readonly VisualElement keystone;
        private readonly Label statAd;
        private readonly Label statAp;
        private readonly Label statArmor;
        private readonly Label statMr;
        private readonly Label statAs;
        private readonly Label statCrit;
        private readonly Label statAh;
        private readonly Label statMs;
        private readonly VisualElement extendedStatsPanel;
        private readonly Label extHpRegen;
        private readonly VisualElement extResourceCell;
        private readonly Label extResourceRegen;
        private readonly Label extLethality;
        private readonly Label extArmorPen;
        private readonly Label extLifesteal;
        private readonly Label extOmnivamp;
        private readonly Label extRange;
        private readonly Label extTenacity;
        private bool extendedStatsPinned;
        private bool extendedStatsHeld;
        private readonly Label sideSlotValue;
        private readonly VisualElement buffRow;
        private readonly VisualElement buffPassiveIcon;
        private readonly Label buffPassiveCount;
        private readonly VisualElement buffUltTile;
        private readonly VisualElement buffUltIcon;
        private readonly VisualElement buffFountainTile;
        private readonly VisualElement buffRuneTile;
        private readonly VisualElement buffRuneIcon;
        private readonly VisualElement recallChannelWrap;
        private readonly VisualElement recallChannelFill;
        private readonly Label recallChannelText;
        private readonly byte[] ranks = new byte[4];
        private readonly byte[] inventory = new byte[ItemCatalog.InventorySlots];
        private ChampionId champion = ChampionId.None;
        private RunePage keystonePage;
        private int level = 1;

        // Dirty-check caches to eliminate redundant UI Toolkit text/layout writes at 30 Hz
        private int lastHealthCeil = int.MinValue;
        private int lastMaxHealthCeil = int.MinValue;
        private int lastHealthPermille = -1;
        private int lastResourceFloor = int.MinValue;
        private int lastMaxResourceFloor = int.MinValue;
        private int lastResourcePermille = -1;
        private int lastResourceVisualMode = -1; // 0=dead, 1=flowCharge, 2=flowFull, 3=energy, 4=mana
        private int lastGoldShown = int.MinValue;
        private int lastLevelShown = int.MinValue;
        private int lastXpPermille = -1;
        private int lastCsShown = int.MinValue;
        private int lastWardChargesShown = int.MinValue;
        private int lastBuffTopPx = int.MinValue;
        private int lastFlowPctShown = int.MinValue;
        private int lastStatsHash = int.MinValue;
        private readonly int[] lastSlotIconVariant = new int[4] { -1, -1, -1, -1 };

        public AbilityBar(HudTooltip tooltip)
        {
            this.tooltip = tooltip;

            // Dải ngang suốt chiều rộng màn hình, đặt SÁT ĐÁY (bottom: 0) khớp 1:1 ảnh HUD chuẩn LMHT.
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.bottom = 0;
            Root.style.left = 0;
            Root.style.right = 0;
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.justifyContent = Justify.Center;
            Root.style.alignItems = Align.FlexEnd;
            Root.pickingMode = PickingMode.Ignore;

            // Ngọc chủ đạo: ẩn tách rời bên ngoài (đã hiển thị gọn trong dải Buff chuẩn LMHT).
            keystone = PixelIcons.Box(null, SmallSize);
            keystone.pickingMode = PickingMode.Ignore;
            keystone.style.display = DisplayStyle.None;
            Root.Add(keystone);

            // Sculpted stepped League of Legends bottom HUD console matching official 1280x720 proportions 1:1:
            // [Stats Panel] -> [Sculpted Portrait Ring + Purple XP Arc] -> [Center Ability Frame] -> [Inventory + Gold] -> [Right Side Slot]
            VisualElement console = new VisualElement();
            console.AddToClassList("hud-console");

            // ----- 1. Left Stats Panel (exact Riot 2x4 order: AD/AP, AR/MR, AS/AH, CR/MS) -----
            VisualElement statsPanel = new VisualElement();
            statsPanel.AddToClassList("hud-stats-panel");
            RiotHudArt.Apply(statsPanel, "hud_stats_frame");
            statsPanel.Add(BuildStatRow("stat_ad", "AD", out statAd, "stat_ap", "AP", out statAp));
            statsPanel.Add(BuildStatRow("stat_ar", "AR", out statArmor, "stat_mr", "MR", out statMr));
            statsPanel.Add(BuildStatRow("stat_as", "AS", out statAs, "stat_ah", "AH", out statAh));
            statsPanel.Add(BuildStatRow("stat_crit", "CR", out statCrit, "stat_ms", "MS", out statMs));
            console.Add(statsPanel);

            // Extended 8-stat drawer toggled via holding [C] or clicking the helmet icon beside portrait.
            // Uses 3-layer 45-degree beveled Hextech frame (#091428 backplate + brass bevel) and 8 crisp 16x16 icons (32x32 source).
            extendedStatsPanel = new VisualElement();
            extendedStatsPanel.pickingMode = PickingMode.Ignore;
            extendedStatsPanel.style.position = Position.Absolute;
            extendedStatsPanel.style.left = -168;
            extendedStatsPanel.style.bottom = 0;
            extendedStatsPanel.style.width = 166;
            extendedStatsPanel.style.height = 80;
            extendedStatsPanel.style.justifyContent = Justify.Center;
            extendedStatsPanel.style.paddingLeft = 10;
            extendedStatsPanel.style.paddingRight = 8;
            extendedStatsPanel.style.paddingTop = 4;
            extendedStatsPanel.style.paddingBottom = 4;
            extendedStatsPanel.style.backgroundColor = Color.clear;
            extendedStatsPanel.style.backgroundImage = new StyleBackground(HextechHudArt.ExtendedStatsFrame());
            extendedStatsPanel.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            extendedStatsPanel.style.display = DisplayStyle.None;
            VisualElement extRow0 = new VisualElement();
            extRow0.style.flexDirection = FlexDirection.Row;
            extRow0.style.justifyContent = Justify.SpaceBetween;
            extRow0.style.marginBottom = 2;
            extRow0.pickingMode = PickingMode.Ignore;
            extRow0.Add(BuildExtCell("hp5", "Hồi Máu / 5s", out extHpRegen));
            extResourceCell = BuildExtCell("en5", "Hồi Năng lượng / 5s", out extResourceRegen);
            extRow0.Add(extResourceCell);
            extendedStatsPanel.Add(extRow0);
            extendedStatsPanel.Add(BuildExtRow("lethality", "Sát Lực", out extLethality, "arpen", "Xuyên Giáp %", out extArmorPen));
            extendedStatsPanel.Add(BuildExtRow("lifesteal", "Hút Máu", out extLifesteal, "omnivamp", "Hút Máu Toàn Phần", out extOmnivamp));
            extendedStatsPanel.Add(BuildExtRow("range", "Tầm Đánh", out extRange, "tenacity", "Kháng Hiệu Ứng", out extTenacity));
            console.Add(extendedStatsPanel);

            // ----- 2. Oversized Sculpted Portrait Ring + Curved 3-Button Arc + Purple XP Arc -----
            VisualElement portraitSpacer = new VisualElement();
            portraitSpacer.style.width = 66;
            portraitSpacer.style.height = 1;
            portraitSpacer.pickingMode = PickingMode.Ignore;
            console.Add(portraitSpacer);

            VisualElement portraitCluster = new VisualElement();
            portraitCluster.style.position = Position.Absolute;
            portraitCluster.style.left = 100;
            portraitCluster.style.bottom = 0;
            portraitCluster.style.flexDirection = FlexDirection.Row;
            portraitCluster.style.alignItems = Align.FlexEnd;
            portraitCluster.pickingMode = PickingMode.Ignore;

            // Exact 161:151 aspect ratio of authentic Riot hud_portrait_ring -> 86x81 px (crisp 1:1 1280x720 scale)
            VisualElement portraitHolder = new VisualElement();
            portraitHolder.style.width = 86;
            portraitHolder.style.height = 81;
            portraitHolder.pickingMode = PickingMode.Position;

            // Authentic curved 3-button toggle arc hugging the bottom-left edge of the portrait ring
            VisualElement leftArc = new VisualElement();
            leftArc.style.position = Position.Absolute;
            leftArc.style.left = -13;
            leftArc.style.bottom = 1;
            leftArc.style.width = 43;
            leftArc.style.height = 46;
            RiotHudArt.Apply(leftArc, "hud_portrait_arc_3btn", ScaleMode.ScaleToFit);
            leftArc.RegisterCallback<ClickEvent>(evt =>
            {
                extendedStatsPinned = !extendedStatsPinned;
                RefreshExtendedStatsVisibility();
            });
            VisualElement helmIcon = new VisualElement();
            helmIcon.pickingMode = PickingMode.Ignore;
            helmIcon.style.position = Position.Absolute;
            helmIcon.style.left = 3;
            helmIcon.style.top = 5;
            helmIcon.style.width = 12;
            helmIcon.style.height = 12;
            RiotHudArt.Apply(helmIcon, "hud_btn_stats_helm", ScaleMode.ScaleToFit);
            leftArc.Add(helmIcon);
            VisualElement runeBtnIcon = new VisualElement();
            runeBtnIcon.pickingMode = PickingMode.Ignore;
            runeBtnIcon.style.position = Position.Absolute;
            runeBtnIcon.style.left = 12;
            runeBtnIcon.style.top = 18;
            runeBtnIcon.style.width = 11;
            runeBtnIcon.style.height = 11;
            RiotHudArt.Apply(runeBtnIcon, "hud_btn_runes_blue", ScaleMode.ScaleToFit);
            leftArc.Add(runeBtnIcon);
            VisualElement masteryBtnIcon = new VisualElement();
            masteryBtnIcon.pickingMode = PickingMode.Ignore;
            masteryBtnIcon.style.position = Position.Absolute;
            masteryBtnIcon.style.left = 23;
            masteryBtnIcon.style.top = 30;
            masteryBtnIcon.style.width = 10;
            masteryBtnIcon.style.height = 10;
            RiotHudArt.Apply(masteryBtnIcon, "hud_btn_mastery_red", ScaleMode.ScaleToFit);
            leftArc.Add(masteryBtnIcon);
            portraitHolder.Add(leftArc);

            // Circular champion portrait centered pixel-accurately inside the 161x151 hud_portrait_ring hole
            VisualElement portraitFrame = new VisualElement();
            portraitFrame.style.position = Position.Absolute;
            portraitFrame.style.left = 8;
            portraitFrame.style.top = 9;
            portraitFrame.style.width = 60;
            portraitFrame.style.height = 60;
            portraitFrame.style.borderTopLeftRadius = 30;
            portraitFrame.style.borderTopRightRadius = 30;
            portraitFrame.style.borderBottomLeftRadius = 30;
            portraitFrame.style.borderBottomRightRadius = 30;
            portraitFrame.style.overflow = Overflow.Hidden;
            portraitFrame.style.backgroundColor = new Color(0.02f, 0.05f, 0.08f);
            portrait = PixelIcons.Box(null, 60f);
            portraitFrame.Add(portrait);
            deathPortraitOverlay = new VisualElement();
            deathPortraitOverlay.pickingMode = PickingMode.Ignore;
            deathPortraitOverlay.style.position = Position.Absolute;
            deathPortraitOverlay.style.left = 0;
            deathPortraitOverlay.style.right = 0;
            deathPortraitOverlay.style.top = 0;
            deathPortraitOverlay.style.bottom = 0;
            deathPortraitOverlay.style.backgroundColor = new Color(0.06f, 0.04f, 0.05f, 0.74f);
            deathPortraitOverlay.style.alignItems = Align.Center;
            deathPortraitOverlay.style.justifyContent = Justify.Center;
            deathPortraitOverlay.style.display = DisplayStyle.None;
            deathTimerLabel = UiFactory.Label(string.Empty, "hud-cooldown-text");
            deathTimerLabel.pickingMode = PickingMode.Ignore;
            deathTimerLabel.style.fontSize = 20;
            deathTimerLabel.style.color = new Color(1.0f, 0.34f, 0.30f);
            deathPortraitOverlay.Add(deathTimerLabel);
            portraitFrame.Add(deathPortraitOverlay);
            portraitHolder.Add(portraitFrame);

            // Authentic curved purple XP bar nestled inside the right arc of the portrait ring
            VisualElement xpTrack = new VisualElement();
            xpTrack.style.position = Position.Absolute;
            xpTrack.style.right = 2;
            xpTrack.style.top = 6;
            xpTrack.style.width = 16;
            xpTrack.style.height = 60;
            xpTrack.style.overflow = Overflow.Hidden;
            xpTrack.pickingMode = PickingMode.Ignore;
            experienceFill = new VisualElement();
            experienceFill.style.position = Position.Absolute;
            experienceFill.style.left = 0;
            experienceFill.style.right = 0;
            experienceFill.style.bottom = 0;
            experienceFill.style.height = Length.Percent(28f);
            experienceFill.style.overflow = Overflow.Hidden;
            experienceFill.pickingMode = PickingMode.Ignore;
            VisualElement xpArcImg = new VisualElement();
            xpArcImg.style.position = Position.Absolute;
            xpArcImg.style.left = 0;
            xpArcImg.style.right = 0;
            xpArcImg.style.bottom = 0;
            xpArcImg.style.height = 60;
            RiotHudArt.Apply(xpArcImg, "hud_xp_purple");
            xpArcImg.pickingMode = PickingMode.Ignore;
            experienceFill.Add(xpArcImg);
            xpTrack.Add(experienceFill);
            portraitHolder.Add(xpTrack);

            // Official sculpted brass portrait bezel overlay (with circular level socket at cx=62, cy=66)
            VisualElement ringOverlay = new VisualElement();
            ringOverlay.style.position = Position.Absolute;
            ringOverlay.style.left = 0;
            ringOverlay.style.top = 0;
            ringOverlay.style.right = 0;
            ringOverlay.style.bottom = 0;
            ringOverlay.pickingMode = PickingMode.Ignore;
            RiotHudArt.Apply(ringOverlay, "hud_portrait_ring");
            portraitHolder.Add(ringOverlay);

            // Level number dead-centered directly inside the sculpted medallion socket of hud_portrait_ring (22x22 crisp brass badge)
            levelBadge = UiFactory.Label("1", "hud-level-badge");
            levelBadge.pickingMode = PickingMode.Ignore;
            levelBadge.style.position = Position.Absolute;
            levelBadge.style.left = 51;
            levelBadge.style.top = 55;
            levelBadge.style.right = StyleKeyword.Auto;
            levelBadge.style.bottom = StyleKeyword.Auto;
            levelBadge.style.width = 22;
            levelBadge.style.height = 22;
            levelBadge.style.backgroundColor = Color.clear;
            levelBadge.style.borderTopWidth = 0;
            levelBadge.style.borderBottomWidth = 0;
            levelBadge.style.borderLeftWidth = 0;
            levelBadge.style.borderRightWidth = 0;
            levelBadge.style.fontSize = 11.5f;
            levelBadge.style.color = new Color(0.941f, 0.902f, 0.824f); // #F0E6D2
            portraitHolder.Add(levelBadge);

            portraitCluster.Add(portraitHolder);

            // ----- 3. Center Sculpted Ability Frame (official hud_ability_frame) -----
            VisualElement center = new VisualElement();
            center.AddToClassList("hud-ability-frame");
            RiotHudArt.Apply(center, "hud_ability_frame");

            // Authentic League active Buff Bar perched directly above Passive/Q/W (matching Image #2 & #4)
            buffRow = new VisualElement();
            buffRow.AddToClassList("hud-buff-row");
            buffRow.pickingMode = PickingMode.Ignore;

            VisualElement buffPassiveTile = BuildBuffTile(false, out buffPassiveIcon, out buffPassiveCount);
            buffRow.Add(buffPassiveTile);

            buffUltTile = BuildBuffTile(true, out buffUltIcon, out _);
            buffRow.Add(buffUltTile);

            VisualElement fountainIcon;
            buffFountainTile = BuildBuffTile(false, out fountainIcon, out _);
            RiotHudArt.Apply(fountainIcon, "hud_recall_blue", ScaleMode.ScaleToFit);
            buffRow.Add(buffFountainTile);

            buffRuneTile = BuildBuffTile(false, out buffRuneIcon, out _);
            RiotHudArt.Apply(buffRuneIcon, "stat_ms", ScaleMode.ScaleToFit);
            buffRow.Add(buffRuneTile);
            center.Add(buffRow);

            // Authentic League Recall Channeling Bar (8.0s blue progress bar directly above ability bar)
            recallChannelWrap = new VisualElement();
            recallChannelWrap.pickingMode = PickingMode.Ignore;
            recallChannelWrap.style.position = Position.Absolute;
            recallChannelWrap.style.left = 24;
            recallChannelWrap.style.right = 24;
            recallChannelWrap.style.top = -48;
            recallChannelWrap.style.height = 16;
            recallChannelWrap.style.backgroundColor = new Color(0.02f, 0.05f, 0.10f, 0.94f);
            recallChannelWrap.style.borderTopWidth = 1;
            recallChannelWrap.style.borderBottomWidth = 1;
            recallChannelWrap.style.borderLeftWidth = 1;
            recallChannelWrap.style.borderRightWidth = 1;
            recallChannelWrap.style.borderTopColor = new Color(0.78f, 0.64f, 0.34f);
            recallChannelWrap.style.borderBottomColor = new Color(0.46f, 0.36f, 0.18f);
            recallChannelWrap.style.borderLeftColor = new Color(0.56f, 0.44f, 0.22f);
            recallChannelWrap.style.borderRightColor = new Color(0.56f, 0.44f, 0.22f);
            recallChannelWrap.style.overflow = Overflow.Hidden;
            recallChannelWrap.style.display = DisplayStyle.None;
            recallChannelFill = new VisualElement();
            recallChannelFill.pickingMode = PickingMode.Ignore;
            recallChannelFill.style.position = Position.Absolute;
            recallChannelFill.style.left = 0;
            recallChannelFill.style.top = 0;
            recallChannelFill.style.bottom = 0;
            recallChannelFill.style.width = Length.Percent(100f);
            recallChannelFill.style.backgroundColor = new Color(0.18f, 0.72f, 0.96f, 0.92f);
            recallChannelWrap.Add(recallChannelFill);
            recallChannelText = UiFactory.Label("BIẾN VỀ 8.0s", "hud-bar-text");
            recallChannelText.pickingMode = PickingMode.Ignore;
            recallChannelText.style.fontSize = 9;
            recallChannelWrap.Add(recallChannelText);
            center.Add(recallChannelWrap);

            VisualElement abilityRow = new VisualElement();
            abilityRow.style.flexDirection = FlexDirection.Row;
            abilityRow.style.alignItems = Align.FlexEnd;
            abilityRow.style.marginTop = -19;
            abilityRow.pickingMode = PickingMode.Ignore;

            passive = CreateTile(SmallSize, string.Empty);
            passive.Root.style.marginRight = 4;
            passive.Root.style.marginBottom = 4;
            tooltip.Attach(passive.Root, PassiveTooltip);
            abilityRow.Add(passive.Root);

            for (int index = 0; index < 4; index++)
            {
                VisualElement column = new VisualElement();
                column.style.alignItems = Align.Center;
                column.style.marginRight = 3;
                column.pickingMode = PickingMode.Ignore;

                AbilitySlot captured = (AbilitySlot)index;
                VisualElement levelUp = BuildLevelUpButton(captured);
                levelUpButtons[index] = levelUp;
                column.Add(levelUp);

                Tile tile = CreateTile(AbilitySize, Keys[index]);
                // Số tầng cộng dồn ở góc ô (Tụ Bão và tầng sát thương E của Yasuo); trống với các tướng khác.
                tile.Count = BuildCornerLabel();
                tile.Root.Add(tile.Count);
                tiles[index] = tile;
                string hoveredKey = Keys[index];
                tooltip.Attach(tile.Root, () => AbilityTooltips.Ability(champion, captured, ranks[(int)captured]));
                AttachHoverRange(tile.Root, hoveredKey);
                column.Add(tile.Root);

                VisualElement pips = new VisualElement();
                pips.AddToClassList("hud-pips");
                pips.pickingMode = PickingMode.Ignore;
                for (int rank = 0; rank < MaxRanks[index]; rank++)
                {
                    VisualElement pip = new VisualElement();
                    pip.AddToClassList("hud-pip");
                    pip.pickingMode = PickingMode.Ignore;
                    pips.Add(pip);
                    tile.Pips.Add(pip);
                }
                column.Add(pips);
                abilityRow.Add(column);
            }

            // Hai phép bổ trợ do người chơi chọn ở phòng chờ; trước khi có gói chỉ số đầu tiên hiện mặc định Tốc Biến và Thiêu Đốt (xem ShowSummoners).
            spellD = CreateTile(SmallSize, "D");
            spellD.Root.style.marginLeft = 3;
            spellD.Root.style.marginRight = 3;
            spellD.Root.style.marginBottom = 5;
            PixelIcons.Apply(spellD.Icon, PixelIcons.Summoner(shownSpellD));
            tooltip.Attach(spellD.Root, SpellDTooltip);
            AttachHoverRange(spellD.Root, "D");
            abilityRow.Add(spellD.Root);

            spellF = CreateTile(SmallSize, "F");
            spellF.Root.style.marginBottom = 5;
            PixelIcons.Apply(spellF.Icon, PixelIcons.Summoner(shownSpellF));
            tooltip.Attach(spellF.Root, SpellFTooltip);
            AttachHoverRange(spellF.Root, "F");
            abilityRow.Add(spellF.Root);
            center.Add(abilityRow);

            VisualElement healthBar = BuildBar(13f, HealthColor, null, out healthFill, out healthText);
            healthFill.style.backgroundColor = Color.clear;
            healthFill.style.backgroundImage = new StyleBackground(HextechHudArt.HealthBarEmerald());
            healthFill.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            healthRegenText = UiFactory.Label("+1.5", "hud-bar-regen");
            healthRegenText.pickingMode = PickingMode.Ignore;
            healthBar.Add(healthRegenText);
            center.Add(healthBar);
            VisualElement energyBar = BuildBar(10f, EnergyColor, "hud_bar_energy", out energyFill, out energyText);
            center.Add(energyBar);
            console.Add(center);

            // ----- 4. Right Sculpted Inventory Frame + Official Gold Shop Bar -----
            VisualElement right = new VisualElement();
            right.AddToClassList("hud-inventory-frame");
            RiotHudArt.Apply(right, "hud_inventory_frame");
            VisualElement bagRow = new VisualElement();
            bagRow.style.flexDirection = FlexDirection.Row;
            bagRow.pickingMode = PickingMode.Ignore;

            VisualElement grid = new VisualElement();
            grid.pickingMode = PickingMode.Ignore;
            for (int line = 0; line < 2; line++)
            {
                VisualElement itemRow = new VisualElement();
                itemRow.style.flexDirection = FlexDirection.Row;
                itemRow.pickingMode = PickingMode.Ignore;
                for (int column = 0; column < 3; column++)
                {
                    int slot = line * 3 + column;
                    Tile itemTile = CreateTile(SmallSize, ShopPanel.SlotKey(slot));
                    PinKeyTopLeft(itemTile.KeyLabel);
                    itemTile.Root.style.marginRight = 2;
                    itemTile.Root.style.marginBottom = 2;
                    itemTile.Count = BuildCornerLabel();
                    itemTile.Root.Add(itemTile.Count);
                    itemTile.Fallback = BuildFallbackLabel();
                    itemTile.Root.Insert(1, itemTile.Fallback);
                    itemTiles[slot] = itemTile;
                    tooltip.Attach(itemTile.Root, () => ItemTooltip(slot));
                    int capturedSlot = slot;
                    itemTile.Root.RegisterCallback<ClickEvent>(evt => RaiseItemActivated(capturedSlot));
                    itemRow.Add(itemTile.Root);
                }
                grid.Add(itemRow);
            }
            bagRow.Add(grid);

            VisualElement wardCol = new VisualElement();
            wardCol.pickingMode = PickingMode.Ignore;
            ward = CreateTile(SmallSize, "4");
            PinKeyTopLeft(ward.KeyLabel);
            ward.Count = BuildCornerLabel();
            ward.Root.Add(ward.Count);
            PixelIcons.Apply(ward.Icon, PixelIcons.Ward());
            ward.Root.style.marginLeft = 3;
            tooltip.Attach(ward.Root, WardTooltip);
            AttachHoverRange(ward.Root, "M");
            wardCol.Add(ward.Root);

            // Official round luminous-blue Recall orb button nestled into the bottom-right circular socket
            Button recallBtn = new Button(RaiseRecall);
            recallBtn.text = string.Empty;
            recallBtn.AddToClassList("hud-recall-orb");
            RiotHudArt.Apply(recallBtn, "hud_recall_blue", ScaleMode.ScaleToFit);
            Label recallKey = UiFactory.Label("B", "hud-key");
            recallKey.pickingMode = PickingMode.Ignore;
            recallBtn.Add(recallKey);
            tooltip.Attach(recallBtn, RecallTooltip);
            wardCol.Add(recallBtn);
            bagRow.Add(wardCol);
            right.Add(bagRow);

            // Authentic Hextech dark bronze-black Gold/Shop Bar (#1E2328 -> #0E1318, antique brass bevel, gold coin + #F0E6D2 text)
            VisualElement goldRow = new VisualElement();
            goldRow.AddToClassList("hud-gold-bar");
            goldRow.style.marginTop = 3;
            goldRow.style.backgroundColor = Color.clear;
            goldRow.style.backgroundImage = new StyleBackground(HextechHudArt.GoldBarHextech());
            goldRow.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            goldRow.tooltip = "Mở Cửa Hàng Trang Bị (P)";
            goldRow.RegisterCallback<ClickEvent>(evt => RaiseShop());
            VisualElement goldCoinIcon = new VisualElement();
            goldCoinIcon.pickingMode = PickingMode.Ignore;
            goldCoinIcon.style.width = 14;
            goldCoinIcon.style.height = 14;
            goldCoinIcon.style.marginLeft = 5;
            goldCoinIcon.style.marginRight = 2;
            goldCoinIcon.style.flexShrink = 0;
            RiotHudArt.Apply(goldCoinIcon, "icon_gold", ScaleMode.ScaleToFit);
            goldRow.Add(goldCoinIcon);
            goldText = UiFactory.Label("0", "hud-gold-text");
            goldText.pickingMode = PickingMode.Ignore;
            goldText.style.flexGrow = 1;
            goldText.style.unityTextAlign = TextAnchor.MiddleCenter;
            goldText.style.paddingRight = 14;
            goldRow.Add(goldText);
            right.Add(goldRow);
            console.Add(right);

            // Right side wing hidden by default to match clean standard League bottom HUD (Image #2 & #4)
            VisualElement rightWing = new VisualElement();
            rightWing.AddToClassList("hud-right-wing");
            rightWing.style.display = DisplayStyle.None;
            sideSlotValue = UiFactory.Label("0", "hud-wing-val");
            rightWing.Add(sideSlotValue);
            console.Add(rightWing);

            // Add portraitCluster LAST so it paints on top of both statsPanel and the left cutout of abilityFrame.
            console.Add(portraitCluster);
            Root.Add(console);
        }

        public VisualElement Root { get; }

        public event Action<AbilitySlot> LevelUpRequested;

        public event Action ShopRequested;

        public event Action RecallRequested;

        public event Action<string> SpellHoverChanged;

        /// <summary>
        /// Báo tướng đang chơi: đổi chân dung và biểu tượng chiêu. Gọi mỗi khung hình cũng được vì chỉ làm việc khi tướng đổi.
        /// </summary>
        public void SetChampion(ChampionId value)
        {
            if (value == champion)
            {
                return;
            }
            champion = value;
            PixelIcons.Apply(portrait, PixelIcons.Portrait(champion));
            PixelIcons.Apply(passive.Icon, PixelIcons.Passive(champion));
            PixelIcons.Apply(buffPassiveIcon, PixelIcons.Passive(champion));
            PixelIcons.Apply(buffUltIcon, PixelIcons.Ability(champion, AbilitySlot.R));
            for (int index = 0; index < 4; index++)
            {
                lastSlotIconVariant[index] = 0;
                PixelIcons.Apply(tiles[index].Icon, PixelIcons.Ability(champion, (AbilitySlot)index, 0));
            }
        }

        /// <summary>
        /// Hiện hộp mô tả của một ô như khi rê chuột vào, dùng cho kiểm thử ngầm và chụp màn hình: Q, W, E, R, P (nội tại), D, F, M (mắt)
        /// hoặc số 1 đến 6 cho ô đồ; khóa khác thì ẩn hộp.
        /// </summary>
        public void ShowTooltipFor(string key)
        {
            VisualElement anchor = null;
            TooltipContent content = null;
            for (int index = 0; index < 4; index++)
            {
                if (key == Keys[index])
                {
                    anchor = tiles[index].Root;
                    content = AbilityTooltips.Ability(champion, (AbilitySlot)index, ranks[index]);
                }
            }
            if (key == "P")
            {
                anchor = passive.Root;
                content = PassiveTooltip();
            }
            else if (key == "D")
            {
                anchor = spellD.Root;
                content = SpellDTooltip();
            }
            else if (key == "F")
            {
                anchor = spellF.Root;
                content = SpellFTooltip();
            }
            else if (key == "M")
            {
                anchor = ward.Root;
                content = WardTooltip();
            }
            else if (key.Length == 1 && key[0] >= '1' && key[0] <= '6')
            {
                int slot = key[0] - '1';
                anchor = itemTiles[slot].Root;
                content = ItemTooltip(slot);
            }

            if (anchor != null && content != null)
            {
                tooltip.Show(anchor, content);
                RaiseSpellHover(key);
            }
            else
            {
                tooltip.Hide(null);
                RaiseSpellHover(string.Empty);
            }
        }

        /// <summary>Thanh máu có số của tướng mình: máu hiện tại trên máu tối đa (có dirty-check chống layout thrashing).</summary>
        public void ShowHealth(float health, float maxHealth)
        {
            float ratio = 0f;
            if (maxHealth > 0f)
            {
                ratio = Mathf.Clamp01(health / maxHealth);
            }
            int permille = Mathf.RoundToInt(ratio * 1000f);
            if (permille != lastHealthPermille)
            {
                lastHealthPermille = permille;
                healthFill.style.width = Length.Percent(ratio * 100f);
            }
            int hpInt = Mathf.CeilToInt(health);
            int maxInt = Mathf.CeilToInt(maxHealth);
            if (hpInt != lastHealthCeil || maxInt != lastMaxHealthCeil)
            {
                lastHealthCeil = hpInt;
                lastMaxHealthCeil = maxInt;
                healthText.text = hpInt + " / " + maxInt;
            }
        }

        /// <summary>Displays the equipped Keystone inside the authentic League buff strip (never detached outside the console).</summary>
        public void SetKeystone(RunePage page)
        {
            keystonePage = page;
            keystone.style.display = DisplayStyle.None;
            if (buffRuneIcon == null)
            {
                return;
            }
            if (page == null)
            {
                buffRuneTile.style.display = DisplayStyle.None;
                return;
            }
            PixelIcons.Apply(buffRuneIcon, PixelIcons.Rune(page.Runes[0]));
            buffRuneTile.style.display = DisplayStyle.Flex;
        }

        public void Show(ChampionStatsSnapshot me)
        {
            level = me.Level;
            if (me.Level != lastLevelShown)
            {
                lastLevelShown = me.Level;
                levelBadge.text = NumberStringCache.Int(me.Level);
            }
            float previous = 0f;
            if (me.Level > 1)
            {
                previous = LaneEconomy.ExperienceForNextLevel(me.Level - 1);
            }
            float needed = me.ExperienceForNextLevel - previous;
            float experienceRatio = 1f;
            if (me.Level < LaneEconomy.MaxLevel && needed > 0f)
            {
                experienceRatio = Mathf.Clamp01((me.Experience - previous) / needed);
            }
            // Show subtle minimum purple arc glow even right after leveling up, matching League's purple XP rail.
            int xpPermille = Mathf.RoundToInt(Mathf.Max(experienceRatio, 0.24f) * 1000f);
            if (xpPermille != lastXpPermille)
            {
                lastXpPermille = xpPermille;
                experienceFill.style.height = Length.Percent(xpPermille * 0.1f);
            }
            if (me.Gold != lastGoldShown)
            {
                lastGoldShown = me.Gold;
                goldText.text = NumberStringCache.Int(me.Gold);
            }
            if (sideSlotValue != null && me.CreepScore != lastCsShown)
            {
                lastCsShown = me.CreepScore;
                sideSlotValue.text = NumberStringCache.Int(me.CreepScore);
            }

            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                inventory[slot] = me.Inventory[slot];
                ShowItem(itemTiles[slot], me.Inventory[slot], me.InventoryCounts[slot]);
                float itemCd = (me.Inventory[slot] == 51) ? me.YoumuuCooldown : 0f;
                ShowCooldown(itemTiles[slot], itemCd);
            }

            // Mathematical invariant: total illuminated skill rank pips NEVER exceed ChampionLevel,
            // and R level-up chevron MUST activate at levels 6, 11, 16 whenever unspent points exist.
            int totalLearnedRanks = me.AbilityRanks[0] + me.AbilityRanks[1] + me.AbilityRanks[2] + me.AbilityRanks[3];
            int remainingPipBudget = Mathf.Max(0, me.Level);
            for (int index = 0; index < 4; index++)
            {
                int rank = Mathf.Min((int)me.AbilityRanks[index], remainingPipBudget);
                remainingPipBudget = Mathf.Max(0, remainingPipBudget - rank);
                ranks[index] = (byte)rank;
                Tile tile = tiles[index];
                tile.Icon.style.opacity = IconOpacity(rank > 0);
                bool isRecast = (me.RecastMask & (1 << index)) != 0;
                int iconVariant = (champion == ChampionId.Yasuo && index == (int)AbilitySlot.Q)
                    ? (me.WindStacks >= YasuoKit.QMaxStacks ? 1 : 0)
                    : (isRecast ? 1 : 0);
                if (iconVariant != lastSlotIconVariant[index])
                {
                    lastSlotIconVariant[index] = iconVariant;
                    PixelIcons.Apply(tile.Icon, PixelIcons.Ability(champion, (AbilitySlot)index, iconVariant));
                }
                bool isYasuoQ3Ready = champion == ChampionId.Yasuo && index == (int)AbilitySlot.Q && iconVariant == 1;
                tile.Frame.EnableInClassList("hud-tile-frame--recast", isRecast && !isYasuoQ3Ready);
                tile.Frame.EnableInClassList("hud-tile-frame--q3-ready", isYasuoQ3Ready);
                if (isYasuoQ3Ready)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);
                    Color glowCol = Color.Lerp(new Color(0.46f, 0.88f, 1.0f, 0.96f), new Color(0.96f, 0.92f, 0.62f, 1.0f), pulse * 0.45f);
                    tile.Frame.style.borderTopColor = glowCol;
                    tile.Frame.style.borderBottomColor = glowCol;
                    tile.Frame.style.borderLeftColor = glowCol;
                    tile.Frame.style.borderRightColor = glowCol;
                }
                else if (tile.Frame.style.borderTopColor.keyword != StyleKeyword.Null)
                {
                    tile.Frame.style.borderTopColor = StyleKeyword.Null;
                    tile.Frame.style.borderBottomColor = StyleKeyword.Null;
                    tile.Frame.style.borderLeftColor = StyleKeyword.Null;
                    tile.Frame.style.borderRightColor = StyleKeyword.Null;
                }
                for (int pip = 0; pip < tile.Pips.Count; pip++)
                {
                    tile.Pips[pip].EnableInClassList("hud-pip--on", pip < rank);
                }
                ShowCooldown(tile, me.AbilityCooldowns[index]);
                tile.Count.text = StackText(index, me);

                bool canLevel = me.UnspentSkillPoints > 0
                    && totalLearnedRanks < me.Level
                    && rank < LeeSinKit.MaxRankAt((AbilitySlot)index, me.Level);
                if (canLevel)
                {
                    levelUpButtons[index].style.visibility = Visibility.Visible;
                }
                else
                {
                    levelUpButtons[index].style.visibility = Visibility.Hidden;
                }
            }

            ShowSummoners(me);
            UpdateStatsPanel(me);
            UpdateBuffBar(me);
            // Ô mắt không có hồi chiêu: hiện số mắt còn lại ở góc ô, mờ đi khi hết mắt.
            if (me.WardCharges != lastWardChargesShown)
            {
                lastWardChargesShown = me.WardCharges;
                ward.Count.text = me.WardCharges.ToString();
                ward.Icon.style.opacity = IconOpacity(me.WardCharges > 0);
            }

            float ratio = 0f;
            int resFloor;
            int maxResFloor;
            int visualMode;
            if (champion == ChampionId.Yasuo)
            {
                // Authentic League Yasuo Flow bar: silver-white (#C8CCD0) while charging, bright white (#FFFFFF) when full; #3A3F47 when dead
                ratio = Mathf.Clamp01(me.Flow / YasuoKit.MaxFlow);
                bool flowFull = me.Flow >= 99.5f;
                visualMode = isPlayerDead ? 0 : (flowFull ? 2 : 1);
                resFloor = Mathf.FloorToInt(me.Flow);
                maxResFloor = Mathf.RoundToInt(YasuoKit.MaxFlow);
            }
            else
            {
                if (me.MaxEnergy > 0f)
                {
                    ratio = Mathf.Clamp01(me.Energy / me.MaxEnergy);
                }
                bool isEnergyChamp = (champion == ChampionId.LeeSin || champion == ChampionId.Zed || champion == ChampionId.None);
                visualMode = isPlayerDead ? 0 : (isEnergyChamp ? 3 : 4);
                resFloor = Mathf.FloorToInt(me.Energy);
                maxResFloor = Mathf.FloorToInt(me.MaxEnergy);
            }

            if (visualMode != lastResourceVisualMode)
            {
                lastResourceVisualMode = visualMode;
                if (visualMode == 0)
                {
                    energyFill.style.backgroundImage = StyleKeyword.None;
                    energyFill.style.backgroundColor = new Color(0.227f, 0.247f, 0.278f);
                }
                else if (visualMode == 1)
                {
                    energyFill.style.backgroundColor = Color.clear;
                    energyFill.style.backgroundImage = new StyleBackground(HextechHudArt.FlowBarSilver());
                    energyFill.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                }
                else if (visualMode == 2)
                {
                    energyFill.style.backgroundColor = Color.clear;
                    energyFill.style.backgroundImage = new StyleBackground(HextechHudArt.FlowBarFull());
                    energyFill.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                }
                else if (visualMode == 3)
                {
                    energyFill.style.backgroundColor = Color.clear;
                    RiotHudArt.Apply(energyFill, "hud_bar_energy");
                }
                else
                {
                    energyFill.style.backgroundColor = Color.clear;
                    RiotHudArt.Apply(energyFill, "hud_bar_mana");
                }
            }

            if (resFloor != lastResourceFloor || maxResFloor != lastMaxResourceFloor)
            {
                lastResourceFloor = resFloor;
                lastMaxResourceFloor = maxResFloor;
                energyText.text = resFloor + " / " + maxResFloor;
            }
            int resPermille = Mathf.RoundToInt(ratio * 1000f);
            if (resPermille != lastResourcePermille)
            {
                lastResourcePermille = resPermille;
                energyFill.style.width = Length.Percent(ratio * 100f);
            }
        }

        /// <summary>Đặt biểu tượng, hộp mô tả và hồi chiêu của hai ô phép bổ trợ theo phép tướng mình đang mang (gói chỉ số báo mã phép của ô D và F).</summary>
        private void ShowSummoners(ChampionStatsSnapshot me)
        {
            SummonerSpell newD = (SummonerSpell)me.SpellD;
            SummonerSpell newF = (SummonerSpell)me.SpellF;
            if (SummonerKit.IsValidPair(newD, newF))
            {
                if (newD != shownSpellD)
                {
                    shownSpellD = newD;
                    ResetSummonerTile(spellD, newD);
                }
                if (newF != shownSpellF)
                {
                    shownSpellF = newF;
                    ResetSummonerTile(spellF, newF);
                }
            }
            ShowCooldown(spellD, CooldownOf(me, shownSpellD));
            ShowCooldown(spellF, CooldownOf(me, shownSpellF));
        }

        private static void ResetSummonerTile(Tile tile, SummonerSpell spell)
        {
            PixelIcons.Apply(tile.Icon, PixelIcons.Summoner(spell));
            tile.LastCooldown = 0f;
            tile.FullCooldown = 0f;
        }

        private static float CooldownOf(ChampionStatsSnapshot me, SummonerSpell spell)
        {
            if (spell == SummonerSpell.Heal)
            {
                return me.HealCooldown;
            }
            if (spell == SummonerSpell.Ignite)
            {
                return me.IgniteCooldown;
            }
            return me.FlashCooldown;
        }

        private static VisualElement BuildBuffTile(bool cyanAccent, out VisualElement icon, out Label count)
        {
            VisualElement tile = new VisualElement();
            tile.AddToClassList("hud-buff-tile");
            if (cyanAccent)
            {
                tile.AddToClassList("hud-buff-tile--cyan");
            }
            tile.pickingMode = PickingMode.Ignore;

            icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.position = Position.Absolute;
            icon.style.left = 1;
            icon.style.top = 1;
            icon.style.right = 1;
            icon.style.bottom = 1;
            icon.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            tile.Add(icon);

            count = new Label(string.Empty);
            count.pickingMode = PickingMode.Ignore;
            count.style.position = Position.Absolute;
            count.style.left = 0;
            count.style.right = 1;
            count.style.bottom = 0;
            count.style.fontSize = 7;
            count.style.unityTextAlign = TextAnchor.LowerRight;
            count.style.color = Color.white;
            count.style.unityFontStyleAndWeight = FontStyle.Bold;
            count.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), blurRadius = 0f, color = Color.black };
            count.style.marginTop = 0;
            count.style.marginBottom = 0;
            count.style.paddingTop = 0;
            count.style.paddingBottom = 0;
            tile.Add(count);
            return tile;
        }

        private void UpdateBuffBar(ChampionStatsSnapshot me)
        {
            if (buffRow == null) return;
            // Shift buff bar cleanly above level-up arrows whenever skill points are unspent so they never collide.
            int desiredTop = me.UnspentSkillPoints > 0 ? -36 : -21;
            if (desiredTop != lastBuffTopPx)
            {
                lastBuffTopPx = desiredTop;
                buffRow.style.top = desiredTop;
            }

            if (champion == ChampionId.Yasuo)
            {
                int flowPct = Mathf.FloorToInt(me.Flow);
                if (flowPct != lastFlowPctShown)
                {
                    lastFlowPctShown = flowPct;
                    buffPassiveCount.text = flowPct > 0 ? flowPct.ToString() : string.Empty;
                }
            }
            else if (lastFlowPctShown != -1)
            {
                lastFlowPctShown = -1;
                buffPassiveCount.text = string.Empty;
            }

            bool ultReady = me.AbilityRanks[3] > 0 && me.AbilityCooldowns[3] <= 0.05f;
            buffUltTile.style.display = ultReady ? DisplayStyle.Flex : DisplayStyle.None;
            buffFountainTile.style.display = me.CanShop ? DisplayStyle.Flex : DisplayStyle.None;

            if (keystonePage != null)
            {
                PixelIcons.Apply(buffRuneIcon, PixelIcons.Rune(keystonePage.Runes[0]));
            }
            buffRuneTile.style.display = DisplayStyle.Flex;
        }

        /// <summary>Số tầng cộng dồn hiện ở góc ô chiêu: Tụ Bão ở Q và sát thương cộng thêm ở E của Yasuo; ô khác và tướng khác để trống.</summary>
        private string StackText(int slot, ChampionStatsSnapshot me)
        {
            if (champion != ChampionId.Yasuo)
            {
                return string.Empty;
            }
            if (slot == (int)AbilitySlot.Q && me.WindStacks > 0)
            {
                return me.WindStacks.ToString();
            }
            if (slot == (int)AbilitySlot.E && me.SweepStacks > 0)
            {
                return me.SweepStacks.ToString();
            }
            return string.Empty;
        }

        private static float IconOpacity(bool available)
        {
            if (available)
            {
                return 1f;
            }
            return 0.38f;
        }

        private void ShowItem(Tile tile, byte itemId, byte count)
        {
            ItemDefinition item = ItemCatalog.Find(itemId);
            if (item == null)
            {
                PixelIcons.Apply(tile.Icon, null);
                tile.Fallback.text = string.Empty;
                tile.Count.text = string.Empty;
                return;
            }
            Texture2D icon = PixelIcons.Item(itemId);
            PixelIcons.Apply(tile.Icon, icon);
            if (icon == null)
            {
                tile.Fallback.text = RunePanel.RuneInitials(item.Name);
            }
            else
            {
                tile.Fallback.text = string.Empty;
            }
            if (count > 1 || itemId == ItemCatalog.RefillablePotionId)
            {
                tile.Count.text = count.ToString();
                tile.Icon.style.opacity = (itemId == ItemCatalog.RefillablePotionId && count == 0) ? 0.38f : 1f;
            }
            else
            {
                tile.Count.text = string.Empty;
                tile.Icon.style.opacity = 1f;
            }
        }

        /// <summary>
        /// Lớp phủ hồi chiêu: gói trạng thái chỉ cho thời gian còn lại, nên lấy mốc lớn nhất từ lúc vừa dùng chiêu
        /// (thời gian còn lại tăng vọt) làm toàn bộ thời gian hồi để tính tỉ lệ.
        /// </summary>
        private static void ShowCooldown(Tile tile, float remaining)
        {
            if (remaining > tile.LastCooldown + 0.05f)
            {
                tile.FullCooldown = remaining;
            }
            tile.LastCooldown = remaining;

            if (remaining <= 0f || tile.FullCooldown <= 0f)
            {
                tile.Cooldown.style.height = 0;
                tile.CooldownText.text = string.Empty;
                return;
            }
            float ratio = Mathf.Clamp01(remaining / tile.FullCooldown);
            tile.Cooldown.style.height = Length.Percent(ratio * 100f);
            if (remaining < 1f)
            {
                tile.CooldownText.text = NumberStringCache.Tenths(remaining);
            }
            else
            {
                tile.CooldownText.text = NumberStringCache.Int(Mathf.CeilToInt(remaining));
            }
        }

        // ----- Dựng các phần tử -----

        private static VisualElement Fill()
        {
            VisualElement element = new VisualElement();
            element.pickingMode = PickingMode.Ignore;
            element.style.position = Position.Absolute;
            element.style.left = 0;
            element.style.right = 0;
            element.style.top = 0;
            element.style.bottom = 0;
            return element;
        }

        private static Tile CreateTile(float size, string key)
        {
            Tile tile = new Tile();
            tile.Root = new VisualElement();
            tile.Root.AddToClassList("hud-tile");
            tile.Root.style.width = size;
            tile.Root.style.height = size;
            tile.Root.style.backgroundImage = new StyleBackground(HextechHudArt.RecessedSlotBg());
            tile.Root.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;

            tile.Icon = Fill();
            tile.Root.Add(tile.Icon);

            tile.Cooldown = new VisualElement();
            tile.Cooldown.AddToClassList("hud-cooldown");
            tile.Cooldown.pickingMode = PickingMode.Ignore;
            tile.Cooldown.style.height = 0;
            tile.Root.Add(tile.Cooldown);

            tile.CooldownText = UiFactory.Label(string.Empty, "hud-cooldown-text");
            tile.CooldownText.pickingMode = PickingMode.Ignore;
            if (size < 40f)
            {
                tile.CooldownText.style.fontSize = 13;
            }
            tile.Root.Add(tile.CooldownText);

            tile.Frame = Fill();
            tile.Frame.AddToClassList("hud-tile-frame");
            tile.Root.Add(tile.Frame);

            if (key.Length > 0)
            {
                tile.KeyLabel = UiFactory.Label(key, "hud-key");
                tile.KeyLabel.pickingMode = PickingMode.Ignore;
                tile.Root.Add(tile.KeyLabel);
            }
            return tile;
        }

        /// <summary>Chữ viết tắt giữa ô, dùng khi một món chưa có biểu tượng pixel.</summary>
        private static Label BuildFallbackLabel()
        {
            Label label = UiFactory.Label(string.Empty, null);
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0;
            label.style.right = 0;
            label.style.top = 0;
            label.style.bottom = 0;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.fontSize = 11;
            label.style.color = new Color(0.94f, 0.9f, 0.78f);
            return label;
        }

        /// <summary>Số đếm nhỏ ở góc dưới-bên phải ô (số bình máu xếp chồng, số sạc mắt) — tách rõ phím tắt ở góc trên/dưới-trái.</summary>
        private static Label BuildCornerLabel()
        {
            Label label = UiFactory.Label(string.Empty, "hud-key");
            label.pickingMode = PickingMode.Ignore;
            label.style.width = StyleKeyword.Auto;
            label.style.height = StyleKeyword.Auto;
            label.style.left = StyleKeyword.Auto;
            label.style.right = 1;
            label.style.top = StyleKeyword.Auto;
            label.style.bottom = 1;
            label.style.fontSize = 9;
            label.style.unityTextAlign = TextAnchor.LowerRight;
            label.style.color = new Color(1f, 0.96f, 0.78f);
            label.style.backgroundColor = new Color(0.02f, 0.04f, 0.06f, 0.78f);
            label.style.borderTopWidth = 0;
            label.style.borderRightWidth = 0;
            label.style.paddingLeft = 2;
            label.style.paddingRight = 2;
            return label;
        }

        /// <summary>Official Riot glowing brass Level-Up chevron attached cleanly to the top rim of each ability tile.</summary>
        private VisualElement BuildLevelUpButton(AbilitySlot slot)
        {
            VisualElement button = new VisualElement();
            button.AddToClassList("hud-levelup");
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.style.visibility = Visibility.Hidden;
            button.style.width = 30;
            button.style.height = 17;
            button.style.alignSelf = Align.Center;
            button.style.marginBottom = 1;
            button.style.backgroundColor = Color.clear;
            button.style.borderTopWidth = 0;
            button.style.borderBottomWidth = 0;
            button.style.borderLeftWidth = 0;
            button.style.borderRightWidth = 0;
            RiotHudArt.Apply(button, "hud_levelup_btn", ScaleMode.ScaleToFit);

            button.RegisterCallback<ClickEvent>(evt => RaiseLevelUp(slot));
            return button;
        }

        private static VisualElement BuildBar(float height, Color fillColor, string barTextureName, out VisualElement fill, out Label text)
        {
            VisualElement bar = new VisualElement();
            bar.AddToClassList("hud-bar");
            bar.style.height = height;
            bar.pickingMode = PickingMode.Ignore;
            fill = new VisualElement();
            fill.AddToClassList("hud-bar-fill");
            Texture2D barTex = RiotHudArt.Get(barTextureName);
            if (barTex != null)
            {
                fill.style.backgroundColor = Color.clear;
                fill.style.backgroundImage = new StyleBackground(barTex);
                fill.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            }
            else
            {
                fill.style.backgroundColor = fillColor;
            }
            fill.pickingMode = PickingMode.Ignore;
            bar.Add(fill);
            text = UiFactory.Label(string.Empty, "hud-bar-text");
            text.pickingMode = PickingMode.Ignore;
            if (height < 16f)
            {
                text.style.fontSize = 10;
            }
            bar.Add(text);
            return bar;
        }

        // ----- Nội dung hộp mô tả -----

        private TooltipContent PassiveTooltip()
        {
            return AbilityTooltips.Passive(champion);
        }

        private TooltipContent SpellDTooltip()
        {
            return AbilityTooltips.Summoner(shownSpellD, "D", level);
        }

        private TooltipContent SpellFTooltip()
        {
            return AbilityTooltips.Summoner(shownSpellF, "F", level);
        }

        private TooltipContent WardTooltip()
        {
            return AbilityTooltips.Ward();
        }

        private TooltipContent ItemTooltip(int slot)
        {
            ItemDefinition item = ItemCatalog.Find(inventory[slot]);
            if (item == null)
            {
                return null;
            }
            return ShopPanel.Tooltip(item);
        }

        private TooltipContent KeystoneTooltip()
        {
            if (keystonePage == null)
            {
                return null;
            }
            RuneDefinition rune = RuneCatalog.Find(keystonePage.Runes[0]);
            if (rune == null)
            {
                return null;
            }
            TooltipContent content = new TooltipContent();
            content.Icon = PixelIcons.Rune(rune.Id);
            content.Title = rune.Name + " (" + RuneCatalog.TreeName(rune.TreeId) + ")";
            content.Body = rune.Description;
            return content;
        }

        private void RaiseLevelUp(AbilitySlot slot)
        {
            if (LevelUpRequested != null)
            {
                LevelUpRequested(slot);
            }
        }

        private void RaiseShop()
        {
            if (ShopRequested != null)
            {
                ShopRequested();
            }
        }

        private void RaiseRecall()
        {
            if (RecallRequested != null)
            {
                RecallRequested();
            }
        }

        private void RaiseSpellHover(string key)
        {
            if (SpellHoverChanged != null)
            {
                SpellHoverChanged(key);
            }
        }

        private void AttachHoverRange(VisualElement element, string key)
        {
            element.RegisterCallback<PointerEnterEvent>(evt => RaiseSpellHover(key));
            element.RegisterCallback<PointerLeaveEvent>(evt => RaiseSpellHover(string.Empty));
        }

        private static VisualElement BuildStatRow(string iconA, string fallbackA, out Label valA, string iconB, string fallbackB, out Label valB)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("hud-stat-row");
            row.pickingMode = PickingMode.Ignore;
            row.Add(BuildStatCell(iconA, fallbackA, out valA));
            row.Add(BuildStatCell(iconB, fallbackB, out valB));
            return row;
        }

        private static VisualElement BuildStatCell(string iconName, string fallbackTag, out Label val)
        {
            VisualElement cell = new VisualElement();
            cell.AddToClassList("hud-stat-cell");
            cell.pickingMode = PickingMode.Ignore;
            Texture2D iconTex = RiotHudArt.Get(iconName);
            if (iconTex != null)
            {
                VisualElement icon = new VisualElement();
                icon.pickingMode = PickingMode.Ignore;
                icon.style.width = 11;
                icon.style.height = 11;
                icon.style.marginRight = 3;
                icon.style.backgroundImage = new StyleBackground(iconTex);
                icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                cell.Add(icon);
            }
            else
            {
                Label t = UiFactory.Label(fallbackTag, "hud-stat-tag");
                t.pickingMode = PickingMode.Ignore;
                cell.Add(t);
            }
            val = UiFactory.Label("0", "hud-stat-val");
            val.pickingMode = PickingMode.Ignore;
            cell.Add(val);
            return cell;
        }

        public event Action<int> ItemActivated;

        private void RaiseItemActivated(int slot)
        {
            if (ItemActivated != null)
            {
                ItemActivated(slot);
            }
        }

        private bool isPlayerDead;

        /// <summary>
        /// Displays the red/dark respawn countdown directly over the circular champion portrait while dead,
        /// hides HP regen text (+2.0), darkens the Flow/Resource bar to #3A3F47, and dims Q/W/E/R/D/F tiles.
        /// </summary>
        public void ShowDeathTimer(bool dead, float remainingSeconds)
        {
            isPlayerDead = dead;
            if (deathPortraitOverlay == null) return;
            if (healthRegenText != null)
            {
                healthRegenText.style.display = dead ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (spellD != null) spellD.Icon.style.opacity = dead ? 0.36f : 1f;
            if (spellF != null) spellF.Icon.style.opacity = dead ? 0.36f : 1f;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] != null && tiles[i].Icon != null)
                {
                    tiles[i].Icon.style.opacity = dead ? 0.36f : IconOpacity(ranks[i] > 0);
                }
            }
            if (!dead)
            {
                deathPortraitOverlay.style.display = DisplayStyle.None;
                return;
            }
            deathPortraitOverlay.style.display = DisplayStyle.Flex;
            deathTimerLabel.text = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds)).ToString();
            if (energyFill != null)
            {
                lastResourceVisualMode = 0;
                energyFill.style.backgroundImage = StyleKeyword.None;
                energyFill.style.backgroundColor = new Color(0.227f, 0.247f, 0.278f);
            }
        }

        /// <summary>Updates the 8.0s Recall channeling progress bar perched directly above the ability bar.</summary>
        public void ShowRecallProgress(bool recalling, float remainingSeconds)
        {
            if (recallChannelWrap == null) return;
            if (!recalling || remainingSeconds <= 0.02f)
            {
                recallChannelWrap.style.display = DisplayStyle.None;
                return;
            }
            recallChannelWrap.style.display = DisplayStyle.Flex;
            float frac = Mathf.Clamp01(remainingSeconds / 8.0f);
            recallChannelFill.style.width = Length.Percent(frac * 100f);
            recallChannelText.text = "BIẾN VỀ   " + remainingSeconds.ToString("0.0") + "s";
        }

        /// <summary>Toggles the extended 8-stat drawer while holding the [C] key (authentic LoL).</summary>
        public void SetExtendedStatsHeld(bool held)
        {
            if (extendedStatsHeld == held) return;
            extendedStatsHeld = held;
            RefreshExtendedStatsVisibility();
        }

        private void RefreshExtendedStatsVisibility()
        {
            if (extendedStatsPanel == null) return;
            extendedStatsPanel.style.display = (extendedStatsHeld || extendedStatsPinned)
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        private static void PinKeyTopLeft(Label keyLabel)
        {
            if (keyLabel == null) return;
            keyLabel.style.top = 1;
            keyLabel.style.left = 2;
            keyLabel.style.bottom = StyleKeyword.Auto;
            keyLabel.style.right = StyleKeyword.Auto;
            keyLabel.style.width = StyleKeyword.Auto;
            keyLabel.style.height = StyleKeyword.Auto;
            keyLabel.style.fontSize = 8;
            keyLabel.style.color = new Color(0.62f, 0.588f, 0.510f); // muted antique bronze-gray (#9E9682) without box
            keyLabel.style.backgroundColor = Color.clear;
            keyLabel.style.borderTopWidth = 0;
            keyLabel.style.borderRightWidth = 0;
            keyLabel.style.borderBottomWidth = 0;
            keyLabel.style.borderLeftWidth = 0;
        }

        private static VisualElement BuildExtRow(string iconKeyA, string tipA, out Label valA, string iconKeyB, string tipB, out Label valB)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.marginBottom = 2;
            row.pickingMode = PickingMode.Ignore;
            row.Add(BuildExtCell(iconKeyA, tipA, out valA));
            row.Add(BuildExtCell(iconKeyB, tipB, out valB));
            return row;
        }

        private static VisualElement BuildExtCell(string iconKey, string tip, out Label val)
        {
            VisualElement cell = new VisualElement();
            cell.style.flexDirection = FlexDirection.Row;
            cell.style.alignItems = Align.Center;
            cell.style.width = 72;
            cell.pickingMode = PickingMode.Ignore;
            cell.tooltip = tip;

            VisualElement icon = new VisualElement();
            icon.pickingMode = PickingMode.Ignore;
            icon.style.width = 16;
            icon.style.height = 16;
            icon.style.marginRight = 4;
            icon.style.flexShrink = 0;
            Texture2D iconTex = HextechHudArt.ExtendedStatIcon(iconKey);
            if (iconTex != null)
            {
                icon.style.backgroundImage = new StyleBackground(iconTex);
                icon.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            cell.Add(icon);

            val = UiFactory.Label("0", "hud-stat-val");
            val.style.fontSize = 9.5f;
            val.pickingMode = PickingMode.Ignore;
            cell.Add(val);
            return cell;
        }

        private void UpdateStatsPanel(ChampionStatsSnapshot me)
        {
            ChampionId c = champion == ChampionId.None ? ChampionId.LeeSin : champion;
            int hash = ((int)c * 397) ^ (me.Level * 31) ^ (me.CritChancePercent * 17);
            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                hash = (hash * 31) ^ me.Inventory[slot];
            }
            if (hash == lastStatsHash)
            {
                return;
            }
            lastStatsHash = hash;
            UnitStats baseStats = StatsCatalog.ForChampion(c, Mathf.Max(1, me.Level));
            float bonusAd = 0f;
            float baseAdPct = 0f;
            float bonusArmor = 0f;
            float bonusMr = 0f;
            float bonusAsRatio = 0f;
            float bonusAh = 0f;
            float bonusMs = 0f;
            float bonusMsPct = 0f;
            float lethality = 0f;
            float armorPenPct = 0f;
            float lifesteal = 0f;
            float omnivamp = 0f;
            for (int slot = 0; slot < ItemCatalog.InventorySlots; slot++)
            {
                ItemDefinition item = ItemCatalog.Find(me.Inventory[slot]);
                if (item == null || item.IsConsumable) continue;
                bonusAd += item.AttackDamage;
                if (item.BaseAdPercentBonus > baseAdPct) baseAdPct = item.BaseAdPercentBonus;
                bonusArmor += item.Armor;
                bonusMr += item.MagicResist;
                bonusAsRatio += item.AttackSpeedRatio;
                bonusAh += item.AbilityHaste;
                bonusMs += item.MoveSpeed;
                bonusMsPct += item.MoveSpeedPercent;
                lethality += item.Lethality;
                if (item.ArmorPenetrationPercent > armorPenPct) armorPenPct = item.ArmorPenetrationPercent;
                lifesteal += item.Lifesteal;
                omnivamp += item.Omnivamp;
            }
            bonusAd += baseStats.BaseAttackDamage * baseAdPct;
            statAd.text = Mathf.RoundToInt(baseStats.AttackDamage + bonusAd).ToString();
            statAp.text = "0";
            statArmor.text = Mathf.RoundToInt(baseStats.Armor + bonusArmor).ToString();
            statMr.text = Mathf.RoundToInt(baseStats.MagicResist + bonusMr).ToString();
            float effectiveAs = c == ChampionId.Yasuo
                ? baseStats.AttackSpeed + YasuoKit.AttackSpeedRatio * bonusAsRatio
                : baseStats.AttackSpeed * (1f + bonusAsRatio);
            statAs.text = effectiveAs.ToString("0.00");
            statCrit.text = me.CritChancePercent + "%";
            statAh.text = Mathf.RoundToInt(bonusAh).ToString();
            statMs.text = Mathf.RoundToInt(StatsCatalog.ApplyMoveSpeedSoftCaps((baseStats.MoveSpeed + bonusMs) * (1f + bonusMsPct))).ToString();
            if (healthRegenText != null)
            {
                healthRegenText.text = "+" + baseStats.HealthRegenPerSecond.ToString("0.0");
            }
            if (extHpRegen != null)
            {
                extHpRegen.text = (baseStats.HealthRegenPerSecond * 5f).ToString("0.0");
                // Hide EN/5 completely for resourceless/Flow champions like Yasuo (no mana/energy regen per 5s)
                if (extResourceCell != null)
                {
                    extResourceCell.style.visibility = c == ChampionId.Yasuo ? Visibility.Hidden : Visibility.Visible;
                }
                extResourceRegen.text = c == ChampionId.Yasuo ? string.Empty : "50";
                extLethality.text = Mathf.RoundToInt(lethality).ToString();
                extArmorPen.text = Mathf.RoundToInt(armorPenPct * 100f) + "%";
                extLifesteal.text = Mathf.RoundToInt(lifesteal * 100f) + "%";
                extOmnivamp.text = Mathf.RoundToInt(omnivamp * 100f) + "%";
                extRange.text = Mathf.RoundToInt(baseStats.AttackRange).ToString();
                extTenacity.text = "0%";
            }
        }

        private static TooltipContent RecallTooltip()
        {
            TooltipContent content = new TooltipContent();
            content.Title = "Biến Về [B]";
            content.Cost = "Vận sức 8 giây";
            content.Cooldown = "Hồi chiêu 0 giây";
            content.Body = "Dịch chuyển tức thời về Bệ Đá Cổ sau 8 giây để hồi đầy máu và mua trang bị. Chịu sát thương hoặc di chuyển sẽ hủy biến về.";
            return content;
        }
    }
}
