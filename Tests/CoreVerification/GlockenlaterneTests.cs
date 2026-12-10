using System;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// #277 step 2, owner decision 2026-12-09: every area's checkpoint is a bell-shaped bronze lantern. Lighting it sets the
/// checkpoint; resting there fills health and the healing flask and brings the ordinary enemies back. Bosses stay dead,
/// and the defeat restart remains a valid rest path. The section is written only after the first light, so legacy saves
/// stay byte-identical. These are real Core transitions, not Android or PlayMode evidence.
/// </summary>
internal static class GlockenlaterneTests
{
    private const string Section = "lantern";

    public static void Run(Action<bool, string> check)
    {
        FirstLightSetsTheCheckpoint(check);
        LightNeedsTheAuthoredCheckpoint(check);
        RestNeedsALitLantern(check);
        RestFillsHealthAndFlask(check);
        RestReturnsOrdinaryEnemiesOnly(check);
        SectionRoundTripsAndChangesTheWorldHash(check);
        ForgedSectionsAreRefused(check);
        LegacySaveStaysByteIdentical(check);
        OneLanternPerArea(check);
    }

    private static void FirstLightSetsTheCheckpoint(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA11UL);
        check(w.NearCheckpointLantern && !w.CheckpointLanternLit,
            "lantern-starts-at-the-crypt-checkpoint-unlit");
        var first = w.UseCheckpointLantern();
        check(first.Accepted && first.Lit && w.CheckpointLanternLit &&
            p.TryGetSection(Section, out string token) && token == "1,2",
            "lantern-first-use-lights-and-writes-the-canonical-section");
        var second = w.UseCheckpointLantern();
        check(second.Accepted && second.Lit && second.Refilled == 0 &&
            p.TryGetSection(Section, out token) && token == "1,2",
            "lantern-second-use-rests-without-rewriting-the-mask");
    }

    private static void LightNeedsTheAuthoredCheckpoint(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA12UL);
        Teleport(w, 0, 0);
        var away = w.UseCheckpointLantern();
        check(!away.Accepted && !w.CheckpointLanternLit && !p.HasSections,
            "lantern-cannot-be-lit-away-from-the-checkpoint");
        Teleport(w, 0, -23000);
        check(w.NearCheckpointLantern && w.UseCheckpointLantern().Accepted,
            "lantern-lights-at-the-authored-checkpoint");
    }

    private static void RestNeedsALitLantern(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA13UL);
        w.ApplyEnvironmentalDamage(500);
        int hurt = w.PlayerHealth;
        check(w.RestAtLantern() == -1 && w.PlayerHealth == hurt &&
            p.Crafting.FlaskCharges == 1,
            "lantern-unlit-rest-is-refused-without-healing-or-refilling");
    }

    private static void RestFillsHealthAndFlask(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA14UL);
        check(w.UseCheckpointLantern().Accepted, "lantern-rest-test-light");
        w.ApplyEnvironmentalDamage(500);
        check(w.DrinkPotion(PotionType.Heal) && p.Crafting.FlaskCharges == 0,
            "lantern-rest-test-hero-empties-the-flask");
        int before = w.PlayerHealth;
        int refilled = w.RestAtLantern();
        check(refilled == 1 && w.PlayerHealth == w.MaxPlayerHealth &&
            p.Crafting.FlaskCharges == 1,
            "lantern-rest-fills-health-and-the-flask");
        check(w.PlayerHealth > before, "lantern-rest-heals-a-hurt-hero");
    }

    private static void RestReturnsOrdinaryEnemiesOnly(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA15UL);
        check(w.UseCheckpointLantern().Accepted, "lantern-enemy-test-light");
        MonsterState normal = w.Monsters.First(m => m.Kind < 2);
        MonsterState boss = w.Monsters.First(m => m.Kind >= 2);
        long sx = normal.Xmm, sz = normal.Zmm;
        int normalMax = normal.MaxHealth, bossMax = boss.MaxHealth;
        normal.Xmm = normal.Zmm = 9999;
        normal.Health = 0;
        normal.LootGranted = true;
        boss.Xmm = boss.Zmm = -9999;
        boss.Health = 0;
        boss.LootGranted = true;
        check(w.RestAtLantern() >= 0, "lantern-enemy-test-rest");
        check(normal.Health == normalMax && normal.Xmm == sx && normal.Zmm == sz &&
            !normal.LootGranted, "lantern-rest-returns-an-ordinary-enemy-to-its-spawn");
        check(boss.Health == 0 && boss.LootGranted,
            "lantern-rest-leaves-a-boss-dead");
    }

    private static void SectionRoundTripsAndChangesTheWorldHash(Action<bool, string> check)
    {
        var p = CharacterProgression.NewEntryGame();
        var w = Crypt(p, 0xA16UL);
        ulong before = w.ComputeWorldHash();
        check(w.UseCheckpointLantern().Accepted, "lantern-save-test-light");
        ulong lit = w.ComputeWorldHash();
        string saved = p.SaveString();
        check(CharacterProgression.TryLoad(saved, out var loaded) &&
            loaded.IsCheckpointLanternLit(1) && loaded.SaveString() == saved,
            "lantern-section-round-trips");
        var resumed = Crypt(loaded, 0xA16UL);
        check(resumed.CheckpointLanternLit && resumed.ComputeWorldHash() == lit,
            "lantern-lit-state-resumes-with-the-same-world-hash");
        check(lit != before, "lantern-lit-state-changes-the-world-hash");
    }

    private static void ForgedSectionsAreRefused(Action<bool, string> check)
    {
        foreach (string token in new[] { "1,0", "1,01", "1,262144", "2,1", "1,1,1", "" })
        {
            var p = CharacterProgression.CreateEntryProfile();
            p.SetSection(Section, token);
            string saved = p.SaveString();
            check(!CharacterProgression.TryLoad(saved, out _),
                "lantern-forged-section-is-refused-" + (token.Length == 0 ? "empty" : token.Replace(",", "-")));
        }
    }

    private static void LegacySaveStaysByteIdentical(Action<bool, string> check)
    {
        var p = CharacterProgression.CreateEntryProfile();
        string legacy = p.SaveString();
        check(!p.HasSections && !legacy.Contains(Section),
            "lantern-absent-from-a-new-character-without-a-section");
        check(CharacterProgression.TryLoad(legacy, out var loaded) && loaded.SaveString() == legacy,
            "lantern-legacy-save-remains-byte-identical");
    }

    private static void OneLanternPerArea(Action<bool, string> check)
    {
        var p = CharacterProgression.CreateEntryProfile();
        check(p.LightCheckpointLantern(0) && p.LightCheckpointLantern(1) &&
            p.IsCheckpointLanternLit(0) && p.IsCheckpointLanternLit(1) &&
            !p.LightCheckpointLantern(0),
            "lantern-state-is-per-area-and-idempotent");
        check(p.TryGetSection(Section, out string token) && token == "1,3",
            "lantern-mask-is-canonical");
    }

    private static ArenaSimulation Crypt(CharacterProgression p, ulong seed)
    {
        var w = new ArenaSimulation(seed, p, BigInteger.One, LootCatalog.Version1);
        Teleport(w, 0, -23000);
        return w;
    }

    private static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" })
            typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" })
            typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }
}
