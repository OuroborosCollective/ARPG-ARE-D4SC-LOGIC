using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// #277 step 1, the soulslike healing flask (owner decisions 2026-12-08). Every heal potion lives in the flask: its charges are
/// the pack's heal-potion counts, there is no second store. The flask holds 1 / 2 / 4 / 6 charges at level 0 to 3 and a new
/// hero sets out with one. A rest point (the restart at the checkpoint) fills the empty slots with Medium charges for free; on
/// the road a brewed heal potion or Serach's oil fills an empty slot, never beyond the capacity, and charges keep their tier.
/// The level has its own section, written only from level 1. A save from before the flask loads byte-identically and gives up
/// its excess at the first simulation step: the best charges stay, every other potion returns exactly its recipe's herbs.
/// </summary>
internal static class HealingFlaskTests
{
    private const PotionType Heal = PotionType.Heal;
    private const SerachWare Oil = SerachWare.LanternOil;

    public static void Run(Action<bool, string> check)
    {
        CapacitiesAndContract(check);
        NewGameSetsOutWithOneCharge(check);
        HealPotionsNeedAnEmptySlot(check);
        BrewingStopsAtAFullFlask(check);
        RestFillsEmptySlotsWithMedium(check);
        RestPointIsTheRestartAtTheCheckpoint(check);
        DrinkingIsUnchanged(check);
        SerachOilNeedsAnEmptySlot(check);
        ShrineHealsTheBodyNotTheFlask(check);
        LegacyExcessReturnsItsHerbs(check);
        SectionIsWrittenOnlyFromLevelOne(check);
        ForgedSectionsAreRefused(check);
        WorldHashMixesTheSectionOnlyWhenPresent(check);
        ExistingSavesStayByteIdentical(check);
    }

    private static void CapacitiesAndContract(Action<bool, string> check)
    {
        int[] capacity = { 1, 2, 4, 6 };
        for (int level = 0; level < capacity.Length; level++)
            check(HealingFlask.Capacity(level) == capacity[level], "flask-capacity-level-" + level + "-holds-" + capacity[level]);
        check(HealingFlask.MaxLevel == 3 && Throws(() => HealingFlask.Capacity(-1)) && Throws(() => HealingFlask.Capacity(4)),
            "flask-levels-are-zero-to-three");
        check(HealingFlask.Contract == "AshenCrypt.Crafting.HealingFlask.v1" && HealingFlask.Section == "flask", "flask-contract-and-section");
        // Rest charges are Medium (owner, Wolfram): 400 health, a third of a new hero's 1200 for the start flask.
        int newHero = CombatRules.MaximumHealth(CharacterProgression.CreateEntryProfile());
        check(HealingFlask.RestTier == PotionTier.Medium && CraftingRules.HealAmount(HealingFlask.RestTier) == 400 && newHero == 1200 &&
            3 * HealingFlask.Capacity(0) * CraftingRules.HealAmount(HealingFlask.RestTier) == newHero, "flask-rest-charges-are-medium");
        // One heal recipe for every tier (the tier is a rolled affix): two Aschenflieder and one Glutklee.
        CraftingRules.PotionRecipe(Heal, out var first, out int firstCount, out var second, out int secondCount);
        check(first == MaterialKind.Ashenflieder && firstCount == 2 && second == MaterialKind.Glutklee && secondCount == 1,
            "flask-heal-recipe-two-aschenflieder-one-glutklee");
        check(HealingFlask.FullLabel == "Flasche voll" && HealingFlask.ChargesLabel(0, 1) == "Flasche 0/1" &&
            HealingFlask.ChargesLabel(4, 6) == "Flasche 4/6", "flask-neutral-labels");
    }

    /// <summary>The owner's start: one charge, the flask full. The bare entry profile stays the fixture it always was.</summary>
    private static void NewGameSetsOutWithOneCharge(Action<bool, string> check)
    {
        var hero = CharacterProgression.NewEntryGame();
        var c = hero.Crafting;
        check(hero.EntryAct == 1 && hero.FlaskLevel == 0 && c.FlaskCapacity == 1 && c.FlaskCharges == 1 &&
            c.PotionCount(Heal, HealingFlask.RestTier) == 1 && c.FlaskFull && !hero.TryGetSection(HealingFlask.Section, out _),
            "flask-new-game-sets-out-with-one-medium-charge");
        string saved = hero.SaveString();
        check(CharacterProgression.TryLoad(saved, out var back) && back.SaveString() == saved && back.Crafting.FlaskCharges == 1 &&
            back.Crafting.PotionCount(Heal, HealingFlask.RestTier) == 1 && back.EntryAct == 1, "flask-new-game-charge-is-saved");
        var bare = CharacterProgression.CreateEntryProfile();
        check(bare.Crafting.FlaskCharges == 0 && !bare.HasSections && !bare.SaveString().StartsWith("AC22|", StringComparison.Ordinal),
            "flask-entry-profile-fixture-unchanged");
    }

