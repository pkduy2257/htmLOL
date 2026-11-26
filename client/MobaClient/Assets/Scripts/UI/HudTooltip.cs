using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>Nội dung một hộp mô tả: biểu tượng, tên, hàng chi phí và hồi chiêu, đoạn mô tả.</summary>
    public sealed class TooltipContent
    {
        public Texture2D Icon;
        public string Title = string.Empty;
        public string Cost = string.Empty;
        public string Cooldown = string.Empty;
        public string Body = string.Empty;
    }

    /// <summary>
    /// Hộp mô tả nổi của HUD, kiểu hộp "Spell hover" của client gốc: nằm ngay trên ô đang rê chuột, hàng đầu có biểu tượng, tên chiêu (vàng),
    /// chi phí bên trái và hồi chiêu bên phải, bên dưới là mô tả. Một hộp dùng chung cho thanh chiêu và ô đồ; nội dung lấy lúc rê chuột
    /// vào nên luôn khớp bậc chiêu và giá hiện tại. Hộp không bắt chuột.
    /// </summary>
    public sealed class HudTooltip
    {
        private readonly VisualElement icon;
        private readonly Label title;
        private readonly Label cost;
        private readonly Label cooldown;
        private readonly Label body;
        private VisualElement shownFor;

        public HudTooltip()
        {
            Root = new VisualElement();
            Root.AddToClassList("hud-tooltip");
            Root.pickingMode = PickingMode.Ignore;
            Root.style.display = DisplayStyle.None;

            VisualElement header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.pickingMode = PickingMode.Ignore;

            icon = PixelIcons.Box(null, 38f);
            icon.style.marginRight = 10;
            icon.style.borderTopWidth = 1;
            icon.style.borderBottomWidth = 1;
            icon.style.borderLeftWidth = 1;
            icon.style.borderRightWidth = 1;
            icon.style.borderTopColor = new Color(0.78f, 0.67f, 0.43f);
            icon.style.borderBottomColor = new Color(0.47f, 0.35f, 0.16f);
            icon.style.borderLeftColor = new Color(0.47f, 0.35f, 0.16f);
            icon.style.borderRightColor = new Color(0.47f, 0.35f, 0.16f);
            header.Add(icon);

            VisualElement names = new VisualElement();
            names.style.flexGrow = 1;
            names.style.flexShrink = 1;
            names.pickingMode = PickingMode.Ignore;
            title = UiFactory.Label(string.Empty, "hud-tooltip-title");
            title.pickingMode = PickingMode.Ignore;
            names.Add(title);
            cost = UiFactory.Label(string.Empty, "hud-tooltip-meta");
            cost.pickingMode = PickingMode.Ignore;
            names.Add(cost);
            header.Add(names);

            cooldown = UiFactory.Label(string.Empty, "hud-tooltip-meta");
            cooldown.pickingMode = PickingMode.Ignore;
            cooldown.style.marginLeft = 8;
            cooldown.style.color = new Color(0.84f, 0.88f, 0.94f);
            header.Add(cooldown);
            Root.Add(header);

            VisualElement divider = new VisualElement();
            divider.AddToClassList("hud-tooltip-divider");
            divider.pickingMode = PickingMode.Ignore;
            Root.Add(divider);

            body = UiFactory.Label(string.Empty, "hud-tooltip-body");
            body.pickingMode = PickingMode.Ignore;
            Root.Add(body);
        }

        public VisualElement Root { get; }

        /// <summary>
        /// Cho phần tử hiện hộp mô tả khi rê chuột vào và ẩn khi rời đi; nội dung do provider trả về tại thời điểm rê chuột.
        /// </summary>
        public void Attach(VisualElement element, Func<TooltipContent> provider)
        {
            element.RegisterCallback<PointerEnterEvent>(evt =>
            {
                TooltipContent content = provider();
                if (content != null)
                {
                    Show(element, content);
                }
            });
            element.RegisterCallback<PointerLeaveEvent>(evt => Hide(element));
        }

        public void Show(VisualElement anchor, TooltipContent content)
        {
            shownFor = anchor;
            PixelIcons.Apply(icon, content.Icon);
            if (content.Icon == null)
            {
                icon.style.display = DisplayStyle.None;
            }
            else
            {
                icon.style.display = DisplayStyle.Flex;
            }
            title.text = content.Title;
            cost.text = content.Cost;
            cooldown.text = content.Cooldown;
            body.text = content.Body;
            Root.style.display = DisplayStyle.Flex;
            Place(anchor);
        }

        /// <summary>Ẩn hộp, nhưng chỉ khi hộp đang hiện cho đúng phần tử này (tránh ẩn nhầm hộp vừa chuyển sang ô khác).</summary>
        public void Hide(VisualElement anchor)
        {
            if (anchor == null || shownFor == anchor)
            {
                Root.style.display = DisplayStyle.None;
                shownFor = null;
            }
        }

        /// <summary>Đặt hộp nằm ngay trên ô, thẳng mép trái với ô; chạm mép phải màn hình thì dịch sang trái.</summary>
        private void Place(VisualElement anchor)
        {
            VisualElement host = Root.parent;
            if (host == null)
            {
                return;
            }
            Rect anchorBound = anchor.worldBound;
            Rect hostBound = host.worldBound;
            float left = anchorBound.x - hostBound.x;
            float maxLeft = hostBound.width - 300f - 8f;
            if (left > maxLeft)
            {
                left = maxLeft;
            }
            if (left < 8f)
            {
                left = 8f;
            }
            Root.style.left = left;
            Root.style.bottom = hostBound.yMax - anchorBound.y + 6f;
        }
    }
}
