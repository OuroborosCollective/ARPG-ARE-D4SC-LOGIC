using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using AreArpg.Core;

// #884/#886: measure existing authority, not a balance proposal. Public Core CI
// always checks the real catalog and writer/reader. Full movement requires the
// owner-provisioned map AND the original #871 route (no substitute map).
internal static class PilotEncounterMatrixTests
{
    private const int FirstPack = 8, TripleSite = 1, QuietTicks = 10000;
    private const ulong Seed = 9863;
    private const string Layout = "Assets/Resources/ARE/ResourceLand/Wildwood.bytes";
    private const string Route = "Assets/Tests/PlayMode/OpenWorldImmergruenFixture/pack-triple-route.txt";
    // Evidence binds the original #871 input, never a look-alike route.
    private const string RouteSha256 = "76877626B7294B2B7C0854E1127A9C54BEC2E80F546BFD52D9CED869D169F0D1";

    private static void Need(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("pilot encounter matrix: " + description);
    }

    private static long Dist(long ax, long az, long bx, long bz)
    {
        long dx = ax - bx, dz = az - bz;
        return dx * dx + dz * dz;
    }

    private static void Catalog(Action<bool, string> check)
    {
        check(ArenaSimulation.TickMs == 100 && OpenWorldPilotPatrols.Count == 8 &&
            OpenWorldPilotPatrols.PeriodTicks == 200 && PilotPackState.Roster.Length == 19,
            "pilot-884-fixed-roster-and-period");
        var initial = new PilotPackState();
        int slot = 0;
        for (int site = 0; site < OpenWorldPilotPatrols.Count; site++)
        for (int member = 0; member < OpenWorldPilotPatrols.MemberCount(site); member++, slot++)
        {
            var row = PilotPackState.Roster[slot];
            var centre = OpenWorldPilotPatrols.Centre(site);
            var zero = OpenWorldPilotPatrols.Position(site, member, 0);
            check(row.Site == site && row.Member == member && row.Definition.HomeX == centre.X &&
                row.Definition.HomeZ == centre.Z && initial.X[slot] == zero.X && initial.Z[slot] == zero.Z &&
                initial.HP[slot] == row.Definition.MaxHealth, "pilot-884-stable-catalog-slot-" + (FirstPack + slot));
            var previous = zero;
            for (ulong tick = 1; tick <= QuietTicks; tick++)
            {
                var point = OpenWorldPilotPatrols.Position(site, member, tick);
                var leader = OpenWorldPilotPatrols.Position(site, 0, tick);
                Need(point == OpenWorldPilotPatrols.Position(site, member, tick + (ulong)OpenWorldPilotPatrols.PeriodTicks),
                    "period drift at " + site + "/" + member + "/" + tick);
                Need(Math.Abs(point.X - previous.X) + Math.Abs(point.Z - previous.Z) == 280 &&
                    (point.X == previous.X || point.Z == previous.Z),
                    "catalog movement cadence at " + site + "/" + member + "/" + tick);
                Need(point.X - leader.X == member * 1200 && point.Z - leader.Z == member * 1200,
                    "formation offset changed");
                Need(Dist(point.X, point.Z, OpenWorldPilotPatrols.BossReserveX, OpenWorldPilotPatrols.BossReserveZ) >
                    (long)OpenWorldPilotPatrols.BossReserveRadiusMm * OpenWorldPilotPatrols.BossReserveRadiusMm,
                    "catalog enters reserved boss site");
                previous = point;
            }
            check(previous == zero &&
                OpenWorldPilotPatrols.Position(site, member, ulong.MaxValue) ==
                OpenWorldPilotPatrols.Position(site, member, ulong.MaxValue % (ulong)OpenWorldPilotPatrols.PeriodTicks),
                "pilot-884-10000-catalog-ticks-and-ulong-phase-" + (FirstPack + slot));
        }

        string token = initial.Token();
        check(PilotPackState.TryRead(token, false, false, out var loaded) && loaded.Token() == token,
            "pilot-884-actual-quiet-ledger-writer-reader");
        check(!PilotPackState.TryRead(token + "A", false, false, out _),
            "pilot-884-ledger-refuses-malformed-base64");
        // Test an actual newly initialized ledger through the official save
        // container, not a hand-assembled active combat checkpoint.
        var progress = new CharacterProgression { PilotPacks = initial };
        string checkpoint = progress.SaveString();
        check(CharacterProgression.TryLoad(checkpoint, out var copy) && copy.SaveString() == checkpoint &&
            copy.PilotPacks.Token() == token, "pilot-884-core-save-writer-reader-keeps-quiet-ledger");
        // Diagnostic formatter only: compare two actual public save-writer
        // outputs; never emit the raw section or token. Not a movement proof.
        var diagnostics = SaveDifferences(checkpoint, new CharacterProgression().SaveString());
        check(diagnostics.Any(line => line.Contains("openworld-packs.v1", StringComparison.Ordinal)) &&
            diagnostics.All(line => !line.Contains(token, StringComparison.Ordinal)),
            "pilot-884-diagnostic-reports-section-hashes-not-token");
    }