    private static void HealPotionsNeedAnEmptySlot(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        var c = p.Crafting;
        check(c.FlaskLevel == 0 && c.FlaskCapacity == 1 && c.FlaskCharges == 0 && !c.FlaskFull && c.HasRoomFor(Heal), "flask-start-flask-empty");
        check(c.AddPotion(Heal, PotionTier.Small) && c.FlaskCharges == 1 && c.FlaskFull, "flask-heal-potion-fills-the-empty-slot");
        string full = p.SaveString();
        check(!c.HasRoomFor(Heal) && !c.AddPotion(Heal, PotionTier.Large) && !c.AddPotion(Heal, PotionTier.Medium) &&
            !c.AddPotion(Heal, PotionTier.Small) && c.FlaskCharges == 1 && c.PotionCount(Heal, PotionTier.Small) == 1 && p.SaveString() == full,
            "flask-full-refuses-every-tier");
        bool unlimited = true;
        for (int i = 0; i < 9; i++)
            foreach (var type in new[] { PotionType.Ward, PotionType.Might, PotionType.Regen })
                unlimited &= c.HasRoomFor(type) && c.AddPotion(type, (PotionTier)(i % 3));
        check(unlimited && c.PotionCount(PotionType.Ward) == 9 && c.PotionCount(PotionType.Might) == 9 && c.PotionCount(PotionType.Regen) == 9 &&
            c.FlaskCharges == 1, "flask-ward-might-regen-stay-unlimited");
        for (int level = 1; level <= HealingFlask.MaxLevel; level++)
        {
            p.SetFlaskLevel(level);
            int added = 0;
            while (added < 10 && c.AddPotion(Heal, (PotionTier)(added % 3))) added++;
            check(p.FlaskLevel == level && c.FlaskCapacity == HealingFlask.Capacity(level) && c.FlaskCharges == HealingFlask.Capacity(level) &&
                added == HealingFlask.Capacity(level) - HealingFlask.Capacity(level - 1) && c.FlaskFull && !c.AddPotion(Heal, PotionTier.Large),
                "flask-level-" + level + "-holds-" + HealingFlask.Capacity(level) + "-charges-of-all-tiers");
        }
        check(Throws(() => p.SetFlaskLevel(-1)) && Throws(() => p.SetFlaskLevel(4)) && p.FlaskLevel == 3, "flask-level-setter-refuses-out-of-range");
    }

    /// <summary>A full flask refuses the brew before a single herb is taken; the other potions brew as before.</summary>
    private static void BrewingStopsAtAFullFlask(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        var c = p.Crafting;
        c.AddMaterial(MaterialKind.Ashenflieder, 4); c.AddMaterial(MaterialKind.Glutklee, 2);
        long xp = c.Experience(CraftSkill.Alchemy);
        check(c.BrewPotion(Heal, 11UL) && c.FlaskCharges == 1 && c.MaterialCount(MaterialKind.Ashenflieder) == 2 &&
            c.MaterialCount(MaterialKind.Glutklee) == 1 && c.Experience(CraftSkill.Alchemy) > xp, "flask-brew-fills-the-empty-slot");
        xp = c.Experience(CraftSkill.Alchemy);
        string full = p.SaveString();
        check(!c.BrewPotion(Heal, 12UL) && c.FlaskCharges == 1 && c.MaterialCount(MaterialKind.Ashenflieder) == 2 &&
            c.MaterialCount(MaterialKind.Glutklee) == 1 && c.Experience(CraftSkill.Alchemy) == xp && p.SaveString() == full,
            "flask-full-refuses-the-brew-and-keeps-every-herb");
        c.AddMaterial(MaterialKind.Grauwurz, 1); c.AddMaterial(MaterialKind.Dornbeere, 1);
        check(c.BrewPotion(PotionType.Ward, 13UL) && c.PotionCount(PotionType.Ward) == 1 && c.FlaskCharges == 1,
            "flask-full-still-brews-other-potions");
        check(c.DrinkPotion(Heal) && c.FlaskCharges == 0 && c.BrewPotion(Heal, 14UL) && c.FlaskCharges == 1 &&
            c.MaterialCount(MaterialKind.Ashenflieder) == 0 && c.MaterialCount(MaterialKind.Glutklee) == 0, "flask-drunk-slot-takes-a-brew-again");
    }

