using System;
using System.Numerics;
using AreArpg.Core;

internal static class HungerJourneyTests
{
    /// <summary>Exercise actual travel, resource transactions and reloads; NPC positioning is a labelled contact fixture.</summary>
    public static void Run(Action<bool, string> check)
    {
        CheckStreetStride(check);
        TrailMarkerStandsBesideTheAshRoad(check);
        foreach (long x in new long[] { -10500, -2500 })
            foreach (long z in new long[] { 2900, 7200 })
            {
                check(!ArenaSimulation.CanStandInHungerRegion(4, x, z), "mill-refuge-post-is-solid");
                check(ArenaSimulation.CanStandInHungerRegion(3, x, z), "mill-refuge-post-only-at-mill");
                check(!ArenaSimulation.CanStandInHungerRegion(4, x + 120 + ArenaSimulation.PlayerRadiusMm, z), "mill-refuge-post-includes-player-radius");
                check(ArenaSimulation.CanStandInHungerRegion(4, x + 121 + ArenaSimulation.PlayerRadiusMm, z), "mill-refuge-post-edge-is-bounded");
            }
        foreach (long z in new long[] { -24000, -2000, 2900, 5000, 7200, 24000 })
            check(ArenaSimulation.CanStandInHungerRegion(4, 0, z), "mill-refuge-central-path-stays-open");
        check(ArenaSimulation.CanStandInHungerRegion(4, -4000, -2000) && ArenaSimulation.CanStandInHungerRegion(4, -4000, 5000),
            "mill-refuge-existing-clues-stay-reachable");
        foreach (HungerAction decision in new[] { HungerAction.Reveal, HungerAction.Protect, HungerAction.Replace })
        {
            var w = Village();
            string untouched = w.Progression.SaveString();
            check(untouched.StartsWith("AC8|"), "hunger-untouched-ac8-stays-byte-compatible");
            check(!w.ActOnHunger(HungerAction.HearIlyan).Accepted && w.Progression.SaveString() == untouched, "hunger-no-remote-conversation");
            Contact(w, 0);
            check(w.ActOnHunger(HungerAction.HearIlyan).Accepted, "hunger-local-ilyan-clue");
            check(w.Progression.SaveString().StartsWith("AC9|"), "hunger-explicit-save-version");
            string learned = w.Progression.SaveString();
            check(!w.ActOnHunger(HungerAction.HearIlyan).Accepted && w.Progression.SaveString() == learned, "hunger-clue-idempotent");
            Move(w, 0, 24000);
            var road = w.TryTraversePassage();
            check(road != null && road.Progression.EntryAct == 3 && !road.AtAnyPassage, "hunger-road-without-immediate-bounce");
            check(w.Progression.EntryAct == 2, "hunger-old-checkpoint-immutable");
            check(!road.ActOnHunger(HungerAction.InspectTrail).Accepted &&
                !road.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _), "hunger-clue-needs-proximity");
            Move(road, 0, 24000);
            check(road.TryTraversePassage() == null, "hunger-road-forward-gated-by-clue");
            Move(road, -1500, -2000);
            check(!road.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _) &&
                !road.ActOnHunger(HungerAction.InspectTrail).Accepted, "hunger-clue-range-is-centred-on-the-visible-bandage");
            Move(road, 0, -2000);
            check(road.TryGetWorldStorySite(HungerAction.InspectTrail, out var tx, out var tz, out var speaker) &&
                tx == ArenaSimulation.AshRoadBandageXmm && tz == ArenaSimulation.AshRoadBandageZmm && speaker == -1, "world-tap-waymark-anchor");
            check(road.ActOnHunger(HungerAction.InspectTrail).Accepted &&
                !road.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _), "hunger-trail-found");
            Move(road, 0, 24000);
            var mill = road.TryTraversePassage();
            // Only the mill's own wayside groups (owner decision of 10 December 2026) wait there: no crypt roster, no NPC.
            check(mill != null && mill.Progression.EntryAct == 4 && mill.Monsters.Count == 5 && mill.Monsters.TrueForAll(m => m.Id >= ArenaSimulation.WaysideFirstId) && mill.Npcs.Count == 0, "hunger-no-duplicate-crypt-or-npc-at-mill");
            check(mill.HungerShelterPatients == 3, "hunger-three-patients-on-first-visit");
            check(!mill.CanStand(10500, 5000) && mill.CanStand(0, 5000), "hunger-mill-footprint-core");
            Move(mill, -2500, 1000);
            mill.SetMoveInput(0, 10000);
            for (int tick = 0; tick < 20; tick++) mill.Step();
            mill.SetMoveInput(0, 0);
            check(mill.PlayerZmm < 2900 && mill.PlayerZmm >= 2000, "mill-refuge-post-blocks-real-movement");
            Move(mill, 0, mill.PlayerZmm);
            Move(mill, 0, -2000); Move(mill, -4000, -2000);
            check(mill.ActOnHunger(HungerAction.InspectShelter).Accepted, "hunger-shelter-evidence");
            Move(mill, -4000, 5000);
            check(!mill.ActOnHunger(HungerAction.InspectBeds).Accepted, "hunger-missing-patients-after-supply-choice");
            Move(mill, 0, 5000); Move(mill, 0, -24000);
            road = mill.TryTraversePassage();
            check(road != null && road.Progression.EntryAct == 3 && road.PlayerZmm == 21000 && !road.AtAnyPassage, "hunger-return-arrival-outside-trigger");
            check(CharacterProgression.TryLoad(road.Progression.SaveString(), out var loaded) && loaded.EntryFromNorth &&
                loaded.SaveString() == road.Progression.SaveString(), "hunger-return-save-roundtrip");
            Move(road, 0, -24000); w = road.TryTraversePassage();
            check(w != null && w.Progression.EntryAct == 2 && w.Progression.HungerStage == 3, "hunger-return-to-real-village");
            Contact(w, decision == HungerAction.Protect ? 0 : 1);
            var before = w.Progression.Social.Provisions;
            int missing = SocialLedger.CampCapacity - w.Progression.Social.CampProvisions;
            string dorn = w.Progression.Social.GetMemory(2).Token();
            check(w.ActOnHunger(decision).Accepted, "hunger-choice-" + decision);
            check(w.Progression.Social.GetMemory(2).Token() == dorn, "hunger-no-telepathic-guard-" + decision);
            check(w.Progression.Social.Provisions == before - (decision == HungerAction.Replace ? missing : 0), "hunger-exact-supply-conservation-" + decision);
            string chosen = w.Progression.SaveString();
            foreach (var other in new[] { HungerAction.Reveal, HungerAction.Protect, HungerAction.Replace })
                check(!w.ActOnHunger(other).Accepted && w.Progression.SaveString() == chosen, "hunger-no-repeated-choice-" + other);
            check(CharacterProgression.TryLoad(chosen, out var choiceLoaded) && choiceLoaded.SaveString() == chosen, "hunger-choice-roundtrip");
            w = new ArenaSimulation(123, choiceLoaded, BigInteger.One, LootCatalog.Version1);
            var replay = new ArenaSimulation(123, Load(chosen), BigInteger.One, LootCatalog.Version1);
            for (int tick = 0; tick < 25; tick++)
            {
                w.SetMoveInput(0, 10000); replay.SetMoveInput(0, 10000); w.Step(); replay.Step();
                check(w.ComputeWorldHash() == replay.ComputeWorldHash(), "hunger-replay-" + decision + "-" + tick);
            }
            Move(w, 0, 24000); road = w.TryTraversePassage();
            Move(road, 0, 24000); mill = road.TryTraversePassage();
            Move(mill, 0, 5000); Move(mill, -4000, 5000);
            check(mill.HungerShelterPatients == 2, "hunger-one-missing-on-return-" + decision);
            Move(mill, -4000, 14400); Move(mill, -14500, 14400);
            string beforeBeds = mill.Progression.SaveString();
            check(mill.TryTraverseMillShortcut() == null && mill.Progression.SaveString() == beforeBeds,
                "mill-shortcut-locked-until-empty-beds-" + decision);
            Move(mill, -4000, 14400); Move(mill, -4000, 5000);
            check(mill.ActOnHunger(HungerAction.InspectBeds).Accepted && mill.Progression.HungerStage == 4, "hunger-missing-patients-discovered-" + decision);
            check(CharacterProgression.TryLoad(mill.Progression.SaveString(), out _), "hunger-final-checkpoint-loadable");
            check(mill.TryTraverseMillShortcut() == null, "mill-shortcut-requires-local-contact-" + decision);
            Move(mill, -4000, 14400); Move(mill, -14500, 14400);
            string completedMill = mill.Progression.SaveString();
            var shortcut = mill.TryTraverseMillShortcut();
            check(shortcut != null && shortcut.Progression.EntryAct == 2 && shortcut.Progression.HungerStage == 4 &&
                  shortcut.Progression.SupplyChoice == mill.Progression.SupplyChoice,
                "mill-shortcut-returns-directly-to-village-" + decision);
            check(mill.TryTraversePassage() == null && mill.Progression.SaveString() == completedMill &&
                  shortcut.Progression.Social.Provisions == mill.Progression.Social.Provisions &&
                  shortcut.PlayerHealth == mill.PlayerHealth && shortcut.Resource == mill.Resource && !shortcut.AtAnyPassage,
                "mill-shortcut-preserves-origin-and-resources-" + decision);
            string villageSave = shortcut.Progression.SaveString();
            var reloadedVillage = Load(villageSave);
            check(reloadedVillage.SaveString() == villageSave && reloadedVillage.EntryAct == 2 &&
                  reloadedVillage.HungerStage == 4 && reloadedVillage.SupplyChoice == mill.Progression.SupplyChoice,
                "mill-shortcut-destination-reloads-" + decision);
            var regions = reloadedVillage.Regions;
            check(regions.CanTransition(RegionNetwork.Aschengrenze, RegionNetwork.AlteMuehle, 2) &&
                  regions.CanTransition(RegionNetwork.AlteMuehle, RegionNetwork.AlterSpeicher, 2) &&
                  !regions.IsUnlocked(RegionNetwork.VerborgeneKrypta, 2),
                "hub-retains-authored-unlocks-after-shortcut-and-reload-" + decision);
            Move(mill, 0, 14400);
            Move(mill, 0, 5000); Move(mill, 0, 24000);
            check(mill.TryTraversePassage()?.Progression.EntryAct == 5, "hunger-missing-patients-open-store-passage");
            foreach (string invalid in new[] { "1,5,0,4,1", "1,4,1,3,0", "1,4,0,1,0", "1,3,0,2,2", "1,2,0,4,0", "1,02,0,3,0", "2,2,0,3,0" })
            {
                var f = chosen.Split('|'); f[15] = invalid;
                check(!CharacterProgression.TryLoad(Sign(f), out _), "hunger-reject-invalid-state-" + invalid);
            }
        }
        var p = Village(); Contact(p, 0); p.ActOnHunger(HungerAction.HearIlyan);
        p.Progression.DiscoverHungerClue(); p.Progression.DiscoverHungerClue(); // Explicit late-quest fixture.
        Contact(p, 1);
        while (p.Progression.Social.Provisions > 0) { p.Progression.Social.GetMemory(0).Hunger = 800; p.Progression.Social.Help(0); }
        string empty = p.Progression.SaveString();
        check(!p.ActOnHunger(HungerAction.Replace).Accepted && empty == p.Progression.SaveString(), "hunger-insufficient-rations-atomic");
    }

    // The seven-crossing trace recorded (+1, +620) millimetres just beyond
    // the old gate band. Replay the near-axis input on each connected street.
    private static void CheckStreetStride(Action<bool, string> check)
    {
        var violations = new System.Collections.Generic.List<string>();
        foreach (int act in new[] { 3, 4, 2 })
        {
            var profile = CharacterProgression.CreateEntryProfile();
            check(profile.EnterVillage(), "street-village-878-" + act);
            profile.Social.EnableForge();
            check(new ArenaSimulation(123, profile).CompleteArrivalScene(),
                "street-arrival-878-" + act);
            profile.UseCombatV2();
            for (int clue = 2; clue < act; clue++) profile.DiscoverHungerClue();
            if (act != 2) profile.TravelHunger(act, false);
            string saved = profile.SaveString();
            foreach (int sign in new[] { 1, -1 })
            foreach (int side in new[] { 17, -17, 0 })
            {
                var game = new ArenaSimulation(123, Load(saved), BigInteger.One, LootCatalog.Version1);
                Move(game, 0, -6000);
                var before = OpenWorldPilotProjection.Capture(game);
                ulong tick = game.CurrentTick;
                game.SetMoveInput(side, sign * 10000);
                game.Step();
                var after = OpenWorldPilotProjection.Capture(game);
                long x = after.WorldXmm - before.WorldXmm, z = after.WorldZmm - before.WorldZmm;
                long speed = ArenaSimulation.PlayerSpeedMmPerTick * game.Progression.MoveSpeedBp / 10000;
                string id = $"street-878-{act}-{sign}-{side}";
                check(ArenaSimulation.TickMs == 100 && game.CurrentTick == tick + 1 &&
                    before.HasWorldPose && before.Location == after.Location && game.Progression.EntryAct == act &&
                    speed == 620 && x == Math.Sign(side) && z * sign >= speed - 1, id + "-actual-input");
                if (x * x + z * z > speed * speed || (side == 0 && z != sign * speed))
                    violations.Add($"{id} ({x},{z})");
            }
            check(Load(saved).SaveString() == saved, "street-878-unchanged-save-" + act);
        }
        check(violations.Count == 0, "street-878-equipped-stride " + string.Join(", ", violations));
    }

    /// <summary>Establish a village through the real kill, pickup and entry transition, using explicit enemy fixtures.</summary>
    private static ArenaSimulation Village()
    {
        var w = new ArenaSimulation(123, CharacterProgression.CreateEntryProfile(), BigInteger.One, LootCatalog.Version1);
        foreach (var enemy in w.Monsters) { enemy.Xmm = 1000; enemy.Zmm = 0; enemy.Health = 1; }
        w.ActivateSkill(3);
        for (int i = 0; i < 3; i++) w.TryCollectLoot();
        return w.TryAdvanceCrypt();
    }

    /// <summary>Arrange only an NPC contact; actions, distance validation and resources use actual production code.</summary>
    private static void Contact(ArenaSimulation w, int id)
    { var npc = w.Npcs.Find(n => n.Id == id); npc.Xmm = w.PlayerXmm + 1000; npc.Zmm = w.PlayerZmm; npc.InteractionCooldownTicks = 0; }

    /// <summary>Travel via actual fixed-tick movement rather than teleporting the player.</summary>
    private static void Move(ArenaSimulation w, long x, long z)
    {
        for (int tick = 0; tick < 150; tick++)
        {
            long dx = x - w.PlayerXmm, dz = z - w.PlayerZmm;
            if (Math.Abs(dx) < 600 && Math.Abs(dz) < 600) { w.SetMoveInput(0, 0); return; }
            w.SetMoveInput(Math.Abs(dx) < 500 ? 0 : Math.Sign(dx) * 10000, Math.Abs(dz) < 500 ? 0 : Math.Sign(dz) * 10000); w.Step();
        }
        throw new InvalidOperationException("Movement did not reach " + x + "," + z);
    }

    /// <summary>Independently reload a serialized progression for replay comparisons.</summary>
    private static CharacterProgression Load(string save)
    { if (!CharacterProgression.TryLoad(save, out var p)) throw new InvalidOperationException("Invalid test checkpoint"); return p; }

    /// <summary>Re-sign malformed semantic fixtures to exercise more than checksum detection.</summary>
    private static string Sign(string[] fields)
    {
        string payload = string.Join("|", fields, 0, fields.Length - 1); ulong hash = 14695981039346656037UL;
        unchecked { foreach (byte value in System.Text.Encoding.UTF8.GetBytes(payload)) { hash ^= value; hash *= 1099511628211UL; } }
        return payload + "|" + hash.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Issue #305 (owner's stream of Play 1.0.3): the bandage to find hung in the middle of a wooden way marker that stood
    /// in the middle of the road. The marker stands beside the paving, the bandage's loose end hangs on its road side, and
    /// the hero still reads it from the road.
    /// </summary>
    private static void TrailMarkerStandsBesideTheAshRoad(Action<bool, string> check)
    {
        long post = ArenaSimulation.AshRoadTrailMarkerXmm, half = ArenaSimulation.AshRoadTrailMarkerHalfWidthMm;
        long site = ArenaSimulation.AshRoadBandageXmm;
        check(post - half >= ArenaSimulation.AshRoadPavingHalfWidthMm, "ash-road-trail-marker-stands-beside-the-paving");
        check(site < post - half && post - site <= 400, "ash-road-bandage-hangs-on-the-marker's-road-side-not-inside-it");
        long reach = ArenaSimulation.AshRoadTrailReachMm;
        check(site * site + 1500L * 1500L <= reach * reach, "ash-road-bandage-is-in-reach-along-three-metres-of-the-road's-centre-line");

        var w = Village();
        Contact(w, 0);
        w.ActOnHunger(HungerAction.HearIlyan);
        Move(w, 0, 24000);
        var road = w.TryTraversePassage();
        // Move() stops up to 0.6 m short on each axis: the places below leave that much room on every side.
        Move(road, 300, ArenaSimulation.AshRoadBandageZmm);
        check(road.TryGetWorldStorySite(HungerAction.InspectTrail, out long x, out long z, out _) &&
            x == site && z == ArenaSimulation.AshRoadBandageZmm, "ash-road-bandage-site-follows-the-marker");
        Move(road, -ArenaSimulation.AshRoadPavingHalfWidthMm, ArenaSimulation.AshRoadBandageZmm);
        check(!road.TryGetWorldStorySite(HungerAction.InspectTrail, out _, out _, out _), "ash-road-bandage-is-out-of-reach-from-the-far-edge-of-the-road");
        Move(road, 300, ArenaSimulation.AshRoadBandageZmm);
        check(road.PlayerXmm < ArenaSimulation.AshRoadPavingHalfWidthMm && road.ActOnHunger(HungerAction.InspectTrail).Accepted,
            "ash-road-bandage-is-examined-from-the-road");
    }
}
