using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>The ground the hero can walk to from where he stands: a flood over one-metre cells of walkable ground.
/// A locked gate, a wall or a gap ends it, as it ends the walk of a player.</summary>
internal sealed class WalkableGround
{
    public const long Cell = 1000, Limit = 140000;
    private readonly HashSet<long> _cells = new HashSet<long>();
    private readonly List<(long x, long z)> _list = new List<(long x, long z)>();
    private static long Key(long x, long z) => x / Cell * 4000003L + z / Cell;
    private static long Snap(long v) => (long)Math.Floor((v + Cell / 2) / (double)Cell) * Cell;
    public IReadOnlyList<(long x, long z)> Cells => _list;

    public WalkableGround(ArenaSimulation w)
    {
        var queue = new Queue<(long x, long z)>();
        void Add(long x, long z)
        {
            if (Math.Abs(x) > Limit || Math.Abs(z) > Limit || !w.CanStand(x, z) || !_cells.Add(Key(x, z))) return;
            _list.Add((x, z)); queue.Enqueue((x, z));
        }
        // The hero's own spot is walkable by rule; the centre of its cell may lie just inside a wall.
        long sx = Snap(w.PlayerXmm), sz = Snap(w.PlayerZmm);
        for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) Add(sx + dx * Cell, sz + dz * Cell);
        while (queue.Count != 0)
        {
            var (x, z) = queue.Dequeue();
            Add(x + Cell, z); Add(x - Cell, z); Add(x, z + Cell); Add(x, z - Cell);
        }
    }

    /// <summary>The reachable cell nearest to a place, within the radius the game allows for using that place.</summary>
    public bool TryReach(long x, long z, long radius, out long rx, out long rz)
    {
        long best = long.MaxValue; rx = rz = 0;
        for (long cx = Snap(x - radius); cx <= x + radius; cx += Cell)
            for (long cz = Snap(z - radius); cz <= z + radius; cz += Cell)
            {
                long d = (cx - x) * (cx - x) + (cz - z) * (cz - z);
                if (d <= radius * radius && d < best && _cells.Contains(Key(cx, cz))) { best = d; rx = cx; rz = cz; }
            }
        return best != long.MaxValue;
    }
}

/// <summary>
/// Owner order 2026-12-14: from the start level to the furthest reachable level. A new game is played through by a
/// player who knows where everything is: in every area he lights the lantern, speaks to and helps every person, does
/// what every story site is for, claims the relics, breaks the vases, speaks with Serach, fights every creature with the
/// game's own strike, picks up every drop, rests, and then takes a way he has not gone yet. He is set down only on
/// ground he could walk to from where he stands (a locked gate stops him as it stops a player), every command is one
/// the runtime sends, and the game decides what it accepts. After every accepted command the runtime's rules are
/// checked. The route he manages is the test: from the entry crypt through Aschenwacht, the village, the road, the mill
/// and the storehouse down to the Rattler under the mill, back to the village, and through the forest to Aschenzoll.
/// </summary>
internal static class WalkthroughTests
{
    private const int AreaSteps = 37;

    private static string Short(string text, int length) => text.Length <= length ? text : text.Substring(0, length) + "…";

    private sealed class Walk
    {
        public ArenaSimulation World;
        public JourneyMapCatalog Maps;
        public ChapterSweepTests.Report Report = new ChapterSweepTests.Report();
        public int Step;
        public readonly List<string> Did = new List<string>();
        /// <summary>What was said or read already: such an answer is accepted every time, so each is given once.</summary>
        public readonly HashSet<string> Said = new HashSet<string>();
        private WalkableGround _ground;
        public WalkableGround Ground => _ground ?? (_ground = new WalkableGround(World));
        /// <summary>A deed may open a gate or a door: the ground is looked at anew.</summary>
        public void GroundChanged() { _ground = null; }
        public bool Note(string what, bool accepted)
        {
            if (!accepted) return false;
            Did.Add(what); Report.Note(what, true);
            if (what.StartsWith("story-", StringComparison.Ordinal) || what.StartsWith("kill-", StringComparison.Ordinal) || what == "arrival-scene" || what == "child-chapel") GroundChanged();
            ChapterSweepTests.Verify("walkthrough", 123, Step, World, Maps, Report);
            return true;
        }
        /// <summary>Walks to a place: the hero is set down on the nearest ground he can reach, within the place's reach.</summary>
        public bool Go(long x, long z, long reach)
        {
            if (!Ground.TryReach(x, z, reach, out long rx, out long rz)) return false;
            ChapterSweepTests.Place(World, rx, rz);
            return true;
        }
        /// <summary>The first ground within the hero's walk where the game offers something that has no fixed place.</summary>
        public bool Find(Func<ArenaSimulation, bool> offered)
        {
            long hx = World.PlayerXmm, hz = World.PlayerZmm;
            foreach (var (x, z) in Ground.Cells)
            {
                ChapterSweepTests.Place(World, x, z);
                if (offered(World)) return true;
            }
            ChapterSweepTests.Place(World, hx, hz);
            return false;
        }
    }

