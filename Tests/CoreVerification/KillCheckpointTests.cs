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
        var (ox, oz) = new (long, long)[] { (1200, 0), (-1200, 0), (0, 1200), (0, -1200) }.FirstOrDefault(o => w.CanStand(w.PlayerXmm + o.Item1, w.PlayerZmm + o.Item2));
        m.Xmm = m.PreviousXmm = w.PlayerXmm + (ox == 0 && oz == 0 ? 1200 : ox); m.Zmm = m.PreviousZmm = w.PlayerZmm + oz; m.Health = 1;
        for (int i = 0; i < 80 && !m.LootGranted; i++) { w.ActivateSkill(0); w.Step(); }
        return m.IsDead && m.LootGranted;
    }

    /// <summary>What the runtime does after every save: read the checkpoint back, compare, and open the world from it.</summary>
    private static ArenaSimulation Reopen(ArenaSimulation w, JourneyMapCatalog maps, ulong seed = 123)
    {
        string save = w.SaveHealthCheckpoint();
        if (!CharacterProgression.TryLoad(save, maps, out var p) || p.StableHash != w.Progression.StableHash) return null;
        var again = new ArenaSimulation(p.HealthCheckpointSeedOr(seed), p, p.UnlockedCryptDepth, LootCatalog.Version2, maps);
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

        // Owner decision 2026-12-14: a rest is always possible, the loot on the ground disappears, the enemies stand again
        // and can drop a second time. Every one of these moments is a checkpoint the game writes.
        foreach (var (name, make, maps) in new (string, Func<ArenaSimulation>, JourneyMapCatalog)[]
                 {
                     ("crypt", () => { var p = CharacterProgression.NewEntryGame(); p.UseCombatV2(); return new ArenaSimulation(123, p, BigInteger.One, LootCatalog.Version2); }, null),
                     ("mill", () => Way(4, game), game),
                     ("road", () => Way(3, game), game),
                 })
        {
            var w = make();
            w.TryGetCheckpointLanternAnchor(out long lx, out long lz); Place(w, lx, lz);
            bool lit = w.UseCheckpointLantern().Accepted;
            var foes = w.Monsters.Where(m => m.Kind < 2).ToArray();
            var homes = foes.Select(m => (m.Xmm, m.Zmm)).ToArray();
            bool first = foes.All(m => Slay(w, m)) && !w.GameOver;
            bool lying = w.GroundLoot.Count > 0 && w.Progression.Supplies.Ground.Count > 0;
            Place(w, lx, lz);
            bool rested = w.UseCheckpointLantern().Accepted && foes.All(m => !m.IsDead);
            check(lit && first && lying && rested, "lantern-rest-with-loot-lying-fixture-" + name);
            check(w.GroundLoot.Count == 0 && w.Progression.Supplies.Ground.Count == 0 && !w.LootOnGround, "lantern-rest-clears-the-loot-of-the-returning-enemies-" + name);
            check(SameFight(w, Reopen(w, maps)), "lantern-rest-with-loot-lying-checkpoint-reads-back-" + name);
            bool second = foes.All(m => Slay(w, m)) && !w.GameOver && w.GroundLoot.Count > 0;
            check(second, "lantern-second-fall-drops-again-fixture-" + name);
            var again = Reopen(w, maps);
            check(SameFight(w, again), "lantern-second-fall-checkpoint-reads-back-" + name);
            // The app is closed and opened; the hero rests in the reopened world: the creatures are back at their own places.
            if (again == null) continue;
            Place(again, lx, lz);
            var back = again.Monsters.Where(m => m.Kind < 2).ToArray();
            bool home = again.UseCheckpointLantern().Accepted && back.Length == foes.Length && back.All(m => !m.IsDead);
            for (int i = 0; home && i < back.Length; i++) home = back[i].Xmm == homes[i].Xmm && back[i].Zmm == homes[i].Zmm;
            if (!home) Console.WriteLine("KILL-CHECKPOINT " + name + " after reopen and rest: " + string.Join(" ", back.Select((m, i) => m.Id + "@" + m.Xmm + "/" + m.Zmm + (i < homes.Length ? " home " + homes[i].Xmm + "/" + homes[i].Zmm : ""))));
            check(home, "lantern-rest-after-reopen-returns-the-creatures-home-" + name);
            check(Reopen(again, maps) != null, "lantern-rest-after-reopen-checkpoint-reads-back-" + name);
        }

        // What does not return keeps its loot: the boss's drop stays through the rest and through a reopening.
        // Not every kill drops a weapon: the first seed whose boss and whose ordinary creatures both drop is taken.
        bool bossCase = false;
        for (ulong seed = 123; seed < 160 && !bossCase; seed++)
        {
            var p = CharacterProgression.NewEntryGame(); p.UseCombatV2();
            var w = new ArenaSimulation(seed, p, BigInteger.One, LootCatalog.Version2);
            w.TryGetCheckpointLanternAnchor(out long lx, out long lz); Place(w, lx, lz);
            bool lit = w.UseCheckpointLantern().Accepted;
            var boss = w.Monsters.First(m => m.Kind >= 2); var foes = w.Monsters.Where(m => m.Kind < 2).ToArray();
            bool fell = foes.All(m => Slay(w, m)) && Slay(w, boss) && !w.GameOver;
            var bossLoot = w.GroundLoot.Where(l => l.Item != null && l.Item.SourceEnemyId == boss.Id).ToArray();
            int others = w.GroundLoot.Count - bossLoot.Length;
            if (!lit || !fell || bossLoot.Length != 1 || others == 0) continue;
            bossCase = true;
            Place(w, lx, lz);
            bool rested = w.UseCheckpointLantern().Accepted;
            check(rested, "lantern-boss-loot-fixture");
            check(boss.IsDead && foes.All(m => !m.IsDead) && w.GroundLoot.Count == 1 && ReferenceEquals(w.GroundLoot[0], bossLoot[0]),
                "lantern-rest-keeps-the-loot-of-the-fallen-boss");
            var again = Reopen(w, null, seed);
            check(SameFight(w, again), "lantern-rest-with-boss-loot-checkpoint-reads-back");
            if (again != null)
            {
                Place(again, again.GroundLoot[0].Xmm, again.GroundLoot[0].Zmm);
                check(again.TryCollectLoot() && again.GroundLoot.Count == 0 && Reopen(again, null, seed) != null, "boss-loot-is-taken-after-the-rest-and-the-reopening");
            }
        }
        check(bossCase, "lantern-boss-loot-case-was-played");

        // The hero has been out in the borderland of the road or the mill (the regional checkpoint), comes back and rests.
        // The rest shares the restart's reset, which parks the borderland pose for a world that is built anew; this world
        // plays on, so its checkpoint must keep reading and keep following the hero.
        foreach (int act in new[] { 3, 4 })
        {
            var w = Way(act, game);
            (long x, long z) outside = (0, 0);
            for (long r = 28000; r <= 60000 && outside == (0, 0); r += 1000)
                foreach (var (dx, dz) in new (long, long)[] { (0, 1), (1, 0), (-1, 0), (0, -1), (1, 1), (-1, 1) })
                    if (w.CanStand(dx * r, dz * r)) { outside = (dx * r, dz * r); break; }
            Place(w, outside.x, outside.z); w.Step();
            w.TryGetCheckpointLanternAnchor(out long lx, out long lz); Place(w, lx, lz);
            bool lit = w.UseCheckpointLantern().Accepted, rested = w.UseCheckpointLantern().Accepted;
            string where = act == 3 ? "road" : "mill";
            check(outside != (0, 0) && w.Progression.BorderlandUsed && lit && rested && w.CanStand(lx + 3000, lz + 2000), "lantern-rest-after-the-borderland-fixture-" + where);
            check(Reopen(w, game) != null, "lantern-rest-after-the-borderland-checkpoint-reads-back-" + where);
            Place(w, lx + 3000, lz + 2000); w.Step();
            var again = Reopen(w, game);
            check(again != null && again.PlayerXmm == w.PlayerXmm && again.PlayerZmm == w.PlayerZmm, "checkpoint-follows-the-hero-after-a-rest-in-the-borderland-" + where);
        }

        // Every chapter: two creatures fall at the lantern, the app is closed and opened, the hero rests. The creatures a rest
        // returns are back at the places they had when the area was entered, as without the reopening.
        // All chapters are walked before the first red label stops the run, so one run shows every chapter's state.
        var red = new System.Collections.Generic.List<string>();
        Action<bool, string> all = check;
        check = (ok, label) => { if (ok) all(true, label); else { red.Add(label); Console.WriteLine("KILL-CHECKPOINT RED " + label); } };
        foreach (var start in ChapterSweepTests.Starts(game))
        {
            var fixture = start.Make(); fixture.UseCombatV2(); fixture.Crafting.RefillFlaskAtRest();
            var w = ChapterSweepTests.Open(fixture.SaveString(), 123, game);
            var foes = w.Monsters.Where(m => m.Kind < 2).ToArray();
            if (foes.Length == 0 || !w.TryGetCheckpointLanternAnchor(out long lx, out long lz)) { Console.WriteLine("KILL-CHECKPOINT " + start.Name + ": no ordinary creature here"); continue; }
            var homes = foes.Select(m => (m.Id, m.Xmm, m.Zmm)).ToArray();
            Place(w, lx, lz);
            bool ready = w.CanStand(lx, lz) && w.UseCheckpointLantern().Accepted && foes.Take(2).All(m => Slay(w, m)) && !w.GameOver;
            check(ready, "lantern-chapter-fixture-" + start.Name);
            var again = Reopen(w, game);
            check(again != null, "kill-at-the-lantern-checkpoint-reads-back-" + start.Name);
            if (again == null) continue;
            Place(again, lx, lz);
            var back = again.Monsters.Where(m => m.Kind < 2).ToArray();
            bool home = again.UseCheckpointLantern().Accepted && back.Length == homes.Length;
            for (int i = 0; home && i < back.Length; i++) home = back[i].Id == homes[i].Id && !back[i].IsDead && back[i].Xmm == homes[i].Xmm && back[i].Zmm == homes[i].Zmm;
            if (!home) Console.WriteLine("KILL-CHECKPOINT " + start.Name + " after reopen and rest: " + string.Join(" ", back.Take(4).Select((m, i) => m.Id + (m.IsDead ? " dead" : "") + "@" + m.Xmm + "/" + m.Zmm + (i < homes.Length ? " home " + homes[i].Id + "@" + homes[i].Xmm + "/" + homes[i].Zmm : ""))));
            check(home, "lantern-rest-after-reopen-returns-the-creatures-home-" + start.Name);
            check(Reopen(again, game) != null, "lantern-rest-after-reopen-checkpoint-reads-back-" + start.Name);
        }
        foreach (string label in red) all(false, label);
    }
}
