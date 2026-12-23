using System;
using System.Linq;
using System.Text;
using AreArpg.Core;

internal static class NordwechselTests
{
    private const ulong Seed = 71;

    // A station checkpoint with the permanent facts earned separately in the Rattler and freight scenarios.
    private static ArenaSimulation ReportedStation()
    {
        var p = AschenzollTests.Station().Progression;
        p.Freight.Clues = 7;
        p.Freight.Choice = FreightChoice.Secured;
        p.Freight.OriginalCollected = true;
        p.Freight.Reported = true;
        return new ArenaSimulation(Seed, p, 1, LootCatalog.Version2);
    }

    private static ArenaSimulation Reload(string saved)
    {
        if (!CharacterProgression.TryLoad(saved, out var p)) throw new Exception("Nordwechsel checkpoint refused");
        return new ArenaSimulation(Seed, p, p.UnlockedCryptDepth, LootCatalog.Version2);
    }

    private static void WalkToArch(ArenaSimulation w) =>
        HunterEncounterTests.Move(w, ArenaSimulation.NordwechselXmm, ArenaSimulation.NordwechselZmm);

    public static void Run(Action<bool,string> check)
    {
        var freshStation = ReportedStation();
        freshStation.Progression.UseCombatV2();
        WalkToArch(freshStation);
        var arrival = freshStation.TryTraversePassage();
        check(arrival != null && arrival.Monsters.Count == 4 && arrival.Monsters[2].Kind == 3 &&
            arrival.Monsters[3].Id == 4, "glutklamm-v2-entrance-adds-one-opponent-preserving-warden");
        VerifyRiftCampaign(check);
        RiftExtras(check);

        var station = ReportedStation();
        check(station.NordwechselOpen && !station.AtNordwechsel && station.TryTraversePassage() == null,
            "nordwechsel-requires-physical-western-arch");
        WalkToArch(station);
        check(station.AtAnyPassage && station.AtNordwechsel && !station.AtJourneyPassage && !station.AtWoodlandPassage,
            "nordwechsel-three-station-routes-have-distinct-triggers");
        var p = station.Progression;
        p.Freight.Reported = false;
        check(p.Rattler.Creature.IsDead && !station.NordwechselOpen && station.TryTraversePassage() == null,
            "nordwechsel-victory-and-evidence-still-require-personal-freight-report");
        p.Freight.Reported = true;
        p.Rattler.Reported = p.Rattler.BrandExamined = false;
        p.Rattler.Creature.Health = p.Rattler.Creature.MaxHealth;
        check(station.CryptCleared && !station.NordwechselOpen && station.TryTraversePassage() == null,
            "nordwechsel-empty-station-and-living-unreported-rattler-refused");
        p.Rattler.Creature.Health = 0;
        p.Rattler.BrandExamined = true;
        check(!station.NordwechselOpen && station.TryTraversePassage() == null, "nordwechsel-unreported-rattler-victory-refused");
        p.Rattler.Reported = true;

        // Individual ground fixtures isolate the two actual pickup paths, including a canonical v2 supply receipt.
        station.GroundLoot.Add(new LootState { Id = 1, Xmm = station.PlayerXmm, Zmm = station.PlayerZmm, WeaponBonus = 1 });
        check(!station.NordwechselOpen && station.TryTraversePassage() == null && station.TryCollectLoot(),
            "nordwechsel-last-gear-drop-requires-real-pickup");
        p.RecordKill();
        p.Supplies.Add(LootCatalog.Version2.Supply(Seed, 1, station.CurrentTick, 3, 3, p.LootOrdinal),
            station.PlayerXmm, station.PlayerZmm);
        check(!station.NordwechselOpen && station.TryTraversePassage() == null &&
            station.TryCollectLoot() && station.NordwechselOpen, "nordwechsel-last-supply-bag-requires-real-pickup");

        p.Regions.SetEvent(RegionNetwork.Aschenzoll, 7);
        p.AddWeaponUpgrade(8000); // Combat power fixture only; the Warden and his guards keep their actual full health.
        station.Step();
        string source = p.SaveString();
        check(source.StartsWith("AC22|", StringComparison.Ordinal) && Reload(source).Progression.SaveString() == source,
            "nordwechsel-previous-ac22-station-reads-back-byte-for-byte");
        var fallen = Reload(source).Progression;
        fallen.Woodland.SavedHealth = 0; // Defeated station checkpoint.
        var dead = Reload(fallen.SaveString());
        check(dead.GameOver && dead.AtNordwechsel && !dead.NordwechselOpen && dead.TryTraversePassage() == null,
            "nordwechsel-defeated-player-remains-at-station");
        var veteran = Reload(source).Progression;
        veteran.Dungeon.Begin(43);
        veteran.Dungeon.NextRun();
        veteran.Rattler.RestartDungeonRun();
        var returned = Reload(veteran.SaveString());
        check(!returned.Progression.Rattler.Creature.IsDead && returned.Progression.Rattler.Reported &&
            returned.TryTraversePassage()?.ChapterId == 2, "nordwechsel-optional-refreshed-dungeon-keeps-historical-victory");

        var first = Reload(source);
        var replay = Reload(source);
        ulong oldHash = first.ComputeWorldHash();
        var rift = first.TryTraversePassage();
        var repeated = replay.TryTraversePassage();
        check(rift != null && repeated != null && rift.InNordwechselRift && rift.ChapterId == 2 &&
            rift.CurrentAreaId == CharacterProgression.NordwechselAct && !rift.InAschenzoll && !rift.AtAnyPassage &&
            rift.PlayerZmm == -23000 && rift.CryptDepth == 2, "nordwechsel-real-rift-location-and-safe-southern-arrival");
        check(AreArpg.UnityClient.WorldHorizonSite.IsOutdoors(rift) && AreArpg.UnityClient.WorldHorizonSite.For(rift) == null,
            "nordwechsel-rift-lies-under-the-night-sky-without-an-entry-horizon-plate");
        var regions = rift.Progression.Regions;
        check(regions.CurrentRegion(rift.Progression.EntryAct) == RegionNetwork.Glutklamm &&
            regions.IsVisited(RegionNetwork.Glutklamm) && regions.Events(RegionNetwork.Aschenzoll) == 7 &&
            regions.CanTransition(RegionNetwork.Aschenzoll, RegionNetwork.Glutklamm, rift.Progression.EntryAct) &&
            !regions.CanTransition(RegionNetwork.Aschengrenze, RegionNetwork.Glutklamm, rift.Progression.EntryAct),
            "nordwechsel-existing-region-section-keeps-prior-event-and-station-edge");
        check(rift.ComputeWorldHash() == repeated.ComputeWorldHash() && rift.ComputeWorldHash() != oldHash &&
            replay.ComputeWorldHash() == oldHash && first.ComputeWorldHash() == oldHash &&
            first.Progression.SaveString() == source && first.Progression.UnlockedCryptDepth.IsOne &&
            rift.Progression.StableHash != first.Progression.StableHash, "nordwechsel-two-identical-destinations-and-sealed-source");
        Console.WriteLine("NORDWECHSEL_HASH seed=" + Seed + " source=" + oldHash.ToString("X16") +
            " replaySource=" + replay.ComputeWorldHash().ToString("X16") + " target=" + rift.ComputeWorldHash().ToString("X16") +
            " replayTarget=" + repeated.ComputeWorldHash().ToString("X16"));
        string destination = rift.Progression.SaveString();
        var cold = Reload(destination);
        check(cold.Progression.SaveString() == destination && cold.ComputeWorldHash() == rift.ComputeWorldHash() &&
            CharacterProgression.TryLoad(destination, out var defaultProfile) &&
            new ArenaSimulation(Seed, defaultProfile).CryptDepth == 2 && cold.Progression.Freight.Reported &&
            cold.Progression.Rattler.Reported && cold.Progression.Woodland.ReachedAschenzoll, "nordwechsel-freight-and-history-resume-at-depth-two");
        check(!cold.CanStand(7000,7000) && cold.CanStand(0,7000) && cold.CurrentAreaId == 13 &&
            cold.PresentationLocation == 130 && cold.Progression.Supplies.Area == "13.a" &&
            cold.HungerObjective.Contains("Warden") && !cold.AtReturnPassage, "nordwechsel-native-collision-area-and-boss-objective");
        check(!CharacterProgression.TryLoad(Encoding.UTF8.GetString(Convert.FromBase64String(destination.Split('|')[2])), out _),
            "nordwechsel-stripped-region-envelope-refused");
        var noFreight = Reload(destination).Progression;
        noFreight.Freight.Reported = false;
        check(!CharacterProgression.TryLoad(noFreight.SaveString(), out _), "nordwechsel-rechecksummed-rift-without-report-refused");
        var skipped = Reload(source).Progression;
        skipped.TryUnlockNextCryptDepth(1);
        check(!CharacterProgression.TryLoad(skipped.SaveString(), out _), "nordwechsel-rechecksummed-prologue-depth-skip-refused");
        bool wrongDepth = false;
        try { new ArenaSimulation(Seed, cold.Progression, 1); } catch (ArgumentException) { wrongDepth = true; }
        check(wrongDepth, "nordwechsel-inconsistent-explicit-start-depth-refused");

        BossPulse(Reload(destination), false, check);
        BossPulse(Reload(destination), true, check);
        LeaveAggroDuringPulse(Reload(destination), check);
        ClearAndAdvance(rift, check);
        OptionalJourneyAndHunter(check);
    }

