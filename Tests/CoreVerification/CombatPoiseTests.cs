using System;
using AreArpg.Core;

/// <summary>
/// Owner decision 2026-12-16 (path A): a fight should play like a real fight. Hits wear down a creature's stance; once it
/// breaks the creature staggers and its announced blow is lost, and a heavy strike on a staggering creature knocks it
/// down. Only combat v2 worlds; the state that matters for the rules lives in the saved attack cooldown.
/// </summary>
internal static class CombatPoiseTests
{
    public static void Run(Action<bool, string> check)
    {
        HeavyStrikeBreaksAGhoulsAnnouncedBlow(check);
        OneLightHitDoesNotBreakAGhoul(check);
        TwoLightHitsInQuickSuccessionBreakAGhoul(check);
        StanceRecoversWhenTheHitsPause(check);
        HeavyStrikeOnAStaggeringCreatureKnocksItDown(check);
        AStaggeringCreatureIgnoresFurtherLightHits(check);
        TheDownedCreatureGetsUpAndFightsOn(check);
        StaggerAndKnockdownSurviveASave(check);
        TheWardensPulseCannotBeBroken(check);
        LegacyWorldsHaveNoStance(check);
        AfterItsPauseTheStanceIsWholeAgain(check);
        KnockdownMatrixOfTheSlowTempo(check);
    }

    private static ArenaSimulation World(ulong seed, out CharacterProgression p)
    {
        p = new CharacterProgression();
        p.UseCombatV2();
        var w = new ArenaSimulation(seed, p);
        foreach (var m in w.Monsters) { m.Xmm = 20000; m.Zmm = 20000; m.AttackCooldownTicks = 100000; }
        return w;
    }

    /// <summary>A plain ghoul (legacy role, kind 0) 1.5 m in front of the hero, resting, with plenty of health.</summary>
    private static MonsterState Ghoul(ArenaSimulation w)
    {
        var m = w.Monsters[0];
        m.Kind = 0; m.Role = MonsterRole.None;
        m.Xmm = w.PlayerXmm + 1500; m.Zmm = w.PlayerZmm; m.MaxHealth = 50000; m.Health = 50000;
        m.AttackCooldownTicks = 100000; m.BossWindupTicks = 0; // it rests until a test announces its blow
        return m;
    }

    /// <summary>The ghoul announces its blow now: seven windup ticks, then impact, then sixteen ticks of recovery (revision 8).</summary>
    private static void Announce(MonsterState m)
    {
        m.BossWindupTicks = CombatV2Rules.EnemyWindupTicks(m.Role, m.Kind);
        m.AttackCooldownTicks = m.BossWindupTicks + 1 + CombatV2Rules.EnemyRecoveryTicks(m.Role, m.Kind);
    }

    private static void Steps(ArenaSimulation w, int n) { for (int i = 0; i < n; i++) w.Step(); }

    private static void HeavyStrikeBreaksAGhoulsAnnouncedBlow(Action<bool, string> check)
    {
        var w = World(301, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-heavy-strike-starts");
        Steps(w, 6);
        Announce(g);
        int health = w.PlayerHealth;
        Steps(w, 1); // the heavy strike lands on its seventh tick, inside the ghoul's windup
        check(g.Health < 50000, "poise-heavy-lands-during-the-windup");
        check(g.BossWindupTicks == 0 && g.Staggered && !g.KnockedDown, "poise-heavy-breaks-the-ghoul-and-drops-its-blow");
        // The pause is set on the hit tick, which already counts one tick of it down.
        check(g.AttackCooldownTicks == CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind),
            "poise-the-staggering-ghoul-stands-one-full-recovery");
        Steps(w, 7);
        check(w.PlayerHealth == health, "poise-the-dropped-blow-never-lands");
    }

    private static void OneLightHitDoesNotBreakAGhoul(Action<bool, string> check)
    {
        var w = World(302, out _);
        var g = Ghoul(w);
        Announce(g);
        int health = w.PlayerHealth;
        check(w.ActivateSkill(0).Activated, "poise-light-strike-starts");
        Steps(w, 4);
        check(g.Health < 50000 && !g.Staggered && g.BossWindupTicks > 0, "poise-one-light-hit-leaves-the-blow-announced");
        Steps(w, 3);
        check(w.PlayerHealth < health, "poise-the-unbroken-ghoul-still-lands-its-blow");
    }

