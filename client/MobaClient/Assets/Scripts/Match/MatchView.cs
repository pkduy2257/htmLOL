using System.Collections;
using System.Collections.Generic;
using Moba.Client.Audio;
using Moba.Client.Net;
using Moba.Client.UI;
using Moba.Protocol;
using Moba.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Moba.Client.Match
{
    /// <summary>
    /// Cảnh trận đấu phía client: dựng khung cảnh đường giữa (<see cref="PixelMap"/>) và không khí trận (<see cref="MatchAtmosphere"/>), vẽ tướng theo gói trạng thái của server
    /// (có nội suy), đọc chuột phải và phím để gửi lệnh, cập nhật HUD. Client không tự đổi luật chơi:
    /// mọi vị trí, máu, chết sống đều lấy từ server.
    /// </summary>
    public sealed class MatchView : MonoBehaviour
    {
        private static readonly Color BlueTeam = new Color(0.20f, 0.55f, 0.95f);
        private static readonly Color RedTeam = new Color(0.90f, 0.30f, 0.25f);

        /// <summary>Màu sóng âm của Q: vàng cam như trong game gốc.</summary>
        /// <summary>Sóng âm của Q trong game gốc là xanh lam sáng pha trắng; sprite sóng âm được dựng bằng màu này.</summary>
        private static readonly Color SonicWaveColor = new Color(0.4f, 0.85f, 1f);

        /// <summary>Mức nhuộm thêm màu sóng âm lên sprite (sprite đã dựng bằng đúng màu này nên chỉ cần nhuộm rất nhẹ để giữ lõi trắng).</summary>
        private const float SonicWaveTint = 0.1f;

        /// <summary>Màu vệt của lốc xoáy Yasuo (trắng xanh gió) và phi tiêu Zed (đỏ thẫm).</summary>
        private static readonly Color WindTrailColor = new Color(0.78f, 0.95f, 1f);
        private static readonly Color ShadowTrailColor = new Color(0.86f, 0.14f, 0.2f);

        private const float ClickPickRadius = 60f;

        private readonly SnapshotBuffer buffer = new SnapshotBuffer();
        private readonly Dictionary<int, ChampionStatsSnapshot> championStats = new Dictionary<int, ChampionStatsSnapshot>();
        private readonly Dictionary<int, UnitView> views = new Dictionary<int, UnitView>();
        private readonly Dictionary<int, bool> wasInBrush = new Dictionary<int, bool>();
        private readonly Dictionary<int, float> lastRiverRippleTime = new Dictionary<int, float>();
        private readonly Vector4[] bushActors = new Vector4[12];
        private readonly Vector4[] bushVision = new Vector4[12];
        private readonly Vector4[] fowSources = new Vector4[16];

        private sealed class DummyDpsState
        {
            public float FirstHitTime;
            public float LastHitTime;
            public float TotalDamage;
            public float LastHitDamage;
        }

        private readonly Dictionary<int, DummyDpsState> dummyDps = new Dictionary<int, DummyDpsState>();
        private Vector3 minimapPanFocus;
        private bool hasMinimapPan;
        private bool spaceHighlightForced;
        private float myLastTurretAttackedTime = -10f;
        private Vector2 activeMoveOrderSim;
        private bool hasActiveMoveOrder;

        private RealtimeClient realtime;
        private MatchHud hud;
        private EffectsLayer effects;
        private RangeIndicator rangeIndicator;
        private Camera mainCamera;
        private Transform worldRoot;
        private MatchStartedMessage started;
        private bool introVoPlayed;
        private bool firstBloodAnnounced;
        private bool firstWaveAnnounced;
        private bool firstEncounterVoPlayed;
        private float lastVoTime = -99f;
        private float lastCritVoTime = -99f;
        private int moveVoCounter;
        private int attackVoCounter;
        private int selectedTargetId;
        private int hoveredEnemyId;
        private int highlightedUnitId;
        private DebugTelemetryHarness telemetryHarness;
        private bool lastRaycastHitValid = true;
        private Vector2 lastRespawnSim;
        private readonly System.Diagnostics.Stopwatch profFrameSw = new System.Diagnostics.Stopwatch();
        private readonly System.Diagnostics.Stopwatch profUiSw = new System.Diagnostics.Stopwatch();
        private double profUi2dMs;

        public int MyUnitId
        {
            get { return started.MyUnitId; }
        }

        public Team MyTeam
        {
            get { return (Team)started.MyTeam; }
        }

        public MatchSnapshotMessage LatestSnapshot
        {
            get { return buffer.Latest; }
        }

        /// <summary>Tướng của mình, đọc từ gói trạng thái mới nhất (None khi chưa có gói).</summary>
        public ChampionId MyChampion
        {
            get
            {
                if (buffer.Latest == null)
                {
                    return ChampionId.None;
                }
                foreach (UnitSnapshot unit in buffer.Latest.Units)
                {
                    if (unit.Id == started.MyUnitId)
                    {
                        return (ChampionId)unit.Variant;
                    }
                }
                return ChampionId.None;
            }
        }

        public static MatchView Create(RealtimeClient realtime, MatchHud hud, MatchStartedMessage started)
        {
            GameObject root = new GameObject("Match " + started.MatchId);
            MatchView view = root.AddComponent<MatchView>();
            view.realtime = realtime;
            view.hud = hud;
            view.started = started;
            view.BuildWorld();
            hud.Abilities.LevelUpRequested += view.CommandLevelUp;
            hud.Abilities.RecallRequested += view.CommandRecall;
            hud.Abilities.SpellHoverChanged += view.HandleSpellHover;
            hud.Abilities.ItemActivated += view.CommandUseItem;
            hud.Shop.BuyRequested += view.CommandBuy;
            hud.Shop.SellRequested += view.CommandSell;
            hud.Shop.UndoRequested += view.CommandUndoShop;
            hud.PracticeCommandRequested += view.HandlePracticeCommand;
            hud.Map.CameraPanRequested += view.HandleMinimapPan;
            hud.Map.MoveOrderRequested += view.HandleMinimapMoveOrder;
            hud.SetPracticeMode(started.IsPracticeMode);
            hud.Scores.SetLoadouts(started.Loadouts);
            view.telemetryHarness = new DebugTelemetryHarness(hud.Root, view.worldRoot);
            return view;
        }

        private void CommandRecall()
        {
            CommandSimple(CommandKind.Recall);
        }

        private string activeHoverKey = "";

        /// <summary>Shows or hides the 3D skill range indicator for the given slot key ("Q","W","E","R","").</summary>
        public void PreviewRange(string key)
        {
            HandleSpellHover(key);
        }

        private void HandleSpellHover(string key)
        {
            activeHoverKey = key ?? "";
            if (rangeIndicator == null)
            {
                return;
            }
            if (string.IsNullOrEmpty(activeHoverKey))
            {
                rangeIndicator.Hide();
                return;
            }

            ChampionId champ = MyChampion;
            if (champ == ChampionId.None) champ = ChampionId.LeeSin;
            ChampionStatsSnapshot myStats;
            bool hasStats = championStats.TryGetValue(started.MyUnitId, out myStats);
            byte recastMask = hasStats ? myStats.RecastMask : (byte)0;
            bool isYasuoDashingE = false;
            if (champ == ChampionId.Yasuo)
            {
                int lastCode;
                float lastTime;
                if (lastCastCodes.TryGetValue(started.MyUnitId, out lastCode)
                    && lastCastTimes.TryGetValue(started.MyUnitId, out lastTime)
                    && (lastCode % 10) == (int)AbilitySlot.E
                    && Time.time - lastTime <= YasuoKit.EDashSeconds)
                {
                    isYasuoDashingE = true;
                }
            }

            float range = 0f;
            bool skillshot = false;
            float halfWidth = 65f;

            if (key == "Q")
            {
                if (champ == ChampionId.Yasuo)
                {
                    if (isYasuoDashingE)
                    {
                        range = YasuoKit.QCircleRadius;
                        skillshot = false;
                    }
                    else
                    {
                        bool tornado = hasStats && myStats.WindStacks >= 2;
                        skillshot = true;
                        range = tornado ? YasuoKit.QTornadoRange : YasuoKit.QRange;
                        halfWidth = tornado ? YasuoKit.QTornadoHalfWidth : YasuoKit.QHalfWidth;
                    }
                }
                else if (champ == ChampionId.Zed)
                {
                    skillshot = true;
                    range = ZedKit.QRange;
                    halfWidth = ZedKit.QHalfWidth;
                }
                else
                {
                    bool qRecast = (recastMask & (1 << (int)AbilitySlot.Q)) != 0;
                    if (qRecast)
                    {
                        range = LeeSinKit.Q2MaxRange;
                        skillshot = false;
                    }
                    else
                    {
                        skillshot = true;
                        range = LeeSinKit.QRange;
                        halfWidth = LeeSinKit.QHalfWidth;
                    }
                }
            }
            else if (key == "W")
            {
                if (champ == ChampionId.Yasuo)
                {
                    int wRank = (hasStats && myStats.AbilityRanks != null && myStats.AbilityRanks.Length > 1 && myStats.AbilityRanks[1] > 0)
                        ? myStats.AbilityRanks[1] : 1;
                    range = YasuoKit.WDistance;
                    skillshot = true;
                    halfWidth = YasuoKit.WWidth[Mathf.Clamp(wRank - 1, 0, YasuoKit.WWidth.Length - 1)] * 0.5f;
                }
                else if (champ == ChampionId.Zed)
                {
                    bool wRecast = (recastMask & (1 << (int)AbilitySlot.W)) != 0;
                    if (wRecast)
                    {
                        range = ZedKit.WSwapMaxRange;
                        skillshot = false;
                    }
                    else
                    {
                        range = ZedKit.WRange;
                        skillshot = true;
                        halfWidth = 65f;
                    }
                }
                else
                {
                    bool wRecast = (recastMask & (1 << (int)AbilitySlot.W)) != 0;
                    range = wRecast ? 0f : LeeSinKit.WRange;
                }
            }
            else if (key == "E")
            {
                if (champ == ChampionId.Yasuo) { range = YasuoKit.ERange; }
                else if (champ == ChampionId.Zed) { range = ZedKit.ERadius; }
                else
                {
                    bool eRecast = (recastMask & (1 << (int)AbilitySlot.E)) != 0;
                    range = eRecast ? LeeSinKit.E2Radius : LeeSinKit.ERadius;
                }
            }
            else if (key == "R")
            {
                if (champ == ChampionId.Yasuo) { range = YasuoKit.RRange; }
                else if (champ == ChampionId.Zed) { range = ZedKit.RRange; }
                else { range = LeeSinKit.RRange; }
            }
            else if (key == "D" || key == "F")
            {
                SummonerSpell spell = MySpell(key == "D");
                if (spell == SummonerSpell.Flash) { range = LeeSinKit.FlashDistance; skillshot = true; halfWidth = 55f; }
                else if (spell == SummonerSpell.Ignite) { range = LeeSinKit.IgniteRange; }
                else if (spell == SummonerSpell.Heal) { range = SummonerKit.HealRange; }
            }
            else if (key == "M")
            {
                range = LeeSinKit.WardRange;
            }

            if (range > 0f)
            {
                rangeIndicator.Show(range, skillshot, halfWidth);
            }
            else
            {
                rangeIndicator.Hide();
            }
        }

        private void HandlePracticeCommand(CommandKind kind)
        {
            if (kind == CommandKind.PracticeSpawnDummy)
            {
                Vector2 target = new Vector2(MapLayout.Length * 0.5f, 0f);
                if (buffer.Latest != null)
                {
                    foreach (UnitSnapshot u in buffer.Latest.Units)
                    {
                        if (u.Id == started.MyUnitId)
                        {
                            float ahead = started.MyTeam == (byte)Team.Blue ? 320f : -320f;
                            target = new Vector2(u.X + ahead, u.Y);
                            break;
                        }
                    }
                }
                CommandAtPoint(CommandKind.PracticeSpawnDummy, target, 0);
                return;
            }
            if (kind == CommandKind.PracticeResetMatch || kind == CommandKind.PracticeClearDummies)
            {
                dummyDps.Clear();
            }
            CommandSimple(kind);
        }

        private float nextHeroBudgetUpdateTime;
        private readonly List<UnitView> heroBudgetScratch = new List<UnitView>(12);
        private readonly List<float> heroBudgetDistSq = new List<float>(12);

        /// <summary>
        /// Applies 24m offscreen distance culling to heroes &amp; minions (eliminates WASM CPU skinning + tris outside camera),
        /// caps realtime URP ShadowMap casters to at most 2 nearest heroes in crowded 5v5 matches (always including local hero),
        /// and switches secondary 5v5 heroes to SkinQuality.Bone2 + 60Hz stepped Legacy Animation while keeping
        /// 1-DrawCall ContactShadowBatcher active on 100% of visible units.
        /// </summary>
        private void UpdateHeroShadowAndSkinBudget()
        {
            float now = Time.unscaledTime;
            if (now < nextHeroBudgetUpdateTime)
            {
                return;
            }
            nextHeroBudgetUpdateTime = now + 0.12f;

            heroBudgetScratch.Clear();
            heroBudgetDistSq.Clear();

            Vector3 focusPos = Vector3.zero;
            bool hasFocus = false;
            if (hasMinimapPan)
            {
                focusPos = minimapPanFocus;
                hasFocus = true;
            }
            else if (views.TryGetValue(started.MyUnitId, out UnitView myHero) && myHero != null)
            {
                focusPos = myHero.transform.position;
                hasFocus = true;
            }

            const float CullRadiusSq = 24f * 24f;
            foreach (UnitView v in views.Values)
            {
                if (v == null)
                {
                    continue;
                }
                if (v.Kind == UnitKind.Champion)
                {
                    Vector3 p = v.transform.position;
                    float dx = p.x - focusPos.x;
                    float dz = p.z - focusPos.z;
                    float d2 = hasFocus ? (dx * dx + dz * dz) : 0f;
                    heroBudgetScratch.Add(v);
                    heroBudgetDistSq.Add(d2);
                }
                else if (v.Kind == UnitKind.Minion && hasFocus)
                {
                    Vector3 p = v.transform.position;
                    float dx = p.x - focusPos.x;
                    float dz = p.z - focusPos.z;
                    v.SetDistanceCulled((dx * dx + dz * dz) > CullRadiusSq);
                }
            }

            int heroCount = heroBudgetScratch.Count;
            if (heroCount == 0)
            {
                return;
            }

            bool crowdedMatch = heroCount > 3;
            int nearestOther = -1;
            float bestDist = 14f * 14f;

            if (crowdedMatch)
            {
                for (int i = 0; i < heroCount; i++)
                {
                    UnitView v = heroBudgetScratch[i];
                    if (v.UnitId == started.MyUnitId || !v.gameObject.activeInHierarchy)
                    {
                        continue;
                    }
                    float d2 = heroBudgetDistSq[i];
                    if (d2 < bestDist)
                    {
                        bestDist = d2;
                        nearestOther = i;
                    }
                }
            }

            for (int i = 0; i < heroCount; i++)
            {
                UnitView v = heroBudgetScratch[i];
                bool isLocal = v.UnitId == started.MyUnitId;
                bool culled = hasFocus && !isLocal && heroBudgetDistSq[i] > CullRadiusSq;
                v.SetDistanceCulled(culled);
                bool castRealtimeShadow = !culled && (!crowdedMatch || isLocal || i == nearestOther);
                bool useSteppedAnim = crowdedMatch && !isLocal;
                v.SetRealtimeShadowEnabled(castRealtimeShadow);
                v.SetSteppedAnimation(useSteppedAnim);
                v.SetSkinQuality((crowdedMatch && !isLocal) ? SkinQuality.Bone2 : SkinQuality.Bone4);
            }
        }

        private readonly Dictionary<int, int> attackSwingCounts = new Dictionary<int, int>();
        private readonly HashSet<long> tickCritPairs = new HashSet<long>();
        private readonly HashSet<long> tickMagicPairs = new HashSet<long>();
        private readonly HashSet<long> tickTruePairs = new HashSet<long>();
        private float lastTurretAggroWarningTime = -10f;

        private static long EventPairKey(int sourceId, int targetId)
        {
            return ((long)sourceId << 32) | (uint)targetId;
        }

        public void Receive(MatchSnapshotMessage snapshot)
        {
            buffer.Add(snapshot);
            tickCritPairs.Clear();
            tickMagicPairs.Clear();
            tickTruePairs.Clear();
            foreach (EventSnapshot simEvent in snapshot.Events)
            {
                if (simEvent.Kind == (byte)SimEventKind.CriticalStrike)
                {
                    tickCritPairs.Add(EventPairKey(simEvent.SourceId, simEvent.TargetId));
                }
                else if (simEvent.Kind == (byte)SimEventKind.MagicDamageHit)
                {
                    tickMagicPairs.Add(EventPairKey(simEvent.SourceId, simEvent.TargetId));
                }
                else if (simEvent.Kind == (byte)SimEventKind.TrueDamageHit)
                {
                    tickTruePairs.Add(EventPairKey(simEvent.SourceId, simEvent.TargetId));
                }
            }
            foreach (EventSnapshot simEvent in snapshot.Events)
            {
                PlayEvent(simEvent);
            }
        }

        /// <summary>
        /// Biến sự kiện của server thành hoạt ảnh và hiệu ứng. Đòn đánh: tướng đấm, lính chồm tới, đơn vị đánh xa bắn
        /// viên đạn sáng. Chiêu: mỗi chiêu một kiểu riêng (Q lóe tay và vệt lướt, W lốc xanh, E sóng dậm đất kèm bụi,
        /// R cú đá nổ cam rung màn hình). Hạ gục: tia lửa màu phe văng ra. Về nhà: cột sáng xanh tới khi xong hoặc bị hủy.
        /// Số sát thương, vàng nhận được chỉ hiện với những gì liên quan tới mình.
        /// </summary>
        private void PlayEvent(EventSnapshot simEvent)
        {
            UnitView source;
            views.TryGetValue(simEvent.SourceId, out source);
            UnitView target;
            views.TryGetValue(simEvent.TargetId, out target);
            bool mine = simEvent.SourceId == started.MyUnitId || simEvent.TargetId == started.MyUnitId;

            if (simEvent.Kind == (byte)SimEventKind.AttackStarted)
            {
                if (source != null)
                {
                    int swingIdx = 0;
                    attackSwingCounts.TryGetValue(simEvent.SourceId, out swingIdx);
                    swingIdx++;
                    attackSwingCounts[simEvent.SourceId] = swingIdx;

                    source.PlayAttack(swingIdx, false);
                    if (source.Kind == UnitKind.Champion)
                    {
                        Vector3 swingDir = target != null
                            ? (target.transform.position - source.transform.position)
                            : source.transform.forward;
                        float lastCastAt;
                        bool empowered = source.Champion == ChampionId.LeeSin
                            && lastCastTimes.TryGetValue(simEvent.SourceId, out lastCastAt)
                            && Time.time - lastCastAt <= LeeSinKit.FlurryDurationSeconds;
                        effects.WeaponSwing(source.Champion, source.transform.position, swingDir, swingIdx, empowered);
                        SoundCue castSfx = SoundCues.BasicAttackCast(source.Champion, swingIdx);
                        if (castSfx != null)
                        {
                            SoundBank.Play(castSfx, source.transform.position, 1f);
                        }
                    }
                    else if (source.IsRanged && target != null)
                    {
                        float flight = 0.30f;
                        if (source.Kind == UnitKind.Tower)
                        {
                            flight = 0.22f;
                            SoundBank.Play(SoundCues.TowerShot(), source.transform.position, 1f);
                            // Authentic League rule: NEVER draw a red target-lock laser on minions — only thin translucent laser when locking a Champion!
                            if (target.Kind == UnitKind.Champion)
                            {
                                source.SetTurretLaser(target.transform, 1.05f);
                            }
                            else
                            {
                                source.SetTurretLaser(null, 0f);
                            }
                            if (target.UnitId == started.MyUnitId)
                            {
                                myLastTurretAttackedTime = Time.unscaledTime;
                            }
                            if (target.UnitId == started.MyUnitId && Time.unscaledTime - lastTurretAggroWarningTime >= 2.2f)
                            {
                                lastTurretAggroWarningTime = Time.unscaledTime;
                                SoundBank.Play(SoundCues.TurretAggroWarning(), 1f);
                            }
                        }
                        else if (source.Kind == UnitKind.Minion)
                        {
                            flight = source.MinionType == MinionType.Cannon ? 0.28f : 0.32f;
                            SoundBank.Play(SoundCues.MinionAttackCast(source.MinionType, swingIdx), source.transform.position, 1f);
                        }
                        effects.RangedAttackBolt(source.Kind, source.MinionType, source.ShotOrigin, target.transform,
                            new Vector3(0f, target.HeadHeight * 0.5f, 0f), TeamColor(source), flight);
                    }
                    else if (source.Kind == UnitKind.Minion)
                    {
                        SoundBank.Play(SoundCues.MinionAttackCast(source.MinionType, swingIdx), source.transform.position, 1f);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.AttackLanded || simEvent.Kind == (byte)SimEventKind.AbilityHit)
            {
                if (target != null)
                {
                    target.FlashHit();
                    Vector3 chest = target.transform.position + new Vector3(0f, target.HeadHeight * 0.5f, 0f);
                    if (simEvent.Kind == (byte)SimEventKind.AbilityHit)
                    {
                        PlayAbilityImpact(simEvent.SourceId, target, chest);
                    }
                    else
                    {
                        int hitIdx = 0;
                        attackSwingCounts.TryGetValue(simEvent.SourceId, out hitIdx);
                        bool isCrit = tickCritPairs.Contains(EventPairKey(simEvent.SourceId, simEvent.TargetId));
                        if (source != null && source.Kind == UnitKind.Champion)
                        {
                            SoundCues.TargetMaterial mat = SoundCues.MaterialOf(target.Kind, target.MinionType, target.HasShield);
                            Vector3 impactPoint = chest;
                            if (MatchSimulation.IsStructure(target.Kind))
                            {
                                Vector3 towardAttacker = source.transform.position - target.transform.position;
                                towardAttacker.y = 0f;
                                if (towardAttacker.sqrMagnitude > 0.01f)
                                {
                                    impactPoint = target.transform.position + towardAttacker.normalized * 1.15f + new Vector3(0f, 1.45f, 0f);
                                }
                            }
                            if (!isCrit)
                            {
                                effects.WeaponImpact(source.Champion, impactPoint, target.transform.position, mat, hitIdx);
                                SoundBank.Play(SoundCues.BasicAttackHit(source.Champion, mat, hitIdx), target.transform.position, 1f);
                                if (mat == SoundCues.TargetMaterial.Shield)
                                {
                                    // Layer subtle weapon impact under the energy shield absorb sound
                                    SoundBank.Play(SoundCues.BasicAttackHit(source.Champion, SoundCues.TargetMaterial.Flesh, hitIdx), target.transform.position, 0.42f);
                                }
                            }
                        }
                        else if (source != null && source.Kind == UnitKind.Tower)
                        {
                            effects.NonChampionAttackImpact(UnitKind.Tower, MinionType.None, chest, TeamColor(source));
                            SoundBank.Play(SoundCues.TowerHit(), target.transform.position, 1f);
                        }
                        else if (source != null && source.Kind == UnitKind.Minion)
                        {
                            effects.NonChampionAttackImpact(UnitKind.Minion, source.MinionType, chest, TeamColor(source));
                            SoundBank.Play(SoundCues.MinionAttackHit(source.MinionType, hitIdx), target.transform.position, 1f);
                        }
                        else
                        {
                            effects.Shatter(chest, new Color(1f, 0.92f, 0.7f), 2, 2f);
                        }
                    }
                    // Sát thương bị khiên nuốt hết (làm tròn về 0) thì không hiện số 0.
                    // Avoid duplicate numbers when the same pair already emits CriticalStrike, MagicDamageHit, or TrueDamageHit this tick.
                    long pairKey = EventPairKey(simEvent.SourceId, simEvent.TargetId);
                    bool suppressedBySpecialFct = tickCritPairs.Contains(pairKey)
                        || (simEvent.Kind == (byte)SimEventKind.AbilityHit && (tickMagicPairs.Contains(pairKey) || tickTruePairs.Contains(pairKey)));
                    if (mine && mainCamera != null && !suppressedBySpecialFct && Mathf.RoundToInt(simEvent.Amount) > 0)
                    {
                        hud.ShowCombatText(target.transform.position + new Vector3(0f, target.HeadHeight + 0.15f, 0f), mainCamera,
                            Mathf.RoundToInt(simEvent.Amount).ToString(), MatchHud.FloatingTextKind.Physical, null, target.UnitId);
                    }
                    if (target.Kind == UnitKind.Dummy && !suppressedBySpecialFct && simEvent.Amount > 0.1f)
                    {
                        RecordDummyDamage(target.UnitId, simEvent.Amount);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.MagicDamageHit)
            {
                if (target != null && simEvent.Amount > 0.1f)
                {
                    if (target.Kind == UnitKind.Dummy)
                    {
                        RecordDummyDamage(target.UnitId, simEvent.Amount);
                    }
                    if (mine && mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                    {
                        hud.ShowCombatText(target.transform.position + new Vector3(0f, target.HeadHeight + 0.22f, 0f), mainCamera,
                            Mathf.RoundToInt(simEvent.Amount).ToString(), MatchHud.FloatingTextKind.Magic, null, target.UnitId);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.TrueDamageHit)
            {
                if (target != null && simEvent.Amount > 0.1f)
                {
                    if (target.Kind == UnitKind.Dummy)
                    {
                        RecordDummyDamage(target.UnitId, simEvent.Amount);
                    }
                    if (mine && mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                    {
                        hud.ShowCombatText(target.transform.position + new Vector3(0f, target.HeadHeight + 0.28f, 0f), mainCamera,
                            Mathf.RoundToInt(simEvent.Amount).ToString(), MatchHud.FloatingTextKind.True, null, target.UnitId);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.HealApplied)
            {
                if (source != null && simEvent.SourceId == started.MyUnitId && mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                {
                    hud.ShowCombatText(source.transform.position + new Vector3(0.35f, source.HeadHeight + 0.25f, 0f), mainCamera,
                        "+" + Mathf.RoundToInt(simEvent.Amount), MatchHud.FloatingTextKind.Heal);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.WardPlaced)
            {
                if (source != null)
                {
                    SoundBank.Play(SoundCues.WardPlace(), source.transform.position, VolumeFor(simEvent.TargetId));
                    UnitView wardView;
                    Vector3 pulsePos = (simEvent.TargetId != 0 && views.TryGetValue(simEvent.TargetId, out wardView))
                        ? wardView.transform.position
                        : source.transform.position;
                    effects.WardPlacedPulse(pulsePos, Mathf.RoundToInt(simEvent.Amount) == 2);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.AbilityCast)
            {
                if (source != null)
                {
                    int code = Mathf.RoundToInt(simEvent.Amount);
                    int slot = code % 10;
                    int variant = code / 10;
                    ChampionStatsSnapshot casterStats;
                    int windStacks = championStats.TryGetValue(simEvent.SourceId, out casterStats) ? casterStats.WindStacks : 0;
                    source.PlayCast(slot, variant, windStacks);
                    lastCastCodes[simEvent.SourceId] = code;
                    lastCastTimes[simEvent.SourceId] = Time.time;
                    PlayAbility(source, target, slot, variant);
                    // Yasuo E (Sweeping Blade): display per-target circular cooldown ring around dashed target's feet
                    if (source.Champion == ChampionId.Yasuo && slot == (int)AbilitySlot.E && target != null)
                    {
                        int eRank = (casterStats != null && casterStats.AbilityRanks != null && casterStats.AbilityRanks.Length > 2 && casterStats.AbilityRanks[2] > 0)
                            ? casterStats.AbilityRanks[2] : 1;
                        float lockSeconds = YasuoKit.EPerTargetSeconds[Mathf.Clamp(eRank - 1, 0, YasuoKit.EPerTargetSeconds.Length - 1)];
                        target.SetYasuoSweepCooldown(lockSeconds);
                    }
                    SoundBank.Play(SoundCues.AbilityCast(source.Champion, slot, variant), source.transform.position, 1f);
                    if (slot == 3 && simEvent.SourceId == started.MyUnitId && Time.unscaledTime - lastVoTime >= 5f)
                    {
                        SoundCue ultVo = SoundCues.ChampionCastRShout(source.Champion);
                        if (ultVo != null)
                        {
                            SoundBank.Play(ultVo, 0.95f);
                            lastVoTime = Time.unscaledTime;
                        }
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.RuneTriggered)
            {
                // Authentic League Rune/Keystone proc: dedicated Riot 384px VFX + 44.1 kHz Wwise SFX per rune
                RuneDefinition rune = RuneCatalog.Find(Mathf.RoundToInt(simEvent.Amount));
                if (source != null && rune != null)
                {
                    Color treeColor = RunePanel.TreeColor(rune.TreeId);
                    Vector3 feet = source.transform.position;
                    Vector3 targetFeet = target != null ? target.transform.position : feet;
                    effects.RuneProc(rune.Id, source.transform, feet, target != null ? target.transform : null, targetFeet, treeColor);

                    SoundCue runeSfx = SoundCues.RuneProc(rune.Id);
                    if (runeSfx != null)
                    {
                        Vector3 sfxPos = target != null ? targetFeet : feet;
                        SoundBank.Play(runeSfx, sfxPos, mine ? 1f : 0.72f);
                    }

                    if (rune.Row == 1 && simEvent.SourceId == started.MyUnitId && mainCamera != null)
                    {
                        hud.ShowCombatText(feet + new Vector3(-0.3f, source.HeadHeight + 0.75f, 0f), mainCamera,
                            rune.Name.ToUpperInvariant(), MatchHud.FloatingTextKind.Status, Color.Lerp(treeColor, Color.white, 0.42f));
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Shielded)
            {
                if (source != null)
                {
                    effects.Shield(source.transform, new Color(0.95f, 0.88f, 0.55f));
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Flashed)
            {
                // Hình tướng nhảy sang chỗ mới trễ khoảng 100 ms so với gói (hiển thị nội suy), nên hiệu ứng và tiếng đợi tới đúng lúc nhảy: xem ResolveFlash.
                if (source != null)
                {
                    RequestBlink(source.UnitId, BlinkStyle.Flash);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Ignited)
            {
                // Sự kiện này có SourceId là người bị thiêu và TargetId là người dùng phép (xem MatchSimulation.CastIgnite).
                PlayIgnite(source, target);
            }
            else if (simEvent.Kind == (byte)SimEventKind.Healed)
            {
                // SourceId là người dùng Hồi Máu, TargetId là đồng minh được hồi (0 nếu không có), Amount là lượng máu hồi cho người dùng.
                PlayHeal(source, target, simEvent.Amount);
            }
            else if (simEvent.Kind == (byte)SimEventKind.Airborne)
            {
                if (source != null)
                {
                    effects.Column(source.transform, new Color(1f, 0.6f, 0.2f), 0.45f);
                    effects.Shatter(source.transform.position + new Vector3(0f, 0.3f, 0f), new Color(0.8f, 0.65f, 0.45f), 8, 3f);
                    if (mine && mainCamera != null)
                    {
                        float statusY = source.Kind == UnitKind.Dummy ? (source.HeadHeight + 1.15f) : (source.HeadHeight + 0.72f);
                        hud.ShowCombatText(source.transform.position + new Vector3(0f, statusY, 0f), mainCamera,
                            "HẤT TUNG!", MatchHud.FloatingTextKind.Status, new Color(0.96f, 0.96f, 1f), source.UnitId);
                    }
                    if (simEvent.SourceId == started.MyUnitId)
                    {
                        Shake(0.35f, 0.25f);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Died)
            {
                if (source != null)
                {
                    Vector3 center = source.transform.position + new Vector3(0f, 0.8f, 0f);
                    // Only Champions & Towers emit death ring + shatter burst (prevents white 2D rings & glowing dots littering Mid Lane when minions die)
                    if (source.Kind == UnitKind.Champion || source.Kind == UnitKind.Tower)
                    {
                        effects.Ring(source.transform.position, 1.5f, new Color(0.5f, 0.5f, 0.5f));
                        effects.Shatter(center, TeamColor(source), 14, 3.2f);
                    }
                    StopRecall(source.UnitId);
                    StopBurnSound(source.UnitId);
                    if (source.UnitId == started.MyUnitId && GameConfigService.Current.fountainAndDeath.clearTargetFrameOnDeath)
                    {
                        selectedTargetId = 0;
                        hud.ShowTarget(null, null);
                    }
                }
                if (source != null && source.Kind == UnitKind.Champion)
                {
                    string killText = DescribeKill(simEvent);
                    ChampionId killerChamp = (target != null && target.Kind == UnitKind.Champion) ? target.Champion : source.Champion;
                    Color killAccent = source.Side == MyTeam ? RedTeam : new Color(0.18f, 0.78f, 0.92f);
                    hud.ShowEventBanner(killText, killerChamp, killAccent, 3.6f);
                    hud.PushKillFeed(killText, killAccent);
                    if (!firstBloodAnnounced)
                    {
                        firstBloodAnnounced = true;
                        SoundBank.Play(SoundCues.AnnouncerFirstBlood(), 1f);
                    }
                    else
                    {
                        SoundBank.Play(SoundCues.AnnouncerKill(), 1f);
                    }

                    if (source.UnitId == started.MyUnitId)
                    {
                        SoundCue deathVo = SoundCues.ChampionDeathVo(source.Champion);
                        if (deathVo != null)
                        {
                            SoundBank.Play(deathVo, 0.92f);
                            lastVoTime = Time.unscaledTime;
                        }
                    }
                    else if (simEvent.TargetId == started.MyUnitId && Time.unscaledTime - lastVoTime >= 5f)
                    {
                        SoundCue killVo = SoundCues.ChampionKillVo(MyChampion);
                        if (killVo != null)
                        {
                            SoundBank.Play(killVo, 0.95f);
                            lastVoTime = Time.unscaledTime;
                        }
                    }
                }
                else if (source != null && source.Kind == UnitKind.Tower)
                {
                    string sideText = source.Side == Team.Blue ? "phe Xanh" : "phe Đỏ";
                    string msg = "Trụ " + sideText + " đã bị phá hủy!";
                    ChampionId actor = (target != null && target.Kind == UnitKind.Champion) ? target.Champion : MyChampion;
                    hud.ShowEventBanner(msg, actor, new Color(0.95f, 0.76f, 0.25f), 3.8f);
                    SoundBank.Play(SoundCues.TowerDestroy(), source.transform.position, 1f);
                    SoundBank.Play(SoundCues.AnnouncerTurret(), 1f);
                    Shake(0.3f, 0.25f);
                }
                else if (source != null && source.Kind == UnitKind.Inhibitor)
                {
                    string sideText = source.Side == Team.Blue ? "phe Xanh" : "phe Đỏ";
                    string msg = "Nhà Lính " + sideText + " đã vỡ! Lính Siêu Cấp xuất trận!";
                    hud.ShowEventBanner(msg, MyChampion, new Color(0.85f, 0.42f, 1f), 4.0f);
                    SoundBank.Play(SoundCues.AnnouncerInhibitor(), 1f);
                    Shake(0.45f, 0.35f);
                }
                else if (source != null && source.Kind == UnitKind.Nexus)
                {
                    string sideText = source.Side == Team.Blue ? "phe Xanh" : "phe Đỏ";
                    hud.Announce("Nhà Chính Nexus " + sideText + " đã nổ tung!");
                    SoundBank.Play(SoundCues.KillAnnounce(), 1f);
                    Shake(0.6f, 0.5f);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.WaveSpawned)
            {
                if (!firstWaveAnnounced)
                {
                    firstWaveAnnounced = true;
                    hud.Announce("Lính đã xuất trận!");
                    SoundBank.Play(SoundCues.AnnouncerMinionsSpawn(), 1f);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Respawned)
            {
                if (source != null)
                {
                    // Clean, understated respawn ring at feet (removed chunky blue 2D pixel vertical column artifact)
                    effects.Ring(source.transform.position, 1.25f, TeamColor(source));
                    if (source.UnitId == started.MyUnitId)
                    {
                        lastRespawnSim = WorldScale.ToSimulation(source.transform.position);
                        hasMinimapPan = false;
                    }
                    if (source.Kind == UnitKind.Inhibitor)
                    {
                        string sideText = source.Side == Team.Blue ? "phe Xanh" : "phe Đỏ";
                        hud.Announce("Nhà Lính " + sideText + " đã hồi sinh!");
                        SoundBank.Play(SoundCues.AnnouncerInhibitorRespawn(), 1f);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.RecallStarted)
            {
                if (source != null)
                {
                    StopRecall(source.UnitId);
                    recallColumns[source.UnitId] = effects.Column(source.transform, new Color(0.35f, 0.65f, 1f), -1f);
                    recallSwirls[source.UnitId] = effects.Swirl(source.transform, new Color(0.45f, 0.75f, 1f), -1f);
                    SoundBank.Play(SoundCues.RecallStart(), source.transform.position, VolumeFor(source.UnitId));
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.RecallCancelled)
            {
                StopRecall(simEvent.SourceId);
            }
            else if (simEvent.Kind == (byte)SimEventKind.RecallCompleted)
            {
                StopRecall(simEvent.SourceId);
                if (source != null)
                {
                    effects.Burst(source.transform.position + new Vector3(0f, 1f, 0f), 2.4f, new Color(0.45f, 0.75f, 1f));
                    SoundBank.Play(SoundCues.RecallFinish(), source.transform.position, VolumeFor(source.UnitId));
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.LevelUp && simEvent.SourceId == started.MyUnitId)
            {
                if (source != null)
                {
                    // F8 bật: dùng pixel-art VfxSmith; thiếu asset hoặc F8 tắt thì giữ bộ hiệu ứng Riot như cũ.
                    bool pixelLevelUp = VfxSmithSheetLoader.Enabled && effects.PixelLevelUp(source.transform.position);
                    if (!pixelLevelUp)
                    {
                        effects.Ring(source.transform.position, 1.8f, new Color(0.5f, 0.9f, 1f));
                        effects.Column(source.transform, new Color(1f, 0.85f, 0.45f), 0.8f);
                        effects.Swirl(source.transform, new Color(1f, 0.85f, 0.45f), 0.9f);
                    }
                    SoundBank.Play(SoundCues.LevelUp(), 1f);
                    if (mainCamera != null)
                    {
                        hud.ShowCombatText(source.transform.position + new Vector3(0f, source.HeadHeight + 0.85f, 0f), mainCamera,
                            "LÊN CẤP!", MatchHud.FloatingTextKind.LevelUp, new Color(0.941f, 0.902f, 0.824f), source.UnitId);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.Blocked)
            {
                // Tường Gió chặn đạn: tia gió bung ra ở điểm trên tường gần người bắn nhất (xấp xỉ chỗ đạn chạm).
                UnitView wall = source;
                if (wall != null && target != null)
                {
                    Vector3 along = wall.WallAxis;
                    float offset = Mathf.Clamp(Vector3.Dot(target.transform.position - wall.transform.position, along), -wall.WallHalfWidth, wall.WallHalfWidth);
                    Vector3 blockPos = wall.transform.position + along * offset + new Vector3(0f, 1f, 0f);
                    effects.WindBlock(blockPos);
                    SoundCue blockSfx = SoundCues.AbilityImpact(ChampionId.Yasuo, 1, 0);
                    if (blockSfx != null) SoundBank.Play(blockSfx, blockPos, 0.85f);
                    if (mainCamera != null)
                    {
                        hud.ShowCombatText(blockPos + new Vector3(0f, 0.9f, 0f), mainCamera,
                            "CHẶN!", MatchHud.FloatingTextKind.Status, new Color(0.55f, 0.94f, 1f));
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.MarkDetonated)
            {
                // Dấu Ấn Tử Thần nổ: SourceId là nạn nhân, TargetId là Zed.
                if (source != null)
                {
                    effects.Detonation(source.transform.position, source.HeadHeight);
                    SoundCue popSfx = SoundCues.AbilityImpact(ChampionId.Zed, 3, 0);
                    if (popSfx != null) SoundBank.Play(popSfx, source.transform.position, 1f);
                    source.FlashHit();
                    if (mine && mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                    {
                        hud.ShowCombatText(source.transform.position + new Vector3(0f, source.HeadHeight + 0.65f, 0f), mainCamera,
                            Mathf.RoundToInt(simEvent.Amount) + "!", MatchHud.FloatingTextKind.Critical, null, source.UnitId);
                    }
                    if (source.UnitId == started.MyUnitId)
                    {
                        Shake(0.35f, 0.25f);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.GoldGained && simEvent.SourceId == started.MyUnitId)
            {
                if (source != null && mainCamera != null)
                {
                    SoundBank.Play(SoundCues.GoldCoin(), 0.72f);
                    hud.ShowCombatText(source.transform.position + new Vector3(0.45f, source.HeadHeight + 0.35f, 0f), mainCamera,
                        "+" + Mathf.RoundToInt(simEvent.Amount) + "g", MatchHud.FloatingTextKind.Gold);
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.CriticalStrike)
            {
                if (target != null)
                {
                    if (target.Kind == UnitKind.Dummy && simEvent.Amount > 0.1f)
                    {
                        RecordDummyDamage(target.UnitId, simEvent.Amount);
                    }
                    int hitIdx = 0;
                    attackSwingCounts.TryGetValue(simEvent.SourceId, out hitIdx);
                    ChampionId critChamp = source != null && source.Kind == UnitKind.Champion ? source.Champion : MyChampion;
                    SoundCues.TargetMaterial critMat = SoundCues.MaterialOf(target.Kind, target.MinionType, target.HasShield);
                    Vector3 chest = target.transform.position + new Vector3(0f, target.HeadHeight * 0.55f, 0f);
                    effects.WeaponCrit(critChamp, chest, target.transform.position, critMat, hitIdx);
                    if (source != null && source.Kind == UnitKind.Champion)
                    {
                        source.PlayAttack(hitIdx, true);
                    }
                    SoundBank.Play(SoundCues.CriticalStrike(critChamp, hitIdx), target.transform.position, 1f);
                    if (critMat == SoundCues.TargetMaterial.Shield)
                    {
                        SoundBank.Play(SoundCues.ShieldAbsorbHit(hitIdx), target.transform.position, 0.72f);
                    }
                    if (mine)
                    {
                        if (simEvent.SourceId == started.MyUnitId && Time.unscaledTime - lastCritVoTime >= 2.5f)
                        {
                            SoundCue critVo = SoundCues.ChampionCritShout(MyChampion);
                            if (critVo != null)
                            {
                                SoundBank.Play(critVo, 0.9f);
                                lastCritVoTime = Time.unscaledTime;
                            }
                        }
                        if (mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                        {
                            hud.ShowCombatText(target.transform.position + new Vector3(0.15f, target.HeadHeight + 0.55f, 0f), mainCamera,
                                Mathf.RoundToInt(simEvent.Amount) + "!", MatchHud.FloatingTextKind.Critical, null, target.UnitId);
                        }
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.PassiveProc)
            {
                if (source != null && source.Kind == UnitKind.Champion && source.Champion == ChampionId.Zed)
                {
                    source.PlayPassiveStrike();
                }
                if (target != null)
                {
                    effects.ZedPassiveImpact(target.transform.position, target.HeadHeight);
                    SoundBank.Play(SoundCues.ZedPassiveHit(), target.transform.position, 1f);
                    if (mine && mainCamera != null && Mathf.RoundToInt(simEvent.Amount) > 0)
                    {
                        hud.ShowCombatText(target.transform.position + new Vector3(-0.35f, target.HeadHeight + 0.65f, 0f), mainCamera,
                            Mathf.RoundToInt(simEvent.Amount).ToString(), MatchHud.FloatingTextKind.Magic, null, target.UnitId);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.ItemTriggered)
            {
                int itemId = simEvent.TargetId;
                if (itemId == 0 && simEvent.Amount < 0f && simEvent.SourceId == started.MyUnitId)
                {
                    SoundBank.Play(SoundCues.ShopUndo(), 1f);
                }
                else if (source != null)
                {
                    Color fxColor = new Color(0.95f, 0.78f, 0.28f);
                    string label = string.Empty;
                    if (itemId == 51) { fxColor = new Color(0.86f, 0.32f, 0.96f); label = "Bước Chân Bóng Ma!"; }
                    else if (itemId == 47 || itemId == 54) { fxColor = new Color(1f, 0.45f, 0.25f); label = "Bảo Hiểm Ma Pháp!"; }
                    else if (itemId == 52) { fxColor = new Color(1f, 0.82f, 0.32f); label = "Nguyệt Đao!"; }
                    else if (itemId == 56) { fxColor = new Color(0.68f, 0.35f, 0.95f); label = "Khiên Phép Hóa Giải!"; }
                    else if (itemId == 42 || itemId == 49) { fxColor = new Color(0.35f, 0.86f, 1f); label = "Kiếm Phép!"; }
                    else if (itemId == 27 || itemId == 50) { fxColor = new Color(1f, 0.52f, 0.22f); }

                    effects.Ring(source.transform.position, 1.5f, fxColor);
                    if (simEvent.SourceId == started.MyUnitId && !string.IsNullOrEmpty(label) && mainCamera != null)
                    {
                        hud.ShowFloatingText(source.transform.position + new Vector3(0f, source.HeadHeight + 0.7f, 0f), mainCamera, label, fxColor);
                    }
                }
            }
            else if (simEvent.Kind == (byte)SimEventKind.TurretPlateDestroyed)
            {
                if (target != null)
                {
                    effects.Ring(target.transform.position, 3.2f, new Color(1f, 0.84f, 0.25f));
                    effects.Shatter(target.transform.position + new Vector3(0f, 2f, 0f), new Color(1f, 0.84f, 0.25f), 14, 4.5f);
                }
                SoundBank.Play(SoundCues.TurretPlateBreak(), 1f);
                string plateMsg = "Phá vỡ Lớp Giáp Trụ! (+" + Mathf.RoundToInt(simEvent.Amount) + " vàng)";
                ChampionId breakerChamp = (source != null && source.Kind == UnitKind.Champion) ? source.Champion : MyChampion;
                // Display centered top-screen Hextech event ribbon with actor portrait (never crammed into top-right kill feed!)
                hud.ShowEventBanner(plateMsg, breakerChamp, new Color(0.98f, 0.82f, 0.28f), 3.6f);
            }
            else if (simEvent.Kind == (byte)SimEventKind.GuardianAngelRevive)
            {
                if (source != null)
                {
                    effects.Column(source.transform, new Color(1f, 0.92f, 0.55f), 2.5f);
                    effects.Swirl(source.transform, new Color(1f, 0.88f, 0.42f), 2.5f);
                }
                SoundBank.Play(SoundCues.KillAnnounce(), 1f);
                hud.Announce("Giáp Thiên Thần kích hoạt — Tái sinh!");
            }
            else if (simEvent.Kind == (byte)SimEventKind.Ping)
            {
                int encoded = simEvent.TargetId;
                float px = encoded / 10000;
                float py = (encoded % 10000) - 3000f;
                int pingKind = Mathf.Clamp(Mathf.RoundToInt(simEvent.Amount), 1, 4);
                Color pingColor = Minimap.PingColor(pingKind);
                Vector3 worldPos = WorldScale.ToWorld(px, py);
                worldPos.y = MidLaneProps3D.SampleGroundY(worldPos.x, worldPos.z);
                effects.Ring(worldPos, 2.4f, pingColor);
                effects.Burst(worldPos + new Vector3(0f, 1.4f, 0f), 1.6f, pingColor);
                hud.Map.AddPing(px, py, pingKind);
                SoundBank.Play(SoundCues.TacticalPing(pingKind), 1f);
                string pingLabel = pingKind == 2 ? "Cảnh báo nguy hiểm!" : (pingKind == 3 ? "Cần hỗ trợ!" : (pingKind == 4 ? "Kẻ địch đã biến mất!" : "Đang trên đường tới!"));
                if (mainCamera != null)
                {
                    hud.ShowFloatingText(worldPos + new Vector3(0f, 1.8f, 0f), mainCamera, pingLabel, pingColor);
                }
                hud.Announce("Ping: " + pingLabel);
            }
        }

        /// <summary>
        /// Hiệu ứng riêng từng chiêu, nhìn từ người dùng chiêu, chia theo tướng. variant là mã biến thể trong sự kiện: 0 là lần bấm thường,
        /// 1 là lần bấm hai của Lee Sin, lốc xoáy của Yasuo, hay đổi chỗ của Zed; 2 và 3 là Q quét tròn của Yasuo.
        /// </summary>
        private void PlayAbility(UnitView source, int slot, int variant)
        {
            PlayAbility(source, null, slot, variant);
        }

        private void PlayAbility(UnitView source, UnitView target, int slot, int variant)
        {
            if (source.Champion == ChampionId.Yasuo)
            {
                PlayYasuoAbility(source, target, slot, variant);
                return;
            }
            if (source.Champion == ChampionId.Zed)
            {
                PlayZedAbility(source, target, slot, variant);
                return;
            }
            PlayLeeSinAbility(source, target, slot, variant >= 1);
        }

        /// <summary>
        /// Yasuo: Q đâm là vệt trắng xanh dài theo hướng đâm, Q lốc xoáy có luồng gió ở tay (lốc bay do đạn vẽ), Q quét tròn là vòng gió quanh người;
        /// W là luồng gió ở tay (tường do đơn vị tường vẽ); E bùng gió ở chân lúc bắt đầu lướt (ảnh dư của đơn vị lo phần vệt); R dịch chuyển như Tốc Biến nhưng màu gió.
        /// </summary>
        private void PlayYasuoAbility(UnitView source, UnitView target, int slot, int variant)
        {
            Transform casterTf = source.transform;
            Color wind = new Color(0.78f, 0.95f, 1f);
            if (slot == (int)AbilitySlot.Q)
            {
                if (variant == 0)
                {
                    UnitView myView = null;
                    bool useLocalCastDir = started != null
                        && views.TryGetValue(started.MyUnitId, out myView)
                        && source == myView
                        && (Time.unscaledTime - lastAbilityCastAt) < 0.50f
                        && lastAbilityCastDir.sqrMagnitude > 0.001f;
                    Vector3 castDir = useLocalCastDir
                        ? lastAbilityCastDir
                        : (target != null ? (target.transform.position - casterTf.position) : casterTf.forward);
                    castDir.y = 0f;
                    if (castDir.sqrMagnitude < 0.0001f) castDir = casterTf.forward;
                    castDir.y = 0f;
                    if (castDir.sqrMagnitude < 0.0001f) castDir = Vector3.forward;
                    castDir.Normalize();
                    effects.CastCharge(casterTf, new Vector3(0.28f, 1.05f, 0.45f), wind, 0.09f, 0.85f);
                    effects.Schedule(0.05f, () =>
                    {
                        if (casterTf == null) return;
                        Vector3 f = useLocalCastDir
                            ? castDir
                            : (target != null ? (target.transform.position - casterTf.position) : castDir);
                        f.y = 0f;
                        if (f.sqrMagnitude < 0.0001f) f = castDir;
                        f.Normalize();
                        effects.Thrust(casterTf.position, f, WorldScale.ToMeters(YasuoKit.QRange), null);
                        effects.YasuoQ1GroundDust(casterTf.position, f, WorldScale.ToMeters(YasuoKit.QRange));
                        SoundBank.Play(SoundCues.YasuoSteelRing(variant), casterTf.position, 0.7f);
                        effects.Burst(casterTf.position + f * 0.95f + new Vector3(0f, 1.0f, 0f), 0.95f, wind);
                    });
                }
                else if (variant == 1)
                {
                    SoundBank.Play(SoundCues.YasuoQ3Shout(), casterTf.position, 0.92f);
                    SoundBank.Play(SoundCues.YasuoStorm(), casterTf.position, 0.8f);
                    effects.CastCharge(casterTf, new Vector3(0.2f, 1.05f, 0.5f), wind, 0.15f, 1.15f);
                    effects.Schedule(0.12f, () =>
                    {
                        if (casterTf == null) return;
                        Vector3 f = casterTf.forward;
                        effects.WeaponSwing(ChampionId.Yasuo, casterTf.position, f, 0, true);
                        effects.Burst(casterTf.position + f * 0.9f + new Vector3(0f, 1.05f, 0f), 1.55f, wind);
                        effects.Shatter(casterTf.position + f * 0.9f + new Vector3(0f, 1.05f, 0f), wind, 6, 3.2f);
                    });
                }
                else
                {
                    effects.WeaponSwing(ChampionId.Yasuo, casterTf.position, casterTf.forward, 0, true);
                    effects.WeaponSwing(ChampionId.Yasuo, casterTf.position, -casterTf.forward, 1, true);
                    effects.WindSweep(casterTf.position, WorldScale.ToMeters(YasuoKit.QCircleRadius));
                }
            }
            else if (slot == (int)AbilitySlot.W)
            {
                effects.CastCharge(casterTf, new Vector3(0f, 1.05f, 0.4f), wind, 0.10f, 1.0f);
                effects.Schedule(0.08f, () =>
                {
                    if (casterTf == null) return;
                    effects.YasuoWindWallLaunch(casterTf.position, casterTf.forward);
                });
            }
            else if (slot == (int)AbilitySlot.E)
            {
                effects.YasuoDashTrail(casterTf);
                effects.Burst(casterTf.position + new Vector3(0f, 0.6f, 0f), 1.0f, wind);
                effects.Shatter(casterTf.position + new Vector3(0f, 0.3f, 0f), wind, 5, 2.4f);
            }
            else
            {
                RequestBlink(source.UnitId, BlinkStyle.Wind);
                source.SuspendInAir(0.95f, 1.25f);
                Vector3 center = target != null ? target.transform.position : casterTf.position;
                effects.YasuoLastBreathChoreography(casterTf, center);
                if (source.UnitId == started.MyUnitId)
                {
                    Shake(0.28f, 0.25f);
                }
            }
        }

        /// <summary>
        /// Zed: Q có vòng tối nhỏ ở tay (phi tiêu do đạn vẽ); W lần đầu để đơn vị phân thân tự bật khói khi hiện ra, lần hai là đổi chỗ (dịch chuyển bóng tối);
        /// E là vòng quét đỏ thẫm quanh Zed và mọi phân thân; R lướt tới mục tiêu (dịch chuyển bóng tối), lần hai đổi chỗ với phân thân.
        /// </summary>
        private void PlayZedAbility(UnitView source, UnitView target, int slot, int variant)
        {
            Transform casterTf = source.transform;
            // Sampled directly from tools/ref_lol Zed E/W: #9E2C25 deep crimson + #632443 shadow violet
            Color shadowCrimson = new Color(0.62f, 0.17f, 0.15f);
            if (slot == (int)AbilitySlot.Q)
            {
                effects.CastCharge(casterTf, new Vector3(0f, 1.1f, 0.45f), shadowCrimson, 0.15f, 0.9f);
                List<Transform> shadowTfs = new List<Transform>();
                foreach (UnitView other in views.Values)
                {
                    if (other.Kind == UnitKind.Shadow && other.Side == source.Side)
                    {
                        other.PlayCast((int)AbilitySlot.Q, 0, 0);
                        effects.CastCharge(other.transform, new Vector3(0f, 1.1f, 0.45f), shadowCrimson, 0.15f, 0.85f);
                        shadowTfs.Add(other.transform);
                    }
                }
                effects.Schedule(0.13f, () =>
                {
                    if (casterTf != null)
                    {
                        effects.Burst(casterTf.position + casterTf.forward * 0.7f + new Vector3(0f, 1.05f, 0f), 1.1f, shadowCrimson);
                    }
                    foreach (Transform stf in shadowTfs)
                    {
                        if (stf != null)
                        {
                            effects.Burst(stf.position + stf.forward * 0.7f + new Vector3(0f, 1.05f, 0f), 0.95f, shadowCrimson);
                        }
                    }
                });
            }
            else if (slot == (int)AbilitySlot.E)
            {
                float radius = WorldScale.ToMeters(ZedKit.ERadius);
                List<Transform> spinUnits = new List<Transform> { casterTf };
                // Anticipation phase (0.06s) gathering dark crimson shadow around Zed & active Living Shadows
                effects.CastCharge(casterTf, new Vector3(0f, 0.85f, 0f), shadowCrimson, 0.08f, 0.95f);
                foreach (UnitView other in views.Values)
                {
                    if (other.Kind == UnitKind.Shadow && other.Side == source.Side)
                    {
                        other.PlayCast((int)AbilitySlot.E, 0, 0);
                        effects.CastCharge(other.transform, new Vector3(0f, 0.85f, 0f), shadowCrimson, 0.08f, 0.90f);
                        spinUnits.Add(other.transform);
                    }
                }
                effects.Schedule(0.06f, () =>
                {
                    for (int i = 0; i < spinUnits.Count; i++)
                    {
                        Transform tf = spinUnits[i];
                        if (tf == null) continue;
                        effects.ShadowSlash(tf.position, radius);
                    }
                });
                if (source.UnitId == started.MyUnitId)
                {
                    Shake(0.15f, 0.15f);
                }
            }
            else if (slot == (int)AbilitySlot.W)
            {
                if (variant >= 1)
                {
                    RequestBlink(source.UnitId, BlinkStyle.Shadow);
                    effects.ShadowPuff(casterTf.position, source.HeadHeight);
                }
                else
                {
                    effects.CastCharge(casterTf, new Vector3(0f, 1.1f, 0.55f), shadowCrimson, 0.16f, 1.05f);
                }
            }
            else
            {
                RequestBlink(source.UnitId, BlinkStyle.Shadow);
                if (variant == 0)
                {
                    source.DelayAppear(0.24f);
                    Vector3 targetFeet = target != null ? target.transform.position : casterTf.position;
                    float targetH = target != null ? target.HeadHeight : 1.9f;
                    effects.ZedRConvergence(targetFeet, targetH);
                    if (source.UnitId == started.MyUnitId)
                    {
                        Shake(0.24f, 0.22f);
                    }
                }
                else
                {
                    effects.ShadowPuff(casterTf.position, source.HeadHeight);
                }
            }
        }

        /// <summary>Hiệu ứng riêng từng chiêu của Lee Sin, nhìn từ người dùng chiêu.</summary>
        private void PlayLeeSinAbility(UnitView source, UnitView target, int slot, bool secondCast)
        {
            Transform casterTf = source.transform;
            if (slot == (int)AbilitySlot.Q)
            {
                if (secondCast)
                {
                    effects.LeeSinQ2Dash(casterTf);
                    effects.Schedule(0.30f, () =>
                    {
                        if (casterTf == null) return;
                        effects.LeeSinQ2LandWave(casterTf.position);
                        SoundBank.Play(SoundCues.LeeSinQuake(), casterTf.position, 0.55f);
                    });
                    effects.Burst(casterTf.position + new Vector3(0f, 1.15f, 0f), 1.4f, SonicWaveColor);
                    effects.Shatter(casterTf.position + new Vector3(0f, 0.35f, 0f), SonicWaveColor, 5, 2.5f);
                }
                else
                {
                    effects.CastCharge(casterTf, new Vector3(0f, 1.15f, 0.50f), SonicWaveColor, 0.16f, 1.05f);
                    SoundBank.Play(SoundCues.LeeSinChi(), casterTf.position, 0.8f);
                    effects.Schedule(0.13f, () =>
                    {
                        if (casterTf == null) return;
                        Vector3 palm = casterTf.position + casterTf.forward * 0.85f + new Vector3(0f, 1.12f, 0f);
                        effects.Burst(palm, 1.05f, new Color(0.85f, 0.97f, 1f));
                        effects.Shatter(palm, SonicWaveColor, 4, 2.6f);
                    });
                }
            }
            else if (slot == (int)AbilitySlot.W)
            {
                if (secondCast)
                {
                    Color iron = new Color(1f, 0.60f, 0.18f);
                    effects.LeeSinW2FootRing(casterTf, LeeSinKit.W2Seconds);
                    effects.Shatter(casterTf.position + new Vector3(0f, 0.35f, 0f), iron, 4, 2.0f);
                }
                else
                {
                    effects.Shield(casterTf, new Color(0.35f, 0.88f, 0.82f));
                }
            }
            else if (slot == (int)AbilitySlot.E)
            {
                float radius = WorldScale.ToMeters(LeeSinKit.ERadius);
                if (secondCast)
                {
                    effects.Schedule(0.06f, () =>
                    {
                        if (casterTf == null) return;
                        Vector3 origin = casterTf.position;
                        effects.LeeSinCrippleMark(casterTf, radius * 0.90f);
                        foreach (UnitView v in views.Values)
                        {
                            if (v != null && v.Side != source.Side && (v.Kind == UnitKind.Champion || v.Kind == UnitKind.Dummy || v.Kind == UnitKind.Minion)
                                && Vector3.Distance(origin, v.transform.position) <= radius * 1.15f)
                            {
                                effects.LeeSinCrippleBeam(origin, v.transform.position);
                                effects.LeeSinCrippleMark(v.transform, 1.12f);
                            }
                        }
                    });
                }
                else
                {
                    effects.CastCharge(casterTf, new Vector3(0f, 1.40f, 0.35f), new Color(1f, 0.78f, 0.28f), 0.14f, 1.05f);
                    bool isMine = source.UnitId == started.MyUnitId;
                    effects.Schedule(0.14f, () =>
                    {
                        if (casterTf == null) return;
                        Vector3 slamFeet = casterTf.position;
                        effects.LeeSinDragonTempest(slamFeet, radius);
                        effects.Shatter(slamFeet + new Vector3(0f, 0.22f, 0f), new Color(0.75f, 0.56f, 0.34f), 6, 2.6f);
                        if (isMine)
                        {
                            Shake(0.15f, 0.15f);
                        }
                    });
                }
            }
            else if (slot == (int)AbilitySlot.R)
            {
                effects.CastCharge(casterTf, new Vector3(0f, 0.95f, 0.45f), new Color(1f, 0.56f, 0.14f), 0.12f, 1.10f);
                bool isMine = source.UnitId == started.MyUnitId;
                UnitView kickTarget = target;
                effects.Schedule(0.11f, () =>
                {
                    if (casterTf == null) return;
                    Vector3 kickFeet = casterTf.position;
                    Vector3 dir = kickTarget != null ? (kickTarget.transform.position - kickFeet) : casterTf.forward;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) dir = casterTf.forward;
                    dir.Normalize();
                    Vector3? hitPos = kickTarget != null ? (Vector3?)kickTarget.transform.position : null;
                    effects.LeeSinKickShockwave(kickFeet, dir, hitPos);
                    effects.Shatter((hitPos ?? (kickFeet + dir * 1.15f)) + new Vector3(0f, 1.05f, 0f), new Color(1f, 0.72f, 0.26f), 8, 3.8f);
                    if (isMine)
                    {
                        Shake(0.36f, 0.26f);
                    }
                });
            }
        }

        /// <summary>Chiêu gần nhất mỗi tướng vừa dùng và lúc dùng, để chọn hiệu ứng va chạm đúng chiêu khi có sự kiện trúng.</summary>
        private readonly Dictionary<int, int> lastCastCodes = new Dictionary<int, int>();
        private readonly Dictionary<int, float> lastCastTimes = new Dictionary<int, float>();

        /// <summary>Dấu Q đang hiện trên đầu từng mục tiêu và vòng xoay sát đất, theo mã đơn vị.</summary>
        private readonly Dictionary<int, GameObject> qMarks = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> qMarkRings = new Dictionary<int, GameObject>();

        private const float CastToHitWindowSeconds = 1.2f;

        /// <summary>
        /// Hiệu ứng va chạm riêng từng chiêu: Q là sóng âm xanh lam và để lại dấu trên đầu, Q lần hai nổ ra rồi gỡ dấu,
        /// E là chấn động mặt đất, R là cú đá lớn đỏ cam kèm rung màn hình cho người trúng.
        /// </summary>
        private void PlayAbilityImpact(int casterId, UnitView target, Vector3 chest)
        {
            int code = -1;
            float castTime;
            if (lastCastTimes.TryGetValue(casterId, out castTime) && Time.time - castTime <= CastToHitWindowSeconds)
            {
                code = lastCastCodes[casterId];
            }
            int slot = -1;
            if (code >= 0)
            {
                slot = code % 10;
            }
            bool secondCast = code >= 10;
            UnitView caster;
            views.TryGetValue(casterId, out caster);
            if (caster != null && caster.Kind == UnitKind.Champion)
            {
                SoundCue hitSfx = SoundCues.AbilityImpact(caster.Champion, slot, secondCast ? 1 : 0);
                if (hitSfx != null)
                {
                    SoundBank.Play(hitSfx, target.transform.position, 1f);
                }
            }
            if (caster != null && caster.Champion == ChampionId.Yasuo)
            {
                PlayYasuoImpact(target, chest, slot, caster.transform.position);
                return;
            }
            if (caster != null && caster.Champion == ChampionId.Zed)
            {
                PlayZedImpact(target, chest, slot);
                return;
            }
            Vector3 feet = target.transform.position;
            Color sonic = SonicWaveColor;

            if (slot == (int)AbilitySlot.Q && !secondCast)
            {
                effects.Burst(chest, 1.0f, sonic);
                effects.Shatter(chest, sonic, 4, 2.6f);
                RemoveQMark(target.UnitId);
                // Compact authentic Lee Sin Q1 Spirit Eye mark right above target's head (never giant/oversized at screen top!)
                qMarks[target.UnitId] = effects.Mark(target.transform, target.HeadHeight, sonic, LeeSinKit.QMarkSeconds);
                qMarkRings[target.UnitId] = effects.SonicMarkGroundRing(target.transform, LeeSinKit.QMarkSeconds);
                SoundBank.Play(SoundCues.LeeSinSonicPulse(), target.transform.position, 0.8f);
                effects.LeeSinQMarkPulse(target.transform.position);
                int markedId = target.UnitId;
                Transform markedTf = target.transform;
                for (int pulse = 1; pulse <= 2; pulse++)
                {
                    effects.Schedule(pulse * 0.5f, () =>
                    {
                        if (markedTf != null && qMarks.ContainsKey(markedId))
                        {
                            effects.LeeSinQMarkPulse(markedTf.position);
                        }
                    });
                }
            }
            else if (slot == (int)AbilitySlot.Q)
            {
                RemoveQMark(target.UnitId);
                effects.Burst(chest, 1.6f, new Color(1f, 0.82f, 0.45f));
                effects.Shatter(chest, new Color(1f, 0.80f, 0.40f), 8, 3.2f);
            }
            else if (slot == (int)AbilitySlot.E)
            {
                if (secondCast)
                {
                    effects.LeeSinCrippleMark(target.transform, 1.25f);
                }
                else
                {
                    effects.Burst(chest, 1.1f, new Color(0.95f, 0.75f, 0.4f));
                    effects.Shatter(feet + new Vector3(0f, 0.2f, 0f), new Color(0.85f, 0.62f, 0.32f), 6, 2.8f);
                }
            }
            else if (slot == (int)AbilitySlot.R)
            {
                effects.Burst(chest, 2.4f, new Color(1f, 0.5f, 0.15f));
                effects.Ring(feet, 2.2f, new Color(1f, 0.45f, 0.15f));
                effects.Shatter(chest, new Color(1f, 0.55f, 0.2f), 14, 4.5f);
                if (target.UnitId == started.MyUnitId)
                {
                    Shake(0.4f, 0.3f);
                }
            }
            else
            {
                effects.Burst(chest, 1.4f, new Color(1f, 0.75f, 0.3f));
                effects.Shatter(chest, new Color(1f, 0.7f, 0.3f), 6, 3f);
            }
        }

        /// <summary>Va chạm của chiêu Yasuo lên mục tiêu: Q1/Q2 có vết chém + tóe máu đỏ thẫm chuẩn LMHT, E bung tia gió, R bùng lớn hơn kèm rung màn hình.</summary>
        private void PlayYasuoImpact(UnitView target, Vector3 chest, int slot, Vector3 casterPosition)
        {
            Color wind = new Color(0.78f, 0.95f, 1f);
            if (slot == (int)AbilitySlot.R)
            {
                if (!effects.GameEffect("yasuo_r", target.transform.position, target.transform, 1f))
                {
                    effects.Burst(chest, 2.4f, wind);
                }
                effects.Ring(target.transform.position, 2f, wind);
                effects.Shatter(chest, wind, 12, 4f);
                if (target.UnitId == started.MyUnitId)
                {
                    Shake(0.35f, 0.25f);
                }
                return;
            }
            if (slot == (int)AbilitySlot.Q)
            {
                Vector3 thrust = target.transform.position - casterPosition;
                thrust.y = 0f;
                effects.YasuoBloodSlashImpact(chest, target.transform.position, thrust.normalized);
                effects.Shatter(chest, wind, 4, 2.6f);
                return;
            }
            effects.Burst(chest, 1.2f, wind);
            effects.Shatter(chest, wind, 6, 3f);
        }

        /// <summary>Va chạm của chiêu Zed lên mục tiêu: tia lửa đỏ thẫm (Q nhỏ, E rộng hơn).</summary>
        private readonly Dictionary<int, float> zedQLastHitAt = new Dictionary<int, float>();

        private void PlayZedImpact(UnitView target, Vector3 chest, int slot)
        {
            // Zed Q: bản thể và phân thân cùng trúng một mục tiêu trong 0,35 giây thì có thêm cộng hưởng đỏ sẫm và tiếng kim loại đanh.
            if (slot == (int)AbilitySlot.Q)
            {
                float previousHit;
                if (zedQLastHitAt.TryGetValue(target.UnitId, out previousHit) && Time.time - previousHit <= 0.35f)
                {
                    effects.ZedQResonance(target.transform.position);
                    SoundBank.Play(SoundCues.ZedResonance(), target.transform.position, 0.9f);
                }
                zedQLastHitAt[target.UnitId] = Time.time;
            }
            Color red = new Color(0.86f, 0.14f, 0.2f);
            if (slot == (int)AbilitySlot.E)
            {
                effects.Shatter(chest, red, 8, 3.4f);
                return;
            }
            if (slot == (int)AbilitySlot.R)
            {
                effects.GameEffect("zed_r", target.transform.position, target.transform, 1f);
            }
            effects.Burst(chest, 1.1f, red);
            effects.Shatter(chest, red, 6, 3f);
        }

        private void RemoveQMark(int unitId)
        {
            GameObject mark;
            if (qMarks.TryGetValue(unitId, out mark))
            {
                effects.Stop(mark);
                qMarks.Remove(unitId);
            }
            GameObject ring;
            if (qMarkRings.TryGetValue(unitId, out ring))
            {
                effects.Stop(ring);
                qMarkRings.Remove(unitId);
            }
        }

        // ----- Phép bổ trợ -----

        /// <summary>Kiểu dịch chuyển tức thời, quyết định màu hiệu ứng: Tốc Biến vàng chói, Trăng Trối của Yasuo trắng xanh gió, các lần lướt và đổi chỗ của Zed đỏ tím bóng tối.</summary>
        private enum BlinkStyle
        {
            Flash = 0,
            Wind = 1,
            Shadow = 2
        }

        /// <summary>Một lần dịch chuyển tức thời đã nhận sự kiện mà hình chưa nhảy: lúc nhận và kiểu.</summary>
        private sealed class PendingBlink
        {
            public float RequestedAt;
            public BlinkStyle Style;
        }

        /// <summary>Đơn vị đã dịch chuyển tức thời mà hình chưa nhảy sang chỗ mới, theo mã đơn vị.</summary>
        private readonly Dictionary<int, PendingBlink> pendingBlinks = new Dictionary<int, PendingBlink>();

        /// <summary>Hình đơn vị dời xa hơn mức này (mét) trong một khung là đã nhảy dịch chuyển; lướt nhanh của chiêu chỉ dời cỡ ba mươi phân mỗi khung.</summary>
        private const float FlashJumpMeters = 0.8f;

        /// <summary>Quá thời gian này (giây) mà hình chưa nhảy (dịch chuyển sát tường chỉ dời rất ngắn) thì chạy hiệu ứng tại chỗ.</summary>
        private const float FlashWaitSeconds = 0.6f;

        private void RequestBlink(int unitId, BlinkStyle style)
        {
            PendingBlink blink = new PendingBlink();
            blink.RequestedAt = Time.time;
            blink.Style = style;
            pendingBlinks[unitId] = blink;
        }

        /// <summary>Thời gian quả cầu lửa Thiêu Đốt bay tới mục tiêu.</summary>
        private const float IgniteFlightSeconds = 0.14f;

        private static readonly Color IgniteColor = new Color(1f, 0.5f, 0.1f);

        /// <summary>
        /// Dịch chuyển tức thời (Tốc Biến, Trăng Trối, lướt và đổi chỗ của Zed): hình đơn vị nhảy sang chỗ mới trong đúng một nhịp nội suy, nên bắt khoảnh khắc nhảy
        /// (dời hơn <see cref="FlashJumpMeters"/> trong một khung) rồi mới chạy hiệu ứng đi, đến và tiếng. Hết <see cref="FlashWaitSeconds"/> mà chưa thấy nhảy thì chạy tại chỗ.
        /// </summary>
        private void ResolveBlink(UnitView view, Vector3 shownBefore)
        {
            PendingBlink blink;
            if (!pendingBlinks.TryGetValue(view.UnitId, out blink))
            {
                return;
            }
            Vector3 shownNow = view.transform.position;
            bool jumped = Vector3.Distance(shownBefore, shownNow) >= FlashJumpMeters;
            if (!jumped && Time.time - blink.RequestedAt < FlashWaitSeconds)
            {
                return;
            }
            pendingBlinks.Remove(view.UnitId);
            PlayBlink(view, shownBefore, shownNow, blink.Style);
        }

        /// <summary>
        /// Hoạt ảnh dịch chuyển: bóng đơn sắc đứng lại nơi cũ cùng đĩa sáng nháy và vòng sóng, tướng hiện ra nơi mới lóe trắng rồi tan, vệt chấm sáng nối hai nơi.
        /// Tốc Biến kèm tiếng; đổi chỗ của Zed để lại làn khói bóng nơi cũ.
        /// </summary>
        private void PlayBlink(UnitView view, Vector3 from, Vector3 to, BlinkStyle style)
        {
            Color core = new Color(1f, 0.84f, 0.2f);
            Color accent = new Color(1f, 0.95f, 0.62f);
            if (style == BlinkStyle.Wind)
            {
                core = new Color(0.85f, 0.97f, 1f);
                accent = new Color(0.55f, 0.85f, 1f);
            }
            else if (style == BlinkStyle.Shadow)
            {
                core = new Color(0.86f, 0.14f, 0.2f);
                accent = new Color(0.36f, 0.16f, 0.5f);
            }
            if (view.Rig != null)
            {
                effects.BlinkDeparture(view.Rig.Body.CurrentFrame, from - PixelView.Up * view.Rig.Body.PivotMeters, view.HeadHeight, core, accent);
            }
            effects.BlinkArrival(from, to, view.HeadHeight, core, accent);
            if (style == BlinkStyle.Shadow)
            {
                effects.ShadowPuff(from, view.HeadHeight);
            }
            view.Materialize();
            if (style == BlinkStyle.Flash)
            {
                SoundBank.Play(SoundCues.Flash(), to, VolumeFor(view.UnitId));
            }
        }

        /// <summary>
        /// Thiêu Đốt: người dùng phép tung quả cầu lửa vào người bị thiêu, tới nơi thì nổ lửa; lửa bám thân do <see cref="UnitView.SetStatus"/> tự bật
        /// theo cờ cháy của gói trạng thái. Tiếng đi theo ba pha: va chạm lớn lúc quả cầu trúng tướng địch, tiếng lửa cháy liên tục bám theo người bị thiêu,
        /// rồi nhỏ dần ở cuối cho tiếng lửa lụi (xem <see cref="StartBurnSound"/>).
        /// </summary>
        private void PlayIgnite(UnitView victim, UnitView caster)
        {
            if (victim == null)
            {
                return;
            }
            if (caster != null)
            {
                Vector3 hand = caster.transform.position + new Vector3(0f, caster.HeadHeight * 0.55f, 0f);
                effects.Burst(hand, 1f, IgniteColor);
                effects.Fireball(hand, victim.transform, new Vector3(0f, victim.HeadHeight * 0.5f, 0f), IgniteFlightSeconds);
                caster.PlayCast();
            }
            float volume = 0.85f;
            if (victim.UnitId == started.MyUnitId || (caster != null && caster.UnitId == started.MyUnitId))
            {
                volume = 1f;
            }
            StartCoroutine(PlayIgniteImpact(victim, volume));
        }

        private IEnumerator PlayIgniteImpact(UnitView victim, float volume)
        {
            yield return new WaitForSeconds(IgniteFlightSeconds);
            if (victim != null)
            {
                effects.IgniteImpact(victim.transform.position, victim.HeadHeight);
                victim.FlashHit();
                SoundBank.Play(SoundCues.IgniteImpact(), victim.transform.position, volume);
                StartBurnSound(victim);
            }
        }

        /// <summary>
        /// Hồi Máu: quầng sáng xanh lục trong và sạch bốc lên quanh người dùng phép và đồng minh được hồi (nếu có), tiếng chuông trong tại chỗ người dùng,
        /// và con số máu hồi nổi lên màu xanh lục nhạt trên đầu tướng của mình.
        /// </summary>
        private void PlayHeal(UnitView caster, UnitView ally, float amount)
        {
            if (caster != null)
            {
                effects.Heal(caster.transform, caster.HeadHeight);
                caster.PlayCast();
                SoundBank.Play(SoundCues.Heal(), caster.transform.position, VolumeFor(caster.UnitId));
                if (caster.UnitId == started.MyUnitId && mainCamera != null)
                {
                    hud.ShowCombatText(caster.transform.position + new Vector3(0.25f, caster.HeadHeight + 0.25f, 0f), mainCamera,
                        "+" + Mathf.RoundToInt(amount), MatchHud.FloatingTextKind.Heal);
                }
            }
            if (ally != null)
            {
                effects.Heal(ally.transform, ally.HeadHeight);
                if (ally.UnitId == started.MyUnitId && mainCamera != null)
                {
                    hud.ShowCombatText(ally.transform.position + new Vector3(0.25f, ally.HeadHeight + 0.25f, 0f), mainCamera,
                        "+" + Mathf.RoundToInt(amount), MatchHud.FloatingTextKind.Heal);
                }
            }
        }

        /// <summary>Tiếng lửa cháy đang phát trên một người bị thiêu: tay cầm để tắt sớm và lúc bắt đầu để chừa thời gian chờ gói trạng thái cập nhật cờ cháy.</summary>
        private sealed class BurnSound
        {
            public SoundBank.Handle Handle;
            public float StartedAt;
        }

        private readonly Dictionary<int, BurnSound> burnSounds = new Dictionary<int, BurnSound>();

        /// <summary>Hình đơn vị hiển thị chậm vài chục mili giây so với gói, nên chừng này giây đầu chưa tin vào cờ cháy đã tắt.</summary>
        private const float BurnSoundGraceSeconds = 0.8f;

        private void StartBurnSound(UnitView victim)
        {
            StopBurnSound(victim.UnitId);
            SoundBank.Handle handle = SoundBank.PlayLoop(SoundCues.IgniteBurn(), victim.transform, SoundCues.IgniteSeconds,
                SoundCues.IgniteBurnFadeIn, SoundCues.IgniteBurnFadeOut);
            if (handle != null)
            {
                BurnSound sound = new BurnSound();
                sound.Handle = handle;
                sound.StartedAt = Time.time;
                burnSounds[victim.UnitId] = sound;
            }
        }

        private void StopBurnSound(int unitId)
        {
            BurnSound sound;
            if (burnSounds.TryGetValue(unitId, out sound))
            {
                SoundBank.Stop(sound.Handle);
                burnSounds.Remove(unitId);
            }
        }

        /// <summary>Hết cháy sớm (bị tẩy, hồi sinh, hạ gục) thì tắt tiếng lửa; cháy hết hạn tự nhỏ dần rồi tắt nên không cần xử lý ở đây.</summary>
        private void StopBurnSoundIfExtinguished(int unitId, byte statusFlags)
        {
            BurnSound sound;
            if (!burnSounds.TryGetValue(unitId, out sound))
            {
                return;
            }
            if ((statusFlags & 8) == 0 && Time.time - sound.StartedAt > BurnSoundGraceSeconds)
            {
                StopBurnSound(unitId);
            }
        }

        private void UpdateRangeIndicator()
        {
            if (rangeIndicator == null)
            {
                return;
            }
            UnitView mine;
            if (!views.TryGetValue(started.MyUnitId, out mine))
            {
                return;
            }
            Vector3 aimDir = mine.transform.forward;
            Mouse mouse = Mouse.current;
            if (mouse != null && mainCamera != null)
            {
                Vector2 aimSim;
                if (TryGetGroundPoint(mouse.position.ReadValue(), out aimSim))
                {
                    Vector3 aimWorld = WorldScale.ToWorld(aimSim.x, aimSim.y);
                    Vector3 diff = aimWorld - mine.transform.position;
                    diff.y = 0f;
                    if (diff.sqrMagnitude > 0.04f)
                    {
                        aimDir = diff.normalized;
                    }
                }
            }
            rangeIndicator.UpdatePose(mine.transform.position, aimDir);
        }

        /// <summary>
        /// Places the spatial audio listener at the camera center ground focus (authentic League camera-centric mixing),
        /// falling back to the local champion position when the camera ray does not intersect the ground plane.
        /// </summary>
        private void UpdateListener()
        {
            SoundBank.ListenerRight = PixelView.Right;
            if (mainCamera != null)
            {
                Ray centerRay = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
                float hitDist;
                if (groundPlane.Raycast(centerRay, out hitDist))
                {
                    SoundBank.ListenerPosition = centerRay.GetPoint(hitDist);
                    return;
                }
            }
            UnitView mine;
            if (views.TryGetValue(started.MyUnitId, out mine))
            {
                SoundBank.ListenerPosition = mine.transform.position;
            }
        }

        /// <summary>Độ to của tiếng theo người gây ra: của mình thì to hết cỡ, của người khác nhỏ bớt.</summary>
        private float VolumeFor(int unitId)
        {
            if (unitId == started.MyUnitId)
            {
                return 1f;
            }
            return 0.7f;
        }

        private readonly Dictionary<int, GameObject> recallColumns = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> recallSwirls = new Dictionary<int, GameObject>();

        private void StopRecall(int unitId)
        {
            GameObject column;
            if (recallColumns.TryGetValue(unitId, out column))
            {
                effects.Stop(column);
                recallColumns.Remove(unitId);
            }
            GameObject swirl;
            if (recallSwirls.TryGetValue(unitId, out swirl))
            {
                effects.Stop(swirl);
                recallSwirls.Remove(unitId);
            }
        }

        /// <summary>
        /// Chỉ để kiểm thử ngầm: dựng sẵn vòng xoáy gió quanh chân và một đạn trăng khuyết phía trước tướng của mình (dọc hướng đường giữa
        /// về phía đối thủ), giữ 6 giây để chụp ảnh mà không phải canh thời điểm.
        /// </summary>
        public void ShowEffectsDemo()
        {
            UnitView mine;
            if (started == null || !views.TryGetValue(started.MyUnitId, out mine))
            {
                return;
            }
            Vector3 ahead = WorldScale.ToWorld(100f, 0f) - WorldScale.ToWorld(0f, 0f);
            if (MyTeam == Team.Red)
            {
                ahead = -ahead;
            }
            Vector3 feet = mine.transform.position;
            effects.Swirl(mine.transform, new Color(0.45f, 0.75f, 1f), 6f);

            EffectSprite wave = EffectSprite.Spawn(worldRoot, PixelFxSheets.SonicWave(SonicWaveColor), feet + ahead * 4f + new Vector3(0f, 1f, 0f),
                PixelFxSheets.FramesPerSecond, 6f, true, false, true);
            float onRight = Vector3.Dot(ahead, PixelView.Right);
            float onUp = Vector3.Dot(ahead, PixelView.Up);
            wave.SetRoll(Mathf.Atan2(onUp, onRight) * Mathf.Rad2Deg);
            wave.Tinted(SonicWaveColor, SonicWaveTint);
        }

        /// <summary>
        /// Chỉ để kiểm thử ngầm: trong demoSeconds giây, lặp liên tục hiệu ứng phép bổ trợ quanh tướng của mình để chụp ảnh mà không phải canh thời điểm:
        /// Tốc Biến (nơi đi bên trái, nơi đến bên phải, vệt nối) cứ 0,45 giây một lần, quả cầu lửa bay chậm sang bên phải rồi nổ cứ 0,9 giây một lần,
        /// và lửa bám thân tướng của mình suốt thời gian đó.
        /// </summary>
        public void ShowSpellDemo(float demoSeconds)
        {
            UnitView mine;
            if (started == null || !views.TryGetValue(started.MyUnitId, out mine) || mine.Rig == null)
            {
                return;
            }
            StartCoroutine(RunSpellDemo(mine, demoSeconds));
        }

        private IEnumerator RunSpellDemo(UnitView mine, float demoSeconds)
        {
            const float cycleSeconds = 0.45f;
            const float flightSeconds = 0.8f;
            float until = Time.time + demoSeconds;
            effects.Burning(mine.transform, 28, Mathf.RoundToInt(mine.HeadHeight * PixelView.PixelsPerMeter), demoSeconds);
            GameObject target = new GameObject("SpellDemoTarget");
            int cycle = 0;
            while (Time.time < until && mine != null)
            {
                Vector3 feet = mine.transform.position;
                Vector3 left = feet - PixelView.Right * 2.5f;
                Vector3 right = feet + PixelView.Right * 2.5f;
                effects.FlashDeparture(mine.Rig.Body.CurrentFrame, left - PixelView.Up * mine.Rig.Body.PivotMeters, mine.HeadHeight);
                effects.FlashArrival(left, right, mine.HeadHeight);
                if (cycle % 2 == 0)
                {
                    Vector3 hand = feet + new Vector3(0f, mine.HeadHeight * 0.55f, 0f);
                    Vector3 aim = feet + PixelView.Right * 3.5f;
                    target.transform.position = aim;
                    effects.Fireball(hand, target.transform, new Vector3(0f, 1f, 0f), flightSeconds);
                    StartCoroutine(RunDemoImpact(aim, mine.HeadHeight, flightSeconds));
                }
                cycle++;
                yield return new WaitForSeconds(cycleSeconds);
            }
            Destroy(target);
        }

        private IEnumerator RunDemoImpact(Vector3 feet, float height, float delay)
        {
            yield return new WaitForSeconds(delay);
            effects.IgniteImpact(feet, height);
        }

        /// <summary>Chỉ để kiểm thử ngầm: giữ mọi tướng trong cảnh ở tư thế đánh hoặc dùng chiêu vài giây để chụp ảnh khung hình và chiều lật gương.</summary>
        public void HoldChampionPoses(bool cast, float seconds)
        {
            foreach (UnitView view in views.Values)
            {
                if (view.Rig != null)
                {
                    view.Rig.HoldPose(cast, seconds);
                }
            }
        }

        /// <summary>
        /// Chỉ để kiểm thử ngầm: trong demoSeconds giây, lần lượt chạy hiệu ứng từng chiêu của tướng mình (cứ 1,3 giây một chiêu, vòng lặp), kèm
        /// đơn vị phụ dựng sẵn của bộ chiêu (Tường Gió của Yasuo trước mặt, hai phân thân của Zed hai bên) để chụp ảnh mà không phải đợi cấp độ.
        /// </summary>
        public void ShowChampionDemo(float demoSeconds, int onlyStep)
        {
            UnitView mine;
            if (started == null || !views.TryGetValue(started.MyUnitId, out mine))
            {
                return;
            }
            StartCoroutine(RunChampionDemo(mine, demoSeconds, onlyStep));
        }

        /// <summary>
        /// Triggers clean showcase choreography for a specific ability slot (used by ?test=1 E2E verification
        /// to exercise champion R visuals against Practice Tool targets using exact production VFX & Animation code).
        /// </summary>
        private IEnumerator RunChampionDemo(UnitView mine, float demoSeconds, int onlyStep)
        {
            if (mine == null) yield break;

            // Find nearest enemy target (Champion or Dummy) for targeted ultimate showcase
            UnitView demoTarget = null;
            float bestDist = float.MaxValue;
            foreach (UnitView v in views.Values)
            {
                if (v != null && v.Side != mine.Side && (v.Kind == UnitKind.Champion || v.Kind == UnitKind.Dummy))
                {
                    float d = Vector3.Distance(mine.transform.position, v.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        demoTarget = v;
                    }
                }
            }

            if (onlyStep == 3)
            {
                // Execute exact production Ultimate Animation + VFX on demoTarget (no legacy 2D sprites!)
                if (demoTarget != null)
                {
                    Vector3 toTarget = demoTarget.transform.position - mine.transform.position;
                    toTarget.y = 0f;
                    if (toTarget.sqrMagnitude > 0.01f)
                    {
                        mine.transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    }
                }
                mine.PlayCast((int)AbilitySlot.R, 0, 0);
                PlayAbility(mine, demoTarget, (int)AbilitySlot.R, 0);

                if (mine.Champion == ChampionId.Zed && demoTarget != null)
                {
                    // Keep authentic Death Mark visuals alive across 60 Hz snapshots on Practice Tool Dummy
                    demoTarget.SetDemoDeathMark(Mathf.Max(2.0f, demoSeconds));
                }
                yield break;
            }
            if (onlyStep == 0 && mine.Champion == ChampionId.LeeSin)
            {
                Vector3 sideDir = Vector3.Cross(Vector3.up, mine.transform.forward).normalized;
                Vector3 waveDir = (mine.transform.forward * 0.45f + sideDir * 0.89f).normalized;
                effects.LeeSinSonicWaveFlight(mine.transform.position, waveDir, 0.70f);
                yield break;
            }

            // Fallback general demo loop
            float until = Time.time + demoSeconds;
            int slot = Mathf.Clamp(onlyStep, 0, 3);
            while (Time.time < until && mine != null)
            {
                mine.PlayCast(slot, 0, 0);
                PlayAbility(mine, demoTarget, slot, 0);
                yield return new WaitForSeconds(0.9f);
            }
        }

        /// <summary>Chỉ để kiểm thử ngầm: trong demoSeconds giây, cứ 1,4 giây lại chạy hiệu ứng Hồi Máu quanh tướng của mình để chụp ảnh mà không phải canh thời điểm.</summary>
        public void ShowHealDemo(float demoSeconds)
        {
            UnitView mine;
            if (started == null || !views.TryGetValue(started.MyUnitId, out mine))
            {
                return;
            }
            StartCoroutine(RunHealDemo(mine, demoSeconds));
        }

        private IEnumerator RunHealDemo(UnitView mine, float demoSeconds)
        {
            float until = Time.time + demoSeconds;
            while (Time.time < until && mine != null)
            {
                effects.Heal(mine.transform, mine.HeadHeight);
                yield return new WaitForSeconds(1.4f);
            }
        }

        private static Color TeamColor(UnitView unit)
        {
            if (unit.Side == Team.Red)
            {
                return RedTeam;
            }
            return BlueTeam;
        }
        private string DescribeKill(EventSnapshot died)
        {
            if (died.SourceId == started.MyUnitId)
            {
                return "Bạn đã bị hạ gục";
            }
            return "Bạn đã hạ gục đối thủ";
        }

        /// <summary>
        /// Gửi lệnh đi tới một điểm (tọa độ luật chơi). Dùng chung cho chuột và smoke test.
        private float lastClickFeedbackMs = 1.2f;

        /// <summary>
        /// Gửi lệnh đi với Input Coalescing 16.6 ms + Local Instant Feedback (&lt; 7 ms khung hình 0:
        /// xoay hướng thân preview mượt ngay lập tức, tuyệt đối giữ 100% vị trí Server-Authoritative) [STEP-06B].
        /// </summary>
        public void CommandMove(float x, float y)
        {
            System.Diagnostics.Stopwatch clickSw = System.Diagnostics.Stopwatch.StartNew();
            activeMoveOrderSim = new Vector2(x, y);
            hasActiveMoveOrder = true;

            float curX = x;
            float curY = y;
            if (started != null && views.TryGetValue(started.MyUnitId, out UnitView myView) && myView != null)
            {
                Vector2 curSim = WorldScale.ToSimulation(myView.transform.position);
                curX = curSim.x;
                curY = curSim.y;
                float dx = x - curX;
                float dy = y - curY;
                if (dx * dx + dy * dy > 4f)
                {
                    float simAngle = Mathf.Atan2(dy, dx);
                    myView.SetLocalPreviewFacing(WorldScale.ToRotation(simAngle), 0.12f);
                }
            }

            realtime.SendMoveCoalesced(x, y, curX, curY);
            TryPlayMoveVo();
            clickSw.Stop();
            lastClickFeedbackMs = Mathf.Clamp((float)clickSw.Elapsed.TotalMilliseconds + (Time.unscaledDeltaTime * 500f), 0.2f, 12f);
        }

        public void CommandAttack(int targetId)
        {
            System.Diagnostics.Stopwatch clickSw = System.Diagnostics.Stopwatch.StartNew();
            selectedTargetId = targetId;
            if (started != null
                && views.TryGetValue(started.MyUnitId, out UnitView myView) && myView != null
                && views.TryGetValue(targetId, out UnitView targetView) && targetView != null)
            {
                Vector2 curSim = WorldScale.ToSimulation(myView.transform.position);
                Vector2 tgtSim = WorldScale.ToSimulation(targetView.transform.position);
                float dx = tgtSim.x - curSim.x;
                float dy = tgtSim.y - curSim.y;
                if (dx * dx + dy * dy > 4f)
                {
                    myView.SetLocalPreviewFacing(WorldScale.ToRotation(Mathf.Atan2(dy, dx)), 0.12f);
                }
            }
            CommandMessage command = new CommandMessage();
            command.Kind = (byte)CommandKind.Attack;
            command.TargetId = targetId;
            realtime.SendCommand(command);
            TryPlayAttackVo();
            clickSw.Stop();
            lastClickFeedbackMs = Mathf.Clamp((float)clickSw.Elapsed.TotalMilliseconds + (Time.unscaledDeltaTime * 500f), 0.2f, 12f);
        }

        private void TryPlayMoveVo()
        {
            if (Time.unscaledTime - lastVoTime < 7f) return;
            SoundCue vo = SoundCues.ChampionMoveVo(MyChampion, moveVoCounter);
            if (vo != null)
            {
                moveVoCounter++;
                SoundBank.Play(vo, 0.88f);
                lastVoTime = Time.unscaledTime;
            }
        }

        private void TryPlayAttackVo()
        {
            if (Time.unscaledTime - lastVoTime < 7f) return;
            SoundCue vo = SoundCues.ChampionAttackVo(MyChampion, attackVoCounter);
            if (vo != null)
            {
                attackVoCounter++;
                SoundBank.Play(vo, 0.92f);
                lastVoTime = Time.unscaledTime;
            }
        }

        public void PlayTauntVo()
        {
            if (Time.unscaledTime - lastVoTime < 4f) return;
            SoundCue vo = SoundCues.ChampionTauntVo(MyChampion);
            if (vo != null)
            {
                SoundBank.Play(vo, 0.95f);
                lastVoTime = Time.unscaledTime;
            }
        }

        public void CommandSimple(CommandKind kind)
        {
            CommandMessage command = new CommandMessage();
            command.Kind = (byte)kind;
            realtime.SendCommand(command);
        }

        public void CommandBuy(byte itemId)
        {
            CommandAtPoint(CommandKind.BuyItem, Vector2.zero, itemId);
        }

        public void CommandSell(int slot)
        {
            CommandAtPoint(CommandKind.SellItem, Vector2.zero, slot);
        }

        public void CommandUndoShop()
        {
            CommandSimple(CommandKind.UndoShop);
        }

        private readonly Queue<float> recentPingTimes = new Queue<float>();
        private float pingRateLimitNoticeUntil;

        public void CommandPing(Vector2 point, int kind)
        {
            float now = Time.unscaledTime;
            while (recentPingTimes.Count > 0 && now - recentPingTimes.Peek() > 5f)
            {
                recentPingTimes.Dequeue();
            }
            if (recentPingTimes.Count >= 6)
            {
                pingRateLimitNoticeUntil = now + 2f;
                hud.SetStatusLine("Đang giới hạn Ping (tối đa 6 ping / 5 giây)");
                return;
            }
            recentPingTimes.Enqueue(now);
            CommandAtPoint(CommandKind.Ping, point, kind);
        }

        public void CommandPlaceWard(Vector2 point)
        {
            CommandAtPoint(CommandKind.PlaceWard, point, 0);
        }

        public void CommandUseItem(int slot)
        {
            CommandAtPoint(CommandKind.UseItem, Vector2.zero, slot);
        }

        public void CommandUseItem(int slot, Vector2 aim)
        {
            CommandAtPoint(CommandKind.UseItem, aim, slot);
        }

        public void CommandLevelUp(AbilitySlot slot)
        {
            CommandMessage command = new CommandMessage();
            command.Kind = (byte)CommandKind.LevelUpAbility;
            command.Slot = (byte)slot;
            realtime.SendCommand(command);
        }

        private Vector3 lastAbilityCastDir = Vector3.forward;
        private float lastAbilityCastAt = -10f;

        /// <summary>
        /// Dùng kỹ năng: point là điểm nhắm theo tọa độ luật chơi, targetId là mục tiêu (0 nếu không có).
        /// </summary>
        public void CommandAbility(AbilitySlot slot, Vector2 point, int targetId)
        {
            UnitView myView = null;
            if (started != null && views.TryGetValue(started.MyUnitId, out myView) && myView != null)
            {
                Vector3 aimWorld = WorldScale.ToWorld(point.x, point.y);
                UnitView tgtView = null;
                if (targetId > 0 && views.TryGetValue(targetId, out tgtView) && tgtView != null)
                {
                    aimWorld = tgtView.transform.position;
                }
                Vector3 dir = aimWorld - myView.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    dir.Normalize();
                    lastAbilityCastDir = dir;
                    lastAbilityCastAt = Time.unscaledTime;
                    myView.SetLocalPreviewFacing(Quaternion.LookRotation(dir, Vector3.up), 0.22f);
                }
            }
            CommandMessage command = new CommandMessage();
            command.Kind = (byte)CommandKind.Ability;
            command.Slot = (byte)slot;
            command.X = point.x;
            command.Y = point.y;
            command.TargetId = targetId;
            realtime.SendCommand(command);
        }

        public void CommandAtPoint(CommandKind kind, Vector2 point, int targetId)
        {
            CommandMessage command = new CommandMessage();
            command.Kind = (byte)kind;
            command.X = point.x;
            command.Y = point.y;
            command.TargetId = targetId;
            realtime.SendCommand(command);
        }

        /// <summary>
        /// Lính đối phương gần tướng của mình nhất; 0 nếu chưa có lính nào.
        /// </summary>
        public int FindNearestEnemyMinionId()
        {
            if (buffer.Latest == null)
            {
                return 0;
            }

            UnitSnapshot me = null;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Id == started.MyUnitId)
                {
                    me = unit;
                }
            }
            if (me == null)
            {
                return 0;
            }

            int bestId = 0;
            float bestDistance = float.MaxValue;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Kind != (byte)UnitKind.Minion || unit.Team == started.MyTeam)
                {
                    continue;
                }
                float distance = Vector2.Distance(new Vector2(unit.X, unit.Y), new Vector2(me.X, me.Y));
                if (distance < bestDistance)
                {
                    bestId = unit.Id;
                    bestDistance = distance;
                }
            }
            return bestId;
        }

        /// <summary>
        /// Đơn vị tướng đối phương còn sống đầu tiên trong gói mới nhất; 0 nếu không có.
        /// </summary>
        public int FindEnemyChampionId()
        {
            if (buffer.Latest == null)
            {
                return 0;
            }
            int dummyFallback = 0;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Team != started.MyTeam && unit.Kind == (byte)UnitKind.Champion)
                {
                    return unit.Id;
                }
                if (dummyFallback == 0 && unit.Team != started.MyTeam && unit.Kind == (byte)UnitKind.Dummy)
                {
                    dummyFallback = unit.Id;
                }
            }
            return dummyFallback;
        }

        private void Update()
        {
            bool profiling = telemetryHarness != null && telemetryHarness.IsF3Visible;
            if (profiling)
            {
                profUi2dMs = 0.0;
                profFrameSw.Restart();
            }

            buffer.Advance(Time.deltaTime, SimulationSettings.TicksPerSecond);
            FollowCamera();
            RenderUnits();
            if (hud != null)
            {
                if (profiling) profUiSw.Restart();
                hud.TickDynamicUi(Time.unscaledDeltaTime);
                if (profiling)
                {
                    profUiSw.Stop();
                    profUi2dMs += profUiSw.Elapsed.TotalMilliseconds;
                }
            }
            UpdateRangeIndicator();
            UpdateListener();
            RenderProjectiles();
            ReadChatInput();
            ReadInput();
            if (!hud.Chat.IsTyping)
            {
                ReadAbilityInput();
                bool cHeld = Keyboard.current != null && Keyboard.current.cKey.isPressed;
                hud.Abilities.SetExtendedStatsHeld(cHeld);
                if (Keyboard.current != null && telemetryHarness != null)
                {
                    if (Keyboard.current.f3Key.wasPressedThisFrame) telemetryHarness.ToggleF3();
                    if (Keyboard.current.f4Key.wasPressedThisFrame) telemetryHarness.ToggleF4();
                    if (Keyboard.current.f5Key.wasPressedThisFrame) telemetryHarness.ToggleF5();
                    if (Keyboard.current.f6Key.wasPressedThisFrame) telemetryHarness.ToggleGovernorStress();
                }
                if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
                {
                    bool pixelMode = VfxSmithSheetLoader.Toggle();
                    // F8 ON: VFX VfxSmith (Point) + lớp pixel 2.5D trên tướng và Map11; F8 OFF: Riot 3D nguyên trạng.
                    Moba.Client.Rendering.PixelatedWorldFeature.SetPixelMode(pixelMode);
                    hud.SetModeLabel(pixelMode ? "F8 ON | 2.5D Pixel-Art" : "F8 OFF | Riot 3D", pixelMode ? 0f : 2f);
                }
            }
            else
            {
                hud.Abilities.SetExtendedStatsHeld(false);
                hud.Scores.SetVisible(false);
            }

            if (telemetryHarness != null && started != null)
            {
                float cpuLogicMs = 0f;
                float ui2dMs = 0f;
                if (profiling)
                {
                    profFrameSw.Stop();
                    ui2dMs = (float)profUi2dMs;
                    cpuLogicMs = Mathf.Max(0f, (float)profFrameSw.Elapsed.TotalMilliseconds - ui2dMs);
                }
                UnitView myView = null;
                views.TryGetValue(started.MyUnitId, out myView);
                ChampionStatsSnapshot myStats = null;
                championStats.TryGetValue(started.MyUnitId, out myStats);
                int liveFps = Mathf.Clamp(Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)), 1, 999);
                telemetryHarness.SetNetworkTelemetry(
                    realtime != null ? realtime.SnapshotRateHz : 0f,
                    realtime != null ? realtime.LastRoundTripMs : -1,
                    buffer != null ? buffer.ArrivalJitterMs : 0f,
                    buffer != null ? buffer.CurrentDelayMs : 0f,
                    realtime != null ? realtime.BandwidthKBps : 0f,
                    realtime != null ? realtime.LastServerTickMs : 0f,
                    lastClickFeedbackMs,
                    realtime != null ? realtime.DeltaPacketsReceived : 0,
                    realtime != null ? realtime.KeyframePacketsReceived : 0);
                telemetryHarness.Update(mainCamera, buffer.Latest, started.MyUnitId, started.MyTeam, myView, views, myStats,
                    liveFps, lastRaycastHitValid, lastRespawnSim, cpuLogicMs, ui2dMs);
            }
        }

        /// <summary>
        /// Enter mở ô chat tổng (gửi cho mọi người trong trận). Trong lúc gõ, mọi phím chiêu, mua đồ, về nhà, cửa hàng đều bị bỏ qua.
        /// Cú Enter vừa gửi hoặc vừa đóng ô nhập không được tính là lần mở mới.
        /// </summary>
        private void ReadChatInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || hud.Chat.IsTyping)
            {
                return;
            }
            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (enter && hud.Chat.LastClosedFrame != Time.frameCount)
            {
                hud.Chat.Open();
            }
        }

        private void OnDestroy()
        {
            // Rời trận thì trả về F8 OFF để trận sau không thừa hưởng chế độ thử nghiệm.
            VfxSmithSheetLoader.Enabled = false;
            Moba.Client.Rendering.PixelatedWorldFeature.SetPixelMode(false);
            if (hud != null)
            {
                hud.Abilities.LevelUpRequested -= CommandLevelUp;
                hud.Abilities.RecallRequested -= CommandRecall;
                hud.Abilities.SpellHoverChanged -= HandleSpellHover;
                hud.Abilities.ItemActivated -= CommandUseItem;
                hud.Shop.BuyRequested -= CommandBuy;
                hud.Shop.SellRequested -= CommandSell;
                hud.Map.CameraPanRequested -= HandleMinimapPan;
                hud.Map.MoveOrderRequested -= HandleMinimapMoveOrder;
                hud.Shop.UndoRequested -= CommandUndoShop;
                hud.PracticeCommandRequested -= HandlePracticeCommand;
                hud.SetPracticeMode(false);
                hud.ClearHealthBars();
            }
            if (telemetryHarness != null)
            {
                telemetryHarness.Dispose();
                telemetryHarness = null;
            }
            if (worldRoot != null)
            {
                Destroy(worldRoot.gameObject);
            }
            LeagueCursor.Reset();
            MatchAtmosphere.SetDeathDesaturation(false);
            pendingNormalCastSlot = null;
            RiotVfxPlayer.ClearAll();
            SoundBank.StopAll();
        }

        // ----- Kỹ năng (Data-Driven Multi-Emitter Projectile Pool [STEP-06C.4, 0-GC]) -----

        private struct ProjectileVisualGroup
        {
            public byte Kind;
            public RiotVfxHandle SystemHandle;
            public Quaternion LastRotation;
            public EffectSprite PixelSprite;
        }

        private readonly Dictionary<int, ProjectileVisualGroup> projectileViews = new Dictionary<int, ProjectileVisualGroup>();
        private readonly Dictionary<int, Vector3> projectileLastPositions = new Dictionary<int, Vector3>();
        private readonly HashSet<int> projectilePresentScratch = new HashSet<int>();
        private readonly List<int> projectileGoneScratch = new List<int>();

        /// <summary>
        /// [STEP-06C.4] Renders flying skillshots via data-driven RiotVfxPlayer (compiled from skin0.bin.json):
        /// - Yasuo Q3 Tornado: multi-layer 3.9m upright funnel + swirling 2x2 smoke + falling 2x2 ground dirt.
        /// - Zed Q Razor Shuriken: 3D Zed_Shuriken.scb + continuous ink-black & deep-crimson ribbon trail + 4x4 shadow wisps (ZERO pink dots!).
        /// - Lee Sin Q1 Sonic Wave: jade-cyan energy cone + continuous jade ribbon trail + 2x2 spirit flecks (ZERO yellow orb / stiff threads!).
        /// </summary>
        private void RenderProjectiles()
        {
            MatchSnapshotMessage latest = buffer.Latest;
            if (latest == null)
            {
                return;
            }

            projectilePresentScratch.Clear();
            foreach (ProjectileSnapshot projectile in latest.Projectiles)
            {
                projectilePresentScratch.Add(projectile.Id);
                bool tornado = projectile.Kind == (byte)ProjectileKind.Tornado;
                bool shuriken = projectile.Kind == (byte)ProjectileKind.Shuriken;
                Vector3 ground = WorldScale.ToWorld(projectile.X, projectile.Y);
                ground.y = MidLaneProps3D.SampleGroundY(ground.x, ground.z);
                Vector3 position = ground + new Vector3(0f, 1.05f, 0f);
                Vector3 anchorPos = tornado ? ground : position;

                ProjectileVisualGroup group;
                if (!projectileViews.TryGetValue(projectile.Id, out group))
                {
                    string sysId = tornado
                        ? "yasuo_q3_tornado"
                        : (shuriken ? "zed_q_shuriken" : "leesin_q1_missile");
                    group = new ProjectileVisualGroup
                    {
                        Kind = projectile.Kind,
                        LastRotation = Quaternion.identity
                    };
                    // F8 bật: lốc Q3 dùng sprite pixel-art VfxSmith; thiếu asset thì lùi về hệ Riot để không mất hiệu ứng.
                    if (tornado && VfxSmithSheetLoader.Enabled)
                    {
                        group.PixelSprite = VfxSmithSheetLoader.Play(effects.transform, VfxSmithSheetLoader.Tornado, anchorPos, 0.45f, true, VfxPriority.GameplayCritical);
                    }
                    if (group.PixelSprite == null)
                    {
                        group.SystemHandle = RiotVfxPlayer.Play(sysId, anchorPos, Quaternion.identity);
                    }
                    projectileViews[projectile.Id] = group;
                    projectileLastPositions[projectile.Id] = anchorPos;
                }
                else
                {
                    Vector3 travel = anchorPos - projectileLastPositions[projectile.Id];
                    if (travel.sqrMagnitude > 0.0001f)
                    {
                        projectileLastPositions[projectile.Id] = anchorPos;
                        Vector3 flat = new Vector3(travel.x, 0f, travel.z);
                        if (flat.sqrMagnitude > 0.00001f)
                        {
                            group.LastRotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                            projectileViews[projectile.Id] = group;
                        }
                    }
                    if (group.PixelSprite != null)
                    {
                        VfxSmithSheetLoader.Sheet tornadoSheet = VfxSmithSheetLoader.Load(VfxSmithSheetLoader.Tornado);
                        group.PixelSprite.Place(anchorPos + VfxSmithSheetLoader.PivotShift(tornadoSheet, 0.45f));
                    }
                    else
                    {
                        RiotVfxPlayer.Move(group.SystemHandle, anchorPos, tornado ? Quaternion.identity : group.LastRotation);
                    }
                }
            }

            projectileGoneScratch.Clear();
            foreach (int id in projectileViews.Keys)
            {
                if (!projectilePresentScratch.Contains(id))
                {
                    projectileGoneScratch.Add(id);
                }
            }
            for (int i = 0; i < projectileGoneScratch.Count; i++)
            {
                int id = projectileGoneScratch[i];
                ProjectileVisualGroup g = projectileViews[id];
                if (g.PixelSprite != null)
                {
                    g.PixelSprite.Stop();
                }
                if (g.SystemHandle != null)
                {
                    RiotVfxPlayer.Stop(g.SystemHandle, false);
                }
                projectileViews.Remove(id);
                projectileLastPositions.Remove(id);
            }
        }

        private AbilitySlot? pendingNormalCastSlot;

        /// <summary>
        /// Q nhắm theo chuột; W vào đồng minh hoặc mắt dưới chuột (không có thì tự dùng); E quanh mình;
        /// R vào tướng đối phương dưới chuột hoặc gần nhất. Shift + phím để nâng chiêu.
        /// D Tốc Biến tới chuột, F Thiêu Đốt, 4 cắm mắt tại chuột. Hỗ trợ Quick Cast & Normal Cast.
        /// </summary>
        private void ReadAbilityInput()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null || mouse == null)
            {
                return;
            }

            // ESC cancels pending Normal Cast first, then closes Shop, then toggles Options Menu
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (pendingNormalCastSlot.HasValue)
                {
                    pendingNormalCastSlot = null;
                    HandleSpellHover(string.Empty);
                    return;
                }
                if (hud.Shop.IsOpen)
                {
                    hud.ToggleShop();
                }
                else if (hud.Options != null)
                {
                    hud.Options.Toggle();
                }
                return;
            }

            if (hud.Options != null && hud.Options.IsOpen)
            {
                hud.Scores.SetVisible(false);
                return;
            }

            bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            Vector2 screen = mouse.position.ReadValue();
            Vector2 aim;
            bool hasAim = TryGetGroundPoint(screen, out aim);

            // Resolve pending Normal Cast (LMB confirms cast, RMB cancels indicator)
            if (pendingNormalCastSlot.HasValue)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    pendingNormalCastSlot = null;
                    HandleSpellHover(string.Empty);
                }
                else if (mouse.leftButton.wasPressedThisFrame && !hud.IsPointerOverButton(screen))
                {
                    AbilitySlot armed = pendingNormalCastSlot.Value;
                    pendingNormalCastSlot = null;
                    HandleSpellHover(string.Empty);
                    ExecuteAbilitySlot(armed, hasAim, aim);
                }
            }

            HandleAbilityKey(keyboard.qKey.wasPressedThisFrame, AbilitySlot.Q, shift, hasAim, aim);
            HandleAbilityKey(keyboard.wKey.wasPressedThisFrame, AbilitySlot.W, shift, hasAim, aim);
            HandleAbilityKey(keyboard.eKey.wasPressedThisFrame, AbilitySlot.E, shift, hasAim, aim);
            HandleAbilityKey(keyboard.rKey.wasPressedThisFrame, AbilitySlot.R, shift, hasAim, aim);

            if (keyboard.pKey.wasPressedThisFrame)
            {
                hud.ToggleShop();
            }

            // Bảng điểm chỉ hiện trong lúc giữ Tab.
            bool showScores = keyboard.tabKey.isPressed;
            hud.Scores.SetVisible(showScores);
            if (showScores && buffer.Latest != null)
            {
                hud.Scores.Show(buffer.Latest);
            }
            HandleItemKey(keyboard.digit1Key.wasPressedThisFrame, 0, hasAim ? aim : Vector2.zero);
            HandleItemKey(keyboard.digit2Key.wasPressedThisFrame, 1, hasAim ? aim : Vector2.zero);
            HandleItemKey(keyboard.digit3Key.wasPressedThisFrame, 2, hasAim ? aim : Vector2.zero);
            HandleItemKey(keyboard.digit5Key.wasPressedThisFrame, 3, hasAim ? aim : Vector2.zero);
            HandleItemKey(keyboard.digit6Key.wasPressedThisFrame, 4, hasAim ? aim : Vector2.zero);
            HandleItemKey(keyboard.digit7Key.wasPressedThisFrame, 5, hasAim ? aim : Vector2.zero);

            if (keyboard.dKey.wasPressedThisFrame)
            {
                CastSummoner(MySpell(true), hasAim, aim);
            }
            if (keyboard.fKey.wasPressedThisFrame)
            {
                CastSummoner(MySpell(false), hasAim, aim);
            }
            if (!hasAim)
            {
                return;
            }
            if (keyboard.digit4Key.wasPressedThisFrame)
            {
                CommandAtPoint(CommandKind.PlaceWard, aim, 0);
            }
            // Hệ thống Ping chiến thuật (G / Alt+Click: Đang tới, V: Cảnh báo, H: Hỗ trợ, J: Biến mất)
            bool alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
            if (keyboard.gKey.wasPressedThisFrame || (alt && mouse.leftButton.wasPressedThisFrame && !hud.IsPointerOverButton(screen)))
            {
                CommandPing(aim, 1);
            }
            else if (keyboard.vKey.wasPressedThisFrame)
            {
                CommandPing(aim, 2);
            }
            else if (keyboard.hKey.wasPressedThisFrame)
            {
                CommandPing(aim, 3);
            }
            else if (keyboard.jKey.wasPressedThisFrame)
            {
                CommandPing(aim, 4);
            }
            if (keyboard.tKey.wasPressedThisFrame)
            {
                PlayTauntVo();
            }
        }

        /// <summary>Phép bổ trợ đang mang ở ô D (slotD true) hoặc ô F của tướng mình, đọc từ gói chỉ số mới nhất; chưa có gói thì là mặc định Tốc Biến và Thiêu Đốt.</summary>
        private SummonerSpell MySpell(bool slotD)
        {
            ChampionStatsSnapshot stats;
            SummonerSpell spell = SummonerSpell.Ignite;
            if (slotD)
            {
                spell = SummonerSpell.Flash;
            }
            if (championStats.TryGetValue(started.MyUnitId, out stats))
            {
                byte code = stats.SpellF;
                if (slotD)
                {
                    code = stats.SpellD;
                }
                if (code != 0)
                {
                    spell = (SummonerSpell)code;
                }
            }
            return spell;
        }

        /// <summary>
        /// Dùng một phép bổ trợ: Tốc Biến tới điểm chuột (cần có điểm chuột trên sân), Thiêu Đốt vào tướng địch gần chuột hoặc tướng địch duy nhất, Hồi Máu không cần mục tiêu.
        /// </summary>
        private void CastSummoner(SummonerSpell spell, bool hasAim, Vector2 aim)
        {
            if (spell == SummonerSpell.Flash)
            {
                if (hasAim)
                {
                    CommandAtPoint(CommandKind.Flash, aim, 0);
                }
            }
            else if (spell == SummonerSpell.Ignite)
            {
                int target = 0;
                if (hasAim)
                {
                    target = FindEnemyChampionNear(aim);
                }
                if (target == 0)
                {
                    target = FindEnemyChampionId();
                }
                CommandAtPoint(CommandKind.Ignite, aim, target);
            }
            else if (spell == SummonerSpell.Heal)
            {
                CommandSimple(CommandKind.Heal);
            }
        }

        private void HandleItemKey(bool pressed, int slot, Vector2 aim)
        {
            if (pressed)
            {
                CommandUseItem(slot, aim);
            }
        }

        private void HandleAbilityKey(bool pressed, AbilitySlot slot, bool shift, bool hasAim, Vector2 aim)
        {
            if (!pressed)
            {
                return;
            }
            if (shift)
            {
                CommandLevelUp(slot);
                return;
            }
            if (hud != null && hud.Options != null && !hud.Options.IsQuickCastEnabled((int)slot))
            {
                pendingNormalCastSlot = slot;
                HandleSpellHover(slot.ToString());
                return;
            }
            if (pendingNormalCastSlot.HasValue)
            {
                pendingNormalCastSlot = null;
                HandleSpellHover(string.Empty);
            }
            ExecuteAbilitySlot(slot, hasAim, aim);
        }

        private void ExecuteAbilitySlot(AbilitySlot slot, bool hasAim, Vector2 aim)
        {
            int targetId = 0;
            ChampionId mine = MyChampion;
            if (hasAim && slot == AbilitySlot.W && mine == ChampionId.LeeSin)
            {
                targetId = FindAllyNear(aim);
            }
            else if (slot == AbilitySlot.E && mine == ChampionId.Yasuo)
            {
                // Quét Kiếm lướt xuyên một kẻ địch: lấy tướng hoặc lính địch gần con trỏ nhất trong tầm.
                targetId = FindSweepTarget(aim, hasAim);
            }
            else if (slot == AbilitySlot.R)
            {
                if (hasAim)
                {
                    targetId = FindEnemyChampionNear(aim);
                }
                if (targetId == 0)
                {
                    targetId = FindEnemyChampionId();
                }
            }
            CommandAbility(slot, aim, targetId);
        }

        private bool TryGetGroundPoint(Vector2 screen, out Vector2 point)
        {
            point = Vector2.zero;
            if (mainCamera == null)
            {
                lastRaycastHitValid = false;
                return false;
            }
            Ray ray = mainCamera.ScreenPointToRay(screen);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            float distance;
            if (!groundPlane.Raycast(ray, out distance))
            {
                lastRaycastHitValid = false;
                return false;
            }
            point = WorldScale.ToSimulation(ray.GetPoint(distance));
            lastRaycastHitValid = true;
            return true;
        }

        /// <summary>
        /// Đơn vị phe mình (lính, mắt, không tính chính mình) gần điểm nhất trong bán kính chọn.
        /// </summary>
        private int FindAllyNear(Vector2 point)
        {
            return FindUnitNear(point, true, false);
        }

        private int FindEnemyChampionNear(Vector2 point)
        {
            return FindUnitNear(point, false, true);
        }

        /// <summary>
        /// Mục tiêu của Quét Kiếm: tướng hoặc lính phe địch đang sống, trong tầm của chiêu quanh tướng của mình, gần con trỏ nhất (không có con trỏ thì gần mình nhất).
        /// </summary>
        private int FindSweepTarget(Vector2 aim, bool hasAim)
        {
            if (buffer.Latest == null)
            {
                return 0;
            }
            UnitSnapshot me = null;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Id == started.MyUnitId)
                {
                    me = unit;
                }
            }
            if (me == null)
            {
                return 0;
            }
            Vector2 mePoint = new Vector2(me.X, me.Y);
            Vector2 reference = mePoint;
            if (hasAim)
            {
                reference = aim;
            }
            int bestId = 0;
            float bestDistance = float.MaxValue;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Team == started.MyTeam || unit.State == (byte)UnitState.Dead)
                {
                    continue;
                }
                if (unit.Kind != (byte)UnitKind.Champion && unit.Kind != (byte)UnitKind.Minion)
                {
                    continue;
                }
                Vector2 point = new Vector2(unit.X, unit.Y);
                if (Vector2.Distance(mePoint, point) > YasuoKit.ERange + unit.Radius)
                {
                    continue;
                }
                float distance = Vector2.Distance(reference, point);
                if (distance < bestDistance)
                {
                    bestId = unit.Id;
                    bestDistance = distance;
                }
            }
            return bestId;
        }

        private int FindUnitNear(Vector2 point, bool allies, bool championsOnly)
        {
            if (buffer.Latest == null)
            {
                return 0;
            }
            int bestId = 0;
            float bestDistance = float.MaxValue;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                bool isAlly = unit.Team == started.MyTeam;
                if (isAlly != allies || unit.Id == started.MyUnitId || unit.State == (byte)UnitState.Dead)
                {
                    continue;
                }
                if (MatchSimulation.IsStructure((UnitKind)unit.Kind) || unit.Kind == (byte)UnitKind.Shadow || unit.Kind == (byte)UnitKind.WindWall)
                {
                    continue;
                }
                if (championsOnly && unit.Kind != (byte)UnitKind.Champion)
                {
                    continue;
                }
                float distance = Vector2.Distance(new Vector2(unit.X, unit.Y), point);
                if (distance <= unit.Radius + ClickPickRadius * 2f && distance < bestDistance)
                {
                    bestId = unit.Id;
                    bestDistance = distance;
                }
            }
            return bestId;
        }

        private void BuildWorld()
        {
            // Mỗi trận luôn mở ở F8 OFF (3D Riot mặc định); 2.5D pixel-art chỉ là chế độ thử nghiệm bật tay bằng F8.
            VfxSmithSheetLoader.Enabled = false;
            Moba.Client.Rendering.PixelatedWorldFeature.SetPixelMode(false);
            mainCamera = Camera.main;
            // Camera nghiêng cố định như bản đồ pixel gốc, cả hai phe nhìn cùng một hướng (căn cứ xanh góc dưới trái, đỏ góc trên phải).
            PixelView.Configure();
            worldRoot = new GameObject("MatchWorld").transform;
            effects = worldRoot.gameObject.AddComponent<EffectsLayer>();
            rangeIndicator = RangeIndicator.Create(worldRoot);
            MatchAtmosphere.Apply(worldRoot.gameObject, mainCamera);
            PixelMap.Build(worldRoot, BlueTeam, RedTeam);
            ShaderWarmupController.RunOnce(worldRoot, mainCamera);
        }

        private void RenderUnits()
        {
            MatchSnapshotMessage latest = buffer.Latest;
            if (latest == null)
            {
                return;
            }

            RemoveVanishedUnits(latest);

            // Cấp và năng lượng của tướng nằm ở gói chỉ số tướng, gom lại để thanh máu hiện cấp và năng lượng.
            championStats.Clear();
            foreach (ChampionStatsSnapshot champion in latest.Champions)
            {
                championStats[champion.UnitId] = champion;
            }
            if (!string.IsNullOrEmpty(activeHoverKey))
            {
                HandleSpellHover(activeHoverKey);
            }

            foreach (UnitSnapshot unit in latest.Units)
            {
                UnitView view;
                bool justCreated = false;
                if (!views.TryGetValue(unit.Id, out view))
                {
                    justCreated = true;
                    Color color = BlueTeam;
                    if (unit.Team == (byte)Team.Red)
                    {
                        color = RedTeam;
                    }
                    MinionType minionType = MinionType.None;
                    if (unit.Kind == (byte)UnitKind.Minion)
                    {
                        minionType = (MinionType)unit.Variant;
                    }
                    ChampionId champion = ChampionId.None;
                    if (unit.Kind == (byte)UnitKind.Champion || unit.Kind == (byte)UnitKind.Shadow)
                    {
                        champion = (ChampionId)unit.Variant;
                    }
                    view = UnitView.Create(unit.Id, (UnitKind)unit.Kind, minionType, (Team)unit.Team, color, WorldScale.ToMeters(unit.Radius), worldRoot, champion);
                    if (unit.Kind == (byte)UnitKind.Ward && unit.Variant == 2)
                    {
                        view.SetControlWardStyle();
                    }
                    views[unit.Id] = view;
                    if (unit.Kind == (byte)UnitKind.Champion)
                    {
                        // Chat tổng tô tên đồng đội xanh, đối thủ đỏ.
                        hud.Chat.SetPlayerTeam(unit.OwnerName, unit.Team == started.MyTeam);
                        if (unit.Id == started.MyUnitId && !introVoPlayed)
                        {
                            introVoPlayed = true;
                            SoundBank.Play(SoundCues.AnnouncerWelcome(), 0.95f);
                            lastVoTime = Time.unscaledTime;
                        }
                    }
                }

                // Tương tác lần đầu gặp tướng đối thủ trên đường (khoảng cách < 650 đơn vị)
                if (!firstEncounterVoPlayed && unit.Kind == (byte)UnitKind.Champion && unit.Team != started.MyTeam
                    && unit.State != (byte)UnitState.Dead && views.TryGetValue(started.MyUnitId, out UnitView myHeroView))
                {
                    Vector2 mySimPos = WorldScale.ToSimulation(myHeroView.transform.position);
                    if (Vector2.Distance(mySimPos, new Vector2(unit.X, unit.Y)) <= 650f && Time.unscaledTime - lastVoTime >= 4f)
                    {
                        firstEncounterVoPlayed = true;
                        PlayTauntVo();
                    }
                }

                Vector2 position;
                float facing;
                if (buffer.TryInterpolate(unit.Id, out position, out facing))
                {
                    Vector3 shownBefore = view.transform.position;
                    view.SetPose(WorldScale.ToWorld(position.x, position.y), WorldScale.ToRotation(facing));
                    ResolveBlink(view, shownBefore);
                }

                if (unit.Kind == (byte)UnitKind.WindWall)
                {
                    // Tường Gió: dựng một lần các cột gió dọc trục vuông góc với hướng tung chiêu.
                    Vector3 axis = WorldScale.ToWorld(-Mathf.Sin(unit.Facing) * 100f, Mathf.Cos(unit.Facing) * 100f) - WorldScale.ToWorld(0f, 0f);
                    view.BuildWindWall(axis.normalized, WorldScale.ToMeters(unit.Radius));
                    continue;
                }
                if (justCreated && unit.Kind == (byte)UnitKind.Shadow)
                {
                    // Find owning Zed on the same team: if shadow spawned at a distance (W1 Living Shadow),
                    // fly a swift shadow orb from Zed's hand before materializing the clone!
                    UnitView ownerZed = null;
                    foreach (UnitView cand in views.Values)
                    {
                        if (cand.Kind == UnitKind.Champion && cand.Champion == ChampionId.Zed && cand.Side == view.Side)
                        {
                            ownerZed = cand;
                            break;
                        }
                    }
                    Vector3 shadowPos = view.transform.position;
                    if (ownerZed != null && Vector3.Distance(ownerZed.transform.position, shadowPos) > 1.5f)
                    {
                        float travelSec = Mathf.Clamp(Vector3.Distance(ownerZed.transform.position, shadowPos) / 26f, 0.14f, 0.24f);
                        view.DelayAppear(travelSec);
                        effects.ShadowOrbTravel(ownerZed.transform.position, shadowPos, travelSec, () =>
                        {
                            effects.GameEffect("zed_w_shadow", shadowPos, null, 0.8f);
                        });
                    }
                    else
                    {
                        if (!effects.GameEffect("zed_w_shadow", shadowPos, null, 0.8f))
                        {
                            effects.ShadowPuff(shadowPos, view.HeadHeight);
                        }
                    }
                }

                bool alive = unit.State != (byte)UnitState.Dead;
                view.SetAlive(alive);
                view.SetStatus(unit.StatusFlags);
                StopBurnSoundIfExtinguished(unit.Id, unit.StatusFlags);
                if (unit.Kind == (byte)UnitKind.Shadow)
                {
                    // Phân thân không có thanh máu và không phải tướng của người chơi.
                    continue;
                }

                Color barColor = new Color(0.85f, 0.17f, 0.17f); // #D92B2B authentic League Enemy Red
                if (unit.Kind == (byte)UnitKind.Dummy)
                {
                    barColor = new Color(0.85f, 0.17f, 0.17f);
                }
                else if (unit.Kind == (byte)UnitKind.Minion)
                {
                    barColor = unit.Team == (byte)Team.Blue
                        ? new Color(0.184f, 0.502f, 0.929f)  // #2F80ED crisp Blue Minion
                        : new Color(0.851f, 0.169f, 0.169f); // #D92B2B crisp Red Minion
                }
                else if (MatchSimulation.IsStructure((UnitKind)unit.Kind) && (unit.StatusFlags & 128) != 0)
                {
                    barColor = unit.Team == started.MyTeam
                        ? new Color(0.184f, 0.502f, 0.929f)
                        : new Color(0.76f, 0.20f, 0.20f);
                }
                else if (unit.Id == started.MyUnitId)
                {
                    // Authentic matte emerald green (#1B9E3E) for self overhead bar (Colorblind override handled in MatchHud)
                    barColor = new Color(0.106f, 0.620f, 0.243f);
                }
                else if (unit.Team == started.MyTeam)
                {
                    barColor = new Color(0.184f, 0.502f, 0.929f);
                }

                // Anchor health bar tightly above each unit's head [SCALE-02] (supports both 0.16 offset and 1.16 multiplier conventions):
                float headRatio = GameConfigService.Current.worldScaleAndCamera.healthbarHeadOffsetRatio;
                float headMult = headRatio < 0.5f ? (1f + headRatio) : headRatio;
                float barHeight;
                if (view.Kind == UnitKind.Champion)
                {
                    barHeight = Mathf.Clamp(view.HeadHeight * headMult, 2.05f, 3.25f);
                }
                else if (view.Kind == UnitKind.Tower)
                {
                    barHeight = 5.05f;
                }
                else if (view.Kind == UnitKind.Inhibitor)
                {
                    barHeight = 3.25f;
                }
                else if (view.Kind == UnitKind.Nexus)
                {
                    barHeight = 4.25f;
                }
                else if (view.Kind == UnitKind.Minion)
                {
                    barHeight = Mathf.Clamp(view.HeadHeight * 1.06f, 1.15f, 2.05f);
                }
                else
                {
                    barHeight = Mathf.Clamp(view.HeadHeight * 1.08f, 2.10f, 2.95f);
                }
                Vector3 head = view.transform.position + Vector3.up * (barHeight + (view.Kind == UnitKind.Minion ? 0.05f : 0.08f));
                int level = 0;
                float energyRatio = -1f;
                Color? resourceColor = null;
                ChampionStatsSnapshot stats;
                if (unit.Kind == (byte)UnitKind.Champion && championStats.TryGetValue(unit.Id, out stats))
                {
                    level = stats.Level;
                    ChampionId champId = (ChampionId)unit.Variant;
                    if (champId == ChampionId.Yasuo)
                    {
                        // Authentic League Yasuo Flow bar: cool silver (#C8CCD0) while charging, bright silver-white (#CCD4DC) when full (avoids harsh pure #FFFFFF HUD blowout)
                        energyRatio = Mathf.Clamp01(stats.Flow / YasuoKit.MaxFlow);
                        resourceColor = stats.Flow >= 99.5f
                            ? new Color(0.80f, 0.83f, 0.86f)
                            : new Color(0.74f, 0.77f, 0.80f);
                        view.SetYasuoQ3Aura(alive && stats.WindStacks >= YasuoKit.QMaxStacks);
                    }
                    else if (stats.MaxEnergy > 0f)
                    {
                        energyRatio = Mathf.Clamp01(stats.Energy / stats.MaxEnergy);
                        resourceColor = new Color(0.95f, 0.78f, 0.18f);
                    }
                }

                float dDps = -1f, dTotal = 0f, dLast = 0f;
                if (unit.Kind == (byte)UnitKind.Dummy)
                {
                    dDps = 0f;
                    DummyDpsState tracker;
                    if (dummyDps.TryGetValue(unit.Id, out tracker))
                    {
                        float sinceLast = Time.unscaledTime - tracker.LastHitTime;
                        if (sinceLast > 5f)
                        {
                            dummyDps.Remove(unit.Id);
                        }
                        else
                        {
                            float span = Mathf.Max(1f, tracker.LastHitTime - tracker.FirstHitTime);
                            dDps = tracker.TotalDamage / span;
                            dTotal = tracker.TotalDamage;
                            dLast = tracker.LastHitDamage;
                        }
                    }
                }

                // Strict Turret Tier Plates [UI-01]: ONLY Tier 1 Outer Turret (Variant <= 1) before 14:00 shows 5 plates + shield!
                // Tier 2, Tier 3, and BOTH Nexus Turrets render clean smooth health bars (0 plates, 0 shield icon).
                bool strictTier = GameConfigService.Current.featureFlags.useStrictTurretTierPlates;
                bool isTier1Outer = unit.Kind == (byte)UnitKind.Tower && unit.Variant <= 1;
                float platesExpireSec = GameConfigService.Current.turretAndUiRules.turretPlatesExpireMinute * 60f;
                bool showTurretPlates = (strictTier ? isTier1Outer : unit.Kind == (byte)UnitKind.Tower) && latest.ElapsedSeconds < platesExpireSec;
                bool showTurretShield = strictTier
                    ? showTurretPlates
                    : (unit.Kind == (byte)UnitKind.Tower && (showTurretPlates || (unit.StatusFlags & 128) != 0));
                bool profUi = telemetryHarness != null && telemetryHarness.IsF3Visible;
                if ((unit.StatusFlags & 32) != 0 && (unit.Kind == (byte)UnitKind.Champion || unit.Kind == (byte)UnitKind.Dummy))
                {
                    view.SetDeathMarkExecute(alive && (unit.Health / Mathf.Max(1f, unit.MaxHealth)) <= 0.45f);
                }
                if (profUi) profUiSw.Restart();
                hud.SetHealthBar(unit.Id, head, mainCamera, unit.Health / Mathf.Max(1f, unit.MaxHealth), barColor, alive,
                    (UnitKind)unit.Kind, level, unit.MaxHealth, energyRatio,
                    unit.Shield, resourceColor, unit.StatusFlags, unit.Id == started.MyUnitId,
                    dDps, dTotal, dLast, showTurretShield, showTurretPlates);
                if (profUi) { profUiSw.Stop(); profUi2dMs += profUiSw.Elapsed.TotalMilliseconds; }

                // Practice Tool Turret Range Indicator (100% transparent interior, thin 42u feathered rim)
                // 3 authentic Aggro states: #7CE8FF safe (allied minion tanking), #FFB84D warning (no ally minion in range), #FF3B30 locked on self
                if (unit.Kind == (byte)UnitKind.Tower)
                {
                    view.UpdateTurretDamageState(unit.Health / Mathf.Max(1f, unit.MaxHealth), alive);
                    bool showRange = started.IsPracticeMode && alive && unit.Team != started.MyTeam;
                    if (showRange && views.TryGetValue(started.MyUnitId, out UnitView myChampView))
                    {
                        float distMeters = Vector3.Distance(view.transform.position, myChampView.transform.position);
                        showRange = distMeters <= 15.5f;
                        float turretRangeMeters = WorldScale.ToMeters(775f);
                        bool aggroed = (Time.unscaledTime - myLastTurretAttackedTime < 1.8f) && distMeters <= WorldScale.ToMeters(810f);
                        bool allyMinionTanking = false;
                        if (!aggroed)
                        {
                            foreach (UnitSnapshot other in latest.Units)
                            {
                                if (other.Kind == (byte)UnitKind.Minion && other.Team == started.MyTeam && other.State != (byte)UnitState.Dead)
                                {
                                    float dx = other.X - unit.X;
                                    float dy = other.Y - unit.Y;
                                    if (dx * dx + dy * dy <= 775f * 775f)
                                    {
                                        allyMinionTanking = true;
                                        break;
                                    }
                                }
                            }
                        }
                        Color ringTint = aggroed
                            ? new Color(1.0f, 0.231f, 0.188f, 0.22f)      // #FF3B30 Crimson: locked on self
                            : (!allyMinionTanking && distMeters <= turretRangeMeters + 2.2f
                                ? new Color(1.0f, 0.722f, 0.302f, 0.22f)  // #FFB84D Amber: warning (no ally minion tanking)
                                : new Color(0.486f, 0.910f, 1.0f, 0.22f)); // #7CE8FF Cyan: safe
                        view.SetTurretRangeRing(showRange, ringTint);
                    }
                    else
                    {
                        view.SetTurretRangeRing(false, Color.clear);
                    }
                }

                if (unit.Id == started.MyUnitId)
                {
                    if (Time.unscaledTime >= pingRateLimitNoticeUntil)
                    {
                        hud.SetStatusLine(DescribeStatus(unit));
                    }
                    hud.Abilities.SetChampion((ChampionId)unit.Variant);
                    hud.Shop.SetChampion((ChampionId)unit.Variant);
                    hud.Abilities.ShowHealth(unit.Health, unit.MaxHealth);
                    bool recalling = unit.State == (byte)UnitState.Recalling && unit.TimerRemaining > 0f;
                    hud.Abilities.ShowRecallProgress(recalling, unit.TimerRemaining);
                    bool isDead = unit.State == (byte)UnitState.Dead;
                    MatchAtmosphere.SetDeathDesaturation(isDead);
                    hud.Abilities.ShowDeathTimer(isDead, unit.TimerRemaining);
                }
            }

            UpdateHeroShadowAndSkinBudget();

            // Cập nhật Khung Mục Tiêu (Target Frame góc trên trái) nếu đang chọn hoặc đánh đơn vị địch
            UnitSnapshot inspected = null;
            if (selectedTargetId != 0)
            {
                foreach (UnitSnapshot u in latest.Units)
                {
                    if (u.Id == selectedTargetId && u.State != (byte)UnitState.Dead)
                    {
                        inspected = u;
                        break;
                    }
                }
            }
            ChampionStatsSnapshot inspectedStats = null;
            if (inspected != null)
            {
                championStats.TryGetValue(inspected.Id, out inspectedStats);
            }
            bool profHud = telemetryHarness != null && telemetryHarness.IsF3Visible;
            if (profHud) profUiSw.Restart();
            hud.ShowTarget(inspected, inspectedStats);
            if (profHud) { profUiSw.Stop(); profUi2dMs += profUiSw.Elapsed.TotalMilliseconds; }

            Vector2? camSimFocus = null;
            if (hasMinimapPan)
            {
                camSimFocus = WorldScale.ToSimulation(minimapPanFocus);
            }
            Vector2? moveTargetSim = hasActiveMoveOrder ? (Vector2?)activeMoveOrderSim : null;
            if (hasActiveMoveOrder && views.TryGetValue(started.MyUnitId, out UnitView myV))
            {
                Vector2 mySim = WorldScale.ToSimulation(myV.transform.position);
                if (Vector2.Distance(mySim, activeMoveOrderSim) < 120f)
                {
                    hasActiveMoveOrder = false;
                    moveTargetSim = null;
                }
            }
            if (profHud) profUiSw.Restart();
            hud.Map.Show(latest.Units, latest.Champions, started.MyTeam, started.MyUnitId, camSimFocus, moveTargetSim);
            if (profHud) { profUiSw.Stop(); profUi2dMs += profUiSw.Elapsed.TotalMilliseconds; }

            // Compute authentic Blue vs Red team kill totals for top-right scoreboard
            int blueKills = 0;
            int redKills = 0;
            foreach (UnitSnapshot u in latest.Units)
            {
                if (u.Kind != (byte)UnitKind.Champion) continue;
                ChampionStatsSnapshot cs;
                if (championStats.TryGetValue(u.Id, out cs))
                {
                    if (u.Team == (byte)Team.Blue) blueKills += cs.Kills;
                    else if (u.Team == (byte)Team.Red) redKills += cs.Kills;
                }
            }

            // Highlight hovered or selected enemy with authentic red League target rim outline
            int targetGlowId = hoveredEnemyId != 0 ? hoveredEnemyId : selectedTargetId;
            if (targetGlowId != highlightedUnitId)
            {
                UnitView prev;
                if (highlightedUnitId != 0 && views.TryGetValue(highlightedUnitId, out prev))
                {
                    prev.SetTargetHighlight(false, true);
                }
                highlightedUnitId = targetGlowId;
            }
            UnitView activeGlow;
            if (highlightedUnitId != 0 && views.TryGetValue(highlightedUnitId, out activeGlow))
            {
                activeGlow.SetTargetHighlight(true, true);
            }

            if (profHud) profUiSw.Restart();
            foreach (ChampionStatsSnapshot champion in latest.Champions)
            {
                if (champion.UnitId == started.MyUnitId)
                {
                    hud.ShowScore(champion, latest.ElapsedSeconds, blueKills, redKills);
                    hud.Abilities.Show(champion);
                    hud.Shop.Show(champion);
                }
            }
            if (profHud) { profUiSw.Stop(); profUi2dMs += profUiSw.Elapsed.TotalMilliseconds; }

            UpdateBushInteraction(latest);
        }

        /// <summary>
        /// Pushes live world positions of moving units (_MobaBushActors) and friendly vision sources —
        /// including own champion, allies, and friendly Wards (_MobaBushVision) — to Moba/RiftBush & Moba/RiftFoliage
        /// so reeds physically part around units and illuminate clearly when vision enters a brush.
        /// </summary>
        private void UpdateBushInteraction(MatchSnapshotMessage latest)
        {
            int actorCount = 0;
            int visionCount = 0;
            int fowCount = 0;

            // Pass 1: Prioritize Champions, Clones, Wards, Structures and Dummies so they never get crowded out by distant minions
            foreach (UnitSnapshot unit in latest.Units)
            {
                if (unit.State == (byte)UnitState.Dead)
                {
                    wasInBrush[unit.Id] = false;
                    UnitView deadView;
                    if (views.TryGetValue(unit.Id, out deadView) && deadView != null)
                    {
                        deadView.SetBrushConcealed(false);
                    }
                    continue;
                }
                UnitView view;
                if (!views.TryGetValue(unit.Id, out view) || view == null)
                {
                    continue;
                }

                Vector3 pos = view.transform.position;
                UnitKind kind = (UnitKind)unit.Kind;
                bool isFriendly = unit.Team == started.MyTeam;

                if (isFriendly && fowCount < fowSources.Length)
                {
                    if (kind == UnitKind.Champion || kind == UnitKind.Shadow)
                    {
                        fowSources[fowCount++] = new Vector4(pos.x, pos.y, pos.z, 14.5f);
                    }
                    else if (kind == UnitKind.Ward)
                    {
                        fowSources[fowCount++] = new Vector4(pos.x, pos.y, pos.z, 9.5f);
                    }
                    else if (kind == UnitKind.Tower || kind == UnitKind.Inhibitor || kind == UnitKind.Nexus)
                    {
                        fowSources[fowCount++] = new Vector4(pos.x, pos.y, pos.z, 11.5f);
                    }
                }

                if ((kind == UnitKind.Champion || kind == UnitKind.Shadow || kind == UnitKind.Dummy || kind == UnitKind.Ward) && actorCount < bushActors.Length)
                {
                    float pushRadius = kind == UnitKind.Champion ? 2.45f : (kind == UnitKind.Ward ? 1.30f : 1.95f);
                    bushActors[actorCount++] = new Vector4(pos.x, pos.y, pos.z, pushRadius);

                    if (kind != UnitKind.Ward)
                    {
                        bool inBrush = (unit.StatusFlags & 128) != 0 || MapLayout.BrushIndexAt(new Vec2(unit.X, unit.Y)) > 0;
                        bool prevInBrush;
                        if (wasInBrush.TryGetValue(unit.Id, out prevInBrush) && prevInBrush != inBrush && effects != null)
                        {
                            effects.BushRustle(pos);
                        }
                        wasInBrush[unit.Id] = inBrush;
                        if (kind == UnitKind.Champion || kind == UnitKind.Shadow)
                        {
                            view.SetBrushConcealed(inBrush);
                        }

                        // Emit soft footstep water ripples when moving across the river channel
                        if (unit.State == (byte)UnitState.Moving && MapLayout.IsInRiver(new Vec2(unit.X, unit.Y)) && effects != null)
                        {
                            float lastRipple;
                            if (!lastRiverRippleTime.TryGetValue(unit.Id, out lastRipple) || Time.time - lastRipple >= 0.34f)
                            {
                                lastRiverRippleTime[unit.Id] = Time.time;
                                effects.WaterFootstepRipple(pos);
                            }
                        }
                    }
                }

                if (isFriendly && visionCount < bushVision.Length)
                {
                    if (kind == UnitKind.Ward)
                    {
                        bushVision[visionCount++] = new Vector4(pos.x, pos.y, pos.z, -4.5f);
                    }
                    else if (kind == UnitKind.Champion || kind == UnitKind.Shadow)
                    {
                        bushVision[visionCount++] = new Vector4(pos.x, pos.y, pos.z, 3.8f);
                    }
                }
            }

            // Pass 2: Fill remaining slots with active minions
            foreach (UnitSnapshot unit in latest.Units)
            {
                if (unit.State == (byte)UnitState.Dead || unit.Kind != (byte)UnitKind.Minion)
                {
                    continue;
                }
                UnitView view;
                if (!views.TryGetValue(unit.Id, out view) || view == null)
                {
                    continue;
                }
                Vector3 pos = view.transform.position;
                if (actorCount < bushActors.Length)
                {
                    bushActors[actorCount++] = new Vector4(pos.x, pos.y, pos.z, 1.45f);
                }
                if (unit.Team == started.MyTeam && visionCount < bushVision.Length
                    && ((unit.StatusFlags & 128) != 0 || MapLayout.BrushIndexAt(new Vec2(unit.X, unit.Y)) > 0))
                {
                    bushVision[visionCount++] = new Vector4(pos.x, pos.y, pos.z, 2.5f);
                }
                if (unit.Team == started.MyTeam && fowCount < fowSources.Length)
                {
                    fowSources[fowCount++] = new Vector4(pos.x, pos.y, pos.z, 10.5f);
                }
            }

            // Zero unused slots to keep shader loop deterministic across WebGL drivers
            for (int i = actorCount; i < bushActors.Length; i++) bushActors[i] = Vector4.zero;
            for (int i = visionCount; i < bushVision.Length; i++) bushVision[i] = Vector4.zero;
            for (int i = fowCount; i < fowSources.Length; i++) fowSources[i] = Vector4.zero;

            Shader.SetGlobalVectorArray("_MobaBushActors", bushActors);
            Shader.SetGlobalInt("_MobaBushActorCount", actorCount);
            Shader.SetGlobalVectorArray("_MobaBushVision", bushVision);
            Shader.SetGlobalInt("_MobaBushVisionCount", visionCount);
            Shader.SetGlobalVectorArray("_MobaFowSources", fowSources);
            Shader.SetGlobalInt("_MobaFowSourceCount", fowCount);
            Shader.SetGlobalFloat("_MobaFowEnabled", fowCount > 0 ? 1.0f : 0.0f);
        }

        /// <summary>
        /// Lính và trụ đã chết không còn trong gói trạng thái: bỏ hình và thanh máu của chúng.
        /// </summary>
        private void RemoveVanishedUnits(MatchSnapshotMessage latest)
        {
            HashSet<int> present = new HashSet<int>();
            foreach (UnitSnapshot unit in latest.Units)
            {
                present.Add(unit.Id);
            }

            List<int> vanished = new List<int>();
            foreach (int unitId in views.Keys)
            {
                if (!present.Contains(unitId))
                {
                    vanished.Add(unitId);
                }
            }
            foreach (int unitId in vanished)
            {
                UnitView vanishingView = views[unitId];
                if (vanishingView != null && vanishingView.Kind == UnitKind.Tower)
                {
                    SpawnTurretRubble(vanishingView.Side, vanishingView.transform.position, vanishingView.transform.rotation);
                }
                Destroy(views[unitId].gameObject);
                views.Remove(unitId);
                hud.RemoveHealthBar(unitId);
                StopBurnSound(unitId);
            }
        }

        private void SpawnTurretRubble(Team team, Vector3 position, Quaternion rotation)
        {
            string modelName = team == Team.Blue ? "turretrubble_blue" : "turretrubble_red";
            GameObject rubble = new GameObject("TurretRubble_" + team);
            rubble.transform.SetParent(worldRoot, false);
            rubble.transform.position = position;
            rubble.transform.rotation = rotation;
            LolModel.Create(rubble.transform, modelName);
        }

        /// <summary>Dòng trạng thái trên khung điều khiển: đang về nhà hoặc ẩn trong bụi cỏ; tử vong chỉ hiện số đỏ trên chân dung.</summary>
        private static string DescribeStatus(UnitSnapshot me)
        {
            if (me.State == (byte)UnitState.Dead)
            {
                if (GameConfigService.Current.fountainAndDeath.showFloatingRespawnTextAboveHud)
                {
                    return "Hồi sinh sau " + Mathf.CeilToInt(me.TimerRemaining) + " giây";
                }
                return string.Empty;
            }
            if (me.State == (byte)UnitState.Recalling)
            {
                return "Về nhà sau " + me.TimerRemaining.ToString("0.0") + " giây";
            }
            if ((me.StatusFlags & 128) != 0)
            {
                return "Đang ẩn trong bụi cỏ";
            }
            return string.Empty;
        }

        private void ReadInput()
        {
            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;

            // Update authentic League gauntlet/sword cursor & hovered enemy red rim highlight
            hoveredEnemyId = 0;
            if (mouse != null)
            {
                Vector2 hoverScreen = mouse.position.ReadValue();
                if (!hud.IsPointerOverButton(hoverScreen) && TryGetGroundPoint(hoverScreen, out Vector2 hoverGround))
                {
                    hoveredEnemyId = FindEnemyNear(hoverGround);
                }
                if (hoveredEnemyId != 0)
                {
                    LeagueCursor.ApplyEnemy();
                }
                else
                {
                    LeagueCursor.ApplyNormal();
                }
            }

            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                Vector2 screen = mouse.position.ReadValue();
                if (!hud.IsPointerOverButton(screen))
                {
                    HandleRightClick(screen);
                }
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !pendingNormalCastSlot.HasValue)
            {
                Vector2 screen = mouse.position.ReadValue();
                if (!hud.IsPointerOverButton(screen) && TryGetGroundPoint(screen, out Vector2 clickedPoint))
                {
                    int pickedEnemy = FindEnemyNear(clickedPoint);
                    if (pickedEnemy != 0)
                    {
                        selectedTargetId = pickedEnemy;
                    }
                }
            }

            if (keyboard != null && !hud.Chat.IsTyping)
            {
                if (keyboard.sKey.wasPressedThisFrame)
                {
                    bool shiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                    if (shiftHeld && started.IsPracticeMode && mouse != null && TryGetGroundPoint(mouse.position.ReadValue(), out Vector2 tpAim))
                    {
                        CommandAtPoint(CommandKind.PracticeTeleport, tpAim, 0);
                    }
                    else
                    {
                        CommandSimple(CommandKind.Stop);
                    }
                }
                if (keyboard.bKey.wasPressedThisFrame)
                {
                    CommandSimple(CommandKind.Recall);
                }
            }
        }

        private void HandleRightClick(Vector2 screen)
        {
            if (mainCamera == null)
            {
                return;
            }

            Ray ray = mainCamera.ScreenPointToRay(screen);
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            float distance;
            if (!groundPlane.Raycast(ray, out distance))
            {
                return;
            }

            Vector2 clicked = WorldScale.ToSimulation(ray.GetPoint(distance));
            int enemyId = FindEnemyNear(clicked);
            if (enemyId != 0)
            {
                CommandAttack(enemyId);
                UnitView target;
                if (views.TryGetValue(enemyId, out target))
                {
                    effects.ClickMarker(target.transform.position, new Color(1f, 0.3f, 0.25f));
                }
                return;
            }
            CommandMove(clicked.x, clicked.y);
            Vector3 clickWorld = WorldScale.ToWorld(clicked.x, clicked.y);
            clickWorld.y = MidLaneProps3D.SampleGroundY(clickWorld.x, clickWorld.z);
            effects.ClickMarker(clickWorld, new Color(0.35f, 1f, 0.45f));
        }

        /// <summary>
        /// Đơn vị đối phương gần điểm click nhất (tính cả bán kính thân), để chuột phải vào lính, trụ hay tướng đều đánh được.
        /// </summary>
        private int FindEnemyNear(Vector2 point)
        {
            if (buffer.Latest == null)
            {
                return 0;
            }

            int bestId = 0;
            float bestDistance = float.MaxValue;
            foreach (UnitSnapshot unit in buffer.Latest.Units)
            {
                if (unit.Team == started.MyTeam || unit.State == (byte)UnitState.Dead)
                {
                    continue;
                }
                if (unit.Kind == (byte)UnitKind.Shadow || unit.Kind == (byte)UnitKind.WindWall)
                {
                    continue;
                }
                if (MatchSimulation.IsStructure((UnitKind)unit.Kind) && (unit.StatusFlags & 128) != 0)
                {
                    continue;
                }
                UnitView view;
                if (!views.TryGetValue(unit.Id, out view))
                {
                    continue;
                }
                Vector2 shown = WorldScale.ToSimulation(view.transform.position);
                float distance = Vector2.Distance(shown, point);
                // Authentic League Selection Radius (larger than Gameplay Radius for smooth high-APM right-clicking)
                float selectionRadius = unit.Kind == (byte)UnitKind.Champion ? 125f
                    : (MatchSimulation.IsStructure((UnitKind)unit.Kind) ? Mathf.Max(unit.Radius + 45f, 130f) : 82f);
                if (distance <= selectionRadius && distance < bestDistance)
                {
                    bestId = unit.Id;
                    bestDistance = distance;
                }
            }
            return bestId;
        }

        private bool hasCameraOverride;
        private Vector3 cameraOverrideFocus;
        private float cameraOverrideDistance = -1f;

        /// <summary>Moves the 3D camera to inspect any Riot Map11 coordinate (or clears back to champion follow).</summary>
        public void SetCameraOverride(bool enabled, Vector3 worldFocus, float distanceOverride)
        {
            hasCameraOverride = enabled;
            cameraOverrideFocus = worldFocus;
            cameraOverrideDistance = distanceOverride;
            if (enabled)
            {
                float dist = distanceOverride > 4f ? distanceOverride : PixelView.ActivePerspectiveDistance;
                cameraBase = worldFocus - PixelView.Forward * dist;
                hasCameraBase = true;
            }
        }

        private void FollowCamera()
        {
            if (mainCamera == null)
            {
                return;
            }
            if (hasCameraOverride)
            {
                float dist = cameraOverrideDistance > 4f ? cameraOverrideDistance : PixelView.ActivePerspectiveDistance;
                cameraBase = cameraOverrideFocus - PixelView.Forward * dist;
                mainCamera.orthographic = false;
                mainCamera.fieldOfView = PixelView.PerspectiveFov;
                mainCamera.nearClipPlane = 0.3f;
                mainCamera.farClipPlane = 300f;
                mainCamera.transform.position = cameraBase;
                mainCamera.transform.rotation = PixelView.CameraRotation;
                return;
            }
            UnitView mine;
            if (!views.TryGetValue(started.MyUnitId, out mine))
            {
                return;
            }

            // Spacebar centers camera smoothly onto champion and lights up League's golden vertical beacon + downward arrow.
            // Idle yellow foot ring remains OFF by default unless explicitly enabled in config or Space is held.
            bool spaceHeld = spaceHighlightForced
                || (Keyboard.current != null && !hud.Chat.IsTyping && Keyboard.current.spaceKey.isPressed);
            if (spaceHeld)
            {
                hasMinimapPan = false;
            }
            bool showFootRing = spaceHeld || GameConfigService.Current.worldScaleAndCamera.showIdleYellowFootRing;
            mine.SetSpaceHighlight(showFootRing);

            // Nhìn lùi về phía dưới màn hình một chút để tướng nằm cao hơn thanh kỹ năng ở đáy màn hình.
            Vector3 targetWorld = hasMinimapPan ? minimapPanFocus : mine.transform.position;
            Vector3 focus = targetWorld + new Vector3(0f, 0f, -1.5f);
            Vector3 desired = focus - PixelView.Forward * PixelView.ActivePerspectiveDistance;
            if (!hasCameraBase)
            {
                cameraBase = desired;
                hasCameraBase = true;
            }
            float followSpeed = spaceHeld ? 16f : 8f;
            cameraBase = Vector3.Lerp(cameraBase, desired, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));

            // Rung màn hình khi tướng tung đòn mạnh hoặc bị hất tung.
            Vector3 shake = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= Time.deltaTime;
                float strength = shakeStrength * Mathf.Clamp01(shakeTimer / shakeDuration);
                shake = (PixelView.Right * Random.Range(-1f, 1f) + PixelView.Up * Random.Range(-1f, 1f)) * strength;
            }

            // Camera phối cảnh 3D (FOV 40 độ, nghiêng 56 độ, cự ly 24m) như bản kết xuất chuẩn preview_3d.py của Blender.
            mainCamera.orthographic = false;
            mainCamera.fieldOfView = PixelView.PerspectiveFov;
            mainCamera.nearClipPlane = 0.3f;
            mainCamera.farClipPlane = 250f;
            mainCamera.transform.position = cameraBase + shake;
            mainCamera.transform.rotation = PixelView.CameraRotation;
        }

        private Vector3 cameraBase;
        private bool hasCameraBase;
        private float shakeTimer;
        private float shakeDuration;
        private float shakeStrength;

        /// <summary>Rung màn hình ngắn khi tướng của mình tung đòn mạnh hoặc bị hất tung.</summary>
        private void Shake(float strength, float duration)
        {
            shakeStrength = strength;
            shakeDuration = duration;
            shakeTimer = duration;
        }

        private void RecordDummyDamage(int dummyId, float amount)
        {
            float now = Time.unscaledTime;
            DummyDpsState state;
            if (!dummyDps.TryGetValue(dummyId, out state) || now - state.LastHitTime > 5f)
            {
                state = new DummyDpsState { FirstHitTime = now, LastHitTime = now, TotalDamage = amount, LastHitDamage = amount };
                dummyDps[dummyId] = state;
                return;
            }
            state.LastHitTime = now;
            state.TotalDamage += amount;
            state.LastHitDamage = amount;
        }

        public void SetSpaceHighlightOverride(bool active)
        {
            spaceHighlightForced = active;
        }

        private void HandleMinimapPan(float simX, float simY)
        {
            minimapPanFocus = WorldScale.ToWorld(simX, simY);
            hasMinimapPan = true;
        }

        private void HandleMinimapMoveOrder(float simX, float simY)
        {
            CommandMove(simX, simY);
        }
    }
}
