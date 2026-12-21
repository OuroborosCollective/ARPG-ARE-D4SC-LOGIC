using System;
using System.Linq;
using AreArpg.Core;
using AshenCrypt.MemoryForge;

/// <summary>
/// Role tactics under combat v2 (owner decision of 4 December 2026): archers keep their distance, shield bearers
/// step into the player's front, a swarm spreads around the player, an elite waits for the opening after the
/// player's attack, and in the crypt a role creature finds its way around walls to a player who is close.
/// Legacy creatures (role None) and combat v1 keep their exact rules.
/// </summary>
internal static class MonsterTacticsTests
{
    private static ArenaSimulation V2(ulong seed, bool v2 = true)
    {
        var p = new CharacterProgression();
        if (v2) p.UseCombatV2();
        var w = new ArenaSimulation(seed, p);
        w.Monsters.Clear();
        return w;
    }

    private static MonsterState Add(ArenaSimulation w, int id, MonsterRole role, long dx, long dz, int kind = 0)
    {
        long x = w.PlayerXmm + dx, z = w.PlayerZmm + dz;
        var m = new MonsterState
        {
            Id = id, Kind = kind, Family = MonsterFamily.Undead, Role = role,
            Xmm = x, Zmm = z, PreviousXmm = x, PreviousZmm = z, Health = 5000, MaxHealth = 5000
        };
        w.Monsters.Add(m);
        return m;
    }

    private static long Distance(long ax, long az, long bx, long bz)
    { return FixedMath.IntegerSqrt(FixedMath.Square(ax - bx) + FixedMath.Square(az - bz)); }

    private static ArenaSimulation BowEncounter(ulong seed, bool equipped)
    {
        var p = new CharacterProgression();
        p.UseCombatV2();
        p.Social.EnableForge();
        p.Equipment.Enable(p);
        var bow = WeaponMasteryTests.Give(p, WeaponFamily.Bow);
        var w = new ArenaSimulation(seed, p, 1, LootCatalog.Version1);
        if (equipped && !w.TryEquipWeapon(bow.KillOrdinal)) throw new Exception("Bow not equipped");
        return w;
    }

    private static void BowAndMonsterIntent(Action<bool, string> require)
    {
        // Compare decisions and movement, not world hashes: inventory deliberately differs.
        var unarmed = BowEncounter(73, false);
        var armed = BowEncounter(73, true);
        for (int tick = 1; tick <= 8; tick++)
        {
            unarmed.Step();
            armed.Step();
            require(armed.Monsters.Zip(unarmed.Monsters, (a, b) =>
                a.Id == b.Id && a.Health == b.Health && a.Xmm == b.Xmm && a.Zmm == b.Zmm &&
                a.Mind.DecisionState.Action == b.Mind.DecisionState.Action &&
                a.Mind.DecisionState.Action == ForgeAction.Attack).All(same => same),
                "bow-equip-preserves-monster-decisions-tick-" + tick);
        }

        // Every shot is resolved by the actual windup and PRNG. A miss may not generate a victim.
        for (int slot = 0; slot <= 1; slot++)
        {
            int hits = 0, misses = 0;
            for (ulong seed = 1; seed <= 16; seed++)
            {
                var w = BowEncounter(seed, true);
                var target = w.Monsters[0];
                target.Xmm = 1100;
                target.Zmm = 0;
                target.Health = 1;
                var others = w.Monsters.Skip(1).ToArray();
                var health = others.Select(m => m.Health).ToArray();
                var key = slot + "-" + seed;
                require(w.ActivateSkill(slot).Activated, "bow-shot-started-" + key);
                int resolved = 0;
                for (int tick = 0; tick < 20; tick++)
                {
                    w.Step();
                    foreach (var impact in w.Impacts)
                    {
                        resolved++;
                        bool hit = impact.Misses == 0;
                        if (hit) hits++; else misses++;
                        require(impact.Slot == slot && (hit
                            ? impact.Hits == 1 && impact.Kills == 1 && impact.HitMonsterIds.SequenceEqual(new[] { target.Id })
                            : impact.Misses == 1 && impact.Hits == 0 && impact.Kills == 0 && impact.HitMonsterIds.Count == 0) &&
                            target.IsDead == hit, "bow-arrow-one-target-or-clean-miss-" + key);
                    }
                }
                require(resolved == 1 && others.Select(m => m.Health).SequenceEqual(health) &&
                    w.Kills == (target.IsDead ? 1 : 0), "bow-one-impact-no-collateral-" + key);
            }
            require(hits > 0 && misses > 0, "bow-both-outcomes-" + slot + "-hits-" + hits + "-misses-" + misses);
        }

        foreach (bool equipped in new[] { false, true })
        foreach (int kind in new[] { 0, 1 })
        foreach (int percent in new[] { 26, 25, 20, 1 })
        {
            var w = BowEncounter(73, equipped);
            var m = w.Monsters.Single(x => x.Kind == kind);
            m.Health = m.MaxHealth * percent / 100;
            var key = kind + "-hp-" + percent + "-bow-" + equipped;
            long before = Distance(m.Xmm, m.Zmm, w.PlayerXmm, w.PlayerZmm);
            w.Step();
            var decision = m.Mind.DecisionState;
            require(!ActionSet.Contains(decision.LastObservations.LegalActions, ForgeAction.Flee) &&
                decision.Action == ForgeAction.Attack && Distance(m.Xmm, m.Zmm, w.PlayerXmm, w.PlayerZmm) < before,
                "monster-pursues-never-flees-" + key + "-action-" + decision.Action);
        }
    }

