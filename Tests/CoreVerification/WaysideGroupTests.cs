using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Small groups on the ways (owner decision of 10 December 2026, "Kleine Gruppen auch aber Dorf Städte bleiben sicher"): the
/// Aschestraße, the mill and the old storehouse each hold two groups, one of three and one of two, an elite leading each. They
/// stand clear of every story site and passage; the village and the towns stay without enemies.
/// </summary>
internal static class WaysideGroupTests
{
    /// <summary>Story sites per act (clue and seal points; the road's hunter, bear and bandage; the mill's shortcut, shelter and
    /// house) and the arrival points from south and north.</summary>
    private static readonly (long x, long z)[] Common = { (-4000, -2000), (-4000, 5000), (0, 15000), (0, 18000) };
    private static (long x, long z)[] Sites(int act) => act == 3
        ? Common.Concat(new[] { (HunterEncounter.HunterX, HunterEncounter.HunterZ), (1500L, 7000L), (ArenaSimulation.AshRoadBandageXmm, ArenaSimulation.AshRoadBandageZmm) }).ToArray()
        : act == 4 ? Common.Concat(new[] { (ArenaSimulation.MillShortcutXmm, ArenaSimulation.MillShortcutZmm), (-10500L, 2900L), (-2500L, 2900L), (-10500L, 7200L), (-2500L, 7200L), (10500L, 5000L) }).ToArray()
        : Common;
    private static readonly (long x, long z)[] Arrivals = { (0, ArenaSimulation.ReturnPassageZmm), (0, -23000), (0, -21000), (0, 21000) };

    private static ArenaSimulation Act(int act)
    {
        var p = CharacterProgression.CreateEntryProfile();
        for (int i = 0; i < (act == 3 ? 1 : 4); i++) p.DiscoverHungerClue();
        if (act >= 4) p.ChooseHungerSupply(HungerChoice.Protect);
        p.TravelHunger(act, false);
        // The seal decided (a consistent investigated state): the way to the crypt is open.
        if (act == 5) { p.Investigation.Active = true; p.Investigation.Clues = 7; p.Investigation.Approach = SealApproach.Investigated; p.Investigation.TraceFound = true; }
        return new ArenaSimulation(123, p, BigInteger.One, LootCatalog.Version1);
    }

    private static bool IsWayside(MonsterState m) => m.Id >= ArenaSimulation.WaysideFirstId && m.Id < ArenaSimulation.WaysideFirstId + 300;
    private static long Distance2(long ax, long az, long bx, long bz) => FixedMath.Square(ax - bx) + FixedMath.Square(az - bz);