    private sealed class Bound
    {
        internal readonly ArenaSimulation Game;
        internal readonly ResourceLandExpedition Land;
        internal Bound(ArenaSimulation game, ResourceLandExpedition land) { Game = game; Land = land; }
        internal CharacterProgression Progress => Game.Progression;
        internal PilotPackState Pack => Progress.PilotPacks;
    }

    private static Bound Start(byte[] map)
    {
        var p = CharacterProgression.CreateEntryProfile();
        Need(p.EnterVillage(), "enter village");
        p.Social.EnableForge();
        var game = new ArenaSimulation(Seed, p);
        Need(game.CompleteArrivalScene(), "complete arrival");
        VillagePlaceTests.Walk(game, 20000, 0);
        Need(OpenWorldPilotBridge.TryBeginDeparture(game), "real bridge departure");
        game.SetMoveInput(10000, 0);
        for (int i = 0; i < 360 && p.OpenWorldPilotTransit.Value.DistanceMm <
            p.OpenWorldPilotTransit.Value.LengthMm; i++) game.Step();
        var land = new ResourceLandExpedition(map, true);
        Need(OpenWorldPilotBridge.TryCompleteDeparture(game, land) && land.AtBridgeAnchor &&
            land.EncounterCount == 27 && p.PilotPacks != null, "authenticated Core encounter roster at bridge");
        return new Bound(game, land);
    }

    private static Bound Load(byte[] map, string save)
    {
        Need(CharacterProgression.TryLoad(save, out var p) && p.SaveString() == save, "canonical character checkpoint");
        var game = new ArenaSimulation(Seed, p);
        var land = new ResourceLandExpedition(map, true);
        Need(land.TryBind(game) && p.SaveString() == save && land.EncounterCount == 27 &&
            p.ResourceLandRoute.HasValue && land.SkyTicks == p.ResourceLandRoute.Value.SkyTicks,
            "cold expedition rebind and live sky");
        return new Bound(game, land);
    }

    // Mirror the production ArenaRuntime.SaveCharacter checkpoint barrier:
    // quiet and stationary combat ticks update live sky without writing it
    // until the actual save point. Do not repair or reset gameplay state.
    private static string Checkpoint(Bound world)
    {
        world.Land.RecordSkyAtCheckpoint();
        string save = world.Progress.SaveString();
        Need(world.Progress.ResourceLandRoute.HasValue &&
            world.Progress.ResourceLandRoute.Value.SkyTicks == world.Land.SkyTicks,
            "checkpoint did not record actual live sky");
        return save;
    }

    private static WildwoodCombatEvent Tick(Bound world, long x, long z, long speed, bool strike, bool dodge)
    {
        world.Land.MoveEncounterPlayer(x, z, speed, dodge);
        world.Land.AdvanceSkyTick();
        return world.Land.StepEncounters(strike, dodge, x, z);
    }

    private static void Quiet(byte[] map, Action<bool, string> check)
    {
        var a = Start(map);
        var b = Load(map, Checkpoint(a));
        ulong start = a.Pack.Tick;
        int[] steps = new int[a.Pack.HP.Length];
        for (int tick = 1; tick <= QuietTicks; tick++)
        {
            var oldX = (int[])a.Pack.X.Clone(); var oldZ = (int[])a.Pack.Z.Clone();
            Need(Tick(a, 0, 0, 0, false, false) == WildwoodCombatEvent.None &&
                Tick(b, 0, 0, 0, false, false) == WildwoodCombatEvent.None, "sheltered bridge aggro");
            Need(a.Pack.Tick == start + (ulong)tick && a.Pack.Token() == b.Pack.Token() &&
                a.Land.SkyTicks == b.Land.SkyTicks && a.Land.ActiveEncounterIndex < 0 && a.Land.AtBridgeAnchor, "quiet replay diverged at " + tick);
            for (int i = 0; i < steps.Length; i++)
            {
                var centre = OpenWorldPilotPatrols.Centre(PilotPackState.Roster[i].Site);
                long distance = Dist(oldX[i], oldZ[i], a.Pack.X[i], a.Pack.Z[i]);
                if (distance > 0) steps[i]++;
                // IntegerSqrt rounds down. Permit the at-most-one-mm rounding
                // fringe, not an arbitrary extra step.
                Need(distance <= 282L * 282 && a.Land.CanStand(a.Pack.X[i], a.Pack.Z[i]) &&
                    Math.Abs(a.Pack.X[i] - centre.X) <= 18000 && Math.Abs(a.Pack.Z[i] - centre.Z) <= 18000 &&
                    a.Pack.HP[i] == PilotPackState.Roster[i].Definition.MaxHealth, "quiet movement bound at " + tick + "/" + i);
            }
            if (tick == 199 || tick == 200 || tick == 201 || tick == 9999 || tick == QuietTicks)
                b = Load(map, Checkpoint(b));
        }
        // This exact pinned authored route has no patrol pause: the measured
        // baseline moved every member on every tick. One motion then a long
        // freeze must not pass the scoped 10000-tick fixture.
        check(steps.All(n => n == QuietTicks) && Checkpoint(a) == Checkpoint(b),
            "pilot-884-authored-10000-quiet-ticks-cold-replay-no-frozen-member");
        Console.WriteLine("PILOT_MATRIX quiet actual map; moved_ticks_by_slot=" + string.Join(",", steps));
    }

