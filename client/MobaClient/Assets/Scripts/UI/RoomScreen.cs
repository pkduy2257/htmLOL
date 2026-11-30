using System;
using System.Collections.Generic;
using System.Globalization;
using Moba.Client.Audio;
using Moba.Client.Match;
using Moba.Client.Net;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Phòng chờ: mã phòng, hai ô người chơi, chọn tướng, sẵn sàng, đếm ngược, rời phòng và chat phòng.
    /// Ô tướng dùng chân dung pixel art gốc của người dùng. Lee Sin, Yasuo và Zed chọn được; Shen, Akali, Kennen hiện nhưng bị khóa
    /// cho tới khi có bộ chiêu gốc của từng tướng.
    /// </summary>
    public sealed class RoomScreen
    {
        private readonly Label title;
        private readonly Label code;
        private readonly Label copyConfirm;
        private readonly Button copyInviteButton;
        private readonly VisualElement roomControlsRow;
        private readonly Button switchTeamButton;
        private readonly Button addBotButton;
        private readonly Button fillBotsButton;
        private readonly Button hostStartButton;
        private readonly Label result;
        private readonly ScrollView players;
        private string currentInviteClipboardText;
        private readonly Dictionary<string, Button> championTiles = new Dictionary<string, Button>();
        private readonly Button[] spellButtonsD = new Button[3];
        private readonly Button[] spellButtonsF = new Button[3];
        private SummonerSpell spellD = SummonerSpell.Flash;
        private SummonerSpell spellF = SummonerSpell.Ignite;
        private readonly Button runeButton;
        private readonly VisualElement runeHolder;
        private readonly Button ready;
        private readonly Label countdown;
        private readonly Label error;
        private readonly RunePanel runes;
        private DateTime? countdownEndsAtUtc;
        private bool myReady;
        private SoundBank.Handle draftMusic;
        private readonly VisualElement splashBackdrop;
        private string shownSplashChampion;
        private static readonly Dictionary<string, Texture2D> splashCache = new Dictionary<string, Texture2D>();
        private readonly Button[] previewButtons = new Button[5];
        private readonly Label previewTitle;
        private readonly Label previewMeta;
        private readonly Label previewBody;
        private ChampionId previewChampion = ChampionId.LeeSin;
        private int previewIndex;

        public RoomScreen()
        {
            Root = UiFactory.Screen();

            // Nền Splash Art HD gốc của Riot (đổi mượt theo tướng đang chọn, mờ nhẹ 24% để nổi bật giao diện Hextech)
            splashBackdrop = new VisualElement();
            splashBackdrop.pickingMode = PickingMode.Ignore;
            splashBackdrop.style.position = Position.Absolute;
            splashBackdrop.style.left = 0;
            splashBackdrop.style.right = 0;
            splashBackdrop.style.top = 0;
            splashBackdrop.style.bottom = 0;
            splashBackdrop.style.opacity = 0.36f;
            splashBackdrop.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            Root.Add(splashBackdrop);

            VisualElement header = UiFactory.Row();
            title = UiFactory.Label(string.Empty, "title");
            title.enableRichText = false;
            title.style.marginLeft = 40;
            title.AddToClassList("grow");
            header.Add(title);
            header.Add(UiFactory.Button("Rời phòng", RaiseLeave));
            Root.Add(header);

            VisualElement metaRow = UiFactory.Row();
            metaRow.style.alignItems = Align.Center;
            metaRow.style.marginBottom = 4;
            code = UiFactory.Label(string.Empty, "subtitle");
            code.style.marginRight = 10;
            metaRow.Add(code);
            copyInviteButton = UiFactory.Button("Sao chép lời mời", CopyInviteToClipboard);
            copyInviteButton.style.marginRight = 8;
            metaRow.Add(copyInviteButton);
            copyConfirm = UiFactory.Label(string.Empty, null);
            copyConfirm.style.color = new Color(0.36f, 0.90f, 0.62f);
            copyConfirm.style.fontSize = 12;
            metaRow.Add(copyConfirm);
            Root.Add(metaRow);

            roomControlsRow = UiFactory.Row();
            roomControlsRow.style.alignItems = Align.Center;
            roomControlsRow.style.marginBottom = 6;
            switchTeamButton = UiFactory.Button("Đổi phe (Xanh/Đỏ)", RaiseSwitchTeam);
            switchTeamButton.style.marginRight = 8;
            addBotButton = UiFactory.Button("+ Thêm Bot AI", () => RaiseAddBot(false));
            addBotButton.style.marginRight = 8;
            fillBotsButton = UiFactory.Button("Lấp đầy Bot", () => RaiseAddBot(true));
            fillBotsButton.style.marginRight = 8;
            hostStartButton = UiFactory.PrimaryButton("Bắt đầu ngay (bù Bot)", () => RaiseHostStart(true));
            roomControlsRow.Add(switchTeamButton);
            roomControlsRow.Add(addBotButton);
            roomControlsRow.Add(fillBotsButton);
            roomControlsRow.Add(hostStartButton);
            Root.Add(roomControlsRow);

            result = UiFactory.Label(string.Empty, "subtitle");
            Root.Add(result);

            // Bố cục như màn chọn tướng của client gốc: cột người chơi (hỗ trợ cuộn cho 5vs5) bên trái, lưới tướng và nút sẵn sàng ở giữa.
            VisualElement main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.alignItems = Align.FlexStart;
            main.style.flexShrink = 0;
            players = UiFactory.Scroll();
            players.style.width = 360;
            players.style.maxHeight = 420;
            players.style.flexShrink = 0;
            players.style.marginRight = 12;
            main.Add(players);

            VisualElement pickPanel = UiFactory.Panel();
            pickPanel.style.flexGrow = 1;
            pickPanel.style.flexShrink = 1;
            pickPanel.style.minWidth = 0;
            pickPanel.Add(UiFactory.Label("CHỌN TƯỚNG", "subtitle"));
            VisualElement pickRow = UiFactory.Row();
            pickRow.style.flexWrap = Wrap.Wrap;
            pickRow.style.alignItems = Align.FlexStart;
            pickRow.Add(AddChampionTile("LEE_SIN", "Lee Sin", "LS", true, null));
            pickRow.Add(AddChampionTile("YASUO", "Yasuo", "YS", true, null));
            pickRow.Add(AddChampionTile("ZED", "Zed", "ZD", true, null));
            pickRow.Add(AddChampionTile("SHEN", "Shen", "SH", false, null));
            pickRow.Add(AddChampionTile("AKALI", "Akali", "AK", false, null));
            pickRow.Add(AddChampionTile("KENNEN", "Kennen", "KN", false, null));
            pickPanel.Add(pickRow);

            // Khung Xem Trước 5 Kỹ Năng chuẩn Riot Champion Abilities (P, Q, W, E, R) của tướng đang chọn.
            VisualElement abilitiesPreview = new VisualElement();
            abilitiesPreview.AddToClassList("abilities-preview");
            Label abHeader = UiFactory.Label("BỘ KỸ NĂNG TƯỚNG", "shop-section-title");
            abHeader.style.marginTop = 0;
            abilitiesPreview.Add(abHeader);

            VisualElement abIconsRow = UiFactory.Row();
            abIconsRow.style.marginBottom = 4;
            string[] abKeys = new string[] { "P", "Q", "W", "E", "R" };
            for (int idx = 0; idx < 5; idx++)
            {
                int capturedIdx = idx;
                Button abBtn = new Button(() => SelectAbilityPreview(capturedIdx));
                abBtn.AddToClassList("ability-preview-tile");
                Label keyTag = UiFactory.Label(abKeys[idx], "hud-key");
                keyTag.pickingMode = PickingMode.Ignore;
                abBtn.Add(keyTag);
                previewButtons[idx] = abBtn;
                abIconsRow.Add(abBtn);
            }
            abilitiesPreview.Add(abIconsRow);

            previewTitle = UiFactory.Label(string.Empty, "ability-preview-title");
            abilitiesPreview.Add(previewTitle);
            previewMeta = UiFactory.Label(string.Empty, "ability-preview-meta");
            abilitiesPreview.Add(previewMeta);
            previewBody = UiFactory.Label(string.Empty, "ability-preview-body");
            previewBody.style.whiteSpace = WhiteSpace.Normal;
            previewBody.style.flexShrink = 1;
            abilitiesPreview.Add(previewBody);
            pickPanel.Add(abilitiesPreview);
            RefreshAbilityPreview(ChampionId.LeeSin);

            // Thanh Loadout ngang chuẩn LMHT: Ô D | Ô F | Bảng Ngọc | Nút Sẵn Sàng nằm gọn trên 1 hàng không tràn màn 720p.
            VisualElement loadoutRow = UiFactory.Row();
            loadoutRow.style.alignItems = Align.Center;
            loadoutRow.style.marginTop = 4;
            loadoutRow.style.marginBottom = 0;

            VisualElement spellsBlock = new VisualElement();
            spellsBlock.style.marginRight = 14;
            spellsBlock.Add(BuildSpellRow("D", true));
            spellsBlock.Add(BuildSpellRow("F", false));
            loadoutRow.Add(spellsBlock);
            RefreshSpellButtons();

            runes = new RunePanel();
            runes.SaveRequested += RaiseRunes;

            VisualElement runeColumn = new VisualElement();
            runeColumn.style.alignItems = Align.Center;
            runeColumn.style.marginRight = 16;
            runeHolder = new VisualElement();
            runeHolder.style.width = 58;
            runeHolder.style.height = 58;
            runeHolder.style.alignItems = Align.Center;
            runeHolder.style.justifyContent = Justify.Center;
            runeHolder.style.borderTopLeftRadius = 29;
            runeHolder.style.borderTopRightRadius = 29;
            runeHolder.style.borderBottomLeftRadius = 29;
            runeHolder.style.borderBottomRightRadius = 29;
            runeButton = new Button(runes.Toggle);
            runeButton.style.width = 50;
            runeButton.style.height = 50;
            runeButton.style.marginLeft = 0;
            runeButton.style.marginRight = 0;
            runeButton.style.marginTop = 0;
            runeButton.style.marginBottom = 0;
            runeButton.style.paddingLeft = 0;
            runeButton.style.paddingRight = 0;
            runeButton.style.paddingTop = 0;
            runeButton.style.paddingBottom = 0;
            runeButton.style.borderTopWidth = 0;
            runeButton.style.borderBottomWidth = 0;
            runeButton.style.borderLeftWidth = 0;
            runeButton.style.borderRightWidth = 0;
            runeButton.style.borderTopLeftRadius = 25;
            runeButton.style.borderTopRightRadius = 25;
            runeButton.style.borderBottomLeftRadius = 25;
            runeButton.style.borderBottomRightRadius = 25;
            runeButton.style.fontSize = 16;
            runeButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            runeHolder.Add(runeButton);
            runeColumn.Add(runeHolder);
            Label runeLbl = UiFactory.Label("Bảng ngọc", "muted");
            runeLbl.style.fontSize = 11;
            runeColumn.Add(runeLbl);
            loadoutRow.Add(runeColumn);
            RefreshRuneButton();

            ready = UiFactory.PrimaryButton("Sẵn sàng", RaiseReady);
            ready.style.fontSize = 18;
            ready.style.paddingLeft = 32;
            ready.style.paddingRight = 32;
            ready.style.paddingTop = 10;
            ready.style.paddingBottom = 10;
            loadoutRow.Add(ready);
            countdown = UiFactory.Label(string.Empty, "countdown");
            countdown.style.fontSize = 28;
            countdown.AddToClassList("grow");
            loadoutRow.Add(countdown);
            pickPanel.Add(loadoutRow);
            main.Add(pickPanel);
            Root.Add(main);

            error = UiFactory.Label(string.Empty, "error-text");
            Root.Add(error);

            Chat = new ChatPanel("Chat phòng");
            Root.Add(Chat.Root);

            // Thêm sau cùng để bảng ngọc nổi lên trên mọi phần khác của phòng.
            Root.Add(runes.Root);

            Root.schedule.Execute(UpdateCountdown).Every(100);
        }

        public VisualElement Root { get; }

        public ChatPanel Chat { get; }

        public event Action LeaveRequested;
        public event Action<string> PickRequested;
        public event Action<RunePage> RunesRequested;
        public event Action<SummonerSpell, SummonerSpell> SpellsRequested;
        public event Action<bool> ReadyRequested;
        public event Action SwitchTeamRequested;
        public event Action<bool> AddBotRequested;
        public event Action<bool> HostStartRequested;

        public void ShowRunesSaved(RunePage page)
        {
            runes.MarkSaved(page);
            RefreshRuneButton();
        }

        /// <summary>Trang ngọc đã lưu, dùng để hiện ngọc chủ đạo trong HUD khi vào trận; null nếu chưa lưu.</summary>
        public RunePage SavedRunes
        {
            get { return runes.SavedPage; }
        }

        /// <summary>Ô ngọc tròn hiện biểu tượng pixel của ngọc chủ đạo đã lưu (thiếu tranh thì chữ viết tắt với màu hệ); chưa lưu thì là ô trống.</summary>
        private void RefreshRuneButton()
        {
            RunePage page = runes.SavedPage;
            if (page == null)
            {
                runeButton.text = "+";
                runeButton.style.color = new Color(0.7f, 0.65f, 0.5f);
                runeButton.style.backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f);
                runeButton.style.backgroundImage = StyleKeyword.None;
                SetCircleBorder(runeHolder, new Color(0.4f, 0.34f, 0.2f));
                return;
            }
            RuneDefinition keystone = RuneCatalog.Find(page.Runes[0]);
            Color color = RunePanel.TreeColor(page.PrimaryTree);
            Texture2D art = PixelIcons.Rune(keystone.Id);
            if (art != null)
            {
                runeButton.text = string.Empty;
                PixelIcons.Apply(runeButton, art);
                runeButton.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
            else
            {
                runeButton.text = RunePanel.RuneInitials(keystone.Name);
                runeButton.style.color = Color.white;
                runeButton.style.backgroundColor = new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, 1f);
                runeButton.style.backgroundImage = StyleKeyword.None;
            }
            SetCircleBorder(runeHolder, new Color(0.88f, 0.74f, 0.36f));
        }

        private static void SetCircleBorder(VisualElement element, Color color)
        {
            element.style.borderTopWidth = 3;
            element.style.borderBottomWidth = 3;
            element.style.borderLeftWidth = 3;
            element.style.borderRightWidth = 3;
            element.style.borderTopColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderRightColor = color;
        }

        private static readonly SummonerSpell[] SpellChoices = new SummonerSpell[] { SummonerSpell.Flash, SummonerSpell.Ignite, SummonerSpell.Heal };

        /// <summary>Một hàng chọn phép cho ô phím key: ba nút biểu tượng pixel kèm tên.</summary>
        private VisualElement BuildSpellRow(string key, bool slotD)
        {
            VisualElement row = UiFactory.Row();
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 4;
            Label keyLabel = UiFactory.Label("Ô " + key, "muted");
            keyLabel.style.width = 32;
            keyLabel.style.fontSize = 12;
            row.Add(keyLabel);
            for (int index = 0; index < SpellChoices.Length; index++)
            {
                SummonerSpell spell = SpellChoices[index];
                VisualElement choice = new VisualElement();
                choice.style.alignItems = Align.Center;
                choice.style.marginRight = 6;
                Button button = new Button(() => ChooseSpell(spell, slotD));
                button.style.width = 36;
                button.style.height = 36;
                button.style.marginLeft = 0;
                button.style.marginRight = 0;
                button.style.marginTop = 0;
                button.style.marginBottom = 0;
                button.style.paddingLeft = 0;
                button.style.paddingRight = 0;
                button.style.paddingTop = 0;
                button.style.paddingBottom = 0;
                button.style.backgroundColor = new Color(0.05f, 0.07f, 0.12f, 1f);
                PixelIcons.Apply(button, PixelIcons.Summoner(spell));
                choice.Add(button);
                row.Add(choice);
                if (slotD)
                {
                    spellButtonsD[index] = button;
                }
                else
                {
                    spellButtonsF[index] = button;
                }
            }
            return row;
        }

        private void ChooseSpell(SummonerSpell spell, bool slotD)
        {
            SummonerSpell newD = spellD;
            SummonerSpell newF = spellF;
            if (slotD)
            {
                if (spell == newF)
                {
                    newF = newD;
                }
                newD = spell;
            }
            else
            {
                if (spell == newD)
                {
                    newD = newF;
                }
                newF = spell;
            }
            spellD = newD;
            spellF = newF;
            RefreshSpellButtons();
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            error.text = string.Empty;
            if (SpellsRequested != null)
            {
                SpellsRequested(newD, newF);
            }
        }

        /// <summary>Viền vàng cho phép đang chọn ở mỗi ô, viền tối cho các phép còn lại.</summary>
        private void RefreshSpellButtons()
        {
            for (int index = 0; index < SpellChoices.Length; index++)
            {
                SetSpellBorder(spellButtonsD[index], SpellChoices[index] == spellD);
                SetSpellBorder(spellButtonsF[index], SpellChoices[index] == spellF);
            }
        }

        private static void SetSpellBorder(Button button, bool chosen)
        {
            Color border = new Color(0.3f, 0.26f, 0.16f);
            if (chosen)
            {
                border = new Color(0.9f, 0.76f, 0.38f);
            }
            button.style.borderTopWidth = 2;
            button.style.borderBottomWidth = 2;
            button.style.borderLeftWidth = 2;
            button.style.borderRightWidth = 2;
            button.style.borderTopColor = border;
            button.style.borderBottomColor = border;
            button.style.borderLeftColor = border;
            button.style.borderRightColor = border;
            if (chosen)
            {
                button.style.opacity = 1f;
            }
            else
            {
                button.style.opacity = 0.7f;
            }
        }

        /// <summary>Tạo ô chọn tướng và nhớ nó theo tên API để tô viền ô đang chọn; tướng chưa mở không có hành động bấm.</summary>
        private Button AddChampionTile(string apiName, string name, string initials, bool available, string note)
        {
            Action onClick = null;
            if (available)
            {
                onClick = () => RaisePick(apiName);
            }
            Button tile = BuildChampionTile(name, initials, PortraitOf(apiName), note, available, onClick);
            championTiles[apiName] = tile;
            return tile;
        }

        /// <summary>Chân dung pixel art gốc của tướng (tranh mẫu của người dùng); tướng không có tranh thì trả về null (ô hiện chữ viết tắt).</summary>
        private static Texture2D PortraitOf(string champion)
        {
            return PixelIcons.Portrait(ChampionCatalog.FromApiName(champion));
        }

        /// <summary>
        /// Thẻ chọn tướng: ô chân dung (tranh pixel art gốc, hoặc chữ viết tắt lớn khi chưa có tranh), tên và ghi chú; tướng chưa mở thì
        /// mờ và không bấm được.
        /// </summary>
        private static Button BuildChampionTile(string name, string initials, Texture2D art, string note, bool available, Action onClick)
        {
            Button tile = new Button(onClick);
            tile.style.width = 96;
            tile.style.height = 114;
            tile.style.marginRight = 8;
            tile.style.marginBottom = 6;
            tile.style.flexDirection = FlexDirection.Column;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            tile.style.backgroundColor = new Color(0.05f, 0.07f, 0.12f, 1f);
            tile.style.borderTopWidth = 2;
            tile.style.borderBottomWidth = 2;
            tile.style.borderLeftWidth = 2;
            tile.style.borderRightWidth = 2;
            Color border = new Color(0.3f, 0.26f, 0.16f);
            tile.style.borderTopColor = border;
            tile.style.borderBottomColor = border;
            tile.style.borderLeftColor = border;
            tile.style.borderRightColor = border;

            if (art != null)
            {
                VisualElement picture = new VisualElement();
                picture.pickingMode = PickingMode.Ignore;
                picture.style.width = 74;
                picture.style.height = 74;
                picture.style.marginBottom = 4;
                picture.style.backgroundImage = new StyleBackground(art);
                picture.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                tile.Add(picture);
            }
            else
            {
                Label portrait = UiFactory.Label(initials, null);
                portrait.pickingMode = PickingMode.Ignore;
                portrait.style.fontSize = 38;
                portrait.style.unityFontStyleAndWeight = FontStyle.Bold;
                portrait.style.color = new Color(0.82f, 0.68f, 0.38f);
                portrait.style.height = 92;
                portrait.style.unityTextAlign = TextAnchor.MiddleCenter;
                portrait.style.marginBottom = 6;
                tile.Add(portrait);
            }

            Label label = UiFactory.Label(name, null);
            label.pickingMode = PickingMode.Ignore;
            label.style.fontSize = 14;
            tile.Add(label);

            if (!string.IsNullOrEmpty(note))
            {
                Label noteLabel = UiFactory.Label(note, "muted");
                noteLabel.pickingMode = PickingMode.Ignore;
                noteLabel.style.fontSize = 10;
                tile.Add(noteLabel);
            }

            if (!available)
            {
                Label soon = UiFactory.Label("Sắp có", "muted");
                soon.pickingMode = PickingMode.Ignore;
                soon.style.fontSize = 11;
                tile.Add(soon);
                tile.SetEnabled(false);
                tile.style.opacity = 0.6f;
            }
            return tile;
        }

        /// <summary>Mở hoặc đóng bảng ngọc (cũng dùng cho kiểm thử ngầm).</summary>
        public void ToggleRunes()
        {
            runes.Toggle();
        }

        private void SelectAbilityPreview(int index)
        {
            previewIndex = Mathf.Clamp(index, 0, 4);
            SoundBank.Play(SoundCues.ButtonClick(), 0.55f);
            RefreshAbilityPreview(previewChampion);
        }

        private void RefreshAbilityPreview(ChampionId champ)
        {
            if (champ == ChampionId.None) champ = ChampionId.LeeSin;
            previewChampion = champ;
            PixelIcons.Apply(previewButtons[0], PixelIcons.Passive(champ));
            PixelIcons.Apply(previewButtons[1], PixelIcons.Ability(champ, AbilitySlot.Q));
            PixelIcons.Apply(previewButtons[2], PixelIcons.Ability(champ, AbilitySlot.W));
            PixelIcons.Apply(previewButtons[3], PixelIcons.Ability(champ, AbilitySlot.E));
            PixelIcons.Apply(previewButtons[4], PixelIcons.Ability(champ, AbilitySlot.R));

            for (int i = 0; i < 5; i++)
            {
                previewButtons[i].EnableInClassList("ability-preview-tile--active", i == previewIndex);
            }

            TooltipContent info = previewIndex == 0
                ? AbilityTooltips.Passive(champ)
                : AbilityTooltips.Ability(champ, (AbilitySlot)(previewIndex - 1), 1);
            if (info == null)
            {
                return;
            }
            previewTitle.text = info.Title;
            if (!string.IsNullOrEmpty(info.Cost) && !string.IsNullOrEmpty(info.Cooldown))
            {
                previewMeta.text = info.Cost + "   ·   " + info.Cooldown;
            }
            else if (!string.IsNullOrEmpty(info.Cooldown))
            {
                previewMeta.text = info.Cooldown;
            }
            else
            {
                previewMeta.text = "NỘI TẠI";
            }
            previewBody.text = info.Body;
        }

        public void Show(RoomDetail room, string myUserId)
        {
            if (draftMusic == null)
            {
                SoundBank.Play(SoundCues.ChampSelectIntro(), 0.85f);
                draftMusic = SoundBank.PlayLoop2D(SoundCues.ChampSelectDraftMusic(), 0.45f);
            }

            title.text = room.name;
            string mode = string.IsNullOrEmpty(room.mode) ? "1V1" : room.mode.ToUpperInvariant();
            string modeLabel = mode == "5V5" ? "5vs5 Tùy chọn" : (mode == "BOT" ? "Đấu với Máy AI" : (mode == "PRACTICE" ? "Phòng Tập" : "Solo 1vs1"));
            int cap = room.capacity > 0 ? room.capacity : 2;
            string lockTag = room.hasPassword ? "KHÓA" : (room.isPrivate ? "RIÊNG TƯ" : "MỞ");
            string pwHint = (!string.IsNullOrEmpty(room.invitePassword)) ? ("  ·  Mật khẩu: " + room.invitePassword) : string.Empty;
            code.text = modeLabel + "  ·  Mã: " + room.code + "  [" + lockTag + "]  (" + room.players.Count + "/" + cap + ")" + pwHint;

            currentInviteClipboardText = string.IsNullOrEmpty(room.invitePassword)
                ? ("Mã phòng: " + room.code)
                : ("Mã phòng: " + room.code + " | Mật khẩu: " + room.invitePassword);
            copyConfirm.text = string.Empty;

            bool isHost = room.hostUserId == myUserId;
            bool isPractice = mode == "PRACTICE";
            bool hasOpenSlot = room.players.Count < cap;
            roomControlsRow.style.display = isPractice ? DisplayStyle.None : DisplayStyle.Flex;
            switchTeamButton.style.display = isPractice ? DisplayStyle.None : DisplayStyle.Flex;
            addBotButton.style.display = (isHost && !isPractice && hasOpenSlot) ? DisplayStyle.Flex : DisplayStyle.None;
            fillBotsButton.style.display = (isHost && !isPractice && hasOpenSlot && cap > 2) ? DisplayStyle.Flex : DisplayStyle.None;
            hostStartButton.style.display = (isHost && !isPractice && (mode == "5V5" || mode == "BOT")) ? DisplayStyle.Flex : DisplayStyle.None;

            players.Clear();
            myReady = false;
            string myChampion = string.Empty;
            // Phép bổ trợ của mình đọc trước để thẻ người chơi và hai hàng chọn phép cùng hiện đúng lần vẽ này.
            foreach (RoomPlayerData player in room.players)
            {
                if (player.userId == myUserId)
                {
                    SummonerSpell shownD = SummonerKit.FromApiName(player.spellD);
                    SummonerSpell shownF = SummonerKit.FromApiName(player.spellF);
                    if (SummonerKit.IsValidPair(shownD, shownF))
                    {
                        spellD = shownD;
                        spellF = shownF;
                        RefreshSpellButtons();
                    }
                }
            }

            List<RoomPlayerData> bluePlayers = new List<RoomPlayerData>();
            List<RoomPlayerData> redPlayers = new List<RoomPlayerData>();
            foreach (RoomPlayerData player in room.players)
            {
                if (player.userId == myUserId)
                {
                    myReady = player.isReady;
                    myChampion = player.champion;
                }
                if (string.Equals(player.team, "RED", StringComparison.OrdinalIgnoreCase))
                {
                    redPlayers.Add(player);
                }
                else
                {
                    bluePlayers.Add(player);
                }
            }

            bool compactCards = cap > 2;
            int teamCap = Mathf.Max(1, cap / 2);
            AddTeamHeader("ĐỘI XANH (" + bluePlayers.Count + "/" + teamCap + ")", new Color(0.32f, 0.72f, 0.98f));
            foreach (RoomPlayerData player in bluePlayers)
            {
                bool mine = player.userId == myUserId;
                players.Add(BuildPlayerCard(player, room.hostUserId, mine, runes.SavedPage, spellD, spellF, compactCards));
            }
            if (!isPractice)
            {
                AddTeamHeader("ĐỘI ĐỎ (" + redPlayers.Count + "/" + teamCap + ")", new Color(0.94f, 0.40f, 0.36f));
                foreach (RoomPlayerData player in redPlayers)
                {
                    bool mine = player.userId == myUserId;
                    players.Add(BuildPlayerCard(player, room.hostUserId, mine, runes.SavedPage, spellD, spellF, compactCards));
                }
                if (redPlayers.Count == 0 && bluePlayers.Count < cap)
                {
                    VisualElement waiting = UiFactory.Panel();
                    waiting.Add(UiFactory.Label("Đang chờ đối thủ hoặc bấm '+ Thêm Bot AI'...", "muted"));
                    waiting.Add(UiFactory.Label("Gửi mã phòng" + (room.hasPassword ? " & mật khẩu" : string.Empty) + " cho bạn bè để vào cùng.", "muted"));
                    players.Add(waiting);
                }
            }
            foreach (KeyValuePair<string, Button> entry in championTiles)
            {
                Color tileBorder = new Color(0.3f, 0.26f, 0.16f);
                if (entry.Key == myChampion)
                {
                    tileBorder = new Color(0.9f, 0.76f, 0.38f);
                }
                entry.Value.style.borderTopColor = tileBorder;
                entry.Value.style.borderBottomColor = tileBorder;
                entry.Value.style.borderLeftColor = tileBorder;
                entry.Value.style.borderRightColor = tileBorder;
            }
            UpdateSplashBackdrop(myChampion);
            ChampionId chosenChamp = ChampionCatalog.FromApiName(myChampion);
            RefreshAbilityPreview(chosenChamp == ChampionId.None ? ChampionId.LeeSin : chosenChamp);

            if (myReady)
            {
                ready.text = "Bỏ sẵn sàng";
            }
            else
            {
                ready.text = "Sẵn sàng";
            }

            countdownEndsAtUtc = null;
            if (room.state == "COUNTDOWN" && !string.IsNullOrEmpty(room.countdownEndsAt))
            {
                DateTimeOffset parsed;
                if (DateTimeOffset.TryParse(room.countdownEndsAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                {
                    countdownEndsAtUtc = parsed.UtcDateTime;
                }
            }
            UpdateCountdown();
        }

        public void ShowError(string message)
        {
            error.text = message;
        }

        /// <summary>
        /// Kết quả trận vừa đấu (rỗng nếu chưa đấu trận nào trong phòng này).
        /// </summary>
        public void ShowResult(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                result.text = string.Empty;
                result.style.display = DisplayStyle.None;
                return;
            }
            result.text = message + ". Sẵn sàng để đấu lại.";
            result.style.display = DisplayStyle.Flex;
        }

        private void AddTeamHeader(string text, Color color)
        {
            Label lbl = UiFactory.Label(text, null);
            lbl.style.color = color;
            lbl.style.fontSize = 12;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.marginTop = 4;
            lbl.style.marginBottom = 2;
            players.Add(lbl);
        }

        private void CopyInviteToClipboard()
        {
            if (string.IsNullOrEmpty(currentInviteClipboardText))
            {
                return;
            }
            GUIUtility.systemCopyBuffer = currentInviteClipboardText;
            copyConfirm.text = "Đã sao chép!";
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
        }

        private void RaiseSwitchTeam()
        {
            error.text = string.Empty;
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            if (SwitchTeamRequested != null) SwitchTeamRequested();
        }

        private void RaiseAddBot(bool fillAll)
        {
            error.text = string.Empty;
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            if (AddBotRequested != null) AddBotRequested(fillAll);
        }

        private void RaiseHostStart(bool fillBots)
        {
            error.text = string.Empty;
            SoundBank.Play(SoundCues.ChampSelectLockIn(), 0.9f);
            if (HostStartRequested != null) HostStartRequested(fillBots);
        }

        /// <summary>
        /// Thẻ người chơi: biểu tượng tướng tròn lớn bên trái, bên phải tên, tên tướng, ngọc chủ đạo và trạng thái sẵn sàng.
        /// Hỗ trợ chế độ gọn (compact) cho phòng 5vs5 (10 slot).
        /// </summary>
        private static VisualElement BuildPlayerCard(RoomPlayerData player, string hostUserId, bool mine, RunePage myRunes, SummonerSpell myD, SummonerSpell myF, bool compact)
        {
            VisualElement card = UiFactory.Panel();
            card.style.flexDirection = FlexDirection.Row;
            card.style.alignItems = Align.Center;
            if (compact)
            {
                card.style.paddingTop = 4;
                card.style.paddingBottom = 4;
                card.style.paddingLeft = 8;
                card.style.paddingRight = 8;
                card.style.marginBottom = 4;
            }

            VisualElement emblem = new VisualElement();
            emblem.pickingMode = PickingMode.Ignore;
            float boxSize = compact ? 40 : 72;
            float artSize = compact ? 34f : 66f;
            emblem.style.width = boxSize;
            emblem.style.height = boxSize;
            emblem.style.flexShrink = 0;
            emblem.style.alignItems = Align.Center;
            emblem.style.justifyContent = Justify.Center;
            emblem.style.backgroundColor = new Color(0.1f, 0.09f, 0.06f, 1f);
            emblem.style.marginRight = compact ? 10 : 14;
            emblem.style.borderTopWidth = compact ? 2 : 3;
            emblem.style.borderBottomWidth = compact ? 2 : 3;
            emblem.style.borderLeftWidth = compact ? 2 : 3;
            emblem.style.borderRightWidth = compact ? 2 : 3;
            Color ring = new Color(0.62f, 0.5f, 0.28f);
            if (player.isReady)
            {
                ring = new Color(0.45f, 0.85f, 0.5f);
            }
            emblem.style.borderTopColor = ring;
            emblem.style.borderBottomColor = ring;
            emblem.style.borderLeftColor = ring;
            emblem.style.borderRightColor = ring;
            Texture2D portraitArt = PortraitOf(player.champion);
            if (portraitArt != null)
            {
                emblem.Add(PixelIcons.Box(portraitArt, artSize));
            }
            else
            {
                Label initials = UiFactory.Label("?", null);
                initials.pickingMode = PickingMode.Ignore;
                initials.style.fontSize = compact ? 18 : 30;
                initials.style.unityFontStyleAndWeight = FontStyle.Bold;
                initials.style.color = new Color(0.9f, 0.76f, 0.4f);
                emblem.Add(initials);
            }
            card.Add(emblem);

            VisualElement text = new VisualElement();
            text.style.flexGrow = 1;
            text.style.flexShrink = 1;
            text.style.minWidth = 0;
            string name = player.userName;
            if (player.userId == hostUserId)
            {
                name = name + " (Chủ)";
            }
            else if (player.isBot)
            {
                name = name + " [AI]";
            }
            Label nameLabel = UiFactory.Label(name, compact ? null : "subtitle");
            nameLabel.enableRichText = false;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            if (compact)
            {
                nameLabel.style.fontSize = 13;
                nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            text.Add(nameLabel);

            if (compact)
            {
                string readyTxt = player.isReady ? "SẴN SÀNG" : "Chưa sẵn sàng";
                Label subLine = UiFactory.Label(ChampionDisplayName(player.champion) + "  ·  " + readyTxt, player.isReady ? "ready-badge" : "muted");
                subLine.style.fontSize = 11;
                text.Add(subLine);
                card.Add(text);
                return card;
            }

            text.Add(UiFactory.Label("Tướng: " + ChampionDisplayName(player.champion), null));
            if (mine && myRunes != null)
            {
                RuneDefinition keystone = RuneCatalog.Find(myRunes.Runes[0]);
                Label runeLine = UiFactory.Label("Ngọc: " + keystone.Name + " · " + RuneCatalog.TreeName(myRunes.SecondaryTree), null);
                runeLine.style.color = RunePanel.TreeColor(myRunes.PrimaryTree);
                text.Add(runeLine);
            }
            else if (mine)
            {
                text.Add(UiFactory.Label("Ngọc: chưa chọn", "muted"));
            }
            else
            {
                text.Add(UiFactory.Label("Ngọc: ẩn", "muted"));
            }
            if (mine)
            {
                text.Add(UiFactory.Label("Phép: " + SummonerKit.DisplayName(myD) + " · " + SummonerKit.DisplayName(myF), null));
            }
            else
            {
                text.Add(UiFactory.Label("Phép: ẩn", "muted"));
            }
            if (player.isReady)
            {
                text.Add(UiFactory.Label("SẴN SÀNG", "ready-badge"));
            }
            else
            {
                text.Add(UiFactory.Label("Chưa sẵn sàng", "muted"));
            }
            card.Add(text);
            return card;
        }

        private static string ChampionDisplayName(string champion)
        {
            if (champion == "LEE_SIN")
            {
                return "Lee Sin";
            }
            if (champion == "YASUO")
            {
                return "Yasuo";
            }
            if (champion == "ZED")
            {
                return "Zed";
            }
            if (champion == "SHEN")
            {
                return "Shen";
            }
            if (champion == "AKALI")
            {
                return "Akali";
            }
            if (champion == "KENNEN")
            {
                return "Kennen";
            }
            return "chưa chọn";
        }

        private void UpdateCountdown()
        {
            if (countdownEndsAtUtc == null)
            {
                countdown.text = string.Empty;
                return;
            }

            double seconds = (countdownEndsAtUtc.Value - DateTime.UtcNow).TotalSeconds;
            int shown = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            countdown.text = "Vào trận sau " + shown;
        }

        public void StopMusic()
        {
            if (draftMusic != null)
            {
                SoundBank.Stop(draftMusic);
                draftMusic = null;
            }
        }

        private void UpdateSplashBackdrop(string champion)
        {
            string key = "LeeSin";
            if (champion == "YASUO") key = "Yasuo";
            else if (champion == "ZED") key = "Zed";
            if (key == shownSplashChampion)
            {
                return;
            }
            shownSplashChampion = key;
            Texture2D tex;
            if (!splashCache.TryGetValue(key, out tex))
            {
                TextAsset asset = Resources.Load<TextAsset>("UI/splash_" + key);
                if (asset != null && asset.bytes != null && asset.bytes.Length > 0)
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(tex, asset.bytes, false))
                    {
                        tex.filterMode = FilterMode.Bilinear;
                        tex.wrapMode = TextureWrapMode.Clamp;
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(tex);
                        tex = null;
                    }
                }
                splashCache[key] = tex;
            }
            if (tex != null)
            {
                splashBackdrop.style.backgroundImage = new StyleBackground(tex);
            }
        }

        private void RaiseLeave()
        {
            StopMusic();
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            if (LeaveRequested != null)
            {
                LeaveRequested();
            }
        }

        private void RaisePick(string champion)
        {
            error.text = string.Empty;
            SoundBank.Play(SoundCues.ChampSelectPick(), 0.85f);
            ChampionId cid = ParseChampionId(champion);
            SoundCue vo = SoundCues.ChampionSelectVo(cid);
            if (vo != null)
            {
                SoundBank.Play(vo, 0.95f);
            }
            if (PickRequested != null)
            {
                PickRequested(champion);
            }
        }

        private void RaiseRunes(RunePage page)
        {
            error.text = string.Empty;
            SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            if (RunesRequested != null)
            {
                RunesRequested(page);
            }
        }

        private void RaiseReady()
        {
            error.text = string.Empty;
            if (!myReady)
            {
                SoundBank.Play(SoundCues.ChampSelectLockIn(), 0.95f);
                SoundBank.Play(SoundCues.ChampionStinger(previewChampion), 0.85f);
                SoundCue vo = SoundCues.ChampionSelectVo(previewChampion);
                if (vo != null)
                {
                    SoundBank.Play(vo, 0.95f);
                }
            }
            else
            {
                SoundBank.Play(SoundCues.ButtonClick(), 0.7f);
            }
            if (ReadyRequested != null)
            {
                ReadyRequested(!myReady);
            }
        }

        private static ChampionId ParseChampionId(string champion)
        {
            if (champion == "YASUO") return ChampionId.Yasuo;
            if (champion == "ZED") return ChampionId.Zed;
            if (champion == "LEE_SIN") return ChampionId.LeeSin;
            return ChampionId.None;
        }
    }
}
