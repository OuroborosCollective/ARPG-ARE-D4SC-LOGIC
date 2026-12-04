using System;
using System.Linq;
using AreArpg.Core;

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

    public static void Run(Action<bool, string> require)
    {
        require(CombatV2Rules.Revision == 4, "tactics-rule-revision-is-4");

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
            if (elite.BossWindupTicks > 0) committedInRecovery = e.ActionPhase == CombatPhase.Recovery || e.ActionKind == CombatActionKind.None;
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

        // In the real crypt a role creature out of sight but close on the floor walks round the wall toward the
        // player; a legacy creature on the same spot stays where it is.
        require(PursuitInCrypt(MonsterRole.Swarm, out bool found) && found, "tactics-crypt-role-creature-follows-round-walls");
        require(!PursuitInCrypt(MonsterRole.None, out found) && found, "tactics-crypt-legacy-creature-does-not-follow-out-of-sight");
    }

    /// <summary>Place one creature on a floor cell two or three steps from the player without sight; true if it moved.</summary>
    private static bool PursuitInCrypt(MonsterRole role, out bool found)
    {
        found = false;
        var w = CryptDungeonTests.Enter();
        w.Progression.UseCombatV2();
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
                        if (Math.Abs(x - px) + Math.Abs(z - pz) < 2 || !layout.CanStand(pxm, pzm) || !layout.CanStand(cx, cz) ||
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
        w.Step();
        return m.Xmm != x0 || m.Zmm != z0;
    }

    private static void SetPlayer(ArenaSimulation w, long x, long z)
    {
        typeof(ArenaSimulation).GetProperty("PlayerXmm").SetValue(w, x);
        typeof(ArenaSimulation).GetProperty("PlayerZmm").SetValue(w, z);
        typeof(ArenaSimulation).GetProperty("PrevPlayerXmm").SetValue(w, x);
        typeof(ArenaSimulation).GetProperty("PrevPlayerZmm").SetValue(w, z);
    }
}
