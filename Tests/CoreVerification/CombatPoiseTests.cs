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

    /// <summary>The ghoul announces its blow now: five windup ticks, then impact, then eleven ticks of recovery.</summary>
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
        Steps(w, 4);
        Announce(g);
        int health = w.PlayerHealth;
        Steps(w, 1); // the heavy strike lands on its fifth tick, inside the ghoul's windup
        check(g.Health < 50000, "poise-heavy-lands-during-the-windup");
        check(g.BossWindupTicks == 0 && g.Staggered && !g.KnockedDown, "poise-heavy-breaks-the-ghoul-and-drops-its-blow");
        // The pause is set on the hit tick, which already counts one tick of it down.
        check(g.AttackCooldownTicks == CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind),
            "poise-the-staggering-ghoul-stands-one-full-recovery");
        Steps(w, 6);
        check(w.PlayerHealth == health, "poise-the-dropped-blow-never-lands");
    }

    private static void OneLightHitDoesNotBreakAGhoul(Action<bool, string> check)
    {
        var w = World(302, out _);
        var g = Ghoul(w);
        Announce(g);
        int health = w.PlayerHealth;
        check(w.ActivateSkill(0).Activated, "poise-light-strike-starts");
        Steps(w, 3);
        check(g.Health < 50000 && !g.Staggered && g.BossWindupTicks > 0, "poise-one-light-hit-leaves-the-blow-announced");
        Steps(w, 3);
        check(w.PlayerHealth < health, "poise-the-unbroken-ghoul-still-lands-its-blow");
    }

    private static void TwoLightHitsInQuickSuccessionBreakAGhoul(Action<bool, string> check)
    {
        var w = World(303, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(0).Activated, "poise-first-light-strike-starts");
        Steps(w, 6);
        check(g.Health < 50000 && !g.Staggered, "poise-first-light-hit-wears-the-stance");
        Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-second-light-strike-starts");
        Steps(w, 3);
        check(g.Staggered && g.BossWindupTicks == 0, "poise-second-light-hit-breaks-the-stance-and-the-blow");
    }

    private static void StanceRecoversWhenTheHitsPause(Action<bool, string> check)
    {
        var w = World(304, out _);
        var g = Ghoul(w);
        g.AttackCooldownTicks = 100000; // it rests and does not swing while the hero waits
        check(w.ActivateSkill(0).Activated, "poise-pause-first-light-strike-starts");
        Steps(w, 6 + 30);
        g.AttackCooldownTicks = 0;
        Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-pause-second-light-strike-starts");
        Steps(w, 3);
        check(!g.Staggered && g.BossWindupTicks > 0, "poise-a-stance-recovers-after-three-quiet-seconds");
    }

    private static void HeavyStrikeOnAStaggeringCreatureKnocksItDown(Action<bool, string> check)
    {
        var w = World(305, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-down-heavy-starts");
        Steps(w, 4); Announce(g); Steps(w, 1);
        check(g.Staggered, "poise-down-first-heavy-staggers");
        Steps(w, 5); // the heavy's recovery; the ghoul staggers for twelve ticks
        check(g.Staggered && w.ActivateSkill(0).Activated, "poise-down-follow-up-starts-while-it-staggers");
        Steps(w, 3);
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
        Steps(w, 4); Announce(g); Steps(w, 1);
        check(g.Staggered, "poise-a-heavy-strike-breaks-a-knight");
        int stagger = g.AttackCooldownTicks;
        Steps(w, 5);
        check(w.ActivateSkill(0).Activated, "poise-immune-light-starts");
        Steps(w, 3);
        check(g.Staggered && !g.KnockedDown && g.AttackCooldownTicks < stagger, "poise-light-hits-do-not-prolong-a-stagger");
    }

    private static void TheDownedCreatureGetsUpAndFightsOn(Action<bool, string> check)
    {
        var w = World(307, out _);
        var g = Ghoul(w);
        check(w.ActivateSkill(1).Activated, "poise-up-heavy-starts");
        Steps(w, 4); Announce(g); Steps(w, 1);
        Steps(w, 5); w.ActivateSkill(0); Steps(w, 3);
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
        Steps(w, 4); Announce(g); Steps(w, 1);
        int cooldown = g.AttackCooldownTicks;
        check(CombatV2Rules.EnemyWindupTicksLeft(g.Role, g.Kind, cooldown) == 0,
            "poise-a-saved-stagger-reads-back-as-a-pause-not-a-blow");
        Steps(w, 5); w.ActivateSkill(0); Steps(w, 3);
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
        Steps(w, 5);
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
        Steps(w, 4); Announce(g); Steps(w, 1);
        check(g.Staggered, "poise-whole-heavy-staggers");
        Steps(w, CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind) + 1);
        check(!g.Staggered && g.AttackCooldownTicks <= CombatV2Rules.EnemyWindupTicks(g.Role, g.Kind) + 1 + CombatV2Rules.EnemyRecoveryTicks(g.Role, g.Kind),
            "poise-whole-the-ghoul-is-on-its-feet-again");
        g.AttackCooldownTicks = 0; g.BossWindupTicks = 0; Announce(g);
        check(w.ActivateSkill(0).Activated, "poise-whole-light-starts");
        Steps(w, 3);
        check(!g.Staggered && g.BossWindupTicks > 0, "poise-after-its-pause-one-light-hit-does-not-stagger-it-again");
    }
}
