using System;
using AreArpg.Core;

/// <summary>
/// Revision 8 (slow, heavy tempo) against the Tiefscharrer, the blind Rattler of the den: its blow lands 10 ticks after
/// the windup starts, hits everything within 2.6 m of the point it heard, and pauses 14 ticks afterwards. The new roll
/// covers only 2.34 m, so running out of the radius on the first warning tick no longer works; a player rolls late,
/// through the blow (untouchable ticks 2 to 4 of the roll), and strikes only with what ends before the next blow.
/// </summary>
internal static class RattlerTempoTests
{
    internal static void Run(Action<bool, string> check)
    {
        // Same roll, same distance. The bonus belongs to the impact, not to the start of the swing.
        int Hit(int recovery)
        {
            var game = Arena(null, false);
            var foe = game.Progression.Rattler.Creature;
            // The approach can already have started a slam. Compare two clean post-slam states.
            foe.BossWindupTicks = 0;
            foe.AttackCooldownTicks = recovery;
            int before = foe.Health;
            if (!game.ActivateSkill(0).Activated) throw new InvalidOperationException("The opening strike was refused");
            for (int tick = 0; tick < 12 && game.Impacts.Count == 0; tick++) game.Step();
            check(game.Impacts.Count == 1 && game.Impacts[0].Hits == 1 && foe.Health < before, "rattler-opening-contact-" + recovery);
            return before - foe.Health;
        }
        int normal = Hit(1), exposed = Hit(14);
        check(normal > 0 && exposed >= normal * 2 && exposed <= normal * 3 + 5 && exposed <= RattlerEncounter.MaximumHealth / 4,
            "rattler-recovery-only-counter-" + normal + "-" + exposed);

        var hands = new (string name, WeaponFamily? family, bool twoHanded)[]
        {
            ("starter", null, false), ("sword-1h", WeaponFamily.Sword, false), ("sword-2h", WeaponFamily.Sword, true),
            ("mace-2h", WeaponFamily.Mace, true),
        };
        foreach (var (hand, family, twoHanded) in hands)
        {
            var early = Fight(Arena(family, twoHanded), timed: false);
            var late = Fight(Arena(family, twoHanded), timed: true);
            Console.WriteLine("RATTLER_TEMPO " + hand + " early-roll " + early.report + " | late-roll " + late.report);
            check(late.won, "rattler-tempo-a-late-roll-wins-the-den-fight-with-the-" + hand + "-blade, " + late.report);
            check(late.unrollable == 0, "rattler-tempo-the-late-bot-never-strikes-itself-out-of-a-roll-" + hand + ", " + late.report);
        }
        // The road bear: 8 ticks of windup, a 2.4 m swipe around where the target stood, 20 ticks of rest. The roll
        // (2.34 m over 9 ticks) is still rolling when the swipe lands, so only a late roll avoids it.
        foreach (var (hand, family, twoHanded) in hands)
        {
            var early = BearFight(Road(family, twoHanded), timed: false);
            var late = BearFight(Road(family, twoHanded), timed: true);
            Console.WriteLine("BEAR_TEMPO " + hand + " early-roll " + early.report + " | late-roll " + late.report);
            check(late.won && late.drank && late.rescued, "bear-tempo-a-late-roll-rescues-the-hunter-with-the-" + hand + "-blade-and-a-drink, " + late.report);
            check(late.unrollable == 0, "bear-tempo-the-late-bot-never-strikes-itself-out-of-a-roll-" + hand + ", " + late.report);
        }
    }

    private static ArenaSimulation Road(WeaponFamily? family, bool twoHanded)
    {
        var w = HunterEncounterTests.Road();
        w.Progression.UseCombatV2();
        if (family.HasValue && !w.TryEquipWeapon(CombatV2Tests.GiveImportedChainWeapon(w.Progression, family.Value, twoHanded).KillOrdinal))
            throw new InvalidOperationException("Road weapon fixture refused");
        if (w.Progression.Crafting.PotionCount(PotionType.Heal) == 0 && !w.Progression.Crafting.AddPotion(PotionType.Heal, PotionTier.Small))
            throw new InvalidOperationException("Road flask fixture refused");
        return w;
    }