    private static void TwoLightHitsInQuickSuccessionBreakAGhoul(Action<bool, string> check)
    {
        var w = World(303, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(0).Activated, "poise-first-light-strike-starts");
        Steps(w, 8);
        check(g.Health < 50000 && !g.Staggered, "poise-first-light-hit-wears-the-stance");
        Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-second-light-strike-starts");
        Steps(w, 4);
        check(g.Staggered && g.BossWindupTicks == 0, "poise-second-light-hit-breaks-the-stance-and-the-blow");
    }

    private static void StanceRecoversWhenTheHitsPause(Action<bool, string> check)
    {
        var w = World(304, out _);
        var g = Ghoul(w);
        g.AttackCooldownTicks = 100000; // it rests and does not swing while the hero waits
        check(w.ActivateSkill(0).Activated, "poise-pause-first-light-strike-starts");
        Steps(w, 8 + 30);
        g.AttackCooldownTicks = 0;
        Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-pause-second-light-strike-starts");
        Steps(w, 4);
        check(!g.Staggered && g.BossWindupTicks > 0, "poise-a-stance-recovers-after-three-quiet-seconds");
    }

    private static void HeavyStrikeOnAStaggeringCreatureKnocksItDown(Action<bool, string> check)
    {
        var w = World(305, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-down-heavy-starts");
        Steps(w, 6); Announce(g); Steps(w, 1);
        check(g.Staggered, "poise-down-first-heavy-staggers");
        Steps(w, 6); // the heavy's recovery; the ghoul staggers for seventeen ticks
        check(g.Staggered && w.ActivateSkill(0).Activated, "poise-down-follow-up-starts-while-it-staggers");
        Steps(w, 4); // the follow-up lands ten ticks after the break, inside the sixteen-tick pause
        check(g.KnockedDown && !g.Staggered, "poise-heavy-plus-follow-up-reach-twice-the-stance-and-knock-the-ghoul-down");
        int recovery = CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind);
        check(g.AttackCooldownTicks == recovery, "poise-the-downed-ghoul-lies-one-full-recovery");
    }

    /// <summary>A knight's stance is three: a heavy strike breaks it, one more light hit (four) is below twice the stance.</summary>
    private static void AStaggeringCreatureIgnoresFurtherLightHits(Action<bool, string> check)
    {
        var w = World(306, out _);
        var g = Ghoul(w);
        g.Kind = 1;
        check(w.ActivateSkill(1).Activated, "poise-immune-heavy-starts");
        Steps(w, 6); Announce(g); Steps(w, 1);
        check(g.Staggered, "poise-a-heavy-strike-breaks-a-knight");
        int stagger = g.AttackCooldownTicks;
        Steps(w, 6);
        check(w.ActivateSkill(0).Activated, "poise-immune-light-starts");
        Steps(w, 4);
        check(g.Staggered && !g.KnockedDown && g.AttackCooldownTicks < stagger, "poise-light-hits-do-not-prolong-a-stagger");
    }

    private static void TheDownedCreatureGetsUpAndFightsOn(Action<bool, string> check)
    {
        var w = World(307, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-up-heavy-starts");
        Steps(w, 6); Announce(g); Steps(w, 1);
        Steps(w, 6); w.ActivateSkill(0); Steps(w, 4);
        check(g.KnockedDown, "poise-up-ghoul-is-down");
        int health = w.PlayerHealth;
        Steps(w, CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind) + 1);
        check(!g.KnockedDown && !g.Staggered, "poise-the-ghoul-gets-up-when-its-pause-is-over");
        Steps(w, CombatV2Rules.EnemyWindupTicks(g.Role, g.Kind) + 3);
        check(w.PlayerHealth < health, "poise-back-on-its-feet-it-swings-again");
    }

