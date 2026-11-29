using System.Collections.Generic;
using Moba.Client.Match;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moba.Client.UI
{
    /// <summary>
    /// Bản đồ nhỏ góc phải dưới: nền là ảnh nhìn từ trên xuống của đường giữa Summoner's Rift thật (tools/art/bake-midlane.py, dựng từ ảnh bản đồ
    /// gốc), phía trên vẽ bằng Painter2D bệ hồi máu hai phe, trụ, lính, mắt và tướng. Ảnh là hình vuông 112 mét phủ cả làn dài 144 mét, đường giữa
    /// chạy chéo từ căn cứ xanh (góc dưới trái) tới căn cứ đỏ (góc trên phải) và cả hai phe đều nhìn cùng một hướng như bản đồ nhỏ của game gốc.
    /// Tướng của mình viền vàng. Chỉ hiện những gì gói trạng thái của server gửi xuống.
    /// </summary>
    public sealed class Minimap
    {
        // Vùng thế giới (mét, tính từ gốc luật chơi, X sang phải, Z lên trên) mà ảnh bản đồ nhỏ phủ: khớp ground_mid.json do bake-midlane.py xuất ra.
        private const float WorldMinX = -5.088f;
        private const float WorldMaxZ = 106.912f;
        private const float SideMeters = 112f;

        private static readonly Color Ground = new Color(0.16f, 0.27f, 0.14f);
        private static readonly Color Ally = new Color(0.3f, 0.65f, 1f);
        private static readonly Color Enemy = new Color(0.95f, 0.35f, 0.3f);
        private static readonly Color Gold = new Color(1f, 0.85f, 0.45f);

        private const int FogGridSize = 128;
        private const float MinimapUpdateIntervalSec = 1f / 12f; // 12 Hz [WAVE-1B]
        private const float MinimapIconIntervalSec = 1f / 24f; // 24 Hz icon/portrait refresh (0-thrash)
        private const int MaxMinionDots = 64;
        private static readonly int WorldFogTexId = Shader.PropertyToID("_WorldFogTex");

        private sealed class ChampionBadgeCache
        {
            public VisualElement Element;
            public float LastX = float.NaN;
            public float LastY = float.NaN;
            public bool Visible;
            public Color LastBorder;
            public Texture2D LastTex;
        }

        private readonly VisualElement canvas;
        private readonly VisualElement fogLayer;
        private readonly VisualElement minionDotLayer;
        private readonly VisualElement champIconLayer;
        private readonly VisualElement portraitStrip;
        private readonly Dictionary<int, PortraitCard> portraitCards = new Dictionary<int, PortraitCard>();
        private readonly Dictionary<int, ChampionBadgeCache> champBadges = new Dictionary<int, ChampionBadgeCache>();
        private readonly HashSet<int> activeChampIds = new HashSet<int>();
        private readonly bool hasPicture;
        private List<UnitSnapshot> units = new List<UnitSnapshot>();
        private readonly Dictionary<int, ChampionStatsSnapshot> champStatsById = new Dictionary<int, ChampionStatsSnapshot>();
        private byte myTeam;
        private int myUnitId;
        private bool isDraggingCamera;
        private Vector2 cameraFocusSim;
        private bool hasCameraFocusSim;
        private Vector2 moveLineTargetSim;
        private bool hasMoveLineTarget;

        // 0-GC 12Hz Fog of War Texture2D buffers (R8 for World Shader, RGBA32 for UI Toolkit to avoid red-tint WebGL2 bug)
        private readonly Texture2D worldFogR8;
        private readonly Texture2D uiFogRgba;
        private readonly byte[] visionBuffer = new byte[FogGridSize * FogGridSize];
        private readonly Color32[] uiFogColors = new Color32[FogGridSize * FogGridSize];
        private float nextMinimapTickTime;
        private float nextMinimapIconTime;

        // 0-GC Minion Dot VisualElement pool (GPU-composited style.translate with >=0.25px dirty-check)
        private readonly VisualElement[] minionDots = new VisualElement[MaxMinionDots];
        private readonly Vector2[] minionLastPos = new Vector2[MaxMinionDots];
        private readonly bool[] minionLastVisible = new bool[MaxMinionDots];
        private readonly byte[] minionLastTeam = new byte[MaxMinionDots];

        private sealed class PortraitCard
        {
            public VisualElement Root;
            public VisualElement Avatar;
            public VisualElement UltDot;
            public VisualElement HpFill;
            public VisualElement ResourceFill;
            public Label LevelLabel;
            public Texture2D LastTex;
            public int LastHpPermille = -1;
            public int LastResPermille = -1;
            public int LastLevel = -1;
            public float LastUltOpacity = -1f;
            public Color LastResColor;
            public bool Visible = true;
        }

        private sealed class MapPing
        {
            public float SimX;
            public float SimY;
            public int Kind;
            public float ExpiresAt;
        }

        private readonly List<MapPing> pings = new List<MapPing>();

        public void AddPing(float simX, float simY, int kind)
        {
            pings.Add(new MapPing
            {
                SimX = simX,
                SimY = simY,
                Kind = kind,
                ExpiresAt = Time.unscaledTime + 3.5f
            });
            canvas.MarkDirtyRepaint();
        }

        public Minimap()
        {
            // Sculpted official Riot brass minimap bezel (hud_minimap_frame) over live Summoner's Rift canvas.
            Root = new VisualElement();
            Root.AddToClassList("minimap");
            canvas = new VisualElement();
            canvas.AddToClassList("minimap-canvas");
            canvas.style.overflow = Overflow.Hidden;
            canvas.pickingMode = PickingMode.Position;
            canvas.generateVisualContent += Draw;
            canvas.RegisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            canvas.RegisterCallback<PointerMoveEvent>(OnCanvasPointerMove);
            canvas.RegisterCallback<PointerUpEvent>(OnCanvasPointerUp);

            Texture2D picture = PixelArt.Get("minimap_mid");
            if (picture != null)
            {
                picture.filterMode = FilterMode.Bilinear;
                canvas.style.backgroundImage = new StyleBackground(picture);
                canvas.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
                hasPicture = true;
            }
            Root.Add(canvas);

            // 12Hz Texture2D Fog of War layer (RGBA32 avoids WebGL2 R8 red-channel UI bug; replaces 324 Painter2D quads/frame)
            worldFogR8 = new Texture2D(FogGridSize, FogGridSize, TextureFormat.R8, false, true);
            worldFogR8.filterMode = FilterMode.Bilinear;
            worldFogR8.wrapMode = TextureWrapMode.Clamp;
            Shader.SetGlobalTexture(WorldFogTexId, worldFogR8);

            uiFogRgba = new Texture2D(FogGridSize, FogGridSize, TextureFormat.RGBA32, false, false);
            uiFogRgba.filterMode = FilterMode.Bilinear;
            uiFogRgba.wrapMode = TextureWrapMode.Clamp;

            fogLayer = new VisualElement();
            fogLayer.name = "minimap-fog";
            fogLayer.pickingMode = PickingMode.Ignore;
            fogLayer.style.position = Position.Absolute;
            fogLayer.style.left = 10;
            fogLayer.style.top = 10;
            fogLayer.style.width = 172;
            fogLayer.style.height = 172;
            fogLayer.style.overflow = Overflow.Hidden;
            fogLayer.style.backgroundImage = Background.FromTexture2D(uiFogRgba);
            fogLayer.style.unityBackgroundScaleMode = ScaleMode.StretchToFill;
            Root.Add(fogLayer);

            // Pooled GPU-composited minion dot layer (eliminates per-frame Painter2D minion circles)
            minionDotLayer = new VisualElement();
            minionDotLayer.name = "minimap-minions";
            minionDotLayer.pickingMode = PickingMode.Ignore;
            minionDotLayer.style.position = Position.Absolute;
            minionDotLayer.style.left = 10;
            minionDotLayer.style.top = 10;
            minionDotLayer.style.width = 172;
            minionDotLayer.style.height = 172;
            minionDotLayer.style.overflow = Overflow.Hidden;
            for (int i = 0; i < MaxMinionDots; i++)
            {
                VisualElement dot = new VisualElement();
                dot.AddToClassList("minimap-dot-minion");
                dot.pickingMode = PickingMode.Ignore;
                dot.style.position = Position.Absolute;
                dot.style.left = 0;
                dot.style.top = 0;
                dot.style.width = 4;
                dot.style.height = 4;
                dot.style.borderTopLeftRadius = 2;
                dot.style.borderTopRightRadius = 2;
                dot.style.borderBottomLeftRadius = 2;
                dot.style.borderBottomRightRadius = 2;
                dot.style.display = DisplayStyle.None;
                minionDotLayer.Add(dot);
                minionDots[i] = dot;
                minionLastPos[i] = new Vector2(float.NaN, float.NaN);
            }
            Root.Add(minionDotLayer);

            // Round champion portrait icons layer on top of minimap terrain
            champIconLayer = new VisualElement();
            champIconLayer.pickingMode = PickingMode.Ignore;
            champIconLayer.style.position = Position.Absolute;
            champIconLayer.style.left = 10;
            champIconLayer.style.top = 10;
            champIconLayer.style.width = 172;
            champIconLayer.style.height = 172;
            champIconLayer.style.overflow = Overflow.Hidden;
            Root.Add(champIconLayer);

            // Overlay the official sculpted brass minimap frame with angled top-left & bottom-left corners
            VisualElement frameOverlay = new VisualElement();
            frameOverlay.pickingMode = PickingMode.Ignore;
            frameOverlay.style.position = Position.Absolute;
            frameOverlay.style.left = 0;
            frameOverlay.style.top = 0;
            frameOverlay.style.right = 0;
            frameOverlay.style.bottom = 0;
            RiotHudArt.Apply(frameOverlay, "hud_minimap_frame");
            Root.Add(frameOverlay);

            // Authentic League circular champion status strip perched directly above the minimap (matching Image #4)
            portraitStrip = new VisualElement();
            portraitStrip.AddToClassList("minimap-portrait-strip");
            portraitStrip.pickingMode = PickingMode.Ignore;
            Root.Add(portraitStrip);

            // Authentic bottom-left mini utility cluster beside the minimap using official Riot camera-lock & settings icons
            VisualElement utilCluster = new VisualElement();
            utilCluster.AddToClassList("minimap-util-cluster");
            utilCluster.pickingMode = PickingMode.Ignore;

            Button camBtn = new Button(delegate
            {
                if (CameraLockToggled != null) CameraLockToggled();
            });
            camBtn.AddToClassList("minimap-util-btn");
            camBtn.tooltip = "Khóa / Mở khóa Camera (Y)";
            RiotHudArt.Apply(camBtn, "hud_btn_camlock", ScaleMode.ScaleToFit);

            Button gearBtn = new Button(delegate
            {
                if (SettingsRequested != null) SettingsRequested();
            });
            gearBtn.AddToClassList("minimap-util-btn");
            gearBtn.tooltip = "Tùy Chọn (Esc)";
            RiotHudArt.Apply(gearBtn, "hud_btn_settings", ScaleMode.ScaleToFit);

            utilCluster.Add(camBtn);
            utilCluster.Add(gearBtn);
            Root.Add(utilCluster);
        }

        public event System.Action SettingsRequested;
        public event System.Action CameraLockToggled;
        public event System.Action<float, float> CameraPanRequested;
        public event System.Action<float, float> MoveOrderRequested;

        public VisualElement Root { get; }

        public void Show(List<UnitSnapshot> latestUnits, byte team, int unitId)
        {
            Show(latestUnits, null, team, unitId);
        }

        public void Show(List<UnitSnapshot> latestUnits, List<ChampionStatsSnapshot> latestChampions, byte team, int unitId,
            Vector2? cameraSimFocus = null, Vector2? moveTargetSim = null)
        {
            units = latestUnits;
            myTeam = team;
            myUnitId = unitId;
            if (cameraSimFocus.HasValue)
            {
                cameraFocusSim = cameraSimFocus.Value;
                hasCameraFocusSim = true;
            }
            else
            {
                hasCameraFocusSim = false;
            }
            if (moveTargetSim.HasValue)
            {
                moveLineTargetSim = moveTargetSim.Value;
                hasMoveLineTarget = true;
            }
            else
            {
                hasMoveLineTarget = false;
            }
            champStatsById.Clear();
            if (latestChampions != null)
            {
                foreach (ChampionStatsSnapshot cs in latestChampions)
                {
                    champStatsById[cs.UnitId] = cs;
                }
            }
            // Throttle icon/portrait updates to 24 Hz and Fog/Painter2D repaint to 12 Hz (eliminates 144Hz UI thrash in 5v5)
            float now = Time.unscaledTime;
            if (now >= nextMinimapIconTime)
            {
                nextMinimapIconTime = now + MinimapIconIntervalSec;
                UpdateChampionPortraits();
                UpdateMinionDots();
            }
            if (now >= nextMinimapTickTime)
            {
                nextMinimapTickTime = now + MinimapUpdateIntervalSec;
                UpdateFogTexture12Hz();
                canvas.MarkDirtyRepaint();
            }
        }

        private void UpdateChampionPortraits()
        {
            Rect rect = new Rect(0f, 0f, 172f, 172f);
            activeChampIds.Clear();
            foreach (UnitSnapshot unit in units)
            {
                if (unit.Kind != (byte)UnitKind.Champion || unit.State == (byte)UnitState.Dead)
                {
                    continue;
                }
                activeChampIds.Add(unit.Id);
                ChampionBadgeCache cache;
                if (!champBadges.TryGetValue(unit.Id, out cache))
                {
                    VisualElement badge = new VisualElement();
                    badge.pickingMode = PickingMode.Ignore;
                    badge.style.position = Position.Absolute;
                    badge.style.left = 0;
                    badge.style.top = 0;
                    badge.style.width = 20;
                    badge.style.height = 20;
                    badge.style.borderTopLeftRadius = 10;
                    badge.style.borderTopRightRadius = 10;
                    badge.style.borderBottomLeftRadius = 10;
                    badge.style.borderBottomRightRadius = 10;
                    badge.style.borderTopWidth = 1.5f;
                    badge.style.borderBottomWidth = 1.5f;
                    badge.style.borderLeftWidth = 1.5f;
                    badge.style.borderRightWidth = 1.5f;
                    badge.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f);
                    badge.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                    champIconLayer.Add(badge);
                    cache = new ChampionBadgeCache { Element = badge, Visible = true };
                    champBadges[unit.Id] = cache;
                }

                Texture2D portrait = PixelIcons.Portrait((ChampionId)unit.Variant);
                Color borderCol = unit.Id == myUnitId
                    ? new Color(0.95f, 0.92f, 0.72f)
                    : (unit.Team == myTeam ? new Color(0.25f, 0.72f, 1.0f) : new Color(0.96f, 0.28f, 0.25f));
                Vector2 pt = ToCanvas(rect, unit.X, unit.Y);
                float tx = pt.x - 10f;
                float ty = pt.y - 10f;

                // Zero-Thrash Dirty-Check [WAVE-1B]: use GPU-composited style.translate (>=0.25px) instead of left/top
                if (!cache.Visible)
                {
                    cache.Element.style.display = DisplayStyle.Flex;
                    cache.Visible = true;
                }
                if (float.IsNaN(cache.LastX) || Mathf.Abs(tx - cache.LastX) + Mathf.Abs(ty - cache.LastY) >= 0.25f)
                {
                    cache.Element.style.translate = new Translate(tx, ty, 0f);
                    cache.LastX = tx;
                    cache.LastY = ty;
                }
                if (cache.LastBorder != borderCol)
                {
                    cache.Element.style.borderTopColor = borderCol;
                    cache.Element.style.borderBottomColor = borderCol;
                    cache.Element.style.borderLeftColor = borderCol;
                    cache.Element.style.borderRightColor = borderCol;
                    cache.LastBorder = borderCol;
                }
                if (portrait != null && cache.LastTex != portrait)
                {
                    cache.Element.style.backgroundImage = new StyleBackground(portrait);
                    cache.LastTex = portrait;
                }

                // Authentic League Team Frames above Minimap: ONLY show allied teammates (never self champion!)
                if (unit.Team == myTeam && unit.Id != myUnitId)
                {
                    UpdatePortraitCard(unit, portrait);
                }
            }
            foreach (KeyValuePair<int, ChampionBadgeCache> pair in champBadges)
            {
                if (!activeChampIds.Contains(pair.Key) && pair.Value.Visible)
                {
                    pair.Value.Element.style.display = DisplayStyle.None;
                    pair.Value.Visible = false;
                }
            }
            foreach (KeyValuePair<int, PortraitCard> pair in portraitCards)
            {
                if ((!activeChampIds.Contains(pair.Key) || pair.Key == myUnitId) && pair.Value.Visible)
                {
                    pair.Value.Root.style.display = DisplayStyle.None;
                    pair.Value.Visible = false;
                }
            }
        }

        private void UpdateMinionDots()
        {
            Rect rect = new Rect(0f, 0f, 172f, 172f);
            int idx = 0;
            for (int i = 0; i < units.Count && idx < MaxMinionDots; i++)
            {
                UnitSnapshot u = units[i];
                if (u.Kind != (byte)UnitKind.Minion || u.State == (byte)UnitState.Dead) continue;

                VisualElement dot = minionDots[idx];
                if (!minionLastVisible[idx])
                {
                    dot.style.display = DisplayStyle.Flex;
                    minionLastVisible[idx] = true;
                }
                Vector2 pt = ToCanvas(rect, u.X, u.Y);
                float x = pt.x - 2f;
                float y = pt.y - 2f;
                Vector2 prev = minionLastPos[idx];
                if (float.IsNaN(prev.x) || Mathf.Abs(x - prev.x) + Mathf.Abs(y - prev.y) >= 0.25f)
                {
                    dot.style.translate = new Translate(x, y, 0f);
                    minionLastPos[idx] = new Vector2(x, y);
                }
                if (minionLastTeam[idx] != u.Team)
                {
                    dot.style.backgroundColor = u.Team == myTeam ? Ally : Enemy;
                    minionLastTeam[idx] = u.Team;
                }
                idx++;
            }
            for (int i = idx; i < MaxMinionDots; i++)
            {
                if (minionLastVisible[i])
                {
                    minionDots[i].style.display = DisplayStyle.None;
                    minionLastVisible[i] = false;
                }
            }
        }

        private void UpdateFogTexture12Hz()
        {
            System.Array.Clear(visionBuffer, 0, visionBuffer.Length);
            Rect gridRect = new Rect(0f, 0f, FogGridSize, FogGridSize);
            float pxPerUnit = FogGridSize / (SideMeters * 100f);

            Vec2 ownFountain = MapLayout.BaseFountainOf((Team)myTeam);
            Vector2 fPt = ToCanvas(gridRect, ownFountain.X, ownFountain.Y);
            StampVisionCircle(Mathf.RoundToInt(fPt.x), Mathf.RoundToInt(fPt.y), Mathf.Max(3, Mathf.RoundToInt(1450f * pxPerUnit)));

            for (int i = 0; i < units.Count; i++)
            {
                UnitSnapshot u = units[i];
                if (u.State == (byte)UnitState.Dead || u.Team != myTeam) continue;
                float visionUnits = 0f;
                if (u.Kind == (byte)UnitKind.Champion) visionUnits = 1350f;
                else if (u.Kind == (byte)UnitKind.Tower || u.Kind == (byte)UnitKind.Inhibitor || u.Kind == (byte)UnitKind.Nexus) visionUnits = 1150f;
                else if (u.Kind == (byte)UnitKind.Ward) visionUnits = 1050f;
                else if (u.Kind == (byte)UnitKind.Minion) visionUnits = 900f;
                if (visionUnits <= 0f) continue;

                Vector2 pt = ToCanvas(gridRect, u.X, u.Y);
                StampVisionCircle(Mathf.RoundToInt(pt.x), Mathf.RoundToInt(pt.y), Mathf.Max(2, Mathf.RoundToInt(visionUnits * pxPerUnit)));
            }

            // Texture2D y=0 is bottom; flip vertically for UI Toolkit top-down display
            for (int y = 0; y < FogGridSize; y++)
            {
                int srcRow = y * FogGridSize;
                int dstRow = (FogGridSize - 1 - y) * FogGridSize;
                for (int x = 0; x < FogGridSize; x++)
                {
                    byte vis = visionBuffer[srcRow + x];
                    byte fogAlpha = (byte)(132 - (vis * 132 / 255));
                    uiFogColors[dstRow + x] = new Color32(4, 14, 28, fogAlpha);
                }
            }

            worldFogR8.SetPixelData(visionBuffer, 0);
            worldFogR8.Apply(false, false);
            uiFogRgba.SetPixelData(uiFogColors, 0);
            uiFogRgba.Apply(false, false);
        }

        private void StampVisionCircle(int cx, int cy, int r)
        {
            int r2 = r * r;
            int minY = Mathf.Max(0, cy - r), maxY = Mathf.Min(FogGridSize - 1, cy + r);
            int minX = Mathf.Max(0, cx - r), maxX = Mathf.Min(FogGridSize - 1, cx + r);
            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - cy;
                int row = y * FogGridSize;
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - cx;
                    int d2 = dx * dx + dy * dy;
                    if (d2 <= r2)
                    {
                        byte v = d2 < (r2 * 7 / 10) ? (byte)255 : (byte)155;
                        if (v > visionBuffer[row + x]) visionBuffer[row + x] = v;
                    }
                }
            }
        }

        private void UpdatePortraitCard(UnitSnapshot unit, Texture2D portrait)
        {
            PortraitCard card;
            if (!portraitCards.TryGetValue(unit.Id, out card))
            {
                card = new PortraitCard();
                card.Root = new VisualElement();
                card.Root.AddToClassList("minimap-champ-card");
                card.Root.pickingMode = PickingMode.Ignore;

                VisualElement ring = new VisualElement();
                ring.AddToClassList("minimap-champ-ring");
                ring.pickingMode = PickingMode.Ignore;

                card.Avatar = new VisualElement();
                card.Avatar.AddToClassList("minimap-champ-avatar");
                card.Avatar.pickingMode = PickingMode.Ignore;
                card.Avatar.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
                ring.Add(card.Avatar);

                VisualElement ringFrame = new VisualElement();
                ringFrame.pickingMode = PickingMode.Ignore;
                ringFrame.style.position = Position.Absolute;
                ringFrame.style.left = 0;
                ringFrame.style.top = 0;
                ringFrame.style.right = 0;
                ringFrame.style.bottom = 0;
                RiotHudArt.Apply(ringFrame, "hud_ally_ring", ScaleMode.ScaleToFit);
                ring.Add(ringFrame);

                card.UltDot = new VisualElement();
                card.UltDot.AddToClassList("minimap-champ-ult");
                card.UltDot.pickingMode = PickingMode.Ignore;
                RiotHudArt.Apply(card.UltDot, "hud_ult_orb", ScaleMode.ScaleToFit);
                ring.Add(card.UltDot);

                card.LevelLabel = new Label("6");
                card.LevelLabel.AddToClassList("minimap-champ-lv");
                card.LevelLabel.pickingMode = PickingMode.Ignore;
                ring.Add(card.LevelLabel);

                card.Root.Add(ring);

                VisualElement hpTrack = new VisualElement();
                hpTrack.AddToClassList("minimap-champ-bar");
                hpTrack.pickingMode = PickingMode.Ignore;
                card.HpFill = new VisualElement();
                card.HpFill.style.height = Length.Percent(100f);
                card.HpFill.style.backgroundColor = unit.Team == myTeam
                    ? new Color(0.22f, 0.80f, 0.24f)
                    : new Color(0.88f, 0.26f, 0.24f);
                card.HpFill.pickingMode = PickingMode.Ignore;
                hpTrack.Add(card.HpFill);
                card.Root.Add(hpTrack);

                VisualElement resTrack = new VisualElement();
                resTrack.AddToClassList("minimap-champ-res");
                resTrack.pickingMode = PickingMode.Ignore;
                card.ResourceFill = new VisualElement();
                card.ResourceFill.style.height = Length.Percent(100f);
                card.ResourceFill.style.width = Length.Percent(100f);
                card.ResourceFill.style.backgroundColor = new Color(0.18f, 0.62f, 0.94f);
                card.ResourceFill.pickingMode = PickingMode.Ignore;
                resTrack.Add(card.ResourceFill);
                card.Root.Add(resTrack);

                portraitStrip.Add(card.Root);
                portraitCards[unit.Id] = card;
            }

            if (portrait != null && card.LastTex != portrait)
            {
                card.LastTex = portrait;
                card.Avatar.style.backgroundImage = new StyleBackground(portrait);
            }
            float hpRatio = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 1f;
            int hpPermille = Mathf.RoundToInt(hpRatio * 1000f);
            if (hpPermille != card.LastHpPermille)
            {
                card.LastHpPermille = hpPermille;
                card.HpFill.style.width = Length.Percent(hpRatio * 100f);
            }

            ChampionStatsSnapshot st;
            if (champStatsById.TryGetValue(unit.Id, out st))
            {
                if (st.Level != card.LastLevel)
                {
                    card.LastLevel = st.Level;
                    card.LevelLabel.text = st.Level.ToString();
                }
                bool ultReady = st.AbilityRanks != null && st.AbilityRanks.Length > 3
                    && st.AbilityRanks[3] > 0 && st.AbilityCooldowns != null && st.AbilityCooldowns[3] <= 0.05f;
                float targetUltOpacity = ultReady ? 1f : 0.18f;
                if (Mathf.Abs(card.LastUltOpacity - targetUltOpacity) > 0.01f)
                {
                    card.LastUltOpacity = targetUltOpacity;
                    card.UltDot.style.opacity = targetUltOpacity;
                }

                float resRatio = 1f;
                Color resCol = card.LastResColor;
                if ((ChampionId)unit.Variant == ChampionId.Yasuo)
                {
                    resRatio = Mathf.Clamp01(st.Flow / YasuoKit.MaxFlow);
                    resCol = new Color(0.32f, 0.86f, 0.94f);
                }
                else if (st.MaxEnergy > 0f)
                {
                    resRatio = Mathf.Clamp01(st.Energy / st.MaxEnergy);
                    resCol = new Color(0.94f, 0.78f, 0.22f);
                }
                if (resCol != card.LastResColor)
                {
                    card.LastResColor = resCol;
                    card.ResourceFill.style.backgroundColor = resCol;
                }
                int resPermille = Mathf.RoundToInt(resRatio * 1000f);
                if (resPermille != card.LastResPermille)
                {
                    card.LastResPermille = resPermille;
                    card.ResourceFill.style.width = Length.Percent(resRatio * 100f);
                }
            }
            else
            {
                float fallbackUlt = unit.Team == myTeam ? 1f : 0.25f;
                if (Mathf.Abs(card.LastUltOpacity - fallbackUlt) > 0.01f)
                {
                    card.LastUltOpacity = fallbackUlt;
                    card.UltDot.style.opacity = fallbackUlt;
                }
            }
            if (!card.Visible)
            {
                card.Visible = true;
                card.Root.style.display = DisplayStyle.Flex;
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect rect = canvas.contentRect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }
            Painter2D painter = context.painter2D;

            if (!hasPicture)
            {
                FillRect(painter, rect, new Rect(0f, 0f, rect.width, rect.height), Ground);
            }

            DrawFountain(painter, rect, Team.Blue);
            DrawFountain(painter, rect, Team.Red);
            // Fog of War is now rendered at 12Hz via RGBA32 Texture2D on fogLayer (zero per-frame 324-quad Painter2D cost!)

            foreach (UnitSnapshot unit in units)
            {
                if (unit.State == (byte)UnitState.Dead)
                {
                    continue;
                }
                Color color = Enemy;
                if (unit.Team == myTeam)
                {
                    color = Ally;
                }
                Vector2 point = ToCanvas(rect, unit.X, unit.Y);
                if (unit.Kind == (byte)UnitKind.Tower)
                {
                    // Authentic League minimap turret silhouette with live HP arc around perimeter
                    Circle(painter, point, 5.2f, new Color(0.03f, 0.05f, 0.08f, 0.95f));
                    Circle(painter, point, 3.6f, color);
                    Circle(painter, point + new Vector2(0f, -1.1f), 1.4f, Color.Lerp(color, Color.white, 0.55f));
                    float hpFrac = unit.MaxHealth > 0f ? Mathf.Clamp01(unit.Health / unit.MaxHealth) : 1f;
                    if (hpFrac > 0.01f)
                    {
                        painter.strokeColor = Color.Lerp(color, Color.white, 0.45f);
                        painter.lineWidth = 1.2f;
                        painter.BeginPath();
                        painter.Arc(point, 5.4f, Angle.Degrees(-90f), Angle.Degrees(-90f + 360f * hpFrac));
                        painter.Stroke();
                    }
                }
                else if (unit.Kind == (byte)UnitKind.Inhibitor)
                {
                    Circle(painter, point, 5.6f, new Color(0.03f, 0.05f, 0.08f, 0.95f));
                    Circle(painter, point, 4.4f, color);
                    Circle(painter, point, 2.2f, Color.Lerp(color, Color.white, 0.65f));
                }
                else if (unit.Kind == (byte)UnitKind.Nexus)
                {
                    Circle(painter, point, 7.2f, new Color(0.03f, 0.05f, 0.08f, 0.95f));
                    Circle(painter, point, 5.8f, color);
                    Circle(painter, point, 3.0f, Color.white);
                }
                else if (unit.Kind == (byte)UnitKind.Dummy)
                {
                    // Subtle small training dummy marker (replaces distracting large yellow mid-lane dot)
                    painter.strokeColor = new Color(0.90f, 0.78f, 0.45f, 0.85f);
                    painter.lineWidth = 1.2f;
                    painter.BeginPath();
                    painter.MoveTo(point + new Vector2(0f, -2.8f));
                    painter.LineTo(point + new Vector2(2.8f, 0f));
                    painter.LineTo(point + new Vector2(0f, 2.8f));
                    painter.LineTo(point + new Vector2(-2.8f, 0f));
                    painter.ClosePath();
                    painter.Stroke();
                }
                else if (unit.Kind == (byte)UnitKind.Minion)
                {
                    // Rendered via pooled GPU-composited VisualElements in minionDotLayer [WAVE-1B]
                }
                else if (unit.Kind == (byte)UnitKind.Ward)
                {
                    Color wardCol = unit.Variant == 2
                        ? new Color(0.95f, 0.28f, 0.75f)
                        : Color.Lerp(color, Gold, 0.5f);
                    Circle(painter, point, unit.Variant == 2 ? 3.8f : 3f, wardCol);
                }
            }

            // Draw translucent white path line from self champion to right-clicked minimap destination
            UnitSnapshot myUnit = null;
            foreach (UnitSnapshot unit in units)
            {
                if (unit.Id == myUnitId && unit.State != (byte)UnitState.Dead)
                {
                    myUnit = unit;
                    break;
                }
            }
            if (myUnit != null && hasMoveLineTarget)
            {
                Vector2 fromPt = ToCanvas(rect, myUnit.X, myUnit.Y);
                Vector2 toPt = ToCanvas(rect, moveLineTargetSim.x, moveLineTargetSim.y);
                if (Vector2.Distance(fromPt, toPt) > 5f)
                {
                    painter.strokeColor = new Color(1f, 1f, 1f, 0.62f);
                    painter.lineWidth = 1.1f;
                    painter.BeginPath();
                    painter.MoveTo(fromPt);
                    painter.LineTo(toPt);
                    painter.Stroke();
                    Circle(painter, toPt, 2.1f, new Color(1f, 1f, 1f, 0.85f));
                }
            }

            // Authentic League Camera Frustum Trapezoid (wider top edge matching 3D perspective camera projection)
            if (hasCameraFocusSim || myUnit != null)
            {
                Vector2 camPt = hasCameraFocusSim
                    ? ToCanvas(rect, cameraFocusSim.x, cameraFocusSim.y)
                    : ToCanvas(rect, myUnit.X, myUnit.Y);
                float topHalfW = 24f;
                float botHalfW = 17f;
                float halfH = 12.5f;
                painter.strokeColor = new Color(1f, 1f, 1f, 0.90f);
                painter.lineWidth = 1.3f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(camPt.x - topHalfW, camPt.y - halfH));
                painter.LineTo(new Vector2(camPt.x + topHalfW, camPt.y - halfH));
                painter.LineTo(new Vector2(camPt.x + botHalfW, camPt.y + halfH));
                painter.LineTo(new Vector2(camPt.x - botHalfW, camPt.y + halfH));
                painter.ClosePath();
                painter.Stroke();
            }

            // Vẽ các vòng Ping chiến thuật đang hoạt động trên bản đồ nhỏ
            float now = Time.unscaledTime;
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                if (pings[i].ExpiresAt <= now)
                {
                    pings.RemoveAt(i);
                    continue;
                }
                MapPing p = pings[i];
                Vector2 pt = ToCanvas(rect, p.SimX, p.SimY);
                float pulse = Mathf.PingPong((p.ExpiresAt - now) * 3f, 1f);
                Color pingCol = PingColor(p.Kind);
                painter.strokeColor = pingCol;
                painter.lineWidth = 2f;
                painter.BeginPath();
                painter.Arc(pt, 5f + pulse * 10f, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.ClosePath();
                painter.Stroke();
                Circle(painter, pt, 3f, pingCol);
            }
        }

        public static Color PingColor(int kind)
        {
            if (kind == 2) return new Color(1f, 0.25f, 0.22f);      // Cảnh báo nguy hiểm (đỏ)
            if (kind == 3) return new Color(0.28f, 0.78f, 1f);      // Cần hỗ trợ (xanh biển)
            if (kind == 4) return new Color(1f, 0.86f, 0.22f);      // Kẻ địch biến mất (vàng)
            return new Color(0.25f, 0.96f, 0.78f);                  // Đang tới (xanh ngọc)
        }

        private void DrawFountain(Painter2D painter, Rect rect, Team team)
        {
            Vec2 center = MapLayout.FountainOf(team);
            Color color = Enemy;
            if ((byte)team == myTeam)
            {
                color = Ally;
            }
            Vector2 point = ToCanvas(rect, center.X, center.Y);
            float radius = WorldScale.ToMeters(MapLayout.FountainRadius) / SideMeters * rect.width;
            Circle(painter, point, radius, new Color(color.r, color.g, color.b, 0.35f));
        }

        /// <summary>
        /// Tọa độ luật chơi sang tọa độ khung vẽ: đổi sang mét của thế giới (đường giữa chéo 45 độ) rồi trải trên ảnh nhìn từ trên xuống.
        /// Cả hai phe thấy cùng một hướng.
        /// </summary>
        private static Vector2 ToCanvas(Rect rect, float x, float y)
        {
            Vector3 offset = WorldScale.ToWorld(x, y) - WorldScale.LaneOrigin;
            float u = (offset.x - WorldMinX) / SideMeters;
            float v = (WorldMaxZ - offset.z) / SideMeters;
            float px = Mathf.Clamp(u * rect.width, 8f, rect.width - 8f);
            float py = Mathf.Clamp(v * rect.height, 8f, rect.height - 8f);
            return new Vector2(px, py);
        }

        private static Vector2 FromCanvas(Rect rect, Vector2 localPos)
        {
            float u = Mathf.Clamp01(localPos.x / Mathf.Max(1f, rect.width));
            float v = Mathf.Clamp01(localPos.y / Mathf.Max(1f, rect.height));
            float wx = WorldScale.LaneOrigin.x + WorldMinX + u * SideMeters;
            float wz = WorldScale.LaneOrigin.z + WorldMaxZ - v * SideMeters;
            return WorldScale.ToSimulation(new Vector3(wx, 0f, wz));
        }

        private void OnCanvasPointerDown(PointerDownEvent evt)
        {
            Rect rect = canvas.contentRect;
            if (rect.width <= 1f || rect.height <= 1f) return;
            Vector2 sim = FromCanvas(rect, evt.localPosition);
            if (evt.button == 0)
            {
                isDraggingCamera = true;
                canvas.CapturePointer(evt.pointerId);
                if (CameraPanRequested != null) CameraPanRequested(sim.x, sim.y);
                evt.StopPropagation();
            }
            else if (evt.button == 1)
            {
                if (MoveOrderRequested != null) MoveOrderRequested(sim.x, sim.y);
                evt.StopPropagation();
            }
        }

        private void OnCanvasPointerMove(PointerMoveEvent evt)
        {
            if (!isDraggingCamera) return;
            Rect rect = canvas.contentRect;
            if (rect.width <= 1f || rect.height <= 1f) return;
            Vector2 sim = FromCanvas(rect, evt.localPosition);
            if (CameraPanRequested != null) CameraPanRequested(sim.x, sim.y);
            evt.StopPropagation();
        }

        private void OnCanvasPointerUp(PointerUpEvent evt)
        {
            if (isDraggingCamera && evt.button == 0)
            {
                isDraggingCamera = false;
                if (canvas.HasPointerCapture(evt.pointerId))
                {
                    canvas.ReleasePointer(evt.pointerId);
                }
                evt.StopPropagation();
            }
        }

        private static void FillRect(Painter2D painter, Rect bounds, Rect area, Color color)
        {
            float left = Mathf.Max(area.xMin, 0f);
            float top = Mathf.Max(area.yMin, 0f);
            float right = Mathf.Min(area.xMax, bounds.width);
            float bottom = Mathf.Min(area.yMax, bounds.height);
            if (right <= left || bottom <= top)
            {
                return;
            }
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left, top));
            painter.LineTo(new Vector2(right, top));
            painter.LineTo(new Vector2(right, bottom));
            painter.LineTo(new Vector2(left, bottom));
            painter.ClosePath();
            painter.Fill();
        }

        private static void StrokeRect(Painter2D painter, Rect area, Color color)
        {
            painter.strokeColor = color;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(area.xMin, area.yMin));
            painter.LineTo(new Vector2(area.xMax, area.yMin));
            painter.LineTo(new Vector2(area.xMax, area.yMax));
            painter.LineTo(new Vector2(area.xMin, area.yMax));
            painter.ClosePath();
            painter.Stroke();
        }

        private static void Circle(Painter2D painter, Vector2 center, float radius, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
