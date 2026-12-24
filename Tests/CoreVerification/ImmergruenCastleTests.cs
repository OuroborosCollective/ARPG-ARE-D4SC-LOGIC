using System;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>
/// The castle of Immergrün as a place of its own (owner decision of 10 December 2026): the city shows the castle's outer
/// walls only; walking in at the castle gate leads into "Burg innen", a journey floor over its own baked map, and its
/// arrival leads back to the gate. The checkpoint holds it in the section "immergruen-castle.v1", written from the first
/// visit on, so older checkpoints stay byte-identical. These tests run on small fixture maps.
/// </summary>
internal static class ImmergruenCastleTests
{
    private const string Section = "immergruen-castle.v1";
    private const long GateX = 8000, GateZ = -8000;

    public static void Run(Action<bool, string> require)
    {
        Published(require);
        var city = FixtureCityWithGate();
        var castle = FixtureCastle();
        var cityLayout = ImmergruenLayout.For(city);
        require(cityLayout.HasGate && cityLayout.GateX == GateX && cityLayout.GateZ == GateZ && !ImmergruenLayout.For(ImmergruenTests.FixtureCity()).HasGate,
            "castle-gate-anchor-comes-from-the-city-map");

        // Without the castle map the gate is scenery, and the castle map needs the city it stands in.
        var cityOnly = JourneyPilotTests.Maps().WithCity(city);
        var plain = EnterCity(cityOnly);
        if (plain == null) { require(false, "castle-fixture-enters-the-city"); return; }
        JourneyPilotTests.Walk(plain, GateX, GateZ, false);
        require(plain.JourneyPassage == 0 && !plain.InImmergruenCastle, "castle-needs-its-map-at-the-gate");
        bool refused = false;
        try { JourneyPilotTests.Maps().WithCastle(castle); } catch (ArgumentException) { refused = true; }
        require(refused, "castle-map-needs-the-city-map");

        var maps = cityOnly.WithCastle(castle);
        RememberAtThrone(maps, require);
        var town = EnterCity(maps);
        if (town == null) { require(false, "castle-fixture-enters-the-city"); return; }
        require(town.JourneyPassage == 0 && !town.InImmergruenCastle && town.CurrentAreaId == 14, "castle-leaves-the-city-arrival-as-it-was");
        string before = town.Progression.SaveString();
        require(ImmergruenTests.SectionValue(town.Progression, Section) == null && !before.Contains(Section), "castle-section-is-absent-before-the-first-visit");

        JourneyPilotTests.Walk(town, GateX, GateZ, false);
        require(town.JourneyPassage == 5 && town.AtJourneyPassage, "castle-gate-opens-at-the-gate-anchor");
        var hall = town.TryTraversePassage();
        Console.WriteLine("CASTLE fixture arrival " + (hall == null ? "refused" : hall.PlayerXmm + "," + hall.PlayerZmm + " area " + hall.CurrentAreaId +
            " passage " + hall.JourneyPassage + " chapter " + hall.ChapterName));
        require(hall != null && hall.InImmergruenCastle && hall.InImmergruen && hall.InJourney && !hall.InJourneyCave && hall.CurrentAreaId == 15 &&
                hall.PresentationLocation == 150 && hall.ChapterName == "Immergrün – Die Burg" && hall.JourneyGeometry is ImmergruenLayout inside &&
                ReferenceEquals(inside.Map, castle) && hall.CanStand(hall.PlayerXmm, hall.PlayerZmm) && Close(hall, 0, -5000) && hall.Monsters.Count == 0,
            "castle-is-entered-at-its-arrival");
        if (hall == null) return;

        // The checkpoint inside the castle.
        string insideSave = hall.Progression.SaveString();
        require(CharacterProgression.TryLoad(insideSave, maps, out var back) && back.SaveString() == insideSave && back.Journey.InCastle && back.Journey.InCity &&
                back.Journey.CastleMapHash == castle.ContentHash && ImmergruenTests.SectionValue(back, Section) != null, "castle-checkpoint-round-trips-inside");
        string token = ImmergruenTests.SectionValue(hall.Progression, Section) ?? "";
        require(token.StartsWith("1,1," + castle.ContentHash.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",", StringComparison.Ordinal),
            "castle-section-holds-version-inside-flag-and-map");

        // The throne is reached on foot, and the arrival leads back to the city gate.
        bool reached = true;
        try { JourneyPilotTests.Walk(hall, 0, 5000, false); JourneyPilotTests.Walk(hall, hall.JourneyGeometry.ReturnX, hall.JourneyGeometry.ReturnZ, false); }
        catch (Exception e) { reached = false; Console.WriteLine("CASTLE walk failed: " + e.Message); }
        require(reached, "castle-throne-is-reached-on-foot-and-back");
        require(hall.JourneyPassage == -1 && hall.AtJourneyPassage, "castle-arrival-is-the-way-out");
        var outside = hall.TryTraversePassage();
        require(outside != null && outside.InImmergruen && !outside.InImmergruenCastle && outside.CurrentAreaId == 14 && outside.JourneyGeometry is ImmergruenLayout streets &&
                ReferenceEquals(streets.Map, city) && Close(outside, GateX, GateZ) && outside.CanStand(outside.PlayerXmm, outside.PlayerZmm),
            "castle-way-out-leads-to-the-city-gate");
        if (outside == null) return;
        string outsideSave = outside.Progression.SaveString();
        require(CharacterProgression.TryLoad(outsideSave, maps, out var remembered) && remembered.SaveString() == outsideSave && !remembered.Journey.InCastle &&
                remembered.Journey.InCity && (ImmergruenTests.SectionValue(remembered, Section) ?? "").StartsWith("1,0,", StringComparison.Ordinal),
            "castle-visit-is-remembered-outside");

        // Forged sections are refused; another bake or a missing map lets the load pass as written and settles it afterwards.
        require(!CharacterProgression.TryLoad(ImmergruenTests.Reseal(insideSave, Section, ImmergruenTests.Field(token, 0, "2")), maps, out _), "castle-unknown-section-version-refused");
        require(!CharacterProgression.TryLoad(ImmergruenTests.Reseal(insideSave, Section, ImmergruenTests.Field(token, 1, "01")), maps, out _), "castle-noncanonical-inside-flag-refused");
        require(!CharacterProgression.TryLoad(ImmergruenTests.Reseal(insideSave, Section, ImmergruenTests.Field(token, 1, "2")), maps, out _), "castle-forged-inside-flag-refused");
        JourneyPilotTests.Walk(outside, outside.JourneyGeometry.ReturnX, outside.JourneyGeometry.ReturnZ, false);
        var road = outside.TryTraversePassage();
        require(road != null && !road.InImmergruen && !road.InImmergruenCastle, "castle-fixture-returns-to-the-road");
        if (road != null)
            require(!CharacterProgression.TryLoad(ImmergruenTests.Reseal(road.Progression.SaveString(), Section, token), maps, out _), "castle-inside-flag-needs-the-hero-in-the-city");
        require(CharacterProgression.TryLoad(insideSave, cityOnly, out var noCastle) && noCastle.Journey.InCity && !noCastle.Journey.InCastle,
            "castle-checkpoint-without-the-castle-map-wakes-in-the-city");
        var rebuiltCastle = FixtureCastle(3);
        require(CharacterProgression.TryLoad(insideSave, cityOnly.WithCastle(rebuiltCastle), out var rebuilt) && rebuilt.Journey.InCastle &&
                rebuilt.Journey.CastleMapHash == rebuiltCastle.ContentHash, "castle-checkpoint-over-another-bake-wakes-at-the-new-arrival");

        // Torschluss: the castle gate follows the city gate (shut at night without the licence); inside the castle nobody is
        // sent away, the bells ask again once the hero steps out into the streets.
        var evening = EnterCity(maps);
        if (evening == null) { require(false, "castle-fixture-enters-the-city"); return; }
        JourneyPilotTests.Walk(evening, GateX, GateZ, false);
        ulong day = evening.Progression.Social.Forge.ProcessedTicks / WorldSkyClock.TicksPerDay;
        ImmergruenTests.SetClock(evening, day, VillageEconomyRules.NightStart);
        require(evening.ImmergruenNight && evening.ImmergruenCurfew && evening.JourneyPassage == 0, "castle-gate-is-shut-at-night-without-the-licence");
        ImmergruenTests.SetClock(evening, day + 1, 0);   // the next morning: the clock never runs backwards
        var guest = evening.TryTraversePassage();
        if (guest == null) { require(false, "castle-fixture-enters-the-castle-by-day"); return; }
        JourneyPilotTests.Walk(guest, guest.JourneyGeometry.ReturnX, guest.JourneyGeometry.ReturnZ, false);
        ImmergruenTests.SetClock(guest, day + 1, VillageEconomyRules.NightStart);
        require(guest.ImmergruenNight && !guest.ImmergruenCurfew && guest.CurfewActions().Length == 0 && guest.JourneyPassage == -1, "castle-holds-no-curfew-inside-and-lets-him-out");
        var late = guest.TryTraversePassage();
        require(late != null && !late.InImmergruenCastle && late.ImmergruenNight && late.ImmergruenCurfew && late.CurfewActions().Length > 0, "castle-curfew-waits-in-the-streets");
    }

