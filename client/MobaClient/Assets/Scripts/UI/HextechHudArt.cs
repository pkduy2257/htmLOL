using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.UI
{
    /// <summary>
    /// Cached procedural Hextech HUD art generator (zero runtime GC after first use):
    /// - Matte emerald Health Bar (#1B9E3E -> #0F6B28)
    /// - Silver-white Yasuo Flow Bar (#C8CCD0 charging, #FFFFFF glowing full)
    /// - Dark bronze-black Gold/Shop Bar (#1E2328 -> #0E1318) with 45-deg beveled brass frame
    /// - 3-layer beveled Hextech Extended Stats frame (#091428 backplate + brass bevel)
    /// - Recessed metal slot wells for ability/inventory tiles
    /// - Complete set of 8 crisp 32x32 colored icons for the Extended Stats drawer [C] (rendered at 16x16 with Bilinear for DPR 1.50)
    /// - Lazy F5 1920x1080 HUD proportion reference grid (or external Resources/UI/hud_reference_1080p if present)
    /// </summary>
    public static class HextechHudArt
    {
        private static Texture2D healthBarEmerald;
        private static Texture2D flowBarSilver;
        private static Texture2D flowBarFull;
        private static Texture2D goldBarHextech;
        private static Texture2D extendedStatsFrame;
        private static Texture2D recessedSlotBg;
        private static Texture2D f5ReferenceOverlay;
        private static readonly Dictionary<string, Texture2D> extIconCache = new Dictionary<string, Texture2D>(8);

        private static readonly Color32 BrassTop = new Color32(200, 155, 60, 255);     // #C89B3C
        private static readonly Color32 BrassMid = new Color32(120, 90, 40, 255);      // #785A28
        private static readonly Color32 BrassDark = new Color32(70, 55, 20, 255);      // #463714
        private static readonly Color32 BackplateDeep = new Color32(9, 20, 40, 244);   // #091428
        private static readonly Color32 InnerShadow = new Color32(2, 6, 12, 245);

        public static Texture2D HealthBarEmerald()
        {
            if (healthBarEmerald != null) return healthBarEmerald;
            healthBarEmerald = BuildVerticalGradient(
                "HextechHealthEmerald",
                4,
                24,
                new Color32(46, 184, 86, 255),  // subtle 1px top sheen
                new Color32(27, 158, 62, 255),  // #1B9E3E
                new Color32(15, 107, 40, 255)); // #0F6B28
            return healthBarEmerald;
        }

        public static Texture2D FlowBarSilver()
        {
            if (flowBarSilver != null) return flowBarSilver;
            flowBarSilver = BuildVerticalGradient(
                "HextechFlowSilver",
                4,
                20,
                new Color32(196, 206, 216, 255),
                new Color32(154, 166, 178, 255), // Metallic slate-silver for crisp white text contrast
                new Color32(110, 122, 134, 255));
            return flowBarSilver;
        }

        public static Texture2D FlowBarFull()
        {
            if (flowBarFull != null) return flowBarFull;
            flowBarFull = BuildVerticalGradient(
                "HextechFlowFull",
                4,
                20,
                new Color32(228, 236, 244, 255), // Bright metallic silver sheen without washing out HUD text
                new Color32(188, 200, 212, 255),
                new Color32(138, 152, 166, 255));
            return flowBarFull;
        }

        public static Texture2D GoldBarHextech()
        {
            if (goldBarHextech != null) return goldBarHextech;
            goldBarHextech = BuildBeveledPanel(
                "HextechGoldBar",
                198,
                32,
                bevelCut: 4,
                bgTop: new Color32(30, 35, 40, 252),   // #1E2328
                bgBot: new Color32(14, 19, 24, 255));  // #0E1318
            return goldBarHextech;
        }

        public static Texture2D ExtendedStatsFrame()
        {
            if (extendedStatsFrame != null) return extendedStatsFrame;
            extendedStatsFrame = BuildBeveledPanel(
                "HextechExtStatsFrame",
                160,
                76,
                bevelCut: 5,
                bgTop: new Color32(11, 25, 48, 246),
                bgBot: BackplateDeep);                 // #091428
            return extendedStatsFrame;
        }

        public static Texture2D RecessedSlotBg()
        {
            if (recessedSlotBg != null) return recessedSlotBg;
            const int S = 40;
            Texture2D tex = CreateTex("HextechRecessedSlot", S, S);
            Color32[] px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = y / (float)(S - 1);
                Color32 baseCol = Color32.Lerp(new Color32(7, 15, 24, 248), new Color32(3, 8, 14, 252), ny);
                for (int x = 0; x < S; x++)
                {
                    Color32 c = baseCol;
                    bool outer = (x == 0 || x == S - 1 || y == 0 || y == S - 1);
                    bool inner = (x == 1 || x == S - 2 || y == 1 || y == S - 2);
                    if (outer)
                    {
                        c = (y == S - 1) ? BrassMid : (y == 0 ? BrassDark : new Color32(94, 72, 34, 255));
                    }
                    else if (inner)
                    {
                        c = (y >= S - 2 || x <= 1) ? new Color32(1, 3, 6, 255) : new Color32(18, 26, 36, 240);
                    }
                    px[y * S + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            recessedSlotBg = tex;
            return recessedSlotBg;
        }

        /// <summary>
        /// Returns one of the 8 crisp 32x32 colored Extended Stats icons ("hp5", "en5", "lethality", "arpen",
        /// "lifesteal", "omnivamp", "range", "tenacity") designed for 16x16 display at DPR 1.50.
        /// </summary>
        public static Texture2D ExtendedStatIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Texture2D cached;
            if (extIconCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }
            Texture2D tex = BuildExtendedStatIcon32(key);
            if (tex != null)
            {
                extIconCache[key] = tex;
            }
            return tex;
        }

        /// <summary>
        /// Loads optional external 1920x1080 LoL HUD reference screenshot from Resources/UI/hud_reference_1080p
        /// (.bytes or .png), or lazily builds a crisp 1920x1080 geometric alignment ruler grid on first F5 press.
        /// </summary>
        public static Texture2D F5ReferenceOverlay()
        {
            if (f5ReferenceOverlay != null) return f5ReferenceOverlay;

            Texture2D direct = Resources.Load<Texture2D>("UI/hud_reference_1080p");
            if (direct != null)
            {
                f5ReferenceOverlay = direct;
                return f5ReferenceOverlay;
            }
            TextAsset bytesAsset = Resources.Load<TextAsset>("UI/hud_reference_1080p");
            if (bytesAsset != null && bytesAsset.bytes != null && bytesAsset.bytes.Length > 0)
            {
                Texture2D loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                loaded.name = "F5HudReferenceExternal";
                if (ImageConversion.LoadImage(loaded, bytesAsset.bytes, false))
                {
                    loaded.wrapMode = TextureWrapMode.Clamp;
                    loaded.filterMode = FilterMode.Bilinear;
                    f5ReferenceOverlay = loaded;
                    return f5ReferenceOverlay;
                }
                Object.Destroy(loaded);
            }

            f5ReferenceOverlay = BuildF5ProportionGuideTexture();
            return f5ReferenceOverlay;
        }

        private static Texture2D CreateTex(string name, int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Texture2D BuildVerticalGradient(string name, int width, int height, Color32 topRim, Color32 topCol, Color32 botCol)
        {
            Texture2D tex = CreateTex(name, width, height);
            Color32[] px = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)Mathf.Max(1, height - 1);
                Color32 c = (y >= height - 2)
                    ? topRim
                    : Color32.Lerp(botCol, topCol, t);
                for (int x = 0; x < width; x++)
                {
                    px[y * width + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildBeveledPanel(string name, int w, int h, int bevelCut, Color32 bgTop, Color32 bgBot)
        {
            Texture2D tex = CreateTex(name, w, h);
            Color32[] px = new Color32[w * h];
            Color32 clear = new Color32(0, 0, 0, 0);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)Mathf.Max(1, h - 1);
                Color32 fill = Color32.Lerp(bgBot, bgTop, ny);
                Color32 brassEdge = Color32.Lerp(BrassDark, BrassTop, ny);
                for (int x = 0; x < w; x++)
                {
                    int dxL = x;
                    int dxR = w - 1 - x;
                    int dyB = y;
                    int dyT = h - 1 - y;

                    // 45-degree Hextech corner chamfer distance
                    int cTL = dxL + dyT;
                    int cTR = dxR + dyT;
                    int cBL = dxL + dyB;
                    int cBR = dxR + dyB;
                    int minCorner = Mathf.Min(Mathf.Min(cTL, cTR), Mathf.Min(cBL, cBR));

                    if (minCorner < bevelCut)
                    {
                        px[y * w + x] = clear;
                        continue;
                    }

                    int edgeDist = Mathf.Min(Mathf.Min(dxL, dxR), Mathf.Min(dyB, dyT));
                    bool onChamferOuter = (minCorner == bevelCut || minCorner == bevelCut + 1);
                    bool onChamferInner = (minCorner == bevelCut + 2);

                    if (edgeDist == 0 || onChamferOuter)
                    {
                        px[y * w + x] = (dyT <= 1) ? BrassTop : (dyB == 0 ? BrassDark : brassEdge);
                    }
                    else if (edgeDist == 1)
                    {
                        px[y * w + x] = (dyT == 1) ? BrassMid : InnerShadow;
                    }
                    else if (edgeDist == 2 || onChamferInner)
                    {
                        px[y * w + x] = new Color32(4, 10, 18, 245);
                    }
                    else
                    {
                        px[y * w + x] = fill;
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildExtendedStatIcon32(string key)
        {
            const int S = 32;
            Texture2D tex = CreateTex("HextechExtIcon_" + key, S, S);
            Color32[] px = new Color32[S * S];
            Color32 outline = new Color32(10, 14, 20, 235);

            void PlotDisc(float cx, float cy, float r, Color32 col)
            {
                float r2 = r * r;
                float ro2 = (r + 1.3f) * (r + 1.3f);
                for (int y = 0; y < S; y++)
                {
                    float dy = y + 0.5f - cy;
                    for (int x = 0; x < S; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float d2 = dx * dx + dy * dy;
                        if (d2 <= r2) px[y * S + x] = col;
                        else if (d2 <= ro2 && px[y * S + x].a == 0) px[y * S + x] = outline;
                    }
                }
            }

            void PlotBox(int x0, int y0, int x1, int y1, Color32 col)
            {
                for (int y = Mathf.Max(0, y0 - 1); y <= Mathf.Min(S - 1, y1 + 1); y++)
                {
                    for (int x = Mathf.Max(0, x0 - 1); x <= Mathf.Min(S - 1, x1 + 1); x++)
                    {
                        bool inside = (x >= x0 && x <= x1 && y >= y0 && y <= y1);
                        if (inside) px[y * S + x] = col;
                        else if (px[y * S + x].a == 0) px[y * S + x] = outline;
                    }
                }
            }

            void PlotRing(float cx, float cy, float rInner, float rOuter, Color32 col)
            {
                for (int y = 0; y < S; y++)
                {
                    float dy = y + 0.5f - cy;
                    for (int x = 0; x < S; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d >= rInner && d <= rOuter) px[y * S + x] = col;
                        else if (d >= rInner - 1.2f && d <= rOuter + 1.2f && px[y * S + x].a == 0) px[y * S + x] = outline;
                    }
                }
            }

            void PlotSegment(float x0, float y0, float x1, float y1, float halfW, Color32 col)
            {
                float vx = x1 - x0;
                float vy = y1 - y0;
                float len2 = Mathf.Max(0.001f, vx * vx + vy * vy);
                for (int y = 0; y < S; y++)
                {
                    for (int x = 0; x < S; x++)
                    {
                        float t = Mathf.Clamp01(((x + 0.5f - x0) * vx + (y + 0.5f - y0) * vy) / len2);
                        float pxX = x0 + t * vx;
                        float pxY = y0 + t * vy;
                        float d = Mathf.Sqrt((x + 0.5f - pxX) * (x + 0.5f - pxX) + (y + 0.5f - pxY) * (y + 0.5f - pxY));
                        if (d <= halfW) px[y * S + x] = col;
                        else if (d <= halfW + 1.2f && px[y * S + x].a == 0) px[y * S + x] = outline;
                    }
                }
            }

            switch (key)
            {
                case "hp5":
                {
                    // Emerald Heart + white medical plus (HP Regen / 5s)
                    Color32 heart = new Color32(48, 214, 98, 255);
                    Color32 hi = new Color32(150, 252, 178, 255);
                    PlotDisc(11f, 20f, 6.2f, heart);
                    PlotDisc(21f, 20f, 6.2f, heart);
                    for (int y = 5; y <= 20; y++)
                    {
                        float span = (y - 5f) / 15f * 11.2f;
                        int xL = Mathf.RoundToInt(16f - span);
                        int xR = Mathf.RoundToInt(16f + span);
                        for (int x = xL; x <= xR; x++)
                        {
                            if (x >= 0 && x < S) px[y * S + x] = heart;
                        }
                    }
                    PlotBox(14, 10, 17, 21, hi);
                    PlotBox(10, 14, 21, 17, hi);
                    break;
                }
                case "en5":
                {
                    // Golden Energy Lightning Bolt (Energy/Mana Regen / 5s)
                    Color32 bolt = new Color32(246, 204, 58, 255);
                    Color32 core = new Color32(255, 246, 178, 255);
                    PlotSegment(19f, 28f, 11f, 16f, 3.0f, bolt);
                    PlotSegment(11f, 16f, 20f, 16f, 2.4f, bolt);
                    PlotSegment(20f, 16f, 12f, 4f, 2.8f, bolt);
                    PlotSegment(18f, 26f, 13f, 17f, 1.1f, core);
                    PlotSegment(19f, 15f, 14f, 7f, 1.1f, core);
                    break;
                }
                case "lethality":
                {
                    // Crimson-Violet Piercing Dagger (Lethality)
                    Color32 blade = new Color32(226, 78, 126, 255);
                    Color32 edge = new Color32(255, 198, 214, 255);
                    Color32 hilt = new Color32(204, 164, 78, 255);
                    PlotSegment(7f, 7f, 26f, 26f, 2.6f, blade);
                    PlotSegment(11f, 11f, 25f, 25f, 1.0f, edge);
                    PlotSegment(8f, 15f, 15f, 8f, 2.0f, hilt);
                    PlotDisc(7f, 7f, 2.4f, hilt);
                    break;
                }
                case "arpen":
                {
                    // Sundered Orange-Gold Armor Shield (Armor Penetration %)
                    Color32 shield = new Color32(236, 132, 48, 255);
                    Color32 crack = new Color32(255, 232, 164, 255);
                    for (int y = 5; y <= 26; y++)
                    {
                        float halfW = y > 16 ? 10f : (3f + (y - 5f) / 11f * 7f);
                        int xL = Mathf.RoundToInt(16f - halfW);
                        int xR = Mathf.RoundToInt(16f + halfW);
                        for (int x = xL; x <= xR; x++)
                        {
                            if (x >= 0 && x < S) px[y * S + x] = shield;
                        }
                    }
                    PlotSegment(19f, 26f, 14f, 16f, 1.3f, crack);
                    PlotSegment(14f, 16f, 18f, 12f, 1.3f, crack);
                    PlotSegment(18f, 12f, 13f, 6f, 1.3f, crack);
                    break;
                }
                case "lifesteal":
                {
                    // Ruby Blood Droplet (Life Steal)
                    Color32 blood = new Color32(224, 44, 52, 255);
                    Color32 glint = new Color32(255, 180, 184, 255);
                    PlotDisc(16f, 12f, 7.6f, blood);
                    for (int y = 13; y <= 27; y++)
                    {
                        float span = (27f - y) / 14f * 7.4f;
                        int xL = Mathf.RoundToInt(16f - span);
                        int xR = Mathf.RoundToInt(16f + span);
                        for (int x = xL; x <= xR; x++)
                        {
                            if (x >= 0 && x < S) px[y * S + x] = blood;
                        }
                    }
                    PlotDisc(13f, 13f, 2.0f, glint);
                    break;
                }
                case "omnivamp":
                {
                    // Magenta-Violet Twin Vampiric Orb (Omnivamp)
                    Color32 vamp = new Color32(214, 72, 224, 255);
                    Color32 core = new Color32(255, 206, 255, 255);
                    PlotDisc(16f, 13f, 7.2f, vamp);
                    for (int y = 14; y <= 27; y++)
                    {
                        float span = (27f - y) / 13f * 7.0f;
                        int xL = Mathf.RoundToInt(16f - span);
                        int xR = Mathf.RoundToInt(16f + span);
                        for (int x = xL; x <= xR; x++)
                        {
                            if (x >= 0 && x < S) px[y * S + x] = vamp;
                        }
                    }
                    PlotRing(16f, 14f, 8.8f, 10.6f, new Color32(158, 72, 232, 210));
                    PlotDisc(14f, 13f, 2.1f, core);
                    break;
                }
                case "range":
                {
                    // Golden Crosshair Reticle (Attack Range)
                    Color32 reticle = new Color32(244, 214, 128, 255);
                    PlotRing(16f, 16f, 6.2f, 8.8f, reticle);
                    PlotDisc(16f, 16f, 2.3f, new Color32(255, 248, 210, 255));
                    PlotBox(15, 24, 16, 29, reticle);
                    PlotBox(15, 2, 16, 7, reticle);
                    PlotBox(2, 15, 7, 16, reticle);
                    PlotBox(24, 15, 29, 16, reticle);
                    break;
                }
                case "tenacity":
                default:
                {
                    // Steel-Cyan Iron Helm (Tenacity)
                    Color32 steel = new Color32(126, 204, 236, 255);
                    Color32 visor = new Color32(20, 34, 48, 255);
                    Color32 crest = new Color32(226, 244, 255, 255);
                    PlotDisc(16f, 17f, 8.4f, steel);
                    PlotBox(9, 7, 22, 17, steel);
                    PlotBox(11, 13, 20, 15, visor);
                    PlotBox(15, 9, 16, 15, visor);
                    PlotSegment(16f, 27f, 16f, 19f, 1.6f, crest);
                    break;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildF5ProportionGuideTexture()
        {
            // Half-resolution 960x540 crisp vector guide stretched 2x cleanly to 1920x1080 (keeps memory tiny ~2MB, <20ms gen)
            const int W = 960;
            const int H = 540;
            Texture2D tex = CreateTex("F5HudProportionGuide", W, H);
            Color32[] px = new Color32[W * H];
            Color32 cyan = new Color32(64, 232, 255, 230);
            Color32 gold = new Color32(246, 204, 96, 240);
            Color32 fill = new Color32(18, 64, 92, 58);

            void DrawRect(int x0, int y0FromBottom, int w, int h, Color32 border, bool tintFill)
            {
                int x1 = Mathf.Min(W - 1, x0 + w);
                int y1 = Mathf.Min(H - 1, y0FromBottom + h);
                x0 = Mathf.Max(0, x0);
                y0FromBottom = Mathf.Max(0, y0FromBottom);
                for (int y = y0FromBottom; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        bool onEdge = (x <= x0 + 1 || x >= x1 - 1 || y <= y0FromBottom + 1 || y >= y1 - 1);
                        if (onEdge) px[y * W + x] = border;
                        else if (tintFill) px[y * W + x] = fill;
                    }
                }
            }

            void DrawCircle(int cx, int cyFromBottom, int r, Color32 col)
            {
                for (int y = Mathf.Max(0, cyFromBottom - r - 2); y <= Mathf.Min(H - 1, cyFromBottom + r + 2); y++)
                {
                    int dy = y - cyFromBottom;
                    for (int x = Mathf.Max(0, cx - r - 2); x <= Mathf.Min(W - 1, cx + r + 2); x++)
                    {
                        int dx = x - cx;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (Mathf.Abs(d - r) <= 1.2f) px[y * W + x] = col;
                    }
                }
            }

            // Center vertical symmetry crosshair
            for (int y = 0; y < 120; y++)
            {
                if ((y / 4) % 2 == 0) px[y * W + (W / 2)] = cyan;
            }

            // Panel scales at 1280x720 virtual UI Toolkit -> mapped into 960x540 (0.75x):
            // Total bottom HUD cluster ~ 554px wide at 1280 -> 416px wide at 960, centered at x=480 (left=272)
            int hudLeft = 272;
            // 1. Left Stats Panel (100x68 -> 75x51)
            DrawRect(hudLeft, 0, 75, 51, gold, true);
            // 2. Circular Portrait + XP Arc (cx = hudLeft + 75 + 24, cy = 30, r = 30)
            DrawCircle(hudLeft + 101, 30, 30, gold);
            // 3. Center Ability + HP/Flow Frame (262x74 -> 196x56)
            DrawRect(hudLeft + 124, 0, 196, 56, cyan, true);
            // 4. Right Inventory + Gold Bar Frame (132x74 -> 99x56)
            DrawRect(hudLeft + 318, 0, 99, 56, gold, true);
            DrawRect(hudLeft + 322, 3, 91, 16, cyan, false); // Gold Bar target guide
            // 5. Top-Right Scorebar (approx 236x24 -> 177x18)
            DrawRect(W - 180, H - 20, 178, 18, cyan, true);
            // 6. Bottom-Right Minimap (192x192 -> 144x144)
            DrawRect(W - 146, 2, 144, 144, gold, false);

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
