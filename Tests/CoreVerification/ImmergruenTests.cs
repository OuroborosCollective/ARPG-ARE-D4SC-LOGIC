using System;
using System.IO;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;

/// <summary>
/// Immergrün (owner order of 9 December 2026): the city at the end of the long road, reached from the onward anchor of
/// the journey route. The city is a journey floor of its own over a baked half-metre map; the checkpoint keeps the route
/// as its base and holds the city in the section "immergruen.v1". The published map is private; these tests run on a
/// small fixture map, and on the published one where it is installed.
/// </summary>
internal static class ImmergruenTests
{
    private const string PublishedPath = "Assets/Resources/ARE/JourneyMaps/Immergruen.bytes";
    private const string Section = "immergruen.v1";
    private const string GateSection = "immergruen-gate.v1";

    internal static string SectionValue(CharacterProgression p, string name) => p != null && p.TryGetSection(name, out string v) ? v : null;

    public static void Run(Action<bool, string> require)
    {
        var city = FixtureCity();
        var layout = ImmergruenLayout.For(city);
        bool cellsMatch = layout.Size == 64 && layout.CellMm == 500;
        for (int z = 0; z < 64 && cellsMatch; z++) for (int x = 0; x < 64; x++) cellsMatch &= layout.IsFloor(x, z) == city.IsWalkableCell(x, z);
        require(cellsMatch && layout.Centre(0) == -15750 && layout.CanStand(0, -12000) && !layout.CanStand(0, 0) &&
                layout.HeightMm(4000, -12000) == city.HeightMm(4000, -12000) && layout.ReturnX == 0 && layout.ReturnZ == -12000 && layout.MonsterCount == 0,
            "immergruen-layout-follows-the-baked-map");
        require(ReferenceEquals(layout, ImmergruenLayout.For(city)), "immergruen-layout-is-built-once-per-map");
        // The bake blocks every half-metre cell that anything touches, so walls are already widened by up to a cell. The
        // hero's circle is therefore checked with a smaller radius here (30 cm): he fits between four pillars set one cell
        // apart diagonally, as on the keep's narrow diagonal stairs. A lane one metre wide carries him, half a metre does not.
        require(layout.CanStand(6750, 4750) && !layout.CanStand(6250, 4250) && !layout.CanStand(6450, 4750 - 300), "immergruen-hero-fits-between-four-pillars");
        require(layout.CanStand(-10000, 12000) && layout.CanStand(-10000, 12250) && !layout.CanStand(-10500, 12000), "immergruen-one-metre-lane-carries-the-hero");
        require(!layout.CanStand(-5750, 12000) && !layout.CanStand(-5750, 12250), "immergruen-half-metre-gap-stays-shut");
        bool refused = false;
        try { ImmergruenLayout.For(new ForgedWorldMap(-16000, -16000, 500, 65, 65, new int[65 * 65], Enumerable.Repeat(true, 64 * 64).ToArray(), null, null)); }
        catch (ArgumentException) { refused = true; }
        require(refused, "immergruen-map-without-an-arrival-is-refused");

        // Without the city map the road's end stays what it was: no passage.
        var plainMaps = JourneyPilotTests.Maps();
        var plain = JourneyPilotTests.Enter(plainMaps);
        ToTheRoadsEnd(plain);
        require(plain.JourneyPassage == 0 && !plain.InImmergruen, "immergruen-needs-its-map-for-the-long-road");

        var maps = plainMaps.WithCity(city);
        var road = JourneyPilotTests.Enter(maps);
        require(road.JourneyPassage == 0, "immergruen-road-starts-at-the-onward-anchor-only");
        ToTheRoadsEnd(road);
        long routeX = road.JourneyGeometry.ForwardX, routeZ = road.JourneyGeometry.ForwardZ;
        require(road.JourneyPassage == 4 && road.AtJourneyPassage, "immergruen-long-road-opens-at-the-onward-anchor");
        string before = road.Progression.SaveString();
        var town = road.TryTraversePassage();
        Console.WriteLine("IMMERGRUEN fixture arrival " + (town == null ? "refused" : town.PlayerXmm + "," + town.PlayerZmm + " area " + town.CurrentAreaId + " location " + town.PresentationLocation +
            " passage " + town.JourneyPassage + " stand " + town.CanStand(town.PlayerXmm, town.PlayerZmm) + " monsters " + town.Monsters.Count + " chapter " + town.ChapterName));
        require(town != null && town.InImmergruen && town.InJourney && !town.InJourneyCave && town.CurrentAreaId == 14 && town.PresentationLocation == 140 &&
                town.ChapterName == "Immergrün" && town.JourneyGeometry is ImmergruenLayout && town.CanStand(town.PlayerXmm, town.PlayerZmm) &&
                Math.Abs(town.PlayerXmm) + Math.Abs(town.PlayerZmm + 12000) <= 3000 && town.JourneyPassage == 0 && town.Monsters.Count == 0,
            "immergruen-arrival-stands-beside-the-road-in-the-city");
        if (town == null) return;
        require(road.Progression.SaveString() == before, "immergruen-travel-leaves-the-old-world-untouched");
        require(town.CheckpointLanternAreaId == 17 && town.TryGetCheckpointLanternAnchor(out long lx, out long lz) && lx == 0 && lz == -12000 &&
                town.JourneyObjective.Contains("Immergrün"), "immergruen-has-its-own-lantern-and-objective");

        // The checkpoint: the route stays the base, the city lives in its section, byte for byte.
        string saved = town.Progression.SaveString();
        bool loaded = CharacterProgression.TryLoad(saved, maps, out var again);
        require(loaded && saved.StartsWith("AC22|", StringComparison.Ordinal) && again.SaveString() == saved &&
                again.Journey.InCity && again.Journey.Location == 1 && again.Journey.City.Visited, "immergruen-checkpoint-round-trips");
        if (!loaded) return;
        var resumed = new ArenaSimulation(71, again, 1, LootCatalog.Version1, maps);
        require(resumed.InImmergruen && resumed.PlayerXmm == town.PlayerXmm && resumed.PlayerZmm == town.PlayerZmm &&
                resumed.ComputeWorldHash() == new ArenaSimulation(71, Load(saved, maps), 1, LootCatalog.Version1, maps).ComputeWorldHash(),
            "immergruen-resumes-where-the-hero-stood");

        // Real walking: around the wall to the market, never through it.
        JourneyPilotTests.Walk(resumed, 0, 9000, false);
        require(resumed.PlayerZmm > 8000 && resumed.CanStand(resumed.PlayerXmm, resumed.PlayerZmm), "immergruen-streets-carry-the-hero-around-the-wall");
        resumed.SetMoveInput(0, -10000);
        for (int i = 0; i < 60; i++) resumed.Step();
        resumed.SetMoveInput(0, 0);
        require(resumed.PlayerZmm > 1000, "immergruen-walls-stop-the-hero");
        string walked = resumed.Progression.SaveString();
        require(CharacterProgression.TryLoad(walked, maps, out var walkedBack) && walkedBack.SaveString() == walked, "immergruen-walked-checkpoint-round-trips");
        // The checkpoint written after walking holds where he stands now, not where the save before it left him (review of PR #295).
        if (walkedBack != null)
        {
            var afterWalk = new ArenaSimulation(71, walkedBack, 1, LootCatalog.Version1, maps);
            require(afterWalk.PlayerXmm == resumed.PlayerXmm && afterWalk.PlayerZmm == resumed.PlayerZmm && afterWalk.CurrentTick == resumed.CurrentTick,
                "immergruen-checkpoint-holds-the-place-he-walked-to");
        }

        // One stride (62 cm) is longer than a half-metre cell: in the city the hero moves in quarter strides, so he slides
        // into a one-metre lane he approaches at an angle instead of drifting past it.
        Teleport(resumed, -10600, 11300);
        resumed.SetMoveInput(10000, 10000);
        for (int i = 0; i < 12; i++) resumed.Step();
        resumed.SetMoveInput(0, 0);
        require(resumed.PlayerZmm > 12800 && resumed.PlayerXmm > -10300 && resumed.PlayerXmm < 0 && resumed.CanStand(resumed.PlayerXmm, resumed.PlayerZmm),
            "immergruen-hero-slides-into-a-narrow-lane");
        // The same under combat v2, whose movement has its own step (review of PR #295).
        var v2 = new ArenaSimulation(71, Load(resumed.Progression.SaveString(), maps), 1, LootCatalog.Version1, maps);
        v2.Progression.UseCombatV2();
        Teleport(v2, -10600, 11300);
        v2.SetMoveInput(10000, 10000);
        for (int i = 0; i < 12; i++) v2.Step();
        v2.SetMoveInput(0, 0);
        require(v2.CombatV2 && v2.PlayerZmm > 12800 && v2.PlayerXmm > -10300 && v2.PlayerXmm < 0 && v2.CanStand(v2.PlayerXmm, v2.PlayerZmm),
            "immergruen-hero-slides-into-a-narrow-lane-under-combat-v2");
        Teleport(resumed, 0, 9000);
        // A checkpoint written between two ticks captures the hero first, like the route and the caves in the base save.
        var between = Load(resumed.Progression.SaveString(), maps);
        require(between.Journey.City.Token() == resumed.Progression.Journey.City.Token() &&
                new ArenaSimulation(71, between, 1, LootCatalog.Version1, maps).PlayerZmm == 9000, "immergruen-section-captures-the-hero-before-it-is-written");

        // Defeat brings him back to the arrival, as on every journey floor.
        resumed.RestartJourneyPlayer();
        require(resumed.InImmergruen && Math.Abs(resumed.PlayerXmm) + Math.Abs(resumed.PlayerZmm + 12000) <= 3000, "immergruen-restart-returns-to-the-arrival");

        // The way back: the arrival is the passage, and it leads to the road's end, not to Aschenzoll.
        JourneyPilotTests.Walk(resumed, 0, -12000, false);
        require(resumed.JourneyPassage == -1, "immergruen-arrival-is-the-way-back");
        var back = resumed.TryTraversePassage();
        require(back != null && back.InJourney && !back.InImmergruen && back.CurrentAreaId == 11 && back.JourneyGeometry is JourneyRouteLayout &&
                Math.Abs(back.PlayerXmm - routeX) + Math.Abs(back.PlayerZmm - routeZ) <= 3000 && back.JourneyPassage == 0,
            "immergruen-way-back-ends-at-the-road");
        if (back == null) return;
        string outside = back.Progression.SaveString();
        require(CharacterProgression.TryLoad(outside, maps, out var outsideBack) && outsideBack.SaveString() == outside && !outsideBack.Journey.InCity &&
                outsideBack.Journey.City != null && outsideBack.Journey.City.Visited, "immergruen-is-remembered-after-leaving");
        JourneyPilotTests.Walk(back, routeX, routeZ);
        var second = back.TryTraversePassage();
        require(second != null && second.InImmergruen && second.Progression.Journey.CitySeed == town.Progression.Journey.CitySeed, "immergruen-second-visit-is-the-same-city");

        // Forged or foreign sections.
        require(!CharacterProgression.TryLoad(WithSection(saved, maps, t => t + "x"), maps, out _), "immergruen-garbage-section-refused");
        require(!CharacterProgression.TryLoad(WithSection(saved, maps, t => Field(t, 0, "2")), maps, out _), "immergruen-unknown-section-version-refused");
        require(!CharacterProgression.TryLoad(WithSection(saved, maps, t => Field(t, 1, "2")), maps, out _), "immergruen-place-flag-out-of-range-refused");
        require(!CharacterProgression.TryLoad(WithSection(saved, maps, InsideTheWall), maps, out _), "immergruen-position-inside-a-wall-refused");
        var station = AschenzollTests.Station().Progression;
        require(!CharacterProgression.TryLoad(Graft(station.SaveString(), saved, maps), maps, out _), "immergruen-section-without-a-journey-refused");

        // A rebuilt city (another bake) keeps the save: the hero wakes at the new arrival. Without the map he wakes on the road.
        var rebuilt = FixtureCity(3);
        var rebuiltMaps = plainMaps.WithCity(rebuilt);
        require(CharacterProgression.TryLoad(saved, rebuiltMaps, out var moved) && moved.Journey.InCity && !moved.Journey.City.Visited &&
                moved.Journey.CityMapHash == rebuilt.ContentHash, "immergruen-rebuilt-city-keeps-the-save");
        if (moved != null)
        {
            var awake = new ArenaSimulation(71, moved, 1, LootCatalog.Version1, rebuiltMaps);
            string awakeSave = awake.Progression.SaveString();
            require(awake.InImmergruen && awake.CanStand(awake.PlayerXmm, awake.PlayerZmm) && CharacterProgression.TryLoad(awakeSave, rebuiltMaps, out var awakeBack) &&
                    awakeBack.SaveString() == awakeSave, "immergruen-rebuilt-city-wakes-at-its-arrival");
        }
        require(CharacterProgression.TryLoad(saved, plainMaps, out var mapless) && !mapless.Journey.InCity && mapless.Journey.City == null &&
                mapless.Journey.Location == 1 && !mapless.SaveString().Contains(Section), "immergruen-without-its-map-wakes-on-the-road");
        if (mapless != null)
        {
            var onRoad = new ArenaSimulation(71, mapless, 1, LootCatalog.Version1, plainMaps);
            require(onRoad.InJourney && !onRoad.InImmergruen && onRoad.JourneyGeometry is JourneyRouteLayout, "immergruen-without-its-map-plays-on-the-road");
        }

        // The hunter does not enter the city yet: he keeps his place on the road and is beside the hero again on the way back.
        var withHunter = JourneyPilotTests.Enter(maps, CompanionStatus.Following);
        ToTheRoadsEnd(withHunter);
        var hunterTown = withHunter.TryTraversePassage();
        require(hunterTown != null && hunterTown.InImmergruen && !hunterTown.CompanionPresent && hunterTown.Progression.Companion.Area == 11 &&
                hunterTown.Progression.Companion.Status == CompanionStatus.Following, "immergruen-hunter-waits-on-the-road");
        if (hunterTown != null)
        {
            string hunterSave = hunterTown.Progression.SaveString();
            require(CharacterProgression.TryLoad(hunterSave, maps, out var hunterBack) && hunterBack.SaveString() == hunterSave, "immergruen-checkpoint-with-the-waiting-hunter-round-trips");
            for (int i = 0; i < 30; i++) hunterTown.Step();
            JourneyPilotTests.Walk(hunterTown, 0, -12000, false);
            var together = hunterTown.TryTraversePassage();
            require(together != null && together.CompanionPresent && CharacterProgression.TryLoad(together.Progression.SaveString(), maps, out _), "immergruen-hunter-rejoins-on-the-way-back");
        }

        Torschluss(require, maps);
        Published(require, plainMaps);
    }

