using System;
using System.IO;
using AreArpg.Core;

internal static class ResourceLandVestibuleTests
{
    // Owner-provisioned and gitignored: public CI has no Wildwood layout, the owner's checkout has it.
    private const string WildwoodLayoutPath = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";

    // The fixed-tick room targets of the walk below (and of the PlayMode route).
    private static readonly (string Name, long X, long Z)[] RoomTargets = {
        ("vestibule", 456393, 562634), ("first-room", 459013, 574734), ("second-room", 460323, 580784),
        ("side-chamber", 463959, 580016), ("dining-hall", 462157, 589254), ("north-gallery", 467005, 588230),
        ("west-library-door", 468053, 593070), ("reading-room", 459569, 594862), ("ancestor-gallery-door", 459176, 593047),
        ("map-room", 442208, 596631), ("west-chapel", 430088, 599191), ("sacristy", 420168, 599191),
        ("guest-book", 452297, 598258)
    };

    public static void Run(Action<bool, string> require)
    {
        SectionContract(require);
        GuestBookContract(require);
        SkyOrbitToken(require);
        if (File.Exists(WildwoodLayoutPath))
        {
            Console.WriteLine("RESOURCE_LAND_LAYOUT authored Wildwood.bytes; mansion candle, traveler and guest-book route runs");
            AuthoredVestibule(require);
            AuthoredOldSaveInHouse(require);
            AuthoredSkyOrbit(require);
        }
        else Console.WriteLine("RESOURCE_LAND_LAYOUT absent (owner-provisioned, gitignored); authored mansion route (candle, traveler, guest book) skipped");
        PassageWalk(require);
        GuestBookApproach(require);
        WildwoodWingWalls(require);
    }

