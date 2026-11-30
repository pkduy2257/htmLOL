using Moba.Client.App;
using Moba.Simulation;

namespace Moba.Client.Audio
{
    /// <summary>
    /// Bảng gán âm thanh cho từng sự kiện của trận. Các phép bổ trợ dùng đoạn cắt từ tệp "lmht spell sound.m4a" do người dùng gửi
    /// (tools/audio/cut-spell-sounds.mjs cắt thành spell_01 đến spell_15; tools/audio/clips/audition.html để nghe thử từng đoạn).
    /// Chưa có nhãn cho từng đoạn nên các đoạn mặc định bên dưới là suy đoán theo hình dạng sóng; muốn nghe đoạn khác ngay trong game thì
    /// thêm tham số vào địa chỉ trang, ví dụ ?flash=3&amp;ignite=9&amp;heal=12, rồi báo số đúng để đổi hằng số.
    /// </summary>
    public static class SoundCues
    {
        /// <summary>Đoạn mặc định của Tốc Biến: ngắn, xì rồi nổ "póp".</summary>
        private const int FlashClip = 7;

        /// <summary>Đoạn mặc định của Thiêu Đốt: 6 giây, nổ đầu rồi ù đều như lửa cháy rồi tắt dần.</summary>
        private const int IgniteClip = 11;

        /// <summary>Đoạn mặc định của Hồi Máu: 3,9 giây âm sắc như chuông, lên nhanh rồi tan dần.</summary>
        private const int HealClip = 12;

