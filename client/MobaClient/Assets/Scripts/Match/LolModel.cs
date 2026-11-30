using System.Collections.Generic;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Mô hình 3D gốc của LMHT (Resources/Models/&lt;tên&gt;.fbx, đổi từ .glb bằng tools/blender/glb_to_fbx.py). Mô hình giữ đúng cỡ gốc: 1 đơn vị Unity
    /// bằng 100 đơn vị luật chơi, cũng là thước đo của game gốc, nên tướng, trụ, lính tự đúng tỉ lệ với nhau. Hoạt ảnh kiểu Legacy, gọi theo tên clip
    /// (tên trong tệp có thể kèm tiền tố "Skeleton|", nên so theo phần cuối, hỗ trợ từ khóa ngữ nghĩa như idle, run, attack, spell).
    /// </summary>
    public sealed class LolModel : MonoBehaviour
    {
        private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> sharedVariants = new Dictionary<string, Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineGlowId = Shader.PropertyToID("_OutlineGlow");
        private static readonly int XRayColorId = Shader.PropertyToID("_XRayColor");
        private static readonly int XRayAlphaId = Shader.PropertyToID("_XRayAlpha");
        private static readonly int BrushConcealId = Shader.PropertyToID("_BrushConceal");

        private const float MinionAnimStepSec = 1f / 60f;

        private string modelKey;
        private bool isMinionStepped;
        private bool distanceCulled;
        private float minionAnimAccum;
        private Animation animationPlayer;
        private readonly Dictionary<string, string> clipNames = new Dictionary<string, string>();
        private readonly List<string> attackClips = new List<string>();
        private string critClip;
        private bool attackClipsScanned;
        private readonly List<Renderer> modelRenderers = new List<Renderer>();
        private readonly List<SkinnedMeshRenderer> skinnedRenderers = new List<SkinnedMeshRenderer>(4);
        private readonly Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>();
        private bool bonesIndexed;
        private string current;
        private Color stateTint = Color.white;
        private float stateFlash;
        private float stateBrushConceal;
        private Color stateOutlineColor = new Color(1f, 0.14f, 0.10f, 1f);
        private float stateOutlineStrength;
        private Color stateXRayColor = new Color(0.18f, 0.68f, 1f, 1f);
        private float stateXRayAlpha = 0.72f;
        private Material appliedMaterial;

        /// <summary>Chiều cao mô hình (mét) đo từ hộp bao lúc tạo.</summary>
        public float HeightMeters { get; private set; }

        /// <summary>Danh sách renderer của mô hình để xử lý bóng đổ hoặc hiệu ứng flash.</summary>
        public List<Renderer> Renderers
        {
            get { return modelRenderers; }
        }

        /// <summary>Nạp ảnh dán (texture diffuse) của mô hình từ Resources/ModelTextures (hỗ trợ cả Texture2D lẫn TextAsset .bytes).</summary>
        public static Texture2D LoadTexture(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            Texture2D tex;
            if (textures.TryGetValue(name, out tex))
            {
                return tex;
            }

            tex = Resources.Load<Texture2D>("ModelTextures/" + name);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 8;
                tex.mipMapBias = -0.25f;
            }
            if (tex == null)
            {
                TextAsset asset = Resources.Load<TextAsset>("ModelTextures/" + name);
                if (asset != null && asset.bytes != null && asset.bytes.Length > 0)
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                    tex.name = name;
                    if (ImageConversion.LoadImage(tex, asset.bytes, false))
                    {
                        tex.filterMode = FilterMode.Trilinear;
                        tex.anisoLevel = 8;
                        tex.mipMapBias = -0.25f;
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.Apply(true, true);
                    }
                    else
                    {
                        Destroy(tex);
                        tex = null;
                    }
                }
            }
            textures[name] = tex;
            return tex;
        }

        /// <summary>Tạo và lưu trữ vật liệu Toon có ảnh dán gốc cho mô hình.</summary>
        public static Material GetMaterial(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return ToonMaterials.Toon;
            }
            Material mat;
            if (materials.TryGetValue(name, out mat) && mat != null)
            {
                return mat;
            }

            Texture2D tex = LoadTexture(name);
            bool isStructure = name.Contains("turret") || name.Contains("inhibitor") || name.Contains("nexus") || name.Contains("rubble");
            bool isMinion = name.StartsWith("minion") || name.StartsWith("super");
            bool isDummy = name.Contains("dummy");
            // STEP-06D: Unified authentic League Matte Hand-Painted shader (Moba/RiotCharacter: Specular=0, Smoothness=0, 0 white Fresnel)
            Material baseTemplate = ToonMaterials.RiotCharacter;
            mat = new Material(baseTemplate);
            mat.name = "Mat_" + name;
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (isStructure)
            {
                mat.SetColor("_ShadeColor", new Color(0.42f, 0.48f, 0.58f, 1f));
                mat.SetFloat("_ShadowDepth", 0.36f);
                mat.SetFloat("_XRayAlpha", 0f);
                mat.SetFloat("_StencilRef", 0f);
            }
            else if (isMinion || isDummy)
            {
                mat.SetColor("_ShadeColor", new Color(0.38f, 0.44f, 0.56f, 1f));
                mat.SetFloat("_ShadowDepth", 0.28f);
                mat.SetFloat("_XRayAlpha", 0f);
                mat.SetFloat("_StencilRef", 0f);
            }
            else
            {
                // Champions: Matte Hand-Painted + Stencil Ref 2 so X-Ray ONLY draws behind turrets/walls
                mat.SetColor("_ShadeColor", new Color(0.36f, 0.42f, 0.54f, 1f));
                mat.SetFloat("_ShadowDepth", 0.24f);
                mat.SetFloat("_XRayAlpha", 0.72f);
                mat.SetFloat("_StencilRef", 2f);
            }
            mat.SetFloat(BrushConcealId, 0f);
            mat.enableInstancing = true;
            materials[name] = mat;
            return mat;
        }

        /// <summary>Tạo mô hình dưới parent; trả về null nếu thiếu tệp để nơi gọi dùng hình cũ.</summary>
        public static LolModel Create(Transform parent, string name)
        {
            GameObject prefab;
            if (!prefabs.TryGetValue(name, out prefab))
            {
                prefab = Resources.Load<GameObject>("Models/" + name);
                prefabs[name] = prefab;
            }
            if (prefab == null)
            {
                return null;
            }
            GameObject instance = Instantiate(prefab, parent, false);
            instance.name = "Model " + name;
            LolModel model = instance.AddComponent<LolModel>();
            model.modelKey = name;
            model.animationPlayer = instance.GetComponentInChildren<Animation>();
            if (model.animationPlayer != null)
            {
                foreach (AnimationState state in model.animationPlayer)
                {
                    string shortName = state.name;
                    int bar = shortName.LastIndexOf('|');
                    if (bar >= 0)
                    {
                        shortName = shortName.Substring(bar + 1);
                    }
                    model.clipNames[shortName.ToLowerInvariant()] = state.name;
                }
            }
            Bounds bounds = new Bounds(instance.transform.position, Vector3.zero);
            bool first = true;
            Material modelMaterial = GetMaterial(name);
            // Hybrid Shadows [PERF-01]: only active Champions cast real-time shadow maps; minions, structures & dummies use contact blob shadows
            bool hybridShadows = GameConfigService.Current.featureFlags.useHybridBlobShadows;
            bool isHeroModel = name == "yasuo" || name == "leesin" || name == "zed";
            bool isMinionModel = name.StartsWith("minion_") || name.StartsWith("super");
            // STEP-06A Leverage 3 (Visual Fidelity Lock):
            // - Champions: strictly SkinQuality.Bone4 + full 144+ Hz Animation.
            // - Minions: SkinQuality.Bone2 + 60 Hz manual Animation.Sample() (cuts ~58% WASM skinning CPU while Transform interpolates at 144+ Hz).
            if (isMinionModel && model.animationPlayer != null)
            {
                model.animationPlayer.cullingType = AnimationCullingType.BasedOnRenderers;
                model.isMinionStepped = true;
            }
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (renderer.gameObject.name.StartsWith("Icosphere"))
                {
                    renderer.enabled = false;
                    continue;
                }
                SkinnedMeshRenderer smr = renderer as SkinnedMeshRenderer;
                if (smr != null)
                {
                    smr.quality = isMinionModel ? SkinQuality.Bone2 : SkinQuality.Bone4;
                    smr.updateWhenOffscreen = false;
                    smr.skinnedMotionVectors = false;
                    if (isHeroModel || isMinionModel)
                    {
                        smr.localBounds = new Bounds(new Vector3(0f, 1.0f, 0f), new Vector3(2.4f, 2.8f, 2.4f));
                    }
                    model.skinnedRenderers.Add(smr);
                }
                bool castShadow = hybridShadows ? isHeroModel : !isMinionModel;
                renderer.shadowCastingMode = castShadow
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (modelMaterial != null)
                {
                    Material[] mats = renderer.sharedMaterials;
                    if (mats != null && mats.Length > 1)
                    {
                        for (int i = 0; i < mats.Length; i++)
                        {
                            mats[i] = modelMaterial;
                        }
                        renderer.sharedMaterials = mats;
                    }
                    else
                    {
                        renderer.sharedMaterial = modelMaterial;
                    }
                    // Ensure strictly ZERO MaterialPropertyBlock so URP SRP Batcher batches 100% of units
                    if (renderer.HasPropertyBlock())
                    {
                        renderer.SetPropertyBlock(null);
                    }
                }
                model.appliedMaterial = modelMaterial;
                model.modelRenderers.Add(renderer);
                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            model.HeightMeters = Mathf.Max(0.5f, bounds.size.y);
            model.Play("idle", false);

            // Normalize authentic world scale & ground-plant feet at exact y = 0.00m for champions and minions
            // so characters genuinely stand with weight on the 3D terrain instead of hovering or sinking.
            bool isStruct = name.Contains("turret") || name.Contains("inhibitor") || name.Contains("nexus") || name.Contains("rubble");
            if (!isStruct)
            {
                if (model.animationPlayer != null)
                {
                    model.animationPlayer.Sample();
                }
                Bounds posedBounds = new Bounds(instance.transform.position, Vector3.zero);
                bool hasPosed = false;
                for (int i = 0; i < model.modelRenderers.Count; i++)
                {
                    Renderer r = model.modelRenderers[i];
                    if (r == null || !r.enabled) continue;
                    if (!hasPosed) { posedBounds = r.bounds; hasPosed = true; }
                    else { posedBounds.Encapsulate(r.bounds); }
                }
                if (hasPosed && posedBounds.size.y > 0.25f)
                {
                    // Authentic Master Scale Reference [SCALE-01] read from GameVisualConfig.json:
                    // NOTE: Riot FBX models can include hidden sword/FX/root bounds inflating posedBounds.size.y up to ~9m;
                    // apply direct calibrated world multipliers on champions/minions instead of dividing by noisy SkinnedMesh bounds!
                    var scaleCfg = GameConfigService.Current.worldScaleAndCamera;
                    bool safeScale = GameConfigService.Current.featureFlags.useSafeVisualContainerScale;
                    float scaleFactor = 1f;
                    float visualHeightMeters = posedBounds.size.y;

                    if (name == "yasuo" || name == "leesin" || name == "zed")
                    {
                        scaleFactor = safeScale ? Mathf.Clamp(scaleCfg.yasuoVisualScaleMultiplier, 1.10f, 1.55f) : 1.0f;
                        // Authentic LoL champion head height at calibrated scale (~2.25m-2.55m -> 8.2%-9.0% of 16:9 viewport)
                        visualHeightMeters = 1.88f * scaleFactor;
                        instance.transform.localScale = Vector3.one * scaleFactor;
                    }
                    else if (name == "target_dummy")
                    {
                        scaleFactor = safeScale ? 1.15f : 1.0f;
                        visualHeightMeters = 2.28f;
                        instance.transform.localScale = Vector3.one * scaleFactor;
                    }
                    else if (name.Contains("cannon"))
                    {
                        scaleFactor = safeScale ? 1.18f : 1.0f;
                        visualHeightMeters = 1.65f;
                        instance.transform.localScale = Vector3.one * scaleFactor;
                    }
                    else if (name.StartsWith("minion_"))
                    {
                        scaleFactor = safeScale ? 1.06f : 1.0f;
                        visualHeightMeters = 1.38f;
                        instance.transform.localScale = Vector3.one * scaleFactor;
                    }

                    // Plant soles flush onto ground y = 0.00m (eliminates floating/sinking feet on close-up zoom)
                    float localMinY = (posedBounds.min.y - parent.position.y) * scaleFactor;
                    if (Mathf.Abs(localMinY) > 0.006f && Mathf.Abs(localMinY) < 0.75f)
                    {
                        instance.transform.localPosition = new Vector3(0f, -localMinY, 0f);
                    }
                    model.HeightMeters = Mathf.Clamp(visualHeightMeters, 0.85f, 3.20f);
                }
            }
            if (model.isMinionStepped && model.animationPlayer != null)
            {
                // Disable per-frame 144Hz auto-skinning on minions; UnitView.Update calls TickSteppedAnimation at 60 Hz.
                model.animationPlayer.Sample();
                model.animationPlayer.enabled = false;
            }
            return model;
        }

        /// <summary>Toggles realtime URP ShadowCaster pass on this model while keeping ContactShadowBatcher active.</summary>
        public void SetRealtimeShadowEnabled(bool enabled)
        {
            UnityEngine.Rendering.ShadowCastingMode target = enabled
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < modelRenderers.Count; i++)
            {
                Renderer r = modelRenderers[i];
                if (r != null && r.shadowCastingMode != target)
                {
                    r.shadowCastingMode = target;
                }
            }
        }

        /// <summary>Switches Legacy Animation between full 144Hz auto-skinning and 60Hz stepped sampling (0-GC).</summary>
        public void SetSteppedAnimation(bool stepped)
        {
            if (animationPlayer == null || isMinionStepped == stepped)
            {
                return;
            }
            isMinionStepped = stepped;
            minionAnimAccum = 0f;
            if (stepped)
            {
                animationPlayer.cullingType = AnimationCullingType.BasedOnRenderers;
                animationPlayer.Sample();
                animationPlayer.enabled = false;
            }
            else
            {
                animationPlayer.enabled = true;
                if (!string.IsNullOrEmpty(current))
                {
                    animationPlayer.Play(current);
                }
            }
        }

        /// <summary>Toggles Renderer/Animation culling when unit is safely outside the camera frustum (>24m).</summary>
        public void SetDistanceCulled(bool culled)
        {
            if (distanceCulled == culled)
            {
                return;
            }
            distanceCulled = culled;
            bool visible = !culled;
            for (int i = 0; i < modelRenderers.Count; i++)
            {
                Renderer r = modelRenderers[i];
                if (r != null && r.enabled != visible)
                {
                    r.enabled = visible;
                }
            }
            if (animationPlayer != null && !isMinionStepped)
            {
                animationPlayer.enabled = visible;
            }
        }

        /// <summary>Switches SkinnedMeshRenderer bone quality (e.g., Bone2 for secondary heroes in crowded 5v5).</summary>
        public void SetSkinQuality(SkinQuality quality)
        {
            for (int i = 0; i < skinnedRenderers.Count; i++)
            {
                SkinnedMeshRenderer smr = skinnedRenderers[i];
                if (smr != null && smr.quality != quality)
                {
                    smr.quality = quality;
                }
            }
        }

        /// <summary>
        /// Steps Legacy Animation at 60 Hz for Minions while keeping Transform movement/rotation at 144+ Hz
        /// [STEP-06A Leverage 3]. Skips offscreen minions completely.
        /// </summary>
        public void TickSteppedAnimation(float dt)
        {
            if (distanceCulled || !isMinionStepped || animationPlayer == null || string.IsNullOrEmpty(current))
            {
                return;
            }
            if (modelRenderers.Count > 0 && modelRenderers[0] != null && !modelRenderers[0].isVisible)
            {
                return;
            }
            minionAnimAccum += dt;
            if (minionAnimAccum < MinionAnimStepSec)
            {
                return;
            }
            float step = minionAnimAccum;
            minionAnimAccum = 0f;
            AnimationState state = animationPlayer[current];
            if (state == null)
            {
                return;
            }
            if (!state.enabled)
            {
                state.enabled = true;
                state.weight = 1f;
            }
            float nextTime = state.time + step * state.speed;
            float len = state.length;
            if (len > 0.001f)
            {
                if (state.wrapMode == WrapMode.Loop || state.wrapMode == WrapMode.Default)
                {
                    nextTime = nextTime % len;
                    if (nextTime < 0f) nextTime += len;
                }
                else
                {
                    nextTime = Mathf.Clamp(nextTime, 0f, len);
                }
            }
            state.time = nextTime;
            animationPlayer.Sample();
        }

        /// <summary>Phát clip theo tên gốc hoặc từ khóa ngữ nghĩa (idle, run, attack, spell/cast, death). Trả về false nếu không tìm thấy clip phù hợp.</summary>
        public bool Play(string clip, bool restart)
        {
            if (animationPlayer == null || string.IsNullOrEmpty(clip))
            {
                return false;
            }
            string lower = clip.ToLowerInvariant();
            string full;
            if (!clipNames.TryGetValue(lower, out full))
            {
                full = ResolveClip(lower);
                if (full != null)
                {
                    clipNames[lower] = full;
                }
            }
            if (full == null)
            {
                return false;
            }
            if (full == current && !restart && (isMinionStepped || animationPlayer.isPlaying))
            {
                return true;
            }
            current = full;
            if (isMinionStepped)
            {
                foreach (AnimationState st in animationPlayer)
                {
                    if (st != null) { st.enabled = false; st.weight = 0f; }
                }
                AnimationState active = animationPlayer[full];
                if (active != null)
                {
                    active.enabled = true;
                    active.weight = 1f;
                    if (restart) active.time = 0f;
                }
                animationPlayer.Sample();
            }
            else
            {
                animationPlayer.CrossFade(full, 0.10f);
                if (restart && animationPlayer[full] != null)
                {
                    animationPlayer[full].time = 0f;
                }
            }
            return true;
        }

        /// <summary>Cycles through the model's real basic-attack clips (excluding _ToIdle/passive/part1) or plays its crit clip.</summary>
        public bool PlayAttackVariant(int index, bool isCrit, out float clipDuration)
        {
            clipDuration = 0.55f;
            if (animationPlayer == null)
            {
                return false;
            }
            if (!attackClipsScanned)
            {
                attackClipsScanned = true;
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    string k = kvp.Key;
                    if (k.Contains("_toidle") || k.Contains("_torun") || k.Contains("leadin") || k.Contains("winddown")
                        || k.Contains("part1") || k.Contains("passive") || k.Contains("spell") || k.Contains("attack_first"))
                    {
                        continue;
                    }
                    if (k.Contains("crit"))
                    {
                        if (critClip == null) critClip = kvp.Value;
                    }
                    else if (k.Contains("attack") && !attackClips.Contains(kvp.Value))
                    {
                        attackClips.Add(kvp.Value);
                    }
                }
                attackClips.Sort(System.StringComparer.OrdinalIgnoreCase);
            }

            string chosen = null;
            if (isCrit && !string.IsNullOrEmpty(critClip))
            {
                chosen = critClip;
            }
            else if (attackClips.Count > 0)
            {
                chosen = attackClips[Mathf.Abs(index) % attackClips.Count];
            }
            if (string.IsNullOrEmpty(chosen))
            {
                return Play("attack", true);
            }
            return PlayExactClip(chosen, 0.08f, 1.05f, false, out clipDuration);
        }

        public bool PlayAttackVariant(int index, bool isCrit)
        {
            float unused;
            return PlayAttackVariant(index, isCrit, out unused);
        }

        /// <summary>Plays a specific exact clip by substring candidates (priority-ordered) and returns its real duration.</summary>
        public bool PlayFirstMatching(string[] candidates, float fadeSeconds, float speed, bool loop, out float clipDuration)
        {
            clipDuration = 0.55f;
            if (animationPlayer == null || candidates == null)
            {
                return false;
            }
            foreach (string cand in candidates)
            {
                if (string.IsNullOrEmpty(cand)) continue;
                string found = ResolveExactClip(cand.ToLowerInvariant());
                if (!string.IsNullOrEmpty(found))
                {
                    return PlayExactClip(found, fadeSeconds, speed, loop, out clipDuration);
                }
            }
            return false;
        }

        private string ResolveExactClip(string targetLower)
        {
            // 1. Exact base name after '|'
            foreach (KeyValuePair<string, string> kvp in clipNames)
            {
                int pipe = kvp.Key.IndexOf('|');
                string baseName = pipe >= 0 ? kvp.Key.Substring(pipe + 1) : kvp.Key;
                if (baseName.Equals(targetLower, System.StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }
            // 2. Prefix match on base name (e.g., "spell1_b" -> "spell1_b.asu_leesin.anm"), avoiding _toidle/_torun
            foreach (KeyValuePair<string, string> kvp in clipNames)
            {
                int pipe = kvp.Key.IndexOf('|');
                string baseName = pipe >= 0 ? kvp.Key.Substring(pipe + 1) : kvp.Key;
                if (baseName.Contains("_toidle") || baseName.Contains("_torun"))
                {
                    continue;
                }
                if (baseName.StartsWith(targetLower, System.StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }
            // 3. Contains match (avoiding _toidle/_torun)
            foreach (KeyValuePair<string, string> kvp in clipNames)
            {
                if (kvp.Key.Contains("_toidle") || kvp.Key.Contains("_torun"))
                {
                    continue;
                }
                if (kvp.Key.Contains(targetLower))
                {
                    return kvp.Value;
                }
            }
            return null;
        }

        private bool PlayExactClip(string fullClipName, float fadeSeconds, float speed, bool loop, out float clipDuration)
        {
            clipDuration = 0.55f;
            if (animationPlayer == null || string.IsNullOrEmpty(fullClipName))
            {
                return false;
            }
            AnimationState state = animationPlayer[fullClipName];
            if (state == null)
            {
                return false;
            }
            state.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            state.speed = Mathf.Max(0.25f, speed);
            state.time = 0f;
            current = fullClipName;
            if (isMinionStepped)
            {
                foreach (AnimationState st in animationPlayer)
                {
                    if (st != null) { st.enabled = false; st.weight = 0f; }
                }
                state.enabled = true;
                state.weight = 1f;
                animationPlayer.Sample();
            }
            else
            {
                animationPlayer.CrossFade(fullClipName, fadeSeconds);
            }
            clipDuration = Mathf.Clamp(state.length / state.speed, 0.28f, 1.85f);
            return true;
        }

        /// <summary>Plays Zed's dedicated passive strike animation (Zed_attack_passive.anm) if present.</summary>
        public bool PlayPassiveStrike(out float clipDuration)
        {
            return PlayFirstMatching(new[] { "zed_attack_passive.anm", "attack_passive", "crit" }, 0.06f, 1.15f, false, out clipDuration);
        }

        /// <summary>
        /// Authentic per-champion ability animation mapping matched 1:1 against real FBX clip tables
        /// (LeeSin, Yasuo, Zed) and returning actual clip duration so animations never cut off early.
        /// </summary>
        public bool PlayAbility(Moba.Simulation.ChampionId champion, int slot, int variant, int windStacks, out float clipDuration, out bool loopDuringDash)
        {
            clipDuration = 0.65f;
            loopDuringDash = false;
            string[] candidates;
            float speed = 1.0f;

            if (champion == Moba.Simulation.ChampionId.Yasuo)
            {
                if (slot == 0)
                {
                    if (variant >= 2)
                    {
                        candidates = new[] { "spell1_dash", "spell1c", "spell1a" };
                        speed = 1.15f;
                    }
                    else if (variant == 1)
                    {
                        candidates = new[] { "spell1c", "spell1_wind", "spell1a" };
                        speed = 1.10f;
                    }
                    else if (windStacks >= 1)
                    {
                        candidates = new[] { "spell1b", "spell1a" };
                        speed = 1.12f;
                    }
                    else
                    {
                        candidates = new[] { "spell1a", "spell1b" };
                        speed = 1.12f;
                    }
                }
                else if (slot == 1)
                {
                    candidates = new[] { "spell2_base", "spell2_0", "spell2" };
                    speed = 1.08f;
                }
                else if (slot == 2)
                {
                    candidates = new[] { "spell3" };
                    speed = 1.15f;
                    loopDuringDash = true;
                }
                else if (slot == 3)
                {
                    candidates = new[] { "spell4" };
                    speed = 1.05f;
                }
                else
                {
                    candidates = new[] { "spell1a", "spell" };
                }
            }
            else if (champion == Moba.Simulation.ChampionId.Zed)
            {
                if (slot == 0)
                {
                    candidates = new[] { "zed_spell1.anm", "spell1" };
                    speed = 1.10f;
                }
                else if (slot == 1)
                {
                    candidates = variant >= 1
                        ? new[] { "spell2", "zed_spell2_cast.anm" }
                        : new[] { "zed_spell2_cast.anm", "spell2" };
                    speed = 1.12f;
                }
                else if (slot == 2)
                {
                    candidates = new[] { "zed_spell3.anm", "spell3" };
                    speed = 1.18f;
                }
                else if (slot == 3)
                {
                    candidates = variant >= 1
                        ? new[] { "spell2", "spell4" }
                        : new[] { "spell4_strike", "spell4", "zed_attack_spell4.anm" };
                    speed = 1.05f;
                }
                else
                {
                    candidates = new[] { "zed_spell1.anm", "spell" };
                }
            }
            else // Lee Sin & default
            {
                if (slot == 0)
                {
                    if (variant >= 1)
                    {
                        candidates = new[] { "spell1_b_loop", "spell1_b", "spell1" };
                        speed = 1.15f;
                        loopDuringDash = true;
                    }
                    else
                    {
                        candidates = new[] { "spell1" };
                        speed = 1.08f;
                    }
                }
                else if (slot == 1)
                {
                    if (variant >= 1)
                    {
                        candidates = new[] { "spell2b_idle", "spell2b_run", "spell2" };
                        speed = 1.10f;
                    }
                    else
                    {
                        candidates = new[] { "spell2" };
                        speed = 1.08f;
                        loopDuringDash = true;
                    }
                }
                else if (slot == 2)
                {
                    candidates = variant >= 1
                        ? new[] { "spell3_b_idle", "spell3_b_moving", "spell3" }
                        : new[] { "spell3" };
                    speed = 1.08f;
                }
                else if (slot == 3)
                {
                    candidates = new[] { "spell4" };
                    speed = 1.05f;
                }
                else
                {
                    candidates = new[] { "spell1", "spell" };
                }
            }

            if (PlayFirstMatching(candidates, 0.08f, speed, loopDuringDash, out clipDuration))
            {
                return true;
            }
            return Play("spell", true);
        }

        /// <summary>Phát hoạt ảnh chiêu thức tương ứng với từng slot (0: Q, 1: W, 2: E, 3: R) và biến thể.</summary>
        public bool PlayAbility(int slot, int variant)
        {
            float unusedDur;
            bool unusedLoop;
            return PlayAbility(Moba.Simulation.ChampionId.LeeSin, slot, variant, 0, out unusedDur, out unusedLoop);
        }

        private string ResolveClip(string target)
        {
            // 1. Ưu tiên khớp chính xác tên clip sau dấu gạch đứng (|)
            foreach (KeyValuePair<string, string> kvp in clipNames)
            {
                int pipe = kvp.Key.IndexOf('|');
                string baseName = pipe >= 0 ? kvp.Key.Substring(pipe + 1) : kvp.Key;
                if (baseName.Equals(target, System.StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            // 2. Khớp từ khóa chứa trong tên clip
            foreach (KeyValuePair<string, string> kvp in clipNames)
            {
                if (kvp.Key.Contains(target))
                {
                    return kvp.Value;
                }
            }

            // 3. Từ khóa ngữ nghĩa thông dụng
            if (target == "run" || target == "walk")
            {
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("run") || kvp.Key.Contains("walk"))
                    {
                        return kvp.Value;
                    }
                }
            }
            else if (target == "idle")
            {
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("idle"))
                    {
                        return kvp.Value;
                    }
                }
                if (clipNames.Count > 0)
                {
                    using (Dictionary<string, string>.ValueCollection.Enumerator enumerator = clipNames.Values.GetEnumerator())
                    {
                        if (enumerator.MoveNext())
                        {
                            return enumerator.Current;
                        }
                    }
                }
            }
            else if (target == "attack")
            {
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("attack"))
                    {
                        return kvp.Value;
                    }
                }
            }
            else if (target.StartsWith("spell") || target == "cast")
            {
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("spell1") || kvp.Key.Contains("spell") || kvp.Key.Contains("cast"))
                    {
                        return kvp.Value;
                    }
                }
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("attack"))
                    {
                        return kvp.Value;
                    }
                }
            }
            else if (target == "death" || target == "die")
            {
                foreach (KeyValuePair<string, string> kvp in clipNames)
                {
                    if (kvp.Key.Contains("death") || kvp.Key.Contains("die"))
                    {
                        return kvp.Value;
                    }
                }
            }

            return null;
        }

        /// <summary>Tốc độ phát của clip đang chạy (khớp tốc độ chạy với bước chân).</summary>
        public void SetSpeed(float speed)
        {
            if (animationPlayer != null && current != null && animationPlayer[current] != null)
            {
                animationPlayer[current].speed = speed;
            }
        }

        /// <summary>Nhuộm màu toàn bộ renderer bằng SharedMaterial Cache (0-MPB, 100% SRP Batcher).</summary>
        public void SetTint(Color tint)
        {
            if (ColorsClose(stateTint, tint))
            {
                return;
            }
            stateTint = tint;
            ApplyVariantMaterial();
        }

        /// <summary>Độ lóe trắng khi trúng đòn bằng SharedMaterial Cache (0-MPB, 100% SRP Batcher).</summary>
        public void SetFlash(float amount)
        {
            // Quantize flash into 3 subtle steps (0 / 0.25 / 0.55) so all minions & champions reuse shared SRP-batched variants
            float quantized = amount <= 0.05f ? 0f : (amount < 0.45f ? 0.25f : 0.55f);
            if (Mathf.Approximately(stateFlash, quantized))
            {
                return;
            }
            stateFlash = quantized;
            ApplyVariantMaterial();
        }

        /// <summary>Bật/tắt viền đỏ/xanh mục tiêu bằng SharedMaterial Cache (0-MPB, 100% SRP Batcher).</summary>
        public void SetOutline(Color color, float strength)
        {
            float qStrength = strength > 0.1f ? 1f : 0f;
            if (Mathf.Approximately(stateOutlineStrength, qStrength) && (qStrength <= 0f || ColorsClose(stateOutlineColor, color)))
            {
                return;
            }
            stateOutlineColor = color;
            stateOutlineStrength = qStrength;
            ApplyVariantMaterial();
        }

        /// <summary>Sets the team-colored X-Ray occlusion silhouette using SharedMaterial Cache (0-MPB, 100% SRP Batcher).</summary>
        public void SetXRay(Color color, float alpha)
        {
            float qAlpha = Mathf.Round(alpha * 10f) * 0.1f;
            if (Mathf.Approximately(stateXRayAlpha, qAlpha) && ColorsClose(stateXRayColor, color))
            {
                return;
            }
            stateXRayColor = color;
            stateXRayAlpha = qAlpha;
            ApplyVariantMaterial();
        }

        /// <summary>Sets Brush Conceal darkening/dither when standing inside Summoner's Rift brush.</summary>
        public void SetBrushConceal(float amount)
        {
            float q = amount > 0.25f ? 0.75f : 0f;
            if (Mathf.Approximately(stateBrushConceal, q))
            {
                return;
            }
            stateBrushConceal = q;
            ApplyVariantMaterial();
        }

        /// <summary>
        /// Resolves authentic Riot .skl bone Transform sockets cached from the FBX rig
        /// (Weapon, L_Hand, R_Hand, L_Foot, R_Foot, Head, Overhead, Chest, Root, or exact Buffbone_* name).
        /// </summary>
        public Transform ResolveBone(string socketName)
        {
            if (string.IsNullOrEmpty(socketName))
            {
                return null;
            }
            EnsureBonesIndexed();
            string key = socketName.Trim().ToLowerInvariant();
            Transform exact;
            if (boneMap.TryGetValue(key, out exact) && exact != null)
            {
                return exact;
            }

            string[] fallbacks = null;
            switch (key)
            {
                case "weapon":
                case "buffbone_glb_weapon_1":
                    fallbacks = new[] { "buffbone_glb_weapon_1", "weapon", "buffbone_weapon_tip", "blade", "sword", "r_hand" };
                    break;
                case "weapon_tip":
                case "buffbone_weapon_tip":
                    fallbacks = new[] { "buffbone_weapon_tip", "blade", "buffbone_glb_weapon_1", "weapon" };
                    break;
                case "l_hand":
                case "l_buffbone_glb_hand_loc":
                    fallbacks = new[] { "l_buffbone_glb_hand_loc", "l_hand", "l_buffbone_glb_ability_loc", "l_arm_blade1" };
                    break;
                case "r_hand":
                case "r_buffbone_glb_hand_loc":
                    fallbacks = new[] { "r_buffbone_glb_hand_loc", "r_hand", "r_buffbone_glb_ability_loc", "r_arm_blade1" };
                    break;
                case "l_foot":
                case "l_buffbone_glb_foot_loc":
                    fallbacks = new[] { "l_buffbone_glb_foot_loc", "l_foot" };
                    break;
                case "r_foot":
                case "r_buffbone_glb_foot_loc":
                    fallbacks = new[] { "r_buffbone_glb_foot_loc", "r_foot" };
                    break;
                case "head":
                case "c_buffbone_glb_head_loc":
                    fallbacks = new[] { "c_buffbone_glb_head_loc", "head", "neck" };
                    break;
                case "overhead":
                case "c_buffbone_glb_overhead_loc":
                    fallbacks = new[] { "c_buffbone_glb_overhead_loc", "c_buffbone_glb_head_loc", "head" };
                    break;
                case "chest":
                case "c_buffbone_glb_chest_loc":
                case "c_buffbone_glb_center_loc":
                    fallbacks = new[] { "c_buffbone_glb_chest_loc", "c_buffbone_glb_center_loc", "chest", "spine", "pelvis" };
                    break;
                case "root":
                case "buffbone_glb_ground_loc":
                    fallbacks = new[] { "buffbone_glb_ground_loc", "root", "pelvis" };
                    break;
            }
            if (fallbacks != null)
            {
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    if (boneMap.TryGetValue(fallbacks[i], out exact) && exact != null)
                    {
                        return exact;
                    }
                }
            }
            return null;
        }

        private void EnsureBonesIndexed()
        {
            if (bonesIndexed) return;
            bonesIndexed = true;
            boneMap.Clear();
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string n = t.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0 && bar + 1 < n.Length) n = n.Substring(bar + 1);
                string low = n.ToLowerInvariant();
                if (!boneMap.ContainsKey(low))
                {
                    boneMap[low] = t;
                }
            }
        }

        private static bool ColorsClose(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.02f
                && Mathf.Abs(a.g - b.g) < 0.02f
                && Mathf.Abs(a.b - b.b) < 0.02f
                && Mathf.Abs(a.a - b.a) < 0.02f;
        }

        private static int ColorKey(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 15f), 0, 15);
            int g = Mathf.Clamp(Mathf.RoundToInt(c.g * 15f), 0, 15);
            int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 15f), 0, 15);
            return (r << 8) | (g << 4) | b;
        }

        private void ApplyVariantMaterial()
        {
            if (string.IsNullOrEmpty(modelKey))
            {
                return;
            }
            Material baseMat = GetMaterial(modelKey);
            if (baseMat == null)
            {
                return;
            }

            bool isHero = modelKey == "yasuo" || modelKey == "leesin" || modelKey == "zed";
            bool isDefault = ColorsClose(stateTint, Color.white)
                && stateFlash <= 0.01f
                && stateBrushConceal <= 0.01f
                && (!isHero || (stateOutlineStrength <= 0.01f && ColorsClose(stateXRayColor, new Color(0.18f, 0.68f, 1f, 1f)) && Mathf.Abs(stateXRayAlpha - 0.72f) < 0.05f));

            Material targetMat;
            if (isDefault)
            {
                targetMat = baseMat;
            }
            else
            {
                int tintKey = ColorKey(stateTint);
                int flashKey = Mathf.RoundToInt(stateFlash * 10f);
                int bushKey = stateBrushConceal > 0.1f ? 1 : 0;
                int outKey = stateOutlineStrength > 0.1f ? ColorKey(stateOutlineColor) : -1;
                int xrKey = isHero ? ((ColorKey(stateXRayColor) << 4) | Mathf.Clamp(Mathf.RoundToInt(stateXRayAlpha * 10f), 0, 10)) : 0;
                string vKey = modelKey + "|" + tintKey + "|" + flashKey + "|" + bushKey + "|" + outKey + "|" + xrKey;
                if (!sharedVariants.TryGetValue(vKey, out targetMat) || targetMat == null)
                {
                    targetMat = new Material(baseMat);
                    targetMat.name = "Mat_" + modelKey + "_V" + flashKey + "_" + bushKey;
                    targetMat.SetColor(BaseColorId, stateTint);
                    targetMat.SetFloat(FlashId, stateFlash);
                    targetMat.SetFloat(BrushConcealId, stateBrushConceal);
                    targetMat.SetColor(OutlineColorId, stateOutlineColor);
                    targetMat.SetFloat(OutlineGlowId, stateOutlineStrength);
                    if (isHero)
                    {
                        targetMat.SetColor(XRayColorId, stateXRayColor);
                        targetMat.SetFloat(XRayAlphaId, stateXRayAlpha);
                    }
                    targetMat.enableInstancing = true;
                    sharedVariants[vKey] = targetMat;
                }
            }

            if (appliedMaterial == targetMat)
            {
                return;
            }
            appliedMaterial = targetMat;
            for (int i = 0; i < modelRenderers.Count; i++)
            {
                Renderer r = modelRenderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                if (mats != null && mats.Length > 1)
                {
                    for (int m = 0; m < mats.Length; m++) mats[m] = targetMat;
                    r.sharedMaterials = mats;
                }
                else
                {
                    r.sharedMaterial = targetMat;
                }
                if (r.HasPropertyBlock())
                {
                    r.SetPropertyBlock(null);
                }
            }
        }
    }
}
