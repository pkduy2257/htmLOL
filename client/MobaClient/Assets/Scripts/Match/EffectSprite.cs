using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Một hiệu ứng pixel art đang chạy: tấm sprite phát các khung ở 10 khung mỗi giây (đổi khung rời rạc, không nội suy), có thể lặp,
    /// bám theo một đối tượng, bay theo vận tốc và trọng lực hoặc đuổi theo mục tiêu, làm mờ bằng rải điểm và nhuộm màu.
    /// Vị trí luôn bám lưới điểm ảnh. Hết thời gian sống thì tự hủy.
    /// </summary>
    public sealed class EffectSprite : MonoBehaviour
    {
        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int DitherId = Shader.PropertyToID("_Dither");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int TintAmountId = Shader.PropertyToID("_TintAmount");

        private Texture2D[] frames;
        private float framesPerSecond;
        private bool loop;
        private float life;
        private float age;
        private bool flat;
        private Transform follow;
        private Vector3 offset;
        private Vector3 position;
        private Vector3 velocity;
        private float gravity;
        private float roll;
        private float spinSpeed;
        private bool growing;
        private Vector3 baseScale = Vector3.one;
        private float growStart = 1f;
        private float growEnd = 1f;
        private float[] ditherSteps;
        private Color tint = Color.white;
        private float tintAmount;
        private bool homing;
        private Vector3 homingStart;
        private Transform homingTarget;
        private Vector3 homingOffset;
        private float homingDuration;
        private bool stopped;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock block;
        private int shownFrame = -1;
        private float shownDither = -1f;
        private Color trailColor;
        private float trailSize;
        private float trailInterval;
        private float trailTimer;
        private Color emberColor;
        private float emberInterval;
        private float emberTimer;
        private float emberHalfWidth;
        private float emberHeight;

        /// <summary>
        /// Tạo một hiệu ứng. life âm là sống tới khi bị <see cref="Stop"/>. flat đặt tấm nằm phẳng trên sân (vòng dưới chân),
        /// ngược lại tấm đứng quay mặt về camera. centered đặt gốc ở tâm thay vì giữa đáy.
        /// </summary>
        public static EffectSprite Spawn(Transform parent, Texture2D[] frames, Vector3 position, float framesPerSecond, float life, bool loop, bool flat, bool centered)
        {
            GameObject target = new GameObject("Effect");
            target.transform.SetParent(parent, false);
            EffectSprite effect = target.AddComponent<EffectSprite>();
            effect.frames = frames;
            effect.framesPerSecond = framesPerSecond;
            effect.life = life;
            effect.loop = loop;
            effect.flat = flat;
            effect.position = position;

            MeshFilter filter = target.AddComponent<MeshFilter>();
            if (centered)
            {
                filter.sharedMesh = PixelQuads.Center;
            }
            else
            {
                filter.sharedMesh = PixelQuads.Bottom;
            }
            effect.meshRenderer = target.AddComponent<MeshRenderer>();
            effect.meshRenderer.sharedMaterial = PixelQuads.SpriteMaterial;
            effect.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effect.meshRenderer.receiveShadows = false;
            effect.block = new MaterialPropertyBlock();

            Texture2D first = frames[0];
            float hdFactor = 1f;
            if (!string.IsNullOrEmpty(first.name))
            {
                if (first.name.StartsWith("hd8_")) hdFactor = 8f;
                else if (first.name.StartsWith("hd6_")) hdFactor = 6f;
                else if (first.name.StartsWith("hd5_")) hdFactor = 5f;
                else if (first.name.StartsWith("hd4_")) hdFactor = 4f;
                else if (first.name.StartsWith("hd3_")) hdFactor = 3f;
                else if (first.name.StartsWith("hd2_")) hdFactor = 2f;
            }
            float width = first.width / (PixelView.PixelsPerMeter * hdFactor);
            float depth = first.height / (PixelView.PixelsPerMeter * hdFactor);
            if (flat)
            {
                depth = depth / PixelView.SinPitch;
            }
            target.transform.localScale = new Vector3(width, depth, 1f);
            effect.baseScale = target.transform.localScale;
            effect.Refresh();
            return effect;
        }

        public EffectSprite Scaled(float widthMeters, float heightMeters)
        {
            baseScale = new Vector3(widthMeters, heightMeters, 1f);
            transform.localScale = baseScale;
            return this;
        }

        /// <summary>Smoothly punches/expands the effect along a cubic ease-out curve over its lifetime.</summary>
        public EffectSprite Growing(float startMultiplier, float endMultiplier)
        {
            growing = true;
            growStart = startMultiplier;
            growEnd = endMultiplier;
            transform.localScale = baseScale * startMultiplier;
            return this;
        }

        public EffectSprite Spinning(float degreesPerSecond)
        {
            spinSpeed = degreesPerSecond;
            return this;
        }

        public EffectSprite Following(Transform target, Vector3 worldOffset)
        {
            follow = target;
            offset = worldOffset;
            return this;
        }

        public EffectSprite Moving(Vector3 startVelocity, float gravityPerSecond)
        {
            velocity = startVelocity;
            gravity = gravityPerSecond;
            return this;
        }

        /// <summary>Bay thẳng từ điểm đầu tới mục tiêu trong duration giây (có độ cong nhẹ); mục tiêu bị hủy giữa đường thì hiệu ứng tắt.</summary>
        public EffectSprite Homing(Vector3 start, Transform target, Vector3 targetOffset, float duration)
        {
            homing = true;
            homingStart = start;
            homingTarget = target;
            homingOffset = targetOffset;
            homingDuration = Mathf.Max(0.05f, duration);
            return this;
        }

        /// <summary>Mức rải điểm theo thời gian sống: chia đều thời gian sống cho từng bậc (0 là đầy đủ, gần 1 là còn rất ít điểm).</summary>
        public EffectSprite Dithered(float[] steps)
        {
            ditherSteps = steps;
            return this;
        }

        public EffectSprite Tinted(Color color, float amount)
        {
            tint = color;
            tintAmount = amount;
            return this;
        }

        /// <summary>Switches this effect to luminous additive blending (Moba/FxAdditive).</summary>
        public EffectSprite Additive()
        {
            if (meshRenderer != null)
            {
                meshRenderer.sharedMaterial = PixelQuads.AdditiveMaterial;
            }
            return this;
        }

        /// <summary>Để lại chấm nhỏ phía sau cứ mỗi interval giây trong lúc bay (đuôi quả cầu lửa).</summary>
        public EffectSprite Trailing(Color color, float size, float interval)
        {
            trailColor = color;
            trailSize = size;
            trailInterval = interval;
            return this;
        }

        /// <summary>
        /// Nhả đốm lửa bay lên cứ mỗi interval giây, rải ngang trong nửa bề rộng halfWidth (mét) và cao tới height (mét) quanh vị trí của hiệu ứng
        /// (lửa bám thân người bị Thiêu Đốt).
        /// </summary>
        public EffectSprite Embers(Color color, float interval, float halfWidth, float height)
        {
            emberColor = color;
            emberInterval = interval;
            emberHalfWidth = halfWidth;
            emberHeight = height;
            return this;
        }

        /// <summary>Đặt vị trí trực tiếp (đạn bay do MatchView điều khiển).</summary>
        public void Place(Vector3 world)
        {
            position = world;
            Apply();
        }

        /// <summary>Xoay tấm trong mặt phẳng màn hình (đạn dài xoay theo hướng bay).</summary>
        public void SetRoll(float degrees)
        {
            roll = degrees;
        }

        public void Stop()
        {
            stopped = true;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            age += deltaTime;
            if (stopped || (life >= 0f && age >= life))
            {
                Destroy(gameObject);
                return;
            }

            if (homing)
            {
                if (homingTarget == null)
                {
                    Destroy(gameObject);
                    return;
                }
                float t = Mathf.Clamp01(age / homingDuration);
                position = Vector3.Lerp(homingStart, homingTarget.position + homingOffset, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.6f);
            }
            else if (follow != null)
            {
                position = follow.position + offset;
            }
            else
            {
                velocity.y += gravity * deltaTime;
                position += velocity * deltaTime;
            }

            if (!Mathf.Approximately(spinSpeed, 0f))
            {
                roll += spinSpeed * deltaTime;
            }
            if (growing && life > 0f)
            {
                float t = Mathf.Clamp01(age / life);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                float mult = Mathf.Lerp(growStart, growEnd, ease);
                transform.localScale = baseScale * mult;
            }

            EmitParticles(deltaTime);
            Refresh();
            Apply();
        }

        /// <summary>Nhả chấm đuôi và đốm lửa theo chu kỳ đã đặt bằng <see cref="Trailing"/> và <see cref="Embers"/>.</summary>
        private void EmitParticles(float deltaTime)
        {
            EffectsLayer layer = EffectsLayer.Current;
            if (layer == null)
            {
                return;
            }
            if (trailInterval > 0f)
            {
                trailTimer -= deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = trailInterval;
                    layer.Trail(position, trailColor, trailSize);
                }
            }
            if (emberInterval > 0f)
            {
                emberTimer -= deltaTime;
                if (emberTimer <= 0f)
                {
                    emberTimer = emberInterval;
                    float across = Random.Range(-emberHalfWidth, emberHalfWidth);
                    float up = Random.Range(emberHeight * 0.3f, emberHeight);
                    layer.Ember(position + PixelView.Right * across + new Vector3(0f, up, 0f), emberColor);
                }
            }
        }

        /// <summary>Chọn khung hình và mức rải điểm theo tuổi hiệu ứng; chỉ ghi lại thuộc tính khi giá trị đổi.</summary>
        private void Refresh()
        {
            int index = Mathf.FloorToInt(age * framesPerSecond);
            if (loop)
            {
                index = index % frames.Length;
            }
            else
            {
                index = Mathf.Min(index, frames.Length - 1);
            }

            float dither = 0f;
            if (ditherSteps != null && ditherSteps.Length > 0 && life > 0f)
            {
                float progress = Mathf.Clamp01(age / life);
                if (ditherSteps.Length == 1)
                {
                    dither = ditherSteps[0];
                }
                else
                {
                    float scaled = progress * (ditherSteps.Length - 1);
                    int lo = Mathf.Min(Mathf.FloorToInt(scaled), ditherSteps.Length - 2);
                    float frac = scaled - lo;
                    dither = Mathf.Lerp(ditherSteps[lo], ditherSteps[lo + 1], frac);
                }
            }

            if (index == shownFrame && Mathf.Abs(dither - shownDither) < 0.002f)
            {
                return;
            }
            shownFrame = index;
            shownDither = dither;
            meshRenderer.GetPropertyBlock(block);
            block.SetTexture(MainTextureId, frames[index]);
            block.SetFloat(DitherId, dither);
            block.SetColor(TintId, tint);
            block.SetFloat(TintAmountId, tintAmount);
            meshRenderer.SetPropertyBlock(block);
        }

        private void Apply()
        {
            // Smooth sub-pixel 3D positioning eliminates coarse pixel-grid jitter on moving VFX
            transform.position = position;
            if (flat)
            {
                transform.rotation = PixelView.FlatRotation * Quaternion.Euler(0f, 0f, roll);
            }
            else
            {
                transform.rotation = PixelView.CameraRotation * Quaternion.Euler(0f, 0f, roll);
            }
        }
    }
}
