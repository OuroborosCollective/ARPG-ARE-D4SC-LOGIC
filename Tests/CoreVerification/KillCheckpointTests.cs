using System;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Found by the chapter sweep on 2026-12-14. The game writes its checkpoint with <see cref="ArenaSimulation.SaveHealthCheckpoint"/>
/// and reads it back at once; a refused readback stops every later save ("SPIELSTAND-PRÜFUNG FEHLGESCHLAGEN"). Two ordinary
/// moments were refused: a wayside creature slain on the Aschestraße or at the mill before the hero had met the hunter or
/// left the story floor, and a rest at the bell lantern after any kill (the ordinary enemies return, the count of this
/// visit's kills and drops stayed). Every check here walks the game's own strike, drop, pick-up and rest.
/// </summary>
internal static class KillCheckpointTests
{
    private static void Place(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }

    /// <summary>The creature is brought next to the hero and worn down to the last blow; the blow is the game's own strike.</summary>
    private static bool Slay(ArenaSimulation w, MonsterState m)
    {
        m.Xmm = m.PreviousXmm = w.PlayerXmm + 1200; m.Zmm = m.PreviousZmm = w.PlayerZmm; m.Health = 1;
        for (int i = 0; i < 80 && !m.LootGranted; i++) { w.ActivateSkill(0); w.Step(); }
        return m.IsDead && m.LootGranted;
    }

    /// <summary>What the runtime does after every save: read the checkpoint back, compare, and open the world from it.</summary>
    private static ArenaSimulation Reopen(ArenaSimulation w, JourneyMapCatalog maps)
    {
        string save = w.SaveHealthCheckpoint();
        if (!CharacterProgression.TryLoad(save, maps, out var p) || p.StableHash != w.Progression.StableHash) return null;
        var again = new ArenaSimulation(p.HealthCheckpointSeedOr(123), p, p.UnlockedCryptDepth, LootCatalog.Version2, maps);
        return again.ResumeHealthCheckpoint() ? again : null;
    }

    private static bool SameFight(ArenaSimulation a, ArenaSimulation b) =>
        b != null && a.PlayerHealth == b.PlayerHealth && a.Kills == b.Kills && a.GroundLoot.Count == b.GroundLoot.Count &&
        a.Monsters.Count == b.Monsters.Count && a.Monsters.Zip(b.Monsters, (x, y) => x.Id == y.Id && x.Health == y.Health && x.LootGranted == y.LootGranted).All(x => x);

    private static ArenaSimulation Way(int act, JourneyMapCatalog maps)
    {
        var p = CharacterProgression.NewEntryGame();
        for (int i = 0; i < (act == 3 ? 1 : 4); i++) p.DiscoverHungerClue();
        if (act >= 4) p.ChooseHungerSupply(HungerChoice.Protect);
        p.TravelHunger(act, false);
        p.UseCombatV2();
        if (!CharacterProgression.TryLoad(p.SaveString(), maps, out var loaded)) throw new InvalidOperationException("way fixture");
        return new ArenaSimulation(123, loaded, loaded.UnlockedCryptDepth, LootCatalog.Version2, maps);
    }

    internal static void Run(Action<bool, string> check)
    {
        var game = ChapterSweepTests.GameMaps();
        foreach (var (maps, with) in new[] { (game, "with-the-game-maps"), ((JourneyMapCatalog)null, "without-maps") })
            foreach (int act in new[] { 3, 4 })
            {
                string where = (act == 3 ? "road" : "mill") + "-" + with;
                var w = Way(act, maps);
                var wayside = w.Monsters.Where(m => m.Id >= ArenaSimulation.WaysideFirstId).ToArray();
                bool fixture = wayside.Length == 5 && !w.Progression.Road.Started && !w.Progression.BorderlandUsed && Reopen(w, maps) != null;
                bool afterKill = true, afterPickup = true, dropped = false, taken = false;
                foreach (var m in wayside)
                {
                    fixture &= Slay(w, m) && !w.GameOver && !w.Progression.Road.Started && !w.Progression.BorderlandUsed;
                    dropped |= w.GroundLoot.Count > 0;
                    afterKill &= SameFight(w, Reopen(w, maps));
                    if (w.LootOnGround && w.TryCollectLoot()) { taken = true; afterPickup &= SameFight(w, Reopen(w, maps)); }
                }
                check(fixture && dropped && taken && w.Kills == 5, "kill-checkpoint-fixture-" + where);
                check(afterKill, "wayside-kill-checkpoint-reads-back-and-resumes-" + where);
                check(afterPickup, "wayside-pickup-checkpoint-reads-back-and-resumes-" + where);
            }

        // The bell lantern: light it, slay, pick up, rest. The ordinary enemies are back and the checkpoint still reads.
        foreach (var (name, make) in new (string, Func<ArenaSimulation>)[]
                 {
                     ("crypt", () => { var p = CharacterProgression.NewEntryGame(); p.UseCombatV2(); return new ArenaSimulation(123, p, BigInteger.One, LootCatalog.Version2); }),
                     ("mill", () => Way(4, game)),
                 })
        {
            var w = make();
            bool hasAnchor = w.TryGetCheckpointLanternAnchor(out long lx, out long lz);
            if (hasAnchor) Place(w, lx, lz);
            bool lit = hasAnchor && w.UseCheckpointLantern().Accepted && w.CheckpointLanternLit;
            var foes = w.Monsters.Where(m => m.Kind < 2).Take(3).ToArray();
            bool slain = foes.Length >= 2 && foes.All(m => Slay(w, m)) && !w.GameOver;
            bool left = false;
            while (w.LootOnGround && w.TryCollectLoot()) left = true;
            bool reads = Reopen(w, name == "mill" ? game : null) != null;
            if (!(lit && slain && w.Kills == foes.Length && left && reads))
                Console.WriteLine("KILL-CHECKPOINT " + name + " anchor " + hasAnchor + " lit " + lit + " foes " + foes.Length + " slain " + slain + " kills " + w.Kills + " picked " + left + " reads " + reads + " over " + w.GameOver);
            check(lit && slain && w.Kills == foes.Length && left && reads, "kill-checkpoint-lantern-fixture-" + name);
            Place(w, lx, lz);
            var rest = w.UseCheckpointLantern();
            check(rest.Accepted && foes.All(m => !m.IsDead && !m.LootGranted), "lantern-rest-after-kills-returns-the-enemies-" + name);
            var again = Reopen(w, name == "mill" ? game : null);
            check(again != null, "lantern-rest-after-kills-checkpoint-reads-back-" + name);
            check(again != null && again.PlayerHealth == w.PlayerHealth && again.Monsters.Where(m => m.Kind < 2).All(m => !m.IsDead),
                "lantern-rest-after-kills-resumes-with-the-enemies-back-" + name);
            // A second round after the rest: the same enemies fall again and the checkpoint keeps reading.
            bool round = foes.All(m => Slay(w, m)) && !w.GameOver;
            check(round && SameFight(w, Reopen(w, name == "mill" ? game : null)), "kill-after-lantern-rest-checkpoint-reads-back-" + name);
        }
    }
}