    private static void BossPulse(ArenaSimulation w, bool evade, Action<bool,string> check)
    {
        var boss = w.Monsters.Single(m => m.Kind == 3);
        // Place only the Warden in range, keeping his real AI, attacks and the player's health.
        boss.Xmm = w.PlayerXmm;
        boss.Zmm = w.PlayerZmm + 2500;
        for (int t = 0; t < 50 && boss.BossWindupTicks == 0; t++) w.Step();
        int health = w.PlayerHealth;
        check(boss.BossWindupTicks == 8, "nordwechsel-native-warden-eight-tick-warning-" + evade);
        if (evade) w.SetMoveInput(10000, 0);
        for (int i = 1; i < 8; i++)
        {
            w.Step();
            check(boss.BossWindupTicks == 8 - i && w.PlayerHealth == health,
                "nordwechsel-no-pulse-before-eighth-tick-" + evade + "-" + i);
        }
        w.Step();
        check(boss.BossWindupTicks == 0 && (evade ? w.PlayerHealth == health : w.PlayerHealth < health),
            "nordwechsel-eighth-tick-pulse-respects-position-" + evade);
    }

    private static void LeaveAggroDuringPulse(ArenaSimulation w, Action<bool,string> check)
    {
        var boss = w.Monsters.Single(m => m.Kind == 3);
        boss.Xmm = w.PlayerXmm - 10000;
        boss.Zmm = w.PlayerZmm;
        for (int t = 0; t < 50 && boss.BossWindupTicks == 0; t++) w.Step();
        check(boss.BossWindupTicks == 8, "nordwechsel-warden-commits-pulse-at-outer-trigger");
        int health = w.PlayerHealth;
        w.SetMoveInput(10000, 0);
        for (int t = 0; t < 8; t++) w.Step();
        check(w.PlayerXmm - boss.Xmm > 14000 && boss.BossWindupTicks == 0 && w.PlayerHealth == health,
            "nordwechsel-warden-pulse-expires-after-eight-ticks-outside-aggro");
    }