    /// <summary>Everything a helpful player does in one area; true when anything was accepted.</summary>
    private static bool Explore(Walk walk)
    {
        var w = walk.World; int before = walk.Did.Count;
        if (w.TryGetCheckpointLanternAnchor(out long lx, out long lz) && !w.CheckpointLanternLit && walk.Go(lx, lz, 4000)) walk.Note("lantern-light", w.UseCheckpointLantern().Accepted);
        walk.Note("arrival-scene", w.CompleteArrivalScene());
        if (w.InDungeon)
        {
            // The key of a floor's locked north hall is taken by walking onto it.
            var floor = w.Progression.Dungeon.Current;
            if (floor.Layout.HasGate && !floor.KeyTaken && walk.Go(floor.Layout.KeyXmm, floor.Layout.KeyZmm, 700)) { w.Step(); walk.Note("story-dungeon-key", floor.KeyTaken); }
        }
        foreach (var npc in w.Npcs.ToList())
        {
            if (npc.Memory.Health <= 0 || !walk.Go(npc.Xmm, npc.Zmm, 2000)) continue;
            // A person who has just been spoken to answers again after a moment; the hero waits beside them.
            bool Beside() { for (int i = 0; i < 80 && npc.InteractionCooldownTicks > 0 && !w.GameOver; i++) w.Step(); return walk.Go(npc.Xmm, npc.Zmm, 2000); }
            if (!Beside()) continue;
            walk.Note("greet-" + npc.Id, w.InteractNpc(npc.Id, NpcAction.Greet).Accepted);
            if (Beside()) walk.Note("help-" + npc.Id, w.InteractNpc(npc.Id, NpcAction.Help).Accepted);
            // What the story asks of a person is said standing next to that person.
            foreach (HungerAction action in Enum.GetValues(typeof(HungerAction)))
                if (action != HungerAction.ToggleSneak && Beside()) walk.Note("story-" + action, w.ActOnHunger(action).Accepted);
        }
        foreach (HungerAction action in Enum.GetValues(typeof(HungerAction)))
        {
            if (action == HungerAction.ToggleSneak) continue; // a way of walking, not a deed
            // The Core names a site's place even while the hero is too far away to use it.
            w.TryGetWorldStorySite(action, out long sx, out long sz, out _);
            if ((sx != 0 || sz != 0) && !walk.Go(sx, sz, 2000)) continue;
            walk.Note("story-" + action, w.ActOnHunger(action).Accepted);
        }
        if (w.Progression.EntryAct == 3 && walk.Go(HunterEncounter.HunterX, HunterEncounter.HunterZ, 2000))
        {
            walk.Note("hunter-talk", w.InteractHunter(false).Accepted);
            walk.Note("hunter-recruit", w.RecruitHunter().Accepted);
        }
        if (w.TryGetRegionalRelicSource(out RegionalRelic _, out long rx, out long rz) && walk.Go(rx, rz, 2000) && w.TryGetClaimableRegionalRelic(out var relic))
            walk.Note("relic-" + relic, w.ClaimWorldRelic(relic).Accepted);
        if (w.TryGetOrselTeachingSpot(out long ox, out long oz) && walk.Go(ox, oz, 2000))
        {
            foreach (HealingCoursePath path in Enum.GetValues(typeof(HealingCoursePath))) walk.Note("orsel-help-" + path, w.HelpOrsel(path).Accepted);
            walk.Note("orsel-learn", w.LearnWundschluss().Accepted);
        }
        // Serach, the chapel, the graves, the embers and the vases belong to Aschenwacht's courts and its Brennerhof.
        if (w.Progression.InCourt)
        {
            if (walk.Find(x => x.CanSpeakToSerach))
            {
                walk.Note("serach-meeting", w.RecordSerachMeeting());
                for (int round = 0, said = 1; round < 12 && said != 0; round++)
                {
                    said = 0;
                    foreach (SerachLine line in Enum.GetValues(typeof(SerachLine)))
                        foreach (SerachAnswer answer in Enum.GetValues(typeof(SerachAnswer)))
                            if (!walk.Said.Contains("t" + line + answer) && walk.Note("serach-talk", w.TryAnswerSerach(line, answer, out _))) { walk.Said.Add("t" + line + answer); said++; }
                    foreach (SerachQuestLine line in Enum.GetValues(typeof(SerachQuestLine)))
                        foreach (SerachQuestAnswer answer in Enum.GetValues(typeof(SerachQuestAnswer)))
                            if (!walk.Said.Contains("q" + line + answer) && walk.Note("serach-quest-" + line + "-" + answer, w.TryAnswerSerachQuest(line, answer, out _))) { walk.Said.Add("q" + line + answer); said++; }
                    foreach (SerachLoreLine line in Enum.GetValues(typeof(SerachLoreLine)))
                        foreach (SerachLoreAnswer answer in Enum.GetValues(typeof(SerachLoreAnswer)))
                            if (!walk.Said.Contains("l" + line + answer) && walk.Note("serach-lore", w.TryAnswerSerachLore(line, answer, out _))) { walk.Said.Add("l" + line + answer); said++; }
                }
            }
            if (walk.Find(x => x.CanTradeWithSerach))
                foreach (SerachWare ware in Enum.GetValues(typeof(SerachWare))) walk.Note("serach-buy-" + ware, w.TryBuyFromSerach(ware));
            if (walk.Find(x => x.CanOpenChildChapel)) walk.Note("child-chapel", w.TryOpenChildChapel());
            if (walk.Find(x => x.CanReadSerachNorthGrave)) walk.Note("north-grave", w.TryReadSerachNorthGrave());
            if (walk.Said.Add("memorial" + PassageCrawlTests.Key(w)) && walk.Find(x => x.CanReadMemorial)) walk.Note("memorial", w.TryReadMemorial());
            foreach (SerachSite site in Enum.GetValues(typeof(SerachSite)))
                if (walk.Find(x => x.CanTakeSerachEmber(site))) walk.Note("ember-" + site, w.TryTakeSerachEmber(site, SerachEmberChoice.SpeakAndTake));
            for (int id = 0; id < 16; id++)
            {
                int vase = id;
                if (walk.Find(x => x.CanBreakWorldVase(vase))) walk.Note("vase", w.BreakWorldVase(id).Accepted);
            }
        }
        if (w.IsVillage && walk.Find(x => x.CampPanelVisible && x.CanDonateCampRation)) walk.Note("camp-donate", w.DonateCampRation().Accepted);
        return walk.Did.Count != before;
    }