    /// <summary>
    /// Torschluss (owner decision of 9 December 2026): at nightfall a hero without the residence licence (33,000 gold) must
    /// leave with the poor; he walks out and the gate falls shut behind him, or he stays and the guards attack. Defeating them
    /// keeps him inside by force for that night. The expelled point to the master alchemist (canon, owner decisions of 15.11.).
    /// </summary>
    private static void Torschluss(Action<bool, string> require, JourneyMapCatalog maps)
    {
        var road = JourneyPilotTests.Enter(maps);
        ToTheRoadsEnd(road);
        var town = road.TryTraversePassage();
        if (town == null) { require(false, "torschluss-fixture-enters-the-city"); return; }
        var forge = town.Progression.Social.Forge;
        ulong day = forge.ProcessedTicks / WorldSkyClock.TicksPerDay;
        SetClock(town, day, 0);
        require(!town.ImmergruenNight && town.CityGateOpen && !town.ImmergruenCurfew && town.CurfewActions().Length == 0, "torschluss-by-day-the-city-is-open");
        SetClock(town, day, VillageEconomyRules.NightStart);
        require(town.ImmergruenNight && !town.CityGateOpen && town.ImmergruenCurfew && town.JourneyObjective.Contains("Torschluss"), "torschluss-at-nightfall-the-curfew-begins");
        var offered = town.CurfewActions();
        require(Array.IndexOf(offered, HungerAction.LeaveImmergruen) >= 0 && Array.IndexOf(offered, HungerAction.DefyImmergruenCurfew) >= 0 &&
                Array.IndexOf(offered, HungerAction.BuyImmergruenLicence) < 0, "torschluss-offers-leaving-or-staying-without-the-price");
        var refused = town.ActOnHunger(HungerAction.BuyImmergruenLicence);
        require(!refused.Accepted && refused.Text.Contains("33.000"), "torschluss-licence-needs-33000-gold");

        // Leave: he is led to the arrival, walks out with the poor, the gate falls shut; on the road the gate stays shut until morning.
        string before = town.Progression.SaveString();
        var leave = town.ActOnHunger(HungerAction.LeaveImmergruen);
        require(leave.Accepted && leave.Text.Contains("Meisteralchemist") && town.JourneyPassage == -1, "torschluss-leaving-leads-to-the-gate-with-the-alchemist-hint");
        var outside = town.TryTraversePassage();
        require(outside != null && !outside.InImmergruen && outside.InJourney, "torschluss-leaving-walks-out-of-the-city");
        if (outside == null) return;
        JourneyPilotTests.Walk(outside, outside.JourneyGeometry.ForwardX, outside.JourneyGeometry.ForwardZ, false);
        require(outside.JourneyPassage == 0 && !outside.CityGateOpen && outside.TryTraversePassage() == null, "torschluss-the-gate-stays-shut-at-night");
        SetClock(outside, day + 1, 0);
        require(outside.JourneyPassage == 4 && outside.CityGateOpen, "torschluss-the-gate-opens-in-the-morning");

        // Stay: the guards come; they hurt, they drop nothing, and beaten they leave him inside for the night.
        var again = outside.TryTraversePassage();
        if (again == null) { require(false, "torschluss-fixture-enters-again"); return; }
        SetClock(again, day + 1, VillageEconomyRules.NightStart);
        var stay = again.ActOnHunger(HungerAction.DefyImmergruenCurfew);
        var guards = again.Monsters.Where(m => !m.IsDead && m.Id >= ArenaSimulation.CityGuardFirstId).ToList();
        require(stay.Accepted && guards.Count == ArenaSimulation.CityGuardCount && guards.All(g => again.CanStand(g.Xmm, g.Zmm) && g.Kind == 1) &&
                again.ImmergruenCurfew, "torschluss-staying-calls-the-guards");
        int health = again.PlayerHealth;
        for (int i = 0; i < 80 && again.PlayerHealth == health && !again.GameOver; i++) again.Step();
        require(again.PlayerHealth < health, "torschluss-the-guards-attack");
        string mid = again.Progression.SaveString();
        require(CharacterProgression.TryLoad(mid, maps, out var midBack) && midBack.SaveString() == mid, "torschluss-a-save-during-the-fight-loads");
        foreach (var g in guards) g.Health = 0;
        again.Step();
        require(!again.ImmergruenCurfew && again.GroundLoot.Count == 0 && again.Monsters.All(m => m.Id < ArenaSimulation.CityGuardFirstId) &&
                again.Progression.Journey.CityForcedDay == (long)(day + 1), "torschluss-beaten-guards-leave-him-inside-for-the-night");
        string forced = again.Progression.SaveString();
        require(CharacterProgression.TryLoad(forced, maps, out var forcedBack) && forcedBack.SaveString() == forced && forcedBack.Journey.CityForcedDay == (long)(day + 1),
            "torschluss-the-forced-night-is-saved");
        SetClock(again, day + 2, VillageEconomyRules.NightStart);
        require(again.ImmergruenCurfew, "torschluss-the-next-night-asks-again");

        // Ignoring the bells: after the grace time the guards come by themselves.
        for (int i = 0; i <= ArenaSimulation.CurfewGraceTicks && again.Monsters.All(m => m.Id < ArenaSimulation.CityGuardFirstId); i++) again.Step();
        require(again.Monsters.Count(m => !m.IsDead && m.Id >= ArenaSimulation.CityGuardFirstId) == ArenaSimulation.CityGuardCount, "torschluss-ignoring-the-bells-calls-the-guards");
        // Defeat: back at the arrival, the guards withdraw, the choice comes again.
        again.RestartJourneyPlayer();
        require(again.Monsters.All(m => m.Id < ArenaSimulation.CityGuardFirstId) && again.ImmergruenCurfew &&
                Math.Abs(again.PlayerXmm) + Math.Abs(again.PlayerZmm + 12000) <= 3000, "torschluss-defeat-returns-to-the-arrival-and-the-guards-withdraw");
        // Dawn: guards withdraw by themselves.
        again.ActOnHunger(HungerAction.DefyImmergruenCurfew);
        SetClock(again, day + 3, 0);
        again.Step();
        require(!again.ImmergruenCurfew && again.Monsters.All(m => m.Id < ArenaSimulation.CityGuardFirstId), "torschluss-at-dawn-the-guards-withdraw");

        // The licence: exactly 33,000 gold (330,000,000 copper), forever; one copper less is refused.
        SetClock(again, day + 3, VillageEconomyRules.NightStart);
        var price = ArenaSimulation.ResidenceLicenceCopper;
        require(ArenaSimulation.ResidenceLicenceGold == 33000 && price == new System.Numerics.BigInteger(330000000),
            "torschluss-licence-price-is-exactly-33000-gold");
        SetCoins(again, price - 1);
        require(Array.IndexOf(again.CurfewActions(), HungerAction.BuyImmergruenLicence) < 0 && !again.ActOnHunger(HungerAction.BuyImmergruenLicence).Accepted &&
                again.Progression.Social.Coins == price - 1, "torschluss-one-copper-short-buys-nothing");
        SetCoins(again, price + 5);
        require(Array.IndexOf(again.CurfewActions(), HungerAction.BuyImmergruenLicence) >= 0, "torschluss-offers-the-licence-to-who-can-pay");
        var bought = again.ActOnHunger(HungerAction.BuyImmergruenLicence);
        require(bought.Accepted && again.Progression.Social.Coins == 5 && again.Progression.Journey.CityLicence && !again.ImmergruenCurfew && again.CityGateOpen &&
                again.Monsters.All(m => m.Id < ArenaSimulation.CityGuardFirstId), "torschluss-the-licence-lets-him-stay");
        require(!again.ActOnHunger(HungerAction.BuyImmergruenLicence).Accepted && again.Progression.Social.Coins == 5,
            "torschluss-existing-licence-never-charges-twice");
        string licensed = again.Progression.SaveString();
        require(CharacterProgression.TryLoad(licensed, maps, out var licensedBack) && licensedBack.SaveString() == licensed && licensedBack.Journey.CityLicence,
            "torschluss-the-licence-is-saved");
        // The gate state lives in its own section, so a rebuilt city keeps it; forged values are refused.
        require(licensed.Contains(GateSection + "=") || SectionValue(licensedBack, GateSection) != null, "torschluss-the-gate-state-has-its-own-section");
        require(SectionValue(licensedBack, GateSection) == "1," + (day + 2).ToString(System.Globalization.CultureInfo.InvariantCulture), "torschluss-gate-section-holds-licence-and-forced-night");
        require(!CharacterProgression.TryLoad(Reseal(licensed, GateSection, "2," + (day + 2)), maps, out _), "torschluss-forged-licence-flag-refused");
        require(!CharacterProgression.TryLoad(Reseal(licensed, GateSection, "0,0"), maps, out _), "torschluss-gate-section-without-state-refused");
        require(!CharacterProgression.TryLoad(Reseal(licensed, GateSection, "1," + (day + 9)), maps, out _), "torschluss-a-forced-night-in-the-future-refused");
        require(!CharacterProgression.TryLoad(Reseal(licensed, GateSection, "1,01"), maps, out _), "torschluss-noncanonical-gate-number-refused");
        require(CharacterProgression.TryLoad(licensed, JourneyPilotTests.Maps().WithCity(FixtureCity(3)), out var rebuiltGate) && rebuiltGate.Journey.CityLicence,
            "torschluss-the-licence-survives-a-rebuilt-city");
    }

