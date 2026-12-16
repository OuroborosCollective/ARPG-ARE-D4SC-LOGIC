using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>
/// Owner order 2026-12-14: every chapter from the start crypt to the furthest reachable level, checked by play. A seeded
/// player walks to enemies, people, lanterns, loot and story sites, strikes, dodges, guards, drinks, picks up, talks, helps,
/// robs, trades, rests, dies and takes every passage, with the maps the game loads. Every command is one the runtime sends
/// to the Core. Every few ticks the rules the runtime itself enforces are checked: the checkpoint it would write reads back
/// (else the game shows "SPIELSTAND-PRÜFUNG FEHLGESCHLAGEN"), the reloaded world accepts its health checkpoint, hero,
/// creatures and people stand on walkable ground, loot lies within reach (loot on the ground closes every way out), the
/// texts the screen shows can be read, a defeat restarts into a playable world, and the same seed plays the same game.
/// Now and then the app is "closed": play continues from the reloaded checkpoint.
/// It found the refused checkpoints after a wayside kill and after a lantern rest on its first day.
/// </summary>
internal static class ChapterSweepTests
{
    internal const int TicksPerRun = 1500, CheckEvery = 6;
    internal static readonly ulong[] Seeds = { 11, 71, 123 };
    internal static readonly string[] Rules =
    {
        "no-exception", "checkpoint-reads-back", "reload-resumes", "passage-checkpoint-reads-back", "passage-arrival-is-playable",
        "defeat-checkpoint-reads-back", "defeat-restart-is-playable", "hero-on-walkable-ground", "reloaded-hero-on-walkable-ground",
        "hero-is-not-walled-in", "hero-health-in-range", "creatures-stay-in-the-world", "creatures-on-walkable-ground",
        "people-on-walkable-ground", "loot-lies-within-reach", "screen-texts-can-be-read", "replay-is-deterministic",
    };

    private sealed class Rng
    {
        private ulong _s;
        public Rng(ulong seed) { _s = seed * 2685821657736338717UL + 1442695040888963407UL; if (_s == 0) _s = 1; }
        public int Next(int n) { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return (int)((_s >> 33) % (ulong)n); }
        public T Any<T>() where T : struct { var values = (T[])Enum.GetValues(typeof(T)); return values[Next(values.Length)]; }
    }