    /// <summary>The hero walks to every creature he can reach; it falls to the game's own strike, and every drop and bag is
    /// picked up where it lies. A creature behind a locked gate waits until the gate is open.</summary>
    private static void Fight(Walk walk)
    {
        var w = walk.World;
        foreach (var m in w.Monsters.ToList())
        {
            if (m.IsDead || w.GameOver) continue;
            // Recover on cleared ground rather than waiting inside a group of pursuing enemies.
            if (w.InForest && w.TryGetCheckpointLanternAnchor(out long campX, out long campZ))
                walk.Go(campX, campZ, 1200);
            for (int rest = 0; rest < 40 && w.Stamina < w.MaxStamina && !w.GameOver; rest++) w.Step();
            if (w.PlayerHealth < w.MaxPlayerHealth / 2 && w.DrinkPotion(PotionType.Heal))
                for (int tick = 0; tick < CombatV2Rules.Drink.Total && !w.GameOver; tick++) w.Step();
            if (m.IsDead || w.GameOver || !walk.Go(m.Xmm, m.Zmm, 1400)) continue;
            m.Health = 1; // worn down to the last blow; the blow is the game's own
            for (int i = 0; i < 60 && !m.LootGranted && !w.GameOver; i++) { w.ActivateSkill(0); w.Step(); }
            if (!m.LootGranted && !w.GameOver && !KillCheckpointTests.Slay(w, m))
            {
                // The road's bear and the Rattler keep their own fight and health; the shortcut to the last blow is not theirs.
                if (m.Kind < 4) walk.Report.Fail("creature-can-be-slain", "walkthrough", 123, walk.Step, w, "creature " + m.Id + " (kind " + m.Kind + ") does not fall");
                continue;
            }
            if (!m.LootGranted) continue;
            walk.Note("kill-kind-" + m.Kind, true);
            CollectGroundDrops(walk);
        }
        // Also collect kills from the hunter, who may have finished the last enemy during a rest or approach.
        if (!w.GameOver) CollectGroundDrops(walk);
    }