    public static void Run(Action<bool, string> require)
    {
        bool groups = true, clear = true, stand = true, again = true, quiet = true;
        foreach (int act in new[] { 3, 4, 5 })
        {
            var w = Act(act);
            var ms = w.Monsters.Where(IsWayside).ToArray();
            // Two clusters (members within 3.2 m of each other): sizes 3 and 2, one elite (Kind 1) leading each.
            var clusters = new List<List<MonsterState>>();
            foreach (var m in ms)
            {
                var home = clusters.FirstOrDefault(c => c.Any(o => Distance2(o.Xmm, o.Zmm, m.Xmm, m.Zmm) < FixedMath.Square(3200)));
                if (home == null) clusters.Add(new List<MonsterState> { m }); else home.Add(m);
            }
            bool ok = ms.Length == 5 && clusters.Count == 2 && clusters.Select(c => c.Count).OrderBy(n => n).SequenceEqual(new[] { 2, 3 }) &&
                      clusters.All(c => c.Count(m => m.Kind == 1) == 1 && c.All(m => m.Kind == 0 || m.Kind == 1)) && ms.All(m => m.Health == m.MaxHealth && m.MaxHealth > 0);
            if (!ok) Console.WriteLine("WAYSIDE act " + act + " monsters " + ms.Length + " clusters " + string.Join("/", clusters.Select(c => c.Count)));
            groups &= ok;
            foreach (var m in ms)
            {
                stand &= w.CanStand(m.Xmm, m.Zmm);
                long siteClearance = act == 5 ? 6000 : 10000;   // the storehouse is 24 m wide
                clear &= Sites(act).All(s => Distance2(m.Xmm, m.Zmm, s.x, s.z) >= FixedMath.Square(siteClearance)) && Arrivals.All(s => Distance2(m.Xmm, m.Zmm, s.x, s.z) >= FixedMath.Square(12000));
                // On the open road and mill floor they wait beyond an enemy's notice of the walking line (x = 0) and every site.
                if (act != 5) quiet &= Math.Abs(m.Xmm) >= MonsterTactics.AggroMm && Sites(act).All(s => Distance2(m.Xmm, m.Zmm, s.x, s.z) >= FixedMath.Square(MonsterTactics.AggroMm));
            }
            // They are not saved: a reload brings the same groups back, whole.
            if (!CharacterProgression.TryLoad(w.Progression.SaveString(), out var p)) { Console.WriteLine("WAYSIDE act " + act + " save refused"); again = false; continue; }
            var r = new ArenaSimulation(123, p, BigInteger.One, LootCatalog.Version1).Monsters.Where(IsWayside).ToArray();
            again &= r.Length == ms.Length && r.Zip(ms, (a, b) => a.Id == b.Id && a.Kind == b.Kind && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth).All(x => x);
        }
        require(groups, "wayside-road-mill-storehouse-hold-two-small-groups");
        require(stand && clear, "wayside-groups-stand-clear-of-story-sites-and-arrivals");
        require(again, "wayside-groups-return-the-same-after-a-reload");
        require(quiet, "wayside-road-and-mill-groups-wait-beyond-notice-of-the-story-path");

        // The checkpoint: untouched groups write nothing; a wounded and a fallen member come back exactly; a new visit is fresh.
        var mill = Act(4); string untouched = mill.Progression.SaveString();
        var hurt = mill.Monsters.Where(IsWayside).ToArray();
        hurt[0].Health -= 100; hurt[1].Health = 0; hurt[1].LootGranted = true;
        string wounded = mill.Progression.SaveString();
        bool loaded = CharacterProgression.TryLoad(wounded, out var back);
        bool kept = loaded && !untouched.Contains("wayside.v1=") && wounded.Contains("wayside.v1=") && back.SaveString() == wounded;
        if (kept)
        {
            var r = new ArenaSimulation(123, back, BigInteger.One, LootCatalog.Version1).Monsters.Where(IsWayside).ToArray();
            kept = r[0].Health == hurt[0].Health && r[1].IsDead && r[1].LootGranted && r[2].Health == r[2].MaxHealth;
            back.TravelHunger(3, true); back.TravelHunger(4, false);
            kept &= new ArenaSimulation(123, back, BigInteger.One, LootCatalog.Version1).Monsters.Where(IsWayside).All(m => m.Health == m.MaxHealth) && !back.SaveString().Contains("wayside.v1=");
        }
        require(kept, "wayside-checkpoint-keeps-wounds-and-a-new-visit-is-fresh");

        // The storehouse is quiet while its seal is undecided (the investigation walks through it).
        var p5 = CharacterProgression.CreateEntryProfile(); for (int i = 0; i < 4; i++) p5.DiscoverHungerClue(); p5.ChooseHungerSupply(HungerChoice.Protect); p5.TravelHunger(5, false);
        require(p5.Investigation.Approach == SealApproach.Undecided && !new ArenaSimulation(123, p5, BigInteger.One, LootCatalog.Version1).Monsters.Any(IsWayside),
            "wayside-storehouse-quiet-until-its-seal-is-decided");

        // The village and the towns stay safe.
        var village = new ArenaSimulation(123, VillageFixture(), BigInteger.One, LootCatalog.Version1);
        var station = AschenzollTests.Station();
        require(village.Monsters.Count == 0 && station.Monsters.Count == 0, "wayside-village-and-aschenzoll-stay-safe");
        // Revision 8: a wayside group saved while it swings (a knight 26 ticks of cooldown, a ghoul 24) loads with its warnings.
        CombatV2Tests.MidSwingSaveLoads(require, "wayside", Act(3), save => CharacterProgression.TryLoad(save, out var q) ?
            new ArenaSimulation(123, q, BigInteger.One, LootCatalog.Version1) : null, IsWayside);
    }

    private static CharacterProgression VillageFixture()
    {
        var p = CharacterProgression.CreateEntryProfile(); p.TravelHunger(2, false);
        return p;
    }
}