    private static (long X, long Z)[] ReadRoute(byte[] bytes)
    {
        // Parse the same bytes whose digest was approved; never reopen the file.
        var points = new List<(long X, long Z)>();
        using (var reader = new StreamReader(new MemoryStream(bytes, false)))
        {
            string row;
            while ((row = reader.ReadLine()) != null)
            {
                if (row.Length == 0) continue;
                var fields = row.Split('\t');
                Need(fields.Length == 2, "pinned route row");
                points.Add((long.Parse(fields[0], CultureInfo.InvariantCulture), long.Parse(fields[1], CultureInfo.InvariantCulture)));
            }
        }
        Need(points.Count > 2 && points.Contains((435000L, 425000L)) &&
            points[points.Count - 1] == (435000L, 435000L), "review changed #871 route");
        return points.ToArray();
    }

    private static (long X, long Z, long Speed) Input(long dx, long dz)
    {
        long scale = Math.Max(Math.Abs(dx), Math.Abs(dz));
        if (scale == 0) return (0, 0, 0);
        long distance = FixedMath.IntegerSqrt(dx * dx + dz * dz);
        long speed = Math.Min(620, distance) * 10000 / ArenaSimulation.PlayerSpeedMmPerTick;
        return (dx * 10000 / scale, dz * 10000 / scale, speed);
    }

    // Same previously proven authored waypoints, but one actual combat tick
    // per movement step, never the older accelerated 40-step fixture clock.
    // Two initial phases are independent timing exposures, not claimed
    // geographically different paths.
    private static (Bound World, int Contact, int Ticks, long TravelMm) Approach(Bound world, (long X, long Z)[] route, int delay)
    {
        int ticks = 0; long traveled = 0;
        for (int i = 0; i < delay; i++) { Tick(world, 0, 0, 0, false, false); ticks++; }
        for (int point = 0; point < route.Length; point++)
        {
            int cap = 0;
            while (Dist(world.Land.Xmm, world.Land.Zmm, route[point].X, route[point].Z) > 40L * 40)
            {
                Need(++cap <= 150 && ++ticks <= 6000, "authored approach did not reach waypoint " + point);
                var v = Input(route[point].X - world.Land.Xmm, route[point].Z - world.Land.Zmm);
                long oldX = world.Land.Xmm, oldZ = world.Land.Zmm;
                var e = Tick(world, v.X, v.Z, v.Speed, false, false);
                traveled += FixedMath.IntegerSqrt(Dist(oldX, oldZ, world.Land.Xmm, world.Land.Zmm));
                Need((e & WildwoodCombatEvent.Routed) == 0, "approach routed before intended group");
                if (world.Pack.ActiveSite == TripleSite) return (world, point, ticks, traveled);
                Need(world.Pack.ActiveSite < 0 && world.Land.ActiveEncounterIndex < 0,
                    "approach intercepted by another encounter at waypoint " + point);
            }
        }
        for (int i = 0; i < 200; i++)
        {
            ticks++; Tick(world, 0, 0, 0, false, false);
            if (world.Pack.ActiveSite == TripleSite) return (world, route.Length - 1, ticks, traveled);
            Need(world.Pack.ActiveSite < 0 && world.Land.ActiveEncounterIndex < 0, "unexpected final-lane encounter");
        }
        throw new InvalidOperationException("pilot encounter matrix: target group never observed");
    }

    // Call the actual Core LOS predicate for an observational check. The
    // positive impact checks use the actual hero/attacker pose; the obstacle
    // control is not presented as an attack-through-wall experiment.
    private static bool Sight(ResourceLandExpedition land, long ax, long az, long bx, long bz)
    {
        var method = typeof(ResourceLandExpedition).GetMethod("GuardSight", BindingFlags.Instance | BindingFlags.NonPublic);
        Need(method != null, "real sight predicate missing");
        return (bool)method.Invoke(land, new object[] { ax, az, bx, bz });
    }

    private sealed record SaveObservation(string Kind, int Tick, ulong LiveSky, ulong? PersistedSky, ulong ResumedSky);
    private sealed record FightEvidence(string Trace, string Save, string ReentrySave,
        ulong FinalLiveSky, ulong? FinalPersistedSky, SaveObservation[] Saves);

