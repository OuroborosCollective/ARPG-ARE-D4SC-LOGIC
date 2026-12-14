using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>
/// Owner order 2026-12-14: every chapter from the start crypt to the furthest reachable level, checked by play. A seeded
/// player walks, strikes, dodges, guards, drinks, picks up loot and takes passages in every chapter, with the maps the
/// game loads. Every few ticks the rules the game itself enforces at a cold start are checked: the checkpoint it would
/// write reads back (else the game shows "SPIELSTAND-PRÜFUNG FEHLGESCHLAGEN"), the reloaded world accepts its health
/// checkpoint, the hero stands on walkable ground before and after the reload, and no creature leaves the world.
/// It found the wayside checkpoint fault (#329/#343) on its first day.
/// </summary>
internal static class ChapterSweepTests
{
    internal const int TicksPerRun = 1500, CheckEvery = 6;
    internal static readonly ulong[] Seeds = { 11, 71, 123 };

    private sealed class Rng
    {
        private ulong _s;
        public Rng(ulong seed) { _s = seed * 2685821657736338717UL + 1442695040888963407UL; if (_s == 0) _s = 1; }
        public int Next(int n) { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return (int)((_s >> 33) % (ulong)n); }
    }

    internal sealed class Report
    {
        public readonly List<string> Findings = new List<string>();
        public readonly SortedDictionary<string, int> AreaTicks = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public readonly SortedSet<string> Transitions = new SortedSet<string>(StringComparer.Ordinal);
        public int Checks, Kills, Pickups, Deaths, Drinks, Dodges;
        public void Fail(string rule, string start, ulong seed, int tick, ArenaSimulation w, string detail)
        {
            // One finding per rule and start is enough to act on; the rest would repeat it.
            string key = rule + "|" + start;
            if (Findings.Any(f => f.StartsWith(key + "|", StringComparison.Ordinal))) return;
            Findings.Add(key + "|seed " + seed + " tick " + tick + " area '" + w.ChapterName + "' act " + w.Progression.EntryAct +
                         " hero " + w.PlayerXmm + "/" + w.PlayerZmm + " hp " + w.PlayerHealth + " | " + detail);
        }
    }

    internal static JourneyMapCatalog GameMaps()
    {
        ForgedWorldMap Read(string asset) => ForgedWorldMap.FromBytes(File.ReadAllBytes("Assets/Resources/ARE/" + asset + ".bytes"));
        var borderland = new BorderlandMaps(Read("RegionalMaps/" + RegionNetwork.Aschenstrasse), Read("RegionalMaps/" + RegionNetwork.AlteMuehle),
            Read("RegionalMaps/" + BorderlandMaps.FjordAsset));
        return new JourneyMapCatalog(borderland, new[] { Read("JourneyMaps/Wald_256_731906"), Read("JourneyMaps/Wald_v1_731904"), Read("JourneyMaps/Wald_v1_731905") });
    }

    /// <summary>Every chapter's start, built by the fixtures the chapter's own tests use.</summary>
    internal static (string Name, Func<CharacterProgression> Make)[] Starts(JourneyMapCatalog maps)
    {
        CharacterProgression Story(int act, Action<CharacterProgression> more = null)
        {
            var p = CharacterProgression.CreateEntryProfile();
            for (int i = 0; i < 4; i++) p.DiscoverHungerClue();
            p.ChooseHungerSupply(HungerChoice.Protect); p.TravelHunger(act, false);
            more?.Invoke(p);
            return p;
        }
        return new (string, Func<CharacterProgression>)[]
        {
            ("krypta", () => CharacterProgression.CreateEntryProfile()),
            ("aschenwacht", () => KilnYardTests.Court(33).Progression),
            ("aschengrenze", () => { var p = CharacterProgression.CreateEntryProfile(); if (!p.EnterVillage()) throw new InvalidOperationException("village fixture"); return p; }),
            ("aschestrasse", () => HunterEncounterTests.Road().Progression),
            ("muehle", () => Story(4)),
            ("speicher", () => Story(5, p => p.Investigation.Clues = 7)),
            ("verborgene-krypta", () => RattlerEncounterTests.Door().Progression),
            ("rattlernest", () => RattlerEncounterTests.Den().Progression),
            ("krypta-ebene", () => CryptDungeonTests.Enter().Progression),
            ("wald", () => WoodlandTests.Enter().Progression),
            ("aschenzoll", () => AschenzollTests.Station().Progression),
            ("waldweg", () => JourneyPilotTests.Enter(maps).Progression),
        };
    }

