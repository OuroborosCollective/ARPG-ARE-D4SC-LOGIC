using System;
using System.Collections.Generic;
using System.Globalization;
using AreArpg.Core;

/// <summary>
/// #277 steps 2 to 4 (owner material path 2026-12-08): Bernstein is a woodcutting side find from Woodcutting 10, Raustein a
/// mining side product from Mining 20 whose shards the flask's second upgrade needs, Hartfell from the Hartfell bushes from
/// Herbalism 30 (12 fibres give a Hartfellleinen, the linen the wrapper). The upgrade at the checkpoint lantern spends exactly
/// the next level's materials and writes the flask section; the crafting token grows to version 3 with a reader for 1 and 2.
/// The Wildwood's nine gathering spots are planned from the ground: trees lowest, Hartfell highest, adits between.
/// </summary>
internal static class FlaskUpgradeTests
{
    public static void Run(Action<bool, string> check)
    {
        MaterialsAreAppended(check);
        SideFindsStartAtTheirLevel(check);
        HigherLevelsNeverFindLess(check);
        MaterialRecipes(check);
        UpgradeSpendsExactlyTheNextLevel(check);
        CraftingTokenVersionThree(check);
        UpgradeIsSavedAndReadBack(check);
        GatherPlanUsesTheGround(check);
        GatherSeedVariesByExpedition(check);
        GatherStatePersistsAndMigrates(check);
        GatherStateResetsAtRest(check);
        InvalidGatherStateRefusesLoad(check);
        BrewedHealRespectsEveryCapacity(check);
    }

    /// <summary>Issue #277: a brewed heal potion replaces one spent charge and never exceeds the capacity 1/2/4/6;
    /// a full flask keeps every herb, and alchemy still brews the other potions.</summary>
    private static void BrewedHealRespectsEveryCapacity(Action<bool, string> check)
    {
        foreach (int level in new[] { 0, 1, 2, 3 })
        {
            var c = new CharacterProgression();
            c.SetFlaskLevel(level);
            int capacity = c.Crafting.FlaskCapacity;
            c.Crafting.AddMaterial(MaterialKind.Ashenflieder, 2 * capacity + 2);
            c.Crafting.AddMaterial(MaterialKind.Glutklee, capacity + 1);
            for (int i = 0; i < capacity; i++)
                check(c.Crafting.BrewPotion(PotionType.Heal, 30UL + (ulong)i) && c.Crafting.FlaskCharges == i + 1,
                    "flask-brew-refills-one-charge-at-capacity-" + capacity);
            long xp = c.Crafting.Experience(CraftSkill.Alchemy);
            int herbs = c.Crafting.MaterialCount(MaterialKind.Ashenflieder);
            check(c.Crafting.FlaskFull && !c.Crafting.BrewPotion(PotionType.Heal, 40UL) &&
                c.Crafting.FlaskCharges == capacity && c.Crafting.MaterialCount(MaterialKind.Ashenflieder) == herbs &&
                c.Crafting.Experience(CraftSkill.Alchemy) == xp,
                "flask-brew-never-exceeds-capacity-" + capacity);
            c.Crafting.AddMaterial(MaterialKind.Grauwurz, 1); c.Crafting.AddMaterial(MaterialKind.Dornbeere, 1);
            check(c.Crafting.BrewPotion(PotionType.Ward, 41UL) && c.Crafting.PotionCount(PotionType.Ward) == 1 &&
                c.Crafting.FlaskCharges == capacity,
                "flask-full-capacity-" + capacity + "-still-brews-ward");
            check(c.Crafting.DrinkPotion(PotionType.Heal) && c.Crafting.FlaskCharges == capacity - 1 &&
                c.Crafting.BrewPotion(PotionType.Heal, 42UL) && c.Crafting.FlaskCharges == capacity &&
                c.Crafting.MaterialCount(MaterialKind.Ashenflieder) == 0 && c.Crafting.MaterialCount(MaterialKind.Glutklee) == 0,
                "flask-drunk-charge-refilled-at-capacity-" + capacity);
        }
        // Full ingredient control against the real recipe: one short herb is refused without taking the other one;
        // exactly the recipe is consumed, earns XP and fills one charge.
        CraftingRules.PotionRecipe(PotionType.Heal, out MaterialKind a, out int ca, out MaterialKind b, out int cb);
        var short1 = new CharacterProgression();
        short1.Crafting.AddMaterial(a, ca - 1); short1.Crafting.AddMaterial(b, cb);
        check(!short1.Crafting.BrewPotion(PotionType.Heal, 50UL) && short1.Crafting.FlaskCharges == 0 &&
            short1.Crafting.MaterialCount(a) == ca - 1 && short1.Crafting.MaterialCount(b) == cb,
            "flask-brew-refused-when-the-first-herb-is-short-and-keeps-the-other");
        var short2 = new CharacterProgression();
        short2.Crafting.AddMaterial(a, ca); short2.Crafting.AddMaterial(b, cb - 1);
        check(!short2.Crafting.BrewPotion(PotionType.Heal, 51UL) && short2.Crafting.FlaskCharges == 0 &&
            short2.Crafting.MaterialCount(a) == ca && short2.Crafting.MaterialCount(b) == cb - 1,
            "flask-brew-refused-when-the-second-herb-is-short-and-keeps-the-other");
        var exact = new CharacterProgression();
        exact.Crafting.AddMaterial(a, ca); exact.Crafting.AddMaterial(b, cb);
        check(exact.Crafting.BrewPotion(PotionType.Heal, 52UL) && exact.Crafting.FlaskCharges == 1 &&
            exact.Crafting.MaterialCount(a) == 0 && exact.Crafting.MaterialCount(b) == 0 &&
            exact.Crafting.Experience(CraftSkill.Alchemy) > 0, "flask-brew-takes-exactly-the-recipe-and-earns-xp");
    }

