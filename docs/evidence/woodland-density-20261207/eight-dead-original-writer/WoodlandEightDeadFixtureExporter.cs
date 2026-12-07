using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AreArpg.Core;
using AreArpg.TestFixtures;

// Test-only arranger/exporter compiled beside the unchanged historical PR sources.
// HP and starting positions are explicit arrangements; only real old combat grants death and loot.
// This exports test data, never player production data or native Unity evidence.
internal static class WoodlandEightDeadFixtureExporter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const ulong ExpectedPrLayoutSignature = 0x07E89055DA5B7AFCUL;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void WriteNew(string path, string value)
    {
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] data = new UTF8Encoding(false).GetBytes(value);
            stream.Write(data, 0, data.Length);
        }
    }

    private static int Main(string[] args)
    {
        Require(args.Length == 2, "Expected AUTHOR_SHA OUTPUT_JSON");
        string author = args[0], output = args[1];
        Require(author == WoodlandCollisionFixtureContract.PrAuthor, "Unexpected original writer revision");
        Require(ArenaSimulation.TickMs == 100, "Historical tick contract changed");
        var world = WoodlandTests.Enter(71);
        Require(world.InForest && world.Monsters.Count == 24 && world.Monsters.All(m => !m.IsDead),
            "Original PR entry must contain all 24 living generated monsters");
        Require(WoodlandCollisionFixtureContract.Signature(world.Progression.Woodland.Layout) == ExpectedPrLayoutSignature,
            "The original layout must match the independently frozen PR L1/24 signature");

        var targets = world.Monsters.Where(m => m.Kind == 0).Take(8).ToArray();
        Require(targets.Length == 8, "Historical roster has fewer than eight ghouls");
        var killsBefore = world.Progression.LifetimeKills;
        var transitions = new List<object>();
        int expectedDead = 0;
        foreach (var target in targets)
        {
            // Let the real player cooldown expire before moving the next living target into reach.
            // Otherwise a ghoul can strike during that wait and die with legacy cooldown 17;
            // the legitimate Combat-v2 migration would then change that dead row's cooldown.
            int recoverySteps = 0;
            while (world.Cooldowns[0] > 0 && recoverySteps < 80)
            {
                ulong recoveryTick = world.CurrentTick;
                world.SetMoveInput(0, 0);
                world.Step();
                recoverySteps++;
                Require(world.CurrentTick == recoveryTick + 1, "Recovery Step changed the tick contract");
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    phase = "real-player-recovery-step", nextTargetId = target.Id,
                    tickBefore = recoveryTick, tickAfter = world.CurrentTick,
                    remainingPlayerCooldown = world.Cooldowns[0]
                }));
            }
            Require(world.Cooldowns[0] == 0, "The real player cooldown did not expire");
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                phase = "before-arrangement", targetId = target.Id, kind = target.Kind,
                health = target.Health, x = target.Xmm, z = target.Zmm,
                tick = world.CurrentTick, dead = world.Monsters.Count(m => m.IsDead)
            }));
            // The only direct monster mutations: starting HP and a valid reachable starting position.
            target.Health = 1;
            target.Xmm = world.PlayerXmm + 700;
            target.Zmm = world.PlayerZmm;
            Require(world.Progression.Woodland.Layout.CanStand(target.Xmm, target.Zmm),
                "Arranged target position is outside the actual historical floor");
            world.SetMoveInput(0, 0);
            int steps = 0, accepted = 0;
            ulong tickBefore = world.CurrentTick;
            for (; steps < 80 && !target.IsDead; steps++)
            {
                ulong tick = world.CurrentTick;
                bool deadBefore = target.IsDead;
                var result = world.ActivateSkill(0);
                if (result.Activated) accepted++;
                bool deadAfterAction = target.IsDead;
                world.Step();
                Require(world.CurrentTick == tick + 1, "A real Step must advance exactly one 100-ms tick");
                Require(!world.GameOver, "The explicit combat arrangement killed the player");
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    phase = "real-combat-call", targetId = target.Id, tickBefore = tick,
                    tickAfter = world.CurrentTick, activated = result.Activated,
                    reportedKills = result.Kills, deadBefore, deadAfterAction,
                    deadAfterStep = target.IsDead, healthAfterStep = target.Health,
                    lootGrantedAfterStep = target.LootGranted
                }));
            }
            expectedDead++;
            Require(target.IsDead && target.LootGranted, "The real historical attack did not kill and grant loot");
            Require(accepted > 0, "No actual skill activation was accepted");
            Require(world.Monsters.Count(m => m.IsDead) == expectedDead, "An unrelated monster died");
            Require(world.Progression.LifetimeKills == killsBefore + expectedDead, "Kill counter did not advance exactly once");
            var transition = new
            {
                targetId = target.Id, kind = target.Kind, tickBefore, tickAfter = world.CurrentTick,
                actualStepCalls = steps, acceptedActivations = accepted,
                healthAfter = target.Health, lootGranted = target.LootGranted,
                totalDead = world.Monsters.Count(m => m.IsDead),
                lifetimeKills = world.Progression.LifetimeKills.ToString(Inv),
                groundLootCount = world.GroundLoot.Count,
                groundSupplyCount = world.GroundSupplies.Count
            };
            transitions.Add(transition);
            Console.WriteLine(JsonSerializer.Serialize(new { phase = "verified-real-death", transition }));
        }

        for (int tick = 0; tick < 20; tick++)
        {
            ulong before = world.CurrentTick;
            world.SetMoveInput(0, 0);
            world.Step();
            Require(world.CurrentTick == before + 1, "Neutral Step changed the tick contract");
        }
        Require(world.Monsters.Count == 24 && world.Monsters.Count(m => m.IsDead) == 8 &&
            world.Monsters.Count(m => !m.IsDead) == 16, "Final roster is not exactly 24/8/16");
        Require(world.Monsters.Where(m => m.IsDead).All(m => m.Kind == 0 && m.LootGranted),
            "A dead monster is not a real ghoul kill with its original loot flag");
        Require(!world.GroundLoot.Any(l => l.HasFieldPauldron), "Ghoul fixture unexpectedly produced a pending pauldron");
        Require(world.Monsters.Where(m => m.IsDead).All(m => m.AttackCooldownTicks == 0),
            "Dead rows must not carry a legacy cooldown that the legitimate combat migration changes");

        string save = world.Progression.SaveString();
        string token = WoodlandCollisionFixtureContract.WoodlandToken(save);
        string[] fields = token.Split(';'), rows = fields[13].Split('/');
        Require(fields.Length == 16 && fields[0] == "3", "The unchanged PR writer must produce ordinary header 3");
        Require(rows.Length == 24 && rows.Count(r => r.Split(',')[2] == "0") == 8,
            "Serialized roster lost dead rows or changed the total family discriminator");
        bool ownTryLoad = CharacterProgression.TryLoad(save, out var loaded);
        Require(ownTryLoad, "The unchanged writer rejected its own save");
        bool ownRoundTrip = loaded.SaveString() == save;
        Require(ownRoundTrip, "The original full save roundtrip changed bytes");
        Require(loaded.Woodland.Monsters.Length == 24 && loaded.Woodland.Monsters.Count(m => m.IsDead) == 8,
            "The original reader did not preserve all dead rows");
        var restored = new ArenaSimulation(71, loaded, 1, LootCatalog.Version1);
        ulong worldHash = restored.ComputeWorldHash();
        ulong layoutSignature = WoodlandCollisionFixtureContract.Signature(restored.Progression.Woodland.Layout);
        Require(layoutSignature == ExpectedPrLayoutSignature, "Cold old load changed the historical layout");
        ulong after40NorthHash = WoodlandCollisionFixtureContract.WalkNorth40(restored);
        Require(CharacterProgression.TryLoad(save, out var migrationProbe), "Old migration probe could not reload");
        bool migrationApplied = migrationProbe.UseCombatV2();
        bool migrationPreservesToken = WoodlandCollisionFixtureContract.WoodlandToken(migrationProbe.SaveString()) == token;
        Require(migrationApplied && migrationPreservesToken,
            "The original combat migration must preserve this fixture's complete woodland token");
        var record = new
        {
            id = "pr-eight-dead",
            authorSha = author,
            worldSeed = 71UL,
            save,
            saveSha256 = WoodlandCollisionFixtureContract.Sha256(save),
            token,
            tokenSha256 = WoodlandCollisionFixtureContract.Sha256(token),
            // This writer predates the LayoutRevision property; its exact old L1/24 layout is
            // independently identified above by the pinned revision and historical layout signature.
            layoutRevision = 1,
            monsterCount = world.Monsters.Count,
            deadCount = world.Monsters.Count(m => m.IsDead),
            livingCount = world.Monsters.Count(m => !m.IsDead),
            deadMonsterIds = world.Monsters.Where(m => m.IsDead).Select(m => m.Id).ToArray(),
            deadAttackCooldowns = world.Monsters.Where(m => m.IsDead).Select(m => m.AttackCooldownTicks).ToArray(),
            worldHash,
            after40NorthHash,
            layoutSignature,
            tickMs = ArenaSimulation.TickMs,
            historicalOwnTryLoadAccepted = ownTryLoad,
            historicalOwnSaveRoundTripByteIdentical = ownRoundTrip,
            historicalCombatMigrationApplied = migrationApplied,
            historicalCombatMigrationPreservesWoodlandToken = migrationPreservesToken,
            neutralStepsAfterKills = 20,
            finalTick = world.CurrentTick,
            finalLifetimeKills = world.Progression.LifetimeKills.ToString(Inv),
            groundLootCount = world.GroundLoot.Count,
            groundSupplyCount = world.GroundSupplies.Count,
            groundLoot = world.GroundLoot.Select(l => new
            {
                id = l.Id, x = l.Xmm, z = l.Zmm, weaponBonus = l.WeaponBonus,
                hasFieldPauldron = l.HasFieldPauldron, item = l.Item == null ? null : l.Item.Token()
            }).ToArray(),
            transitions = transitions.ToArray(),
            truthBoundary = "New arranged test fixture executed with unchanged historical Core; not an original player save, native Unity result or current-reader success."
        };
        // WalkNorth40 operates on the separately restored progression, so preserve the actual
        // earlier immediate roundtrip result independently from that later replay.
        string json = JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }) + "\n";
        WriteNew(output, json);
        WriteNew(Path.ChangeExtension(output, ".save.txt"), save);
        WriteNew(Path.ChangeExtension(output, ".token.txt"), token);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            phase = "export-complete", output, saveSha256 = WoodlandCollisionFixtureContract.Sha256(save),
            serializedRows = rows.Length, deadRows = rows.Count(r => r.Split(',')[2] == "0"),
            livingRows = rows.Count(r => r.Split(',')[2] != "0"), worldHash, after40NorthHash, layoutSignature
        }));
        return 0;
    }
}