    private static string Fight(byte[] map, string checkpoint, (long X, long Z)[] route, bool adaptive,
        bool reload, out bool observedRoute, out FightEvidence evidence, bool snapshotOnly = false)
    {
        var w = Load(map, checkpoint);
        var group = Enumerable.Range(0, w.Pack.HP.Length).Where(i => PilotPackState.Roster[i].Site == TripleSite).ToArray();
        int[] initial = (int[])w.Pack.HP.Clone();
        Need(group.Length == 3 && group.All(j => initial[j] > 0), "scenario requires the original three living members");
        var xp = w.Progress.TotalExperience; var kills = w.Progress.LifetimeKills;
        var trace = new StringBuilder();
        var saveObservations = new List<SaveObservation>();
        int impacts = 0, received = 0, landed = 0, warningTicks = 0, ticks = 0, resolvedMisses = 0;
        // Observation only: retain exact policy and all original coverage gates.
        int strikeRequests = 0, dodgeRequests = 0, swings = 0, dodges = 0;
        int steerRequests = 0, steerMoves = 0, dueContacts = 0, dueOutOfRange = 0, dueBlockedSight = 0;
        int firstWarning = 0, firstImpact = 0, firstHit = 0, firstRelease = 0;
        string firstTransition = "none";
        long primaryRange = w.Game.AttackRange(0);
        int nonfatalHpLoss = 0, heroWound = w.Land.ExpeditionHealth, lowestHero = heroWound;
        int lastImpact = -1, previousRecovery = 0;
        bool savedWarning = false, savedAction = false, routeEvent = false;
        string outcome = "tick-cap";
        for (int i = 0; i < (adaptive ? 4000 : 2000); i++)
        {
            if (group.All(j => w.Pack.HP[j] == 0)) { outcome = "cleared"; break; }
            if (w.Pack.ActiveSite != TripleSite) { outcome = "retreated"; break; }
            var land = w.Land; var pack = w.Pack;
            int target = land.ActiveEncounterIndex - FirstPack;
            Need(group.Contains(target) && pack.HP[target] > 0, "active target outside living group");
            long dx = pack.X[target] - land.Xmm, dz = pack.Z[target] - land.Zmm;
            var expectedTarget = group.Where(j => pack.HP[j] > 0)
                .OrderBy(j => Dist(land.Xmm, land.Zmm, pack.X[j], pack.Z[j])).ThenBy(j => j).First();
            Need(target == expectedTarget, "nearest stable-ID target mismatch");
            bool dodge = adaptive && pack.Windup > 0 && pack.Windup <= 3 && pack.Action == 0;
            // Defense-first coverage: allow the first real enemy warning to resolve
            // while using the existing late-window dodge, then the original adaptive
            // strike/dodge policy. This is a scripted observation, not balance tuning.
            bool strike = adaptive && !dodge && impacts > 0;
            long x = dodge ? -Math.Sign(dx) * 10000L : dx * dx + dz * dz > 2200L * 2200 ? Math.Sign(dx) * 10000L : 0;
            long z = dodge ? -Math.Sign(dz) * 10000L : dx * dx + dz * dz > 2200L * 2200 ? Math.Sign(dz) * 10000L : 0;
            if (strike) strikeRequests++;
            if (dodge) dodgeRequests++;
            bool moved = land.MoveEncounterPlayer(x, z, 10000, dodge);
            if (x != 0 || z != 0)
            {
                steerRequests++;
                if (moved) steerMoves++;
            }
            int beforeSite = pack.ActiveSite;
            long nearestRangeBefore = FixedMath.IntegerSqrt(Dist(land.Xmm, land.Zmm, pack.X[target], pack.Z[target]));
            int beforeWindup = pack.Windup, beforeAttacker = pack.Attacker;
            int beforeTarget = pack.Target, beforeAction = pack.Action, beforeAge = pack.Age, beforeStart = pack.Startup;
            int beforeHp = land.ExpeditionHealth;
            var before = (int[])pack.HP.Clone();
            if (beforeAction == 1 && beforeAge == beforeStart && beforeTarget >= 0 && beforeTarget < before.Length && before[beforeTarget] > 0)
            {
                dueContacts++;
                long range = w.Game.AttackRange(0);
                if (Dist(land.Xmm, land.Zmm, pack.X[beforeTarget], pack.Z[beforeTarget]) > range * range) dueOutOfRange++;
                else if (!Sight(land, land.Xmm, land.Zmm, pack.X[beforeTarget], pack.Z[beforeTarget])) dueBlockedSight++;
            }
            bool validImpact = beforeAttacker >= 0 &&
                Dist(land.Xmm, land.Zmm, pack.X[beforeAttacker], pack.Z[beforeAttacker]) <=
                    (long)CombatV2Rules.EnemyImpactReachMm * CombatV2Rules.EnemyImpactReachMm &&
                Dist(land.Xmm, land.Zmm, pack.AimX, pack.AimZ) <= 1400L * 1400 &&
                Sight(land, pack.X[beforeAttacker], pack.Z[beforeAttacker], land.Xmm, land.Zmm);
            land.AdvanceSkyTick();
            var e = land.StepEncounters(strike, dodge, x, z);
            ticks++;
            int hit = land.PilotLastHitEncounter - FirstPack, attacker = land.PilotLastAttackerEncounter - FirstPack;
            bool hurtHero = (e & WildwoodCombatEvent.HurtHero) != 0;
            if ((e & WildwoodCombatEvent.Swing) != 0) swings++;
            if ((e & WildwoodCombatEvent.Dodge) != 0) dodges++;
            if (firstWarning == 0 && pack.Windup > 0) firstWarning = ticks;
            if (firstImpact == 0 && attacker >= 0) firstImpact = ticks;
            if (firstHit == 0 && hit >= 0) firstHit = ticks;
            if (firstRelease == 0 && beforeSite >= 0 && pack.ActiveSite < 0) firstRelease = ticks;
            if (firstTransition == "none" && (e != WildwoodCombatEvent.None || pack.Action != beforeAction ||
                pack.Windup != beforeWindup || pack.ActiveSite != beforeSite))
                firstTransition = FormattableString.Invariant($"tick={ticks} event_flags={(int)e} nearest_member={target + FirstPack} nearest_range_mm={nearestRangeBefore} strike_request={strike} dodge_request={dodge} site={beforeSite}/{pack.ActiveSite} action={beforeAction}/{pack.Action} windup={beforeWindup}/{pack.Windup} hero_hp={beforeHp}/{land.ExpeditionHealth}");
            var changed = Enumerable.Range(0, before.Length).Where(j => before[j] != pack.HP[j]).ToArray();
            Need(changed.All(j => group.Contains(j) && pack.HP[j] < before[j]) && changed.Length <= 1,
                "damage escaped group or hit multiple members");
            if (changed.Length > 0)
            {
                Need(changed[0] == hit && beforeAction == 1 && beforeAge == beforeStart && beforeTarget == hit,
                    "hit was not the committed primary target");
                landed++;
            }
            if (attacker >= 0)
            {
                Need(group.Contains(attacker) && beforeWindup == 1 && beforeAttacker == attacker, "impact without its exclusive warning");
                int recovery = CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, PilotPackState.Roster[attacker].Definition.Kind);
                int windup = CombatV2Rules.EnemyWindupTicks(MonsterRole.None, PilotPackState.Roster[attacker].Definition.Kind);
                Need(lastImpact < 0 || ticks - lastImpact >= previousRecovery + windup, "group attack cadence exceeded real rule budget");
                if ((e & WildwoodCombatEvent.Routed) == 0)
                    Need(pack.Cooldown == recovery, "resolved attack did not enter its rule-table recovery");
                lastImpact = ticks; previousRecovery = recovery;
                impacts++;
                if (!hurtHero) resolvedMisses++;
            }
            if (hurtHero)
            {
                Need(attacker >= 0 && (adaptive || validImpact), "hero damage without pack impact or idle LOS/range");
                received++;
                if ((e & WildwoodCombatEvent.Routed) == 0) nonfatalHpLoss += Math.Max(0, beforeHp - land.ExpeditionHealth);
            }
            int warnings = Enumerable.Range(0, land.EncounterCount).Count(j => land.EncounterWindupAt(j) > 0);
            Need(warnings <= 1, "more than one attack warning in a tick");
            if (warnings > 0)
            {
                Need(pack.Windup > 0 && land.EncounterAttackerIndex == pack.Attacker + FirstPack &&
                    land.EncounterWindupAt(land.EncounterAttackerIndex) == pack.Windup, "warning identity disconnected from token");
                warningTicks++;
            }
            lowestHero = Math.Min(lowestHero, land.ExpeditionHealth);
            trace.Append(FormattableString.Invariant($"{x}/{z}/{strike}/{dodge}/{(int)e}/{land.Xmm}/{land.Zmm}/{land.ExpeditionHealth}/{hit}/{attacker}/{pack.Token()}\n"));
            // Save before the actual future impact, and before the committed hero
            // action completes. The other run never reloads.
            // Preserve the original comparison exactly. On RED the third
            // control captures the same checkpoint without reconstructing Core.
            if ((reload || snapshotOnly) && pack.Windup > 0 && !savedWarning)
            {
                ulong live = w.Land.SkyTicks;
                string snapshot = Checkpoint(w);
                ulong? persisted = w.Progress.ResourceLandRoute?.SkyTicks;
                if (reload) w = Load(map, snapshot);
                saveObservations.Add(new SaveObservation("warning", ticks, live, persisted, w.Land.SkyTicks));
                savedWarning = true;
            }
            if ((reload || snapshotOnly) && pack.Action == 1 && !savedAction)
            {
                ulong live = w.Land.SkyTicks;
                string snapshot = Checkpoint(w);
                ulong? persisted = w.Progress.ResourceLandRoute?.SkyTicks;
                if (reload) w = Load(map, snapshot);
                saveObservations.Add(new SaveObservation("action", ticks, live, persisted, w.Land.SkyTicks));
                savedAction = true;
            }
            if ((e & WildwoodCombatEvent.Routed) != 0)
            {
                Need(land.AtBridgeAnchor && w.Pack.ActiveSite < 0 &&
                    land.ExpeditionHealth == Math.Max(1, w.Game.MaxPlayerHealth / 2), "routed hero did not recover at the real spawn");
                outcome = "routed"; routeEvent = true; break;
            }
        }
        if (outcome == "tick-cap" && group.All(j => w.Pack.HP[j] == 0)) outcome = "cleared";
        int[] dead = group.Where(j => initial[j] > 0 && w.Pack.HP[j] == 0).ToArray();
        Need(w.Progress.TotalExperience - xp == dead.Aggregate(BigInteger.Zero, (sum, j) => sum + PilotPackState.Roster[j].Definition.Experience) &&
            w.Progress.LifetimeKills - kills == dead.Length, "reward count differs from defeated members");
        bool covered = warningTicks > 0 && impacts > 0 && (adaptive ? landed > 0 : received > 0);
        if (!covered)
        {
            // Do not change the acceptance predicate. Diagnose whether the
            // policy actually entered the intended battle; due contacts
            // are observations before the Core step, not claimed attacks.
            Console.WriteLine(FormattableString.Invariant($"PILOT_COVERAGE_DIAG adaptive={adaptive} reload={reload} save_only={snapshotOnly} outcome={outcome} ticks={ticks} warning_ticks={warningTicks} impacts={impacts} hero_received={received} landed_enemy_hits={landed} misses={resolvedMisses} strike_requests={strikeRequests} swing_events={swings} dodge_requests={dodgeRequests} dodge_events={dodges} steer_requests={steerRequests} steer_moves={steerMoves} due_contact_ticks={dueContacts} due_contact_out_of_range={dueOutOfRange} due_contact_blocked_sight={dueBlockedSight} initial_primary_range_mm={primaryRange} first_warning_tick={firstWarning} first_impact_tick={firstImpact} first_hit_tick={firstHit} first_release_tick={firstRelease}"));
            Console.WriteLine("PILOT_COVERAGE_DIAG first_transition " + firstTransition);
        }
        Need(covered, "scenario did not exercise actual battle");
        // These are exact baseline policies on this one authored group, not
        // general balance requirements. Contacts alone cannot pass a retreat
        // or a tick-cap instead of the observed clear/death-reentry outcome.
        Need(adaptive ? outcome == "cleared" && dead.Length == group.Length && !routeEvent :
            outcome == "routed" && routeEvent && dead.Length == 0,
            "scenario did not reach its declared defense-first clear or pressure death outcome");
        if (reload || snapshotOnly) Need(savedWarning && (!adaptive || savedAction), "mid-action checkpoint coverage absent");
        string final = Checkpoint(w);
        Need(Load(map, final).Progress.SaveString() == final, "final cold save changed");
        observedRoute = routeEvent;
        string reentry = "not-routed", reentrySave = null;
        if (routeEvent)
        {
            // Real death/respawn, then use the same path again. The saved
            // wounded/dead members and earned progression may not reset.
            int[] postDeath = (int[])w.Pack.HP.Clone();
            var result = Approach(Load(map, final), route, 0);
            var entering = result.World;
            Need(entering.Pack.HP.SequenceEqual(postDeath) && Checkpoint(entering) != final &&
                entering.Progress.TotalExperience == w.Progress.TotalExperience &&
                entering.Progress.LifetimeKills == w.Progress.LifetimeKills, "death/reentry reset encounter or duplicated reward");
            reentrySave = Checkpoint(entering);
            reentry = FormattableString.Invariant($"{result.Ticks}:{result.TravelMm}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(reentrySave)))}");
        }
        Need(adaptive || reentrySave != null, "pressure scenario did not complete actual reentry");
        string traceText = trace.ToString();
        evidence = new FightEvidence(traceText, final, reentrySave, w.Land.SkyTicks,
            w.Progress.ResourceLandRoute?.SkyTicks, saveObservations.ToArray());
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(traceText)));
        return FormattableString.Invariant($"policy={(adaptive ? "strike-dodge" : "pressure-no-strike")} outcome={outcome} ticks={ticks} warning_ticks={warningTicks} impacts={impacts} misses={resolvedMisses} hero_damage_events={received} enemy_hits={landed} nonfatal_hp_loss_on_damage_ticks={nonfatalHpLoss} initial_hp={heroWound} min_observed_hp={lowestHero} defeated={dead.Length} enemy_hp_removed={group.Sum(j => initial[j] - w.Pack.HP[j])} reentry={reentry} trace_sha256={digest} save_sha256={Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(final)))}");
    }

    private static string Fingerprint(string text) => text == null ? "absent" :
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Compare serialized section digests, not values. Keys are validated
    // ASCII names from the existing AC22 container, never arbitrary content.
    private static Dictionary<string, string> SaveDigests(string value)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (value == null) return result;
        string[] fields = value.Split('|');
        if (fields.Length < 5 || fields[0] != "AC22" ||
            !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
            count != fields.Length - 5)
        { result["container"] = Fingerprint(value); return result; }
        result["base"] = Fingerprint(fields[2]);
        for (int i = 4; i < fields.Length - 1; i++)
        {
            int split = fields[i].IndexOf('=');
            if (split <= 0 || split > 64) { result["container"] = Fingerprint(value); return result; }
            string key = fields[i].Substring(0, split);
            if (!key.All(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-'))
            { result["container"] = Fingerprint(value); return result; }
            result[key] = Fingerprint(fields[i].Substring(split + 1));
        }
        return result;
    }

    private static string[] SaveDifferences(string a, string b)
    {
        var left = SaveDigests(a); var right = SaveDigests(b);
        return left.Keys.Concat(right.Keys).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => (Key: k, Left: left.TryGetValue(k, out var l) ? l : "absent",
                Right: right.TryGetValue(k, out var r) ? r : "absent"))
            .Where(item => item.Left != item.Right)
            .Select(item => item.Key + ": " + item.Left + " != " + item.Right).ToArray();
    }

    // Only the first unequal tick, scalar fields and an opaque token digest.
    // The full trace/save/member token remain in memory and are never logged.
    private static void ReportTraceDifference(string a, string b)
    {
        string[] left = a.Split((char)10, StringSplitOptions.RemoveEmptyEntries);
        string[] right = b.Split((char)10, StringSplitOptions.RemoveEmptyEntries);
        int n = Math.Min(left.Length, right.Length);
        int i = 0;
        while (i < n && left[i] == right[i]) i++;
        if (i == n)
        {
            Console.WriteLine("PILOT_DIAG trace_prefix_equal=" + n + " left_ticks=" + left.Length + " right_ticks=" + right.Length);
            return;
        }
        Console.WriteLine("PILOT_DIAG first_trace_difference_tick=" + (i + 1));
        // Eleven fields; the final standard Base64 token may itself contain '/'.
        string[] l = left[i].Split(new[] {'/'}, 11), r = right[i].Split(new[] {'/'}, 11);
        string[] names = { "input_x", "input_z", "strike", "dodge", "events", "hero_x", "hero_z", "hero_hp", "hit", "attacker", "pack" };
        if (l.Length != 11 || r.Length != 11)
        { Console.WriteLine("PILOT_DIAG trace_row_hashes=" + Fingerprint(left[i]) + "/" + Fingerprint(right[i])); return; }
        for (int field = 0; field < 11; field++)
            if (!String.Equals(l[field], r[field], StringComparison.Ordinal))
            {
                if (field == 10)
                {
                    Console.WriteLine("PILOT_DIAG pack_token_hashes=" + Fingerprint(l[field]) + "/" + Fingerprint(r[field]));
                    if (PilotPackState.TryRead(l[field], true, false, out var p) &&
                        PilotPackState.TryRead(r[field], true, false, out var q))
                    {
                        var pl = new (string Name, long Value)[] { ("tick", (long)p.Tick), ("site",p.ActiveSite), ("attacker",p.Attacker),
                            ("target",p.Target), ("windup",p.Windup), ("cooldown",p.Cooldown), ("aim_x",p.AimX), ("aim_z",p.AimZ),
                            ("action",p.Action), ("age",p.Age), ("startup",p.Startup), ("total",p.Total), ("stamina",p.Stamina),
                            ("regen",p.Regen), ("roll_x",p.RollX), ("roll_z",p.RollZ), ("hero_stagger",p.HeroStagger) };
                        long[] qr = { (long)q.Tick,q.ActiveSite,q.Attacker,q.Target,q.Windup,q.Cooldown,q.AimX,q.AimZ,q.Action,
                            q.Age,q.Startup,q.Total,q.Stamina,q.Regen,q.RollX,q.RollZ,q.HeroStagger };
                        for (int k = 0; k < pl.Length; k++)
                            if (pl[k].Value != qr[k])
                            { Console.WriteLine(FormattableString.Invariant($"PILOT_DIAG first_pack_scalar={pl[k].Name} {pl[k].Value}/{qr[k]}")); return; }
                        for (int slot = 0; slot < p.HP.Length; slot++)
                            if (p.HP[slot] != q.HP[slot] || p.X[slot] != q.X[slot] || p.Z[slot] != q.Z[slot] || p.Stun[slot] != q.Stun[slot])
                            { Console.WriteLine(FormattableString.Invariant($"PILOT_DIAG first_member_diff={slot + FirstPack} hp_equal={p.HP[slot] == q.HP[slot]} x_equal={p.X[slot] == q.X[slot]} z_equal={p.Z[slot] == q.Z[slot]} stun_equal={p.Stun[slot] == q.Stun[slot]}")); return; }
                    }
                }
                else Console.WriteLine("PILOT_DIAG " + names[field] + "=" + l[field] + "/" + r[field]);
            }
    }

    private static void ReportReplayDifference(string label, string a, string b, FightEvidence left, FightEvidence right)
    {
        Console.WriteLine("PILOT_DIAG pair=" + label);
        var l = a.Split(' ').ToDictionary(s => s.Split('=')[0], StringComparer.Ordinal);
        var r = b.Split(' ').ToDictionary(s => s.Split('=')[0], StringComparer.Ordinal);
        foreach (string key in l.Keys.OrderBy(s => s, StringComparer.Ordinal))
            if (r.TryGetValue(key, out string value) && l[key] != value)
                Console.WriteLine("PILOT_DIAG metric " + l[key] + " != " + value);
        foreach (var observation in left.Saves.Select(s => (Side: "left", Value: s)).Concat(right.Saves.Select(s => (Side: "right", Value: s))))
            Console.WriteLine(FormattableString.Invariant($"PILOT_DIAG checkpoint {observation.Side} {observation.Value.Kind} tick={observation.Value.Tick} live_sky={observation.Value.LiveSky} persisted_sky={observation.Value.PersistedSky} resumed_sky={observation.Value.ResumedSky}"));
        Console.WriteLine(FormattableString.Invariant($"PILOT_DIAG final_sky live={left.FinalLiveSky}/{right.FinalLiveSky} persisted={left.FinalPersistedSky}/{right.FinalPersistedSky}"));
        if (left.Trace == right.Trace) Console.WriteLine("PILOT_DIAG trace_equal=true");
        else ReportTraceDifference(left.Trace, right.Trace);
        if (left.Save != right.Save)
            foreach (string line in SaveDifferences(left.Save, right.Save).Take(8))
                Console.WriteLine("PILOT_DIAG final_save_section_hash " + line);
        if (left.ReentrySave != right.ReentrySave)
            foreach (string line in SaveDifferences(left.ReentrySave, right.ReentrySave).Take(8))
                Console.WriteLine("PILOT_DIAG reentry_save_section_hash " + line);
    }

    private static void Leash(byte[] map, string checkpoint, (long X, long Z)[] route, int contact, int phase, Action<bool, string> check)
    {
        var w = Load(map, checkpoint); int[] hp = (int[])w.Pack.HP.Clone();
        var xp = w.Progress.TotalExperience;
        int ticks = 0; long travel = 0;
        for (int point = contact - 1; point >= 0; point--)
        {
            int cap = 0;
            while (Dist(w.Land.Xmm, w.Land.Zmm, route[point].X, route[point].Z) > 40L * 40)
            {
                Need(++cap <= 150 && ++ticks <= 6000, "reverse route blocked");
                var v = Input(route[point].X - w.Land.Xmm, route[point].Z - w.Land.Zmm);
                long oldX = w.Land.Xmm, oldZ = w.Land.Zmm;
                var e = Tick(w, v.X, v.Z, v.Speed, false, false);
                travel += FixedMath.IntegerSqrt(Dist(oldX, oldZ, w.Land.Xmm, w.Land.Zmm));
                Need((e & WildwoodCombatEvent.Routed) == 0, "routed instead of leaving leash");
                if ((e & WildwoodCombatEvent.Retreated) != 0 && w.Pack.ActiveSite < 0)
                {
                    var c = OpenWorldPilotPatrols.Centre(TripleSite);
                    check(Dist(w.Land.Xmm, w.Land.Zmm, c.X, c.Z) > 24000L * 24000 &&
                        w.Pack.HP.SequenceEqual(hp) && w.Progress.TotalExperience == xp &&
                        Load(map, Checkpoint(w)).Pack.Token() == w.Pack.Token(),
                        "pilot-884-real-leash-release-retains-ledger-phase-" + phase);
                    Console.WriteLine(FormattableString.Invariant($"PILOT_MATRIX leash_phase={phase} reverse_ticks={ticks} reverse_mm={travel}"));
                    return;
                }
            }
        }
        throw new InvalidOperationException("pilot encounter matrix: no observed leash release");
    }

    internal static void Run(Action<bool, string> check, bool requireAuthored = false)
    {
        Catalog(check);
        // Public Core CI is pure even when private files happen to exist.
        // Authored acceptance requires explicit opt-in and both original inputs.
        if (!requireAuthored)
        {
            Console.WriteLine("PILOT_MATRIX AUTHORED_NOT_RUN: explicit --pilot-encounter-matrix required; catalog/serialization only.");
            return;
        }
        Need(File.Exists(Layout) && File.Exists(Route), "authored acceptance requires original layout and #871 path");
        byte[] routeBytes = File.ReadAllBytes(Route);
        string routeHash = Convert.ToHexString(SHA256.HashData(routeBytes));
        Need(String.Equals(routeHash, RouteSha256, StringComparison.Ordinal), "authored #871 route revision mismatch");
        var route = ReadRoute(routeBytes);
        byte[] map = File.ReadAllBytes(Layout);
        Quiet(map, check);
        Console.WriteLine("PILOT_MATRIX layout_sha256=" + Convert.ToHexString(SHA256.HashData(map)) +
            " route_sha256=" + routeHash);
        var los = Start(map).Land;
        check(los.CanStand(262087, 321918) && los.CanStand(288087, 321918) &&
            !Sight(los, 262087, 321918, 288087, 321918),
            "pilot-884-real-authored-obstacle-blocks-core-sight-predicate");
        bool deathReentry = false;
        foreach (int phase in new[] { 0, 100 })
        {
            var contact = Approach(Start(map), route, phase);
            var again = Approach(Start(map), route, phase);
            string save = Checkpoint(contact.World);
            check(save == Checkpoint(again.World) && contact.Contact == again.Contact &&
                contact.Ticks == again.Ticks && contact.TravelMm == again.TravelMm, "pilot-886-authored-approach-repeat-phase-" + phase);
            Leash(map, save, route, contact.Contact, phase, check);
            foreach (bool adaptive in new[] { false, true })
            {
                var a = Fight(map, save, route, adaptive, false, out bool deathA, out var evidenceA);
                var b = Fight(map, save, route, adaptive, true, out bool deathB, out var evidenceB);
                if (a != b || deathA != deathB)
                {
                    ReportReplayDifference("uninterrupted-vs-reload", a, b, evidenceA, evidenceB);
                    try
                    {
                        var savedOnly = Fight(map, save, route, adaptive, false, out bool deathS, out var evidenceS, true);
                        Console.WriteLine(FormattableString.Invariant($"PILOT_DIAG save_only_equals_uninterrupted={savedOnly == a && deathS == deathA} save_only_equals_reload={savedOnly == b && deathS == deathB}"));
                        ReportReplayDifference("save-only-vs-reload", savedOnly, b, evidenceS, evidenceB);
                    }
                    catch (Exception error) { Console.WriteLine("PILOT_DIAG save-only control failed: " + error.GetType().Name); }
                }
                check(a == b && deathA == deathB, "pilot-886-combat-matrix-replay-" + phase + "-" + adaptive);
                deathReentry |= deathA && deathB;
                Console.WriteLine(FormattableString.Invariant($"PILOT_MATRIX approach_phase={phase} approach_ticks={contact.Ticks} approach_mm={contact.TravelMm} groups_reached=1 ") + a);
            }
        }
        check(deathReentry, "pilot-886-matrix-observed-real-death-and-reentry");
    }
}