    private static void StaggerAndKnockdownSurviveASave(Action<bool, string> check)
    {
        var w = World(308, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-save-heavy-starts");
        Steps(w, 6); Announce(g); Steps(w, 1);
        int cooldown = g.AttackCooldownTicks;
        check(CombatV2Rules.EnemyWindupTicksLeft(g.Role, g.Kind, cooldown) == 0,
            "poise-a-saved-stagger-reads-back-as-a-pause-not-a-blow");
        Steps(w, 6); w.ActivateSkill(0); Steps(w, 4);
        check(g.KnockedDown && CombatV2Rules.EnemyWindupTicksLeft(g.Role, g.Kind, g.AttackCooldownTicks) == 0 &&
            g.AttackCooldownTicks <= MonsterState.LongestSavedCooldownFor(g.Role, g.Kind),
            "poise-a-saved-knockdown-reads-back-as-a-pause-within-the-saved-limit");
    }

    private static void TheWardensPulseCannotBeBroken(Action<bool, string> check)
    {
        var w = World(309, out _);
        var g = Ghoul(w);
        g.Kind = 3; g.PulseWindup = true; g.BossWindupTicks = 9; g.AttackCooldownTicks = 0;
        check(w.ActivateSkill(1).Activated, "poise-pulse-heavy-starts");
        Steps(w, 7); // the heavy strike lands on its seventh tick
        check(!g.Staggered && g.PulseWindup, "poise-the-wardens-pulse-is-not-a-blow-a-strike-can-break");
    }

    private static void LegacyWorldsHaveNoStance(Action<bool, string> check)
    {
        check(new ArenaSimulation(123).ComputeWorldHash() == 778990259245021324UL, "poise-legacy-golden-hash-unchanged");
        var legacy = new ArenaSimulation(310);
        foreach (var m in legacy.Monsters) { m.Xmm = 20000; m.Zmm = 20000; }
        var g = Ghoul(legacy);
        for (int i = 0; i < 4; i++) { legacy.ActivateSkill(1); legacy.Step(); }
        check(!g.Staggered && !g.KnockedDown, "poise-legacy-creatures-never-stagger");
    }

    /// <summary>
    /// Review of #419 (declined suggestion): the wear that broke a stance must not outlive the pause. A creature getting up
    /// with its old wear would stagger again from the next light hit, and a light flurry could hold it for good.
    /// </summary>
    private static void AfterItsPauseTheStanceIsWholeAgain(Action<bool, string> check)
    {
        var w = World(311, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-whole-heavy-starts");
        Steps(w, 6); Announce(g); Steps(w, 1); // revision 8: the heavy lands on its seventh tick
        check(g.Staggered, "poise-whole-heavy-staggers");
        Steps(w, CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind) + 1);
        check(!g.Staggered && g.AttackCooldownTicks <= CombatV2Rules.EnemyWindupTicks(g.Role, g.Kind) + 1 + CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind),
            "poise-whole-the-ghoul-is-on-its-feet-again");
        g.AttackCooldownTicks = 0; g.BossWindupTicks = 0; Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-whole-light-starts");
        Steps(w, 4); // revision 8: the light strike lands on its fourth tick
        check(!g.Staggered && g.BossWindupTicks > 0, "poise-after-its-pause-one-light-hit-does-not-stagger-it-again");
    }

