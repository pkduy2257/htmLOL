using System;
using System.Collections.Generic;
using Moba.Client.Net;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Authentic League of Legends Party Lobby screen:
    /// Top League Client navbar (L logo, PLAY/PARTY shield, tabs, RP/BE),
    /// 5 vertical party banners with sculpted rank crests & glowing empty invite rings,
    /// bottom centered arced FIND MATCH button + compact lobby chat, and right Social/Friends sidebar.
    /// </summary>
    public sealed class LobbyScreen
    {
        private readonly Label topUserName;
        private readonly Label hostBannerName;
        private readonly Label botBannerName;
        private readonly Label botBannerTitle;
        private readonly VisualElement botBannerAvatar;
        private readonly Label modeHeaderLabel;
        private readonly Button findMatchButton;
        private readonly VisualElement partyView;
        private readonly VisualElement roomsView;
        private readonly Button tabParty;
        private readonly Button tabRooms;
        private readonly Button[] modePills = new Button[4];

        private readonly ScrollView roomList;
        private readonly TextField searchInput;
        private readonly Button[] filterModeButtons = new Button[4];
        private readonly Button[] createModeButtons = new Button[3];
        private readonly TextField roomName;
        private readonly TextField roomPassword;
        private readonly Toggle isPrivate;
        private readonly Toggle fillBotsToggle;
        private readonly Toggle firstBlood;
        private readonly Toggle creepScore;
        private readonly Toggle firstTower;
        private readonly TextField joinCode;
        private readonly TextField joinPassword;
        private readonly Label error;

        private readonly VisualElement passwordModal;
        private readonly Label passwordModalInfo;
        private readonly TextField passwordModalInput;
        private readonly Label passwordModalError;
        private string pendingPasswordRoomCode;

        private string selectedMode = "BOT";
        private string selectedBot = "YASUO";
        private string createRoomMode = "1V1";
        private string filterRoomMode = "ALL";
        private List<RoomSummary> cachedRooms = new List<RoomSummary>();

        public LobbyScreen()
        {
            Root = UiFactory.Screen();
            Root.style.paddingTop = 0;
            Root.style.paddingBottom = 0;
            Root.style.paddingLeft = 0;
            Root.style.paddingRight = 0;

            // Subtle dark Summoner's Rift / Yasuo splash backdrop matching League Client depth
            VisualElement backdrop = new VisualElement();
            backdrop.pickingMode = PickingMode.Ignore;
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.opacity = 0.22f;
            backdrop.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            TextAsset splash = Resources.Load<TextAsset>("UI/splash_Yasuo");
            if (splash != null && splash.bytes != null && splash.bytes.Length > 0)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (ImageConversion.LoadImage(tex, splash.bytes, false))
                {
                    tex.filterMode = FilterMode.Bilinear;
                    backdrop.style.backgroundImage = new StyleBackground(tex);
                }
            }
            Root.Add(backdrop);

            // Root horizontal split: Main Client Area (Left) + Social Sidebar (Right 224px)
            VisualElement shell = new VisualElement();
            shell.AddToClassList("lcu-shell");

            // ================= LEFT MAIN CLIENT AREA =================
            VisualElement mainCol = new VisualElement();
            mainCol.AddToClassList("lcu-main-col");

            // ----- TOP NAVIGATION BAR (matching Image #1) -----
            VisualElement topNav = new VisualElement();
            topNav.AddToClassList("lcu-nav-bar");

            VisualElement logoBadge = new VisualElement();
            logoBadge.AddToClassList("lcu-logo-circle");
            Label logoL = new Label("L");
            logoL.AddToClassList("lcu-logo-letter");
            logoBadge.Add(logoL);
            topNav.Add(logoBadge);

            Button playShield = UiFactory.Button("TỔ ĐỘI", () => SwitchTab(false));
            playShield.AddToClassList("lcu-play-shield");
            topNav.Add(playShield);

            tabParty = UiFactory.Button("LMHT", () => SwitchTab(false));
            tabParty.AddToClassList("lcu-nav-tab");
            tabParty.AddToClassList("lcu-nav-tab--active");
            topNav.Add(tabParty);

            tabRooms = UiFactory.Button("PHÒNG CHƠI", () => SwitchTab(true));
            tabRooms.AddToClassList("lcu-nav-tab");
            topNav.Add(tabRooms);

            Button tabPractice = UiFactory.Button("PHÒNG TẬP", () => SelectMode("PRACTICE", string.Empty, 3));
            tabPractice.AddToClassList("lcu-nav-tab");
            topNav.Add(tabPractice);

            Button tabProfile = UiFactory.Button("HỒ SƠ", RaiseProfile);
            tabProfile.AddToClassList("lcu-nav-tab");
            topNav.Add(tabProfile);

            VisualElement navSpacer = new VisualElement();
            navSpacer.style.flexGrow = 1;
            topNav.Add(navSpacer);

            // RP & Blue Essence currency display with authentic icons (no missing Unicode glyphs)
            VisualElement currencyCol = new VisualElement();
            currencyCol.AddToClassList("lcu-currency-col");

            VisualElement rpRow = new VisualElement();
            rpRow.style.flexDirection = FlexDirection.Row;
            rpRow.style.alignItems = Align.Center;
            VisualElement rpIcon = new VisualElement();
            rpIcon.style.width = 12;
            rpIcon.style.height = 12;
            rpIcon.style.marginRight = 5;
            RiotHudArt.Apply(rpIcon, "icon_gold", ScaleMode.ScaleToFit);
            Label rpLabel = new Label("144");
            rpLabel.AddToClassList("lcu-currency-rp");
            rpRow.Add(rpIcon);
            rpRow.Add(rpLabel);
            currencyCol.Add(rpRow);

            VisualElement beRow = new VisualElement();
            beRow.style.flexDirection = FlexDirection.Row;
            beRow.style.alignItems = Align.Center;
            beRow.style.marginTop = 2;
            VisualElement beGem = new VisualElement();
            beGem.style.width = 7;
            beGem.style.height = 7;
            beGem.style.marginRight = 6;
            beGem.style.backgroundColor = new Color(0.24f, 0.84f, 0.92f);
            beGem.style.rotate = new Rotate(45f);
            Label beLabel = new Label("79.7 N");
            beLabel.AddToClassList("lcu-currency-be");
            beRow.Add(beGem);
            beRow.Add(beLabel);
            currencyCol.Add(beRow);

            topNav.Add(currencyCol);
            mainCol.Add(topNav);

            // ----- PARTY VIEW (DEFAULT — 5 VERTICAL BANNERS LIKE IMAGE #1) -----
            partyView = new VisualElement();
            partyView.AddToClassList("lcu-party-view");

            // Queue breadcrumb header + quick mode selector pills
            VisualElement queueBar = new VisualElement();
            queueBar.AddToClassList("lcu-queue-bar");
            VisualElement queueIcon = new VisualElement();
            queueIcon.style.width = 18;
            queueIcon.style.height = 18;
            queueIcon.style.marginRight = 8;
            queueIcon.style.borderTopWidth = 1.5f;
            queueIcon.style.borderBottomWidth = 1.5f;
            queueIcon.style.borderLeftWidth = 1.5f;
            queueIcon.style.borderRightWidth = 1.5f;
            queueIcon.style.borderTopColor = new Color(0.80f, 0.65f, 0.34f);
            queueIcon.style.borderBottomColor = new Color(0.80f, 0.65f, 0.34f);
            queueIcon.style.borderLeftColor = new Color(0.80f, 0.65f, 0.34f);
            queueIcon.style.borderRightColor = new Color(0.80f, 0.65f, 0.34f);
            queueIcon.style.backgroundColor = new Color(0.06f, 0.24f, 0.34f);
            queueIcon.style.alignItems = Align.Center;
            queueIcon.style.justifyContent = Justify.Center;
            VisualElement queueInner = new VisualElement();
            queueInner.style.width = 7;
            queueInner.style.height = 7;
            queueInner.style.backgroundColor = new Color(0.22f, 0.84f, 0.90f);
            queueInner.style.rotate = new Rotate(45f);
            queueIcon.Add(queueInner);
            queueBar.Add(queueIcon);

            modeHeaderLabel = new Label("SR  ·  ĐƯỜNG GIỮA 1V1  ·  ĐẤU VỚI MÁY (YASUO)");
            modeHeaderLabel.AddToClassList("lcu-queue-title");
            queueBar.Add(modeHeaderLabel);

            VisualElement pills = new VisualElement();
            pills.style.flexDirection = FlexDirection.Row;
            pills.style.marginLeft = 14;
            modePills[0] = BuildModePill("1v1 Yasuo AI", true, () => SelectMode("BOT", "YASUO", 0));
            modePills[1] = BuildModePill("1v1 Zed AI", false, () => SelectMode("BOT", "ZED", 1));
            modePills[2] = BuildModePill("1v1 Lee Sin AI", false, () => SelectMode("BOT", "LEE_SIN", 2));
            modePills[3] = BuildModePill("Phòng Tập", false, () => SelectMode("PRACTICE", string.Empty, 3));
            for (int i = 0; i < modePills.Length; i++) pills.Add(modePills[i]);
            queueBar.Add(pills);
            partyView.Add(queueBar);

            // 5 Vertical Party Banners Row (Empty | Host Player | AI Opponent | Empty | Empty)
            VisualElement bannersRow = new VisualElement();
            bannersRow.AddToClassList("lcu-banners-row");
            bannersRow.Add(BuildEmptyBanner(() => SwitchTab(true)));
            bannersRow.Add(BuildPlayerBanner(true, "Chiến Binh", "Thách Đấu Đường Giữa", ChampionId.LeeSin, out hostBannerName, out _));
            bannersRow.Add(BuildPlayerBanner(false, "Yasuo AI", "Kẻ Bất Dung Thứ", ChampionId.Yasuo, out botBannerName, out botBannerAvatar));
            botBannerTitle = bannersRow[2].Q<Label>("banner-subtitle");
            bannersRow.Add(BuildEmptyBanner(() => SwitchTab(true)));
            bannersRow.Add(BuildEmptyBanner(() => SwitchTab(true)));
            partyView.Add(bannersRow);

            // Bottom action bar: Compact Lobby Chat (left) + Centered X & FIND MATCH arced button + Mission Card
            VisualElement bottomBar = new VisualElement();
            bottomBar.AddToClassList("lcu-party-bottom");

            Chat = new ChatPanel("Chat tổ đội", true);
            Chat.Root.AddToClassList("lcu-party-chat");
            Chat.Root.style.paddingTop = 4;
            Chat.Root.style.paddingBottom = 4;
            Chat.Root.style.paddingLeft = 6;
            Chat.Root.style.paddingRight = 6;
            Chat.Root.style.width = 256;
            Chat.Root.style.height = 68;
            Chat.Root.style.maxHeight = 68;
            Chat.Root.style.backgroundColor = new Color(0.01f, 0.04f, 0.07f, 0.45f);
            Chat.Root.style.borderTopWidth = 0;
            Chat.Root.style.borderLeftWidth = 0;
            Chat.Root.style.borderRightWidth = 0;
            Chat.Root.style.borderBottomWidth = 1;
            Chat.Root.style.borderBottomColor = new Color(0.32f, 0.28f, 0.20f, 0.65f);
            Chat.Root.style.overflow = Overflow.Hidden;
            bottomBar.Add(Chat.Root);

            VisualElement centerActions = new VisualElement();
            centerActions.AddToClassList("lcu-find-wrap");
            Button quitOrb = UiFactory.Button("X", RaiseLogout);
            quitOrb.AddToClassList("lcu-quit-orb");
            quitOrb.tooltip = "Đăng xuất";
            centerActions.Add(quitOrb);

            findMatchButton = UiFactory.Button("TÌM TRẬN", LaunchSelectedMode);
            findMatchButton.AddToClassList("lcu-find-btn");
            centerActions.Add(findMatchButton);

            // Two role preference orbs to the right of FIND MATCH (matching Image #1)
            VisualElement roleOrb1 = new VisualElement();
            roleOrb1.AddToClassList("lcu-role-orb");
            RiotHudArt.Apply(roleOrb1, "stat_ad", ScaleMode.ScaleToFit);
            centerActions.Add(roleOrb1);
            VisualElement roleOrb2 = new VisualElement();
            roleOrb2.AddToClassList("lcu-role-orb");
            RiotHudArt.Apply(roleOrb2, "stat_ms", ScaleMode.ScaleToFit);
            centerActions.Add(roleOrb2);
            bottomBar.Add(centerActions);

            VisualElement missionCard = new VisualElement();
            missionCard.AddToClassList("lcu-mission-card");
            Label mTitle = new Label("TIẾN TRÌNH MÙA GIẢI");
            mTitle.AddToClassList("lcu-mission-head");
            VisualElement mRow = new VisualElement();
            mRow.style.flexDirection = FlexDirection.Row;
            mRow.style.alignItems = Align.Center;
            VisualElement mBadge = new VisualElement();
            mBadge.style.width = 22;
            mBadge.style.height = 22;
            mBadge.style.borderTopLeftRadius = 11;
            mBadge.style.borderTopRightRadius = 11;
            mBadge.style.borderBottomLeftRadius = 11;
            mBadge.style.borderBottomRightRadius = 11;
            mBadge.style.borderTopWidth = 1.5f;
            mBadge.style.borderBottomWidth = 1.5f;
            mBadge.style.borderLeftWidth = 1.5f;
            mBadge.style.borderRightWidth = 1.5f;
            mBadge.style.borderTopColor = new Color(0.84f, 0.70f, 0.36f);
            mBadge.style.borderBottomColor = new Color(0.84f, 0.70f, 0.36f);
            mBadge.style.borderLeftColor = new Color(0.84f, 0.70f, 0.36f);
            mBadge.style.borderRightColor = new Color(0.84f, 0.70f, 0.36f);
            mBadge.style.backgroundColor = new Color(0.08f, 0.16f, 0.22f);
            mBadge.style.marginRight = 8;
            mBadge.style.flexShrink = 0;
            RiotHudArt.Apply(mBadge, "icon_gold", ScaleMode.ScaleToFit);
            Label mBody = new Label("Vinh Quang Đường Giữa · 1v1 Summoner's Rift");
            mBody.AddToClassList("lcu-mission-body");
            mRow.Add(mBadge);
            mRow.Add(mBody);
            missionCard.Add(mTitle);
            missionCard.Add(mRow);
            bottomBar.Add(missionCard);

            partyView.Add(bottomBar);
            mainCol.Add(partyView);

            // ----- CUSTOM ROOMS BROWSER & CREATE VIEW (TAB 2) -----
            roomsView = new VisualElement();
            roomsView.AddToClassList("lcu-rooms-view");
            roomsView.style.display = DisplayStyle.None;
            roomsView.style.paddingRight = 18;
            roomsView.style.overflow = Overflow.Hidden;

            VisualElement listPanel = UiFactory.Panel();
            listPanel.AddToClassList("fill-panel");
            listPanel.style.marginBottom = 8;
            VisualElement listHeader = UiFactory.Row();
            listHeader.style.alignItems = Align.Center;
            listHeader.style.marginBottom = 6;
            Label listTitle = UiFactory.Label("DANH SÁCH PHÒNG ĐANG MỞ", "subtitle");
            listTitle.style.marginRight = 10;
            listHeader.Add(listTitle);

            Label searchLbl = UiFactory.Label("Tìm:", null);
            searchLbl.style.color = new Color(200f / 255f, 170f / 255f, 109f / 255f, 1f);
            searchLbl.style.fontSize = 12;
            searchLbl.style.marginRight = 4;
            listHeader.Add(searchLbl);

            searchInput = new TextField();
            searchInput.maxLength = 32;
            searchInput.style.width = 180;
            searchInput.style.marginRight = 8;
            StyleHextechSearchInput(searchInput);
            searchInput.RegisterValueChangedCallback(_ => RenderFilteredRooms());
            listHeader.Add(searchInput);

            string[] filterLabels = new string[] { "Tất cả", "1v1", "Đánh máy", "5v5" };
            string[] filterKeys = new string[] { "ALL", "1V1", "BOT", "5V5" };
            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                string fKey = filterKeys[i];
                Button fb = BuildModePill(filterLabels[i], i == 0, () => SetFilterMode(fKey, captured));
                filterModeButtons[i] = fb;
                listHeader.Add(fb);
            }

            VisualElement hdrSpacer = new VisualElement();
            hdrSpacer.style.flexGrow = 1;
            listHeader.Add(hdrSpacer);
            listHeader.Add(UiFactory.Button("Làm mới", RaiseRefresh));
            listPanel.Add(listHeader);

            roomList = UiFactory.Scroll();
            roomList.AddToClassList("list");
            listPanel.Add(roomList);
            roomsView.Add(listPanel);

            VisualElement actions = UiFactory.Row();
            actions.AddToClassList("stretch-row");
            actions.style.minWidth = 0;
            actions.style.flexShrink = 1;
            actions.style.width = Length.Percent(100);

            // Left: Create Custom Room (Mode 1v1 / BOT / 5v5 + Name + Password + Win Conditions)
            VisualElement createPanel = UiFactory.Panel();
            createPanel.style.flexGrow = 1;
            createPanel.style.flexShrink = 1;
            createPanel.style.minWidth = 0;
            createPanel.style.marginRight = 14;
            createPanel.Add(UiFactory.Label("TẠO PHÒNG MỚI", "subtitle"));

            VisualElement modeRow = UiFactory.Row();
            modeRow.style.marginBottom = 6;
            createModeButtons[0] = BuildModePill("Solo 1vs1", true, () => SetCreateRoomMode("1V1", 0));
            createModeButtons[1] = BuildModePill("Đánh với máy", false, () => SetCreateRoomMode("BOT", 1));
            createModeButtons[2] = BuildModePill("5vs5 Tùy chọn", false, () => SetCreateRoomMode("5V5", 2));
            for (int i = 0; i < createModeButtons.Length; i++) modeRow.Add(createModeButtons[i]);
            createPanel.Add(modeRow);

            roomName = UiFactory.Field("Tên phòng", 32, false);
            ConfigureCompactField(roomName, 92f, 380f);
            roomPassword = UiFactory.Field("Mật khẩu", 32, false);
            ConfigureCompactField(roomPassword, 92f, 280f);
            createPanel.Add(roomName);
            createPanel.Add(roomPassword);

            VisualElement togglesRow = UiFactory.Row();
            togglesRow.style.flexWrap = Wrap.Wrap;
            isPrivate = UiFactory.Toggle("Ẩn danh sách", false);
            fillBotsToggle = UiFactory.Toggle("Bù Bot AI", false);
            firstBlood = UiFactory.Toggle("Mạng đầu", true);
            creepScore = UiFactory.Toggle("100 Lính", true);
            firstTower = UiFactory.Toggle("Trụ đầu", true);
            togglesRow.Add(isPrivate);
            togglesRow.Add(fillBotsToggle);
            togglesRow.Add(firstBlood);
            togglesRow.Add(creepScore);
            togglesRow.Add(firstTower);
            createPanel.Add(togglesRow);
            createPanel.Add(UiFactory.PrimaryButton("Tạo phòng", RaiseCreate));
            actions.Add(createPanel);

            // Right: Join directly by Room Code + optional Password (kept cleanly inside left column, >= 18px gap from Social sidebar)
            VisualElement joinPanel = UiFactory.Panel();
            joinPanel.style.width = 276;
            joinPanel.style.minWidth = 240;
            joinPanel.style.flexShrink = 0;
            joinPanel.style.marginRight = 4;
            joinPanel.Add(UiFactory.Label("VÀO PHÒNG BẰNG MÃ", "subtitle"));
            joinCode = UiFactory.Field("Mã phòng", 6, false);
            ConfigureCompactField(joinCode, 76f, 248f);
            joinPassword = UiFactory.Field("Mật khẩu", 32, false);
            ConfigureCompactField(joinPassword, 76f, 248f);
            UiFactory.OnEnter(joinCode, RaiseJoinByCode);
            UiFactory.OnEnter(joinPassword, RaiseJoinByCode);
            joinPanel.Add(joinCode);
            joinPanel.Add(joinPassword);
            joinPanel.Add(UiFactory.PrimaryButton("Vào phòng", RaiseJoinByCode));
            actions.Add(joinPanel);
            roomsView.Add(actions);

            mainCol.Add(roomsView);

            // Password prompt modal overlay when clicking a [KHÓA] room in Room Browser
            passwordModal = new VisualElement();
            passwordModal.style.position = Position.Absolute;
            passwordModal.style.left = 0;
            passwordModal.style.right = 0;
            passwordModal.style.top = 0;
            passwordModal.style.bottom = 0;
            passwordModal.style.backgroundColor = new Color(0.01f, 0.03f, 0.06f, 0.82f);
            passwordModal.style.alignItems = Align.Center;
            passwordModal.style.justifyContent = Justify.Center;
            passwordModal.style.display = DisplayStyle.None;

            VisualElement modalBox = UiFactory.Panel();
            modalBox.style.width = 380;
            modalBox.style.paddingTop = 18;
            modalBox.style.paddingBottom = 18;
            modalBox.style.paddingLeft = 20;
            modalBox.style.paddingRight = 20;
            modalBox.style.backgroundColor = new Color(0.04f, 0.08f, 0.13f, 0.98f);
            modalBox.style.borderTopWidth = 2;
            modalBox.style.borderBottomWidth = 2;
            modalBox.style.borderLeftWidth = 2;
            modalBox.style.borderRightWidth = 2;
            Color goldBorder = new Color(0.78f, 0.62f, 0.28f);
            modalBox.style.borderTopColor = goldBorder;
            modalBox.style.borderBottomColor = goldBorder;
            modalBox.style.borderLeftColor = goldBorder;
            modalBox.style.borderRightColor = goldBorder;

            modalBox.Add(UiFactory.Label("PHÒNG CÓ MẬT KHẨU", "subtitle"));
            passwordModalInfo = UiFactory.Label(string.Empty, "muted");
            passwordModalInfo.style.marginBottom = 10;
            modalBox.Add(passwordModalInfo);

            passwordModalInput = UiFactory.Field("Nhập mật khẩu phòng", 32, false);
            UiFactory.OnEnter(passwordModalInput, ConfirmPasswordModal);
            modalBox.Add(passwordModalInput);

            passwordModalError = UiFactory.Label(string.Empty, "error-text");
            passwordModalError.style.marginTop = 4;
            passwordModalError.style.marginBottom = 10;
            modalBox.Add(passwordModalError);

            VisualElement modalBtns = UiFactory.Row();
            modalBtns.style.justifyContent = Justify.FlexEnd;
            Button cancelModalBtn = UiFactory.Button("Hủy", ClosePasswordPrompt);
            cancelModalBtn.style.marginRight = 8;
            modalBtns.Add(cancelModalBtn);
            modalBtns.Add(UiFactory.PrimaryButton("Xác nhận vào phòng", ConfirmPasswordModal));
            modalBox.Add(modalBtns);

            passwordModal.Add(modalBox);
            mainCol.Add(passwordModal);

            error = UiFactory.Label(string.Empty, "error-text");
            error.style.marginLeft = 16;
            mainCol.Add(error);
            shell.Add(mainCol);

            // ================= RIGHT SOCIAL / FRIENDS SIDEBAR (224px, matching Image #1) =================
            VisualElement social = new VisualElement();
            social.AddToClassList("lcu-social-col");

            // Profile card top-right
            VisualElement meCard = new VisualElement();
            meCard.AddToClassList("lcu-social-me");
            VisualElement meAvatar = new VisualElement();
            meAvatar.AddToClassList("lcu-social-avatar");
            PixelIcons.Apply(meAvatar, PixelIcons.Portrait(ChampionId.LeeSin));
            Label meLv = new Label("485");
            meLv.AddToClassList("lcu-social-lv");
            meAvatar.Add(meLv);
            meCard.Add(meAvatar);

            VisualElement meMeta = new VisualElement();
            meMeta.style.flexGrow = 1;
            meMeta.style.marginLeft = 8;
            topUserName = new Label("Chiến Binh");
            topUserName.AddToClassList("lcu-social-name");
            VisualElement onlineRow = new VisualElement();
            onlineRow.style.flexDirection = FlexDirection.Row;
            onlineRow.style.alignItems = Align.Center;
            VisualElement onlineDot = new VisualElement();
            onlineDot.style.width = 7;
            onlineDot.style.height = 7;
            onlineDot.style.borderTopLeftRadius = 4;
            onlineDot.style.borderTopRightRadius = 4;
            onlineDot.style.borderBottomLeftRadius = 4;
            onlineDot.style.borderBottomRightRadius = 4;
            onlineDot.style.backgroundColor = new Color(0.18f, 0.86f, 0.42f);
            onlineDot.style.marginRight = 5;
            Label meStatus = new Label("Trực tuyến");
            meStatus.AddToClassList("lcu-social-online");
            onlineRow.Add(onlineDot);
            onlineRow.Add(meStatus);
            meMeta.Add(topUserName);
            meMeta.Add(onlineRow);
            meCard.Add(meMeta);
            social.Add(meCard);

            // Status banner (like "ĐANG TÌM TRẬN" teal box in Image #1)
            VisualElement readyBox = new VisualElement();
            readyBox.AddToClassList("lcu-social-status-box");
            Label readyHead = new Label("SẴN SÀNG CHIẾN ĐẤU");
            readyHead.AddToClassList("lcu-social-status-head");
            Label readySub = new Label("Summoner's Rift · 1v1 Mid");
            readySub.AddToClassList("lcu-social-status-sub");
            readyBox.Add(readyHead);
            readyBox.Add(readySub);
            social.Add(readyBox);

            Label socialHeader = new Label("CỘNG ĐỒNG");
            socialHeader.AddToClassList("lcu-social-section");
            social.Add(socialHeader);

            Label groupHeader = new Label("TỔNG QUÁT (4/12)");
            groupHeader.AddToClassList("lcu-social-group");
            social.Add(groupHeader);

            social.Add(BuildFriendRow("Yasuo_Main", "Trực tuyến", true, ChampionId.Yasuo));
            social.Add(BuildFriendRow("Faker_Zed", "Trong trận · Mid", false, ChampionId.Zed));
            social.Add(BuildFriendRow("Insec_VN", "Trực tuyến", true, ChampionId.LeeSin));
            social.Add(BuildFriendRow("KDA_Mid", "Riot Mobile", true, ChampionId.Yasuo));

            VisualElement socialSpacer = new VisualElement();
            socialSpacer.style.flexGrow = 1;
            social.Add(socialSpacer);

            VisualElement verBar = new VisualElement();
            verBar.AddToClassList("lcu-social-footer");
            Label age = new Label("18+");
            age.AddToClassList("lcu-age-badge");
            Label ver = new Label("LMHT Web · v26.20");
            ver.AddToClassList("lcu-ver-text");
            verBar.Add(age);
            verBar.Add(ver);
            social.Add(verBar);

            shell.Add(social);
            Root.Add(shell);
        }

        public VisualElement Root { get; }

        public ChatPanel Chat { get; }

        public event Action RefreshRequested;
        public event Action LogoutRequested;
        public event Action ProfileRequested;
        public event Action<CreateRoomBody> CreateRequested;
        public event Action<string, string> JoinRequested;
        public event Action<string, string> SoloRequested;

        public bool IsPasswordModalOpen
        {
            get { return passwordModal.style.display == DisplayStyle.Flex; }
        }

        public void OpenRoomsTab()
        {
            SwitchTab(true);
            RaiseRefresh();
        }

        public void SetCreateRoomDraft(string name, string mode, string password, bool fillBots)
        {
            SwitchTab(true);
            roomName.value = name ?? string.Empty;
            roomPassword.value = password ?? string.Empty;
            fillBotsToggle.value = fillBots;
            string m = string.IsNullOrEmpty(mode) ? "1V1" : mode.Trim().ToUpperInvariant();
            int idx = m == "BOT" ? 1 : (m == "5V5" ? 2 : 0);
            SetCreateRoomMode(m == "BOT" ? "BOT" : (m == "5V5" ? "5V5" : "1V1"), idx);
        }

        public void OpenPasswordPrompt(string code, string roomTitle)
        {
            pendingPasswordRoomCode = code;
            passwordModalInfo.text = "Phòng: " + roomTitle + "  ·  Mã: " + code;
            passwordModalInput.value = string.Empty;
            passwordModalError.text = string.Empty;
            passwordModal.style.display = DisplayStyle.Flex;
        }

        public void SubmitPasswordPrompt(string password)
        {
            passwordModalInput.value = password ?? string.Empty;
            ConfirmPasswordModal();
        }

        public void ShowPasswordError(string message)
        {
            passwordModalError.text = message;
            error.text = message;
        }

        public void ClosePasswordPrompt()
        {
            pendingPasswordRoomCode = null;
            passwordModalError.text = string.Empty;
            passwordModal.style.display = DisplayStyle.None;
        }

        private void ConfirmPasswordModal()
        {
            if (string.IsNullOrEmpty(pendingPasswordRoomCode))
            {
                return;
            }
            passwordModalError.text = string.Empty;
            RaiseJoin(pendingPasswordRoomCode, passwordModalInput.value);
        }

        private void SetCreateRoomMode(string mode, int pillIndex)
        {
            createRoomMode = mode;
            for (int i = 0; i < createModeButtons.Length; i++)
            {
                createModeButtons[i].EnableInClassList("lcu-pill--active", i == pillIndex);
            }
            if (mode == "BOT")
            {
                fillBotsToggle.value = true;
            }
        }

        private void SetFilterMode(string mode, int pillIndex)
        {
            filterRoomMode = mode;
            for (int i = 0; i < filterModeButtons.Length; i++)
            {
                filterModeButtons[i].EnableInClassList("lcu-pill--active", i == pillIndex);
            }
            RenderFilteredRooms();
        }

        private void SwitchTab(bool showRooms)
        {
            partyView.style.display = showRooms ? DisplayStyle.None : DisplayStyle.Flex;
            roomsView.style.display = showRooms ? DisplayStyle.Flex : DisplayStyle.None;
            tabParty.EnableInClassList("lcu-nav-tab--active", !showRooms);
            tabRooms.EnableInClassList("lcu-nav-tab--active", showRooms);
            if (!showRooms)
            {
                ClosePasswordPrompt();
            }
        }

        private void SelectMode(string mode, string bot, int pillIndex)
        {
            SwitchTab(false);
            selectedMode = mode;
            selectedBot = bot;
            for (int i = 0; i < modePills.Length; i++)
            {
                modePills[i].EnableInClassList("lcu-pill--active", i == pillIndex);
            }
            if (mode == "PRACTICE")
            {
                modeHeaderLabel.text = "SR  ·  PHÒNG TẬP  ·  HÌNH NỘM & 48 TRANG BỊ";
                botBannerName.text = "Hình Nộm Tập";
                if (botBannerTitle != null) botBannerTitle.text = "10.000 Máu · Thử Chiêu";
                PixelIcons.Apply(botBannerAvatar, PixelIcons.Portrait(ChampionId.LeeSin));
                findMatchButton.text = "VÀO PHÒNG TẬP";
            }
            else if (bot == "LEE_SIN")
            {
                modeHeaderLabel.text = "SR  ·  ĐƯỜNG GIỮA 1V1  ·  ĐẤU VỚI MÁY (LEE SIN)";
                botBannerName.text = "Lee Sin AI";
                if (botBannerTitle != null) botBannerTitle.text = "Thầy Tu Mù";
                PixelIcons.Apply(botBannerAvatar, PixelIcons.Portrait(ChampionId.LeeSin));
                findMatchButton.text = "TÌM TRẬN";
            }
            else if (bot == "ZED")
            {
                modeHeaderLabel.text = "SR  ·  ĐƯỜNG GIỮA 1V1  ·  ĐẤU VỚI MÁY (ZED)";
                botBannerName.text = "Zed AI";
                if (botBannerTitle != null) botBannerTitle.text = "Chúa Tể Bóng Tối";
                PixelIcons.Apply(botBannerAvatar, PixelIcons.Portrait(ChampionId.Zed));
                findMatchButton.text = "TÌM TRẬN";
            }
            else
            {
                modeHeaderLabel.text = "SR  ·  ĐƯỜNG GIỮA 1V1  ·  ĐẤU VỚI MÁY (YASUO)";
                botBannerName.text = "Yasuo AI";
                if (botBannerTitle != null) botBannerTitle.text = "Kẻ Bất Dung Thứ";
                PixelIcons.Apply(botBannerAvatar, PixelIcons.Portrait(ChampionId.Yasuo));
                findMatchButton.text = "TÌM TRẬN";
            }
        }

        private void LaunchSelectedMode()
        {
            RaiseSolo(selectedMode, selectedBot);
        }

        private static void StyleHextechSearchInput(TextField field)
        {
            Color bg = new Color(9f / 255f, 20f / 255f, 40f / 255f, 1f);
            Color border = new Color(200f / 255f, 170f / 255f, 109f / 255f, 1f);
            Color text = new Color(240f / 255f, 230f / 255f, 210f / 255f, 1f);
            field.style.backgroundColor = Color.clear;
            VisualElement inputBox = field.Q("unity-text-input");
            if (inputBox != null)
            {
                inputBox.style.backgroundColor = bg;
                inputBox.style.color = text;
                inputBox.style.borderTopWidth = 1;
                inputBox.style.borderBottomWidth = 1;
                inputBox.style.borderLeftWidth = 1;
                inputBox.style.borderRightWidth = 1;
                inputBox.style.borderTopColor = border;
                inputBox.style.borderBottomColor = border;
                inputBox.style.borderLeftColor = border;
                inputBox.style.borderRightColor = border;
                inputBox.style.paddingLeft = 8;
                inputBox.style.paddingRight = 8;
                inputBox.style.paddingTop = 3;
                inputBox.style.paddingBottom = 3;
                inputBox.style.minWidth = 0;
            }
        }

        private static void ConfigureCompactField(TextField field, float labelWidth, float maxFieldWidth)
        {
            field.style.maxWidth = maxFieldWidth;
            field.style.minWidth = 0;
            field.style.flexShrink = 1;
            field.style.marginBottom = 4;
            if (field.labelElement != null)
            {
                field.labelElement.style.minWidth = labelWidth;
                field.labelElement.style.width = labelWidth;
            }
            VisualElement inputBox = field.Q("unity-text-input");
            if (inputBox != null)
            {
                inputBox.style.minWidth = 0;
                inputBox.style.flexShrink = 1;
            }
        }

        private static Button BuildModePill(string label, bool active, Action onClick)
        {
            Button b = UiFactory.Button(label, onClick);
            b.AddToClassList("lcu-pill");
            if (active) b.AddToClassList("lcu-pill--active");
            return b;
        }

        private static VisualElement BuildEmptyBanner(Action onClick)
        {
            VisualElement banner = new VisualElement();
            banner.AddToClassList("lcu-banner");
            banner.AddToClassList("lcu-banner--empty");
            VisualElement ring = new VisualElement();
            ring.AddToClassList("lcu-empty-ring");
            Label plus = new Label("+");
            plus.AddToClassList("lcu-empty-plus");
            ring.Add(plus);
            banner.Add(ring);
            banner.RegisterCallback<ClickEvent>(evt => onClick());
            return banner;
        }

        private static VisualElement BuildPlayerBanner(bool isHost, string name, string title, ChampionId champ,
            out Label nameLabel, out VisualElement avatarEl)
        {
            VisualElement banner = new VisualElement();
            banner.AddToClassList("lcu-banner");
            banner.AddToClassList(isHost ? "lcu-banner--host" : "lcu-banner--ally");

            // Sculpted rank crest ring around circular avatar
            VisualElement crest = new VisualElement();
            crest.AddToClassList(isHost ? "lcu-crest-gold" : "lcu-crest-crimson");
            avatarEl = new VisualElement();
            avatarEl.AddToClassList("lcu-banner-avatar");
            PixelIcons.Apply(avatarEl, PixelIcons.Portrait(champ));
            crest.Add(avatarEl);
            VisualElement gem = new VisualElement();
            gem.AddToClassList("lcu-crest-gem");
            crest.Add(gem);
            banner.Add(crest);

            VisualElement nameRow = new VisualElement();
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.style.justifyContent = Justify.Center;
            nameRow.style.marginTop = 10;
            if (isHost)
            {
                VisualElement crownBadge = new VisualElement();
                crownBadge.style.width = 10;
                crownBadge.style.height = 10;
                crownBadge.style.marginRight = 5;
                crownBadge.style.backgroundColor = new Color(0.95f, 0.78f, 0.30f);
                crownBadge.style.rotate = new Rotate(45f);
                nameRow.Add(crownBadge);
            }
            nameLabel = new Label(name);
            nameLabel.AddToClassList("lcu-banner-name");
            nameRow.Add(nameLabel);
            banner.Add(nameRow);

            Label sub = new Label(title);
            sub.name = "banner-subtitle";
            sub.AddToClassList("lcu-banner-sub");
            banner.Add(sub);

            // 3 Challenge Tokens row populated with crisp authentic icons (matching Image #1)
            VisualElement tokens = new VisualElement();
            tokens.AddToClassList("lcu-token-row");
            AbilitySlot[] tokSlots = new AbilitySlot[] { AbilitySlot.Q, AbilitySlot.W, AbilitySlot.R };
            for (int i = 0; i < 3; i++)
            {
                VisualElement tok = new VisualElement();
                tok.AddToClassList("lcu-token");
                tok.style.overflow = Overflow.Hidden;
                if (i == 0 || isHost)
                {
                    tok.AddToClassList("lcu-token--lit");
                    PixelIcons.Apply(tok, PixelIcons.Ability(champ, tokSlots[i]));
                }
                tokens.Add(tok);
            }
            banner.Add(tokens);

            // Role preference badge (Mid Lane) with crisp geometric diamond accent
            VisualElement roleRow = new VisualElement();
            roleRow.AddToClassList("lcu-banner-role");
            roleRow.style.flexDirection = FlexDirection.Row;
            roleRow.style.alignItems = Align.Center;
            VisualElement roleDiamond = new VisualElement();
            roleDiamond.style.width = 6;
            roleDiamond.style.height = 6;
            roleDiamond.style.marginRight = 6;
            roleDiamond.style.backgroundColor = new Color(0.84f, 0.70f, 0.38f);
            roleDiamond.style.rotate = new Rotate(45f);
            Label roleLbl = new Label("ĐƯỜNG GIỮA");
            roleLbl.style.marginTop = 0;
            roleLbl.style.marginBottom = 0;
            roleLbl.style.paddingTop = 0;
            roleLbl.style.paddingBottom = 0;
            roleLbl.style.fontSize = 10;
            roleLbl.style.color = new Color(0.82f, 0.74f, 0.54f);
            roleRow.Add(roleDiamond);
            roleRow.Add(roleLbl);
            banner.Add(roleRow);

            return banner;
        }

        private static VisualElement BuildFriendRow(string name, string statusText, bool online, ChampionId iconChamp)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("lcu-friend-row");
            VisualElement av = new VisualElement();
            av.AddToClassList("lcu-friend-avatar");
            PixelIcons.Apply(av, PixelIcons.Portrait(iconChamp));
            row.Add(av);

            VisualElement meta = new VisualElement();
            meta.style.marginLeft = 8;
            Label n = new Label(name);
            n.AddToClassList("lcu-friend-name");
            Label s = new Label(statusText);
            s.AddToClassList(online ? "lcu-friend-online" : "lcu-friend-ingame");
            meta.Add(n);
            meta.Add(s);
            row.Add(meta);
            return row;
        }

        public void SetUser(string userName)
        {
            string shown = string.IsNullOrEmpty(userName) ? "Chiến Binh" : userName;
            topUserName.text = shown;
            hostBannerName.text = shown;
        }

        public void SetRooms(List<RoomSummary> rooms)
        {
            cachedRooms = rooms ?? new List<RoomSummary>();
            RenderFilteredRooms();
        }

        private void RenderFilteredRooms()
        {
            roomList.Clear();
            string query = (searchInput != null ? searchInput.value : string.Empty).Trim();
            int shown = 0;

            foreach (RoomSummary room in cachedRooms)
            {
                string mode = string.IsNullOrEmpty(room.mode) ? "1V1" : room.mode.ToUpperInvariant();
                if (filterRoomMode != "ALL" && mode != filterRoomMode)
                {
                    continue;
                }
                if (query.Length > 0)
                {
                    bool hit = (room.name != null && room.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        || (room.hostName != null && room.hostName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        || (room.code != null && room.code.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        || mode.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit)
                    {
                        continue;
                    }
                }

                shown++;
                VisualElement row = new VisualElement();
                row.AddToClassList("room-row");
                row.style.alignItems = Align.Center;

                Label modeBadge = UiFactory.Label(FormatModeBadge(mode), null);
                modeBadge.style.width = 76;
                modeBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
                modeBadge.style.fontSize = 11;
                modeBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                modeBadge.style.marginRight = 8;
                modeBadge.style.paddingTop = 2;
                modeBadge.style.paddingBottom = 2;
                modeBadge.style.backgroundColor = mode == "5V5"
                    ? new Color(0.24f, 0.18f, 0.05f, 0.95f)
                    : (mode == "BOT" ? new Color(0.05f, 0.22f, 0.18f, 0.95f) : new Color(0.06f, 0.16f, 0.28f, 0.95f));
                modeBadge.style.color = mode == "5V5"
                    ? new Color(0.95f, 0.80f, 0.36f)
                    : (mode == "BOT" ? new Color(0.36f, 0.90f, 0.72f) : new Color(0.45f, 0.82f, 0.98f));
                row.Add(modeBadge);

                Label name = UiFactory.Label(
                    room.name + "  ·  Chủ: " + room.hostName + "  ·  " + room.playerCount + "/" + room.capacity,
                    null);
                name.enableRichText = false;
                name.AddToClassList("grow");
                row.Add(name);

                Label lockBadge = UiFactory.Label(room.hasPassword ? "KHÓA" : "MỞ", null);
                lockBadge.style.width = 58;
                lockBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
                lockBadge.style.fontSize = 11;
                lockBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
                lockBadge.style.marginRight = 8;
                lockBadge.style.paddingTop = 2;
                lockBadge.style.paddingBottom = 2;
                lockBadge.style.backgroundColor = room.hasPassword
                    ? new Color(0.32f, 0.15f, 0.05f, 0.95f)
                    : new Color(0.06f, 0.24f, 0.14f, 0.95f);
                lockBadge.style.color = room.hasPassword
                    ? new Color(0.98f, 0.72f, 0.28f)
                    : new Color(0.38f, 0.92f, 0.56f);
                row.Add(lockBadge);

                string code = room.code;
                string roomTitle = room.name;
                bool locked = room.hasPassword;
                row.Add(UiFactory.Button("Vào", () =>
                {
                    if (locked)
                    {
                        OpenPasswordPrompt(code, roomTitle);
                    }
                    else
                    {
                        RaiseJoin(code, string.Empty);
                    }
                }));
                roomList.Add(row);
            }

            if (shown == 0)
            {
                string emptyMsg = cachedRooms.Count == 0
                    ? "Chưa có phòng nào đang mở. Hãy tạo phòng mới ở bên dưới."
                    : "Không tìm thấy phòng phù hợp bộ lọc hiện tại.";
                roomList.Add(UiFactory.Label(emptyMsg, "muted"));
            }
        }

        private static string FormatModeBadge(string mode)
        {
            if (mode == "5V5") return "5vs5";
            if (mode == "BOT") return "Đánh máy";
            return "Solo 1v1";
        }

        public void ShowError(string message)
        {
            error.text = message;
            if (IsPasswordModalOpen)
            {
                passwordModalError.text = message;
            }
        }

        private void RaiseRefresh() { if (RefreshRequested != null) RefreshRequested(); }
        private void RaiseProfile() { if (ProfileRequested != null) ProfileRequested(); }
        private void RaiseLogout() { if (LogoutRequested != null) LogoutRequested(); }

        private void RaiseCreate()
        {
            CreateRoomBody body = new CreateRoomBody();
            body.name = roomName.value;
            body.isPrivate = isPrivate.value;
            body.mode = createRoomMode;
            body.password = roomPassword.value;
            body.fillBots = fillBotsToggle.value;
            body.firstBlood = firstBlood.value;
            body.creepScore100 = creepScore.value;
            body.firstTower = firstTower.value;
            if (CreateRequested != null) CreateRequested(body);
        }

        private void RaiseJoinByCode() { RaiseJoin(joinCode.value, joinPassword.value); }

        private void RaiseJoin(string code, string password)
        {
            error.text = string.Empty;
            if (JoinRequested != null) JoinRequested(code, password);
        }

        private void RaiseSolo(string mode, string botChampion)
        {
            error.text = string.Empty;
            if (SoloRequested != null) SoloRequested(mode, botChampion);
        }
    }
}
