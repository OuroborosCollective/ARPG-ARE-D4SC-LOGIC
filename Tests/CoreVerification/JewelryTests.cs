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
        WeaponChangesKeepHastenedFightCheckpoint(require);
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

    private static ArenaSimulation WeaponSwapFixture(Action<bool, string> require)
    {
        // Public persistence fixture: verified generated receipts and the existing route contract, no private layout.
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage() && p.UseCombatV2(), "jewelry-weapon-swap-fixture-enters-village-combat-v2");
        p.Equipment.Enable(p); p.EnableJewelryDrops();
        var fast = LootCatalog.Version1.Generate(0x219B0UL, 1, 1, 1, 0, 1);
        var slow = LootCatalog.Version1.Generate(8, 1, 1, 1, 0, 2);
        p.RecordKill(); require(p.CollectItem(fast), "jewelry-weapon-swap-fixture-owns-fast-axe");
        p.RecordKill(); require(p.CollectItem(slow) && p.Equipment.Equip(p, 2) &&
            p.Equipment.Weapon.Definition.TwoHanded && p.Equipment.Bonus(WeaponAffix.Haste) == 0 &&
            p.Equipment.ForItem(fast).Bonus(WeaponAffix.Haste) == 1500, "jewelry-weapon-swap-fixture-owns-real-slow-and-fast-axes");
        while (p.LootOrdinal < 6) p.RecordKill();
        require(p.AwardJewelry(73) && p.ToggleJewelry(6) && p.EquippedRing.BonusBp == 185,
            "jewelry-weapon-swap-fixture-equips-real-haste-ring");
        var world = new ArenaSimulation(0x2687, p);
        var guard = ResourceLandExpedition.Watch[0];
        p.ResourceLandRoute = new ResourceLandRouteState(false, guard.HomeX + 1000, guard.HomeZ, 0x2687, 69, 20000, 0);
        p.WildwoodFight = new WildwoodFightState(CombatRules.MaximumHealth(p), 0x57494C44UL)
        { Active = 0, X = guard.HomeX, Z = guard.HomeZ, Action = 1, ActionAge = 11 };
        require(ResourceLandExpedition.HeroStrike(p).Total == 12 && CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-weapon-swap-fixture-last-recovery-tick-is-valid");
        return world;
    }

    private static void RequireAtomicWeaponChangeRejection(ArenaSimulation world, Func<bool> change,
        Action<bool, string> require, string name)
    {
        var p = world.Progression;
        string equipment = p.Equipment.Token(), save = p.SaveString();
        var weapon = p.Equipment.Weapon; var shield = p.Equipment.Shield;
        ulong hash = world.ComputeWorldHash();
        require(!change(), name + "-rejected");
        require(p.Equipment.Weapon == weapon && p.Equipment.Shield == shield && p.Equipment.Token() == equipment,
            name + "-keeps-all-equipment-slots");
        require(p.SaveString() == save && world.ComputeWorldHash() == hash, name + "-keeps-save-and-world-hash");
        require(CharacterProgression.TryLoad(p.SaveString(), out _), name + "-keeps-loadable-checkpoint");
    }

    private static void WeaponChangesKeepHastenedFightCheckpoint(Action<bool, string> require)
    {
        var equip = WeaponSwapFixture(require);
        RequireAtomicWeaponChangeRejection(equip, () => equip.TryEquipWeapon(1), require, "jewelry-live-strike-faster-weapon");
        equip.Progression.WildwoodFight.Action = equip.Progression.WildwoodFight.ActionAge = 0;
        require(equip.TryEquipWeapon(2) && equip.TryEquipWeapon(1) && equip.Progression.Equipment.Weapon.Ordinal == 1 &&
            ResourceLandExpedition.HeroStrike(equip.Progression).Total == 11 && CharacterProgression.TryLoad(equip.Progression.SaveString(), out _),
            "jewelry-idle-faster-weapon-change-is-allowed");
        equip.Progression.WildwoodFight.Action = equip.Progression.WildwoodFight.ActionAge = 1;
        require(equip.TryEquipWeapon(2) && equip.TryEquipWeapon(1) && CharacterProgression.TryLoad(equip.Progression.SaveString(), out _),
            "jewelry-early-action-weapon-change-remains-allowed");

        var unequip = WeaponSwapFixture(require);
        RequireAtomicWeaponChangeRejection(unequip, () => unequip.TryUnequipWeapon(), require, "jewelry-live-strike-weapon-removal");
        unequip.Progression.WildwoodFight.Action = unequip.Progression.WildwoodFight.ActionAge = 0;
        require(unequip.TryEquipWeapon(2) && unequip.TryUnequipWeapon() && unequip.Progression.Equipment.Weapon == null &&
            ResourceLandExpedition.HeroStrike(unequip.Progression).Total == 6 && CharacterProgression.TryLoad(unequip.Progression.SaveString(), out _),
            "jewelry-idle-weapon-removal-is-allowed");

        var shield = ShieldSwapFixture(require);
        RequireAtomicWeaponChangeRejection(shield, () => shield.TryEquipWeapon(2), require, "jewelry-live-strike-faster-shield");
        var p = shield.Progression;
        p.WildwoodFight.Action = p.WildwoodFight.ActionAge = 0;
        require(shield.TryEquipWeapon(2) && p.Equipment.Weapon.Ordinal == 1 && p.Equipment.Shield.Ordinal == 2 &&
            ResourceLandExpedition.HeroStrike(p).Total == 7 && CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-idle-haste-shield-change-is-allowed");
        p.WildwoodFight.Action = 1; p.WildwoodFight.ActionAge = 6;
        require(shield.TryUnequipWeapon(true) && p.Equipment.Weapon.Ordinal == 1 && p.Equipment.Shield == null &&
            ResourceLandExpedition.HeroStrike(p).Total == 8 && CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-live-strike-shield-removal-that-lengthens-recovery-is-allowed");
    }

    private static ArenaSimulation ShieldSwapFixture(Action<bool, string> require)
    {
        var p = CharacterProgression.CreateEntryProfile();
        require(p.EnterVillage() && p.UseCombatV2(), "jewelry-shield-swap-fixture-enters-village-combat-v2");
        p.Equipment.Enable(p); p.EnableJewelryDrops();
        var weapon = LootCatalog.Version1.Generate(7, 1, 1, 1, 0, 1);
        var shield = LootCatalog.Version1.Generate(34019, 1, 1, 1, 0, 2);
        p.RecordKill(); require(p.CollectItem(weapon) && p.Equipment.Equip(p, 1) &&
            !p.Equipment.Weapon.Definition.TwoHanded && p.Equipment.Weapon.Bonus(WeaponAffix.Haste) == 1196,
            "jewelry-shield-swap-fixture-owns-one-handed-axe");
        p.RecordKill(); require(p.CollectItem(shield) && p.Equipment.ForItem(shield).Definition.Family == WeaponFamily.Shield &&
            p.Equipment.ForItem(shield).Bonus(WeaponAffix.Haste) == 1500, "jewelry-shield-swap-fixture-owns-real-haste-shield");
        while (p.LootOrdinal < 6) p.RecordKill();
        require(p.AwardJewelry(73) && p.ToggleJewelry(6) && p.EquippedRing.BonusBp == 185,
            "jewelry-shield-swap-fixture-equips-real-haste-ring");
        var world = new ArenaSimulation(0x2687, p);
        var guard = ResourceLandExpedition.Watch[0];
        p.ResourceLandRoute = new ResourceLandRouteState(false, guard.HomeX + 1000, guard.HomeZ, 0x2687, 69, 20000, 0);
        p.WildwoodFight = new WildwoodFightState(CombatRules.MaximumHealth(p), 0x57494C44UL)
        { Active = 0, X = guard.HomeX, Z = guard.HomeZ, Action = 1, ActionAge = 7 };
        require(ResourceLandExpedition.HeroStrike(p).Total == 8 && CharacterProgression.TryLoad(p.SaveString(), out _),
            "jewelry-shield-swap-fixture-last-recovery-tick-is-valid");
        return world;
    }
}