    /// <summary>
    /// The PlayMode rescue bot (HunterBearRescuePersistsAndProjectsReviewedAnimations). The late variant takes the first
    /// swipe at the hero on purpose, so the flask's low-health condition is still exercised, then rolls late.
    /// </summary>
    private static (bool won, bool drank, bool rescued, int unrollable, string report) BearFight(ArenaSimulation game, bool timed)
    {
        var crafting = game.Progression.Crafting;
        int unrollable = 0;
        // A strike the bot starts must leave the stamina of a roll (its real cost, gear included).
        void Strike(int slot) { if (game.ActivateSkill(slot).Activated && game.Stamina < game.DodgeStaminaCost) unrollable++; }
        bool drank = false;
        int lowest = game.PlayerHealth, swipesAtHero = 0, rolls = 0;
        bool sawSwipe = false;
        for (int tick = 0; tick < 1500 && !game.GameOver && !game.Progression.Road.Bear.IsDead; tick++)
        {
            var h = game.Progression.Road; var bear = h.Bear;
            bool atHero = bear.BossWindupTicks > 0 && h.StrikePlayer;
            if (atHero && !sawSwipe) swipesAtHero++;
            sawSwipe = atHero;
            if (atHero)
            {
                long away = game.PlayerXmm >= h.StrikeX ? 10000 : -10000;
                game.SetMoveInput(away, 0);
                bool roll = !timed || (swipesAtHero > 1 && bear.BossWindupTicks <= 3);
                if (roll && game.StartDodge(away, 0)) rolls++;
            }
            else
            {
                long dx = bear.Xmm - game.PlayerXmm, dz = bear.Zmm - game.PlayerZmm;
                bool far = dx * dx + dz * dz > 2700L * 2700;
                game.SetMoveInput(far ? Math.Sign(dx) * 10000 : 0, far ? Math.Sign(dz) * 10000 : 0);
            }
            bool startedDrink = false;
            if (!drank && game.PlayerHealth * 4 < game.MaxPlayerHealth * 3 && game.ActionKind == CombatActionKind.None &&
                bear.BossWindupTicks == 0 && bear.AttackCooldownTicks > CombatV2Rules.Drink.Startup + 1 && crafting.PotionCount(PotionType.Heal) > 0)
                drank = startedDrink = game.DrinkPotion(PotionType.Heal);
            if (!atHero && !startedDrink)
            {
                if (!timed)
                {
                    if (bear.AttackCooldownTicks > CombatV2Rules.Ruin.Startup) game.ActivateSkill(3);
                    game.ActivateSkill(1); game.ActivateSkill(0);
                }
                else
                {
                    // The next swipe at the hero comes after the one at the hunter (and its rest), or after this rest.
                    int window = bear.BossWindupTicks > 0 ? bear.BossWindupTicks + 20 + 8 : bear.AttackCooldownTicks + 8;
                    var weapon = game.Progression.Equipment.Weapon?.Definition;
                    int haste = game.Progression.GearBonus(WeaponAffix.Haste);
                    if (Affords(game, CombatV2Rules.Ruin, window)) Strike(3);
                    if (Affords(game, CombatV2Rules.Heavy(weapon, haste), window)) Strike(1);
                    if (Affords(game, CombatV2Rules.Primary(weapon, haste), window)) Strike(0);
                }
            }
            game.Step();
            lowest = Math.Min(lowest, game.PlayerHealth);
        }
        game.SetMoveInput(0, 0);
        var road = game.Progression.Road;
        bool won = road.Bear.IsDead && !game.GameOver;
        return (won, drank, road.Rescued, unrollable, "bear " + road.Bear.Health + "/" + road.Bear.MaxHealth + ", hunter " + road.HunterHealth +
            ", hero " + game.PlayerHealth + "/" + game.MaxPlayerHealth + ", lowest " + lowest + ", drank " + drank + ", rescued " + road.Rescued +
            ", rolls " + rolls + ", dodged " + game.DodgedAttacks + ", unrollable strikes " + unrollable + ", tick " + game.CurrentTick);
    }

    private static ArenaSimulation Arena(WeaponFamily? family, bool twoHanded)
    {
        if (!CharacterProgression.TryLoad(RattlerEncounterTests.Den().Progression.SaveString(), out var p))
            throw new InvalidOperationException("Den checkpoint no longer loads");
        p.UseCombatV2();
        var w = new ArenaSimulation(123, p, 1, LootCatalog.Version1);
        if (family.HasValue && !w.TryEquipWeapon(CombatV2Tests.GiveImportedChainWeapon(p, family.Value, twoHanded).KillOrdinal))
            throw new InvalidOperationException("Den weapon fixture refused");
        var beast = w.Progression.Rattler.Creature;
        HunterEncounterTests.Move(w, beast.Xmm - 700, beast.Zmm - 2600);
        return w;
    }

