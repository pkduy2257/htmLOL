using System.Collections.Generic;
using Moba.Simulation;
using UnityEngine;

namespace Moba.Client.Match
{
    /// <summary>
    /// Hình của một đơn vị trên sân: tướng là sprite pixel art có hoạt ảnh (<see cref="ChampionRig"/>),
    /// lính, trụ và mắt là sprite của <see cref="PixelSprites"/>. Vòng dưới chân mang màu phe và đổi màu theo
    /// trạng thái; chết thì ẩn thân, trúng đòn thì lóe trắng.
    /// </summary>
    public sealed class UnitView : MonoBehaviour
    {
        private const float RingEmission = 0.8f;

        /// <summary>Tốc độ hiển thị (mét mỗi giây) trên mức này thì coi là đang lướt và để lại ảnh dư.</summary>
        private const float GhostSpeed = 8f;
        private const float GhostInterval = 0.045f;

        private Transform body;
        private PixelBody pixel;
        private LolModel model;
        private Renderer ringRenderer;
        private Color ringColor;
        private readonly List<Renderer> bodyRenderers = new List<Renderer>();

        private const float LungeDuration = 0.28f;

        private GameObject shadow;
        private GameObject contactShadow;
        private ContactShadowBatcher.ShadowEntry batchedShadow;
        private Vector3 shadowBaseScale = Vector3.one;
        private Vector3 contactShadowBaseScale = Vector3.one;
        private float ghostTimer;
        private Vector3 lastPosition;
        private bool hasLastPosition;
        private float airLift;
        private float walkPhase;
        private float lungeTimer;
        private float attackTimer;
        private float attackLockTimer;
        private float castTimer;
        private float castLockTimer;
        private bool castLoopWhileDashing;
        private float hiddenAppearTimer;
        private float selfSuspendTimer;
        private float selfSuspendDuration;
        private float selfSuspendPeak;
        private bool distanceCulled;

        /// <summary>Tờ khung 3D nhiều hướng của lính (null nếu dùng tranh pixel cũ), pha đứng yên và quãng đường cho một chu kỳ đi.</summary>
        private DirectionalSheet minionSheet;
        private float minionIdlePhase;
        private const float MinionIdleFps = 3f;
        private const float MinionStrideMeters = 2.2f;

        /// <summary>Thời gian thân lóe trắng rồi tan khi hiện ra sau Tốc Biến, chia thành các bậc rời rạc cho đúng nhịp pixel art.</summary>
        private const float MaterializeSeconds = 0.24f;
        private static readonly float[] MaterializeSteps = new float[] { 1f, 0.7f, 0.4f, 0.15f };
        private float materializeRemaining;

        /// <summary>Bề rộng sprite lửa bám thân (điểm ảnh) và hiệu ứng lửa đang cháy trên đơn vị này (null nếu không cháy).</summary>
        private const int BurnWidthPixels = 28;
        private GameObject burnFx;

        /// <summary>Dấu và vòng của Dấu Ấn Tử Thần đang hiện trên đơn vị này, và các cột gió của Tường Gió (nếu đơn vị là tường).</summary>
        private GameObject markFx;
        private GameObject markShurikenFx;
        private GameObject markRingFx;
        private GameObject shadowRingFx;
        private GameObject shadowBodyWispFx;
        private bool markExecuteActive;
        private float demoMarkUntil;
        private List<GameObject> wallFx;
        private static Material sharedUiLineMat;

        private static Material GetSharedLineMaterial()
        {
            if (sharedUiLineMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null) sharedUiLineMat = new Material(sh);
            }
            return sharedUiLineMat;
        }

        // Yasuo E (Sweeping Blade) per-target cooldown countdown arc under feet
        private LineRenderer yasuoSweepArc;
        private float yasuoSweepRemaining;
        private float yasuoSweepDuration;
        private float unitRadiusMeters = 0.65f;

        // Practice Tool Turret Range Ring (soft 775u terrain-hugging thin radial feather rim — 100% transparent interior)
        private GameObject turretRangeRoot;
        private Material turretRangeFillMat;
        private LineRenderer turretRangeRing;
        private Light crystalLight;
        private float crystalBaseIntensity;
        private float turretDamageSmokeTimer;
        private int turretDamageStage;

        // Spacebar Self-Center Highlight: translucent vertical golden beacon + downward arrow above champion
        private GameObject spaceHighlightRoot;
        private Transform spaceArrowTransform;
        private bool spaceHighlightActive;

        // Yasuo Q3 (Gathering Storm) swirling wind aura around champion when 2 WindStacks are ready
        private GameObject yasuoQ3AuraRoot;
        private bool yasuoQ3AuraActive;

        // Turret target-lock red laser beam from turret crystal apex to locked target
        private LineRenderer turretLaser;
        private Transform turretLaserTarget;
        private float turretLaserUntil;

        public int UnitId { get; private set; }

        public UnitKind Kind { get; private set; }

        /// <summary>Tướng của đơn vị (tướng thật hoặc phân thân của Zed); None với lính, trụ, mắt, tường.</summary>
        public ChampionId Champion { get; private set; }

        public MinionType MinionType { get; private set; }

        /// <summary>Phe của đơn vị, để tô màu hiệu ứng.</summary>
        public Team Side { get; private set; }

        /// <summary>True while this unit currently holds an active energy/ability shield (StatusFlags bit 4).</summary>
        public bool HasShield { get; private set; }

        public float HeadHeight { get; private set; }

        /// <summary>Live visual container scale on Y axis reported to the F3 telemetry overlay.</summary>
        public float VisualScaleY
        {
            get
            {
                if (model != null) return model.transform.lossyScale.y;
                return body != null ? body.lossyScale.y : 1f;
            }
        }

        /// <summary>Hình người của tướng (null với lính, trụ, mắt).</summary>
        public ChampionRig Rig { get; private set; }

        /// <summary>Đơn vị đánh xa (trụ, lính phép, xe pháo): đòn đánh có viên đạn bay.</summary>
        public bool IsRanged
        {
            get
            {
                if (Kind == UnitKind.Tower)
                {
                    return true;
                }
                return Kind == UnitKind.Minion && (MinionType == MinionType.Caster || MinionType == MinionType.Cannon);
            }
        }

        /// <summary>Điểm bắn đạn: pha lê đỉnh trụ, hoặc ngang ngực với đơn vị khác.</summary>
        public Vector3 ShotOrigin
        {
            get
            {
                if (Kind == UnitKind.Tower)
                {
                    if (model != null)
                    {
                        return transform.position + new Vector3(0f, HeadHeight * 0.85f, 0f);
                    }
                    // Đạn bay ra từ tâm tinh thể: tranh trụ khai báo điểm này (điểm ảnh sang phải và lên trên so với chân), đo theo trục
                    // "phải" và "lên" của camera để khớp sprite trên màn hình. Tranh không khai báo thì lấy 85% chiều cao ở chính giữa.
                    if (PixelSprites.TowerShotY > 0)
                    {
                        float shotRight = PixelSprites.TowerShotX / PixelView.PixelsPerMeter;
                        float shotUp = PixelSprites.TowerShotY / PixelView.PixelsPerMeter;
                        return transform.position + PixelView.Right * shotRight + PixelView.Up * shotUp;
                    }
                    return transform.position + PixelView.Up * (HeadHeight * 0.85f);
                }
                return transform.position + new Vector3(0f, HeadHeight * 0.6f, 0f);
            }
        }

