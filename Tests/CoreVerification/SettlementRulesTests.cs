using System;
using AreArpg.Core;

/// <summary>
/// #204 package A: the settlement rules the owner fixed (R08, R11, R12) and decided on 2026-12-08 (additive bonus, twelve
/// levels per playthrough and twelve more with every New Game+, housing hard beyond an allowed overcrowding, revival priced by
/// the highest skill with level 0 free). Integer arithmetic only; every value the owner has not set yet is a parameter.
/// </summary>
internal static class SettlementRulesTests
{
    public static void Run(Action<bool, string> check)
    {
        UpgradeTable(check);
        ProductionKeepsItsRemainder(check);
        LevelCapGrowsWithNewGamePlus(check);
        RevivalAndNewcomerPrices(check);
        HousingIsHardBeyondTheAllowance(check);
        InvalidInputIsRefused(check);
    }

    /// <summary>R08 at the acceptance levels 0/1/2/3/5/6/8/9 and high values: +5 % of the base, +335 HP, a slot every third.</summary>
    private static void UpgradeTable(Action<bool, string> check)
    {
        int[] levels = { 0, 1, 2, 3, 5, 6, 8, 9, 12, 24, 60 };
        int[] bp = { 10000, 10500, 11000, 11500, 12500, 13000, 14000, 14500, 16000, 22000, 40000 };
        int[] slots = { 0, 0, 0, 1, 1, 2, 2, 3, 4, 8, 20 };
        for (int i = 0; i < levels.Length; i++)
        {
            int u = levels[i];
            check(SettlementRules.ProductionBp(u) == bp[i], "settlement-production-additive-" + u);
            check(SettlementRules.ConstructionHp(1000, u) == 1000 + 335 * u, "settlement-hp-plus-335-" + u);
            check(SettlementRules.GuardSlots(0, u) == slots[i], "settlement-guard-slot-every-third-" + u);
            check(SettlementRules.GuardSlots(2, u) == 2 + slots[i], "settlement-guard-slots-keep-their-base-" + u);
        }
        check(SettlementRules.ProductionStepBp == 500 && SettlementRules.ConstructionHpPerLevel == 335 &&
            SettlementRules.LevelsPerGuardSlot == 3, "settlement-fixed-r08-constants");
        // The §6.3 table as fixed numbers, not the formula mirrored.
        int[] tableLevels = { 3, 6, 9, 12, 20, 30, 50 }, tableHp = { 1005, 2010, 3015, 4020, 6700, 10050, 16750 };
        for (int i = 0; i < tableLevels.Length; i++)
            check(SettlementRules.ConstructionHp(0, tableLevels[i]) == tableHp[i], "settlement-hp-table-" + tableLevels[i]);
        // Produce pays 5 % through (20+u)/20; the basis points must say the same, or the two drift apart unnoticed.
        check(SettlementRules.ProductionStepBp * SettlementRules.RemainderDenominator == SettlementRules.BaseProductionBp,
            "settlement-remainder-and-basis-points-agree");
    }

    /// <summary>
    /// The integer contract of §6.3: per cycle the remainder grows by base·(20+u), whole units are paid out, the rest modulo 20
    /// is kept. An upgrade between cycles keeps the remainder and acts only from the next cycle on.
    /// </summary>
    private static void ProductionKeepsItsRemainder(Action<bool, string> check)
    {
        int rest = 0; long paid = 0;
        for (int i = 0; i < 20; i++) paid += SettlementRules.Produce(1, 0, ref rest);
        check(paid == 20 && rest == 0, "settlement-produce-level-0-pays-the-base");

        rest = 0; paid = 0;
        for (int i = 0; i < 20; i++) paid += SettlementRules.Produce(1, 1, ref rest);
        check(paid == 21 && rest == 0, "settlement-produce-level-1-pays-five-percent-more");

        rest = 0; paid = 0;
        for (int i = 0; i < 10; i++) paid += SettlementRules.Produce(1, 1, ref rest);
        check(paid == 10 && rest == 10, "settlement-produce-keeps-a-partial-unit");
        paid += SettlementRules.Produce(1, 2, ref rest);
        check(paid == 11 && rest == 12, "settlement-upgrade-keeps-the-remainder");

        // A long run with changing levels and bases: nothing is lost and nothing is paid twice.
        rest = 0; paid = 0; long owed = 0; uint seed = 204;
        for (int i = 0; i < 5000; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            int u = (int)(seed >> 8) % 37, units = (int)(seed >> 20) % 7;
            owed += (long)units * (20 + u);
            paid += SettlementRules.Produce(units, u, ref rest);
            if (rest < 0 || rest >= SettlementRules.RemainderDenominator) { check(false, "settlement-remainder-in-range"); return; }
        }
        check(paid * 20 + rest == owed, "settlement-produce-conserves-every-twentieth");
    }

    /// <summary>Owner 2026-12-08: twelve levels per playthrough, twelve more with every New Game+.</summary>
    private static void LevelCapGrowsWithNewGamePlus(Action<bool, string> check)
    {
        check(SettlementRules.LevelsPerPlaythrough == 12, "settlement-twelve-levels-per-playthrough");
        int[] caps = { 12, 24, 36, 48, 60 };
        for (int k = 0; k < caps.Length; k++)
            check(SettlementRules.MaxUpgradeLevel(k) == caps[k], "settlement-cap-new-game-plus-" + k);
        check(SettlementRules.CanUpgrade(11, 0) && !SettlementRules.CanUpgrade(12, 0) && SettlementRules.CanUpgrade(12, 1) &&
            !SettlementRules.CanUpgrade(24, 1), "settlement-upgrade-stops-at-the-cap");
    }

