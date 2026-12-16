using System;
using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;

/// <summary>
/// The group rule of issue #127 (owner decision of 5 December 2026): under combat v2 at most two creatures announce a
/// blow at the player at the same time; the others lurk on a ring around the player and move up when a place is free.
/// The ember warden's pulse keeps its own rhythm and takes one of the two places while it is announced.
/// </summary>
internal static class AttackTokenTests
{
    private sealed class Watch
    {
        public int MaxAtOnce, TicksAboveTwo, HitTicks, LurkTicks;
        public long HealthLost;
        public readonly Dictionary<int, int> Started = new Dictionary<int, int>();
    }

    private static ArenaSimulation World(ulong seed, bool v2 = true)
    {
        var p = new CharacterProgression();
        if (v2) p.UseCombatV2();
        var w = new ArenaSimulation(seed, p);
        w.Monsters.Clear();
        return w;
    }

    private static MonsterState Add(ArenaSimulation w, int id, MonsterRole role, int kind, long dx, long dz)
    {
        long x = w.PlayerXmm + dx, z = w.PlayerZmm + dz;
        var m = new MonsterState
        {
            Id = id, Kind = kind, Family = role == MonsterRole.None ? MonsterFamily.Legacy : MonsterFamily.Undead, Role = role,
            Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z, Health = 50000, MaxHealth = 50000
        };
        w.Monsters.Add(m);
        return m;
    }

    private static long Distance(ArenaSimulation w, MonsterState m)
    { return FixedMath.IntegerSqrt(FixedMath.Square(m.Xmm - w.PlayerXmm) + FixedMath.Square(m.Zmm - w.PlayerZmm)); }

    /// <summary>A standing player who is never allowed to fall; counts announced blows, hits and lurking.</summary>
    private static Watch Stand(ArenaSimulation w, int ticks)
    {
        var watch = new Watch(); var before = new Dictionary<int, int>();
        for (int t = 0; t < ticks; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(w, w.MaxPlayerHealth);
            int hp = w.PlayerHealth; w.SetMoveInput(0, 0); w.Step();
            if (w.PlayerHealth < hp) { watch.HitTicks++; watch.HealthLost += hp - w.PlayerHealth; }
            int atOnce = 0; bool lurker = false;
            foreach (var m in w.Monsters)
            {
                before.TryGetValue(m.Id, out int prior);
                if (m.BossWindupTicks > 0 && !m.WindupAtCompanion) atOnce++; // every warning at the player, the pulse too
                if (m.BossWindupTicks > prior) { watch.Started.TryGetValue(m.Id, out int c); watch.Started[m.Id] = c + 1; }
                before[m.Id] = m.BossWindupTicks;
                long d = Distance(w, m);
                // Ready to strike, yet waiting on the ring instead of standing in reach.
                if (m.Role != MonsterRole.Ranged && m.BossWindupTicks == 0 && m.AttackCooldownTicks == 0 &&
                    d >= MonsterTactics.LurkMm - 300 && d <= MonsterTactics.LurkMm + 700) lurker = true;
            }
            watch.MaxAtOnce = Math.Max(watch.MaxAtOnce, atOnce);
            if (atOnce > MonsterTactics.MaximumAttackers) watch.TicksAboveTwo++;
            if (lurker) watch.LurkTicks++;
        }
        return watch;
    }

    /// <summary>
    /// Standing player, the first <paramref name="near"/> creatures fight. Fewest and most blows begun by one of them, the
    /// longest wait between two of a creature's blows, and how often a creature came inside 2 m and left without a blow.
    /// </summary>
    private static void Fairness(ArenaSimulation w, int near, int ticks, out int fewest, out int most, out int longestGap, out int crossings, out int total)
    {
        var starts = new int[near]; var last = new int[near]; var prior = new int[near]; var wasInside = new bool[near]; var seenInside = new bool[near];
        longestGap = 0; crossings = 0;
        for (int t = 0; t < ticks; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(w, w.MaxPlayerHealth);
            w.SetMoveInput(0, 0); w.Step();
            for (int i = 0; i < near; i++)
            {
                var m = w.Monsters[i];
                if (m.BossWindupTicks > prior[i]) { starts[i]++; if (starts[i] > 1) longestGap = Math.Max(longestGap, t - last[i]); last[i] = t; }
                prior[i] = m.BossWindupTicks;
                // Pacing: a creature that came inside the 2 m line and left again without having begun a blow.
                bool inside = Distance(w, m) < 2000;
                if (m.BossWindupTicks > 0) seenInside[i] = false;
                if (inside && !wasInside[i]) seenInside[i] = true;
                if (wasInside[i] && !inside && seenInside[i]) crossings++;
                wasInside[i] = inside;
            }
        }
        for (int i = 0; i < near; i++) longestGap = Math.Max(longestGap, starts[i] == 0 ? ticks : ticks - 1 - last[i]);
        fewest = starts.Min(); most = starts.Max(); total = starts.Sum();
    }