    private static void RestFillsEmptySlotsWithMedium(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        var c = p.Crafting;
        check(c.RefillFlaskAtRest() == 1 && c.PotionCount(Heal, PotionTier.Medium) == 1 && c.FlaskFull, "flask-rest-fills-the-start-flask-with-medium");
        check(c.RefillFlaskAtRest() == 0 && c.FlaskCharges == 1, "flask-rest-on-a-full-flask-adds-nothing");
        p.SetFlaskLevel(2);
        check(c.AddPotion(Heal, PotionTier.Large) && c.AddPotion(Heal, PotionTier.Small) && c.RefillFlaskAtRest() == 1 &&
            c.PotionCount(Heal, PotionTier.Large) == 1 && c.PotionCount(Heal, PotionTier.Small) == 1 &&
            c.PotionCount(Heal, PotionTier.Medium) == 2 && c.FlaskCharges == 4, "flask-rest-keeps-brewed-tiers-and-fills-only-empty-slots");
        string saved = p.SaveString();
        check(CharacterProgression.TryLoad(saved, out var back) && back.SaveString() == saved && back.Crafting.Token() == c.Token() &&
            back.FlaskLevel == 2, "flask-rest-refill-is-saved");
        var large = new CharacterProgression();
        large.Crafting.AddPotion(Heal, PotionTier.Large);
        check(large.Crafting.RefillFlaskAtRest() == 0 && large.Crafting.PotionCount(Heal, PotionTier.Large) == 1 &&
            large.Crafting.PotionCount(Heal, PotionTier.Medium) == 0, "flask-rest-never-downgrades-a-brewed-large");
    }

    /// <summary>The game's rest point: the restart at the checkpoint after a defeat, which already restores full health.</summary>
    private static void RestPointIsTheRestartAtTheCheckpoint(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = new ArenaSimulation(31, p, BigInteger.One, LootCatalog.Version1);
        w.ApplyEnvironmentalDamage(500);
        check(w.DrinkPotion(Heal) && p.Crafting.FlaskCharges == 0, "flask-rest-hero-drinks-his-charge");
        w.ApplyEnvironmentalDamage(5000);
        check(w.GameOver && p.Crafting.FlaskCharges == 0, "flask-rest-a-defeat-alone-refills-nothing");
        check(w.RestAtCheckpoint() == 1 && p.Crafting.PotionCount(Heal, HealingFlask.RestTier) == 1 && p.Crafting.FlaskFull,
            "flask-rest-restart-at-the-crypt-checkpoint-refills");
        string checkpoint = p.SaveString();
        var next = new ArenaSimulation(31, p, BigInteger.One, LootCatalog.Version1);
        check(!next.GameOver && next.PlayerHealth == next.MaxPlayerHealth && CharacterProgression.TryLoad(checkpoint, out var back) &&
            back.SaveString() == checkpoint && back.Crafting.FlaskCharges == 1, "flask-rest-restart-stands-up-healed-with-the-refill-saved");
        check(next.RestAtCheckpoint() == 0 && p.Crafting.FlaskCharges == 1, "flask-rest-restart-with-a-full-flask-adds-nothing");

        var v = CharacterProgression.CreateEntryProfile(); v.EnterVillage(); v.Social.EnableForge();
        var village = new ArenaSimulation(32, v, BigInteger.One, LootCatalog.Version1);
        village.ApplyEnvironmentalDamage(9999);
        check(village.IsVillage && village.GameOver && village.RestAtCheckpoint() == 1 &&
            v.Crafting.PotionCount(Heal, HealingFlask.RestTier) == 1, "flask-rest-restart-in-the-village-refills");
        var standing = new ArenaSimulation(32, v, BigInteger.One, LootCatalog.Version1);
        check(!standing.GameOver && standing.PlayerHealth == standing.MaxPlayerHealth && v.Crafting.FlaskFull,
            "flask-rest-village-restart-stands-up-at-full-health");
    }