    private static void RememberAtThrone(JourneyMapCatalog maps, Action<bool, string> require)
    {
        var road = JourneyPilotTests.Enter(maps);
        ImmergruenTests.ToTheRoadsEnd(road);
        require(!road.TryFollowSerachLead(SerachLead.Schlot), "vey-road-does-not-invent-the-book");
        // Seed the earlier court visit; the actual reading is exercised in SerachLoreTests.
        road.Progression.Social.EnableForge();
        var forge = road.Progression.Social.Forge;
        forge.Archive.Append(AshenCrypt.MemoryForge.MemoryKind.Visit, "player", "player", forge.ProcessedTicks,
            SerachLore.TopicImportance, true, "ashen.vey.chronicle", new AshenCrypt.MemoryForge.RelationshipChange());
        require(road.TryFollowSerachLead(SerachLead.Schlot) && road.Progression.HeroMemory == HeroMemoryState.Fragmented,
            "vey-road-remembers-place-only");
        var town = road.TryTraversePassage();
        JourneyPilotTests.Walk(town, GateX, GateZ, false);
        require(town.TryFollowSerachLead(SerachLead.Voice) && town.Progression.HeroMemory == HeroMemoryState.Fragmented &&
            !town.TryFollowSerachLead(SerachLead.Throne), "vey-voice-does-not-reveal-the-king");
        var hall = town.TryTraversePassage();
        require(!hall.TryFollowSerachLead(SerachLead.Throne), "vey-arrival-is-not-the-throne");
        JourneyPilotTests.Walk(hall, 0, 2500, false);
        require(hall.TryFollowSerachLead(SerachLead.Throne) && hall.Progression.HeroMemory == HeroMemoryState.Awakening &&
            !hall.TryFollowSerachLead(SerachLead.Throne), "vey-throne-requires-the-ordered-chain");
    }

