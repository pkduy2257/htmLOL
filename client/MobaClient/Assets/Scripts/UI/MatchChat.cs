using System;
using System.Collections.Generic;
using Moba.Protocol;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Chat tổng trong trận, kiểu khung chat của game gốc: nằm góc dưới trái, mỗi dòng "[Tất cả] Tên: nội dung" với tên tô màu theo phe (đồng đội
    /// xanh, đối thủ đỏ). Bấm Enter để mở ô nhập (lúc đó các phím chiêu, mua đồ, về nhà bị khóa), Enter lần nữa để gửi, Esc để đóng. Tin gửi lên
    /// kênh phòng của máy chủ nên mọi người trong trận đều thấy. Khung tự mờ đi sau vài giây không có tin mới, hiện lại khi có tin hoặc khi đang gõ.
    /// Tin của người chơi luôn là chữ thường, không bật rich text để không ai chèn được thẻ định dạng.
    /// </summary>
    public sealed class MatchChat
    {
        private const int MaxLines = 9;
        private const float VisibleSeconds = 9f;
        private const float FadeSeconds = 1.5f;

        private static readonly Color AllyColor = new Color(0.45f, 0.75f, 1f);
        private static readonly Color EnemyColor = new Color(1f, 0.5f, 0.45f);
        private static readonly Color TagColor = new Color(0.78f, 0.74f, 0.6f);
        private static readonly Color SystemColor = new Color(0.85f, 0.82f, 0.7f);
        private static readonly Color ErrorColor = new Color(1f, 0.55f, 0.5f);

        private readonly VisualElement log;
        private readonly TextField input;
        private readonly Dictionary<string, Color> senderColors = new Dictionary<string, Color>();
        private float lastActivity;
        private int openedFrame = -1;
        private int closedFrame = -1;
        private bool typing;

        public MatchChat()
        {
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.left = 10;
            Root.style.bottom = 168;
            Root.style.width = 248;
            Root.style.justifyContent = Justify.FlexEnd;
            Root.pickingMode = PickingMode.Ignore;

            log = new VisualElement();
            log.AddToClassList("match-chat-log");
            log.pickingMode = PickingMode.Ignore;
            log.style.display = DisplayStyle.None;
            Root.Add(log);

            input = new TextField();
            input.maxLength = PacketLimits.MaxChatCharacters;
            input.AddToClassList("match-chat-input");
            input.style.display = DisplayStyle.None;
            input.RegisterCallback<KeyDownEvent>(OnInputKey, TrickleDown.TrickleDown);
            Root.Add(input);

            lastActivity = Time.unscaledTime;
        }

        public VisualElement Root { get; }

        /// <summary>Đang gõ vào ô chat: mọi phím game phải bị bỏ qua.</summary>
        public bool IsTyping
        {
            get { return typing; }
        }

        /// <summary>Khung hình đóng ô nhập gần nhất; MatchView dùng để không mở lại ngay trong cùng một lần bấm Enter.</summary>
        public int LastClosedFrame
        {
            get { return closedFrame; }
        }

        public event Action<string> SendRequested;

        /// <summary>Mở ô nhập và đặt con trỏ vào đó.</summary>
        public void Open()
        {
            if (typing)
            {
                return;
            }
            typing = true;
            openedFrame = Time.frameCount;
            input.value = string.Empty;
            input.style.display = DisplayStyle.Flex;
            input.Focus();
            Touch();
        }

        /// <summary>Đóng ô nhập, bỏ nội dung đang gõ dở.</summary>
        public void Close()
        {
            if (!typing)
            {
                return;
            }
            typing = false;
            closedFrame = Time.frameCount;
            input.value = string.Empty;
            input.Blur();
            input.style.display = DisplayStyle.None;
            Touch();
        }

        /// <summary>Xóa hết dòng chat và màu tên của trận trước, đóng ô nhập; gọi khi bắt đầu trận mới.</summary>
        public void Clear()
        {
            Close();
            log.Clear();
            log.style.display = DisplayStyle.None;
            senderColors.Clear();
        }

        /// <summary>Gán màu tên người gửi (đồng đội hoặc đối thủ); tên chưa gán thì dùng màu đối thủ.</summary>
        public void SetPlayerTeam(string name, bool ally)
        {
            Color color = EnemyColor;
            if (ally)
            {
                color = AllyColor;
            }
            senderColors[name] = color;
        }

        public void Append(ChatMessage message)
        {
            Color color;
            if (!senderColors.TryGetValue(message.SenderName, out color))
            {
                color = EnemyColor;
            }
            AddLine("[Tất cả] ", message.SenderName + ": ", color, message.Text, Color.white);
        }

        /// <summary>Dòng hệ thống (gợi ý phím, lỗi gửi tin) bằng chữ nhạt.</summary>
        public void AppendSystem(string text, bool error)
        {
            Color color = SystemColor;
            if (error)
            {
                color = ErrorColor;
            }
            AddLine(string.Empty, string.Empty, color, text, color);
        }

        /// <summary>Làm mờ khung khi lâu không có hoạt động; gọi định kỳ từ HUD.</summary>
        public void Tick()
        {
            if (typing)
            {
                Root.style.opacity = 1f;
                return;
            }
            float age = Time.unscaledTime - lastActivity;
            if (age <= VisibleSeconds)
            {
                Root.style.opacity = 1f;
                return;
            }
            float fade = 1f - Mathf.Clamp01((age - VisibleSeconds) / FadeSeconds);
            Root.style.opacity = fade;
            if (fade <= 0f)
            {
                log.style.display = DisplayStyle.None;
            }
        }

        private void OnInputKey(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopPropagation();
                Close();
                return;
            }
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter)
            {
                return;
            }
            evt.StopPropagation();
            // Cú Enter vừa mở ô nhập cũng có thể tới đây trong cùng khung hình: bỏ qua để ô không đóng ngay.
            if (Time.frameCount == openedFrame)
            {
                return;
            }
            string text = input.value;
            if (!string.IsNullOrWhiteSpace(text) && SendRequested != null)
            {
                SendRequested(text.Trim());
            }
            Close();
        }

        private void Touch()
        {
            lastActivity = Time.unscaledTime;
            Root.style.opacity = 1f;
        }

        private void AddLine(string tag, string name, Color nameColor, string text, Color textColor)
        {
            VisualElement row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.pickingMode = PickingMode.Ignore;
            if (tag.Length > 0)
            {
                row.Add(BuildPart(tag, TagColor, false));
            }
            if (name.Length > 0)
            {
                row.Add(BuildPart(name, nameColor, false));
            }
            row.Add(BuildPart(text, textColor, true));
            log.Add(row);
            while (log.childCount > MaxLines)
            {
                log.RemoveAt(0);
            }
            log.style.display = DisplayStyle.Flex;
            Touch();
        }

        private static Label BuildPart(string text, Color color, bool wrap)
        {
            Label label = new Label(text);
            label.enableRichText = false;
            label.pickingMode = PickingMode.Ignore;
            label.AddToClassList("match-chat-text");
            label.style.color = color;
            if (!wrap)
            {
                label.style.marginRight = 4;
            }
            if (wrap)
            {
                label.style.flexShrink = 1;
                label.style.flexBasis = 0;
                label.style.flexGrow = 1;
                label.style.whiteSpace = WhiteSpace.Normal;
            }
            return label;
        }
    }
}