    private static void ClearAndAdvance(ArenaSimulation w, Action<bool,string> check)
    {
        HunterEncounterTests.Move(w, ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm);
        check(w.NordwechselObjectiveStage == 0 && w.AtWorldPassage && !w.HungerForwardOpen && w.TryTraversePassage() == null,
            "nordwechsel-guarded-depth-two-exit-locked");
        foreach (var enemy in w.Monsters) { enemy.Xmm = w.PlayerXmm + 800; enemy.Zmm = w.PlayerZmm; }
        check(w.ActivateSkill(3).Kills == 3 && w.CryptCleared && w.NordwechselObjectiveStage == 1 && w.GroundSupplies.Count > 0 &&
            w.TryTraversePassage() == null, "nordwechsel-full-health-warden-and-guards-defeated-yield-real-ground-loot");
        while (w.GroundLoot.Count > 0) check(w.TryCollectLoot(), "nordwechsel-collect-chapter-two-equipment");
        check(w.GroundSupplies.Count > 0 && w.TryTraversePassage() == null, "nordwechsel-boss-bag-alone-blocks-next-depth");
        while (w.GroundSupplies.Count > 0) check(w.TryCollectLoot(), "nordwechsel-collect-chapter-two-supplies");
        for (int t = 0; t < 10; t++) w.Step();
        check(w.Monsters.All(m => m.IsDead) && w.NordwechselObjectiveStage == 2 && w.HungerForwardOpen && w.CryptDepth == 2,
            "nordwechsel-no-automatic-respawn-or-depth-change-after-clear");
        HunterEncounterTests.Move(w, 0, 19000);
        check(!w.AtWorldPassage && w.TryAdvanceCrypt() == null, "nordwechsel-cleared-rift-still-requires-physical-exit");
        HunterEncounterTests.Move(w, ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm);
        var third = w.TryTraversePassage();
        check(third != null && third.CryptDepth == 3 && third.Monsters.Count == 3 &&
            third.Monsters.Single(m => m.Kind == 3).MaxHealth > w.Monsters.Single(m => m.Kind == 3).MaxHealth &&
            third.Progression.Regions.ReturnRun(RegionNetwork.Glutklamm) == 1 && third.Progression.Freight.Reported &&
            Reload(third.Progression.SaveString()).CryptDepth == 3, "nordwechsel-next-depth-keeps-station-story-and-stronger-warden-on-cold-load");
    }

    private static void OptionalJourneyAndHunter(Action<bool,string> check)
    {
        var maps = JourneyPilotTests.Maps();
        var route = JourneyPilotTests.Enter(maps, CompanionStatus.Following);
        JourneyPilotTests.Walk(route, route.JourneyGeometry.ReturnX, route.JourneyGeometry.ReturnZ, false);
        var station = route.TryTraversePassage();
        check(station != null && station.InAschenzoll && station.Progression.Journey.Active && !station.InJourney,
            "nordwechsel-optional-woodland-remains-separate-and-returnable");
        station.Progression.WeaponMastery.Record(WeaponFamily.Bow, 17);
        WalkToArch(station);
        var rift = station.TryTraversePassage();
        check(rift != null && rift.CompanionPresent && rift.Progression.Companion.Area == CharacterProgression.NordwechselAct,
            "nordwechsel-following-hunter-enters-new-region");
        string saved = rift.Progression.SaveString();
        check(!CharacterProgression.TryLoad(saved, out _) && CharacterProgression.TryLoad(saved, maps, out var restored) &&
            restored.SaveString() == saved && restored.WeaponMastery.Experience(WeaponFamily.Bow) == 17 &&
            restored.Journey.Location == 0 && restored.Journey.MapHash == route.Progression.Journey.MapHash &&
            new ArenaSimulation(Seed, restored, restored.UnlockedCryptDepth, LootCatalog.Version1, maps).CompanionPresent,
            "nordwechsel-retains-optional-journey-map-history-and-hunter-on-cold-load");
    }

    // A trained solo character keeps the long, deliberately unguarded attack samples survivable.
    // No target has its health, cooldowns, phase, drops or death flags edited in these tests.
    private static ArenaSimulation RiftStart()
    {
        var station = ReportedStation();
        var p = station.Progression;
        p.UseCombatV2();
        p.EarnExperience(CharacterProgression.RequiredExperienceForLevel(199));
        for (int i = 0; i < 198; i++)
            if (!p.TrySpendMastery(i < 99 ? MasteryPath.Vitality : MasteryPath.Might)) throw new Exception("Rift mastery fixture refused");
        p.AddWeaponUpgrade(8000);
        station = new ArenaSimulation(Seed, p, 1, LootCatalog.Version2);
        WalkToArch(station);
        return station.TryTraversePassage() ?? throw new Exception("Rift entry refused");
    }

