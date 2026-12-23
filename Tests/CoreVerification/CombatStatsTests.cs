using System;
using AreArpg.Core;

internal static class CombatStatsTests
{
    private static void DropGrades(Action<bool, string> require)
    {
        int kept = 0, reduced = 0;
        for (int tier = 1; tier <= 4; tier++)
        {
            int rolls = 0;
            bool grades = true, replay = true, rarity = true;
            for (ulong seed = 0; seed < 2048; seed++)
            {
                var receipt = LootCatalog.Version3.Generate(seed, tier, 1, 1, 0, 1);
                if (receipt == null) continue;
                rolls++;
                bool allowed = LootCatalog.KeepCombatDrop(receipt);
                if (receipt.Rarity == ItemRarity.Normal) { if (allowed) kept++; else reduced++; }
                else rarity &= allowed;
                var weapon = new WeaponItem(receipt);
                int percent = new[] { 50, 65, 80, 100 }[tier - 1];
                int Upper(WeaponAffix affix) => (affix == WeaponAffix.Power ? 800 : affix == WeaponAffix.Ward ? 600 :
                    affix == WeaponAffix.Haste ? 1500 : 400) * percent / 100;
                grades &= weapon.Tier == tier && weapon.Value <= Upper(weapon.Affix) &&
                    weapon.SecondValue <= Upper(weapon.SecondAffix) &&
                    weapon.Power == (weapon.Definition.Family == WeaponFamily.Shield ? weapon.Definition.BasePower :
                        weapon.Definition.BasePower * (60 + tier * 10) / 100);
                if (!LootItem.TryRead(receipt.Token(), out var loaded)) throw new InvalidOperationException("Receipt rejected");
                var again = new WeaponItem(loaded);
                replay &= loaded.Token() == receipt.Token() && again.Definition.Id == weapon.Definition.Id &&
                    again.Power == weapon.Power && again.AffixDescription == weapon.AffixDescription &&
                    allowed == LootCatalog.KeepCombatDrop(loaded);
            }
            require(rolls > 0 && grades && rarity && replay, "drop-grades-caps-and-replay-" + tier);
        }
        require(kept > 0 && reduced > 0, "ordinary-white-drops-are-thinned-not-removed");
        require(CombatRules.Taper(long.MaxValue, int.MaxValue / 4) == int.MaxValue / 4 &&
            CombatRules.Taper(1, 0) == 1, "hit-size-extremes");
    }

