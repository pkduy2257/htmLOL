using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Bộ khung hình hiệu ứng pixel art do dự án tự vẽ bằng mã, học cách làm hiệu ứng 2D pixel art: mỗi khung là một hình khác hẳn
    /// (không nội suy mượt, chạy ở 10 khung mỗi giây), mỗi hiệu ứng chỉ 3 đến 4 màu cứng (tối, chính, sáng, trắng), nét một đến hai điểm ảnh
    /// với đầu nhọn răng cưa, vệt mờ bằng rải điểm (dither) thay cho nửa trong suốt, vòng dưới chân vẽ thành elip dẹt như nhìn từ trên xuống.
    /// Mỗi hàm trả về mảng khung; texture lưu một lần theo (loại, kích thước, màu).
    /// </summary>
    public static class PixelFxSheets
    {
        public const float FramesPerSecond = 10f;

        private static readonly Dictionary<string, Texture2D[]> cache = new Dictionary<string, Texture2D[]>();
        private static readonly Dictionary<string, Texture2D> riotVfxCache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Loads an authentic Riot champion VFX particle texture extracted directly from local WAD files
        /// (Resources/VfxRiot/&lt;name&gt;.bytes) with trilinear filtering and anisotropy.
        /// </summary>
        public static Texture2D LoadRiotVfx(string resourceName, string textureName, TextureWrapMode wrapMode = TextureWrapMode.Clamp)
        {
            string key = resourceName + "|" + (int)wrapMode;
            Texture2D cached;
            if (riotVfxCache.TryGetValue(key, out cached))
            {
                return cached;
            }
            TextAsset asset = Resources.Load<TextAsset>("VfxRiot/" + resourceName);
            if (asset == null || asset.bytes == null || asset.bytes.Length == 0)
            {
                riotVfxCache[key] = null;
                return null;
            }
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.name = textureName;
            if (!ImageConversion.LoadImage(tex, asset.bytes, false))
            {
                Object.Destroy(tex);
                riotVfxCache[key] = null;
                return null;
            }
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.mipMapBias = -0.15f;
            tex.wrapMode = wrapMode;
            tex.Apply(true, true);
            riotVfxCache[key] = tex;
            return tex;
        }

        public static Texture2D[] RiotLeeSinQMark()
        {
            Texture2D tex = LoadRiotVfx("riot_leesin_q_mark", "hd6_riot_lsqmark");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotLeeSinEDragon()
        {
            Texture2D tex = LoadRiotVfx("riot_leesin_e_dragon", "hd3_riot_lsedragon");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotRingAura()
        {
            Texture2D tex = LoadRiotVfx("riot_ring_aura", "hd4_riot_ring");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D RiotYasuoWindWall()
        {
            return LoadRiotVfx("riot_yasuo_windwall", "riot_yasuo_windwall", TextureWrapMode.Repeat);
        }

        public static Texture2D[] RiotYasuoQSword()
        {
            Texture2D tex = LoadRiotVfx("riot_yasuo_q_sword", "hd3_riot_yaq");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotYasuoTornadoBlast()
        {
            Texture2D tex = LoadRiotVfx("riot_yasuo_tornado_blast", "hd4_riot_yatorn");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotZedERing()
        {
            Texture2D tex = LoadRiotVfx("riot_zed_e_ring", "hd3_riot_zeder");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotZedRMark()
        {
            Texture2D tex = LoadRiotVfx("riot_zed_r_mark", "hd5_riot_zedrmark");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotZedShadowWisp()
        {
            Texture2D tex = LoadRiotVfx("riot_zed_shadow_wisp", "hd4_riot_zedwisp");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D RiotWeaponSwing(Moba.Simulation.ChampionId champion)
        {
            if (champion == Moba.Simulation.ChampionId.Yasuo) return LoadRiotVfx("riot_yasuo_aa_swing", "hd5_riot_yas_swing");
            if (champion == Moba.Simulation.ChampionId.Zed) return LoadRiotVfx("riot_zed_aa_swing", "hd5_riot_zed_swing");
            if (champion == Moba.Simulation.ChampionId.LeeSin) return LoadRiotVfx("riot_leesin_aa_swing", "hd5_riot_ls_swing");
            return null;
        }

        public static Texture2D[] RiotWeaponHit(Moba.Simulation.ChampionId champion)
        {
            Texture2D tex = null;
            if (champion == Moba.Simulation.ChampionId.Yasuo) tex = LoadRiotVfx("riot_yasuo_aa_hit", "hd5_riot_yas_hit");
            else if (champion == Moba.Simulation.ChampionId.Zed) tex = LoadRiotVfx("riot_zed_aa_hit", "hd5_riot_zed_hit");
            else if (champion == Moba.Simulation.ChampionId.LeeSin) tex = LoadRiotVfx("riot_leesin_aa_hit", "hd5_riot_ls_hit");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotWeaponCrit(Moba.Simulation.ChampionId champion)
        {
            Texture2D tex = null;
            if (champion == Moba.Simulation.ChampionId.Yasuo) tex = LoadRiotVfx("riot_yasuo_crit", "hd5_riot_yas_crit");
            else if (champion == Moba.Simulation.ChampionId.Zed) tex = LoadRiotVfx("riot_zed_crit", "hd5_riot_zed_crit");
            else if (champion == Moba.Simulation.ChampionId.LeeSin) tex = LoadRiotVfx("riot_leesin_crit", "hd5_riot_ls_crit");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotZedPassive()
        {
            Texture2D tex = LoadRiotVfx("riot_zed_passive", "hd5_riot_zed_passive");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        public static Texture2D[] RiotMaterialHit(Moba.Client.Audio.SoundCues.TargetMaterial material)
        {
            Texture2D tex = null;
            if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Stone) tex = LoadRiotVfx("riot_mat_stone_hit", "hd8_mat_stone");
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Metal) tex = LoadRiotVfx("riot_mat_metal_hit", "hd8_mat_metal");
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Wood) tex = LoadRiotVfx("riot_mat_wood_hit", "hd8_mat_wood");
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Shield) tex = LoadRiotVfx("riot_mat_shield_hit", "hd8_mat_shield");
            return tex != null ? new Texture2D[] { tex } : null;
        }

        /// <summary>Loads authentic 384x384 Riot Rune/Keystone VFX texture extracted from Global.wad.client.</summary>
        public static Texture2D[] RiotRuneVfx(int runeId)
        {
            string res = null;
            if (runeId == Moba.Simulation.RuneCatalog.Electrocute) res = "riot_rune_electrocute";
            else if (runeId == Moba.Simulation.RuneCatalog.DarkHarvest) res = "riot_rune_dark_harvest";
            else if (runeId == Moba.Simulation.RuneCatalog.HailOfBlades) res = "riot_rune_hail_of_blades";
            else if (runeId == Moba.Simulation.RuneCatalog.Conqueror) res = "riot_rune_conqueror";
            else if (runeId == Moba.Simulation.RuneCatalog.LethalTempo) res = "riot_rune_lethal_tempo";
            else if (runeId == Moba.Simulation.RuneCatalog.PressTheAttack) res = "riot_rune_pta";
            else if (runeId == Moba.Simulation.RuneCatalog.FleetFootwork) res = "riot_rune_fleet";
            else if (runeId == Moba.Simulation.RuneCatalog.ArcaneComet) res = "riot_rune_comet";
            else if (runeId == Moba.Simulation.RuneCatalog.SummonAery) res = "riot_rune_aery";
            else if (runeId == Moba.Simulation.RuneCatalog.PhaseRush) res = "riot_rune_phase_rush";
            else if (runeId == Moba.Simulation.RuneCatalog.NullifyingOrb) res = "riot_rune_nullifying_orb";
            else if (runeId == Moba.Simulation.RuneCatalog.GraspOfTheUndying) res = "riot_rune_grasp";
            else if (runeId == Moba.Simulation.RuneCatalog.Aftershock) res = "riot_rune_aftershock";
            else if (runeId == Moba.Simulation.RuneCatalog.Demolish) res = "riot_rune_demolish";
            else if (runeId == Moba.Simulation.RuneCatalog.BonePlating) res = "riot_rune_bone_plating";
            else if (runeId == Moba.Simulation.RuneCatalog.FirstStrike) res = "riot_rune_first_strike";
            else if (runeId == Moba.Simulation.RuneCatalog.GlacialAugment) res = "riot_rune_glacial";
            else
            {
                Moba.Simulation.RuneDefinition def = Moba.Simulation.RuneCatalog.Find(runeId);
                if (def != null)
                {
                    if (def.TreeId == Moba.Simulation.RuneCatalog.Domination) res = "riot_rune_dark_harvest";
                    else if (def.TreeId == Moba.Simulation.RuneCatalog.Precision) res = "riot_rune_conqueror";
                    else if (def.TreeId == Moba.Simulation.RuneCatalog.Sorcery) res = "riot_rune_aery";
                    else if (def.TreeId == Moba.Simulation.RuneCatalog.Resolve) res = "riot_rune_grasp";
                    else res = "riot_rune_first_strike";
                }
            }
            if (string.IsNullOrEmpty(res))
            {
                return null;
            }
            Texture2D tex = LoadRiotVfx(res, "hd8_" + res);
            return tex != null ? new Texture2D[] { tex } : null;
        }

        [System.Serializable]
        private sealed class GameFxInfo
        {
            public int frames;
            public int fps;
        }

        /// <summary>
        /// Hiệu ứng gốc của LMHT cắt từ video kỹ năng chính thức (tools/lolextract/cut_vfx.py, auto_cut.py): tờ khung ngang Resources/PixelArt/fx_&lt;tên&gt;
        /// cùng tệp fx_&lt;tên&gt;_info.json ghi số khung. Thiếu tệp thì trả về null để nơi gọi dùng hiệu ứng tự vẽ.
        /// </summary>
        public static Texture2D[] GameFx(string name)
        {
            string key = "game|" + name;
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            frames = null;
            Texture2D sheet = PixelArt.Get("fx_" + name);
            TextAsset infoAsset = Resources.Load<TextAsset>("PixelArt/fx_" + name + "_info");
            if (sheet != null && infoAsset != null)
            {
                GameFxInfo info = JsonUtility.FromJson<GameFxInfo>(infoAsset.text);
                if (info != null && info.frames > 0)
                {
                    int width = sheet.width / info.frames;
                    frames = new Texture2D[info.frames];
                    for (int index = 0; index < info.frames; index++)
                    {
                        Texture2D frame = new Texture2D(width, sheet.height, TextureFormat.RGBA32, true);
                        frame.SetPixels(sheet.GetPixels(index * width, 0, width, sheet.height));
                        frame.Apply(true, false);
                        frame.filterMode = FilterMode.Trilinear;
                        frame.anisoLevel = 8;
                        frame.mipMapBias = -0.15f;
                        frame.wrapMode = TextureWrapMode.Clamp;
                        frames[index] = frame;
                    }
                }
            }
            cache[key] = frames;
            return frames;
        }

        /// <summary>Bảng màu bốn bậc của một hiệu ứng, suy ra từ một màu gốc.</summary>
        private struct Palette
        {
            public Color32 Dark;
            public Color32 Main;
            public Color32 Light;
            public Color32 White;

            public static Palette From(Color color)
            {
                Palette palette = new Palette();
                palette.Main = ToColor32(color);
                palette.Dark = ToColor32(new Color(color.r * 0.5f, color.g * 0.45f, color.b * 0.55f));
                palette.Light = ToColor32(Color.Lerp(color, Color.white, 0.55f));
                palette.White = ToColor32(Color.Lerp(color, Color.white, 0.92f));
                return palette;
            }
        }

        /// <summary>
        /// Bảng màu lửa: rìa đỏ thẫm, thân cam, lõi vàng, gốc kem. Dựng riêng vì bảng suy từ một màu cam sẽ nhạt thành hồng kem ở lõi và không còn ra lửa.
        /// </summary>
        private static Palette Fire()
        {
            Palette palette = new Palette();
            palette.Dark = new Color32(150, 40, 18, 255);
            palette.Main = new Color32(255, 118, 24, 255);
            palette.Light = new Color32(255, 196, 56, 255);
            palette.White = new Color32(255, 240, 160, 255);
            return palette;
        }

        private static Color32 ToColor32(Color color)
        {
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255),
                255);
        }

        private static string Key(string kind, int size, Color color)
        {
            Color32 packed = ToColor32(color);
            return kind + "|" + size + "|" + packed.r + "," + packed.g + "," + packed.b;
        }

        // ----- Vòng dưới chân (nằm phẳng trên sân) -----

        private static Texture2D CreateSmoothTexture(string name, int width, int height, Color[] pixels)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = name;
            tex.SetPixels(pixels);
            tex.Apply(true, false);
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.mipMapBias = -0.15f;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>
        /// 3x supersampled anti-aliased energy aura ring on the ground (crisp & silky smooth at any zoom).
        /// </summary>
        public static Texture2D[] Ring(int radiusPixels, Color color, bool expanding)
        {
            string key = Key(expanding ? "hd3-ring-out" : "hd3-ring-loop", radiusPixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 6;
            frames = new Texture2D[count];
            float squash = PixelView.SinPitch;
            int scaledR = radiusPixels * ss;
            int width = (radiusPixels * 2 + 10) * ss;
            int height = (Mathf.CeilToInt(radiusPixels * 2f * squash) + 10) * ss;
            float centerX = width * 0.5f;
            float centerY = height * 0.5f;
            float thickness = Mathf.Max(2.2f * ss, scaledR * 0.075f);

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[width * height];
                float t = frame / (float)(count - 1);
                float r = expanding ? Mathf.Lerp(0.35f, 1f, t) * scaledR : scaledR * (0.94f + 0.04f * Mathf.Sin(frame * Mathf.PI / 3f));
                float fade = expanding ? (1f - t * 0.85f) : 0.68f;
                float phase = frame * (Mathf.PI * 2f / count);

                for (int y = 0; y < height; y++)
                {
                    float dy = (y + 0.5f - centerY) / squash;
                    for (int x = 0; x < width; x++)
                    {
                        float dx = x + 0.5f - centerX;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float delta = Mathf.Abs(dist - r);
                        if (delta > thickness * 2.8f)
                        {
                            continue;
                        }
                        float glow = Mathf.Exp(-(delta * delta) / (thickness * thickness * 0.62f));
                        float angle = Mathf.Atan2(dy, dx);
                        float wave = 0.68f + 0.32f * Mathf.Sin(angle * 3f + phase);
                        Color c = Color.Lerp(color, Color.white, glow * 0.48f);
                        c.a = Mathf.Clamp01(glow * wave * fade);
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_ring_" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Tia nổ (đứng, tỏa quanh một điểm) -----

        /// <summary>
        /// 3x supersampled anti-aliased energy impact burst with radiant core and tapered rays.
        /// </summary>
        public static Texture2D[] Burst(int sizePixels, Color color)
        {
            string key = Key("hd3-burst", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 5;
            frames = new Texture2D[count];
            int extent = Mathf.Max(24, sizePixels * 2 + 8) * ss;
            float center = extent * 0.5f;
            float maxR = Mathf.Max(8f, sizePixels) * ss;

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[extent * extent];
                float t = frame / (float)(count - 1);
                float rScale = Mathf.Lerp(0.4f, 1.0f, t);
                float fade = 1f - t * 0.82f;
                for (int y = 0; y < extent; y++)
                {
                    float dy = y + 0.5f - center;
                    for (int x = 0; x < extent; x++)
                    {
                        float dx = x + 0.5f - center;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float norm = dist / (maxR * rScale);
                        if (norm > 1.25f) continue;

                        float angle = Mathf.Atan2(dy, dx);
                        float rays = 0.5f + 0.5f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f + t * 0.4f)), 3f);
                        float core = Mathf.Exp(-norm * norm * 5.5f);
                        float ring = Mathf.Exp(-Mathf.Pow((norm - 0.72f) / 0.22f, 2f)) * rays;
                        float edgeFade = 1f - Mathf.SmoothStep(1.02f, 1.24f, norm);
                        float intensity = Mathf.Clamp01((core * (1f - t * 0.6f) + ring * 0.85f) * fade * edgeFade);

                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.9f + ring * 0.35f));
                        c.a = intensity;
                        pixels[y * extent + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_burst_" + frame, extent, extent, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Cột sáng -----

        /// <summary>
        /// Cột ánh sáng năng lượng mượt mà (Recall / buff): chuyển sắc mềm mại, có luồng sáng chảy dọc lên trên.
        /// </summary>
        public static Texture2D[] Column(int widthPixels, int heightPixels, Color color)
        {
            string key = Key("column", widthPixels * 1000 + heightPixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            int count = 4;
            frames = new Texture2D[count];
            int w = widthPixels + 6;
            int h = heightPixels + 2;
            float centerX = w * 0.5f;

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[w * h];
                float phase = frame * (Mathf.PI * 0.5f);
                for (int y = 0; y < h; y++)
                {
                    float fy = y / (float)Mathf.Max(1, h - 1);
                    float vFade = Mathf.Sin(Mathf.Clamp01(fy) * Mathf.PI * 0.85f) * (1f - fy * 0.65f);
                    float half = Mathf.Max(2f, widthPixels * 0.5f * (1f - 0.25f * fy));
                    for (int x = 0; x < w; x++)
                    {
                        float nx = Mathf.Abs(x + 0.5f - centerX) / half;
                        if (nx >= 1.15f)
                        {
                            continue;
                        }
                        float edge = Mathf.Clamp01(1f - nx * nx);
                        float rim = Mathf.Exp(-Mathf.Pow((nx - 0.78f) * 5.5f, 2f));
                        float streak = 0.72f + 0.28f * Mathf.Sin(fy * 12f - phase + nx * 3f);
                        float alpha = Mathf.Clamp01((edge * 0.35f + rim * 0.55f) * vFade * streak);
                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(rim * 0.65f + (1f - fy) * 0.25f));
                        c.a = alpha;
                        pixels[y * w + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("column-" + frame, w, h, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Quả cầu bảo vệ -----

        /// <summary>2x supersampled smooth Fresnel energy shield sphere with luminous specular rim.</summary>
        public static Texture2D[] Shield(int radiusPixels, Color color)
        {
            string key = Key("hd2-shield", radiusPixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 2;
            int count = 4;
            frames = new Texture2D[count];
            float scaledR = radiusPixels * ss;
            float radiusY = scaledR * 1.25f;
            int width = (radiusPixels * 2 + 6) * ss;
            int height = (Mathf.CeilToInt(radiusPixels * 1.25f * 2f) + 6) * ss;
            float centerX = width * 0.5f;
            float centerY = height * 0.5f;

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[width * height];
                float hiAngle = (frame * 90f + 40f) * Mathf.Deg2Rad;
                for (int y = 0; y < height; y++)
                {
                    float dy = (y + 0.5f - centerY) / radiusY;
                    for (int x = 0; x < width; x++)
                    {
                        float dx = (x + 0.5f - centerX) / scaledR;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r > 1.06f)
                        {
                            continue;
                        }
                        float outerSoft = 1f - Mathf.SmoothStep(0.95f, 1.06f, r);
                        float fresnel = Mathf.Pow(Mathf.Clamp01(r), 2.8f);
                        float rim = Mathf.Exp(-Mathf.Pow((r - 0.94f) * 14f, 2f));
                        float ang = Mathf.Atan2(dy, dx);
                        float spec = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(ang - hiAngle)), 6f) * rim;
                        float alpha = Mathf.Clamp01((0.08f + fresnel * 0.38f + rim * 0.52f + spec * 0.35f) * outerSoft);
                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(rim * 0.55f + spec * 0.85f));
                        c.a = alpha;
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd2_shield_" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Lửa bám thân -----

        /// <summary>
        /// 3x supersampled smooth Ignite flames rising around the target (zero pixel dither or jagged edges).
        /// </summary>
        public static Texture2D[] Burning(int widthPixels, int heightPixels)
        {
            string key = Key("hd3-burning", widthPixels * 1000 + heightPixels, Color.white);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 6;
            int headroom = 10;
            int w = widthPixels * ss;
            int h = (heightPixels + headroom) * ss;
            frames = new Texture2D[count];
            float[] position = new float[] { 0.16f, 0.84f, 0.34f, 0.66f, 0.50f };
            float[] reach = new float[] { 0.38f, 0.36f, 0.54f, 0.50f, 0.68f };
            float[] baseHalf = new float[] { 0.14f, 0.13f, 0.18f, 0.17f, 0.21f };
            Color darkRed = new Color(0.72f, 0.16f, 0.04f, 1f);
            Color warmOrange = new Color(1.0f, 0.48f, 0.08f, 1f);
            Color brightGold = new Color(1.0f, 0.84f, 0.26f, 1f);
            Color creamWhite = new Color(1.0f, 0.96f, 0.78f, 1f);

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[w * h];
                float phase = frame * (Mathf.PI * 2f / count);
                for (int y = 0; y < h; y++)
                {
                    float fy = (y + 0.5f) / h;
                    for (int x = 0; x < w; x++)
                    {
                        float fx = (x + 0.5f) / w;
                        float heat = 0f;
                        for (int tongue = 0; tongue < position.Length; tongue++)
                        {
                            float flicker = 0.88f + 0.12f * Mathf.Sin(phase + tongue * 2.1f);
                            float top = reach[tongue] * flicker;
                            if (fy > top + 0.08f) continue;
                            float t = Mathf.Clamp01(fy / Mathf.Max(0.05f, top));
                            float half = baseHalf[tongue] * Mathf.Pow(Mathf.Max(0.02f, 1f - t), 0.78f);
                            float sway = Mathf.Sin(phase + tongue * 1.9f + t * 4.5f) * (0.02f + 0.07f * t);
                            float dx = (fx - (position[tongue] + sway)) / Mathf.Max(0.015f, half);
                            float shape = Mathf.Exp(-dx * dx * 1.85f) * Mathf.SmoothStep(0f, 0.14f, fy) * (1f - Mathf.SmoothStep(0.72f, 1.0f, t));
                            heat = Mathf.Max(heat, shape * (1.05f - t * 0.35f));
                        }
                        if (heat < 0.02f) continue;
                        Color c = heat < 0.38f
                            ? Color.Lerp(darkRed, warmOrange, heat / 0.38f)
                            : (heat < 0.76f ? Color.Lerp(warmOrange, brightGold, (heat - 0.38f) / 0.38f) : Color.Lerp(brightGold, creamWhite, (heat - 0.76f) / 0.24f));
                        c.a = Mathf.Clamp01(heat * 0.92f);
                        pixels[y * w + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_burning_" + frame, w, h, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Quả cầu lửa (Thiêu Đốt) -----

        /// <summary>3x supersampled smooth Ignite fireball projectile with luminous core and tapering flame wake.</summary>
        public static Texture2D[] Fireball()
        {
            Texture2D[] frames;
            if (cache.TryGetValue("hd3-fireball", out frames))
            {
                return frames;
            }

            const int ss = 3;
            int length = 30 * ss;
            int height = 15 * ss;
            float midY = height * 0.5f;
            float headX = 23f * ss;
            frames = new Texture2D[4];
            Color darkRed = new Color(0.78f, 0.18f, 0.04f, 1f);
            Color warmOrange = new Color(1.0f, 0.48f, 0.08f, 1f);
            Color brightGold = new Color(1.0f, 0.86f, 0.30f, 1f);

            for (int frame = 0; frame < 4; frame++)
            {
                Color[] pixels = new Color[length * height];
                float phase = frame * (Mathf.PI * 0.5f);
                for (int y = 0; y < height; y++)
                {
                    float dy = y + 0.5f - midY;
                    for (int x = 0; x < length; x++)
                    {
                        float fx = x + 0.5f;
                        float hdx = fx - headX;
                        float hdist = Mathf.Sqrt(hdx * hdx + dy * dy);
                        float head = Mathf.Exp(-(hdist * hdist) / (11.5f * 11.5f));

                        float tail = 0f;
                        if (fx <= headX + 4f)
                        {
                            float along = Mathf.Clamp01(fx / headX);
                            float wave = Mathf.Sin(along * 10f - phase) * (1f - along) * 4.2f;
                            float half = Mathf.Lerp(2.2f, 11.8f, Mathf.Pow(along, 0.72f));
                            float ty = (dy - wave) / Mathf.Max(1.2f, half);
                            tail = Mathf.Exp(-ty * ty * 2.1f) * Mathf.Pow(along, 0.85f) * 0.88f;
                        }

                        float heat = Mathf.Clamp01(head * 1.35f + tail);
                        if (heat < 0.02f) continue;
                        Color c = heat < 0.42f
                            ? Color.Lerp(darkRed, warmOrange, heat / 0.42f)
                            : Color.Lerp(warmOrange, brightGold, (heat - 0.42f) / 0.58f);
                        if (heat > 0.78f)
                        {
                            c = Color.Lerp(c, Color.white, Mathf.Clamp01((heat - 0.78f) * 4.2f));
                        }
                        c.a = Mathf.Clamp01(heat * 0.96f);
                        pixels[y * length + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_fireball_" + frame, length, height, pixels);
            }
            cache["hd3-fireball"] = frames;
            return frames;
        }

        // ----- Tia sáng đứng (Tốc Biến) -----

        /// <summary>3x supersampled smooth anti-aliased Flash star flare with luminous core and tapered spikes.</summary>
        public static Texture2D[] Flare(int armPixels, Color color)
        {
            string key = Key("hd3-flare", armPixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 5;
            frames = new Texture2D[count];
            float[] scale = new float[] { 0.42f, 1.0f, 0.82f, 0.52f, 0.25f };
            int width = (armPixels * 2 + 5) * ss;
            int verticalArm = Mathf.CeilToInt(armPixels * 1.6f);
            int height = (verticalArm * 2 + 5) * ss;
            float cx = width * 0.5f;
            float cy = height * 0.5f;

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[width * height];
                float hArm = Mathf.Max(3f, armPixels * ss * scale[frame]);
                float vArm = Mathf.Max(4f, verticalArm * ss * scale[frame]);
                float dArm = hArm * 0.55f;
                float fade = frame == 4 ? 0.55f : 1.0f;

                for (int y = 0; y < height; y++)
                {
                    float dy = y + 0.5f - cy;
                    float ady = Mathf.Abs(dy);
                    for (int x = 0; x < width; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float adx = Mathf.Abs(dx);

                        // Vertical + horizontal + diagonal smooth light spikes
                        float vSpike = Mathf.Exp(-Mathf.Pow(adx / Mathf.Max(1.5f, hArm * 0.11f * (1f - 0.65f * Mathf.Clamp01(ady / vArm))), 2f))
                            * Mathf.Clamp01(1f - ady / vArm);
                        float hSpike = Mathf.Exp(-Mathf.Pow(ady / Mathf.Max(1.5f, hArm * 0.11f * (1f - 0.65f * Mathf.Clamp01(adx / hArm))), 2f))
                            * Mathf.Clamp01(1f - adx / hArm);
                        float u1 = Mathf.Abs(dx + dy) * 0.7071f;
                        float u2 = Mathf.Abs(dx - dy) * 0.7071f;
                        float diag1 = Mathf.Exp(-Mathf.Pow(u2 / Mathf.Max(1.3f, dArm * 0.12f), 2f)) * Mathf.Clamp01(1f - u1 / dArm) * 0.65f;
                        float diag2 = Mathf.Exp(-Mathf.Pow(u1 / Mathf.Max(1.3f, dArm * 0.12f), 2f)) * Mathf.Clamp01(1f - u2 / dArm) * 0.65f;
                        float core = Mathf.Exp(-(dx * dx + dy * dy) / Mathf.Max(8f, hArm * hArm * 0.085f));

                        float intensity = Mathf.Clamp01((core * 1.25f + Mathf.Max(Mathf.Max(vSpike, hSpike), Mathf.Max(diag1, diag2))) * fade);
                        if (intensity < 0.015f) continue;

                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.92f + intensity * 0.35f));
                        c.a = intensity;
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_flare_" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Lốc xoáy của Yasuo -----

        /// <summary>
        /// Lốc xoáy gió của Q lần ba: phễu đứng rộng ở trên, thon ở chân, các vòng sáng tối xen kẽ cuốn lên theo bốn khung, lõi dày hơn rìa (rải điểm),
        /// vài mảnh vụn bay quanh. Màu trắng xanh như gió. Gốc ở giữa đáy.
        /// </summary>
        public static Texture2D[] Tornado(Color color)
        {
            string key = Key("hd3-tornado", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            // 3x supersampled crisp swirling wind funnel (zero dither noise)
            int width = 84;
            int height = 114;
            frames = new Texture2D[6];
            for (int frame = 0; frame < 6; frame++)
            {
                Color[] pixels = new Color[width * height];
                float phase = frame * (Mathf.PI * 2f / 6f);
                for (int y = 0; y < height; y++)
                {
                    float t = y / (float)(height - 1);
                    float funnelHalf = Mathf.Lerp(5f, 34f, Mathf.Pow(t, 0.82f));
                    float sway = Mathf.Sin(t * 5.2f + phase) * (2f + 5.5f * t);
                    float cx = width * 0.5f + sway;
                    float vertFade = Mathf.Sin(t * Mathf.PI);
                    for (int x = 0; x < width; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float norm = Mathf.Abs(dx) / Mathf.Max(1f, funnelHalf);
                        if (norm > 1.15f) continue;
                        // Crisp helical wind ribbons spiraling upward
                        float helix1 = Mathf.Sin(t * 18f - phase * 2f + dx * 0.16f);
                        float helix2 = Mathf.Sin(t * 28f + phase * 2f - dx * 0.12f);
                        float ribbon = Mathf.Pow(Mathf.Clamp01(helix1 * 0.65f + 0.5f), 2.2f)
                            + 0.45f * Mathf.Pow(Mathf.Clamp01(helix2 * 0.6f + 0.4f), 2.8f);
                        float shell = Mathf.Exp(-Mathf.Pow((norm - 0.72f) / 0.34f, 2f)) * 0.85f
                            + Mathf.Exp(-norm * norm * 2.2f) * 0.45f;
                        float a = Mathf.Clamp01(shell * (0.45f + 0.75f * ribbon) * vertFade);
                        if (a < 0.02f) continue;
                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(ribbon * 0.58f + (1f - norm) * 0.25f));
                        c.a = a;
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_tornado_" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Phi tiêu của Zed (HD 3x supersampled razor-sharp steel star + crimson motion trail) -----

        public static Texture2D[] Shuriken(Color accent)
        {
            string key = Key("hd3-shuriken", 0, accent);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            int size = 60;
            float center = size * 0.5f;
            Color steelLight = new Color(0.92f, 0.95f, 1.0f, 1f);
            Color steelDark = new Color(0.28f, 0.31f, 0.38f, 1f);
            Color crimsonEdge = new Color(1.0f, 0.18f, 0.22f, 1f);
            frames = new Texture2D[4];

            for (int frame = 0; frame < 4; frame++)
            {
                Color[] pixels = new Color[size * size];
                float baseRot = frame * (Mathf.PI * 0.125f);
                for (int y = 0; y < size; y++)
                {
                    float dy = y + 0.5f - center;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - center;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r > 28f) continue;
                        float ang = Mathf.Atan2(dy, dx) - baseRot;
                        // Fold into 4-fold symmetry (0..PI/2)
                        float fold = Mathf.Repeat(ang + Mathf.PI * 2f, Mathf.PI * 0.5f) - Mathf.PI * 0.25f;
                        // Curved razor blade profile
                        float bladeCurve = fold - (r / 28f) * 0.22f;
                        float halfAng = Mathf.Lerp(0.42f, 0.03f, Mathf.Clamp01(r / 25.5f));
                        float bladeDist = Mathf.Abs(bladeCurve) - halfAng;
                        bool inHub = r >= 4.2f && r <= 9.2f;
                        bool inHole = r < 4.2f;
                        float bladeAlpha = inHole ? 0f : Mathf.Clamp01(1f - bladeDist * 14f) * Mathf.Clamp01((26.5f - r) * 0.6f);
                        float hubAlpha = inHub ? 1f : 0f;
                        float solid = Mathf.Max(bladeAlpha, hubAlpha);

                        // Sleek crimson spinning energy ring around outer blade tips
                        float spinGlow = Mathf.Exp(-Mathf.Pow((r - 22.5f) / 3.2f, 2f)) * 0.58f;
                        float a = Mathf.Clamp01(Mathf.Max(solid, spinGlow));
                        if (a < 0.02f) continue;

                        Color c;
                        if (solid > 0.2f)
                        {
                            c = bladeCurve >= 0f ? steelLight : steelDark;
                            if (r > 18.5f) c = Color.Lerp(c, crimsonEdge, (r - 18.5f) / 7.5f);
                        }
                        else
                        {
                            c = Color.Lerp(accent, crimsonEdge, 0.65f);
                        }
                        c.a = a;
                        pixels[y * size + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_shuriken_" + frame, size, size, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Tường Gió -----

        /// <summary>
        /// High-resolution organic Wind Wall curtain with diagonal swirling air ribbons,
        /// tapered wispy edges, and soft luminous base mist matching League's Yasuo W VFX.
        /// </summary>
        public static Texture2D[] WindColumn(Color color)
        {
            string key = Key("windcolumn-v2", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            int width = 48;
            int height = 96;
            frames = new Texture2D[6];
            Color deepCyan = new Color(0.24f, 0.72f, 0.96f, 1f);
            Color silverMist = new Color(0.86f, 0.96f, 1.0f, 1f);
            for (int frame = 0; frame < 6; frame++)
            {
                Color[] pixels = new Color[width * height];
                float phase = frame * (Mathf.PI * 2f / 6f);
                for (int y = 0; y < height; y++)
                {
                    float v = y / (float)(height - 1);
                    // Organic feathered top/bottom envelope with wispy tapered crest
                    float vBottom = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.18f));
                    float vTop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) / 0.34f));
                    float vEnv = vBottom * vTop;

                    for (int x = 0; x < width; x++)
                    {
                        float u = (x / (float)(width - 1)) * 2f - 1f;
                        // Gentle horizontal feathering so columns merge seamlessly without vertical seams
                        float sway = Mathf.Sin(v * 5.2f - phase) * 0.18f;
                        float du = u - sway;
                        float hEnv = Mathf.Exp(-du * du * 2.4f);

                        // Layered diagonal swirling wind currents
                        float w1 = 0.5f + 0.5f * Mathf.Sin(v * 11.5f + du * 4.2f - phase * 2f);
                        float w2 = 0.5f + 0.5f * Mathf.Sin(v * 18.0f - du * 5.8f - phase * 1.5f + 1.3f);
                        float wisp = Mathf.Pow(w1, 2.4f) * 0.65f + Mathf.Pow(w2, 3.0f) * 0.55f;
                        float baseMist = Mathf.Exp(-v * v * 16f) * 0.55f;

                        float alpha = Mathf.Clamp01((0.10f + wisp * 0.62f + baseMist) * vEnv * hEnv);
                        if (alpha < 0.008f) continue;

                        Color c = Color.Lerp(deepCyan, color, Mathf.Clamp01(w1 * 0.8f));
                        c = Color.Lerp(c, silverMist, Mathf.Clamp01(wisp * 0.85f + baseMist * 0.6f));
                        c.a = alpha * 0.78f;
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("windcolumn-v2-" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Khói bóng tối -----

        /// <summary>
        /// 3x supersampled silky shadow smoke plume (Zed W/R shadow dissipation, zero pixel dithering).
        /// </summary>
        public static Texture2D[] Smoke(int sizePixels, Color color)
        {
            string key = Key("hd3-smoke", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 5;
            frames = new Texture2D[count];
            int extent = (sizePixels * 2 + 6) * ss;
            float center = extent * 0.5f;
            float scaledSize = sizePixels * ss;
            Color darkCore = new Color(color.r * 0.35f, color.g * 0.30f, color.b * 0.42f, 1f);
            Color rimEdge = Color.Lerp(color, new Color(0.85f, 0.20f, 0.30f, 1f), 0.28f);

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[extent * extent];
                float t = frame / (float)(count - 1);
                float growth = Mathf.Lerp(0.38f, 1.0f, t);
                float fade = Mathf.Lerp(0.88f, 0.16f, t);

                for (int y = 0; y < extent; y++)
                {
                    float py = y + 0.5f;
                    for (int x = 0; x < extent; x++)
                    {
                        float px = x + 0.5f;
                        float density = 0f;
                        for (int puff = 0; puff < 9; puff++)
                        {
                            float angle = (PixelCanvas.Hash(puff, 2, 5) % 360) * Mathf.Deg2Rad + t * 0.35f;
                            float distance = scaledSize * growth * (0.18f + (PixelCanvas.Hash(puff, 7, 3) % 52) / 100f);
                            float radius = scaledSize * (0.28f + (PixelCanvas.Hash(puff, 4, 8) % 18) / 100f) * (0.65f + 0.45f * growth);
                            float cx = center + Mathf.Cos(angle) * distance;
                            float cy = center + Mathf.Sin(angle) * distance * 0.82f;
                            float dx = (px - cx) / radius;
                            float dy = (py - cy) / radius;
                            float d2 = dx * dx + dy * dy;
                            if (d2 >= 1.35f) continue;
                            float w = Mathf.Exp(-d2 * 2.4f) * (1f - Mathf.SmoothStep(0.85f, 1.35f, d2));
                            density = Mathf.Max(density, w);
                        }
                        if (density < 0.02f) continue;
                        Color c = Color.Lerp(rimEdge, darkCore, Mathf.Clamp01(density * 1.15f));
                        c.a = Mathf.Clamp01(density * fade);
                        pixels[y * extent + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_smoke_" + frame, extent, extent, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Vệt đâm / nhát chém thẳng -----

        /// <summary>
        /// Razor-sharp 3x supersampled wind/steel thrust slash (Yasuo Steel Tempest Q).
        /// Crisp white inner blade edge + sleek cyan wind wake with zero fuzzy blur.
        /// </summary>
        public static Texture2D[] SlashLine(int lengthPixels, Color color)
        {
            string key = Key("hd3-slashline", lengthPixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            int count = 4;
            frames = new Texture2D[count];
            int width = Mathf.Max(84, lengthPixels * 3);
            int height = 72;
            float mid = height * 0.5f;
            float[] reach = new float[] { 0.68f, 1.0f, 1.0f, 0.94f };
            float[] fade = new float[] { 0.96f, 1.0f, 0.72f, 0.34f };

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[width * height];
                float maxX = width * reach[frame];
                for (int x = 0; x < width; x++)
                {
                    if (x > maxX) continue;
                    float along = x / Mathf.Max(1f, maxX);
                    // Sharp spearhead taper toward the tip (along = 1)
                    float profile = Mathf.Pow(Mathf.Sin(along * Mathf.PI), 0.75f);
                    float bladeHalf = Mathf.Max(1.4f, profile * 6.5f);
                    float wakeHalf = Mathf.Max(3.5f, profile * 19.5f);
                    for (int y = 0; y < height; y++)
                    {
                        float dy = Mathf.Abs(y + 0.5f - mid);
                        if (dy > wakeHalf * 1.35f) continue;
                        float razorCore = Mathf.Exp(-(dy * dy) / (bladeHalf * bladeHalf * 0.28f));
                        float windStreak = Mathf.Exp(-Mathf.Pow((dy - wakeHalf * 0.52f) / (wakeHalf * 0.22f), 2f))
                            * (0.55f + 0.45f * Mathf.Sin(along * 16f - frame * 2.1f)) * 0.52f;
                        float intensity = Mathf.Clamp01(razorCore * 1.15f + windStreak);
                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(razorCore * 0.92f));
                        c.a = Mathf.Clamp01(intensity * profile * fade[frame]);
                        pixels[y * width + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_slash_" + frame, width, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Nháy sáng bất chợt (Tốc Biến) -----

        /// <summary>3x supersampled smooth Flash pop burst disc with 8 crisp anti-aliased rays.</summary>
        public static Texture2D[] Pop(int sizePixels, Color color)
        {
            string key = Key("hd3-pop", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int ss = 3;
            int count = 3;
            frames = new Texture2D[count];
            int extent = (sizePixels * 2 + 9) * ss;
            float center = extent * 0.5f;
            float[] radii = new float[] { 0.80f, 1.0f, 0.72f };

            for (int frame = 0; frame < count; frame++)
            {
                Color[] pixels = new Color[extent * extent];
                float r = sizePixels * ss * radii[frame];
                for (int y = 0; y < extent; y++)
                {
                    float dy = y + 0.5f - center;
                    for (int x = 0; x < extent; x++)
                    {
                        float dx = x + 0.5f - center;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float norm = dist / Mathf.Max(2f, r);
                        if (norm > 1.55f) continue;

                        float ang = Mathf.Atan2(dy, dx);
                        float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f)), 8f) * Mathf.Exp(-Mathf.Pow((norm - 1.02f) / 0.34f, 2f)) * 0.90f;
                        float disc = frame < 2
                            ? Mathf.Exp(-norm * norm * 2.4f)
                            : Mathf.Exp(-Mathf.Pow((norm - 0.88f) / 0.16f, 2f)) * 0.92f;
                        float core = frame < 2 ? Mathf.Exp(-norm * norm * 8.5f) : 0f;
                        float alpha = Mathf.Clamp01(disc + rays);
                        if (alpha < 0.015f) continue;

                        Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.95f + rays * 0.55f));
                        c.a = alpha;
                        pixels[y * extent + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_pop_" + frame, extent, extent, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Dấu hiệu trên đầu -----

        /// <summary>3x supersampled crisp pulsing diamond mark above marked targets.</summary>
        public static Texture2D[] Mark(Color color)
        {
            string key = Key("hd3-mark", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            const int size = 39; // 13 * 3
            float c = size * 0.5f;
            frames = new Texture2D[2];
            for (int frame = 0; frame < 2; frame++)
            {
                Color[] pixels = new Color[size * size];
                float rad = frame == 0 ? 15.5f : 12.8f;
                for (int y = 0; y < size; y++)
                {
                    float dy = Mathf.Abs(y + 0.5f - c);
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Abs(x + 0.5f - c);
                        float d = (dx + dy) / rad;
                        if (d > 1.35f) continue;
                        float body = 1f - Mathf.SmoothStep(0.88f, 1.04f, d);
                        float halo = Mathf.Exp(-d * d * 2.6f) * 0.55f;
                        float core = Mathf.Exp(-d * d * 7.5f);
                        float alpha = Mathf.Clamp01(Mathf.Max(body, halo));
                        if (alpha < 0.015f) continue;
                        Color col = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.92f));
                        col.a = alpha;
                        pixels[y * size + x] = col;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_mark_" + frame, size, size, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Quả cầu phép bay -----

        /// <summary>3x supersampled crisp luminous energy orb for turret and ranged minion bolts.</summary>
        public static Texture2D[] Orb(Color color)
        {
            string key = Key("hd3-orb", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            int size = 60;
            float c = size * 0.5f;
            frames = new Texture2D[3];
            for (int frame = 0; frame < 3; frame++)
            {
                Color[] pixels = new Color[size * size];
                float pulse = 0.90f + 0.10f * Mathf.Sin(frame * 2.09f);
                for (int y = 0; y < size; y++)
                {
                    float dy = (y + 0.5f - c) / (c * pulse);
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f - c) / (c * pulse);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d > 1.05f) continue;
                        float core = Mathf.Exp(-d * d * 11.0f);
                        float ring = Mathf.Exp(-Mathf.Pow((d - 0.54f) / 0.14f, 2f)) * 0.65f;
                        float halo = Mathf.Exp(-d * d * 3.8f) * 0.45f;
                        float a = Mathf.Clamp01(core * 1.25f + ring + halo);
                        Color col = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.95f + ring * 0.35f));
                        col.a = a;
                        pixels[y * size + x] = col;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_orb_" + frame, size, size, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Sóng âm (đạn Q Lee Sin — 3x supersampled HD sắc nét: lõi trắng-vàng + 2 vòng xung kích khí động học + dải xoắn năng lượng) -----

        public static Texture2D[] SonicWave(Color color)
        {
            string key = Key("riot-ls-q-wave", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }

            // Prefer 100% authentic Riot Lee Sin Q textures extracted directly from LeeSin.wad.client
            Texture2D[] riotFrames = new Texture2D[4];
            bool allRiotLoaded = true;
            for (int i = 0; i < 4; i++)
            {
                riotFrames[i] = LoadRiotVfx("riot_leesin_q_" + i, "hd4_riot_lsq_" + i);
                if (riotFrames[i] == null)
                {
                    allRiotLoaded = false;
                    break;
                }
            }
            if (allRiotLoaded)
            {
                cache[key] = riotFrames;
                return riotFrames;
            }

            frames = new Texture2D[4];
            int length = 204;
            int height = 114;
            float midY = height * 0.5f;
            float headX = length - 46f;
            Color warmCore = new Color(1.0f, 0.95f, 0.68f, 1f);
            Color cyanBright = new Color(0.32f, 0.94f, 1.0f, 1f);
            Color deepBlue = new Color(0.08f, 0.54f, 0.96f, 1f);

            for (int frame = 0; frame < 4; frame++)
            {
                Color[] pixels = new Color[length * height];
                float phase = frame * (Mathf.PI * 0.5f);
                for (int y = 0; y < height; y++)
                {
                    float dy = y + 0.5f - midY;
                    for (int x = 0; x < length; x++)
                    {
                        float fx = x + 0.5f;
                        float hdx = fx - headX;
                        float hdist = Mathf.Sqrt(hdx * hdx + dy * dy);
                        float ang = Mathf.Atan2(dy, hdx);

                        // 1. Razor-bright compact energy core at head
                        float headCore = Mathf.Exp(-(hdist * hdist) / 118f);
                        // 2. Two crisp concentric sonic shockwave arcs leading the projectile
                        float arcBias = Mathf.Clamp01(Mathf.Cos(ang) * 0.7f + 0.55f);
                        float shockRing1 = Mathf.Exp(-Mathf.Pow((hdist - 22f) / 3.6f, 2f)) * (0.72f + 0.28f * Mathf.Sin(ang * 3f + phase)) * arcBias;
                        float shockRing2 = Mathf.Exp(-Mathf.Pow((hdist - 34f) / 2.8f, 2f)) * 0.55f * Mathf.Clamp01(Mathf.Cos(ang) * 0.95f + 0.25f);

                        // 3. Three sharp intertwined streaming energy ribbons behind the orb
                        float tail = 0f;
                        if (fx <= headX + 8f)
                        {
                            float along = Mathf.Clamp01(fx / headX);
                            float envelope = Mathf.Pow(along, 0.78f);
                            float spineHalf = Mathf.Lerp(1.6f, 10.5f, envelope);
                            float spine = Mathf.Exp(-(dy * dy) / (spineHalf * spineHalf * 0.32f)) * envelope * 0.78f;

                            float strandY1 = Mathf.Sin(along * 11f - phase) * Mathf.Lerp(1.5f, 17f, envelope);
                            float strandY2 = Mathf.Sin(along * 11f - phase + Mathf.PI) * Mathf.Lerp(1.5f, 15f, envelope);
                            float strand1 = Mathf.Exp(-Mathf.Pow((dy - strandY1) / 3.2f, 2f)) * envelope * 0.68f;
                            float strand2 = Mathf.Exp(-Mathf.Pow((dy - strandY2) / 2.8f, 2f)) * envelope * 0.54f;
                            tail = Mathf.Clamp01(spine + strand1 + strand2);
                        }

                        float alpha = Mathf.Clamp01(headCore * 1.35f + shockRing1 * 0.95f + shockRing2 * 0.78f + tail * 0.88f);
                        if (alpha <= 0.015f) continue;

                        Color c = Color.Lerp(deepBlue, cyanBright, Mathf.Clamp01(tail * 0.7f + shockRing1 * 0.9f + shockRing2 * 0.8f));
                        c = Color.Lerp(c, warmCore, Mathf.Clamp01(headCore * 0.95f));
                        c = Color.Lerp(c, Color.white, Mathf.Clamp01(headCore * 0.78f + shockRing1 * 0.35f));
                        c.a = alpha;
                        pixels[y * length + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_wave_" + frame, length, height, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Vòng xoáy gió quanh chân (tranh gốc từ video mẫu) -----

        /// <summary>
        /// Vòng xoáy hồng quanh chân nhân vật, 12 khung của video mẫu chạy vòng lặp (10 khung mỗi giây). Màu được nhuộm khi phát
        /// (<see cref="EffectSprite.Tinted"/>). Thiếu tranh thì dùng vòng xoáy tự vẽ.
        /// </summary>
        public static Texture2D[] Swirl()
        {
            Texture2D[] frames;
            if (cache.TryGetValue("hd3-swirl", out frames))
            {
                return frames;
            }
            // Crisp 3x supersampled spiral wind/energy ring (replaces blurry low-res video crop)
            int size = 96;
            float center = size * 0.5f;
            frames = new Texture2D[6];
            for (int frame = 0; frame < 6; frame++)
            {
                Color[] pixels = new Color[size * size];
                float phase = frame * (Mathf.PI * 2f / 6f);
                for (int y = 0; y < size; y++)
                {
                    float dy = y + 0.5f - center;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - center;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r < 12f || r > 44f) continue;
                        float ang = Mathf.Atan2(dy, dx);
                        float spiral = Mathf.Sin(ang * 3f - r * 0.24f + phase);
                        float ringBand = Mathf.Exp(-Mathf.Pow((r - 30f) / 7.5f, 2f));
                        float streak = Mathf.Pow(Mathf.Clamp01(spiral * 0.65f + 0.45f), 2.4f);
                        float a = Mathf.Clamp01(ringBand * streak * 0.85f);
                        if (a < 0.02f) continue;
                        Color c = new Color(0.85f, 0.96f, 1f, a);
                        pixels[y * size + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_swirl_" + frame, size, size, pixels);
            }
            cache["hd3-swirl"] = frames;
            return frames;
        }

        // ----- Hạt và vệt nhỏ -----

        /// <summary>3x supersampled smooth glowing particle orb for sparks and projectile trails.</summary>
        public static Texture2D[] Dot(int sizePixels, Color color)
        {
            string key = Key("hd3-dot", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            const int ss = 3;
            int size = Mathf.Max(14, sizePixels * 3 + 4) * ss;
            float c = size * 0.5f;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - c) / c;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - c) / c;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f) continue;
                    float g = Mathf.Exp(-d2 * 3.6f) * (1f - d2);
                    Color col = Color.Lerp(color, Color.white, g * 0.65f);
                    col.a = Mathf.Clamp01(g * 0.94f);
                    pixels[y * size + x] = col;
                }
            }
            frames = new Texture2D[] { CreateSmoothTexture("hd3_dot", size, size, pixels) };
            cache[key] = frames;
            return frames;
        }

        /// <summary>Opaque crisp dark-crimson blood droplet (zero white/pink center glow) for Yasuo Q1/Q2 on-hit splatter.</summary>
        public static Texture2D[] BloodDrop(int sizePixels, Color color)
        {
            string key = Key("hd3-blood-drop", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            const int ss = 3;
            int size = Mathf.Max(12, sizePixels * 3 + 4) * ss;
            float c = size * 0.5f;
            Color[] pixels = new Color[size * size];
            Color darkEdge = new Color(color.r * 0.55f, color.g * 0.45f, color.b * 0.45f, 1f);
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - c) / c;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - c) / c;
                    float ex = dx * 0.85f + dy * 0.35f;
                    float ey = dy * 1.15f - dx * 0.25f;
                    float d2 = ex * ex + ey * ey;
                    if (d2 >= 0.88f) continue;
                    float edge = Mathf.Clamp01((0.88f - d2) / 0.26f);
                    Color col = Color.Lerp(darkEdge, color, Mathf.Clamp01(1f - d2 * 0.9f));
                    col.a = edge * color.a;
                    pixels[y * size + x] = col;
                }
            }
            frames = new Texture2D[] { CreateSmoothTexture("hd3_blood_drop", size, size, pixels) };
            cache[key] = frames;
            return frames;
        }

        /// <summary>Crisp diagonal crimson katana cut wound (zero white/pink glow halo) for Yasuo Q1/Q2 on-hit.</summary>
        public static Texture2D[] BloodSlash(int sizePixels, Color color)
        {
            string key = Key("hd3-blood-slash", sizePixels, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            const int ss = 3;
            int size = Mathf.Max(24, sizePixels * 2 + 8) * ss;
            float c = size * 0.5f;
            Color[] pixels = new Color[size * size];
            Color deepCore = new Color(color.r * 0.48f, color.g * 0.35f, color.b * 0.35f, 1f);
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f - c) / c;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - c) / c;
                    float u = nx * 0.788f + ny * 0.616f;
                    float v = -nx * 0.616f + ny * 0.788f;
                    float absU = Mathf.Abs(u);
                    if (absU > 0.92f) continue;
                    float taper = Mathf.Pow(Mathf.Clamp01(1f - absU / 0.92f), 0.75f);
                    float halfThick = 0.085f * taper;
                    float absV = Mathf.Abs(v);
                    if (absV > halfThick) continue;
                    float alpha = Mathf.Clamp01((halfThick - absV) / Mathf.Max(0.015f, halfThick * 0.55f)) * taper;
                    Color col = Color.Lerp(deepCore, color, alpha);
                    col.a = alpha * color.a;
                    pixels[y * size + x] = col;
                }
            }
            frames = new Texture2D[] { CreateSmoothTexture("hd3_blood_slash", size, size, pixels) };
            cache[key] = frames;
            return frames;
        }

        /// <summary>3x supersampled smooth anti-aliased healing plus sign with soft green aura.</summary>
        public static Texture2D[] Cross(Color color)
        {
            string key = Key("hd3-cross", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            const int size = 33; // 11 * 3
            float c = size * 0.5f;
            float[] arms = new float[] { 6.5f, 11.5f, 14.0f, 9.0f };
            frames = new Texture2D[arms.Length];
            for (int frame = 0; frame < arms.Length; frame++)
            {
                Color[] pixels = new Color[size * size];
                float arm = arms[frame];
                float halfW = 3.4f;
                for (int y = 0; y < size; y++)
                {
                    float dy = Mathf.Abs(y + 0.5f - c);
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Abs(x + 0.5f - c);
                        // Smooth rounded plus SDF
                        float dH = Mathf.Max(dx - arm, dy - halfW);
                        float dV = Mathf.Max(dy - arm, dx - halfW);
                        float sdf = Mathf.Min(dH, dV);
                        float body = 1f - Mathf.SmoothStep(-0.8f, 1.4f, sdf);
                        float glow = Mathf.Exp(-Mathf.Max(0f, sdf) * Mathf.Max(0f, sdf) * 0.14f) * 0.45f;
                        float a = Mathf.Clamp01(Mathf.Max(body, glow));
                        if (a < 0.015f) continue;
                        float core = Mathf.Exp(-(dx * dx + dy * dy) / 28f);
                        Color col = Color.Lerp(color, Color.white, Mathf.Clamp01(core * 0.85f + body * 0.25f));
                        col.a = a;
                        pixels[y * size + x] = col;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_cross_" + frame, size, size, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        // ----- Bóng dưới chân -----

        /// <summary>Bóng tiếp xúc mềm dưới chân (soft contact shadow, nằm phẳng trên sân).</summary>
        public static Texture2D[] Shadow(int radiusPixels)
        {
            string key = Key("shadow", radiusPixels, Color.black);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            int w = radiusPixels * 2 + 4;
            int h = Mathf.CeilToInt(radiusPixels * 2f * PixelView.SinPitch * 0.65f) + 4;
            Color[] pixels = new Color[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float rx = Mathf.Max(1f, radiusPixels);
            float ry = Mathf.Max(1f, h * 0.5f - 1f);
            for (int y = 0; y < h; y++)
            {
                float dy = (y + 0.5f - cy) / ry;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f)
                    {
                        continue;
                    }
                    float alpha = Mathf.Pow(1f - d2, 1.8f) * 0.58f;
                    pixels[y * w + x] = new Color(0.03f, 0.06f, 0.05f, alpha);
                }
            }
            frames = new Texture2D[] { CreateSmoothTexture("shadow", w, h, pixels) };
            cache[key] = frames;
            return frames;
        }

        // ----- Nước và lấp lánh (cho bản đồ) -----

        /// <summary>3x supersampled warm round hearth fire for Summoner's Rift stone braziers (matching Image #3).</summary>
        public static Texture2D[] BrazierFlame()
        {
            const string key = "hd3-brazier-hearth-v2";
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            int w = 72;
            int h = 72;
            float cx = w * 0.5f;
            float cy = h * 0.44f;
            frames = new Texture2D[6];
            Color emberRed = new Color(0.95f, 0.28f, 0.04f, 1f);
            Color warmOrange = new Color(1.0f, 0.58f, 0.10f, 1f);
            Color brightGold = new Color(1.0f, 0.90f, 0.45f, 1f);

            for (int frame = 0; frame < 6; frame++)
            {
                Color[] pixels = new Color[w * h];
                float phase = frame * (Mathf.PI * 2f / 6f);
                for (int y = 0; y < h; y++)
                {
                    float dy = (y + 0.5f - cy) / 24f;
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f - cx) / 22f;
                        // Compact glowing coal bed + 3 gentle low dancing curls (no tall rigid spike!)
                        float sway = Mathf.Sin(dy * 3.8f - phase) * 0.12f * Mathf.Clamp01(dy + 0.5f);
                        float d2 = (dx - sway) * (dx - sway) + dy * dy * (dy > 0f ? 0.72f : 1.15f);
                        if (d2 > 1.85f) continue;

                        float halo = Mathf.Exp(-d2 * 2.1f) * 0.55f;
                        float core = Mathf.Exp(-d2 * 6.2f) * 1.15f;
                        float flicker = 0.86f + 0.14f * Mathf.Sin(Mathf.Atan2(dy, dx) * 3f - phase + d2 * 2.5f);
                        float heat = Mathf.Clamp01((core + halo) * flicker);
                        if (heat < 0.03f) continue;

                        Color c = heat < 0.42f
                            ? Color.Lerp(emberRed, warmOrange, heat / 0.42f)
                            : Color.Lerp(warmOrange, brightGold, (heat - 0.42f) / 0.58f);
                        if (heat > 0.82f)
                        {
                            c = Color.Lerp(c, Color.white, (heat - 0.82f) * 4.0f);
                        }
                        c.a = Mathf.Clamp01(heat * 0.95f);
                        pixels[y * w + x] = c;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_flame_" + frame, w, h, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        /// <summary>3x supersampled luminous fountain sparkle orb.</summary>
        public static Texture2D[] Sparkle(Color color)
        {
            string key = Key("hd3-sparkle", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames))
            {
                return frames;
            }
            frames = new Texture2D[4];
            int size = 48; // 16 * 3
            float c = size * 0.5f;
            float[] scales = new float[] { 0.45f, 0.78f, 1.0f, 0.65f };
            for (int frame = 0; frame < 4; frame++)
            {
                Color[] pixels = new Color[size * size];
                float rad = c * scales[frame];
                for (int y = 0; y < size; y++)
                {
                    float dy = y + 0.5f - c;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Max(1f, rad);
                        if (d >= 1.2f)
                        {
                            continue;
                        }
                        float glow = Mathf.Exp(-d * d * 2.8f) * (1f - Mathf.SmoothStep(0.95f, 1.2f, d));
                        Color col = Color.Lerp(color, Color.white, glow * 0.72f);
                        col.a = Mathf.Clamp01(glow * 0.88f);
                        pixels[y * size + x] = col;
                    }
                }
                frames[frame] = CreateSmoothTexture("hd3_sparkle_" + frame, size, size, pixels);
            }
            cache[key] = frames;
            return frames;
        }

        /// <summary>
        /// Smooth translucent Hextech base gate barrier texture with luminous upper energy rim, soft vertical rune wisps,
        /// and feathered horizontal/bottom fade matching official Summoner's Rift base wall gates (Image #3).
        /// </summary>
        public static Texture2D BaseGateEnergy(Color color)
        {
            string key = Key("base-gate-energy", 0, color);
            Texture2D[] frames;
            if (cache.TryGetValue(key, out frames) && frames.Length > 0)
            {
                return frames[0];
            }
            int w = 128;
            int h = 64;
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                // Luminous arched upper energy crest + fading translucent curtain toward the stone ground
                float topRim = Mathf.Exp(-Mathf.Pow((v - 0.84f) / 0.10f, 2f)) * 0.95f;
                float curtain = Mathf.SmoothStep(0.0f, 0.42f, v) * (1f - Mathf.SmoothStep(0.86f, 1.0f, v)) * 0.36f;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float edgeFade = Mathf.SmoothStep(0f, 0.14f, u) * Mathf.SmoothStep(0f, 0.14f, 1f - u);
                    float wisps = 0.78f + 0.22f * Mathf.Sin(u * Mathf.PI * 12f + v * 4f);
                    float intensity = (topRim + curtain * wisps) * edgeFade;
                    Color col = Color.Lerp(color, Color.white, Mathf.Clamp01(topRim * 0.65f));
                    col.a = Mathf.Clamp01(intensity);
                    pixels[y * w + x] = col;
                }
            }
            Texture2D tex = CreateSmoothTexture("base-gate-energy", w, h, pixels);
            cache[key] = new Texture2D[] { tex };
            return tex;
        }
    }
}