    /// <summary>#277 review: the same expedition always rolls the same side finds, different expeditions do not
    /// repeat one fixed sequence for every player.</summary>
    private static void GatherSeedVariesByExpedition(Action<bool, string> check)
    {
        ulong again = ResourceLandExpedition.GatherSeed(42UL, 1, 2);
        check(again == ResourceLandExpedition.GatherSeed(42UL, 1, 2), "flask-gather-seed-reproducible");
        var sequences = new HashSet<string>();
        for (ulong world = 1; world <= 10; world++)
        {
            var roll = new System.Text.StringBuilder();
            for (int use = 0; use < ResourceLandExpedition.GatherActionsPerSpot; use++)
                roll.Append(string.Join(",", CraftingRules.Gather(CraftSkill.Woodcutting, 10, ResourceLandExpedition.GatherSeed(world, 0, use)))).Append(';');
            sequences.Add(roll.ToString());
        }
        check(sequences.Count >= 8, "flask-gather-seed-differs-between-expeditions");
        check(ResourceLandExpedition.GatherSeed(1UL, 0, 0) != ResourceLandExpedition.GatherSeed(2UL, 0, 0) &&
            ResourceLandExpedition.GatherSeed(1UL, 0, 0) != ResourceLandExpedition.GatherSeed(1UL, 1, 0) &&
            ResourceLandExpedition.GatherSeed(1UL, 0, 0) != ResourceLandExpedition.GatherSeed(1UL, 0, 1), "flask-gather-seed-mixes-index-and-use");
    }

    private static void MaterialsAreAppended(Action<bool, string> check)
    {
        check((int)MaterialKind.Honig == 11 && (int)MaterialKind.Bernstein == 12 && (int)MaterialKind.Raustein == 13 &&
            (int)MaterialKind.RausteinScherben == 14 && (int)MaterialKind.Hartfell == 15 && (int)MaterialKind.Hartfellleinen == 16 &&
            (int)MaterialKind.HartfellUmmantelung == 17 && CraftingRules.MaterialCount == 18 && CraftingRules.MaterialsBeforeFlask == 12,
            "flask-materials-appended-after-honey");
    }