    /// <summary>
    /// Revision 8 (owner 2026-12-16: slower, heavier, "Kraft und Wucht"; design matrix of 2026-12-15): the weight went
    /// into the windups, and a stagger follow-up knockdown must stay possible for every weapon against every creature
    /// but the crypt boss. Each line names the hits from a fresh stance: P primary, H heavy, '|' the break. Before the
    /// break the hero may catch his breath for the stamina the rest of the line needs; the follow-ups after it start
    /// the moment the previous action ends. Against the boss (stance 8, eighteen-tick pause) only spear, staff, bow and
    /// two-handed sword knock it down; every weapon still lands a follow-up inside its stagger.
    /// </summary>
    private static void KnockdownMatrixOfTheSlowTempo(Action<bool, string> check)
    {
        var weapons = new (string name, WeaponFamily? family, bool twoHanded)[]
        {
            ("starter", null, false), ("dagger", WeaponFamily.Dagger, false), ("sword-1h", WeaponFamily.Sword, false),
            ("axe-1h", WeaponFamily.Axe, false), ("mace-1h", WeaponFamily.Mace, false), ("spear", WeaponFamily.Spear, true),
            ("staff", WeaponFamily.Staff, true), ("bow", WeaponFamily.Bow, true), ("sword-2h", WeaponFamily.Sword, true),
            ("axe-2h", WeaponFamily.Axe, true), ("mace-2h", WeaponFamily.Mace, true),
        };
        var rows = new (string name, MonsterRole role, int kind)[]
        {
            ("ghoul", MonsterRole.None, 0), ("knight", MonsterRole.None, 1), ("grunt", MonsterRole.Melee, 0),
            ("swarm", MonsterRole.Swarm, 0), ("shield-bearer", MonsterRole.Shield, 0), ("ranged", MonsterRole.Ranged, 0),
            ("elite", MonsterRole.Elite, 0),
        };
        foreach (var weapon in weapons)
        {
            // A two-handed weapon wears a stance twice as fast: primary 2, heavy 6 instead of 1 and 3.
            bool two = weapon.twoHanded;
            foreach (var row in rows)
            {
                int stance = CombatV2Rules.Stance(row.role, row.kind);
                string line = stance == 2 ? (two ? "P|P" : "H|P") : stance == 3 ? (two ? "PP|P" : "PPH|P") : (two ? "PH|P" : "HPH|H");
                var run = RunLine(weapon.family, weapon.twoHanded, row.role, row.kind, line);
                check(run.Broke && run.FollowUpStaggered && run.Down, "poise-tempo-knockdown-" + weapon.name + "-against-" + row.name + "-" + line);
            }
            string bossLine = two ? "PPH|H" : "HHPP|HH";
            var boss = RunLine(weapon.family, weapon.twoHanded, MonsterRole.None, 2, bossLine);
            bool possible = weapon.name == "spear" || weapon.name == "staff" || weapon.name == "bow" || weapon.name == "sword-2h";
            if (possible) check(boss.Broke && boss.Down, "poise-tempo-knockdown-" + weapon.name + "-against-the-boss-" + bossLine);
            else check(boss.Broke && boss.Ran && !boss.Down, "poise-tempo-boss-only-staggers-under-" + weapon.name + "-" + bossLine);
            var single = RunLine(weapon.family, weapon.twoHanded, MonsterRole.None, 2, bossLine.Split('|')[0] + "|P");
            check(single.Broke && single.FollowUpStaggered, "poise-tempo-a-follow-up-lands-inside-the-boss-stagger-" + weapon.name);

            // Review 2026-12-16: HHPP|HH wears 14 of the 16 a one-handed knockdown needs, so it stays standing at any
            // tempo. Only time may decide: the two-handed line reaches 16, and where one bar carries it the one-handed
            // hand strikes a line that reaches 16 too (starter and dagger: PPHH|HHPP).
            int bossStance = CombatV2Rules.Stance(MonsterRole.None, 2);
            if (two) check(StanceSum(bossLine, true) >= 2 * bossStance, "poise-tempo-boss-line-reaches-twice-the-stance-" + weapon.name + "-" + bossLine);
            if (weapon.name == "starter" || weapon.name == "dagger")
            {
                const string full = "PPHH|HHPP";
                var standing = RunLine(weapon.family, weapon.twoHanded, MonsterRole.None, 2, full);
                check(StanceSum(full, false) >= 2 * bossStance && standing.Ran && standing.Broke && !standing.Down,
                    "poise-tempo-boss-only-staggers-under-" + weapon.name + "-" + full + "-although-the-line-reaches-twice-the-stance");
            }
            // And for every hand: the fastest line that could wear twice the stance (stamina and focus aside) lands its
            // last hit within the boss's eighteen-tick pause exactly where the matrix says the boss goes down.
            int fastest = FastestKnockdownAfterBreak(weapon.family, weapon.twoHanded, bossStance);
            int pause = CombatV2Rules.EnemyRecoveryTicks(MonsterRole.None, 2);
            check(possible == (fastest <= pause), "poise-tempo-boss-pause-" + (possible ? "holds" : "ends-before") +
                "-the-fastest-knockdown-" + weapon.name + "-" + fastest + "-ticks");
        }
    }

    /// <summary>Stance damage of a line: P wears 1 and H 3, twice that with a two-handed weapon.</summary>
    private static int StanceSum(string line, bool twoHanded)
    {
        int sum = 0;
        foreach (char hit in line) if (hit != '|') sum += (hit == 'P' ? 1 : 3) * (twoHanded ? 2 : 1);
        return sum;
    }