    private static ArenaSimulation RiftCold(ArenaSimulation from)
    {
        string save = from.SaveHealthCheckpoint();
        if (!CharacterProgression.TryLoad(save, out var p)) throw new Exception("Rift save refused at depth " + from.CryptDepth);
        var cold = new ArenaSimulation(p.HealthCheckpointSeedOr(Seed), p, p.UnlockedCryptDepth, LootCatalog.Version2);
        if (!cold.ResumeHealthCheckpoint() || cold.SaveHealthCheckpoint() != save ||
            cold.PlayerHealth != from.PlayerHealth || cold.Kills != from.Kills ||
            !cold.Monsters.Select(m => (m.Id, m.Rift, m.Health)).SequenceEqual(from.Monsters.Select(m => (m.Id, m.Rift, m.Health))) ||
            cold.Monsters.Any(m => m.RiftWarning || m.RiftCasting || m.RiftRadiusMm != 0))
            throw new Exception("Rift checkpoint changed committed state or resumed a warning at depth " + from.CryptDepth);
        return cold;
    }

    private static void RiftWait(ArenaSimulation w, Func<bool> ready, string condition, int limit = 160)
    {
        for (int i = 0; i < limit && !ready() && !w.GameOver; i++) w.Step();
        if (!ready() || w.GameOver) throw new Exception("Rift wait failed for " + condition + " at tick " + w.CurrentTick);
    }

    private static void RiftAttack(ArenaSimulation w, MonsterState m, int stopAtPhase = 0)
    {
        var ordinal = w.Progression.LootOrdinal;
        int kills = w.Kills;
        for (int i = 0; i < 1200 && !w.GameOver && !m.IsDead; i++)
        {
            if (stopAtPhase > 0 && m.RiftPhase == stopAtPhase) { w.SetMoveInput(0, 0); return; }
            long dx = m.Xmm - w.PlayerXmm, dz = m.Zmm - w.PlayerZmm;
            if (m.BossWindupTicks == 3) w.StartDodge(dx * 10, dz * 10);
            if (dx * dx + dz * dz > 1950L * 1950L) w.SetMoveInput(dx * 10, dz * 10);
            else
            {
                w.SetMoveInput(0, 0);
                if (w.ActionKind == CombatActionKind.None && w.Stamina >= 50 &&
                    m.BossWindupTicks == 0 && !w.ActivateSkill(1).Activated) w.ActivateSkill(0);
            }
            w.Step();
        }
        w.SetMoveInput(0, 0);
        if (w.GameOver || stopAtPhase != 0 || !m.IsDead || !m.LootGranted || m.RiftWarningTotalTicks != 0 ||
            (m.BossWindupTicks != 0 && m.Rift != RiftFoe.None) || w.Kills != kills + 1 || w.Progression.LootOrdinal != ordinal + 1)
            throw new Exception("Rift combat did not resolve exactly one defeat: " + m.Id + " / " + m.Rift + " / " + m.Health + " hero " + w.PlayerHealth + " tick " + w.CurrentTick);
    }

    private static void RiftCollect(ArenaSimulation w, MonsterState m)
    {
        int pending = w.GroundLoot.Count + w.GroundSupplies.Count;
        if (pending == 0) return;
        if (w.GroundLoot.Count > 1 || w.GroundSupplies.Count > 1 ||
            w.GroundLoot.Any(d => d.Item.SourceEnemyId != m.Id || d.Item.KillOrdinal != w.Progression.LootOrdinal) ||
            w.GroundSupplies.Any(d => d.Bag.EnemyId != m.Id || d.Bag.KillOrdinal != w.Progression.LootOrdinal))
            throw new Exception("Rift reward lost its kill identity");
        HunterEncounterTests.Move(w, m.Xmm, m.Zmm);
        for (int i = 0; i < pending; i++)
            if (!w.TryCollectLoot()) throw new Exception("Rift pickup refused");
        if (w.TryCollectLoot()) throw new Exception("Rift duplicate pickup");
    }

    private static ArenaSimulation RiftAdvance(ArenaSimulation w, Action<bool,string> check)
    {
        check(w.CryptCleared && !w.AtWorldPassage && w.TryTraversePassage() == null,
            "rift-cleared-still-needs-physical-exit-" + w.RiftFloor);
        HunterEncounterTests.Move(w, 0, w.PlayerZmm);
        HunterEncounterTests.Move(w, ArenaSimulation.PassageXmm, ArenaSimulation.PassageZmm);
        var next = w.TryTraversePassage();
        check(next != null && next.CryptDepth == w.CryptDepth + 1 && next.Progression.Freight.Reported &&
            next.CombatV2 && next.PlayerHealth == w.PlayerHealth, "rift-physical-exit-keeps-health-story-" + w.RiftFloor);
        return next;
    }