        private void Update()
        {
            float speed = 0f;
            if (hasLastPosition && Time.deltaTime > 0f)
            {
                speed = Vector3.Distance(transform.position, lastPosition) / Time.deltaTime;
            }
            lastPosition = transform.position;
            hasLastPosition = true;

            if (distanceCulled)
            {
                return;
            }

            // Lướt nhanh (Q lần hai, W, bị đá bay) để lại ảnh dư tối màu, như bóng tối lệch pha trong hiệu ứng pixel art mẫu.
            if (speed > GhostSpeed)
            {
                // Disable frame-0 preview facing while dashing so server dash orientation always takes precedence
                localPreviewFacingUntil = 0f;
                ghostTimer -= Time.deltaTime;
                if (ghostTimer <= 0f && EffectsLayer.Current != null && body.gameObject.activeSelf)
                {
                    ghostTimer = GhostInterval;
                    PixelBody visible = pixel;
                    if (Rig != null)
                    {
                        visible = Rig.Body;
                    }
                    if (visible != null)
                    {
                        Color tint = new Color(0.12f, 0.2f, 0.55f);
                        if (Side == Team.Red)
                        {
                            tint = new Color(0.5f, 0.12f, 0.22f);
                        }
                        EffectsLayer.Current.Afterimage(visible.CurrentFrame, transform.position + new Vector3(0f, airLift, 0f) - PixelView.Up * visible.PivotMeters, tint);
                    }
                }
            }
            else
            {
                ghostTimer = 0f;
            }

            if (materializeRemaining > 0f)
            {
                materializeRemaining -= Time.deltaTime;
                if (materializeRemaining <= 0f)
                {
                    SetFlash(0f);
                }
                else
                {
                    int step = Mathf.FloorToInt((1f - materializeRemaining / MaterializeSeconds) * MaterializeSteps.Length);
                    SetFlash(MaterializeSteps[Mathf.Clamp(step, 0, MaterializeSteps.Length - 1)]);
                }
            }

            if (hiddenAppearTimer > 0f)
            {
                hiddenAppearTimer -= Time.deltaTime;
                if (hiddenAppearTimer <= 0f && body != null)
                {
                    body.gameObject.SetActive(true);
                    Materialize();
                }
            }

            float extraLift = 0f;
            if (selfSuspendTimer > 0f)
            {
                selfSuspendTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(selfSuspendTimer / Mathf.Max(0.05f, selfSuspendDuration));
                // Smooth airborne arc for Yasuo R (rise quickly, hold in air during 3 slashes, land cleanly)
                float liftCurve = u < 0.14f ? (u / 0.14f) : (u > 0.84f ? (1f - (u - 0.84f) / 0.16f) : 1f);
                extraLift = Mathf.Clamp01(liftCurve) * selfSuspendPeak;
            }

            UpdateYasuoSweepArc();
            UpdateSpaceHighlight();
            UpdateYasuoQ3Aura();
            UpdateTurretLaser();
            if (crystalLight != null)
            {
                crystalLight.intensity = crystalBaseIntensity * (0.90f + 0.18f * Mathf.Sin(Time.time * 3.2f));
            }

            if (model != null)
            {
                AnimateModel(speed);
                model.TickSteppedAnimation(Time.deltaTime);
                float totalLift = airLift + extraLift;
                body.localPosition = new Vector3(0f, totalLift, 0f);
                // Authentic League fake-Z ground shadow anchoring: shadow remains flat on 2D ground and subtly shrinks with airborne lift
                if (batchedShadow != null)
                {
                    batchedShadow.AirLift = totalLift;
                }
                if (shadow != null)
                {
                    float liftScale = Mathf.Lerp(1f, 0.58f, Mathf.Clamp01(totalLift / 2.2f));
                    shadow.transform.localScale = shadowBaseScale * liftScale;
                }
                if (contactShadow != null)
                {
                    float contactScale = Mathf.Lerp(1f, 0.42f, Mathf.Clamp01(totalLift / 1.8f));
                    contactShadow.transform.localScale = contactShadowBaseScale * contactScale;
                }
                return;
            }

            if (Rig != null)
            {
                // Tướng quay mặt sang phải màn hình khi hướng nhìn có thành phần dương theo trục phải của camera.
                bool facingRight = Vector3.Dot(transform.forward, PixelView.Right) >= 0f;
                int direction = PixelView.DirectionIndex(transform.forward, 8);
                Rig.Animate(speed, Time.deltaTime, facingRight, direction);
                body.localPosition = new Vector3(0f, airLift, 0f);
                return;
            }

            AnimateBody(speed);
        }

        private void AnimateModel(float speed)
        {
            if (castTimer > 0f)
            {
                castTimer -= Time.deltaTime;
                castLockTimer = Mathf.Max(0f, castLockTimer - Time.deltaTime);
                // Keep dash animation playing as long as unit is dashing fast; allow smooth run-cancel after windup if walking normally.
                if (castLoopWhileDashing)
                {
                    if (speed > GhostSpeed * 0.75f)
                    {
                        castTimer = Mathf.Max(castTimer, 0.14f);
                        return;
                    }
                    if (castLockTimer <= 0f)
                    {
                        castTimer = 0f;
                        castLoopWhileDashing = false;
                    }
                    else
                    {
                        return;
                    }
                }
                else
                {
                    if (castLockTimer <= 0f && speed > 0.45f)
                    {
                        castTimer = 0f;
                    }
                    else
                    {
                        return;
                    }
                }
            }

            if (attackTimer > 0f)
            {
                attackTimer -= Time.deltaTime;
                attackLockTimer = Mathf.Max(0f, attackLockTimer - Time.deltaTime);
                if (attackLockTimer <= 0f && speed > 0.45f)
                {
                    attackTimer = 0f;
                }
                else
                {
                    return;
                }
            }

            if (speed > 0.3f)
            {
                model.Play("run", false);
                // Lock walk animation speed directly to CurrentMS / 345 (3.45 m/s) to eliminate foot sliding
                model.SetSpeed(Mathf.Clamp(speed / 3.45f, 0.55f, 2.4f));
            }
            else
            {
                model.Play("idle", false);
                model.SetSpeed(1f);
            }
        }

        /// <summary>Temporarily hides a newly-spawned Shadow while its dark orb flies from Zed's hand, then materializes cleanly.</summary>
        public void DelayAppear(float seconds)
        {
            if (body == null || seconds <= 0.01f)
            {
                return;
            }
            hiddenAppearTimer = seconds;
            body.gameObject.SetActive(false);
        }

        /// <summary>Lifts the champion smoothly into the air during aerial ultimates (e.g., Yasuo Last Breath).</summary>
        public void SuspendInAir(float seconds, float peakMeters)
        {
            selfSuspendDuration = Mathf.Max(0.2f, seconds);
            selfSuspendTimer = selfSuspendDuration;
            selfSuspendPeak = peakMeters;
        }

        /// <summary>Plays Zed's dedicated passive strike animation (Zed_attack_passive.anm).</summary>
        public void PlayPassiveStrike()
        {
            if (model != null)
            {
                float dur;
                model.PlayPassiveStrike(out dur);
                attackTimer = Mathf.Clamp(dur, 0.42f, 0.85f);
                attackLockTimer = 0.24f;
                castTimer = 0f;
            }
        }

        /// <summary>STEP-06D.2: Keeps authentic League Matte armor textures crisp after Flash (no full-body white washout).</summary>
        public void Materialize()
        {
            materializeRemaining = 0f;
            SetFlash(0f);
        }

        private void OnDestroy()
        {
            if (batchedShadow != null)
            {
                ContactShadowBatcher.Unregister(batchedShadow);
                batchedShadow = null;
            }
            StopBurning();
            StopMark();
            if (shadowRingFx != null && EffectsLayer.Current != null)
            {
                EffectsLayer.Current.Stop(shadowRingFx);
            }
            shadowRingFx = null;
            if (shadowBodyWispFx != null && EffectsLayer.Current != null)
            {
                EffectsLayer.Current.Stop(shadowBodyWispFx);
            }
            shadowBodyWispFx = null;
            if (wallFx != null && EffectsLayer.Current != null)
            {
                foreach (GameObject column in wallFx)
                {
                    EffectsLayer.Current.Stop(column);
                }
            }
            wallFx = null;
        }

        /// <summary>
        /// Hoạt ảnh của lính: nhún và lắc nhẹ khi đi, chồm tới khi đánh. Trụ và mắt đứng yên.
        /// </summary>
        private void AnimateBody(float speed)
        {
            // Lính: đổi khung đứng, đi (hai chân luân phiên) và đánh; trụ và mắt chỉ có một khung.
            if (Kind != UnitKind.Minion)
            {
                body.localPosition = new Vector3(0f, airLift, 0f);
                return;
            }

            if (minionSheet != null)
            {
                AnimateMinionSheet(speed);
                body.localPosition = new Vector3(0f, airLift, 0f);
                return;
            }

            int frame = PixelSprites.MinionIdle;
            if (lungeTimer > 0f)
            {
                lungeTimer -= Time.deltaTime;
                frame = PixelSprites.MinionAttack;
            }
            else if (speed > 0.3f)
            {
                walkPhase += Time.deltaTime * Mathf.Clamp(speed, 1f, 5f) * 1.4f;
                if (Mathf.FloorToInt(walkPhase) % 2 == 0)
                {
                    frame = PixelSprites.MinionWalkA;
                }
                else
                {
                    frame = PixelSprites.MinionWalkB;
                }
            }
            pixel.SetFrame(frame);
            body.localPosition = new Vector3(0f, airLift, 0f);
        }

