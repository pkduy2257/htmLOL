using UnityEngine;

namespace Moba.Client.UI
{
    /// <summary>
    /// Procedural authentic League of Legends cursor set (32x32 RGBA32):
    /// sculpted bronze-gold gauntlet pointer for navigation and crimson attack sword when hovering enemies.
    /// </summary>
    public static class LeagueCursor
    {
        private static Texture2D normalTex;
        private static Texture2D enemyTex;
        private static int activeMode = -1;

        public static void ApplyNormal()
        {
            if (activeMode == 0) return;
            activeMode = 0;
            if (normalTex == null) normalTex = BuildPointerTexture(false);
            Cursor.SetCursor(normalTex, new Vector2(2f, 2f), CursorMode.Auto);
        }

        public static void ApplyEnemy()
        {
            if (activeMode == 1) return;
            activeMode = 1;
            if (enemyTex == null) enemyTex = BuildPointerTexture(true);
            Cursor.SetCursor(enemyTex, new Vector2(2f, 2f), CursorMode.Auto);
        }

        public static void Reset()
        {
            activeMode = -1;
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        private static Texture2D BuildPointerTexture(bool isEnemy)
        {
            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color[] px = new Color[size * size];
            Color coreHi = isEnemy ? new Color(1.0f, 0.42f, 0.24f, 1f) : new Color(0.99f, 0.88f, 0.48f, 1f);
            Color coreLo = isEnemy ? new Color(0.76f, 0.08f, 0.08f, 1f) : new Color(0.72f, 0.52f, 0.16f, 1f);
            Color rimDark = new Color(0.06f, 0.05f, 0.04f, 0.96f);

            // Unity Texture2D y=0 is bottom; cursor hotspot is top-left (x=2, y=size-3).
            for (int y = 0; y < size; y++)
            {
                float py = (size - 1 - y) - 2f; // 0 at top tip, positive downward
                for (int x = 0; x < size; x++)
                {
                    float pxCoord = x - 2f; // 0 at left tip, positive rightward
                    if (pxCoord < -1.5f || py < -1.5f)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }

                    // Sculpted asymmetric League gauntlet/arrow blade silhouette
                    float diag = pxCoord + py;
                    float slopeA = py - pxCoord * 0.42f; // upper-right edge
                    float slopeB = pxCoord - py * 0.42f; // lower-left edge
                    bool insideBlade = slopeA >= 0f && slopeB >= 0f && diag <= 23.5f;
                    // Notch cutout at the base of the League arrow
                    if (diag > 17.5f && Mathf.Abs(pxCoord - py) < 3.4f)
                    {
                        insideBlade = false;
                    }
                    // Hilt / wrist guard accent
                    bool insideHilt = diag >= 16.5f && diag <= 24.5f && Mathf.Abs(pxCoord - py) <= 2.3f;

                    bool inside = insideBlade || insideHilt;
                    if (inside)
                    {
                        float t = Mathf.Clamp01(diag / 22f);
                        float bevel = (pxCoord > py) ? 1.12f : 0.86f;
                        Color c = Color.Lerp(coreHi, coreLo, t) * bevel;
                        c.a = 1f;
                        px[y * size + x] = c;
                    }
                    else
                    {
                        // 1.5px crisp dark bronze outline around the pointer for maximum map readability
                        bool nearEdge = false;
                        for (int oy = -1; oy <= 1 && !nearEdge; oy++)
                        {
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                float nx = pxCoord + ox;
                                float ny = py + oy;
                                float nd = nx + ny;
                                bool nb = (ny - nx * 0.42f) >= 0f && (nx - ny * 0.42f) >= 0f && nd <= 23.5f
                                    && !(nd > 17.5f && Mathf.Abs(nx - ny) < 3.4f);
                                bool nh = nd >= 16.5f && nd <= 24.5f && Mathf.Abs(nx - ny) <= 2.3f;
                                if (nb || nh) { nearEdge = true; break; }
                            }
                        }
                        px[y * size + x] = nearEdge ? rimDark : Color.clear;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