    private static void RiftDemon(ArenaSimulation w, bool dodge, Action<bool,string> check)
    {
        var m = w.Monsters.Single(e => e.Rift == RiftFoe.LittleDemon);
        var ordinal = w.Progression.LootOrdinal;
        check(w.RiftFloor == 1 && w.Monsters.Count == 4 && m.Id == 4 && m.Xmm == 0 && m.Zmm == -7000 &&
            w.Monsters.Single(e => e.Kind == 3).Rift == RiftFoe.None && !w.CryptCleared, "rift-first-floor-keeps-warden-" + dodge);
        HunterEncounterTests.Move(w, 0, -18000);
        RiftWait(w, () => m.RiftTransforming, "demon approaches and commits");
        check(m.RiftWarningTicks == 9 && m.RiftRadiusMm == 2600 && m.RiftTargetXmm == m.Xmm && m.RiftTargetZmm == m.Zmm &&
            RiftCold(w).Monsters.Single(e => e.Id == 4).Rift == RiftFoe.LittleDemon, "rift-no-premature-transformation-" + dodge);
        int hp = w.PlayerHealth;
        for (int i = 9; i > 0; i--)
        {
            if (m.RiftWarningTicks != i || w.PlayerHealth != hp || m.Rift != RiftFoe.LittleDemon)
                throw new Exception("Demon impact ran early");
            if (i == 3 && dodge && !w.StartDodge(10000, 0)) throw new Exception("Rift dodge refused");
            w.Step();
        }
        check(m.Rift == RiftFoe.HellBrute && m.Id == 4 && m.Health == m.MaxHealth && !m.RiftWarning &&
            m.RiftRadiusMm == 0 && w.Progression.LootOrdinal == ordinal && w.Kills == 0 &&
            (dodge ? w.DodgedAttacks == 1 && hp == w.PlayerHealth : hp > w.PlayerHealth),
            "rift-one-morph-no-reward-on-dodge-or-hit-" + dodge);
    }

    private static void RiftMage(ArenaSimulation w, bool interrupt, Action<bool,string> check)
    {
        // As in BossPulse, isolate the enemy at the edge of melee range for the same initial cast.
        var mage = w.Monsters.Single(m => m.Rift == RiftFoe.Archmage);
        mage.Xmm = w.PlayerXmm; mage.Zmm = w.PlayerZmm + 2400;
        RiftWait(w, () => mage.RiftCasting, "archmage cast");
        int hp = w.PlayerHealth;
        check(mage.RiftWarningTicks == 12 && mage.RiftTargetXmm == w.PlayerXmm && mage.RiftTargetZmm == w.PlayerZmm &&
            mage.RiftRadiusMm == 1800, "rift-mage-locks-target-" + interrupt);
        if (interrupt) check(w.ActivateSkill(0).Activated && mage.RiftCasting && mage.Health == mage.MaxHealth,
            "rift-input-alone-cannot-cancel-cast");
        for (int i = 0; i < 12; i++)
        {
            if (w.PlayerHealth != hp) throw new Exception("Archmage hit early");
            w.Step();
        }
        check(!mage.RiftCasting && mage.RiftRadiusMm == 0 && !mage.RiftWarning &&
            (interrupt ? mage.Health < mage.MaxHealth && w.PlayerHealth == hp : hp - w.PlayerHealth == w.DamageAfterProtection(112)),
            "rift-mage-hit-cancels-only-on-impact-" + interrupt);
        if (interrupt)
        {
            HunterEncounterTests.Move(w, mage.Xmm, mage.Zmm);
            RiftWait(w, () => mage.RiftWarning, "mage first melee");
            check(!mage.RiftCasting && mage.RiftWarningTicks == 7, "rift-mage-switches-to-melee");
            for (int i = 0; i < 11; i++) w.Step();
            check(hp - w.PlayerHealth == w.DamageAfterProtection(62) && mage.RiftWarningTicks == 7 && !mage.RiftCasting,
                "rift-mage-second-stroke-separately-announced");
        }
    }