        /// <summary>Authentic 44.1 kHz Riot Summoner Flash cast SFX extracted from Common.wad.client.</summary>
        public static SoundCue Flash()
        {
            return new SoundCue
            {
                Clip = "sfx_summoner_flash",
                Volume = 0.92f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Summoner Ignite initial strike SFX.</summary>
        public static SoundCue IgniteImpact()
        {
            return new SoundCue
            {
                Clip = "sfx_summoner_ignite_hit",
                Volume = 0.94f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Summoner Ignite continuous burn loop SFX.</summary>
        public static SoundCue IgniteBurn()
        {
            return new SoundCue
            {
                Clip = "sfx_summoner_ignite_burn",
                Volume = 0.68f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Thời gian vào dần của tiếng lửa cháy sau cú va chạm.</summary>
        public const float IgniteBurnFadeIn = 0.25f;

        /// <summary>Thời gian tiếng lửa nhỏ dần ở cuối đợt cháy, để nghe lửa lụi chứ không tắt phụt.</summary>
        public const float IgniteBurnFadeOut = 1.2f;

        /// <summary>Authentic 44.1 kHz Riot Summoner Heal cast SFX.</summary>
        public static SoundCue Heal()
        {
            return new SoundCue
            {
                Clip = "sfx_summoner_heal",
                Volume = 0.88f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Recall channel start SFX.</summary>
        public static SoundCue RecallStart()
        {
            return new SoundCue
            {
                Clip = "sfx_recall_cast",
                Volume = 0.72f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Recall arrival/finish SFX.</summary>
        public static SoundCue RecallFinish()
        {
            return new SoundCue
            {
                Clip = "sfx_recall_finish",
                Volume = 0.85f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot gold coin clink SFX on last-hit / bounty.</summary>
        public static SoundCue GoldCoin()
        {
            return new SoundCue
            {
                Clip = "sfx_gold_coin",
                Volume = 0.74f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Sight Ward placement SFX.</summary>
        public static SoundCue WardPlace()
        {
            return new SoundCue
            {
                Clip = "sfx_ward_place",
                Volume = 0.80f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Turret targeting warning beep when tower locks onto the player.</summary>
        public static SoundCue TurretAggroWarning()
        {
            return new SoundCue
            {
                Clip = "sfx_turret_aggro",
                Volume = 0.90f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Champion Level-Up fanfare SFX.</summary>
        public static SoundCue LevelUp()
        {
            return new SoundCue
            {
                Clip = "sfx_level_up",
                Volume = 0.88f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Authentic 44.1 kHz Riot Rune / Keystone proc SFX across all 5 rune trees.</summary>
        public static SoundCue RuneProc(int runeId)
        {
            string clip = null;
            float vol = 0.86f;
            if (runeId == RuneCatalog.Electrocute) { clip = "sfx_rune_electrocute"; vol = 0.95f; }
            else if (runeId == RuneCatalog.DarkHarvest) { clip = "sfx_rune_dark_harvest"; vol = 0.92f; }
            else if (runeId == RuneCatalog.HailOfBlades) { clip = "sfx_rune_hail_of_blades"; vol = 0.88f; }
            else if (runeId == RuneCatalog.Conqueror) { clip = "sfx_rune_conqueror"; vol = 0.90f; }
            else if (runeId == RuneCatalog.LethalTempo) { clip = "sfx_rune_lethal_tempo"; vol = 0.88f; }
            else if (runeId == RuneCatalog.PressTheAttack) { clip = "sfx_rune_pta"; vol = 0.92f; }
            else if (runeId == RuneCatalog.FleetFootwork) { clip = "sfx_rune_fleet"; vol = 0.86f; }
            else if (runeId == RuneCatalog.ArcaneComet) { clip = "sfx_rune_comet"; vol = 0.92f; }
            else if (runeId == RuneCatalog.SummonAery) { clip = "sfx_rune_aery"; vol = 0.82f; }
            else if (runeId == RuneCatalog.PhaseRush) { clip = "sfx_rune_phase_rush"; vol = 0.88f; }
            else if (runeId == RuneCatalog.NimbusCloak) { clip = "sfx_rune_nimbus"; vol = 0.80f; }
            else if (runeId == RuneCatalog.NullifyingOrb) { clip = "sfx_rune_nullifying_orb"; vol = 0.86f; }
            else if (runeId == RuneCatalog.GraspOfTheUndying) { clip = "sfx_rune_grasp"; vol = 0.90f; }
            else if (runeId == RuneCatalog.Aftershock) { clip = "sfx_rune_aftershock"; vol = 0.94f; }
            else if (runeId == RuneCatalog.BonePlating) { clip = "sfx_rune_bone_plating"; vol = 0.84f; }
            else if (runeId == RuneCatalog.ShieldBash) { clip = "sfx_rune_shield_bash"; vol = 0.88f; }
            else if (runeId == RuneCatalog.Demolish) { clip = "sfx_rune_demolish"; vol = 0.96f; }
            else if (runeId == RuneCatalog.FirstStrike) { clip = "sfx_rune_first_strike"; vol = 0.90f; }
            else if (runeId == RuneCatalog.GlacialAugment) { clip = "sfx_rune_glacial"; vol = 0.88f; }
            else
            {
                // Minor runes (Triumph, Taste of Blood, Sudden Impact, Cheap Shot, Scorch, etc.) use their tree's signature sound at a crisp subtle level
                RuneDefinition def = RuneCatalog.Find(runeId);
                if (def != null)
                {
                    vol = 0.68f;
                    if (def.TreeId == RuneCatalog.Domination) clip = "sfx_rune_dark_harvest";
                    else if (def.TreeId == RuneCatalog.Precision) clip = "sfx_rune_fleet";
                    else if (def.TreeId == RuneCatalog.Sorcery) clip = "sfx_rune_aery";
                    else if (def.TreeId == RuneCatalog.Resolve) clip = "sfx_rune_bone_plating";
                    else clip = "sfx_rune_first_strike";
                }
            }
            if (string.IsNullOrEmpty(clip))
            {
                return null;
            }
            return new SoundCue
            {
                Clip = clip,
                Volume = vol,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng thử khi người chơi thả thanh âm lượng: nghe được ngay mức vừa chọn.</summary>
        public static SoundCue Preview()
        {
            return new SoundCue
            {
                Clip = "sfx_summoner_flash",
                Volume = 0.72f,
                Bus = SoundBus.Effects
            };
        }

        // ----- Âm thanh Phòng Chọn Tướng & UI Gốc Riot Games -----

        /// <summary>Nhạc nền chọn tướng Tournament Draft gốc của LMHT.</summary>
        public static SoundCue ChampSelectDraftMusic()
        {
            return new SoundCue
            {
                Clip = "champ_select_draft",
                Volume = 0.5f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Nhạc nền 60 giây cuối cùng căng thẳng của phòng chọn tướng LMHT.</summary>
        public static SoundCue ChampSelectFinal60s()
        {
            return new SoundCue
            {
                Clip = "champ_select_final_60s",
                Volume = 0.6f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Âm thanh mở đầu khi vào phòng chọn tướng (10 ban intro).</summary>
        public static SoundCue ChampSelectIntro()
        {
            return new SoundCue
            {
                Clip = "champ_select_intro",
                Volume = 0.85f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng khóa tướng (Lock In) chuẩn của LMHT.</summary>
        public static SoundCue ChampSelectLockIn()
        {
            return new SoundCue
            {
                Clip = "champ_select_lock_in",
                Volume = 0.95f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Âm thanh kèn chiến thắng/anh hùng stinger khi khóa tướng.</summary>
        public static SoundCue ChampSelectStinger()
        {
            return new SoundCue
            {
                Clip = "champ_select_stinger",
                Volume = 0.85f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng bấm chọn một tướng trong danh sách.</summary>
        public static SoundCue ChampSelectPick()
        {
            return new SoundCue
            {
                Clip = "champ_select_pick",
                Volume = 0.8f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng click nút bấm Hextech UI.</summary>
        public static SoundCue ButtonClick()
        {
            return new SoundCue
            {
                Clip = "button_click",
                Volume = 0.7f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng rê chuột hover nút bấm Hextech UI.</summary>
        public static SoundCue ButtonHover()
        {
            return new SoundCue
            {
                Clip = "button_hover",
                Volume = 0.5f,
                Bus = SoundBus.Effects
            };
        }

        // ----- Âm thanh Chiến đấu trong trận (Riot Official Wwise SFX cho từng tướng, chất liệu mục tiêu & Lính) -----

        /// <summary>Target surface material used by Riot Wwise Switch Containers & material impact VFX.</summary>
        public enum TargetMaterial
        {
            Flesh = 0,
            Stone = 1,
            Metal = 2,
            Wood = 3,
            Shield = 4
        }

        private static readonly float[] SubtlePitchVariants = { 0.97f, 1.0f, 1.03f, 0.985f };

        /// <summary>Resolves the authentic LoL impact surface material for a target unit (Shield overrides body material).</summary>
        public static TargetMaterial MaterialOf(UnitKind kind, MinionType minionType, bool hasShield = false)
        {
            if (hasShield)
            {
                return TargetMaterial.Shield;
            }
            if (kind == UnitKind.Tower || kind == UnitKind.Inhibitor || kind == UnitKind.Nexus)
            {
                return TargetMaterial.Stone;
            }
            if (kind == UnitKind.Ward || kind == UnitKind.Dummy)
            {
                return TargetMaterial.Wood;
            }
            if (kind == UnitKind.Minion && (minionType == MinionType.Cannon || minionType == MinionType.Super))
            {
                return TargetMaterial.Metal;
            }
            return TargetMaterial.Flesh;
        }

        /// <summary>Weapon swing / windup SFX (OnCast) for each champion's weapon (fists/kicks, katana, twin gauntlet blades).</summary>
        public static SoundCue BasicAttackCast(ChampionId champion, int swingIndex)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug))
            {
                return null;
            }
            int variant = (System.Math.Abs(swingIndex) % 3) + 1;
            float vol = champion == ChampionId.LeeSin ? 0.60f : 0.66f;
            float pitch = SubtlePitchVariants[System.Math.Abs(swingIndex) % SubtlePitchVariants.Length];
            return new SoundCue
            {
                Clip = "sfx_" + slug + "_aa_cast_" + variant,
                Volume = vol,
                Pitch = pitch,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Energy shield absorb SFX when striking a shielded unit.</summary>
        public static SoundCue ShieldAbsorbHit(int hitIndex)
        {
            return new SoundCue
            {
                Clip = "sfx_shield_hit",
                Volume = 0.86f,
                Pitch = SubtlePitchVariants[System.Math.Abs(hitIndex) % SubtlePitchVariants.Length],
                Bus = SoundBus.Effects
            };
        }

        /// <summary>HD 44.1 kHz weapon basic-attack hit SFX matched to champion weapon and target material (Flesh/Stone/Metal/Wood/Shield).</summary>
        public static SoundCue BasicAttackHit(ChampionId champion, TargetMaterial material, int hitIndex)
        {
            if (material == TargetMaterial.Shield)
            {
                return ShieldAbsorbHit(hitIndex);
            }
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug))
            {
                return BasicAttack();
            }
            float pitch = SubtlePitchVariants[System.Math.Abs(hitIndex) % SubtlePitchVariants.Length];
            int matVar = (System.Math.Abs(hitIndex) % 2) + 1;
            if (material == TargetMaterial.Stone)
            {
                return new SoundCue
                {
                    Clip = "sfx_" + slug + "_aa_stone_" + matVar,
                    Volume = 0.88f,
                    Pitch = pitch,
                    Bus = SoundBus.Effects
                };
            }
            if (material == TargetMaterial.Metal)
            {
                return new SoundCue
                {
                    Clip = "sfx_" + slug + "_aa_metal_" + matVar,
                    Volume = 0.88f,
                    Pitch = pitch,
                    Bus = SoundBus.Effects
                };
            }
            if (material == TargetMaterial.Wood)
            {
                return new SoundCue
                {
                    Clip = "sfx_" + slug + "_aa_wood_" + matVar,
                    Volume = 0.85f,
                    Pitch = pitch,
                    Bus = SoundBus.Effects
                };
            }
            int variant = (System.Math.Abs(hitIndex) % 3) + 1;
            return new SoundCue
            {
                Clip = "sfx_" + slug + "_aa_" + variant,
                Volume = 0.86f,
                Pitch = pitch,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng đòn đánh thường gốc Riot theo từng tướng (Lee Sin, Yasuo, Zed).</summary>
        public static SoundCue BasicAttack(ChampionId champion)
        {
            return BasicAttackHit(champion, TargetMaterial.Flesh, 0);
        }

        /// <summary>Tiếng đòn đánh thường mặc định.</summary>
        public static SoundCue BasicAttack()
        {
            return new SoundCue
            {
                Clip = "sfx_leesin_aa",
                Volume = 0.65f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Zed innate passive (Contempt for the Weak) shadow proc SFX.</summary>
        public static SoundCue ZedPassiveHit()
        {
            return new SoundCue
            {
                Clip = "sfx_zed_passive",
                Volume = 0.90f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Summoner's Rift minion weapon attack cast SFX (melee axe/sword, caster bolt, siege cannon).</summary>
        public static SoundCue MinionAttackCast(MinionType type, int index)
        {
            float pitch = SubtlePitchVariants[System.Math.Abs(index) % SubtlePitchVariants.Length];
            if (type == MinionType.Cannon)
            {
                return new SoundCue { Clip = "sfx_minion_cannon_cast", Volume = 0.42f, Pitch = pitch, Bus = SoundBus.Effects };
            }
            if (type == MinionType.Caster)
            {
                return new SoundCue { Clip = "sfx_minion_caster_cast", Volume = 0.25f, Pitch = pitch, Bus = SoundBus.Effects };
            }
            return new SoundCue { Clip = "sfx_minion_melee_cast", Volume = 0.22f, Pitch = pitch, Bus = SoundBus.Effects };
        }

        /// <summary>Summoner's Rift minion weapon impact SFX (melee, caster, cannon, super).</summary>
        public static SoundCue MinionAttackHit(MinionType type, int index)
        {
            float pitch = SubtlePitchVariants[System.Math.Abs(index) % SubtlePitchVariants.Length];
            if (type == MinionType.Cannon)
            {
                return new SoundCue { Clip = "sfx_minion_cannon_hit", Volume = 0.40f, Pitch = pitch, Bus = SoundBus.Effects };
            }
            if (type == MinionType.Super)
            {
                return new SoundCue { Clip = "sfx_minion_super_hit", Volume = 0.38f, Pitch = pitch, Bus = SoundBus.Effects };
            }
            if (type == MinionType.Caster)
            {
                return new SoundCue { Clip = "sfx_minion_caster_hit", Volume = 0.25f, Pitch = pitch, Bus = SoundBus.Effects };
            }
            return new SoundCue { Clip = "sfx_minion_melee_hit", Volume = 0.24f, Pitch = pitch, Bus = SoundBus.Effects };
        }

        /// <summary>Tiếng trụ Summoner's Rift bắn phát đạn năng lượng gốc Riot.</summary>
        public static SoundCue TowerShot()
        {
            return new SoundCue
            {
                Clip = "sfx_turret_shot",
                Volume = 0.78f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng đạn trụ nổ trúng mục tiêu gốc Riot.</summary>
        public static SoundCue TowerHit()
        {
            return new SoundCue
            {
                Clip = "sfx_turret_hit",
                Volume = 0.72f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng trụ sụp đổ vỡ vụn gốc Riot.</summary>
        public static SoundCue TowerDestroy()
        {
            return new SoundCue
            {
                Clip = "sfx_turret_destroy",
                Volume = 0.92f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng tung chiêu thức Q/W/E/R gốc Riot chính xác theo tướng và biến thể (Q1/Q2/Q3, W1/W2).</summary>
        public static SoundCue AbilityCast(ChampionId champion, int slot, int variant)
        {
            string clip = null;
            float vol = 0.85f;
            if (champion == ChampionId.LeeSin)
            {
                if (slot == 0) clip = variant >= 1 ? "sfx_leesin_q2" : "sfx_leesin_q1";
                else if (slot == 1) clip = "sfx_leesin_w";
                else if (slot == 2) clip = "sfx_leesin_e";
                else if (slot == 3) { clip = "sfx_leesin_r"; vol = 0.95f; }
            }
            else if (champion == ChampionId.Yasuo)
            {
                if (slot == 0) clip = variant == 1 ? "sfx_yasuo_q3" : "sfx_yasuo_q";
                else if (slot == 1) clip = "sfx_yasuo_w";
                else if (slot == 2) clip = "sfx_yasuo_e";
                else if (slot == 3) { clip = "sfx_yasuo_r"; vol = 0.95f; }
            }
            else if (champion == ChampionId.Zed)
            {
                if (slot == 0) clip = "sfx_zed_q";
                else if (slot == 1) clip = variant >= 1 ? "sfx_zed_w2" : "sfx_zed_w";
                else if (slot == 2) clip = "sfx_zed_e";
                else if (slot == 3) { clip = "sfx_zed_r"; vol = 0.95f; }
            }
            if (!string.IsNullOrEmpty(clip))
            {
                return new SoundCue
                {
                    Clip = clip,
                    Volume = vol,
                    Bus = SoundBus.Effects
                };
            }
            return AbilityCast(slot);
        }

        /// <summary>Tiếng va chạm kỹ năng gốc Riot (Lee Sin Q1/R, Yasuo Q/W block, Zed Q/R pop).</summary>
        public static SoundCue AbilityImpact(ChampionId champion, int slot, int variant)
        {
            string clip = null;
            float vol = 0.82f;
            if (champion == ChampionId.LeeSin)
            {
                if (slot == 0 && variant == 0) clip = "sfx_leesin_q1_hit";
                else if (slot == 3) { clip = "sfx_leesin_r_hit"; vol = 0.95f; }
            }
            else if (champion == ChampionId.Yasuo)
            {
                if (slot == 0) clip = "sfx_yasuo_q_hit";
                else if (slot == 1) clip = "sfx_yasuo_w_hit";
            }
            else if (champion == ChampionId.Zed)
            {
                if (slot == 0) clip = "sfx_zed_q_hit";
                else if (slot == 2) { clip = "sfx_zed_e"; vol = 0.86f; }
                else if (slot == 3) { clip = "sfx_zed_r_pop"; vol = 0.95f; }
            }
            if (string.IsNullOrEmpty(clip))
            {
                return null;
            }
            return new SoundCue
            {
                Clip = clip,
                Volume = vol,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Tiếng tung chiêu thức Q (0), W (1), E (2), R (3) mặc định.</summary>
        public static SoundCue AbilityCast(int slot)
        {
            return AbilityCast(ChampionId.LeeSin, slot, 0);
        }

        /// <summary>Âm thanh thông báo hạ gục tướng địch.</summary>
        public static SoundCue KillAnnounce()
        {
            return new SoundCue
            {
                Clip = "champ_select_stinger",
                Volume = 0.8f,
                Bus = SoundBus.Voice
            };
        }

        // ----- Voiceline Tướng (Riot Official Choose/Ban VO), Announcer & Tactical Ping -----

        /// <summary>Voiceline chọn tướng / mở đầu trận của từng tướng (Lee Sin, Yasuo, Zed).</summary>
        public static SoundCue ChampionSelectVo(ChampionId champion)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug))
            {
                return null;
            }
            return new SoundCue
            {
                Clip = "vo_" + slug + "_select",
                Volume = 0.95f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Voiceline khi tung chiêu cuối (R) hoặc hạ gục đối thủ.</summary>
        public static SoundCue ChampionUltVo(ChampionId champion)
        {
            if (champion == ChampionId.Yasuo)
            {
                return new SoundCue { Clip = "vo_yasuo_r", Volume = 0.95f, Bus = SoundBus.Voice };
            }
            if (champion == ChampionId.LeeSin)
            {
                return new SoundCue { Clip = "vo_leesin_r", Volume = 0.95f, Bus = SoundBus.Voice };
            }
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug))
            {
                return null;
            }
            return new SoundCue
            {
                Clip = "vo_" + slug + "_ult",
                Volume = 0.95f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Yasuo Q3 signature wind battle cry ("Hasagi!").</summary>
        public static SoundCue YasuoQ3Shout()
        {
            return new SoundCue
            {
                Clip = "vo_yasuo_q3",
                Volume = 0.92f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Yasuo Q3 Gathering Storm ready: sáo tiêu ngũ cung ngắn trên nền gió rít nhẹ khi đủ 2 cộng dồn.</summary>
        public static SoundCue YasuoQ3ReadyWind()
        {
            return new SoundCue { Clip = "proc_yasuo_flute", Volume = 0.5f, Bus = SoundBus.Effects };
        }

        /// <summary>Katana khô gọn tăng theo nhịp Q1 (variant 0) rồi Q2 (variant 1, cao hơn một chút).</summary>
        public static SoundCue YasuoSteelRing(int variant)
        {
            return new SoundCue { Clip = "proc_yasuo_steel", Volume = 0.5f, Pitch = variant == 0 ? 1.0f : 1.12f, Bus = SoundBus.Effects };
        }

        /// <summary>Lốc bão trầm khi phóng Q3.</summary>
        public static SoundCue YasuoStorm()
        {
            return new SoundCue { Clip = "proc_yasuo_storm", Volume = 0.6f, Bus = SoundBus.Effects };
        }

        /// <summary>Gió ù đặc trưng khi dựng Tường Gió.</summary>
        public static SoundCue YasuoWindHum()
        {
            return new SoundCue { Clip = "proc_yasuo_wind_hum", Volume = 0.55f, Bus = SoundBus.Effects };
        }

        /// <summary>Lưỡi dao kim loại sắc lạnh của Zed.</summary>
        public static SoundCue ZedBlade()
        {
            return new SoundCue { Clip = "proc_zed_blade", Volume = 0.5f, Bus = SoundBus.Effects };
        }

        /// <summary>Bóng tối trầm đục khi Zed tung W/E.</summary>
        public static SoundCue ZedDarkThud()
        {
            return new SoundCue { Clip = "proc_zed_dark_thud", Volume = 0.65f, Bus = SoundBus.Effects };
        }

        /// <summary>Cộng hưởng đanh thép khi phi tiêu Q của bản thể và phân thân cùng trúng một mục tiêu.</summary>
        public static SoundCue ZedResonance()
        {
            return new SoundCue { Clip = "proc_zed_resonance", Volume = 0.6f, Bus = SoundBus.Effects };
        }

        /// <summary>Tiếng hơi khí công gọn của Lee Sin khi tung Q.</summary>
        public static SoundCue LeeSinChi()
        {
            return new SoundCue { Clip = "proc_leesin_chi", Volume = 0.5f, Bus = SoundBus.Effects };
        }

        /// <summary>Sóng âm vang nhẹ khi Q1 trúng (nhịp dấu ấn).</summary>
        public static SoundCue LeeSinSonicPulse()
        {
            return new SoundCue { Clip = "proc_leesin_sonic", Volume = 0.4f, Bus = SoundBus.Effects };
        }

        /// <summary>Chấn động mặt đất trầm lực khi Lee Sin dùng E.</summary>
        public static SoundCue LeeSinQuake()
        {
            return new SoundCue { Clip = "proc_leesin_quake", Volume = 0.7f, Bus = SoundBus.Effects };
        }

        /// <summary>Âm thanh đặc trưng (Stinger) khi khóa tướng.</summary>
        public static SoundCue ChampionStinger(ChampionId champion)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug))
            {
                return ChampSelectStinger();
            }
            return new SoundCue
            {
                Clip = "sfx_" + slug + "_stinger",
                Volume = 0.85f,
                Bus = SoundBus.Effects
            };
        }

        public static SoundCue VictoryFanfare()
        {
            return new SoundCue
            {
                Clip = "sfx_victory_fanfare",
                Volume = 0.95f,
                Bus = SoundBus.Voice
            };
        }

        public static SoundCue DefeatStinger()
        {
            return new SoundCue
            {
                Clip = "sfx_defeat_stinger",
                Volume = 0.95f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Âm thanh Ping chiến thuật (1=Đang tới, 2=Cảnh báo, 3=Cần hỗ trợ, 4=Kẻ địch biến mất).</summary>
        public static SoundCue TacticalPing(int pingKind)
        {
            string clip = "ping_omw";
            if (pingKind == 2) clip = "ping_danger";
            else if (pingKind == 3) clip = "ping_assist";
            else if (pingKind == 4) clip = "ping_missing";
            return new SoundCue
            {
                Clip = clip,
                Volume = 0.85f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Âm thanh đòn đánh Chí mạng gốc Riot theo từng tướng (xoay vòng 2 biến thể).</summary>
        public static SoundCue CriticalStrike(ChampionId champion, int hitIndex = 0)
        {
            string slug = ChampionAudioSlug(champion);
            if (!string.IsNullOrEmpty(slug))
            {
                int variant = (System.Math.Abs(hitIndex) % 2) + 1;
                return new SoundCue
                {
                    Clip = "sfx_" + slug + "_crit_" + variant,
                    Volume = 0.96f,
                    Pitch = SubtlePitchVariants[System.Math.Abs(hitIndex) % SubtlePitchVariants.Length],
                    Bus = SoundBus.Effects
                };
            }
            return CriticalStrike();
        }

        /// <summary>Âm thanh đòn đánh Chí mạng mặc định.</summary>
        public static SoundCue CriticalStrike()
        {
            return new SoundCue
            {
                Clip = "sfx_crit",
                Volume = 0.78f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Âm thanh phá vỡ 1 Lớp Giáp Trụ (+125 vàng).</summary>
        public static SoundCue TurretPlateBreak()
        {
            return new SoundCue
            {
                Clip = "sfx_plate_break",
                Volume = 0.82f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Âm thanh hoàn tác giao dịch trong Cửa hàng (Undo).</summary>
        public static SoundCue ShopUndo()
        {
            return new SoundCue
            {
                Clip = "sfx_shop_undo",
                Volume = 0.7f,
                Bus = SoundBus.Effects
            };
        }

        /// <summary>Voiceline di chuyển của tướng (xoay vòng 1..4).</summary>
        public static SoundCue ChampionMoveVo(ChampionId champion, int index)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug)) return null;
            int n = (index % 4) + 1;
            return new SoundCue
            {
                Clip = "vo_" + slug + "_move_" + n,
                Volume = 0.90f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Voiceline tấn công của tướng (xoay vòng 1..4).</summary>
        public static SoundCue ChampionAttackVo(ChampionId champion, int index)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug)) return null;
            int n = (index % 4) + 1;
            return new SoundCue
            {
                Clip = "vo_" + slug + "_atk_" + n,
                Volume = 0.92f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Voiceline khi tướng bị hạ gục.</summary>
        public static SoundCue ChampionDeathVo(ChampionId champion)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug)) return null;
            return new SoundCue
            {
                Clip = "vo_" + slug + "_death",
                Volume = 0.92f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Voiceline trêu chọc / tương tác giữa các tướng (phím T hoặc gặp tướng địch lần đầu).</summary>
        public static SoundCue ChampionTauntVo(ChampionId champion)
        {
            string slug = ChampionAudioSlug(champion);
            if (string.IsNullOrEmpty(slug)) return null;
            return new SoundCue
            {
                Clip = "vo_" + slug + "_taunt",
                Volume = 0.95f,
                Bus = SoundBus.Voice
            };
        }

        /// <summary>Voiceline hạ gục riêng (Lee Sin có câu Kill riêng, tướng khác dùng câu Ult).</summary>
        public static SoundCue ChampionKillVo(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin)
            {
                return new SoundCue { Clip = "vo_leesin_kill", Volume = 0.95f, Bus = SoundBus.Voice };
            }
            return ChampionUltVo(champion);
        }

        /// <summary>Tiếng hét chiến đấu đặc trưng (Yasuo chém Chí mạng, Zed tung Dấu Ấn Tử Thần R).</summary>
        public static SoundCue ChampionCritShout(ChampionId champion)
        {
            if (champion == ChampionId.Yasuo)
            {
                return new SoundCue { Clip = "vo_yasuo_crit", Volume = 0.88f, Bus = SoundBus.Voice };
            }
            return null;
        }

        public static SoundCue ChampionCastRShout(ChampionId champion)
        {
            if (champion == ChampionId.Zed)
            {
                return new SoundCue { Clip = "vo_zed_cast_r", Volume = 0.95f, Bus = SoundBus.Voice };
            }
            return ChampionUltVo(champion);
        }

        // ----- Giọng Announcer chính hãng Summoner's Rift -----

        public static SoundCue AnnouncerWelcome() => new SoundCue { Clip = "ann_welcome", Volume = 0.95f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerMinionsSpawn() => new SoundCue { Clip = "ann_minions", Volume = 0.92f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerFirstBlood() => new SoundCue { Clip = "ann_first_blood", Volume = 1.0f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerKill() => new SoundCue { Clip = "ann_kill", Volume = 0.95f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerShutdown() => new SoundCue { Clip = "ann_shutdown", Volume = 0.98f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerTurret() => new SoundCue { Clip = "ann_turret", Volume = 0.95f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerInhibitor() => new SoundCue { Clip = "ann_inhib", Volume = 0.95f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerInhibitorRespawn() => new SoundCue { Clip = "ann_inhib_respawn", Volume = 0.92f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerVictory() => new SoundCue { Clip = "ann_victory", Volume = 1.0f, Bus = SoundBus.Voice };
        public static SoundCue AnnouncerDefeat() => new SoundCue { Clip = "ann_defeat", Volume = 1.0f, Bus = SoundBus.Voice };

        private static string ChampionAudioSlug(ChampionId champion)
        {
            if (champion == ChampionId.LeeSin) return "leesin";
            if (champion == ChampionId.Yasuo) return "yasuo";
            if (champion == ChampionId.Zed) return "zed";
            return string.Empty;
        }

        /// <summary>Thời gian cháy của Thiêu Đốt, để tiếng lửa cháy kéo đúng bằng đó.</summary>
        public static float IgniteSeconds
        {
            get { return LeeSinKit.IgniteDuration; }
        }

        /// <summary>Tên đoạn theo số: lấy số trong tham số của địa chỉ trang nếu hợp lệ (1 đến 99), không thì dùng số mặc định.</summary>
        private static string ClipName(string queryKey, int fallback)
        {
            int index = fallback;
            int parsed;
            if (int.TryParse(AppConfig.QueryValue(queryKey), out parsed) && parsed >= 1 && parsed <= 99)
            {
                index = parsed;
            }
            return "spell_" + index.ToString("00");
        }
    }
}
