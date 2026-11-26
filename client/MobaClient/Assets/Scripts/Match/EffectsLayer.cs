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
            EffectSprite orb = Spawn(PixelFxSheets.Orb(color), from, duration, true, false, true).Additive();
            orb.transform.localScale *= 0.42f;
            orb.Homing(from, target, targetOffset, duration);
        }

        /// <summary>
        /// Cột sáng bao quanh đơn vị (về nhà, hồi sinh, lên cấp). duration âm là cột giữ mãi tới khi gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Column(Transform follow, Color color, float duration)
        {
            float life = duration;
            if (duration < 0f)
            {
                life = -1f;
            }
            EffectSprite column = Spawn(PixelFxSheets.Column(26, 56, color), follow.position, life, true, false, false);
            column.Following(follow, Vector3.zero);
            return column.gameObject;
        }

        /// <summary>Tắt sớm một hiệu ứng đang giữ (cột về nhà khi bị hủy hoặc đã về tới nơi, dấu Q khi đã dùng).</summary>
        public void Stop(GameObject shown)
        {
            if (shown == null)
            {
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

        /// <summary>Quả cầu khiên bao người trong 1.5 giây.</summary>
        public void Shield(Transform follow, Color color)
        {
            EffectSprite bubble = Spawn(PixelFxSheets.Shield(17, color), follow.position, 1.5f, true, false, true);
            bubble.Following(follow, new Vector3(0f, 1.2f, 0f));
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
            float life = duration;
            if (duration < 0f)
            {
                life = -1f;
            }
            EffectSprite flames = Spawn(PixelFxSheets.Burning(widthPixels, heightPixels), follow.position, life, true, false, false);
            flames.Following(follow, new Vector3(0f, 0.03f, 0f) - PixelView.Forward * 0.1f);
            flames.Embers(FireColor, 0.12f, widthPixels / PixelView.PixelsPerMeter * 0.5f, heightPixels / PixelView.PixelsPerMeter);
            return flames.gameObject;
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
            BlinkDeparture(frame, feet, height, FlashYellow, FlashPale);
        }

        /// <summary>Nơi tướng hiện ra khi Tốc Biến, xem <see cref="BlinkArrival"/>.</summary>
        public void FlashArrival(Vector3 from, Vector3 feet, float height)
        {
            BlinkArrival(from, feet, height, FlashYellow, FlashPale);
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

        /// <summary>Vệt đâm của Bão Kiếm: dùng kiếm khí gốc Yasuo (yasuo_q_sword) trải đúng chiều dài lengthMeters theo hướng direction.</summary>
        public void Thrust(Vector3 from, Vector3 direction, float lengthMeters)
        {
            Vector3 center = from + direction * (lengthMeters * 0.52f) + new Vector3(0f, 1.0f, 0f);
            Texture2D[] riotSword = PixelFxSheets.RiotYasuoQSword();
            if (riotSword != null)
            {
                EffectSprite blade = Spawn(riotSword, center, 0.34f, false, false, true)
                    .Scaled(lengthMeters * 1.12f, 1.35f)
                    .Tinted(new Color(0.58f, 0.90f, 0.98f), 0.32f)
                    .Dithered(new float[] { 0.16f, 0.24f, 0.50f, 0.82f });
                blade.SetRoll(ScreenAngle(direction));
            }
            else
            {
                int pixels = Mathf.Max(12, Mathf.RoundToInt(lengthMeters * PixelView.PixelsPerMeter));
                EffectSprite slash = Spawn(PixelFxSheets.SlashLine(pixels, WindColor), center, 0.4f, false, false, true);
                slash.SetRoll(ScreenAngle(direction));
            }
            Shatter(from + direction * (lengthMeters * 0.85f) + new Vector3(0f, 1f, 0f), WindColor, 4, 2f);
        }

        /// <summary>Lee Sin E (Tempest): official Riot Dragon floor emblem + golden shockwave.</summary>
        public void LeeSinDragonTempest(Vector3 feet, float radiusMeters)
        {
            Texture2D[] dragon = PixelFxSheets.RiotLeeSinEDragon();
            if (dragon != null)
            {
                float dia = radiusMeters * 2.05f;
                Spawn(dragon, feet + new Vector3(0f, 0.06f, 0f), 0.72f, false, true, true)
                    .Scaled(dia, dia)
                    .Spinning(42f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0f, 0.15f, 0.45f, 0.80f });
            }
        }

        /// <summary>Yasuo Q3 Tornado ground vortex burst using authentic Riot yasuo_q_tornado_blast texture (translucent Alpha Blend [STEP-06A.5]).</summary>
        public GameObject TornadoGroundSwirl(Transform follow)
        {
            Texture2D[] blast = PixelFxSheets.RiotYasuoTornadoBlast();
            if (blast == null) return null;
            EffectSprite swirl = Spawn(blast, follow.position + new Vector3(0f, 0.08f, 0f), -1f, true, true, true)
                .Scaled(3.2f, 3.2f)
                .Spinning(300f)
                .Tinted(new Color(0.50f, 0.86f, 0.96f), 0.42f)
                .Dithered(new float[] { 0.36f });
            swirl.Following(follow, new Vector3(0f, 0.08f, 0f));
            return swirl.gameObject;
        }

        /// <summary>Q quét tròn lúc đang lướt: vòng gió nở ra quanh người và tia nổ trắng xanh.</summary>
        public void WindSweep(Vector3 feet, float radiusMeters)
        {
            Ring(feet, radiusMeters, WindColor);
            Burst(feet + new Vector3(0f, 1f, 0f), radiusMeters * 0.92f, new Color(0.56f, 0.88f, 0.96f));
        }

        /// <summary>Đạn bị Tường Gió chặn: tia gió trong xanh dịu và vài hạt gió văng ra tại chỗ chặn.</summary>
        public void WindBlock(Vector3 position)
        {
            Texture2D[] burstFrames = PixelFxSheets.Burst(24, new Color(0.52f, 0.88f, 0.98f));
            if (burstFrames != null && burstFrames.Length > 0)
            {
                Spawn(burstFrames, position, 0.24f, false, false, true)
                    .Scaled(1.25f, 1.25f)
                    .Tinted(new Color(0.56f, 0.90f, 0.98f), 0.35f)
                    .Dithered(new float[] { 0.22f, 0.48f, 0.80f });
            }
            Shatter(position, new Color(0.62f, 0.92f, 0.98f), 5, 2.4f);
        }

        /// <summary>
        /// Yasuo's Wind Wall [STEP-06A.5]: translucent Alpha-Blended jade-cyan wind curtain so Yasuo, minions,
        /// and overhead healthbars stay clearly visible behind the barrier, with a delicate bright crest highlight.
        /// </summary>
        public List<GameObject> WindWall(Transform follow, Vector3 axis, float halfWidthMeters)
        {
            List<GameObject> parts = new List<GameObject>();
            Vector3 flatAxis = new Vector3(axis.x, 0f, axis.z);
            if (flatAxis.sqrMagnitude < 0.0001f) flatAxis = Vector3.right;
            flatAxis.Normalize();
            Vector3 normal = new Vector3(-flatAxis.z, 0f, flatAxis.x);

            GameObject wallObj = new GameObject("YasuoWindWall3D");
            wallObj.transform.SetParent(transform, false);
            wallObj.transform.position = follow.position;

            float wallHalfW = Mathf.Max(halfWidthMeters * 1.35f, 2.8f);
            Mesh wallMesh = BuildCurvedWindWallMesh(flatAxis, normal, wallHalfW, 2.75f, 0.72f);

            MeshFilter mf = wallObj.AddComponent<MeshFilter>();
            mf.sharedMesh = wallMesh;

            MeshRenderer mr = wallObj.AddComponent<MeshRenderer>();
            Material mat = new Material(PixelQuads.SpriteMaterial);
            Texture2D riotWall = PixelFxSheets.RiotYasuoWindWall();
            Texture2D[] frames = null;
            if (riotWall != null)
            {
                mat.SetTexture("_MainTex", riotWall);
                mat.SetTextureScale("_MainTex", new Vector2(2.2f, 1.0f));
                frames = new Texture2D[] { riotWall };
            }
            else
            {
                frames = PixelFxSheets.WindColumn(new Color(0.42f, 0.86f, 0.96f));
                if (frames != null && frames.Length > 0)
                {
                    Texture2D tex = frames[0];
                    tex.wrapMode = TextureWrapMode.Repeat;
                    mat.SetTexture("_MainTex", tex);
                    mat.SetTextureScale("_MainTex", new Vector2(3.2f, 1.0f));
                }
            }
            mat.SetColor("_Tint", new Color(0.48f, 0.85f, 0.95f, 1f));
            mat.SetFloat("_TintAmount", 0.42f);
            mat.SetFloat("_Dither", 0.42f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Subtle crisp wind-crest rim ribbon (soft Alpha Blend, never white-wash opaque)
            GameObject backLayer = new GameObject("YasuoWindWall3D_Inner");
            backLayer.transform.SetParent(wallObj.transform, false);
            backLayer.transform.localPosition = normal * 0.14f;
            backLayer.AddComponent<MeshFilter>().sharedMesh = wallMesh;
            MeshRenderer mr2 = backLayer.AddComponent<MeshRenderer>();
            Material mat2 = new Material(PixelQuads.SpriteMaterial);
            Texture2D[] fallbackCols = PixelFxSheets.WindColumn(new Color(0.68f, 0.94f, 1.0f));
            if (fallbackCols != null && fallbackCols.Length > 0)
            {
                fallbackCols[0].wrapMode = TextureWrapMode.Repeat;
                mat2.SetTexture("_MainTex", fallbackCols[0]);
                mat2.SetTextureScale("_MainTex", new Vector2(2.8f, 1.0f));
            }
            mat2.SetColor("_Tint", new Color(0.76f, 0.96f, 1.0f, 1f));
            mat2.SetFloat("_TintAmount", 0.50f);
            mat2.SetFloat("_Dither", 0.68f);
            mr2.sharedMaterial = mat2;
            mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr2.receiveShadows = false;

            WindWallFollower follower = wallObj.AddComponent<WindWallFollower>();
            follower.Init(follow, mat, frames);
            parts.Add(wallObj);
            return parts;
        }

        private static Mesh BuildCurvedWindWallMesh(Vector3 axis, Vector3 normal, float halfWidth, float height, float archDepth)
        {
            const int segs = 16;
            Vector3[] verts = new Vector3[(segs + 1) * 2];
            Vector2[] uvs = new Vector2[(segs + 1) * 2];
            int[] tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float s = (u * 2f - 1f);
                float curve = (1f - s * s) * archDepth;
                float tipHeight = height * (0.62f + 0.38f * (1f - s * s));
                Vector3 basePos = axis * (s * halfWidth) + normal * curve;
                verts[i * 2 + 0] = basePos + new Vector3(0f, 0.04f, 0f);
                verts[i * 2 + 1] = basePos + new Vector3(0f, tipHeight, 0f);
                uvs[i * 2 + 0] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                    tris[t + 3] = b + 1; tris[t + 4] = b + 2; tris[t + 5] = b + 3;
                }
            }
            Mesh mesh = new Mesh();
            mesh.name = "YasuoWindWallCurtain";
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private sealed class WindWallFollower : MonoBehaviour
        {
            private Transform target;
            private Material mat;
            private Texture2D[] frames;
            private float age;

            public void Init(Transform followTarget, Material material, Texture2D[] animFrames)
            {
                target = followTarget;
                mat = material;
                frames = animFrames;
            }

            private void Update()
            {
                if (target == null)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.position = target.position;
                age += Time.deltaTime;
                if (mat != null)
                {
                    if (frames != null && frames.Length > 1)
                    {
                        int idx = Mathf.FloorToInt(age * 14f) % frames.Length;
                        mat.SetTexture("_MainTex", frames[idx]);
                    }
                    // Scroll strictly horizontally so the feathered top/bottom wind crest never wraps into a seam
                    mat.SetTextureOffset("_MainTex", new Vector2(-age * 1.25f, 0f));
                }
            }

            private void OnDestroy()
            {
                if (mat != null) Destroy(mat);
            }
        }

        // ----- Zed -----

        /// <summary>Màu bóng của Zed: tím đen; dấu và nhát quét của Zed: đỏ thẫm.</summary>
        private static readonly Color ShadowColor = new Color(0.32f, 0.12f, 0.42f);
        private static readonly Color DeathRed = new Color(0.86f, 0.14f, 0.2f);

        /// <summary>Phân thân hiện ra hoặc đổi chỗ: luồng bóng tối gốc Zed, vòng đỏ dưới chân và hạt tối văng ra.</summary>
        public void ShadowPuff(Vector3 feet, float height)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Texture2D[] wisp = PixelFxSheets.RiotZedShadowWisp();
            if (wisp != null)
            {
                Spawn(wisp, feet + new Vector3(0f, 0.1f, 0f), 0.55f, false, false, false)
                    .Scaled(1.6f, 2.5f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0.15f, 0.50f, 0.85f });
            }
            else
            {
                Spawn(PixelFxSheets.Smoke(14, ShadowColor), chest, 0.5f, false, false, true);
            }
            Ring(feet, 1.4f, DeathRed);
            Shatter(chest, ShadowColor, 6, 2.4f);
        }

        /// <summary>Nhát quét của Đường Kiếm Bóng Tối quanh feet: dùng vòng chém gốc Zed (zed_e_slash) xoay 360 độ đỏ rực.</summary>
        public void ShadowSlash(Vector3 feet, float radiusMeters)
        {
            Texture2D[] zedRing = PixelFxSheets.RiotZedERing();
            if (zedRing != null)
            {
                float dia = radiusMeters * 2.15f;
                Spawn(zedRing, feet + new Vector3(0f, 0.08f, 0f), 0.42f, false, true, true)
                    .Scaled(dia, dia)
                    .Spinning(280f)
                    .Additive()
                    .Dithered(new float[] { 0f, 0f, 0.25f, 0.65f });
            }
            Ring(feet, radiusMeters, DeathRed);
            Shatter(feet + new Vector3(0f, 0.8f, 0f), DeathRed, 8, 3.6f);
        }

        /// <summary>Dấu Ấn Tử Thần phát nổ: tia nổ đỏ lớn, vòng sóng và tia lửa văng ra.</summary>
        public void Detonation(Vector3 feet, float height)
        {
            Vector3 chest = feet + new Vector3(0f, height * 0.5f, 0f);
            Burst(chest, 2.75f, DeathRed);
            Ring(feet, 2.2f, DeathRed);
            Shatter(chest, DeathRed, 14, 4.4f);
            FlashLight(chest, DeathRed, 3.6f, 8.0f, 0.34f);
        }

        /// <summary>Dấu Ấn Tử Thần gốc Zed (zed_r_marker) đỏ rực trên đầu mục tiêu cho tới khi gọi <see cref="Stop"/>.</summary>
        public GameObject DeathMark(Transform follow, float height)
        {
            Texture2D[] zedMark = PixelFxSheets.RiotZedRMark();
            if (zedMark != null)
            {
                EffectSprite mark = Spawn(zedMark, follow.position, -1f, true, false, true)
                    .Scaled(1.1f, 1.45f)
                    .Additive();
                mark.Following(follow, new Vector3(0f, height + 0.72f, 0f));
                return mark.gameObject;
            }
            return Mark(follow, height + 0.5f, DeathRed, -1f);
        }

        /// <summary>Vòng đỏ xoay dưới chân mục tiêu mang dấu, đi theo cho tới khi gọi <see cref="Stop"/>.</summary>
        public GameObject DeathMarkRing(Transform follow)
        {
            return Aura(follow, 1.0f, DeathRed, -1f);
        }

        /// <summary>
        /// Dấu ấn Q gốc của Lee Sin (base_leesin_q_mark_01) phát sáng trên đầu mục tiêu cho tới khi hết hạn hoặc bị gọi <see cref="Stop"/>.
        /// </summary>
        public GameObject Mark(Transform follow, float height, Color color, float duration)
        {
            Texture2D[] riotMark = PixelFxSheets.RiotLeeSinQMark();
            if (riotMark != null)
            {
                EffectSprite mark = Spawn(riotMark, follow.position, duration, true, false, true)
                    .Scaled(0.92f, 0.92f)
                    .Additive();
                mark.Following(follow, new Vector3(0f, height + 0.35f, 0f));
                return mark.gameObject;
            }
            EffectSprite fallback = Spawn(PixelFxSheets.Mark(color), follow.position, duration, true, false, true);
            fallback.Following(follow, new Vector3(0f, height, 0f));
            return fallback.gameObject;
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

        // ----- Champion & Minion Weapon Basic-Attack VFX -----

        private static Mesh sharedSwingQuad;

        private static Mesh GetSwingQuadMesh()
        {
            if (sharedSwingQuad != null)
            {
                return sharedSwingQuad;
            }
            Mesh mesh = new Mesh();
            mesh.name = "WeaponSwingArcQuad";
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            sharedSwingQuad = mesh;
            return sharedSwingQuad;
        }

        /// <summary>
        /// 3D angled weapon swing arc spawned on AttackStarted:
        /// Yasuo (sweeping steel-cyan katana), Zed (twin crimson-shadow wrist blades), Lee Sin (golden martial-arts arc).
        /// Alternates left/right sweep angle per swingIndex for authentic multi-hit cadence.
        /// </summary>
        public void WeaponSwing(Moba.Simulation.ChampionId champion, Vector3 casterFeet, Vector3 direction, int swingIndex, bool empowered)
        {
            Texture2D tex = PixelFxSheets.RiotWeaponSwing(champion);
            if (tex == null)
            {
                return;
            }
            Vector3 flatDir = new Vector3(direction.x, 0f, direction.z);
            if (flatDir.sqrMagnitude < 0.0001f) flatDir = Vector3.forward;
            flatDir.Normalize();

            float baseYaw = Mathf.Atan2(-flatDir.z, flatDir.x) * Mathf.Rad2Deg;
            bool reverse = (swingIndex & 1) == 1;
            float size = 2.45f;
            float duration = 0.27f;
            float tilt = reverse ? -26f : 26f;
            float forwardOffset = 0.54f;
            if (champion == Moba.Simulation.ChampionId.Yasuo)
            {
                size = 2.95f;
                duration = 0.30f;
                tilt = reverse ? -22f : 22f;
                forwardOffset = 0.64f;
            }
            else if (champion == Moba.Simulation.ChampionId.Zed)
            {
                size = 2.55f;
                duration = 0.27f;
                tilt = reverse ? -28f : 28f;
                forwardOffset = 0.52f;
            }
            else if (champion == Moba.Simulation.ChampionId.LeeSin)
            {
                size = empowered ? 2.55f : 2.25f;
                duration = 0.26f;
                tilt = reverse ? -24f : 24f;
                forwardOffset = 0.58f;
            }

            GameObject obj = new GameObject("WeaponSwing_" + champion);
            obj.transform.SetParent(transform, false);
            obj.transform.position = casterFeet + flatDir * forwardOffset + new Vector3(0f, 1.05f, 0f);
            obj.AddComponent<MeshFilter>().sharedMesh = GetSwingQuadMesh();
            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            Material mat = new Material(PixelQuads.SpriteMaterial);
            mat.SetTexture("_MainTex", tex);
            Color swingTint = champion == Moba.Simulation.ChampionId.Yasuo
                ? new Color(0.64f, 0.92f, 1.0f, 1f)
                : (champion == Moba.Simulation.ChampionId.Zed
                    ? new Color(0.95f, 0.28f, 0.34f, 1f)
                    : new Color(1.0f, 0.86f, 0.44f, 1f));
            mat.SetColor("_Tint", swingTint);
            mat.SetFloat("_TintAmount", 0.28f);
            mat.SetFloat("_Dither", 0.26f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            WeaponSwingAnimator anim = obj.AddComponent<WeaponSwingAnimator>();
            anim.Init(mat, baseYaw, tilt, size, duration, reverse);
        }

        private sealed class WeaponSwingAnimator : MonoBehaviour
        {
            private Material mat;
            private float baseYaw;
            private float tilt;
            private float baseScale;
            private float duration;
            private bool reverse;
            private float age;

            public void Init(Material material, float yawDeg, float tiltDeg, float scale, float life, bool flip)
            {
                mat = material;
                baseYaw = yawDeg;
                tilt = tiltDeg;
                baseScale = scale;
                duration = Mathf.Max(0.08f, life);
                reverse = flip;
                ApplyPose(0f);
            }

            private void Update()
            {
                age += Time.deltaTime;
                if (age >= duration)
                {
                    Destroy(gameObject);
                    return;
                }
                ApplyPose(age / duration);
            }

            private void ApplyPose(float t)
            {
                float sweep = Mathf.Lerp(reverse ? 32f : -32f, reverse ? -28f : 28f, t);
                transform.rotation = Quaternion.Euler(tilt, baseYaw + sweep, 0f);
                float grow = Mathf.Lerp(0.84f, 1.12f, t);
                float zSign = reverse ? -1f : 1f;
                transform.localScale = new Vector3(baseScale * grow, 1f, baseScale * grow * zSign);
                if (mat != null)
                {
                    float alpha = t < 0.25f ? Mathf.Lerp(0.75f, 1f, t / 0.25f) : Mathf.Lerp(1f, 0f, (t - 0.25f) / 0.75f);
                    // Moba/Sprite fades smoothly via _Dither (0 = opaque, 1 = transparent)
                    mat.SetFloat("_Dither", Mathf.Clamp01(1f - alpha * 0.72f));
                }
            }

            private void OnDestroy()
            {
                if (mat != null) Destroy(mat);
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

        /// <summary>Distinct ranged attack projectile per minion class (Caster arcane bolt vs Cannon fiery shell vs Tower energy orb) with team-colored Ribbon Trails.</summary>
        public void RangedAttackBolt(Moba.Simulation.UnitKind kind, Moba.Simulation.MinionType minionType, Vector3 from, Transform target, Vector3 targetOffset, Color teamColor, float duration)
        {
            if (target == null)
            {
                return;
            }
            bool isBlue = teamColor.b >= teamColor.r;
            if (kind == Moba.Simulation.UnitKind.Tower)
            {
                Color orbMain = isBlue ? new Color(0.22f, 0.74f, 0.98f) : new Color(0.96f, 0.27f, 0.27f);
                Color core = Color.Lerp(orbMain, Color.white, 0.30f);
                Burst(from, 0.72f, orbMain);
                EffectSprite orb = Spawn(PixelFxSheets.Orb(core), from, duration, true, false, true).Additive();
                orb.transform.localScale *= 0.62f;
                orb.Homing(from, target, targetOffset, duration);
                AttachRibbonTrail(orb.gameObject, orbMain, 0.26f, 0.03f, 0.22f);
                return;
            }
            if (minionType == Moba.Simulation.MinionType.Cannon)
            {
                Color cannonFire = new Color(1f, 0.56f, 0.14f);
                Burst(from, 0.75f, cannonFire);
                EffectSprite shell = Spawn(PixelFxSheets.Orb(cannonFire), from, duration, true, false, true).Additive();
                shell.transform.localScale *= 0.44f;
                shell.Homing(from, target, targetOffset, duration);
                AttachRibbonTrail(shell.gameObject, cannonFire, 0.16f, 0.02f, 0.18f);
                return;
            }
            // Authentic League Caster Minion arcane bolt: vivid team-colored core + smooth glowing ribbon trail
            // Blue (#38BDF8) vs Red-Orange (#EF4444) — eliminates washed-out pure white dots!
            Color boltTint = isBlue
                ? new Color(0.220f, 0.741f, 0.973f) // #38BDF8
                : new Color(0.937f, 0.267f, 0.267f); // #EF4444
            Color boltCore = Color.Lerp(boltTint, Color.white, 0.08f);
            EffectSprite bolt = Spawn(PixelFxSheets.Orb(boltCore), from, duration, true, false, true);
            bolt.transform.localScale *= 0.24f;
            bolt.Homing(from, target, targetOffset, duration);
            AttachRibbonTrail(bolt.gameObject, boltTint, 0.09f, 0.01f, 0.14f);
        }

        private static Material sharedRibbonTrailMat;

        private static void AttachRibbonTrail(GameObject host, Color teamColor, float startWidth, float endWidth, float trailTime)
        {
            if (host == null) return;
            if (sharedRibbonTrailMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    sharedRibbonTrailMat = new Material(sh);
                }
            }
            TrailRenderer tr = host.GetComponent<TrailRenderer>();
            if (tr == null)
            {
                tr = host.AddComponent<TrailRenderer>();
            }
            tr.Clear();
            tr.enabled = true;
            tr.emitting = true;
            tr.time = trailTime;
            tr.startWidth = startWidth;
            tr.endWidth = endWidth;
            tr.minVertexDistance = 0.08f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            if (sharedRibbonTrailMat != null)
            {
                tr.sharedMaterial = sharedRibbonTrailMat;
            }
            tr.startColor = new Color(teamColor.r, teamColor.g, teamColor.b, 0.92f);
            tr.endColor = new Color(teamColor.r, teamColor.g, teamColor.b, 0.0f);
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
        /// Zed R Death Mark iconic 3-way converging shadow X-dash: three dark-crimson shadows streak inward
        /// from 120-degree angles and converge onto the target in an X slash right as Zed reappears behind them.
        /// </summary>
        public void ZedRConvergence(Vector3 targetFeet, float targetHeight)
        {
            Vector3 chest = targetFeet + new Vector3(0f, targetHeight * 0.55f, 0f);
            float convergeTime = 0.24f;
            float radius = 3.8f;
            for (int i = 0; i < 3; i++)
            {
                float rad = (i * 120f + 35f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 startPos = chest + dir * radius;
                Vector3 vel = (chest - startPos) / convergeTime;
                EffectSprite streak = Spawn(PixelFxSheets.Orb(DeathRed), startPos, convergeTime, true, false, true).Additive();
                streak.transform.localScale *= 0.62f;
                streak.Moving(vel, 0f);
                streak.Trailing(ShadowColor, 0.65f, 0.02f);
            }
            Ring(targetFeet, 2.2f, DeathRed);

            Schedule(convergeTime, () =>
            {
                Texture2D[] critTex = PixelFxSheets.RiotWeaponCrit(Moba.Simulation.ChampionId.Zed);
                if (critTex != null)
                {
                    Spawn(critTex, chest, 0.38f, false, false, true)
                        .Scaled(2.55f, 2.55f)
                        .Additive()
                        .Dithered(new float[] { 0f, 0.10f, 0.40f, 0.85f });
                }
                Ring(targetFeet, 1.9f, DeathRed);
                Shatter(chest, DeathRed, 10, 4.0f);
                Shatter(chest, ShadowColor, 6, 3.2f);
            });
        }

        /// <summary>
        /// Yasuo R Last Breath aerial 3-slash choreography: three rapid crisscrossing steel-wind katana arcs
        /// in mid-air while suspending targets, finishing with a grounded shockwave slam on landing.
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
                    Vector3 airPos = origin + new Vector3(0f, 1.85f, 0f);
                    float yaw = slashIdx * 115f;
                    Vector3 dir = new Vector3(Mathf.Cos(yaw * Mathf.Deg2Rad), 0f, Mathf.Sin(yaw * Mathf.Deg2Rad));
                    WeaponSwing(Moba.Simulation.ChampionId.Yasuo, origin + new Vector3(0f, 0.85f, 0f), dir, slashIdx, true);
                    Texture2D[] hitTex = PixelFxSheets.RiotWeaponHit(Moba.Simulation.ChampionId.Yasuo);
                    if (hitTex != null)
                    {
                        EffectSprite s = Spawn(hitTex, airPos, 0.28f, false, false, true)
                            .Scaled(2.25f, 2.25f)
                            .Additive()
                            .Dithered(new float[] { 0f, 0.12f, 0.45f, 0.85f });
                        s.SetRoll(slashIdx * 52f - 28f);
                    }
                    Shatter(airPos, WindColor, 6, 3.4f);
                });
            }
            // Ground slam shockwave as Yasuo lands
            Schedule(0.88f, () =>
            {
                Vector3 landFeet = yasuo != null ? yasuo.position : centerFeet;
                Ring(landFeet, 2.6f, WindColor);
                Burst(landFeet + new Vector3(0f, 0.7f, 0f), 2.0f, WindColor);
                Shatter(landFeet + new Vector3(0f, 0.4f, 0f), WindColor, 10, 3.8f);
            });
        }

        /// <summary>Wide katana wind-sweep right in front of Yasuo as he raises Wind Wall.</summary>
        public void YasuoWindWallLaunch(Vector3 casterFeet, Vector3 forward)
        {
            WeaponSwing(Moba.Simulation.ChampionId.Yasuo, casterFeet, forward, 0, true);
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
                EffectSprite crest = Spawn(riotTex, anchorChest, isKeystone ? 0.58f : 0.42f, false, false, true)
                    .Scaled(crestScale, crestScale)
                    .Growing(0.62f, 1.22f)
                    .Additive()
                    .Spinning(isKeystone ? 110f : 70f)
                    .Dithered(new float[] { 0f, 0.12f, 0.48f, 0.92f });
                if (!isTargetAnchored && ownerTransform != null)
                {
                    crest.Following(ownerTransform, new Vector3(0f, 1.25f, 0f));
                }
            }
            Ring(anchorFeet, isKeystone ? 2.1f : 1.4f, treeColor);
            Shatter(anchorChest, treeColor, isKeystone ? 9 : 4, isKeystone ? 3.6f : 2.2f);
            if (isKeystone)
            {
                FlashLight(anchorChest, treeColor, 2.6f, 6.8f, 0.28f);
            }
            if (isKeystone && !isTargetAnchored && ownerTransform != null)
            {
                Swirl(ownerTransform, treeColor, 0.65f);
            }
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