    private static void DrinkingIsUnchanged(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        p.SetFlaskLevel(3);
        var c = p.Crafting;
        foreach (var tier in new[] { PotionTier.Small, PotionTier.Large, PotionTier.Medium, PotionTier.Small }) c.AddPotion(Heal, tier);
        var healed = new List<int>();
        while (c.DrinkPotion(Heal)) healed.Add(c.LastHealAmount);
        check(healed.SequenceEqual(new[] { 700, 400, 200, 200 }) && c.FlaskCharges == 0, "flask-drinks-the-highest-tier-first-one-charge-each");

        var hero = CharacterProgression.NewEntryGame();
        hero.UseCombatV2();
        var w = new ArenaSimulation(33, hero, BigInteger.One, LootCatalog.Version1);
        w.Monsters.Clear();
        w.ApplyEnvironmentalDamage(600);
        int hurt = w.PlayerHealth;
        check(w.DrinkPotion(Heal) && hero.Crafting.FlaskCharges == 1, "flask-v2-lifting-keeps-the-charge");
        for (int tick = 0; tick < CombatV2Rules.Drink.Startup; tick++) w.Step();
        check(hero.Crafting.FlaskCharges == 1 && w.PlayerHealth == hurt, "flask-v2-nothing-before-the-effect-tick");
        w.Step();
        check(hero.Crafting.FlaskCharges == 0 && w.PlayerHealth == Math.Min(w.MaxPlayerHealth, hurt + 400) && hero.Crafting.LastHealAmount == 400,
            "flask-v2-charge-used-up-on-the-effect-tick");
    }

    /// <summary>Serach's oil is a heal potion: while the flask is full it is not sold and no Wärme is paid.</summary>
    private static void SerachOilNeedsAnEmptySlot(Action<bool, string> check)
    {
        var w = TwoWarmthAtSerach(check);
        var p = w.Progression;
        var c = p.Crafting;
        check(c.FlaskCharges == 0 && w.SerachWareOffer(Oil) == SerachOffer.Buyable, "flask-serach-oil-offered-while-a-slot-is-empty");
        check(c.AddPotion(Heal, PotionTier.Large), "flask-serach-a-brewed-large-fills-the-flask");
        string full = p.SaveString();
        ulong hash = w.ComputeWorldHash();
        check(w.SerachWareOffer(Oil) == SerachOffer.FlaskFull && !w.TryBuyFromSerach(Oil) && p.SerachWarmthLeft == 2 &&
            p.SerachWarmthSpent == 0 && p.SerachWareCount(Oil) == 0 && !p.TryGetSection(SerachTrade.Section, out _) &&
            c.FlaskCharges == 1 && c.PotionCount(Heal, PotionTier.Large) == 1 && p.SaveString() == full && w.ComputeWorldHash() == hash,
            "flask-serach-full-flask-takes-no-oil-and-no-warmth");
        check(w.SerachWareOffer(SerachWare.BrassPendant) == SerachOffer.TooExpensive && w.SerachWareOffer(SerachWare.LanternCore) == SerachOffer.TooExpensive,
            "flask-serach-the-flask-concerns-only-the-oil");
        check(c.DrinkPotion(Heal) && w.SerachWareOffer(Oil) == SerachOffer.Buyable && w.TryBuyFromSerach(Oil) &&
            c.PotionCount(Heal, SerachTrade.OilTier) == 1 && c.FlaskFull && p.SerachWarmthLeft == 0 && p.SerachWareCount(Oil) == 1,
            "flask-serach-oil-fills-the-emptied-slot");
        check(w.SerachWareOffer(Oil) == SerachOffer.TooExpensive && !w.TryBuyFromSerach(Oil), "flask-serach-without-warmth-the-price-answers-first");
    }

