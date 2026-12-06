using System;
using System.Linq;
using AreArpg.Core;

internal static class JewelryTests
{
    public static void Run(Action<bool, string> require)
    {
        // A real cleared crypt creates its next world from a freshly loaded progression.
        var start = new ArenaSimulation(0xA11CEUL);
        start.Progression.EnableJewelryDrops();
        foreach (var monster in start.Monsters) { monster.Xmm = 1000; monster.Zmm = 0; monster.Health = 1; }
        require(start.ActivateSkill(3).Kills == 3, "jewelry-travel-real-kills");
        while (start.GroundLoot.Count > 0) require(start.TryCollectLoot(), "jewelry-travel-pickup");
        var next = start.TryAdvanceCrypt();
        require(next != null, "jewelry-travel-world-created");
        bool won = false;
        for (int i = 0; i < 200 && !won; i++)
        {
            next.Progression.RecordKill();
            if (JewelryItem.Roll(73, next.Progression.LootOrdinal) != null)
                won = next.Progression.AwardJewelry(73);
        }
        require(won, "jewelry-remains-enabled-after-crypt-travel");

        var a = new CharacterProgression();
        var b = new CharacterProgression();
        b.EnableJewelryDrops();
        for (int i = 0; i < 200; i++)
        {
            a.RecordKill();
            b.RecordKill();
            bool expected = JewelryItem.Roll(73, b.LootOrdinal) != null;
            require(!a.AwardJewelry(73), "jewelry-opt-in-only");
            require(b.AwardJewelry(73) == expected && !b.AwardJewelry(73), "jewelry-replay-and-no-duplicate");
        }
        var ring = b.Jewelry.First(i => i.IsRing);
        var necklace = b.Jewelry.First(i => !i.IsRing);
        require(b.ToggleJewelry(ring.Ordinal) && b.ToggleJewelry(necklace.Ordinal), "jewelry-two-independent-slots");
        require(b.GearBonus(ring.Affix) == ring.BonusBp + (ring.Affix == necklace.Affix ? necklace.BonusBp : 0), "jewelry-contributes-equipped-affixes");
        var token = b.SaveString();
        require(CharacterProgression.TryLoad(token, out var restored) && restored.SaveString() == token &&
            restored.EquippedRing?.ModelKey == ring.ModelKey && restored.EquippedRing.BonusBp == ring.BonusBp &&
            restored.EquippedNecklace?.Ordinal == necklace.Ordinal, "jewelry-checkpoint-preserves-model-stats-and-equipment");
        require(a.Jewelry.Count == 0 && !a.HasSections, "jewelry-does-not-migrate-old-saves");

        WorldIdentity(require);
        HastenedFightCheckpoint(require);
    }

    private static void WorldIdentity(Action<bool, string> require)
    {
        var plain = new CharacterProgression();
        var legacyWorld = new ArenaSimulation(77, plain);
        // Recorded from the unchanged, jewelry-disabled simulation: this migration must preserve its golden hash.
        require(legacyWorld.ComputeWorldHash() == 0xA7E6580FBE8243EFUL, "jewelry-disabled-empty-legacy-world-hash-unchanged");
        string legacySave = plain.SaveString();
        ulong disabled = legacyWorld.ComputeWorldHash();
        plain.EnableJewelryDrops();
        ulong enabled = legacyWorld.ComputeWorldHash();
        require(disabled != enabled, "jewelry-world-hash-binds-enabled-drop-capability");
        plain.EnableJewelryDrops();
        require(legacyWorld.ComputeWorldHash() == enabled && plain.SaveString() == legacySave && !plain.HasSections,
            "jewelry-capability-is-idempotent-and-does-not-migrate-legacy-save");

        var p = new CharacterProgression();
        p.EnableJewelryDrops();
        JewelryItem ring = null;
        for (int i = 0; i < 200; i++)
        {
            p.RecordKill();
            ring = JewelryItem.Roll(73, p.LootOrdinal);
            if (ring != null && ring.IsRing && ring.Affix == WeaponAffix.Power) break;
        }
        require(ring != null && ring.IsRing && ring.Affix == WeaponAffix.Power, "jewelry-hash-fixture-has-power-ring");
        var world = new ArenaSimulation(77, p);
        string noJewelrySave = p.SaveString();
        ulong beforeAward = world.ComputeWorldHash();
        require(p.AwardJewelry(73), "jewelry-hash-fixture-awards-ring-on-current-ordinal");
        ulong inBag = world.ComputeWorldHash();
        require(inBag != beforeAward, "jewelry-world-hash-binds-inventory-without-changing-kill-ordinal");
        int power = new CombatStats(p, 0).AdditiveDamageBp;
        require(p.ToggleJewelry(ring.Ordinal) && new CombatStats(p, 0).AdditiveDamageBp == power + ring.BonusBp,
            "jewelry-ring-changes-real-combat-power");
        require(world.ComputeWorldHash() != inBag, "jewelry-world-hash-binds-equipped-ring");
        require(p.ToggleJewelry(ring.Ordinal) && world.ComputeWorldHash() == inBag,
            "jewelry-unequip-restores-identical-world-hash");

        require(CharacterProgression.TryLoad(noJewelrySave, out var other), "jewelry-hash-fixture-base-restores");
        other.EnableJewelryDrops();
        ulong otherSeed = 1;
        while (JewelryItem.Roll(otherSeed, other.LootOrdinal) == null) otherSeed++;
        require(otherSeed != 73 && other.AwardJewelry(otherSeed), "jewelry-hash-fixture-alternate-source");
        require(new ArenaSimulation(77, other).ComputeWorldHash() != inBag,
            "jewelry-world-hash-binds-item-source-at-same-ordinal");

        JewelryItem necklace = null;
        for (int i = 0; i < 200; i++)
        {
            p.RecordKill();
            necklace = JewelryItem.Roll(73, p.LootOrdinal);
            if (necklace != null && !necklace.IsRing) break;
        }
        require(necklace != null && !necklace.IsRing && p.AwardJewelry(73), "jewelry-hash-fixture-has-necklace");
        ulong noNecklace = world.ComputeWorldHash();
        require(p.ToggleJewelry(necklace.Ordinal) && world.ComputeWorldHash() != noNecklace,
            "jewelry-world-hash-binds-equipped-necklace");
        string checkpoint = p.SaveString();
        ulong equipped = world.ComputeWorldHash();
        require(world.ComputeWorldHash() == equipped && p.SaveString() == checkpoint,
            "jewelry-hash-read-does-not-mutate-checkpoint");
        require(CharacterProgression.TryLoad(checkpoint, out var restored), "jewelry-hash-checkpoint-restores");
        require(!restored.JewelryDropsEnabled, "jewelry-local-capability-is-not-claimed-by-checkpoint");
        restored.EnableJewelryDrops();
        require(new ArenaSimulation(77, restored).ComputeWorldHash() == equipped,
            "jewelry-world-hash-restores-with-the-same-explicit-capability");
    }