    private static ArenaSimulation EnterCity(JourneyMapCatalog maps)
    {
        var road = JourneyPilotTests.Enter(maps);
        ImmergruenTests.ToTheRoadsEnd(road);
        return road.TryTraversePassage();
    }

    private static bool Close(ArenaSimulation w, long x, long z) => Math.Abs(w.PlayerXmm - x) <= 3000 && Math.Abs(w.PlayerZmm - z) <= 3000;

    /// <summary>A 32 m square of open half-metre cells with the arrival in the south and the castle gate 9 m north-east of it.</summary>
/// <summary>The published private hall, where installed: pinned hash, its anchors, and the way from the door to the throne.</summary>
    private static void Published(Action<bool, string> require)
    {
        const string path = "Assets/Resources/ARE/JourneyMaps/ImmergruenBurg.bytes";
        if (!System.IO.File.Exists(path)) { Console.WriteLine("IMMERGRUEN castle map absent (private, gitignored); fixture castle only"); return; }
        var map = ForgedWorldMap.FromBytes(System.IO.File.ReadAllBytes(path));
        Console.WriteLine("IMMERGRUEN castle map " + map.ContentHash.ToString("X16") + "; anchors and walking run");
        require(ImmergruenCastle.IsPublished(map), "immergruen-castle-published-map-has-the-pinned-hash");
        if (!ImmergruenCastle.IsPublished(map)) return;
        var hall = ImmergruenLayout.For(map);
        var throne = map.FindPoi("throne");
        require(hall.Size == 64 && hall.CellMm == 500 && throne != null && hall.CanStand(hall.ReturnX, hall.ReturnZ), "immergruen-castle-published-map-is-the-32-metre-hall");
        if (throne == null) return;
        // The hero walks up the nave to the steps of the throne; the seat itself is the king's.
        bool nave = true;
        for (long z = hall.ReturnZ; z <= throne.Zmm - 2500; z += 250) nave &= hall.CanStand(0, z);
        require(nave, "immergruen-castle-nave-leads-from-the-door-to-the-throne");
        require(hall.CanStand(throne.Xmm, throne.Zmm) && !hall.CanStand(throne.Xmm, throne.Zmm - 1000) && !hall.CanStand(throne.Xmm + 1000, throne.Zmm) && !hall.CanStand(throne.Xmm - 1000, throne.Zmm),
            "immergruen-castle-throne-is-the-kings-seat");
        require(JourneyPilotTests.Maps().WithCity(FixtureCityWithGate()).WithCastle(map).Castle == map, "immergruen-castle-published-map-joins-the-catalog");
    }