    public static void Run(Action<bool, string> require)
    {
        BowAndMonsterIntent(require);
        require(CombatV2Rules.Revision >= 4, "tactics-rule-revision-is-at-least-4");

        // An archer closer than the retreat distance backs off instead of shooting at point-blank range.
        var w = V2(31);
        var archer = Add(w, 1, MonsterRole.Ranged, 2500, 0);
        long before = Distance(archer.Xmm, archer.Zmm, w.PlayerXmm, w.PlayerZmm);
        w.Step();
        require(Distance(archer.Xmm, archer.Zmm, w.PlayerXmm, w.PlayerZmm) > before && archer.BossWindupTicks == 0,
            "tactics-ranged-backs-off-when-the-player-is-close");
        for (int i = 0; i < 40 && archer.BossWindupTicks == 0; i++) w.Step();
        long shotFrom = Distance(archer.Xmm, archer.Zmm, w.PlayerXmm, w.PlayerZmm);
        require(archer.BossWindupTicks > 0 && shotFrom >= MonsterTactics.RangedRetreatMm && shotFrom <= MonsterRoles.AttackRangeMm(MonsterRole.Ranged),
            "tactics-ranged-shoots-from-its-preferred-band");

        // Pinned against the arena wall it cannot back off and shoots anyway.
        var pinned = V2(32);
        pinned.Monsters.Clear();
        var cornered = Add(pinned, 1, MonsterRole.Ranged, 0, 0);
        cornered.Xmm = cornered.PreviousXmm = ArenaSimulation.ArenaLimitMm;
        cornered.Zmm = cornered.PreviousZmm = 0;
        SetPlayer(pinned, cornered.Xmm - 2000, 0);
        pinned.Step();
        require(cornered.BossWindupTicks > 0, "tactics-ranged-cornered-still-shoots");

        // Three swarm creatures that start on one spot spread to different sides of the player before they bite.
        var s = V2(33);
        var a = Add(s, 1, MonsterRole.Swarm, 0, 6000);
        var b = Add(s, 2, MonsterRole.Swarm, 0, 6000);
        var c = Add(s, 3, MonsterRole.Swarm, 0, 6000);
        for (int i = 0; i < 60; i++) s.Step();
        var swarm = new[] { a, b, c };
        bool spread = true;
        for (int i = 0; i < 3; i++)
            for (int j = i + 1; j < 3; j++)
                spread &= Distance(swarm[i].Xmm, swarm[i].Zmm, swarm[j].Xmm, swarm[j].Zmm) >= 1200;
        require(spread, "tactics-swarm-spreads-instead-of-stacking");
        require(swarm.All(m => Distance(m.Xmm, m.Zmm, s.PlayerXmm, s.PlayerZmm) <= MonsterRoles.AttackRangeMm(MonsterRole.Swarm)),
            "tactics-swarm-surrounds-within-reach");
        require(swarm.Any(m => m.AttackCooldownTicks > 0 || m.BossWindupTicks > 0), "tactics-swarm-still-attacks");

        // A shield bearer that starts behind the player walks round into the player's front (facing +z).
        var f = V2(34);
        var shield = Add(f, 1, MonsterRole.Shield, 0, -4000, kind: 1);
        require(f.FacingZbp == 10000 && f.FacingXbp == 0, "tactics-fixture-player-faces-north");
        for (int i = 0; i < 60 && shield.BossWindupTicks == 0; i++) f.Step();
        require(shield.Zmm > f.PlayerZmm && shield.BossWindupTicks > 0, "tactics-shield-takes-the-players-front");

        // An elite in reach holds while the player stands ready and strikes into the recovery of the player's attack.
        var e = V2(35);
        var elite = Add(e, 20, MonsterRole.Elite, 1200, 0, kind: 1);
        int heldTicks = 0;
        for (int i = 0; i < 6; i++)
        {
            bool patienceTick = (e.CurrentTick + 1 + (ulong)elite.Id) % MonsterTactics.ElitePatienceTicks == 0;
            e.Step();
            if (!patienceTick && elite.BossWindupTicks == 0) heldTicks++;
            if (elite.BossWindupTicks > 0) break;
        }
        require(heldTicks >= 5 && elite.BossWindupTicks == 0, "tactics-elite-holds-while-the-player-is-ready");
        e.ActivateSkill(0);
        bool committedInRecovery = false;
        for (int i = 0; i < 30 && elite.BossWindupTicks == 0; i++)
        {
            e.Step();
            // Review of PR #222: the strike must come from the opening, not from the patience tick.
            if (elite.BossWindupTicks > 0) committedInRecovery = e.PlayerOpening && (e.CurrentTick + (ulong)elite.Id) % MonsterTactics.ElitePatienceTicks != 0;
        }
        require(committedInRecovery, "tactics-elite-strikes-into-the-recovery-of-the-players-attack");
        var patient = V2(36);
        var waiting = Add(patient, 20, MonsterRole.Elite, 1200, 0, kind: 1);
        for (int i = 0; i < MonsterTactics.ElitePatienceTicks + 1 && waiting.BossWindupTicks == 0; i++) patient.Step();
        require(waiting.BossWindupTicks > 0, "tactics-elite-patience-is-bounded");

        // Combat v1 and legacy creatures keep the old straight approach.
        var legacy = V2(37, v2: false);
        var oldArcher = Add(legacy, 1, MonsterRole.Ranged, 2500, 0);
        legacy.Step();
        require(oldArcher.Xmm == legacy.PlayerXmm + 2500 && oldArcher.BossWindupTicks > 0, "tactics-combat-v1-archer-unchanged");
        var plain = V2(38);
        var ghoul = Add(plain, 1, MonsterRole.None, 0, 6000);
        long ghoulBefore = ghoul.Zmm;
        plain.Step();
        require(ghoul.Xmm == plain.PlayerXmm && ghoul.Zmm < ghoulBefore, "tactics-legacy-creature-still-walks-straight");

        // Crypt: the floor's path finder steps round walls, and a role creature uses it out of sight.
        var floor = new CryptDungeonLayout(0x5EEDUL, 1);
        floor.Room(0, out long ex, out long ez);
        floor.Room(1, out long hx, out long hz);
        require(floor.PathStep(hx, hz, ex, ez, 8, out long sx, out long sz) &&
                Distance(sx, sz, ex, ez) < Distance(hx, hz, ex, ez) && floor.CanStand(sx, sz),
            "tactics-crypt-path-step-moves-closer-on-the-floor");
        require(!floor.PathStep(ex, ez, ex, ez, 8, out _, out _), "tactics-crypt-path-step-none-in-the-same-cell");
        require(!floor.PathStep(hx, hz, ex, ez, 0, out _, out _), "tactics-crypt-path-step-respects-the-limit");
        int length = FloorSteps(floor, hx, hz, ex, ez);
        require(length >= 2 && floor.PathStep(hx, hz, ex, ez, length, out long bx, out long bz) && !floor.PathStep(hx, hz, ex, ez, length - 1, out _, out _) &&
                floor.IsFloor(Cell(bx), Cell(bz)) && bx % CryptDungeonLayout.CellMm == 0 && bz % CryptDungeonLayout.CellMm == 0 &&
                FloorSteps(floor, bx, bz, ex, ez) == length - 1, "tactics-crypt-path-step-is-a-floor-cell-one-step-closer-within-the-bound");

        // In the real crypt a role creature out of sight but close on the floor walks round the wall toward the
        // player; a legacy creature on the same spot stays where it is.
        require(PursuitInCrypt(MonsterRole.Swarm, out bool found) && found, "tactics-crypt-role-creature-follows-round-walls");
        require(!PursuitInCrypt(MonsterRole.None, out found) && found, "tactics-crypt-legacy-creature-does-not-follow-out-of-sight");
        require(!PursuitInCrypt(MonsterRole.Swarm, out found, v2: false) && found, "tactics-crypt-combat-v1-role-creature-does-not-follow");
        // CodeRabbit on PR #222: a hidden archer inside its reach follows the bounded path too, instead of holding.
        require(PursuitInCrypt(MonsterRole.Ranged, out found, maxDistanceMm: MonsterRoles.AttackRangeMm(MonsterRole.Ranged)) && found,
            "tactics-crypt-hidden-archer-in-reach-follows-round-walls");

        // Review of PR #222, three reproduced stalls of the out-of-sight pursuit, on the fixed first crypt they were found in.
        // An archer retreating round a wall corner must not pace between retreat and pursuit for ever.
        var pace = CryptDungeonTests.EnterFixed(123); pace.Progression.UseCombatV2(); pace.Monsters.Clear();
        var pacer = new MonsterState { Id = 101, Kind = 0, Family = MonsterFamily.Undead, Role = MonsterRole.Ranged,
            Xmm = 10130, Zmm = -16370, PreviousXmm = 10130, PreviousZmm = -16370, Health = 5000, MaxHealth = 5000 };
        pace.Monsters.Add(pacer);
        require(pace.Progression.Dungeon.Current.Layout.CanStand(10130, -16370) && pace.Progression.Dungeon.Current.Layout.CanStand(10630, -13870),
            "tactics-review-archer-fixture-on-the-floor");
        require(StrikesWithin(pace, pacer, 10630, -13870, 150), "tactics-review-archer-does-not-pace-at-a-wall-corner");
        // #532 supersedes the old wounded escape rule. A monster pursues through the crypt and commits a blow.
        var dungeon = CryptDungeonTests.EnterFixed(123);
        dungeon.Progression.UseCombatV2();
        dungeon.Progression.Social.EnableForge();
        dungeon.Monsters.Clear();
        var wounded = new MonsterState { Id = 102, Kind = 0, Family = MonsterFamily.Undead, Role = MonsterRole.Melee,
            Xmm = -4700, Zmm = 2300, PreviousXmm = -4700, PreviousZmm = 2300, Health = 300, MaxHealth = 5000 };
        dungeon.Monsters.Add(wounded);
        // The original wall fixture starts out of sight. Preserve the no-tracking check until contact.
        SetPlayer(dungeon, -11700, 1300);
        require(!dungeon.Progression.Dungeon.Current.Layout.HasSight(wounded.Xmm, wounded.Zmm, dungeon.PlayerXmm, dungeon.PlayerZmm),
            "tactics-wounded-fixture-behind-wall");
        for (int tick = 0; tick < 150; tick++)
        {
            dungeon.Step();
            require(wounded.Xmm == -4700 && wounded.Zmm == 2300 && wounded.BossWindupTicks == 0,
                "tactics-no-tracking-before-contact-" + tick);
        }
        // The same wounded creature now sees the player across the open stretch used by the archer above.
        wounded.Xmm = wounded.PreviousXmm = 10130;
        wounded.Zmm = wounded.PreviousZmm = -16370;
        require(StrikesWithin(dungeon, wounded, 10630, -13870, 150) && wounded.Mind.DecisionState.Action == ForgeAction.Attack,
            "tactics-wounded-monster-pursues-and-attacks-in-dungeon");
        // A creature in the player's own cell but behind a wall corner closes in instead of idling.
        var corner = CryptDungeonTests.EnterFixed(5); corner.Progression.UseCombatV2(); corner.Monsters.Clear();
        var bearer = new MonsterState { Id = 103, Kind = 1, Family = MonsterFamily.Undead, Role = MonsterRole.Shield,
            Xmm = -4870, Zmm = -870, PreviousXmm = -4870, PreviousZmm = -870, Health = 5000, MaxHealth = 5000 };
        corner.Monsters.Add(bearer);
        require(corner.Progression.Dungeon.Current.Layout.CanStand(-4870, -870) && corner.Progression.Dungeon.Current.Layout.CanStand(-5870, -7870),
            "tactics-review-corner-fixture-on-the-floor");
        require(StrikesWithin(corner, bearer, -5870, -7870, 150), "tactics-review-creature-in-the-players-cell-closes-in");
    }

