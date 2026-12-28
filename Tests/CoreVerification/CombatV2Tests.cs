using System;
using System.Collections.Generic;
using AreArpg.Core;

/// <summary>
/// Issue #127, phase 1 for the player, with the owner's decisions of 2026-11-23: actions with windup, impact and
/// recovery, stamina, dodge, a held guard, potions that work on their effect tick, no free heal on slot 2, and armor
/// with protection 0/15/30/45 % and healing 100/75/50/25 % weighted by slot. Legacy worlds keep instant combat.
/// </summary>
public static class CombatV2Tests
{
    public static void Run(Action<bool, string> check)
    {
        StandingChainInputs(check);
        GreatswordUsesFourAcceptedStrokes(check);
        ImportedWeaponFamiliesUseFourAcceptedPrimaryStrokes(check);
        LegacyWorldsKeepInstantCombat(check);
        HasteReceiptsAreCanonical(check);
        HasteShortensOnlyPrimaryAndHeavyRecovery(check);
        HasteKeepsTwoTickRecoveryInputs(check);
        HasteTimingIsCapturedAndHashed(check);
        HasteKeepsLegacyAndOtherActions(check);
        HasteReplaysWithTheSameInputs(check);
        HasteCheckpointsKeepCommittedEffects(check);
        CriticalImpactReceipt(check);
        StrikeLandsOnItsImpactTickOnce(check);
        ImpactsDoNotRepeatAfterDefeat(check);
        WeaponArchetypesSetTheTiming(check);
        HandProfilesAcrossMasteryLevels(check);
        HeavyStrikeAndRuinCostFocusAndStamina(check);
        AttacksRequireTheirFullStaminaCost(check);
        StaminaRefillsAfterFiveRestingTicks(check);
        DodgeMovesAndAvoidsOnlyDuringItsUntouchableTicks(check);
        GuardBlocksFromTheFrontForStamina(check);
        GuardBreakLetsHalfThrough(check);
        PotionWorksOnlyOnItsEffectTick(check);
        SlotTwoNoLongerHealsForFree(check);
        ArmorProtectsAndHindersHealingBySlot(check);
        CombatAndArmorSurviveTheSave(check);
        CheckpointsDuringStrikeAndDrinkKeepCommittedEffects(check);
        OrdinaryArenaHealthCheckpoint(check);
        EnemiesWindUpBeforeTheyHit(check);
        EnemiesFollowTheIssueTable(check);
        HostileVillagersAnnounceTheirBlow(check);
        BearAndRattlerFollowTheIssueTable(check);
        RattlerTempoTests.Run(check);
        GuardBreaksAreCountedForThePresentation(check);
        BearRecoveryAllowsDodgeThenHealingFlask(check);
        EmberWardenSwingIsNotAPulse(check);
        EnemiesAnnounceTheirBlowAtTheCompanion(check);
        RecoveryPauseSurvivesSaveAndLoad(check);
        AnnouncedVillagerBlowIsSavedAndNeedsSight(check);
        WarningsNameTheirAttackAndTarget(check);
        SameInputsGiveTheSameWorld(check);
        // Revision 8 (owner 2026-12-16: slower, heavier, "Kraft und Wucht"): the tempo tables, the stamina rule that
        // makes stamina count, and the readers that keep revision-7 saves and the longer swings loading.
        TempoTablesOfRevisionEight(check);
        NoStaminaRegenWhileAnAttackRuns(check);
        StrikesPerFullStaminaBar(check);
        RevisionSevenSavesStillLoad(check);
        // Combat path A (owner 2026-12-16): stance, stagger and knockdown run with the combat v2 suite.
        CombatPoiseTests.Run(check);
    }

    private static readonly Dictionary<string, LootItem> HasteReceipts = new Dictionary<string, LootItem>();

    // These are declared loot fixtures: Generate, CollectItem and the save reader validate each actual receipt.
    // No affix, rarity, weapon stat or cooldown is assigned by the test.
    private static LootItem GiveHasteFixture(CharacterProgression p, string fixture)
    {
        p.Equipment.Enable(p);
        var ordinal = p.LootOrdinal + 1;
        string key = fixture + "/" + ordinal;
        if (!HasteReceipts.TryGetValue(key, out var receipt))
        {
            var catalog = fixture.StartsWith("max-", StringComparison.Ordinal) ? LootCatalog.Version2 : LootCatalog.Version3;
            for (ulong seed = 1; seed <= 2000000; seed++)
            {
                var candidate = catalog.Generate(seed, 1, 1, 3, 3, ordinal);
                var item = p.Equipment.ForItem(candidate);
                int haste = item.Bonus(WeaponAffix.Haste);
                bool wanted = fixture == "max-sword" ? item.Definition.Family == WeaponFamily.Sword && !item.Definition.TwoHanded && haste == 2250 :
                    fixture == "max-dagger" ? item.Definition.Family == WeaponFamily.Dagger && haste == 2250 :
                    fixture == "max-shield" ? item.Definition.Family == WeaponFamily.Shield && haste == 2250 :
                    item.Definition.Id == "glut.12" && (fixture == "high" ? haste >= 2000 :
                        fixture == "zero" ? haste == 0 : fixture == "small" ? haste >= 500 && haste < 1250 :
                        fixture == "heavy-threshold" && haste >= 1250 && haste < 1429);
                if (!wanted) continue;
                receipt = candidate;
                HasteReceipts.Add(key, receipt);
                Console.WriteLine("HASTE_FIXTURE " + key + " catalog=" + catalog.Revision + " seed=" + seed +
                    " definition=" + item.Definition.Id + " rarity=" + item.Rarity + " haste=" + haste);
                break;
            }
        }
        if (receipt == null) throw new Exception("No canonical Haste fixture: " + key);
        p.RecordKill();
        if (!p.CollectItem(receipt)) throw new Exception("Rejected Haste receipt: " + key);
        return receipt;
    }

    private static void QuietHasteEncounter(ArenaSimulation world)
    {
        foreach (var monster in world.Monsters)
        {
            monster.Xmm = 20000;
            monster.Zmm = 20000;
            monster.AttackCooldownTicks = 100000;
        }
    }

    private static ArenaSimulation HasteWorld(string fixture, out CharacterProgression p, bool v2 = true)
    {
        p = new CharacterProgression();
        if (v2) p.UseCombatV2();
        var item = GiveHasteFixture(p, fixture);
        var world = new ArenaSimulation(904, p, 1, LootCatalog.Version3);
        if (!world.TryEquipWeapon(item.KillOrdinal)) throw new Exception("Haste fixture could not equip");
        QuietHasteEncounter(world);
        return world;
    }

    private static ArenaSimulation MaximumHasteWorld(out CharacterProgression p, string weaponFixture = "max-sword")
    {
        p = new CharacterProgression();
        p.UseCombatV2();
        var sword = GiveHasteFixture(p, weaponFixture);
        var shield = GiveHasteFixture(p, "max-shield");
        var world = new ArenaSimulation(905, p, 1, LootCatalog.Version2);
        if (!world.TryEquipWeapon(sword.KillOrdinal) || !world.TryEquipWeapon(shield.KillOrdinal))
            throw new Exception("Maximum Haste fixture is not a legal hand combination");
        QuietHasteEncounter(world);
        return world;
    }

