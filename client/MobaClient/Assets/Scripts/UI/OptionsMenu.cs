using System;
using System.Collections.Generic;
using Moba.Client.Audio;
using Moba.Client.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Authentic 1:1 League of Legends In-Game ESC Options Menu ("TÙY CHỌN") styled in classic Hextech brass & deep obsidian.
    /// Includes all 5 official tabs (PHÍM NÓNG, ÂM THANH, HÌNH ẢNH, GIAO DIỆN, TRÒ CHƠI) plus the 4-button footer
    /// (KHÔI PHỤC MẶC ĐỊNH, ĐẦU HÀNG, THOÁT TRẬN, ĐỒNG Ý), wired live into SoundBank, MatchAtmosphere, and MatchHud.
    /// </summary>
    public sealed class OptionsMenu
    {
        private static readonly Color BgWindow = new Color(0.012f, 0.039f, 0.071f, 0.97f);
        private static readonly Color BgPanel = new Color(0.024f, 0.055f, 0.094f, 0.96f);
        private static readonly Color BgCard = new Color(0.035f, 0.071f, 0.118f, 0.92f);
        private static readonly Color BorderGoldDark = new Color(0.471f, 0.353f, 0.157f, 1f);
        private static readonly Color BorderGoldBright = new Color(0.784f, 0.667f, 0.431f, 1f);
        private static readonly Color BorderSubtle = new Color(0.220f, 0.180f, 0.102f, 0.92f);
        private static readonly Color TextPrimary = new Color(0.941f, 0.902f, 0.824f, 1f);
        private static readonly Color TextGold = new Color(0.784f, 0.667f, 0.431f, 1f);
        private static readonly Color TextMuted = new Color(0.627f, 0.608f, 0.549f, 1f);
        private static readonly Color AccentCyan = new Color(0.039f, 0.784f, 0.725f, 1f);
        private static readonly Color AccentGoldFill = new Color(0.784f, 0.643f, 0.345f, 0.92f);

        private static readonly string[] QualityNames = new string[]
        {
            "Rất Thấp", "Thấp", "Trung Bình", "Cao", "Rất Cao"
        };

        private static readonly string[] ShadowQualityNames = new string[]
        {
            "Tắt", "Thấp", "Trung Bình", "Cao", "Rất Cao"
        };

        private readonly VisualElement backdrop;
        private readonly Dictionary<string, Button> tabButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, VisualElement> tabBodies = new Dictionary<string, VisualElement>();

        // Hotkeys state
        private readonly List<Button> quickCastArrows = new List<Button>();
        private readonly bool[] quickCastEnabled = new bool[] { true, true, true, true, true, true };
        private Button quickCastAllBtn;
        private Button normalCastAllBtn;
        private Toggle indicatorToggle;
        private Toggle castOnAnotherToggle;

        // Sound controls (7 official League channels)
        private Slider masterSlider;
        private Slider musicSlider;
        private Slider sfxSlider;
        private Slider announcerSlider;
        private Slider voiceSlider;
        private Slider ambienceSlider;
        private Slider pingSlider;
        private Toggle muteAllToggle;

        // Video controls (wired live to MatchAtmosphere 4K shadows, micro-detail, SMAA, Bloom, and Custom Color Grading)
        private Slider overallQualitySlider;
        private Slider charQualitySlider;
        private Slider envQualitySlider;
        private Slider fxQualitySlider;
        private Slider shadowQualitySlider;
        private Slider colorLevelSlider;
        private Slider gammaSlider;
        private Slider brightnessSlider;
        private Slider contrastSlider;
        private Toggle colorblindToggle;
        private Toggle hideEyeCandyToggle;
        private Toggle antiAliasingToggle;
        private Toggle vsyncToggle;

        // Interface controls (wired live to MatchHud scaling)
        private Slider hudScaleSlider;
        private Slider minimapScaleSlider;
        private Slider chatScaleSlider;
        private Toggle showHealthBarsToggle;
        private Toggle showChampNamesToggle;
        private Toggle showCooldownTimerToggle;
        private Toggle showManaCostToggle;
        private Toggle minimapRightToggle;
        private Toggle chatTimestampsToggle;

        // Game controls
        private Slider mouseSpeedSlider;
        private Slider camMouseSpeedSlider;
        private Slider camKeySpeedSlider;
        private Toggle autoAttackToggle;
        private Toggle attackMoveCursorToggle;
        private Toggle lockCameraToggle;
        private Toggle screenShakeToggle;

        private string currentTab = "hotkeys";
        private bool suppressSync;

        public event Action<float> HudScaleChanged;
        public event Action<float> MinimapScaleChanged;
        public event Action<bool> CameraLockChanged;
        public event Action<bool> ColorblindModeChanged;
        public event Action SurrenderRequested;
        public event Action LeaveRequested;

        public VisualElement Root { get; }

        public bool IsOpen
        {
            get { return Root.style.display == DisplayStyle.Flex; }
        }

        /// <summary>Returns whether Quick Cast is currently enabled for slotIndex (0=Q, 1=W, 2=E, 3=R, 4=D, 5=F).</summary>
        public bool IsQuickCastEnabled(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= quickCastEnabled.Length)
            {
                return true;
            }
            return quickCastEnabled[slotIndex];
        }

        public OptionsMenu()
        {
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.left = 0;
            Root.style.right = 0;
            Root.style.top = 0;
            Root.style.bottom = 0;
            Root.style.alignItems = Align.Center;
            Root.style.justifyContent = Justify.Center;
            Root.style.display = DisplayStyle.None;

            backdrop = new VisualElement();
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.004f, 0.016f, 0.032f, 0.62f);
            Root.Add(backdrop);

            // Outer Hextech brass frame
            VisualElement window = new VisualElement();
            window.style.width = 768;
            window.style.height = 516;
            window.style.backgroundColor = BgWindow;
            SetBorder(window, 2f, BorderGoldDark);
            window.style.flexDirection = FlexDirection.Column;
            Root.Add(window);

            // Inner thin gilded hairline rim
            VisualElement innerRim = new VisualElement();
            innerRim.style.flexGrow = 1;
            innerRim.style.marginLeft = 2;
            innerRim.style.marginRight = 2;
            innerRim.style.marginTop = 2;
            innerRim.style.marginBottom = 2;
            SetBorder(innerRim, 1f, new Color(0.784f, 0.667f, 0.431f, 0.35f));
            innerRim.style.flexDirection = FlexDirection.Column;
            window.Add(innerRim);

            BuildHeader(innerRim);

            // Middle content: Left navigation rail + Right tab viewport
            VisualElement middle = new VisualElement();
            middle.style.flexGrow = 1;
            middle.style.flexDirection = FlexDirection.Row;
            middle.style.overflow = Overflow.Hidden;
            innerRim.Add(middle);

            VisualElement navRail = new VisualElement();
            navRail.style.width = 164;
            navRail.style.backgroundColor = new Color(0.008f, 0.028f, 0.052f, 0.98f);
            navRail.style.borderRightWidth = 1;
            navRail.style.borderRightColor = BorderGoldDark;
            navRail.style.paddingTop = 10;
            navRail.style.paddingBottom = 10;
            middle.Add(navRail);

            VisualElement contentHost = new VisualElement();
            contentHost.style.flexGrow = 1;
            contentHost.style.backgroundColor = BgPanel;
            contentHost.style.paddingLeft = 16;
            contentHost.style.paddingRight = 16;
            contentHost.style.paddingTop = 12;
            contentHost.style.paddingBottom = 10;
            middle.Add(contentHost);

            suppressSync = true;
            AddTab(navRail, contentHost, "hotkeys", "PHÍM NÓNG", BuildHotkeysTab());
            AddTab(navRail, contentHost, "sound", "ÂM THANH", BuildSoundTab());
            AddTab(navRail, contentHost, "video", "HÌNH ẢNH", BuildVideoTab());
            AddTab(navRail, contentHost, "interface", "GIAO DIỆN", BuildInterfaceTab());
            AddTab(navRail, contentHost, "game", "TRÒ CHƠI", BuildGameTab());
            suppressSync = false;

            BuildFooter(innerRim);
            SelectTab("hotkeys");
            ApplyVideoSettingsToEngine();
        }

        public void SetOpen(bool open)
        {
            Root.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                SyncSoundFromBank();
            }
            else
            {
                SoundBank.SaveVolumes();
            }
        }

        public void Toggle()
        {
            SetOpen(!IsOpen);
        }

        public void SelectTab(string tabKey)
        {
            if (string.IsNullOrEmpty(tabKey) || !tabBodies.ContainsKey(tabKey))
            {
                tabKey = "hotkeys";
            }
            currentTab = tabKey;
            foreach (KeyValuePair<string, Button> pair in tabButtons)
            {
                bool active = pair.Key == currentTab;
                pair.Value.style.backgroundColor = active
                    ? new Color(0.118f, 0.165f, 0.212f, 0.96f)
                    : new Color(0f, 0f, 0f, 0f);
                pair.Value.style.color = active ? TextPrimary : TextGold;
                pair.Value.style.borderLeftWidth = active ? 3 : 0;
                pair.Value.style.borderLeftColor = BorderGoldBright;
            }
            foreach (KeyValuePair<string, VisualElement> pair in tabBodies)
            {
                pair.Value.style.display = pair.Key == currentTab ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public void SetCameraLockState(bool locked)
        {
            if (lockCameraToggle != null && lockCameraToggle.value != locked)
            {
                suppressSync = true;
                lockCameraToggle.value = locked;
                suppressSync = false;
            }
        }

        private void BuildHeader(VisualElement parent)
        {
            VisualElement header = new VisualElement();
            header.style.height = 42;
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.Center;
            header.style.backgroundColor = new Color(0.016f, 0.047f, 0.082f, 0.98f);
            header.style.borderBottomWidth = 1;
            header.style.borderBottomColor = BorderGoldDark;

            Label title = new Label("TÙY CHỌN");
            title.style.fontSize = 16;
            title.style.color = TextPrimary;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 2;
            header.Add(title);

            Button closeBtn = new Button(delegate { SetOpen(false); });
            closeBtn.text = "×";
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.right = 10;
            closeBtn.style.top = 7;
            closeBtn.style.width = 26;
            closeBtn.style.height = 26;
            closeBtn.style.fontSize = 16;
            closeBtn.style.color = TextGold;
            closeBtn.style.backgroundColor = new Color(0.04f, 0.08f, 0.12f, 0.95f);
            SetBorder(closeBtn, 1f, BorderGoldDark);
            SetRadius(closeBtn, 13f);
            header.Add(closeBtn);

            parent.Add(header);
        }

        private void BuildFooter(VisualElement parent)
        {
            VisualElement footer = new VisualElement();
            footer.style.height = 50;
            footer.style.flexDirection = FlexDirection.Row;
            footer.style.alignItems = Align.Center;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.paddingLeft = 14;
            footer.style.paddingRight = 14;
            footer.style.backgroundColor = new Color(0.012f, 0.036f, 0.064f, 0.98f);
            footer.style.borderTopWidth = 1;
            footer.style.borderTopColor = BorderGoldDark;

            Button resetBtn = CreateFooterButton("KHÔI PHỤC MẶC ĐỊNH", new Color(0.07f, 0.11f, 0.16f, 1f), BorderGoldDark, TextGold, ResetDefaults);
            resetBtn.style.width = 162;
            footer.Add(resetBtn);

            VisualElement rightGroup = new VisualElement();
            rightGroup.style.flexDirection = FlexDirection.Row;
            rightGroup.style.alignItems = Align.Center;

            Button surrenderBtn = CreateFooterButton("ĐẦU HÀNG", new Color(0.28f, 0.07f, 0.08f, 1f), new Color(0.68f, 0.24f, 0.22f, 1f), new Color(1f, 0.85f, 0.80f, 1f), delegate
            {
                SetOpen(false);
                if (SurrenderRequested != null) SurrenderRequested();
            });
            surrenderBtn.style.width = 108;
            surrenderBtn.style.marginRight = 8;
            rightGroup.Add(surrenderBtn);

            Button leaveBtn = CreateFooterButton("THOÁT TRẬN", new Color(0.09f, 0.13f, 0.18f, 1f), BorderGoldDark, TextPrimary, delegate
            {
                SetOpen(false);
                if (LeaveRequested != null) LeaveRequested();
            });
            leaveBtn.style.width = 114;
            leaveBtn.style.marginRight = 10;
            rightGroup.Add(leaveBtn);

            Button okBtn = CreateFooterButton("ĐỒNG Ý", new Color(0.08f, 0.24f, 0.30f, 1f), BorderGoldBright, TextPrimary, delegate
            {
                SoundBank.SaveVolumes();
                SetOpen(false);
            });
            okBtn.style.width = 112;
            rightGroup.Add(okBtn);

            footer.Add(rightGroup);
            parent.Add(footer);
        }

        private void AddTab(VisualElement navRail, VisualElement contentHost, string key, string title, VisualElement body)
        {
            Button btn = new Button(delegate { SelectTab(key); });
            btn.text = title;
            btn.style.height = 38;
            btn.style.marginBottom = 2;
            btn.style.paddingLeft = 14;
            btn.style.unityTextAlign = TextAnchor.MiddleLeft;
            btn.style.fontSize = 12;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderRightWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            navRail.Add(btn);
            tabButtons[key] = btn;

            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            StyleHextechScrollbar(scroll);
            scroll.Add(body);
            scroll.style.display = DisplayStyle.None;
            contentHost.Add(scroll);
            tabBodies[key] = scroll;
        }

        private static void StyleHextechScrollbar(ScrollView scroll)
        {
            Scroller scroller = scroll.verticalScroller;
            if (scroller == null)
            {
                return;
            }
            scroller.style.width = 10;
            scroller.style.backgroundColor = new Color(0.012f, 0.030f, 0.052f, 0.92f);
            scroller.style.borderLeftWidth = 1;
            scroller.style.borderLeftColor = BorderSubtle;
            if (scroller.lowButton != null) scroller.lowButton.style.display = DisplayStyle.None;
            if (scroller.highButton != null) scroller.highButton.style.display = DisplayStyle.None;
            VisualElement tracker = scroller.Q(null, "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(0.012f, 0.030f, 0.052f, 0.92f);
                tracker.style.borderLeftWidth = 0;
                tracker.style.borderRightWidth = 0;
            }
            VisualElement dragger = scroller.Q(null, "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.backgroundColor = BorderGoldDark;
                dragger.style.left = 1;
                dragger.style.right = 1;
                SetRadius(dragger, 3f);
            }
        }

        // ==================== TAB 1: PHÍM NÓNG (HOTKEYS) ====================

        private VisualElement BuildHotkeysTab()
        {
            VisualElement root = new VisualElement();
            root.style.flexDirection = FlexDirection.Column;

            // Top quick-cast mode bar matching official League Hotkeys layout
            VisualElement castBar = new VisualElement();
            castBar.style.flexDirection = FlexDirection.Row;
            castBar.style.justifyContent = Justify.Center;
            castBar.style.marginBottom = 12;

            quickCastAllBtn = CreateSmallToggleBtn("THI TRIỂN NHANH TẤT CẢ", true, delegate { SetAllQuickCast(true); });
            quickCastAllBtn.style.marginRight = 10;
            normalCastAllBtn = CreateSmallToggleBtn("THI TRIỂN THƯỜNG TẤT CẢ", false, delegate { SetAllQuickCast(false); });
            castBar.Add(quickCastAllBtn);
            castBar.Add(normalCastAllBtn);
            root.Add(castBar);

            // Primary abilities & summoner spells visual keycap grid (Q W E R | D F)
            VisualElement keyRow = new VisualElement();
            keyRow.style.flexDirection = FlexDirection.Row;
            keyRow.style.alignItems = Align.Center;
            keyRow.style.justifyContent = Justify.Center;
            keyRow.style.backgroundColor = BgCard;
            SetBorder(keyRow, 1f, BorderSubtle);
            keyRow.style.paddingTop = 12;
            keyRow.style.paddingBottom = 10;
            keyRow.style.marginBottom = 10;

            string[] abilityKeys = new string[] { "Q", "W", "E", "R" };
            string[] abilitySub = new string[] { "Kỹ năng 1", "Kỹ năng 2", "Kỹ năng 3", "Chiêu cuối" };
            for (int i = 0; i < 4; i++)
            {
                keyRow.Add(CreateKeycapSlot(abilityKeys[i], abilitySub[i], i, false));
            }

            VisualElement divider = new VisualElement();
            divider.style.width = 1;
            divider.style.height = 66;
            divider.style.backgroundColor = BorderGoldDark;
            divider.style.marginLeft = 12;
            divider.style.marginRight = 12;
            keyRow.Add(divider);

            keyRow.Add(CreateKeycapSlot("D", "Phép 1", 4, true));
            keyRow.Add(CreateKeycapSlot("F", "Phép 2", 5, true));
            root.Add(keyRow);

            // Item slots row (1 2 3 5 6 7 + 4 Ward + B Recall)
            VisualElement itemRow = new VisualElement();
            itemRow.style.flexDirection = FlexDirection.Row;
            itemRow.style.alignItems = Align.Center;
            itemRow.style.justifyContent = Justify.Center;
            itemRow.style.backgroundColor = BgCard;
            SetBorder(itemRow, 1f, BorderSubtle);
            itemRow.style.paddingTop = 8;
            itemRow.style.paddingBottom = 8;
            itemRow.style.marginBottom = 10;

            string[] itemKeys = new string[] { "1", "2", "3", "4", "5", "6", "7", "B" };
            string[] itemNames = new string[] { "Đồ 1", "Đồ 2", "Đồ 3", "Mắt", "Đồ 5", "Đồ 6", "Đồ 7", "Biến Về" };
            for (int i = 0; i < itemKeys.Length; i++)
            {
                VisualElement col = new VisualElement();
                col.style.alignItems = Align.Center;
                col.style.marginLeft = 4;
                col.style.marginRight = 4;
                VisualElement cap = new VisualElement();
                cap.style.width = 36;
                cap.style.height = 34;
                cap.style.backgroundColor = new Color(0.055f, 0.095f, 0.145f, 1f);
                SetBorder(cap, 1f, i == 3 ? AccentCyan : BorderGoldDark);
                cap.style.alignItems = Align.Center;
                cap.style.justifyContent = Justify.Center;
                Label kLbl = new Label(itemKeys[i]);
                kLbl.style.fontSize = 13;
                kLbl.style.color = TextPrimary;
                kLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                cap.Add(kLbl);
                col.Add(cap);

                Label sLbl = new Label(itemNames[i]);
                sLbl.style.fontSize = 9;
                sLbl.style.color = TextMuted;
                sLbl.style.marginTop = 2;
                col.Add(sLbl);
                itemRow.Add(col);
            }
            root.Add(itemRow);

            indicatorToggle = AddCheckbox(root, "Thay thế Thi Triển Nhanh bằng Thi Triển Nhanh có Chỉ Thị Tầm", true, null);
            castOnAnotherToggle = AddCheckbox(root, "Thi triển kỹ năng đã nhấn khi nhấn kỹ năng khác", true, null);

            AddSectionHeader(root, "PHÍM TẮT CHIẾN ĐẤU & GIAO TIẾP");
            AddBindingRow(root, "Nâng cấp kỹ năng (Q / W / E / R)", "Shift + Q / W / E / R");
            AddBindingRow(root, "Cửa Hàng Trang Bị", "P");
            AddBindingRow(root, "Bảng Điểm Trận Đấu", "Tab (Giữ)");
            AddBindingRow(root, "Khóa / Mở khóa Camera", "Y  /  Space");
            AddBindingRow(root, "Ping Chiến Thuật (Đang tới / Cảnh báo / Hỗ trợ / Biến mất)", "G  /  V  /  H  /  J");
            AddBindingRow(root, "Trò chuyện (Chat) / Bảng Tùy Chọn", "Enter  /  Esc");
            return root;
        }

        private VisualElement CreateKeycapSlot(string keyText, string caption, int slotIndex, bool summoner)
        {
            VisualElement col = new VisualElement();
            col.style.alignItems = Align.Center;
            col.style.marginLeft = 6;
            col.style.marginRight = 6;

            VisualElement cap = new VisualElement();
            cap.style.width = summoner ? 46 : 54;
            cap.style.height = summoner ? 46 : 54;
            cap.style.backgroundColor = new Color(0.055f, 0.105f, 0.155f, 1f);
            SetBorder(cap, 1.5f, BorderGoldBright);
            cap.style.alignItems = Align.Center;
            cap.style.justifyContent = Justify.Center;
            Label lbl = new Label(keyText);
            lbl.style.fontSize = summoner ? 18 : 22;
            lbl.style.color = TextPrimary;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            cap.Add(lbl);
            col.Add(cap);

            // Quick-cast arrow toggle pill directly beneath keycap (authentic League quick-cast chevron)
            int captured = slotIndex;
            Button qcArrow = new Button(delegate
            {
                quickCastEnabled[captured] = !quickCastEnabled[captured];
                RefreshQuickCastVisuals();
            });
            qcArrow.text = "▼";
            qcArrow.style.width = summoner ? 38 : 44;
            qcArrow.style.height = 18;
            qcArrow.style.marginTop = 4;
            qcArrow.style.fontSize = 10;
            qcArrow.style.unityFontStyleAndWeight = FontStyle.Bold;
            qcArrow.style.unityTextAlign = TextAnchor.MiddleCenter;
            qcArrow.style.paddingTop = 0;
            qcArrow.style.paddingBottom = 0;
            SetBorder(qcArrow, 1f, BorderGoldDark);
            col.Add(qcArrow);
            quickCastArrows.Add(qcArrow);

            Label sub = new Label(caption);
            sub.style.fontSize = 9;
            sub.style.color = TextMuted;
            sub.style.marginTop = 2;
            col.Add(sub);

            RefreshQuickCastVisuals();
            return col;
        }

        private void SetAllQuickCast(bool enabled)
        {
            for (int i = 0; i < quickCastEnabled.Length; i++)
            {
                quickCastEnabled[i] = enabled;
            }
            RefreshQuickCastVisuals();
        }

        private void RefreshQuickCastVisuals()
        {
            bool allOn = true;
            bool allOff = true;
            for (int i = 0; i < quickCastArrows.Count && i < quickCastEnabled.Length; i++)
            {
                bool on = quickCastEnabled[i];
                if (on) allOff = false; else allOn = false;
                Button b = quickCastArrows[i];
                b.style.backgroundColor = on ? new Color(0.08f, 0.30f, 0.34f, 1f) : new Color(0.04f, 0.06f, 0.09f, 1f);
                b.style.color = on ? AccentCyan : TextMuted;
                SetBorder(b, 1f, on ? AccentCyan : BorderSubtle);
            }
            if (quickCastAllBtn != null) StyleToggleBtn(quickCastAllBtn, allOn);
            if (normalCastAllBtn != null) StyleToggleBtn(normalCastAllBtn, allOff);
        }

        // ==================== TAB 2: ÂM THANH (SOUND) ====================

        private VisualElement BuildSoundTab()
        {
            VisualElement root = new VisualElement();
            root.style.flexDirection = FlexDirection.Column;

            AddSectionHeader(root, "ÂM LƯỢNG (CHUẨN LIÊN MINH HUYỀN THOẠI)");

            masterSlider = AddVolumeSliderRow(root, "Âm Lượng Tổng", SoundBank.MasterVolume * 100f, delegate(float v)
            {
                SoundBank.MasterVolume = v / 100f;
            });
            musicSlider = AddVolumeSliderRow(root, "Âm Lượng Nhạc Nền", 70f, null);
            sfxSlider = AddVolumeSliderRow(root, "Âm Lượng Hiệu Ứng (SFX)", SoundBank.EffectsVolume * 100f, delegate(float v)
            {
                SoundBank.EffectsVolume = v / 100f;
            });
            announcerSlider = AddVolumeSliderRow(root, "Âm Lượng Thông Báo (Announcer)", 85f, null);
            voiceSlider = AddVolumeSliderRow(root, "Âm Lượng Giọng Tướng (Voice)", SoundBank.VoiceVolume * 100f, delegate(float v)
            {
                SoundBank.VoiceVolume = v / 100f;
            });
            ambienceSlider = AddVolumeSliderRow(root, "Âm Lượng Môi Trường (Ambience)", 65f, null);
            pingSlider = AddVolumeSliderRow(root, "Âm Lượng Ping", 80f, null);

            AddSectionHeader(root, "TÙY CHỈNH ÂM THANH");
            muteAllToggle = AddCheckbox(root, "Tắt toàn bộ âm thanh trong trận", SoundBank.Muted, delegate(bool muted)
            {
                SoundBank.Muted = muted;
            });
            AddCheckbox(root, "Phát âm thanh khi trò chơi ở chế độ nền", true, null);
            AddInfoRow(root, "Chủ đề âm nhạc", "Cổ Điển (Summoner's Rift)");
            return root;
        }

        private void SyncSoundFromBank()
        {
            suppressSync = true;
            if (masterSlider != null) masterSlider.value = SoundBank.MasterVolume * 100f;
            if (sfxSlider != null) sfxSlider.value = SoundBank.EffectsVolume * 100f;
            if (voiceSlider != null) voiceSlider.value = SoundBank.VoiceVolume * 100f;
            if (muteAllToggle != null) muteAllToggle.value = SoundBank.Muted;
            suppressSync = false;
        }

        // ==================== TAB 3: HÌNH ẢNH (VIDEO) ====================

        private VisualElement BuildVideoTab()
        {
            VisualElement root = new VisualElement();
            root.style.flexDirection = FlexDirection.Column;

            AddSectionHeader(root, "HIỂN THỊ & MÀN HÌNH");
            AddInfoRow(root, "Độ Phân Giải", "1280 × 720 (WebGL HD Sắc Nét)");
            AddInfoRow(root, "Chế Độ Cửa Sổ", "Không Viền (Borderless)");
            colorblindToggle = AddCheckbox(root, "Chế độ Mù Màu (Thanh máu vàng sáng tương phản cao)", false, delegate(bool on)
            {
                if (ColorblindModeChanged != null)
                {
                    ColorblindModeChanged(on);
                }
            });
            hideEyeCandyToggle = AddCheckbox(root, "Ẩn Hiệu Ứng Phụ (Tắt Bloom & Hậu Kỳ)", false, delegate { ApplyVideoSettingsToEngine(); });

            AddSectionHeader(root, "CHẤT LƯỢNG ĐỒ HỌA & ĐỔ BÓNG TỔNG THỂ (MAX SETTING)");
            overallQualitySlider = AddDiscreteSliderRow(root, "Chất Lượng Đồ Họa Tổng Thể", 4, QualityNames, delegate(int q)
            {
                if (suppressSync) return;
                suppressSync = true;
                if (charQualitySlider != null) charQualitySlider.value = q;
                if (envQualitySlider != null) envQualitySlider.value = q;
                if (fxQualitySlider != null) fxQualitySlider.value = q;
                if (shadowQualitySlider != null) shadowQualitySlider.value = q;
                suppressSync = false;
                ApplyVideoSettingsToEngine();
            });
            charQualitySlider = AddDiscreteSliderRow(root, "Chất Lượng Nhân Vật (Model 3D)", 4, QualityNames, delegate { ApplyVideoSettingsToEngine(); });
            envQualitySlider = AddDiscreteSliderRow(root, "Chất Lượng Môi Trường (Map11 Nổi Khối)", 4, QualityNames, delegate { ApplyVideoSettingsToEngine(); });
            fxQualitySlider = AddDiscreteSliderRow(root, "Chất Lượng Hiệu Ứng (VFX Riot)", 4, QualityNames, delegate { ApplyVideoSettingsToEngine(); });
            shadowQualitySlider = AddDiscreteSliderRow(root, "Chất Lượng Đổ Bóng (4K Soft Shadows)", 4, ShadowQualityNames, delegate { ApplyVideoSettingsToEngine(); });

            AddSectionHeader(root, "MỨC ĐỘ MÀU & ÁNH SÁNG CUSTOM (CHỈ ẢNH HƯỞNG 3D)");
            float savedColorLevel = PlayerPrefs.GetFloat("Moba_ColorLevel", 50f);
            float savedGamma = PlayerPrefs.GetFloat("Moba_ColorGamma", 50f);
            float savedBrightness = PlayerPrefs.GetFloat("Moba_ColorBrightness", 50f);
            float savedContrast = PlayerPrefs.GetFloat("Moba_ColorContrast", 50f);
            colorLevelSlider = AddPercentSliderRow(root, "Mức Độ Màu (Color Level)", savedColorLevel, delegate { ApplyVideoSettingsToEngine(); });
            gammaSlider = AddPercentSliderRow(root, "Gamma", savedGamma, delegate { ApplyVideoSettingsToEngine(); });
            brightnessSlider = AddPercentSliderRow(root, "Độ Sáng (Brightness)", savedBrightness, delegate { ApplyVideoSettingsToEngine(); });
            contrastSlider = AddPercentSliderRow(root, "Độ Tương Phản (Contrast)", savedContrast, delegate { ApplyVideoSettingsToEngine(); });

            AddSectionHeader(root, "NÂNG CAO");
            AddInfoRow(root, "Giới Hạn Tốc Độ Khung Hình", "Không Giới Hạn");
            antiAliasingToggle = AddCheckbox(root, "Khử Răng Cưa (SMAA High + MSAA 4x)", true, delegate { ApplyVideoSettingsToEngine(); });
            vsyncToggle = AddCheckbox(root, "Chờ Đồng Bộ Dọc (V-Sync)", false, null);
            return root;
        }

        private void ApplyVideoSettingsToEngine()
        {
            if (shadowQualitySlider == null || envQualitySlider == null)
            {
                return;
            }
            int shadowQ = Mathf.RoundToInt(shadowQualitySlider.value);
            int envQ = Mathf.RoundToInt(envQualitySlider.value);
            bool aa = antiAliasingToggle == null || antiAliasingToggle.value;
            bool eyeCandy = hideEyeCandyToggle == null || !hideEyeCandyToggle.value;
            MatchAtmosphere.ApplyGraphicsOptions(shadowQ, envQ, aa, eyeCandy);

            float cLevel = colorLevelSlider != null ? colorLevelSlider.value : 50f;
            float cGamma = gammaSlider != null ? gammaSlider.value : 50f;
            float cBright = brightnessSlider != null ? brightnessSlider.value : 50f;
            float cContrast = contrastSlider != null ? contrastSlider.value : 50f;
            PlayerPrefs.SetFloat("Moba_ColorLevel", cLevel);
            PlayerPrefs.SetFloat("Moba_ColorGamma", cGamma);
            PlayerPrefs.SetFloat("Moba_ColorBrightness", cBright);
            PlayerPrefs.SetFloat("Moba_ColorContrast", cContrast);
            MatchAtmosphere.ApplyCustomColorSettings(cLevel, cGamma, cBright, cContrast);
        }

        // ==================== TAB 4: GIAO DIỆN (INTERFACE) ====================

        private VisualElement BuildInterfaceTab()
        {
            VisualElement root = new VisualElement();
            root.style.flexDirection = FlexDirection.Column;

            AddSectionHeader(root, "TỶ LỆ KÍCH THƯỚC GIAO DIỆN");
            hudScaleSlider = AddPercentSliderRow(root, "Tỷ Lệ Thanh Kỹ Năng (HUD Scale)", 100f, delegate(float v)
            {
                if (HudScaleChanged != null) HudScaleChanged(Mathf.Lerp(0.70f, 1.08f, v / 100f));
            });
            minimapScaleSlider = AddPercentSliderRow(root, "Tỷ Lệ Bản Đồ Nhỏ (Minimap Scale)", 100f, delegate(float v)
            {
                if (MinimapScaleChanged != null) MinimapScaleChanged(Mathf.Lerp(0.75f, 1.12f, v / 100f));
            });
            chatScaleSlider = AddPercentSliderRow(root, "Tỷ Lệ Khung Trò Chuyện (Chat)", 85f, null);

            AddSectionHeader(root, "THANH MÁU & HIỂN THỊ KỸ NĂNG");
            showHealthBarsToggle = AddCheckbox(root, "Hiển thị Thanh Máu Tướng & Công Trình", true, null);
            showChampNamesToggle = AddCheckbox(root, "Hiển thị Tên Tướng trên Thanh Máu", false, null);
            showCooldownTimerToggle = AddCheckbox(root, "Hiển thị Thời Gian Hồi Chiêu (Giây)", true, null);
            showManaCostToggle = AddCheckbox(root, "Hiển thị Tiêu Hao Tài Nguyên Kỹ Năng", true, null);

            AddSectionHeader(root, "BẢN ĐỒ NHỎ & TRÒ CHUYỆN");
            minimapRightToggle = AddCheckbox(root, "Hiển thị Bản Đồ Nhỏ bên Phải", true, null);
            chatTimestampsToggle = AddCheckbox(root, "Hiển thị Dấu Thời Gian Trò Chuyện", true, null);
            return root;
        }

        // ==================== TAB 5: TRÒ CHƠI (GAME) ====================

        private VisualElement BuildGameTab()
        {
            VisualElement root = new VisualElement();
            root.style.flexDirection = FlexDirection.Column;

            AddSectionHeader(root, "ĐIỀU KHIỂN & CAMERA");
            mouseSpeedSlider = AddPercentSliderRow(root, "Tốc Độ Di Chuyển Chuột", 50f, null);
            camMouseSpeedSlider = AddPercentSliderRow(root, "Tốc Độ Di Chuyển Camera (Chuột)", 50f, null);
            camKeySpeedSlider = AddPercentSliderRow(root, "Tốc Độ Di Chuyển Camera (Bàn Phím)", 50f, null);

            AddSectionHeader(root, "LỐI CHƠI (GAMEPLAY)");
            autoAttackToggle = AddCheckbox(root, "Tự Động Tấn Công (Auto Attack)", true, null);
            attackMoveCursorToggle = AddCheckbox(root, "Tấn Công Di Chuyển Theo Con Trỏ Chuột", true, null);
            lockCameraToggle = AddCheckbox(root, "Khóa Camera Vào Tướng (Y)", true, delegate(bool locked)
            {
                if (!suppressSync && CameraLockChanged != null)
                {
                    CameraLockChanged(locked);
                }
            });
            screenShakeToggle = AddCheckbox(root, "Bật Hiệu Ứng Rung Màn Hình Khi Phá Công Trình / Chiêu Cuối", true, null);
            return root;
        }

        private void ResetDefaults()
        {
            SetAllQuickCast(true);
            if (indicatorToggle != null) indicatorToggle.value = true;
            if (castOnAnotherToggle != null) castOnAnotherToggle.value = true;

            SoundBank.MasterVolume = 0.8f;
            SoundBank.EffectsVolume = 1.0f;
            SoundBank.VoiceVolume = 1.0f;
            SoundBank.Muted = false;
            SoundBank.SaveVolumes();
            SyncSoundFromBank();
            if (musicSlider != null) musicSlider.value = 70f;
            if (announcerSlider != null) announcerSlider.value = 85f;
            if (ambienceSlider != null) ambienceSlider.value = 65f;
            if (pingSlider != null) pingSlider.value = 80f;

            if (overallQualitySlider != null) overallQualitySlider.value = 4;
            if (colorLevelSlider != null) colorLevelSlider.value = 50f;
            if (gammaSlider != null) gammaSlider.value = 50f;
            if (brightnessSlider != null) brightnessSlider.value = 50f;
            if (contrastSlider != null) contrastSlider.value = 50f;
            if (colorblindToggle != null) colorblindToggle.value = false;
            if (hideEyeCandyToggle != null) hideEyeCandyToggle.value = false;
            if (antiAliasingToggle != null) antiAliasingToggle.value = true;
            if (vsyncToggle != null) vsyncToggle.value = false;
            ApplyVideoSettingsToEngine();

            if (hudScaleSlider != null) hudScaleSlider.value = 100f;
            if (minimapScaleSlider != null) minimapScaleSlider.value = 100f;
            if (chatScaleSlider != null) chatScaleSlider.value = 85f;
            if (showHealthBarsToggle != null) showHealthBarsToggle.value = true;
            if (showChampNamesToggle != null) showChampNamesToggle.value = false;
            if (showCooldownTimerToggle != null) showCooldownTimerToggle.value = true;
            if (showManaCostToggle != null) showManaCostToggle.value = true;
            if (minimapRightToggle != null) minimapRightToggle.value = true;
            if (chatTimestampsToggle != null) chatTimestampsToggle.value = true;

            if (mouseSpeedSlider != null) mouseSpeedSlider.value = 50f;
            if (camMouseSpeedSlider != null) camMouseSpeedSlider.value = 50f;
            if (camKeySpeedSlider != null) camKeySpeedSlider.value = 50f;
            if (autoAttackToggle != null) autoAttackToggle.value = true;
            if (attackMoveCursorToggle != null) attackMoveCursorToggle.value = true;
            if (lockCameraToggle != null) lockCameraToggle.value = true;
            if (screenShakeToggle != null) screenShakeToggle.value = true;
        }

        // ==================== UI HELPER BUILDERS ====================

        private static void AddSectionHeader(VisualElement parent, string title)
        {
            VisualElement wrap = new VisualElement();
            wrap.style.marginTop = 8;
            wrap.style.marginBottom = 6;
            wrap.style.paddingBottom = 3;
            wrap.style.borderBottomWidth = 1;
            wrap.style.borderBottomColor = BorderSubtle;

            Label lbl = new Label(title);
            lbl.style.fontSize = 11;
            lbl.style.color = TextGold;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.letterSpacing = 1;
            wrap.Add(lbl);
            parent.Add(wrap);
        }

        private static void AddBindingRow(VisualElement parent, string actionName, string keysText)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.height = 24;
            row.style.paddingLeft = 6;
            row.style.paddingRight = 6;
            row.style.marginBottom = 2;
            row.style.backgroundColor = new Color(0.03f, 0.06f, 0.10f, 0.65f);

            Label left = new Label(actionName);
            left.style.fontSize = 11;
            left.style.color = TextPrimary;
            row.Add(left);

            Label right = new Label(keysText);
            right.style.fontSize = 11;
            right.style.color = TextGold;
            right.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(right);
            parent.Add(row);
        }

        private static void AddInfoRow(VisualElement parent, string labelText, string valueText)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.height = 26;
            row.style.marginBottom = 4;

            Label left = new Label(labelText);
            left.style.fontSize = 11;
            left.style.color = TextPrimary;
            row.Add(left);

            VisualElement box = new VisualElement();
            box.style.width = 230;
            box.style.height = 24;
            box.style.backgroundColor = new Color(0.02f, 0.05f, 0.08f, 0.95f);
            SetBorder(box, 1f, BorderGoldDark);
            box.style.justifyContent = Justify.Center;
            box.style.paddingLeft = 8;
            Label val = new Label(valueText);
            val.style.fontSize = 11;
            val.style.color = TextPrimary;
            box.Add(val);
            row.Add(box);
            parent.Add(row);
        }

        private static Toggle AddCheckbox(VisualElement parent, string labelText, bool initial, Action<bool> onChanged)
        {
            Toggle toggle = new Toggle();
            toggle.value = initial;
            toggle.text = labelText;
            toggle.style.marginTop = 2;
            toggle.style.marginBottom = 3;
            toggle.style.color = TextPrimary;
            toggle.style.fontSize = 11;
            if (onChanged != null)
            {
                toggle.RegisterValueChangedCallback(delegate(ChangeEvent<bool> evt) { onChanged(evt.newValue); });
            }
            parent.Add(toggle);
            return toggle;
        }

        private Slider AddVolumeSliderRow(VisualElement parent, string labelText, float initial, Action<float> onChanged)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 28;
            row.style.marginBottom = 4;

            Toggle mute = new Toggle();
            mute.value = true;
            mute.style.marginRight = 6;
            row.Add(mute);

            Label nameLbl = new Label(labelText);
            nameLbl.style.width = 205;
            nameLbl.style.fontSize = 11;
            nameLbl.style.color = TextPrimary;
            row.Add(nameLbl);

            Slider slider = new Slider(0f, 100f);
            slider.value = initial;
            slider.style.flexGrow = 1;
            VisualElement fill = StyleHextechSlider(slider);
            row.Add(slider);

            Label valLbl = new Label(Mathf.RoundToInt(initial).ToString());
            valLbl.style.width = 36;
            valLbl.style.fontSize = 11;
            valLbl.style.color = TextGold;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(valLbl);

            Action refresh = delegate
            {
                float v = mute.value ? slider.value : 0f;
                valLbl.text = Mathf.RoundToInt(v).ToString();
                if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp01(v / 100f) * 100f);
                if (!suppressSync && onChanged != null) onChanged(v);
            };
            slider.RegisterValueChangedCallback(delegate { refresh(); });
            mute.RegisterValueChangedCallback(delegate { refresh(); });
            slider.RegisterCallback<PointerUpEvent>(delegate
            {
                SoundBank.SaveVolumes();
                SoundBank.Play(SoundCues.Preview(), 1f);
                slider.Blur();
            }, TrickleDown.TrickleDown);
            refresh();

            parent.Add(row);
            return slider;
        }

        private Slider AddPercentSliderRow(VisualElement parent, string labelText, float initial, Action<float> onChanged)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 28;
            row.style.marginBottom = 4;

            Label nameLbl = new Label(labelText);
            nameLbl.style.width = 230;
            nameLbl.style.fontSize = 11;
            nameLbl.style.color = TextPrimary;
            row.Add(nameLbl);

            Slider slider = new Slider(0f, 100f);
            slider.value = initial;
            slider.style.flexGrow = 1;
            VisualElement fill = StyleHextechSlider(slider);
            row.Add(slider);

            Label valLbl = new Label(Mathf.RoundToInt(initial).ToString());
            valLbl.style.width = 36;
            valLbl.style.fontSize = 11;
            valLbl.style.color = TextGold;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(valLbl);

            Action refresh = delegate
            {
                valLbl.text = Mathf.RoundToInt(slider.value).ToString();
                if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp01(slider.value / 100f) * 100f);
                if (!suppressSync && onChanged != null) onChanged(slider.value);
            };
            slider.RegisterValueChangedCallback(delegate { refresh(); });
            refresh();

            parent.Add(row);
            return slider;
        }

        private Slider AddDiscreteSliderRow(VisualElement parent, string labelText, int initialIndex, string[] labels, Action<int> onChanged)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 28;
            row.style.marginBottom = 4;

            Label nameLbl = new Label(labelText);
            nameLbl.style.width = 230;
            nameLbl.style.fontSize = 11;
            nameLbl.style.color = TextPrimary;
            row.Add(nameLbl);

            Slider slider = new Slider(0f, labels.Length - 1);
            slider.value = initialIndex;
            slider.style.flexGrow = 1;
            VisualElement fill = StyleHextechSlider(slider);
            row.Add(slider);

            Label valLbl = new Label(labels[Mathf.Clamp(initialIndex, 0, labels.Length - 1)]);
            valLbl.style.width = 76;
            valLbl.style.fontSize = 11;
            valLbl.style.color = TextGold;
            valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            valLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(valLbl);

            Action refresh = delegate
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(slider.value), 0, labels.Length - 1);
                valLbl.text = labels[idx];
                if (fill != null) fill.style.width = Length.Percent((idx / (float)(labels.Length - 1)) * 100f);
                if (!suppressSync && onChanged != null) onChanged(idx);
            };
            slider.RegisterValueChangedCallback(delegate { refresh(); });
            refresh();

            parent.Add(row);
            return slider;
        }

        private static VisualElement StyleHextechSlider(Slider slider)
        {
            VisualElement fill = new VisualElement();
            VisualElement tracker = slider.Q(null, "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(0.015f, 0.035f, 0.062f, 1f);
                SetBorder(tracker, 1f, BorderSubtle);
                SetRadius(tracker, 3f);
                tracker.style.height = 6;

                fill.pickingMode = PickingMode.Ignore;
                fill.style.position = Position.Absolute;
                fill.style.left = 0;
                fill.style.top = 0;
                fill.style.bottom = 0;
                fill.style.backgroundColor = AccentGoldFill;
                fill.style.borderTopLeftRadius = 2;
                fill.style.borderBottomLeftRadius = 2;
                tracker.Add(fill);
            }
            VisualElement dragger = slider.Q(null, "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.width = 13;
                dragger.style.height = 13;
                dragger.style.backgroundColor = BorderGoldBright;
                SetBorder(dragger, 1f, TextPrimary);
                SetRadius(dragger, 6.5f);
            }
            VisualElement draggerBorder = slider.Q(null, "unity-base-slider__dragger-border");
            if (draggerBorder != null)
            {
                draggerBorder.style.display = DisplayStyle.None;
            }
            return fill;
        }

        private static Button CreateFooterButton(string text, Color bg, Color border, Color fg, Action onClick)
        {
            Button btn = new Button(onClick);
            btn.text = text;
            btn.style.height = 30;
            btn.style.fontSize = 11;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.backgroundColor = bg;
            btn.style.color = fg;
            SetBorder(btn, 1.5f, border);
            return btn;
        }

        private static Button CreateSmallToggleBtn(string text, bool active, Action onClick)
        {
            Button btn = new Button(onClick);
            btn.text = text;
            btn.style.height = 26;
            btn.style.paddingLeft = 12;
            btn.style.paddingRight = 12;
            btn.style.fontSize = 10;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            StyleToggleBtn(btn, active);
            return btn;
        }

        private static void StyleToggleBtn(Button btn, bool active)
        {
            btn.style.backgroundColor = active ? new Color(0.11f, 0.25f, 0.30f, 1f) : new Color(0.04f, 0.07f, 0.11f, 1f);
            btn.style.color = active ? TextPrimary : TextMuted;
            SetBorder(btn, 1f, active ? BorderGoldBright : BorderSubtle);
        }

        private static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        private static void SetRadius(VisualElement el, float r)
        {
            el.style.borderTopLeftRadius = r;
            el.style.borderTopRightRadius = r;
            el.style.borderBottomLeftRadius = r;
            el.style.borderBottomRightRadius = r;
        }
    }
}