    /// <summary>
    /// Fewest ticks from the impact that breaks a stance to the impact that wears it to twice the stance, over every line
    /// of primaries and heavies struck back to back. The break may overshoot: before the breaking hit the stance may be
    /// worn to anything below the stance that the hits can make. Stamina and focus are left aside; they only add ticks.
    /// </summary>
    private static int FastestKnockdownAfterBreak(WeaponFamily? family, bool twoHanded, int stance)
    {
        var w = World(321, out var p);
        if (family.HasValue && !w.TryEquipWeapon(CombatV2Tests.GiveImportedChainWeapon(p, family.Value, twoHanded).KillOrdinal))
            throw new Exception("Knockdown timing fixture could not equip " + family + "/" + twoHanded);
        var weapon = p.Equipment.Weapon?.Definition;
        var hits = new[] { (wear: CombatV2Rules.StanceDamage(0, weapon), t: CombatV2Rules.Primary(weapon)),
            (wear: CombatV2Rules.StanceDamage(1, weapon), t: CombatV2Rules.Heavy(weapon)) };
        // fastest[n]: ticks from the start of the next action to the impact that wears n more.
        var fastest = new int[2 * stance + 1];
        for (int n = 1; n <= 2 * stance; n++)
        {
            fastest[n] = int.MaxValue;
            foreach (var h in hits)
                fastest[n] = Math.Min(fastest[n], h.t.Startup + 1 + (n > h.wear ? h.t.Recovery + fastest[n - h.wear] : 0));
        }
        var worn = new bool[stance];
        worn[0] = true;
        for (int n = 1; n < stance; n++) foreach (var h in hits) worn[n] |= n >= h.wear && worn[n - h.wear];
        int best = int.MaxValue;
        for (int before = 0; before < stance; before++)
            foreach (var h in hits)
                if (worn[before] && before + h.wear >= stance)
                {
                    int need = 2 * stance - before - h.wear;
                    best = Math.Min(best, need <= 0 ? 0 : h.t.Recovery + fastest[need]);
                }
        return best;
    }

    private struct LineRun { public bool Ran, Broke, FollowUpStaggered, Down; }

    /// <summary>Strike one line at a resting creature 1.5 m away (closer for a short weapon) and report what it did.</summary>
    private static LineRun RunLine(WeaponFamily? family, bool twoHanded, MonsterRole role, int kind, string line)
    {
        var run = new LineRun();
        var w = World(320, out var p);
        if (family.HasValue)
        {
            var receipt = CombatV2Tests.GiveImportedChainWeapon(p, family.Value, twoHanded);
            if (!w.TryEquipWeapon(receipt.KillOrdinal)) throw new Exception("Knockdown fixture could not equip " + family + "/" + twoHanded);
            // Only the bow can miss; a practised archer does not, so the line decides and not the dice.
            var trained = p.Equipment.Weapon.Definition.TrainingFamily;
            for (int i = 0; i < 200 && p.WeaponAccuracyBp < 10000; i++) p.WeaponMastery.Record(trained, 1000000);
            if (p.WeaponAccuracyBp != 10000) throw new Exception("Knockdown fixture cannot make the " + family + " accurate");
        }
        var m = w.Monsters[0];
        m.Kind = kind; m.Role = role; m.Family = role == MonsterRole.None ? MonsterFamily.Legacy : MonsterFamily.Ork;
        m.Xmm = w.PlayerXmm + Math.Min(1500, w.AttackRange(0) - 300); m.Zmm = w.PlayerZmm;
        m.MaxHealth = m.Health = 5000000;
        m.AttackCooldownTicks = 100000; m.BossWindupTicks = 0; // it rests until its stance breaks
        var weapon = p.Equipment.Weapon?.Definition;
        int Cost(char a) => (a == 'P' ? CombatV2Rules.Primary(weapon) : CombatV2Rules.Heavy(weapon)).Stamina;
        string[] halves = line.Split('|');
        string hits = halves[0] + halves[1];
        for (int i = 0; i < hits.Length; i++)
        {
            if (i < halves[0].Length)
            {
                int need = 0;
                for (int k = i; k < hits.Length; k++) need += Cost(hits[k]);
                need = Math.Min(need, w.MaxStamina);
                for (int rest = 0; rest < 60 && w.Stamina < need; rest++) w.Step();
            }
            if (!w.ActivateSkill(hits[i] == 'P' ? 0 : 1).Activated) return run;
            int impact = w.CurrentActionTiming.Startup + 1;
            while (w.ActionTick < impact) w.Step();
            if (i == halves[0].Length - 1) run.Broke = m.Staggered && !m.KnockedDown;
            if (i == halves[0].Length) run.FollowUpStaggered = m.Staggered || m.KnockedDown;
            if (i >= halves[0].Length && m.KnockedDown) run.Down = true;
            while (w.ActionKind != CombatActionKind.None) w.Step();
        }
        run.Ran = true;
        return run;
    }
}
