using System;
using AreArpg.Core;

internal static class SoulsBalanceTests
{
    internal static void Run(Action<bool,string> check)
    {
        var p = CharacterProgression.CreateEntryProfile();
        p.UseCombatV2();
        var w = new ArenaSimulation(127, p, 1, LootCatalog.Version4);
        var m = w.Monsters[0];
        m.Xmm = w.PlayerXmm + 900; m.Zmm = w.PlayerZmm;
        for (int i = 0; i < 7; i++) w.Step();
        check(w.PlayerHealth == 1200 && m.BossWindupTicks == 1, "balance-full-telegraph");
        w.Step();
        check(w.PlayerHealth == 1056, "balance-ghoul-damage-144-actual-" + (1200 - w.PlayerHealth));
        check(CombatRules.AfterDefense(10,80) == 1 && CombatRules.AfterDefense(80,80) == 32 &&
              CombatRules.AfterDefense(200,80) == 140 && CombatRules.AfterDefense(640,80) == 576,
              "balance-joined-defense-curve");
        long prev = 0;
        for (int a = 0; a <= 1000; a++)
        {
            long next = CombatRules.AfterDefense(a, 80);
            if (next < prev || next > a) throw new Exception("Defense curve reversed at " + a);
            prev = next;
        }
        check(CombatRules.AfterDefense(long.MaxValue, 10000) == 8301034833169298226L, "balance-defense-no-overflow");
        check(CombatRules.CreatureBlow(MonsterRole.Swarm, 0, 20, 0) == 108 &&
              CombatRules.CreatureBlow(MonsterRole.Ranged, 0, 45, 0) == 132 &&
              CombatRules.CreatureBlow(MonsterRole.Shield, 1, 50, 0) == 180 &&
              CombatRules.CreatureBlow(MonsterRole.Elite, 2, 105, 0) == 228 &&
              CombatRules.CreatureBlow(MonsterRole.None, 0, 40, 4500) < 144, "balance-roles-and-armor");
        check(CombatRules.CreatureBlow(MonsterRole.None, 0, 40, 0, forestRoute: true) == 45 &&
              CombatRules.CreatureBlow(MonsterRole.None, 0, 40, 0) == 144, "balance-forest-pressure-is-scoped");
        check(CombatRules.CreatureBlow(MonsterRole.Swarm, 0, 120, 4500, forestRoute: true) ==
              CombatRules.CreatureBlow(MonsterRole.Swarm, 0, 120, 4500), "balance-forest-cap-preserves-armor");
        check(CombatRules.CreatureBlow(MonsterRole.None, 4, 170, 0, forestRoute: true) == 170,
              "balance-forest-keeps-authored-bear-hit");
        p.EarnExperience(CharacterProgression.RequiredExperienceForLevel(1102));
        for (int r = 1; r <= 1001; r++)
        {
            if (!p.TrySpendMastery(MasteryPath.Vitality)) throw new Exception("Vitality " + r);
            if (r == 27) check(w.MaxPlayerHealth == 1740, "balance-vitality-27");
            if (r == 50) check(w.MaxPlayerHealth == 1970, "balance-vitality-50");
            if (r == 99) check(w.MaxPlayerHealth == 2166, "balance-vitality-99");
        }
        check(w.MaxPlayerHealth == 3067 && w.PlayerHealth == 1056, "balance-preserve-wounds-cap");
        for (int r = 1; r <= 100; r++)
        {
            if (!p.TrySpendMastery(MasteryPath.Might)) throw new Exception("Might " + r);
            if (r == 40) check(p.MightDamageBonusBp == 4000, "balance-might-40");
            if (r == 60) check(p.MightDamageBonusBp == 5000, "balance-might-60");
        }
        check(p.MightDamageBonusBp == 6000, "balance-might-100");
        var legacy = CharacterProgression.CreateEntryProfile();
        legacy.EarnExperience(CharacterProgression.RequiredExperienceForLevel(201));
        for (int i = 0; i < 100; i++)
            if (!legacy.TrySpendMastery(MasteryPath.Vitality) || !legacy.TrySpendMastery(MasteryPath.Might)) throw new Exception("Legacy");
        check(legacy.MightDamageBonusBp == 10000 && legacy.VitalityHealthBonus == 2000, "balance-v1-stats-unchanged");

        // Captured before the rule change. A wounded character at 3140 of 3180 HP, 99 Vitality.
        const string revision9 = "AC22|1|QUM4fDc0MjUwMHwwfDB8MHwwfDk5fDB8MXwwfDB8MHwwfDMsMCw4OzAsMCwwLDAsMCw2MDAsNTAwLDQ1MCw2LDAseDswLDAsMCwwLDAsODAwLDE1MCwxMDAsMTUsMCx4OzAsMCwwLDAsMCw4MDAsMTAwLDEwMCwxMCwwLHh8fDEsMXwzQTk2NkE0MUI1NDdERjY0|2|combat=Mg==|combat.health=MTswMDAwMDAwMDAwMDAwMDdGOzEsMSwwOzMxNDA7MDsxOy0xOzMyMCw2NTAsMjQwMDs=|1497B302FBF00800";
        check(CharacterProgression.TryLoad(revision9, out var saved), "balance-load-revision9");
        check(!CombatHealthCheckpoint.TryRead("2;000000000000007F;1,1,0;3140;0;1;-1;320,650,2400;", saved, null, out _),
              "balance-refuse-over-cap-current-format");
        var resume = new ArenaSimulation(127, saved, 1, LootCatalog.Version4);
        check(resume.ResumeHealthCheckpoint() && resume.MaxPlayerHealth == 2166 &&
              resume.PlayerHealth == 3140 * 2166 / 3180 && saved.TotalVitalityRank == 99, "balance-legacy-wound-not-healed");
        var migrated = resume.SaveHealthCheckpoint();
        check(CharacterProgression.TryLoad(migrated, out var twice), "balance-load-migrated");
        var nextWorld = new ArenaSimulation(127, twice, 1, LootCatalog.Version4);
        check(nextWorld.ResumeHealthCheckpoint() && nextWorld.PlayerHealth == resume.PlayerHealth &&
              nextWorld.SaveHealthCheckpoint() == migrated, "balance-migrate-once");
        var dagger = CharacterProgression.CreateEntryProfile();
        dagger.UseCombatV2();
        dagger.Equipment.Enable(dagger);
        var item = WeaponMasteryTests.Give(dagger, WeaponFamily.Dagger);
        var duel = new ArenaSimulation(8, dagger, 1, LootCatalog.Version1);
        check(duel.TryEquipWeapon(item.KillOrdinal), "balance-equip-dagger");
        var punish = new CombatStats(dagger, 1, 0, true);
        var spell = new CombatStats(dagger, 3, 0, true);
        check(punish.Punish && punish.CriticalDamageBp == 18000 && !spell.Punish && spell.CriticalDamageBp == 15000 &&
              !new CombatStats(dagger, 0, 0, true).Punish && !new CombatStats(dagger, 1).Punish, "balance-stance-opening-melee-only");
        var rng = new DeterministicRng(12);
        var twin = new DeterministicRng(12);
        for (int i = 0; i < 100; i++)
        {
            long actual = CombatRules.Damage(punish, 16000, 0, rng, out var crit);
            twin.NextBasisPoints();
            if (!crit || actual > 80 || actual != CombatRules.PreviewDamage(punish, 16000, 0, true))
                throw new Exception("Follow-up divergence");
        }
        check(rng.S0 == twin.S0 && rng.S1 == twin.S1, "balance-one-roll-even-on-opening");
        // A real stance break and a new input, with no writes to the monster's stance fields.
        var target = duel.Monsters[0];
        target.Xmm = duel.PlayerXmm + 800; target.Zmm = duel.PlayerZmm;
        target.AttackCooldownTicks = 100;
        check(duel.ActivateSkill(1).Activated, "balance-dagger-heavy");
        for (int tick = 0; tick < 40 && duel.ActionKind != CombatActionKind.None; tick++) duel.Step();
        check(target.Staggered && duel.ActivateSkill(1).Activated, "balance-dagger-opening-is-reachable");
        int before = target.Health;
        long expected = CombatRules.PreviewDamage(new CombatStats(dagger, 1), SkillCatalog.Get(1).PowerBp, 0, true, target.MaxHealth);
        for (int tick = 0; tick < 25 && target.Health == before; tick++) duel.Step();
        check(target.KnockedDown && before - target.Health == expected, "balance-actual-punish-impact");
        check(CombatRules.CreatureBlow(MonsterRole.None, 2, 105, 0) == 180 &&
              CombatRules.CreatureBlow(MonsterRole.None, 3, 105, 0) == 180 &&
              CombatRules.CreatureBlow(MonsterRole.None, 3, 190, 0) == 190, "balance-warden-pulse-still-stronger");
    }
}