    /// <summary>The crypt shrine restores health like a small draught and never touches the flask, full or not.</summary>
    private static void ShrineHealsTheBodyNotTheFlask(Action<bool, string> check)
    {
        var w = CryptDungeonTests.Enter();
        var floor = w.Progression.Dungeon.Current;
        var map = floor.Layout;
        var c = w.Progression.Crafting;
        w.Monsters.Clear();
        check(map.HasShrine && c.AddPotion(Heal, PotionTier.Small) && c.FlaskFull, "flask-shrine-floor-with-a-full-flask");
        Teleport(w, map.ShrineXmm, map.ShrineZmm);
        Hurt(w, 300);
        int before = w.PlayerHealth;
        string token = c.Token();
        w.Step();
        check(floor.ShrineUsed && w.PlayerHealth == Math.Min(w.MaxPlayerHealth, before + CryptDungeonLayout.ShrineHeal) &&
            c.Token() == token && c.FlaskCharges == 1, "flask-shrine-heals-the-body-and-leaves-the-flask");
    }

    /// <summary>
    /// A save from before #277 holds five heal potions and no flask section. Restore keeps it as written (byte round trip); the
    /// first simulation step keeps the best charge and returns every other potion as the heal recipe's two Aschenflieder and one
    /// Glutklee, once, the same way for every load.
    /// </summary>
    private static void LegacyExcessReturnsItsHerbs(Action<bool, string> check)
    {
        string legacy = LegacyPack(new[] { PotionTier.Small, PotionTier.Large, PotionTier.Small, PotionTier.Medium, PotionTier.Large }, out long alchemy);
        check(legacy.StartsWith("AC22|", StringComparison.Ordinal) && Sections(legacy).ContainsKey("crafting") &&
            !Sections(legacy).ContainsKey(HealingFlask.Section), "flask-legacy-pack-has-no-flask-section");
        check(CharacterProgression.TryLoad(legacy, out var a) && a.SaveString() == legacy && a.Crafting.FlaskCharges == 5 &&
            a.FlaskLevel == 0 && a.Crafting.FlaskExcessPending, "flask-legacy-save-loads-unchanged");
        var world = new ArenaSimulation(41, a, BigInteger.One, LootCatalog.Version1);
        check(a.Crafting.FlaskCharges == 5 && a.SaveString() == legacy, "flask-legacy-nothing-converted-before-the-first-step");
        world.Step();
        var c = a.Crafting;
        check(world.FlaskExcessConverted == 4 && c.FlaskCharges == 1 && c.PotionCount(Heal, PotionTier.Large) == 1 &&
            c.MaterialCount(MaterialKind.Ashenflieder) == 3 + 4 * 2 && c.MaterialCount(MaterialKind.Glutklee) == 1 + 4 * 1 &&
            c.PotionCount(PotionType.Ward) == 1 && c.Experience(CraftSkill.Alchemy) == alchemy && !c.FlaskExcessPending,
            "flask-legacy-best-charge-stays-every-excess-potion-returns-its-herbs");
        ulong hash = world.ComputeWorldHash();
        string token = c.Token();
        world.Step();
        check(world.FlaskExcessConverted == 0 && c.Token() == token, "flask-legacy-converted-once-nothing-duplicated");
        string migrated = a.SaveString();
        check(migrated != legacy && CharacterProgression.TryLoad(migrated, out var b) && b.SaveString() == migrated &&
            !b.Crafting.FlaskExcessPending && b.Crafting.Token() == token && !b.TryGetSection(HealingFlask.Section, out _),
            "flask-legacy-migrated-save-reads-back");
        check(CharacterProgression.TryLoad(legacy, out var again) && again.SaveString() == legacy, "flask-legacy-save-loads-again-unchanged");
        var replay = new ArenaSimulation(41, again, BigInteger.One, LootCatalog.Version1);
        replay.Step();
        check(replay.FlaskExcessConverted == 4 && again.Crafting.Token() == token && replay.ComputeWorldHash() == hash, "flask-legacy-conversion-is-deterministic");

        string one = LegacyPack(new[] { PotionTier.Small }, out _);
        check(CharacterProgression.TryLoad(one, out var single) && single.SaveString() == one && !single.Crafting.FlaskExcessPending,
            "flask-legacy-single-potion-has-nothing-to-convert");
        var singleWorld = new ArenaSimulation(42, single, BigInteger.One, LootCatalog.Version1);
        string pack = single.Crafting.Token();
        singleWorld.Step();
        check(singleWorld.FlaskExcessConverted == 0 && single.Crafting.Token() == pack && single.Crafting.FlaskCharges == 1,
            "flask-legacy-single-potion-stays-as-it-was");
    }