    private static void OpeningDamage(Action<bool,string> require)
    {
        foreach (var family in new[] { WeaponFamily.Dagger, WeaponFamily.Sword, WeaponFamily.Bow, WeaponFamily.Axe })
        foreach (int slot in new[] { 0, 1, 3 })
        {
            int hits = 0;
            for (ulong seed = 1; seed <= 8; seed++)
            {
                var p = CharacterProgression.CreateEntryProfile();
                p.UseCombatV2();
                p.Equipment.Enable(p);
                var item = WeaponMasteryTests.Give(p, family);
                if (seed % 2 == 0) p.AddWeaponUpgrade(int.MaxValue);
                var world = new ArenaSimulation(seed, p, 1, LootCatalog.Version4);
                require(world.TryEquipWeapon(item.KillOrdinal), "budget-actual-weapon-" + family);
                var target = world.Monsters[0];
                target.Xmm = 900; target.Zmm = 0;
                int before = target.Health;
                var stats = new CombatStats(p, slot);
                int power = SkillCatalog.Get(slot).PowerBp;
                require(world.ActivateSkill(slot).Activated, "budget-accepted-" + slot);
                for (int tick = 0; tick < 30 && world.Impacts.Count == 0; tick++) world.Step();
                require(world.Impacts.Count == 1, "budget-one-impact-" + slot);
                if (world.Impacts[0].Misses != 0) { require(target.Health == before, "budget-miss"); continue; }
                int delta = before - target.Health;
                hits++;
                require(delta > 0 && delta <= before / 4 &&
                    (delta == CombatRules.PreviewDamage(stats, power, 0, false) || delta == CombatRules.PreviewDamage(stats, power, 0, true)),
                    "budget-ghoul-preview-" + family + "-" + slot + "-" + seed + "-damage-" + delta);
            }
            require(hits > 0, "budget-confirmed-contact-" + family + "-" + slot);
        }

        // Opening the inventory during windup must not buy an axe's budget at dagger speed.
        var hero = CharacterProgression.CreateEntryProfile();
        hero.UseCombatV2();
        hero.Equipment.Enable(hero);
        var dagger = WeaponMasteryTests.Give(hero, WeaponFamily.Dagger);
        var axe = WeaponMasteryTests.Give(hero, WeaponFamily.Axe, true);
        hero.AddWeaponUpgrade(int.MaxValue);
        var duel = new ArenaSimulation(13, hero, 1, LootCatalog.Version4);
        var ghoul = duel.Monsters[0];
        ghoul.Xmm = 900; ghoul.Zmm = 0;
        require(duel.TryEquipWeapon(dagger.KillOrdinal) && duel.ActivateSkill(0).Activated &&
            duel.TryEquipWeapon(axe.KillOrdinal), "budget-change-weapon-in-windup");
        for (int tick = 0; tick < 6 && duel.Impacts.Count == 0; tick++) duel.Step();
        int wound = 320 - ghoul.Health;
        require(ghoul.MaxHealth == 320 && duel.Impacts.Count == 1 && wound > 0 && wound <= 320 * 78 * 3 / 2000,
            "budget-dagger-windup-axe-impact-" + wound);

        var party = CompanionForgeTests.RescueFixture();
        require(party.RecruitHunter().Accepted && party.Progression.UseCombatV2(), "budget-real-hunter");
        var hunter = party.Progression.Companion;
        var enemy = new MonsterState { Id = 91, Kind = 0, Xmm = hunter.Xmm + 1200, Zmm = hunter.Zmm, Health = 320, MaxHealth = 320 };
        var neighbor = new MonsterState { Id = 92, Kind = 0, Xmm = hunter.Xmm + 3500, Zmm = hunter.Zmm, Health = 320, MaxHealth = 320 };
        party.Monsters.Add(enemy); party.Monsters.Add(neighbor);
        for (int i = 0; i < 30 && enemy.Health == 320; i++) party.Step();
        require(enemy.Health < 320 && 320 - enemy.Health <= 320 / 12 && neighbor.Health == 320 &&
            hunter.PracticeExperience(0) > 0 && party.Impacts.Count == 0, "budget-hunter-independent-single-target-" + (320 - enemy.Health));
    }

    /// <summary>Exercise high persisted weapon bonuses through real combat before testing extracted rules.</summary>
    public static void Run(Action<bool,string> require)
    {
        DropGrades(require);
        SoulsBalanceTests.Run(require);
        OpeningDamage(require);
        var progress = new CharacterProgression();
        progress.AddWeaponUpgrade(int.MaxValue);
        var stats = new CombatStats(progress, 0);
        require(stats.WeaponPoints == 2147483742L && stats.MaximumHealth == 1200, "stats-widen-before-add-no-second-owner");
        require(CombatRules.AddReportedDamage(10, 12) == 22 && CombatRules.AddReportedDamage(10, long.MaxValue) == int.MaxValue, "combat-report-boundaries");
        var world = new ArenaSimulation(123, progress);
        world.Monsters[0].Xmm = 1000; world.Monsters[0].Zmm = 0; world.Monsters[0].Health = 200000;
        var result = world.ActivateSkill(0);
        require(result.Kills == 1 && result.TotalDamage > 0, "combat-max-weapon-must-not-wrap-to-one-damage");
        require(progress.PracticeExperience(0) == 20000, "combat-overkill-practice-uses-effective-health");
        world = new ArenaSimulation(123, progress);
        foreach (var enemy in world.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 200000; }
        result = world.ActivateSkill(3);
        require(result.Kills == world.Monsters.Count && result.TotalDamage == int.MaxValue, "combat-area-damage-report-saturates-without-negative-wrap");
        require(CharacterProgression.TryLoad(progress.SaveString(), out var loaded) && loaded.WeaponBonus == int.MaxValue, "combat-max-weapon-save-roundtrip");
    }
}
