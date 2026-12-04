using System;
using System.Linq;
using AreArpg.Core;

internal static class NightWorldAcceptanceTests
{
    internal static void Run(Action<bool, string> check)
    {
        // This checkpoint fixture supplies the preceding story. Everything after its creation uses
        // normal movement, intentional combat actions, the product save decoder and its constructor.
        var checkpoint = AschenzollTests.Station().Progression;
        checkpoint.UseCombatV2();
        var world = new ArenaSimulation(71, checkpoint, 1, LootCatalog.Version1);
        var guard = world.Monsters.Find(actor => actor.Id == 14014);
        check(guard != null && !guard.IsDead, "night-fjord-north-gate-has-live-guard");
        if (guard == null) return;
        long homeX = guard.Xmm, homeZ = guard.Zmm;
        check(homeX == -42000 && homeZ == 35000, "night-gate-guard-starts-outside-the-village");
        CheckThreatProgression(world, check);
        VerifyFarmRetreats(check);

        Walk(world, 0, -4000);
        Walk(world, -13000, -4000);
        Walk(world, -42000, -4000);
        CheckRefuge(world, guard, 50, check, "outward");
        Walk(world, -42000, 27500);
        for (int tick = 0; tick < 100 && guard.Zmm > 31000; tick++) world.Step();
        check(!world.GameOver && guard.Zmm < homeZ && guard.Zmm <= 31000, "night-sentry-left-post-in-actual-pursuit");
        Walk(world, -42000, 24700);
        int observedLead = 0;
        for (int tick = 0; tick < 100 && observedLead == 0; tick++)
        {
            world.Step();
            observedLead = guard.BossWindupTicks;
        }
        check(observedLead >= 3, "night-sentry-warns-an-in-range-player-before-retreat");
        int health = world.PlayerHealth, incoming = world.IncomingAttacks;
        CheckDodgeAndVictory(WoodlandTests.Reload(world), check);
        var replay = WoodlandTests.Reload(world);
        var replayGuard = replay.Monsters.Single(actor => actor.Id == guard.Id);
        check(replayGuard.BossWindupTicks == observedLead && replayGuard.Zmm == guard.Zmm &&
              replay.PlayerXmm == world.PlayerXmm && replay.PlayerZmm == world.PlayerZmm,
              "night-checkpoint-restores-the-committed-gate-attack-and-player-position");

        Walk(world, -42000, 22700);
        Walk(replay, -42000, 22700);
        check(world.PlayerHealth == health && world.IncomingAttacks == incoming && guard.BossWindupTicks == 0 &&
              replayGuard.BossWindupTicks == 0 && replay.PlayerHealth == health,
              "night-breaking-the-pursuit-cancels-the-live-swing-on-both-replays");
        Walk(world, -42000, 12000);
        CheckRefuge(world, guard, 90, check, "return");
        check(guard.Xmm == homeX && guard.Zmm == homeZ && !guard.IsDead,
              "night-retreat-restores-a-living-guard-to-the-original-road-post");
        Walk(world, -42000, -4000);
        Walk(world, 0, -4000);
        Walk(world, 0, -15000);
        check(world.InAschenzoll && world.PlayerHealth == health && !world.GameOver,
              "night-customs-station-reached-again-by-walking");
    }