    /// <summary>Layout-free: the two optional mansion sections, their load validation and the untouched route token.</summary>
    private static void SectionContract(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-sections-village-entry");
        string untouched = progress.SaveString();
        require(CharacterProgression.TryLoad(untouched, out var legacy) && legacy.SaveString() == untouched &&
            !legacy.TryGetSection("mansion-candle.v1", out _) && !legacy.TryGetSection("mansion-traveler.v1", out _) &&
            !legacy.MansionCandleReceived && !legacy.MansionTravelerHeard, "mansion-sections-absent-until-the-player-acts");

        progress.ResourceLandRoute = new ResourceLandRouteState(true, 447723, 549880, 0x2687, 69, 20000, 0);
        string token = progress.ResourceLandRoute.Value.Token();
        require(token == ResourceLandRouteState.RouteId + "|" + ResourceLandRouteState.LayoutHash +
            "|0000000000002687|69|20000|0|mansion|447723|549880", "mansion-sections-keep-nine-field-route-token");
        string parked = progress.SaveString();
        require(CharacterProgression.TryLoad(parked, out var parkedLoad) && parkedLoad.SaveString() == parked &&
            parkedLoad.ResourceLandRoute.Value.Token() == token && !parkedLoad.TryGetSection("mansion-candle.v1", out _),
            "mansion-sections-old-route-save-byte-identical");

        progress.MarkMansionCandleReceived();
        string received = progress.SaveString();
        require(CharacterProgression.TryLoad(received, out var inHand) && inHand.SaveString() == received &&
            inHand.MansionCandleReceived && !inHand.MansionCandlePlaced &&
            inHand.TryGetSection("resource-land.v1", out var receivedRoute) && receivedRoute == token,
            "mansion-candle-received-layout-free-roundtrip");
        progress.MarkMansionCandlePlaced();
        progress.MarkMansionTravelerHeard();
        string heard = progress.SaveString();
        require(CharacterProgression.TryLoad(heard, out var heardLoad) && heardLoad.SaveString() == heard &&
            heardLoad.MansionCandlePlaced && heardLoad.MansionTravelerHeard && !heardLoad.MansionBowlTaken,
            "mansion-traveler-heard-layout-free-roundtrip");
        progress.MarkMansionBowlTaken();
        progress.ResourceLandRoute = null;
        string home = progress.SaveString();
        require(CharacterProgression.TryLoad(home, out var homeLoad) && homeLoad.SaveString() == home &&
            homeLoad.MansionBowlTaken && homeLoad.MansionCandlePlaced && !homeLoad.TryGetSection("resource-land.v1", out _),
            "mansion-sections-outlive-the-expedition");

        // The 'received' save has no traveler section, so the order rule cannot reject these: only the candle check can.
        require(CharacterProgression.TryLoad(received, out var candleFixture) &&
            !candleFixture.TryGetSection("mansion-traveler.v1", out _), "mansion-candle-invalid-fixture-without-traveler");
        string[] candles = { "unknown", "", "Placed", "placed ", "taken" };
        foreach (var value in candles)
        {
            require(CharacterProgression.TryLoad(received, out var good), "mansion-candle-valid-fixture");
            require(CharacterProgression.TryLoad(received, out var bad), "mansion-candle-invalid-fixture");
            good.SetSection("mansion-candle.v1", "placed");
            require(CharacterProgression.TryLoad(good.SaveString(), out _), "mansion-candle-same-save-valid-stage-loads-" + value);
            bad.SetSection("mansion-candle.v1", value);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-candle-invalid-stage-rejected-" + value);
        }
        string[,] travelers = { { "placed", "unknown" }, { "placed", "" }, { "received", "heard" }, { "received", "taken" } };
        for (int i = 0; i < travelers.GetLength(0); i++)
        {
            require(CharacterProgression.TryLoad(home, out var bad), "mansion-traveler-invalid-fixture");
            bad.SetSection("mansion-candle.v1", travelers[i, 0]);
            bad.SetSection("mansion-traveler.v1", travelers[i, 1]);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-traveler-invalid-order-rejected-" + i);
        }
        require(CharacterProgression.TryLoad(untouched, out var orphan), "mansion-traveler-orphan-fixture");
        orphan.SetSection("mansion-traveler.v1", "heard");
        require(!CharacterProgression.TryLoad(orphan.SaveString(), out _), "mansion-traveler-without-candle-rejected");

        // Saves from before the house became solid may hold a Wildwood point inside it. The token reads as written and
        // resumes at the Mansion approach with every other field kept; the same points on the Mansion route keep their place.
        require(ResourceLandRouteState.TryRead(new ResourceLandRouteState(false, 447723, 549880, 0x2687, 69, 20000, 0).Token(),
            out var atApproach) && atApproach.Xmm == 447723 && atApproach.Zmm == 549880, "mansion-wildwood-route-at-approach-reads");
        foreach (var room in RoomTargets)
        {
            string wild = new ResourceLandRouteState(false, (int)room.X, (int)room.Z, 0x2687, 69, 20000, 0).Token();
            string inside = new ResourceLandRouteState(true, (int)room.X, (int)room.Z, 0x2687, 69, 20000, 0).Token();
            long dx = room.X - 452968, dz = room.Z - 559225;
            if (dx * dx + dz * dz < 6500L * 6500L)
                require(!ResourceLandRouteState.TryRead(wild, out _), "mansion-wildwood-route-in-blocker-ring-rejected-" + room.Name);
            else
                require(ResourceLandRouteState.TryRead(wild, out var moved) && moved.Xmm == room.X && moved.Zmm == room.Z &&
                    AtApproachKeepingFields(moved.Resumed()),
                    "mansion-wildwood-route-inside-house-resumes-at-approach-" + room.Name);
            require(ResourceLandRouteState.TryRead(inside, out var kept) && kept.InMansion && kept.Resumed().Token() == inside,
                "mansion-route-inside-house-keeps-position-" + room.Name);
        }
        // Between the inner rooms and the outer faces plus radius: valid on main and under the room-rectangle rule.
        foreach (var (name, localX, localZ) in new[] { ("reading-room-south-wall", -5000L, 28000L), ("vestibule-east-wall", 4800L, 8000L),
            ("sacristy-south-margin", -42000L, 27800L), ("side-chamber-east-margin", 12700L, 22000L) })
        {
            var (x, z) = World(localX, localZ);
            require(!ResourceLandExpedition.ValidPosition(x, z, false) && ResourceLandRouteState.TryRead(
                new ResourceLandRouteState(false, (int)x, (int)z, 0x2687, 69, 20000, 0).Token(), out var moved) &&
                AtApproachKeepingFields(moved.Resumed()), "mansion-wildwood-route-in-outer-wall-margin-resumes-at-approach-" + name);
        }
        // Still refused: off the layout, inside another blocker ring or the Mansion ring, and Mansion points off the route.
        var invalid = new (string Name, bool Mansion, int X, int Z)[] {
            ("west-edge", false, 300, 300000), ("north-edge", false, 300000, 599500), ("first-blocker", false, 275087, 321918),
            ("mansion-ring", false, 452968, 559225), ("mansion-west-chapel-wall", true, 423527, 600532),
            ("mansion-far-forest", true, 300000, 300000) };
        foreach (var bad in invalid)
            require(!ResourceLandRouteState.TryRead(new ResourceLandRouteState(bad.Mansion, bad.X, bad.Z, 0x2687, 69, 20000, 0).Token(),
                out _), "mansion-route-invalid-position-still-rejected-" + bad.Name);

        require(CharacterProgression.TryLoad(untouched, out var clipped), "mansion-wildwood-route-in-house-fixture");
        clipped.ResourceLandRoute = new ResourceLandRouteState(true, 459013, 574734, 0x2687, 69, 20000, 0);
        string mansionSave = clipped.SaveString();
        require(CharacterProgression.TryLoad(mansionSave, out var mansionLoad) && mansionLoad.SaveString() == mansionSave &&
            mansionLoad.ResourceLandRoute.Value.Xmm == 459013 && mansionLoad.ResourceLandRoute.Value.Zmm == 574734,
            "mansion-route-first-room-save-loads-in-place");
        clipped.ResourceLandRoute = new ResourceLandRouteState(false, 447723, 549880, 0x2687, 69, 20000, 0);
        string approachSave = clipped.SaveString();
        clipped.ResourceLandRoute = new ResourceLandRouteState(false, 459013, 574734, 0x2687, 69, 20000, 0);
        string oldWildwood = clipped.SaveString();
        bool loaded = CharacterProgression.TryLoad(oldWildwood, out var resumed);
        require(oldWildwood != approachSave && loaded && AtApproachKeepingFields(resumed.ResourceLandRoute.Value),
            "mansion-old-wildwood-save-in-house-loads-at-approach");
        require(resumed.SaveString() == approachSave && resumed.TryGetSection("resource-land.v1", out var resumedToken) &&
            resumedToken == resumed.ResourceLandRoute.Value.Token(), "mansion-old-wildwood-save-in-house-resaves-the-approach");
    }

