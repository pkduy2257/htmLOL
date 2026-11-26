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
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineGlowId = Shader.PropertyToID("_OutlineGlow");
        private static readonly int XRayColorId = Shader.PropertyToID("_XRayColor");
        private static readonly int XRayAlphaId = Shader.PropertyToID("_XRayAlpha");
        private static MaterialPropertyBlock sharedBlock;

        private static MaterialPropertyBlock SharedBlock
        {
            get
            {
                if (sharedBlock == null)
                {
                    sharedBlock = new MaterialPropertyBlock();
                }
                return sharedBlock;
            }
        }

        private Animation animationPlayer;
        private readonly Dictionary<string, string> clipNames = new Dictionary<string, string>();
        private readonly List<string> attackClips = new List<string>();
        private string critClip;
        private bool attackClipsScanned;
        private readonly List<Renderer> modelRenderers = new List<Renderer>();
        private string current;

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
                tex.anisoLevel = 4;
                tex.mipMapBias = -0.10f;
            }
            if (tex == null)
            {
                TextAsset asset = Resources.Load<TextAsset>("ModelTextures/" + name);
                if (asset != null && asset.bytes != null && asset.bytes.Length > 0)
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    tex.name = name;
                    if (ImageConversion.LoadImage(tex, asset.bytes, false))
                    {
                        tex.filterMode = FilterMode.Trilinear;
                        tex.anisoLevel = 4;
                        tex.mipMapBias = -0.10f;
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
            // Tailor micro-relief detail, specular sheen, shadow depth, inverted-hull Inking & League character shading by unit class
            bool isStructure = name.Contains("turret") || name.Contains("inhibitor") || name.Contains("nexus") || name.Contains("rubble");
            bool isMinion = name.StartsWith("minion") || name.StartsWith("super");
            bool isDummy = name.Contains("dummy");
            // WAVE 1C: Use 1-Pass Moba/ToonEnv for Structures, Minions & Dummies to eliminate 2 redundant passes per draw call.
            // Keep 3-Pass Moba/Toon (InkingOutline + XRaySilhouette) strictly for Champions.
            Material baseTemplate = (isStructure || isMinion || isDummy) ? ToonMaterials.ToonEnv : ToonMaterials.Toon;
            mat = new Material(baseTemplate);
            mat.name = "Mat_" + name;
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (isStructure)
            {
                // Bright Petricite marble + gilded gold filigree + luminous Order/Chaos crystal
                mat.SetColor("_ShadeColor", new Color(0.42f, 0.48f, 0.58f, 1f));
                mat.SetFloat("_ShadowDepth", 0.54f);
                mat.SetFloat("_DetailBump", 0.56f);
                mat.SetFloat("_CavityStrength", 0.28f);
                mat.SetFloat("_SpecularStrength", 0.44f);
                mat.SetFloat("_RimStrength", 0.22f);
                mat.SetFloat("_IsCharacter", 0f);
            }
            else if (isMinion || isDummy)
            {
                // Minions & Training Dummy: 1-Pass League Forward character lighting (zero extra Inking/XRay passes)
                mat.SetColor("_ShadeColor", new Color(0.38f, 0.44f, 0.56f, 1f));
                mat.SetFloat("_ShadowDepth", 0.34f);
                mat.SetFloat("_DetailBump", 0.38f);
                mat.SetFloat("_CavityStrength", 0.22f);
                mat.SetFloat("_SpecularStrength", 0.28f);
                mat.SetFloat("_RimStrength", 0.32f);
                mat.SetFloat("_IsCharacter", 1f);
            }
            else
            {
                // Champions: League Character Shader + Stencil Ref 2 so X-Ray ONLY draws when occluded by turrets/walls (zero self-occlusion!)
                mat.SetColor("_ShadeColor", new Color(0.36f, 0.42f, 0.56f, 1f));
                mat.SetFloat("_ShadowDepth", 0.26f);
                mat.SetFloat("_DetailBump", 0.42f);
                mat.SetFloat("_CavityStrength", 0.24f);
                mat.SetFloat("_SpecularStrength", 0.36f);
                mat.SetFloat("_RimStrength", 0.44f);
                mat.SetFloat("_IsCharacter", 1f);
                mat.SetFloat("_InkWidth", 0.020f);
                mat.SetFloat("_XRayAlpha", 0.72f);
                mat.SetFloat("_StencilRef", 2f);
            }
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
            // WAVE 1C: Cull offscreen minion skinning animations automatically to save WebGL CPU time.
            if (isMinionModel && model.animationPlayer != null)
            {
                model.animationPlayer.cullingType = AnimationCullingType.BasedOnRenderers;
            }
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (renderer.gameObject.name.StartsWith("Icosphere"))
                {
                    renderer.enabled = false;
                    continue;
                }
                bool castShadow = hybridShadows ? isHeroModel : !isMinionModel;
                renderer.shadowCastingMode = castShadow
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (modelMaterial != null)
                {
                    Material[] mats = renderer.sharedMaterials;
                    if (mats != null && mats.Length > 0)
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
                }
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
            return model;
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
            if (full == current && !restart && animationPlayer.isPlaying)
            {
                return true;
            }
            current = full;
            animationPlayer.CrossFade(full, 0.10f);
            if (restart && animationPlayer[full] != null)
            {
                animationPlayer[full].time = 0f;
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
            animationPlayer.CrossFade(fullClipName, fadeSeconds);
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

        /// <summary>Nhuộm màu toàn bộ renderer (dùng cho phân thân bóng tối hoặc hiệu ứng trạng thái).</summary>
        public void SetTint(Color tint)
        {
            MaterialPropertyBlock block = SharedBlock;
            foreach (Renderer renderer in modelRenderers)
            {
                if (renderer != null)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, tint);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Độ lóe trắng khi trúng đòn.</summary>
        public void SetFlash(float amount)
        {
            MaterialPropertyBlock block = SharedBlock;
            foreach (Renderer renderer in modelRenderers)
            {
                if (renderer != null)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.SetFloat(FlashId, amount);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Bật/tắt viền đỏ/xanh mục tiêu chuẩn LMHT quanh mô hình 3D khi rê chuột hoặc khóa đánh.</summary>
        public void SetOutline(Color color, float strength)
        {
            MaterialPropertyBlock block = SharedBlock;
            foreach (Renderer renderer in modelRenderers)
            {
                if (renderer != null)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.SetColor(OutlineColorId, color);
                    block.SetFloat(OutlineGlowId, strength);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Sets the team-colored X-Ray occlusion silhouette seen when a champion stands behind turrets or tall terrain.</summary>
        public void SetXRay(Color color, float alpha)
        {
            MaterialPropertyBlock block = SharedBlock;
            foreach (Renderer renderer in modelRenderers)
            {
                if (renderer != null)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.SetColor(XRayColorId, color);
                    block.SetFloat(XRayAlphaId, alpha);
                    renderer.SetPropertyBlock(block);
                }
            }
        }
    }
}