    private static void VerifyFarmRetreats(Action<bool, string> check)
    {
        foreach (ulong seed in new ulong[] { 71, 123, 991 })
        {
            // Enter through the actual discovered seal in each generated layout.
            var floor = CryptDungeonTests.Enter(false, seed);
            floor.Progression.UseCombatV2();
            var game = new ArenaSimulation(seed, floor.Progression, 1, LootCatalog.Version1);
            for (int visit = 1; visit <= 2; visit++)
            {
                string sample = seed + "-" + visit;
                var previousSeed = game.Progression.Dungeon.Seed;
                int hp = game.PlayerHealth;
                var xp = game.Progression.TotalExperience;
                var receipts = game.Progression.Items.Select(item => item.InstanceId).ToArray();
                Walk(game, 0, -24000);
                for (int tick = 0; tick < 40; tick++) game.Step();
                check(game.PlayerHealth == hp && game.IncomingAttacks == 0 && game.InDungeon, "night-procedural-staircase-safe-before-retreat-" + sample);
                check(game.Monsters.Any(actor => !actor.IsDead), "night-cave-can-be-left-with-hostiles-still-alive-" + sample);
                game = game.TryTraversePassage();
                check(game != null && !game.InDungeon && game.Progression.EntryAct == 5, "night-left-the-uncleared-cave-at-the-real-staircase-" + sample);
                if (game == null) return;
                Walk(game, 0, 24000);
                game = game.TryTraversePassage();
                check(game != null && game.InDungeon && game.Progression.Dungeon.Run == visit + 1 &&
                      game.Progression.Dungeon.Seed != previousSeed && game.Monsters.All(actor => !actor.IsDead),
                      "night-returning-from-the-storehouse-produces-a-fresh-farm-run-" + sample);
                if (game == null) return;
                check(game.Progression.TotalExperience == xp && game.Progression.Items.Select(item => item.InstanceId).SequenceEqual(receipts),
                      "night-retreat-and-reentry-cannot-mint-experience-or-duplicate-receipts-" + sample);
            }
        }
    }

    private static void CheckThreatProgression(ArenaSimulation world, Action<bool, string> check)
    {
        string start = world.Progression.SaveString();
        int[] intendedDamage = { 130, 105, 155, 120, 195 };
        int[] warnings = { 4, 6, 4, 6, 8 };
        var posts = world.Monsters.Where(actor => actor.Id >= 14014 && actor.Id <= 14018).OrderBy(actor => actor.Id).ToArray();
        check(posts.Length == 5, "night-road-bailey-and-hall-all-have-physical-combat-actors");
        for (int i = 0; i < posts.Length; i++)
        {
            var post = posts[i];
            if (!CharacterProgression.TryLoad(start, out var profile)) throw new Exception("Invalid customs baseline");
            var run = new ArenaSimulation(71, profile, 1, LootCatalog.Version1);
            var stats = new CombatStats(profile, 0);
            check(profile.WornProtectionBp == 0 && profile.Equipment.Shield == null && stats.WeaponPoints == 95 && stats.MaximumHealth == 1200,
                  "night-unarmoured-baseline-without-weapon-upgrade-" + post.Id);
            var rng = new DeterministicRng((ulong)post.Id);
            bool critical;
            long strike;
            do
            {
                strike = CombatRules.DamageWithArmor(stats, SkillCatalog.Get(0).PowerBp,
                    MonsterRoles.ArmorBp(post.Role), rng, out critical);
            }
            while (critical);
            long requiredHits = (post.MaxHealth + strike - 1) / strike;

            // Reach each encounter from its own fresh canonical station save; no actor coordinates,
            // health, windup, attack counters, immunity flags or direct-damage methods are injected.
            Walk(run, 0, -4000);
            Walk(run, -42000, -4000);
            Walk(run, -42000, post.Zmm);
            Walk(run, post.Xmm, post.Zmm);
            var actor = run.Monsters.Single(enemy => enemy.Id == post.Id);
            int measured = 0, longestWarning = actor.BossWindupTicks;
            for (int tick = 0; tick < 160 && (measured == 0 || longestWarning < warnings[i]) && !run.GameOver; tick++)
            {
                bool singlePending = actor.BossWindupTicks == 1 && run.Monsters.All(other =>
                    other.Id == actor.Id || other.IsDead || other.BossWindupTicks != 1);
                int before = run.PlayerHealth, hits = run.IncomingAttacks;
                run.Step();
                longestWarning = Math.Max(longestWarning, actor.BossWindupTicks);
                if (singlePending && actor.BossWindupTicks == 0 && run.IncomingAttacks == hits + 1 && before > run.PlayerHealth)
                    measured = before - run.PlayerHealth;
            }
            check(measured == intendedDamage[i] && longestWarning == warnings[i],
                  "night-measured-isolated-unblocked-body-hit-and-cue-" + actor.Id);
            check(requiredHits >= 3 && requiredHits <= 8 && measured > 0 && 4 * measured < stats.MaximumHealth,
                  "night-baseline-has-several-readable-survivable-exchanges-" + actor.Id);
            int hitsToDefeat = (stats.MaximumHealth + measured - 1) / measured;
            Console.WriteLine("NIGHT_BALANCE id={0} role={1} hp={2} noncritical={3} hits={4} warningTicks={5} measuredIncoming={6} starterHp={7} hitsToDefeatPlayer={8}",
                actor.Id, actor.Role, actor.MaxHealth, strike, requiredHits, longestWarning, measured, stats.MaximumHealth, hitsToDefeat);
        }
    }