    internal static ForgedWorldMap FixtureCityWithGate()
    {
        const int nodes = 65, cells = 64;
        var heights = new int[nodes * nodes];
        for (int z = 0; z < nodes; z++) for (int x = 0; x < nodes; x++) heights[z * nodes + x] = x * 3 + z * 11;
        var walk = new bool[cells * cells];
        for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++) walk[z * cells + x] = x >= 2 && z >= 2 && x < cells - 2 && z < cells - 2;
        return new ForgedWorldMap(-16000, -16000, 500, nodes, nodes, heights, walk, null, new[]
        {
            new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 0, -12000, 3000, "exit"),
            new ForgedPoiRecord("gate", ForgedPoiKind.Landmark, GateX, GateZ, 3000, "gate")
        });
    }

    /// <summary>A hall of 16 m: the arrival in the south, the throne in the north. The shift changes the heights only (another bake).</summary>
    internal static ForgedWorldMap FixtureCastle(int shift = 0)
    {
        const int nodes = 33, cells = 32;
        var heights = new int[nodes * nodes];
        for (int z = 0; z < nodes; z++) for (int x = 0; x < nodes; x++) heights[z * nodes + x] = shift + x * 2 + z * 3;
        var walk = new bool[cells * cells];
        for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++) walk[z * cells + x] = x >= 1 && z >= 1 && x < cells - 1 && z < cells - 1;
        return new ForgedWorldMap(-8000, -8000, 500, nodes, nodes, heights, walk, null, new[]
        {
            new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 0, -5000, 3000, "exit"),
            new ForgedPoiRecord("throne", ForgedPoiKind.Landmark, 0, 5000, 2000, "throne")
        });
    }
}