    private static void SideFindsStartAtTheirLevel(Action<bool, string> check)
    {
        check(!CraftingRules.SideFindFor(CraftSkill.Woodcutting, 9, out _, out _) &&
            CraftingRules.SideFindFor(CraftSkill.Woodcutting, 10, out var wood, out int woodBp) && wood == MaterialKind.Bernstein && woodBp == 400,
            "flask-side-find-bernstein-from-woodcutting-ten");
        check(!CraftingRules.SideFindFor(CraftSkill.Mining, 19, out _, out _) &&
            CraftingRules.SideFindFor(CraftSkill.Mining, 20, out var ore, out int oreBp) && ore == MaterialKind.Raustein && oreBp == 500,
            "flask-side-find-raustein-from-mining-twenty");
        check(!CraftingRules.SideFindFor(CraftSkill.Herbalism, 29, out _, out _) &&
            CraftingRules.SideFindFor(CraftSkill.Herbalism, 30, out var herb, out int herbBp) && herb == MaterialKind.Hartfell && herbBp == 5000,
            "flask-side-find-hartfell-from-herbalism-thirty");
        bool none = true;
        foreach (var skill in new[] { CraftSkill.Alchemy, CraftSkill.FirstAid, CraftSkill.Carpentry, CraftSkill.Smithing })
            none &= !CraftingRules.SideFindFor(skill, 99, out _, out _);
        check(none, "flask-side-finds-only-for-the-three-gather-skills");
        // A raw gather roll below the threshold never carries the side find; the chance holds over many seeds (Wolfram: 4 %).
        int wood10 = 0, wood30 = 0, ore20 = 0;
        for (ulong seed = 0; seed < 20000; seed++)
        {
            if (CraftingRules.Gather(CraftSkill.Woodcutting, 9, seed)[(int)MaterialKind.Bernstein] > 0) wood10++;
            if (CraftingRules.Gather(CraftSkill.Woodcutting, 30, seed)[(int)MaterialKind.Bernstein] > 0) wood30++;
            if (CraftingRules.Gather(CraftSkill.Mining, 20, seed)[(int)MaterialKind.Raustein] > 0) ore20++;
        }
        check(wood10 == 0 && wood30 > 680 && wood30 < 920 && ore20 > 880 && ore20 < 1120,
            "flask-side-find-chance-four-and-five-percent");
    }

    private static void HigherLevelsNeverFindLess(Action<bool, string> check)
    {
        bool ok = true;
        for (ulong seed = 0; seed < 500 && ok; seed++)
            foreach (var skill in new[] { CraftSkill.Woodcutting, CraftSkill.Mining, CraftSkill.Herbalism })
            {
                var low = CraftingRules.Gather(skill, 10, seed);
                var high = CraftingRules.Gather(skill, 60, seed);
                for (int i = 0; i < low.Length; i++) ok &= high[i] >= low[i];
            }
        check(ok, "flask-gather-higher-level-never-finds-less");
    }

    private static void MaterialRecipes(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        var c = p.Crafting;
        check(!c.CrushRaustein() && !c.WeaveHartfellLinen() && !c.SewFlaskWrapper() && c.MaterialCount(MaterialKind.RausteinScherben) == 0,
            "flask-recipes-need-their-material");
        c.AddMaterial(MaterialKind.Raustein, 2);
        check(c.CrushRaustein() && c.MaterialCount(MaterialKind.Raustein) == 1 && c.MaterialCount(MaterialKind.RausteinScherben) == 2,
            "flask-raustein-grinds-into-two-shards");
        c.AddMaterial(MaterialKind.Hartfell, 13);
        check(c.WeaveHartfellLinen() && c.MaterialCount(MaterialKind.Hartfell) == 1 && c.MaterialCount(MaterialKind.Hartfellleinen) == 1,
            "flask-twelve-hartfell-weave-one-linen");
        check(c.SewFlaskWrapper() && c.MaterialCount(MaterialKind.Hartfellleinen) == 0 && c.MaterialCount(MaterialKind.HartfellUmmantelung) == 1,
            "flask-linen-sews-the-wrapper");
        check(p.Crafting.Level(CraftSkill.Herbalism) == 1 && p.Crafting.Level(CraftSkill.Mining) == 1, "flask-recipes-train-the-trade");
    }