    internal sealed class Report
    {
        public readonly List<string> Findings = new List<string>();
        public readonly SortedDictionary<string, int> AreaTicks = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public readonly SortedSet<string> Transitions = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary>What the player really did: accepted commands by kind.</summary>
        public readonly SortedDictionary<string, int> Did = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public int Checks, Kills, Pickups, Deaths, Reopened, Accepted;
        /// <summary>What the player did last; it is written into a finding.</summary>
        public string Context = "";
        public void Note(string what, bool accepted) { if (!accepted) return; Accepted++; Context = what; Did[what] = (Did.TryGetValue(what, out int n) ? n : 0) + 1; }
        public void Fail(string rule, string start, ulong seed, int tick, ArenaSimulation w, string detail)
        {
            // One finding per rule and start is enough to act on; the rest would repeat it.
            string key = rule + "|" + start;
            if (Findings.Any(f => f.StartsWith(key + "|", StringComparison.Ordinal))) return;
            Findings.Add(key + "|seed " + seed + " tick " + tick + " area '" + w.ChapterName + "' act " + w.Progression.EntryAct +
                         " hero " + w.PlayerXmm + "/" + w.PlayerZmm + " hp " + w.PlayerHealth + (Context.Length == 0 ? "" : " after " + Context) + " | " + detail);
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

    /// <summary>The app's cold start: load, build the world from the checkpoint's seed, resume the health checkpoint.</summary>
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
            fixture.UseCombatV2();                 // every new game plays combat v2
            fixture.Crafting.RefillFlaskAtRest();  // and starts with its flask filled
            string save = fixture.SaveString();
            var first = Open(save, Seeds[0], maps);
            check(first != null, "sweep-" + start.Name + "-start-opens-with-the-game-maps");
            if (first == null) continue;
            foreach (ulong seed in Seeds.Concat(SoakSeeds()))
            {
                ulong end = Sweep(start.Name, save, seed, maps, report);
                // The first seed is played twice: the same commands must lead to the same world.
                if (seed == Seeds[0] && Sweep(start.Name, save, seed, maps, new Report()) != end)
                    report.Fail("replay-is-deterministic", start.Name, seed, TicksPerRun, first, "the second play of the same seed ended in another world");
            }
        }
        foreach (string f in report.Findings) Console.WriteLine("SWEEP-FINDING " + f);
        foreach (var a in report.AreaTicks) Console.WriteLine("SWEEP-AREA " + a.Value + " ticks in '" + a.Key + "'");
        Console.WriteLine("SWEEP-DID " + string.Join(", ", report.Did.Select(d => d.Key + " " + d.Value)));
        Console.WriteLine("SWEEP-TOTAL checks " + report.Checks + " kills " + report.Kills + " pickups " + report.Pickups + " deaths " + report.Deaths +
                          " reopened " + report.Reopened + " transitions " + string.Join(", ", report.Transitions));
        foreach (string rule in Rules)
            foreach (var start in Starts(maps))
                check(!report.Findings.Any(f => f.StartsWith(rule + "|" + start.Name + "|", StringComparison.Ordinal)), "sweep-" + start.Name + "-" + rule);
        check(report.Checks > 2000 && report.Kills > 0 && report.Pickups > 0 && report.Deaths > 0 && report.Reopened > 0 && report.Transitions.Count >= 6,
            "sweep-really-played-fought-looted-died-reopened-and-travelled");
        check(report.Did.ContainsKey("lantern-light") && report.Did.ContainsKey("lantern-rest") && report.Did.ContainsKey("flask") &&
              report.Did.Keys.Any(k => k.StartsWith("npc-", StringComparison.Ordinal)) && report.Did.Keys.Any(k => k.StartsWith("story-", StringComparison.Ordinal)),
            "sweep-really-rested-drank-met-people-and-followed-the-story");
        // Open beta 2026-12-16: the checkpoints the sweep reaches, damaged on purpose (chaos engineering for saves).
        SaveChaosTests.Run(check, maps);
    }

    /// <summary>A long soak before a release: ASHEN_SWEEP_SOAK=n plays n more seeds (default none, so CI stays quick).</summary>
    private static IEnumerable<ulong> SoakSeeds()
    {
        int n = int.TryParse(Environment.GetEnvironmentVariable("ASHEN_SWEEP_SOAK"), out int v) && v > 0 ? Math.Min(v, 500) : 0;
        for (int i = 0; i < n; i++) yield return 1000UL + (ulong)i * 7919UL;
    }

    private static long Dist(long dx, long dz) => Math.Abs(dx) + Math.Abs(dz);

    /// <summary>Sets the hero down at a spot (tests only; the game moves him by walking).</summary>
    internal static void Place(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }

    /// <summary>A place worth walking to: the lantern, a person, loot, a story site, a relic, the teacher, the hunter.</summary>
    private static (long x, long z)? Goal(ArenaSimulation w, Rng rng, out HungerAction? wish, out int person)
    {
        long x, z; wish = null; person = -1;
        switch (rng.Next(7))
        {
            case 0: return w.TryGetCheckpointLanternAnchor(out x, out z) ? (x, z) : ((long, long)?)null;
            case 1: if (w.Npcs.Count == 0) return null; var n = w.Npcs[rng.Next(w.Npcs.Count)]; person = n.Id; return (n.Xmm, n.Zmm);
            case 2:
                if (w.GroundLoot.Count != 0) return (w.GroundLoot[0].Xmm, w.GroundLoot[0].Zmm);
                if (w.Progression.Supplies.Ground.Count != 0) return (w.Progression.Supplies.Ground[0].Xmm, w.Progression.Supplies.Ground[0].Zmm);
                return null;
            // The Core names a site's place even while the hero is too far away to use it.
            case 3: { var action = rng.Any<HungerAction>(); w.TryGetWorldStorySite(action, out x, out z, out _); if (x == 0 && z == 0) return null; wish = action; return (x, z); }
            case 4: return w.TryGetRegionalRelicSource(out RegionalRelic _, out x, out z) ? (x, z) : ((long, long)?)null;
            case 5: return w.TryGetOrselTeachingSpot(out x, out z) ? (x, z) : ((long, long)?)null;
            default: return w.Progression.EntryAct == 3 ? (HunterEncounter.HunterX, HunterEncounter.HunterZ) : ((long, long)?)null;
        }
    }