    private static void SectionIsWrittenOnlyFromLevelOne(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        string none = p.SaveString();
        check(p.FlaskLevel == 0 && !p.HasSections && !none.StartsWith("AC22|", StringComparison.Ordinal), "flask-level-zero-writes-no-section");
        for (int level = 1; level <= HealingFlask.MaxLevel; level++)
        {
            p.SetFlaskLevel(level);
            string saved = p.SaveString();
            check(p.TryGetSection(HealingFlask.Section, out string token) && token == "1," + level && saved.StartsWith("AC22|", StringComparison.Ordinal) &&
                CharacterProgression.TryLoad(saved, out var back) && back.SaveString() == saved && back.FlaskLevel == level &&
                back.Crafting.FlaskCapacity == HealingFlask.Capacity(level), "flask-level-" + level + "-writes-its-section");
        }
        p.SetFlaskLevel(0);
        check(p.SaveString() == none && !p.TryGetSection(HealingFlask.Section, out _), "flask-level-zero-again-removes-the-section");
    }

    /// <summary>A present section holds exactly one canonical level 1..3 and at least as many slots as the pack's heal potions.</summary>
    private static void ForgedSectionsAreRefused(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        p.SetFlaskLevel(2);
        foreach (var tier in new[] { PotionTier.Small, PotionTier.Small, PotionTier.Medium }) p.Crafting.AddPotion(Heal, tier);
        string valid = p.SaveString();
        check(CharacterProgression.TryLoad(valid, out var loaded) && loaded.SaveString() == valid && loaded.FlaskLevel == 2, "flask-forged-baseline-loads");
        foreach (string token in new[] { "", "1", "1,0", "1,4", "0,1", "2,1", "1,01", "1,1,0", " 1,1", "1,1 ", "1,-1", "1,+2", "1,2,", "1;2", "1,٢" })
        {
            p.SetSection(HealingFlask.Section, token);
            check(!CharacterProgression.TryLoad(p.SaveString(), out _), "flask-forged-token-refused-" + Printable(token));
        }
        p.SetSection(HealingFlask.Section, "1,1");
        check(!CharacterProgression.TryLoad(p.SaveString(), out _), "flask-forged-level-below-the-charges-refused");
        p.SetSection(HealingFlask.Section, "1,3");
        check(CharacterProgression.TryLoad(p.SaveString(), out var bigger) && bigger.FlaskLevel == 3 && bigger.Crafting.FlaskCharges == 3,
            "flask-forged-larger-valid-flask-loads");
    }