    public static void Run(Action<bool, string> require)
    {
        require(CombatV2Rules.Revision == 8 && MonsterTactics.MaximumAttackers == 2, "tokens-rule-revision-is-8-and-two-attack-at-once"); // 7: stance, stagger and knockdown, 8: the slow, heavy tempo

        // Four ghouls round a standing player: never more than two announce at once and everyone gets a turn.
        var four = World(4711);
        Add(four, 1, MonsterRole.None, 0, 6000, 0); Add(four, 2, MonsterRole.None, 0, -6000, 0);
        Add(four, 3, MonsterRole.None, 0, 0, 6000); Add(four, 4, MonsterRole.None, 0, 0, -6000);
        var f = Stand(four, 300);
        require(f.MaxAtOnce == 2 && f.TicksAboveTwo == 0, "tokens-four-ghouls-never-more-than-two-at-once");
        require(four.Monsters.All(m => f.Started.TryGetValue(m.Id, out int c) && c >= 4), "tokens-every-ghoul-gets-its-turn");
        require(f.HitTicks >= 25, "tokens-blows-come-in-turns-not-in-one-tick");
        Console.WriteLine("ATTACK_TOKENS four-ghouls hitTicks=" + f.HitTicks + " hpLost=" + f.HealthLost + " lurkTicks=" + f.LurkTicks +
            " started=" + string.Join(",", four.Monsters.Select(m => f.Started[m.Id])));

        // Six ghouls: more are ready than there are places, so those without one wait on the ring and move up.
        var six = World(4711);
        for (int i = 0; i < 6; i++) Add(six, 1 + i, MonsterRole.None, 0, (i % 3 - 1) * 5000, (i < 3 ? 1 : -1) * 6000);
        var s6 = Stand(six, 300);
        require(s6.MaxAtOnce == 2 && s6.TicksAboveTwo == 0, "tokens-six-ghouls-never-more-than-two-at-once");
        require(six.Monsters.All(m => s6.Started.TryGetValue(m.Id, out int c) && c >= 4), "tokens-every-one-of-six-ghouls-gets-its-turn");
        require(s6.LurkTicks >= 100, "tokens-ghouls-without-a-place-wait-on-the-ring");
        // One creature comes on turn every TurnTicks, so a crowd presses no harder than a small group.
        require(s6.HealthLost <= f.HealthLost * 11 / 10, "tokens-pressure-does-not-grow-from-four-to-six");
        Console.WriteLine("ATTACK_TOKENS six-ghouls hitTicks=" + s6.HitTicks + " hpLost=" + s6.HealthLost + " lurkTicks=" + s6.LurkTicks +
            " started=" + string.Join(",", six.Monsters.Select(m => s6.Started[m.Id])));

        // Independent review of PR #228: the turns are fair and nobody paces in and out. Six ghouls near the player and
        // ten far away that take no part (a woodland run holds sixteen creatures); eight near and eight far; three elites.
        foreach (var (near, far, label) in new[] { (6, 10, "six-of-sixteen"), (8, 8, "eight-of-sixteen"), (5, 11, "five-of-sixteen") })
        {
            var crowd = World(4711);
            for (int i = 0; i < near; i++) Add(crowd, 1 + i, MonsterRole.None, 0, (i % 4 - 2) * 3000 + 1500, (i < near / 2 ? 1 : -1) * 6000);
            for (int i = 0; i < far; i++) Add(crowd, 1 + near + i, MonsterRole.None, 0, 30000 + i * 1500, 30000);
            Fairness(crowd, near, 1500, out int fewest, out int most, out int crowdGap, out int crossings, out _);
            Console.WriteLine("ATTACK_TOKENS " + label + " starts=" + fewest + ".." + most + " longestGap=" + crowdGap + " crossings=" + crossings);
            require(fewest * 10 >= most * 7, "tokens-turns-are-fair-" + label);
            require(crowdGap <= 12 * near, "tokens-nobody-waits-long-" + label);
            require(crossings <= 3 * near, "tokens-nobody-paces-in-and-out-" + label);
        }
        var elites = World(4711);
        for (int i = 0; i < 3; i++) Add(elites, 1 + i, MonsterRole.Elite, 1, (i - 1) * 4000, 6000);
        Fairness(elites, 3, 1500, out int eliteFewest, out int eliteMost, out int eliteGap, out _, out _);
        Console.WriteLine("ATTACK_TOKENS three-elites starts=" + eliteFewest + ".." + eliteMost + " longestGap=" + eliteGap);
        require(eliteFewest * 10 >= eliteMost * 7 && eliteGap <= 80, "tokens-three-elites-all-get-their-turn");

        // Two creatures are below the limit: both strike together as before. Revision 8: a ghoul's whole swing takes
        // 24 ticks (revision 7: 17), so each strikes twelve times in 300 ticks instead of seventeen.
        var two = World(4711);
        Add(two, 1, MonsterRole.None, 0, 6000, 0); Add(two, 2, MonsterRole.None, 0, -6000, 0);
        var t2 = Stand(two, 300);
        Console.WriteLine("ATTACK_TOKENS two-ghouls hitTicks=" + t2.HitTicks + " hpLost=" + t2.HealthLost +
            " starts=" + string.Join(",", two.Monsters.Select(m => t2.Started.TryGetValue(m.Id, out int c) ? c : 0)));
        require(t2.MaxAtOnce == 2 && t2.HitTicks == 12 && t2.HealthLost == 960 && two.Monsters.All(m => t2.Started[m.Id] == 12),
            "tokens-two-ghouls-fight-as-before");

        // A room group of the crypt (two archers, a shield bearer, two swarm creatures): arrows count too.
        var room = World(4711);
        Add(room, 1, MonsterRole.Ranged, 0, 6000, 0); Add(room, 2, MonsterRole.Ranged, 0, -6000, 0); Add(room, 3, MonsterRole.Shield, 1, 0, 6000);
        Add(room, 4, MonsterRole.Swarm, 0, 3000, -5000); Add(room, 5, MonsterRole.Swarm, 0, -3000, -5000);
        var r = Stand(room, 400);
        require(r.MaxAtOnce == 2 && r.TicksAboveTwo == 0, "tokens-room-group-never-more-than-two-at-once");
        require(room.Monsters.All(m => r.Started.TryGetValue(m.Id, out int c) && c >= 2), "tokens-every-role-of-the-room-group-gets-its-turn");
        Console.WriteLine("ATTACK_TOKENS room-group hitTicks=" + r.HitTicks + " hpLost=" + r.HealthLost +
            " started=" + string.Join(",", room.Monsters.Select(m => r.Started[m.Id])));

        // Second review of PR #228: an archer that waits far away still comes up to its range, so its first arrow is not
        // held back until its turn happens to find it close enough.
        var farShot = World(4711);
        for (int i = 0; i < 5; i++) Add(farShot, 1 + i, MonsterRole.None, 0, (i - 2) * 2500, 6000);
        var farArcher = Add(farShot, 9, MonsterRole.Ranged, 0, 0, -12500);
        int firstArrow = -1;
        for (int t = 0; t < 120 && firstArrow < 0; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(farShot, farShot.MaxPlayerHealth);
            farShot.SetMoveInput(0, 0); farShot.Step();
            if (farArcher.BossWindupTicks > 0) firstArrow = t;
        }
        Console.WriteLine("ATTACK_TOKENS far-archer firstArrow=" + firstArrow);
        require(firstArrow >= 0 && firstArrow <= 26 + 6 * MonsterTactics.TurnTicks, "tokens-far-archer-comes-up-while-it-waits");

        // Combat v1 has no group rule: four ghouls still land in one tick.
        var old = World(4711, v2: false);
        Add(old, 1, MonsterRole.None, 0, 6000, 0); Add(old, 2, MonsterRole.None, 0, -6000, 0);
        Add(old, 3, MonsterRole.None, 0, 0, 6000); Add(old, 4, MonsterRole.None, 0, 0, -6000);
        int worstTick = 0;
        for (int t = 0; t < 120; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(old, old.MaxPlayerHealth);
            int hp = old.PlayerHealth; old.SetMoveInput(0, 0); old.Step();
            worstTick = Math.Max(worstTick, hp - old.PlayerHealth);
        }
        require(worstTick == 4 * 40, "tokens-combat-v1-keeps-four-blows-in-one-tick");

        // The ember warden's pulse keeps its rhythm; it takes one of the two places while it is announced.
        var p2 = new CharacterProgression(); p2.UseCombatV2();
        var ember = new ArenaSimulation(61, p2, new System.Numerics.BigInteger(2));
        var warden = ember.Monsters.First(m => m.Kind == 3);
        ember.Monsters.RemoveAll(m => m != warden);
        warden.Xmm = ember.PlayerXmm; warden.Zmm = ember.PlayerZmm + 6000; warden.Health = warden.MaxHealth = 50000;
        Add(ember, 21, MonsterRole.None, 0, 6000, 0); Add(ember, 22, MonsterRole.None, 0, -6000, 0); Add(ember, 23, MonsterRole.None, 0, 0, -6000);
        int pulses = 0, tooMany = 0, longestGap = 0, sincePulse = 0; bool pulseBefore = false;
        for (int t = 0; t < 400; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(ember, ember.MaxPlayerHealth);
            ember.SetMoveInput(0, 0); ember.Step();
            bool pulse = ember.PulseAnnounced(warden);
            if (pulse && !pulseBefore) { pulses++; if (pulses > 1) longestGap = Math.Max(longestGap, sincePulse); sincePulse = 0; }
            sincePulse++;
            pulseBefore = pulse;
            // Every warning at the player counts, the pulse included (CodeRabbit on PR #228).
            if (ember.Monsters.Count(m => m.BossWindupTicks > 0 && !m.WindupAtCompanion) > MonsterTactics.MaximumAttackers) tooMany++;
        }
        require(tooMany == 0, "tokens-ember-fight-never-more-than-two-warnings-the-pulse-included");
        // The pulse waits for a free place, then it comes first: it is late by about one swing's warning, never by more
        // than two (the second review measured up to 13 ticks with a crowd of slow creatures).
        require(pulses >= 6 && longestGap <= ArenaSimulation.EmberPulseCooldownTicks + 2 * CombatV2Rules.EnemyWindupTicks(MonsterRole.None, 3) + 2,
            "tokens-ember-pulse-keeps-its-rhythm-within-one-warning");

        // CodeRabbit on PR #228: a pulse that falls due while ready creatures stand in reach takes one of the two places;
        // it does not come on top of two fresh swings. Tried at several ticks.
        bool pulseOnTop = false, pulseStarted = true;
        for (int shift = 0; shift < 48; shift += 12)
        {
            var due = new ArenaSimulation(61, p2, new System.Numerics.BigInteger(2));
            var w3 = due.Monsters.First(m => m.Kind == 3);
            due.Monsters.RemoveAll(m => m != w3);
            w3.Xmm = due.PlayerXmm; w3.Zmm = due.PlayerZmm + 1500; w3.Health = w3.MaxHealth = 50000; w3.BossPulseCooldownTicks = 0; w3.AttackCooldownTicks = 0;
            Add(due, 31, MonsterRole.None, 0, 1500, 0); Add(due, 32, MonsterRole.None, 0, -1500, 0); Add(due, 33, MonsterRole.None, 0, 0, -1500);
            for (int t = 0; t < shift; t++) { foreach (var m in due.Monsters) { m.AttackCooldownTicks = 100; } due.SetMoveInput(0, 0); due.Step(); }
            foreach (var m in due.Monsters) { m.AttackCooldownTicks = 0; m.BossWindupTicks = 0; m.PulseWindup = false; }
            w3.BossPulseCooldownTicks = 0;
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(due, due.MaxPlayerHealth);
            due.SetMoveInput(0, 0); due.Step();
            pulseOnTop |= due.Monsters.Count(m => m.BossWindupTicks > 0) > MonsterTactics.MaximumAttackers;
            pulseStarted &= due.PulseAnnounced(w3);
        }
        require(!pulseOnTop, "tokens-due-pulse-does-not-come-on-top-of-two-swings");
        require(pulseStarted, "tokens-due-pulse-takes-a-place-first");

        // Codex on PR #228: a creature that was after the companion turns to the player when he falls in the same tick.
        // It took no turn, yet it must not begin a third warning beside two that are running.
        var road = CompanionForgeTests.RescueFixture();
        require(road.RecruitHunter().Accepted && road.CompanionPresent, "tokens-fixture-hunter-follows");
        road.Progression.UseCombatV2();
        var hunter = road.Progression.Companion;
        road.Monsters.RemoveAll(m => m.Kind != 4 && m.Kind != 5);
        long hx0 = road.PlayerXmm + 1000, hz0 = road.PlayerZmm;
        hunter.Xmm = hunter.PreviousXmm = hx0; hunter.Zmm = hunter.PreviousZmm = hz0; hunter.Health = 1;
        MonsterState Place(int id, long x, long z, int windup, bool atCompanion)
        {
            var m = new MonsterState { Id = id, Kind = 0, Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z, Health = 50000, MaxHealth = 50000,
                BossWindupTicks = windup, WindupAtCompanion = atCompanion, AttackCooldownTicks = windup > 0 ? windup + 12 : 0 };
            road.Monsters.Add(m); return m;
        }
        var killer = Place(901, hx0 + 900, hz0, 1, true);                       // its blow at the hunter lands this tick
        var first = Place(902, road.PlayerXmm - 1200, road.PlayerZmm, 4, false); // two warnings at the player are running
        var second = Place(903, road.PlayerXmm, road.PlayerZmm + 1200, 4, false);
        var turncoat = Place(904, hx0 + 300, hz0 - 500, 0, false);               // nearer to the hunter, in reach of the player
        bool fixtureOk = road.CanStand(killer.Xmm, killer.Zmm) && road.CanStand(first.Xmm, first.Zmm) && road.CanStand(second.Xmm, second.Zmm) &&
                         road.CanStand(turncoat.Xmm, turncoat.Zmm);
        typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(road, road.MaxPlayerHealth);
        road.SetMoveInput(0, 0); road.Step();
        require(fixtureOk && (hunter.Status == CompanionStatus.Dead || hunter.Health <= 0 || road.Progression.CompanionRecovery.Wounded), "tokens-fixture-hunter-fell-this-tick");
        require(road.Monsters.Count(m => m.BossWindupTicks > 0 && !m.WindupAtCompanion) <= MonsterTactics.MaximumAttackers,
            "tokens-creature-turning-from-the-companion-does-not-add-a-third-warning");

        // Nothing new is saved: a crypt fight and its reloaded twin stay in step, and two runs give the same world.
        var live = CryptDungeonTests.Enter(); live.Progression.UseCombatV2(); live = CryptDungeonTests.Reload(live);
        var floor = live.Progression.Dungeon.Current;
        floor.KeyTaken = true; floor.RefreshGate();
        var gallery = live.Monsters.Where(m => m.Role == MonsterRole.Ranged).ToList();
        var centre = gallery[0];
        foreach (var m in live.Monsters.Where(m => m.Role != MonsterRole.Elite).Take(5).ToList())
            if (!gallery.Contains(m)) { m.Xmm = m.PreviousXmm = centre.Xmm - 1500; m.Zmm = m.PreviousZmm = centre.Zmm + (m.Id % 3 - 1) * 1200; }
        foreach (var name in new[] { "PlayerXmm", "PrevPlayerXmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(live, centre.Xmm - 1000);
        foreach (var name in new[] { "PlayerZmm", "PrevPlayerZmm" }) typeof(ArenaSimulation).GetProperty(name).SetValue(live, centre.Zmm);
        bool placed = live.Monsters.All(m => floor.Layout.CanStand(m.Xmm, m.Zmm)) && floor.Layout.CanStand(live.PlayerXmm, live.PlayerZmm);
        require(placed, "tokens-crypt-fixture-stands-on-the-floor");
        for (int t = 0; t < 25 && !live.GameOver; t++) { live.SetMoveInput(0, 0); live.Step(); }
        var twin = CryptDungeonTests.Reload(live);
        bool inStep = !live.GameOver;
        for (int t = 0; t < 80 && inStep && !live.GameOver && !twin.GameOver; t++)
        {
            live.SetMoveInput(0, 0); twin.SetMoveInput(0, 0); live.Step(); twin.Step();
            inStep &= live.PlayerHealth == twin.PlayerHealth && live.Monsters.Count == twin.Monsters.Count;
            for (int i = 0; inStep && i < live.Monsters.Count; i++)
                inStep &= live.Monsters[i].Xmm == twin.Monsters[i].Xmm && live.Monsters[i].Zmm == twin.Monsters[i].Zmm &&
                          live.Monsters[i].BossWindupTicks == twin.Monsters[i].BossWindupTicks && live.Monsters[i].AttackCooldownTicks == twin.Monsters[i].AttackCooldownTicks;
        }
        require(inStep, "tokens-crypt-fight-and-its-reloaded-twin-stay-in-step");
        var again = World(4711);
        Add(again, 1, MonsterRole.None, 0, 6000, 0); Add(again, 2, MonsterRole.None, 0, -6000, 0);
        Add(again, 3, MonsterRole.None, 0, 0, 6000); Add(again, 4, MonsterRole.None, 0, 0, -6000);
        Stand(again, 300);
        require(again.ComputeWorldHash() == four.ComputeWorldHash(), "tokens-same-fight-gives-the-same-world");
    }
}