    /// <summary>One command a player can give besides fighting: each is one the runtime sends to the Core (the Core has more
    /// public doors, but the game opens only these). The mill shortcut comes back as the new world.</summary>
    private static ArenaSimulation Act(ArenaSimulation w, Rng rng, Report did)
    {
        switch (rng.Next(28))
        {
            case 0: case 1:
            {
                // He lights every lantern; he rests when hurt, and now and then without need.
                bool lit = w.CheckpointLanternLit;
                if (!lit || w.PlayerHealth < w.MaxPlayerHealth || rng.Next(8) == 0) did.Note(lit ? "lantern-rest" : "lantern-light", w.UseCheckpointLantern().Accepted);
                break;
            }
            case 2: case 3: case 4: case 5:
            {
                var npc = w.NearestNpc(); var action = rng.Any<NpcAction>();
                if (npc != null) did.Note("npc-" + action, w.InteractNpc(npc.Id, action).Accepted);
                break;
            }
            case 6: case 7: case 8: { var action = rng.Any<HungerAction>(); did.Note("story-" + action, w.ActOnHunger(action).Accepted); break; }
            case 9: { bool rob = rng.Next(4) == 0; did.Note(rob ? "hunter-rob" : "hunter-talk", w.InteractHunter(rob).Accepted); break; }
            case 10: did.Note("vase", w.BreakWorldVase(rng.Next(12)).Accepted); break;
            case 11: did.Note("trace", w.ReadWorldTrace(rng.Next(12)).Accepted); break;
            case 12: if (w.TryGetClaimableRegionalRelic(out var relic)) did.Note("relic-claim", w.ClaimWorldRelic(relic).Accepted); break;
            case 13: did.Note("room", rng.Next(2) == 0 ? w.TryEnterPlace() : w.TryLeavePlace()); break;
            case 14: did.Note("serach-meeting", w.RecordSerachMeeting()); break;
            case 15: did.Note("serach-chapel", w.TryOpenChildChapel()); break;
            case 16: did.Note("serach-grave", w.TryReadSerachNorthGrave()); break;
            case 17: did.Note("memorial", w.TryReadMemorial()); break;
            case 18: did.Note("serach-trade", w.TryBuyFromSerach(rng.Any<SerachWare>())); break;
            case 19: did.Note("serach-ember", w.TryTakeSerachEmber(rng.Any<SerachSite>(), rng.Any<SerachEmberChoice>())); break;
            case 20:
                switch (rng.Next(3))
                {
                    case 0: did.Note("serach-talk", w.TryAnswerSerach(rng.Any<SerachLine>(), rng.Any<SerachAnswer>(), out _)); break;
                    case 1: did.Note("serach-quest", w.TryAnswerSerachQuest(rng.Any<SerachQuestLine>(), rng.Any<SerachQuestAnswer>(), out _)); break;
                    default: did.Note("serach-lore", w.TryAnswerSerachLore(rng.Any<SerachLoreLine>(), rng.Any<SerachLoreAnswer>(), out _)); break;
                }
                break;
            case 21:
                switch (rng.Next(3))
                {
                    case 0: did.Note("companion-recruit", w.RecruitHunter().Accepted); break;
                    case 1: did.Note("companion-feed", w.FeedCompanion().Accepted); break;
                    default: did.Note("companion-dismiss", w.DismissCompanion().Accepted); break;
                }
                break;
            case 22: did.Note("camp", (rng.Next(3) == 0 ? w.TakeCampRation() : w.DonateCampRation()).Accepted); break;
            case 23: { var good = rng.Any<VillageGood>(); did.Note("village-give", (rng.Next(2) == 0 ? w.GiveToVillage(good, 1) : w.GiveToSite(good)).Accepted); break; }
            case 24:
                switch (rng.Next(3))
                {
                    case 0: did.Note("orsel-help", w.HelpOrsel(rng.Any<HealingCoursePath>()).Accepted); break;
                    case 1: did.Note("orsel-learn", w.LearnWundschluss().Accepted); break;
                    default: did.Note("wundschluss", w.CastWundschluss().Activated); break;
                }
                break;
            case 25:
            {
                var items = w.Progression.Items;
                switch (rng.Next(6))
                {
                    case 0: if (items.Count != 0) did.Note("equip-weapon", w.TryEquipWeapon(items[rng.Next(items.Count)].KillOrdinal)); break;
                    case 1: did.Note("unequip-weapon", w.TryUnequipWeapon(rng.Next(2) == 0)); break;
                    case 2: did.Note("pauldron", w.TrySetFieldPauldronEquipped(rng.Next(2) == 0)); break;
                    case 3: if (items.Count != 0) did.Note("companion-weapon", w.TryEquipCompanionWeapon(items[rng.Next(items.Count)].KillOrdinal)); break;
                    case 4: did.Note("companion-unequip", w.TryUnequipCompanionWeapon(rng.Next(2) == 0)); break;
                    default: did.Note("relic-wear", w.TrySetRegionalRelicEquipped(rng.Any<RegionalRelic>(), rng.Next(2) == 0)); break;
                }
                break;
            }
            case 26:
                switch (rng.Next(4))
                {
                    case 0: did.Note("mastery", w.Progression.TrySpendMastery(rng.Any<MasteryPath>())); break;
                    case 1: did.Note("arrival-scene", w.CompleteArrivalScene()); break;
                    case 2: if (w.GroundLoot.Count != 0) did.Note("take-loot", w.TryTakeWorldLoot(w.GroundLoot[rng.Next(w.GroundLoot.Count)])); break;
                    default: { var bags = w.Progression.Supplies.Ground; if (bags.Count != 0) did.Note("take-bag", w.TryTakeWorldSupply(bags[rng.Next(bags.Count)])); break; }
                }
                break;
            default: return w.TryTraverseMillShortcut();
        }
        return null;
    }