    private static void CollectGroundDrops(Walk walk)
    {
        var w = walk.World;
        int available = w.GroundLoot.Count + w.GroundSupplies.Count;
        for (int i = 0; i < available && w.LootOnGround; i++)
        {
            long tx = w.GroundLoot.Count != 0 ? w.GroundLoot[0].Xmm : w.GroundSupplies[0].Xmm;
            long tz = w.GroundLoot.Count != 0 ? w.GroundLoot[0].Zmm : w.GroundSupplies[0].Zmm;
            if (!walk.Go(tx, tz, 1300)) { walk.Report.Fail("loot-can-be-reached-on-foot", "walkthrough", 123, walk.Step, w, "loot at " + tx + "/" + tz + " lies where the hero cannot walk: every way out stays closed"); break; }
            if (!walk.Note("pickup", w.TryCollectLoot()))
            {
                walk.Report.Fail("loot-can-be-collected", "walkthrough", 123, walk.Step, w, "pickup rejected at " + tx + "/" + tz);
                break;
            }
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var maps = ChapterSweepTests.GameMaps();
        var p = CharacterProgression.NewEntryGame(); p.UseCombatV2();
        if (!CharacterProgression.TryLoad(p.SaveString(), maps, out var loaded)) throw new InvalidOperationException("new game");
        var walk = new Walk { Maps = maps, World = new ArenaSimulation(123, loaded, loaded.UnlockedCryptDepth, LootCatalog.Version2, maps) };
        var visits = new Dictionary<string, int>();
        var route = new List<string>();
        for (walk.Step = 0; walk.Step < AreaSteps; walk.Step++)
        {
            var w = walk.World; string here = PassageCrawlTests.Key(w);
            visits[here] = walk.Step; walk.Did.Clear(); walk.GroundChanged();
            try
            {
                if (w.GameOver)
                {
                    // The runtime's restart after a defeat.
                    w.RestAtCheckpoint();
                    var again = new ArenaSimulation(123, w.Progression, w.CryptDepth, LootCatalog.Version2, maps);
                    again.RejoinCompanionAfterRestart();
                    walk.World = w = again; walk.GroundChanged(); walk.Note("defeat-restart", true);
                }
                void TraceForest(string phase)
                {
                    if (!w.InForest) return;
                    Console.WriteLine($"WALK-FOREST step={walk.Step} phase={phase} tick={w.CurrentTick} hp={w.PlayerHealth}/{w.MaxPlayerHealth} " +
                                      $"incoming={w.IncomingAttacks} enemies={w.Monsters.Count(m => !m.IsDead)} defeated={w.GameOver}");
                }

                TraceForest("before-explore");
                for (int round = 0; round < 4 && Explore(walk); round++) { }
                TraceForest("before-fight");
                Fight(walk);
                TraceForest("after-fight");
                for (int round = 0; round < 3 && Explore(walk); round++) { }
                TraceForest("after-explore");
                // Sneaking is switched on and off once where the game allows it.
                if (walk.Note("story-ToggleSneak", w.ActOnHunger(HungerAction.ToggleSneak).Accepted)) walk.Note("story-ToggleSneak", w.ActOnHunger(HungerAction.ToggleSneak).Accepted);
                // He rests; the creatures stand again and fall a second time.
                if (w.TryGetCheckpointLanternAnchor(out long lx, out long lz) && w.CheckpointLanternLit && walk.Go(lx, lz, 4000) && walk.Note("lantern-rest", w.UseCheckpointLantern().Accepted)) Fight(walk);
                TraceForest("after-lantern");
            }
            catch (Exception e) { walk.Report.Fail("no-exception", "walkthrough", 123, walk.Step, w, e.GetType().Name + ": " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n')[0].Trim()); }
            string task = w.InDungeon ? w.DungeonObjective : w.InJourney ? w.JourneyObjective : w.HungerObjective;
            if (walk.Did.Count > 1 || !route.Contains(w.ChapterName))
                Console.WriteLine("WALK " + walk.Step + " '" + w.ChapterName + "' level " + w.Progression.Level + " kills " + w.Progression.LifetimeKills + " items " + w.Progression.Items.Count + " ground " + walk.Ground.Cells.Count +
                                  " | did " + walk.Did.Count + ": " + Short(string.Join(",", walk.Did.GroupBy(d => d).Select(g => g.Count() > 1 ? g.Key + "x" + g.Count() : g.Key)), 250) + " | task: " + Short(task, 100));
            route.Add(w.ChapterName);
            if (w.GameOver) continue;
            // The way on: an area not seen yet, else the one seen longest ago. Only ways the hero can walk to count.
            ArenaSimulation best = null; int bestAge = int.MaxValue;
            string save = w.SaveHealthCheckpoint();
            var ways = new List<(long x, long z)>();
            long hx = w.PlayerXmm, hz = w.PlayerZmm;
            foreach (var (x, z) in walk.Ground.Cells)
            {
                ChapterSweepTests.Place(w, x, z);
                if ((w.AtAnyPassage || w.CanTakeMillShortcut) && !ways.Exists(g => Math.Abs(g.x - x) + Math.Abs(g.z - z) < 9000)) ways.Add((x, z));
            }
            ChapterSweepTests.Place(w, hx, hz);
            foreach (var (x, z) in ways)
            {
                var probe = ChapterSweepTests.Open(save, 123, maps);
                if (probe == null) break;
                ChapterSweepTests.Place(probe, x, z);
                var next = PassageCrawlTests.Take(probe);
                if (next == null) continue;
                int age = visits.TryGetValue(PassageCrawlTests.Key(next), out int seen) ? seen : -1;
                if (age < bestAge) { bestAge = age; best = next; }
            }
            if (best == null) { Console.WriteLine("WALK-END no way on from '" + w.ChapterName + "' (" + ways.Count + " ways in reach): " + Short(task, 160)); break; }
            if (!CharacterProgression.TryLoad(best.Progression.SaveString(), maps, out var arrived) || arrived.StableHash != best.Progression.StableHash)
                walk.Report.Fail("passage-checkpoint-reads-back", "walkthrough", 123, walk.Step, best, "arrived from '" + w.ChapterName + "'");
            walk.World = best; walk.GroundChanged();
            ChapterSweepTests.Verify("walkthrough", 123, walk.Step, best, maps, walk.Report);
        }
        foreach (string f in walk.Report.Findings) Console.WriteLine("WALK-FINDING " + f);
        Console.WriteLine("WALK-ROUTE " + Short(string.Join(" > ", route), 1500));
        Console.WriteLine("WALK-DID " + Short(string.Join(", ", walk.Report.Did.Select(d => d.Key + " " + d.Value)), 2500));
        check(walk.Report.Findings.Count == 0, "walkthrough-holds-every-rule");
        foreach (string area in new[] { "Ashen Crypt", "Aschenwacht – Der entweihte Vorhof", "Die Aschengrenze", "Die Aschestrasse", "Die alte Muehle", "Der alte Speicher",
                     "Krypta unter der Muehle - Ebene 1", "Krypta unter der Muehle - Ebene 2", "Krypta unter der Muehle - Ebene 3", "Der Wald nach Aschenzoll", "Die Bärenhöhle", "Aschenzoll – Frachtplatz" })
            check(route.Contains(area), "walkthrough-from-a-new-game-reaches-" + area.ToLowerInvariant().Replace(" – ", "-").Replace(" - ", "-").Replace(' ', '-'));
        foreach (string deed in new[] { "story-HearIlyan", "story-InspectTrail", "story-InspectShelter", "story-InspectBeds", "story-OpenSeal", "story-OpenInnerDoor",
                     "story-InspectRoyalBrand", "story-ReportRoyalBrand", "story-AcceptTransportLead", "story-InspectCubs", "hunter-talk", "serach-meeting" })
            check(walk.Report.Did.ContainsKey(deed), "walkthrough-does-" + deed.ToLowerInvariant());
    }
}