    private static void RiftWarlord(ArenaSimulation w, Action<bool,string> check)
    {
        var boss = w.Monsters.Single(m => m.Rift == RiftFoe.Warlord);
        HunterEncounterTests.Move(w, 0, 0);
        HunterEncounterTests.Move(w, 10000, 0);
        int hp = w.PlayerHealth;
        for (int i = 0; i < 40; i++) w.Step();
        check(!w.RiftBossAwake && hp == w.PlayerHealth && boss.Xmm == 18500 && boss.Zmm == 4500 && !boss.RiftWarning,
            "rift-dormant-boss-in-aggro-range-stays-put");
        HunterEncounterTests.Move(w, 13500, 0);
        check(w.RiftBossAwake && w.CryptCleared && RiftCold(w).RiftBossAwake, "rift-side-path-awakens-once-remains-optional");
        RiftWait(w, () => boss.RiftWarning, "warlord melee");
        check(boss.RiftPhase == 1 && boss.RiftWarningTicks == 11 && boss.RiftRadiusMm == 2650 &&
            !w.PulseAnnounced(boss), "rift-phase-one-not-a-warden-pulse");
        RiftAttack(w, boss, 2);
        RiftWait(w, () => boss.RiftWarningTicks == 12 && boss.RiftRadiusMm == 4200, "warlord wave");
        var cold = RiftCold(w);
        check(cold.RiftBossAwake && cold.Monsters.Single(m => m.Rift == RiftFoe.Warlord).RiftPhase == 2,
            "rift-cold-phase-two-no-latent-wave");
        check(RiftAdvance(cold, check).RiftFloor == 0, "rift-awake-warlord-does-not-lock-exit");
        hp = w.PlayerHealth;
        for (int i = 0; i < 12; i++) w.Step();
        check(hp - w.PlayerHealth == w.DamageAfterProtection(170) && !boss.RiftWarning, "rift-phase-two-wave-resolves");
        RiftAttack(w, boss, 3);
        RiftWait(w, () => boss.RiftWarningTicks == 7, "warlord combo");
        hp = w.PlayerHealth;
        for (int hit = 0; hit < 3; hit++)
        {
            check(boss.RiftWarningTicks == 7 && boss.RiftPhase == 3, "rift-phase-three-warning-" + hit);
            for (int i = 0; i < 7; i++) w.Step();
            check(hp - w.PlayerHealth == w.DamageAfterProtection(95) && boss.RecoveryTicksLeft == (hit == 2 ? 11 : 3),
                "rift-phase-three-distinct-hit-recovery-" + hit);
            hp = w.PlayerHealth;
            if (hit != 2) RiftWait(w, () => boss.RiftWarning, "warlord follow-up");
        }
        RiftAttack(w, boss);
        check(w.GroundSupplies.Count == 1 && RiftCold(w).Monsters.All(m => m.IsDead && m.LootGranted),
            "rift-warlord-single-bag-survives-checkpoint");
        RiftCollect(w, boss);
        var final = RiftCold(w);
        for (int i = 0; i < 60; i++) final.Step();
        check(final.CryptCleared && final.Monsters.All(m => m.IsDead) && final.GroundLoot.Count + final.GroundSupplies.Count == 0 &&
            final.Progression.LootOrdinal == w.Progression.LootOrdinal, "rift-no-warlord-reward-after-reload");
        RiftAdvance(w, check);
    }

    private static void VerifyRiftCampaign(Action<bool,string> check)
    {
        var baseline = new ArenaSimulation(Seed, null, 2, LootCatalog.Version2);
        baseline.Progression.UseCombatV2();
        check(baseline.RiftFloor == 0 && baseline.Monsters.Count == 3 && baseline.Monsters.All(m => m.Rift == RiftFoe.None),
            "rift-generic-depth-two-stays-legacy");
        var first = RiftStart();
        var replay = RiftCold(first);
        var hit = RiftCold(first);
        RiftDemon(first, true, check);
        RiftDemon(replay, true, check);
        RiftDemon(hit, false, check);
        check(first.ComputeWorldHash() == replay.ComputeWorldHash() && first.ComputeWorldHash() != hit.ComputeWorldHash(),
            "rift-replayed-dodge-hashes-match-hit-diverges");
        first = RiftCold(first);
        var brute = first.Monsters.Single(m => m.Rift == RiftFoe.HellBrute);
        HunterEncounterTests.Move(first, 0, -18000);
        RiftWait(first, () => brute.RiftWarning, "restored brute");
        check(brute.RiftWarningTicks == 10 && !brute.RiftTransforming, "rift-restored-form-cannot-morph-again");
        RiftAttack(first, brute);
        check(first.GroundSupplies.Count == 1 && RiftCold(first).Monsters.Single(m => m.Id == 4).IsDead,
            "rift-one-brute-kill-one-bag-valid-checkpoint");
        RiftCollect(first, brute);

        // Isolate each original guard and the Warden at the southern end of the map.
        foreach (var guard in first.Monsters.Where(m => m.Rift == RiftFoe.None))
        {
            guard.Xmm = first.PlayerXmm; guard.Zmm = first.PlayerZmm + 1000;
            if (guard.Kind == 3)
            {
                RiftWait(first, () => first.PulseAnnounced(guard), "original Warden");
                check(guard.BossWindupTicks == 8, "rift-first-floor-still-has-eight-tick-warden-pulse");
            }
            RiftAttack(first, guard);
            RiftCollect(first, guard);
        }
        // Passages carry spent focus, while a cold checkpoint begins with fresh combat resources.
        // Start the shield test at that boundary so the heavy attack has its full cost available.
        var second = RiftCold(RiftAdvance(first, check));
        check(second.RiftFloor == 2 && second.Monsters.Count == 2, "rift-second-floor-roster");
        var knight = second.Monsters.Single(m => m.Rift == RiftFoe.DeathKnight);
        HunterEncounterTests.Move(second, 0, -18000);
        RiftWait(second, () => knight.RiftWarning, "shield rush");
        check(knight.RiftWarningTicks == 12 && knight.RiftTargetZmm < knight.Zmm && knight.RiftRadiusMm == 1900,
            "rift-knight-offset-shield");
        check(second.ActivateSkill(1).Activated, "rift-heavy-attack-start");
        for (int i = 0; i < 7; i++) second.Step();
        check(knight.Staggered && !knight.RiftWarning && knight.RiftRadiusMm == 0, "rift-stance-break-cancels-rush");
        RiftAttack(second, knight);
        RiftCollect(second, knight);
        var interrupted = RiftCold(second);
        RiftMage(RiftCold(second), false, check);
        RiftMage(interrupted, true, check);
        var mage = interrupted.Monsters.Single(m => m.Rift == RiftFoe.Archmage);
        RiftAttack(interrupted, mage);
        RiftCollect(interrupted, mage);

        var third = RiftAdvance(interrupted, check);
        check(third.RiftFloor == 3 && !third.RiftBossAwake && !third.CryptCleared, "rift-third-floor-destroyer-required");
        var destroyer = third.Monsters.Single(m => m.Rift == RiftFoe.Destroyer);
        int ore = third.Progression.Crafting.MaterialCount(MaterialKind.Runenerz);
        HunterEncounterTests.Move(third, 0, -16000);
        RiftWait(third, () => destroyer.RiftWarning, "destroyer slam");
        check(destroyer.RiftWarningTicks == 14 && destroyer.RiftRadiusMm == 3600, "rift-destroyer-telegraphed-slam");
        RiftAttack(third, destroyer);
        check(third.CryptCleared && third.Progression.Crafting.MaterialCount(MaterialKind.Runenerz) == ore + 1 &&
            RiftCold(third).Progression.Crafting.MaterialCount(MaterialKind.Runenerz) == ore + 1, "rift-destroyer-one-runenerz");
        RiftCollect(third, destroyer);
        var side = RiftCold(third);
        var open = RiftAdvance(third, check);
        check(!third.RiftBossAwake && third.Monsters.Any(m => m.Rift == RiftFoe.Warlord && !m.IsDead) &&
            open.Progression.Crafting.MaterialCount(MaterialKind.Runenerz) == ore + 1, "rift-western-route-skips-boss-with-reward");
        RiftHunter(RiftCold(side), check);
        RiftWarlord(side, check);
    }
    // As in CompanionForgeTests, park a stationary hunter for this targeting test only.
    // The test never saves the fixture or writes a target flag, warning or damage result.
    private static CompanionState RiftHunterNear(ArenaSimulation game, MonsterState enemy)
    {
        var hunter = game.Progression.Companion;
        hunter.Area = game.CurrentAreaId;
        hunter.Status = CompanionStatus.Waiting;
        hunter.Health = CompanionState.MaximumHealth;
        hunter.Xmm = hunter.PreviousXmm = enemy.Xmm - 900;
        hunter.Zmm = hunter.PreviousZmm = enemy.Zmm;
        if (!game.CompanionPresent || !game.CanStand(hunter.Xmm, hunter.Zmm))
            throw new Exception("Invalid rift hunter placement");
        return hunter;
    }

