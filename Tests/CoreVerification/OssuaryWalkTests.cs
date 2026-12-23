using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using AreArpg.Core;

/// <summary>
/// Owner approval 2026-12-05: under the start crypt lies the ossuary (Sarkophaggalerie at -6 m, Reliquienhalle at -12 m), and
/// west of Aschenwacht's forecourt the Totenhain with 48 grave groups. Both only add ground to walk; the six nave pillars of
/// the crypt are the one place that becomes blocked, and no position the game keeps across a reload lies there.
/// </summary>
internal static class OssuaryWalkTests
{
    public static void Run(Action<bool, string> check)
    {
        Heights(check);
        Floor(check);
        Clearance(check);
        Reach(check);
        CryptWalk(check);
        OldGround(check);
        Totenhain(check);
        CourtRoutes(check);
    }

    private static void Heights(Action<bool, string> check)
    {
        Func<long, long> h = ArenaSimulation.OssuaryHeightMm;
        check(h(0) == 0 && h(ArenaSimulation.OssuaryEntryZmm) == 0 && h(-36000) == -3000 && h(-45000) == -6000 && h(-63000) == -6000 &&
            h(-81000) == -6000 && h(-90000) == -9000 && h(-99000) == -12000 && h(-137000) == -12000, "ossuary-two-descents-to-minus-6-and-minus-12-m");
        bool gentle = true, falling = true;
        for (long z = -20000; z > -140000; z -= 250)
        {
            gentle &= h(z) - h(z - 250) <= 84;
            falling &= h(z - 250) <= h(z);
        }
        check(gentle && falling, "ossuary-stairs-fall-one-in-three-and-never-rise");
    }

    private static void Floor(Action<bool, string> check)
    {
        Func<long, long, bool> can = ArenaSimulation.OssuaryCanStand;
        check(can(3400, -36000) && !can(3500, -36000) && can(-3400, -90000) && !can(-3500, -90000), "ossuary-stairs-six-point-eight-m-wide");
        check(can(16500, -60000) && !can(16600, -60000) && can(-16500, -80000) && !can(-17000, -80000), "ossuary-sarkophaggalerie-thirty-three-m-wide");
        check(can(20500, -120000) && !can(20600, -120000) && can(0, -137000) && !can(0, -137100), "ossuary-reliquienhalle-forty-one-m-wide-ends-at-the-west-work");
        // The end walls (art: 1 m thick from |x| 4 m outwards) keep the wanderer's 450 mm off; the 8 m between them stay open.
        check(can(3550, -45200) && !can(3600, -45200) && !can(-16000, -45900) && can(-16000, -45950) &&
            can(-3550, -80500) && !can(-3600, -80500) && !can(16000, -80100) && can(16000, -80050) &&
            can(3550, -99200) && !can(3600, -99200) && !can(-20000, -99900) && can(-20000, -99950) && can(0, -45000) && can(0, -81000) && can(0, -99000),
            "ossuary-hall-end-walls-block-beside-the-stairs");
        int blocked = 0;
        foreach (long station in Stations)
            foreach (long side in new long[] { -1, 1 })
            {
                bool stands = !can(side * 10500, station) && !can(side * 8500, station + 1700) && can(side * 8400, station) &&
                    can(side * 12700, station) && can(side * 10500, station + 1800) && can(side * 10500, station - 1800) && can(0, station);
                if (stands) blocked++;
            }
        check(blocked == 12, "ossuary-twelve-pillar-stations-at-ten-point-five-m");
    }

    /// <summary>
    /// The art of both halls (OssuaryAuthoring.Hall): 2.7 m pillars at |x| 10.5 m, 7, 19 and 31 m beyond each hall's north
    /// wall (z -45 and -99 m); end walls 1 m thick from |x| 4 m to the side walls at z -45, -81, -99 and -138 m.
    /// </summary>
    private static readonly long[] Stations = { -52000, -64000, -76000, -106000, -118000, -130000 };