        /// <summary>Lính có tờ khung 3D: hàng theo hướng nhìn, cột theo trạng thái (đánh theo thời gian chồm, đi theo quãng đường, đứng theo nhịp chậm).</summary>
        private void AnimateMinionSheet(float speed)
        {
            Texture2D[] row = minionSheet.Frames[Mathf.Clamp(PixelView.DirectionIndex(transform.forward, 8), 0, minionSheet.Directions - 1)];
            if (lungeTimer > 0f)
            {
                lungeTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(lungeTimer / LungeDuration);
                int attack = Mathf.Min(minionSheet.AttackCount - 1, Mathf.FloorToInt(progress * minionSheet.AttackCount));
                pixel.SetTexture(row[minionSheet.AttackStart + attack]);
                return;
            }
            if (speed > 0.3f)
            {
                walkPhase += Time.deltaTime * speed / MinionStrideMeters;
                walkPhase -= Mathf.Floor(walkPhase);
                int step = Mathf.Min(minionSheet.WalkCount - 1, Mathf.FloorToInt(walkPhase * minionSheet.WalkCount));
                pixel.SetTexture(row[minionSheet.WalkStart + step]);
                return;
            }
            minionIdlePhase += Time.deltaTime * MinionIdleFps;
            pixel.SetTexture(row[Mathf.FloorToInt(minionIdlePhase) % minionSheet.IdleCount]);
        }

        /// <summary>Gọi khi đơn vị bắt đầu một đòn đánh: lính chồm tới, xe pháo giật lùi, mô hình 3D xoay vòng thế đánh.</summary>
        public void PlayAttack()
        {
            PlayAttack(0, false);
        }

        /// <summary>Plays a specific basic-attack animation variant (attack1/attack2/attack3) or crit animation with authentic follow-through.</summary>
        public void PlayAttack(int variant, bool isCrit)
        {
            if (model != null)
            {
                float dur;
                model.PlayAttackVariant(variant, isCrit, out dur);
                attackTimer = Mathf.Clamp(dur, 0.45f, 0.95f);
                attackLockTimer = isCrit ? 0.28f : 0.22f;
                castTimer = 0f;
                castLoopWhileDashing = false;
                return;
            }
            if (Rig != null)
            {
                Rig.PlayAttack();
                return;
            }
            lungeTimer = LungeDuration;
        }

        /// <summary>Gọi khi đơn vị thi triển chiêu thức.</summary>
        public void PlayCast()
        {
            PlayCast(-1, 0, 0);
        }

        /// <summary>Gọi khi đơn vị thi triển chiêu thức theo slot (0: Q, 1: W, 2: E, 3: R) và biến thể.</summary>
        public void PlayCast(int slot, int variant)
        {
            PlayCast(slot, variant, 0);
        }

        /// <summary>Plays the exact champion FBX ability clip with natural full follow-through and windup lock.</summary>
        public void PlayCast(int slot, int variant, int windStacks)
        {
            if (model != null)
            {
                float dur = 0.65f;
                bool loopDash = false;
                if (slot >= 0)
                {
                    model.PlayAbility(Champion, slot, variant, windStacks, out dur, out loopDash);
                }
                else
                {
                    model.Play("spell", true);
                }
                castTimer = Mathf.Clamp(dur, 0.45f, 1.35f);
                // Lock animation cleanly through the cast release frame; Yasuo R & Lee Sin R hold longer for authentic choreography.
                castLockTimer = (slot == 3 && Champion == ChampionId.Yasuo) ? 0.95f
                    : (slot == 3 ? 0.36f : (loopDash ? 0.28f : 0.24f));
                castLoopWhileDashing = loopDash;
                attackTimer = 0f;
                return;
            }
            if (Rig != null)
            {
                Rig.PlayCast();
            }
        }

