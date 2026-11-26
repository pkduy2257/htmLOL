using System;
using System.Globalization;
using Moba.Client.Net;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Trang hồ sơ: tổng thắng thua và 20 trận gần nhất (thắng hay thua, lý do, đối thủ, chỉ số, thời lượng).
    /// </summary>
    public sealed class ProfileScreen
    {
        private readonly Label summary;
        private readonly ScrollView list;

        public ProfileScreen()
        {
            Root = UiFactory.Screen();

            VisualElement header = UiFactory.Row();
            Label title = UiFactory.Label("HỒ SƠ", "title");
            title.AddToClassList("grow");
            header.Add(title);
            header.Add(UiFactory.Button("Về sảnh", RaiseBack));
            Root.Add(header);

            summary = UiFactory.Label(string.Empty, "subtitle");
            Root.Add(summary);

            VisualElement panel = UiFactory.Panel();
            panel.Add(UiFactory.Label("Trận gần đây", "subtitle"));
            list = UiFactory.Scroll();
            list.style.maxHeight = 420;
            panel.Add(list);
            Root.Add(panel);
        }

        public VisualElement Root { get; }

        public event Action BackRequested;

        public void ShowLoading()
        {
            summary.text = "Đang tải...";
            list.Clear();
        }

        public void ShowError(string message)
        {
            summary.text = message;
        }

        public void Show(ProfileData profile)
        {
            int total = profile.wins + profile.losses;
            string rate = "chưa có trận";
            if (total > 0)
            {
                rate = Math.Round(100.0 * profile.wins / total) + "% thắng";
            }
            summary.text = profile.userName + "   ·   " + profile.wins + " thắng, " + profile.losses + " thua   ·   " + rate;

            list.Clear();
            if (profile.recentMatches.Count == 0)
            {
                list.Add(UiFactory.Label("Chưa đấu trận nào.", "muted"));
                return;
            }

            foreach (MatchSummaryData match in profile.recentMatches)
            {
                string outcome = "THUA";
                if (match.won)
                {
                    outcome = "THẮNG";
                }
                Label line = UiFactory.Label(
                    outcome + " (" + DescribeReason(match.endReason) + ")   ·   gặp " + match.opponent
                    + "   ·   " + match.kills + "/" + match.deaths + ", " + match.creepScore + " lính, cấp " + match.level
                    + "   ·   " + FormatDuration(match.durationSeconds) + "   ·   " + FormatDate(match.endedAt), null);
                line.enableRichText = false;
                line.style.marginBottom = 6;
                list.Add(line);
            }
        }

        private static string DescribeReason(string reason)
        {
            if (reason == "FIRST_BLOOD")
            {
                return "mạng đầu";
            }
            if (reason == "CREEP_SCORE_100")
            {
                return "100 lính";
            }
            if (reason == "FIRST_TOWER")
            {
                return "phá trụ";
            }
            if (reason == "SURRENDER")
            {
                return "đầu hàng";
            }
            return "bỏ trận";
        }

        private static string FormatDuration(int seconds)
        {
            int minutes = seconds / 60;
            int rest = seconds % 60;
            return minutes.ToString("00") + ":" + rest.ToString("00");
        }

        private static string FormatDate(string iso)
        {
            DateTimeOffset parsed;
            if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                return parsed.ToLocalTime().ToString("dd/MM HH:mm");
            }
            return string.Empty;
        }

        private void RaiseBack()
        {
            if (BackRequested != null)
            {
                BackRequested();
            }
        }
    }
}