    private static void Clearance(Action<bool, string> check)
    {
        var boxes = new System.Collections.Generic.List<long[]>(); // centre x, centre z, half extent x, half extent z
        foreach (long station in Stations)
            foreach (long side in new long[] { -1, 1 })
                boxes.Add(new[] { side * 10500, station, 1350L, 1350L });
        foreach (long[] wall in new[] { new long[] { -45000, 17000 }, new long[] { -81000, 17000 }, new long[] { -99000, 21000 }, new long[] { -138000, 21000 } })
            foreach (long side in new long[] { -1, 1 })
                boxes.Add(new[] { side * (4000 + wall[1]) / 2, wall[0], (wall[1] - 4000) / 2, 500L });
        long reach = ArenaSimulation.PlayerRadiusMm * ArenaSimulation.PlayerRadiusMm, closest = long.MaxValue;
        int probes = 0, inside = 0;
        for (long z = -27050; z >= -140000; z -= 50)
            for (long x = -22000; x <= 22000; x += 50)
            {
                if (!ArenaSimulation.OssuaryCanStand(x, z)) continue;
                probes++;
                foreach (long[] b in boxes)
                {
                    long dx = Math.Max(0, Math.Abs(x - b[0]) - b[2]), dz = Math.Max(0, Math.Abs(z - b[1]) - b[3]);
                    long distance = dx * dx + dz * dz;
                    if (distance < closest) closest = distance;
                    if (distance < reach) inside++;
                }
            }
        // Every standable centre on a 50 mm grid keeps 450 mm off all twenty pieces, and the nearest ones touch exactly that.
        check(boxes.Count == 20 && probes > 1000000 && inside == 0 && closest == reach, "ossuary-wanderer-keeps-450-mm-off-every-hall-pillar-and-end-wall");
    }

