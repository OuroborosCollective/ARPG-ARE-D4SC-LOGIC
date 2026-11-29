using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AreArpg.Core;

/// <summary>Offline scenario fixtures driving the real simulation. Invoked only by --combat-benchmark.</summary>
internal static partial class CombatBenchmark
{
    private enum Policy { Strike, GuardAndHeal, DodgeCastAndHeal }
    private sealed record Loadout(WeaponDefinition Definition, LootItem Receipt, RegionalRelic Relic);
    private sealed record Outcome(string Result, int Ticks, int EnemyHealthRemoved, int HpLostOnDamageTicks,
        int Hits, int Misses, int Blocked, int Dodged, int PotionsUsed, int WarningTicks, ulong Inputs, ulong FinalHash);

    internal static int Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var loadouts = Loadouts();
        var encounters = new List<string> { "ghoul", "knight", "crypt-boss", "ember-warden", "road-bear", "rattler" };
        encounters.AddRange(MonsterCatalog.All.Select(enemy => enemy.Id));
        var checkpoints = new Dictionary<string, string>
        {
            ["rattler"] = RattlerEncounterTests.Den().Progression.SaveString(),
            ["road-bear"] = HunterEncounterTests.Road().Progression.SaveString(),
            ["rattler-hunter"] = HunterDen(true),
            ["rattler-hunter-waiting"] = HunterDen(false)
        };
        encounters.Add("rattler-hunter");
        encounters.Add("rattler-hunter-waiting");
        Console.WriteLine("weapon,training,level,encounter,policy,power_bp,haste_bp,ward_bp,siphon_bp,outcome,ticks,enemy_hp_removed,hp_lost_on_damage_ticks,hits,misses,blocks,dodges,potions_used,warning_ticks,input_hash,world_hash");
        foreach (var loadout in loadouts.Values)
        foreach (int level in new[] { 1, 25, 50, 99 })
        foreach (string encounter in encounters)
        foreach (Policy policy in Enum.GetValues<Policy>())
        {
            // The two recruited-hunter controls share a prior kill. Use the fixed-source gear for this pair.
            if (encounter.StartsWith("rattler-hunter", StringComparison.Ordinal) && loadout.Receipt != null) continue;
            checkpoints.TryGetValue(encounter, out string checkpoint);
            var first = VerifiedSimulation(loadout, level, encounter, policy, checkpoint, 123);
            var item = loadout.Receipt == null ? new WeaponItem(loadout.Definition) : new WeaponItem(loadout.Receipt);
            Console.WriteLine(string.Join(",", loadout.Definition.Id, WeaponMasteryRules.Trains(loadout.Definition.TrainingFamily) ? loadout.Definition.TrainingFamily.ToString() : "none", level,
                encounter, policy, item.Bonus(WeaponAffix.Power),
                item.Bonus(WeaponAffix.Haste), item.Bonus(WeaponAffix.Ward), item.Bonus(WeaponAffix.Siphon),
                first.Result, first.Ticks, first.EnemyHealthRemoved, first.HpLostOnDamageTicks, first.Hits,
                first.Misses, first.Blocked, first.Dodged, first.PotionsUsed, first.WarningTicks,
                first.Inputs.ToString("x16"), first.FinalHash.ToString("x16")));
        }
        return 0;
    }

    private static SortedDictionary<string, Loadout> Loadouts()
    {
        var result = new SortedDictionary<string, Loadout>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 2500; seed++)
        {
            // Ordinal one is legal for a fresh benchmark character. Keep the first receipt for each ID.
            var receipt = LootCatalog.Version4.GenerateFlagged(seed, 3, 50, 42, 2, 1,
                LootCatalog.FinalCryptFlag | LootCatalog.BossFlag);
            if (receipt == null) continue;
            var weapon = new WeaponItem(receipt).Definition;
            result.TryAdd(weapon.Id, new Loadout(weapon, receipt, RegionalRelic.None));
        }
        if (result.Count != WeaponCatalog.Count + 42) throw new InvalidDataException("Incomplete random equipment sample");
        foreach (var id in RegionalRelics.All)
        {
            var weapon = RegionalRelics.HandDefinition(id);
            if (weapon != null) result.Add(weapon.Id, new Loadout(weapon, null, id));
        }
        return result;
    }

    private static string HunterDen(bool follow)
    {
        var road = CompanionForgeTests.RescueFixture();
        if (!road.RecruitHunter().Accepted || (!follow && !road.DismissCompanion().Accepted))
            throw new InvalidDataException("Hunter recruitment fixture failed");
        var p = road.Progression;
        for (int i = p.HungerStage; i < 4; i++) p.DiscoverHungerClue();
        p.ChooseHungerSupply(HungerChoice.Protect);
        p.TravelHunger(6, false);
        p.Investigation.Clues = 7;
        p.Investigation.Approach = SealApproach.Investigated;
        var crypt = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
        HunterEncounterTests.Move(crypt, 0, 15000);
        if (!crypt.ActOnHunger(HungerAction.InspectCryptTrace).Accepted || !crypt.ActOnHunger(HungerAction.OpenInnerDoor).Accepted)
            throw new InvalidDataException("Hunter den fixture could not open the passage");
        HunterEncounterTests.Move(crypt, 0, 24000);
        var den = crypt.TryTraversePassage();
        if (den == null || den.CompanionPresent != follow) throw new InvalidDataException("Hunter party mismatch");
        return den.Progression.SaveString();
    }

    private static Outcome VerifiedSimulation(Loadout loadout, int level, string encounter, Policy policy, string checkpoint, ulong seed)
    {
        var first = Simulate(loadout, level, encounter, policy, checkpoint, seed);
        var second = Simulate(loadout, level, encounter, policy, checkpoint, seed);
        if (first != second) throw new InvalidDataException($"Replay mismatch for {loadout.Definition.Id}/{level}/{encounter}/{policy}/{seed}");
        return first;
    }

    private static Outcome Simulate(Loadout loadout, int level, string encounter, Policy policy, string scenarioSave, ulong seed)
    {
        var progress = new CharacterProgression();
        if (scenarioSave != null && !CharacterProgression.TryLoad(scenarioSave, out progress))
            throw new InvalidDataException("Encounter checkpoint no longer loads");
        progress.UseCombatV2();
        progress.Equipment.Enable(progress);
        if (loadout.Receipt == null)
        {
            if (!progress.Equipment.ClaimRegionalRelic(progress, loadout.Relic))
                throw new InvalidDataException("Regional equipment fixture refused");
        }
        else
        {
            progress.RecordKill();
            if (!progress.CollectItem(loadout.Receipt)) throw new InvalidDataException("Loot receipt refused");
        }
        foreach (var skill in WeaponMasteryRules.TrainedFamilies)
        {
            progress.WeaponMastery.Record(skill, WeaponMasteryRules.ExperienceForLevel(level));
            if (progress.WeaponMastery.Level(skill) != level) throw new InvalidDataException("Mastery fixture rejected");
        }
        progress.Crafting.AddPotion(PotionType.Heal, PotionTier.Small);
        var world = new ArenaSimulation(seed, progress, encounter == "ember-warden" ? 2 : 1, LootCatalog.Version4);
        bool equipped = loadout.Receipt == null ? world.TrySetRegionalRelicEquipped(loadout.Relic, true)
            : world.TryEquipWeapon(loadout.Receipt.KillOrdinal);
        if (!equipped) throw new InvalidDataException($"Equip failed for {loadout.Definition.Id}/{encounter}");
        var target = SelectTarget(world, encounter);
        int initialHp = target.Health, ticks = 0, loss = 0, hits = 0, misses = 0, warnings = 0;
        ulong inputs = 14695981039346656037UL;
        while (ticks < 600 && !world.GameOver && !target.IsDead)
        {
            long dx = target.Xmm - world.PlayerXmm, dz = target.Zmm - world.PlayerZmm;
            long range = world.AttackRange(0);
            bool close = dx * dx + dz * dz <= range * range;
            bool warning = target.BossWindupTicks > 0;
            if (warning) warnings++;
            long x = close ? 0 : Math.Sign(dx) * 10000, z = close ? 0 : Math.Sign(dz) * 10000;
            bool tactical = policy == Policy.DodgeCastAndHeal;
            bool guard = policy == Policy.GuardAndHeal && warning;
            bool dodge = tactical && warning && target.BossWindupTicks <= 3;
            bool drink = policy != Policy.Strike && !guard && !dodge && world.PlayerHealth <= world.MaxPlayerHealth / 2 &&
                progress.Crafting.PotionCount(PotionType.Heal) > 0;
            // A long-range player still needs to approach the hunter to trigger the authored road encounter.
            if (tactical && encounter == "road-bear" && !progress.Road.Started)
            {
                x = Math.Sign(HunterEncounter.HunterX - world.PlayerXmm) * 10000;
                z = Math.Sign(HunterEncounter.HunterZ - world.PlayerZmm) * 10000;
            }
            bool strike = !guard && !dodge && !drink && close;
            int slot = tactical && world.Cooldowns[3] == 0 ? 3 : 0;
            // Bind every offered input, including presses the action controller rejects.
            uint frame = (uint)((Math.Sign(x) + 1) + 3 * (Math.Sign(z) + 1) + (guard ? 16 : 0) +
                (drink ? 32 : 0) + (strike ? 64 : 0) + (dodge ? 128 : 0) + (strike && slot == 3 ? 256 : 0) +
                (dodge ? (Math.Sign(dx) + 1) * 512 + (Math.Sign(dz) + 1) * 2048 : 0));
            inputs = unchecked((inputs ^ frame) * 1099511628211UL);
            world.SetMoveInput(x, z);
            world.SetGuard(guard);
            if (dodge) world.StartDodge(-Math.Sign(dx)*10000, -Math.Sign(dz)*10000);
            if (drink) world.DrinkPotion(PotionType.Heal);
            if (strike) world.ActivateSkill(slot);
            int playerBefore = world.PlayerHealth;
            world.Step();
            loss += Math.Max(0, playerBefore - world.PlayerHealth);
            foreach (var impact in world.Impacts) { hits += impact.Hits; misses += impact.Misses; }
            ticks++;
        }
        string outcome = target.IsDead && world.GameOver ? "mutual" : target.IsDead ? "win" :
            world.GameOver ? "defeat" : "timeout";
        return new Outcome(outcome, ticks, initialHp - target.Health, loss, hits, misses, world.BlockedAttacks,
            world.DodgedAttacks, 1 - progress.Crafting.PotionCount(PotionType.Heal), warnings, inputs, world.ComputeWorldHash());
    }

    private static MonsterState SelectTarget(ArenaSimulation world, string encounter)
    {
        if (encounter == "road-bear") return world.Progression.Road.Bear;
        if (encounter.StartsWith("rattler", StringComparison.Ordinal)) return world.Progression.Rattler.Creature;
        var definition = MonsterCatalog.Definition(encounter);
        var target = definition == null
            ? world.Monsters[encounter == "ghoul" ? 0 : encounter == "knight" ? 1 : 2]
            : MonsterCatalog.Spawn(encounter, 101, 3000, 4000, 1);
        // Isolate the selected opponent. Named roles start five metres away on the empty arena floor.
        world.Monsters.Clear();
        world.Monsters.Add(target);
        return target;
    }
}