    private static void HasteReceiptsAreCanonical(Action<bool, string> check)
    {
        foreach (string fixture in new[] { "high", "zero", "small", "heavy-threshold" })
        {
            HasteWorld(fixture, out var p);
            string save = p.SaveString();
            check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
                loaded.Equipment.Bonus(WeaponAffix.Haste) == p.Equipment.Bonus(WeaponAffix.Haste),
                "haste-canonical-receipt-save-" + fixture);
        }
        var maximum = MaximumHasteWorld(out var hands);
        check(hands.Equipment.Bonus(WeaponAffix.Haste) == 4500 &&
            hands.Equipment.Weapon.Bonus(WeaponAffix.Haste) == 2250 && hands.Equipment.Shield.Bonus(WeaponAffix.Haste) == 2250,
            "haste-real-legendary-weapon-plus-shield-reaches-legal-maximum");
        string combined = hands.SaveString();
        check(CharacterProgression.TryLoad(combined, out var restored) && restored.SaveString() == combined &&
            restored.Equipment.Bonus(WeaponAffix.Haste) == 4500, "haste-maximum-hands-survive-real-save-validation");
        var twoHanded = GiveHasteFixture(hands, "high");
        ulong hash = maximum.ComputeWorldHash();
        check(!maximum.TryEquipWeapon(twoHanded.KillOrdinal) && maximum.ComputeWorldHash() == hash,
            "haste-maximum-does-not-bypass-two-handed-shield-rule");
    }

    private static void HasteShortensOnlyPrimaryAndHeavyRecovery(Action<bool, string> check)
    {
        var cases = new[] { ("high", 5, 7), ("zero", 6, 8), ("small", 6, 8), ("heavy-threshold", 6, 7) };
        foreach (var sample in cases)
        for (int slot = 0; slot <= 1; slot++)
        {
            var world = HasteWorld(sample.Item1, out var p);
            var baseline = slot == 0 ? CombatV2Rules.Primary(p.Equipment.Weapon.Definition) : CombatV2Rules.Heavy(p.Equipment.Weapon.Definition);
            int stamina = world.Stamina, focus = world.Resource;
            check(world.ActivateSkill(slot).Activated, "haste-accepted-" + sample.Item1 + "-" + slot);
            var actual = world.CurrentActionTiming;
            check(actual.Recovery == (slot == 0 ? sample.Item2 : sample.Item3), "haste-effective-recovery-" + sample.Item1 + "-" + slot);
            check(actual.Startup == baseline.Startup && actual.Active == baseline.Active && actual.Stamina == baseline.Stamina,
                "haste-keeps-startup-active-and-cost-" + sample.Item1 + "-" + slot);
            check(world.Stamina == stamina - baseline.Stamina && world.Resource == focus - SkillCatalog.Get(slot).FocusCost,
                "haste-pays-stamina-and-focus-once-" + sample.Item1 + "-" + slot);
            int impacts = 0;
            for (int tick = 1; tick <= actual.Total; tick++)
            {
                world.Step();
                if (world.Impacts.Count > 0)
                {
                    impacts += world.Impacts.Count;
                    check(tick == baseline.Startup + 1, "haste-impact-tick-unchanged-" + sample.Item1 + "-" + slot);
                }
                if (tick < actual.Total)
                {
                    ulong hash = world.ComputeWorldHash();
                    check(!world.ActivateSkill(slot).Activated && world.ComputeWorldHash() == hash,
                        "haste-cannot-start-before-recovery-" + sample.Item1 + "-" + slot + "-" + tick);
                }
            }
            check(impacts == 1 && world.ActionKind == CombatActionKind.None && world.Resource == focus - SkillCatalog.Get(slot).FocusCost,
                "haste-one-impact-and-no-second-charge-" + sample.Item1 + "-" + slot);
            ulong ended = world.CurrentTick;
            check(world.ActivateSkill(slot).Activated && world.CurrentTick == ended && world.ActionSequence == 2,
                "haste-next-real-action-at-effective-end-" + sample.Item1 + "-" + slot);
        }
        check(CombatV2Rules.Revision == 10, "haste-action-rule-revision-is-explicit");
    }

    private static void HasteKeepsTwoTickRecoveryInputs(Action<bool, string> check)
    {
        // Revision 8: the one-handed sword recovers four ticks, which the legal maximum Haste eases to three. The
        // dagger's three recovery ticks reach the two-tick floor; a dagger with a shield has no chain of its own, so
        // the chain inputs are read on the sword and the shield, and the dodge after the floor on the dagger.
        var floor = MaximumHasteWorld(out _, "max-dagger");
        check(floor.ActivateSkill(0).Activated && floor.CurrentActionTiming.Recovery == 2, "haste-maximum-primary-keeps-two-recovery-ticks");
        var world = MaximumHasteWorld(out _);
        var chain = new AreArpg.UnityClient.StandingMeleeChain();
        chain.Observe(world, false);
        check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 0 && world.CurrentActionTiming.Recovery == 3,
            "haste-maximum-sword-primary-keeps-three-recovery-ticks");
        for (int tick = 0; tick < world.CurrentActionTiming.Startup + 1; tick++) world.Step();
        check(world.ActionPhase == CombatPhase.Active && chain.Buffer(world, 0) && chain.TakeReady(world) == -1,
            "haste-impact-tap-buffers-without-starting-early");
        world.Step();
        check(world.ActionPhase == CombatPhase.Recovery && chain.Buffer(world, 0) && chain.Buffer(world, 0) && chain.TakeReady(world) == -1,
            "haste-short-recovery-remains-observable-and-buffers-once");
        // Every recovery tick still left (two of the three) holds the buffered tap back.
        bool waited = true;
        int recoveryLeft = 0, recovery = world.CurrentActionTiming.Recovery;
        while (world.ActionKind != CombatActionKind.None) { waited &= chain.TakeReady(world) == -1; world.Step(); recoveryLeft++; }
        check(waited && recovery == 3 && recoveryLeft == recovery - 1, "haste-buffered-primary-waits-through-every-recovery-tick");
        check(chain.TakeReady(world) == 0 && chain.TakeReady(world) == -1 && world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 1,
            "haste-buffered-primary-starts-only-after-real-action-end");

        var dodge = MaximumHasteWorld(out _, "max-dagger");
        check(dodge.ActivateSkill(0).Activated, "haste-dodge-fixture-started");
        for (int tick = 0; tick < dodge.CurrentActionTiming.Startup + 1; tick++) dodge.Step();
        check(!dodge.StartDodge(10000, 0), "haste-dodge-cannot-cancel-impact");
        dodge.Step();
        int stamina = dodge.Stamina;
        check(dodge.ActionPhase == CombatPhase.Recovery && dodge.CurrentActionTiming.Recovery == 2 && dodge.StartDodge(10000, 0) &&
            dodge.ActionKind == CombatActionKind.Dodge && dodge.Stamina == stamina - dodge.DodgeStaminaCost &&
            dodge.CurrentActionTiming.Total == CombatV2Rules.Dodge.Total, "haste-short-recovery-still-allows-normal-dodge");
    }

    private static void HasteTimingIsCapturedAndHashed(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        var high = GiveHasteFixture(p, "high");
        var ordinary = GiveHasteFixture(p, "zero");
        string saved = p.SaveString();
        bool loadedA = CharacterProgression.TryLoad(saved, out var a);
        bool loadedB = CharacterProgression.TryLoad(saved, out var b);
        check(loadedA && loadedB, "haste-hash-fixtures-load");
        var fast = new ArenaSimulation(906, a, 1, LootCatalog.Version3);
        var slow = new ArenaSimulation(906, b, 1, LootCatalog.Version3);
        QuietHasteEncounter(fast); QuietHasteEncounter(slow);
        check(fast.TryEquipWeapon(high.KillOrdinal) && slow.TryEquipWeapon(ordinary.KillOrdinal) &&
            fast.ActivateSkill(0).Activated && slow.ActivateSkill(0).Activated && fast.TryEquipWeapon(ordinary.KillOrdinal),
            "haste-hash-fixture-accepts-then-equips-the-same-current-weapon");
        check(fast.CurrentActionTiming.Recovery == 5 && slow.CurrentActionTiming.Recovery == 6,
            "haste-running-timing-is-captured-before-equipment-change");
        for (int tick = 0; tick < 7; tick++) { fast.Step(); slow.Step(); }
        bool cooldownsEqual = true;
        for (int slot = 0; slot < fast.Cooldowns.Length; slot++) cooldownsEqual &= fast.Cooldowns[slot] == slow.Cooldowns[slot];
        check(a.SaveString() == b.SaveString() && fast.ActionKind == slow.ActionKind && fast.ActionTick == slow.ActionTick &&
            fast.ActionSequence == slow.ActionSequence && fast.Stamina == slow.Stamina && fast.Resource == slow.Resource && cooldownsEqual,
            "haste-hash-pair-has-equal-current-equipment-and-visible-action-state");
        check(fast.ComputeWorldHash() != slow.ComputeWorldHash(), "haste-effective-running-timing-changes-world-hash");
        for (int tick = 0; tick < 15; tick++) { fast.Step(); slow.Step(); }
        check(fast.ActionKind == CombatActionKind.None && slow.ActionKind == CombatActionKind.None &&
            fast.ComputeWorldHash() == slow.ComputeWorldHash(), "haste-idle-hash-does-not-retain-finished-action-timing");
    }

    private static void HasteKeepsLegacyAndOtherActions(Action<bool, string> check)
    {
        var legacy = HasteWorld("high", out var p, false);
        check(!legacy.CombatV2 && legacy.AttackCooldown(0) == 4 && legacy.AttackCooldown(1) == 4,
            "haste-legacy-cooldown-rounding-is-unchanged");
        var target = legacy.Monsters[0]; target.Xmm = 650; target.Zmm = 0;
        int health = target.Health;
        check(legacy.ActivateSkill(0).Activated && target.Health < health && legacy.ActionKind == CombatActionKind.None,
            "haste-legacy-strike-remains-instant");
        string save = p.SaveString();
        check(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save && loaded.CombatVersion == 1,
            "haste-legacy-save-remains-legacy");

        var world = HasteWorld("high", out var current);
        check(world.ActivateSkill(3).Activated && world.CurrentActionTiming.Total == CombatV2Rules.Ruin.Total &&
            world.CurrentActionTiming.Recovery == CombatV2Rules.Ruin.Recovery, "haste-does-not-retime-ruin");
        for (int tick = 0; tick < CombatV2Rules.Ruin.Total; tick++) world.Step();
        current.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        check(world.DrinkPotion(PotionType.Heal) && world.CurrentActionTiming.Total == CombatV2Rules.Drink.Total,
            "haste-does-not-retime-drinking");
        for (int tick = 0; tick < CombatV2Rules.Drink.Total; tick++) world.Step();
        world.SetGuard(true); world.Step();
        check(world.CurrentActionTiming.Startup == CombatV2Rules.GuardRaiseTicks &&
            world.CurrentActionTiming.Recovery == CombatV2Rules.GuardLowerTicks, "haste-does-not-retime-guard");
    }

    private static void HasteReplaysWithTheSameInputs(Action<bool, string> check)
    {
        var a = HasteWorld("high", out _);
        var b = HasteWorld("high", out _);
        int accepted = 0;
        for (int tick = 0; tick < 200; tick++)
        {
            if (tick % 11 == 0 || tick % 47 == 0)
            {
                int slot = tick % 47 == 0 ? 1 : 0;
                bool started = a.ActivateSkill(slot).Activated;
                check(started == b.ActivateSkill(slot).Activated, "haste-replay-acceptance-" + tick);
                if (started) accepted++;
            }
            if (tick % 79 == 0)
                check(a.StartDodge(10000, 0) == b.StartDodge(10000, 0), "haste-replay-dodge-" + tick);
            a.Step(); b.Step();
            check(a.ComputeWorldHash() == b.ComputeWorldHash(), "haste-replay-state-" + tick);
        }
        check(accepted > 8, "haste-replay-contains-real-accepted-actions");
    }

    private static void HasteCheckpointsKeepCommittedEffects(Action<bool, string> check)
    {
        var p = CharacterProgression.CreateEntryProfile();
        p.UseCombatV2();
        var receipt = GiveHasteFixture(p, "high");
        // This common enemy does not always drop. Choose a real catalog origin that does, then earn it in combat.
        // The drop is seeded by the tick of the kill: the two-handed mace (revision 8: 7/1/6) lands on tick 8.
        const int impactTick = 8;
        ulong seed = 907;
        LootItem expectedDrop;
        while (((expectedDrop = LootCatalog.Version3.Generate(seed, 1, impactTick, 1, 0, p.LootOrdinal + 1)) == null ||
            !LootCatalog.KeepCombatDrop(expectedDrop)) && seed < 1907) seed++;
        check(expectedDrop != null && LootCatalog.KeepCombatDrop(expectedDrop), "haste-checkpoint-has-canonical-drop-origin");
        Console.WriteLine("HASTE_CHECKPOINT_ORIGIN seed=" + seed + " catalog=3 depth=1 tick=" + impactTick + " enemy=1 kind=0 ordinal=" + (p.LootOrdinal + 1));
        var world = new ArenaSimulation(seed, p, 1, LootCatalog.Version3);
        check(world.TryEquipWeapon(receipt.KillOrdinal), "haste-checkpoint-equips-real-receipt");
        QuietHasteEncounter(world);
        var target = world.Monsters[0]; target.Xmm = 650; target.Zmm = 0;
        // Test the killing blow, not a one-shot from full health. OpeningDamage covers the full-health limit.
        target.Health = 30;
        world.ApplyEnvironmentalDamage(70);
        int player = world.PlayerHealth, enemy = target.Health;
        var kills = p.LifetimeKills;
        check(world.ActivateSkill(0).Activated, "haste-checkpoint-primary-accepted");
        world.Step();
        ArenaSimulation Load(string token)
        {
            if (!CharacterProgression.TryLoad(token, out var restored)) throw new Exception("Haste health checkpoint rejected");
            var run = new ArenaSimulation(restored.HealthCheckpointSeedOr(0), restored, 1, LootCatalog.Version3);
            if (!run.ResumeHealthCheckpoint()) throw new Exception("Haste health checkpoint owner rejected");
            QuietHasteEncounter(run);
            return run;
        }
        var before = Load(world.SaveHealthCheckpoint());
        check(before.PlayerHealth == player && before.Monsters[0].Health == enemy && before.ActionKind == CombatActionKind.None &&
            before.Progression.Equipment.Bonus(WeaponAffix.Haste) == p.Equipment.Bonus(WeaponAffix.Haste),
            "haste-windup-save-restores-real-gear-wounds-and-idle");
        for (int tick = 0; tick < 12; tick++) before.Step();
        check(before.Progression.LifetimeKills == kills && before.Monsters[0].Health == enemy && before.Impacts.Count == 0,
            "haste-windup-load-does-not-invent-an-impact");
        for (int tick = 1; tick <= impactTick; tick++) // into the recovery: the blow lands on tick impactTick
        {
            world.Step();
            foreach (var impact in world.Impacts)
                Console.WriteLine("HASTE_CHECKPOINT_IMPACT tick=" + world.CurrentTick + " target=" + impact.HasTarget +
                    " damage=" + impact.TotalDamage + " hits=" + impact.Hits + " kills=" + impact.Kills +
                    " enemyHealth=" + target.Health + " enemyMax=" + target.MaxHealth + " drops=" + world.GroundLoot.Count);
        }
        Console.WriteLine("HASTE_CHECKPOINT_STATE enemy=" + target.Id + " initialHealth=" + enemy + " health=" + target.Health +
            " maxHealth=" + target.MaxHealth + " phase=" + world.ActionPhase + " actionTick=" + world.ActionTick +
            " player=" + world.PlayerHealth + " kills=" + p.LifetimeKills + " drops=" + world.GroundLoot.Count);
        check(target.IsDead && world.ActionPhase == CombatPhase.Recovery && world.GroundLoot.Count == 1 &&
            world.GroundLoot[0].Item.StableHash == expectedDrop.StableHash,
            "haste-canonical-enemy-dies-once-before-short-recovery-save");
        int committedHealth = world.PlayerHealth;
        var trained = p.WeaponMastery.Experience(WeaponFamily.Mace);
        string committed = world.SaveHealthCheckpoint();
        var after = Load(committed);
        check(after.ActionKind == CombatActionKind.None && after.Monsters[0].IsDead && after.Monsters[0].LootGranted &&
            after.PlayerHealth == committedHealth && after.Progression.LifetimeKills == kills + 1 &&
            after.Progression.WeaponMastery.Experience(WeaponFamily.Mace) == trained && after.GroundLoot.Count == 1 &&
            after.GroundLoot[0].Item.StableHash == expectedDrop.StableHash &&
            after.Progression.TryGetSection("combat", out var combat) && combat == "2", "haste-recovery-save-keeps-token-two-and-committed-kill");
        int drops = after.GroundLoot.Count;
        for (int tick = 0; tick < 15; tick++) after.Step();
        check(after.GroundLoot.Count == drops && after.Progression.LifetimeKills == kills + 1 &&
            after.Progression.WeaponMastery.Experience(WeaponFamily.Mace) == trained && after.Impacts.Count == 0,
            "haste-recovery-load-never-repeats-loot-training-or-impact");
    }

    private static void StandingChainInputs(Action<bool, string> check)
    {
        var w = V2World(891, out var p);
        var chain = new AreArpg.UnityClient.StandingMeleeChain();
        for (int swing = 0; swing < 5; swing++)
        {
            chain.Observe(w, false);
            check(w.ActivateSkill(0).Activated, "standing-chain-real-attack-" + swing);
            check(chain.Accept(w, 0) == swing % 4, "standing-chain-stage-" + swing);
            int duration = w.CurrentActionTiming.Total;
            while (w.ActionTick < w.CurrentActionTiming.Startup + 1) w.Step(); // the impact tick
            check(chain.Buffer(w, 0) && chain.TakeReady(w) == -1, "standing-chain-impact-tap-not-early-hit-" + swing);
            w.Step();
            check(chain.Buffer(w, 0) && chain.Buffer(w, 0), "standing-chain-window-" + swing);
            while (w.ActionTick < duration - 1) w.Step();
            check(chain.TakeReady(w) < 0, "standing-chain-no-early-hit-" + swing);
            w.Step(); check(chain.TakeReady(w) == 0 && chain.TakeReady(w) < 0, "standing-chain-only-one-" + swing);
        }
        chain.Observe(w, true);
        check(w.ActivateSkill(0).Activated && chain.Accept(w, 0) == 0, "standing-chain-interrupt-resets");
        while (w.ActionTick < w.CurrentActionTiming.Total - 1) w.Step();
        check(chain.Buffer(w, 0), "standing-chain-last-tick");
        chain.Observe(w, true);
        w.Step();
        check(chain.TakeReady(w) < 0, "standing-chain-interrupt-clears-buffer");

        var equipped = V2World(891, out var equippedProgression);
        var gear = equippedProgression.Equipment;
        foreach (var id in new[] { RegionalRelic.M_Wehrsaebel, RegionalRelic.M_Lotklinge,
            RegionalRelic.R_Rippenschild, RegionalRelic.R_Scharrbeil })
            gear.ClaimRegionalRelic(equippedProgression, id);
        equipped.TrySetRegionalRelicEquipped(RegionalRelic.M_Wehrsaebel, true);
        check(AreArpg.UnityClient.StandingMeleeChain.Form(gear) == AreArpg.UnityClient.MeleeForm.Greatsword,
            "standing-chain-two-handed-sabre");
        equipped.TrySetRegionalRelicEquipped(RegionalRelic.M_Lotklinge, true);
        check(AreArpg.UnityClient.StandingMeleeChain.Form(gear) == AreArpg.UnityClient.MeleeForm.Sword,
            "standing-chain-single-hand-lotklinge");
        chain.Observe(equipped, false);
        check(equipped.ActivateSkill(0).Activated && chain.Accept(equipped, 0) == 0,
            "standing-chain-new-world-start");
        while (equipped.ActionTick < equipped.CurrentActionTiming.Total - 1) equipped.Step();
        check(!chain.Buffer(equipped, 1) && chain.Buffer(equipped, 0), "standing-chain-matching-button");
        equipped.TrySetRegionalRelicEquipped(RegionalRelic.R_Rippenschild, true);
        chain.Observe(equipped, false);
        equipped.Step();
        check(chain.TakeReady(equipped) < 0 &&
            AreArpg.UnityClient.StandingMeleeChain.Form(gear) == AreArpg.UnityClient.MeleeForm.SwordShield,
            "standing-chain-equip-shield-clears-buffer");
        equipped.TrySetRegionalRelicEquipped(RegionalRelic.R_Rippenschild, false);
        equipped.TrySetRegionalRelicEquipped(RegionalRelic.R_Scharrbeil, true);
        check(AreArpg.UnityClient.StandingMeleeChain.Form(gear) == AreArpg.UnityClient.MeleeForm.GreatAxe,
            "standing-chain-two-handed-scharrbeil");
    }

    private static void GreatswordUsesFourAcceptedStrokes(Action<bool, string> check)
    {
        var world = V2World(892, out var progression);
        progression.Equipment.ClaimRegionalRelic(progression, RegionalRelic.M_Wehrsaebel);
        check(world.TrySetRegionalRelicEquipped(RegionalRelic.M_Wehrsaebel, true), "greatsword-chain-equipped");
        var chain = new AreArpg.UnityClient.StandingMeleeChain();
        for (int stroke = 0; stroke < 5; stroke++)
        {
            CatchBreath(world, CombatV2Rules.Primary(progression.Equipment.Weapon.Definition).Stamina);
            chain.Observe(world, false);
            check(world.ActivateSkill(0).Activated, "greatsword-chain-authorized-" + stroke);
            check(chain.Accept(world, 0) == stroke % 4, "greatsword-chain-stage-" + stroke);
            int duration = world.CurrentActionTiming.Total;
            for (int tick = 0; tick < duration - 1; tick++) world.Step();
            check(chain.Buffer(world, 0), "greatsword-chain-buffer-" + stroke);
            world.Step();
            check(chain.TakeReady(world) == 0 && chain.TakeReady(world) == -1, "greatsword-chain-consumes-once-" + stroke);
        }
    }

    private static void ImportedWeaponFamiliesUseFourAcceptedPrimaryStrokes(Action<bool, string> check)
    {
        var profiles = new[]
        {
            (WeaponFamily.Dagger, false), (WeaponFamily.Axe, false),
            (WeaponFamily.Mace, false), (WeaponFamily.Mace, true),
            (WeaponFamily.Spear, true), (WeaponFamily.Staff, true)
        };
        foreach (var profile in profiles)
        {
            var world = V2World(893, out var progression);
            var receipt = GiveImportedChainWeapon(progression, profile.Item1, profile.Item2);
            string name = profile.Item1 + (profile.Item2 ? "-2h" : "-1h");
            check(world.TryEquipWeapon(receipt.KillOrdinal), "imported-chain-equipped-" + name);
            string equippedSave = progression.SaveString();
            check(CharacterProgression.TryLoad(equippedSave, out var restored) &&
                restored.SaveString() == equippedSave, "imported-chain-valid-equipment-receipt-" + name);
            var chain = new AreArpg.UnityClient.StandingMeleeChain();
            for (int stroke = 0; stroke < 5; stroke++)
            {
                CatchBreath(world, CombatV2Rules.Primary(progression.Equipment.Weapon.Definition).Stamina);
                chain.Observe(world, false);
                int staminaBefore = world.Stamina;
                check(world.ActivateSkill(0).Activated, "imported-chain-core-accepted-" + name + "-" + stroke);
                var timing = world.CurrentActionTiming;
                check(world.Stamina == staminaBefore - timing.Stamina,
                    "imported-chain-core-charges-once-" + name + "-" + stroke);
                ulong hash = world.ComputeWorldHash();
                check(chain.Accept(world, 0) == stroke % 4,
                    "imported-chain-four-stroke-index-" + name + "-" + stroke);
                check(world.ComputeWorldHash() == hash,
                    "imported-chain-index-is-not-authority-" + name + "-" + stroke);
                int windowTick = timing.Startup + timing.Active + 1;
                while (world.ActionTick < windowTick - 1) world.Step();
                check(chain.Buffer(world, 0) && chain.TakeReady(world) == -1,
                    "imported-chain-impact-tap-without-early-action-" + name + "-" + stroke);
                world.Step();
                hash = world.ComputeWorldHash();
                check(chain.Buffer(world, 0) && chain.Buffer(world, 0),
                    "imported-chain-recovery-tap-" + name + "-" + stroke);
                check(world.ComputeWorldHash() == hash && chain.TakeReady(world) == -1,
                    "imported-chain-no-early-action-" + name + "-" + stroke);
                while (world.ActionKind != CombatActionKind.None) world.Step();
                check(chain.TakeReady(world) == 0 && chain.TakeReady(world) == -1,
                    "imported-chain-single-follow-up-" + name + "-" + stroke);
            }
            // These families already use their fourth imported clip for the heavy attack.
            // Adding primary chains must leave that independent fallback intact.
            while (world.Stamina < CombatV2Rules.Heavy(progression.Equipment.Weapon.Definition).Stamina) world.Step();
            check(world.ActivateSkill(1).Activated && chain.Accept(world, 1) == -1,
                "imported-chain-preserves-heavy-fallback-" + name);
            while (world.ActionKind != CombatActionKind.None) world.Step();
            while (world.Stamina < world.MaxStamina) world.Step();

            chain.Observe(world, false);
            check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == 0,
                "imported-chain-new-primary-after-heavy-" + name);
            while (world.ActionTick < world.CurrentActionTiming.Total - 1) world.Step();
            check(chain.Buffer(world, 0), "imported-chain-interrupt-fixture-" + name);
            chain.Observe(world, true);
            world.Step();
            check(chain.TakeReady(world) == -1, "imported-chain-movement-clears-tap-" + name);

            if (!profile.Item2)
            {
                var shield = Give(progression, WeaponFamily.Shield);
                check(world.TryEquipWeapon(shield.KillOrdinal), "imported-chain-shield-equipped-" + name);
                chain.Observe(world, false);
                check(world.ActivateSkill(0).Activated && chain.Accept(world, 0) == -1,
                    "imported-chain-does-not-invent-shield-pose-" + name);
            }
        }
    }

    /// <summary>
    /// Revision 8: no stamina comes back while an attack runs, so a full bar carries only three to eight primaries struck
    /// back to back. A player who chains five strokes catches his breath between two of them, within the chain's hold.
    /// </summary>
    private static void CatchBreath(ArenaSimulation world, int cost)
    {
        for (int tick = 0; tick < AreArpg.UnityClient.StandingMeleeChain.HoldTicks && world.Stamina < cost; tick++) world.Step();
    }

    internal static LootItem GiveImportedChainWeapon(CharacterProgression progression, WeaponFamily family, bool twoHanded)
    {
        progression.Equipment.Enable(progression);
        for (ulong seed = 1; seed <= 20000; seed++)
        {
            var receipt = LootCatalog.Version3.Generate(seed, 1, 1, 3, 3, progression.LifetimeKills + 1);
            var weapon = progression.Equipment.ForItem(receipt);
            if (weapon == null || weapon.Definition.Family != family || weapon.Definition.TwoHanded != twoHanded) continue;
            progression.RecordKill();
            if (!progression.CollectItem(receipt)) throw new Exception("Imported-chain equipment receipt rejected");
            return receipt;
        }
        throw new Exception("No catalog weapon for imported chain " + family + "/" + twoHanded);
    }

    /// <summary>Revision 7's enemy windups (before the slow tempo), only to build the saves that revision wrote.</summary>
    internal static int Revision7Windup(MonsterRole role, int kind) =>
        role == MonsterRole.None ? (kind == 1 ? 6 : kind >= 2 ? 9 : 5) :
        role == MonsterRole.Shield ? 6 : role == MonsterRole.Ranged ? 7 : role == MonsterRole.Elite ? 8 : 5;
    /// <summary>Revision 7's enemy recoveries (before the slow tempo), only to build the saves that revision wrote.</summary>
    internal static int Revision7Recovery(MonsterRole role, int kind) =>
        role == MonsterRole.None ? (kind == 1 ? 10 : kind >= 2 ? 6 : 11) :
        role == MonsterRole.Shield ? 10 : role == MonsterRole.Ranged ? 14 : role == MonsterRole.Elite ? 9 : 11;
    /// <summary>The cooldowns a revision-7 creature held while its blow was announced: recovery + 2 up to recovery + 1 + windup.</summary>
    internal static void Revision7Band(MonsterRole role, int kind, out int low, out int high)
    {
        low = Revision7Recovery(role, kind) + 2;
        high = Revision7Recovery(role, kind) + 1 + Revision7Windup(role, kind);
    }

    private static string Timing(ActionTiming t) => t.Startup + "/" + t.Active + "/" + t.Recovery + "/" + t.Stamina;

    /// <summary>Every hand a hero can carry: the catalog, both armories of the final crypt, the regional relics and the loot of version 3.</summary>
    private static List<WeaponDefinition> EveryHand()
    {
        var hands = new SortedDictionary<string, WeaponDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < WeaponCatalog.Count; i++) hands[WeaponCatalog.Get(i).Id] = WeaponCatalog.Get(i);
        for (ulong seed = 1; seed <= 2500; seed++)
        {
            var receipt = LootCatalog.Version4.GenerateFlagged(seed, 3, 50, 42, 2, seed, LootCatalog.FinalCryptFlag | LootCatalog.BossFlag);
            if (receipt != null) { var weapon = new WeaponItem(receipt).Definition; hands[weapon.Id] = weapon; }
        }
        var owner = new CharacterProgression();
        owner.Equipment.Enable(owner);
        for (ulong seed = 1; seed <= 4000; seed++)
        {
            var receipt = LootCatalog.Version3.Generate(seed, 1, 1, 3, 3, 1);
            var weapon = receipt == null ? null : owner.Equipment.ForItem(receipt)?.Definition;
            if (weapon != null) hands[weapon.Id] = weapon;
        }
        foreach (var id in RegionalRelics.All)
        {
            var weapon = RegionalRelics.HandDefinition(id);
            if (weapon != null) hands[weapon.Id] = weapon;
        }
        return new List<WeaponDefinition>(hands.Values);
    }

    /// <summary>
    /// Revision 8 tables. Hero primaries per weapon class (the weight goes into the windup, anchored on Dark Souls 3);
    /// heavy = startup + 2 + startup / 3, recovery + 2, half again the stamina. Enemy windups 7/8/10/11 and recoveries
    /// 16 to 21: each recovery grew by at least its revision-7 windup, and every whole swing stays below the companion
    /// mark of the saves. The dodge is a shorter, slower, heavier roll; the combat walk stays at 4.6 m/s.
    /// </summary>
    private static void TempoTablesOfRevisionEight(Action<bool, string> check)
    {
        check(Timing(CombatV2Rules.Primary(null)) == "3/1/4/12" && Timing(CombatV2Rules.Heavy(null)) == "6/1/6/18",
            "combat-v2-tempo-starter-primary-3-1-4-and-heavy-6-1-6");
        var classes = new (string name, WeaponFamily family, bool twoHanded, string primary, string heavy)[]
        {
            ("dagger", WeaponFamily.Dagger, false, "2/1/3/12", "4/1/5/18"),
            ("sword-1h", WeaponFamily.Sword, false, "3/1/4/17", "6/1/6/26"),
            ("axe-1h", WeaponFamily.Axe, false, "4/1/5/22", "7/1/7/33"),
            ("mace-1h", WeaponFamily.Mace, false, "4/1/5/22", "7/1/7/33"),
            ("spear", WeaponFamily.Spear, true, "4/1/5/24", "7/1/7/36"),
            ("staff", WeaponFamily.Staff, true, "4/1/5/24", "7/1/7/36"),
            ("bow", WeaponFamily.Bow, true, "5/1/5/20", "8/1/7/30"),
            // Owner representative 2026-12-16 (option A): two-handed strikes cost 24, so a full bar carries the whole
            // four-stroke chain (attack_04) like a one-handed mace or a spear, each stroke still the heaviest.
            ("sword-2h", WeaponFamily.Sword, true, "5/1/5/24", "8/1/7/36"),
            ("axe-2h", WeaponFamily.Axe, true, "6/1/6/24", "10/1/8/36"),
            ("mace-2h", WeaponFamily.Mace, true, "7/1/6/24", "11/1/8/36"),
        };
        var hands = EveryHand();
        foreach (var c in classes)
        {
            // Spears, staves and bows have one timing however they are carried.
            bool anyHand = c.family == WeaponFamily.Spear || c.family == WeaponFamily.Staff || c.family == WeaponFamily.Bow;
            int seen = 0;
            bool all = true;
            foreach (var weapon in hands)
            {
                if (weapon.Family != c.family || (!anyHand && weapon.TwoHanded != c.twoHanded)) continue;
                seen++;
                all &= Timing(CombatV2Rules.Primary(weapon)) == c.primary && Timing(CombatV2Rules.Heavy(weapon)) == c.heavy;
            }
            check(seen > 0 && all, "combat-v2-tempo-primary-" + c.primary.Replace('/', '-') + "-and-heavy-" + c.heavy.Replace('/', '-') + "-" + c.name);
        }
        check(Timing(CombatV2Rules.Ruin) == "6/1/8/20" && Timing(CombatV2Rules.Drink) == "5/1/3/0" &&
            CombatV2Rules.GuardRaiseTicks == 1 && CombatV2Rules.GuardLowerTicks == 1 && CombatV2Rules.GuardHoldStaminaPerTick == 3 &&
            CombatV2Rules.GuardBreakTicks == 6 && SkillCatalog.Get(1).FocusCost == 25,
            "combat-v2-tempo-keeps-ruin-drink-guard-and-heavy-focus");
        check(Timing(CombatV2Rules.Dodge) == "1/3/5/25" && CombatV2Rules.DodgeSpeedMmPerTick == 260 &&
            CombatV2Rules.Dodge.Total * CombatV2Rules.DodgeSpeedMmPerTick == 2340, "combat-v2-tempo-dodge-1-3-5-at-260-mm-per-tick-covers-2-34-m");
        check(CombatV2Rules.CombatSpeedMmPerTick == 460, "combat-v2-tempo-combat-walk-stays-460-mm-per-tick");

        var enemies = new (string name, MonsterRole role, int kind, int windup, int recovery)[]
        {
            ("ghoul", MonsterRole.None, 0, 7, 16), ("knight", MonsterRole.None, 1, 8, 17), ("heavy-boss", MonsterRole.None, 2, 11, 18),
            ("ember-warden-swing", MonsterRole.None, 3, 11, 18), ("grunt", MonsterRole.Melee, 0, 7, 16), ("swarm", MonsterRole.Swarm, 0, 7, 16),
            ("shield-bearer", MonsterRole.Shield, 0, 8, 17), ("shaman-and-archer", MonsterRole.Ranged, 0, 8, 21),
            ("warrior-and-charger", MonsterRole.Elite, 0, 10, 19),
        };
        foreach (var e in enemies)
            check(CombatV2Rules.EnemyWindupTicks(e.role, e.kind) == e.windup && CombatV2Rules.EnemyRecoveryTicks(e.role, e.kind) == e.recovery,
                "combat-v2-tempo-enemy-" + e.name + "-winds-up-" + e.windup + "-recovers-" + e.recovery);
        check(CombatV2Rules.VillagerWindupTicks == 5 && CombatV2Rules.VillagerRecoveryTicks == 15, "combat-v2-tempo-villagers-keep-5-and-15");
        bool cap = true, grows = true;
        foreach (MonsterRole role in Enum.GetValues(typeof(MonsterRole)))
            for (int kind = 0; kind <= 3; kind++)
            {
                int swing = CombatV2Rules.EnemyWindupTicks(role, kind) + 1 + CombatV2Rules.EnemyRecoveryTicks(role, kind);
                cap &= swing <= 30 && swing <= MonsterState.LongestSavedCooldownFor(role, kind);
                grows &= CombatV2Rules.EnemyRecoveryTicks(role, kind) - Revision7Recovery(role, kind) >= Revision7Windup(role, kind);
            }
        check(cap && MonsterState.LongestSavedCooldownOfAnyRole == 30 && MonsterState.LongestSavedCooldownOfAnyRole < MonsterState.SavedCompanionTarget,
            "combat-v2-tempo-every-whole-swing-is-saved-below-the-companion-mark");
        check(grows, "combat-v2-tempo-every-recovery-grew-by-at-least-its-revision-7-windup");
    }

    /// <summary>
    /// Revision 8: a stamina spend used to be refunded on the action's own ticks from the sixth on, so every slower action
    /// paid for itself. Now no stamina comes back on a tick on which a strike, a heavy strike or Ruin runs; the five-tick
    /// delay still counts from the spend, and the guard and the dodge keep their rule.
    /// </summary>
    private static void NoStaminaRegenWhileAnAttackRuns(Action<bool, string> check)
    {
        var w = V2World(24, out _);
        foreach (int slot in new[] { 1, 0, 3 })
        {
            check(w.ActivateSkill(slot).Activated, "combat-v2-tempo-stamina-attack-starts-" + slot);
            check(w.StaminaDelayTicks == w.CurrentActionTiming.Total, "combat-v2-tempo-stamina-delay-counts-the-whole-attack-" + slot);
            int paid = w.Stamina;
            ulong started = w.CurrentTick;
            bool flat = true;
            while (w.ActionKind != CombatActionKind.None) { w.Step(); flat &= w.Stamina == paid; }
            check(flat && w.CurrentTick - started > (ulong)CombatV2Rules.StaminaRegenDelayTicks + 1,
                "combat-v2-tempo-no-stamina-regen-while-the-attack-runs-" + slot);
            w.Step();
            check(w.Stamina == Math.Min(w.MaxStamina, paid + CombatV2Rules.StaminaRegenPerTick),
                "combat-v2-tempo-stamina-regen-resumes-on-the-first-idle-tick-" + slot);
            for (int i = 0; i < 40 && w.Stamina < w.MaxStamina; i++) w.Step();
        }
        var d = V2World(25, out _);
        check(d.StartDodge(10000, 0), "combat-v2-tempo-stamina-dodge-starts");
        int afterDodge = d.Stamina;
        for (int i = 0; i < CombatV2Rules.Dodge.Total; i++) d.Step();
        check(d.ActionKind == CombatActionKind.None && d.Stamina == afterDodge + (CombatV2Rules.Dodge.Total - CombatV2Rules.StaminaRegenDelayTicks) * CombatV2Rules.StaminaRegenPerTick,
            "combat-v2-tempo-the-dodge-keeps-its-regen-from-the-sixth-tick");
    }


    /// <summary>
    /// The presentation hears a broken guard by a counter, like BlockedAttacks and DodgedAttacks (weapon pack 2026-12-17):
    /// only a blow that breaks a raised guard counts, not a blocked blow and not a blow after the guard was lowered.
    /// </summary>
    private static void GuardBreaksAreCountedForThePresentation(Action<bool, string> check)
    {
        var w = V2World(27, out _);
        w.SetGuard(true);
        for (int i = 0; i < 4 && !w.GuardRaised; i++) w.Step();
        check(w.GuardRaised && w.GuardBreaks == 0, "combat-v2-guard-break-setup-guard-up-nothing-broken");
        int blocked = w.BlockedAttacks;
        w.ReceiveBlowFrom(60, w.PlayerXmm, w.PlayerZmm + 1500);
        check(w.BlockedAttacks == blocked + 1 && w.GuardBreaks == 0, "combat-v2-a-blocked-blow-is-no-guard-break");
        for (int i = 0; i < 200 && w.Stamina > 0; i++) w.Step();
        check(w.GuardRaised, "combat-v2-guard-break-setup-guard-held-while-the-stamina-ran-out");
        w.ReceiveBlowFrom(400, w.PlayerXmm, w.PlayerZmm + 1500);
        check(w.GuardBreaks == 1 && w.BlockedAttacks == blocked + 1, "combat-v2-a-blow-on-an-emptied-guard-counts-one-break");

        var lowered = V2World(28, out _);
        lowered.SetGuard(true);
        for (int i = 0; i < 4 && !lowered.GuardRaised; i++) lowered.Step();
        lowered.SetGuard(false);
        for (int i = 0; i < 4 && lowered.GuardRaised; i++) lowered.Step();
        lowered.ReceiveBlowFrom(400, lowered.PlayerXmm, lowered.PlayerZmm + 1500);
        check(!lowered.GuardRaised && lowered.GuardBreaks == 0, "combat-v2-a-blow-after-the-guard-was-lowered-is-no-break");
    }

    /// <summary>With no regen while attacking, a full bar of 100 carries this many primaries struck back to back.</summary>
    private static void StrikesPerFullStaminaBar(Action<bool, string> check)
    {
        var rows = new (string name, WeaponFamily? family, bool twoHanded, int strikes)[]
        {
            ("starter", null, false, 8), ("dagger", WeaponFamily.Dagger, false, 8), ("sword-1h", WeaponFamily.Sword, false, 5),
            ("axe-1h", WeaponFamily.Axe, false, 4), ("mace-1h", WeaponFamily.Mace, false, 4), ("spear", WeaponFamily.Spear, true, 4),
            ("staff", WeaponFamily.Staff, true, 4), ("bow", WeaponFamily.Bow, true, 5), ("sword-2h", WeaponFamily.Sword, true, 4),
            ("axe-2h", WeaponFamily.Axe, true, 4), ("mace-2h", WeaponFamily.Mace, true, 4),
        };
        foreach (var row in rows)
        {
            var w = V2World(26, out var p);
            if (row.family.HasValue)
                check(w.TryEquipWeapon(GiveImportedChainWeapon(p, row.family.Value, row.twoHanded).KillOrdinal), "combat-v2-tempo-bar-setup-equips-" + row.name);
            check(w.Stamina == CombatV2Rules.StaminaMax && w.MaxStamina == CombatV2Rules.StaminaMax, "combat-v2-tempo-bar-setup-full-bar-" + row.name);
            int strikes = 0;
            for (int tick = 0; tick < 400; tick++)
            {
                if (w.ActionKind == CombatActionKind.None)
                {
                    if (!w.ActivateSkill(0).Activated) break;
                    strikes++;
                }
                w.Step();
            }
            check(strikes == row.strikes, "combat-v2-tempo-a-full-bar-carries-" + row.strikes + "-primaries-" + row.name + ", measured " + strikes);
        }
    }

    /// <summary>
    /// The save readers of revision 8. Every recovery grew by at least its revision-7 windup, so a cooldown a revision-7
    /// world saved while a blow was announced now reads as a pause: the blow is dropped once, which is harmless, and no
    /// old pause turns into a blow. A companion mark on such a cooldown is dropped with it; a mark with nothing to
    /// belong to stays refused. The longer swings (24, 26, 30 ticks) save and load in every world that keeps creatures.
    /// </summary>
    private static void RevisionSevenSavesStillLoad(Action<bool, string> check)
    {
        bool pauses = true, marked = true, refused = true;
        foreach (MonsterRole role in Enum.GetValues(typeof(MonsterRole)))
            for (int kind = 0; kind <= 3; kind++)
            {
                Revision7Band(role, kind, out int low, out int high);
                for (int cooldown = 1; cooldown <= high; cooldown++)
                {
                    pauses &= CombatV2Rules.EnemyWindupTicksLeft(role, kind, cooldown) == 0;
                    var plain = new MonsterState { Role = role, Kind = kind };
                    pauses &= plain.TryReadSavedCooldown(cooldown) && plain.AttackCooldownTicks == cooldown && !plain.WindupAtCompanion;
                    if (cooldown < low) continue;
                    // Read as written (the layered save readers compare their bytes); no warning is left in it.
                    var aimed = new MonsterState { Role = role, Kind = kind };
                    marked &= aimed.TryReadSavedCooldown(MonsterState.SavedCompanionTarget + cooldown) &&
                        aimed.AttackCooldownTicks == cooldown && aimed.SavedCooldown == MonsterState.SavedCompanionTarget + cooldown;
                }
                var idle = new MonsterState { Role = role, Kind = kind };
                var stray = new MonsterState { Role = role, Kind = kind };
                refused &= !idle.TryReadSavedCooldown(MonsterState.SavedCompanionTarget) &&
                    !stray.TryReadSavedCooldown(MonsterState.SavedCompanionTarget + low - 1);
            }
        check(pauses, "combat-v2-tempo-every-revision-7-announced-cooldown-reads-back-as-a-pause");
        check(marked, "combat-v2-tempo-revision-7-companion-mark-in-its-windup-band-is-accepted");
        check(refused, "combat-v2-tempo-companion-mark-without-a-warning-stays-refused");

        // A whole revision-7 crypt save: one creature had announced its blow at the companion when the world was saved.
        var crypt = CryptDungeonTests.EnterFixed();
        crypt.Progression.UseCombatV2();
        var aimedAtCompanion = crypt.Monsters.Find(m => !m.IsDead && m.Kind == 0);
        Revision7Band(aimedAtCompanion.Role, aimedAtCompanion.Kind, out _, out int announced);
        aimedAtCompanion.AttackCooldownTicks = announced; aimedAtCompanion.WindupAtCompanion = true;
        aimedAtCompanion.BossWindupTicks = announced - 1 - Revision7Recovery(aimedAtCompanion.Role, aimedAtCompanion.Kind);
        var oldSave = crypt.Progression.SaveString();
        bool loads = CharacterProgression.TryLoad(oldSave, out var migrated) && migrated.SaveString() == oldSave;
        var resumed = loads ? new ArenaSimulation(123, migrated, 1, LootCatalog.Version1) : null;
        var same = resumed?.Monsters.Find(m => m.Id == aimedAtCompanion.Id);
        check(same != null && same.AttackCooldownTicks == announced && !same.WindupAtCompanion && same.BossWindupTicks == 0 &&
            same.RecoveryTicksLeft == announced - 1, "combat-v2-tempo-revision-7-crypt-save-with-a-companion-mark-loads-as-a-pause");
        // The next save of the resumed world no longer carries the mark: the blow is gone for good. The save itself is
        // read, before a world is built from it (a world build would drop a mark again).
        string nextSave = resumed?.Progression.SaveString();
        var raw = nextSave != null && CharacterProgression.TryLoad(nextSave, out var resavedRaw)
            ? Array.Find(resavedRaw.Dungeon.Current.Monsters, m => m.Id == aimedAtCompanion.Id) : null;
        check(resumed != null && nextSave != oldSave && raw != null && raw.SavedCooldown == announced && !raw.WindupAtCompanion &&
            CharacterProgression.TryLoad(nextSave, out var resaved) &&
            new ArenaSimulation(123, resaved, 1, LootCatalog.Version1).Monsters.Find(m => m.Id == aimedAtCompanion.Id).SavedCooldown == announced,
            "combat-v2-tempo-revision-7-companion-mark-is-gone-from-the-next-save");
        // A creature killed during its revision-7 blow at the companion keeps its cooldown and the mark (the dead are not
        // stepped). The world drops the mark of the fallen as well when it is built, so the next save holds the plain
        // cooldown and no longer needs the revision-7 band to load.
        var fallenCrypt = CryptDungeonTests.EnterFixed();
        fallenCrypt.Progression.UseCombatV2();
        var fallen = fallenCrypt.Monsters.Find(m => !m.IsDead && m.Kind == 0);
        Revision7Band(fallen.Role, fallen.Kind, out _, out int fallenCooldown);
        fallen.AttackCooldownTicks = fallenCooldown; fallen.WindupAtCompanion = true; fallen.Health = 0; fallen.LootGranted = true;
        string fallenSave = fallenCrypt.Progression.SaveString();
        bool fallenLoads = CharacterProgression.TryLoad(fallenSave, out var fallenMigrated) && fallenMigrated.SaveString() == fallenSave;
        string fallenNext = fallenLoads ? new ArenaSimulation(123, fallenMigrated, 1, LootCatalog.Version1).Progression.SaveString() : null;
        var fallenRaw = fallenNext != null && CharacterProgression.TryLoad(fallenNext, out var fallenResaved)
            ? Array.Find(fallenResaved.Dungeon.Current.Monsters, m => m.Id == fallen.Id) : null;
        check(fallenLoads && fallenRaw != null && fallenRaw.IsDead && fallenRaw.SavedCooldown == fallenCooldown && !fallenRaw.WindupAtCompanion,
            "combat-v2-tempo-revision-7-companion-mark-of-a-fallen-creature-is-gone-from-the-next-save");

        MidSwingSaveLoads(check, "crypt", CryptDungeonTests.EnterFixed(), save =>
            CharacterProgression.TryLoad(save, out var q) ? new ArenaSimulation(123, q, 1, LootCatalog.Version1) : null);
        MidSwingSaveLoads(check, "crypt-room-network", CryptDungeonTests.Enter(), save =>
            CharacterProgression.TryLoad(save, out var q) ? new ArenaSimulation(123, q, 1, LootCatalog.Version1) : null);
        MidSwingSaveLoads(check, "woodland", WoodlandTests.Enter(), save =>
            CharacterProgression.TryLoad(save, out var q) ? new ArenaSimulation(71, q, 1, LootCatalog.Version1) : null);
    }

    /// <summary>
    /// Revision 8: on the tick a creature announces its blow it holds windup + 1 + recovery ticks (ghouls and grunts 24,
    /// knights and shield bearers 26, bosses, archers and elites 30). Every world that saves creatures must take that
    /// cooldown back with the warning, or every save taken during a swing is refused. One creature of every role and kind
    /// the world holds swings; the save is written and read the way the game does it.
    /// </summary>
    internal static void MidSwingSaveLoads(Action<bool, string> check, string name, ArenaSimulation world,
        Func<string, ArenaSimulation> load, Predicate<MonsterState> include = null)
    {
        world.Progression.UseCombatV2();
        var swinging = new List<(int id, int cooldown, int windup)>();
        var kinds = new HashSet<(MonsterRole, int)>();
        foreach (var m in world.Monsters)
        {
            if (m.IsDead || m.Kind == 4 || m.Kind == 5 || (include != null && !include(m)) || !kinds.Add((m.Role, m.Kind))) continue;
            int windup = CombatV2Rules.EnemyWindupTicks(m.Role, m.Kind);
            m.BossWindupTicks = windup; m.WindupAtCompanion = false; m.PulseWindup = false;
            m.AttackCooldownTicks = windup + 1 + CombatV2Rules.EnemyRecoveryTicks(m.Role, m.Kind);
            swinging.Add((m.Id, m.AttackCooldownTicks, windup));
        }
        check(world.CombatV2 && swinging.Exists(s => s.cooldown > MonsterState.LongestSavedCooldown), "combat-v2-tempo-mid-swing-setup-" + name);
        var loaded = load(world.Progression.SaveString());
        bool all = loaded != null && loaded.CombatV2;
        foreach (var s in swinging)
        {
            var m = loaded?.Monsters.Find(x => x.Id == s.id);
            all &= m != null && m.AttackCooldownTicks == s.cooldown && m.BossWindupTicks == s.windup;
        }
        check(all, "combat-v2-tempo-mid-swing-save-loads-with-its-warning-" + name);
    }

    private static ArenaSimulation V2World(ulong seed, out CharacterProgression p)
    {
        p = new CharacterProgression();
        p.UseCombatV2();
        var w = new ArenaSimulation(seed, p);
        foreach (var m in w.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        return w;
    }

    private static MonsterState Target(ArenaSimulation w, long dx)
    {
        var m = w.Monsters[0];
        m.Xmm = w.PlayerXmm + dx; m.Zmm = w.PlayerZmm; m.MaxHealth = 50000; m.Health = 50000; m.AttackCooldownTicks = 100000;
        return m;
    }

    private static LootItem Give(CharacterProgression p, WeaponFamily family, bool? twoHanded = null)
    {
        if (!p.Equipment.Active) p.Equipment.Enable(p);
        for (ulong seed = 0; seed < 10000; seed++)
        {
            var item = LootCatalog.Version1.Generate(seed, 1, 1, 1, 0, p.LifetimeKills + 1);
            var gear = new WeaponItem(item);
            if (gear.Definition.Family != family || (twoHanded.HasValue && gear.Definition.TwoHanded != twoHanded.Value)) continue;
            p.RecordKill();
            if (!p.CollectItem(item)) throw new Exception("Equipment fixture receipt rejected");
            return item;
        }
        throw new Exception("Unreachable weapon family");
    }

    private static void LegacyWorldsKeepInstantCombat(Action<bool, string> check)
    {
        check(new ArenaSimulation(123).ComputeWorldHash() == 778990259245021324UL, "combat-v2-legacy-golden-hash-unchanged");
        var legacy = new ArenaSimulation(41);
        check(!legacy.CombatV2 && legacy.Progression.CombatVersion == 1, "combat-v2-is-opt-in");
        foreach (var m in legacy.Monsters) { m.Xmm = 20000; m.Zmm = 20000; }
        var target = Target(legacy, 1500);
        var hit = legacy.ActivateSkill(0);
        check(hit.Activated && hit.TotalDamage > 0 && target.Health < 50000, "combat-v2-legacy-strike-stays-instant");
    }

    private static void CriticalImpactReceipt(Action<bool,string> check)
    {
        var field = typeof(SkillResult).GetField("CriticalMonsterIds");
        check(field != null, "combat-crit-carries-real-target-ids");
        int normal = 0, critical = 0;
        for (ulong seed = 1; seed <= 128; seed++)
        {
            var world = V2World(seed, out _);
            var victim = Target(world, 900);
            var before = new CombatStats(world.Progression, 0);
            world.ActivateSkill(0);
            for (int i = 0; i < 4; i++) world.Step();
            var hit = world.Impacts[0];
            var ids = (List<int>)field.GetValue(hit);
            check(hit.TotalDamage == CombatRules.PreviewDamage(before, SkillCatalog.Get(0).PowerBp,
                victim.Kind, ids.Count > 0, victim.MaxHealth), "combat-reported-crit-matches-damage-" + seed);
            if (ids.Count == 0) normal++;
            else critical++;
            check(hit.HitMonsterIds.Count == 1 && hit.HitMonsterIds[0] == victim.Id &&
                  (ids.Count == 0 || (ids.Count == 1 && ids[0] == victim.Id)),
                  "combat-critical-subset-" + seed);
            world.Step();
            check(world.Impacts.Count == 0, "combat-no-second-flash-" + seed);
        }
        check(normal > 0 && critical > 0, "combat-both-real-rolls-observed");
    }

    private static void StrikeLandsOnItsImpactTickOnce(Action<bool, string> check)
    {
        var w = V2World(7, out _);
        var target = Target(w, 1500);
        var start = w.ActivateSkill(0);
        check(start.Activated && w.ActionKind == CombatActionKind.Strike && target.Health == 50000 && w.Stamina == 88,
            "combat-v2-strike-starts-a-windup-without-damage");
        w.Step(); w.Step(); w.Step();
        check(target.Health == 50000 && w.ActionPhase == CombatPhase.Windup, "combat-v2-three-windup-ticks-unarmed");
        w.Step();
        int afterImpact = target.Health;
        check(afterImpact < 50000 && w.Impacts.Count == 1 && w.Impacts[0].TotalDamage == 50000 - afterImpact,
            "combat-v2-hit-lands-on-the-fourth-tick");
        check(!w.ActivateSkill(0).Activated, "combat-v2-no-new-strike-during-recovery");
        w.Step(); w.Step(); w.Step(); w.Step();
        check(target.Health == afterImpact && w.ActionKind == CombatActionKind.None && w.Impacts.Count == 0,
            "combat-v2-exactly-one-impact-then-idle-after-eight-ticks");
        check(w.ActivateSkill(0).Activated, "combat-v2-next-strike-after-recovery");
    }

    /// <summary>A tick after defeat reports no landed strike again: the presentation reads Impacts after every tick (PR #130 review).</summary>
    private static void ImpactsDoNotRepeatAfterDefeat(Action<bool, string> check)
    {
        var w = V2World(7, out _);
        Target(w, 1500);
        w.ActivateSkill(0);
        w.Step(); w.Step(); w.Step(); w.Step();
        check(w.Impacts.Count == 1, "combat-v2-impact-reported-on-its-tick");
        w.ReceiveBlowFrom(1000000, w.PlayerXmm + 1000, w.PlayerZmm);
        check(w.GameOver, "combat-v2-defeat-fixture");
        w.Step();
        check(w.Impacts.Count == 0, "combat-v2-no-impact-repeated-after-defeat");
    }

    private static void WeaponArchetypesSetTheTiming(Action<bool, string> check)
    {
        bool all = true;
        for (int i = 0; i < WeaponCatalog.Count; i++)
        {
            var t = CombatV2Rules.Primary(WeaponCatalog.Get(i));
            all &= t.Startup >= 2 && t.Active == 1 && t.Recovery >= 2 && t.Stamina > 0;
        }
        check(all, "combat-v2-every-catalog-weapon-has-readable-timing");
        Func<string, string> timing = id =>
        {
            for (int i = 0; i < WeaponCatalog.Count; i++)
                if (WeaponCatalog.Get(i).Id == id) { var t = CombatV2Rules.Primary(WeaponCatalog.Get(i)); return t.Startup + "/" + t.Active + "/" + t.Recovery + "/" + t.Stamina; }
            return "missing";
        };
        // Revision 8 (owner 2026-12-16: slower, heavier, "Kraft und Wucht"): the weight goes into the windup.
        check(timing("dagger_1h_newbie.1") == "2/1/3/12" && timing("sword_1h_newbie.1") == "3/1/4/17" &&
              timing("sword_2h_newbie.1") == "5/1/5/24" && timing("axe_1h_newbie.1") == "4/1/5/22" &&
              timing("axe_2hl_newbie.1") == "6/1/6/24" && timing("bow_newbie.1") == "5/1/5/20" && timing("staff.fire") == "4/1/5/24",
            "combat-v2-issue-127-archetype-table");
        var unarmed = CombatV2Rules.Primary(null);
        var heavy = CombatV2Rules.Heavy(null);
        check(unarmed.Total == 8 && heavy.Startup == 6 && heavy.Recovery == 6 && heavy.Stamina == 18, "combat-v2-unarmed-and-heavy-timing");
    }

    private static void HandProfilesAcrossMasteryLevels(Action<bool, string> check)
    {
        var hands = new SortedDictionary<string, WeaponDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < WeaponCatalog.Count; i++)
        {
            var weapon = WeaponCatalog.Get(i);
            hands.Add(weapon.Id, weapon);
        }
        // Use the final crypt's real loot entry point, which contains both newer armories.
        for (ulong seed = 1; seed <= 2500; seed++)
        {
            var receipt = LootCatalog.Version4.GenerateFlagged(seed, 3, 50, 42, 2, seed,
                LootCatalog.FinalCryptFlag | LootCatalog.BossFlag);
            if (receipt == null) continue;
            var weapon = new WeaponItem(receipt).Definition;
            hands[weapon.Id] = weapon;
        }
        int regionalHands = 0;
        foreach (var id in RegionalRelics.All)
        {
            var weapon = RegionalRelics.HandDefinition(id);
            if (weapon == null) continue;
            hands.Add(weapon.Id, weapon);
            regionalHands++;
        }
        check(regionalHands >= 24 && hands.Count == WeaponCatalog.Count + 42 + regionalHands,
            "combat-v2-complete-hand-profile-inventory-" + hands.Count);
        int shields = 0;
        foreach (var weapon in hands.Values)
        {
            var profile = WeaponProfiles.For(weapon);
            if (weapon.Family == WeaponFamily.Shield)
            {
                shields++;
                check(!weapon.TwoHanded && profile.DamageBp == 0 &&
                    weapon.TrainingFamily == WeaponFamily.Shield, "combat-v2-shield-profile-" + weapon.Id);
                continue;
            }
            var primary = CombatV2Rules.Primary(weapon);
            var heavy = CombatV2Rules.Heavy(weapon);
            check(primary.Startup >= 2 && primary.Active == 1 && primary.Recovery > 0 &&
                heavy.Startup > primary.Startup && heavy.Recovery > primary.Recovery &&
                0 < primary.Stamina && primary.Stamina < heavy.Stamina && heavy.Stamina <= CombatV2Rules.StaminaMax &&
                weapon.RangeMm > 0 && profile.DamageBp > 0, "combat-v2-offensive-profile-" + weapon.Id);
            foreach (int level in new[] { 1, 25, 50, 99 })
            {
                int expected = weapon.Family == WeaponFamily.Bow ? Math.Min(10000, 6000 + 125 * level) : 10000;
                check(profile.Accuracy(level) == expected, "combat-v2-profile-accuracy-" + weapon.Id + "-" + level);
            }
        }
        check(shields >= 15, "combat-v2-includes-base-regional-and-both-armory-shields");
    }

    private static void HeavyStrikeAndRuinCostFocusAndStamina(Action<bool, string> check)
    {
        var w = V2World(8, out _);
        var target = Target(w, 1500);
        check(w.ActivateSkill(1).Activated && w.Resource == 75 && w.Stamina == 82, "combat-v2-heavy-costs-focus-and-stamina");
        for (int i = 0; i < 6; i++) w.Step();
        check(target.Health == 50000, "combat-v2-heavy-six-windup-ticks");
        w.Step();
        check(target.Health < 50000, "combat-v2-heavy-lands-on-the-seventh-tick");
        for (int i = 0; i < 6; i++) w.Step();
        int before = target.Health;
        check(w.ActionKind == CombatActionKind.None && w.ActivateSkill(3).Activated && w.Cooldowns[3] > 0, "combat-v2-ruin-starts-with-its-cooldown");
        for (int i = 0; i < 6; i++) w.Step();
        check(target.Health == before, "combat-v2-ruin-six-tick-cast");
        w.Step();
        check(target.Health < before, "combat-v2-ruin-lands-on-the-seventh-tick");
    }

    private static void AttacksRequireTheirFullStaminaCost(Action<bool, string> check)
    {
        var world = V2World(23, out _);
        world.SetGuard(true);
        for (int tick = 0; tick < 34; tick++) world.Step();
        world.SetGuard(false);
        world.Step();
        check(world.Stamina == 1 && world.ActionKind == CombatActionKind.None, "combat-v2-one-stamina-after-guard");
        ulong before = world.ComputeWorldHash();
        foreach (int slot in new[] { 0, 1, 3 })
            check(!world.ActivateSkill(slot).Activated && world.ComputeWorldHash() == before,
                "combat-v2-insufficient-stamina-keeps-focus-cooldowns-and-sequence-" + slot);
        for (int tick = 0; tick < 7; tick++) world.Step();
        int available = world.Stamina;
        check(world.ActivateSkill(1).Activated && world.Stamina == available - CombatV2Rules.Heavy(null).Stamina,
            "combat-v2-rested-heavy-pays-listed-cost");
    }

    private static void StaminaRefillsAfterFiveRestingTicks(Action<bool, string> check)
    {
        var w = V2World(9, out _);
        w.SetGuard(true);
        int guard = 0;
        while (w.Stamina > 0 && guard++ < 200) w.Step();
        check(w.Stamina == 0, "combat-v2-held-guard-drains-stamina");
        w.SetGuard(false);
        int ticks = 0;
        while (w.Stamina < CombatV2Rules.StaminaMax && ticks++ < 100) w.Step();
        check(ticks == 22, "combat-v2-empty-to-full-in-22-ticks (5 resting + 17 refilling), measured " + ticks);
    }

    private static void DodgeMovesAndAvoidsOnlyDuringItsUntouchableTicks(Action<bool, string> check)
    {
        var w = V2World(10, out var p);
        long x = w.PlayerXmm, z = w.PlayerZmm;
        check(w.StartDodge(10000, 0) && w.Stamina == 75, "combat-v2-dodge-costs-25-stamina");
        check(!w.StartDodge(10000, 0), "combat-v2-no-dodge-while-dodging");
        int hp = w.PlayerHealth;
        w.Step(); // tick 1: windup
        w.ReceiveBlowFrom(60, w.PlayerXmm, w.PlayerZmm + 1500);
        check(w.PlayerHealth == hp - 60 && w.DodgedAttacks == 0, "combat-v2-dodge-windup-is-not-safe");
        hp = w.PlayerHealth;
        w.Step(); // tick 2: untouchable
        w.ReceiveBlowFrom(60, w.PlayerXmm, w.PlayerZmm + 1500);
        w.Step(); w.Step(); // ticks 3 and 4: still untouchable
        w.ReceiveBlowFrom(60, w.PlayerXmm, w.PlayerZmm + 1500);
        check(w.PlayerHealth == hp && w.DodgedAttacks == 2 && w.Invulnerable, "combat-v2-dodge-ticks-2-to-4-are-untouchable");
        w.Step(); // tick 5: recovery
        w.ReceiveBlowFrom(60, w.PlayerXmm, w.PlayerZmm + 1500);
        check(w.PlayerHealth == hp - 60, "combat-v2-dodge-recovery-is-not-safe");
        w.Step(); w.Step(); w.Step(); w.Step();
        check(w.PlayerXmm == x + 2340 && w.PlayerZmm == z && w.ActionKind == CombatActionKind.None, "combat-v2-dodge-travels-2-34-m-in-9-ticks");
        check(p.CombatVersion == 2, "combat-v2-progression-keeps-the-version");
    }

    private static void GuardBlocksFromTheFrontForStamina(Action<bool, string> check)
    {
        var w = V2World(11, out var p);
        w.SetGuard(true);
        w.Step();
        check(w.ActionKind == CombatActionKind.Guard && !w.GuardRaised, "combat-v2-guard-raises-after-one-tick");
        w.Step();
        int stamina = w.Stamina, hp = w.PlayerHealth;
        check(w.GuardRaised && stamina == 97, "combat-v2-raised-guard-drains-three-per-tick");
        w.ReceiveBlowFrom(100, w.PlayerXmm, w.PlayerZmm + 2000); // facing north: from the front
        check(w.PlayerHealth == hp - 30 && w.Stamina == stamina - 38 && w.BlockedAttacks == 1,
            "combat-v2-weapon-parry-costs-more-and-lets-30-percent-through");
        hp = w.PlayerHealth;
        w.ReceiveBlowFrom(100, w.PlayerXmm, w.PlayerZmm - 2000); // from behind
        check(w.PlayerHealth == hp - 100, "combat-v2-guard-does-not-cover-the-back");

        var ps = new CharacterProgression();
        ps.UseCombatV2();
        var sword = Give(ps, WeaponFamily.Sword, false);
        var shield = Give(ps, WeaponFamily.Shield);
        var s = new ArenaSimulation(12, ps, 1, LootCatalog.Version1);
        foreach (var m in s.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        check(s.TryEquipWeapon(sword.KillOrdinal) && s.TryEquipWeapon(shield.KillOrdinal) && ps.Equipment.Shield != null, "combat-v2-shield-fixture");
        var practice = ps.WeaponMastery.Experience(WeaponFamily.Shield);
        s.SetGuard(true); s.Step(); s.Step();
        int sStamina = s.Stamina, sHp = s.PlayerHealth;
        s.ReceiveBlowFrom(100, s.PlayerXmm + 1000, s.PlayerZmm + 1500); // 34 degrees off the front: inside 120 degrees
        check(s.PlayerHealth == sHp && s.Stamina == sStamina - CombatV2Rules.GuardCost(100, true, ps.WeaponMastery.Level(WeaponFamily.Shield)),
            "combat-v2-shield-blocks-fully-for-stamina");
        check(ps.WeaponMastery.Experience(WeaponFamily.Shield) > practice, "combat-v2-shield-trains-on-real-blocked-contact");
        check(CombatV2Rules.GuardCost(100, true, 99) < CombatV2Rules.GuardCost(100, true, 1), "combat-v2-shield-level-eases-the-guard");
        var u = V2World(13, out var pu);
        Give(pu, WeaponFamily.Shield);
        var unguarded = pu.WeaponMastery.Experience(WeaponFamily.Shield);
        u.ReceiveBlowFrom(100, u.PlayerXmm, u.PlayerZmm + 1500);
        check(pu.WeaponMastery.Experience(WeaponFamily.Shield) == unguarded, "combat-v2-no-shield-training-without-blocking");
    }

    private static void GuardBreakLetsHalfThrough(Action<bool, string> check)
    {
        var w = V2World(14, out _);
        w.SetGuard(true);
        int guard = 0;
        while (w.Stamina >= 38 && guard++ < 100) w.Step();
        int hp = w.PlayerHealth;
        w.ReceiveBlowFrom(100, w.PlayerXmm, w.PlayerZmm + 2000);
        check(w.PlayerHealth == hp - 50 && w.Stamina == 0 && !w.GuardRaised, "combat-v2-guard-break-lets-half-through");
        bool down = true;
        for (int i = 0; i < 6; i++) { w.Step(); down &= !w.GuardRaised; }
        check(down, "combat-v2-broken-guard-stays-down-for-six-ticks");
    }

    private static void PotionWorksOnlyOnItsEffectTick(Action<bool, string> check)
    {
        var w = V2World(15, out var p);
        p.SetFlaskLevel(1); // #277: two charges need a flask that holds two (the start flask holds one)
        p.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        p.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        w.ApplyEnvironmentalDamage(500);
        int hp = w.PlayerHealth;
        check(w.DrinkPotion(PotionType.Heal) && p.Crafting.PotionCount(PotionType.Heal) == 2 && w.PlayerHealth == hp,
            "combat-v2-drinking-starts-without-effect");
        check(!w.DrinkPotion(PotionType.Heal), "combat-v2-no-second-drink-intent");
        for (int i = 0; i < 5; i++) w.Step();
        check(w.PlayerHealth == hp && p.Crafting.PotionCount(PotionType.Heal) == 2, "combat-v2-five-lifting-ticks");
        w.Step();
        check(w.PlayerHealth == hp + 200 && p.Crafting.PotionCount(PotionType.Heal) == 1, "combat-v2-potion-works-on-the-sixth-tick-once");
        w.Step(); w.Step(); w.Step();
        check(w.ActionKind == CombatActionKind.None, "combat-v2-drink-recovery-three-ticks");
        hp = w.PlayerHealth;
        check(w.DrinkPotion(PotionType.Heal), "combat-v2-second-drink-starts");
        w.Step(); w.Step();
        w.ReceiveBlowFrom(50, w.PlayerXmm, w.PlayerZmm + 1500);
        for (int i = 0; i < 6; i++) w.Step();
        check(w.PlayerHealth == hp - 50 && p.Crafting.PotionCount(PotionType.Heal) == 1, "combat-v2-a-blow-spills-the-potion-unused");
    }

    private static void SlotTwoNoLongerHealsForFree(Action<bool, string> check)
    {
        var w = V2World(16, out var p);
        w.ApplyEnvironmentalDamage(400);
        int hp = w.PlayerHealth;
        var level = p.PracticeLevel(2);
        var result = w.ActivateSkill(2);
        check(!result.Activated && w.PlayerHealth == hp && p.PracticeLevel(2) == level, "combat-v2-slot-two-no-free-heal-practice-kept");
        var legacy = new ArenaSimulation(16);
        legacy.ApplyEnvironmentalDamage(400);
        int legacyHp = legacy.PlayerHealth;
        check(legacy.ActivateSkill(2).Activated && legacy.PlayerHealth > legacyHp, "combat-v2-legacy-slot-two-still-heals");
    }

    private static void ArmorProtectsAndHindersHealingBySlot(Action<bool, string> check)
    {
        var a = new ArmorState();
        check(a.ProtectionBp == 0 && a.HealingEfficiencyBp == 10000, "armor-nothing-worn-neither-protects-nor-hinders");
        foreach (string id in new[] { "armor.plate.helm", "armor.plate.cuirass", "armor.plate.gauntlets", "armor.plate.greaves", "armor.plate.sabatons" })
        { var piece = ArmorCatalog.Find(id); a.Grant(piece); a.Wear(piece); }
        check(a.ProtectionBp == 4500 && a.HealingEfficiencyBp == 2500, "armor-full-plate-45-percent-protection-25-percent-healing");
        var mixed = new ArmorState();
        var cuirass = ArmorCatalog.Find("armor.plate.cuirass");
        mixed.Grant(cuirass); mixed.Wear(cuirass);
        foreach (string id in new[] { "armor.cloth.hood", "armor.cloth.wraps", "armor.cloth.trousers", "armor.cloth.shoes" })
        { var piece = ArmorCatalog.Find(id); mixed.Grant(piece); mixed.Wear(piece); }
        check(mixed.ProtectionBp == 1800 && mixed.HealingEfficiencyBp == 7000, "armor-plate-chest-over-cloth-gives-70-percent-healing");
        int leather = 0, chain = 0;
        foreach (var slot in new[] { ArmorSlot.Head, ArmorSlot.Chest, ArmorSlot.Hands, ArmorSlot.Legs, ArmorSlot.Feet })
        {
            leather += ArmorRules.SlotWeight(slot) * ArmorRules.MaterialProtection(ArmorMaterial.Leather) / 10000;
            chain += ArmorRules.SlotWeight(slot) * ArmorRules.MaterialProtection(ArmorMaterial.Chain) / 10000;
        }
        check(leather == 1500 && chain == 3000, "armor-owner-values-15-and-30-percent");
        check(!a.Grant(cuirass) && !new ArmorState().Wear(cuirass), "armor-owned-once-worn-only-when-owned");
        var w = V2World(17, out var p);
        foreach (string id in new[] { "armor.plate.helm", "armor.plate.cuirass", "armor.plate.gauntlets", "armor.plate.greaves", "armor.plate.sabatons" })
        { var piece = ArmorCatalog.Find(id); p.Armor.Grant(piece); p.Armor.Wear(piece); }
        int hp = w.PlayerHealth;
        w.ApplyEnvironmentalDamage(1000);
        check(w.PlayerHealth == hp - 550, "armor-full-plate-takes-45-percent-off-a-blow");
    }

    private static void CombatAndArmorSurviveTheSave(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        var robe = ArmorCatalog.Find("armor.cloth.robe.healer");
        var cuirass = ArmorCatalog.Find("armor.plate.cuirass");
        p.Armor.Grant(robe); p.Armor.Grant(cuirass); p.Armor.Wear(cuirass);
        string saved = p.SaveString();
        check(CharacterProgression.TryLoad(saved, out var q) && q.CombatVersion == 2 && q.Armor.Owned.Count == 2 &&
              q.Armor.Worn[(int)ArmorSlot.Chest] == cuirass && q.SaveString() == saved, "combat-v2-and-armor-survive-save-load");
        var legacy = new CharacterProgression();
        legacy.SaveString();
        check(!legacy.TryGetSection("combat", out _) && !legacy.TryGetSection("armor", out _), "combat-v2-legacy-save-gets-no-new-sections");
        check(!ArmorState.TryRead("1;armor.unknown;-,-,-,-,-", out _) && !ArmorState.TryRead("1;armor.plate.cuirass;armor.plate.cuirass,-,-,-,-", out _) &&
              !ArmorState.TryRead("1;armor.plate.cuirass,armor.plate.cuirass;-,-,-,-,-", out _) && !ArmorState.TryRead("2;armor.plate.cuirass;-,-,-,-,-", out _) &&
              ArmorState.TryRead("1;armor.plate.cuirass;-,armor.plate.cuirass,-,-,-", out _), "armor-section-fails-closed");
        var once = new CharacterProgression();
        check(once.UseCombatV2() && !once.UseCombatV2(), "combat-v2-switch-is-one-way");
    }

    private static ArenaSimulation LoadDenCheckpoint(ArenaSimulation world)
    {
        string persisted = world.Progression.SaveString();
        if (!CharacterProgression.TryLoad(persisted, out var restored) || restored.SaveString() != persisted)
            throw new InvalidOperationException("Rattler combat checkpoint rejected");
        return new ArenaSimulation(123, restored, 1, LootCatalog.Version1);
    }

    private static void OrdinaryArenaHealthCheckpoint(Action<bool, string> check)
    {
        const ulong seed = 428;
        var profile = CharacterProgression.CreateEntryProfile();
        profile.UseCombatV2();
        profile.Equipment.Enable(profile);
        var world = new ArenaSimulation(seed, profile, 1, LootCatalog.Version2);
        string initial = profile.SaveString();
        check(initial == world.SaveHealthCheckpoint(), "healthy-crypt-keeps-existing-checkpoint-bytes");
        world.ApplyEnvironmentalDamage(230);
        var knight = world.Monsters[1];
        knight.Xmm = 650; knight.Zmm = 0;
        knight.Health = 1;
        var ghoul = world.Monsters[0];
        ghoul.Health -= 17;
        int wounded = world.PlayerHealth, ghoulHealth = ghoul.Health;
        check(world.ActivateSkill(1).Activated, "health-checkpoint-heavy-accepted");

        ArenaSimulation Load(string token)
        {
            if (!CharacterProgression.TryLoad(token, out var saved)) throw new Exception("Health checkpoint rejected");
            var run = new ArenaSimulation(saved.HealthCheckpointSeedOr(0), saved, 1, LootCatalog.Version2);
            if (!run.ResumeHealthCheckpoint()) throw new Exception("Wrong health checkpoint owner");
            return run;
        }
        var before = Load(world.SaveHealthCheckpoint());
        check(before.PlayerHealth == wounded && before.Monsters[1].Health == 1 && before.Monsters[0].Health == ghoulHealth &&
            before.ActionKind == CombatActionKind.None && before.CurrentTick == 0, "health-checkpoint-windup-reopens-wounded-and-idle");
        for (int i = 0; i <= world.CurrentActionTiming.Startup; i++) world.Step();
        check(knight.IsDead && world.GroundLoot.Count == 1 && world.GroundLoot[0].HasFieldPauldron, "health-checkpoint-real-knight-drop");
        // A pursuing knight can die below the nave. The same signed drop must survive the stairs
        // and both floors, while the stair wall and the area beyond the last room stay invalid.
        var drop = world.GroundLoot[0];
        long savedX = drop.Xmm, savedZ = drop.Zmm;
        foreach (var point in new[] { (1793, -32666), (1915, -51908), (0, -120000), (3500, -36000), (0, -137001) })
        {
            drop.Xmm = point.Item1;
            drop.Zmm = point.Item2;
            bool walkable = world.CanStand(drop.Xmm, drop.Zmm);
            string deep = world.SaveHealthCheckpoint();
            bool accepted = CharacterProgression.TryLoad(deep, out var restored);
            check(accepted == walkable, "health-checkpoint-ossuary-drop-" + point.Item1 + "-" + point.Item2);
            if (!walkable) continue;
            var back = Load(deep);
            check(back.GroundLoot.Count == 1 && back.GroundLoot[0].Item.InstanceId == drop.Item.InstanceId &&
                back.GroundLoot[0].Xmm == drop.Xmm && back.GroundLoot[0].Zmm == drop.Zmm &&
                back.Monsters[1].IsDead && restored.StableHash == profile.StableHash && back.SaveHealthCheckpoint() == deep,
                "health-checkpoint-ossuary-restores-identical-drop-" + point.Item2);
        }
        drop.Xmm = savedX;
        drop.Zmm = savedZ;
        string token = world.SaveHealthCheckpoint();
        var after = Load(token);
        check(after.SaveHealthCheckpoint() == token && after.Monsters[1].IsDead && after.Monsters[1].LootGranted &&
            after.GroundLoot[0].Item.InstanceId == world.GroundLoot[0].Item.InstanceId && after.GroundLoot[0].HasFieldPauldron &&
            after.GroundSupplies.Count == world.GroundSupplies.Count, "health-checkpoint-identical-signed-loot-and-provisions");
        check(after.TryCollectLoot() && after.Progression.Equipment.FieldPauldronOwned, "health-checkpoint-one-pickup");
        int bags = after.GroundSupplies.Count;
        for (int i = 0; i < bags; i++) check(after.TryCollectLoot(), "health-checkpoint-supply-collected-once");
        var collected = Load(after.SaveHealthCheckpoint());
        check(!collected.TryCollectLoot() && collected.Monsters[1].IsDead && collected.Progression.LifetimeKills == 1 &&
            collected.ActionKind == CombatActionKind.None, "health-checkpoint-no-second-kill-or-drop");
        collected.ApplyEnvironmentalDamage(50000);
        check(Load(collected.SaveHealthCheckpoint()).GameOver, "health-checkpoint-defeated-player-stays-defeated");
        check(CharacterProgression.TryLoad(token, out var malformed) && malformed.TryGetSection("combat.health", out _), "health-checkpoint-versioned-section");
        malformed.TryGetSection("combat.health", out var raw);
        var fields = raw.Split(';');
        fields[7] = "1,0";
        malformed.SetSection("combat.health", string.Join(";", fields));
        check(!CharacterProgression.TryLoad(malformed.SaveString(), out _), "health-checkpoint-rejects-partial-roster-even-with-valid-container");
        check(CharacterProgression.TryLoad(initial, out var old) && old.SaveString() == initial, "health-checkpoint-original-save-still-roundtrips");
    }

    private static void CheckpointsDuringStrikeAndDrinkKeepCommittedEffects(Action<bool, string> check)
    {
        var den = RattlerEncounterTests.Den();
        den.Progression.UseCombatV2();
        var creature = den.Progression.Rattler.Creature;
        for (int i = 0; i < 180; i++)
        {
            long x = creature.Xmm - den.PlayerXmm, z = creature.Zmm - den.PlayerZmm;
            if (x*x + z*z <= 1800L*1800) break;
            den.SetMoveInput(Math.Sign(x)*10000, Math.Sign(z)*10000);
            den.Step();
        }
        den.SetMoveInput(0, 0);
        check(den.ActivateSkill(1).Activated, "combat-checkpoint-heavy-started");
        den.Step();
        var before = LoadDenCheckpoint(den);
        check(before.ActionKind == CombatActionKind.None && before.Resource == den.Resource &&
            before.Cooldowns[1] == den.Cooldowns[1] && before.Progression.Rattler.Creature.Health == creature.Health,
            "combat-checkpoint-windup-resumes-idle-with-committed-focus-and-cooldown");
        int originalHealth = creature.Health;
        for (int i = 0; i < den.CurrentActionTiming.Startup; i++) den.Step();
        check(creature.Health < originalHealth && den.Impacts.Count == 1, "combat-checkpoint-authoritative-heavy-impact");
        den.Step();
        var after = LoadDenCheckpoint(den);
        int landedHealth = creature.Health;
        check(den.ActionPhase == CombatPhase.Recovery && after.ActionKind == CombatActionKind.None &&
            after.Progression.Rattler.Creature.Health == landedHealth, "combat-checkpoint-recovery-keeps-committed-hit");
        for (int i = 0; i < 8; i++) { before.Step(); after.Step(); }
        check(before.Progression.Rattler.Creature.Health == originalHealth &&
            after.Progression.Rattler.Creature.Health == landedHealth && after.Impacts.Count == 0,
            "combat-checkpoint-no-preimpact-or-second-hit-without-input");

        var drink = RattlerEncounterTests.Den();
        drink.Progression.UseCombatV2();
        drink.ApplyEnvironmentalDamage(400);
        drink.Progression.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        int wounded = drink.PlayerHealth;
        check(drink.DrinkPotion(PotionType.Heal), "combat-checkpoint-drink-accepted");
        for (int tick = 0; tick < CombatV2Rules.Drink.Startup; tick++) drink.Step();
        var preDrink = LoadDenCheckpoint(drink);
        drink.Step();
        var postDrink = LoadDenCheckpoint(drink);
        for (int tick = 0; tick < CombatV2Rules.Drink.Total; tick++) { preDrink.Step(); postDrink.Step(); }
        check(preDrink.PlayerHealth == wounded && preDrink.Progression.Crafting.PotionCount(PotionType.Heal) == 1,
            "combat-checkpoint-preeffect-flask-survives-without-heal");
        check(postDrink.PlayerHealth == wounded + 200 && postDrink.Progression.Crafting.PotionCount(PotionType.Heal) == 0,
            "combat-checkpoint-posteffect-flask-healed-and-consumed-once");
    }

    private static void EnemiesWindUpBeforeTheyHit(Action<bool, string> check)
    {
        var w = V2World(18, out _);
        var ghoul = w.Monsters[0];
        ghoul.Kind = 0; ghoul.Xmm = w.PlayerXmm + 1000; ghoul.Zmm = w.PlayerZmm; ghoul.AttackCooldownTicks = 0; ghoul.Health = ghoul.MaxHealth = 5000;
        int hp = w.PlayerHealth;
        w.Step();
        check(w.PlayerHealth == hp && ghoul.BossWindupTicks == 7, "combat-v2-ghoul-announces-its-swing");
        for (int i = 0; i < 6; i++) w.Step();
        check(w.PlayerHealth == hp, "combat-v2-ghoul-seven-windup-ticks");
        w.Step();
        check(w.PlayerHealth == hp - 144 && ghoul.AttackCooldownTicks > 0, "combat-v2-ghoul-hits-on-its-impact-tick");
        var s = V2World(19, out _);
        var slow = s.Monsters[0];
        slow.Kind = 1; slow.Xmm = s.PlayerXmm + 1000; slow.Zmm = s.PlayerZmm; slow.AttackCooldownTicks = 0; slow.Health = slow.MaxHealth = 5000;
        int shp = s.PlayerHealth;
        s.Step();
        check(slow.BossWindupTicks == 8, "combat-v2-knight-winds-up-eight-ticks");
        s.SetMoveInput(-10000, 0);
        for (int i = 0; i < 8; i++) s.Step();
        check(s.PlayerHealth == shp, "combat-v2-stepping-out-of-reach-avoids-the-announced-blow");
        var legacy = new ArenaSimulation(18);
        foreach (var m in legacy.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        var old = legacy.Monsters[0];
        old.Kind = 0; old.Xmm = legacy.PlayerXmm + 1000; old.Zmm = legacy.PlayerZmm; old.AttackCooldownTicks = 0;
        int lhp = legacy.PlayerHealth;
        legacy.Step();
        check(legacy.PlayerHealth < lhp, "combat-v2-legacy-ghoul-still-hits-at-once");
    }

    /// <summary>Issue #127 section 4: chase speed and a committed recovery pause after the blow, under combat v2 only.</summary>
    private static void EnemiesFollowTheIssueTable(Action<bool, string> check)
    {
        // A ghoul out of reach closes at 3.2 m/s (320 mm per tick) instead of the legacy 2.6 m/s.
        var chase = V2World(31, out _);
        var runner = chase.Monsters[0];
        // A creature starts without a cooldown; the fixture's parking value would read as a running recovery pause.
        runner.Kind = 0; runner.Xmm = chase.PlayerXmm + 8000; runner.Zmm = chase.PlayerZmm; runner.Health = runner.MaxHealth = 5000;
        runner.AttackCooldownTicks = 0;
        long before = runner.Xmm;
        chase.Step();
        check(before - runner.Xmm == 320, "combat-v2-ghoul-chases-at-320-mm-per-tick");
        // After its impact tick the ghoul stands for sixteen ticks, even when the player walks away.
        var w = V2World(32, out _);
        var ghoul = w.Monsters[0];
        ghoul.Kind = 0; ghoul.Xmm = w.PlayerXmm + 1000; ghoul.Zmm = w.PlayerZmm; ghoul.AttackCooldownTicks = 0; ghoul.Health = ghoul.MaxHealth = 5000;
        for (int i = 0; i < 8; i++) w.Step(); // one tick to commit, seven windup ticks, the blow lands on the eighth
        long restX = ghoul.Xmm, restZ = ghoul.Zmm;
        w.SetMoveInput(-10000, 0);
        bool stood = true;
        for (int i = 0; i < 16; i++) { w.Step(); stood &= ghoul.Xmm == restX && ghoul.Zmm == restZ; }
        check(stood, "combat-v2-ghoul-stands-through-sixteen-recovery-ticks");
        w.Step();
        check(ghoul.Xmm != restX, "combat-v2-ghoul-moves-again-after-recovery");
        // Legacy worlds keep the old pace.
        var legacy = new ArenaSimulation(31);
        foreach (var m in legacy.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        var old = legacy.Monsters[0];
        old.Kind = 0; old.Xmm = legacy.PlayerXmm + 8000; old.Zmm = legacy.PlayerZmm;
        long oldBefore = old.Xmm;
        legacy.Step();
        check(oldBefore - old.Xmm == ArenaSimulation.MonsterSpeedMmPerTick, "combat-v2-legacy-ghoul-keeps-260-mm-per-tick");
        // New enemy rules change v2 replay hashes, so the rule revision is raised with them.
        check(CombatV2Rules.Revision >= 3, "combat-v2-enemy-table-rule-revision-is-at-least-three");

        // Every row of the issue's table: chase speed, windup and recovery ticks, and at least five warning ticks.
        // Revision 8: windups 7/8/10/11 carry the identity, recoveries 16 to 21 the opening to punish.
        EnemyTableRow(check, "ghoul", () => LegacyCreature(0), 1000, 320, 7, 16);
        EnemyTableRow(check, "knight", () => LegacyCreature(1), 1000, 280, 8, 17);
        EnemyTableRow(check, "heavy-boss", () => LegacyCreature(2), 1000, 230, 11, 18);
        EnemyTableRow(check, "ork-grunt", () => MonsterCatalog.Spawn("ork.grunt", 1, 0, 0, 1), 1000, 320, 7, 16);
        EnemyTableRow(check, "shield-bearer", () =>
        {
            var bearer = MonsterCatalog.Spawn("ork.grunt", 1, 0, 0, 1);
            bearer.Role = MonsterRole.Shield; bearer.Family = MonsterFamily.Human;
            return bearer;
        }, 1000, 240, 8, 17);
        EnemyTableRow(check, "ork-shaman", () => MonsterCatalog.Spawn("ork.shaman", 1, 0, 0, 1), 5000, 260, 8, 21);
        EnemyTableRow(check, "ork-warrior", () => MonsterCatalog.Spawn("ork.warrior", 1, 0, 0, 1), 1000, 240, 10, 19);
        EnemyTableRow(check, "centaur-archer", () => MonsterCatalog.Spawn("centaur.archer", 1, 0, 0, 1), 5000, 340, 8, 21);
        EnemyTableRow(check, "centaur-charger", () => MonsterCatalog.Spawn("centaur.charger", 1, 0, 0, 1), 1000, 350, 10, 19);
        // The table names the ork grunt for 3.2 m/s, not every melee profile. Another family's keeps its role pace.
        var unnamed = MonsterCatalog.Spawn("ork.grunt", 1, 0, 0, 1);
        check(unnamed.Role == MonsterRole.Melee && unnamed.Family == MonsterFamily.Ork, "combat-v2-table-setup-ork-grunt-is-an-ork-melee-profile");
        check(CombatV2Rules.EnemyChaseSpeedMmPerTick(MonsterRole.Melee, MonsterFamily.Undead, unnamed.Kind) ==
            MonsterRoles.SpeedMmPerTick(MonsterRole.Melee, MonsterFamily.Undead), "combat-v2-table-unnamed-melee-family-keeps-its-role-pace");
    }

    /// <summary>Owner decision 2026-12-03: hostile villagers get the issue's five warning ticks under combat v2 as well.</summary>
    private static void HostileVillagersAnnounceTheirBlow(Action<bool, string> check)
    {
        // The brave guard, provoked next to the player, announces for five ticks and hits on the fifth.
        var w = V2World(51, out _);
        var guard = w.Npcs[2];
        guard.Xmm = w.PlayerXmm + 1000; guard.Zmm = w.PlayerZmm;
        check(w.InteractNpc(2, NpcAction.Attack).Accepted, "combat-v2-villager-setup-guard-is-provoked");
        int hp = w.PlayerHealth;
        w.Step();
        check(guard.Behavior == NpcBehavior.Attack && w.PlayerHealth == hp, "combat-v2-villager-announces-instead-of-hitting-at-once");
        for (int i = 0; i < 4; i++) w.Step();
        check(w.PlayerHealth == hp, "combat-v2-villager-warns-five-ticks");
        w.Step();
        check(w.PlayerHealth < hp, "combat-v2-villager-hits-on-its-impact-tick");
        // Stepping out of reach during the warning avoids the blow; the guard stands while he swings.
        var away = V2World(52, out _);
        var swinger = away.Npcs[2];
        swinger.Xmm = away.PlayerXmm + 1000; swinger.Zmm = away.PlayerZmm;
        away.InteractNpc(2, NpcAction.Attack);
        int ahp = away.PlayerHealth;
        away.Step();
        long standX = swinger.Xmm;
        away.SetMoveInput(-10000, 0);
        for (int i = 0; i < 5; i++) away.Step();
        check(away.PlayerHealth == ahp && swinger.Xmm == standX, "combat-v2-villager-blow-misses-a-player-who-stepped-away");
        // A raised guard facing the villager blocks the announced blow.
        var blocked = V2World(53, out _);
        var front = blocked.Npcs[2];
        front.Xmm = blocked.PlayerXmm; front.Zmm = blocked.PlayerZmm + 1000;
        blocked.InteractNpc(2, NpcAction.Attack);
        blocked.SetGuard(true);
        int blocksBefore = blocked.BlockedAttacks;
        for (int i = 0; i < 6; i++) blocked.Step();
        check(blocked.BlockedAttacks == blocksBefore + 1, "combat-v2-villager-blow-can-be-guarded");
        // A villager knocked down while he winds up never lands the announced blow.
        var felled = V2World(54, out _);
        var down = felled.Npcs[2];
        down.Xmm = felled.PlayerXmm + 1000; down.Zmm = felled.PlayerZmm;
        felled.InteractNpc(2, NpcAction.Attack);
        int fhp = felled.PlayerHealth;
        felled.Step();
        down.Memory.Health = 0; down.Memory.RecoveryTicks = 50;
        for (int i = 0; i < 8; i++) felled.Step();
        check(felled.PlayerHealth == fhp && down.Behavior == NpcBehavior.Downed, "combat-v2-downed-villager-drops-his-announced-blow");
        // After his blow the villager stands until his cooldown has run out, the opening to hit back, even when
        // the player walks away. The rhythm is the legacy one: he acts again fifteen ticks after the blow.
        var pause = V2World(55, out _);
        var rester = pause.Npcs[2];
        rester.Xmm = pause.PlayerXmm + 1000; rester.Zmm = pause.PlayerZmm;
        pause.InteractNpc(2, NpcAction.Attack);
        for (int i = 0; i < 6; i++) pause.Step();
        check(rester.AttackCooldownTicks == CombatV2Rules.VillagerRecoveryTicks, "combat-v2-villager-setup-blow-is-spent");
        long stayX = rester.Xmm, stayZ = rester.Zmm;
        pause.SetMoveInput(-10000, 0);
        bool still = true;
        for (int i = 0; i < CombatV2Rules.VillagerRecoveryTicks - 1; i++) { pause.Step(); still &= rester.Xmm == stayX && rester.Zmm == stayZ; }
        check(still, "combat-v2-villager-stands-through-his-pause");
        pause.Step();
        check(rester.Xmm != stayX || rester.Zmm != stayZ, "combat-v2-villager-moves-again-after-his-pause");
    }

    /// <summary>The bear's recovery must fit a complete dodge followed by a real healing-flask action.</summary>
    private static void BearRecoveryAllowsDodgeThenHealingFlask(Action<bool, string> check)
    {
        var world = HunterEncounterTests.Road();
        world.Progression.UseCombatV2();
        var road = world.Progression.Road;
        var bear = road.Bear;
        road.Started = true;
        road.Age = 31;
        road.AggroTicks = 80;
        bear.Xmm = world.PlayerXmm + 1000;
        bear.Zmm = world.PlayerZmm;
        road.StrikePlayer = true;
        road.StrikeX = world.PlayerXmm;
        road.StrikeZ = world.PlayerZmm;
        bear.BossWindupTicks = 1;

        int beforeImpact = world.PlayerHealth;
        world.Step();
        check(world.PlayerHealth < beforeImpact && bear.AttackCooldownTicks == 20,
            "bear-impact-enters-twenty-tick-recovery");

        if (world.Progression.Crafting.PotionCount(PotionType.Heal) == 0)
            world.Progression.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        int chargesBefore = world.Progression.Crafting.PotionCount(PotionType.Heal);
        check(world.StartDodge(10000, 0), "bear-recovery-accepts-a-dodge");
        for (int i = 0; i < CombatV2Rules.Dodge.Total; i++) world.Step();
        check(world.ActionKind == CombatActionKind.None, "bear-recovery-dodge-finishes-before-drinking");

        int afterDodge = world.PlayerHealth;
        check(world.DrinkPotion(PotionType.Heal), "bear-recovery-accepts-healing-flask-after-dodge");
        for (int i = 0; i < CombatV2Rules.Drink.Startup + 1; i++) world.Step();
        check(world.PlayerHealth > afterDodge &&
            world.Progression.Crafting.PotionCount(PotionType.Heal) == chargesBefore - 1,
            "bear-recovery-flask-reaches-its-real-effect-tick");
        for (int i = 0; i < CombatV2Rules.Drink.Recovery; i++) world.Step();
        check(world.ActionKind == CombatActionKind.None && bear.BossWindupTicks == 0 &&
            bear.AttackCooldownTicks > 0, "bear-recovery-covers-dodge-and-complete-flask-action");

        string saved = world.Progression.SaveString();
        check(CharacterProgression.TryLoad(saved, out var loaded) && loaded.SaveString() == saved &&
            loaded.Road.Bear.AttackCooldownTicks == bear.AttackCooldownTicks,
            "bear-twenty-tick-recovery-survives-canonical-save-load");
    }

    /// <summary>Issue #127 section 4: the bear tracks at 3.9 m/s (8/1/20), the Rattler at 3.6 m/s (10/1/14), under combat v2.</summary>
    private static void BearAndRattlerFollowTheIssueTable(Action<bool, string> check)
    {
        check(BearTopSpeed(true, out bool stood) is >= 388 and <= 390, "combat-v2-table-bear-tracks-at-390-mm-per-tick");
        check(stood, "combat-v2-table-bear-stands-twenty-ticks-after-its-swipe");
        check(BearTopSpeed(false, out _) is >= 428 and <= 430, "combat-v2-table-legacy-bear-keeps-430-mm-per-tick");

        foreach (bool v2 in new[] { true, false })
        {
            var den = RattlerEncounterTests.Den();
            if (v2) den.Progression.UseCombatV2();
            var r = den.Progression.Rattler; var m = r.Creature;
            // A remembered trail far to the side keeps it walking; the forced swing ends on the next tick.
            m.Xmm = m.PreviousXmm = 0; m.Zmm = m.PreviousZmm = 8000;
            r.MemoryTicks = 300; r.TargetX = 9000; r.TargetZ = 8000;
            r.StrikeX = 9000; r.StrikeZ = 8000; m.BossWindupTicks = 1; m.AttackCooldownTicks = 0;
            den.Step();
            check(m.BossWindupTicks == 0 && m.AttackCooldownTicks == 14, "combat-v2-table-rattler-setup-swing-is-spent-" + v2);
            // The Rattler's encounter rests for its whole cooldown, one tick more than an ordinary creature's.
            if (v2) check(m.RecoveryTicksLeft == 14, "combat-v2-table-rattler-reports-its-whole-pause");
            long restX = m.Xmm, restZ = m.Zmm;
            bool rested = true;
            for (int i = 0; i < 14; i++) { den.Step(); rested &= m.Xmm == restX && m.Zmm == restZ; }
            long fromX = m.Xmm, fromZ = m.Zmm;
            den.Step();
            long pace = FixedMath.IntegerSqrt(FixedMath.Square(m.Xmm - fromX) + FixedMath.Square(m.Zmm - fromZ));
            if (v2)
            {
                check(rested, "combat-v2-table-rattler-stands-fourteen-ticks-after-its-strike");
                check(pace is >= 358 and <= 360, "combat-v2-table-rattler-tracks-at-360-mm-per-tick");
            }
            else
            {
                check(!rested, "combat-v2-table-legacy-rattler-keeps-moving-after-its-strike");
                check(pace is >= 378 and <= 380, "combat-v2-table-legacy-rattler-keeps-380-mm-per-tick");
            }
        }
    }

    /// <summary>Fastest bear step while it closes on its target, and whether it stood twenty ticks after the swipe.</summary>
    private static long BearTopSpeed(bool v2, out bool stoodAfterSwipe)
    {
        var road = HunterEncounterTests.Road();
        if (v2) road.Progression.UseCombatV2();
        var bear = road.Progression.Road.Bear;
        long fastest = 0;
        for (int t = 0; t < 400 && bear.BossWindupTicks == 0; t++)
        {
            long dx = -road.PlayerXmm, dz = -road.PlayerZmm;
            road.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
            long bx = bear.Xmm, bz = bear.Zmm;
            road.Step();
            fastest = Math.Max(fastest, FixedMath.IntegerSqrt(FixedMath.Square(bear.Xmm - bx) + FixedMath.Square(bear.Zmm - bz)));
        }
        road.SetMoveInput(0, 0);
        stoodAfterSwipe = bear.BossWindupTicks > 0;
        for (int i = 0; i < 20 && bear.BossWindupTicks > 0; i++) road.Step();
        if (bear.BossWindupTicks > 0) throw new Exception("The bear's swipe did not resolve");
        long restX = bear.Xmm, restZ = bear.Zmm;
        for (int i = 0; i < 20; i++) { road.Step(); stoodAfterSwipe &= bear.Xmm == restX && bear.Zmm == restZ; }
        return fastest;
    }

    /// <summary>
    /// Issue #127 section 4 (ember warden: keep the pulse apart from other attacks). Between two pulses the warden's
    /// melee swing is the heavy boss blow of the table (revision 8: 11/1/18), not a second pulse.
    /// </summary>
    private static void EmberWardenSwingIsNotAPulse(Action<bool, string> check)
    {
        int heavyLoss = BossBlowLoss(2, false, out int heavyWindup, out int heavyRecovery);
        int swingLoss = BossBlowLoss(3, false, out int swingWindup, out int swingRecovery);
        int pulseLoss = BossBlowLoss(3, true, out int pulseWindup, out int pulseRecovery);
        check(heavyWindup == 11 && heavyRecovery == 18 && heavyLoss > 0, "combat-v2-warden-setup-heavy-boss-blow-is-eleven-one-eighteen");
        check(swingWindup == 11, "combat-v2-warden-swing-winds-up-eleven-ticks");
        check(swingLoss == heavyLoss, "combat-v2-warden-swing-costs-the-heavy-boss-blow-not-a-pulse");
        check(swingRecovery == 18, "combat-v2-warden-stands-eighteen-ticks-after-its-swing");
        check(pulseWindup == 8 && pulseLoss > heavyLoss && pulseRecovery == 0, "combat-v2-warden-pulse-stays-an-eight-tick-pulse");
    }

    /// <summary>Health a boss of the ember rift takes from the player with one announced attack next to him.</summary>
    private static int BossBlowLoss(int kind, bool pulseReady, out int windup, out int recovery)
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        var w = new ArenaSimulation(61, p, new System.Numerics.BigInteger(2));
        foreach (var m in w.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        var boss = w.Monsters[2];
        boss.Kind = kind; boss.Xmm = w.PlayerXmm + 1000; boss.Zmm = w.PlayerZmm;
        boss.AttackCooldownTicks = 0; boss.BossPulseCooldownTicks = pulseReady ? 0 : 40;
        boss.Health = boss.MaxHealth = 50000;
        int hp = w.PlayerHealth;
        w.Step();
        windup = boss.BossWindupTicks;
        for (int i = 0; i < windup; i++) w.Step();
        recovery = boss.RecoveryTicksLeft;
        return hp - w.PlayerHealth;
    }

    /// <summary>
    /// Owner instruction 2026-12-03: a creature that goes for the companion follows the same table under combat v2 —
    /// it closes at the table speed, announces its blow, hits only a companion still in reach and stands afterwards.
    /// </summary>
    private static void EnemiesAnnounceTheirBlowAtTheCompanion(Action<bool, string> check)
    {
        var w = CompanionFight(true, 1000, out var c, out var ghoul);
        int hp = c.Health, playerHp = w.PlayerHealth;
        w.Step();
        check(c.Health == hp, "combat-v2-companion-creature-announces-instead-of-hitting-at-once");
        for (int i = 0; i < 6; i++) w.Step();
        check(c.Health == hp, "combat-v2-companion-creature-warns-seven-ticks");
        w.Step();
        check(c.Health < hp && w.PlayerHealth == playerHp, "combat-v2-companion-creature-hits-the-companion-on-its-impact-tick");
        check(ghoul.RecoveryTicksLeft == 16, "combat-v2-companion-creature-stands-sixteen-ticks-afterwards");

        var far = CompanionFight(true, 4000, out _, out var runner);
        long from = runner.Xmm;
        far.Step();
        check(from - runner.Xmm == 320, "combat-v2-companion-creature-closes-at-320-mm-per-tick");

        // The companion leaves the swing's reach during the warning: the blow is spent on empty ground.
        var gone = CompanionFight(true, 1000, out var safe, out _);
        int safeHp = safe.Health;
        gone.Step();
        safe.Xmm = safe.PreviousXmm = safe.Xmm - 6000;
        for (int i = 0; i < 8; i++) gone.Step(); // past the seven-tick warning and its impact
        check(safe.Health == safeHp, "combat-v2-companion-out-of-reach-is-not-hit");

        // Review finding on PR #212: a ranged creature keeps its role's range against the companion as well. The
        // ork shaman announces from five metres instead of first walking up to melee distance.
        var ranged = CompanionFight(true, 1000, out var mark, out var bystander);
        ranged.Monsters.Remove(bystander);
        var shaman = MonsterCatalog.Spawn("ork.shaman", 93, mark.Xmm + 5000, mark.Zmm, 1);
        ranged.Monsters.Add(shaman);
        int markHp = mark.Health;
        long castFrom = shaman.Xmm;
        ranged.Step();
        check(shaman.Xmm == castFrom && shaman.WindupAtCompanion && shaman.BossWindupTicks == CombatV2Rules.EnemyWindupTicks(MonsterRole.Ranged, shaman.Kind),
            "combat-v2-ranged-creature-announces-at-the-companion-from-its-range");
        for (int i = 0; i < CombatV2Rules.EnemyWindupTicks(MonsterRole.Ranged, shaman.Kind); i++) ranged.Step();
        check(mark.Health < markHp, "combat-v2-ranged-blow-reaches-the-companion-from-its-range");

        // Legacy worlds keep the immediate blow and the old pace.
        var legacy = CompanionFight(false, 1000, out var old, out _);
        int oldHp = old.Health;
        legacy.Step();
        check(old.Health < oldHp, "combat-v2-legacy-creature-still-hits-the-companion-at-once");
        var legacyFar = CompanionFight(false, 4000, out _, out var walker);
        long walkFrom = walker.Xmm;
        legacyFar.Step();
        check(walkFrom - walker.Xmm == ArenaSimulation.MonsterSpeedMmPerTick, "combat-v2-legacy-creature-keeps-260-mm-per-tick-toward-the-companion");
    }

    /// <summary>The recruited hunter waits at a fixed spot; one tough ghoul stands the given distance east of him.</summary>
    private static ArenaSimulation CompanionFight(bool v2, long distance, out CompanionState companion, out MonsterState ghoul)
    {
        var w = CompanionForgeTests.RescueFixture();
        if (!w.RecruitHunter().Accepted) throw new Exception("RecruitHunter refused");
        if (v2) w.Progression.UseCombatV2();
        companion = w.Progression.Companion;
        companion.Status = CompanionStatus.Waiting; companion.Health = 800;
        companion.Xmm = companion.PreviousXmm = 5000; companion.Zmm = companion.PreviousZmm = 9000;
        ghoul = new MonsterState { Id = 92, Kind = 0, Xmm = 5000 + distance, Zmm = 9000, Health = 10000, MaxHealth = 10000 };
        w.Monsters.Add(ghoul);
        return w;
    }

    /// <summary>
    /// Review finding on PR #212: a save taken while a creature recovers from its blow must not free it on load.
    /// The procedural crypt saves its creatures, so the pause has to come back with the save.
    /// </summary>
    private static void RecoveryPauseSurvivesSaveAndLoad(Action<bool, string> check)
    {
        // Legacy crypt creatures: the fixed first crypt that old saves hold (new runs lay the room network, #223).
        var crypt = CryptDungeonTests.EnterFixed();
        crypt.Progression.UseCombatV2();
        // Only values a real save may hold: the crypt refuses cooldowns above a creature's whole swing, health above the layout's and
        // creatures inside walls, so the fixture moves one creature to open ground and changes nothing else.
        var creature = crypt.Monsters[0];
        long nearX = crypt.PlayerXmm + 1000, nearZ = crypt.PlayerZmm;
        check(crypt.CanStand(nearX, nearZ), "combat-v2-save-setup-open-ground-beside-the-player");
        creature.Xmm = creature.PreviousXmm = nearX; creature.Zmm = creature.PreviousZmm = nearZ;
        creature.AttackCooldownTicks = 0;
        int id = creature.Id;
        crypt.Step();
        check(creature.BossWindupTicks > 0, "combat-v2-save-setup-creature-announces-in-the-crypt");
        for (int i = 0; i < 20 && creature.BossWindupTicks > 0; i++) crypt.Step();
        check(creature.BossWindupTicks == 0, "combat-v2-save-setup-creature-spends-its-blow");
        // The blow is spent; the creature now stands through its recovery. Save and load right here.
        var loaded = CryptDungeonTests.Reload(crypt);
        check(loaded.CombatV2, "combat-v2-save-setup-loaded-world-keeps-combat-v2");
        var same = loaded.Monsters.Find(m => m.Id == id);
        check(same != null && same.Xmm == creature.Xmm && same.Zmm == creature.Zmm, "combat-v2-save-setup-creature-returns-at-its-place");
        long restX = same.Xmm, restZ = same.Zmm;
        loaded.SetMoveInput(-10000, 0);
        bool stood = true;
        for (int i = 0; i < 5; i++) { loaded.Step(); stood &= same.Xmm == restX && same.Zmm == restZ; }
        check(stood, "combat-v2-recovery-pause-survives-save-and-load");
        // The pause is read from the saved cooldown, and the crypt, the woodland, the journey and the wayside refuse a
        // cooldown above a creature's longest saved one. A table row whose whole swing ran longer would turn every save
        // during that swing into a refused one (revision 8: 24, 26 and 30 ticks, no longer the legacy 17).
        // The reader's limit is pinned on its own (it is built from the swing, so the comparison alone cannot fail).
        bool fits = true;
        int[] acceptedPerKind = { 24, 26, 30, 30 };
        for (int kind = 0; kind <= 3; kind++)
        {
            int swing = CombatV2Rules.EnemyWindupTicks(MonsterRole.None, kind) + 1 + CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, kind);
            fits &= swing <= MonsterState.LongestSavedCooldownFor(MonsterRole.None, kind) &&
                MonsterState.LongestSavedCooldownFor(MonsterRole.None, kind) == acceptedPerKind[kind] &&
                swing <= 30 && 30 < MonsterState.SavedCompanionTarget;
        }
        check(fits, "combat-v2-legacy-swing-fits-the-cooldown-a-save-accepts");

        // A save taken while the blow is still announced brings the blow back as well. While a swing is announced
        // the saved cooldown and the warning count down together, so the warning is read back from the cooldown.
        var winding = CryptDungeonTests.EnterFixed();
        winding.Progression.UseCombatV2();
        var swinger = winding.Monsters[0];
        swinger.Xmm = swinger.PreviousXmm = winding.PlayerXmm + 1000; swinger.Zmm = swinger.PreviousZmm = winding.PlayerZmm;
        swinger.AttackCooldownTicks = 0;
        winding.Step();
        winding.Step();
        int left = swinger.BossWindupTicks;
        check(left == CombatV2Rules.EnemyWindupTicks(MonsterRole.None, swinger.Kind) - 1, "combat-v2-save-setup-one-tick-into-the-creature-warning");
        var resumed = CryptDungeonTests.Reload(winding);
        var again = resumed.Monsters.Find(m => m.Id == swinger.Id);
        check(again.BossWindupTicks == left, "combat-v2-announced-blow-survives-save-and-load");
        int resumedHp = resumed.PlayerHealth;
        for (int i = 0; i < left - 1; i++) resumed.Step();
        check(resumed.PlayerHealth == resumedHp, "combat-v2-loaded-creature-keeps-warning-until-the-blow-is-due");
        resumed.Step();
        check(resumed.PlayerHealth < resumedHp, "combat-v2-loaded-creature-lands-the-saved-blow-on-its-tick");

        // The blow keeps the target it was announced at. The companion may have moved behind the player since, so
        // the target is saved with the cooldown instead of being guessed from who stands nearer after the load.
        var aimed = CryptDungeonTests.EnterFixed();
        aimed.Progression.UseCombatV2();
        var archer = aimed.Monsters[0];
        archer.Xmm = archer.PreviousXmm = aimed.PlayerXmm + 1000; archer.Zmm = archer.PreviousZmm = aimed.PlayerZmm;
        archer.AttackCooldownTicks = 0;
        aimed.Step();
        check(archer.BossWindupTicks > 0 && !archer.WindupAtCompanion, "combat-v2-save-setup-creature-announces-at-the-player");
        archer.WindupAtCompanion = true; // as if the companion had been the nearer one when the blow was announced
        var aimedAgain = CryptDungeonTests.Reload(aimed).Monsters.Find(m => m.Id == archer.Id);
        check(aimedAgain.BossWindupTicks == archer.BossWindupTicks && aimedAgain.WindupAtCompanion,
            "combat-v2-announced-blow-keeps-its-target-across-save-and-load");
        // The target mark belongs to a running warning only. A save that carries it on a spent or idle cooldown is refused.
        archer.WindupAtCompanion = false;
        for (int i = 0; i < 20 && archer.BossWindupTicks > 0; i++) aimed.Step();
        check(archer.BossWindupTicks == 0, "combat-v2-save-setup-aimed-blow-is-spent");
        // Revision 8 reads a marked cooldown in the revision-7 windup band as an old announced blow and drops the mark
        // (see RevisionSevenSavesStillLoad); below that band the mark has no warning to belong to.
        Revision7Band(archer.Role, archer.Kind, out int bandLow, out _);
        for (int i = 0; i < 40 && archer.AttackCooldownTicks >= bandLow; i++) aimed.Step();
        check(archer.AttackCooldownTicks > 0 && archer.AttackCooldownTicks < bandLow && archer.BossWindupTicks == 0,
            "combat-v2-save-setup-aimed-blow-pause-below-the-revision-7-band");
        archer.WindupAtCompanion = true;
        check(!CharacterProgression.TryLoad(aimed.Progression.SaveString(), out _), "combat-v2-save-refuses-a-target-mark-without-a-warning");
        archer.WindupAtCompanion = false;

        // A legacy save holds plain cooldowns: up to 17 ticks after a blow that already landed. Switching that
        // character to combat v2 must not read such a number as a blow that is still to come.
        var legacyCrypt = CryptDungeonTests.EnterFixed();
        var struck = legacyCrypt.Monsters[0];
        struck.Xmm = struck.PreviousXmm = legacyCrypt.PlayerXmm + 1000; struck.Zmm = struck.PreviousZmm = legacyCrypt.PlayerZmm;
        struck.AttackCooldownTicks = 0;
        int legacyHp = legacyCrypt.PlayerHealth;
        legacyCrypt.Step();
        check(!legacyCrypt.CombatV2 && legacyCrypt.PlayerHealth < legacyHp && struck.AttackCooldownTicks >= 12,
            "combat-v2-save-setup-legacy-creature-struck-at-once");
        if (!CharacterProgression.TryLoad(legacyCrypt.Progression.SaveString(), out var migrated)) throw new Exception("Legacy dungeon save rejected");
        check(migrated.UseCombatV2(), "combat-v2-save-setup-legacy-save-switches-to-combat-v2");
        var afterSwitch = new ArenaSimulation(123, migrated, 1, LootCatalog.Version1);
        var rested = afterSwitch.Monsters.Find(m => m.Id == struck.Id);
        check(rested.BossWindupTicks == 0, "combat-v2-switched-legacy-cooldown-is-not-an-announced-blow");
        check(rested.AttackCooldownTicks > 0 && rested.RecoveryTicksLeft <= CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, rested.Kind),
            "combat-v2-switched-legacy-cooldown-is-at-most-one-recovery-pause");
    }

    /// <summary>
    /// The act-2 village with remembering villagers: Dorn the guard, struck by the player who stands beside him,
    /// has just announced his blow.
    /// </summary>
    private static ArenaSimulation GuardAnnouncesInTheVillage(out NpcAgent dorn)
    {
        var profile = CharacterProgression.CreateEntryProfile();
        profile.EnterVillage();
        profile.Social.EnableForge();
        profile.UseCombatV2();
        var world = new ArenaSimulation(77, profile, 1, LootCatalog.Version1);
        if (!world.CompleteArrivalScene()) throw new Exception("Village arrival scene refused");
        dorn = world.Npcs.Find(n => n.Id == 2);
        dorn.Xmm = world.PlayerXmm + 1000; dorn.Zmm = world.PlayerZmm;
        if (!world.InteractNpc(2, NpcAction.Attack).Accepted) throw new Exception("The guard was not provoked");
        for (int i = 0; i < 30 && dorn.WindupTicks == 0; i++) world.Step();
        return world;
    }

    /// <summary>
    /// Review findings on PR #212 about the villager's announced blow: a save taken during the warning must bring
    /// the blow back (the village checkpoint keeps the attack cooldown, so the warning is read from it), and the
    /// blow needs sight when it lands, like a creature's.
    /// </summary>
    private static void AnnouncedVillagerBlowIsSavedAndNeedsSight(Action<bool, string> check)
    {
        var world = GuardAnnouncesInTheVillage(out var dorn);
        check(world.CombatV2 && dorn.Mind != null && dorn.WindupTicks == CombatV2Rules.VillagerWindupTicks,
            "combat-v2-village-setup-remembering-guard-announces");
        world.Step();
        int left = dorn.WindupTicks;
        check(left == CombatV2Rules.VillagerWindupTicks - 1, "combat-v2-village-setup-one-tick-into-the-warning");
        if (!CharacterProgression.TryLoad(world.Progression.SaveString(), out var saved)) throw new Exception("Village save rejected");
        var loaded = new ArenaSimulation(77, saved, 1, LootCatalog.Version1);
        var same = loaded.Npcs.Find(n => n.Id == 2);
        check(same.Xmm == dorn.Xmm && same.Zmm == dorn.Zmm && loaded.PlayerXmm == world.PlayerXmm && loaded.PlayerZmm == world.PlayerZmm,
            "combat-v2-village-setup-save-returns-guard-and-player");
        check(same.WindupTicks == left, "combat-v2-villager-warning-survives-save-and-load");
        int hp = loaded.PlayerHealth;
        for (int i = 0; i < left - 1; i++) loaded.Step();
        check(loaded.PlayerHealth == hp, "combat-v2-loaded-villager-keeps-warning-until-the-blow-is-due");
        loaded.Step();
        check(loaded.PlayerHealth < hp, "combat-v2-loaded-villager-lands-the-saved-blow-on-its-tick");

        // During the warning the player slips round a house corner: still within the swing's reach, but out of sight.
        var walled = GuardAnnouncesInTheVillage(out var blind);
        long guardX = 0, guardZ = 0, hideX = 0, hideZ = 0, margin = ArenaSimulation.PlayerRadiusMm + 50, inset = margin + 150;
        bool corner = false;
        for (int i = 0; i < EntryWorldLayout.BuildingCount && !corner; i++)
        {
            var house = EntryWorldLayout.Building(i);
            // East of the house just below its north-east corner, and north of it just west of the same corner.
            guardX = house.X + house.HalfWidth + margin; guardZ = house.Z + house.HalfDepth - inset;
            hideX = house.X + house.HalfWidth - inset; hideZ = house.Z + house.HalfDepth + margin;
            long apart = (guardX - hideX) * (guardX - hideX) + (guardZ - hideZ) * (guardZ - hideZ);
            corner = EntryWorldLayout.CanStand(guardX, guardZ) && EntryWorldLayout.CanStand(hideX, hideZ) &&
                !EntryWorldLayout.HasSight(guardX, guardZ, hideX, hideZ) &&
                apart <= CombatV2Rules.EnemyImpactReachMm * CombatV2Rules.EnemyImpactReachMm;
        }
        check(corner, "combat-v2-village-setup-house-corner-within-reach-blocks-sight");
        blind.Xmm = blind.PreviousXmm = guardX; blind.Zmm = blind.PreviousZmm = guardZ;
        PlacePlayer(walled, hideX, hideZ);
        int hidden = walled.PlayerHealth;
        for (int i = 0; i < CombatV2Rules.VillagerWindupTicks; i++) walled.Step();
        // The blow was spent (the pause after it has begun), not called off; it just found nobody it could see.
        check(blind.AttackCooldownTicks == CombatV2Rules.VillagerRecoveryTicks, "combat-v2-village-setup-blow-behind-the-corner-was-spent");
        check(walled.PlayerHealth == hidden, "combat-v2-villager-blow-does-not-pass-a-wall");

        // A remembering villager decides to attack when the warning begins and sees the result five ticks later.
        // The blow that lands is credited to that decision, as a creature's announced blow is.
        var taught = GuardAnnouncesInTheVillage(out var pupil);
        int before = pupil.Mind.Cognition.Weight(AshenCrypt.MemoryForge.ForgeAction.Attack, 2), health = taught.PlayerHealth;
        for (int i = 0; i < CombatV2Rules.VillagerWindupTicks; i++) taught.Step();
        check(taught.PlayerHealth < health, "combat-v2-village-setup-remembering-guard-lands-his-blow");
        check(pupil.Mind.Cognition.Weight(AshenCrypt.MemoryForge.ForgeAction.Attack, 2) > before,
            "combat-v2-villager-learns-from-the-blow-that-landed");

        // The checkpoint is read from a save file, so its cooldown is untrusted. It may hold a running warning, never more.
        string fullWarning = WithGuardCooldown(world.Progression.Social.Forge.Token().Split(':')[3],
            CombatV2Rules.VillagerRecoveryTicks + CombatV2Rules.VillagerWindupTicks);
        check(ForgeVillageCheckpoint.TryRead(fullWarning, out var accepted) && accepted != null, "combat-v2-village-checkpoint-accepts-a-full-warning");
        check(!ForgeVillageCheckpoint.TryRead(WithGuardCooldown(fullWarning, CombatV2Rules.VillagerRecoveryTicks + CombatV2Rules.VillagerWindupTicks + 1), out _),
            "combat-v2-village-checkpoint-refuses-a-cooldown-beyond-any-warning");
        // A legacy village knows no warnings. A save that claims one there is cut back to the plain pause, so nothing
        // shows a warning that no rule would ever resolve.
        var legacyProfile = CharacterProgression.CreateEntryProfile();
        legacyProfile.EnterVillage();
        legacyProfile.Social.EnableForge();
        var legacyVillage = new ArenaSimulation(77, legacyProfile, 1, LootCatalog.Version1);
        if (!legacyVillage.CompleteArrivalScene()) throw new Exception("Legacy village arrival scene refused");
        legacyVillage.Step();
        if (!CharacterProgression.TryLoad(legacyVillage.Progression.SaveString(), out var legacySaved)) throw new Exception("Legacy village save rejected");
        legacySaved.Social.Forge.Checkpoint = WithGuardCooldown(legacySaved.Social.Forge.Checkpoint,
            CombatV2Rules.VillagerRecoveryTicks + CombatV2Rules.VillagerWindupTicks);
        var legacyLoaded = new ArenaSimulation(77, legacySaved, 1, LootCatalog.Version1);
        var legacyGuard = legacyLoaded.Npcs.Find(n => n.Id == 2);
        check(!legacyLoaded.CombatV2 && legacyLoaded.CurrentTick == legacyVillage.CurrentTick, "combat-v2-village-setup-legacy-checkpoint-was-read");
        check(legacyGuard.WindupTicks == 0 && legacyGuard.AttackCooldownTicks == CombatV2Rules.VillagerRecoveryTicks,
            "combat-v2-legacy-village-never-holds-a-warning");
    }

    /// <summary>Test fixture only: the same village checkpoint with another attack cooldown for the guard (villager 2).</summary>
    private static string WithGuardCooldown(string checkpoint, long cooldown)
    {
        byte[] bytes = Convert.FromBase64String(checkpoint);
        // 108 bytes of header (version, seed, tick, random state, player), then nine 64-bit values per villager; the fifth is the cooldown.
        Array.Copy(BitConverter.GetBytes(cooldown), 0, bytes, 108 + (2 * 9 + 4) * 8, 8);
        return Convert.ToBase64String(bytes);
    }

    /// <summary>Test fixture only: put the player somewhere without walking him there.</summary>
    private static void PlacePlayer(ArenaSimulation world, long x, long z)
    {
        foreach (string name in new[] { "PlayerXmm", "PrevPlayerXmm" })
            typeof(ArenaSimulation).GetProperty(name).GetSetMethod(true).Invoke(world, new object[] { x });
        foreach (string name in new[] { "PlayerZmm", "PrevPlayerZmm" })
            typeof(ArenaSimulation).GetProperty(name).GetSetMethod(true).Invoke(world, new object[] { z });
    }

    /// <summary>
    /// Review findings on PR #212: the picture has to announce what the Core is going to do. Which attack a warning
    /// stands for and whom it is aimed at are answered here, by the Core; the Unity side only projects the answer.
    /// </summary>
    private static void WarningsNameTheirAttackAndTarget(Action<bool, string> check)
    {
        // The ember warden's pulse is drawn as a four-metre ring. Under combat v2 he also swings between two pulses;
        // that warning is an ordinary swing and must not be drawn as the ring.
        var swing = WardenAnnounces(true, false, out var swinging);
        check(swinging.BossWindupTicks == 11, "combat-v2-warning-setup-warden-swings");
        check(!swing.PulseAnnounced(swinging), "combat-v2-warden-swing-is-not-announced-as-a-pulse");
        var pulse = WardenAnnounces(true, true, out var pulsing);
        check(pulsing.BossWindupTicks == 8 && pulse.PulseAnnounced(pulsing), "combat-v2-warden-pulse-is-announced-as-a-pulse");
        var legacy = WardenAnnounces(false, true, out var old);
        check(old.BossWindupTicks == 8 && legacy.PulseAnnounced(old), "combat-v2-legacy-warden-warning-stays-a-pulse");
        for (int i = 0; i < 8; i++) pulse.Step();
        check(pulsing.BossWindupTicks == 0 && !pulse.PulseAnnounced(pulsing), "combat-v2-no-pulse-is-announced-once-it-has-resolved");

        // A blow announced at the companion is aimed at the companion, one at the player at the player.
        var fight = CompanionFight(true, 1000, out var companion, out var ghoul);
        check(!fight.AnnouncedBlowTarget(ghoul, out _, out _), "combat-v2-no-warning-has-no-target");
        fight.Step();
        check(ghoul.BossWindupTicks > 0 && (companion.Xmm != fight.PlayerXmm || companion.Zmm != fight.PlayerZmm),
            "combat-v2-warning-setup-companion-stands-apart-from-the-player");
        check(fight.AnnouncedBlowTarget(ghoul, out long aimX, out long aimZ) && aimX == companion.Xmm && aimZ == companion.Zmm,
            "combat-v2-warning-at-the-companion-is-aimed-at-the-companion");
        var duel = V2World(72, out _);
        var foe = duel.Monsters[0];
        foe.Kind = 0; foe.Xmm = duel.PlayerXmm + 1000; foe.Zmm = duel.PlayerZmm; foe.AttackCooldownTicks = 0; foe.Health = foe.MaxHealth = 5000;
        duel.Step();
        check(duel.AnnouncedBlowTarget(foe, out long atX, out long atZ) && atX == duel.PlayerXmm && atZ == duel.PlayerZmm,
            "combat-v2-warning-at-the-player-is-aimed-at-the-player");
    }

    /// <summary>The ember warden beside the player in his rift, having just announced: a pulse if one is ready, else his swing.</summary>
    private static ArenaSimulation WardenAnnounces(bool v2, bool pulseReady, out MonsterState warden)
    {
        var p = new CharacterProgression();
        if (v2) p.UseCombatV2();
        var w = new ArenaSimulation(61, p, new System.Numerics.BigInteger(2));
        foreach (var m in w.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        warden = w.Monsters[2];
        warden.Xmm = w.PlayerXmm + 1000; warden.Zmm = w.PlayerZmm;
        warden.AttackCooldownTicks = 0; warden.BossPulseCooldownTicks = pulseReady ? 0 : 40;
        warden.Health = warden.MaxHealth = 50000;
        w.Step();
        return w;
    }

    private static MonsterState LegacyCreature(int kind)
    { return new MonsterState { Id = 1, Kind = kind, Health = 5000, MaxHealth = 5000 }; }

    /// <summary>One table row under combat v2: speed toward a distant player, then the announced blow and the pause after it.</summary>
    private static void EnemyTableRow(Action<bool, string> check, string name, Func<MonsterState> make, long reach, int chase, int windup, int recovery)
    {
        var far = V2World(41, out _);
        far.Monsters.Clear();
        var runner = make();
        runner.Xmm = far.PlayerXmm + 8000; runner.Zmm = far.PlayerZmm;
        far.Monsters.Add(runner);
        long from = runner.Xmm;
        far.Step();
        check(from - runner.Xmm == chase, "combat-v2-table-chase-" + name);
        var near = V2World(42, out _);
        near.Monsters.Clear();
        var m = make();
        m.Xmm = near.PlayerXmm + reach; m.Zmm = near.PlayerZmm; m.AttackCooldownTicks = 0;
        // Role tactics (#221) decide where and when a role creature strikes; the table values are read where the
        // tactic strikes at once: a shield bearer in the player's front, an elite on its patience tick.
        if (m.Role == MonsterRole.Shield) { m.Xmm = near.PlayerXmm; m.Zmm = near.PlayerZmm + reach; }
        if (m.Role == MonsterRole.Elite) m.Id = MonsterTactics.ElitePatienceTicks - 1;
        near.Monsters.Add(m);
        near.Step();
        check(m.BossWindupTicks == windup, "combat-v2-table-windup-" + name);
        check(windup >= 5, "combat-v2-table-warns-at-least-five-ticks-" + name);
        for (int i = 0; i < windup; i++) near.Step();
        check(m.BossWindupTicks == 0 && m.RecoveryTicksLeft == recovery, "combat-v2-table-recovery-" + name);
    }

    private static void SameInputsGiveTheSameWorld(Action<bool, string> check)
    {
        var a = V2World(21, out _); var b = V2World(21, out _);
        Target(a, 1500); Target(b, 1500);
        bool same = true;
        for (int tick = 0; tick < 200; tick++)
        {
            foreach (var w in new[] { a, b })
            {
                w.SetMoveInput(tick % 40 < 20 ? 10000 : -10000, tick % 7 == 0 ? 10000 : 0);
                if (tick % 9 == 0) w.ActivateSkill(tick % 18 == 0 ? 0 : 1);
                if (tick % 31 == 5) w.StartDodge(0, -10000);
                w.SetGuard(tick % 50 > 40);
                w.Step();
            }
            same &= a.ComputeWorldHash() == b.ComputeWorldHash();
        }
        check(same, "combat-v2-same-inputs-same-world-for-200-ticks");
    }
}