    private static void Reach(Action<bool, string> check)
    {
        // Flood the crypt's own rules on a 250 mm grid from the middle of the nave.
        var crypt = new ArenaSimulation(305, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        const long MinX = -27000, MinZ = -140000, Step = 250;
        int nx = (int)((27000 - MinX) / Step) + 1, nz = (int)((27000 - MinZ) / Step) + 1;
        Func<long, long, int> index = (x, z) => (int)((z - MinZ) / Step) * nx + (int)((x - MinX) / Step);
        var reached = new bool[nx * nz];
        var queue = new int[nx * nz];
        int head = 0, tail = 0;
        reached[index(0, 0)] = true;
        queue[tail++] = index(0, 0);
        while (head < tail)
        {
            int cell = queue[head++], ix = cell % nx, iz = cell / nx;
            for (int k = 0; k < 4; k++)
            {
                int jx = ix + (k == 0 ? 1 : k == 1 ? -1 : 0), jz = iz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (jx < 0 || jz < 0 || jx >= nx || jz >= nz || reached[jz * nx + jx]) continue;
                if (!crypt.CanStand(MinX + jx * Step, MinZ + jz * Step)) continue;
                reached[jz * nx + jx] = true;
                queue[tail++] = jz * nx + jx;
            }
        }
        int standable = 0, below = 0;
        for (long z = MinZ; z < ArenaSimulation.OssuaryEntryZmm; z += Step)
            for (long x = MinX; x <= 27000; x += Step)
                if (crypt.CanStand(x, z)) { standable++; if (reached[index(x, z)]) below++; }
        check(crypt.CanStand(0, 0) && standable > 40000 && below == standable, "ossuary-every-standable-place-below-is-reachable-from-the-crypt");
        bool stations = true;
        foreach (long station in Stations)
            foreach (long side in new long[] { -1, 1 })
                stations &= reached[index(side * 10500, station + 2000)] && reached[index(side * 10500, station - 2000)] && reached[index(side * 14000, station)];
        check(stations, "ossuary-all-twelve-stations-reachable-on-every-side");
        check(reached[index(0, -36000)] && reached[index(0, -90000)] && reached[index(0, -137000)] && reached[index(-20500, -136000)] &&
            reached[index(20500, -100000)] && reached[index(16500, -46000)] && reached[index(-16500, -80000)], "ossuary-stairs-and-reliquienhalle-reachable-from-the-crypt");
    }

    private static void CryptWalk(Action<bool, string> check)
    {
        var crypt = Cleared(301);
        var twin = Cleared(301);
        check(crypt.ChapterId == 1 && crypt.Progression.EntryAct == 1 && !crypt.InCourt && crypt.CanStand(0, -27250) &&
            crypt.CanStand(0, -60000) && crypt.CanStand(0, -120000) && !crypt.CanStand(5000, -30000), "ossuary-act-one-opens-the-stairs-south-of-the-nave");
        bool down = Walk(crypt, 0, -44500) && Walk(crypt, 0, -62000) && Walk(crypt, 0, -98500) && Walk(crypt, 0, -128000);
        Walk(twin, 0, -44500); Walk(twin, 0, -62000); Walk(twin, 0, -98500); Walk(twin, 0, -128000);
        check(down && crypt.PlayerZmm < -125000 && ArenaSimulation.OssuaryHeightMm(crypt.PlayerZmm) == -12000,
            "ossuary-wanderer-walks-down-to-the-reliquienhalle");
        check(crypt.ComputeWorldHash() == twin.ComputeWorldHash(), "ossuary-walk-deterministic");
        // On foot a station stops the wanderer at its edge.
        bool atStation = Walk(crypt, 0, -118000) && Walk(crypt, 6000, -118000);
        Push(crypt, 10000, 0, 30);
        check(atStation && Math.Abs(crypt.PlayerZmm + 118000) < 600 && crypt.PlayerXmm <= 8400 && crypt.PlayerXmm > 7000, "ossuary-station-blocks-on-foot");
        bool up = Walk(crypt, 0, -118000) && Walk(crypt, 0, -98500) && Walk(crypt, 0, -44500) && Walk(crypt, 0, 0);
        check(up && crypt.CanStand(crypt.PlayerXmm, crypt.PlayerZmm) && ArenaSimulation.OssuaryHeightMm(crypt.PlayerZmm) == 0, "ossuary-way-back-up-into-the-nave");
        // Beside the stair an end wall of the Sarkophaggalerie stops him with his radius short of its face.
        bool atWall = Walk(crypt, 0, -50000) && Walk(crypt, 8000, -50000);
        Push(crypt, 0, 10000, 40);
        check(atWall && crypt.PlayerZmm <= -45950 && crypt.PlayerZmm > -47000 && Math.Abs(crypt.PlayerXmm - 8000) < 600, "ossuary-end-wall-blocks-on-foot");
        // A reload in the crypt resumes where the crypt always starts, never inside the ossuary or on a nave pillar.
        Walk(crypt, 0, -60000);
        var again = new ArenaSimulation(301, LoadOrThrow(crypt.Progression.SaveString()), BigInteger.One, LootCatalog.Version1);
        check(again.Progression.EntryAct == 1 && !again.InCourt && again.PlayerZmm > ArenaSimulation.OssuaryEntryZmm &&
            again.CanStand(again.PlayerXmm, again.PlayerZmm), "ossuary-reload-resumes-on-the-crypt-floor");
    }

    private static void OldGround(Action<bool, string> check)
    {
        var crypt = new ArenaSimulation(302, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        int lost = 0, gained = 0;
        bool onlyPillars = true;
        for (long z = -ArenaSimulation.ArenaLimitMm; z <= ArenaSimulation.ArenaLimitMm; z += 250)
            for (long x = -ArenaSimulation.ArenaLimitMm; x <= ArenaSimulation.ArenaLimitMm; x += 250)
            {
                // The crypt before the ossuary: its bounds and the four vault pillars.
                bool before = true;
                foreach (long px in new long[] { -7000, 7000 })
                    foreach (long pz in new long[] { -7000, 7000 })
                        if ((x - px) * (x - px) + (z - pz) * (z - pz) < (1200 + ArenaSimulation.PlayerRadiusMm) * (1200 + ArenaSimulation.PlayerRadiusMm)) before = false;
                bool now = crypt.CanStand(x, z);
                if (before && !now) { lost++; onlyPillars &= ArenaSimulation.OnNavePillar(x, z); }
                if (now && !before) gained++;
            }
        check(lost == 486 && onlyPillars && gained == 0, "ossuary-nave-loses-only-the-six-pillar-squares");
        check(!crypt.CanStand(15500, 0) && !crypt.CanStand(-15500, 14000) && !crypt.CanStand(15500, -14000) && crypt.CanStand(15500, 7000) &&
            crypt.CanStand(13000, 0) && !crypt.CanStand(7000, 7000), "ossuary-nave-pillars-block-and-vault-pillars-stay");
        check(crypt.CanStand(crypt.PlayerXmm, crypt.PlayerZmm) && crypt.Monsters.All(m => crypt.CanStand(m.Xmm, m.Zmm)) &&
            crypt.CanStand(ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm), "ossuary-crypt-spawns-and-passage-stay-standable");
        var legacy = new ArenaSimulation(42);
        check(legacy.Progression.EntryAct == 0 && !legacy.CanStand(0, -28000) && legacy.CanStand(15500, 0), "ossuary-legacy-arena-unchanged");
        var cleared = Cleared(303);
        HunterEncounterTests.Move(cleared, 0, 24000);
        var court = cleared.TryTraversePassage();
        check(court != null && court.InCourt && !court.CanStand(0, -60000) && court.CanStand(-84000, 3000) && court.CanStand(15500, 0) == CourtLayout.CanStand(15500, 0),
            "ossuary-court-keeps-its-own-ground");
        // What a reload in Aschenwacht can put the wanderer on stays standable.
        check(CourtLayout.CanStand(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm) && CourtLayout.CanStand(CourtLayout.ExitXmm, CourtLayout.ExitZmm) &&
            CourtLayout.CanStand(KilnYard.CourtReturnXmm, KilnYard.CourtReturnZmm) && CourtLore.Traces.All(t => CourtTests.NearestFreeCell(t).Length == 2),
            "ossuary-court-spawn-return-exit-and-traces-stay-standable");
    }

    private static void Totenhain(Action<bool, string> check)
    {
        check(CourtLayout.MinXmm == -127500 && CourtLayout.Columns == 684 && CourtLayout.HeightColumns == 342 && CourtLayout.RowCount == 474,
            "totenhain-court-extends-84-m-west");
        int west = 0, old = 0;
        long steepest = 0;
        for (int row = 0; row < CourtLayout.RowCount; row++)
            for (int column = 0; column < CourtLayout.Columns; column++)
            {
                long x = CourtLayout.MinXmm + column * CourtLayout.CellMm + 125, z = CourtLayout.MinZmm + row * CourtLayout.CellMm + 125;
                bool free = CourtLayout.CanStand(x, z);
                if (free && column < 336) west++;
                if (free && column >= 336) old++;
                if (!free) continue;
                long here = CourtLayout.HeightMm(x, z);
                if (CourtLayout.CanStand(x + CourtLayout.CellMm, z)) steepest = Math.Max(steepest, Math.Abs(here - CourtLayout.HeightMm(x + CourtLayout.CellMm, z)));
                if (CourtLayout.CanStand(x, z + CourtLayout.CellMm)) steepest = Math.Max(steepest, Math.Abs(here - CourtLayout.HeightMm(x, z + CourtLayout.CellMm)));
            }
        // Decoded from both generated tables: the court before had 97,318 free cells; 1,164 were added along the old frame's
        // western edge and at the gate, none on its two raised corners. The garden had 104,667; the owner's pieces of
        // 2026-12-17 (totenhain_ownerstuecke.csv) stand on 2,264 of them and on no cell of the old court.
        check(west == 104667 - 2264 && old == 97318 + 1164, "totenhain-free-cells-102403-west-and-98482-in-the-old-court");
        // The court's own largest step between neighbouring walkable cells is 150 mm; the garden adds no ledge to it.
        check(steepest == 150 && !CourtLayout.CanStand(-43125, -44875) && CourtLayout.HeightMm(-43125, -44875) == 1150 &&
            !CourtLayout.CanStand(-43625, 44875) && CourtLayout.CanStand(-43875, 44875) && CourtLayout.CanStand(-43875, -44875) && CourtLayout.CanStand(-42625, 0),
            "totenhain-meets-the-old-frame-without-a-ledge");
        check(CourtLayout.CanStand(-44250, 3000) && CourtLayout.CanStand(-41500, 3000) && !CourtLayout.CanStand(-41500, 6000) && !CourtLayout.CanStand(-41500, 0),
            "totenhain-west-gate-four-point-three-m-wide");
        check(CourtLayout.CanStand(-84000, 3000) && CourtLayout.CanStand(-84000, -40000) && CourtLayout.CanStand(-124900, 0) && !CourtLayout.CanStand(-125500, 0) &&
            CourtLayout.CanStand(-84000, 44900) && !CourtLayout.CanStand(-84000, 45500) && !CourtLayout.CanStand(-84000, -45500) && !CourtLayout.CanStand(-128000, 0),
            "totenhain-aisle-and-walls");
        check(!CourtLayout.CanStand(-114000, -33000) && !CourtLayout.CanStand(-54000, 37000) && !CourtLayout.CanStand(-84000, 32000) &&
            !CourtLayout.CanStand(-48000, 20000), "totenhain-burial-beds-shrine-and-ash-trees-block");
        string data = Path.Combine(AppContext.BaseDirectory, "Fixtures", "totenhain_grabgruppen.csv");
        var groups = File.ReadAllLines(data).Where(l => l.Length > 0).Select(l => l.Split(',')).ToArray();
        check(groups.Length == 48 && groups.All(g => g.Length == 7 && !CourtLayout.CanStand(Mm(g[1]), Mm(g[2]))), "totenhain-48-public-grave-groups-block");
        check(CourtLayout.HeightMm(-84000, 0) == 0 && CourtLayout.HeightMm(-120000, -40000) == 0 && CourtLayout.HeightMm(-50000, 40000) == 0,
            "totenhain-ground-level");
        foreach (long[] corner in new[] { new long[] { -84000, 3000 }, new long[] { -120000, -42000 }, new long[] { -46000, 42000 }, new long[] { -50000, -43000 } })
            check(CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, corner[0], corner[1]).Length > 0, "totenhain-reachable-from-the-portal-" + corner[0] / 1000 + "-" + corner[1] / 1000);
        OwnerPieces(check);
    }

    // The owner's Meshy pieces in the Totenhain (owner order 2026-12-17, package 1; footprints in
    // Tools/Art/aschenwacht/totenhain_ownerstuecke.csv): each stands where nobody walks through it, and the ways stay open.
    private static void OwnerPieces(Action<bool, string> check)
    {
        long[][] solid =
        {
            new long[] { -46000, 400 }, new long[] { -46000, 5600 },            // the two pillars of the cemetery gate
            new long[] { -120000, 3000 },                                        // the mausoleum at the west end of the procession way
            new long[] { -114000, -600 }, new long[] { -114000, 6600 },         // its two gargoyles
            new long[] { -98000, 43000 }, new long[] { -104000, -40500 }, new long[] { -67000, 31500 },
            new long[] { -94000, 26000 }, new long[] { -74000, -33000 }, new long[] { -94000, -11000 }, new long[] { -74000, 15000 },
            new long[] { -60000, 6500 }, new long[] { -78000, 6500 }, new long[] { -100000, 6500 },      // three lanterns
        };
        check(solid.All(p => !CourtLayout.CanStand(p[0], p[1])), "totenhain-owner-pieces-block-their-ground");
        check(CourtLayout.CanStand(-46000, 3000) && CourtLayout.CanStand(-44250, 3000) && !CourtLayout.CanStand(-46000, 1500) && !CourtLayout.CanStand(-46000, 4500),
            "totenhain-owner-gate-leaves-a-way-between-its-pillars");
        check(CourtLayout.CanStand(-60000, 3000) && CourtLayout.CanStand(-78000, 3000) && CourtLayout.CanStand(-100000, 3000) && CourtLayout.CanStand(-84000, 20000),
            "totenhain-owner-pieces-keep-the-procession-way-and-the-aisle-free");
        check(CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, -115750, 3000).Length > 0, "totenhain-owner-mausoleum-door-reachable-through-the-gate");
        // The cherubs' altar figure in the children's chapel (owner choice 2026-12-17) blocks nothing: the floor right in front
        // of Serach's ember at the altar (the ember itself lies on blocked ground, reached from 0.65 m) stays walkable and reachable.
        long chapelFloorZ = SerachQuestSites.ChildChapelZmm - 650;
        check(CourtLayout.CanStand(SerachQuestSites.ChildChapelXmm, chapelFloorZ) &&
            CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, SerachQuestSites.ChildChapelXmm, chapelFloorZ).Length > 0,
            "totenhain-owner-chapel-cherubs-keep-the-chapel-ember-reachable");
    }

    private static void CourtRoutes(Action<bool, string> check)
    {
        // Cell counts measured on the court before the Totenhain (same breadth-first order): the new ground changes no way.
        long[] escape = CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm);
        check(escape.Length == 2 * 406 && escape[0] == 125 && escape[1] == -36875 && escape[escape.Length - 2] == -5125 && escape[escape.Length - 1] == 59125,
            "totenhain-spawn-to-exit-route-unchanged");
        check(CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm, CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, 2400).Length == 2 * 406 &&
            CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm, AschbeterState.StartXmm, AschbeterState.StartZmm, 2120).Length == 2 * 414 &&
            CourtLayout.Route(CourtLayout.SpawnXmm, CourtLayout.SpawnZmm, 39375, KilnYard.SideGateZmm).Length == 2 * 318 &&
            CourtLayout.Route(KilnYard.CourtReturnXmm, KilnYard.CourtReturnZmm, CourtLayout.ExitXmm, CourtLayout.ExitZmm).Length == 2 * 396,
            "totenhain-aschbeter-side-gate-and-return-routes-unchanged");
        // On foot through the gate to the shrine aisle and back to the bell tower, past the living Aschbeter.
        var crypt = Cleared(304);
        HunterEncounterTests.Move(crypt, 0, 24000);
        var court = crypt.TryTraversePassage();
        bool there = CourtTests.WalkTo(court, -84000, 3000, 1700, 850);
        check(there && !court.GameOver && court.PlayerXmm < -80000, "totenhain-walk-from-the-portal-to-the-shrine-aisle");
        bool back = CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 2400, 1500);
        check(back && !court.GameOver && court.AtWorldPassage, "totenhain-walk-on-to-the-bell-tower-door");
    }

    private static long Mm(string metres) { return (long)Math.Round(double.Parse(metres, CultureInfo.InvariantCulture) * 1000); }

    private static ArenaSimulation Cleared(ulong seed)
    {
        var crypt = new ArenaSimulation(seed, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        foreach (var enemy in crypt.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 1; }
        crypt.ActivateSkill(3);
        while (crypt.LootOnGround) if (!crypt.TryCollectLoot()) throw new Exception("crypt loot out of reach");
        return crypt;
    }

    private static CharacterProgression LoadOrThrow(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("ossuary save refused");
        return p;
    }

    /// <summary>Walk straight, axis by axis as with a stick, letting the rules decide every step; true once within 600 mm.</summary>
    private static bool Walk(ArenaSimulation w, long x, long z, int limit = 600)
    {
        for (int t = 0; t < limit; t++)
        {
            long dx = x - w.PlayerXmm, dz = z - w.PlayerZmm;
            if (Math.Abs(dx) < 600 && Math.Abs(dz) < 600) { w.SetMoveInput(0, 0); return true; }
            w.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000);
            w.Step();
            if (!w.CanStand(w.PlayerXmm, w.PlayerZmm)) return false;
        }
        w.SetMoveInput(0, 0);
        return false;
    }

    private static void Push(ArenaSimulation w, long xbp, long zbp, int ticks)
    {
        for (int t = 0; t < ticks; t++) { w.SetMoveInput(xbp, zbp); w.Step(); }
        w.SetMoveInput(0, 0);
    }
}
