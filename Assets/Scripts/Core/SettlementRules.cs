using System;

namespace AreArpg.Core
{
    /// <summary>
    /// #204 package A: the settlement rules the owner fixed and decided, as pure integer functions shared by every settlement
    /// (Aschengrenze, the Rotwellen fjord village, the black slate town and any later place). No state lives here; the owners
    /// of buildings, persons and stocks call these rules.
    /// Fixed by the owner (2026-12-01): R08 +5 % production and +335 construction HP per upgrade, one more guard slot every
    /// third upgrade; R11 revival 10 rations per billable skill level; R12 a new person at skill 0 costs 500 rations once.
    /// Decided on 2026-12-08: the 5 % are additive on the base production; twelve upgrade levels per playthrough and twelve
    /// more with every New Game+; housing is hard beyond an allowed overcrowding; the billable skill is the highest skill of
    /// the death snapshot, so level 0 costs nothing.
    /// Not decided yet and therefore parameters: base production, base HP, base guard slots, the overcrowding allowance,
    /// upgrade costs. Determinism: integers only, no floating point, invalid input throws instead of being clamped silently.
    /// </summary>
    public static class SettlementRules
    {
        public const string Contract = "AshenCrypt.Settlement.Rules.v1";

        /// <summary>R08: each completed upgrade adds 5 % of the base production (500 of 10,000 basis points).</summary>
        public const int ProductionStepBp = 500;
        public const int BaseProductionBp = 10000;
        /// <summary>R08: each completed upgrade adds 335 construction HP.</summary>
        public const int ConstructionHpPerLevel = 335;
        /// <summary>R08: every third completed upgrade unlocks one more guard slot.</summary>
        public const int LevelsPerGuardSlot = 3;
        /// <summary>Owner 2026-12-08: twelve upgrade levels per playthrough; every New Game+ unlocks twelve more.</summary>
        public const int LevelsPerPlaythrough = 12;
        /// <summary>The production remainder counts twentieths of a unit (§6.3: 5 % = 1/20).</summary>
        public const int RemainderDenominator = 20;
        /// <summary>R11: rations per level of the billable skill.</summary>
        public const int RevivalRationsPerSkillLevel = 10;
        /// <summary>R12: a new person at skill level 0, paid once.</summary>
        public const int NewcomerRations = 500;

        /// <summary>Production in basis points of the base after <paramref name="level"/> completed upgrades: 10,000 + 500·u.</summary>
        public static int ProductionBp(int level)
        {
            RequireLevel(level);
            return checked(BaseProductionBp + ProductionStepBp * level);
        }

        /// <summary>Construction HP after <paramref name="level"/> completed upgrades: HP₀ + 335·u.</summary>
        public static int ConstructionHp(int baseHp, int level)
        {
            if (baseHp < 0) throw new ArgumentOutOfRangeException(nameof(baseHp));
            RequireLevel(level);
            return checked(baseHp + ConstructionHpPerLevel * level);
        }

        /// <summary>Guard slots after <paramref name="level"/> completed upgrades: G₀ + floor(u/3). A slot protects nothing until a guard fills it.</summary>
        public static int GuardSlots(int baseSlots, int level)
        {
            if (baseSlots < 0) throw new ArgumentOutOfRangeException(nameof(baseSlots));
            RequireLevel(level);
            return checked(baseSlots + level / LevelsPerGuardSlot);
        }

        /// <summary>
        /// One production cycle under the integer contract of §6.3: the remainder grows by base·(20+u); whole units are paid out
        /// and the rest modulo 20 is kept. An upgrade between two cycles keeps the remainder and applies from the next cycle on.
        /// The remainder is left untouched when the input is invalid.
        /// </summary>
        public static long Produce(int baseUnits, int level, ref int remainder)
        {
            if (baseUnits < 0) throw new ArgumentOutOfRangeException(nameof(baseUnits));
            RequireLevel(level);
            if (remainder < 0 || remainder >= RemainderDenominator) throw new ArgumentOutOfRangeException(nameof(remainder));
            long total = checked(remainder + (long)baseUnits * (RemainderDenominator + level));
            remainder = (int)(total % RemainderDenominator);
            return total / RemainderDenominator;
        }

        /// <summary>The highest upgrade level in New Game+ cycle k (0 = the first playthrough): 12·(k+1).</summary>
        public static int MaxUpgradeLevel(int newGamePlusCycle)
        {
            if (newGamePlusCycle < 0) throw new ArgumentOutOfRangeException(nameof(newGamePlusCycle));
            return checked(LevelsPerPlaythrough * (newGamePlusCycle + 1));
        }

        /// <summary>Whether one more upgrade fits under the cap of this playthrough.</summary>
        public static bool CanUpgrade(int level, int newGamePlusCycle)
        {
            RequireLevel(level);
            return level < MaxUpgradeLevel(newGamePlusCycle);
        }

        /// <summary>
        /// R11 revival price for one open death: 10 rations times the highest skill level in the death snapshot (owner
        /// 2026-12-08); level 0 or no skill costs nothing. Who may be revived, where and when is the person owner's contract.
        /// </summary>
        public static int RevivalRations(int[] skillLevels)
        {
            if (skillLevels == null) throw new ArgumentNullException(nameof(skillLevels));
            int highest = 0;
            foreach (int skill in skillLevels)
            {
                if (skill < 0) throw new ArgumentOutOfRangeException(nameof(skillLevels));
                if (skill > highest) highest = skill;
            }
            return checked(RevivalRationsPerSkillLevel * highest);
        }

        /// <summary>More residents than beds: allowed up to the overcrowding allowance, with its drawbacks.</summary>
        public static bool IsOvercrowded(int residents, int beds)
        {
            RequireHousing(residents, beds, 0);
            return residents > beds;
        }

        /// <summary>
        /// Housing is hard beyond the allowed overcrowding (owner 2026-12-08): one more person may move in only while the
        /// residents after the move stay within beds + allowance. The allowance is not decided yet; 0 means strictly hard.
        /// </summary>
        public static bool CanTakeNewcomer(int residents, int beds, int overcrowdingAllowance)
        {
            RequireHousing(residents, beds, overcrowdingAllowance);
            return (long)residents + 1 <= (long)beds + overcrowdingAllowance;
        }

        private static void RequireLevel(int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level));
        }

        private static void RequireHousing(int residents, int beds, int allowance)
        {
            if (residents < 0) throw new ArgumentOutOfRangeException(nameof(residents));
            if (beds < 0) throw new ArgumentOutOfRangeException(nameof(beds));
            if (allowance < 0) throw new ArgumentOutOfRangeException(nameof(allowance));
        }
    }
}
