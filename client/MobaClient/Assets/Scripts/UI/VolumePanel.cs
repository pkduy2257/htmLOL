using Moba.Client.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Nút loa pixel ở góc trên trái, có mặt ở mọi màn hình; bấm vào mở bảng chỉnh âm lượng gồm đúng ba thanh: tổng, hiệu ứng (kỹ năng, phép bổ trợ, đòn đánh)
    /// và thoại tướng. Độ suy giảm theo khoảng cách là mặc định của game nên không có thanh riêng. Mức đã chọn lưu trong bộ nhớ trình duyệt (xem <see cref="SoundBank"/>);
    /// thả thanh thì phát tiếng thử để nghe ngay mức mới.
    /// </summary>
    public sealed class VolumePanel
    {
        private static Texture2D speakerTexture;
        private static Texture2D mutedTexture;

        private readonly Button speakerButton;
        private readonly VisualElement popover;
        private readonly Slider masterSlider;
        private readonly Slider effectsSlider;
        private readonly Slider voiceSlider;
        private readonly Label masterValue;
        private readonly Label effectsValue;
        private readonly Label voiceValue;
        private readonly VisualElement masterFill;
        private readonly VisualElement effectsFill;
        private readonly VisualElement voiceFill;

        public VolumePanel()
        {
            Root = new VisualElement();
            Root.style.position = Position.Absolute;
            Root.style.left = 6;
            Root.style.top = 6;
            Root.style.alignItems = Align.FlexStart;
            Root.pickingMode = PickingMode.Ignore;

            speakerButton = new Button(Toggle);
            speakerButton.AddToClassList("volume-button");
            Root.Add(speakerButton);

            popover = new VisualElement();
            popover.AddToClassList("volume-popover");
            popover.style.display = DisplayStyle.None;
            Root.Add(popover);

            popover.Add(UiFactory.Label("ÂM LƯỢNG", "volume-title"));
            masterSlider = AddRow("Tổng", SoundBank.MasterVolume, out masterValue, out masterFill);
            effectsSlider = AddRow("Hiệu ứng", SoundBank.EffectsVolume, out effectsValue, out effectsFill);
            voiceSlider = AddRow("Thoại tướng", SoundBank.VoiceVolume, out voiceValue, out voiceFill);
            masterSlider.RegisterValueChangedCallback(OnMasterChanged);
            effectsSlider.RegisterValueChangedCallback(OnEffectsChanged);
            voiceSlider.RegisterValueChangedCallback(OnVoiceChanged);

            RefreshReadouts();
        }

        public VisualElement Root { get; }

        public bool IsOpen
        {
            get { return popover.style.display == DisplayStyle.Flex; }
        }

        public void SetCompact(bool compact)
        {
            speakerButton.EnableInClassList("volume-button--mini", compact);
        }

        /// <summary>Mở hoặc đóng bảng; đóng thì ghi mức âm lượng xuống bộ nhớ.</summary>
        public void SetOpen(bool open)
        {
            if (open)
            {
                popover.style.display = DisplayStyle.Flex;
            }
            else
            {
                popover.style.display = DisplayStyle.None;
                SoundBank.SaveVolumes();
            }
        }

        /// <summary>Đặt ba mức cùng lúc (dùng cho kiểm thử ngầm); mỗi mức từ 0 đến 1.</summary>
        public void SetValues(float master, float effects, float voice)
        {
            masterSlider.value = master;
            effectsSlider.value = effects;
            voiceSlider.value = voice;
        }

        private void Toggle()
        {
            SetOpen(!IsOpen);
        }

        /// <summary>Một hàng gồm tên, thanh trượt có phần đã chọn tô vàng và số phần trăm.</summary>
        private Slider AddRow(string name, float value, out Label valueLabel, out VisualElement fill)
        {
            VisualElement row = new VisualElement();
            row.AddToClassList("volume-row");
            row.Add(UiFactory.Label(name, "volume-name"));

            Slider slider = new Slider(0f, 1f);
            slider.value = value;
            slider.style.flexGrow = 1;
            slider.style.marginLeft = 0;
            slider.style.marginRight = 4;
            slider.style.marginTop = 0;
            slider.style.marginBottom = 0;
            fill = StyleSlider(slider);
            slider.RegisterCallback<PointerUpEvent>(OnSliderReleased, TrickleDown.TrickleDown);
            row.Add(slider);

            valueLabel = UiFactory.Label(string.Empty, "volume-value");
            row.Add(valueLabel);
            popover.Add(row);
            return slider;
        }

        /// <summary>
        /// Làm lại rãnh và nút trượt cho cùng tông với giao diện (kiểu đặt thẳng lên phần tử vì luật của giao diện mặc định có độ ưu tiên cao hơn USS đơn);
        /// thêm một dải vàng trong rãnh để thấy mức đã chọn. Trả về dải vàng để cập nhật độ dài.
        /// </summary>
        private static VisualElement StyleSlider(Slider slider)
        {
            VisualElement fill = new VisualElement();
            VisualElement tracker = slider.Q(null, "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(0.016f, 0.043f, 0.086f, 1f);
                tracker.style.borderTopWidth = 1;
                tracker.style.borderBottomWidth = 1;
                tracker.style.borderLeftWidth = 1;
                tracker.style.borderRightWidth = 1;
                Color groove = new Color(0.27f, 0.23f, 0.16f, 1f);
                tracker.style.borderTopColor = groove;
                tracker.style.borderBottomColor = groove;
                tracker.style.borderLeftColor = groove;
                tracker.style.borderRightColor = groove;
                tracker.style.borderTopLeftRadius = 3;
                tracker.style.borderTopRightRadius = 3;
                tracker.style.borderBottomLeftRadius = 3;
                tracker.style.borderBottomRightRadius = 3;
                tracker.style.height = 6;

                fill.pickingMode = PickingMode.Ignore;
                fill.style.position = Position.Absolute;
                fill.style.left = 0;
                fill.style.top = 0;
                fill.style.bottom = 0;
                fill.style.backgroundColor = new Color(0.78f, 0.64f, 0.36f, 0.8f);
                fill.style.borderTopLeftRadius = 2;
                fill.style.borderBottomLeftRadius = 2;
                tracker.Add(fill);
            }

            VisualElement dragger = slider.Q(null, "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.width = 12;
                dragger.style.height = 12;
                dragger.style.backgroundColor = new Color(0.9f, 0.76f, 0.46f, 1f);
                dragger.style.borderTopWidth = 1;
                dragger.style.borderBottomWidth = 1;
                dragger.style.borderLeftWidth = 1;
                dragger.style.borderRightWidth = 1;
                Color edge = new Color(1f, 0.93f, 0.7f, 1f);
                dragger.style.borderTopColor = edge;
                dragger.style.borderBottomColor = edge;
                dragger.style.borderLeftColor = edge;
                dragger.style.borderRightColor = edge;
                dragger.style.borderTopLeftRadius = 6;
                dragger.style.borderTopRightRadius = 6;
                dragger.style.borderBottomLeftRadius = 6;
                dragger.style.borderBottomRightRadius = 6;
            }
            VisualElement draggerBorder = slider.Q(null, "unity-base-slider__dragger-border");
            if (draggerBorder != null)
            {
                draggerBorder.style.display = DisplayStyle.None;
            }
            return fill;
        }

        private void OnMasterChanged(ChangeEvent<float> evt)
        {
            SoundBank.MasterVolume = evt.newValue;
            RefreshReadouts();
        }

        private void OnEffectsChanged(ChangeEvent<float> evt)
        {
            SoundBank.EffectsVolume = evt.newValue;
            RefreshReadouts();
        }

        private void OnVoiceChanged(ChangeEvent<float> evt)
        {
            SoundBank.VoiceVolume = evt.newValue;
            RefreshReadouts();
        }

        /// <summary>Thả thanh: ghi lại mức, phát tiếng thử (nếu mức tổng khác 0) rồi bỏ tiêu điểm để phím gõ sau đó không làm lệch thanh.</summary>
        private void OnSliderReleased(PointerUpEvent evt)
        {
            SoundBank.SaveVolumes();
            // Chưa có tiếng thoại nào để nghe thử, nên thả thanh Thoại tướng thì không phát gì; hai thanh còn lại phát tiếng thử trên kênh hiệu ứng.
            if (evt.currentTarget != voiceSlider)
            {
                SoundBank.Play(SoundCues.Preview(), 1f);
            }
            masterSlider.Blur();
            effectsSlider.Blur();
            voiceSlider.Blur();
        }

        private void RefreshReadouts()
        {
            ShowLevel(masterValue, masterFill, SoundBank.MasterVolume);
            ShowLevel(effectsValue, effectsFill, SoundBank.EffectsVolume);
            ShowLevel(voiceValue, voiceFill, SoundBank.VoiceVolume);
            Texture2D icon = SpeakerIcon();
            if (SoundBank.MasterVolume <= 0.001f)
            {
                icon = MutedIcon();
            }
            speakerButton.style.backgroundImage = new StyleBackground(icon);
        }

        private static void ShowLevel(Label label, VisualElement fill, float value)
        {
            label.text = Mathf.RoundToInt(value * 100f) + "%";
            if (fill != null)
            {
                fill.style.width = Length.Percent(value * 100f);
            }
        }

        // ----- Biểu tượng loa pixel -----

        private static Texture2D SpeakerIcon()
        {
            if (speakerTexture == null)
            {
                speakerTexture = BuildIcon(false);
            }
            return speakerTexture;
        }

        private static Texture2D MutedIcon()
        {
            if (mutedTexture == null)
            {
                mutedTexture = BuildIcon(true);
            }
            return mutedTexture;
        }

        /// <summary>
        /// Loa 16x16 điểm ảnh vẽ bằng code: thân chữ nhật, loa loe ra thành hình thang và hai vạch sóng; bản tắt tiếng thay hai vạch sóng bằng dấu chéo.
        /// Màu kem ánh vàng, nền trong suốt, không làm mịn để giữ nét pixel.
        /// </summary>
        private static Texture2D BuildIcon(bool muted)
        {
            const int size = 16;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "SpeakerIcon";
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color ink = new Color(0.95f, 0.88f, 0.7f, 1f);
            Color[] pixels = new Color[size * size];
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = clear;
            }

            for (int x = 2; x <= 5; x++)
            {
                for (int y = 6; y <= 9; y++)
                {
                    Paint(pixels, size, x, y, ink);
                }
            }
            for (int y = 5; y <= 10; y++)
            {
                Paint(pixels, size, 6, y, ink);
            }
            for (int y = 4; y <= 11; y++)
            {
                Paint(pixels, size, 7, y, ink);
            }
            for (int y = 3; y <= 12; y++)
            {
                Paint(pixels, size, 8, y, ink);
            }

            if (muted)
            {
                Color warn = new Color(0.9f, 0.35f, 0.3f, 1f);
                for (int step = 0; step < 5; step++)
                {
                    Paint(pixels, size, 10 + step, 5 + step, warn);
                    Paint(pixels, size, 10 + step, 10 - step, warn);
                }
            }
            else
            {
                for (int y = 6; y <= 9; y++)
                {
                    Paint(pixels, size, 10, y, ink);
                }
                for (int y = 4; y <= 11; y++)
                {
                    Paint(pixels, size, 12, y, ink);
                }
                Paint(pixels, size, 11, 5, ink);
                Paint(pixels, size, 11, 10, ink);
                Paint(pixels, size, 13, 3, ink);
                Paint(pixels, size, 13, 12, ink);
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Tô điểm ảnh (x, y) với y tính từ trên xuống như khi vẽ trên giấy; ảnh của UI Toolkit có gốc ở dưới nên lật lại.</summary>
        private static void Paint(Color[] pixels, int size, int x, int y, Color color)
        {
            pixels[(size - 1 - y) * size + x] = color;
        }
    }
}
