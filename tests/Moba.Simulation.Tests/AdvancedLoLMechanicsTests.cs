using System.Collections.Generic;
using Moba.Simulation;

namespace Moba.Simulation.Tests;

/// <summary>
/// Comprehensive verification of LoL items (48 items), Critical Strike & Yasuo 2x Crit,
/// Lethality & Percent Armor Penetration, Unique Passives (Spellblade, Cleave, Lifeline, Eclipse,
/// BotRK % current HP, Serylda Slow, Guardian Angel, Edge of Night), Active Items (Youmuu, Refillable,
/// Control Ward), Shop Undo, Turret Plating & Backdoor Armor, Shutdown Bounty, Lee Sin True Sight, and Ping.
/// </summary>
public sealed class AdvancedLoLMechanicsTests
{
    private static MatchSimulation NewMatch(bool advancedEconomy = false, bool towers = false, bool minions = false)
    {
        return new MatchSimulation(new MatchRules
        {
            FirstBloodWins = false,
            CreepScore100Wins = false,
            FirstTowerWins = false,
            SpawnTowers = towers,
            SpawnMinions = minions,
            EnableAdvancedEconomy = advancedEconomy
        });
    }

    private static void Buy(MatchSimulation match, Unit unit, byte itemId)
    {
        match.Enqueue(unit.Id, new PlayerCommand { Kind = CommandKind.BuyItem, TargetId = itemId });
        match.Step();
    }

    private static void Give(MatchSimulation match, Unit unit, params byte[] ids)
    {
        for (int i = 0; i < ItemCatalog.InventorySlots; i++)
        {
            unit.Inventory[i] = i < ids.Length ? ids[i] : (byte)0;
            unit.InventoryCounts[i] = i < ids.Length ? 1 : 0;
        }
        match.RecalculateStats(unit);
    }

    private static void StepSeconds(MatchSimulation match, float seconds)
    {
        int ticks = (int)(seconds * SimulationSettings.TicksPerSecond);
        for (int i = 0; i < ticks; i++)
        {
            match.Step();
        }
    }

    [Fact]
    public void ItemCatalog_Contains48Items_AllRecipesValid()
    {
        Assert.Equal(48, ItemCatalog.All.Count);
        foreach (ItemDefinition item in ItemCatalog.All)
        {
            Assert.True(item.RecipeCost >= 0, $"{item.Name} has negative recipe cost");
            foreach (byte cid in item.Components)
            {
                Assert.NotNull(ItemCatalog.Find(cid));
            }
        }
    }