    private static void SetCoins(ArenaSimulation w, System.Numerics.BigInteger copper)
    {
        typeof(SocialLedger).GetProperty("Coins").SetValue(w.Progression.Social, copper);
    }

    internal static void SetClock(ArenaSimulation w, ulong day, ulong phase)
    {
        typeof(NpcForgeState).GetProperty("ProcessedTicks").SetValue(w.Progression.Social.Forge, day * WorldSkyClock.TicksPerDay + phase);
    }

    /// <summary>The published private map, where installed: pinned hash, anchors, and the market and castle gate reachable on foot from the arrival.</summary>
    private static void Published(Action<bool, string> require, JourneyMapCatalog plainMaps)
    {
        if (!File.Exists(PublishedPath)) { Console.WriteLine("IMMERGRUEN published map absent (private, gitignored); fixture city only"); return; }
        var map = ForgedWorldMap.FromBytes(File.ReadAllBytes(PublishedPath));
        Console.WriteLine("IMMERGRUEN published map " + map.ContentHash.ToString("X16") + "; anchors and walking run");
        // Sample six metres into the castle along the bridge axis. The town ends at the gate.
        var gate = map.FindPoi("gate");
        require(gate != null && map.FindPoi("market") != null && map.FindPoi("arrival") != null,
                "immergruen-published-town-anchors");
        if (gate == null) return;
        int behindX = (int)((gate.Xmm - 4500 - map.OriginXmm) / map.SpacingMm);
        int behindZ = (int)((gate.Zmm - 4000 - map.OriginZmm) / map.SpacingMm);
        require(map.FindPoi("hall") == null && map.FindPoi("throne") == null &&
                !map.IsWalkableCell(behindX, behindZ), "immergruen-published-castle-lies-behind-its-gate");
        require(ImmergruenLayout.IsPublished(map), "immergruen-published-map-has-the-pinned-hash");
        if (!ImmergruenLayout.IsPublished(map)) return;
        var layout = ImmergruenLayout.For(map);
        require(layout.Size == 1024 && layout.CellMm == 500, "immergruen-published-map-is-the-512-metre-square");
        var maps = plainMaps.WithCity(map);
        var road = JourneyPilotTests.Enter(maps);
        ToTheRoadsEnd(road);
        var town = road.TryTraversePassage();
        require(town != null && town.InImmergruen, "immergruen-published-city-is-entered");
        if (town == null) return;
        foreach (string id in ImmergruenLayout.Anchors)
        {
            var poi = map.FindPoi(id);
            require(poi != null && layout.CanStand(poi.Xmm, poi.Zmm), "immergruen-published-anchor-is-standable-" + id);
            if (poi == null) continue;
            bool reached = true;
            try { JourneyPilotTests.Walk(town, poi.Xmm, poi.Zmm, false); } catch (Exception e) { reached = false; Console.WriteLine("IMMERGRUEN walk to " + id + " failed: " + e.Message); }
            require(reached, "immergruen-published-anchor-is-reached-on-foot-" + id);
        }
        string saved = town.Progression.SaveString();
        require(CharacterProgression.TryLoad(saved, maps, out var back) && back.SaveString() == saved, "immergruen-published-checkpoint-round-trips");
    }

