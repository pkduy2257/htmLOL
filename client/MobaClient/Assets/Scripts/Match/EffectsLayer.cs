using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Hiệu ứng pixel art của trận, vẽ bằng <see cref="PixelFxSheets"/> và phát bằng <see cref="EffectSprite"/>: vòng xoáy dưới chân, tia nổ,
    /// cột sáng, quả cầu khiên, ngọn lửa, dấu trên đầu, đạn phép, tia lửa văng, vệt dư (ảnh dư khi lướt). Các hàm giữ nguyên tên và ý nghĩa
    /// như bản 3D cũ nên chỗ gọi trong <see cref="MatchView"/> không đổi.
    /// </summary>
    public sealed class EffectsLayer : MonoBehaviour
    {
        private readonly System.Random random = new System.Random(5);
        private struct ScheduledEffect
        {
            public float Remaining;
            public System.Action Callback;
        }
        private sealed class DynamicFlashLight
        {
            public Light Light;
            public float Age;
            public float Duration;
            public float PeakIntensity;
        }
        private readonly List<ScheduledEffect> scheduled = new List<ScheduledEffect>();
        private readonly List<DynamicFlashLight> flashLights = new List<DynamicFlashLight>();

        /// <summary>Lớp hiệu ứng của trận đang chạy, để các đơn vị tự sinh ảnh dư khi lướt nhanh.</summary>
        public static EffectsLayer Current { get; private set; }

        private void Awake()
        {
            Current = this;
            VfxBudgetController.ResetMatchCounters();
            EffectSprite.PreWarmPool(transform, 64);
            StylizedVfxInstance.PreWarmPool(transform, 48);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = scheduled.Count - 1; i >= 0; i--)
            {
                ScheduledEffect item = scheduled[i];
                item.Remaining -= dt;
                if (item.Remaining <= 0f)
                {
                    scheduled.RemoveAt(i);
                    if (item.Callback != null)
                    {
                        item.Callback();
                    }
                }
                else
                {
                    scheduled[i] = item;
                }
            }

            for (int i = flashLights.Count - 1; i >= 0; i--)
            {
                DynamicFlashLight fl = flashLights[i];
                if (fl.Light == null || !fl.Light.enabled) continue;
                fl.Age += dt;
                if (fl.Age >= fl.Duration)
                {
                    fl.Light.enabled = false;
                    fl.Light.intensity = 0f;
                }
                else
                {
                    float t = fl.Age / fl.Duration;
                    float falloff = (1f - t) * (1f - t);
                    fl.Light.intensity = fl.PeakIntensity * falloff;
                }
            }
        }

        /// <summary>Spawns a pooled shadowless 3D Point Light splash (max 2 pooled lights, 0-GC, avoids URP AdditionalLight overdraw).</summary>
        public void FlashLight(Vector3 worldPos, Color color, float intensity = 2.6f, float range = 6.5f, float duration = 0.26f)
        {
            if (VfxBudgetController.IsCosmeticThrottled)
            {
                return;
            }
            DynamicFlashLight slot = null;
            for (int i = 0; i < flashLights.Count; i++)
            {
                if (flashLights[i].Light != null && !flashLights[i].Light.enabled)
                {
                    slot = flashLights[i];
                    break;
                }
            }
            if (slot == null && flashLights.Count < 2)
            {
                GameObject go = new GameObject("VfxFlashLight_" + flashLights.Count);
                go.transform.SetParent(transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                slot = new DynamicFlashLight { Light = light };
                flashLights.Add(slot);
            }
            else if (slot == null && flashLights.Count > 0)
            {
                slot = flashLights[0];
            }
            if (slot == null || slot.Light == null) return;

            slot.Light.transform.position = worldPos + new Vector3(0f, 0.65f, 0f);
            slot.Light.color = color;
            slot.Light.intensity = intensity;
            slot.Light.range = range;
            slot.Light.enabled = true;
            slot.Age = 0f;
            slot.Duration = Mathf.Max(0.08f, duration);
            slot.PeakIntensity = intensity;
        }

        /// <summary>Schedules a release-frame VFX callback synced to the champion's cast windup animation.</summary>
        public void Schedule(float delaySeconds, System.Action callback)
        {
            if (callback == null)
            {
                return;
            }
            if (delaySeconds <= 0.005f)
            {
                callback();
                return;
            }
            scheduled.Add(new ScheduledEffect { Remaining = delaySeconds, Callback = callback });
        }

        private void OnDestroy()
        {
            scheduled.Clear();
            EffectSprite.ClearPool();
            StylizedVfxInstance.ClearPool();
            if (Current == this)
            {
                Current = null;
            }
        }

        private EffectSprite Spawn(Texture2D[] frames, Vector3 position, float life, bool loop, bool flat, bool centered, VfxPriority priority = VfxPriority.GameplayCritical)
        {
            return EffectSprite.Spawn(transform, frames, position, PixelFxSheets.FramesPerSecond, life, loop, flat, centered, priority);
        }

        /// <summary>Dấu chỉ chỗ click: vòng nhỏ xoáy rồi tắt (xanh lá khi đi, đỏ khi đánh).</summary>
        public void ClickMarker(Vector3 position, Color color)
        {
            Spawn(PixelFxSheets.Ring(9, color, false), position + new Vector3(0f, 0.04f, 0f), 0.4f, false, true, true);
        }

        /// <summary>
        /// Viên đạn phép bay từ điểm bắn tới mục tiêu trong khoảng thời gian cho trước (trụ, lính đánh xa, xe pháo).
        /// Mục tiêu bị hủy giữa đường thì viên đạn tắt luôn.
        /// </summary>
        public void Bolt(Vector3 from, Transform target, Vector3 targetOffset, Color color, float duration)
        {
            if (target == null)
            {
                return;
            }
            // Authentic Riot projectile VFX (Turret / Ranged Minion / Siege Cannonball) sharing single 2048 atlas (0 extra SetPass)
            Vector3 to = target.position + targetOffset;
            Vector3 diff = to - from;
            float dist = Mathf.Max(0.1f, diff.magnitude);
            Vector3 vel = diff / Mathf.Max(0.05f, duration);
            bool isWarmSiege = color.r > 0.75f && color.g > 0.45f && color.b < 0.45f;
            bool isTurret = dist > 5.5f || (color.r > 0.85f && color.g > 0.7f);
            RiotVfxPreset preset = isTurret
                ? RiotVfxPreset.TurretShot
                : (isWarmSiege ? RiotVfxPreset.MinionSiegeShot : RiotVfxPreset.MinionRangedBolt);
            float sz = isTurret ? 0.56f : (isWarmSiege ? 0.42f : 0.32f);
            StylizedVfxInstance orb = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.CameraQuad,
                preset,
                from,
                Quaternion.identity,
                new Vector3(sz, sz, sz),
                duration,
                VfxPriority.GameplayCritical);
            if (orb != null)
            {
                orb.WithVelocity(vel).WithVelocityAlignedBillboard();
            }
        }

        /// <summary>
        /// Cột sáng bao quanh đơn vị (về nhà, hồi sinh, lên cấp) dùng texture gốc Riot Recall/Heal. duration âm là giữ mãi tới khi gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Column(Transform follow, Color color, float duration)
        {
            if (follow == null) return null;
            float life = duration < 0f ? -1f : duration;
            bool isHeal = color.g > color.b && color.g > 0.7f;
            RiotVfxPreset preset = isHeal ? RiotVfxPreset.SummonerHeal : RiotVfxPreset.SummonerRecall;
            StylizedVfxInstance ring = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                preset,
                follow.position + new Vector3(0f, 0.06f, 0f),
                Quaternion.identity,
                new Vector3(1.45f, 1f, 1.45f),
                life,
                VfxPriority.GameplayCritical);
            if (ring != null)
            {
                ring.WithFollow(follow, new Vector3(0f, 0.06f, 0f)).WithSpin(new Vector3(0f, 95f, 0f));
                return ring.gameObject;
            }
            return null;
        }

        /// <summary>Tắt sớm một hiệu ứng đang giữ (cột về nhà khi bị hủy hoặc đã về tới nơi, dấu Q khi đã dùng).</summary>
        public void Stop(GameObject shown)
        {
            if (shown == null)
            {
                return;
            }
            RiotVfxProxy riotProxy = shown.GetComponent<RiotVfxProxy>();
            if (riotProxy != null)
            {
                if (riotProxy.Handle != null)
                {
                    RiotVfxPlayer.Stop(riotProxy.Handle, true);
                    riotProxy.Handle = null;
                }
                Destroy(shown);
                return;
            }
            StylizedVfxInstance vfx3d = shown.GetComponent<StylizedVfxInstance>();
            if (vfx3d != null)
            {
                vfx3d.Stop();
                return;
            }
            EffectSprite effect = shown.GetComponent<EffectSprite>();
            if (effect != null)
            {
                effect.Stop();
            }
            else
            {
                Destroy(shown);
            }
        }

        /// <summary>Chấm nhỏ để lại phía sau đạn bay, tan dần bằng rải điểm (Tầng 2 - CosmeticSecondary).</summary>
        public void Trail(Vector3 position, Color color, float size)
        {
            int pixels = Mathf.Max(2, Mathf.RoundToInt(size * 5f));
            EffectSprite dot = Spawn(PixelFxSheets.Dot(pixels, color), position, 0.25f, false, false, true, VfxPriority.CosmeticSecondary);
            if (dot != null) dot.Dithered(new float[] { 0f, 0.35f, 0.65f, 0.9f });
        }

        /// <summary>Tia năng lượng mềm mại văng ra khi va chạm (Tầng 2 - CosmeticSecondary).</summary>
        public void Shatter(Vector3 position, Color color, int count, float speed)
        {
            int sparks = Mathf.Clamp(count / 2, 2, 5);
            for (int index = 0; index < sparks; index++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float lift = 0.45f + (float)random.NextDouble() * 0.65f;
                float force = speed * (0.45f + (float)random.NextDouble() * 0.55f);
                Color shown = Color.Lerp(color, Color.white, 0.25f + (float)random.NextDouble() * 0.25f);
                float life = 0.24f + (float)random.NextDouble() * 0.16f;
                Vector3 velocity = new Vector3(Mathf.Cos(angle) * force, lift * speed * 0.85f, Mathf.Sin(angle) * force);
                EffectSprite spark = Spawn(PixelFxSheets.Dot(2, shown), position, life, false, false, true, VfxPriority.CosmeticSecondary);
                if (spark == null) continue;
                spark.Additive().Moving(velocity, -7.5f);
                spark.transform.localScale *= 0.28f;
            }
        }

        /// <summary>Sóng vòng xoáy tỏa ra dưới chân (dậm đất, lên cấp, về nhà). radius tính bằng mét.</summary>
        public void Ring(Vector3 center, float radius, Color color)
        {
            int pixels = Mathf.Max(8, Mathf.RoundToInt(radius * PixelView.PixelsPerMeter));
            Spawn(PixelFxSheets.Ring(pixels, color, true), center + new Vector3(0f, 0.04f, 0f), 0.56f, false, true, true)
                .Growing(0.68f, 1.18f)
                .Additive();
        }

        /// <summary>Tia nổ tám hướng quanh một điểm. size tính bằng mét (đường kính gần đúng).</summary>
        public void Burst(Vector3 center, float size, Color color)
        {
            int pixels = Mathf.Max(5, Mathf.RoundToInt(size * 9f));
            Spawn(PixelFxSheets.Burst(pixels, color), center, 0.46f, false, false, true)
                .Growing(0.66f, 1.18f)
                .Additive();
        }

        /// <summary>Lên cấp bằng pixel-art VfxSmith (chỉ gọi khi F8 bật); trả về false nếu thiếu asset để nơi gọi dùng hiệu ứng Riot.</summary>
        public bool PixelLevelUp(Vector3 feet)
        {
            return VfxSmithSheetLoader.Play(transform, VfxSmithSheetLoader.LevelUp, feet, 0.35f, false, VfxPriority.GameplayCritical) != null;
        }

        /// <summary>
        /// Yasuo Q1/Q2 Steel Tempest on-hit: 1 razor-thin diagonal crimson cut + 5 tiny fast blood streaks fading in ~0.25s (no ground puddles, Riot REF scale).
        /// </summary>
        public void YasuoBloodSlashImpact(Vector3 chest, Vector3 groundPos, Vector3 hitDirection)
        {
            // F8 bật: dùng vết rạch pixel-art của VfxSmith, quay theo hướng nhát đâm và dịch về phía camera để không chìm vào model mục tiêu.
            if (VfxSmithSheetLoader.Enabled)
            {
                float roll = VfxSmithSheetLoader.RollForGroundDirection(hitDirection);
                EffectSprite pixelSlash = VfxSmithSheetLoader.PlayOriented(transform, VfxSmithSheetLoader.SwordSlash, chest, 1.1f, roll, 1.6f, Color.white, 0f, VfxPriority.GameplayCritical);
                if (pixelSlash != null)
                {
                    return;
                }
            }
            Color deepCrimson = new Color(0.50f, 0.035f, 0.05f, 0.94f);   // #80090D
            Color brightCrimson = new Color(0.72f, 0.07f, 0.09f, 0.96f);  // #B81217

            // 1 sleek, razor-thin diagonal crimson slash mark right on target chest
            EffectSprite slash = Spawn(PixelFxSheets.BloodSlash(10, brightCrimson), chest, 0.22f, false, false, true, VfxPriority.GameplayCritical);
            if (slash != null)
            {
                slash.Growing(0.70f, 1.05f);
                slash.transform.localScale *= 0.45f;
            }

            // 5 tiny, fine crimson blood streaks bursting swiftly outward and fading cleanly in ~0.25s (25-30% of prior droplet size, zero ground puddles)
            for (int i = 0; i < 5; i++)
            {
                float angle = (i / 5f) * Mathf.PI * 1.4f - 0.7f + ((float)random.NextDouble() - 0.5f) * 0.35f;
                float force = 3.2f + (float)random.NextDouble() * 1.8f;
                float lift = 1.2f + (float)random.NextDouble() * 1.1f;
                Color dropCol = (i % 2 == 0) ? brightCrimson : deepCrimson;
                EffectSprite drop = Spawn(PixelFxSheets.BloodDrop(2, dropCol), chest, 0.22f + (float)random.NextDouble() * 0.05f, false, false, true, VfxPriority.GameplayCritical);
                if (drop == null) continue;
                drop.Moving(new Vector3(Mathf.Cos(angle) * force, lift, Mathf.Sin(angle) * force), -12.0f);
                drop.transform.localScale *= (0.10f + (float)random.NextDouble() * 0.04f);
            }
        }

        /// <summary>
        /// Phát một lượt hiệu ứng gốc cắt từ video kỹ năng (tờ khung fx_&lt;tên&gt;, 25 khung mỗi giây); trả về false nếu thiếu tranh để nơi gọi dùng
        /// hiệu ứng tự vẽ. follow khác null thì hiệu ứng bám theo đơn vị.
        /// </summary>
        public bool GameEffect(string name, Vector3 position, Transform follow, float lift)
        {
            Texture2D[] frames = PixelFxSheets.GameFx(name);
            if (frames == null)
            {
                return false;
            }
            EffectSprite sprite = EffectSprite.Spawn(transform, frames, position + new Vector3(0f, lift, 0f), 25f, frames.Length / 25f, false, false, true);
            if (follow != null)
            {
                sprite.Following(follow, new Vector3(0f, lift, 0f));
            }
            return true;
        }

        /// <summary>Lee Sin W1 Safeguard [STEP-06D]: Data-driven Riot LeeSin_Base_W_Shield + Passive Flurry hands.</summary>
        public void Shield(Transform follow, Color color)
        {
            if (follow == null) return;
            RiotVfxPlayer.Play("leesin_w1_shield", follow.position, Quaternion.identity, follow, 1f, 2.0f);
            LeeSinPassiveFlurry(follow, 3.0f);
        }

        /// <summary>Lee Sin W2 Iron Will [STEP-06D]: Data-driven Riot LeeSin_Base_W_IronWill_Armor + Passive Flurry hands.</summary>
        public void LeeSinW2FootRing(Transform follow, float duration)
        {
            if (follow == null) return;
            RiotVfxPlayer.Play("leesin_w2_ironwill", follow.position, Quaternion.identity, follow, 1f, Mathf.Max(0.8f, duration));
            LeeSinPassiveFlurry(follow, Mathf.Max(2.5f, duration));
        }

        /// <summary>Lee Sin Passive Flurry [STEP-06D]: Data-driven Riot LeeSin_Base_P_Buf_L/R attached to L_Hand & R_Hand .skl bones.</summary>
        public void LeeSinPassiveFlurry(Transform follow, float duration = 3.0f)
        {
            if (follow == null) return;
            RiotVfxPlayer.Play("leesin_passive_flurry", follow.position, Quaternion.identity, follow, 1f, Mathf.Max(0.8f, duration));
        }

        /// <summary>
        /// Vòng xoáy gió quanh chân đi theo đơn vị (khiên, lên cấp, hồi sinh, về nhà): hoạt ảnh gốc của video mẫu, nhuộm một phần theo
        /// màu truyền vào. duration âm là vòng giữ mãi tới khi gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Swirl(Transform follow, Color color, float duration)
        {
            float life = duration;
            if (duration < 0f)
            {
                life = -1f;
            }
            EffectSprite swirl = Spawn(PixelFxSheets.Swirl(), follow.position, life, true, false, true);
            swirl.Following(follow, new Vector3(0f, 0.55f, 0f));
            swirl.Tinted(color, 0.5f);
            swirl.Dithered(new float[] { 0f, 0f, 0f, 0.4f, 0.75f });
            return swirl.gameObject;
        }

        /// <summary>
        /// Vòng sáng xoay quanh chân đi theo đơn vị suốt duration giây (vòng cam của Ý chí sắt trong video chiêu chính thức): vòng xoáy năng lượng
        /// nằm phẳng trên sân. duration âm là giữ mãi tới khi gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Aura(Transform follow, float radiusMeters, Color color, float duration)
        {
            float life = duration;
            if (duration < 0f)
            {
                life = -1f;
            }
            int pixels = Mathf.Max(8, Mathf.RoundToInt(radiusMeters * PixelView.PixelsPerMeter));
            EffectSprite aura = Spawn(PixelFxSheets.Ring(pixels, color, false), follow.position, life, true, true, true);
            aura.Following(follow, new Vector3(0f, 0.04f, 0f));
            return aura.gameObject;
        }

        // ----- Thiêu Đốt -----

        /// <summary>Màu lửa của Thiêu Đốt: cam đậm.</summary>
        private static readonly Color FireColor = new Color(1f, 0.5f, 0.1f);

        /// <summary>
        /// Quả cầu lửa bay từ tay người dùng tới mục tiêu trong duration giây, đầu xoay theo hướng bay trên màn hình, để lại chấm lửa sau đuôi.
        /// Mục tiêu bị hủy giữa đường thì quả cầu tắt.
        /// </summary>
        public void Fireball(Vector3 from, Transform target, Vector3 targetOffset, float duration)
        {
            if (target == null)
            {
                return;
            }
            EffectSprite ball = Spawn(PixelFxSheets.Fireball(), from, duration, true, false, true);
            ball.Homing(from, target, targetOffset, duration);
            ball.Trailing(FireColor, 0.5f, 0.03f);
            Vector3 travel = target.position + targetOffset - from;
            float onRight = Vector3.Dot(travel, PixelView.Right);
            float onUp = Vector3.Dot(travel, PixelView.Up);
            ball.SetRoll(Mathf.Atan2(onUp, onRight) * Mathf.Rad2Deg);
        }

        /// <summary>Quả cầu lửa trúng mục tiêu: tia nổ cam, vòng sóng đỏ dưới chân, tia lửa văng và vài đốm lửa bay lên. feet là chân, height là chiều cao thân (mét).</summary>
        public void IgniteImpact(Vector3 feet, float height)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Burst(chest, 2f, FireColor);
            Ring(feet, 1.5f, new Color(1f, 0.35f, 0.1f));
            Shatter(chest, FireColor, 12, 3.8f);
            for (int index = 0; index < 5; index++)
            {
                float across = ((float)random.NextDouble() - 0.5f) * 1.2f;
                Ember(chest + PixelView.Right * across, FireColor);
            }
        }

        /// <summary>Một đốm lửa nhỏ bay lên chậm rồi tắt dần bằng rải điểm (Tầng 2 - CosmeticSecondary).</summary>
        public void Ember(Vector3 position, Color color)
        {
            Color shown = Color.Lerp(color, new Color(1f, 0.85f, 0.3f), 0.4f);
            float sideways = ((float)random.NextDouble() - 0.5f) * 0.6f;
            float rise = 1.2f + (float)random.NextDouble() * 0.9f;
            EffectSprite ember = Spawn(PixelFxSheets.Dot(2, shown), position, 0.7f, false, false, true, VfxPriority.CosmeticSecondary);
            if (ember != null)
            {
                ember.Moving(PixelView.Right * sideways + new Vector3(0f, rise, 0f), -1.4f)
                    .Dithered(new float[] { 0f, 0f, 0.4f, 0.8f });
            }
        }

        /// <summary>
        /// Lửa bám thân người bị Thiêu Đốt (<see cref="PixelFxSheets.Burning"/>), đi theo đơn vị và nhả đốm lửa bay lên. Đặt hơi lệch về phía camera
        /// để lửa nằm trước hình tướng. duration âm là cháy mãi tới khi gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Burning(Transform follow, int widthPixels, int heightPixels, float duration)
        {
            if (follow == null) return null;
            float life = duration < 0f ? -1f : duration;
            // Authentic Riot 4x4 Flipbook Firealpha.tex for Summoner Ignite burn!
            StylizedVfxInstance fire = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.CameraQuad,
                RiotVfxPreset.SummonerIgnite,
                follow.position + new Vector3(0f, 0.95f, 0f),
                Quaternion.identity,
                new Vector3(1.15f, 1.35f, 1.15f),
                life,
                VfxPriority.GameplayCritical);
            if (fire != null)
            {
                fire.WithFollow(follow, new Vector3(0f, 0.95f, 0f)).WithBillboard();
                return fire.gameObject;
            }
            return null;
        }

        // ----- Hồi Máu -----

        /// <summary>Màu Hồi Máu như biểu tượng và hiệu ứng của game gốc: xanh lục tươi trong và sạch, nhạt dần về trắng bạc hà ở lõi.</summary>
        private static readonly Color HealGreen = new Color(0.4f, 0.95f, 0.52f);
        private static readonly Color HealPale = new Color(0.84f, 1f, 0.87f);

        /// <summary>
        /// Hồi Máu: quầng sáng xanh lục nhạt bốc lên quanh người, hai vòng sáng nở ra dưới chân, tia nổ trắng bạc hà ở ngực, và những dấu cộng cùng hạt sáng
        /// bay lên chậm rồi tan. follow là người được hồi (cột sáng bám theo khi người đó chạy), height là chiều cao thân (mét).
        /// </summary>
        public void Heal(Transform follow, float height)
        {
            Vector3 feet = follow.position;
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Column(follow, HealGreen, 1.5f);
            Aura(follow, 1.2f, HealGreen, 1.3f);
            Ring(feet, 2.2f, HealGreen);
            Ring(feet, 1.3f, HealPale);
            Burst(chest, 2.2f, HealPale);
            for (int index = 0; index < 7; index++)
            {
                float across = ((float)random.NextDouble() - 0.5f) * 1.6f;
                float rise = 0.7f + (float)random.NextDouble() * 0.6f;
                Vector3 start = feet + PixelView.Right * across + new Vector3(0f, 0.2f + (float)random.NextDouble() * height * 0.7f, 0f);
                EffectSprite cross = Spawn(PixelFxSheets.Cross(HealGreen), start, 1.6f, false, false, true, VfxPriority.CosmeticSecondary);
                if (cross != null) cross.Moving(new Vector3(0f, rise, 0f), 0f).Dithered(new float[] { 0f, 0f, 0f, 0f, 0.4f, 0.75f });
            }
            for (int index = 0; index < 14; index++)
            {
                float across = ((float)random.NextDouble() - 0.5f) * 1.8f;
                float rise = 0.9f + (float)random.NextDouble() * 1.1f;
                Color mote = Color.Lerp(HealGreen, Color.white, (float)random.NextDouble() * 0.7f);
                Vector3 start = feet + PixelView.Right * across + new Vector3(0f, (float)random.NextDouble() * height * 0.5f, 0f);
                EffectSprite dot = Spawn(PixelFxSheets.Dot(2, mote), start, 1.3f, false, false, true, VfxPriority.CosmeticSecondary);
                if (dot != null) dot.Moving(new Vector3(0f, rise, 0f), 0f).Dithered(new float[] { 0f, 0f, 0f, 0.4f, 0.8f });
            }
        }

        // ----- Dịch chuyển tức thời: Tốc Biến, Trăng Trối, Dấu Ấn Tử Thần -----

        /// <summary>Màu Tốc Biến như game gốc: nháy vàng chói, bóng và vệt chấm vàng nhạt.</summary>
        private static readonly Color FlashYellow = new Color(1f, 0.84f, 0.2f);
        private static readonly Color FlashPale = new Color(1f, 0.95f, 0.62f);

        /// <summary>Nơi tướng rời đi khi Tốc Biến, xem <see cref="BlinkDeparture"/>.</summary>
        public void FlashDeparture(Texture2D frame, Vector3 feet, float height)
        {
            StylizedVfxInstance burst = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.CameraQuad,
                RiotVfxPreset.SummonerFlash,
                feet + new Vector3(0f, height * 0.55f, 0f),
                Quaternion.identity,
                new Vector3(1.65f, 1.65f, 1.65f),
                0.32f,
                VfxPriority.GameplayCritical);
            if (burst != null)
            {
                burst.WithBillboard().WithScaleLerp(new Vector3(0.95f, 0.95f, 0.95f), new Vector3(2.15f, 2.15f, 2.15f), 0.55f);
            }
            Shatter(feet + new Vector3(0f, height * 0.5f, 0f), FlashYellow, 6, 3.2f);
        }

        /// <summary>Nơi tướng hiện ra khi Tốc Biến dùng texture gốc SummonerFlash.</summary>
        public void FlashArrival(Vector3 from, Vector3 feet, float height)
        {
            StylizedVfxInstance burst = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.CameraQuad,
                RiotVfxPreset.SummonerFlash,
                feet + new Vector3(0f, height * 0.55f, 0f),
                Quaternion.identity,
                new Vector3(1.55f, 1.55f, 1.55f),
                0.34f,
                VfxPriority.GameplayCritical);
            if (burst != null)
            {
                burst.WithBillboard().WithScaleLerp(new Vector3(1.85f, 1.85f, 1.85f), new Vector3(0.75f, 0.75f, 0.75f), 0.58f);
            }
            Shatter(feet + new Vector3(0f, height * 0.5f, 0f), FlashPale, 6, 3.0f);
        }

        /// <summary>
        /// Nơi tướng rời đi khi dịch chuyển tức thời: bóng đơn sắc của tướng đứng lại rồi tan, đĩa sáng bùng ra ở ngực chỉ trong ba khung (nháy bất chợt),
        /// vòng sóng dưới chân và tia lấp lánh văng ra. frame là khung hình đang hiện của tướng, feet là chân, height là chiều cao thân (mét),
        /// core là màu nháy, accent là màu bóng và lấp lánh.
        /// </summary>
        public void BlinkDeparture(Texture2D frame, Vector3 feet, float height, Color core, Color accent)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Ghost(frame, feet, accent, 0.92f, 0.3f, new float[] { 0f, 0.3f, 0.65f, 0.9f });
            Spawn(PixelFxSheets.Pop(10, core), chest, 0.3f, false, false, true);
            Ring(feet, 1.2f, core);
            Shatter(chest, accent, 8, 3.2f);
        }

        /// <summary>
        /// Nơi tướng hiện ra: đĩa sáng lớn hơn bùng lên rồi tắt, tia sáng đứng, vòng sóng, lấp lánh văng ra, và một vệt chấm sáng nối về nơi vừa rời đi (from)
        /// tan dần từ xa tới gần.
        /// </summary>
        public void BlinkArrival(Vector3 from, Vector3 feet, float height, Color core, Color accent)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Spawn(PixelFxSheets.Pop(14, core), chest, 0.3f, false, false, true);
            Spawn(PixelFxSheets.Flare(8, accent), chest, 0.5f, false, false, true);
            Ring(feet, 1.6f, core);
            Shatter(chest, accent, 10, 3.8f);

            Vector3 fromChest = from + new Vector3(0f, height * 0.5f, 0f);
            int dots = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(fromChest, chest) / 0.45f), 2, 14);
            Color streak = Color.Lerp(accent, Color.white, 0.4f);
            for (int index = 1; index < dots; index++)
            {
                float t = index / (float)dots;
                int pixels = 2;
                if (index % 2 == 0)
                {
                    pixels = 3;
                }
                Spawn(PixelFxSheets.Dot(pixels, streak), Vector3.Lerp(chest, fromChest, t), 0.18f + 0.18f * t, false, false, true)
                    .Dithered(new float[] { 0f, 0.35f, 0.65f, 0.9f });
            }
        }

        // ----- Yasuo -----

        /// <summary>Màu gió của Yasuo: trắng xanh ngọc.</summary>
        private static readonly Color WindColor = new Color(0.78f, 0.95f, 1f);

        /// <summary>Góc của một hướng trên mặt đất khi nhìn trên màn hình (độ), để xoay hiệu ứng dài theo hướng đó.</summary>
        private static float ScreenAngle(Vector3 direction)
        {
            float onRight = Vector3.Dot(direction, PixelView.Right);
            float onUp = Vector3.Dot(direction, PixelView.Up);
            return Mathf.Atan2(onUp, onRight) * Mathf.Rad2Deg;
        }

        /// <summary>Yasuo Q1/Q2 Steel Tempest [STEP-06D]: Data-driven Riot Yasuo_Base_Q_windstrike anchored on Weapon .skl bone.</summary>
        public void Thrust(Vector3 from, Vector3 direction, float lengthMeters, Transform caster = null)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            flatDir.Normalize();
            Quaternion look = Quaternion.LookRotation(flatDir, Vector3.up);
            float scaleMul = Mathf.Clamp(lengthMeters / 4.75f, 0.85f, 1.25f);
            // Do not pass caster as follow: LateUpdate overwrites sys.Position with Follow.position (y=0),
            // sinking the horizontal chest-height thrust blade into the ground. Keep thrust fixed at chest height y=0.95m.
            RiotVfxPlayer.Play("yasuo_q1_thrust", from + new Vector3(0f, 0.95f, 0f), look, null, scaleMul, 0.48f);
            FakeGroundGlowDecal.Spawn(from + flatDir * 2.15f, 2.35f * scaleMul, FakeGroundGlowDecal.YasuoCyanGlow, 0.42f);
        }

        // ----- Tương tác môi trường (bụi, lá, vệt mực, vết nứt) chạy qua RiotVfxPlayer nên dùng chung batch, không thêm SetPass -----

        /// <summary>Yasuo Q1/Q2: vệt bụi đất và vài lá Ionia nhỏ cuốn lên dọc đường đâm, nằm sát mặt đất.</summary>
        public void YasuoQ1GroundDust(Vector3 feet, Vector3 forward, float lengthMeters)
        {
            if (forward.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Quaternion along = Quaternion.LookRotation(forward.normalized, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);
            float scale = Mathf.Clamp(lengthMeters / 4.8f, 0.6f, 1.6f);
            RiotVfxPlayer.Play("yasuo_q1_ground_dust", feet + forward.normalized * (lengthMeters * 0.5f), along, null, scale);
        }

        /// <summary>Yasuo Q3 sẵn sàng (2 cộng dồn): luồng gió xoay dưới chân thổi bụi và lá nhẹ tản ra.</summary>
        public void YasuoQ3ReadyDust(Vector3 feet)
        {
            RiotVfxPlayer.Play("yasuo_q3_ready_dust", feet, Quaternion.identity);
        }

        /// <summary>Yasuo W: bụi và gió dạt sát mặt đường ở chân Tường Gió.</summary>
        public void YasuoWindWallBaseDust(Vector3 casterFeet, Vector3 forward)
        {
            if (forward.sqrMagnitude < 0.0001f)
            {
                return;
            }
            Vector3 f = forward.normalized;
            RiotVfxPlayer.Play("yasuo_w_base_dust", casterFeet + f * 1.6f, Quaternion.LookRotation(f, Vector3.up));
        }

        /// <summary>Zed W: vệt loang bóng mực co giãn dưới chân phân thân khi nó xuất hiện hoặc đổi chỗ.</summary>
        public void ZedInkStain(Vector3 feet)
        {
            RiotVfxPlayer.Play("zed_w_ink_stain", feet, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
        }

        /// <summary>Zed E: vệt xước khói mực cùng tia đỏ sẫm sát mặt đất quanh vòng chém.</summary>
        public void ZedEGroundScratch(Vector3 feet, float radiusMeters)
        {
            float scale = Mathf.Clamp(radiusMeters / 2.85f, 0.85f, 1.25f);
            RiotVfxPlayer.Play("zed_e_ground_scratch", feet, Quaternion.identity, null, scale);
        }

        /// <summary>Zed Q: bản thể và phân thân cùng trúng một mục tiêu thì tia đỏ và vòng cộng hưởng sắc hơn.</summary>
        public void ZedQResonance(Vector3 targetFeet)
        {
            RiotVfxPlayer.Play("zed_q_resonance", targetFeet, Quaternion.identity);
        }

        /// <summary>Lee Sin Q: nhịp sóng lan nhẹ trên mặt đất dưới dấu ấn sóng âm.</summary>
        public void LeeSinQMarkPulse(Vector3 targetFeet)
        {
            RiotVfxPlayer.Play("leesin_q1_mark_pulse", targetFeet, Quaternion.identity);
        }

        /// <summary>Lee Sin Q2: vòng sóng xung kích khí công cùng bụi khi tiếp đất.</summary>
        public void LeeSinQ2LandWave(Vector3 feet)
        {
            RiotVfxPlayer.Play("leesin_q2_land_wave", feet, Quaternion.identity);
        }

        /// <summary>Yasuo Q3 Tornado dark-grey smoky ground dust puff left trailing along the flight path.</summary>
        public void TornadoDustPuff(Vector3 groundPos)
        {
            StylizedVfxInstance dust = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.YasuoTornadoDustTrail,
                groundPos + new Vector3(0f, 0.045f, 0f),
                Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f),
                new Vector3(1.15f, 1f, 1.15f),
                0.85f,
                VfxPriority.GameplayCritical);
            if (dust != null)
            {
                dust.WithSpin(new Vector3(0f, 95f, 0f))
                    .WithScaleLerp(new Vector3(0.95f, 1f, 0.95f), new Vector3(1.85f, 1f, 1.85f), 0.55f);
            }
        }

        /// <summary>Yasuo E Sweeping Blade [STEP-06C.4]: Continuous wind ribbon trail + 2x2 dash smoke from Yasuo_Base_E_Dash.</summary>
        public void YasuoDashTrail(Transform follow)
        {
            if (follow == null) return;
            RiotVfxPlayer.Play("yasuo_e_dash", follow.position, follow.rotation, follow, 1f, 0.42f);
            FakeGroundGlowDecal.Spawn(follow.position, 1.85f, FakeGroundGlowDecal.YasuoCyanGlow, 0.42f, follow);
        }

        /// <summary>Lee Sin E1 Tempest [STEP-06C.4]: Data-driven LeeSin_Base_E_AOE_Explosion (dragon cracks + dust + flying rocks + physical bolts, ZERO blurry orange ring!).</summary>
        public void LeeSinDragonTempest(Vector3 feet, float radiusMeters)
        {
            float scale = Mathf.Clamp(radiusMeters / 4.2f, 0.85f, 1.30f);
            Moba.Client.Audio.SoundBank.Play(Moba.Client.Audio.SoundCues.LeeSinQuake(), feet, 0.9f);
            RiotVfxPlayer.Play("leesin_e_quake_ring", feet, Quaternion.identity, null, Mathf.Clamp(radiusMeters / 4.2f, 0.85f, 1.30f));
            RiotVfxPlayer.Play("leesin_e1_tempest", feet, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), null, scale);
        }

        /// <summary>Lee Sin E2 Cripple: crisp straight amber-gold light beam to crippled enemy + thin amber ground ring.</summary>
        public void LeeSinCrippleBeam(Vector3 fromFeet, Vector3 toFeet)
        {
            Vector3 start = fromFeet + new Vector3(0f, 0.95f, 0f);
            Vector3 end = toFeet + new Vector3(0f, 0.95f, 0f);
            Vector3 diff = end - start;
            float len = diff.magnitude;
            if (len < 0.2f) return;
            Quaternion look = Quaternion.LookRotation(diff / len, Vector3.up);
            StylizedVfxInstance beam = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.SpearThrustCone,
                RiotVfxPreset.LeeSinCrippleBeam,
                start,
                look,
                new Vector3(0.45f, 0.45f, len),
                0.30f,
                VfxPriority.GameplayCritical);
            if (beam != null)
            {
                beam.WithScaleLerp(new Vector3(0.55f, 0.55f, len), new Vector3(0.18f, 0.18f, len), 0.62f);
            }
        }

        /// <summary>Lee Sin E2 Cripple: thin amber-gold ring rotating cleanly beneath slowed victim.</summary>
        public void LeeSinCrippleMark(Transform target, float radiusMeters)
        {
            if (target == null) return;
            StylizedVfxInstance crest = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.LeeSinCrippleRing,
                target.position + new Vector3(0f, 0.06f, 0f),
                Quaternion.identity,
                new Vector3(radiusMeters, 1f, radiusMeters),
                0.85f,
                VfxPriority.GameplayCritical);
            if (crest != null)
            {
                crest.WithFollow(target, new Vector3(0f, 0.06f, 0f))
                    .WithSpin(new Vector3(0f, -135f, 0f));
            }
        }

        /// <summary>Lee Sin Q2 Resonating Strike [STEP-06D]: Data-driven Riot LeeSin_Base_Q_Dash_Trail anchored on Chest & R_Foot bones.</summary>
        public void LeeSinQ2Dash(Transform caster)
        {
            if (caster == null) return;
            RiotVfxPlayer.Play("leesin_q2_dash", caster.position, caster.rotation, caster, 1f, 0.60f);
            LeeSinPassiveFlurry(caster, 3.0f);
        }

        /// <summary>Lee Sin R Dragon's Rage [STEP-06C.4]: Data-driven LeeSin_Base_R_kick_cas + LeeSin_Base_R_impact (Swoop mesh + Shockwave + 4x1 Hit_Bolts + FireWave + BlastShapes).</summary>
        public void LeeSinKickShockwave(Vector3 casterFeet, Vector3 forward, Vector3? impactPos = null)
        {
            Vector3 flatDir = new Vector3(forward.x, 0f, forward.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            flatDir.Normalize();
            Quaternion look = Quaternion.LookRotation(flatDir, Vector3.up);
            RiotVfxPlayer.Play("leesin_r_kick", casterFeet, look);
        }

        /// <summary>Yasuo Q3 Tornado dark-grey swirling ground dust vortex under the funnel base.</summary>
        public GameObject TornadoGroundSwirl(Transform follow)
        {
            if (follow == null) return null;
            StylizedVfxInstance disc = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.YasuoTornadoDustTrail,
                follow.position + new Vector3(0f, 0.055f, 0f),
                Quaternion.identity,
                new Vector3(1.55f, 1f, 1.55f),
                -1f,
                VfxPriority.GameplayCritical);
            if (disc == null) return null;
            disc.WithFollow(follow, new Vector3(0f, 0.055f, 0f))
                .WithSpin(new Vector3(0f, 380f, 0f));
            return disc.gameObject;
        }

        /// <summary>Yasuo E-Q 360-degree wind slash [STEP-06C.4]: Data-driven Yasuo_Base_EQ_cas (5 authentic multi-emitter layers).</summary>
        public void WindSweep(Vector3 feet, float radiusMeters)
        {
            float scale = Mathf.Clamp(radiusMeters / 2.6f, 0.85f, 1.35f);
            RiotVfxPlayer.Play("yasuo_eq_slash", feet, Quaternion.identity, null, scale);
        }

        /// <summary>Projectile blocked by Yasuo Wind Wall: crisp pale-jade ripple + light wind sparks.</summary>
        public void WindBlock(Vector3 position)
        {
            StylizedVfxInstance ripple = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.YasuoGroundWindRing,
                position,
                Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.55f, 1f, 0.55f),
                0.24f,
                VfxPriority.GameplayCritical);
            if (ripple != null)
            {
                ripple.WithScaleLerp(new Vector3(0.45f, 1f, 0.45f), new Vector3(1.25f, 1f, 1.25f), 0.60f);
            }
            Shatter(position, new Color(0.75f, 0.90f, 0.94f), 4, 2.2f);
        }

        /// <summary>
        /// Yasuo's Wind Wall [STEP-06C.4]: Authentic Yasuo_Base_W_windwall1 multi-emitter system
        /// using Riot's real upright yasuo_w_windwall_mesh.scb (~5.4m wide x ~3.05m tall),
        /// dual scrolling wind curtains, rising 4x4 Yasuo_W_wind_wispy particles, jade base indicator, and ground crack/dust.
        /// </summary>
        public List<GameObject> WindWall(Transform follow, Vector3 axis, float halfWidthMeters)
        {
            List<GameObject> parts = new List<GameObject>(1);
            if (follow == null) return parts;

            Vector3 flatAxis = new Vector3(axis.x, 0f, axis.z);
            if (flatAxis.sqrMagnitude < 0.0001f) flatAxis = Vector3.right;
            flatAxis.Normalize();
            Vector3 normal = new Vector3(-flatAxis.z, 0f, flatAxis.x);
            Quaternion wallRot = Quaternion.LookRotation(normal, Vector3.up);
            float scale = Mathf.Clamp(Mathf.Max(halfWidthMeters * 2f, 5.2f) / 5.4f, 0.95f, 1.25f);
            GameObject proxy = RiotVfxPlayer.PlayAsGameObject("yasuo_w_windwall", follow.position, wallRot, follow, scale);
            FakeGroundGlowDecal.Spawn(follow.position, 3.25f * scale, FakeGroundGlowDecal.YasuoCyanGlow, 3.75f, follow);
            if (proxy != null)
            {
                parts.Add(proxy);
            }
            return parts;
        }

        // ----- Zed -----

        /// <summary>Màu bóng của Zed: tím đen; dấu và nhát quét của Zed: đỏ thẫm.</summary>
        private static readonly Color ShadowColor = new Color(0.32f, 0.12f, 0.42f);
        private static readonly Color DeathRed = new Color(0.86f, 0.14f, 0.2f);

        /// <summary>Zed W Living Shadow / Swap: dense ink-black smoke burst + crisp thin crimson ground ring.</summary>
        public void ShadowPuff(Vector3 feet, float height)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.45f, 0f);
            ZedInkStain(feet);
            Moba.Client.Audio.SoundBank.Play(Moba.Client.Audio.SoundCues.ZedDarkThud(), feet, 0.7f);
            StylizedVfxInstance smoke = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.EnergyShieldDome,
                RiotVfxPreset.ZedShadowSmoke,
                chest,
                Quaternion.identity,
                new Vector3(0.62f, 0.88f, 0.62f),
                0.38f,
                VfxPriority.GameplayCritical);
            if (smoke != null)
            {
                smoke.WithSpin(new Vector3(0f, 180f, 0f))
                    .WithScaleLerp(new Vector3(0.55f, 0.72f, 0.55f), new Vector3(1.25f, 1.48f, 1.25f), 0.58f);
            }

            StylizedVfxInstance ground = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.ZedShadowFootRing,
                feet + new Vector3(0f, 0.055f, 0f),
                Quaternion.identity,
                new Vector3(1.18f, 1f, 1.18f),
                0.42f,
                VfxPriority.GameplayCritical);
            if (ground != null)
            {
                ground.WithSpin(new Vector3(0f, -220f, 0f));
            }
            Shatter(chest, ShadowColor, 4, 2.0f);
        }

        /// <summary>Zed W Shadow [STEP-06C.4]: Authentic Zed_Base_Clone_idle rising ink-black 4x4 zed_shadowwisps + dark groundwave (ZERO pink foot ring!).</summary>
        public GameObject ZedShadowBodyWisp(Transform follow)
        {
            if (follow == null) return null;
            FakeGroundGlowDecal.Spawn(follow.position, 1.75f, FakeGroundGlowDecal.ZedCrimsonGlow, 4.5f, follow);
            return RiotVfxPlayer.PlayAsGameObject("zed_w_shadow_idle", follow.position, Quaternion.identity, follow);
        }

        /// <summary>Handled directly by zed_w_shadow_idle darkwave emitter (eliminates pink foot ring!).</summary>
        public GameObject ZedShadowFootRing(Transform follow)
        {
            return null;
        }

        /// <summary>Zed E Shadow Slash [STEP-06C.4]: Authentic Zed_Base_E_cas using Darksov_Gravitywell.scb + zed_e_slash + ink-black 4x4 shadow wisps (ZERO Xerath mesh, ZERO pink!).</summary>
        public void ShadowSlash(Vector3 feet, float radiusMeters)
        {
            ZedEGroundScratch(feet, radiusMeters);
            Moba.Client.Audio.SoundBank.Play(Moba.Client.Audio.SoundCues.ZedBlade(), feet, 0.8f);
            Moba.Client.Audio.SoundBank.Play(Moba.Client.Audio.SoundCues.ZedDarkThud(), feet, 0.8f);
            // F8 bật: Zed chưa có gói VfxSmith riêng, tạm xếp 4 nhát sword-slash quay 0/90/180/270 độ thành vòng chém; lớp đỏ thẫm lót dưới, lõi đen tuyền phủ trên.
            if (VfxSmithSheetLoader.Enabled && PixelZedSlashRing(feet + new Vector3(0f, 0.9f, 0f), radiusMeters))
            {
                return;
            }
            float scale = Mathf.Clamp(radiusMeters / 2.85f, 0.85f, 1.25f);
            RiotVfxPlayer.Play("zed_e_slash", feet, Quaternion.identity, null, scale);
            FakeGroundGlowDecal.Spawn(feet, radiusMeters * 1.05f, FakeGroundGlowDecal.ZedCrimsonGlow, 0.50f);
        }

        private bool PixelZedSlashRing(Vector3 center, float radiusMeters)
        {
            Color crimson = new Color(0.851f, 0.086f, 0.157f, 1f); // #D91628
            Color ink = new Color(0.039f, 0.039f, 0.047f, 1f);     // #0A0A0C
            float scale = Mathf.Clamp(radiusMeters / 2.4f, 0.8f, 1.2f) * 1.25f;
            bool any = false;
            for (int i = 0; i < 4; i++)
            {
                float roll = i * 90f + 20f;
                EffectSprite red = VfxSmithSheetLoader.PlayOriented(transform, VfxSmithSheetLoader.SwordSlash, center, scale * 1.08f, roll, 1.8f, crimson, 1f, VfxPriority.GameplayCritical);
                EffectSprite black = VfxSmithSheetLoader.PlayOriented(transform, VfxSmithSheetLoader.SwordSlash, center, scale * 0.96f, roll, 2.1f, ink, 1f, VfxPriority.GameplayCritical);
                if (red != null || black != null)
                {
                    any = true;
                }
            }
            return any;
        }

        /// <summary>Zed R Death Mark detonation [STEP-06C.4]: Authentic Zed_Base_R_Tar_pop_Kill shadow bubble + deep crimson nova + 4x4 ink wisps & blood drops.</summary>
        public void Detonation(Vector3 feet, float height)
        {
            RiotVfxPlayer.Play("zed_r_detonate", feet, Quaternion.identity);
            FlashLight(feet + new Vector3(0f, height * 0.55f, 0f), DeathRed, 2.4f, 6.2f, 0.24f);
        }

        /// <summary>Zed R Death Mark [STEP-06C.4]: Authentic Zed_Base_R_tar_TargetMarker crossed ink-black & deep crimson X + spinning Zed_R_Marker + 4x4 shadow wisps (ZERO pink!).</summary>
        public GameObject DeathMark(Transform follow, float height)
        {
            if (follow == null) return null;
            return RiotVfxPlayer.PlayAsGameObject("zed_r_mark", follow.position, Quaternion.identity, follow);
        }

        /// <summary>Handled inside zed_r_mark overhead Zed_R_Marker emitter.</summary>
        public GameObject DeathMarkShuriken(Transform follow, float height)
        {
            return null;
        }

        /// <summary>Spawns authentic Lee Sin Q1 Sonic Wave data-driven missile preview with continuous jade ribbon trail.</summary>
        public void LeeSinSonicWaveFlight(Vector3 fromFeet, Vector3 direction, float duration = 0.65f)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.right;
            flatDir.Normalize();
            Vector3 startPos = fromFeet + flatDir * 1.15f + new Vector3(0f, 1.05f, 0f);
            Quaternion look = Quaternion.LookRotation(flatDir, Vector3.up);
            RiotVfxHandle h = RiotVfxPlayer.Play("leesin_q1_missile", startPos, look, null, 1f, duration);
            if (h != null)
            {
                StartCoroutine(MoveFlightHandle(h, startPos, flatDir * 11.2f, look, duration));
            }
        }

        private System.Collections.IEnumerator MoveFlightHandle(RiotVfxHandle handle, Vector3 pos, Vector3 vel, Quaternion rot, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration && handle != null && handle.IsValid)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                pos += vel * dt;
                RiotVfxPlayer.Move(handle, pos, rot);
                yield return null;
            }
            if (handle != null && handle.IsValid)
            {
                RiotVfxPlayer.Stop(handle, false);
            }
        }

        /// <summary>Handled inside zed_r_mark (ZERO pink foot ring!).</summary>
        public GameObject DeathMarkRing(Transform follow)
        {
            return null;
        }

        /// <summary>Lee Sin Q1 Sonic Wave target spirit mark [STEP-06C.4]: Authentic LeeSin_Base_Q_tar_indicator (compact overhead spirit eye + jade floor sigil + flecks).</summary>
        public GameObject Mark(Transform follow, float height, Color color, float duration)
        {
            if (follow == null) return null;
            return RiotVfxPlayer.PlayAsGameObject("leesin_q1_mark", follow.position, Quaternion.identity, follow, 1f, duration);
        }

        /// <summary>Handled inside leesin_q1_mark floor sigil emitters.</summary>
        public GameObject SonicMarkGroundRing(Transform follow, float duration)
        {
            return null;
        }

        /// <summary>
        /// Ảnh dư khi lướt: bản sao tối màu của hình đơn vị đứng lại chỗ cũ rồi tan dần bằng rải điểm (như bóng tối lệch pha trong hiệu ứng mẫu).
        /// </summary>
        public void Afterimage(Texture2D frame, Vector3 position, Color tint)
        {
            Ghost(frame, position, tint, 0.78f, 0.3f, new float[] { 0.3f, 0.5f, 0.7f, 0.88f });
        }

        /// <summary>
        /// Bản sao hình đơn vị đứng lại một chỗ rồi tan dần bằng rải điểm. amount là mức nhuộm màu (1 là bóng đơn sắc), life là thời gian sống,
        /// fade là mức rải điểm theo từng chặng của đời ảnh. Đẩy ra sau đơn vị một chút để ảnh nằm dưới hình thật, không chồng lên.
        /// </summary>
        public void Ghost(Texture2D frame, Vector3 position, Color tint, float amount, float life, float[] fade)
        {
            Vector3 behind = position + PixelView.Forward * 0.12f;
            Spawn(new Texture2D[] { frame }, behind, life, false, false, false)
                .Tinted(tint, amount)
                .Dithered(fade);
        }

        // ----- Champion & Minion Weapon Basic-Attack 3D Crescent VFX [STEP-06C, 0-GC Pooled] -----

        /// <summary>
        /// Zero-GC pooled 3D curved crescent weapon swing arc:
        /// Yasuo (razor pearl-white core #5CE1FF jade-cyan edge katana), Zed (crimson-shadow blades), Lee Sin (amber-gold martial arc).
        /// </summary>
        public void WeaponSwing(Moba.Simulation.ChampionId champion, Vector3 casterFeet, Vector3 direction, int swingIndex, bool empowered)
        {
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            flatDir.Normalize();

            bool reverse = (swingIndex & 1) == 1;
            Quaternion look = Quaternion.LookRotation(flatDir, Vector3.up);
            float tiltX = reverse ? -20f : 20f;
            float tiltZ = reverse ? 24f : -24f;
            float startYaw = reverse ? 42f : -42f;
            float spinYaw = reverse ? -360f : 360f;

            RiotVfxPreset preset = champion == Moba.Simulation.ChampionId.Yasuo
                ? (empowered ? RiotVfxPreset.YasuoCritSlash : ((swingIndex & 1) == 1 ? RiotVfxPreset.YasuoSlash2 : RiotVfxPreset.YasuoSlash))
                : (champion == Moba.Simulation.ChampionId.Zed
                    ? RiotVfxPreset.ZedAASlash
                    : RiotVfxPreset.LeeSinKickArc);

            float radius = champion == Moba.Simulation.ChampionId.Yasuo
                ? (empowered ? 2.15f : 1.78f)
                : (champion == Moba.Simulation.ChampionId.Zed ? 1.58f : (empowered ? 1.72f : 1.48f));
            float duration = empowered ? 0.28f : 0.23f;

            Vector3 origin = casterFeet + flatDir * 0.25f + new Vector3(0f, 1.08f, 0f);
            StylizedVfxInstance slash = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.CrescentSlash,
                preset,
                origin,
                look * Quaternion.Euler(tiltX, startYaw, tiltZ),
                new Vector3(radius, 1.15f, radius),
                duration,
                VfxPriority.GameplayCritical);
            if (slash != null)
            {
                slash.WithSpin(new Vector3(0f, spinYaw, 0f))
                    .WithScaleLerp(
                        new Vector3(radius * 0.85f, 1.0f, radius * 0.85f),
                        new Vector3(radius * 1.14f, 1.25f, radius * 1.14f),
                        0.66f);
            }

            if (empowered && champion == Moba.Simulation.ChampionId.Yasuo)
            {
                StylizedVfxInstance secondary = StylizedVfxInstance.Spawn(
                    transform,
                    RiotVfxMeshKind.CrescentSlash,
                    RiotVfxPreset.YasuoSlash,
                    origin + new Vector3(0f, 0.14f, 0f),
                    look * Quaternion.Euler(-tiltX, -startYaw * 0.6f, -tiltZ),
                    new Vector3(radius * 0.92f, 1.0f, radius * 0.92f),
                    duration * 0.92f,
                    VfxPriority.CosmeticSecondary);
                if (secondary != null)
                {
                    secondary.WithSpin(new Vector3(0f, -spinYaw * 0.85f, 0f));
                }
            }
        }

        /// <summary>
        /// Distinct surface-material impact VFX (Stone chunks & fractures, Metal steel sparks,
        /// Wood amber splinters, Hexagonal Energy Shield ripple) layered cleanly onto weapon hits.
        /// </summary>
        public void MaterialSurfaceBurst(Moba.Client.Audio.SoundCues.TargetMaterial material, Vector3 hitPos, Vector3 targetFeet, int hitIndex)
        {
            if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Flesh)
            {
                return;
            }

            Texture2D[] matTex = PixelFxSheets.RiotMaterialHit(material);
            if (matTex != null)
            {
                float scale = material == Moba.Client.Audio.SoundCues.TargetMaterial.Shield ? 2.35f
                    : (material == Moba.Client.Audio.SoundCues.TargetMaterial.Stone ? 2.25f
                    : (material == Moba.Client.Audio.SoundCues.TargetMaterial.Metal ? 2.15f : 2.05f));
                float life = material == Moba.Client.Audio.SoundCues.TargetMaterial.Shield ? 0.38f : 0.36f;
                EffectSprite spr = Spawn(matTex, hitPos, life, false, false, true)
                    .Scaled(scale, scale)
                    .Additive()
                    .Dithered(new float[] { 0f, 0.08f, 0.38f, 0.80f });
                spr.SetRoll((hitIndex * 47f) % 360f);
            }

            if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Stone)
            {
                // Flying Petricite limestone chunks + dusty stone impact ring
                Shatter(hitPos, new Color(0.84f, 0.80f, 0.68f), 8, 3.6f);
                Shatter(hitPos, new Color(1.0f, 0.92f, 0.65f), 4, 4.2f);
                Ring(targetFeet, 1.35f, new Color(0.86f, 0.82f, 0.68f));
            }
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Metal)
            {
                // High-velocity blinding steel sparks
                Shatter(hitPos, new Color(1.0f, 0.96f, 0.72f), 10, 4.8f);
                Burst(hitPos, 1.25f, new Color(0.95f, 0.98f, 1.0f));
            }
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Wood)
            {
                // Warm amber wooden splinters & sawdust
                Shatter(hitPos, new Color(0.92f, 0.62f, 0.24f), 8, 3.4f);
                Shatter(hitPos, new Color(0.76f, 0.48f, 0.18f), 4, 2.5f);
            }
            else if (material == Moba.Client.Audio.SoundCues.TargetMaterial.Shield)
            {
                // Hextech energy shield ripple
                Ring(targetFeet, 1.45f, new Color(0.45f, 0.92f, 1.0f));
                Shatter(hitPos, new Color(0.55f, 0.95f, 1.0f), 6, 3.2f);
            }
        }

        /// <summary>Weapon-specific basic attack impact VFX + surface material response (Flesh/Stone/Metal/Wood/Shield).</summary>
        public void WeaponImpact(Moba.Simulation.ChampionId champion, Vector3 hitPos, Vector3 targetFeet, Moba.Client.Audio.SoundCues.TargetMaterial material, int hitIndex)
        {
            Texture2D[] hitTex = PixelFxSheets.RiotWeaponHit(champion);
            if (hitTex != null)
            {
                float scale = champion == Moba.Simulation.ChampionId.Yasuo ? 2.05f
                    : (champion == Moba.Simulation.ChampionId.Zed ? 1.95f : 1.88f);
                float roll = (hitIndex % 2 == 0) ? 14f : -30f;
                EffectSprite fx = Spawn(hitTex, hitPos, 0.34f, false, false, true)
                    .Scaled(scale, scale)
                    .Growing(0.72f, 1.16f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0.08f, 0.40f, 0.82f });
                fx.SetRoll(roll);
            }

            if (champion == Moba.Simulation.ChampionId.Yasuo)
            {
                Shatter(hitPos, new Color(0.55f, 0.92f, 1f), 6, 3.1f);
                FlashLight(hitPos, new Color(0.45f, 0.88f, 1f), 1.6f, 4.8f, 0.18f);
            }
            else if (champion == Moba.Simulation.ChampionId.Zed)
            {
                Shatter(hitPos, DeathRed, 6, 3.0f);
                Shatter(hitPos, ShadowColor, 4, 2.4f);
                FlashLight(hitPos, DeathRed, 1.6f, 4.6f, 0.18f);
            }
            else if (champion == Moba.Simulation.ChampionId.LeeSin)
            {
                Shatter(hitPos, new Color(1f, 0.72f, 0.28f), 6, 3.2f);
                Ring(targetFeet, 0.95f, new Color(1f, 0.72f, 0.28f));
                FlashLight(hitPos, new Color(1f, 0.72f, 0.24f), 1.6f, 4.8f, 0.18f);
            }
            else
            {
                Shatter(hitPos, new Color(1f, 0.92f, 0.7f), 2, 2f);
            }

            MaterialSurfaceBurst(material, hitPos, targetFeet, hitIndex);
        }

        /// <summary>Weapon-specific Critical Strike impact VFX + target surface material feedback.</summary>
        public void WeaponCrit(Moba.Simulation.ChampionId champion, Vector3 hitPos, Vector3 targetFeet, Moba.Client.Audio.SoundCues.TargetMaterial material, int hitIndex)
        {
            Texture2D[] critTex = PixelFxSheets.RiotWeaponCrit(champion);
            if (critTex != null)
            {
                float scale = champion == Moba.Simulation.ChampionId.Yasuo ? 2.65f : 2.45f;
                Spawn(critTex, hitPos, 0.44f, false, false, true)
                    .Scaled(scale, scale)
                    .Growing(0.58f, 1.24f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0.06f, 0.34f, 0.78f });
            }

            if (champion == Moba.Simulation.ChampionId.Yasuo)
            {
                Ring(targetFeet, 1.65f, new Color(0.42f, 0.90f, 1f));
                Shatter(hitPos, new Color(0.68f, 0.96f, 1f), 9, 4.1f);
                FlashLight(hitPos, new Color(0.42f, 0.90f, 1f), 2.8f, 6.8f, 0.26f);
            }
            else if (champion == Moba.Simulation.ChampionId.Zed)
            {
                Ring(targetFeet, 1.55f, DeathRed);
                Shatter(hitPos, DeathRed, 9, 4.1f);
                Shatter(hitPos, ShadowColor, 5, 3.0f);
                FlashLight(hitPos, new Color(1f, 0.18f, 0.24f), 2.8f, 6.8f, 0.26f);
            }
            else
            {
                Ring(targetFeet, 1.55f, new Color(1f, 0.68f, 0.18f));
                Shatter(hitPos, new Color(1f, 0.76f, 0.26f), 9, 4.2f);
                FlashLight(hitPos, new Color(1f, 0.66f, 0.18f), 2.8f, 6.8f, 0.26f);
            }

            MaterialSurfaceBurst(material, hitPos, targetFeet, hitIndex);
        }

        /// <summary>Zed innate passive (Contempt for the Weak) shadow burst on targets below 50% HP.</summary>
        public void ZedPassiveImpact(Vector3 feet, float height)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.55f, 0f);
            Texture2D[] tex = PixelFxSheets.RiotZedPassive();
            if (tex != null)
            {
                Spawn(tex, chest, 0.42f, false, false, true)
                    .Scaled(2.25f, 2.25f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0.12f, 0.42f, 0.82f });
            }
            Ring(feet, 1.45f, DeathRed);
            Shatter(chest, ShadowColor, 6, 3.2f);
            Shatter(chest, DeathRed, 6, 3.6f);
        }

        /// <summary>Authentic Riot Map11 ranged minion, cannon siege & turret projectiles (zero procedural PixelFxSheets.Orb!).</summary>
        public void RangedAttackBolt(Moba.Simulation.UnitKind kind, Moba.Simulation.MinionType minionType, Vector3 from, Transform target, Vector3 targetOffset, Color teamColor, float duration)
        {
            if (target == null)
            {
                return;
            }
            bool isBlue = teamColor.b >= teamColor.r;
            string sysId;
            float scaleMul = 1.0f;
            if (kind == Moba.Simulation.UnitKind.Tower)
            {
                sysId = isBlue ? "minion_order_siege_mis" : "minion_chaos_siege_mis";
                scaleMul = 1.65f;
            }
            else if (minionType == Moba.Simulation.MinionType.Cannon)
            {
                sysId = isBlue ? "minion_order_siege_mis" : "minion_chaos_siege_mis";
                scaleMul = 1.15f;
            }
            else
            {
                sysId = isBlue ? "minion_order_ranged_mis" : "minion_chaos_ranged_mis";
                scaleMul = 1.0f;
            }

            GameObject mover = new GameObject("RiotBoltMover_" + sysId);
            mover.transform.SetParent(transform, false);
            mover.transform.position = from;
            HomingRiotBolt homing = mover.AddComponent<HomingRiotBolt>();
            homing.Init(sysId, from, target, targetOffset, Mathf.Max(0.08f, duration), scaleMul);
        }

        private sealed class HomingRiotBolt : MonoBehaviour
        {
            private Vector3 startPos;
            private Transform target;
            private Vector3 targetOffset;
            private float duration;
            private float age;
            private RiotVfxHandle handle;

            public void Init(string sysId, Vector3 from, Transform tgt, Vector3 offset, float dur, float scaleMul)
            {
                startPos = from;
                target = tgt;
                targetOffset = offset;
                duration = dur;
                Vector3 to = tgt != null ? tgt.position + offset : from + Vector3.forward;
                Vector3 dir = to - from;
                Quaternion rot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.identity;
                handle = RiotVfxPlayer.Play(sysId, from, rot, transform, scaleMul, dur + 0.05f);
            }

            private void Update()
            {
                age += Time.deltaTime;
                if (target == null || age >= duration)
                {
                    if (handle != null)
                    {
                        RiotVfxPlayer.Stop(handle, false);
                        handle = null;
                    }
                    Destroy(gameObject);
                    return;
                }
                float t = Mathf.Clamp01(age / duration);
                Vector3 dest = target.position + targetOffset;
                Vector3 pos = Vector3.Lerp(startPos, dest, t);
                transform.position = pos;
                Vector3 dir = dest - pos;
                if (dir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }

            private void OnDestroy()
            {
                if (handle != null)
                {
                    RiotVfxPlayer.Stop(handle, true);
                    handle = null;
                }
            }
        }

        /// <summary>Distinct basic-attack impact VFX for melee, caster, cannon, super minions, and towers.</summary>
        public void NonChampionAttackImpact(Moba.Simulation.UnitKind kind, Moba.Simulation.MinionType minionType, Vector3 hitPos, Color teamColor)
        {
            if (kind == Moba.Simulation.UnitKind.Tower)
            {
                Burst(hitPos, 1.35f, Color.Lerp(teamColor, Color.white, 0.25f));
                Shatter(hitPos, teamColor, 6, 3.2f);
                return;
            }
            if (minionType == Moba.Simulation.MinionType.Cannon)
            {
                Color fire = new Color(1f, 0.58f, 0.16f);
                Burst(hitPos, 1.05f, fire);
                Shatter(hitPos, fire, 5, 2.8f);
                return;
            }
            if (minionType == Moba.Simulation.MinionType.Caster)
            {
                return;
            }
            if (minionType == Moba.Simulation.MinionType.Super)
            {
                Burst(hitPos, 0.85f, teamColor);
                return;
            }
            // Melee minion impact kept clean without white additive dot clutter
        }

        // ----- Authentic League Cast Windup & Sequenced Ability Choreography -----

        /// <summary>
        /// Hand/weapon energy charge-up attached to the casting champion during cast windup,
        /// visually telegraphing that the champion is gathering energy before releasing the spell.
        /// </summary>
        public void CastCharge(Transform caster, Vector3 localForwardOffset, Color color, float duration, float sizeMeters)
        {
            if (caster == null)
            {
                return;
            }
            Vector3 worldOffset = caster.forward * localForwardOffset.z + caster.right * localForwardOffset.x + new Vector3(0f, localForwardOffset.y, 0f);
            Vector3 pos = caster.position + worldOffset;
            EffectSprite orb = Spawn(PixelFxSheets.Orb(Color.Lerp(color, Color.white, 0.35f)), pos, duration, true, false, true).Additive();
            orb.Following(caster, worldOffset);
            orb.transform.localScale *= Mathf.Clamp(sizeMeters * 0.42f, 0.28f, 0.85f);
            Shatter(pos, color, 3, 1.5f);
        }

        /// <summary>
        /// Zed W1 Living Shadow dark orb flying swiftly from Zed's outstretched hand to the shadow destination,
        /// leaving shadow wisps along the path before materializing the shadow clone on arrival.
        /// </summary>
        public void ShadowOrbTravel(Vector3 from, Vector3 to, float duration, System.Action onArrive)
        {
            float travel = Mathf.Max(0.10f, duration);
            Vector3 start = from + new Vector3(0f, 1.05f, 0f);
            Vector3 end = to + new Vector3(0f, 1.05f, 0f);

            EffectSprite orb = Spawn(PixelFxSheets.Orb(new Color(0.55f, 0.14f, 0.65f)), start, travel, true, false, true).Additive();
            orb.transform.localScale *= 0.65f;
            Vector3 vel = (end - start) / travel;
            orb.Moving(vel, 0f);
            orb.Trailing(DeathRed, 0.55f, 0.022f);

            EffectSprite core = Spawn(PixelFxSheets.Orb(DeathRed), start, travel, true, false, true).Additive();
            core.transform.localScale *= 0.38f;
            core.Moving(vel, 0f);

            Schedule(travel, () =>
            {
                ShadowPuff(to, 1.85f);
                if (onArrive != null)
                {
                    onArrive();
                }
            });
        }

        /// <summary>
        /// Zed R Death Mark iconic converging crimson-black 3D X-clamp: razor shadow X closes swiftly onto victim
        /// while 3 dark shadows streak inward from 120-degree angles.
        /// </summary>
        public void ZedRConvergence(Vector3 targetFeet, float targetHeight)
        {
            Vector3 chest = targetFeet + new Vector3(0f, targetHeight * 0.55f, 0f);
            float convergeTime = 0.24f;
            float radius = 3.8f;

            // Iconic clamping 3D X slashing inward onto the target
            StylizedVfxInstance clampX = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.DeathMarkX,
                RiotVfxPreset.ZedDeathMarkX,
                chest,
                Quaternion.Euler(0f, 45f, 0f),
                new Vector3(3.4f, 3.4f, 3.4f),
                convergeTime + 0.14f,
                VfxPriority.GameplayCritical);
            if (clampX != null)
            {
                clampX.WithSpin(new Vector3(0f, 380f, 0f))
                    .WithScaleLerp(new Vector3(3.6f, 3.6f, 3.6f), new Vector3(0.75f, 0.75f, 0.75f), 0.85f);
            }

            for (int i = 0; i < 3; i++)
            {
                float rad = (i * 120f + 35f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 startPos = chest + dir * radius;
                Vector3 vel = (chest - startPos) / convergeTime;
                Quaternion lookIn = Quaternion.LookRotation(-dir, Vector3.up);
                StylizedVfxInstance dashStreak = StylizedVfxInstance.Spawn(
                    transform,
                    RiotVfxMeshKind.SpearThrustCone,
                    RiotVfxPreset.ZedShadowSmoke,
                    startPos,
                    lookIn,
                    new Vector3(1.1f, 1.1f, 2.2f),
                    convergeTime,
                    VfxPriority.GameplayCritical);
                if (dashStreak != null)
                {
                    dashStreak.WithVelocity(vel);
                }
            }

            StylizedVfxInstance groundRing = StylizedVfxInstance.Spawn(
                transform,
                RiotVfxMeshKind.GroundDecalDisc,
                RiotVfxPreset.ZedShadowFootRing,
                targetFeet + new Vector3(0f, 0.06f, 0f),
                Quaternion.identity,
                new Vector3(2.2f, 1f, 2.2f),
                0.45f,
                VfxPriority.GameplayCritical);
            if (groundRing != null)
            {
                groundRing.WithSpin(new Vector3(0f, -320f, 0f))
                    .WithScaleLerp(new Vector3(2.6f, 1f, 2.6f), new Vector3(1.25f, 1f, 1.25f), 0.78f);
            }

            Schedule(convergeTime, () =>
            {
                StylizedVfxInstance impactX = StylizedVfxInstance.Spawn(
                    transform,
                    RiotVfxMeshKind.DeathMarkX,
                    RiotVfxPreset.ZedDetonationBurst,
                    chest,
                    Quaternion.identity,
                    new Vector3(1.85f, 1.85f, 1.85f),
                    0.32f,
                    VfxPriority.GameplayCritical);
                if (impactX != null)
                {
                    impactX.WithSpin(new Vector3(0f, -420f, 0f))
                        .WithScaleLerp(new Vector3(1.2f, 1.2f, 1.2f), new Vector3(2.4f, 2.4f, 2.4f), 0.65f);
                }
                Shatter(chest, DeathRed, 8, 3.8f);
                Shatter(chest, ShadowColor, 5, 3.0f);
            });
        }

        /// <summary>
        /// Yasuo R Last Breath aerial 3-slash choreography: three rapid crisscrossing 3D steel-wind katana crescents
        /// in mid-air while suspending targets, finishing with a grounded wind shockwave slam on landing.
        /// </summary>
        public void YasuoLastBreathChoreography(Transform yasuo, Vector3 centerFeet)
        {
            float[] times = { 0.08f, 0.34f, 0.60f };
            for (int i = 0; i < times.Length; i++)
            {
                int slashIdx = i;
                Schedule(times[i], () =>
                {
                    Vector3 origin = yasuo != null ? yasuo.position : centerFeet;
                    Vector3 airPos = origin + new Vector3(0f, 1.75f, 0f);
                    float yaw = slashIdx * 118f;
                    Vector3 dir = new Vector3(Mathf.Cos(yaw * Mathf.Deg2Rad), 0f, Mathf.Sin(yaw * Mathf.Deg2Rad));
                    WeaponSwing(Moba.Simulation.ChampionId.Yasuo, origin + new Vector3(0f, 0.85f, 0f), dir, slashIdx, true);
                    StylizedVfxInstance airRing = StylizedVfxInstance.Spawn(
                        transform,
                        RiotVfxMeshKind.Ring360Slash,
                        RiotVfxPreset.YasuoCritSlash,
                        airPos,
                        Quaternion.Euler(28f * (slashIdx - 1), yaw, 22f * (slashIdx % 2 == 0 ? 1 : -1)),
                        new Vector3(2.35f, 1.2f, 2.35f),
                        0.30f,
                        VfxPriority.GameplayCritical);
                    if (airRing != null)
                    {
                        airRing.WithSpin(new Vector3(0f, 720f, 0f));
                    }
                    Shatter(airPos, WindColor, 5, 3.2f);
                });
            }
            // Ground slam shockwave as Yasuo lands [STEP-06C.4]: Authentic Yasuo_Base_R_land_tar multi-emitter impact
            Schedule(0.88f, () =>
            {
                Vector3 landFeet = yasuo != null ? yasuo.position : centerFeet;
                RiotVfxPlayer.Play("yasuo_r_impact", landFeet, Quaternion.identity);
            });
        }

        /// <summary>Wide katana wind-sweep right in front of Yasuo as he raises Wind Wall.</summary>
        public void YasuoWindWallLaunch(Vector3 casterFeet, Vector3 forward)
        {
            WeaponSwing(Moba.Simulation.ChampionId.Yasuo, casterFeet, forward, 0, true);
            YasuoWindWallBaseDust(casterFeet, forward);
            Moba.Client.Audio.SoundBank.Play(Moba.Client.Audio.SoundCues.YasuoWindHum(), casterFeet, 0.9f);
            Burst(casterFeet + forward * 0.85f + new Vector3(0f, 1.0f, 0f), 1.55f, WindColor);
            Ring(casterFeet, 1.35f, WindColor);
        }

        /// <summary>
        /// Authentic Riot Keystone & Rune proc VFX choreography matched to each rune's signature League visual:
        /// Electrocute crimson sky thunderbolt, Dark Harvest / Grasp soul siphon homing back to owner,
        /// Arcane Comet meteor strike, Summon Aery spirit bolt, Demolish tower blast, Conqueror / Lethal Tempo /
        /// PTA / Fleet / Phase Rush / Aftershock / Bone Plating / First Strike / Glacial Augment crests.
        /// </summary>
        public void RuneProc(int runeId, Transform ownerTransform, Vector3 ownerFeet, Transform targetTransform, Vector3 targetFeet, Color treeColor)
        {
            Vector3 ownerChest = ownerFeet + new Vector3(0f, 1.25f, 0f);
            bool hasTarget = targetTransform != null;
            Vector3 victimFeet = hasTarget ? targetFeet : ownerFeet;
            Vector3 victimChest = victimFeet + new Vector3(0f, 1.25f, 0f);
            Texture2D[] riotTex = PixelFxSheets.RiotRuneVfx(runeId);

            if (runeId == Moba.Simulation.RuneCatalog.Electrocute)
            {
                // Crimson thunderbolt crashing down from the sky onto the victim + dramatic crimson floor flash
                if (riotTex != null)
                {
                    Spawn(riotTex, victimFeet + new Vector3(0f, 2.3f, 0f), 0.48f, false, false, true)
                        .Scaled(2.45f, 4.9f)
                        .Growing(0.75f, 1.12f)
                        .Additive()
                        .Dithered(new float[] { 0f, 0.08f, 0.45f, 0.92f });
                }
                Ring(victimFeet, 2.25f, new Color(1f, 0.16f, 0.18f));
                Shatter(victimChest, new Color(1f, 0.24f, 0.22f), 11, 4.4f);
                FlashLight(victimChest, new Color(1f, 0.16f, 0.18f), 3.4f, 7.8f, 0.30f);
                return;
            }

            if (runeId == Moba.Simulation.RuneCatalog.DarkHarvest || runeId == Moba.Simulation.RuneCatalog.GraspOfTheUndying)
            {
                Color orbColor = runeId == Moba.Simulation.RuneCatalog.DarkHarvest
                    ? new Color(1f, 0.18f, 0.36f)
                    : new Color(0.24f, 0.92f, 0.46f);
                if (riotTex != null)
                {
                    Spawn(riotTex, victimChest, 0.45f, false, false, true)
                        .Scaled(2.3f, 2.3f)
                        .Additive()
                        .Spinning(120f)
                        .Dithered(new float[] { 0f, 0.15f, 0.55f, 0.92f });
                }
                Ring(victimFeet, 1.75f, orbColor);
                // Soul / life-steal orb homing back from victim to rune owner
                if (hasTarget && ownerTransform != null)
                {
                    Spawn(PixelFxSheets.Orb(orbColor), victimChest, 0.48f, true, false, true)
                        .Additive()
                        .Homing(victimChest, ownerTransform, new Vector3(0f, 1.2f, 0f), 0.46f)
                        .Trailing(orbColor, 0.72f, 0.025f);
                }
                Shatter(victimChest, orbColor, 7, 3.2f);
                return;
            }

            if (runeId == Moba.Simulation.RuneCatalog.ArcaneComet || runeId == Moba.Simulation.RuneCatalog.SummonAery)
            {
                Color magicCol = runeId == Moba.Simulation.RuneCatalog.ArcaneComet
                    ? new Color(0.45f, 0.52f, 1f)
                    : new Color(0.36f, 0.84f, 1f);
                if (hasTarget && targetTransform != null)
                {
                    float flight = runeId == Moba.Simulation.RuneCatalog.ArcaneComet ? 0.36f : 0.28f;
                    Spawn(PixelFxSheets.Orb(magicCol), ownerChest + new Vector3(0f, 0.6f, 0f), flight + 0.04f, true, false, true)
                        .Additive()
                        .Homing(ownerChest + new Vector3(0f, 0.6f, 0f), targetTransform, new Vector3(0f, 1.1f, 0f), flight)
                        .Trailing(magicCol, 0.75f, 0.022f);
                    Schedule(flight, () =>
                    {
                        Vector3 impactPos = targetTransform != null ? targetTransform.position : victimFeet;
                        if (riotTex != null)
                        {
                            Spawn(riotTex, impactPos + new Vector3(0f, 0.2f, 0f), 0.50f, false, true, true)
                                .Scaled(2.85f, 2.85f)
                                .Additive()
                                .Dithered(new float[] { 0f, 0.14f, 0.52f, 0.92f });
                        }
                        Ring(impactPos, 2.2f, magicCol);
                        Shatter(impactPos + new Vector3(0f, 0.9f, 0f), magicCol, 8, 3.6f);
                    });
                    return;
                }
            }

            if (runeId == Moba.Simulation.RuneCatalog.Demolish)
            {
                // Massive golden-green turret detonation burst
                if (riotTex != null)
                {
                    Spawn(riotTex, victimFeet + new Vector3(0f, 1.8f, 0f), 0.55f, false, false, true)
                        .Scaled(3.4f, 3.4f)
                        .Additive()
                        .Dithered(new float[] { 0f, 0.12f, 0.50f, 0.92f });
                }
                Ring(victimFeet, 3.1f, new Color(1f, 0.78f, 0.22f));
                Shatter(victimFeet + new Vector3(0f, 1.6f, 0f), new Color(1f, 0.82f, 0.30f), 14, 4.8f);
                return;
            }

            if (runeId == Moba.Simulation.RuneCatalog.Aftershock)
            {
                if (riotTex != null)
                {
                    Spawn(riotTex, ownerFeet + new Vector3(0f, 0.2f, 0f), 0.55f, false, true, true)
                        .Scaled(3.3f, 3.3f)
                        .Additive()
                        .Spinning(90f)
                        .Dithered(new float[] { 0f, 0.12f, 0.48f, 0.92f });
                }
                Ring(ownerFeet, 2.9f, new Color(0.28f, 0.92f, 0.48f));
                Shatter(ownerChest, new Color(0.36f, 0.96f, 0.56f), 12, 4.2f);
                return;
            }

            // Conqueror, Lethal Tempo, Press the Attack, Fleet Footwork, Phase Rush, Hail of Blades, First Strike, Glacial, Bone Plating, Nullifying Orb, minor runes
            bool isTargetAnchored = hasTarget && (runeId == Moba.Simulation.RuneCatalog.PressTheAttack
                || runeId == Moba.Simulation.RuneCatalog.GlacialAugment
                || runeId == Moba.Simulation.RuneCatalog.FirstStrike
                || runeId == Moba.Simulation.RuneCatalog.Scorch
                || runeId == Moba.Simulation.RuneCatalog.CheapShot
                || runeId == Moba.Simulation.RuneCatalog.SuddenImpact);
            Vector3 anchorFeet = isTargetAnchored ? victimFeet : ownerFeet;
            Vector3 anchorChest = isTargetAnchored ? victimChest : ownerChest;
            Moba.Simulation.RuneDefinition def = Moba.Simulation.RuneCatalog.Find(runeId);
            bool isKeystone = def != null && def.Row == 1;
            float crestScale = isKeystone ? 2.65f : 1.75f;

            if (riotTex != null)
            {
                // Keep rune procs subtle & refined so they never overpower champion signature ability silhouettes
                EffectSprite crest = Spawn(riotTex, anchorChest, isKeystone ? 0.42f : 0.32f, false, false, true, VfxPriority.CosmeticSecondary);
                if (crest != null)
                {
                    crest.Scaled(crestScale * 0.65f, crestScale * 0.65f)
                        .Growing(0.65f, 1.05f)
                        .Dithered(new float[] { 0.35f, 0.55f, 0.78f, 0.95f });
                    if (!isTargetAnchored && ownerTransform != null)
                    {
                        crest.Following(ownerTransform, new Vector3(0f, 1.25f, 0f));
                    }
                }
            }
            Shatter(anchorChest, treeColor, isKeystone ? 5 : 3, isKeystone ? 2.8f : 1.8f);
        }

        /// <summary>
        /// Spawns soft olive-emerald grass leaves fluttering gently outward when a champion or minion
        /// steps into or exits a Summoner's Rift brush.
        /// </summary>
        public void BushRustle(Vector3 feet)
        {
            Vector3 origin = feet + new Vector3(0f, 0.55f, 0f);
            Color leafLight = new Color(0.36f, 0.58f, 0.22f);
            Color leafDeep = new Color(0.20f, 0.42f, 0.16f);
            Shatter(origin, leafLight, 5, 2.0f);
            Shatter(origin + new Vector3(0f, 0.15f, 0f), leafDeep, 3, 1.5f);
        }

        /// <summary>
        /// Emits a clean Hextech (or Control Ward magenta) vision-reveal pulse wave & soft floor flash
        /// when a Ward is placed to illuminate a brush or river fog.
        /// </summary>
        public void WardPlacedPulse(Vector3 feet, bool isControlWard)
        {
            Color col = isControlWard ? new Color(0.96f, 0.32f, 0.78f) : new Color(0.34f, 0.86f, 1.0f);
            Ring(feet + new Vector3(0f, 0.04f, 0f), 2.8f, col);
            FlashLight(feet, col, 2.4f, 6.8f, 0.42f);
            Shatter(feet + new Vector3(0f, 0.45f, 0f), col, 7, 2.4f);
        }

        /// <summary>Spawns a delicate expanding water ripple ring beneath a unit's feet when wading through the river.</summary>
        public void WaterFootstepRipple(Vector3 feet)
        {
            Color rippleCol = new Color(0.62f, 0.88f, 0.96f);
            EffectSprite ring = Spawn(PixelFxSheets.Ring(16, rippleCol, false), feet + new Vector3(0f, 0.03f, 0f), 0.52f, false, true, true)
                .Growing(0.45f, 1.35f)
                .Dithered(new float[] { 0.15f, 0.45f, 0.78f, 0.96f });
            ring.transform.localScale *= 0.85f;
        }
    }
}
