using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Tạo các phần tử giao diện dùng lại nhiều lần, gắn sẵn class trong Moba.uss.
    /// </summary>
    public static class UiFactory
    {
        public static VisualElement Screen()
        {
            VisualElement screen = new VisualElement();
            screen.AddToClassList("screen");
            screen.style.backgroundImage = new StyleBackground(UiTextures.ScreenBackground);
            return screen;
        }

        public static VisualElement Panel()
        {
            VisualElement panel = new VisualElement();
            panel.AddToClassList("panel");
            return panel;
        }

        public static VisualElement Row()
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("row");
            return row;
        }

        public static Label Label(string text, string className)
        {
            Label label = new Label(text);
            if (!string.IsNullOrEmpty(className))
            {
                label.AddToClassList(className);
            }
            return label;
        }

        public static Button Button(string text, Action onClick)
        {
            Button button = new Button(onClick);
            button.text = text;
            button.AddToClassList("gold-button");
            return button;
        }

        /// <summary>Nút hành động chính của màn hình: nền vàng, chữ tối, nổi bật hơn các nút còn lại.</summary>
        public static Button PrimaryButton(string text, Action onClick)
        {
            Button button = Button(text, onClick);
            button.AddToClassList("primary-button");
            return button;
        }

        /// <summary>
        /// Vùng cuộn dọc có thanh cuộn tối màu, rãnh mảnh và con trượt vàng sẫm, không có hai nút mũi tên, thay cho thanh cuộn xám mặc định
        /// của UI Toolkit. Kiểu đặt thẳng lên phần tử (inline) vì luật của giao diện mặc định có độ ưu tiên cao hơn lớp USS đơn.
        /// </summary>
        public static ScrollView Scroll()
        {
            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
            Scroller scroller = scroll.verticalScroller;
            scroller.style.width = 12;
            scroller.style.backgroundColor = new Color(0.03f, 0.05f, 0.07f, 1f);
            scroller.lowButton.style.display = DisplayStyle.None;
            scroller.highButton.style.display = DisplayStyle.None;

            VisualElement tracker = scroller.slider.Q(null, "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(0.03f, 0.05f, 0.07f, 1f);
                tracker.style.borderTopWidth = 0;
                tracker.style.borderBottomWidth = 0;
                tracker.style.borderLeftWidth = 0;
                tracker.style.borderRightWidth = 0;
            }
            VisualElement dragger = scroller.slider.Q(null, "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.backgroundColor = new Color(0.43f, 0.35f, 0.2f, 1f);
                dragger.style.borderTopWidth = 1;
                dragger.style.borderBottomWidth = 1;
                dragger.style.borderLeftWidth = 1;
                dragger.style.borderRightWidth = 1;
                Color edge = new Color(0.66f, 0.55f, 0.32f, 1f);
                dragger.style.borderTopColor = edge;
                dragger.style.borderBottomColor = edge;
                dragger.style.borderLeftColor = edge;
                dragger.style.borderRightColor = edge;
                dragger.style.borderTopLeftRadius = 0;
                dragger.style.borderTopRightRadius = 0;
                dragger.style.borderBottomLeftRadius = 0;
                dragger.style.borderBottomRightRadius = 0;
            }
            return scroll;
        }

        public static TextField Field(string label, int maxLength, bool password)
        {
            TextField field = new TextField(label);
            field.maxLength = maxLength;
            field.isPasswordField = password;
            field.AddToClassList("field");
            return field;
        }

        public static Toggle Toggle(string label, bool value)
        {
            Toggle toggle = new Toggle(label);
            toggle.value = value;
            return toggle;
        }

        /// <summary>
        /// Gọi hành động khi người chơi bấm Enter trong ô nhập.
        /// </summary>
        public static void OnEnter(TextField field, Action action)
        {
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == UnityEngine.KeyCode.Return || evt.keyCode == UnityEngine.KeyCode.KeypadEnter)
                {
                    action();
                }
            });
        }
    }
}