    /// <summary>Plays one start with one seed; returns the hash of the world it ended in.</summary>
    internal static ulong Sweep(string start, string save, ulong seed, JourneyMapCatalog maps, Report report, int ticks = TicksPerRun,
        Action<int, ArenaSimulation> visit = null)
    {
        var rng = new Rng(seed * 1000003UL + (ulong)start.Length * 97UL + (ulong)start[0]);
        var w = Open(save, seed, maps);
        long mx = 0, mz = 0; bool guard = false; (long x, long z)? goal = null; HungerAction? wish = null; int person = -1;
        for (int tick = 0; tick < ticks; tick++)
        {
            try
            {
                if (w.GameOver)
                {
                    // The runtime's restart after a defeat: rest at the checkpoint, write and read back the plain checkpoint,
                    // build the world anew from the same progression, let a following companion step back in.
                    report.Deaths++;
                    w.RestAtCheckpoint();
                    if (!CharacterProgression.TryLoad(w.Progression.SaveString(), maps, out var fallen) || fallen.StableHash != w.Progression.StableHash)
                    {
                        report.Fail("defeat-checkpoint-reads-back", start, seed, tick, w, "the checkpoint written at the restart is refused");
                        w = Open(save, seed, maps); continue;
                    }
                    var next = new ArenaSimulation(seed, w.Progression, w.CryptDepth, LootCatalog.Version2, maps);
                    next.RejoinCompanionAfterRestart();
                    if (next.GameOver || !next.CanStand(next.PlayerXmm, next.PlayerZmm))
                        report.Fail("defeat-restart-is-playable", start, seed, tick, next, "restarted from '" + w.ChapterName + "'");
                    w = next; guard = false; goal = null;
                    Verify(start, seed, tick, w, maps, report);
                    continue;
                }
                if (tick % 12 == 0)
                {
                    int pick = rng.Next(10); goal = null; wish = null; person = -1;
                    var foe = w.Monsters.Where(m => !m.IsDead).OrderBy(m => Dist(m.Xmm - w.PlayerXmm, m.Zmm - w.PlayerZmm)).FirstOrDefault();
                    if (pick < 3 && foe != null) goal = (foe.Xmm, foe.Zmm);
                    else if (pick < 6) goal = Goal(w, rng, out wish, out person);
                    if (goal == null)
                    {
                        if (pick < 6) { mx = Math.Sign(-w.PlayerXmm) * 10000; mz = 10000; }        // towards the usual way on
                        else if (pick < 7) { mx = Math.Sign(-w.PlayerXmm) * 10000; mz = -10000; }  // towards the usual way back
                        else if (pick < 8) { mx = 0; mz = 0; }
                        else { mx = (rng.Next(3) - 1) * 10000; mz = (rng.Next(3) - 1) * 10000; }
                    }
                }
                if (goal != null)
                {
                    long dx = goal.Value.x - w.PlayerXmm, dz = goal.Value.z - w.PlayerZmm;
                    mx = Math.Abs(dx) > 400 ? Math.Sign(dx) * 10000 : 0; mz = Math.Abs(dz) > 400 ? Math.Sign(dz) * 10000 : 0;
                    // At the story site he walked to, the hero does what the site is for.
                    if (wish != null && Dist(dx, dz) < 1500) { report.Note("story-" + wish.Value, w.ActOnHunger(wish.Value).Accepted); wish = null; }
                    // The person he walked to is greeted or helped, now and then attacked or robbed.
                    if (person >= 0 && Dist(dx, dz) < 2000)
                    {
                        var action = rng.Next(4) == 0 ? rng.Any<NpcAction>() : rng.Next(2) == 0 ? NpcAction.Greet : NpcAction.Help;
                        report.Note("npc-" + action, w.InteractNpc(person, action).Accepted); person = -1;
                    }
                }
                w.SetMoveInput(mx, mz);
                ArenaSimulation other = null;
                int act = rng.Next(100);
                if (act < 26) w.ActivateSkill(rng.Next(4));
                else if (act < 31) report.Note("dodge", w.StartDodge(mx == 0 && mz == 0 ? 10000 : mx, mz));
                else if (act < 34) { guard = !guard; w.SetGuard(guard); }
                else if (act < 38) { var potion = rng.Next(3) == 0 ? rng.Any<PotionType>() : PotionType.Heal; report.Note(potion == PotionType.Heal ? "flask" : "potion-" + potion, w.DrinkPotion(potion)); }
                else if (act < 48 && w.LootOnGround) { if (w.TryCollectLoot()) report.Pickups++; }
                else if (act < 66)
                    // He tries what is at hand until something answers.
                    for (int tries = 0, before = report.Accepted; tries < 6 && other == null && report.Accepted == before; tries++) other = Act(w, rng, report);
                if (other == null)
                {
                    int alive = w.Monsters.Count(m => !m.IsDead);
                    w.Step();
                    report.Kills += Math.Max(0, alive - w.Monsters.Count(m => !m.IsDead));
                    // The runtime takes a passage as soon as the hero stands at one and nothing lies on the ground.
                    if ((w.Progression.EntryAct >= 2 || w.CryptCleared) && w.AtAnyPassage && !w.LootOnGround && !(w.AtNordwechsel && !w.NordwechselOpen) && rng.Next(3) != 0)
                        other = w.TryTraversePassage();
                }
                if (other != null)
                {
                    report.Transitions.Add(w.ChapterName + " -> " + other.ChapterName);
                    // The runtime commits the new world's checkpoint and reads it back before it shows the new area.
                    if (!CharacterProgression.TryLoad(other.Progression.SaveString(), maps, out var arrived) || arrived.StableHash != other.Progression.StableHash)
                        report.Fail("passage-checkpoint-reads-back", start, seed, tick, other, "arrived from '" + w.ChapterName + "'");
                    if (!other.CanStand(other.PlayerXmm, other.PlayerZmm) || other.GameOver)
                        report.Fail("passage-arrival-is-playable", start, seed, tick, other, "arrived from '" + w.ChapterName + "'");
                    w = other; guard = false; goal = null;
                    Verify(start, seed, tick, w, maps, report);
                }
            }
            catch (Exception e)
            {
                report.Fail("no-exception", start, seed, tick, w, e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim());
                w = Open(save, seed, maps); guard = false; goal = null;
                continue;
            }
            report.AreaTicks[w.ChapterName] = (report.AreaTicks.TryGetValue(w.ChapterName, out int t) ? t : 0) + 1;
            // Other tests may take the world the sweep reached (e.g. its checkpoints for the save chaos test).
            visit?.Invoke(tick, w);
            if (tick % CheckEvery == 0)
            {
                var reloaded = Verify(start, seed, tick, w, maps, report);
                // Now and then the app is closed here: play goes on in the world the checkpoint opens.
                if (reloaded != null && rng.Next(40) == 0) { w = reloaded; guard = false; goal = null; report.Reopened++; }
            }
        }
        return w.ComputeWorldHash() ^ (ulong)w.PlayerXmm * 31UL ^ (ulong)w.PlayerZmm * 131UL ^ (ulong)w.PlayerHealth * 8191UL;
    }