    /// <summary>
    /// A 32 m square of half-metre cells: open ground, a wall across the middle (z -1 .. 1 m) with a gap at its east end,
    /// the arrival in the south. The shift changes the heights only, so another bake has another hash.
    /// </summary>
    internal static ForgedWorldMap FixtureCity(int shift = 0)
    {
        const int nodes = 65, cells = 64;
        var heights = new int[nodes * nodes];
        for (int z = 0; z < nodes; z++) for (int x = 0; x < nodes; x++) heights[z * nodes + x] = shift + x * 7 + z * 5;
        var walk = new bool[cells * cells];
        for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                bool edge = x < 2 || z < 2 || x >= cells - 2 || z >= cells - 2;
                bool wall = z >= 30 && z < 34 && x < 52;
                // A second, thin wall in the north (z 12 .. 12.5 m) with a lane of two cells (x -10.5 .. -9.5 m) and a gap of one cell (x -6 .. -5.5 m).
                bool north = z == 56 && x < 40 && x != 11 && x != 12 && x != 20;
                // Four pillars around the cell (45, 41), each one cell away diagonally.
                bool pillar = (x == 44 || x == 46) && (z == 40 || z == 42);
                walk[z * cells + x] = !edge && !wall && !north && !pillar;
            }
        return new ForgedWorldMap(-16000, -16000, 500, nodes, nodes, heights, walk, null, new[]
        {
            new ForgedPoiRecord("arrival", ForgedPoiKind.Waypoint, 0, -12000, 3000, "exit"),
            new ForgedPoiRecord("market", ForgedPoiKind.Landmark, 0, 9000, 3000, "market")
        });
    }

    /// <summary>To the route's onward anchor with nothing left lying: a passage is refused while loot is on the ground.</summary>
    internal static void ToTheRoadsEnd(ArenaSimulation w)
    {
        JourneyPilotTests.ClearAndCollect(w);
        JourneyPilotTests.Walk(w, w.JourneyGeometry.ForwardX, w.JourneyGeometry.ForwardZ);
    }

    internal static void Teleport(ArenaSimulation w, long x, long z)
    {
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, x);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(w, z);
    }

    internal static CharacterProgression Load(string saved, JourneyMapCatalog maps)
    {
        if (!CharacterProgression.TryLoad(saved, maps, out var p)) throw new Exception("Immergrün fixture save rejected");
        return p;
    }

    /// <summary>Rewrites the city section of a save and seals the container again, so only the section's own rules can refuse it.</summary>
    private static string WithSection(string saved, JourneyMapCatalog maps, Func<string, string> change)
    {
        var p = Load(saved, maps);
        if (!p.TryGetSection(Section, out string token)) throw new Exception("Immergrün fixture has no section");
        return Reseal(saved, Section, change(token));
    }

    private static string Graft(string target, string source, JourneyMapCatalog maps)
    {
        var p = Load(source, maps);
        if (!p.TryGetSection(Section, out string token)) throw new Exception("Immergrün fixture has no section");
        return Reseal(target, Section, token);
    }

    /// <summary>Sets one section of a checkpoint (wrapping a plain one) and renews the container's checksum.</summary>
    internal static string Reseal(string saved, string name, string value)
    {
        string[] fields = saved.Split('|');
        bool wrapped = fields[0] == "AC22";
        string inner = wrapped ? fields[2] : Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(saved));
        var sections = new System.Collections.Generic.List<string>();
        if (wrapped)
            for (int i = 4; i < fields.Length - 1; i++)
                if (!fields[i].StartsWith(name + "=", StringComparison.Ordinal)) sections.Add(fields[i]);
        sections.Add(name + "=" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value)));
        sections.Sort(StringComparer.Ordinal);
        string body = "AC22|1|" + inner + "|" + sections.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join("|", sections);
        ulong hash = 14695981039346656037UL;
        unchecked { foreach (byte b in System.Text.Encoding.UTF8.GetBytes(body)) { hash ^= b; hash *= 1099511628211UL; } }
        return body + "|" + hash.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
    }

    internal static string Field(string token, int index, string value)
    {
        string[] parts = token.Split(';'); string[] head = parts[0].Split(',');
        head[index] = value; parts[0] = string.Join(",", head);
        return string.Join(";", parts);
    }

    /// <summary>The saved position moved into the wall (0, 0): numbers stay canonical, only the place is impossible.</summary>
    private static string InsideTheWall(string token)
    {
        string[] parts = token.Split(';'); string[] floor = parts[1].Split('~'); string[] head = floor[0].Split(',');
        head[2] = "0"; head[3] = "0"; head[4] = "0"; head[5] = "0";
        floor[0] = string.Join(",", head); parts[1] = string.Join("~", floor);
        return string.Join(";", parts);
    }
}