    /// <summary>Place one creature on a floor cell two or three steps from the player without sight; true if it moved.</summary>
    private static bool PursuitInCrypt(MonsterRole role, out bool found, bool v2 = true, long maxDistanceMm = long.MaxValue)
    {
        found = false;
        var w = CryptDungeonTests.Enter();
        if (v2) w.Progression.UseCombatV2();
        var layout = w.Progression.Dungeon.Current.Layout;
        w.Monsters.Clear();
        // Search a player cell and a creature cell two or three floor steps apart with a wall between them.
        for (int px = -6; px <= 6 && !found; px++)
            for (int pz = -6; pz <= 5 && !found; pz++)
                for (int x = -6; x <= 6 && !found; x++)
                    for (int z = -6; z <= 5 && !found; z++)
                    {
                        long pxm = px * (long)CryptDungeonLayout.CellMm, pzm = pz * (long)CryptDungeonLayout.CellMm;
                        long cx = x * (long)CryptDungeonLayout.CellMm, cz = z * (long)CryptDungeonLayout.CellMm;
                        if (Math.Abs(x - px) + Math.Abs(z - pz) < 2 || Distance(cx, cz, pxm, pzm) > maxDistanceMm || !layout.CanStand(pxm, pzm) || !layout.CanStand(cx, cz) ||
                            layout.HasSight(cx, cz, pxm, pzm) || !layout.PathStep(cx, cz, pxm, pzm, MonsterTactics.PursuitCells, out _, out _)) continue;
                        found = true;
                        SetPlayer(w, pxm, pzm);
                        w.Monsters.Add(new MonsterState
                        {
                            Id = 101, Kind = 0, Family = MonsterFamily.Undead, Role = role,
                            Xmm = cx, Zmm = cz, PreviousXmm = cx, PreviousZmm = cz, Health = 400, MaxHealth = 400
                        });
                    }
        if (!found) return false;
        var m = w.Monsters[0];
        long x0 = m.Xmm, z0 = m.Zmm;
        layout.PathStep(x0, z0, w.PlayerXmm, w.PlayerZmm, MonsterTactics.PursuitCells, out long tx, out long tz);
        w.Step();
        bool moved = m.Xmm != x0 || m.Zmm != z0;
        if (moved && Distance(m.Xmm, m.Zmm, tx, tz) >= Distance(x0, z0, tx, tz)) throw new Exception("Pursuit did not move toward its path step");
        return moved;
    }

