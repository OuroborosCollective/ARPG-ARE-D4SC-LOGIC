using System;
using System.Collections.Generic;
using AreArpg.Core;
using AreArpg.UnityClient;

internal static class WorldHorizonSiteTests
{
    public static void Run(Action<bool, string> require)
    {
        var sites = new HashSet<string>();
        void At(ArenaSimulation game, string expected)
        {
            if (game == null) throw new InvalidOperationException("No simulation at " + expected);
            ulong before = game.ComputeWorldHash();
            string actual = WorldHorizonSite.For(game);
            string label = expected ?? "interior-" + game.InsidePlace;
            require(actual == expected, "horizon-selects-" + label);
            require(WorldHorizonSite.IsOutdoors(game) == (expected != null), "sky-agrees-with-physically-walked-" + label);
            require(game.ComputeWorldHash() == before, "horizon-preserves-world-hash-" + label);
            if (actual != null) sites.Add(actual);
        }

        var oldCrypt = new ArenaSimulation(93, CharacterProgression.CreateEntryProfile(), 1, LootCatalog.Version1);
        At(oldCrypt, null);
        var court = KilnYardTests.Court(93);
        At(court, "forecourt");
        require(!WorldHorizonSite.CanShowGenericRidges(court), "aschenwacht-forecourt-hides-generic-ridges-when-no-horizon-plate-is-loaded");
        var sideGate = KilnYardTests.SideGateStand;
        require(CourtTests.WalkTo(court, sideGate[0], sideGate[1], 900), "horizon-reaches-east-side-gate");
        var kilnYard = court.TryTraversePassage();
        At(kilnYard, "kiln");
        require(!WorldHorizonSite.CanShowGenericRidges(kilnYard), "aschenwacht-kiln-yard-hides-generic-ridges");
        require(CourtTests.WalkTo(court, CourtLayout.ExitXmm, CourtLayout.ExitZmm, 900, 1500), "horizon-reaches-bell-tower");
        At(court, "bellcourt");
        require(!WorldHorizonSite.CanShowGenericRidges(court), "aschenwacht-bellcourt-hides-generic-ridges");
        var villageAtPassage = court.TryTraversePassage();
        At(villageAtPassage, "village");
        require(WorldHorizonSite.CanShowGenericRidges(villageAtPassage), "ordinary-village-outdoor-ridges-remain-available");

        foreach (var room in new[] { VillagePlace.SickRoom, VillagePlace.Smithy, VillagePlace.Barn })
        {
            var village = VillagePlaceTests.Village(11);
            VillagePlaceTests.Walk(village, VillagePlaceLayout.LeaveXmm(room), VillagePlaceLayout.LeaveZmm(room));
            village.SetMoveInput(-10000 * VillagePlaceLayout.DoorOutX(room), -10000 * VillagePlaceLayout.DoorOutZ(room));
            for (int tick = 0; tick < 12 && village.WalkingIntoHouse == VillagePlace.None; ++tick) village.Step();
            require(village.TryEnterPlace(), "horizon-enters-" + room);
            At(village, null);
        }

        At(HunterEncounterTests.Road(), "ash_road");
        var mill = WoodlandTests.Accepted();
        At(mill, "mill");
        var forest = mill.TryTraversePassage();
        At(forest, "west_forest");
        WoodlandTests.Walk(forest, -36000, 0);
        WoodlandTests.Collect(forest);
        WoodlandTests.Walk(forest, -36000, 0);
        At(forest.TryTraversePassage(), null);
        At(AschenzollTests.Station(), "freight");
        At(RattlerEncounterTests.Door(), null);
        At(RattlerEncounterTests.Den(), null);

        var dungeon = CryptDungeonTests.Enter();
        for (int depth = 1; depth <= 3; ++depth)
        {
            At(dungeon, null);
            if (depth == 3) break;
            CryptDungeonTests.ClearFloor(dungeon);
            if (depth == 2)
            {
                CryptDungeonTests.WalkFight(dungeon, 0, 15000);
                require(dungeon.ActOnHunger(HungerAction.InspectCryptTrace).Accepted &&
                        dungeon.ActOnHunger(HungerAction.OpenInnerDoor).Accepted, "horizon-reaches-inner-crypt-door");
            }
            CryptDungeonTests.WalkFight(dungeon, 0, 24000);
            dungeon = dungeon.TryTraversePassage();
        }
        var underMillEntrance = CryptDungeonTests.Enter();
        CryptDungeonTests.WalkFight(underMillEntrance, 0, -24000);
        At(underMillEntrance.TryTraversePassage(), null);

        var journey = JourneyPilotTests.Enter(JourneyPilotTests.Maps());
        At(journey, "forest_road");
        JourneyPilotTests.ClearAndCollect(journey);
        var route = (JourneyRouteLayout)journey.JourneyGeometry;
        JourneyPilotTests.Walk(journey, route.CaveX, route.CaveZ);
        journey = journey.TryTraversePassage();
        for (int depth = 1; depth <= 4; ++depth)
        {
            At(journey, null);
            if (depth == 4) break;
            JourneyPilotTests.ClearAndCollect(journey);
            JourneyPilotTests.Walk(journey, journey.JourneyGeometry.ForwardX, journey.JourneyGeometry.ForwardZ);
            journey = journey.TryTraversePassage();
        }
        var legacyCamp = new ArenaSimulation(0xABCDEFUL);
        require(legacyCamp.IsVillage && WorldHorizonSite.IsOutdoors(legacyCamp) && WorldHorizonSite.For(legacyCamp) == null,
            "legacy-arena-camp-lies-under-the-night-sky-without-a-plate");
        var legacyRift = new ArenaSimulation(0xABCDEFUL, legacyCamp.Progression, new System.Numerics.BigInteger(2));
        require(legacyRift.ChapterId == 2 && WorldHorizonSite.IsOutdoors(legacyRift) && WorldHorizonSite.For(legacyRift) == null,
            "legacy-ember-rift-lies-under-the-night-sky-without-a-plate");
        require(sites.SetEquals(new[] { "forecourt", "bellcourt", "kiln", "village", "ash_road", "mill", "west_forest", "freight", "forest_road" }), "only-nine-known-outdoor-sites-on-the-original-routes");
    }
}