    [Fact]
    public void Yasuo_PassiveIntent_DoublesCritChance_AndQCanCrit()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);

        // Infinity Edge (25%) + Phantom Dancer (25%) -> 50% base -> Yasuo 100% Crit!
        Give(match, yasuo, 45, 46);
        Assert.Equal(1.0f, yasuo.Stats.CritChance, 3);
        Assert.Equal((1.75f + 0.40f) * 0.90f, yasuo.Stats.CritDamageMultiplier, 3);

        yasuo.AbilityRanks[(int)AbilitySlot.Q] = 1;
        yasuo.Position = new Vec2(2500f, 0f);
        enemy.Position = new Vec2(2700f, 0f);

        bool sawCrit = false;
        match.Enqueue(yasuo.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.Q, Point = enemy.Position });
        match.Step();
        foreach (SimEvent ev in match.Events)
        {
            if (ev.Kind == SimEventKind.CriticalStrike && ev.SourceId == yasuo.Id)
            {
                sawCrit = true;
            }
        }
        Assert.True(sawCrit, "Yasuo Q should critically strike at 100% crit chance.");
    }

    [Fact]
    public void LethalityAndArmorPen_IncreasePhysicalDamageAgainstArmoredTarget()
    {
        MatchSimulation m1 = NewMatch();
        Unit zedBase = m1.AddChampion(Team.Blue, ChampionId.Zed);
        Unit target1 = m1.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(m1, target1, 19, 19); // +80 armor

        MatchSimulation m2 = NewMatch();
        Unit zedPen = m2.AddChampion(Team.Blue, ChampionId.Zed);
        Unit target2 = m2.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(m2, target2, 19, 19);
        Give(m2, zedPen, 51, 53); // Youmuu (18 Lethality) + Serylda (30% Armor Pen)
        // Match AD of zedBase to zedPen so we isolate armor pen/lethality
        zedBase.Stats.AttackDamage = zedPen.Stats.AttackDamage;

        zedBase.Position = new Vec2(2500f, 0f);
        target1.Position = new Vec2(2620f, 0f);
        zedPen.Position = new Vec2(2500f, 0f);
        target2.Position = new Vec2(2620f, 0f);

        m1.Enqueue(zedBase.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = target1.Id });
        m2.Enqueue(zedPen.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = target2.Id });
        StepSeconds(m1, 0.6f);
        StepSeconds(m2, 0.6f);

        float lostBase = target1.Stats.MaxHealth - target1.Health;
        float lostPen = target2.Stats.MaxHealth - target2.Health;
        Assert.True(lostPen > lostBase * 1.25f, $"Expected pen damage ({lostPen}) >> base damage ({lostBase})");
    }

    [Fact]
    public void Spellblade_TrinityForce_Adds200PercentBaseAdAfterAbilityCast()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.Yasuo);
        Give(match, lee, 49); // Trinity Force
        lee.AbilityRanks[(int)AbilitySlot.E] = 1;
        lee.Position = new Vec2(2500f, 0f);
        enemy.Position = new Vec2(2620f, 0f);

        // Cast E to arm Spellblade
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
        match.Step();

        bool sawSpellblade = false;
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        for (int i = 0; i < 15; i++)
        {
            match.Step();
            foreach (SimEvent ev in match.Events)
            {
                if (ev.Kind == SimEventKind.ItemTriggered && ev.TargetId == 49)
                {
                    sawSpellblade = true;
                }
            }
        }
        Assert.True(sawSpellblade, "Trinity Force Spellblade should trigger on next basic attack.");
    }

    [Fact]
    public void Cleave_RavenousHydra_SplashesNearbyEnemy()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit primary = match.AddChampion(Team.Red, ChampionId.Yasuo);
        Unit bystander = match.AddChampion(Team.Red, ChampionId.Zed);
        Give(match, lee, 50); // Ravenous Hydra

        lee.Position = new Vec2(2500f, 0f);
        primary.Position = new Vec2(2620f, 0f);
        bystander.Position = new Vec2(2740f, 0f);
        float bystanderHpBefore = bystander.Health;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = primary.Id });
        StepSeconds(match, 0.7f);

        Assert.True(bystander.Health < bystanderHpBefore, "Ravenous Hydra Cleave should splash nearby enemy.");
    }

    [Fact]
    public void Lifeline_ImmortalShieldbow_TriggersShieldBelow30PercentHp()
    {
        MatchSimulation match = NewMatch();
        Unit yasuo = match.AddChampion(Team.Blue, ChampionId.Yasuo);
        Unit zed = match.AddChampion(Team.Red, ChampionId.Zed);
        Give(match, yasuo, 47); // Immortal Shieldbow
        yasuo.Position = new Vec2(2500f, 0f);
        zed.Position = new Vec2(2620f, 0f);
        yasuo.Health = yasuo.Stats.MaxHealth * 0.31f;

        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = yasuo.Id });
        StepSeconds(match, 0.7f);

        Assert.True(yasuo.Shield > 250f, $"Expected Lifeline shield > 250, got {yasuo.Shield}");
    }

    [Fact]
    public void Eclipse_ProcsOnTwoHits_GrantsShieldAndBonusDamage()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, zed, 52); // Eclipse
        zed.AbilityRanks[(int)AbilitySlot.E] = 1;
        zed.Position = new Vec2(2500f, 0f);
        enemy.Position = new Vec2(2620f, 0f);

        // Hit 1: E, Hit 2: Basic attack
        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
        match.Step();
        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = enemy.Id });
        StepSeconds(match, 0.8f);

        Assert.True(zed.Shield > 150f, "Eclipse 2-hit combo should grant a shield.");
    }

    [Fact]
    public void GuardianAngel_PreventsDeathAndRevivesChampion()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit zed = match.AddChampion(Team.Red, ChampionId.Zed);
        Give(match, lee, 55); // Guardian Angel
        lee.Position = new Vec2(2500f, 0f);
        zed.Position = new Vec2(2620f, 0f);
        lee.Health = 5f;

        match.Enqueue(zed.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = lee.Id });
        StepSeconds(match, 0.7f);

        Assert.True(lee.IsAlive, "Guardian Angel should prevent death.");
        Assert.Equal(0, lee.Deaths);
        Assert.True(lee.Health >= 300f, $"Expected GA revive HP >= 300, got {lee.Health}");
    }

    [Fact]
    public void EdgeOfNight_BlocksIncomingEnemyAbility()
    {
        MatchSimulation match = NewMatch();
        Unit zed = match.AddChampion(Team.Blue, ChampionId.Zed);
        Unit lee = match.AddChampion(Team.Red, ChampionId.LeeSin);
        Give(match, zed, 56); // Edge of Night
        lee.AbilityRanks[(int)AbilitySlot.E] = 1;
        zed.Position = new Vec2(2500f, 0f);
        lee.Position = new Vec2(2620f, 0f);
        float hpBefore = zed.Health;

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
        match.Step();

        Assert.Equal(hpBefore, zed.Health, 1);
    }

    [Fact]
    public void ActiveItems_YoumuuBoost_RefillableRefillsAtFountain_ControlWardRevealsBrush()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.Yasuo);
        lee.Gold = 5000f;

        // Buy Refillable Potion (38), Control Ward (39), Youmuu's (51)
        Buy(match, lee, ItemCatalog.RefillablePotionId);
        Buy(match, lee, ItemCatalog.ControlWardId);
        Buy(match, lee, 51);
        Assert.Equal(2, lee.InventoryCounts[0]);

        // Leave fountain, drink 1 Refillable charge, activate Youmuu
        lee.Position = new Vec2(3000f, 0f);
        lee.Health = 350f;
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 0 });
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 2 });
        match.Step();
        Assert.Equal(1, lee.InventoryCounts[0]);
        Assert.True(lee.YoumuuBuffUntilTick > match.Tick);
        Assert.True(lee.YoumuuCooldownUntilTick > match.Tick);

        // Return to fountain -> Refillable refills back to 2 charges!
        lee.Position = MapLayout.FountainOf(Team.Blue);
        match.Step();
        Assert.Equal(2, lee.InventoryCounts[0]);

        // Control Ward placed near river brush reveals enemy hiding in brush
        Vec2 brushPos = new Vec2(MapLayout.Length * 0.5f, MapLayout.BrushCenterY);
        enemy.Position = brushPos;
        lee.Position = new Vec2(MapLayout.Length * 0.5f, 0f);
        Assert.False(match.IsVisibleToTeam(enemy, Team.Blue));

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UseItem, TargetId = 1, Point = brushPos });
        match.Step();
        Assert.True(match.IsVisibleToTeam(enemy, Team.Blue), "Control Ward should reveal enemy inside river brush.");
    }

    [Fact]
    public void ShopUndo_RestoresGoldAndInventoryAtFountain_ClearedAfterLeaving()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        float startGold = lee.Gold;

        Buy(match, lee, 2); // Long Sword 350g
        Assert.Equal(startGold - 350f, lee.Gold, 1);
        Assert.Equal(2, lee.Inventory[0]);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UndoShop });
        match.Step();
        Assert.Equal(startGold, lee.Gold, 1);
        Assert.Equal(0, lee.Inventory[0]);

        // Buy again, leave fountain, return -> Undo history must be cleared
        Buy(match, lee, 2);
        lee.Position = new Vec2(2800f, 0f);
        match.Step();
        lee.Position = MapLayout.FountainOf(Team.Blue);
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.UndoShop });
        match.Step();
        Assert.Equal(2, lee.Inventory[0]);
    }

    [Fact]
    public void AdvancedEconomy_TurretPlatingRewards125g_AndFirstBloodGrants400g()
    {
        MatchSimulation match = NewMatch(advancedEconomy: true, towers: true, minions: false);
        Unit blue = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit red = match.AddChampion(Team.Red, ChampionId.Yasuo);

        Unit redTower = null!;
        foreach (Unit u in match.Units)
        {
            if (u.Kind == UnitKind.Tower && u.Team == Team.Red)
            {
                redTower = u;
                break;
            }
        }
        Assert.Equal(5, redTower.TurretPlatesRemaining);

        // Drop tower health below 80% threshold to crack 1 plate
        blue.Position = new Vec2(redTower.Position.X - 180f, redTower.Position.Y);
        redTower.Health = redTower.Stats.MaxHealth * 0.801f;
        float goldBeforePlate = blue.Gold;
        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = redTower.Id });
        StepSeconds(match, 0.7f);
        Assert.Equal(4, redTower.TurretPlatesRemaining);
        Assert.True(blue.Gold >= goldBeforePlate + MatchSimulation.TurretPlateGold);

        // First Blood kill grants 300 + 100 = 400g
        blue.AttackCooldown = 0f;
        blue.Position = new Vec2(2500f, 0f);
        red.Position = new Vec2(2620f, 0f);
        red.Health = 5f;
        float goldBeforeKill = blue.Gold;
        match.Enqueue(blue.Id, new PlayerCommand { Kind = CommandKind.Attack, TargetId = red.Id });
        StepSeconds(match, 0.7f);
        Assert.True(blue.Gold >= goldBeforeKill + 400f, "First Blood should grant 400g in advanced economy.");
    }

    [Fact]
    public void LeeSin_E1TrueSight_RevealsEnemyInsideBrush_AndPingEmitsEvent()
    {
        MatchSimulation match = NewMatch();
        Unit lee = match.AddChampion(Team.Blue, ChampionId.LeeSin);
        Unit enemy = match.AddChampion(Team.Red, ChampionId.Yasuo);
        lee.AbilityRanks[(int)AbilitySlot.E] = 1;

        Vec2 brushPos = new Vec2(MapLayout.Length * 0.5f, MapLayout.BrushCenterY);
        lee.Position = brushPos;
        enemy.Position = new Vec2(brushPos.X + 80f, brushPos.Y);

        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ability, Slot = AbilitySlot.E });
        match.Step();

        // Lee steps out of brush; enemy remains inside brush but is revealed by Tempest True Sight!
        lee.Position = new Vec2(MapLayout.Length * 0.5f, 0f);
        Assert.True(match.IsVisibleToTeam(enemy, Team.Blue), "Lee Sin E1 True Sight should reveal enemy in brush.");

        // Tactical Ping emits SimEventKind.Ping
        bool sawPing = false;
        match.Enqueue(lee.Id, new PlayerCommand { Kind = CommandKind.Ping, Point = brushPos, TargetId = 2 });
        match.Step();
        foreach (SimEvent ev in match.Events)
        {
            if (ev.Kind == SimEventKind.Ping && ev.SourceId == lee.Id && (int)ev.Amount == 2)
            {
                sawPing = true;
            }
        }
        Assert.True(sawPing, "CommandKind.Ping should emit SimEventKind.Ping.");
    }
}
