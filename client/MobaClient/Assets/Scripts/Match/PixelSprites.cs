using System.Collections.Generic;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Sprite pixel art của trận. Lee Sin (bản cổ điển bịt mắt đỏ, khung đá gối làm khung chiêu), Yasuo và Zed (tranh pixel ký "PZ", dựng bằng
    /// tools/art/build-champions.py), hai trụ và sáu loại lính (cận chiến, pháp sư,
    /// pháo, mỗi loại hai phe) lấy nguyên từ tranh mẫu của người dùng (xem <see cref="PixelArt"/>; lính cắt từ bản đồ pixel Summoner's Rift bằng
    /// tools/art/extract-minions.py, bốn khung đứng/đi/đánh dựng từ một tư thế). Mắt cắm do dự án tự vẽ bằng mã vì chưa có tranh mẫu; lính, võ tăng
    /// tự vẽ là hình dự phòng khi thiếu tranh. Mọi sprite nhìn thẳng; mỗi loại có vài khung để chạy hoạt ảnh. Texture tạo một lần rồi dùng lại.
    /// Một điểm ảnh bằng 1/20 mét.
    /// </summary>
    public static class PixelSprites
    {
        public const float PixelsPerMeter = 20f;

        // Khung của tướng.
        public const int ChampionIdleA = 0;
        public const int ChampionIdleB = 1;
        public const int ChampionWalkA = 2;
        public const int ChampionWalkB = 3;
        public const int ChampionAttack = 4;
        public const int ChampionCast = 5;
        public const int ChampionFrames = 6;

        // Khung của lính: đứng, đi A, đi B, đánh.
        public const int MinionIdle = 0;
        public const int MinionWalkA = 1;
        public const int MinionWalkB = 2;
        public const int MinionAttack = 3;
        public const int MinionFrames = 4;

        private static readonly Color32 Outline = new Color32(22, 18, 30, 255);
        private static readonly Color32 Skin = new Color32(222, 176, 132, 255);
        private static readonly Color32 SkinShade = new Color32(184, 134, 98, 255);
        private static readonly Color32 Cloth = new Color32(54, 60, 80, 255);
        private static readonly Color32 ClothShade = new Color32(36, 40, 58, 255);
        private static readonly Color32 Wrap = new Color32(232, 224, 200, 255);
        private static readonly Color32 Band = new Color32(176, 36, 40, 255);
        private static readonly Color32 BandDark = new Color32(118, 24, 28, 255);
        private static readonly Color32 Steel = new Color32(150, 158, 172, 255);
        private static readonly Color32 SteelDark = new Color32(96, 102, 118, 255);
        private static readonly Color32 Wood = new Color32(122, 86, 52, 255);
        private static readonly Color32 WoodDark = new Color32(82, 56, 34, 255);
        private static readonly Color32 Stone = new Color32(150, 146, 152, 255);
        private static readonly Color32 StoneLight = new Color32(190, 186, 190, 255);
        private static readonly Color32 StoneDark = new Color32(98, 94, 106, 255);

        private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>Màu chính, tối và sáng của phe để tô đai lưng, khiên, áo choàng, pha lê.</summary>
        private static void TeamColors(Team team, out Color32 main, out Color32 dark, out Color32 light)
        {
            if (team == Team.Red)
            {
                main = new Color32(224, 70, 60, 255);
                dark = new Color32(132, 30, 34, 255);
                light = new Color32(255, 160, 130, 255);
                return;
            }
            main = new Color32(60, 124, 232, 255);
            dark = new Color32(30, 60, 140, 255);
            light = new Color32(150, 200, 255, 255);
        }

        private static readonly Dictionary<string, ChampionLook> looks = new Dictionary<string, ChampionLook>();
        private static PixelSheets.SpriteInfo towerInfo;
        private static readonly Dictionary<string, DirectionalSheet> minionSheets = new Dictionary<string, DirectionalSheet>();

        /// <summary>
        /// Hình của một tướng: Lee Sin dùng tranh pixel gốc (không đổi theo phe; vòng dưới chân và thanh máu mang màu phe),
        /// thiếu tranh thì dùng võ tăng tự vẽ đổi màu theo phe.
        /// </summary>
        public static ChampionLook Champion(ChampionId champion, Team team)
        {
            string key = (int)champion + "|" + (int)team;
            ChampionLook look;
            if (looks.TryGetValue(key, out look) && look != null && look.Frames[0] != null)
            {
                return look;
            }

            look = null;
            // Ưu tiên tờ khung 3D nhiều hướng (kết xuất từ Blender, tools/blender); thiếu thì dùng tranh pixel cũ.
            if (champion == ChampionId.LeeSin)
            {
                look = SheetLook("leesin", 4f);
                if (look == null)
                {
                    look = ArtLook("leesin", 2, 1.6f, true);
                }
            }
            else if (champion == ChampionId.Yasuo)
            {
                look = SheetLook("yasuo", 4f);
                if (look == null)
                {
                    look = ArtLook("yasuo", 2, 1.6f, false);
                }
            }
            else if (champion == ChampionId.Zed)
            {
                look = SheetLook("zed", 4f);
                if (look == null)
                {
                    // Hoạt ảnh đứng yên của Zed là vòng lặp sáu khung của video gốc (thân nghiêng ngang, bàn chân đứng yên), khoảng 10 khung hình mỗi giây.
                    look = ArtLook("zed", 6, 10f, true);
                }
            }
            if (look == null)
            {
                look = MonkLook(team);
            }
            looks[key] = look;
            return look;
        }

        /// <summary>
        /// Bộ khung từ tranh gốc: idle_00.., walk_0 và walk_1, attack, cast, và nếu có thì attack_mirror, cast_mirror (bản lật gương cho lúc quay mặt
        /// ngược với tranh). artFacesRight cho biết tranh đánh và dùng chiêu gốc quay sang phải hay sang trái. Thiếu tranh bắt buộc thì trả về null.
        /// </summary>
        private static ChampionLook ArtLook(string prefix, int idleCount, float idleFps, bool artFacesRight)
        {
            List<Texture2D> frames = new List<Texture2D>();
            for (int index = 0; index < idleCount; index++)
            {
                frames.Add(PixelArt.Get(prefix + "_idle_" + index.ToString("00")));
            }
            frames.Add(PixelArt.Get(prefix + "_walk_0"));
            frames.Add(PixelArt.Get(prefix + "_walk_1"));
            frames.Add(PixelArt.Get(prefix + "_attack"));
            frames.Add(PixelArt.Get(prefix + "_cast"));
            foreach (Texture2D frame in frames)
            {
                if (frame == null)
                {
                    return null;
                }
            }

            ChampionLook look = new ChampionLook();
            look.Frames = frames.ToArray();
            look.IdleStart = 0;
            look.IdleCount = idleCount;
            look.IdleFps = idleFps;
            look.WalkStart = idleCount;
            look.WalkCount = 2;
            look.Attack = idleCount + 2;
            look.Cast = idleCount + 3;
            look.ArtFacesRight = artFacesRight;

            Texture2D attackMirror = PixelArt.Get(prefix + "_attack_mirror");
            Texture2D castMirror = PixelArt.Get(prefix + "_cast_mirror");
            if (attackMirror != null && castMirror != null)
            {
                List<Texture2D> all = new List<Texture2D>(look.Frames);
                look.AttackMirror = all.Count;
                all.Add(attackMirror);
                look.CastMirror = all.Count;
                all.Add(castMirror);
                look.Frames = all.ToArray();
            }
            return look;
        }

        /// <summary>Hình tướng từ tờ khung 3D nhiều hướng; thiếu tờ khung thì trả về null.</summary>
        private static ChampionLook SheetLook(string prefix, float idleFps)
        {
            DirectionalSheet sheet = PixelSheets.Load(prefix);
            if (sheet == null)
            {
                return null;
            }
            ChampionLook look = new ChampionLook();
            look.Sheet = sheet;
            look.Frames = new Texture2D[] { sheet.Frames[0][0] };
            look.IdleStart = 0;
            look.IdleCount = sheet.IdleCount;
            look.IdleFps = idleFps;
            return look;
        }

        /// <summary>
        /// Tờ khung 3D nhiều hướng của một loại lính (minion_&lt;xanh|đỏ&gt;_&lt;loại&gt;_sheet, kết xuất từ Blender: đứng 2, đi 4, đánh 3);
        /// thiếu tờ khung thì trả về null để dùng bốn khung tranh pixel cũ.
        /// </summary>
        public static DirectionalSheet MinionSheet(MinionType type, Team team)
        {
            string kind = "melee";
            if (type == MinionType.Caster)
            {
                kind = "caster";
            }
            else if (type == MinionType.Cannon)
            {
                kind = "cannon";
            }
            string side = "blue";
            if (team == Team.Red)
            {
                side = "red";
            }
            string key = "minion_" + side + "_" + kind;
            DirectionalSheet sheet;
            if (minionSheets.TryGetValue(key, out sheet))
            {
                return sheet;
            }
            sheet = PixelSheets.Load(key);
            minionSheets[key] = sheet;
            return sheet;
        }

        private static PixelSheets.SpriteInfo TowerInfo
        {
            get
            {
                if (towerInfo == null)
                {
                    towerInfo = PixelSheets.LoadInfo("tower_info");
                }
                return towerInfo;
            }
        }

        /// <summary>Pivot (điểm ảnh từ hàng đáy khung lên chân tâm trụ) của sprite trụ vẽ 3D chếch; 0 nếu dùng tranh có chân ở hàng đáy.</summary>
        public static int TowerPivot
        {
            get { return TowerInfo.pivot; }
        }

        /// <summary>Điểm đạn trụ bay ra (tâm tinh thể), điểm ảnh sang phải so với chân tâm trụ.</summary>
        public static int TowerShotX
        {
            get { return TowerInfo.shotX; }
        }

        /// <summary>Điểm đạn trụ bay ra, điểm ảnh lên trên so với chân tâm trụ; 0 nếu tranh không khai báo.</summary>
        public static int TowerShotY
        {
            get { return TowerInfo.shotY; }
        }

        private static ChampionLook MonkLook(Team team)
        {
            Texture2D[] frames = new Texture2D[ChampionFrames];
            for (int frame = 0; frame < ChampionFrames; frame++)
            {
                frames[frame] = Cached("champion", team, 0, frame, delegate { return PaintMonk(team, frame); });
            }

            ChampionLook look = new ChampionLook();
            look.Frames = frames;
            look.IdleStart = ChampionIdleA;
            look.IdleCount = 2;
            look.IdleFps = 1.6f;
            look.WalkStart = ChampionWalkA;
            look.WalkCount = 2;
            look.Attack = ChampionAttack;
            look.Cast = ChampionCast;
            return look;
        }

        /// <summary>
        /// Bốn khung của một loại lính: tranh gốc cắt từ bản đồ pixel của người dùng (minion_xanh/đỏ_loại_0 đến 3); thiếu tranh thì dùng lính
        /// tự vẽ bên dưới.
        /// </summary>
        public static Texture2D[] Minion(MinionType type, Team team)
        {
            string kind = "melee";
            if (type == MinionType.Caster)
            {
                kind = "caster";
            }
            else if (type == MinionType.Cannon)
            {
                kind = "cannon";
            }
            string side = "blue";
            if (team == Team.Red)
            {
                side = "red";
            }
            Texture2D[] art = PixelArt.Frames("minion_" + side + "_" + kind + "_", MinionFrames, 1);
            if (art != null)
            {
                return art;
            }

            Texture2D[] frames = new Texture2D[MinionFrames];
            for (int frame = 0; frame < MinionFrames; frame++)
            {
                if (type == MinionType.Caster)
                {
                    frames[frame] = Cached("caster", team, 0, frame, delegate { return PaintCaster(team, frame); });
                }
                else if (type == MinionType.Cannon)
                {
                    frames[frame] = Cached("cannon", team, 0, frame, delegate { return PaintCannon(team, frame); });
                }
                else
                {
                    frames[frame] = Cached("melee", team, 0, frame, delegate { return PaintMelee(team, frame); });
                }
            }
            return frames;
        }

        /// <summary>Trụ: tranh gốc của bản đồ pixel (trụ đá xanh có búa pha lê, trụ đá đỏ có cờ pha lê); thiếu tranh thì dùng trụ tự vẽ.</summary>
        public static Texture2D[] Tower(Team team)
        {
            Texture2D art = PixelArt.Get(team == Team.Red ? "tower_red" : "tower_blue");
            if (art != null)
            {
                return new Texture2D[] { art };
            }
            return new Texture2D[] { Cached("tower", team, 0, 0, delegate { return PaintTower(team); }) };
        }

        public static Texture2D[] Ward()
        {
            return new Texture2D[] { Cached("ward", Team.Blue, 0, 0, delegate { return PaintWard(); }) };
        }

        private delegate Texture2D Painter();

        private static Texture2D Cached(string kind, Team team, int variant, int frame, Painter painter)
        {
            string key = kind + "|" + (int)team + "|" + variant + "|" + frame;
            Texture2D texture;
            if (!cache.TryGetValue(key, out texture) || texture == null)
            {
                texture = painter();
                cache[key] = texture;
            }
            return texture;
        }

        // ----- Võ tăng -----

        /// <summary>
        /// Tướng: võ tăng đầu trọc bịt mắt bằng dải đỏ, ngực trần quấn vải chéo, quần xám, đai lưng màu phe, quấn cổ tay trắng.
        /// Khung 0-1 đứng (nhún), 2-3 chạy (nhấc chân luân phiên), 4 đấm, 5 giơ hai tay dùng chiêu.
        /// </summary>
        private static Texture2D PaintMonk(Team team, int frame)
        {
            Color32 teamMain;
            Color32 teamDark;
            Color32 teamLight;
            TeamColors(team, out teamMain, out teamDark, out teamLight);

            PixelCanvas canvas = new PixelCanvas(32, 46);
            int bob = 0;
            if (frame == ChampionIdleB)
            {
                bob = -1;
            }
            int liftLeft = 0;
            int liftRight = 0;
            if (frame == ChampionWalkA)
            {
                liftLeft = 3;
            }
            else if (frame == ChampionWalkB)
            {
                liftRight = 3;
            }

            // Chân và bàn chân.
            canvas.Rect(11, 4 + liftLeft, 5, 14 - liftLeft, Cloth);
            canvas.Rect(17, 4 + liftRight, 5, 14 - liftRight, Cloth);
            canvas.Rect(15, 4 + liftLeft, 1, 14 - liftLeft, ClothShade);
            canvas.Rect(17, 4 + liftRight, 1, 14 - liftRight, ClothShade);
            canvas.Rect(10, 1 + liftLeft, 6, 3, Skin);
            canvas.Rect(16, 1 + liftRight, 6, 3, Skin);
            canvas.Rect(10, 1 + liftLeft, 6, 1, SkinShade);
            canvas.Rect(16, 1 + liftRight, 6, 1, SkinShade);

            // Hông, đai lưng màu phe và dải buộc thả xuống.
            canvas.Rect(10, 17, 12, 3, Cloth);
            canvas.Rect(10, 18, 12, 2, teamMain);
            canvas.Rect(10, 18, 12, 1, teamDark);
            canvas.Rect(21, 13, 3, 6, teamMain);
            canvas.Rect(23, 13, 1, 6, teamDark);

            // Thân trần, vải quấn chéo ngực.
            int torsoY = 20 + bob;
            canvas.Rect(9, torsoY, 14, 12, Skin);
            canvas.Rect(9, torsoY, 3, 12, SkinShade);
            canvas.Rect(15, torsoY + 6, 2, 1, SkinShade);
            canvas.Rect(15, torsoY + 2, 2, 1, SkinShade);
            canvas.Line(10, torsoY + 11, 21, torsoY + 2, Wrap);
            canvas.Line(10, torsoY + 10, 21, torsoY + 1, Wrap);
            canvas.Line(11, torsoY + 10, 21, torsoY + 2, PixelCanvas.Shade(Wrap, 0.85f));

            // Vai và hai tay.
            canvas.Ellipse(8f, torsoY + 10f, 3f, 3f, Skin);
            canvas.Ellipse(24f, torsoY + 10f, 3f, 3f, Skin);
            if (frame == ChampionAttack)
            {
                canvas.Rect(5, torsoY + 1, 3, 10, Skin);
                canvas.Rect(5, torsoY + 1, 3, 3, Wrap);
                canvas.Rect(24, torsoY + 5, 3, 6, Skin);
                canvas.Rect(24, torsoY + 5, 3, 2, Wrap);
                canvas.Rect(24, torsoY + 11, 5, 5, Skin);
                canvas.Rect(24, torsoY + 11, 5, 1, SkinShade);
                canvas.Set(29, torsoY + 13, teamLight);
                canvas.Set(30, torsoY + 14, teamLight);
            }
            else if (frame == ChampionCast)
            {
                canvas.Rect(5, torsoY + 8, 3, 10, Skin);
                canvas.Rect(5, torsoY + 8, 3, 3, Wrap);
                canvas.Rect(24, torsoY + 8, 3, 10, Skin);
                canvas.Rect(24, torsoY + 8, 3, 3, Wrap);
                canvas.Rect(4, torsoY + 18, 5, 4, Skin);
                canvas.Rect(23, torsoY + 18, 5, 4, Skin);
                canvas.Set(6, torsoY + 24, teamLight);
                canvas.Set(25, torsoY + 24, teamLight);
            }
            else
            {
                canvas.Rect(5, torsoY - 1, 3, 11, Skin);
                canvas.Rect(5, torsoY - 1, 3, 3, Wrap);
                canvas.Rect(5, torsoY - 4, 3, 3, SkinShade);
                canvas.Rect(24, torsoY - 1, 3, 11, Skin);
                canvas.Rect(24, torsoY - 1, 3, 3, Wrap);
                canvas.Rect(24, torsoY - 4, 3, 3, SkinShade);
            }

            // Đầu trọc, dải bịt mắt, miệng.
            canvas.Rect(14, torsoY + 12, 4, 2, SkinShade);
            canvas.Ellipse(16f, torsoY + 17f, 5.5f, 6f, Skin);
            canvas.Rect(10, torsoY + 16, 12, 3, Band);
            canvas.Rect(10, torsoY + 16, 12, 1, BandDark);
            canvas.Rect(22, torsoY + 16, 2, 3, BandDark);
            canvas.Set(24, torsoY + 15, Band);
            canvas.Set(25, torsoY + 14, BandDark);
            canvas.Set(10, torsoY + 17, SkinShade);
            canvas.Set(16, torsoY + 14, SkinShade);
            canvas.Rect(15, torsoY + 13, 2, 1, SkinShade);
            canvas.Set(14, torsoY + 21, PixelCanvas.Shade(Skin, 1.12f));
            canvas.Set(15, torsoY + 22, PixelCanvas.Shade(Skin, 1.12f));

            canvas.Outline(Outline);
            return canvas.ToTexture("champion-" + frame);
        }

        // ----- Lính -----

        /// <summary>Lính cận chiến: mũ sắt có mào và khe nhìn, áo choàng màu phe, khiên tròn bên trái, chùy bên phải.</summary>
        private static Texture2D PaintMelee(Team team, int frame)
        {
            Color32 teamMain;
            Color32 teamDark;
            Color32 teamLight;
            TeamColors(team, out teamMain, out teamDark, out teamLight);

            PixelCanvas canvas = new PixelCanvas(24, 26);
            int liftLeft = 0;
            int liftRight = 0;
            if (frame == MinionWalkA)
            {
                liftLeft = 2;
            }
            else if (frame == MinionWalkB)
            {
                liftRight = 2;
            }

            canvas.Rect(7, 2 + liftLeft, 4, 3, SteelDark);
            canvas.Rect(13, 2 + liftRight, 4, 3, SteelDark);
            canvas.Rect(6, 5, 12, 9, teamMain);
            canvas.Rect(6, 5, 4, 9, teamDark);
            canvas.Rect(6, 5, 12, 2, teamDark);
            canvas.Rect(6, 11, 12, 1, teamLight);

            // Mũ sắt, khe nhìn tối, mào màu phe.
            canvas.Ellipse(12f, 17f, 5f, 5f, Steel);
            canvas.Rect(7, 14, 10, 3, Steel);
            canvas.Rect(8, 16, 8, 2, new Color32(26, 24, 34, 255));
            canvas.Rect(7, 20, 3, 1, PixelCanvas.Shade(Steel, 1.2f));
            canvas.Rect(11, 21, 2, 3, teamMain);

            // Khiên tròn bên trái.
            canvas.Ellipse(5f, 10f, 4f, 5f, Steel);
            canvas.Ellipse(5f, 10f, 2f, 3f, teamMain);
            canvas.Set(5, 10, teamLight);

            // Chùy bên phải: giơ cao khi đánh.
            if (frame == MinionAttack)
            {
                canvas.Rect(19, 11, 2, 9, Wood);
                canvas.Rect(18, 20, 4, 4, SteelDark);
            }
            else
            {
                canvas.Rect(19, 6, 2, 8, Wood);
                canvas.Rect(18, 14, 4, 3, SteelDark);
            }

            canvas.Outline(Outline);
            return canvas.ToTexture("melee-" + frame);
        }

        /// <summary>Lính phép: áo choàng dài có mũ trùm, mặt tối hai mắt sáng, trượng có quả cầu phép phát sáng.</summary>
        private static Texture2D PaintCaster(Team team, int frame)
        {
            Color32 teamMain;
            Color32 teamDark;
            Color32 teamLight;
            TeamColors(team, out teamMain, out teamDark, out teamLight);

            PixelCanvas canvas = new PixelCanvas(24, 28);
            int bob = 0;
            if (frame == MinionWalkA)
            {
                bob = 1;
            }
            canvas.Rect(5, 2 + bob, 12, 12, teamMain);
            canvas.Rect(5, 2 + bob, 4, 12, teamDark);
            canvas.Rect(5, 2 + bob, 12, 2, teamDark);
            canvas.Rect(8, 6 + bob, 6, 1, teamLight);
            canvas.Ellipse(11f, 17f + bob, 5.5f, 5.5f, teamDark);
            canvas.Ellipse(11f, 16f + bob, 3.6f, 3.2f, new Color32(20, 18, 28, 255));
            canvas.Set(9, 16 + bob, teamLight);
            canvas.Set(13, 16 + bob, teamLight);

            canvas.Rect(18, 3, 1, 17, Wood);
            Color32 orb = teamLight;
            int orbRadius = 2;
            if (frame == MinionAttack)
            {
                orb = new Color32(255, 240, 160, 255);
                orbRadius = 3;
            }
            canvas.Ellipse(18.5f, 21f, orbRadius, orbRadius, orb);
            canvas.Set(18, 22, new Color32(255, 255, 255, 255));

            canvas.Outline(Outline);
            return canvas.ToTexture("caster-" + frame);
        }

        /// <summary>Xe pháo: thùng gỗ có đai sắt, hai bánh xe, nòng pháo chếch lên, cờ màu phe; giật lùi và lóe lửa khi bắn.</summary>
        private static Texture2D PaintCannon(Team team, int frame)
        {
            Color32 teamMain;
            Color32 teamDark;
            Color32 teamLight;
            TeamColors(team, out teamMain, out teamDark, out teamLight);

            PixelCanvas canvas = new PixelCanvas(36, 24);
            int recoil = 0;
            if (frame == MinionAttack)
            {
                recoil = -2;
            }
            int bob = 0;
            if (frame == MinionWalkA)
            {
                bob = 1;
            }

            canvas.Rect(4, 6 + bob, 28, 7, Wood);
            canvas.Rect(4, 6 + bob, 28, 2, WoodDark);
            canvas.Rect(4, 10 + bob, 28, 1, SteelDark);
            canvas.Rect(6, 11 + bob, 2, 2, Steel);
            canvas.Rect(26, 11 + bob, 2, 2, Steel);

            // Nòng pháo chếch lên phía trước (bên phải).
            for (int step = 0; step < 7; step++)
            {
                canvas.Rect(18 + step + recoil, 12 + bob + step / 2, 6, 5, Steel);
            }
            canvas.Rect(23 + recoil, 15 + bob, 8, 5, SteelDark);
            canvas.Rect(30 + recoil, 16 + bob, 2, 3, new Color32(24, 22, 30, 255));
            if (frame == MinionAttack)
            {
                canvas.Ellipse(34f, 18f, 2f, 2f, new Color32(255, 220, 110, 255));
            }

            // Hai bánh xe.
            canvas.Ellipse(9f, 5f, 4.5f, 4.5f, WoodDark);
            canvas.Ellipse(9f, 5f, 2f, 2f, Steel);
            canvas.Ellipse(26f, 5f, 4.5f, 4.5f, WoodDark);
            canvas.Ellipse(26f, 5f, 2f, 2f, Steel);

            // Cờ màu phe cắm sau thùng.
            canvas.Rect(7, 13 + bob, 1, 8, WoodDark);
            canvas.Rect(8, 16 + bob, 5, 4, teamMain);
            canvas.Rect(8, 16 + bob, 5, 1, teamLight);

            canvas.Outline(Outline);
            return canvas.ToTexture("cannon-" + frame);
        }

        // ----- Trụ -----

        /// <summary>Trụ: chân đá rộng, thân thu nhỏ dần có đai màu phe, đài đá trên đỉnh nâng viên pha lê kim cương màu phe.</summary>
        private static Texture2D PaintTower(Team team)
        {
            Color32 teamMain;
            Color32 teamDark;
            Color32 teamLight;
            TeamColors(team, out teamMain, out teamDark, out teamLight);

            PixelCanvas canvas = new PixelCanvas(40, 100);
            int centerX = 20;

            // Chân trụ.
            canvas.Rect(4, 0, 32, 10, Stone);
            canvas.Rect(4, 0, 32, 2, StoneDark);
            canvas.Rect(4, 8, 32, 2, StoneLight);
            for (int brick = 4; brick < 36; brick += 8)
            {
                canvas.Rect(brick, 2, 1, 6, StoneDark);
            }

            // Thân thu nhỏ dần từ rộng 26 xuống rộng 18.
            for (int y = 10; y < 66; y++)
            {
                float progress = (y - 10) / 56f;
                int bodyWidth = Mathf.RoundToInt(Mathf.Lerp(26f, 18f, progress));
                int left = centerX - bodyWidth / 2;
                canvas.Rect(left, y, bodyWidth, 1, Stone);
                canvas.Set(left, y, StoneLight);
                canvas.Rect(left + bodyWidth - 4, y, 4, 1, StoneDark);
                if (y % 10 == 0)
                {
                    canvas.Rect(left, y, bodyWidth, 1, StoneDark);
                }
                if (y % 14 >= 5 && y % 14 <= 7)
                {
                    canvas.Rect(left, y, bodyWidth, 1, teamMain);
                }
            }
            canvas.Rect(centerX - 2, 30, 4, 7, new Color32(24, 22, 34, 255));
            canvas.Rect(centerX - 2, 46, 4, 6, new Color32(24, 22, 34, 255));

            // Đài đỡ pha lê.
            canvas.Rect(8, 66, 24, 5, StoneDark);
            canvas.Rect(6, 71, 28, 3, Stone);
            canvas.Rect(6, 73, 28, 1, StoneLight);
            canvas.Rect(8, 74, 2, 5, Stone);
            canvas.Rect(30, 74, 2, 5, Stone);

            // Pha lê kim cương.
            for (int row = 0; row < 18; row++)
            {
                int crystalWidth = Mathf.RoundToInt(9f * (1f - Mathf.Abs(row - 9f) / 9f)) * 2;
                if (crystalWidth < 2)
                {
                    crystalWidth = 2;
                }
                canvas.Rect(centerX - crystalWidth / 2, 76 + row, crystalWidth, 1, teamMain);
                canvas.Rect(centerX - crystalWidth / 2, 76 + row, Mathf.Max(1, crystalWidth / 3), 1, teamLight);
                canvas.Set(centerX + crystalWidth / 2 - 1, 76 + row, teamDark);
            }
            canvas.Set(centerX - 3, 88, new Color32(255, 255, 255, 255));
            canvas.Set(centerX - 2, 89, new Color32(255, 255, 255, 255));

            canvas.Outline(Outline);
            return canvas.ToTexture("tower");
        }

        // ----- Mắt cắm -----

        private static Texture2D PaintWard()
        {
            PixelCanvas canvas = new PixelCanvas(14, 14);
            canvas.Ellipse(7f, 7f, 5f, 5f, new Color32(88, 214, 120, 255));
            canvas.Ellipse(7f, 7f, 3.2f, 3.2f, new Color32(220, 255, 230, 255));
            canvas.Rect(6, 6, 2, 2, new Color32(24, 40, 30, 255));
            canvas.Outline(Outline);
            return canvas.ToTexture("ward");
        }
    }
}