    private static void RiftHunter(ArenaSimulation side, Action<bool,string> check)
    {
        var asleep = RiftCold(side);
        var sleeping = asleep.Monsters.Single(m => m.Rift == RiftFoe.Warlord);
        var waiting = RiftHunterNear(asleep, sleeping);
        for (int i = 0; i < 30; i++) asleep.Step();
        check(!asleep.RiftBossAwake && !sleeping.RiftWarning && waiting.Health == CompanionState.MaximumHealth,
            "rift-hunter-cannot-trigger-optional-duel");

        HunterEncounterTests.Move(side, 0, 0);
        HunterEncounterTests.Move(side, 13500, 0);
        check(side.RiftBossAwake, "rift-hunter-hero-opens-spur");
        var game = RiftCold(side);
        var boss = game.Monsters.Single(m => m.Rift == RiftFoe.Warlord);
        var hunter = RiftHunterNear(game, boss);
        int heroHp = game.PlayerHealth, hunterHp = hunter.Health;
        check(game.RiftBossAwake && boss.Zmm - game.PlayerZmm > MonsterTactics.AggroMm,
            "rift-awake-boss-hero-outside-aggro");
        RiftWait(game, () => boss.RiftWarning, "warlord retaliates against closer hunter");
        check(boss.WindupAtCompanion && boss.RiftWarningTicks == 11 &&
            game.AnnouncedBlowTarget(boss, out long x, out long z) && x == hunter.Xmm && z == hunter.Zmm,
            "rift-warlord-announces-hunter-target");
        for (int i = 0; i < 10; i++) game.Step();
        check(hunter.Health == hunterHp && game.PlayerHealth == heroHp && boss.RiftWarningTicks == 1,
            "rift-hunter-no-premature-damage");
        game.Step();
        check(hunter.Health < hunterHp && game.PlayerHealth == heroHp && !boss.WindupAtCompanion && !boss.RiftWarning,
            "rift-warlord-hits-only-hunter-on-eleventh-tick");

        var first = RiftStart();
        var warden = first.Monsters.Single(m => m.Kind == 3);
        RiftHunterNear(first, warden);
        for (int i = 0; i < 6; i++) first.Step();
        check(!warden.WindupAtCompanion && warden.BossWindupTicks == 0,
            "rift-legacy-warden-stays-hero-only");
    }
    private static void RiftExtras(Action<bool,string> check)
    {
        // A pre-route character can opt into combat v2 *after* entering the old three-enemy rift.
        // Its checkpoint must continue to refer to those same three actors, even after real damage.
        var oldStation = ReportedStation();
        WalkToArch(oldStation);
        var old = oldStation.TryTraversePassage();
        check(old != null && !old.CombatV2 && old.Progression.UseCombatV2(), "rift-legacy-then-combat-v2");
        old = RiftCold(old);
        var original = old.Monsters.Single(m => m.Id == 1);
        original.Xmm = old.PlayerXmm; original.Zmm = old.PlayerZmm + 1000;
        check(old.ActivateSkill(0).Activated, "rift-old-v2-start-real-hit");
        RiftWait(old, () => original.Health < original.MaxHealth, "legacy wound", 10);
        var restored = RiftCold(old);
        check(restored.CombatV2 && restored.RiftFloor == 0 && restored.Monsters.Count == 3 &&
            restored.Monsters.All(m => m.Rift == RiftFoe.None) && restored.Monsters.Single(m => m.Id == 1).Health == original.Health,
            "rift-wounded-legacy-combat-v2-has-no-retroactive-demon");

        var station = ReportedStation();
        station.Progression.UseCombatV2();
        station.Progression.Equipment.Enable(station.Progression);
        WalkToArch(station);
        var starter = station.TryTraversePassage();
        check(starter != null && starter.RiftFloor == 1 && starter.Progression.Equipment.Active &&
            starter.Progression.Equipment.Weapon == null && starter.WeaponBonus == 0 && starter.PlayerHealth == 1200,
            "rift-starter-no-upgrades-or-mastery");
        RiftStarterCounter(RiftCold(starter), false, check);
        RiftStarterCounter(starter, true, check);

        var trained = RiftStart();
        var group = RiftCold(trained);
        foreach (var m in group.Monsters) { m.Xmm = group.PlayerXmm; m.Zmm = group.PlayerZmm + 1000; }
        bool shared = false;
        for (int tick = 0; tick < 120; tick++)
        {
            group.Step();
            int warnings = group.Monsters.Count(m => !m.IsDead && !m.WindupAtCompanion && m.BossWindupTicks > 0);
            if (warnings > MonsterTactics.MaximumAttackers) throw new Exception("Rift exceeded attack-place limit");
            if (warnings == 2 && group.Monsters.Any(m => m.RiftWarning)) shared = true;
        }
        check(shared, "rift-demon-and-legacy-attacker-share-the-two-places");
        foreach (var m in trained.Monsters.OrderByDescending(enemy => enemy.Rift != RiftFoe.None))
        {
            m.Xmm = trained.PlayerXmm; m.Zmm = trained.PlayerZmm + 1000;
            RiftAttack(trained, m);
            RiftCollect(trained, m);
        }
        var second = RiftAdvance(trained, check);
        int front = RiftShieldHit(RiftCold(second), false, check);
        int flank = RiftShieldHit(RiftCold(second), true, check);
        check(flank > front && front > 0, "rift-identical-strike-hurts-more-around-raised-shield");
    }

