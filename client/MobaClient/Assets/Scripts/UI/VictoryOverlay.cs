using System;
using Moba.Client.Audio;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// End-of-match Hextech Victory / Defeat emblem overlay matching League of Legends' iconic banner.
    /// </summary>
    public sealed class VictoryOverlay
    {
        private readonly VisualElement emblem;
        private readonly Label title;
        private readonly Label subtitle;

        public VictoryOverlay()
        {
            Root = new VisualElement();
            Root.AddToClassList("victory-overlay");
            Root.style.display = DisplayStyle.None;

            emblem = new VisualElement();
            emblem.AddToClassList("victory-emblem");

            VisualElement topBar = new VisualElement();
            topBar.AddToClassList("gold-divider");
            topBar.style.width = 240;
            topBar.style.marginTop = 0;
            topBar.style.marginBottom = 14;
            emblem.Add(topBar);

            title = UiFactory.Label("CHIẾN THẮNG", "victory-title");
            emblem.Add(title);

            subtitle = UiFactory.Label(string.Empty, "victory-subtitle");
            emblem.Add(subtitle);

            Button continueButton = UiFactory.Button("TIẾP TỤC", RaiseContinue);
            continueButton.AddToClassList("victory-continue");
            emblem.Add(continueButton);

            Root.Add(emblem);
        }

        public VisualElement Root { get; }

        public bool IsVisible
        {
            get { return Root.style.display == DisplayStyle.Flex; }
        }

        public event Action ContinueRequested;

        public void Show(bool won, string reasonText)
        {
            emblem.EnableInClassList("victory-emblem--win", won);
            emblem.EnableInClassList("victory-emblem--loss", !won);
            title.EnableInClassList("victory-title--win", won);
            title.EnableInClassList("victory-title--loss", !won);
            title.text = won ? "CHIẾN THẮNG" : "THẤT BẠI";
            subtitle.text = string.IsNullOrEmpty(reasonText) ? string.Empty : "Kết quả: " + reasonText;
            Root.style.display = DisplayStyle.Flex;
            SoundBank.Play(won ? SoundCues.VictoryFanfare() : SoundCues.DefeatStinger(), 0.7f);
            SoundBank.Play(won ? SoundCues.AnnouncerVictory() : SoundCues.AnnouncerDefeat(), 1f);
        }

        public void Hide()
        {
            Root.style.display = DisplayStyle.None;
        }

        private void RaiseContinue()
        {
            Hide();
            if (ContinueRequested != null)
            {
                ContinueRequested();
            }
        }
    }
}