        public static UnitView Create(int unitId, UnitKind kind, MinionType minionType, Team team, Color teamColor, float radiusMeters, Transform parent,
            ChampionId champion)
        {
            GameObject root = new GameObject("Unit " + unitId);
            root.transform.SetParent(parent, false);
            UnitView view = root.AddComponent<UnitView>();
            view.UnitId = unitId;
            view.Kind = kind;
            view.Champion = champion;
            view.MinionType = minionType;
            view.Side = team;
            view.ringColor = teamColor;
            view.unitRadiusMeters = Mathf.Max(0.45f, radiusMeters);

            GameObject holder = new GameObject("Body");
            holder.transform.SetParent(root.transform, false);
            view.body = holder.transform;

            string modelName = GetModelName(kind, champion, team, minionType);
            if (!string.IsNullOrEmpty(modelName))
            {
                view.model = LolModel.Create(holder.transform, modelName);
            }

            if (view.model != null)
            {
                view.HeadHeight = view.model.HeightMeters;
                if (kind == UnitKind.Champion)
                {
                    Color xray = team == Team.Blue ? new Color(0.18f, 0.68f, 1.0f, 1f) : new Color(1.0f, 0.24f, 0.20f, 1f);
                    view.model.SetXRay(xray, 0.58f);
                }
                else if (kind == UnitKind.Shadow)
                {
                    // Zed Living Shadow [STEP-06C.2]: ink-black silhouette + rising dark smoke wisps around shoulders/head + crisp thin crimson foot ring
                    view.model.SetTint(new Color(0.08f, 0.06f, 0.12f, 1f));
                    view.model.SetOutline(new Color(0.68f, 0.08f, 0.16f, 1f), 0.72f);
                    view.model.SetXRay(new Color(0.66f, 0.08f, 0.16f, 1f), 0.40f);
                    view.ringColor = new Color(0.66f, 0.08f, 0.16f);
                    if (EffectsLayer.Current != null)
                    {
                        view.shadowRingFx = EffectsLayer.Current.ZedShadowFootRing(root.transform);
                        view.shadowBodyWispFx = EffectsLayer.Current.ZedShadowBodyWisp(root.transform);
                    }
                }
                else if (kind == UnitKind.Minion && minionType == MinionType.Super)
                {
                    holder.transform.localScale = Vector3.one * 1.32f;
                    view.HeadHeight *= 1.32f;
                    view.model.SetTint(new Color(1f, 0.92f, 0.72f, 1f));
                }
                else if (kind == UnitKind.Inhibitor)
                {
                    // Native 1:1 Riot Map11 Season 2026 Demacia/Petricite Inhibitor extracted directly from Map11.wad.client
                    holder.transform.localScale = Vector3.one;
                }
                else if (kind == UnitKind.Nexus)
                {
                    // Native 1:1 Riot Map11 Season 2026 Demacia/Petricite Nexus extracted directly from Map11.wad.client
                    holder.transform.localScale = Vector3.one;
                }
                else if (kind == UnitKind.Tower)
                {
                    holder.transform.localScale = Vector3.one;
                    view.crystalBaseIntensity = 2.35f;
                }
            }
            else if (kind == UnitKind.Dummy)
            {
                BuildTargetDummy(holder.transform);
                view.HeadHeight = 2.0f;
                view.ringColor = new Color(0.95f, 0.78f, 0.25f);
            }
            else if (kind == UnitKind.Champion || kind == UnitKind.Shadow)
            {
                view.Rig = ChampionRig.Build(holder.transform, team, champion);
                view.HeadHeight = view.Rig.HeightMeters;
                if (kind == UnitKind.Shadow)
                {
                    // Phân thân của Zed: bóng tím đen, viền đỏ sẫm.
                    view.Rig.Body.SetTint(new Color(0.07f, 0.03f, 0.12f), 0.86f);
                    view.ringColor = new Color(0.7f, 0.12f, 0.2f);
                }
            }
            else if (kind == UnitKind.WindWall)
            {
                // Tường Gió không có thân: chỉ có các cột gió dựng sau khi biết hướng (xem BuildWindWall).
                view.HeadHeight = 2f;
            }
            else
            {
                // Lính và trụ là sprite pixel art kết xuất từ mô hình 3D trong Blender (tools/blender); thiếu thì dùng tranh pixel cũ, rồi hình tự vẽ.
                // Mắt cắm tự thiết kế.
                Texture2D[] frames;
                int pivot = 0;
                if (kind == UnitKind.Minion)
                {
                    view.minionSheet = PixelSprites.MinionSheet(minionType, team);
                    if (view.minionSheet != null)
                    {
                        frames = new Texture2D[] { view.minionSheet.Frames[0][0] };
                        pivot = view.minionSheet.Pivot;
                    }
                    else
                    {
                        frames = PixelSprites.Minion(minionType, team);
                    }
                }
                else if (kind == UnitKind.Tower)
                {
                    frames = PixelSprites.Tower(team);
                }
                else
                {
                    frames = PixelSprites.Ward();
                }
                if (kind == UnitKind.Tower)
                {
                    pivot = PixelSprites.TowerPivot;
                }
                view.pixel = PixelBody.Create(holder.transform, "Pixel", frames, pivot);
                view.HeadHeight = view.pixel.HeightMeters;
            }
            holder.GetComponentsInChildren(view.bodyRenderers);

            if (kind == UnitKind.WindWall)
            {
                // Tường không có vòng chân và bóng.
                view.ringRenderer = null;
                return view;
            }

            if (kind != UnitKind.Minion)
            {
                GameObject ring = new GameObject("Ring");
                ring.transform.SetParent(root.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                float ringRadius = kind == UnitKind.Ward ? 0.56f : Mathf.Max(radiusMeters * 1.02f, 0.40f);
                ring.transform.localScale = new Vector3(ringRadius, 1f, ringRadius);
                view.ringRenderer = AddMesh(ring, UnitModels.SelectionRing());
                view.ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Color initRingColor = kind == UnitKind.Ward ? new Color(0.26f, 0.78f, 0.90f) : view.ringColor;
                view.ringColor = initRingColor;
                ToonMaterials.Paint(view.ringRenderer, initRingColor, kind == UnitKind.Ward ? 0.42f : RingEmission * 0.45f, true);
                view.ringRenderer.enabled = (kind == UnitKind.Ward);
            }

            // Authentic Summoner's Rift Ward vision illumination glow so warded brushes light up softly & cleanly
            if (kind == UnitKind.Ward)
            {
                GameObject wardLightObj = new GameObject("WardVisionLight");
                wardLightObj.transform.SetParent(root.transform, false);
                wardLightObj.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                Light wardLight = wardLightObj.AddComponent<Light>();
                wardLight.type = LightType.Point;
                wardLight.color = new Color(0.32f, 0.86f, 0.98f);
                wardLight.range = 4.8f;
                wardLight.intensity = 1.45f;
                wardLight.shadows = LightShadows.None;
            }

            // STEP-06D: Unified 1-DrawCall (0-GC) Contact Blob Shadow for 100% of Champions, Minions, Dummies,
            // Turrets, Inhibitors, Nexus, Shadows & Wards offset along Map11 MapSunProperties sunDirection!
            float sx;
            float sz;
            float shadowHeight;
            float shadowOpacity = 0.80f;
            if (kind == UnitKind.Tower)
            {
                sx = 2.65f; sz = 2.15f; shadowHeight = 2.6f; shadowOpacity = 0.82f;
            }
            else if (kind == UnitKind.Inhibitor)
            {
                sx = 2.95f; sz = 2.55f; shadowHeight = 1.6f; shadowOpacity = 0.78f;
            }
            else if (kind == UnitKind.Nexus)
            {
                sx = 3.85f; sz = 3.25f; shadowHeight = 2.0f; shadowOpacity = 0.80f;
            }
            else if (kind == UnitKind.Minion)
            {
                float r = Mathf.Max(0.58f, radiusMeters * 1.48f);
                sx = r * 1.18f; sz = r * 0.96f; shadowHeight = 0.95f; shadowOpacity = 0.76f;
            }
            else if (kind == UnitKind.Dummy)
            {
                sx = 1.18f; sz = 0.94f; shadowHeight = 1.35f; shadowOpacity = 0.82f;
            }
            else if (kind == UnitKind.Ward)
            {
                sx = 0.48f; sz = 0.42f; shadowHeight = 0.45f; shadowOpacity = 0.65f;
            }
            else
            {
                // Champions & Zed Shadow
                float r = Mathf.Max(0.88f, radiusMeters * 1.36f);
                sx = r * 1.24f; sz = r * 0.98f; shadowHeight = 1.35f; shadowOpacity = 0.84f;
            }
            view.batchedShadow = ContactShadowBatcher.Register(root.transform, sx, sz, shadowHeight, shadowOpacity);

            return view;
        }

        /// <summary>Toggles realtime ShadowMap casting (ContactShadowBatcher remains active for grounded 1-DC shadow).</summary>
        public void SetRealtimeShadowEnabled(bool enabled)
        {
            if (model != null)
            {
                model.SetRealtimeShadowEnabled(enabled);
            }
        }

        /// <summary>Toggles 60Hz stepped Legacy Animation sampling for secondary champions in crowded 5v5 matches.</summary>
        public void SetSteppedAnimation(bool stepped)
        {
            if (model != null)
            {
                model.SetSteppedAnimation(stepped);
            }
        }

        /// <summary>Toggles offscreen distance culling (>24m from camera focus) to cut WASM CPU skinning &amp; triangles.</summary>
        public void SetDistanceCulled(bool culled)
        {
            if (distanceCulled == culled)
            {
                return;
            }
            distanceCulled = culled;
            if (model != null)
            {
                model.SetDistanceCulled(culled);
            }
            if (batchedShadow != null)
            {
                batchedShadow.Visible = !culled && body != null && body.gameObject.activeSelf;
            }
        }

        /// <summary>Adjusts SkinnedMeshRenderer bone weight quality (Bone4 for local hero, Bone2 for secondary 5v5 heroes).</summary>
        public void SetSkinQuality(SkinQuality quality)
        {
            if (model != null)
            {
                model.SetSkinQuality(quality);
            }
        }

        /// <summary>Resolves authentic Riot .skl bone Transform sockets on this unit's FBX model.</summary>
        public Transform ResolveBoneSocket(string socketName)
        {
            if (model != null && !string.IsNullOrEmpty(socketName))
            {
                Transform t = model.ResolveBone(socketName);
                if (t != null) return t;
            }
            return transform;
        }

        /// <summary>Applies League Brush Conceal dimming/dither when standing inside Summoner's Rift brush.</summary>
        public void SetBrushConcealed(bool concealed)
        {
            if (model != null)
            {
                model.SetBrushConceal(concealed ? 0.75f : 0f);
            }
        }

        /// <summary>Bật/tắt viền đỏ nổi bật quanh mô hình 3D khi rê chuột hoặc đang nhắm đánh mục tiêu địch (chuẩn LMHT).</summary>
        public void SetTargetHighlight(bool active, bool isEnemy)
        {
            if (model != null)
            {
                Color col = isEnemy ? new Color(1f, 0.14f, 0.10f, 1f) : new Color(0.24f, 0.82f, 1f, 1f);
                model.SetOutline(col, active ? 1f : 0f);
            }
        }

        /// <summary>Styles a Control Ward (pink-magenta aura ring) distinct from Stealth Wards.</summary>
        public void SetControlWardStyle()
        {
            ringColor = new Color(0.95f, 0.25f, 0.72f);
            if (ringRenderer != null)
            {
                ToonMaterials.SetColor(ringRenderer, ringColor);
            }
            if (pixel != null)
            {
                pixel.SetTint(new Color(1f, 0.55f, 0.85f), 0.35f);
            }
            Transform lightTf = transform.Find("WardVisionLight");
            if (lightTf != null)
            {
                Light l = lightTf.GetComponent<Light>();
                if (l != null)
                {
                    l.color = new Color(0.96f, 0.32f, 0.78f);
                }
            }
        }

        private float localPreviewFacingUntil;
        private Quaternion localPreviewRotation;
        private bool localPreviewBlocked;

        /// <summary>
        /// Frame-0 Local Instant Feedback [STEP-06B]: immediately starts rotating the champion's body toward the clicked
        /// direction (&lt; 7 ms) while keeping world position 100% Server-Authoritative. Automatically disabled when dead,
        /// CC'd (Airborne/Stunned), or dashing.
        /// </summary>
        public void SetLocalPreviewFacing(Quaternion rotation, float durationSeconds = 0.12f)
        {
            if (localPreviewBlocked || Kind != UnitKind.Champion)
            {
                return;
            }
            localPreviewRotation = rotation;
            localPreviewFacingUntil = Time.unscaledTime + durationSeconds;
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, 0.55f);
        }

        public void ClearLocalPreviewFacing()
        {
            localPreviewFacingUntil = 0f;
        }