    private static void HastenedFightCheckpoint(Action<bool, string> require)
    {
        // A public, layout-free persistence fixture using the real loot generator and existing route contract.
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage() && p.UseCombatV2(), "jewelry-haste-fixture-enters-village-combat-v2");
        p.Equipment.Enable(p);
        p.EnableJewelryDrops();
        var receipt = LootCatalog.Version1.Generate(0x219B0UL, 1, 1, 1, 0, 1);
        p.RecordKill();
        require(p.CollectItem(receipt) && p.Equipment.Equip(p, receipt.KillOrdinal) &&
            p.Equipment.Bonus(WeaponAffix.Haste) == 1500, "jewelry-haste-fixture-equips-real-1500bp-axe");
        int withoutRing = ResourceLandExpedition.HeroStrike(p).Total;
        while (p.LootOrdinal < 6) p.RecordKill();
        require(p.AwardJewelry(73) && p.ToggleJewelry(6) && p.EquippedRing.Affix == WeaponAffix.Haste &&
            p.EquippedRing.BonusBp == 185, "jewelry-haste-fixture-equips-real-185bp-ring");
        int withRing = ResourceLandExpedition.HeroStrike(p).Total;
        require(withoutRing == 12 && withRing == 11, "jewelry-haste-ring-reduces-actual-action-duration");

        var world = new ArenaSimulation(0x2687, p);
        var guard = ResourceLandExpedition.Watch[0];
        p.ResourceLandRoute = new ResourceLandRouteState(false, guard.HomeX + 1000, guard.HomeZ, 0x2687, 69, 20000, 0);
        var fight = new WildwoodFightState(CombatRules.MaximumHealth(p), 0x57494C44UL)
        {
            Active = 0, X = guard.HomeX, Z = guard.HomeZ, Action = 1, ActionAge = withRing - 1
        };
        p.WildwoodFight = fight;
        string valid = p.SaveString();
        require(CharacterProgression.TryLoad(valid, out var resumed) && resumed.SaveString() == valid &&
            resumed.WildwoodFight.ActionAge == withRing - 1 && ResourceLandExpedition.HeroStrike(resumed).Total == withRing,
            "jewelry-hastened-in-progress-action-roundtrips");
        // This action has already ended under the equipped ring's rules; the nested reader and full loader must agree.
        fight.ActionAge = withRing;
        require(!WildwoodFightState.TryRead(fight.Token(), p.ResourceLandRoute.Value, p, out _),
            "jewelry-fight-reader-rejects-completed-hastened-action");
        require(!CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-checkpoint-load-restores-affixes-before-dependent-action-validation");

        // The public equipment API must not create that invalid checkpoint at the last recovery tick.
        require(p.ToggleJewelry(6), "jewelry-late-swap-fixture-removes-haste-ring");
        fight.ActionAge = withoutRing - 1;
        string beforeSwap = p.SaveString();
        ulong beforeSwapHash = world.ComputeWorldHash();
        require(CharacterProgression.TryLoad(beforeSwap, out _), "jewelry-late-recovery-without-ring-is-valid");
        require(!p.ToggleJewelry(6) && p.EquippedRing == null && p.SaveString() == beforeSwap &&
            world.ComputeWorldHash() == beforeSwapHash,
            "jewelry-swap-cannot-end-a-live-action-and-invalidate-its-checkpoint");
        fight.Action = fight.ActionAge = 0;
        require(p.ToggleJewelry(6) && p.EquippedRing?.Ordinal == 6 && CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-refused-swap-can-retry-after-the-action-finishes");
    }
}