    internal static ArenaSimulation Open(string save, ulong seed, JourneyMapCatalog maps)
    {
        if (!CharacterProgression.TryLoad(save, maps, out var p)) return null;
        var w = new ArenaSimulation(p.HealthCheckpointSeedOr(seed), p, p.UnlockedCryptDepth, LootCatalog.Version2, maps);
        return w.ResumeHealthCheckpoint() ? w : null;
    }

    internal static void Run(Action<bool, string> check)
    {
        var maps = GameMaps();
        var report = new Report();
        foreach (var start in Starts(maps))
        {
            CharacterProgression fixture = start.Make();
            fixture.UseCombatV2(); // every new game plays combat v2
            string save = fixture.SaveString();
            var first = Open(save, Seeds[0], maps);
            check(first != null, "sweep-" + start.Name + "-start-opens-with-the-game-maps");
            if (first == null) continue;
            foreach (ulong seed in Seeds) Sweep(start.Name, save, seed, maps, report);
        }
        foreach (string f in report.Findings) Console.WriteLine("SWEEP-FINDING " + f);
        foreach (var a in report.AreaTicks) Console.WriteLine("SWEEP-AREA " + a.Value + " ticks in '" + a.Key + "'");
        Console.WriteLine("SWEEP-TOTAL checks " + report.Checks + " kills " + report.Kills + " pickups " + report.Pickups + " deaths " + report.Deaths +
                          " drinks " + report.Drinks + " dodges " + report.Dodges + " transitions " + string.Join(", ", report.Transitions));
        foreach (string rule in new[] { "no-exception", "checkpoint-reads-back", "reload-resumes", "hero-on-walkable-ground", "reloaded-hero-on-walkable-ground",
                     "creatures-stay-in-the-world", "passage-arrival-is-playable" })
            foreach (var start in Starts(maps))
                check(!report.Findings.Any(f => f.StartsWith(rule + "|" + start.Name + "|", StringComparison.Ordinal)), "sweep-" + start.Name + "-" + rule);
        check(report.Checks > 2000 && report.Kills > 0 && report.Pickups > 0 && report.Transitions.Count >= 6, "sweep-really-played-fought-looted-and-travelled");
    }