        public void SetPose(Vector3 position, Quaternion rotation)
        {
            position.y = MidLaneProps3D.SampleGroundY(position.x, position.z);
            transform.position = position;
            Quaternion targetRot = (!localPreviewBlocked && Time.unscaledTime < localPreviewFacingUntil)
                ? localPreviewRotation
                : rotation;
            // Smooth 0.075s turn interpolation for champions & minions so pivots feel snappy at 60 Hz / 144+ FPS
            if (hasLastPosition && (Kind == UnitKind.Champion || Kind == UnitKind.Minion))
            {
                float t = Mathf.Clamp01(Time.deltaTime / 0.075f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
            }
            else
            {
                transform.rotation = targetRot;
            }
        }

        /// <summary>
        /// Hiện trạng thái bằng hình đơn giản: bị hất tung thì thân nhấc lên, có khiên thì vòng chân trắng,
        /// bị làm chậm thì vòng chân xanh nhạt, bị thiêu đốt thì vòng chân cam.
        /// </summary>
        public void SetStatus(byte flags)
        {
            HasShield = (flags & 4) != 0;
            bool airborne = (flags & 1) != 0;
            airLift = airborne ? 1.2f : 0f;
            if (airborne)
            {
                localPreviewBlocked = true;
                localPreviewFacingUntil = 0f;
            }
            else if (body != null && body.gameObject.activeSelf)
            {
                localPreviewBlocked = false;
            }

            Color ring = ringColor;
            bool flag128 = (flags & 128) != 0;
            bool isStructure = MatchSimulation.IsStructure(Kind);
            bool hasStatusRing = false;
            if (!isStructure && (flags & 8) != 0)
            {
                ring = new Color(1f, 0.55f, 0.1f);
                hasStatusRing = true;
            }
            else if (!isStructure && (flags & 2) != 0)
            {
                ring = new Color(0.55f, 0.8f, 1f);
                hasStatusRing = true;
            }
            if (ringRenderer != null)
            {
                bool showRing = body.gameObject.activeSelf && (hasStatusRing || Kind == UnitKind.Ward);
                ringRenderer.enabled = showRing;
                if (showRing)
                {
                    ToonMaterials.SetColor(ringRenderer, ring);
                }
            }

            if (model != null && Kind != UnitKind.Shadow)
            {
                if (!isStructure && (Kind == UnitKind.Champion || Kind == UnitKind.Minion))
                {
                    if (flag128)
                    {
                        model.SetTint(new Color(0.52f, 0.72f, 0.60f, 1f));
                    }
                    else if (Kind == UnitKind.Minion && MinionType == MinionType.Super)
                    {
                        model.SetTint(new Color(1f, 0.92f, 0.72f, 1f));
                    }
                    else
                    {
                        model.SetTint(Color.white);
                    }
                }
            }

            // Lửa bám thân cháy đúng suốt lúc cờ bị thiêu đốt (bit 8) còn bật, tắt khi hết cháy hoặc khi tướng chết.
            bool burning = (flags & 8) != 0 && Kind == UnitKind.Champion && body.gameObject.activeSelf;
            if (burning && burnFx == null)
            {
                StartBurning();
            }
            else if (!burning && burnFx != null)
            {
                StopBurning();
            }

            // Dấu Ấn Tử Thần của Zed (bit 32): chữ X đỏ trên thân, phi tiêu 3 cánh xoay trên đầu và vòng đỏ mảnh dưới chân.
            bool marked = (((flags & 32) != 0) || Time.time < demoMarkUntil) && (Kind == UnitKind.Champion || Kind == UnitKind.Dummy) && body.gameObject.activeSelf;
            if (marked && markFx == null)
            {
                StartMark();
            }
            else if (!marked && markFx != null)
            {
                StopMark();
            }
        }

        public void SetDemoDeathMark(float durationSeconds)
        {
            demoMarkUntil = Time.time + Mathf.Max(0.5f, durationSeconds);
            if (markFx == null)
            {
                StartMark();
            }
            SetDeathMarkExecute(true);
        }

        private void StartMark()
        {
            if (EffectsLayer.Current == null)
            {
                return;
            }
            markExecuteActive = false;
            markFx = EffectsLayer.Current.DeathMark(transform, HeadHeight);
            markShurikenFx = EffectsLayer.Current.DeathMarkShuriken(transform, HeadHeight);
            markRingFx = EffectsLayer.Current.DeathMarkRing(transform);
        }

        public void SetDeathMarkExecute(bool lethal)
        {
            if (markFx == null || markExecuteActive == lethal)
            {
                return;
            }
            markExecuteActive = lethal;
            StylizedVfxInstance inst = markFx.GetComponent<StylizedVfxInstance>();
            if (inst != null)
            {
                inst.SetPreset(lethal ? RiotVfxPreset.ZedDeathMarkExecute : RiotVfxPreset.ZedDeathMarkX);
                inst.WithSpin(new Vector3(0f, lethal ? 540f : 260f, 0f));
            }
            if (markShurikenFx != null)
            {
                StylizedVfxInstance sh = markShurikenFx.GetComponent<StylizedVfxInstance>();
                if (sh != null)
                {
                    sh.WithSpin(new Vector3(0f, lethal ? 1280f : 640f, 0f));
                }
            }
        }

        private void StopMark()
        {
            markExecuteActive = false;
            if (EffectsLayer.Current != null)
            {
                EffectsLayer.Current.Stop(markFx);
                EffectsLayer.Current.Stop(markShurikenFx);
                EffectsLayer.Current.Stop(markRingFx);
            }
            markFx = null;
            markShurikenFx = null;
            markRingFx = null;
        }

        /// <summary>
        /// Dựng Tường Gió một lần khi đã biết hướng: một hàng cột gió dọc theo trục (axis là vectơ đơn vị trên mặt đất), rộng halfWidthMeters mỗi bên.
        /// Các cột bám theo đơn vị tường và bị tắt cùng nó.
        /// </summary>
        public void BuildWindWall(Vector3 axis, float halfWidthMeters)
        {
            if (wallFx != null || EffectsLayer.Current == null)
            {
                return;
            }
            WallAxis = axis;
            WallHalfWidth = halfWidthMeters;
            wallFx = EffectsLayer.Current.WindWall(transform, axis, halfWidthMeters);
        }

        /// <summary>Trục dọc theo bề rộng của Tường Gió (vectơ đơn vị trên mặt đất) và nửa bề rộng (mét); chỉ có nghĩa với đơn vị tường.</summary>
        public Vector3 WallAxis { get; private set; }

        public float WallHalfWidth { get; private set; }

        private void StartBurning()
        {
            if (EffectsLayer.Current == null)
            {
                return;
            }
            burnFx = EffectsLayer.Current.Burning(transform, BurnWidthPixels, Mathf.RoundToInt(HeadHeight * PixelView.PixelsPerMeter), -1f);
        }

        private void StopBurning()
        {
            if (burnFx == null)
            {
                return;
            }
            if (EffectsLayer.Current != null)
            {
                EffectsLayer.Current.Stop(burnFx);
            }
            burnFx = null;
        }

        public void SetAlive(bool alive)
        {
            if (!alive)
            {
                localPreviewBlocked = true;
                localPreviewFacingUntil = 0f;
            }
            body.gameObject.SetActive(alive);
            if (batchedShadow != null)
            {
                batchedShadow.Visible = alive;
            }
            if (shadow != null)
            {
                shadow.SetActive(alive);
            }
            if (contactShadow != null)
            {
                contactShadow.SetActive(alive);
            }
            Color ring = ringColor;
            if (!alive)
            {
                ring = new Color(0.25f, 0.25f, 0.25f);
            }
            if (ringRenderer != null)
            {
                ToonMaterials.SetColor(ringRenderer, ring);
            }
        }

        /// <summary>
        /// Controlled warm rim-biased Hit Flash (0.07s) — subtle rim sheen without white-washing 3D minion or champion armor.
        /// </summary>
        public void FlashHit()
        {
            var rules = GameConfigService.Current.turretAndUiRules;
            // STEP-06D.2: Ultra-gentle hit highlight so champions NEVER turn white/grey washed-out
            float flashAmt = Kind == UnitKind.Champion ? 0.14f : (Kind == UnitKind.Minion ? rules.hitFlashMinionAmount * 0.50f : 0.18f);
            SetFlash(flashAmt);
            CancelInvoke(nameof(RestoreColor));
            Invoke(nameof(RestoreColor), Mathf.Min(0.055f, Mathf.Max(0.03f, rules.hitFlashDurationSec)));
        }

        private void RestoreColor()
        {
            SetFlash(0f);
        }

        private void SetFlash(float amount)
        {
            if (model != null)
            {
                model.SetFlash(amount);
                return;
            }
            foreach (Renderer renderer in bodyRenderers)
            {
                if (renderer != null)
                {
                    ToonMaterials.SetFlash(renderer, amount);
                }
            }
        }

        private static string GetModelName(UnitKind kind, ChampionId champion, Team team, MinionType minionType)
        {
            if (kind == UnitKind.Champion || kind == UnitKind.Shadow)
            {
                switch (champion)
                {
                    case ChampionId.LeeSin: return "leesin";
                    case ChampionId.Yasuo: return "yasuo";
                    case ChampionId.Zed: return "zed";
                    default: return null;
                }
            }
            if (kind == UnitKind.Dummy)
            {
                return "target_dummy";
            }
            if (kind == UnitKind.Tower)
            {
                return team == Team.Blue ? "sr_turret_blue" : "sr_turret_red";
            }
            if (kind == UnitKind.Inhibitor)
            {
                return team == Team.Blue ? "sr_inhibitor_blue" : "sr_inhibitor_red";
            }
            if (kind == UnitKind.Nexus)
            {
                return team == Team.Blue ? "sr_nexus_blue" : "sr_nexus_red";
            }
            if (kind == UnitKind.Minion)
            {
                string side = team == Team.Blue ? "blue" : "red";
                string type;
                switch (minionType)
                {
                    case MinionType.Caster: type = "caster"; break;
                    case MinionType.Cannon:
                    case MinionType.Super: type = "cannon"; break;
                    default: type = "melee"; break;
                }
                return "minion_" + side + "_" + type;
            }
            return null;
        }

        private static void BuildTargetDummy(Transform parent)
        {
            // Authentic League of Legends Practice Tool Target Dummy:
            // wooden base stand, burlap straw torso, leather straps, brass breastplate, pauldrons,
            // iron training helm with crest, and painted bullseye target shield.
            Color darkWood = new Color(0.32f, 0.20f, 0.11f);
            Color warmWood = new Color(0.46f, 0.30f, 0.16f);
            Color burlap = new Color(0.68f, 0.55f, 0.34f);
            Color leather = new Color(0.26f, 0.16f, 0.09f);
            Color iron = new Color(0.36f, 0.40f, 0.44f);
            Color brass = new Color(0.76f, 0.60f, 0.25f);
            Color crimson = new Color(0.68f, 0.17f, 0.15f);

            AddDummyPart(parent, "BasePlate", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.76f, 0.06f, 0.76f), Vector3.zero, darkWood);
            AddDummyPart(parent, "Post", PrimitiveType.Cylinder, new Vector3(0f, 0.88f, 0f), new Vector3(0.20f, 0.85f, 0.20f), Vector3.zero, warmWood);
            AddDummyPart(parent, "Torso", PrimitiveType.Capsule, new Vector3(0f, 1.24f, 0f), new Vector3(0.68f, 0.56f, 0.54f), Vector3.zero, burlap);
            AddDummyPart(parent, "WaistBelt", PrimitiveType.Cylinder, new Vector3(0f, 0.90f, 0f), new Vector3(0.70f, 0.09f, 0.56f), Vector3.zero, leather);
            AddDummyPart(parent, "BeltBuckle", PrimitiveType.Cube, new Vector3(0f, 0.90f, 0.29f), new Vector3(0.18f, 0.14f, 0.06f), Vector3.zero, brass);
            AddDummyPart(parent, "BreastPlate", PrimitiveType.Cube, new Vector3(0f, 1.32f, 0.16f), new Vector3(0.56f, 0.44f, 0.30f), Vector3.zero, iron);
            AddDummyPart(parent, "ChestTrim", PrimitiveType.Cube, new Vector3(0f, 1.32f, 0.31f), new Vector3(0.46f, 0.34f, 0.04f), Vector3.zero, brass);
            AddDummyPart(parent, "BullseyeOuter", PrimitiveType.Cylinder, new Vector3(0f, 1.32f, 0.34f), new Vector3(0.28f, 0.02f, 0.28f), new Vector3(90f, 0f, 0f), crimson);
            AddDummyPart(parent, "BullseyeCore", PrimitiveType.Cylinder, new Vector3(0f, 1.32f, 0.36f), new Vector3(0.12f, 0.02f, 0.12f), new Vector3(90f, 0f, 0f), brass);

            // Crossbar arms + iron pauldrons
            AddDummyPart(parent, "Arms", PrimitiveType.Cylinder, new Vector3(0f, 1.46f, 0f), new Vector3(0.14f, 0.78f, 0.14f), new Vector3(0f, 0f, 90f), warmWood);
            AddDummyPart(parent, "PauldronL", PrimitiveType.Sphere, new Vector3(-0.46f, 1.50f, 0f), new Vector3(0.32f, 0.24f, 0.34f), new Vector3(0f, 0f, 18f), iron);
            AddDummyPart(parent, "PauldronR", PrimitiveType.Sphere, new Vector3(0.46f, 1.50f, 0f), new Vector3(0.32f, 0.24f, 0.34f), new Vector3(0f, 0f, -18f), iron);
            AddDummyPart(parent, "ArmCapL", PrimitiveType.Sphere, new Vector3(-0.78f, 1.46f, 0f), new Vector3(0.20f, 0.20f, 0.20f), Vector3.zero, brass);
            AddDummyPart(parent, "ArmCapR", PrimitiveType.Sphere, new Vector3(0.78f, 1.46f, 0f), new Vector3(0.20f, 0.20f, 0.20f), Vector3.zero, brass);

            // Head + knight helmet + red plume
            AddDummyPart(parent, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.84f, 0f), new Vector3(0.40f, 0.42f, 0.40f), Vector3.zero, burlap);
            AddDummyPart(parent, "HelmDome", PrimitiveType.Sphere, new Vector3(0f, 1.94f, 0f), new Vector3(0.45f, 0.34f, 0.45f), Vector3.zero, iron);
            AddDummyPart(parent, "HelmVisor", PrimitiveType.Cube, new Vector3(0f, 1.86f, 0.19f), new Vector3(0.34f, 0.08f, 0.14f), Vector3.zero, brass);
            AddDummyPart(parent, "HelmCrest", PrimitiveType.Cube, new Vector3(0f, 2.12f, -0.02f), new Vector3(0.08f, 0.20f, 0.36f), Vector3.zero, crimson);
        }

        private static void AddDummyPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Color color)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            part.transform.localEulerAngles = euler;
            Renderer r = part.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            ToonMaterials.Paint(r, color, 0f, false);
        }

        /// <summary>Starts or refreshes Yasuo's Sweeping Blade per-target cooldown countdown ring around this unit's feet.</summary>
        public void SetYasuoSweepCooldown(float durationSeconds)
        {
            if (durationSeconds <= 0.05f)
            {
                yasuoSweepRemaining = 0f;
                if (yasuoSweepArc != null) yasuoSweepArc.enabled = false;
                return;
            }
            yasuoSweepDuration = durationSeconds;
            yasuoSweepRemaining = durationSeconds;
            if (yasuoSweepArc == null)
            {
                GameObject arcObj = new GameObject("YasuoSweepCooldownArc");
                arcObj.transform.SetParent(transform, false);
                yasuoSweepArc = arcObj.AddComponent<LineRenderer>();
                yasuoSweepArc.useWorldSpace = false;
                yasuoSweepArc.loop = false;
                yasuoSweepArc.startWidth = 0.052f;
                yasuoSweepArc.endWidth = 0.028f;
                yasuoSweepArc.numCapVertices = 2;
                yasuoSweepArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                yasuoSweepArc.receiveShadows = false;
                yasuoSweepArc.sharedMaterial = GetSharedLineMaterial();
                yasuoSweepArc.startColor = new Color(0.92f, 0.97f, 0.99f, 0.96f); // silver-white #E6EEF5
                yasuoSweepArc.endColor = new Color(0.56f, 0.84f, 0.88f, 0.68f);   // pale jade #8FD0DE
            }
            yasuoSweepArc.enabled = true;
            RebuildYasuoSweepArcGeometry(1f);
        }

        private void UpdateYasuoSweepArc()
        {
            if (yasuoSweepRemaining <= 0f)
            {
                return;
            }
            yasuoSweepRemaining -= Time.deltaTime;
            if (yasuoSweepRemaining <= 0f)
            {
                yasuoSweepRemaining = 0f;
                if (yasuoSweepArc != null) yasuoSweepArc.enabled = false;
                return;
            }
            float ratio = Mathf.Clamp01(yasuoSweepRemaining / Mathf.Max(0.1f, yasuoSweepDuration));
            RebuildYasuoSweepArcGeometry(ratio);
        }

        private void RebuildYasuoSweepArcGeometry(float ratio)
        {
            if (yasuoSweepArc == null) return;
            // Authentic League Yasuo E per-target indicator: sleek ~180-degree crescent arc shrinking around target's feet
            const int MaxSeg = 24;
            int count = Mathf.Max(2, Mathf.CeilToInt(MaxSeg * ratio) + 1);
            yasuoSweepArc.positionCount = count;
            float r = Mathf.Max(0.62f, unitRadiusMeters * 1.18f);
            float maxAngle = Mathf.PI * ratio; // ~180-degree sleek semicircle
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float a = Mathf.PI * 0.75f - t * maxAngle;
                yasuoSweepArc.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.065f, Mathf.Sin(a) * r));
            }
        }

        /// <summary>
        /// Toggles Practice Tool Turret Range Circle (775u = 7.75m):
        /// 100% transparent interior (Alpha = 0.0) so minions and spells inside are never obscured,
        /// with a crisp 4.5-unit outer rim and ultra-thin 42-unit inner feather band (Alpha 0.22 -> 0.0).
        /// </summary>
        public void SetTurretRangeRing(bool visible, Color ringTint)
        {
            if (!visible)
            {
                if (turretRangeRoot != null) turretRangeRoot.SetActive(false);
                return;
            }
            if (turretRangeRoot == null)
            {
                turretRangeRoot = new GameObject("TurretRangeIndicator");
                turretRangeRoot.transform.SetParent(transform, false);

                const int Seg = 72;
                float outerR = WorldScale.ToMeters(775f);
                // Ultra-thin 42-unit (0.42m) inner feather band so the interior stays 100% clear & transparent
                float innerR = Mathf.Max(1.0f, outerR - 0.42f);
                Vector3 center = transform.position;

                // Soft terrain-hugging thin radial feather band (alpha 0.0 inner -> 1.0 outer * tint.a)
                GameObject fillObj = new GameObject("TurretRangeGradientFill");
                fillObj.transform.SetParent(turretRangeRoot.transform, false);
                fillObj.transform.position = Vector3.zero;
                fillObj.transform.rotation = Quaternion.identity;

                Vector3[] verts = new Vector3[Seg * 2];
                Color[] cols = new Color[Seg * 2];
                int[] tris = new int[Seg * 6];
                Vector3[] edgePts = new Vector3[Seg];

                for (int i = 0; i < Seg; i++)
                {
                    float angle = i * Mathf.PI * 2f / Seg;
                    float cosA = Mathf.Cos(angle);
                    float sinA = Mathf.Sin(angle);

                    float ix = center.x + cosA * innerR;
                    float iz = center.z + sinA * innerR;
                    float iy = MidLaneProps3D.SampleGroundY(ix, iz) + 0.075f;

                    float ox = center.x + cosA * outerR;
                    float oz = center.z + sinA * outerR;
                    float oy = MidLaneProps3D.SampleGroundY(ox, oz) + 0.085f;

                    int v0 = i * 2;
                    verts[v0] = new Vector3(ix, iy, iz);
                    verts[v0 + 1] = new Vector3(ox, oy, oz);
                    cols[v0] = new Color(1f, 1f, 1f, 0f);
                    cols[v0 + 1] = new Color(1f, 1f, 1f, 1f);
                    edgePts[i] = new Vector3(ox, oy + 0.01f, oz);

                    int next = ((i + 1) % Seg) * 2;
                    int ti = i * 6;
                    tris[ti] = v0;
                    tris[ti + 1] = v0 + 1;
                    tris[ti + 2] = next + 1;
                    tris[ti + 3] = v0;
                    tris[ti + 4] = next + 1;
                    tris[ti + 5] = next;
                }

                Mesh annulusMesh = new Mesh();
                annulusMesh.name = "TurretRangeAnnulus";
                annulusMesh.vertices = verts;
                annulusMesh.colors = cols;
                annulusMesh.triangles = tris;
                annulusMesh.RecalculateNormals();
                annulusMesh.RecalculateBounds();

                MeshFilter mf = fillObj.AddComponent<MeshFilter>();
                mf.sharedMesh = annulusMesh;
                MeshRenderer mr = fillObj.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                turretRangeFillMat = new Material(Shader.Find("Sprites/Default"));
                mr.sharedMaterial = turretRangeFillMat;

                // Crisp 4.5-unit (0.045m) outer perimeter line
                GameObject rimObj = new GameObject("TurretRangeRim");
                rimObj.transform.SetParent(turretRangeRoot.transform, false);
                turretRangeRing = rimObj.AddComponent<LineRenderer>();
                turretRangeRing.useWorldSpace = true;
                turretRangeRing.loop = true;
                turretRangeRing.startWidth = 0.048f;
                turretRangeRing.endWidth = 0.048f;
                turretRangeRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                turretRangeRing.receiveShadows = false;
                turretRangeRing.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                turretRangeRing.positionCount = Seg;
                turretRangeRing.SetPositions(edgePts);
            }
            turretRangeRoot.SetActive(true);
            if (turretRangeFillMat != null)
            {
                turretRangeFillMat.color = new Color(ringTint.r, ringTint.g, ringTint.b, Mathf.Min(0.22f, ringTint.a));
            }
            if (turretRangeRing != null)
            {
                Color rimColor = new Color(ringTint.r, ringTint.g, ringTint.b, 0.72f);
                turretRangeRing.startColor = rimColor;
                turretRangeRing.endColor = rimColor;
            }
        }

        /// <summary>
        /// Drives 3 progressive 3D Turret visual damage states:
        /// Stage 0 (> 66% HP): pristine stonework.
        /// Stage 1 (<= 66% HP): darkened fractures + thin rising smoke wisps.
        /// Stage 2 (<= 33% HP): heavy dark smoke + crackling electrical sparks around damaged crystal core.
        /// </summary>
        public void UpdateTurretDamageState(float hpRatio, bool alive)
        {
            if (Kind != UnitKind.Tower || !alive)
            {
                return;
            }
            int nextStage = hpRatio <= 0.33f ? 2 : (hpRatio <= 0.66f ? 1 : 0);
            if (nextStage != turretDamageStage)
            {
                turretDamageStage = nextStage;
                if (model != null)
                {
                    if (nextStage == 2) model.SetTint(new Color(0.76f, 0.72f, 0.70f, 1f));
                    else if (nextStage == 1) model.SetTint(new Color(0.88f, 0.86f, 0.84f, 1f));
                    else model.SetTint(Color.white);
                }
                if (nextStage > 0 && EffectsLayer.Current != null)
                {
                    EffectsLayer.Current.Shatter(transform.position + new Vector3(0f, 2.4f, 0f), new Color(0.72f, 0.66f, 0.56f), 8, 3.6f);
                }
            }
            if (turretDamageStage <= 0 || EffectsLayer.Current == null)
            {
                return;
            }
            turretDamageSmokeTimer -= Time.deltaTime;
            if (turretDamageSmokeTimer <= 0f)
            {
                turretDamageSmokeTimer = turretDamageStage == 2 ? 0.32f : 0.62f;
                Vector3 ventPos = transform.position + new Vector3(
                    Mathf.Sin(Time.time * 3.1f) * 0.55f,
                    turretDamageStage == 2 ? 2.85f : 2.35f,
                    Mathf.Cos(Time.time * 2.7f) * 0.55f);
                Color smokeCol = turretDamageStage == 2 ? new Color(0.28f, 0.26f, 0.25f) : new Color(0.52f, 0.52f, 0.54f);
                EffectsLayer.Current.Shatter(ventPos, smokeCol, turretDamageStage == 2 ? 4 : 2, 1.4f);
                if (turretDamageStage == 2)
                {
                    Color sparkCol = Side == Team.Blue ? new Color(0.45f, 0.88f, 1.0f) : new Color(1.0f, 0.52f, 0.22f);
                    EffectsLayer.Current.Shatter(transform.position + new Vector3(0f, 3.4f, 0f), sparkCol, 4, 2.8f);
                }
            }
        }

        /// <summary>Toggles League's Spacebar Center-Champion subtle translucent golden light column & downward arrow (zero CreatePrimitive/Physics calls).</summary>
        public void SetSpaceHighlight(bool active)
        {
            spaceHighlightActive = active;
            if (!active)
            {
                if (spaceHighlightRoot != null) spaceHighlightRoot.SetActive(false);
                return;
            }
            if (spaceHighlightRoot == null)
            {
                spaceHighlightRoot = new GameObject("SpaceChampionBeacon");
                spaceHighlightRoot.transform.SetParent(transform, false);

                Material lineMat = new Material(Shader.Find("Sprites/Default"));

                // Subtle translucent golden base ring around champion feet
                GameObject groundRing = new GameObject("GoldenGroundRing");
                groundRing.transform.SetParent(spaceHighlightRoot.transform, false);
                LineRenderer lr = groundRing.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.startWidth = 0.045f;
                lr.endWidth = 0.045f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = lineMat;
                lr.startColor = new Color(1.0f, 0.88f, 0.34f, 0.68f);
                lr.endColor = new Color(1.0f, 0.88f, 0.34f, 0.68f);
                const int Seg = 36;
                lr.positionCount = Seg;
                for (int i = 0; i < Seg; i++)
                {
                    float a = i * Mathf.PI * 2f / Seg;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.84f, 0.08f, Mathf.Sin(a) * 0.84f));
                }

                // Soft translucent vertical golden aura rays rising cleanly without hiding champion model
                for (int r = 0; r < 4; r++)
                {
                    float angle = (r * 90f + 45f) * Mathf.Deg2Rad;
                    GameObject rayObj = new GameObject("GoldenRay_" + r);
                    rayObj.transform.SetParent(spaceHighlightRoot.transform, false);
                    LineRenderer ray = rayObj.AddComponent<LineRenderer>();
                    ray.useWorldSpace = false;
                    ray.loop = false;
                    ray.startWidth = 0.16f;
                    ray.endWidth = 0.04f;
                    ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ray.receiveShadows = false;
                    ray.sharedMaterial = lineMat;
                    ray.startColor = new Color(1.0f, 0.86f, 0.30f, 0.26f);
                    ray.endColor = new Color(1.0f, 0.92f, 0.45f, 0.0f);
                    ray.positionCount = 2;
                    float rx = Mathf.Cos(angle) * 0.68f;
                    float rz = Mathf.Sin(angle) * 0.68f;
                    ray.SetPosition(0, new Vector3(rx, 0.10f, rz));
                    ray.SetPosition(1, new Vector3(rx * 0.72f, 3.85f, rz * 0.72f));
                }

                // Crisp downward golden chevron arrow floating cleanly above champion's overhead healthbar
                GameObject arrowRoot = new GameObject("GoldenArrow");
                arrowRoot.transform.SetParent(spaceHighlightRoot.transform, false);
                arrowRoot.transform.localPosition = new Vector3(0f, Mathf.Max(2.95f, HeadHeight + 1.15f), 0f);
                spaceArrowTransform = arrowRoot.transform;

                LineRenderer chevron = arrowRoot.AddComponent<LineRenderer>();
                chevron.useWorldSpace = false;
                chevron.loop = false;
                chevron.startWidth = 0.12f;
                chevron.endWidth = 0.12f;
                chevron.numCornerVertices = 2;
                chevron.numCapVertices = 2;
                chevron.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                chevron.receiveShadows = false;
                chevron.sharedMaterial = lineMat;
                chevron.startColor = new Color(1.0f, 0.90f, 0.26f, 0.96f);
                chevron.endColor = new Color(1.0f, 0.90f, 0.26f, 0.96f);
                chevron.positionCount = 3;
                chevron.SetPosition(0, new Vector3(-0.34f, 0.36f, 0f));
                chevron.SetPosition(1, new Vector3(0f, 0f, 0f));
                chevron.SetPosition(2, new Vector3(0.34f, 0.36f, 0f));

                GameObject stemObj = new GameObject("GoldenArrowStem");
                stemObj.transform.SetParent(arrowRoot.transform, false);
                LineRenderer stem = stemObj.AddComponent<LineRenderer>();
                stem.useWorldSpace = false;
                stem.loop = false;
                stem.startWidth = 0.10f;
                stem.endWidth = 0.10f;
                stem.numCapVertices = 2;
                stem.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                stem.receiveShadows = false;
                stem.sharedMaterial = lineMat;
                stem.startColor = new Color(1.0f, 0.92f, 0.34f, 0.96f);
                stem.endColor = new Color(1.0f, 0.92f, 0.34f, 0.96f);
                stem.positionCount = 2;
                stem.SetPosition(0, new Vector3(0f, 0.08f, 0f));
                stem.SetPosition(1, new Vector3(0f, 0.62f, 0f));
            }
            spaceHighlightRoot.SetActive(true);
        }

        private void UpdateSpaceHighlight()
        {
            if (!spaceHighlightActive || spaceArrowTransform == null)
            {
                return;
            }
            float bob = Mathf.Sin(Time.time * 6.5f) * 0.12f;
            spaceArrowTransform.localPosition = new Vector3(0f, Mathf.Max(2.95f, HeadHeight + 1.15f) + bob, 0f);
            if (Camera.main != null)
            {
                Vector3 toCam = Camera.main.transform.position - spaceArrowTransform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f)
                {
                    spaceArrowTransform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                }
            }
        }

        /// <summary>Toggles Yasuo's Gathering Storm (Q3 ready) 3D stylized swirling pale-cyan wind ribbons around the champion's body [STEP-06C / PHASE-2].</summary>
        public void SetYasuoQ3Aura(bool active)
        {
            bool wasActive = yasuoQ3AuraActive;
            yasuoQ3AuraActive = active;
            if (Rig != null)
            {
                Rig.SetQ3ReadyState(active);
            }
            if (!active)
            {
                if (yasuoQ3AuraRoot != null) yasuoQ3AuraRoot.SetActive(false);
                return;
            }
            if (yasuoQ3AuraRoot == null)
            {
                yasuoQ3AuraRoot = new GameObject("YasuoQ3WindAura");
                yasuoQ3AuraRoot.transform.SetParent(transform, false);
                MeshFilter mf = yasuoQ3AuraRoot.AddComponent<MeshFilter>();
                mf.sharedMesh = RiotVfxAtlas.GetMesh(RiotVfxMeshKind.WindAuraRibbon);
                MeshRenderer mr = yasuoQ3AuraRoot.AddComponent<MeshRenderer>();
                mr.sharedMaterial = RiotVfxAtlas.GetMaterial(RiotVfxPreset.YasuoQ3AuraRibbon);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            yasuoQ3AuraRoot.SetActive(true);
            if (!wasActive)
            {
                Moba.Client.Audio.SoundBank.PlayYasuoQ3Ready(transform.position);
                if (EffectsLayer.Current != null)
                {
                    EffectsLayer.Current.YasuoQ3ReadyDust(transform.position);
                }
            }
        }

        private void UpdateYasuoQ3Aura()
        {
            if (yasuoQ3AuraActive && yasuoQ3AuraRoot != null)
            {
                yasuoQ3AuraRoot.transform.Rotate(0f, 235f * Time.deltaTime, 0f, Space.Self);
                float bob = Mathf.Sin(Time.time * 3.4f) * 0.055f;
                yasuoQ3AuraRoot.transform.localPosition = new Vector3(0f, bob, 0f);
            }
        }

        /// <summary>Displays League's crisp red target-lock laser from turret crystal apex to its locked target.</summary>
        public void SetTurretLaser(Transform target, float durationSeconds)
        {
            if (target == null || durationSeconds <= 0f)
            {
                turretLaserTarget = null;
                turretLaserUntil = 0f;
                if (turretLaser != null) turretLaser.enabled = false;
                return;
            }
            turretLaserTarget = target;
            turretLaserUntil = Time.time + durationSeconds;
            if (turretLaser == null)
            {
                GameObject beamObj = new GameObject("TurretTargetLaser");
                beamObj.transform.SetParent(transform, false);
                turretLaser = beamObj.AddComponent<LineRenderer>();
                turretLaser.useWorldSpace = true;
                turretLaser.loop = false;
                turretLaser.positionCount = 2;
                turretLaser.startWidth = 0.032f;
                turretLaser.endWidth = 0.026f;
                turretLaser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                turretLaser.receiveShadows = false;
                turretLaser.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                turretLaser.startColor = new Color(1.0f, 0.24f, 0.20f, 0.35f);
                turretLaser.endColor = new Color(1.0f, 0.30f, 0.24f, 0.38f);
            }
            turretLaser.enabled = true;
            UpdateTurretLaser();
        }

        private void UpdateTurretLaser()
        {
            if (turretLaser == null || !turretLaser.enabled) return;
            if (turretLaserTarget == null || !turretLaserTarget.gameObject.activeInHierarchy || Time.time > turretLaserUntil)
            {
                turretLaser.enabled = false;
                turretLaserTarget = null;
                return;
            }
            turretLaser.SetPosition(0, ShotOrigin);
            turretLaser.SetPosition(1, turretLaserTarget.position + new Vector3(0f, 1.05f, 0f));
        }

        private static Light AddStructureCrystalLight(Transform parent, Team team, float height, float range, float intensity)
        {
            // STEP-06A: Eliminates 14 static per-structure URP Point Lights (cuts _ADDITIONAL_LIGHTS GPU fragment cost on iGPU).
            return null;
        }

        private static MeshRenderer AddMesh(GameObject target, Mesh mesh)
        {
            MeshFilter filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            return target.AddComponent<MeshRenderer>();
        }
    }
}
