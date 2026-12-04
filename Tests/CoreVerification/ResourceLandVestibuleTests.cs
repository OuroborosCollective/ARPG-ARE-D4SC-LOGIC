using System;
using AreArpg.Core;

internal static class ResourceLandVestibuleTests
{
    public static void Run(Action<bool, string> require)
    {
        var place = typeof(ResourceLandExpedition).GetMethod("TryPlaceMansionCandle");
        require(place != null, "mansion-candle-has-tick-action");
        var receive = typeof(ResourceLandExpedition).GetMethod("TryReceiveMansionCandle");
        require(receive != null, "mansion-candle-has-handover-action");
        var hear = typeof(ResourceLandExpedition).GetMethod("TryHearMansionTraveler");
        var take = typeof(ResourceLandExpedition).GetMethod("TryTakeMansionBowl");
        require(hear != null && take != null, "mansion-traveler-has-tick-actions");
        bool Invoke(System.Reflection.MethodInfo method, ResourceLandExpedition route) => (bool)method.Invoke(route, null);
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-candle-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-candle-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        require(ResourceLandExpedition.CanDepart(village), "mansion-candle-real-village-gate");
        progress.ResourceLandRoute = new ResourceLandRouteState(false, 447723, 549880, village.ResourceLandWorldSeed, village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        var land = new ResourceLandExpedition(System.IO.File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes"));
        require(land.TryBind(village), "mansion-candle-bind-authored-layout");
        ulong parkedTick = village.CurrentTick;
        ulong parkedForge = progress.Social.Forge.ProcessedTicks;
        ulong parkedSky = WorldSkyClock.CurrentPhaseTicks(village);
        var legacyRoute = progress.ResourceLandRoute.Value;
        require(legacyRoute.SkyTicks == 0 && !legacyRoute.Token().Contains("|n"), "wildwood-legacy-orbit-default-is-canonical");
        land.AdvanceSkyTick();
        require(WorldSkyClock.CurrentPhaseTicks(village) == WorldSkyClock.PhaseTicks(parkedSky + 1) &&
            village.CurrentTick == parkedTick && progress.Social.Forge.ProcessedTicks == parkedForge, "wildwood-advances-orbit-with-village-parked");
        require(progress.ResourceLandRoute.Value.Token()==legacyRoute.Token(), "idle-sky-leaves-last-accepted-route-intact");
        land.RecordSkyAtCheckpoint();
        var offsetRoute = progress.ResourceLandRoute.Value;
        require(ResourceLandRouteState.TryRead(offsetRoute.Token(), out var decoded) && decoded.SkyTicks == 1 &&
            decoded.Token() == offsetRoute.Token(), "wildwood-orbit-canonical-roundtrip");
        foreach (var invalid in new[]{"|n0|", "|n01|", "|n14400|", "|n-1|"})
            require(!ResourceLandRouteState.TryRead(offsetRoute.Token().Replace("|n1|",invalid),out _), "wildwood-rejects-invalid-orbit-"+invalid);
        string orbitSave=progress.SaveString();
        require(CharacterProgression.TryLoad(orbitSave,out var orbitReloaded) && orbitReloaded.SaveString()==orbitSave,
            "wildwood-orbit-full-checkpoint-roundtrip");
        var rebound = new ArenaSimulation(9863, orbitReloaded);
        var loadedLand = new ResourceLandExpedition(System.IO.File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes"));
        require(loadedLand.TryBind(rebound) && WorldSkyClock.CurrentPhaseTicks(rebound)==WorldSkyClock.CurrentPhaseTicks(village),
            "wildwood-orbit-resumes-on-same-render-tick");
        for (ulong i=1;i<WorldSkyClock.TicksPerDay;i++) land.AdvanceSkyTick();
        require(progress.ResourceLandRoute.Value.Token()==offsetRoute.Token(), "idle-orbit-does-not-rotate-checkpoint");
        land.RecordSkyAtCheckpoint();
        require(progress.ResourceLandRoute.Value.Token()==legacyRoute.Token(), "wildwood-full-orbit-preserves-old-village-anchor");
        string old = progress.SaveString();
        require(CharacterProgression.TryLoad(old, out var before) && before.SaveString() == old &&
            !before.TryGetSection("mansion-candle.v1", out _), "mansion-candle-legacy-unlit-save");
        require(land.TrySetMansion(true), "mansion-candle-can-enter-without-handover");
        require(!(bool)receive.Invoke(land, null), "mansion-candle-no-handover-inside");
        require(land.TrySetMansion(false) && old == progress.SaveString(), "mansion-candle-can-leave-without-handover");
        require((bool)receive.Invoke(land, null), "mansion-candle-accepted-at-giver");
        string received = progress.SaveString();
        require(!(bool)receive.Invoke(land, null) && received == progress.SaveString(), "mansion-candle-handover-is-inert-on-repeat");
        require(CharacterProgression.TryLoad(received, out var inHand) && inHand.SaveString() == received &&
            inHand.TryGetSection("mansion-candle.v1", out var held) && held == "received", "mansion-candle-handover-save-roundtrip");
        require(land.TrySetMansion(true), "mansion-candle-enters-after-handover");
        require(!land.UnderMansionRoof && AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(village), "mansion-approach-stays-under-open-sky");
        string forecourt = progress.SaveString();
        require(!(bool)place.Invoke(land, null) && forecourt == progress.SaveString(), "mansion-candle-refuses-forecourt");
        for (int i = 0; i < 18; i++) land.TryMove(10000, 10000, 10000);
        for (int i = 0; i < 2; i++) land.TryMove(0, 10000, 10000);
        for (int i = 0; i < 6; i++) land.TryMove(2126, 9771, 10000);
        require(land.UnderMansionRoof && !AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(village), "walked-mansion-vestibule-has-no-exterior-sky");
        require(land.Xmm == 456393 && land.Zmm == 562634, "mansion-candle-authored-destination");
        for (int i = 0; i < 20; i++) land.TryMove(2126, 9771, 10000);
        require(land.Xmm == 459013 && land.Zmm == 574734, "mansion-traveler-first-room");
        require(!Invoke(hear, land) && !Invoke(take, land), "mansion-traveler-requires-lit-candle");
        for (int i = 0; i < 20; i++) land.TryMove(-2126, -9771, 10000);
        require((bool)place.Invoke(land, null), "mansion-candle-place-at-vestibule");
        string placed = progress.SaveString();
        require(!(bool)place.Invoke(land, null) && placed == progress.SaveString(), "mansion-candle-repeat-is-inert");
        require(CharacterProgression.TryLoad(placed, out var saved) && saved.SaveString() == placed &&
            saved.TryGetSection("mansion-candle.v1", out var state) && state == "placed", "mansion-candle-save-roundtrip");

        require(!Invoke(hear, land) && !Invoke(take, land), "mansion-traveler-refuses-vestibule");
        for (int i = 0; i < 20; i++) land.TryMove(2126, 9771, 10000);
        require(!Invoke(take, land) && Invoke(hear, land), "mansion-traveler-first-dialogue");
        var heard = progress.SaveString();
        require(!Invoke(hear, land) && heard == progress.SaveString(), "mansion-traveler-repeated-speech-inert");
        require(CharacterProgression.TryLoad(heard, out var heardSave) && heardSave.SaveString() == heard &&
            heardSave.TryGetSection("mansion-traveler.v1", out var heardStage) && heardStage == "heard",
            "mansion-traveler-conversation-roundtrip");
        require(Invoke(take, land), "mansion-traveler-bowl-taken");
        var taken = progress.SaveString();
        require(!Invoke(take, land) && !Invoke(hear, land) && taken == progress.SaveString(), "mansion-traveler-pickup-idempotent");
        require(CharacterProgression.TryLoad(taken, out var takenSave) && takenSave.SaveString() == taken &&
            takenSave.TryGetSection("mansion-traveler.v1", out var takenStage) && takenStage == "taken",
            "mansion-traveler-bowl-roundtrip");
        takenSave.SetSection("mansion-traveler.v1", "unknown");
        require(!CharacterProgression.TryLoad(takenSave.SaveString(), out _), "mansion-traveler-invalid-stage-rejected");
        takenSave.SetSection("mansion-traveler.v1", "taken");
        takenSave.SetSection("mansion-candle.v1", "received");
        require(!CharacterProgression.TryLoad(takenSave.SaveString(), out _), "mansion-traveler-rejects-impossible-order");

        var inspectBook = typeof(ResourceLandExpedition).GetMethod("TryInspectMansionGuestBook");
        require(inspectBook != null, "mansion-guest-book-has-tick-action");
        require(!Invoke(inspectBook, land) && taken == progress.SaveString(),
            "mansion-guest-book-refuses-action-from-traveler-room");
        for (int i = 0; i < 10; i++) land.TryMove(2126, 9771, 10000);
        for (int i = 0; i < 14; i++) land.TryMove(2126, 9771, 10000);
        for (int i = 0; i < 8; i++) land.TryMove(9781, -2079, 10000);
        for (int i = 0; i < 8; i++) land.TryMove(2126, 9771, 10000);
        for (int i = 0; i < 26; i++) land.TryMove(-9781, 2079, 10000);
        for (int i = 0; i < 3; i++) land.TryMove(0, 10000, 10000);
        require(land.Xmm == 452297 && land.Zmm == 598258, "mansion-guest-book-walkable-approach");
        var atBook = progress.SaveString();
        require(CharacterProgression.TryLoad(atBook, out var noBowl), "mansion-guest-book-loads-real-route");
        noBowl.SetSection("mansion-traveler.v1", "heard");
        var noBowlGame = new ArenaSimulation(9863, noBowl);
        var noBowlLand = new ResourceLandExpedition(System.IO.File.ReadAllBytes("Assets/Resources/ARE/ResourceLand/Wildwood.bytes"));
        require(noBowlLand.TryBind(noBowlGame) && !Invoke(inspectBook, noBowlLand), "mansion-guest-book-requires-the-wooden-bowl");
        require(Invoke(inspectBook, land), "mansion-guest-book-matches-the-name-once");
        var inspected = progress.SaveString();
        require(!Invoke(inspectBook, land) && inspected == progress.SaveString(), "mansion-guest-book-repeat-is-inert");
        require(CharacterProgression.TryLoad(inspected, out var bookSave) && bookSave.SaveString() == inspected &&
            bookSave.TryGetSection("mansion-guest-book.v1", out var bookState) && bookState == "matched",
            "mansion-guest-book-preserves-matched-name-on-load");
        bookSave.SetSection("mansion-guest-book.v1", "unknown");
        require(!CharacterProgression.TryLoad(bookSave.SaveString(), out _), "mansion-guest-book-rejects-unknown-stage");
        bookSave.SetSection("mansion-guest-book.v1", "matched");
        bookSave.SetSection("mansion-traveler.v1", "heard");
        require(!CharacterProgression.TryLoad(bookSave.SaveString(), out _), "mansion-guest-book-rejects-missing-bowl-in-save");
        require(CharacterProgression.TryLoad(atBook, out var bookLegacy) && bookLegacy.SaveString() == atBook &&
            !bookLegacy.TryGetSection("mansion-guest-book.v1", out _), "mansion-guest-book-old-save-unchanged");

        require(!ResourceLandExpedition.ValidPosition(456393, 562634, false),
            "mansion-vestibule-requires-active-route");
        require(ResourceLandExpedition.ValidPosition(456393, 562634, true),
            "mansion-vestibule-target-walkable");
        require(!ResourceLandExpedition.ValidPosition(452968, 559225, true),
            "mansion-shell-remains-blocked");
        require(!ResourceLandExpedition.ValidPosition(458886, 562057, true),
            "mansion-side-wall-remains-blocked");

        long x = ResourceLandExpedition.MansionApproachXmm;
        long z = ResourceLandExpedition.MansionApproachZmm;
        for (int tick = 0; tick < 18; tick++)
        {
            x += 438;
            z += 438;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-corridor-diagonal-tick-" + tick);
        }
        for (int tick = 0; tick < 2; tick++)
        {
            z += 620;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-door-north-tick-" + tick);
        }
        for (int tick = 0; tick < 6; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-vestibule-forward-tick-" + tick);
        }
        require(x == 456393 && z == 562634, "mansion-vestibule-fixed-tick-target");

        for (int tick = 0; tick < 20; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-first-room-forward-tick-" + tick);
        }
        require(x == 459013 && z == 574734, "mansion-first-room-fixed-tick-target");

        for (int tick = 0; tick < 10; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-second-room-forward-tick-" + tick);
        }
        require(x == 460323 && z == 580784, "mansion-second-room-fixed-tick-target");
        for (int tick = 0; tick < 6; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-side-chamber-forward-tick-" + tick);
        }
        require(x == 463959 && z == 580016, "mansion-side-chamber-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(470257, 578040, true),
            "mansion-side-chamber-outer-wall-remains-blocked");

        for (int tick = 0; tick < 6; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-side-chamber-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 14; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-dining-hall-forward-tick-" + tick);
        }
        require(x == 462157 && z == 589254, "mansion-dining-hall-fixed-tick-target");
        for (int tick = 0; tick < 8; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-north-gallery-forward-tick-" + tick);
        }
        require(x == 467005 && z == 588230, "mansion-north-gallery-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(472459, 587078, true),
            "mansion-north-gallery-outer-wall-remains-blocked");

        for (int tick = 0; tick < 8; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-west-library-north-tick-" + tick);
        }
        require(x == 468053 && z == 593070, "mansion-west-library-door-fixed-tick-target");
        for (int tick = 0; tick < 14; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-reading-room-west-tick-" + tick);
        }
        require(x == 459569 && z == 594862, "mansion-reading-room-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(450671, 596516, true),
            "mansion-reading-room-outer-wall-remains-blocked");

        for (int tick = 0; tick < 3; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-ancestor-gallery-door-south-tick-" + tick);
        }
        require(x == 459176 && z == 593047, "mansion-ancestor-gallery-door-fixed-tick-target");
        for (int tick = 0; tick < 28; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-map-room-west-tick-" + tick);
        }
        require(x == 442208 && z == 596631, "mansion-map-room-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(437040, 604525, true),
            "mansion-map-room-north-outer-wall-remains-blocked");

        for (int tick = 0; tick < 20; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-west-chapel-reliquary-tick-" + tick);
        }
        require(x == 430088 && z == 599191, "mansion-west-chapel-reliquary-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(423527, 600532, true),
            "mansion-west-chapel-outer-wall-remains-blocked");

        for (int tick = 0; tick < 16; tick++)
        {
            x -= 620;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-sacristy-confessional-tick-" + tick);
        }
        require(x == 420168 && z == 599191, "mansion-sacristy-confessional-fixed-tick-target");
        require(!ResourceLandExpedition.ValidPosition(415208, 599191, true),
            "mansion-sacristy-confessional-outer-wall-remains-blocked");

        for (int tick = 0; tick < 16; tick++)
        {
            x += 620;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-sacristy-confessional-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-west-chapel-reliquary-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 28; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-map-room-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 3; tick++)
        {
            x += 131;
            z += 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-ancestor-gallery-door-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 14; tick++)
        {
            x += 606;
            z -= 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-reading-room-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 8; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-west-library-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 8; tick++)
        {
            x -= 606;
            z += 128;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-north-gallery-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 14; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-dining-hall-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 10; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-second-room-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-first-room-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 6; tick++)
        {
            x -= 131;
            z -= 605;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-vestibule-reverse-tick-" + tick);
        }
        for (int tick = 0; tick < 2; tick++) z -= 620;
        for (int tick = 0; tick < 18; tick++)
        {
            x -= 438;
            z -= 438;
        }
        require(x == ResourceLandExpedition.MansionApproachXmm &&
                z == ResourceLandExpedition.MansionApproachZmm,
            "mansion-vestibule-fixed-tick-roundtrip");
    }
}