    private static void WorldHashMixesTheSectionOnlyWhenPresent(Action<bool, string> check)
    {
        var p = new CharacterProgression();
        var w = new ArenaSimulation(51, p, BigInteger.One, LootCatalog.Version1);
        ulong none = w.ComputeWorldHash();
        p.SetFlaskLevel(1);
        ulong one = w.ComputeWorldHash();
        p.SetFlaskLevel(2);
        ulong two = w.ComputeWorldHash();
        p.SetFlaskLevel(0);
        check(one != none && two != none && two != one && w.ComputeWorldHash() == none, "flask-world-hash-mixes-the-section-only-when-present");
        // The f60219a captures keep the world hash recorded next to them.
        string[] lines = File.ReadAllLines(Fixture("serach-quest-v1-f60219a-saves.txt"));
        for (int i = 0; i < lines.Length; i++)
        {
            ulong recorded = ulong.Parse(lines[i].Substring(0, 16), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            check(CharacterProgression.TryLoad(lines[i].Substring(17), out var old) &&
                new ArenaSimulation(91, old, BigInteger.One, LootCatalog.Version1).ComputeWorldHash() == recorded,
                "flask-old-save-keeps-its-world-hash-" + i);
        }
    }

    /// <summary>Every captured save loads and saves byte-identically, without a flask section and with nothing to convert.</summary>
    private static void ExistingSavesStayByteIdentical(Action<bool, string> check)
    {
        int loaded = 0;
        bool unchanged = true;
        foreach (string file in new[] { "causal-legacy-saves.txt", "causal-migration-current.txt", "region-checkpoints-2f296b2.txt",
            "woodland-legacy-9ef9b1d-saves.txt", "economy-ac22-v1.txt", "serach-quest-v1-f60219a-saves.txt" })
        {
            foreach (string raw in File.ReadAllLines(Fixture(file)))
            {
                string line = raw.Trim();
                int tab = line.LastIndexOf('\t');
                if (tab >= 0) line = line.Substring(tab + 1);
                if (file.StartsWith("serach-quest", StringComparison.Ordinal) && line.Length > 17) line = line.Substring(17);
                if (line.Length == 0 || !CharacterProgression.TryLoad(line, out var p)) continue;
                loaded++;
                unchanged &= p.SaveString() == line && !p.TryGetSection(HealingFlask.Section, out _) && p.FlaskLevel == 0 &&
                    !p.Crafting.FlaskExcessPending && p.Crafting.FlaskCharges <= HealingFlask.Capacity(0);
            }
        }
        check(unchanged && loaded == 28 + 7, "flask-every-captured-save-stays-byte-identical");
    }

    /// <summary>Two names spoken and reported on foot from the f60219a acceptance: Serach trades, two Wärme left.</summary>
    private static ArenaSimulation TwoWarmthAtSerach(Action<bool, string> check)
    {
        string accepted = File.ReadAllLines(Fixture("serach-quest-v1-f60219a-saves.txt"))[5].Substring(17);
        var w = SerachEmberTests.World(accepted);
        var states = new List<SerachEmberState>();
        check(SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.NorthGrave)) && w.TryReadSerachNorthGrave() &&
            SerachEmberTests.Walk(w, SerachEmberTests.Spot(SerachSite.BellGuard)) && w.TryTakeSerachEmber(SerachSite.BellGuard, SerachEmberChoice.SpeakAndTake),
            "flask-serach-walk-north-grave-and-bell");
        states.Add(SerachEmberState.Spoken);
        check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot), "flask-serach-walk-back-to-serach");
        int heard = SerachEmberTests.Report(check, w, "flask-serach-report-bell", states, 0, false);
        check(SerachEmberTests.Walk(w, SerachEmberTests.ChapelDoorSpot) && w.TryOpenChildChapel() &&
            SerachEmberTests.Walk(w, SerachEmberTests.ChapelInsideSpot) && w.TryTakeSerachEmber(SerachSite.ChildChapel, SerachEmberChoice.SpeakAndTake),
            "flask-serach-walk-chapel");
        states.Add(SerachEmberState.Spoken);
        check(SerachEmberTests.Walk(w, SerachEmberTests.SerachSpot), "flask-serach-walk-back-again");
        SerachEmberTests.Report(check, w, "flask-serach-report-chapel", states, heard, false);
        check(w.CanTradeWithSerach && w.Progression.SerachWarmthLeft == 2, "flask-serach-two-warmth-earned-on-foot");
        return w;
    }

    /// <summary>
    /// A pack as the code before #277 wrote it: no flask section, the given heal potions, three Aschenflieder, one Glutklee, a
    /// Ward potion and some alchemy practice. Built through a larger flask that is then taken away again (test hook), so the
    /// crafting token is exactly the unchanged format.
    /// </summary>
    private static string LegacyPack(PotionTier[] heal, out long alchemy)
    {
        var p = new CharacterProgression();
        p.SetFlaskLevel(HealingFlask.MaxLevel);
        var c = p.Crafting;
        foreach (var tier in heal) if (!c.AddPotion(Heal, tier)) throw new Exception("legacy pack fixture refused");
        c.AddMaterial(MaterialKind.Ashenflieder, 3); c.AddMaterial(MaterialKind.Glutklee, 1);
        c.AddPotion(PotionType.Ward, PotionTier.Medium);
        c.RecordExperience(CraftSkill.Alchemy, 900);
        alchemy = c.Experience(CraftSkill.Alchemy);
        p.SetFlaskLevel(0);
        return p.SaveString();
    }

    private static Dictionary<string, string> Sections(string save)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] f = save.Split('|');
        int count = int.Parse(f[3], CultureInfo.InvariantCulture);
        for (int i = 0; i < count; i++)
        {
            string entry = f[4 + i];
            int eq = entry.IndexOf('=');
            result[entry.Substring(0, eq)] = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(entry.Substring(eq + 1)));
        }
        return result;
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    private static string Printable(string token) => token.Length == 0 ? "empty" :
        string.Concat(token.Select(ch => ch == ' ' ? "_" : ch < 128 ? ch.ToString() : "u" + ((int)ch).ToString("x4", CultureInfo.InvariantCulture)));

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (ArgumentOutOfRangeException) { return true; }
    }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }

    private static void Hurt(ArenaSimulation w, int amount) =>
        typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(w, Math.Max(1, w.PlayerHealth - amount));
}