    private static int Cell(long v) { return (int)((v + 26000) / CryptDungeonLayout.CellMm) - 6; }

    /// <summary>Floor steps between the cells of two positions (breadth-first over IsFloor), or -1.</summary>
    private static int FloorSteps(CryptDungeonLayout map, long ax, long az, long bx, long bz)
    {
        var start = (Cell(ax), Cell(az)); var goal = (Cell(bx), Cell(bz));
        var dist = new System.Collections.Generic.Dictionary<(int, int), int> { [start] = 0 };
        var queue = new System.Collections.Generic.Queue<(int, int)>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == goal) return dist[c];
            foreach (var n in new[] { (c.Item1 + 1, c.Item2), (c.Item1 - 1, c.Item2), (c.Item1, c.Item2 + 1), (c.Item1, c.Item2 - 1) })
                if (!dist.ContainsKey(n) && map.IsFloor(n.Item1, n.Item2)) { dist[n] = dist[c] + 1; queue.Enqueue(n); }
        }
        return -1;
    }

    /// <summary>Hold the player at a point and report whether the creature winds up a blow within the ticks.</summary>
    private static bool StrikesWithin(ArenaSimulation w, MonsterState m, long px, long pz, int ticks)
    {
        for (int i = 0; i < ticks && !w.GameOver; i++)
        {
            SetPlayer(w, px, pz); w.SetMoveInput(0, 0); w.Step();
            if (m.BossWindupTicks > 0) return true;
        }
        return false;
    }

    private static void SetPlayer(ArenaSimulation w, long x, long z)
    {
        typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(w, x);
        typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(w, z);
        typeof(ArenaSimulation).GetProperty("PrevPlayerXmm").SetValue(w, x);
        typeof(ArenaSimulation).GetProperty("PrevPlayerZmm").SetValue(w, z);
    }
}