    private static void UpgradeSpendsExactlyTheNextLevel(Action<bool, string> check)
    {
        HealingFlask.UpgradeCost(0, out var a0, out int ca0, out _, out int cb0);
        HealingFlask.UpgradeCost(1, out var a1, out int ca1, out var b1, out int cb1);
        HealingFlask.UpgradeCost(2, out var a2, out int ca2, out _, out _);
        check(a0 == MaterialKind.Bernstein && ca0 == 3 && cb0 == 0 && a1 == MaterialKind.Bernstein && ca1 == 4 &&
            b1 == MaterialKind.RausteinScherben && cb1 == 6 && a2 == MaterialKind.HartfellUmmantelung && ca2 == 1,
            "flask-upgrade-costs-owner-table");
        check(Throws(() => HealingFlask.UpgradeCost(3, out _, out _, out _, out _)), "flask-upgrade-cost-refuses-level-three");

        var p = new CharacterProgression();
        var c = p.Crafting;
        check(!c.CanUpgradeFlask && !c.TryUpgradeFlask() && p.FlaskLevel == 0 && !p.TryGetSection(HealingFlask.Section, out _),
            "flask-upgrade-needs-bernstein");
        c.AddMaterial(MaterialKind.Bernstein, 3);
        check(c.CanUpgradeFlask && c.TryUpgradeFlask() && p.FlaskLevel == 1 && c.FlaskCapacity == 2 &&
            c.MaterialCount(MaterialKind.Bernstein) == 0 && p.TryGetSection(HealingFlask.Section, out string token) && token == "1,1",
            "flask-upgrade-one-two-charges-writes-section");
        c.AddMaterial(MaterialKind.Bernstein, 4);
        c.AddMaterial(MaterialKind.RausteinScherben, 5);
        string before = p.SaveString();
        check(!c.CanUpgradeFlask && !c.TryUpgradeFlask() && c.MaterialCount(MaterialKind.Bernstein) == 4 && p.SaveString() == before,
            "flask-upgrade-refused-keeps-materials");
        c.AddMaterial(MaterialKind.RausteinScherben, 1);
        check(c.TryUpgradeFlask() && p.FlaskLevel == 2 && c.FlaskCapacity == 4 && c.MaterialCount(MaterialKind.RausteinScherben) == 0 &&
            c.MaterialCount(MaterialKind.Bernstein) == 0 && !c.TryUpgradeFlask() && p.FlaskLevel == 2, "flask-upgrade-two-four-charges");
        c.AddMaterial(MaterialKind.HartfellUmmantelung, 1);
        check(c.TryUpgradeFlask() && p.FlaskLevel == 3 && c.FlaskCapacity == 6 && c.MaterialCount(MaterialKind.HartfellUmmantelung) == 0 &&
            !c.CanUpgradeFlask && !c.TryUpgradeFlask() && p.TryGetSection(HealingFlask.Section, out string max) && max == "1,3",
            "flask-upgrade-three-six-charges-is-the-last");
    }

    private static void UpgradeIsSavedAndReadBack(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        p.Crafting.AddMaterial(MaterialKind.Bernstein, 3);
        p.Crafting.AddMaterial(MaterialKind.Hartfell, 12);
        p.Crafting.WeaveHartfellLinen();
        check(p.Crafting.TryUpgradeFlask() && p.Crafting.MaterialCount(MaterialKind.Hartfellleinen) == 1, "flask-upgrade-one-saved-setup");
        string saved = p.SaveString();
        bool ok = CharacterProgression.TryLoad(saved, out var back);
        check(ok, "flask-upgrade-save-loads");
        if (!ok) return;
        check(back.SaveString() == saved, "flask-upgrade-save-round-trip-bytes");
        check(back.FlaskLevel == 1 && back.Crafting.FlaskCapacity == 2, "flask-upgrade-level-after-load");
        check(back.Crafting.MaterialCount(MaterialKind.Hartfellleinen) == 1, "flask-upgrade-linen-after-load");
        check(back.Crafting.Level(CraftSkill.Herbalism) == 1, "flask-upgrade-herbalism-xp-after-load");
    }