    /// <summary>A walkable spot at the place itself or within the radius around it.</summary>
    private static bool Reach(ArenaSimulation w, long x, long z, long radius)
    {
        if (w.CanStand(x, z)) return true;
        foreach (long r in new[] { radius / 2, radius - 100 })
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    // A diagonal step is shortened so that it stays inside the radius.
                    long step = dx != 0 && dz != 0 ? r * 707 / 1000 : r;
                    if ((dx != 0 || dz != 0) && w.CanStand(x + dx * step, z + dz * step)) return true;
                }
        return false;
    }

    private static bool WalledIn(ArenaSimulation w)
    {
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                if ((dx != 0 || dz != 0) && w.CanStand(w.PlayerXmm + dx * 300, w.PlayerZmm + dz * 300)) return false;
        return true;
    }

    /// <summary>The rules of one moment; returns the world the written checkpoint opens, or null when it does not open.</summary>
    internal static ArenaSimulation Verify(string start, ulong seed, int tick, ArenaSimulation w, JourneyMapCatalog maps, Report report)
    {
        report.Checks++;
        if (w.PlayerHealth < 0 || w.PlayerHealth > w.MaxPlayerHealth) report.Fail("hero-health-in-range", start, seed, tick, w, "health " + w.PlayerHealth + " of " + w.MaxPlayerHealth);
        if (!w.GameOver)
        {
            if (!w.CanStand(w.PlayerXmm, w.PlayerZmm)) report.Fail("hero-on-walkable-ground", start, seed, tick, w, "the hero stands where nobody can stand");
            else if (WalledIn(w)) report.Fail("hero-is-not-walled-in", start, seed, tick, w, "no step in any direction is walkable");
        }
        foreach (var m in w.Monsters)
        {
            if (m.IsDead) continue;
            if (Math.Abs(m.Xmm) > 10000000 || Math.Abs(m.Zmm) > 10000000 || m.Health < 0 || m.Health > m.MaxHealth)
                report.Fail("creatures-stay-in-the-world", start, seed, tick, w, "creature " + m.Id + " at " + m.Xmm + "/" + m.Zmm + " health " + m.Health + "/" + m.MaxHealth);
            else if (!w.CanStand(m.Xmm, m.Zmm))
                report.Fail("creatures-on-walkable-ground", start, seed, tick, w, "creature " + m.Id + " (kind " + m.Kind + ") stands at " + m.Xmm + "/" + m.Zmm);
        }
        foreach (var n in w.Npcs)
            if (n.Memory.Health > 0 && !w.CanStand(n.Xmm, n.Zmm))
                report.Fail("people-on-walkable-ground", start, seed, tick, w, "person " + n.Id + " stands at " + n.Xmm + "/" + n.Zmm);
        foreach (var l in w.GroundLoot)
            if (!Reach(w, l.Xmm, l.Zmm, ArenaSimulation.PickupRadiusMm))
                report.Fail("loot-lies-within-reach", start, seed, tick, w, "loot " + l.Id + " lies at " + l.Xmm + "/" + l.Zmm + ": every way out stays closed");
        foreach (var b in w.Progression.Supplies.Ground)
            if (!Reach(w, b.Xmm, b.Zmm, ArenaSimulation.PickupRadiusMm))
                report.Fail("loot-lies-within-reach", start, seed, tick, w, "bag " + b.Id + " lies at " + b.Xmm + "/" + b.Zmm + ": every way out stays closed");
        try
        {
            string texts = w.ChapterName + w.HungerObjective + w.DungeonObjective + w.JourneyObjective + w.FreightObjective + w.OrselCourseText + w.CampSideTask + w.BearFamilyContext;
            if (string.IsNullOrEmpty(w.ChapterName) || texts.Contains("{0}"))
                report.Fail("screen-texts-can-be-read", start, seed, tick, w, "a screen text is empty or unfinished: " + texts.Substring(0, Math.Min(120, texts.Length)));
        }
        catch (Exception e) { report.Fail("screen-texts-can-be-read", start, seed, tick, w, e.GetType().Name + ": " + e.Message); }
        string save;
        try { save = w.SaveHealthCheckpoint(); }
        catch (Exception e) { report.Fail("checkpoint-reads-back", start, seed, tick, w, "saving threw " + e.GetType().Name + ": " + e.Message); return null; }
        if (!CharacterProgression.TryLoad(save, maps, out var p) || p.StableHash != w.Progression.StableHash)
        {
            // ARE_SWEEP_DUMP=<folder> keeps the refused checkpoint for diagnosis.
            string dump = Environment.GetEnvironmentVariable("ARE_SWEEP_DUMP");
            if (!string.IsNullOrEmpty(dump)) File.WriteAllText(Path.Combine(dump, start + "-" + seed + "-" + tick + ".save"), save);
            report.Fail("checkpoint-reads-back", start, seed, tick, w, "the game would refuse its own checkpoint (" + save.Substring(0, 4) + ", " + save.Length + " chars)");
            return null;
        }
        if (w.GameOver) return null; // a fallen hero's world is opened by the restart, not by this checkpoint
        var r = new ArenaSimulation(p.HealthCheckpointSeedOr(seed), p, p.UnlockedCryptDepth, LootCatalog.Version2, maps);
        if (!r.ResumeHealthCheckpoint()) { report.Fail("reload-resumes", start, seed, tick, w, "the reloaded world refuses the health checkpoint"); return null; }
        if (!r.GameOver && !r.CanStand(r.PlayerXmm, r.PlayerZmm))
        {
            report.Fail("reloaded-hero-on-walkable-ground", start, seed, tick, w, "after the reload the hero stands at " + r.PlayerXmm + "/" + r.PlayerZmm + " in '" + r.ChapterName + "'");
            return null;
        }
        return r;
    }
}