    private static void RiftStarterCounter(ArenaSimulation w, bool timed, Action<bool,string> check)
    {
        var m = w.Monsters.Single(e => e.Rift == RiftFoe.LittleDemon);
        HunterEncounterTests.Move(w, 0, -18000);
        RiftWait(w, () => m.RiftTransforming, "starter warning");
        int hp = w.PlayerHealth;
        // Both rolls go through the attacker and remain inside the ring at impact.
        // Starting too early exhausts the invulnerability window before the hit.
        int start = timed ? 3 : 9;
        RiftWait(w, () => m.RiftWarningTicks == start, "starter reaction");
        check(w.StartDodge(0, 10000), "rift-starter-dodge-" + start);
        for (int t = 0; t < start; t++) w.Step();
        check(m.Rift == RiftFoe.HellBrute && (timed ? w.DodgedAttacks == 1 && w.PlayerHealth == hp :
            w.DodgedAttacks == 0 && w.PlayerHealth < hp), "rift-starter-early-vs-timed-roll-" + start);
        if (!timed) return;
        RiftWait(w, () => w.ActionKind == CombatActionKind.None, "starter dodge recovery");
        check(w.ActivateSkill(0).Activated && m.Health == m.MaxHealth, "rift-starter-counter-queues");
        RiftWait(w, () => m.Health < m.MaxHealth, "starter counter impact", 6);
        check(m.RecoveryTicksLeft > 0 && w.PlayerHealth == hp, "rift-starter-counter-hits-in-opening");
        RiftAttack(w, m);
        check(!w.GameOver && w.Kills == 1 && w.Progression.Equipment.Weapon == null && w.WeaponBonus == 0,
            "rift-starter-defeats-brute-without-boosts");
    }

    private static int RiftShieldHit(ArenaSimulation w, bool flank, Action<bool,string> check)
    {
        var knight = w.Monsters.Single(m => m.Rift == RiftFoe.DeathKnight);
        HunterEncounterTests.Move(w, 0, -18000);
        RiftWait(w, () => knight.RiftWarning, "shield comparison");
        int hp = w.PlayerHealth;
        long locked = knight.RiftTargetZmm;
        if (flank) w.SetMoveInput(0, 10000);
        for (int t = 0; t < 6; t++) w.Step();
        w.SetMoveInput(0, 0);
        check(knight.RiftTargetZmm == locked && (w.PlayerZmm > knight.Zmm) == flank && w.ActivateSkill(0).Activated,
            "rift-shield-faces-committed-direction-" + flank);
        for (int t = 0; t < 4; t++) w.Step();
        int damage = knight.MaxHealth - knight.Health;
        check(knight.RiftWarningTicks == 2 && knight.RiftTargetZmm == locked && !knight.Staggered,
            "rift-shield-still-raised-on-impact-" + flank);
        w.Step(); w.Step();
        check(!knight.RiftWarning && (flank ? hp == w.PlayerHealth : hp > w.PlayerHealth),
            "rift-shield-rush-cannot-track-past-attacker-" + flank);
        return damage;
    }
}