    internal static void Sweep(string start, string save, ulong seed, JourneyMapCatalog maps, Report report)
    {
        var rng = new Rng(seed * 1000003UL + (ulong)start.Length * 97UL + (ulong)start[0]);
        var w = Open(save, seed, maps);
        long mx = 0, mz = 0; bool guard = false;
        for (int tick = 0; tick < TicksPerRun; tick++)
        {
            if (w.GameOver)
            {
                report.Deaths++;
                Verify(start, seed, tick, w, maps, report);
                w = Open(save, seed, maps); // the app is opened again at the chapter's start
                continue;
            }
            if (tick % 12 == 0)
            {
                int pick = rng.Next(10);
                var foe = w.Monsters.Where(m => !m.IsDead).OrderBy(m => Dist(m.Xmm - w.PlayerXmm, m.Zmm - w.PlayerZmm)).FirstOrDefault();
                if (pick < 4 && foe != null) { mx = Math.Sign(foe.Xmm - w.PlayerXmm) * 10000; mz = Math.Sign(foe.Zmm - w.PlayerZmm) * 10000; }
                else if (pick < 6) { mx = Math.Sign(-w.PlayerXmm) * 10000; mz = 10000; }      // towards the usual way on
                else if (pick < 7) { mx = Math.Sign(-w.PlayerXmm) * 10000; mz = -10000; }     // towards the usual way back
                else if (pick < 8) { mx = 0; mz = 0; }
                else { mx = (rng.Next(3) - 1) * 10000; mz = (rng.Next(3) - 1) * 10000; }
            }
            try
            {
                w.SetMoveInput(mx, mz);
                int act = rng.Next(100);
                if (act < 30) w.ActivateSkill(rng.Next(4));
                else if (act < 36) { if (w.StartDodge(mx == 0 && mz == 0 ? 10000 : mx, mz)) report.Dodges++; }
                else if (act < 39) { guard = !guard; w.SetGuard(guard); }
                else if (act < 42) { if (w.DrinkPotion(PotionType.Heal)) report.Drinks++; }
                else if (act < 55 && w.LootOnGround) { if (w.TryCollectLoot()) report.Pickups++; }
                int alive = w.Monsters.Count(m => !m.IsDead);
                w.Step();
                report.Kills += Math.Max(0, alive - w.Monsters.Count(m => !m.IsDead));
                if (w.AtAnyPassage && rng.Next(3) != 0)
                {
                    var next = w.TryTraversePassage();
                    if (next != null)
                    {
                        report.Transitions.Add(w.ChapterName + " -> " + next.ChapterName);
                        if (!next.CanStand(next.PlayerXmm, next.PlayerZmm) || next.GameOver)
                            report.Fail("passage-arrival-is-playable", start, seed, tick, next, "arrived from '" + w.ChapterName + "'");
                        w = next; guard = false;
                        Verify(start, seed, tick, w, maps, report);
                    }
                }
            }
            catch (Exception e)
            {
                report.Fail("no-exception", start, seed, tick, w, e.GetType().Name + ": " + e.Message);
                w = Open(save, seed, maps);
                continue;
            }
            report.AreaTicks[w.ChapterName] = (report.AreaTicks.TryGetValue(w.ChapterName, out int t) ? t : 0) + 1;
            if (tick % CheckEvery == 0) Verify(start, seed, tick, w, maps, report);
        }
    }

    private static long Dist(long dx, long dz) => dx * dx + dz * dz;

    private static void Verify(string start, ulong seed, int tick, ArenaSimulation w, JourneyMapCatalog maps, Report report)
    {
        report.Checks++;
        if (!w.GameOver && !w.CanStand(w.PlayerXmm, w.PlayerZmm)) report.Fail("hero-on-walkable-ground", start, seed, tick, w, "the hero stands where nobody can stand");
        foreach (var m in w.Monsters)
            if (!m.IsDead && (Math.Abs(m.Xmm) > 10000000 || Math.Abs(m.Zmm) > 10000000 || m.Health < 0 || m.Health > m.MaxHealth))
                report.Fail("creatures-stay-in-the-world", start, seed, tick, w, "creature " + m.Id + " at " + m.Xmm + "/" + m.Zmm + " health " + m.Health + "/" + m.MaxHealth);
        string save;
        try { save = w.SaveHealthCheckpoint(); }
        catch (Exception e) { report.Fail("checkpoint-reads-back", start, seed, tick, w, "saving threw " + e.GetType().Name + ": " + e.Message); return; }
        if (!CharacterProgression.TryLoad(save, maps, out var p) || p.StableHash != w.Progression.StableHash)
        {
            // ARE_SWEEP_DUMP=<folder> keeps the refused checkpoint for diagnosis.
            string dump = Environment.GetEnvironmentVariable("ARE_SWEEP_DUMP");
            if (!string.IsNullOrEmpty(dump)) File.WriteAllText(Path.Combine(dump, start + "-" + seed + "-" + tick + ".save"), save);
            report.Fail("checkpoint-reads-back", start, seed, tick, w, "the game would refuse its own checkpoint (" + save.Substring(0, 4) + ", " + save.Length + " chars)"); return;
        }
        var r = new ArenaSimulation(p.HealthCheckpointSeedOr(seed), p, p.UnlockedCryptDepth, LootCatalog.Version2, maps);
        if (!r.ResumeHealthCheckpoint()) { report.Fail("reload-resumes", start, seed, tick, w, "the reloaded world refuses the health checkpoint"); return; }
        if (!r.GameOver && !r.CanStand(r.PlayerXmm, r.PlayerZmm))
            report.Fail("reloaded-hero-on-walkable-ground", start, seed, tick, w, "after the reload the hero stands at " + r.PlayerXmm + "/" + r.PlayerZmm + " in '" + r.ChapterName + "'");
    }
}