    private static void CraftingTokenVersionThree(Action<bool, string> check)
    {
        // A pack with only pre-flask values keeps the version-2 token; one flask material writes version 3.
        var p = new CharacterProgression();
        p.Crafting.AddMaterial(MaterialKind.Honig, 2);
        p.SaveString();
        check(p.TryGetSection("crafting", out string v2) && v2.StartsWith("2,", StringComparison.Ordinal), "flask-token-v2-without-flask-materials");
        p.Crafting.AddMaterial(MaterialKind.Bernstein, 1);
        p.SaveString();
        check(p.TryGetSection("crafting", out string v3) && v3.StartsWith("3,", StringComparison.Ordinal) && v3.EndsWith(",0,0", StringComparison.Ordinal),
            "flask-token-v3-with-bernstein");
        string saved = p.SaveString();
        check(CharacterProgression.TryLoad(saved, out var back) && back.Crafting.MaterialCount(MaterialKind.Bernstein) == 1 &&
            back.Crafting.MaterialCount(MaterialKind.Honig) == 2 && back.SaveString() == saved, "flask-token-v3-round-trip");
        string[] f = v3.Split(',');
        string forged = string.Join(",", f, 0, f.Length - 1); // one field short
        check(!CraftingState.TryRead(forged, out _) && !CraftingState.TryRead("4" + v3.Substring(1), out _), "flask-token-v3-refuses-forged");
    }

    private static void GatherPlanUsesTheGround(Action<bool, string> check)
    {
        // Flat open ground: every candidate is walkable; height rises with x + z, so "highest" is known.
        var plan = ResourceLandExpedition.PlanGatherSpots((x, z) => true, (x, z) => x + z, 100000, 100000);
        check(plan.Length == 9, "flask-gather-plan-nine-spots");
        bool spaced = true, kinds = true, woodLow = true, hartHigh = true;
        for (int i = 0; i < plan.Length; i++)
        {
            long dx = plan[i].X - 100000, dz = plan[i].Z - 100000;
            long distance = (long)Math.Sqrt(dx * dx + dz * dz);
            spaced &= distance >= 24000 && distance <= 84000;
            if (plan[i].Kind == WildwoodGatherKind.Wood) woodLow &= i < 3;
            if (plan[i].Kind == WildwoodGatherKind.Hartfell) hartHigh &= i >= 6;
            for (int j = i + 1; j < plan.Length; j++)
            {
                long ex = plan[i].X - plan[j].X, ez = plan[i].Z - plan[j].Z;
                spaced &= ex * ex + ez * ez >= ResourceLandExpedition.GatherMinDistanceMm * ResourceLandExpedition.GatherMinDistanceMm;
            }
        }
        int wood = 0, ore = 0, hart = 0;
        long hartTop = long.MinValue;
        foreach (var s in plan) { if (s.Kind == WildwoodGatherKind.Wood) wood++; else if (s.Kind == WildwoodGatherKind.Ore) ore++; else hart++; }
        foreach (var s in plan) if (s.Kind == WildwoodGatherKind.Hartfell) hartTop = Math.Max(hartTop, s.X + s.Z);
        kinds = wood == 3 && ore == 3 && hart == 3;
        check(spaced && kinds, "flask-gather-plan-three-per-kind-and-spaced");
        // Review #863: the highest walkable candidate of this terrain is (7071, 7071) × 84 m, x + z = 318792.
        check(hartTop == 318792L, "flask-gather-plan-hartfell-from-the-highest-candidates");
        check(woodLow && hartHigh, "flask-gather-plan-trees-lowest-hartfell-highest");
        // Only a ring of open ground: the plan uses what the ground allows and never plans more than nine.
        var ring = ResourceLandExpedition.PlanGatherSpots((x, z) =>
        {
            long dx = x - 100000, dz = z - 100000;
            return dx * dx + dz * dz > 30000L * 30000L && dx * dx + dz * dz < 40000L * 40000L;
        }, (x, z) => x + z, 100000, 100000);
        bool inside = true;
        foreach (var s in ring)
        {
            long dx = s.X - 100000, dz = s.Z - 100000;
            inside &= dx * dx + dz * dz > 30000L * 30000L && dx * dx + dz * dz < 40000L * 40000L;
        }
        check(ring.Length <= 9 && ring.Length >= 3 && inside, "flask-gather-plan-only-walkable-ground");
        check(ResourceLandExpedition.GatherSkill(WildwoodGatherKind.Wood) == CraftSkill.Woodcutting &&
            ResourceLandExpedition.GatherSkill(WildwoodGatherKind.Ore) == CraftSkill.Mining &&
            ResourceLandExpedition.GatherSkill(WildwoodGatherKind.Hartfell) == CraftSkill.Herbalism &&
            ResourceLandExpedition.GatherActionsPerSpot == 3, "flask-gather-skills-and-actions-per-spot");
    }