    private const long Move = 10000;

    private static (bool won, int unrollable, string report) Fight(ArenaSimulation game, bool timed)
    {
        var m = game.Progression.Rattler.Creature;
        var r = game.Progression.Rattler;
        int rolls = 0, unrollable = 0;
        // A strike the bot starts must leave the stamina of a roll (its real cost, gear included).
        void Strike(int slot) { if (game.ActivateSkill(slot).Activated && game.Stamina < game.DodgeStaminaCost) unrollable++; }
        for (int i = 0; i < 3000 && !game.GameOver && !m.IsDead; i++)
        {
            long tx = m.Xmm - game.PlayerXmm, tz = m.Zmm - game.PlayerZmm, distance = (long)Math.Sqrt((double)(tx * tx + tz * tz));
            if (m.BossWindupTicks > 0)
            {
                long ax = game.PlayerXmm - r.StrikeX, az = game.PlayerZmm - r.StrikeZ;
                if (ax == 0 && az == 0) { ax = -tx; az = -tz; }
                if (ax == 0 && az == 0) az = -Move;
                game.SetMoveInput(ax, az);
                // The PlayMode bot of revision 7 rolled on the first warning tick; a late roll puts the blow on the
                // untouchable ticks of the roll.
                if ((!timed || m.BossWindupTicks <= 3) && game.StartDodge(ax, az)) rolls++;
            }
            else if (game.Stamina < CombatV2Rules.Dodge.Stamina + 15 || (m.AttackCooldownTicks < 6 && r.MemoryTicks > 0) ||
                     (timed && !Fits(game, m.AttackCooldownTicks)))
            {
                long away = distance < 2600 ? -1 : distance > 3200 ? 1 : 0;
                game.SetMoveInput(away * Math.Sign(tx) * Move, away * Math.Sign(tz) * Move);
            }
            else
            {
                game.SetMoveInput(Math.Abs(tx) > 1100 ? Math.Sign(tx) * Move : 0, Math.Abs(tz) > 1700 ? Math.Sign(tz) * Move : 0);
                if (!timed)
                {
                    if (m.AttackCooldownTicks > CombatV2Rules.Ruin.Startup + 1) game.ActivateSkill(3);
                    game.ActivateSkill(1); game.ActivateSkill(0);
                }
                else
                {
                    // Strike only with what ends, with a tick to start the roll, before the next blow can land.
                    int window = m.AttackCooldownTicks + 10;
                    var weapon = game.Progression.Equipment.Weapon?.Definition;
                    int haste = game.Progression.GearBonus(WeaponAffix.Haste);
                    if (Affords(game, CombatV2Rules.Ruin, window)) Strike(3);
                    if (Affords(game, CombatV2Rules.Heavy(weapon, haste), window)) Strike(1);
                    if (Affords(game, CombatV2Rules.Primary(weapon, haste), window)) Strike(0);
                }
            }
            game.Step();
        }
        game.SetMoveInput(0, 0);
        bool won = m.IsDead && !game.GameOver;
        return (won, unrollable, "rattler " + m.Health + "/" + m.MaxHealth + ", hero " + game.PlayerHealth + "/" + game.MaxPlayerHealth +
            ", rolls " + rolls + ", dodged " + game.DodgedAttacks + ", unrollable strikes " + unrollable + ", tick " + game.CurrentTick);
    }

    private static bool Fits(ArenaSimulation game, int cooldown)
    {
        var weapon = game.Progression.Equipment.Weapon?.Definition;
        return CombatV2Rules.Primary(weapon, game.Progression.GearBonus(WeaponAffix.Haste)).Total + 2 <= cooldown + 10;
    }


    /// <summary>
    /// The action ends, with a tick left to start the roll, before the next blow (<paramref name="window"/> ticks away),
    /// and leaves the roll's real stamina cost (gear included): no stamina comes back while a strike runs.
    /// </summary>
    private static bool Affords(ArenaSimulation game, ActionTiming action, int window)
        => action.Total + 2 <= window && game.Stamina - action.Stamina >= game.DodgeStaminaCost;
}
