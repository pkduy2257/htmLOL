using System;
using System.Collections.Generic;
using Moba.Client.Net;
using Moba.Protocol;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Khung chat dùng chung cho sảnh và phòng: danh sách tin, ô nhập, nút gửi (Enter cũng gửi).
    /// Việc gửi thật do màn hình chứa nó truyền vào qua <see cref="SendRequested"/>.
    /// </summary>
    public sealed class ChatPanel
    {
        private const int MaxLines = 50;

        private readonly ScrollView log;
        private readonly TextField input;
        private readonly Label error;

        public ChatPanel(string title, bool compact = false)
        {
            Root = UiFactory.Panel();
            Root.AddToClassList("chat-panel");
            if (!compact)
            {
                Root.Add(UiFactory.Label(title, "subtitle"));
            }

            log = UiFactory.Scroll();
            log.AddToClassList("chat-log");
            if (compact)
            {
                log.style.minHeight = 0;
                log.style.height = 30;
                log.style.marginBottom = 3;
            }
            Root.Add(log);

            VisualElement row = UiFactory.Row();
            input = UiFactory.Field(string.Empty, PacketLimits.MaxChatCharacters, false);
            input.AddToClassList("grow");
            if (compact)
            {
                input.style.height = 24;
                input.style.marginBottom = 0;
                input.style.marginRight = 4;
            }
            UiFactory.OnEnter(input, Submit);
            row.Add(input);
            Button sendBtn = UiFactory.Button("Gửi", Submit);
            if (compact)
            {
                sendBtn.style.height = 24;
                sendBtn.style.paddingLeft = 10;
                sendBtn.style.paddingRight = 10;
                sendBtn.style.paddingTop = 0;
                sendBtn.style.paddingBottom = 0;
                sendBtn.style.fontSize = 11;
                sendBtn.style.marginTop = 0;
                sendBtn.style.marginBottom = 0;
            }
            row.Add(sendBtn);
            Root.Add(row);

            error = UiFactory.Label(string.Empty, "error-text");
            if (compact)
            {
                error.style.display = DisplayStyle.None;
            }
            Root.Add(error);
        }

        public VisualElement Root { get; }

        public event Action<string> SendRequested;

        public void SetHistory(List<ChatEntry> entries)
        {
            log.Clear();
            foreach (ChatEntry entry in entries)
            {
                AddLine(entry.senderName, entry.text);
            }
        }

        public void Append(ChatMessage message)
        {
            AddLine(message.SenderName, message.Text);
        }

        public void ShowError(string message)
        {
            error.text = message;
        }

        public void ClearInput()
        {
            input.value = string.Empty;
            error.text = string.Empty;
        }

        private void AddLine(string sender, string text)
        {
            Label line = UiFactory.Label(sender + ": " + text, "chat-line");
            // Người chơi gõ được ký tự '<' trong chat: tắt rich text để không ai chèn được thẻ định dạng.
            line.enableRichText = false;
            log.Add(line);
            while (log.contentContainer.childCount > MaxLines)
            {
                log.contentContainer.RemoveAt(0);
            }
            log.schedule.Execute(ScrollToEnd);
        }

        private void ScrollToEnd()
        {
            log.scrollOffset = new UnityEngine.Vector2(0, float.MaxValue);
        }

        private void Submit()
        {
            string text = input.value;
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            if (SendRequested != null)
            {
                SendRequested(text);
            }
        }
    }
}
