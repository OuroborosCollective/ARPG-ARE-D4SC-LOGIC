using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using AreArpg.Core;
using AreArpg.TestFixtures;

/// <summary>
/// Historical parser union: 1/2 = layout 1 / 16; 3/4 with exactly 16 rows = layout 2 / 16,
/// with exactly 24 rows = layout 1 / 24. New layout 2 / 24 runs use 5/6. Shape selects a
/// family, then every domain rule must pass; there is no retry against another family.
///
/// This deliberately supersedes two pre-collision PR assertions: relabelling 1 as 3, or
/// shortening a PR 3 to 16 rows, is not intrinsically invalid when the complete resulting
/// bytes are a valid historical main save. No checksum authenticates the original writer.
/// </summary>
internal static class WoodlandTokenCollisionTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly string[] RequiredIds =
        { "legacy-forest", "legacy-pending", "main-forest", "main-pending", "pr-forest", "pr-pending" };

    public static void Run(Action<bool, string> check)
    {
        Manifest(check);
        foreach (var original in WoodlandCollisionOriginals.All)
        {
            OriginalRoundTrip(check, original);
            RejectMalformedTokens(check, original);
        }
        HistoricalUnionHasNoWriterAuthentication(check);
        RidgePositionsFollowTheSelectedFamily(check);
        foreach (string id in new[] { "legacy-forest", "main-forest" }) LegacyReceiptBoundaries(check, Original(id));
        foreach (string id in new[] { "legacy-pending", "main-pending", "pr-pending" })
        {
            PendingSupplyBoundaries(check, Original(id));
            PendingEquipmentBoundaries(check, Original(id));
        }
        foreach (string id in new[] { "legacy-forest", "main-forest", "pr-forest" }) Lifecycle(check, Original(id));
        foreach (string id in new[] { "legacy-pending", "main-pending", "pr-pending" }) AcquiredPauldronSurvivesNewRun(check, Original(id));
        AppendedHistoricalPauldronSurvivesLayoutChange(check);
        NewCombinedRunsUseUnambiguousVersions(check);
    }

    private static WoodlandCollisionOriginal Original(string id) => WoodlandCollisionOriginals.All.Single(f => f.Id == id);
    private static string Token(string save) => WoodlandCollisionFixtureContract.WoodlandToken(save);
    private static string Field(string token, int index, string value) => WoodlandCollisionFixtureContract.Field(token, index, value);
    private static string Head(string token) => token.Split(';')[0];

    private static CharacterProgression Read(string save)
    {
        if (!CharacterProgression.TryLoad(save, out var p) || p.SaveString() != save)
            throw new Exception("Woodland collision checkpoint failed canonical full-progression restore.");
        return p;
    }

    private static ArenaSimulation Start(WoodlandCollisionOriginal original) =>
        new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, Read(original.Save), 1, LootCatalog.Version1);

    private static ArenaSimulation Reload(ArenaSimulation world, LootCatalog catalog = null) =>
        new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, Read(world.Progression.SaveString()), 1, catalog ?? LootCatalog.Version1);

    private static bool Accepts(string token, CharacterProgression context) =>
        WoodlandState.TryRead(token, context.EntryAct, context.LootOrdinal, context.Items,
            Array.Empty<LootState>(), out _);

    private static void Reject(Action<bool, string> check, WoodlandCollisionOriginal original, CharacterProgression p, string token, string reason)
    {
        check(!Accepts(token, p), "woodland-collision-inner-rejects-" + original.Id + "-" + reason);
        string forged = WoodlandCollisionFixtureContract.ReplaceWoodlandToken(original.Save, token);
        check(!CharacterProgression.TryLoad(forged, out _), "woodland-collision-full-save-rejects-" + original.Id + "-" + reason);
    }

    private static void Manifest(Action<bool, string> check)
    {
        var originals = WoodlandCollisionOriginals.All;
        check(originals.Select(f => f.Id).Distinct().Count() == originals.Length &&
            RequiredIds.All(id => originals.Any(f => f.Id == id)), "woodland-collision-six-original-writer-fixtures-present");
        foreach (var f in originals)
        {
            bool legacy = f.Id.StartsWith("legacy-", StringComparison.Ordinal);
            bool main = f.Id.StartsWith("main-", StringComparison.Ordinal);
            bool pending = f.Id.EndsWith("-pending", StringComparison.Ordinal);
            string expectedHead = legacy ? (pending ? "2" : "1") : (pending ? "4" : "3");
            bool author = main ? f.AuthorSha == WoodlandCollisionFixtureContract.MainAuthor :
                legacy ? f.AuthorSha == WoodlandCollisionFixtureContract.LegacyAuthor : f.AuthorSha == WoodlandCollisionFixtureContract.PrAuthor;
            check(author && f.SaveSha256 == WoodlandCollisionFixtureContract.Sha256(f.Save),
                "woodland-collision-original-source-and-bytes-" + f.Id);
            check(Token(f.Save) == f.Token && Head(f.Token) == expectedHead &&
                f.MonsterCount == (main || legacy ? 16 : 24) && f.LayoutRevision == (main ? 2 : 1),
                "woodland-collision-original-family-" + f.Id);
            check(WoodlandCollisionFixtureContract.ReplaceWoodlandToken(f.Save, f.Token) == f.Save,
                "woodland-collision-negative-fixture-checksum-helper-preserves-original-" + f.Id);
        }
    }

    private static void OriginalRoundTrip(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        check(CharacterProgression.TryLoad(original.Save, out var p), "woodland-collision-loads-original-" + original.Id);
        if (p == null) return;
        check(p.SaveString() == original.Save && p.Woodland.Token() == original.Token,
            "woodland-collision-original-byte-roundtrip-" + original.Id);
        check(p.Woodland.LayoutRevision == original.LayoutRevision && p.Woodland.Layout.MonsterCount == original.MonsterCount &&
            p.Woodland.Monsters.Length == original.MonsterCount &&
            p.Woodland.Monsters.Select(m => m.Id).SequenceEqual(Enumerable.Range(200, original.MonsterCount)),
            "woodland-collision-original-both-axes-" + original.Id);
        check(WoodlandCollisionFixtureContract.Signature(p.Woodland.Layout) == original.LayoutSignature,
            "woodland-collision-original-layout-walkability-sight-heights-spawns-chests-" + original.Id);
        var world = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, p, 1, LootCatalog.Version1);
        check(world.InForest && world.ComputeWorldHash() == original.WorldHash,
            "woodland-collision-original-world-hash-" + original.Id);
        check(WoodlandCollisionFixtureContract.WalkNorth40(world) == original.After40NorthHash,
            "woodland-collision-original-forty-north-ticks-" + original.Id);
        var replay = Start(original); var loaded = Reload(replay);
        for (int tick = 0; tick < 40; tick++)
        {
            long input = tick % 20 < 10 ? 10000 : -10000;
            ulong previousTick = replay.CurrentTick;
            replay.SetMoveInput(input, 0); loaded.SetMoveInput(input, 0); replay.Step(); loaded.Step();
            check(ArenaSimulation.TickMs == 100 && replay.CurrentTick == previousTick + 1 &&
                replay.CurrentTick == loaded.CurrentTick && replay.ComputeWorldHash() == loaded.ComputeWorldHash() &&
                replay.Progression.SaveString() == loaded.Progression.SaveString(),
                "woodland-collision-original-deterministic-reload-" + original.Id + "-" + tick);
        }
    }

    private static void HistoricalUnionHasNoWriterAuthentication(Action<bool, string> check)
    {
        // Adversarial inputs, not migration output or historical writer evidence. These mutations land on the
        // genuine main family; rejecting them solely because of how the test obtained the bytes is impossible.
        var old = Original("legacy-forest");
        string relabelled = WoodlandCollisionFixtureContract.ReplaceWoodlandToken(old.Save, Field(old.Token, 0, "3"));
        check(CharacterProgression.TryLoad(relabelled, out var fromOld) && fromOld.SaveString() == relabelled &&
            fromOld.Woodland.LayoutRevision == 2 && fromOld.Woodland.Monsters.Length == 16,
            "woodland-collision-union-accepts-valid-main-family-even-when-built-by-relabeling");
        var expanded = Original("pr-forest");
        string shortened = Field(expanded.Token, 13, string.Join("/", expanded.Token.Split(';')[13].Split('/').Take(16)));
        string asMain = WoodlandCollisionFixtureContract.ReplaceWoodlandToken(expanded.Save, shortened);
        check(asMain == Original("main-forest").Save,
            "woodland-collision-observed-ambiguous-input-is-byte-identical-to-the-original-main-save");
        check(CharacterProgression.TryLoad(asMain, out var recognized) && recognized.SaveString() == asMain &&
            recognized.Woodland.LayoutRevision == 2 && recognized.Woodland.Monsters.Length == 16,
            "woodland-collision-union-preserves-genuine-main-bytes-without-a-writer-guess");
    }

    private static void RejectMalformedTokens(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        var p = Read(original.Save); string token = original.Token; string[] fields = token.Split(';');
        var rows = fields[13].Split('/');
        foreach (int count in new[] { 15, 17, 23, 25 })
        {
            string changed = string.Join("/", Enumerable.Range(0, count).Select(i => rows[i % rows.Length]));
            Reject(check, original, p, Field(token, 13, changed), "row-count-" + count);
        }
        foreach (string head in new[] { "0", "7", "9", "-3", "03", "" })
            Reject(check, original, p, Field(token, 0, head), "unknown-head-" + head);
        if (original.MonsterCount == 16)
            foreach (string head in new[] { "5", "6" }) Reject(check, original, p, Field(token, 0, head), "new-head-cannot-carry-sixteen-" + head);
        if (original.MonsterCount == 24)
            Reject(check, original, p, Field(token, 0, fields.Length == 17 ? "2" : "1"), "old-head-cannot-carry-twenty-four");
        string wrongShapeHead = fields.Length == 17 ? (original.MonsterCount == 24 ? "3" : "1") :
            (original.MonsterCount == 24 ? "4" : "2");
        Reject(check, original, p, Field(token, 0, wrongShapeHead), "pending-field-count");
        foreach (string run in new[] { "0", "-1", "01" }) Reject(check, original, p, Field(token, 2, run), "noncanonical-run-" + run);
        int alive = Array.FindIndex(rows, row => row.Split(',')[2] != "0");
        check(alive >= 0, "woodland-collision-original-has-live-negative-control-" + original.Id);
        // One tick above the creature's longest saved cooldown (revision 8: its whole swing), bare and with the companion
        // mark, where that number cannot be a warning either.
        var control = p.Woodland.Monsters[alive];
        int overLongest = MonsterState.LongestSavedCooldownFor(control.Role, control.Kind) + 1;
        foreach (var mutation in new (int column, string value)[] { (0, "41001"), (0, "00"), (1, "53001"),
            (2, "-1"), (2, "2147483647"), (3, overLongest.ToString(Inv)), (3, "31"), (3, "32"),
            (3, (MonsterState.SavedCompanionTarget + overLongest).ToString(Inv)), (4, "1") })
        {
            var changedRows = (string[])rows.Clone(); var row = changedRows[alive].Split(',');
            row[mutation.column] = mutation.value; changedRows[alive] = string.Join(",", row);
            Reject(check, original, p, Field(token, 13, string.Join("/", changedRows)),
                "monster-field-" + mutation.column + "-" + mutation.value);
        }
        if (fields.Length != 17) return;
        int pendingId = int.Parse(fields[16], Inv);
        check(p.Woodland.Loot.Count(l => l.HasFieldPauldron) == 1 && !p.Equipment.FieldPauldronOwned &&
            p.Woodland.Monsters.Single(m => m.Id == pendingId).IsDead,
            "woodland-collision-original-pending-pauldron-is-a-real-dead-source-" + original.Id);
        foreach (int id in new[] { 199, 224, 200 + original.MonsterCount })
            Reject(check, original, p, Field(token, 16, id.ToString(Inv)), "pending-id-" + id);
        Reject(check, original, p, Field(token, 14, ""), "pending-reference-without-drop");
        Reject(check, original, p, Field(token, 16, p.Woodland.Monsters.First(m => !m.IsDead).Id.ToString(Inv)), "pending-living-source");
    }

    private static (long x, long z) RidgeOnly(ulong seed)
    {
        var old = new WoodlandLayout(seed, 1); var ridge = new WoodlandLayout(seed, 2);
        for (long z = -44000; z <= 44000; z += 1000)
            if (ridge.CanStand(32000, z) && !old.CanStand(32000, z)) return (32000, z);
        throw new Exception("Fixture has no ridge-only negative-control position.");
    }

    private static void RidgePositionsFollowTheSelectedFamily(Action<bool, string> check)
    {
        foreach (string id in new[] { "main-forest", "pr-forest" })
        {
            var f = Original(id); var p = Read(f.Save); var at = RidgeOnly(p.Woodland.Seed);
            var pose = f.Token.Split(';')[12].Split(','); pose[1] = at.x.ToString(Inv); pose[2] = at.z.ToString(Inv);
            string token = Field(f.Token, 12, string.Join(",", pose));
            bool shouldAccept = f.LayoutRevision == 2;
            check(Accepts(token, p) == shouldAccept &&
                CharacterProgression.TryLoad(WoodlandCollisionFixtureContract.ReplaceWoodlandToken(f.Save, token), out _) == shouldAccept,
                "woodland-collision-player-ridge-position-follows-selected-family-" + id);
            var rows = f.Token.Split(';')[13].Split('/'); var row = rows[0].Split(',');
            row[0] = at.x.ToString(Inv); row[1] = at.z.ToString(Inv); rows[0] = string.Join(",", row);
            token = Field(f.Token, 13, string.Join("/", rows));
            check(Accepts(token, p) == shouldAccept &&
                CharacterProgression.TryLoad(WoodlandCollisionFixtureContract.ReplaceWoodlandToken(f.Save, token), out _) == shouldAccept,
                "woodland-collision-monster-ridge-position-follows-selected-family-" + id);
        }
        foreach (string id in new[] { "main-pending", "pr-pending" })
        {
            var f = Original(id); var p = Read(f.Save); var at = RidgeOnly(p.Woodland.Seed);
            var drops = f.Token.Split(';')[14].Split('/'); var drop = drops[0].Split(',');
            drop[1] = at.x.ToString(Inv); drop[2] = at.z.ToString(Inv); drops[0] = string.Join(",", drop);
            string token = Field(f.Token, 14, string.Join("/", drops));
            check(Accepts(token, p) == (f.LayoutRevision == 2) &&
                CharacterProgression.TryLoad(WoodlandCollisionFixtureContract.ReplaceWoodlandToken(f.Save, token), out _) == (f.LayoutRevision == 2),
                "woodland-collision-loot-ridge-position-follows-selected-family-" + id);
        }
    }

    private static void LegacyReceiptBoundaries(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        foreach (int id in Enumerable.Range(216, 8)) foreach (bool otherSeed in new[] { false, true })
        {
            var p = Read(original.Save); p.RecordKill();
            ulong seed = otherSeed ? new DeterministicRng(p.Woodland.Seed).Next64() : p.Woodland.Seed;
            var receipt = LootCatalog.Version2.GenerateFlagged(seed, 1, p.Woodland.Tick, id, 1, p.LootOrdinal, LootCatalog.GuaranteedFlag);
            check(receipt != null && p.CollectItem(receipt) && !p.Equipment.FieldPauldronOwned,
                "woodland-collision-forged-expanded-receipt-is-plain-inventory-" + original.Id + "-" + id + "-" + otherSeed);
            check(!CharacterProgression.TryLoad(p.SaveString(), out _),
                "woodland-collision-sixteen-rejects-expanded-guaranteed-inventory-" + original.Id + "-" + id + "-" + otherSeed);
        }
        var old = Read(original.Save); old.RecordKill();
        var generic = LootCatalog.Version1.Generate(old.Woodland.Seed, 1, old.Woodland.Tick, 216, 1, old.LootOrdinal);
        check(old.CollectItem(generic) && CharacterProgression.TryLoad(old.SaveString(), out _),
            "woodland-collision-historical-generic-unflagged-inventory-still-loads-" + original.Id);
    }

    private static void PendingSupplyBoundaries(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        foreach (string mutation in new[] { "valid", "seed", "future-tick", "living-source", "kind", "outside-population" })
        {
            var p = Read(original.Save);
            // Deliberately arranged supply validation input, not a claim that the historical writer produced it.
            while (p.Supplies.Ground.Count > 0) p.Supplies.TakeAt(0);
            var world = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, p, 1, LootCatalog.Version2);
            var source = p.Woodland.Monsters.Single(m => m.Id == p.Woodland.Loot.Single(l => l.HasFieldPauldron).Id);
            if (mutation == "living-source") source = p.Woodland.Monsters.First(m => !m.IsDead);
            int id = mutation == "outside-population" ? 200 + original.MonsterCount : source.Id;
            var bag = LootCatalog.Version2.Supply(mutation == "seed" ? p.Woodland.Seed + 1 : p.Woodland.Seed, 1,
                mutation == "future-tick" ? p.Woodland.Tick + 1 : p.Woodland.Tick, id,
                mutation == "kind" ? 1 - source.Kind : source.Kind, p.LootOrdinal);
            check(bag != null && SupplyBag.TryRead(bag.Token(), out _),
                "woodland-collision-supply-input-has-valid-receipt-" + original.Id + "-" + mutation);
            p.Supplies.Add(bag, world.PlayerXmm, world.PlayerZmm);
            check(CharacterProgression.TryLoad(p.SaveString(), out _) == (mutation == "valid"),
                "woodland-collision-pending-supply-validates-current-run-" + original.Id + "-" + mutation);
        }
    }

    private static void PendingEquipmentBoundaries(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        var p = Read(original.Save); var pending = p.Woodland.Loot.Single(l => l.HasFieldPauldron);
        check(RewriteEquipment(original.Save, fields => string.Join("|", fields)) == original.Save,
            "woodland-collision-equipment-negative-fixture-helper-is-identity-" + original.Id);
        string noEquipment = RewriteEquipment(original.Save, fields => Encoding.UTF8.GetString(Convert.FromBase64String(fields[1])));
        check(!CharacterProgression.TryLoad(noEquipment, out _),
            "woodland-collision-pending-requires-actual-equipment-envelope-" + original.Id);
        string tooLate = RewriteEquipment(original.Save, fields =>
        {
            var equipment = fields[2].Split(','); equipment[1] = (p.LootOrdinal + 1).ToString(Inv);
            fields[2] = string.Join(",", equipment); return Rechecksum(fields);
        });
        check(!CharacterProgression.TryLoad(tooLate, out _),
            "woodland-collision-pending-cannot-predate-equipment-first-ordinal-" + original.Id);
        check(p.CollectItem(pending.Item) && !CharacterProgression.TryLoad(p.SaveString(), out _),
            "woodland-collision-pending-and-inventory-cannot-duplicate-the-kill-ordinal-" + original.Id);

        p = Read(original.Save); p.RecordKill();
        var cryptReceipt = LootCatalog.Version2.GenerateFlagged(7, 1, 0, 2, 1, p.LootOrdinal, LootCatalog.GuaranteedFlag);
        check(cryptReceipt != null && p.CollectItem(cryptReceipt),
            "woodland-collision-owned-vs-pending-control-has-independent-crypt-receipt-" + original.Id);
        p.Equipment.CollectFieldPauldron(cryptReceipt);
        check(p.Equipment.FieldPauldronOwned && !CharacterProgression.TryLoad(p.SaveString(), out _),
            "woodland-collision-owned-and-pending-pauldron-are-exclusive-" + original.Id);
        p.Woodland.Loot.Single(l => l.HasFieldPauldron).HasFieldPauldron = false;
        check(CharacterProgression.TryLoad(p.SaveString(), out _),
            "woodland-collision-valid-owned-crypt-pauldron-remains-accepted-" + original.Id);

        p = Read(original.Save);
        p.Woodland.Loot.Single(l => l.HasFieldPauldron).HasFieldPauldron = false;
        var weak = p.Woodland.Monsters.First(m => !m.IsDead && m.Kind == 0);
        weak.Health = 0; weak.LootGranted = true; weak.AttackCooldownTicks = 0; p.RecordKill();
        var ordinary = LootCatalog.Version1.Generate(p.Woodland.Seed, 1, p.Woodland.Tick, weak.Id, weak.Kind, p.LootOrdinal);
        check(ordinary != null && LootItem.TryRead(ordinary.Token(), out _),
            "woodland-collision-nonknight-pauldron-control-has-a-real-valid-receipt-" + original.Id);
        var invalidAward = new LootState { Id = weak.Id, Xmm = weak.Xmm, Zmm = weak.Zmm, WeaponBonus = 8, Item = ordinary, HasFieldPauldron = true };
        p.Woodland.Loot.Add(invalidAward);
        check(!CharacterProgression.TryLoad(p.SaveString(), out _),
            "woodland-collision-pending-pauldron-cannot-name-a-dead-nonknight-" + original.Id);
        invalidAward.HasFieldPauldron = false;
        check(CharacterProgression.TryLoad(p.SaveString(), out _),
            "woodland-collision-ordinary-nonknight-drop-positive-control-loads-" + original.Id);
    }

    private static string Rechecksum(string[] fields)
    {
        string body = string.Join("|", fields, 0, fields.Length - 1);
        return body + "|" + WoodlandCollisionFixtureContract.Fnv(body).ToString("X16", Inv);
    }

    // Test mutation only: preserve every wrapper and checksum while changing or removing the existing AC16.
    private static string RewriteEquipment(string save, Func<string[], string> change, int nesting = 0)
    {
        if (nesting >= 16) throw new FormatException("Equipment test fixture is nested too deeply.");
        var fields = save.Split('|');
        if (fields[0] == "AC16") return change(fields);
        int inner;
        switch (fields[0])
        {
            case "AC17": case "AC18": case "AC19": case "AC20": case "AC21": inner = 1; break;
            case "AC22": inner = 2; break;
            case "AC23": inner = 4; break;
            default: throw new FormatException("Expected an equipment envelope in the original pending fixture.");
        }
        string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(fields[inner]));
        fields[inner] = Convert.ToBase64String(Encoding.UTF8.GetBytes(RewriteEquipment(decoded, change, nesting + 1)));
        return Rechecksum(fields);
    }

    private static void Lifecycle(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        var world = Start(original); var before = world.Progression.Woodland;
        ulong seed = before.Seed; BigInteger run = before.Run;
        world.Progression.UseCombatV2();
        world.ApplyEnvironmentalDamage(world.MaxPlayerHealth * 4);
        check(world.GameOver, "woodland-collision-actual-damage-kills-" + original.Id);
        var dead = Read(world.SaveHealthCheckpoint());
        var deadWorld = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, dead, 1, LootCatalog.Version1);
        check(deadWorld.GameOver && dead.Woodland.LayoutRevision == original.LayoutRevision &&
            dead.Woodland.Monsters.Length == original.MonsterCount, "woodland-collision-death-reload-keeps-axes-" + original.Id);
        string[] deadToken = dead.Woodland.Token().Split(';');
        ulong rng0 = dead.Woodland.Rng0, rng1 = dead.Woodland.Rng1;
        dead.Woodland.RestartPlayer();
        var respawned = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, Read(dead.SaveString()), 1, LootCatalog.Version1);
        string[] restart = respawned.Progression.Woodland.Token().Split(';');
        check(!respawned.GameOver && respawned.PlayerXmm == 0 && respawned.PlayerZmm == -45000 &&
            respawned.Progression.Woodland.Seed == seed && respawned.Progression.Woodland.Run == run &&
            respawned.Monsters.Count == original.MonsterCount && respawned.Progression.Woodland.LayoutRevision == original.LayoutRevision &&
            restart[0] == deadToken[0] && restart[13] == deadToken[13] && restart[14] == deadToken[14] && restart[15] == deadToken[15],
            "woodland-collision-respawn-preserves-run-geometry-roster-loot-" + original.Id);
        check(respawned.Progression.Woodland.Rng0 == rng0 && respawned.Progression.Woodland.Rng1 == rng1,
            "woodland-collision-respawn-preserves-run-rng-" + original.Id);

        world = Start(original);
        WoodlandTests.Walk(world, -36000, 0); WoodlandTests.Collect(world); WoodlandTests.Walk(world, -36000, 0);
        string[] beforeCave = world.Progression.Woodland.Token().Split(';');
        var cave = world.TryTraversePassage();
        check(cave != null && cave.Progression.EntryAct == 9, "woodland-collision-real-cave-entry-" + original.Id);
        cave = Reload(cave); HunterEncounterTests.Move(cave, 0, -18000);
        var fromCave = cave.TryTraversePassage();
        string[] afterCave = fromCave == null ? Array.Empty<string>() : fromCave.Progression.Woodland.Token().Split(';');
        check(fromCave != null && fromCave.InForest && fromCave.Monsters.Count == original.MonsterCount &&
            fromCave.Progression.Woodland.LayoutRevision == original.LayoutRevision &&
            fromCave.Progression.Woodland.Seed == seed && fromCave.Progression.Woodland.Run == run &&
            !fromCave.Progression.Woodland.NeedsNewRun && afterCave[0] == beforeCave[0] &&
            afterCave[13] == beforeCave[13] && afterCave[14] == beforeCave[14] && afterCave[15] == beforeCave[15],
            "woodland-collision-cave-return-keeps-existing-geometry-roster-loot-" + original.Id);

        world = Start(original);
        WoodlandTests.Walk(world, 0, -48000); WoodlandTests.Collect(world); WoodlandTests.Walk(world, 0, -48000);
        var mill = world.TryTraversePassage();
        check(mill != null && mill.Progression.EntryAct == 4 && mill.Progression.Woodland.NeedsNewRun &&
            mill.Progression.Woodland.LayoutRevision == original.LayoutRevision && mill.Progression.Woodland.Monsters.Length == original.MonsterCount,
            "woodland-collision-exit-only-marks-next-run-" + original.Id);
        mill = Reload(mill); HunterEncounterTests.Move(mill, ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm);
        var next = mill.TryTraversePassage();
        check(next != null && next.Monsters.Count == 24 && next.Progression.Woodland.LayoutRevision == 2 &&
            next.Progression.Woodland.Run == run + 1 && next.Progression.Woodland.Seed == new DeterministicRng(seed).Next64() &&
            !next.Progression.Woodland.NeedsNewRun && Head(next.Progression.Woodland.Token()) == "5" &&
            next.Monsters.All(m => !m.IsDead) && next.GroundLoot.Count == 0,
            "woodland-collision-real-next-run-is-layout-two-twenty-four-version-five-" + original.Id);
        check(Reload(next).Progression.SaveString() == next.Progression.SaveString(),
            "woodland-collision-new-run-load-does-not-advance-again-" + original.Id);
    }

    private static void AcquiredPauldronSurvivesNewRun(Action<bool, string> check, WoodlandCollisionOriginal original)
    {
        var world = Start(original); var pending = world.GroundLoot.Single(l => l.HasFieldPauldron);
        string receipt = pending.Item.Token(); BigInteger ordinal = pending.Item.KillOrdinal;
        WoodlandTests.Walk(world, pending.Xmm, pending.Zmm);
        // The walking helper may already pick up an encountered drop; otherwise use the real pickup action here.
        if (world.GroundLoot.Any(l => l.HasFieldPauldron)) check(world.TryCollectLoot(), "woodland-collision-actual-pauldron-pickup-" + original.Id);
        check(world.Progression.Equipment.FieldPauldronOwned && world.Progression.Equipment.FieldPauldronOrdinal == ordinal &&
            world.TrySetFieldPauldronEquipped(true), "woodland-collision-historical-pauldron-acquired-and-equipped-" + original.Id);
        WoodlandTests.Collect(world); world = Reload(world);
        WoodlandTests.Walk(world, 0, -48000); WoodlandTests.Collect(world); WoodlandTests.Walk(world, 0, -48000);
        ulong previousSeed = world.Progression.Woodland.Seed;
        var mill = world.TryTraversePassage();
        check(mill != null, "woodland-collision-equipped-original-exits-" + original.Id);
        HunterEncounterTests.Move(mill, ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm);
        var next = mill.TryTraversePassage();
        check(next != null && next.Monsters.Count == 24 && next.Progression.Woodland.LayoutRevision == 2 &&
            next.Progression.Woodland.Seed != previousSeed, "woodland-collision-equipped-original-enters-new-family-" + original.Id);
        var restored = Read(next.Progression.SaveString());
        check(restored.Equipment.FieldPauldronOrdinal == ordinal && restored.Equipment.FieldPauldronEquipped &&
            restored.Items.Any(i => i.Token() == receipt && i.IsFieldPauldronSource(restored)),
            "woodland-collision-acquired-source-survives-seed-and-layout-change-" + original.Id);
    }

    private static void AppendedHistoricalPauldronSurvivesLayoutChange(Action<bool, string> check)
    {
        // Restore the authentic PR run, then exercise a new actual kill within that restored run. The resulting
        // award is test execution output, not falsely attributed to the old writer's frozen pending fixture.
        var p = Read(Original("pr-forest").Save); p.Equipment.Enable(p);
        var world = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, p, 1, LootCatalog.Version2);
        var knight = world.Monsters.First(m => m.Id >= 216 && m.Kind == 1);
        knight.Health = 1; knight.Xmm = world.PlayerXmm + 700; knight.Zmm = world.PlayerZmm;
        check(world.ActivateSkill(0).Activated, "woodland-collision-historical-extra-knight-attack-accepted");
        for (int tick = 0; tick < 24 && !knight.IsDead; tick++) world.Step();
        check(knight.IsDead && Head(world.Progression.Woodland.Token()) == "4",
            "woodland-collision-historical-extra-knight-creates-original-four-family");
        var pending = world.GroundLoot.Single(l => l.HasFieldPauldron);
        string receipt = pending.Item.Token(); var ordinal = pending.Item.KillOrdinal;
        check(pending.Id == knight.Id && Read(world.Progression.SaveString()).Woodland.LayoutRevision == 1,
            "woodland-collision-extra-pending-legacy-layout-source-loads");
        check(world.TryCollectLoot() && world.TrySetFieldPauldronEquipped(true),
            "woodland-collision-extra-historical-pauldron-really-acquired-and-equipped");
        check(world.GroundSupplies.Count == 1 && world.TryCollectLoot() && !world.LootOnGround,
            "woodland-collision-extra-historical-knight-supply-is-really-collected-before-exit");
        WoodlandTests.Collect(world); world = Reload(world, LootCatalog.Version2);
        ulong seed = world.Progression.Woodland.Seed;
        WoodlandTests.Walk(world, 0, -48000);
        var mill = world.TryTraversePassage();
        check(mill != null, "woodland-collision-extra-historical-source-exits-on-foot");
        HunterEncounterTests.Move(mill, ArenaSimulation.MillForestXmm, ArenaSimulation.MillForestZmm);
        var next = mill.TryTraversePassage();
        check(next != null && next.Progression.Woodland.LayoutRevision == 2 && next.Monsters.Count == 24 && next.Progression.Woodland.Seed != seed,
            "woodland-collision-extra-historical-source-crosses-both-seed-and-layout-boundaries");
        var restored = Read(next.Progression.SaveString());
        check(restored.Equipment.FieldPauldronOrdinal == ordinal && restored.Equipment.FieldPauldronEquipped &&
            restored.Items.Any(i => i.Token() == receipt && i.IsFieldPauldronSource(restored)),
            "woodland-collision-extra-historical-source-keeps-its-24-monster-origin-after-layout-change");
    }

    private static void NewCombinedRunsUseUnambiguousVersions(Action<bool, string> check)
    {
        var world = WoodlandTests.Enter(); var state = world.Progression.Woodland;
        check(state.LayoutRevision == 2 && state.Layout.HasRidgeTrail && world.Monsters.Count == 24 && Head(state.Token()) == "5",
            "woodland-collision-new-acceptance-uses-layout-two-twenty-four-version-five");
        var historicalPr = Read(Original("pr-forest").Save).Woodland;
        check(state.Seed == historicalPr.Seed, "woodland-collision-original-and-new-generation-use-the-same-fixed-seed");
        check(Enumerable.Range(0, 24).All(i => SameSpawn(state.Layout.Monster(i), historicalPr.Layout.Monster(i))),
            "woodland-collision-ridge-paint-preserves-all-twenty-four-pr-spawns");
        var ridgeSixteen = new WoodlandLayout(state.Seed, 2);
        check(ridgeSixteen.MonsterCount == 16 && new WoodlandLayout(state.Seed).MonsterCount == 16,
            "woodland-collision-existing-layout-constructors-keep-their-sixteen-monster-contract");
        bool sameFloor = true;
        for (int x = -10; x <= 10; x++) for (int z = -13; z <= 13; z++) sameFloor &= state.Layout.IsFloor(x, z) == ridgeSixteen.IsFloor(x, z);
        check(sameFloor && state.Layout.ChestMask == ridgeSixteen.ChestMask,
            "woodland-collision-combined-floor-and-chest-draws-equal-historical-ridge-layout");
        check(Reload(world).Progression.SaveString() == world.Progression.SaveString(), "woodland-collision-version-five-full-roundtrip");
        var p = world.Progression; p.Equipment.Enable(p);
        world = new ArenaSimulation(WoodlandCollisionFixtureContract.WorldSeed, p, 1, LootCatalog.Version2);
        var knight = world.Monsters.First(m => m.Id >= 216 && m.Kind == 1);
        // Low-health combat fixture: the real attack/kill/receipt path creates the pending award.
        knight.Health = 1; knight.Xmm = world.PlayerXmm + 700; knight.Zmm = world.PlayerZmm;
        check(world.ActivateSkill(0).Activated, "woodland-collision-version-six-fixture-attack-accepted");
        for (int tick = 0; tick < 24 && !knight.IsDead; tick++) world.Step();
        check(knight.IsDead && world.GroundLoot.Count(l => l.HasFieldPauldron) == 1 && Head(world.Progression.Woodland.Token()) == "6",
            "woodland-collision-new-pending-pauldron-uses-version-six");
        string save = world.Progression.SaveString();
        check(Read(save).SaveString() == save && Reload(world, LootCatalog.Version2).GroundLoot.Single(l => l.HasFieldPauldron).Id == knight.Id,
            "woodland-collision-version-six-preserves-pending-source-on-full-reload");
        string token = Token(save); string[] rows = token.Split(';')[13].Split('/');
        check(!Accepts(Field(token, 13, string.Join("/", rows.Take(16))), world.Progression) &&
            !Accepts(Field(token, 0, "5"), world.Progression), "woodland-collision-version-six-rejects-truncation-and-missing-pending-shape");
    }

    private static bool SameSpawn(MonsterState a, MonsterState b) =>
        a.Id == b.Id && a.Kind == b.Kind && a.Xmm == b.Xmm && a.Zmm == b.Zmm && a.MaxHealth == b.MaxHealth;
}