    /// <summary>R11/R12 with the owner's choice: the highest skill of the death snapshot counts, level 0 costs nothing.</summary>
    private static void RevivalAndNewcomerPrices(Action<bool, string> check)
    {
        int[] skill = { 0, 1, 10, 49, 50, 51, 70, 99 };
        int[] cost = { 0, 10, 100, 490, 500, 510, 700, 990 };
        for (int i = 0; i < skill.Length; i++)
            check(SettlementRules.RevivalRations(new[] { skill[i] }) == cost[i], "settlement-revival-ten-per-level-" + skill[i]);
        check(SettlementRules.RevivalRations(new[] { 10, 10 }) == 100, "settlement-revival-wood-10-and-fight-10-costs-100");
        check(SettlementRules.RevivalRations(new[] { 10, 8, 5 }) == 100, "settlement-revival-highest-skill-counts");
        check(SettlementRules.RevivalRations(new[] { 5, 25, 3 }) == 250, "settlement-revival-highest-anywhere");
        check(SettlementRules.RevivalRations(new int[0]) == 0, "settlement-revival-without-skills-is-free");
        check(SettlementRules.NewcomerRations == 500, "settlement-newcomer-costs-500");
    }

    /// <summary>Housing is hard beyond an allowed overcrowding (owner 2026-12-08); the allowance itself is not decided yet.</summary>
    private static void HousingIsHardBeyondTheAllowance(Action<bool, string> check)
    {
        check(SettlementRules.CanTakeNewcomer(3, 4, 0) && !SettlementRules.CanTakeNewcomer(4, 4, 0), "settlement-housing-hard-without-allowance");
        check(SettlementRules.CanTakeNewcomer(4, 4, 1) && !SettlementRules.CanTakeNewcomer(5, 4, 1), "settlement-housing-allows-the-overcrowding");
        check(!SettlementRules.IsOvercrowded(4, 4) && SettlementRules.IsOvercrowded(5, 4), "settlement-overcrowded-above-the-beds");
        check(SettlementRules.CanTakeNewcomer(0, 0, 1) && !SettlementRules.CanTakeNewcomer(1, 0, 1), "settlement-housing-no-beds");
    }

    private static void InvalidInputIsRefused(Action<bool, string> check)
    {
        int rest = 0, badRest = 20;
        check(Throws(() => SettlementRules.ProductionBp(-1)), "settlement-refuses-negative-level");
        check(Throws(() => SettlementRules.GuardSlots(-1, 0)), "settlement-refuses-negative-base-slots");
        check(Throws(() => SettlementRules.ConstructionHp(-5, 0)), "settlement-refuses-negative-base-hp");
        check(Throws(() => SettlementRules.Produce(-1, 0, ref rest)) && rest == 0, "settlement-refuses-negative-units");
        check(Throws(() => SettlementRules.Produce(1, 0, ref badRest)) && badRest == 20, "settlement-refuses-a-broken-remainder");
        check(Throws(() => SettlementRules.MaxUpgradeLevel(-1)) && Throws(() => SettlementRules.MaxUpgradeLevel(int.MaxValue)),
            "settlement-refuses-impossible-playthroughs");
        check(Throws(() => SettlementRules.RevivalRations(new[] { 3, -1 })) && Throws(() => SettlementRules.RevivalRations(null)),
            "settlement-refuses-broken-skill-snapshots");
        check(Throws(() => SettlementRules.CanTakeNewcomer(-1, 4, 0)) && Throws(() => SettlementRules.CanTakeNewcomer(1, 4, -1)) &&
            Throws(() => SettlementRules.CanTakeNewcomer(1, -4, 0)) && Throws(() => SettlementRules.IsOvercrowded(-1, 4)) &&
            Throws(() => SettlementRules.IsOvercrowded(1, -4)), "settlement-refuses-negative-housing");
        check(Throws(() => SettlementRules.ConstructionHp(0, -1)) && Throws(() => SettlementRules.GuardSlots(0, -1)) &&
            Throws(() => SettlementRules.CanUpgrade(-1, 0)) && Throws(() => SettlementRules.Produce(1, -1, ref rest)) && rest == 0,
            "settlement-refuses-negative-level-everywhere");
        check(Throws(() => SettlementRules.RevivalRations(new[] { int.MaxValue / 10 + 1 })) &&
            Throws(() => SettlementRules.ProductionBp(int.MaxValue / 500)) && Throws(() => SettlementRules.ConstructionHp(int.MaxValue, 1)),
            "settlement-refuses-overflow");
        check(SettlementRules.Produce(int.MaxValue, 100, ref rest) == (long)int.MaxValue * 120 / 20 && rest == 0,
            "settlement-produce-large-base-stays-exact");
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (ArgumentException) { return true; }
        catch (OverflowException) { return true; }
    }

    private static bool Throws(Func<int> action) => Throws(() => { action(); });
    private static bool Throws(Func<long> action) => Throws(() => { action(); });
    private static bool Throws(Func<bool> action) => Throws(() => { action(); });
}