    private static void CheckDodgeAndVictory(ArenaSimulation game, Action<bool, string> check)
    {
        var guard = game.Monsters.Single(actor => actor.Id == 14014);
        int hp = game.PlayerHealth;
        while (guard.BossWindupTicks > 3) game.Step();
        check(game.StartDodge(0, 10000), "night-real-roll-starts-on-the-visible-swing");
        for (int tick = 0; tick < CombatV2Rules.Dodge.Total; tick++) game.Step();
        check(game.DodgedAttacks == 1 && game.PlayerHealth == hp, "night-dodged-gate-attack-has-no-damage");
        int blows = 0;
        var kills = game.Progression.LifetimeKills;
        for (int tick = 0; tick < 260 && !guard.IsDead && !game.GameOver; tick++)
        {
            long dx = guard.Xmm - game.PlayerXmm, dz = guard.Zmm - game.PlayerZmm;
            long range = game.AttackRange(0);
            bool inReach = dx * dx + dz * dz <= range * range;
            game.SetMoveInput(inReach ? 0 : Math.Sign(dx) * 10000, inReach ? 0 : Math.Sign(dz) * 10000);
            if (inReach) game.ActivateSkill(0);
            int previous = guard.Health;
            game.Step();
            if (guard.Health < previous) blows++;
        }
        check(!game.GameOver && guard.IsDead && blows >= 3 && game.Progression.LifetimeKills == kills + 1,
            "night-baseline-can-win-the-live-gate-fight-with-a-roll-and-primary-strikes");
        Console.WriteLine("NIGHT_FIGHT id={0} landedPlayerStrikes={1} realDodges={2} startingHP={3} survivingHP={4}", guard.Id, blows, game.DodgedAttacks, hp, game.PlayerHealth);
    }

    private static void CheckRefuge(ArenaSimulation world, MonsterState guard, int ticks,
                                    Action<bool, string> check, string direction)
    {
        int health = world.PlayerHealth, incoming = world.IncomingAttacks;
        bool breached = false;
        for (int tick = 0; tick < ticks; tick++)
        {
            world.Step();
            breached |= world.Monsters.Any(actor => !actor.IsDead && actor.Xmm >= -63000 && actor.Xmm <= -24000 &&
                                                  actor.Zmm >= -20000 && actor.Zmm <= 15000);
        }
        check(!breached && world.PlayerHealth == health && world.IncomingAttacks == incoming && guard.BossWindupTicks == 0,
            "night-rotwellen-refuge-stays-free-of-live-enemies-and-damage-" + direction);
    }

    private static void Walk(ArenaSimulation world, long x, long z)
    {
        for (int tick = 0; tick < 320; tick++)
        {
            long dx = x - world.PlayerXmm, dz = z - world.PlayerZmm;
            if (Math.Abs(dx) <= 460 && Math.Abs(dz) <= 460)
            {
                world.SetMoveInput(0, 0);
                return;
            }
            if (world.GameOver) break;
            world.SetMoveInput(Math.Abs(dx) <= 460 ? 0 : Math.Sign(dx) * 10000,
                               Math.Abs(dz) <= 460 ? 0 : Math.Sign(dz) * 10000);
            world.Step();
        }
        throw new Exception("Fjord walk stopped at " + world.PlayerXmm + "," + world.PlayerZmm + " towards " + x + "," + z);
    }
}