    private static void GatherStatePersistsAndMigrates(Action<bool, string> check)
    {
        var progress = new CharacterProgression();
        const ulong seed = 0x0123456789ABCDEFUL;
        int[] uses = { 1, 2, 3, 0, 1, 0, 2, 0, 3 };
        progress.WriteGatherState(seed, 17, uses);
        string saved = progress.SaveString();
        bool loaded = CharacterProgression.TryLoad(saved, out var back);
        check(loaded, "flask-gather-state-loads");
        if (!loaded) return;
        check(back.SaveString() == saved && back.TryGetGatherState(out ulong restoredSeed, out ulong actions,
            out int[] restoredUses, out bool legacy) && restoredSeed == seed && actions == 17 && !legacy &&
            string.Join(",", restoredUses) == string.Join(",", uses), "flask-gather-state-seed-actions-uses-round-trip");
        check(ResourceLandExpedition.GatherSeed(seed, 17, 2, 3) == ResourceLandExpedition.GatherSeed(seed, 17, 2, 3) &&
            ResourceLandExpedition.GatherSeed(seed, 17, 2, 3) != ResourceLandExpedition.GatherSeed(seed, 18, 2, 3),
            "flask-gather-roll-includes-restored-action-sequence");

        var old = new CharacterProgression();
        old.SetSection("wildwood-gathering.v1", "1,9"); // legacy bitmask: spot 0 used once, spot 1 twice
        string oldSave = old.SaveString();
        bool oldLoaded = CharacterProgression.TryLoad(oldSave, out var oldBack);
        check(oldLoaded && oldBack.SaveString() == oldSave && oldBack.TryGetGatherState(out ulong oldSeed,
            out ulong oldActions, out int[] oldUses, out bool oldFormat) && oldSeed == 0 && oldActions == 0 &&
            oldFormat && oldUses[0] == 1 && oldUses[1] == 2, "flask-gather-legacy-mask-loads-byte-identically");
    }

    private static void GatherStateResetsAtRest(Action<bool, string> check)
    {
        var progress = new CharacterProgression();
        progress.WriteGatherState(0xAABBCCDDUL, 8, new[] { 1, 2, 3, 0, 0, 0, 0, 0, 0 });
        progress.ResetWildwoodGatherUsesAtRest();
        check(progress.TryGetGatherState(out ulong seed, out ulong actions, out int[] uses, out bool legacy) &&
            seed == 0xAABBCCDDUL && actions == 8 && !legacy && uses.Length == 9 && Array.TrueForAll(uses, n => n == 0),
            "flask-gather-rest-clears-saved-uses-keeps-roll-sequence");
    }

    private static void InvalidGatherStateRefusesLoad(Action<bool, string> check)
    {
        var progress = new CharacterProgression();
        progress.SetSection("wildwood-gathering.v1", "2,0000000000000001,0,262144");
        check(!CharacterProgression.TryLoad(progress.SaveString(), out _), "flask-gather-malformed-or-out-of-range-section-refused");
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (ArgumentOutOfRangeException) { return true; }
    }
}