    private static bool AtApproachKeepingFields(ResourceLandRouteState route) => !route.InMansion &&
        route.Xmm == ResourceLandExpedition.MansionApproachXmm && route.Zmm == ResourceLandExpedition.MansionApproachZmm &&
        route.VillageSeed == 0x2687 && route.ParkedTick == 69 && route.VillageXmm == 20000 && route.VillageZmm == 0;

    /// <summary>Layout-free: the optional guest-book section (owner 2026-12-05) appears only after the player's comparison,
    /// reads back byte-identically and is refused without the taken bowl, without the earlier steps or with another value.</summary>
    private static void GuestBookContract(Action<bool, string> require)
    {
        const string section = "mansion-guest-book.v1";
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-guest-book-village-entry");
        string untouched = progress.SaveString();
        progress.MarkMansionCandleReceived();
        progress.MarkMansionCandlePlaced();
        progress.MarkMansionTravelerHeard();
        string heard = progress.SaveString();
        progress.MarkMansionBowlTaken();
        string taken = progress.SaveString();
        require(CharacterProgression.TryLoad(taken, out var legacy) && legacy.SaveString() == taken &&
            !legacy.TryGetSection(section, out _) && !legacy.MansionGuestBookMatched, "mansion-guest-book-absent-until-the-player-acts");
        progress.MarkMansionGuestBookMatched();
        string matched = progress.SaveString();
        require(matched != taken && CharacterProgression.TryLoad(matched, out var matchedLoad) && matchedLoad.SaveString() == matched &&
            matchedLoad.MansionGuestBookMatched && matchedLoad.MansionBowlTaken &&
            matchedLoad.TryGetSection(section, out var stage) && stage == "matched", "mansion-guest-book-matched-layout-free-roundtrip");
        // A route parked at the reading table keeps its nine-field token next to the new section.
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 452297, 598258, 0x2687, 69, 20000, 0);
        string routed = progress.SaveString();
        string token = progress.ResourceLandRoute.Value.Token();
        require(CharacterProgression.TryLoad(routed, out var routedLoad) && routedLoad.SaveString() == routed &&
            routedLoad.MansionGuestBookMatched && routedLoad.ResourceLandRoute.Value.Token() == token &&
            token.Split('|').Length == 9, "mansion-guest-book-route-at-table-roundtrip");
        foreach (var value in new[] { "unknown", "", "Matched", "matched ", "heard", "taken" })
        {
            require(CharacterProgression.TryLoad(matched, out var bad), "mansion-guest-book-invalid-fixture");
            bad.SetSection(section, value);
            require(!CharacterProgression.TryLoad(bad.SaveString(), out _), "mansion-guest-book-invalid-stage-rejected-" + value);
        }
        require(CharacterProgression.TryLoad(heard, out var noBowl) && !noBowl.MansionBowlTaken, "mansion-guest-book-no-bowl-fixture");
        noBowl.SetSection(section, "matched");
        require(!CharacterProgression.TryLoad(noBowl.SaveString(), out _), "mansion-guest-book-rejects-matched-without-bowl");
        require(CharacterProgression.TryLoad(untouched, out var orphan), "mansion-guest-book-orphan-fixture");
        orphan.SetSection(section, "matched");
        require(!CharacterProgression.TryLoad(orphan.SaveString(), out _), "mansion-guest-book-without-earlier-mansion-steps-rejected");
    }

    // World point of a point in the imported hall's frame (Mansion root, yaw 12 degrees), as ResourceLandExpedition reads it.
    private static (long X, long Z) World(long localX, long localZ) =>
        (452968 + (localX * 9781 + localZ * 2079) / 10000, 559225 + (localZ * 9781 - localX * 2079) / 10000);

    /// <summary>Layout-free: the optional sky-time field of the route token and its strict reading.</summary>
    private static void SkyOrbitToken(Action<bool, string> require)
    {
        string head = ResourceLandRouteState.RouteId + "|" + ResourceLandRouteState.LayoutHash + "|0000000000002687|69|20000|0";
        string legacy = head + "|wildwood|447723|549880";
        require(ResourceLandRouteState.TryRead(legacy, out var old) && old.SkyTicks == 0 && old.Token() == legacy,
            "wildwood-orbit-legacy-nine-field-token-byte-identical");
        var moved = new ResourceLandRouteState(false, 447723, 549880, 0x2687, 69, 20000, 0, 1234);
        string token = moved.Token();
        require(token == head + "|n1234|wildwood|447723|549880", "wildwood-orbit-token-writes-sky-time-before-the-mode");
        require(ResourceLandRouteState.TryRead(token, out var read) && read.SkyTicks == 1234 && read.Token() == token &&
            !read.InMansion && read.Xmm == 447723 && read.Zmm == 549880 && read.ParkedTick == 69, "wildwood-orbit-token-canonical-roundtrip");
        ulong last = WorldSkyClock.TicksPerLunarCycle - 1;
        require(ResourceLandRouteState.TryRead(head + "|n" + last + "|mansion|447723|549880", out var longest) && longest.SkyTicks == last &&
            longest.InMansion, "wildwood-orbit-token-accepts-the-last-tick-of-a-lunar-cycle");
        foreach (string bad in new[] { "n0", "n01", "n" + WorldSkyClock.TicksPerLunarCycle, "n-1", "n", "1234", "N1234", "n12 34", "n+5" })
            require(!ResourceLandRouteState.TryRead(head + "|" + bad + "|wildwood|447723|549880", out _),
                "wildwood-orbit-token-rejects-" + bad);
        require(!ResourceLandRouteState.TryRead(head + "|n5|n6|wildwood|447723|549880", out _) &&
            !ResourceLandRouteState.TryRead(head + "|wildwood|n5|447723|549880", out _), "wildwood-orbit-token-rejects-misplaced-fields");

        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-orbit-village-entry");
        progress.ResourceLandRoute = new ResourceLandRouteState(true, 447723, 549880, 0x2687, 69, 20000, 0, 57599);
        string save = progress.SaveString();
        require(CharacterProgression.TryLoad(save, out var loaded) && loaded.SaveString() == save &&
            loaded.ResourceLandRoute.Value.SkyTicks == 57599, "wildwood-orbit-full-save-roundtrip");
        // An old in-house Wildwood point moves to the approach and keeps its sky time.
        var inHouse = new ResourceLandRouteState(false, 459569, 594862, 0x2687, 69, 20000, 0, 77);
        require(ResourceLandRouteState.TryRead(inHouse.Token(), out var covered) && covered.Resumed().SkyTicks == 77 &&
            covered.Resumed().Xmm == ResourceLandExpedition.MansionApproachXmm, "wildwood-orbit-survives-the-move-to-the-approach");
    }

    /// <summary>Needs the authored Wildwood heights: the outing's sky time moves the moon while the village stays parked.</summary>
    private static void AuthoredSkyOrbit(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "wildwood-orbit-authored-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "wildwood-orbit-authored-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        ulong villageSky = WorldSkyClock.CurrentPhaseTicks(village), villageMoon = WorldSkyClock.CurrentLunarTicks(village);
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "wildwood-orbit-bind-authored-layout");
        ulong parkedTick = village.CurrentTick, parkedForge = progress.Social.Forge.ProcessedTicks;
        ulong hash = village.ComputeWorldHash();
        var first = progress.ResourceLandRoute.Value;
        require(first.SkyTicks == 0 && !first.Token().Contains("|n") && WorldSkyClock.CurrentPhaseTicks(village) == villageSky,
            "wildwood-orbit-fresh-outing-starts-at-the-village-sky");
        land.AdvanceSkyTick();
        require(WorldSkyClock.CurrentPhaseTicks(village) == WorldSkyClock.PhaseTicks(villageSky + 1) &&
            WorldSkyClock.CurrentLunarTicks(village) == WorldSkyClock.LunarTicks(villageMoon + 1) &&
            village.CurrentTick == parkedTick && progress.Social.Forge.ProcessedTicks == parkedForge &&
            village.ComputeWorldHash() == hash, "wildwood-orbit-moves-the-moon-with-the-village-parked");
        require(progress.ResourceLandRoute.Value.Token() == first.Token(), "wildwood-orbit-idle-sky-leaves-the-saved-route-alone");
        land.RecordSkyAtCheckpoint();
        var recorded = progress.ResourceLandRoute.Value;
        require(recorded.SkyTicks == 1 && ResourceLandRouteState.TryRead(recorded.Token(), out var decoded) &&
            decoded.Token() == recorded.Token(), "wildwood-orbit-save-point-records-the-sky-time");
        string save = progress.SaveString();
        require(CharacterProgression.TryLoad(save, out var reloaded) && reloaded.SaveString() == save, "wildwood-orbit-checkpoint-roundtrip");
        var rebound = new ArenaSimulation(9863, reloaded);
        var resumed = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(resumed.TryBind(rebound) && resumed.SkyTicks == 1 &&
            WorldSkyClock.CurrentPhaseTicks(rebound) == WorldSkyClock.CurrentPhaseTicks(village) &&
            WorldSkyClock.CurrentLunarTicks(rebound) == WorldSkyClock.CurrentLunarTicks(village), "wildwood-orbit-resumes-on-the-same-sky");
        for (ulong i = 1; i < WorldSkyClock.TicksPerLunarCycle; i++) land.AdvanceSkyTick();
        land.RecordSkyAtCheckpoint();
        require(land.SkyTicks == 0 && progress.ResourceLandRoute.Value.Token() == first.Token() &&
            WorldSkyClock.CurrentLunarTicks(village) == villageMoon, "wildwood-orbit-a-full-lunar-cycle-wraps-to-the-plain-token");
        land.AdvanceSkyTick();
        require(land.TryReturn() && land.SkyTicks == 0 && progress.ResourceLandRoute == null &&
            WorldSkyClock.CurrentPhaseTicks(village) == villageSky, "wildwood-orbit-return-shows-the-parked-village-sky");
    }

    /// <summary>Needs the authored Wildwood heights: the candle, traveler and bowl through real fixed-tick moves.</summary>
    private static void AuthoredVestibule(Action<bool, string> require)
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
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(village), "mansion-candle-bind-authored-layout");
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
        require(progress.ResourceLandRoute.Value.Token().Split('|').Length == 9, "mansion-route-token-keeps-nine-fields");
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
        var noBowlLand = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(noBowlLand.TryBind(noBowlGame) && noBowlLand.AtMansionGuestBook && !Invoke(inspectBook, noBowlLand),
            "mansion-guest-book-requires-the-wooden-bowl");
        // A guard fight blocks the comparison (the editor's ActiveEncounterIndex rule); the side chamber's Hüter is the Mansion guard.
        var guard = ResourceLandExpedition.Watch[5];
        var calm = progress.WildwoodFight;
        progress.WildwoodFight = new WildwoodFightState(village.PlayerHealth, 0x4755455354UL) { Active = 5, X = guard.HomeX, Z = guard.HomeZ };
        string fighting = progress.SaveString();
        require(guard.Mansion && land.ActiveEncounterIndex == 5 && land.AtMansionGuestBook && !land.CanInspectMansionGuestBook &&
            !Invoke(inspectBook, land) && fighting == progress.SaveString() && !progress.MansionGuestBookMatched,
            "mansion-guest-book-refused-during-guard-encounter");
        progress.WildwoodFight = calm;
        require(progress.SaveString() == atBook && land.CanInspectMansionGuestBook, "mansion-guest-book-open-after-the-fight");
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
    }

    /// <summary>Needs the authored Wildwood heights: an old save with a Wildwood point in the reading room loads, binds with the
    /// hero at the Mansion approach and saves the approach.</summary>
    private static void AuthoredOldSaveInHouse(Action<bool, string> require)
    {
        var progress = CharacterProgression.CreateEntryProfile();
        require(progress.EnterVillage(), "mansion-old-save-village-entry");
        progress.Social.EnableForge();
        var village = new ArenaSimulation(9863, progress);
        require(village.CompleteArrivalScene(), "mansion-old-save-village-arrival");
        village.SetMoveInput(10000, 0);
        for (int i = 0; i < 52 && village.PlayerXmm < 19500; i++) village.Step();
        village.SetMoveInput(0, 10000);
        for (int i = 0; i < 52 && village.PlayerZmm < -350; i++) village.Step();
        village.SetMoveInput(0, 0);
        require(ResourceLandExpedition.CanDepart(village), "mansion-old-save-real-village-gate");
        progress.ResourceLandRoute = new ResourceLandRouteState(false, 459569, 594862, village.ResourceLandWorldSeed,
            village.CurrentTick, (int)village.PlayerXmm, (int)village.PlayerZmm);
        string old = progress.SaveString();
        require(CharacterProgression.TryLoad(old, out var resumed), "mansion-old-save-in-house-loads");
        var again = new ArenaSimulation(9863, resumed);
        again.CompleteArrivalScene();
        var land = new ResourceLandExpedition(File.ReadAllBytes(WildwoodLayoutPath));
        require(land.TryBind(again) && !land.InMansion && land.Xmm == ResourceLandExpedition.MansionApproachXmm &&
            land.Zmm == ResourceLandExpedition.MansionApproachZmm && land.AtMansionApproach && !land.UnderMansionRoof,
            "mansion-old-save-in-house-hero-stands-at-approach");
        string next = resumed.SaveString();
        require(next != old && CharacterProgression.TryLoad(next, out var reread) && reread.SaveString() == next &&
            reread.TryGetSection("resource-land.v1", out var nextToken) &&
            nextToken.EndsWith("|wildwood|447723|549880", StringComparison.Ordinal), "mansion-old-save-in-house-next-save-writes-approach");
    }

    /// <summary>Layout-free: every mansion room is reachable on fixed ticks and the walls around them stay closed.</summary>
    private static void PassageWalk(Action<bool, string> require)
    {
        require(!ResourceLandExpedition.ValidPosition(456393, 562634, false),
            "mansion-vestibule-requires-active-route");
        require(ResourceLandExpedition.ValidPosition(456393, 562634, true),
            "mansion-vestibule-target-walkable");
        require(!ResourceLandExpedition.ValidPosition(452968, 559225, true),
            "mansion-shell-remains-blocked");
        require(!ResourceLandExpedition.ValidPosition(458886, 562057, true),
            "mansion-side-wall-remains-blocked");
        // Far across the Wildwood this point projects onto the door corridor; squaring its cross product used to overflow.
        require(!ResourceLandExpedition.MansionPassage(643900, 379900) && !ResourceLandExpedition.ValidPosition(643900, 379900, true),
            "mansion-door-corridor-far-point-rejected-without-overflow");
        require(!ResourceLandExpedition.UnderMansionRoofAt(ResourceLandExpedition.MansionApproachXmm,
            ResourceLandExpedition.MansionApproachZmm), "mansion-approach-under-open-sky");
        // The front door's threshold, the corridor's far end, still lies in front of the door's plane.
        require(ResourceLandExpedition.MansionPassage(455414, 558705) && !ResourceLandExpedition.UnderMansionRoofAt(455414, 558705),
            "mansion-door-threshold-under-open-sky");
        require(ResourceLandExpedition.UnderMansionRoofAt(456393, 562634), "mansion-vestibule-target-under-roof");

        long x = ResourceLandExpedition.MansionApproachXmm;
        long z = ResourceLandExpedition.MansionApproachZmm;
        for (int tick = 0; tick < 18; tick++)
        {
            x += 438;
            z += 438;
            require(ResourceLandExpedition.ValidPosition(x, z, true),
                "mansion-corridor-diagonal-tick-" + tick);
            require(!ResourceLandExpedition.UnderMansionRoofAt(x, z), "mansion-corridor-open-sky-tick-" + tick);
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
        foreach (var room in RoomTargets)
        {
            require(ResourceLandExpedition.UnderMansionRoofAt(room.X, room.Z), "mansion-room-under-roof-" + room.Name);
            require(!ResourceLandExpedition.ValidPosition(room.X, room.Z, false), "mansion-room-closed-from-wildwood-" + room.Name);
        }
    }

    /// <summary>Layout-free: from the bowl in the first room the reader reaches the reading table on fixed ticks under the roof
    /// (the walk of the authored test and the PlayMode route). No tick of that way and not the table itself lies within the
    /// leash of a Mansion guard, so the side chamber's Hüter (Watch[5]) can neither spot nor follow the reader there.</summary>
    private static void GuestBookApproach(Action<bool, string> require)
    {
        // Review 2026-12-05: the book is read inside the reading room, not through its west wall from the next room.
        require(ResourceLandExpedition.MansionGuestBookReachAt(452297, 598258), "guest-book-reachable-at-the-reading-table");
        require(!ResourceLandExpedition.MansionGuestBookReachAt(449922, 599095) && ResourceLandExpedition.UnderMansionRoofAt(449922, 599095),
            "guest-book-not-through-the-west-wall-from-the-next-room");
        long x = 459013, z = 574734, nearest = long.MaxValue;
        int ticks = 0;
        var legs = new (string Name, int Ticks, long Dx, long Dz)[] {
            ("dining-hall", 24, 131, 605), ("north-gallery", 8, 606, -128), ("west-library-door", 8, 131, 605),
            ("reading-room", 26, -606, 128), ("table", 3, 0, 620) };
        long Nearest(long px, long pz)
        {
            long best = long.MaxValue;
            foreach (var guard in ResourceLandExpedition.Watch)
            {
                if (!guard.Mansion) continue;
                long dx = px - guard.HomeX, dz = pz - guard.HomeZ;
                best = Math.Min(best, FixedMath.IntegerSqrt(dx * dx + dz * dz) - (guard.AlertMm + 600));
            }
            return best;
        }
        foreach (var leg in legs)
            for (int tick = 0; tick < leg.Ticks; tick++, ticks++)
            {
                x += leg.Dx;
                z += leg.Dz;
                require(ResourceLandExpedition.ValidPosition(x, z, true) && ResourceLandExpedition.UnderMansionRoofAt(x, z),
                    "mansion-guest-book-approach-" + leg.Name + "-tick-" + tick);
                nearest = Math.Min(nearest, Nearest(x, z));
            }
        require(x == 452297 && z == 598258, "mansion-guest-book-approach-fixed-tick-target");
        long bx = x - ResourceLandExpedition.MansionGuestBookXmm, bz = z - ResourceLandExpedition.MansionGuestBookZmm;
        require(bx * bx + bz * bz <= 1500L * 1500L, "mansion-guest-book-table-within-reach");
        long table = Nearest(ResourceLandExpedition.MansionGuestBookXmm, ResourceLandExpedition.MansionGuestBookZmm);
        Console.WriteLine("GUEST_BOOK_APPROACH " + ticks + " ticks; closest Mansion guard leash margin " + nearest +
            " mm on the way, " + table + " mm at the table");
        require(nearest > 0 && table > 0, "mansion-guest-book-way-outside-mansion-guard-leash");
    }

    /// <summary>Layout-free: on the Wildwood route the house is solid up to the art's outer wall faces plus the hero's radius.
    /// Walking at each wing side from the open forest (fixed 620-mm ticks along the hall's frame) stops within one tick of
    /// that face minus 450 mm and never closer. Faces in the hall's frame, read from the room prefabs' wall colliders. The
    /// side chamber's south side has no wall (its floor ends at local Z 19300); there the second room's rectangle of the
    /// Mansion route (from local Z 18500) is the edge, so the Wildwood never reaches a point under the roof.</summary>
    private static void WildwoodWingWalls(Action<bool, string> require)
    {
        const long r = ArenaSimulation.PlayerRadiusMm;
        // Start in the hall's frame; the walk runs along local X (+1 east, -1 west) or local Z (+1 north, -1 south).
        // Limit: the last centre coordinate allowed on that line, an outer face one radius away on the approach side.
        var approaches = new (string Name, long LocalX, long LocalZ, bool AlongX, int Sign, long Limit)[] {
            ("corridor-from-west", -6000, 12000, true, 1, -205 - r),
            ("vestibule-from-east", 9000, 8000, true, -1, 5163 + r),
            ("side-chamber-from-south", 8000, 6000, false, 1, 18500 - 1),
            ("side-chamber-from-east", 20000, 22000, true, -1, 12395 + r),
            ("side-chamber-end-wall-from-east", 20000, 25800, true, -1, 12501 + r),
            ("dining-hall-from-east", 20000, 31000, true, -1, 12395 + r),
            ("dining-hall-from-north", 6000, 41000, false, -1, 37963 + r),
            ("dining-hall-corner-post-from-north", 1200, 40500, false, -1, 38500 + r),
            ("west-wing-from-east", 6000, 40000, true, -1, 205 + r),
            ("reading-room-from-south", -5000, 26000, false, 1, 28037 - r),
            ("west-library-from-south", -10000, 26000, false, 1, 28037 - r),
            ("ancestor-gallery-from-south", -18000, 26000, false, 1, 28037 - r),
            ("west-chapel-from-south", -30000, 26000, false, 1, 28037 - r),
            ("sacristy-from-south", -42000, 26000, false, 1, 28037 - r),
            ("sacristy-from-west", -52000, 29000, true, 1, -48353 - r)
        };
        foreach (var a in approaches)
        {
            var (x, z) = World(a.LocalX, a.LocalZ);
            long stepX = a.AlongX ? a.Sign * 606 : a.Sign * 131, stepZ = a.AlongX ? -a.Sign * 128 : a.Sign * 605;
            require(ResourceLandExpedition.ValidPosition(x, z, false), "wildwood-wing-start-open-" + a.Name);
            int ticks = 0;
            while (ticks < 40 && ResourceLandExpedition.ValidPosition(x + stepX, z + stepZ, false))
            {
                x += stepX;
                z += stepZ;
                ticks++;
            }
            ResourceLandExpedition.MansionLocal(x, z, out long stopX, out long stopZ);
            ResourceLandExpedition.MansionLocal(x + stepX, z + stepZ, out long nextX, out long nextZ);
            long stop = a.AlongX ? stopX : stopZ, next = a.AlongX ? nextX : nextZ, limit = a.Limit;
            require(ticks > 0 && ticks < 40 && a.Sign * (limit - stop) >= 0 && a.Sign * (limit - stop) < 620 &&
                a.Sign * (next - limit) > 0 && !ResourceLandExpedition.UnderMansionRoofAt(x, z),
                "wildwood-wing-stops-at-outer-face-minus-radius-" + a.Name);
        }
        // The west wing's north wall (local Z 40963) lies so far north that a body clear of it would stand off the layout.
        foreach (long localX in new[] { 655L, -6000L, -18000L, -30000L, -42000L, -48803L })
        {
            var (x, z) = World(localX, 40963 + r);
            require(z > 599760 - r && !ResourceLandExpedition.ValidPosition(x, z, false), "wildwood-west-wing-north-face-beyond-bound-" + localX);
        }
    }
}
