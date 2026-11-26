using System.Collections.Generic;
using Moba.Client.Net;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// League of Legends-style match Loading Screen displaying vertical HD champion cards
    /// (loadscreen_LeeSin / loadscreen_Yasuo / loadscreen_Zed) for Blue vs Red teams with summoner spells,
    /// player names, VS emblem, and Hextech loading progress bar.
    /// </summary>
    public sealed class LoadingScreen
    {
        private static readonly Dictionary<string, Texture2D> cardCache = new Dictionary<string, Texture2D>();

        private readonly VisualElement blueCard;
        private readonly Label blueChampName;
        private readonly Label bluePlayerName;
        private readonly VisualElement blueSpellD;
        private readonly VisualElement blueSpellF;

        private readonly VisualElement redCard;
        private readonly Label redChampName;
        private readonly Label redPlayerName;
        private readonly VisualElement redSpellD;
        private readonly VisualElement redSpellF;

        private readonly VisualElement progressFill;
        private readonly Label progressLabel;
        private readonly Label subtitle;

        public LoadingScreen()
        {
            Root = new VisualElement();
            Root.AddToClassList("loading-overlay");
            Root.style.display = DisplayStyle.None;

            Label header = UiFactory.Label("SUMMONER'S RIFT · ĐƯỜNG GIỮA", "title");
            header.style.marginBottom = 4;
            header.style.fontSize = 24;
            Root.Add(header);

            subtitle = UiFactory.Label("Đang tải trận đấu...", "muted");
            subtitle.style.marginBottom = 18;
            Root.Add(subtitle);

            VisualElement row = new VisualElement();
            row.AddToClassList("loading-row");

            blueCard = BuildCard(true, out blueChampName, out bluePlayerName, out blueSpellD, out blueSpellF);
            row.Add(blueCard);

            Label vs = UiFactory.Label("VS", "loading-vs");
            row.Add(vs);

            redCard = BuildCard(false, out redChampName, out redPlayerName, out redSpellD, out redSpellF);
            row.Add(redCard);

            Root.Add(row);

            VisualElement barTrack = new VisualElement();
            barTrack.AddToClassList("loading-bar-track");
            progressFill = new VisualElement();
            progressFill.AddToClassList("loading-bar-fill");
            progressFill.style.width = Length.Percent(0f);
            barTrack.Add(progressFill);
            Root.Add(barTrack);

            progressLabel = UiFactory.Label("0%", "hud-tooltip-meta");
            progressLabel.style.marginTop = 6;
            progressLabel.style.fontSize = 13;
            Root.Add(progressLabel);
        }

        public VisualElement Root { get; }

        public bool IsVisible
        {
            get { return Root.style.display == DisplayStyle.Flex; }
        }

        public void Show(RoomDetail room, bool isPracticeMode)
        {
            RoomPlayerData blue = null;
            RoomPlayerData red = null;
            if (room != null && room.players != null)
            {
                foreach (RoomPlayerData p in room.players)
                {
                    if (p.userId == room.hostUserId)
                    {
                        blue = p;
                    }
                    else
                    {
                        red = p;
                    }
                }
            }

            ApplyCard(blueCard, blueChampName, bluePlayerName, blueSpellD, blueSpellF,
                blue != null ? blue.champion : "LEE_SIN",
                blue != null ? blue.userName : "Phe Xanh",
                blue != null ? blue.spellD : "FLASH",
                blue != null ? blue.spellF : "IGNITE");

            if (isPracticeMode && red == null)
            {
                ApplyCard(redCard, redChampName, redPlayerName, redSpellD, redSpellF,
                    "YASUO", "Phòng Tập (Hình Nộm)", "FLASH", "IGNITE");
                subtitle.text = "PHÒNG TẬP · KHỞI TẠO SÂN TẬP";
            }
            else
            {
                ApplyCard(redCard, redChampName, redPlayerName, redSpellD, redSpellF,
                    red != null ? red.champion : "YASUO",
                    red != null ? red.userName : "Phe Đỏ",
                    red != null ? red.spellD : "FLASH",
                    red != null ? red.spellF : "IGNITE");
                subtitle.text = "ĐẤU TRƯỜNG CÔNG LÝ · 1V1 ĐƯỜNG GIỮA";
            }

            SetProgress(0.15f);
            Root.style.display = DisplayStyle.Flex;
        }

        public void SetProgress(float ratio)
        {
            float clamped = Mathf.Clamp01(ratio);
            progressFill.style.width = Length.Percent(clamped * 100f);
            progressLabel.text = Mathf.RoundToInt(clamped * 100f) + "%";
        }

        public void Hide()
        {
            Root.style.display = DisplayStyle.None;
        }

        private static VisualElement BuildCard(bool isBlue, out Label champName, out Label playerName, out VisualElement spellD, out VisualElement spellF)
        {
            VisualElement card = new VisualElement();
            card.AddToClassList("loading-card");
            card.AddToClassList(isBlue ? "loading-card--blue" : "loading-card--red");
            card.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;

            VisualElement footer = new VisualElement();
            footer.AddToClassList("loading-card-footer");

            champName = UiFactory.Label("LEE SIN", "loading-champ-name");
            footer.Add(champName);

            playerName = UiFactory.Label("Người chơi", "loading-player-name");
            footer.Add(playerName);

            VisualElement spells = new VisualElement();
            spells.style.flexDirection = FlexDirection.Row;
            spells.style.justifyContent = Justify.Center;

            spellD = PixelIcons.Box(null, 30f);
            spellD.style.marginRight = 8;
            SetGoldBorder(spellD);
            spells.Add(spellD);

            spellF = PixelIcons.Box(null, 30f);
            SetGoldBorder(spellF);
            spells.Add(spellF);

            footer.Add(spells);
            card.Add(footer);
            return card;
        }

        private static void ApplyCard(VisualElement card, Label champLabel, Label playerLabel, VisualElement dBox, VisualElement fBox,
            string champApi, string userName, string spellDApi, string spellFApi)
        {
            ChampionId cid = ChampionCatalog.FromApiName(champApi);
            if (cid == ChampionId.None) cid = ChampionId.LeeSin;
            champLabel.text = DisplayChampionName(cid).ToUpperInvariant();
            playerLabel.text = string.IsNullOrEmpty(userName) ? "Triệu Hồi Sư" : userName;

            SummonerSpell sd = SummonerKit.FromApiName(spellDApi);
            if (sd == SummonerSpell.None) sd = SummonerSpell.Flash;
            SummonerSpell sf = SummonerKit.FromApiName(spellFApi);
            if (sf == SummonerSpell.None) sf = SummonerSpell.Ignite;
            PixelIcons.Apply(dBox, PixelIcons.Summoner(sd));
            PixelIcons.Apply(fBox, PixelIcons.Summoner(sf));

            Texture2D tex = LoadCardTexture(cid);
            if (tex != null)
            {
                card.style.backgroundImage = new StyleBackground(tex);
            }
        }

        private static Texture2D LoadCardTexture(ChampionId champ)
        {
            string key = champ == ChampionId.Yasuo ? "loadscreen_Yasuo"
                : (champ == ChampionId.Zed ? "loadscreen_Zed" : "loadscreen_LeeSin");
            Texture2D cached;
            if (cardCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }
            TextAsset asset = Resources.Load<TextAsset>("UI/" + key);
            if (asset == null)
            {
                return null;
            }
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(asset.bytes, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            cardCache[key] = tex;
            return tex;
        }

        private static string DisplayChampionName(ChampionId champ)
        {
            if (champ == ChampionId.Yasuo) return "Yasuo";
            if (champ == ChampionId.Zed) return "Zed";
            return "Lee Sin";
        }

        private static void SetGoldBorder(VisualElement el)
        {
            Color gold = new Color(0.78f, 0.67f, 0.43f);
            el.style.borderTopWidth = 1;
            el.style.borderBottomWidth = 1;
            el.style.borderLeftWidth = 1;
            el.style.borderRightWidth = 1;
            el.style.borderTopColor = gold;
            el.style.borderBottomColor = gold;
            el.style.borderLeftColor = gold;
            el.style.borderRightColor = gold;
        }
    }
}
