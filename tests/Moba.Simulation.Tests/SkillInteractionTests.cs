using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Cross-ability physics, exact ranges, Spell Shield interactions, Untargetable dodges,
/// dash cancellations, Wind Wall travel blocking, and multi-target/armor-penetration interactions.
/// </summary>
public sealed class SkillInteractionTests
{
    private static MatchSimulation NewMatch(bool spawnTowers = false, bool practiceMode = false)
    {
        MatchRules rules = new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnTowers = spawnTowers,
            SpawnMinions = false,
            PracticeMode = practiceMode
        };
        return new MatchSimulation(rules);
    }

    private static void RunSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)Math.Round(seconds * SimulationSettings.TicksPerSecond);
        for (int index = 0; index < ticks; index++)
        {
            match.Step();
        }
    }

    private static void Learn(MatchSimulation match, Unit unit, int level, params AbilitySlot[] slots)
    {
        unit.Level = level;
        unit.Stats = StatsCatalog.ForChampion(unit.Champion, level);
        unit.Health = unit.Stats.MaxHealth;
        foreach (AbilitySlot slot in slots)
        {
            match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.LevelUpAbility, Slot = slot });
        }
        match.Step();
    }

    private static void Cast(MatchSimulation match, Unit unit, AbilitySlot slot, Vec2 point, int targetId = 0)
    {
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = slot, Point = point, TargetId = targetId });
    }

    private static void ArmSpellShield(Unit target)
    {
        target.ItemHasSpellShield = true;
        target.SpellShieldCooldownUntilTick = 0;
    }

    private static bool IsSpellShieldReady(MatchSimulation match, Unit target)
    {
        return target.ItemHasSpellShield && target.SpellShieldCooldownUntilTick <= match.Tick;
    }

    [Fact]
    public void SpellShield_BlocksLeeSinQ1_NoDamageAndNoQ2Mark()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target = match.AddChampion(Team.Red, ChampionId.Zed);
        lee.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4450f, 0f);
        Learn(match, lee, 6, AbilitySlot.Q);
        ArmSpellShield(target);

        float hpBefore = target.Health;
        Cast(match, lee, AbilitySlot.Q, target.Position);
        RunSeconds(match, 0.5f);

        Assert.Equal(hpBefore, target.Health, 1);
        Assert.False(IsSpellShieldReady(match, target));
        Assert.True(target.ResonateMarkUntilTick < match.Tick);
        Assert.True(lee.RecastUntilTick[(int)AbilitySlot.Q] < match.Tick);
    }

    [Fact]
    public void SpellShield_BlocksLeeSinR_NoDamageAndNoKnockback()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target = match.AddChampion(Team.Red, ChampionId.Yasuo);
        lee.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4200f, 0f);
        Learn(match, lee, 6, AbilitySlot.R);
        ArmSpellShield(target);

        float hpBefore = target.Health;
        Vec2 posBefore = target.Position;
        Cast(match, lee, AbilitySlot.R, Vec2.Zero, target.Id);
        RunSeconds(match, 0.4f);

        Assert.Equal(hpBefore, target.Health, 1);
        Assert.False(IsSpellShieldReady(match, target));
        Assert.False(target.IsAirborne);
        Assert.Equal(posBefore.X, target.Position.X, 1);
    }

    [Fact]
    public void SpellShield_BlocksYasuoQ3AndEQ3_NoKnockup()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit target = match.AddChampion(Team.Red, ChampionId.LeeSin);
        yasuo.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4500f, 0f);
        Learn(match, yasuo, 6, AbilitySlot.Q, AbilitySlot.E);
        yasuo.WindStacks = 2;
        yasuo.WindStacksUntilTick = match.Tick + 200;
        ArmSpellShield(target);

        float hpBefore = target.Health;
        Cast(match, yasuo, AbilitySlot.Q, target.Position);
        RunSeconds(match, 0.6f);

        Assert.Equal(hpBefore, target.Health, 1);
        Assert.False(IsSpellShieldReady(match, target));
        Assert.False(target.IsAirborne);

        // Now test EQ3 circle knockup blocked by Spell Shield.
        yasuo.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4220f, 0f);
        yasuo.AbilityCooldowns[(int)AbilitySlot.Q] = 0f;
        yasuo.AbilityCooldowns[(int)AbilitySlot.E] = 0f;
        yasuo.SweepLockUntilTick.Clear();
        yasuo.WindStacks = 2;
        yasuo.WindStacksUntilTick = match.Tick + 200;

        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, target.Id);
        match.Step();
        ArmSpellShield(target);
        float hpAfterE = target.Health;
        Cast(match, yasuo, AbilitySlot.Q, target.Position);
        match.Step();

        Assert.Equal(hpAfterE, target.Health, 1);
        Assert.False(IsSpellShieldReady(match, target));
        Assert.False(target.IsAirborne);
    }

    [Fact]
    public void SpellShield_BlocksZedR_NoDeathMarkApplied()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        Unit target = match.AddChampion(Team.Red, ChampionId.LeeSin);
        zed.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4400f, 0f);
        Learn(match, zed, 6, AbilitySlot.R);
        ArmSpellShield(target);

        Cast(match, zed, AbilitySlot.R, Vec2.Zero, target.Id);
        match.Step();

        Assert.False(IsSpellShieldReady(match, target));
        Assert.Equal(0L, target.DeathMarkUntilTick);
        Assert.Equal(0, target.DeathMarkSourceId);
    }

    [Fact]
    public void LeeSin_Q2_EnforcesMaxRange1300()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target = match.AddChampion(Team.Red, ChampionId.Yasuo);
        lee.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4500f, 0f);
        Learn(match, lee, 6, AbilitySlot.Q);

        Cast(match, lee, AbilitySlot.Q, target.Position);
        RunSeconds(match, 0.45f);
        Assert.True(target.ResonateMarkUntilTick >= match.Tick);

        // Move target beyond 1300 max range + radius.
        target.Position = new Vec2(4000f + LeeSinKit.Q2MaxRange + target.Stats.Radius + 150f, 0f);
        Cast(match, lee, AbilitySlot.Q, Vec2.Zero);
        match.Step();
        Assert.Null(lee.Displacement);

        // Bring target back inside 1300 range: Q2 now dashes.
        target.Position = new Vec2(4000f + LeeSinKit.Q2MaxRange - 100f, 0f);
        Cast(match, lee, AbilitySlot.Q, Vec2.Zero);
        match.Step();
        Assert.NotNull(lee.Displacement);
        Assert.Equal(DisplacementPurpose.ResonateStrike, lee.Displacement.Purpose);
    }

    [Fact]
    public void LeeSin_Q2_CanBeCancelledMidDashByWardHopWAndFlash()
    {
        // Case 1: Ward-Hop W cancels Q2 mid-flight.
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target = match.AddChampion(Team.Red, ChampionId.Zed);
        lee.Position = new Vec2(4000f, 0f);
        target.Position = new Vec2(4900f, 0f);
        Learn(match, lee, 6, AbilitySlot.Q, AbilitySlot.W);

        Cast(match, lee, AbilitySlot.Q, target.Position);
        RunSeconds(match, 0.6f);
        Assert.True(target.ResonateMarkUntilTick >= match.Tick);

        float hpAfterQ1 = target.Health;
        Cast(match, lee, AbilitySlot.Q, Vec2.Zero);
        RunSeconds(match, 0.1f);
        Assert.NotNull(lee.Displacement);
        Assert.Equal(DisplacementPurpose.ResonateStrike, lee.Displacement.Purpose);

        // Place ward perpendicular and W to it mid-Q2.
        Vec2 wardPos = new Vec2(lee.Position.X, 450f);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.PlaceWard, Point = wardPos });
        match.Step();
        Unit? ward = match.Units.FirstOrDefault(u => u.Kind == UnitKind.Ward && u.Team == Team.Blue);
        Assert.NotNull(ward);

        Cast(match, lee, AbilitySlot.W, Vec2.Zero, ward!.Id);
        match.Step();
        Assert.NotNull(lee.Displacement);
        Assert.Equal(DisplacementPurpose.GuardianDash, lee.Displacement.Purpose);

        RunSeconds(match, 0.6f);
        Assert.Equal(hpAfterQ1, target.Health, 1);
        Assert.True(lee.Position.Y > 300f);

        // Case 2: Flash cancels Q2 mid-flight.
        MatchSimulation match2 = NewMatch();
        Unit lee2 = match2.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target2 = match2.AddChampion(Team.Red, ChampionId.Zed);
        lee2.Position = new Vec2(4000f, 0f);
        target2.Position = new Vec2(4900f, 0f);
        Learn(match2, lee2, 6, AbilitySlot.Q);

        Cast(match2, lee2, AbilitySlot.Q, target2.Position);
        RunSeconds(match2, 0.6f);
        float hp2AfterQ1 = target2.Health;

        Cast(match2, lee2, AbilitySlot.Q, Vec2.Zero);
        RunSeconds(match2, 0.1f);
        match2.Enqueue(lee2.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(lee2.Position.X, -400f) });
        match2.Step();
        Assert.Null(lee2.Displacement);
        RunSeconds(match2, 0.6f);
        Assert.Equal(hp2AfterQ1, target2.Health, 1);
    }

    [Fact]
    public void LeeSin_Q2_DodgedWhenZedBecomesUntargetableWithR()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit zed = match.AddChampion(Team.Red, ChampionId.Zed);
        lee.Position = new Vec2(4000f, 0f);
        zed.Position = new Vec2(4550f, 0f);
        Learn(match, lee, 6, AbilitySlot.Q);
        Learn(match, zed, 6, AbilitySlot.R);

        Cast(match, lee, AbilitySlot.Q, zed.Position);
        RunSeconds(match, 0.4f);
        Assert.True(zed.ResonateMarkUntilTick >= match.Tick);

        float zedHpAfterQ1 = zed.Health;
        Cast(match, lee, AbilitySlot.Q, Vec2.Zero);
        match.Step();

        // Zed casts R right as Lee Sin flies in, becoming untargetable for 0.75s.
        Cast(match, zed, AbilitySlot.R, Vec2.Zero, lee.Id);
        RunSeconds(match, 0.45f);

        Assert.Equal(zedHpAfterQ1, zed.Health, 1);
    }

    [Fact]
    public void LeeSin_R_KnocksBack800AndCollisionScalesWithKickedBonusHealth()
    {
        // Scenario A: Kicked target has no bonus HP.
        MatchSimulation matchA = NewMatch();
        Unit leeA = matchA.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit kickedA = matchA.AddChampion(Team.Red, ChampionId.Yasuo);
        Unit victimA = matchA.AddChampion(Team.Red, ChampionId.Zed);
        leeA.Position = new Vec2(4000f, 0f);
        kickedA.Position = new Vec2(4200f, 0f);
        victimA.Position = new Vec2(4650f, 0f);
        Learn(matchA, leeA, 6, AbilitySlot.R);
        Learn(matchA, kickedA, 6);
        Learn(matchA, victimA, 6);

        float victimAHpBefore = victimA.Health;
        Cast(matchA, leeA, AbilitySlot.R, Vec2.Zero, kickedA.Id);
        RunSeconds(matchA, 0.8f);
        float dmgNoBonus = victimAHpBefore - victimA.Health;
        Assert.Equal(4200f + LeeSinKit.RKnockbackDistance, kickedA.Position.X, 1);

        // Scenario B: Kicked target has +1000 bonus HP.
        MatchSimulation matchB = NewMatch();
        Unit leeB = matchB.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit kickedB = matchB.AddChampion(Team.Red, ChampionId.Yasuo);
        Unit victimB = matchB.AddChampion(Team.Red, ChampionId.Zed);
        leeB.Position = new Vec2(4000f, 0f);
        kickedB.Position = new Vec2(4200f, 0f);
        victimB.Position = new Vec2(4650f, 0f);
        Learn(matchB, leeB, 6, AbilitySlot.R);
        Learn(matchB, kickedB, 6);
        Learn(matchB, victimB, 6);
        kickedB.Stats.MaxHealth += 1000f;
        kickedB.Health = kickedB.Stats.MaxHealth;

        float victimBHpBefore = victimB.Health;
        Cast(matchB, leeB, AbilitySlot.R, Vec2.Zero, kickedB.Id);
        RunSeconds(matchB, 0.8f);
        float dmgWithBonus = victimBHpBefore - victimB.Health;

        Assert.True(dmgWithBonus > dmgNoBonus + 70f,
            $"Expected collision damage with +1000 bonus HP ({dmgWithBonus:F1}) to significantly exceed base ({dmgNoBonus:F1}).");
    }

    [Fact]
    public void Yasuo_WindWall_TravelsFrom60To400AndBlocksPointBlankProjectile()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit lee = match.AddChampion(Team.Red, ChampionId.LeeSin);
        yasuo.Position = new Vec2(4000f, 0f);
        lee.Position = new Vec2(4160f, 0f);
        Learn(match, yasuo, 6, AbilitySlot.W);
        Learn(match, lee, 6, AbilitySlot.Q);

        // Yasuo casts W right as Lee Sin shoots Q from point-blank (160u away).
        float yasuoHpBefore = yasuo.Health;
        Cast(match, yasuo, AbilitySlot.W, lee.Position);
        Cast(match, lee, AbilitySlot.Q, yasuo.Position);
        match.Step();

        Unit? wall = match.Units.FirstOrDefault(u => u.Kind == UnitKind.WindWall);
        Assert.NotNull(wall);
        // Wall starts near Yasuo (60u) rather than teleporting to 400u behind Lee Sin.
        Assert.True(Vec2.Distance(yasuo.Position, wall!.Position) < 160f);

        RunSeconds(match, 0.35f);

        // Wall should have blocked Lee Sin's point-blank Q and reached 400u.
        Assert.Equal(yasuoHpBefore, yasuo.Health, 1);
        Assert.True(yasuo.ResonateMarkUntilTick < match.Tick);
        Assert.Equal(yasuo.Position.X + YasuoKit.WDistance, wall.Position.X, 1);
    }

    [Fact]
    public void Yasuo_SweepingBlade_AllowsWindWallAndFlashCancelMidDash()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.Zed);
        yasuo.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4300f, 0f);
        Learn(match, yasuo, 6, AbilitySlot.W, AbilitySlot.E);

        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, enemy.Id);
        match.Step();
        Assert.NotNull(yasuo.Displacement);

        // Cast W mid-E dash.
        Cast(match, yasuo, AbilitySlot.W, enemy.Position);
        match.Step();
        Assert.Contains(match.Units, u => u.Kind == UnitKind.WindWall);

        // Flash mid-E cancels the dash cleanly.
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Flash, Point = new Vec2(yasuo.Position.X, 400f) });
        match.Step();
        Assert.Null(yasuo.Displacement);
        Assert.True(yasuo.Position.Y > 300f);
    }

    [Fact]
    public void Yasuo_LastBreath_FreezesLeeSinKick_DamagesAllAirborne_AndGrants50PctBonusArmorPenOnCrit()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit kicked = match.AddChampion(Team.Red, ChampionId.Zed);
        Unit bystander = match.AddChampion(Team.Red, ChampionId.LeeSin);

        lee.Position = new Vec2(4000f, 0f);
        yasuo.Position = new Vec2(4050f, 180f);
        kicked.Position = new Vec2(4200f, 0f);
        bystander.Position = new Vec2(4420f, 0f);

        Learn(match, lee, 6, AbilitySlot.R);
        Learn(match, yasuo, 6, AbilitySlot.R);
        Learn(match, kicked, 6);
        Learn(match, bystander, 6);

        // Give kicked target +120 bonus armor and Yasuo 100% crit chance to verify 50% bonus armor pen.
        kicked.Stats.Armor += 120f;
        yasuo.Stats.CritChance = 1f;

        // Lee Sin kicks primary target into bystander (0.25s travel in Patch 26.21) -> mid-flight at 0.12s both are airborne.
        Cast(match, lee, AbilitySlot.R, Vec2.Zero, kicked.Id);
        RunSeconds(match, 0.12f);
        Assert.True(kicked.IsAirborne);
        Assert.True(bystander.IsAirborne);

        float kickedXAtUlt = kicked.Position.X;
        float kickedHpBeforeR = kicked.Health;
        float bystanderHpBeforeR = bystander.Health;

        // Yasuo casts R on kicked target.
        Cast(match, yasuo, AbilitySlot.R, Vec2.Zero, kicked.Id);
        match.Step();

        // Both airborne targets must take Yasuo R damage.
        Assert.True(kicked.Health < kickedHpBeforeR);
        Assert.True(bystander.Health < bystanderHpBeforeR);
        Assert.True(yasuo.LastBreathArmorPenUntilTick > match.Tick);

        // Kicked target's knockback trajectory must be frozen in place during Yasuo R suspension.
        RunSeconds(match, 0.4f);
        Assert.Equal(kickedXAtUlt, kicked.Position.X, 1);

        // Verify crit damage with Last Breath buff exceeds crit damage without buff against +120 bonus armor.
        float hpBeforeBuffCrit = kicked.Health;
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = kicked.Id });
        RunSeconds(match, 0.6f);
        float critWithBuff = hpBeforeBuffCrit - kicked.Health;

        // Remove buff and attack once more for direct comparison.
        yasuo.LastBreathArmorPenUntilTick = 0;
        yasuo.AttackCooldown = 0f;
        kicked.Health = kicked.Stats.MaxHealth;
        float hpBeforePlainCrit = kicked.Health;
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = kicked.Id });
        RunSeconds(match, 0.6f);
        float critWithoutBuff = hpBeforePlainCrit - kicked.Health;

        Assert.True(critWithBuff > critWithoutBuff * 1.20f,
            $"Expected Yasuo R crit armor-pen hit ({critWithBuff:F1}) to exceed plain crit ({critWithoutBuff:F1}) by >20%.");
    }

    [Fact]
    public void Zed_W2_Enforces1950MaxRange_AndR2WorksGloballyAfter05sDelay()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        zed.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4400f, 0f);
        Learn(match, zed, 6, AbilitySlot.W, AbilitySlot.R);

        // W2 out of 1950 range is rejected without consuming recast window.
        Cast(match, zed, AbilitySlot.W, new Vec2(4500f, 0f));
        match.Step();
        zed.Position = new Vec2(4500f + ZedKit.WSwapMaxRange + 200f, 0f);
        Cast(match, zed, AbilitySlot.W, Vec2.Zero);
        match.Step();
        Assert.True(zed.Position.X > 6500f);
        Assert.True(zed.RecastUntilTick[(int)AbilitySlot.W] >= match.Tick);

        // Move back inside 1950 range -> W2 swaps.
        zed.Position = new Vec2(4500f + ZedKit.WSwapMaxRange - 150f, 0f);
        Cast(match, zed, AbilitySlot.W, Vec2.Zero);
        match.Step();
        Assert.Equal(4500f, zed.Position.X, 1);

        // R2 locked for 0.5s, then works globally even > 3000u away.
        zed.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4400f, 0f);
        Cast(match, zed, AbilitySlot.R, Vec2.Zero, enemy.Id);
        match.Step();

        zed.Position = new Vec2(7500f, 0f);
        Cast(match, zed, AbilitySlot.R, Vec2.Zero);
        match.Step();
        Assert.Equal(7500f, zed.Position.X, 1);

        RunSeconds(match, ZedKit.RSwapDelaySeconds + 0.05f);
        Cast(match, zed, AbilitySlot.R, Vec2.Zero);
        match.Step();
        Assert.Equal(4000f, zed.Position.X, 1);
    }

    [Fact]
    public void Projectile_DoesNotHitEnemyStandingBehindCaster()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit behind = match.AddChampion(Team.Red, ChampionId.Zed);
        lee.Position = new Vec2(4000f, 0f);
        behind.Position = new Vec2(3945f, 0f); // Standing right behind Lee Sin.
        Learn(match, lee, 6, AbilitySlot.Q);

        float hpBefore = behind.Health;
        // Fire Q strictly to the right (+X).
        Cast(match, lee, AbilitySlot.Q, new Vec2(4900f, 0f));
        RunSeconds(match, 0.5f);

        Assert.Equal(hpBefore, behind.Health, 1);
        Assert.True(behind.ResonateMarkUntilTick < match.Tick);
    }

    [Fact]
    public void PracticeDummy_IsHittableByYasuoQAndEAndZedE()
    {
        MatchSimulation match = NewMatch(practiceMode: true);
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        yasuo.Position = new Vec2(4000f, 0f);
        zed.Position = new Vec2(4200f, 0f);
        Learn(match, yasuo, 6, AbilitySlot.Q, AbilitySlot.E);
        Learn(match, zed, 6, AbilitySlot.E);

        // Spawn practice dummy at (4250, 0).
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.PracticeSpawnDummy, Point = new Vec2(4250f, 0f) });
        match.Step();
        Unit? dummy = match.Units.FirstOrDefault(u => u.Kind == UnitKind.Dummy);
        Assert.NotNull(dummy);

        // Yasuo Q hits dummy and grants Wind Stack.
        float hp0 = dummy!.Health;
        Cast(match, yasuo, AbilitySlot.Q, dummy.Position);
        match.Step();
        Assert.True(dummy.Health < hp0);
        Assert.Equal(1, yasuo.WindStacks);

        // Yasuo E dashes through dummy and deals damage.
        float hp1 = dummy.Health;
        Cast(match, yasuo, AbilitySlot.E, Vec2.Zero, dummy.Id);
        match.Step();
        Assert.True(dummy.Health < hp1);
        Assert.NotNull(yasuo.Displacement);

        // Zed E hits dummy.
        float hp2 = dummy.Health;
        Cast(match, zed, AbilitySlot.E, Vec2.Zero);
        match.Step();
        Assert.True(dummy.Health < hp2);
    }

    [Fact]
    public void Knockback_DoesNotClipTargetInsideStructureCore()
    {
        MatchSimulation match = NewMatch(spawnTowers: true);
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit target = match.AddChampion(Team.Red, ChampionId.Yasuo);
        Unit? tower = match.Units.FirstOrDefault(u => u.Kind == UnitKind.Tower && u.Team == Team.Red);
        Assert.NotNull(tower);

        // Place target in front of tower so kick vector passes directly into tower center.
        Vec2 toTower = (tower!.Position - new Vec2(tower.Position.X - 600f, tower.Position.Y)).Normalized();
        target.Position = tower.Position - toTower * (tower.Stats.Radius + target.Stats.Radius + 120f);
        lee.Position = target.Position - toTower * 180f;
        Learn(match, lee, 6, AbilitySlot.R);

        Cast(match, lee, AbilitySlot.R, Vec2.Zero, target.Id);
        RunSeconds(match, 0.9f);

        float distToTower = Vec2.Distance(target.Position, tower.Position);
        Assert.True(distToTower >= tower.Stats.Radius + target.Stats.Radius - 1f,
            $"Target clipped into tower core: dist={distToTower:F1}, min={tower.Stats.Radius + target.Stats.Radius:F1}");
    }

    [Fact]
    public void Zed_ContemptForTheWeak_EmitsPassiveProcEventBelowHalfHp()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        zed.Position = new Vec2(4000f, 0f);
        enemy.Position = new Vec2(4140f, 0f);
        enemy.Health = enemy.Stats.MaxHealth * 0.40f;

        bool sawPassiveProc = false;
        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        for (int i = 0; i < 30; i++)
        {
            match.Step();
            if (match.Events.Any(e => e.Kind == SimEventKind.PassiveProc && e.SourceId == zed.Id && e.TargetId == enemy.Id && e.Amount > 0f))
            {
                sawPassiveProc = true;
                break;
            }
        }
        Assert.True(sawPassiveProc, "Expected Zed's Contempt for the Weak to emit SimEventKind.PassiveProc.");
    }
}
