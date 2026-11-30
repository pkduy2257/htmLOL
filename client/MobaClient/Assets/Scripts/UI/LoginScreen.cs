using System;
using Moba.Client.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Màn đăng nhập và đăng ký tài khoản tự do (không cần mã mời). Chỉ thu thập dữ liệu; gọi server là việc của MobaApp.
    /// Nền là tranh pixel art tối do người dùng cung cấp (phóng điểm gần nhất, phủ kín màn), phủ một lớp tối để chữ và ô nhập dễ đọc.
    /// </summary>
    public sealed class LoginScreen
    {
        private readonly TextField userName;
        private readonly TextField password;
        private readonly TextField confirmPassword;
        private readonly Label hint;
        private readonly Label error;
        private readonly Button submit;
        private readonly Button switchMode;
        private bool registerMode;

        public LoginScreen()
        {
            Root = UiFactory.Screen();
            Root.AddToClassList("centered-screen");

            Texture2D art = PixelArt.Get("login_bg");
            if (art != null)
            {
                Root.style.backgroundImage = new StyleBackground(art);
                Root.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                VisualElement veil = new VisualElement();
                veil.pickingMode = PickingMode.Ignore;
                veil.style.position = Position.Absolute;
                veil.style.left = 0;
                veil.style.top = 0;
                veil.style.right = 0;
                veil.style.bottom = 0;
                veil.style.backgroundColor = new Color(0.03f, 0.02f, 0.05f, 0.6f);
                Root.Add(veil);
            }

            VisualElement card = new VisualElement();
            card.AddToClassList("login-card");
            card.Add(UiFactory.Label("ĐẤU TRƯỜNG 1V1", "brand"));
            card.Add(UiFactory.Label("Đường giữa  ·  Một đấu một  ·  Chơi ngay trên trình duyệt", "brand-tagline"));
            VisualElement divider = new VisualElement();
            divider.AddToClassList("gold-divider");
            card.Add(divider);

            VisualElement panel = UiFactory.Panel();
            userName = UiFactory.Field("Tên đăng nhập", 20, false);
            password = UiFactory.Field("Mật khẩu", 128, true);
            confirmPassword = UiFactory.Field("Nhập lại mật khẩu", 128, true);
            hint = UiFactory.Label("Tên 3–20 ký tự (chữ/số/_). Mật khẩu từ 8 ký tự gồm cả chữ và số.", "muted");
            hint.style.fontSize = 12;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.marginBottom = 6;
            panel.Add(userName);
            panel.Add(password);
            panel.Add(confirmPassword);
            panel.Add(hint);
            UiFactory.OnEnter(password, Submit);
            UiFactory.OnEnter(confirmPassword, Submit);

            VisualElement buttons = UiFactory.Row();
            submit = UiFactory.PrimaryButton(string.Empty, Submit);
            switchMode = UiFactory.Button(string.Empty, ToggleMode);
            buttons.Add(submit);
            buttons.Add(switchMode);
            panel.Add(buttons);

            error = UiFactory.Label(string.Empty, "error-text");
            panel.Add(error);
            card.Add(panel);
            Root.Add(card);

            ApplyMode();
        }

        public VisualElement Root { get; }

        /// <summary>Đăng nhập: (tên, mật khẩu).</summary>
        public event Action<string, string> LoginRequested;

        /// <summary>Đăng ký: (tên, mật khẩu, mã mời tùy chọn).</summary>
        public event Action<string, string, string> RegisterRequested;

        public void ShowError(string message)
        {
            error.text = message;
            submit.SetEnabled(true);
        }

        public void SetBusy()
        {
            error.text = string.Empty;
            submit.SetEnabled(false);
        }

        private void ToggleMode()
        {
            registerMode = !registerMode;
            ApplyMode();
        }

        private void ApplyMode()
        {
            if (registerMode)
            {
                submit.text = "Đăng ký";
                switchMode.text = "Đã có tài khoản";
                confirmPassword.style.display = DisplayStyle.Flex;
                hint.style.display = DisplayStyle.Flex;
            }
            else
            {
                submit.text = "Đăng nhập";
                switchMode.text = "Tạo tài khoản";
                confirmPassword.style.display = DisplayStyle.None;
                confirmPassword.value = string.Empty;
                hint.style.display = DisplayStyle.None;
            }
            error.text = string.Empty;
        }

        private void Submit()
        {
            if (registerMode)
            {
                if (!string.Equals(password.value, confirmPassword.value, StringComparison.Ordinal))
                {
                    ShowError("Mật khẩu nhập lại không khớp.");
                    return;
                }
                if (RegisterRequested != null)
                {
                    RegisterRequested(userName.value, password.value, string.Empty);
                }
            }
            else
            {
                if (LoginRequested != null)
                {
                    LoginRequested(userName.value, password.value);
                }
            }
        }
    }
}
