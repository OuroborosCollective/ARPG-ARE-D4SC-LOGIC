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
                if (m.BossWindupTicks > 0 && !m.WindupAtCompanion && !w.PulseAnnounced(m)) atOnce++;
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

    public static void Run(Action<bool, string> require)
    {
        require(CombatV2Rules.Revision == 5 && MonsterTactics.MaximumAttackers == 2, "tokens-rule-revision-is-5-and-two-attack-at-once");

        // Four ghouls round a standing player: never more than two announce at once and everyone gets a turn. Their
        // pauses after a blow interlock, so two pairs take turns from where they stand.
        var four = World(4711);
        Add(four, 1, MonsterRole.None, 0, 6000, 0); Add(four, 2, MonsterRole.None, 0, -6000, 0);
        Add(four, 3, MonsterRole.None, 0, 0, 6000); Add(four, 4, MonsterRole.None, 0, 0, -6000);
        var f = Stand(four, 300);
        require(f.MaxAtOnce == 2 && f.TicksAboveTwo == 0, "tokens-four-ghouls-never-more-than-two-at-once");
        require(four.Monsters.All(m => f.Started.TryGetValue(m.Id, out int c) && c >= 4), "tokens-every-ghoul-gets-its-turn");
        require(f.HitTicks >= 25, "tokens-blows-come-in-turns-not-in-one-tick");
        Console.WriteLine("ATTACK_TOKENS four-ghouls hitTicks=" + f.HitTicks + " hpLost=" + f.HealthLost + " lurkTicks=" + f.LurkTicks +
            " started=" + string.Join(",", four.Monsters.Select(m => f.Started[m.Id])));

        // Six ghouls: more are ready than there are places, so those without one wait on the ring and move up; the
        // pressure on the player stays that of two attackers.
        var six = World(4711);
        for (int i = 0; i < 6; i++) Add(six, 1 + i, MonsterRole.None, 0, (i % 3 - 1) * 5000, (i < 3 ? 1 : -1) * 6000);
        var s6 = Stand(six, 300);
        require(s6.MaxAtOnce == 2 && s6.TicksAboveTwo == 0, "tokens-six-ghouls-never-more-than-two-at-once");
        require(six.Monsters.All(m => s6.Started.TryGetValue(m.Id, out int c) && c >= 4), "tokens-every-one-of-six-ghouls-gets-its-turn");
        require(s6.LurkTicks >= 100, "tokens-ghouls-without-a-place-wait-on-the-ring");
        require(s6.HealthLost < 3 * f.HealthLost / 2, "tokens-six-ghouls-press-like-two-attackers");
        Console.WriteLine("ATTACK_TOKENS six-ghouls hitTicks=" + s6.HitTicks + " hpLost=" + s6.HealthLost + " lurkTicks=" + s6.LurkTicks +
            " started=" + string.Join(",", six.Monsters.Select(m => s6.Started[m.Id])));

        // Two creatures are below the limit: both strike together as before.
        var two = World(4711);
        Add(two, 1, MonsterRole.None, 0, 6000, 0); Add(two, 2, MonsterRole.None, 0, -6000, 0);
        var t2 = Stand(two, 300);
        require(t2.MaxAtOnce == 2 && t2.HitTicks == 17 && t2.HealthLost == 1360 && two.Monsters.All(m => t2.Started[m.Id] == 17),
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
        int pulses = 0, tooMany = 0, withPulse = 0; bool pulseBefore = false;
        for (int t = 0; t < 300; t++)
        {
            typeof(ArenaSimulation).GetProperty("PlayerHealth").SetValue(ember, ember.MaxPlayerHealth);
            ember.SetMoveInput(0, 0); ember.Step();
            bool pulse = ember.PulseAnnounced(warden);
            if (pulse && !pulseBefore) pulses++;
            pulseBefore = pulse;
            int swings = ember.Monsters.Count(m => m.BossWindupTicks > 0 && !ember.PulseAnnounced(m));
            if (swings > 2) tooMany++;
            if (pulse && swings > 1) withPulse++;
        }
        require(pulses >= 5, "tokens-ember-pulse-keeps-its-rhythm");
        require(tooMany == 0, "tokens-ember-fight-never-more-than-two-swings");
        // A swing that was already announced when the pulse began may still run; no new second one starts beside it.
        require(withPulse <= pulses * CombatV2Rules.EnemyWindupTicks(MonsterRole.None, 3), "tokens-pulse-takes-one-of-the-two-places");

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
