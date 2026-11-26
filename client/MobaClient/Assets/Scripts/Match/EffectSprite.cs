using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Pooled, zero-MPB, SRP-Batcher-compatible VFX sprite [STEP-06A Leverage 2 & 6].
    /// Pre-allocates up to 128 reusable slots (no Instantiate/Destroy GC churn) and binds cached
    /// SharedMaterials keyed by (Texture, Additive, FadeBucket, Tint) instead of MaterialPropertyBlock.
    /// </summary>
    public sealed class EffectSprite : MonoBehaviour
    {
        private const int PoolMaxCapacity = 128;

        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int DitherId = Shader.PropertyToID("_Dither");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int TintAmountId = Shader.PropertyToID("_TintAmount");

        private struct SpriteMatKey : System.IEquatable<SpriteMatKey>
        {
            public int TexId;
            public bool Additive;
            public int FadeBucket;
            public uint TintKey;

            public bool Equals(SpriteMatKey other) =>
                TexId == other.TexId && Additive == other.Additive && FadeBucket == other.FadeBucket && TintKey == other.TintKey;

            public override bool Equals(object obj) => obj is SpriteMatKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = TexId;
                    h = (h * 397) ^ (Additive ? 1 : 0);
                    h = (h * 397) ^ (FadeBucket << 2);
                    h = (h * 397) ^ (int)TintKey;
                    return h;
                }
            }
        }

        private static readonly Dictionary<SpriteMatKey, Material> sharedSpriteMaterials = new Dictionary<SpriteMatKey, Material>(256);
        private static readonly Stack<EffectSprite> pool = new Stack<EffectSprite>(PoolMaxCapacity);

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
        private bool isAdditive;
        private bool homing;
        private Vector3 homingStart;
        private Transform homingTarget;
        private Vector3 homingOffset;
        private float homingDuration;
        private bool stopped;
        private bool inUse;
        private VfxPriority priority = VfxPriority.GameplayCritical;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private int shownFrame = -1;
        private int shownFadeBucket = -1;
        private uint shownTintKey;
        private bool shownAdditive;
        private Color trailColor;
        private float trailSize;
        private float trailInterval;
        private float trailTimer;
        private Color emberColor;
        private float emberInterval;
        private float emberTimer;
        private float emberHalfWidth;
        private float emberHeight;

        public static void PreWarmPool(Transform parent, int count = PoolMaxCapacity)
        {
            if (parent == null) return;
            int target = Mathf.Clamp(count, 0, PoolMaxCapacity);
            while (pool.Count < target)
            {
                EffectSprite slot = CreatePooledInstance(parent);
                slot.gameObject.SetActive(false);
                pool.Push(slot);
            }
        }

        public static void ClearPool()
        {
            pool.Clear();
        }

        private static EffectSprite CreatePooledInstance(Transform parent)
        {
            GameObject target = new GameObject("Effect");
            target.transform.SetParent(parent, false);
            EffectSprite effect = target.AddComponent<EffectSprite>();
            effect.meshFilter = target.AddComponent<MeshFilter>();
            effect.meshFilter.sharedMesh = PixelQuads.Center;
            effect.meshRenderer = target.AddComponent<MeshRenderer>();
            effect.meshRenderer.sharedMaterial = PixelQuads.SpriteMaterial;
            effect.meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effect.meshRenderer.receiveShadows = false;
            return effect;
        }

        public static EffectSprite Spawn(Transform parent, Texture2D[] frames, Vector3 position, float framesPerSecond, float life, bool loop, bool flat, bool centered)
        {
            return Spawn(parent, frames, position, framesPerSecond, life, loop, flat, centered, VfxPriority.GameplayCritical);
        }

        public static EffectSprite Spawn(
            Transform parent, Texture2D[] frames, Vector3 position, float framesPerSecond, float life,
            bool loop, bool flat, bool centered, VfxPriority priority)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null)
            {
                return null;
            }
            if (!VfxBudgetController.CanSpawn(priority))
            {
                return null;
            }

            EffectSprite effect = null;
            while (pool.Count > 0 && effect == null)
            {
                EffectSprite candidate = pool.Pop();
                if (candidate != null && candidate.gameObject != null)
                {
                    effect = candidate;
                }
            }
            if (effect == null)
            {
                effect = CreatePooledInstance(parent);
            }
            else if (effect.transform.parent != parent)
            {
                effect.transform.SetParent(parent, false);
            }

            effect.ResetState();
            effect.inUse = true;
            effect.priority = priority;
            effect.frames = frames;
            effect.framesPerSecond = framesPerSecond;
            effect.life = life;
            effect.loop = loop;
            effect.flat = flat;
            effect.position = position;
            effect.meshFilter.sharedMesh = centered ? PixelQuads.Center : PixelQuads.Bottom;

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
            effect.baseScale = new Vector3(width, depth, 1f);
            effect.transform.localScale = effect.baseScale;
            effect.gameObject.SetActive(true);
            VfxBudgetController.NotifySpawned(priority);
            effect.Refresh();
            effect.Apply();
            return effect;
        }

        private void ResetState()
        {
            frames = null;
            framesPerSecond = 10f;
            loop = false;
            life = 0f;
            age = 0f;
            flat = false;
            follow = null;
            offset = Vector3.zero;
            position = Vector3.zero;
            velocity = Vector3.zero;
            gravity = 0f;
            roll = 0f;
            spinSpeed = 0f;
            growing = false;
            baseScale = Vector3.one;
            growStart = 1f;
            growEnd = 1f;
            ditherSteps = null;
            tint = Color.white;
            tintAmount = 0f;
            isAdditive = false;
            homing = false;
            homingStart = Vector3.zero;
            homingTarget = null;
            homingOffset = Vector3.zero;
            homingDuration = 0.05f;
            stopped = false;
            shownFrame = -1;
            shownFadeBucket = -1;
            shownTintKey = uint.MaxValue;
            shownAdditive = false;
            trailInterval = 0f;
            trailTimer = 0f;
            emberInterval = 0f;
            emberTimer = 0f;
            TrailRenderer tr = GetComponent<TrailRenderer>();
            if (tr != null)
            {
                tr.emitting = false;
                tr.Clear();
                tr.enabled = false;
            }
            Light lt = GetComponent<Light>();
            if (lt != null)
            {
                lt.enabled = false;
            }
        }

        public EffectSprite Scaled(float widthMeters, float heightMeters)
        {
            baseScale = new Vector3(widthMeters, heightMeters, 1f);
            transform.localScale = baseScale;
            return this;
        }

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

        public EffectSprite Homing(Vector3 start, Transform target, Vector3 targetOffset, float duration)
        {
            homing = true;
            homingStart = start;
            homingTarget = target;
            homingOffset = targetOffset;
            homingDuration = Mathf.Max(0.05f, duration);
            return this;
        }

        public EffectSprite Dithered(float[] steps)
        {
            ditherSteps = steps;
            return this;
        }

        public EffectSprite Tinted(Color color, float amount)
        {
            tint = color;
            tintAmount = amount;
            Refresh();
            return this;
        }

        public EffectSprite Additive()
        {
            isAdditive = true;
            Refresh();
            return this;
        }

        public EffectSprite Trailing(Color color, float size, float interval)
        {
            trailColor = color;
            trailSize = size;
            trailInterval = interval;
            return this;
        }

        public EffectSprite Embers(Color color, float interval, float halfWidth, float height)
        {
            emberColor = color;
            emberInterval = interval;
            emberHalfWidth = halfWidth;
            emberHeight = height;
            return this;
        }

        public void Place(Vector3 world)
        {
            position = world;
            Apply();
        }

        public void SetRoll(float degrees)
        {
            roll = degrees;
        }

        public void Stop()
        {
            stopped = true;
        }

        private void Release()
        {
            if (!inUse)
            {
                return;
            }
            inUse = false;
            VfxBudgetController.NotifyReleased(priority);
            if (pool.Count < PoolMaxCapacity)
            {
                follow = null;
                homingTarget = null;
                TrailRenderer tr = GetComponent<TrailRenderer>();
                if (tr != null)
                {
                    tr.emitting = false;
                    tr.Clear();
                    tr.enabled = false;
                }
                Light lt = GetComponent<Light>();
                if (lt != null)
                {
                    lt.enabled = false;
                }
                gameObject.SetActive(false);
                pool.Push(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (inUse)
            {
                inUse = false;
                VfxBudgetController.NotifyReleased(priority);
            }
        }

        private void LateUpdate()
        {
            if (!inUse)
            {
                return;
            }
            float deltaTime = Time.deltaTime;
            age += deltaTime;
            if (stopped || (life >= 0f && age >= life))
            {
                Release();
                return;
            }

            if (homing)
            {
                if (homingTarget == null)
                {
                    Release();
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

        private static uint QuantizeTint(Color c, float amount)
        {
            int amt = Mathf.Clamp(Mathf.RoundToInt(amount * 4f), 0, 4);
            if (amt == 0) return 0u;
            uint r = (uint)Mathf.Clamp(Mathf.RoundToInt(c.r * 15f), 0, 15);
            uint g = (uint)Mathf.Clamp(Mathf.RoundToInt(c.g * 15f), 0, 15);
            uint b = (uint)Mathf.Clamp(Mathf.RoundToInt(c.b * 15f), 0, 15);
            return ((uint)amt << 12) | (r << 8) | (g << 4) | b;
        }

        private static Material GetSharedSpriteMaterial(Texture2D tex, bool additive, int fadeBucket, Color tintCol, float tintAmt, uint tintKey)
        {
            SpriteMatKey key = new SpriteMatKey
            {
                TexId = tex != null ? tex.GetInstanceID() : 0,
                Additive = additive,
                FadeBucket = fadeBucket,
                TintKey = tintKey
            };

            Material mat;
            if (sharedSpriteMaterials.TryGetValue(key, out mat) && mat != null)
            {
                return mat;
            }

            if (sharedSpriteMaterials.Count > 512)
            {
                // Bounded safety cap: reuse template if procedural texture explosion ever occurred
                Material templateFallback = additive ? PixelQuads.AdditiveMaterial : PixelQuads.SpriteMaterial;
                return templateFallback;
            }

            Material template = additive ? PixelQuads.AdditiveMaterial : PixelQuads.SpriteMaterial;
            mat = new Material(template);
            mat.name = (additive ? "FxAdd_" : "FxSpr_") + key.TexId + "_" + fadeBucket;
            if (tex != null) mat.SetTexture(MainTextureId, tex);
            float fadeVal = fadeBucket == 0 ? 0f : (fadeBucket == 1 ? 0.28f : (fadeBucket == 2 ? 0.52f : 0.76f));
            mat.SetFloat(DitherId, fadeVal);
            mat.SetColor(TintId, tintCol);
            mat.SetFloat(TintAmountId, tintKey == 0u ? 0f : tintAmt);
            mat.enableInstancing = true;
            sharedSpriteMaterials[key] = mat;
            return mat;
        }

        private void Refresh()
        {
            if (frames == null || frames.Length == 0 || meshRenderer == null)
            {
                return;
            }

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

            int fadeBucket = dither <= 0.10f ? 0 : (dither < 0.40f ? 1 : (dither < 0.64f ? 2 : 3));
            uint tintKey = QuantizeTint(tint, tintAmount);
            if (index == shownFrame && fadeBucket == shownFadeBucket && tintKey == shownTintKey && isAdditive == shownAdditive)
            {
                return;
            }
            shownFrame = index;
            shownFadeBucket = fadeBucket;
            shownTintKey = tintKey;
            shownAdditive = isAdditive;

            Material sharedMat = GetSharedSpriteMaterial(frames[index], isAdditive, fadeBucket, tint, tintAmount, tintKey);
            if (meshRenderer.sharedMaterial != sharedMat)
            {
                meshRenderer.sharedMaterial = sharedMat;
            }
            if (meshRenderer.HasPropertyBlock())
            {
                meshRenderer.SetPropertyBlock(null);
            }
        }

        private void Apply()
        {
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
